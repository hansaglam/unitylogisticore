import { Firestore } from "firebase-admin/firestore";
import { ACHIEVEMENT_POLICY, achievementRows, nearestRegion } from "./achievementsModel";
import { CityState, openCityIds, readCityState } from "./cities";
import { CommandError, unexpectedReadError } from "./commands";
import { readFoundation } from "./company";
import { scoreRef } from "./companyScore";
import { validateScoreDoc } from "./companyScoreModel";
import { loginRef } from "./dailyQuests";
import { validateLoginDoc } from "./dailyQuestsModel";
import { readFacility } from "./facility";
import { facilityCapacity } from "./facilityModel";
import { companyTrucks } from "./fleet";
import { requireUid, validateIdentityRequest } from "./identity";
import { assertLocalEnvironment } from "./localEnvironment";

/** The cities the player opened: with LGC, with Altın or by a pack; never the ones every company starts with. */
function openedCityCount(cities: CityState | null): number {
  return cities ? cities.unlockedCityIds.length + (cities.goldCityIds?.length ?? 0) + (cities.packCityIds?.length ?? 0) : 0;
}

/** ACHIEVEMENT_CONTRACT §3 getMyAchievements. Read-only: every badge follows from state the server already keeps. */
export async function readMyAchievements(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUid(auth); validateIdentityRequest(data);
  try {
    return await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid), serverTime = new Date().toISOString();
      if (!state.economy) return { protocolVersion: 1, serverTime, result: { hasCompany: !!state.companyData, achievementsReady: false } };
      const { scale, startingBalance } = state.economy.config;
      const [scoreDoc, loginDoc] = await tx.getAll(scoreRef(state), loginRef(state));
      const score = validateScoreDoc(scoreDoc!.data(), state.companyId, { scale, startingBalance });
      const login = validateLoginDoc(loginDoc!.data(), state.companyId);
      const cities = await readCityState(tx, state), open = openCityIds(cities);
      const trucks = (await companyTrucks(tx, state)).size;
      const facility = await readFacility(tx, db, state);
      const capacity = facility.ready ? facilityCapacity(facility.catalog, facility.facility.structures) : null;
      const achievements = achievementRows({ deliveries: score.inputs.deliveries, trucks, coldRoom: capacity?.coldRoom ? 1 : 0,
        openCities: open.size, openedCities: openedCityCount(cities),
        ramps: capacity?.loadingDocks ?? 0, loginDays: login?.claims ?? 0, region: nearestRegion(open) });
      return { protocolVersion: 1, serverTime, result: { hasCompany: true, achievementsReady: true, policy: ACHIEVEMENT_POLICY,
        earned: achievements.filter(a => a.earned).length, achievements } };
    }, { readOnly: true });
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyAchievements");
  }
}
