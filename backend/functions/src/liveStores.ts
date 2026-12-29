import type { LiveBuild } from "./liveBuild";
import { openLiveAds } from "./adGateway";
import { googleAds } from "./adGoogle";
import { appleStore } from "./storeApple";
import { openLiveStores } from "./storeGateway";
import { googleStore, metadataAccessToken } from "./storeGoogle";
import { realStores, StoreDeps } from "./storeReal";

/** The game's id in both stores (ProjectSettings, both platforms). */
export const APP_ID = "com.ethemsincar.logisticore";

/** STORE_PURCHASE_CONTRACT §6: puts the real stores this build switched on behind the gateway; the others stay closed. */
export function openStoresOf({ features }: Pick<LiveBuild, "features">, env: Readonly<Record<string, string | undefined>> = process.env,
  deps: StoreDeps = { fetch: globalThis.fetch, now: Date.now }): void {
  openLiveStores(realStores({
    apple: features.includes("apple-store") ? appleStore({ bundleId: APP_ID, issuerId: env.APPLE_IAP_ISSUER_ID ?? "", keyId: env.APPLE_IAP_KEY_ID ?? "",
      privateKey: env.APPLE_IAP_PRIVATE_KEY ?? "" }, deps) : null,
    google: features.includes("google-store") ? googleStore({ packageName: APP_ID }, { ...deps, accessToken: metadataAccessToken(deps) }) : null,
  }));
}

/** AD_REWARD_CONTRACT §10: puts AdMob's keys and the game's own ad units behind the gateway when this build switched ads on. */
export function openAdsOf({ features, adUnits }: Pick<LiveBuild, "features" | "adUnits">, deps: StoreDeps = { fetch: globalThis.fetch, now: Date.now }): void {
  if (features.includes("rewarded-ads")) openLiveAds(googleAds(adUnits, deps));
}
