import { Firestore } from "firebase-admin/firestore";
import { readMyCompanyState } from "./company";
import { readMyFacilityState } from "./facility";
import { initializeIdentity } from "./identity";
import { readMyFleetState } from "./logisticsReads";

/** GAME_DOOR_CONTRACT §3: what a start asks for one after another, in one answer. Each part is the result of its own read, with its
 * own rules; the identity comes first because the others need it, the last two only once there is a company with an economy. */
export async function readMyStart(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  const identity = await initializeIdentity(db, auth, data);
  const company = await readMyCompanyState(db, auth, data);
  const [fleet, facility] = "economyReady" in company.result && company.result.economyReady
    ? await Promise.all([readMyFleetState(db, auth, data), readMyFacilityState(db, auth, data)]) : [null, null];
  return { protocolVersion: 1, serverTime: (facility ?? company).serverTime,
    result: { identity: identity.result, company: company.result, fleet: fleet?.result ?? null, facility: facility?.result ?? null } };
}
