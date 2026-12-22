import { validateLiveOpsCatalog } from "./liveOpsModel";
import { validateMarketCatalog } from "./marketModel";
import { Firestore, Transaction } from "firebase-admin/firestore";
import { CommandError } from "./commands";
import { versionId } from "./economyModel";
import { companyAssets, readStarter, Selection } from "./fleet";
import { CompanyState, catalogReader } from "./logisticsContext";
import { digest, validateAsset } from "./logisticsModel";
import { ContractTerms, validateAnyContractConfig } from "./contractModel";
import { validateCostCatalog } from "./operatingCosts";

export async function readContractConfig(tx: Transaction, db: Firestore, state: CompanyState, version: string) {
  if (!state.economy) throw new CommandError("CONTRACT_INELIGIBLE");
  const raw = (await tx.get(db.collection("v2ContractCatalog").doc(versionId(version)))).data();
  const logistics = await catalogReader(tx,db)(raw?.logisticsVersion);
  const config=validateAnyContractConfig(raw,version,logistics,state.economy.config);
  const costs=config.schemaVersion>=2?validateCostCatalog((await tx.get(db.collection("v2OperatingCostCatalog").doc(config.costCatalogVersion!))).data(),config.costCatalogVersion!,logistics,state.economy.config):undefined;
  if("roadNetwork" in config) return { config, logistics, costs, market: undefined, liveOps: undefined };
  const market=config.schemaVersion>=4?validateMarketCatalog((await tx.get(db.collection("v2MarketCatalog").doc(config.marketVersion!))).data(),config.marketVersion!,logistics,state.economy.config,config.cargo.map(c=>c.id)):undefined;
  if(market && config.marketHash!==digest(market))throw new CommandError("FAILED_PRECONDITION");
  const liveOps=config.schemaVersion===5?validateLiveOpsCatalog((await tx.get(db.collection("v2LiveOpsCatalog").doc(config.liveOpsVersion!))).data(),config.liveOpsVersion!,state.economy.config,logistics,market!):undefined;
  if(liveOps&&config.liveOpsHash!==digest(liveOps))throw new CommandError("FAILED_PRECONDITION");
  return { config, logistics, costs, market, liveOps };
}
type OwnedAsset = Awaited<ReturnType<typeof companyAssets>>[number];
/** CONTRACT_CONTRACT "Her tır işe çıkabilir": the asset can do this job (capability, cargo unit, capacity). Says nothing about being free. */
export function assetSuits({ asset, catalog }: OwnedAsset, terms: ContractTerms): boolean {
  const definition = catalog.assets.find(a => a.id === asset.catalogId)!, requirement = terms.requirements[asset.kind];
  if (catalog.schemaVersion !== 2 || !definition.capabilities || requirement === null || !definition.capabilities.includes(requirement)) return false;
  if (asset.kind !== (terms.requirements.trailer === null ? "truck" : "trailer")) return true;
  return definition.capabilities.includes(terms.cargo.capability) && !!definition.capacity &&
    definition.capacity.unit === terms.cargo.unit && definition.capacity.amount >= terms.quantity;
}
/** Public DTO rows for getMyContracts: what can do this job now. */
export function eligibleAssetsDto(assets: OwnedAsset[], terms: ContractTerms) {
  return assets.filter(row => row.asset.available && assetSuits(row, terms)).map(({ asset }) => ({ assetId: asset.assetId, kind: asset.kind }));
}
async function requireCompanyReady(tx: Transaction, db: Firestore, state: CompanyState, terms: ContractTerms, getCatalog: ReturnType<typeof catalogReader>) {
  if (!state.economy || state.economy.level < terms.minLevel || !(await readStarter(tx,db,state,getCatalog)).ready) throw new CommandError("CONTRACT_INELIGIBLE");
}
/** The named assets, owned by this company and fit for the job; whether they are free is the caller's question. */
async function requireSuited(tx: Transaction, state: CompanyState, terms: ContractTerms, selection: Selection, getCatalog: ReturnType<typeof catalogReader>) {
  const trailer = selection.some(a => a.kind === "trailer");
  if (trailer !== (terms.requirements.trailer !== null)) throw new CommandError("CONTRACT_INELIGIBLE");
  const records = await tx.getAll(...selection.map(a => state.companyRef.collection("assets").doc(a.assetId)));
  const rows: OwnedAsset[] = [];
  for (let i = 0; i < selection.length; i++) {
    const data = records[i]!.data();
    if (!data) throw new CommandError("CONTRACT_INELIGIBLE");
    const catalog = await getCatalog(data.catalogVersion), row = { asset: validateAsset(data, selection[i]!.assetId, state.companyId, catalog), catalog };
    if (row.asset.kind !== selection[i]!.kind || !assetSuits(row, terms)) throw new CommandError("CONTRACT_INELIGIBLE");
    rows.push(row);
  }
  return rows;
}
/** Generation: level, starter fleet and cargo rules on the suggested pair; it may be on the road. */
export async function requireOfferable(tx: Transaction, db: Firestore, state: CompanyState, terms: ContractTerms) {
  const getCatalog = catalogReader(tx,db);
  await requireCompanyReady(tx,db,state,terms,getCatalog);
  await requireSuited(tx,state,terms,terms.candidateAssets,getCatalog);
}
/** Accept: at least one free truck and one free driver that can do the job. Not a reservation. */
export async function requireAcceptable(tx: Transaction, db: Firestore, state: CompanyState, terms: ContractTerms) {
  const getCatalog = catalogReader(tx,db);
  await requireCompanyReady(tx,db,state,terms,getCatalog);
  const free = (await companyAssets(tx,db,state,getCatalog)).filter(row => row.asset.available);
  if (!free.some(row => row.asset.kind === "truck")) throw new CommandError("NO_AVAILABLE_TRUCK");
  if (!free.some(row => row.asset.kind === "driver")) throw new CommandError("NO_AVAILABLE_DRIVER");
  const kinds = ["truck","driver",...(terms.requirements.trailer === null ? [] : ["trailer"])];
  if (kinds.some(kind => !free.some(row => row.asset.kind === kind && assetSuits(row, terms)))) throw new CommandError("CONTRACT_INELIGIBLE");
}
/** Start: the player's own choice. prepareAssignment then reserves it in the same transaction. */
export async function requireStartable(tx: Transaction, db: Firestore, state: CompanyState, terms: ContractTerms, selection: Selection) {
  const getCatalog = catalogReader(tx,db);
  await requireCompanyReady(tx,db,state,terms,getCatalog);
  const rows = await requireSuited(tx,state,terms,selection,getCatalog);
  if (rows.some(row => row.asset.status !== "operational")) throw new CommandError("CONTRACT_INELIGIBLE");
  if (rows.some(row => !row.asset.available)) throw new CommandError("EQUIPMENT_BUSY");
}
