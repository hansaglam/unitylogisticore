import { Firestore } from "firebase-admin/firestore";
import { parseCommandRequest } from "./commands";
import { clockTime, epochFor, ServerClock, serverClock } from "./contractModel";
import { generateContractOffers } from "./contracts";
import { NEW_OFFER_CONTRACT_VERSION } from "./devContractIds";
import { DEV_CONTRACT_V4_POOL, DEV_FIRST_CONTRACT_CANDIDATES, LOCAL_DEV_CONTRACT_V2, LOCAL_DEV_CONTRACT_V3, LOCAL_DEV_CONTRACT_V4, LOCAL_DEV_CONTRACT_V5, LOCAL_DEV_CONTRACT_V6, LOCAL_DEV_CONTRACT_V7, LOCAL_DEV_CONTRACT_V8, LOCAL_DEV_CONTRACT_V9, LOCAL_DEV_CONTRACT_V10, LOCAL_DEV_CONTRACT_V11, LOCAL_DEV_CONTRACT_V12, LOCAL_DEV_CONTRACT_VERSION } from "./devContractIds";
import { STARTER_DRIVER, STARTER_TRUCK, validateSelection } from "./fleet";
import { assertLocalEnvironment } from "./localEnvironment";

export { DEV_CONTRACT_V4_POOL, DEV_FIRST_CONTRACT_CANDIDATES, LOCAL_DEV_CONTRACT_V2, LOCAL_DEV_CONTRACT_V3, LOCAL_DEV_CONTRACT_V4, LOCAL_DEV_CONTRACT_V5, LOCAL_DEV_CONTRACT_V6, LOCAL_DEV_CONTRACT_V7, LOCAL_DEV_CONTRACT_V8, LOCAL_DEV_CONTRACT_V9, LOCAL_DEV_CONTRACT_V10, LOCAL_DEV_CONTRACT_V11, LOCAL_DEV_CONTRACT_V12, LOCAL_DEV_CONTRACT_VERSION };

/**
 * Narrow LOCAL callable. Empty client payload. Reuses generateContractOffers.
 * Epoch uses the approved candidate duration so it must match a future catalog seed.
 * İ2: pools came from the network catalog lc_dev_contract_v2. İ3: new pools come from the route-choice catalog lc_dev_contract_v3
 * (2–3 routes per offer); v1 and v2 contracts already issued keep working. İ6: new pools come from lc_dev_contract_v4 (economy
 * tuning, 20-minute pools); v3 contracts already issued keep working. İ6b: new pools come from lc_dev_contract_v5 (approved pay
 * and XP, same 20-minute pools); v4 contracts already issued keep working. FB8: new pools come from lc_dev_contract_v6
 * (route_choice_v3: only meaningful fastest / no-motorway options); v5 contracts already issued keep working. FB11: new pools
 * come from lc_dev_contract_v7 (v6 with single-route jobs allowed in every slot); v6 contracts already issued keep working. FB12: new
 * pools come from lc_dev_contract_v8 (v7 with varied cargo and weight per offer); v7 contracts already issued keep working. İ10: new
 * pools come from lc_dev_contract_v9 (v8 pinned to road_events_v3, clear roads); v8 contracts already issued keep working. City character: new
 * pools come from lc_dev_contract_v10 (v9 with each city's typical cargo and dry food); v9 contracts already issued keep working. Growing
 * pools: new pools come from lc_dev_contract_v11 (v10 with 2 more offers per further truck and varied routes); v10 contracts keep working. 26 Dec: new
 * pools come from lc_dev_contract_v12 (v11 pinned to road_events_v5); v11 contracts keep working.
 */
export function generateCompanyContractOffersCommand(
  db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: ServerClock = serverClock,
) {
  assertLocalEnvironment(process.env, true);
  parseCommandRequest(data);
  return generateContractOffers(db, auth, data, {
    configVersion: NEW_OFFER_CONTRACT_VERSION,
    epoch: epochFor(clockTime(clock), DEV_CONTRACT_V4_POOL.epochDurationMs),
    assets: validateSelection([
      { assetId: STARTER_TRUCK, kind: "truck" },
      { assetId: STARTER_DRIVER, kind: "driver" },
    ]),
  }, clock);
}
