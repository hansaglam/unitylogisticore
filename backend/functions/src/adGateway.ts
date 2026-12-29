// AD_REWARD_CONTRACT §7, §9, §10: the one door to the ad network's keys. On the local emulator the pretend network is behind it; in
// the live project the real one, when the live build switched ads on. Everywhere else, and until then, the door is closed.
import { Firestore } from "firebase-admin/firestore";
import { fakeAds } from "./adFake";
import { assertLocalEnvironment } from "./localEnvironment";
import { isLive } from "./runtimeEnvironment";

export interface AdGateway {
  /** Our own ad units. Google signs every developer's ads with the same keys, so a message about another unit is not ours. */
  units: readonly string[];
  /** The public key (PEM) with this number, null when the network has none; throws when the keys cannot be read now. */
  key(keyId: string): Promise<string | null>;
}
export const closedAds: AdGateway = Object.freeze({ units: Object.freeze([]), key: async (): Promise<never> => { throw new Error("Ads are closed."); } });

let live: AdGateway = closedAds;
/** Called once by the live entry point, only for a build with ads switched on. */
export function openLiveAds(gateway: AdGateway): void {
  if (!isLive()) throw new Error("Live isolation: real ads belong to the live project.");
  live = gateway;
}

export function adGateway(db: Firestore, env: Readonly<Record<string, string | undefined>> = process.env): AdGateway {
  if (isLive()) return live;
  try { assertLocalEnvironment(env, true); } catch { return closedAds; }
  return fakeAds(db);
}
