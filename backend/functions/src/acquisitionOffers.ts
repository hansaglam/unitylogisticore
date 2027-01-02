import { DocumentData, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand } from "./commands";
import { LoadedOffer, offerReader } from "./commerce";
import { acquisitionSource, acquisitionId, packageAssetId, validateCommerceCatalog } from "./commerceModel";
import { readFoundation } from "./company";
import { clockTime, ServerClock, serverClock } from "./contractModel";
import { LOCAL_DEV_COMMERCE_V2 } from "./devCommerceCatalog";
import { exact, invalid, safe, versionId } from "./economyModel";
import { companyTrucks, readStarter } from "./fleet";
import { catalogReader, CompanyState } from "./logisticsContext";
import { digest } from "./logisticsModel";
import { teamGiftWaits } from "./teamGift";

/** COMMERCE_CONTRACT "Mağaza eki" (22 Dec 2026): how long a published offer can be bought. */
export const ACQUISITION_OFFER_TTL_MS = 24 * 60 * 60 * 1000;
const MAX_SEQUENCE = 99999999;
/** getMyAcquisitionOffers lists newest first, 20 per page: a slot's offer this many offers behind is published again. */
const MAX_BEHIND = 18;

/** Deterministic per company, item and sequence; a higher sequence sorts first by document id. */
export function publishedOfferId(companyId: string, itemId: string, sequence: number): string {
  if (safe(sequence, MAX_SEQUENCE) < 1) invalid();
  return `offer_${String(MAX_SEQUENCE - sequence).padStart(8, "0")}_${digest({ domain: "offer_publisher_v1", companyId, itemId, sequence }).slice(0, 40)}`;
}
function sequenceOf(offerId: string): number {
  const match = /^offer_([0-9]{8})_[a-f0-9]{40}$/.exec(offerId);
  return match ? MAX_SEQUENCE - Number(match[1]) : invalid();
}
type PublisherState = { sequence: number; truckOfferId: string | null; driverOfferId: string | null };
function validatePublisher(raw: DocumentData | undefined, companyId: string): PublisherState {
  if (!raw) return { sequence: 0, truckOfferId: null, driverOfferId: null };
  exact(raw, "schemaVersion,companyId,sequence,truckOfferId,driverOfferId,updatedAt");
  if (raw.schemaVersion !== 1 || raw.companyId !== companyId || !(raw.updatedAt instanceof Timestamp)) invalid();
  const slot = (value: unknown) => value === null ? null : versionId(value);
  return { sequence: safe(raw.sequence, MAX_SEQUENCE), truckOfferId: slot(raw.truckOfferId), driverOfferId: slot(raw.driverOfferId) };
}

/**
 * The client only asks; the server decides what is for sale: the next truck with its driver (none after the last package
 * of the catalog) and one spare driver. A slot whose offer can still be bought keeps it, so a repeated or concurrent
 * call writes no second offer. Level and balance do not matter here; the offer shows them.
 */
export function refreshMyAcquisitionOffersCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock) {
  const attempts = new WeakMap<Transaction, CompanyState>();
  return executeCommand(db, auth, data, {
    name: "refreshMyAcquisitionOffers",
    validate(payload) {
      try { exact(payload as DocumentData, ""); } catch { throw new CommandError("INVALID_ARGUMENT"); }
      return {};
    },
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.economy) invalid();
      attempts.set(tx, state);
      return state.companyId;
    },
    async apply(tx) {
      const state = attempts.get(tx)!, economy = state.economy!.config, now = clockTime(clock);
      if (!(await readStarter(tx, db, state)).ready) throw new CommandError("STARTER_FLEET_PENDING");
      const raw = (await tx.get(db.collection("v2CommerceCatalog").doc(LOCAL_DEV_COMMERCE_V2))).data();
      const logistics = await catalogReader(tx, db)(raw?.logisticsVersion);
      const catalog = validateCommerceCatalog(raw, LOCAL_DEV_COMMERCE_V2, logistics, economy);
      const ref = state.companyRef.collection("state").doc("acquisitionPublisher");
      const before = validatePublisher((await tx.get(ref)).data(), state.companyId), readOffer = offerReader(tx, db, state);
      const next = (await companyTrucks(tx, state)).size + 1, gift = await teamGiftWaits(tx, db, state);
      const load = async (id: string | null) => id === null ? null : await readOffer(id);
      const slots = [
        { item: catalog.items.find(i => i.kind === "hireDriver"), current: await load(before.driverOfferId) },
        { item: gift ? undefined : catalog.items.find(i => i.kind === "buyTruckWithDriver" && i.truckNumber === next), current: await load(before.truckOfferId) },
      ];
      const open = (entry: LoadedOffer, itemId: string) => entry.offer.status === "available" && now < entry.offer.expiresAt.toMillis() &&
        entry.offer.item.id === itemId && entry.commerce.version === catalog.version && before.sequence - sequenceOf(entry.offer.offerId) < MAX_BEHIND;
      // Write phase: no further reads.
      let sequence = before.sequence, created = 0;
      const [driver, truck] = slots.map(({ item, current }) => {
        if (!item) return null;
        if (current && open(current, item.id)) return { offerId: current.offer.offerId, kind: item.kind, itemId: item.id, expiresAt: current.offer.expiresAt.toMillis() };
        sequence++; created++;
        const offerId = publishedOfferId(state.companyId, item.id, sequence), expiresAt = now + ACQUISITION_OFFER_TTL_MS;
        tx.create(state.companyRef.collection("acquisitionOffers").doc(offerId), {
          schemaVersion: 1, offerId, companyId: state.companyId, catalogVersion: catalog.version, catalogHash: digest(catalog), itemId: item.id, kind: item.kind,
          price: item.price, currency: economy.currency, scale: economy.scale, requiredLevel: item.requiredLevel, expectedLevel: item.expectedLevel,
          targetId: item.kind === "buyTruckWithDriver" ? packageAssetId(state.companyId, offerId, "truck") : acquisitionId(state.companyId, offerId),
          sourceId: acquisitionSource(state.companyId, offerId), createdAt: Timestamp.fromMillis(now), expiresAt: Timestamp.fromMillis(expiresAt), status: "available",
        });
        return { offerId, kind: item.kind, itemId: item.id, expiresAt };
      });
      if (created > 0) tx.set(ref, { schemaVersion: 1, companyId: state.companyId, sequence, truckOfferId: truck?.offerId ?? null,
        driverOfferId: driver?.offerId ?? null, updatedAt: FieldValue.serverTimestamp() });
      return { created, offers: [truck, driver].filter(o => o !== null && o !== undefined).map(o => ({ ...o, expiresAt: new Date(o.expiresAt).toISOString() })) };
    },
  });
}
