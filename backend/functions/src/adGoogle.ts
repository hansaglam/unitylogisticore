// AD_REWARD_CONTRACT §7: AdMob's public keys. Source: developers.google.com/admob/android/ssv ("Fetch AdMob key server"): the keys
// change, and a copy may be kept for 24 hours at most.
import type { AdGateway } from "./adGateway";
import { fields, StoreDeps, STORE_TIMEOUT_MS } from "./storeReal";

export const AD_KEYS_URL = "https://www.gstatic.com/admob/reward/verifier-keys.json";
const KEEP_MS = 24 * 60 * 60 * 1000;
/** A number we do not know may be a new key or somebody's invention: asked about at most once in this time. */
const ASK_AGAIN_MS = 60 * 1000;

export function googleAds(units: readonly string[], deps: StoreDeps): AdGateway {
  let kept: { keys: ReadonlyMap<string, string>; at: number } | null = null, asking: Promise<ReadonlyMap<string, string>> | null = null;
  const ask = async () => {
    const at = deps.now(), response = await deps.fetch(AD_KEYS_URL, { redirect: "error", signal: AbortSignal.timeout(deps.timeoutMs ?? STORE_TIMEOUT_MS) });
    const list = response.status === 200 ? fields(JSON.parse(await response.text()))?.keys : undefined;
    if (!Array.isArray(list)) throw new Error("No ad keys.");
    const keys = new Map<string, string>();
    for (const row of list.map(fields)) if (Number.isSafeInteger(row?.keyId) && typeof row?.pem === "string") keys.set(String(row.keyId), row.pem);
    if (keys.size === 0) throw new Error("No ad keys.");
    kept = { keys, at };
    return keys;
  };
  return { units, async key(keyId) {
    const age = kept ? deps.now() - kept.at : Infinity;
    if (kept && age < KEEP_MS && (kept.keys.has(keyId) || age < ASK_AGAIN_MS)) return kept.keys.get(keyId) ?? null;
    return (await (asking ??= ask().finally(() => { asking = null; }))).get(keyId) ?? null;
  } };
}
