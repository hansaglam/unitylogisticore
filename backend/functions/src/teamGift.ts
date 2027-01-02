import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand } from "./commands";
import { readFoundation } from "./company";
import { LOCAL_DEV_FLEET_V2 } from "./devFleetCatalog";
import { exact, invalid } from "./economyModel";
import { companyTrucks, nextTruckPlate, readStarter } from "./fleet";
import { catalogReader, CompanyState } from "./logisticsContext";
import { digest } from "./logisticsModel";

/** FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027, owner): once per company, from this level on, one truck with its driver. */
export const TEAM_GIFT_V1 = Object.freeze({ version: "team_gift_v1", requiredLevel: 2, maxTrucks: 4 });
export const GIFT_TRUCK = "gift_truck";
export const GIFT_DRIVER = "gift_driver";

const markerRef = (state: CompanyState) => state.companyRef.collection("provisioning").doc("teamGift");

/** Whether the company has its gift; a half-given one is an error. Read-only. */
async function giftTaken(tx: Transaction, state: CompanyState): Promise<boolean> {
  const assets = state.companyRef.collection("assets");
  const [marker, truck, driver] = await tx.getAll(markerRef(state), assets.doc(GIFT_TRUCK), assets.doc(GIFT_DRIVER));
  if (!marker!.exists) {
    if (truck!.exists || driver!.exists) invalid();
    return false;
  }
  const data = marker!.data();
  exact(data, "schemaVersion,companyId,giftVersion,catalogVersion,catalogHash,truckId,driverId,committedAt");
  if (data.schemaVersion !== 1 || data.companyId !== state.companyId || data.giftVersion !== TEAM_GIFT_V1.version || data.truckId !== GIFT_TRUCK ||
      data.driverId !== GIFT_DRIVER || !(data.committedAt instanceof Timestamp) || !truck!.exists || !driver!.exists) invalid();
  return true;
}

export type TeamGiftStatus = "locked" | "ready" | "taken" | "fleet_full";
async function giftStatus(tx: Transaction, db: Firestore, state: CompanyState): Promise<TeamGiftStatus> {
  if (await giftTaken(tx, state)) return "taken";
  if (state.economy!.level < TEAM_GIFT_V1.requiredLevel || !(await readStarter(tx, db, state)).ready) return "locked";
  return (await companyTrucks(tx, state)).size >= TEAM_GIFT_V1.maxTrucks ? "fleet_full" : "ready";
}

/** getMyCompanyState `teamGift`; null before the economy exists. Read-only. */
export async function readTeamGift(tx: Transaction, db: Firestore, state: CompanyState) {
  return state.economy ? { status: await giftStatus(tx, db, state), requiredLevel: TEAM_GIFT_V1.requiredLevel } : null;
}

/** The shop offers no next truck while this one waits: nobody buys what is about to be given. Read-only. */
export async function teamGiftWaits(tx: Transaction, db: Firestore, state: CompanyState): Promise<boolean> {
  return await giftStatus(tx, db, state) === "ready";
}

/** claimTeamGift: no money, no XP, no Company Score (only bought trucks are fleet value there). Empty payload. */
export function claimTeamGiftCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  const attempts = new WeakMap<Transaction, CompanyState>();
  return executeCommand(db, auth, data, {
    name: "claimTeamGift",
    validate(payload) {
      try { exact(payload as Record<string, unknown>, ""); } catch { throw new CommandError("INVALID_ARGUMENT"); }
      return {};
    },
    async resolveCompany(tx, uid) {
      const state = await readFoundation(tx, db, uid);
      if (!state.companyData || !state.economy) invalid();
      attempts.set(tx, state);
      return state.companyId;
    },
    async apply(tx) {
      const state = attempts.get(tx)!, status = await giftStatus(tx, db, state);
      if (status === "taken") throw new CommandError("TEAM_GIFT_TAKEN");
      if (status === "fleet_full") throw new CommandError("TEAM_GIFT_FLEET_FULL");
      if (status === "locked") throw new CommandError("TEAM_GIFT_LOCKED");
      // The catalog of the trucks on sale: this truck carries freight like a bought one.
      const catalog = await catalogReader(tx, db)(LOCAL_DEV_FLEET_V2), plate = await nextTruckPlate(tx, state);
      // Write phase: no further reads.
      const timestamp = FieldValue.serverTimestamp(), assets = state.companyRef.collection("assets"), pin = { catalogVersion: catalog.version, catalogHash: digest(catalog) };
      for (const [id, kind, catalogId] of [[GIFT_TRUCK, "truck", catalog.starter.truck], [GIFT_DRIVER, "driver", catalog.starter.driver]] as const) {
        tx.create(assets.doc(id), { schemaVersion: 1, assetId: id, kind, companyId: state.companyId, catalogId, ...pin, status: "operational",
          assignmentId: null, acquiredAt: timestamp, ...(kind === "truck" ? { plate } : {}) });
      }
      tx.create(markerRef(state), { schemaVersion: 1, companyId: state.companyId, giftVersion: TEAM_GIFT_V1.version, ...pin, truckId: GIFT_TRUCK,
        driverId: GIFT_DRIVER, committedAt: timestamp });
      return { companyId: state.companyId, truckId: GIFT_TRUCK, driverId: GIFT_DRIVER };
    },
  });
}
