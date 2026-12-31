// What the owner said when building one live deploy (scripts/build-live.mjs): a small file beside the compiled code, in the
// ignored deploy folder only. The repository holds no live project id and no copy of this file.
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { LIVE_LAUNCH_APPROVED } from "./liveCallables";
import { isLive, isLiveProjectId } from "./runtimeEnvironment";

export const LIVE_BUILD_FILE = "liveBuild.json";

/** What a build may switch on; each needs something only the owners can set up (docs/release/canli-kurulum.md). always-awake costs
 * money every month (GAME_DOOR_CONTRACT §5). */
export const LIVE_FEATURES = ["apple-store", "google-store", "rewarded-ads", "always-awake"] as const;
export type LiveFeature = typeof LIVE_FEATURES[number];
/** founderCutoff: players of the old game from before this time are Founders. catalogs: liveCatalogs.ts catalogsDigest. adUnits: the
 * game's own rewarded ad units (the digits after the slash), named exactly when rewarded-ads is on (AD_REWARD_CONTRACT §7, §10). */
export type LiveBuild = { project: string; founderCutoff: string; features: readonly LiveFeature[]; adUnits: readonly string[]; catalogs: string };

/** Names in Secret Manager. A function that names a missing secret cannot be deployed, so only a feature that is on asks. */
export const FEATURE_SECRETS: Readonly<Record<LiveFeature, readonly string[]>> = {
  "apple-store": ["APPLE_IAP_PRIVATE_KEY", "APPLE_IAP_KEY_ID", "APPLE_IAP_ISSUER_ID"],
  "google-store": [],
  "rewarded-ads": [],
  "always-awake": [],
};

const ISO_WITH_ZONE = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?(Z|[+-]\d{2}:\d{2})$/;

export function validateLiveBuild(value: unknown): LiveBuild {
  const wrong = (what: string) => new Error(`Live build: ${what}.`);
  if (typeof value !== "object" || value === null || Array.isArray(value) || Object.keys(value).sort().join() !== "adUnits,catalogs,features,founderCutoff,project") throw wrong("unexpected fields");
  const { project, founderCutoff, features, adUnits, catalogs } = value as Record<string, unknown>;
  if (!isLiveProjectId(project)) throw wrong("not a live project id");
  if (typeof founderCutoff !== "string" || !ISO_WITH_ZONE.test(founderCutoff) || Number.isNaN(Date.parse(founderCutoff))) throw wrong("founderCutoff must be a time with its zone, like 2027-01-15T12:00+03:00");
  if (!Array.isArray(features) || new Set(features).size !== features.length || !features.every(f => LIVE_FEATURES.includes(f))) throw wrong("unknown feature");
  if (!Array.isArray(adUnits) || adUnits.length > 10 || new Set(adUnits).size !== adUnits.length || !adUnits.every(u => typeof u === "string" && /^\d{6,20}$/.test(u)) ||
      (adUnits.length > 0) !== features.includes("rewarded-ads")) throw wrong("rewarded-ads and its ad units come together");
  if (typeof catalogs !== "string" || !/^[a-f0-9]{64}$/.test(catalogs)) throw wrong("no catalogs digest");
  return { project, founderCutoff, features: features as LiveFeature[], adUnits: adUnits as string[], catalogs };
}

let build: LiveBuild | null = null;
/** Read once by live.ts. Refuses while the launch is not approved in the code, whatever file lies there. */
export function loadLiveBuild(folder: string): LiveBuild {
  if (!LIVE_LAUNCH_APPROVED) throw new Error("Live launch is not approved: LIVE_LAUNCH_APPROVED is false.");
  return build = validateLiveBuild(JSON.parse(readFileSync(join(folder, LIVE_BUILD_FILE), "utf8")));
}
export function liveBuild(): LiveBuild {
  if (!isLive() || build === null) throw new Error("Live isolation: no live build.");
  return build;
}
export const staysAwake = (): boolean => liveBuild().features.includes("always-awake");
export const liveSecrets = (): string[] => liveBuild().features.flatMap(f => [...FEATURE_SECRETS[f]]);
