import { FieldPath, Firestore } from "firebase-admin/firestore";
import { cityStateRef, validateCityState } from "./cities";
import { CommandError, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { invalid } from "./economyModel";
import { ownDrivers, readStarter } from "./fleet";
import { plateCountry, plateText, shownPlate } from "./fleetIdentity";
import { requireUid } from "./identity";
import { catalogReader } from "./logisticsContext";
import { pageRequest, validateAsset, validateWarehouse } from "./logisticsModel";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";

async function readLogistics(db: Firestore, auth: { uid: string } | undefined, data: unknown, kind: "assets" | "warehouses") {
  assertRuntimeEnvironment();
  const uid = requireUid(auth); const page = pageRequest(data);
  try {
    const result = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      const getCatalog = catalogReader(tx, db);
      const starter = kind === "assets" ? await readStarter(tx, db, state, getCatalog) : undefined;
      let query = state.companyRef.collection(kind).orderBy(FieldPath.documentId()).limit(page.limit + 1);
      if (page.after !== null) query = query.startAfter(page.after);
      const records = await tx.get(query);
      if (!state.economy && !records.empty) invalid();
      const cities = kind === "assets" && !records.empty ? await tx.get(cityStateRef(state)) : undefined;
      const headquarters = cities?.exists ? validateCityState(cities.data()).headquartersCityId : null;
      const items = [], shown = records.docs.slice(0, page.limit);
      const own = kind === "assets" ? ownDrivers(shown.map(doc => ({ assetId: doc.id, kind: doc.data().kind, acquiredAt: doc.data().acquiredAt }))) : null;
      for (const doc of shown) {
        const raw = doc.data(); const catalog = await getCatalog(raw.catalogVersion);
        if (kind === "warehouses") { items.push(validateWarehouse(raw, doc.id, state.companyId, catalog)); continue; }
        const asset = validateAsset(raw, doc.id, state.companyId, catalog);
        items.push(asset.plate === undefined ? asset : { ...asset, plate: shownPlate(asset.plate, headquarters),
          plateText: plateText(asset.plate, headquarters), plateCountry: plateCountry(headquarters), ownDriverId: own!.get(doc.id) ?? null });
      }
      return { hasCompany: !!state.companyData, economyReady: !!state.economy,
        ...(starter ? { starterFleetReady: starter.ready } : {}), items,
        nextCursor: records.size > page.limit ? records.docs[page.limit - 1]!.id : null };
    }, { readOnly: true });
    return { protocolVersion: 1, serverTime: new Date().toISOString(), result };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, kind === "assets" ? "getMyFleetState" : "getMyWarehouseState");
  }
}
export const readMyFleetState = (db: Firestore, auth: { uid: string } | undefined, data: unknown) => readLogistics(db, auth, data, "assets");
export const readMyWarehouseState = (db: Firestore, auth: { uid: string } | undefined, data: unknown) => readLogistics(db, auth, data, "warehouses");
