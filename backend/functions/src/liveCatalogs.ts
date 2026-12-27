// The rules and prices the game reads (v2*Catalog, v2*Rules, v2WorldConfig) are the documents this very code builds and was
// tested with. On the emulator the seed scripts write them. In the live project the first call after a deploy does, so that
// no player can meet a server without them (release checklist 3.10) and nobody has to run a script against the live project.
import { createHash } from "node:crypto";
import { DocumentData, Firestore, Timestamp } from "firebase-admin/firestore";
import * as logger from "firebase-functions/logger";
import { CommandError } from "./commands";
import { devWorldDocuments } from "./devWorld";
import { FOUNDER_CONFIG_ID } from "./founder";
import { liveBuild, LiveBuild } from "./liveBuild";
import { digest } from "./logisticsModel";
import { catalogApproval, isLive } from "./runtimeEnvironment";

const MARKER = "v2WorldConfig/live_catalogs";
/** ECONOMY_CONTRACT "Kurucu ödülü" (23 and 25 Dec decisions). The owners say only the time, when they build the deploy. */
export const FOUNDER_AMOUNT_MINOR = 1500000, FOUNDER_GOLD = 50;

/** One name for the whole set, so an instance needs a single read to know that everything is there. */
export function catalogsDigest(documents = devWorldDocuments()): string {
  return createHash("sha256").update(documents.map(({ path, data }) => `${path}:${digest(data)}`).sort().join("\n")).digest("hex");
}

/** Adds what is missing and never changes what is there: a version that exists with another content is reported and left
 * (offers already given to players are pinned to it). Returns those paths. Safe when several instances do it at once. */
export async function publishCatalogs(db: Firestore, build: Pick<LiveBuild, "founderCutoff" | "catalogs">): Promise<string[]> {
  const documents: { path: string; data: DocumentData }[] = devWorldDocuments();
  if (documents.some(({ data }) => data.approval !== catalogApproval()) || catalogsDigest(documents) !== build.catalogs) throw new Error("Live build: the catalogs are not the ones it was built with.");
  const founder = `v2WorldConfig/${FOUNDER_CONFIG_ID}`;
  const refs = [...documents.map(d => db.doc(d.path)), db.doc(founder)];
  return db.runTransaction(async tx => {
    const stored = await tx.getAll(...refs), missing = documents.filter((_, i) => !stored[i]!.exists);
    const other = documents.filter((d, i) => stored[i]!.exists && digest(stored[i]!.data()!) !== digest(d.data)).map(d => d.path);
    for (const { path, data } of missing) tx.create(db.doc(path), data);
    // Its time may be changed by the owners in the console afterwards; it is never written again from here.
    if (!stored.at(-1)!.exists) tx.create(db.doc(founder), { schemaVersion: 2, cutoffAt: Timestamp.fromMillis(Date.parse(build.founderCutoff)),
      amount: FOUNDER_AMOUNT_MINOR, gold: FOUNDER_GOLD, currency: "LGC", scale: 2 });
    if (other.length === 0) tx.set(db.doc(MARKER), { schemaVersion: 1, digest: build.catalogs, publishedAt: Timestamp.now() });
    return other;
  });
}

async function prepare(db: Firestore): Promise<void> {
  const build = liveBuild();
  try {
    if ((await db.doc(MARKER).get()).data()?.digest === build.catalogs) return;
    const other = await publishCatalogs(db, build);
    if (other.length) logger.error("live_catalog_conflict", { event: "live_catalog_conflict", paths: other });
    else logger.info("live_catalogs_ready", { event: "live_catalogs_ready" });
  } catch (error) {
    logger.error("live_catalogs_failed", { event: "live_catalogs_failed", errorName: error instanceof Error ? error.name : typeof error });
    throw new CommandError("RETRY_LATER");
  }
}

let ready: Promise<void> | null = null;
/** Before every handler. Nothing to do on the emulator; in live one read per instance, and again after a failure. */
export function readyForPlayers(db: Firestore): Promise<void> {
  if (!isLive()) return Promise.resolve();
  return ready ??= prepare(db).catch(error => { ready = null; throw error; });
}
