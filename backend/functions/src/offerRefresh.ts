import { Firestore } from "firebase-admin/firestore";
import * as logger from "firebase-functions/logger";
import { companyIdForUid } from "./company";
import { clockTime, epochFor, ServerClock, serverClock } from "./contractModel";
import { extendContractOffersCommand, generateContractOffers, poolExtended } from "./contracts";
import { DEV_CONTRACT_V4_POOL, NEW_OFFER_CONTRACT_VERSION } from "./devContractIds";
import { LOCAL_DEV_FLEET_VERSION, STARTER_DRIVER, STARTER_TRUCK, validateSelection } from "./fleet";
import { LOCAL_DEV_FLEET_V2 } from "./devFleetCatalog";
import { LOGISTICS_REPIN_MARKER, repinCompanyLogisticsCatalogCommand } from "./repinCatalog";

/** Server-owned idempotency keys (CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi"). */
export const autoOffersKey = (epoch: number) => `auto_offers_e${epoch}`;
export const AUTO_REPIN_KEY = "auto_repin_fleet_v2";

export type OfferRefreshOutcome = "generated" | "pool_exists" | "no_headquarters" | "no_fleet" | "failed";

/**
 * CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi" (owner, 22 Dec): build the company's offer pool for the current epoch
 * when there is none, the HQ is selected and the starter fleet is ready (first moving the fleet to lc_dev_fleet_v2 when
 * it is not yet). Called after selectHeadquarters and before the first getMyContracts page. Never throws: a failure is
 * logged without identities and reported as "failed", so the caller's read or command result is unchanged.
 * One pool per company per epoch: the pool marker path is fixed per epoch and created in the generating transaction,
 * and the key is deterministic, so concurrent callers replay one receipt or see the pool.
 */
export async function ensureContractOffers(db: Firestore, uid: string, clock: ServerClock = serverClock): Promise<OfferRefreshOutcome> {
  let step = "precheck";
  try {
    const epoch = epochFor(clockTime(clock), DEV_CONTRACT_V4_POOL.epochDurationMs);
    const company = db.collection("v2Companies").doc(companyIdForUid(uid));
    // Five point reads outside any transaction; the generating command re-reads and re-checks everything it uses.
    const [pool, previous, cities, fleet, repin] = await Promise.all([company.collection("contractPools").doc(`epoch_${epoch}`),
      company.collection("contractPools").doc(`epoch_${epoch - 1}`),
      company.collection("state").doc("cities"), company.collection("provisioning").doc("starterFleet"),
      company.collection("provisioning").doc(LOGISTICS_REPIN_MARKER)].map(ref => ref.get()));
    if (pool!.exists || poolExtended(previous!.data())) return "pool_exists";
    if (!cities!.exists) return "no_headquarters";
    if (!fleet!.exists) return "no_fleet";
    const auth = { uid };
    if (!repin!.exists) {
      step = "repin";
      await repinCompanyLogisticsCatalogCommand(db, auth, { protocolVersion: 1, idempotencyKey: AUTO_REPIN_KEY, payload: {} });
      // Operation log (İ9 3.11): the durable record is the company's provisioning/logisticsCatalogRepin document (from/to
      // version and hash, commit time) written in the same transaction; this line carries no UID or company id.
      logger.info("fleet_repin_applied", { event: "fleet_repin_applied", fromVersion: LOCAL_DEV_FLEET_VERSION, toVersion: LOCAL_DEV_FLEET_V2 });
    }
    step = "generate";
    await generateContractOffers(db, auth, { protocolVersion: 1, idempotencyKey: autoOffersKey(epoch), payload: {} }, {
      configVersion: NEW_OFFER_CONTRACT_VERSION, epoch, extendLate: true,
      assets: validateSelection([{ assetId: STARTER_TRUCK, kind: "truck" }, { assetId: STARTER_DRIVER, kind: "driver" }]),
    }, clock);
    return "generated";
  } catch (error) {
    logFailure(step, error);
    return "failed";
  }
}

function logFailure(step: string, error: unknown): void {
  const code = typeof error === "object" && error !== null && "details" in error &&
    typeof (error as { details?: { code?: unknown } }).details?.code === "string" ? (error as { details: { code: string } }).details.code : "unexpected";
  logger.warn("offer_refresh_failed", { event: "offer_refresh_failed", step, code: /^[A-Z_]{1,64}$/.test(code) ? code : "unexpected" });
}

export const autoExtendKey = (epoch: number, trucks: number) => `auto_extend_e${epoch}_t${trucks}`;
/**
 * CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki": called after a truck purchase committed, so the new truck finds work in
 * the list that is open now. Never throws and never changes the purchase's result; without an open pool there is nothing to do
 * (the next read builds one of the right size).
 */
export async function extendOffersForNewTruck(db: Firestore, uid: string, clock: ServerClock = serverClock): Promise<void> {
  try {
    const epoch = epochFor(clockTime(clock), DEV_CONTRACT_V4_POOL.epochDurationMs), company = db.collection("v2Companies").doc(companyIdForUid(uid));
    const pools = company.collection("contractPools");
    const [now, previous, trucks] = await Promise.all([pools.doc(`epoch_${epoch}`).get(), pools.doc(`epoch_${epoch - 1}`).get(),
      company.collection("assets").where("kind", "==", "truck").limit(100).get()]);
    const open = now.exists ? epoch : poolExtended(previous.data()) ? epoch - 1 : null;
    if (open === null) return;
    await extendContractOffersCommand(db, { uid }, { protocolVersion: 1, idempotencyKey: autoExtendKey(open, trucks.size), payload: {} }, { epoch: open }, clock);
  } catch (error) { logFailure("extend", error); }
}
