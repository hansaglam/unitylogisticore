import { createHash } from "node:crypto";
import { DocumentData, DocumentReference, FieldValue, Firestore } from "firebase-admin/firestore";
import { HttpsError } from "firebase-functions/v2/https";
import { CommandError, unexpectedCommandError } from "./commands";
import { assertIdentityRecord, requireUid } from "./identity";
import { assertLocalEnvironment } from "./localEnvironment";

/** PUSH_TOKEN_CONTRACT §3: at most this many device tokens per user; the oldest goes first. */
export const MAX_PUSH_TOKENS = 10;
export const PUSH_PLATFORMS = Object.freeze(["ios", "android"]);
/** FCM registration token alphabet and bounds (§1). */
const TOKEN = /^[A-Za-z0-9_:-]{32,4096}$/;
const TOKEN_ID = /^[0-9a-f]{64}$/;

/** Document id of a token: sha256 hex, so the token itself never becomes a path. */
export function pushTokenId(token: string): string {
  return createHash("sha256").update(token, "utf8").digest("hex");
}

function exactKeys(data: unknown, keys: string): data is Record<string, unknown> {
  return typeof data === "object" && data !== null && !Array.isArray(data) && Object.keys(data).sort().join(",") === keys;
}
function tokenOf(value: unknown): string {
  if (typeof value !== "string" || !TOKEN.test(value)) throw new CommandError("INVALID_ARGUMENT");
  return value;
}

export function validateRegisterPushTokenRequest(data: unknown): { token: string; platform: string } {
  if (!exactKeys(data, "platform,protocolVersion,token") || data.protocolVersion !== 1 ||
      typeof data.platform !== "string" || !PUSH_PLATFORMS.includes(data.platform)) throw new CommandError("INVALID_ARGUMENT");
  return { token: tokenOf(data.token), platform: data.platform };
}

export function validateClearPushTokenRequest(data: unknown): { token: string } {
  if (!exactKeys(data, "protocolVersion,token") || data.protocolVersion !== 1) throw new CommandError("INVALID_ARGUMENT");
  return { token: tokenOf(data.token) };
}

/**
 * The token ids a `v2Players/{uid}/push/devices` document lists. Strict for the caller's own list (a malformed list is
 * FAILED_PRECONDITION, never repaired); tolerant for another user's list or account deletion (well-formed ids only).
 */
export function pushTokenIdsOf(data: DocumentData | undefined, strict: boolean): string[] {
  if (data === undefined) return [];
  const ids = data.tokenIds;
  const valid = Array.isArray(ids) ? ids.filter((id: unknown): id is string => typeof id === "string" && TOKEN_ID.test(id)) : [];
  if (strict && (data.schemaVersion !== 1 || !Array.isArray(ids) || valid.length !== ids.length ||
      new Set(valid).size !== valid.length || valid.length > MAX_PUSH_TOKENS)) throw new CommandError("FAILED_PRECONDITION");
  return [...new Set(valid)];
}

function refs(db: Firestore, uid: string) {
  const player = db.collection("v2Players").doc(uid);
  return { player, devices: player.collection("push").doc("devices") };
}
const tokenRef = (db: Firestore, id: string) => db.collection("v2PushTokens").doc(id);

function requireUidAsCommand(auth: { uid: string } | undefined): string {
  try { return requireUid(auth); } catch { throw new CommandError("UNAUTHENTICATED"); }
}

/** registerMyPushToken (PUSH_TOKEN_CONTRACT §1, §3). One transaction, fixed paths, no query. */
export async function registerMyPushTokenCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUidAsCommand(auth);
  const { token, platform } = validateRegisterPushTokenRequest(data);
  const id = pushTokenId(token);
  const own = refs(db, uid), ref = tokenRef(db, id);
  try {
    await db.runTransaction(async tx => {
      const [player, devices, existing] = await tx.getAll(own.player, own.devices, ref);
      assertIdentityRecord(player!.data(), uid);
      const ids = pushTokenIdsOf(devices!.data(), true);
      const owner = existing!.exists ? existing!.data()!.uid : null;
      // Same device, other account: the previous owner stops getting this device's notifications.
      let foreign: { ref: DocumentReference; ids: string[] } | null = null;
      if (typeof owner === "string" && owner !== uid && owner.length > 0 && !owner.includes("/")) {
        const foreignRef = refs(db, owner).devices;
        const foreignIds = pushTokenIdsOf((await tx.get(foreignRef)).data(), false);
        if (foreignIds.includes(id)) foreign = { ref: foreignRef, ids: foreignIds.filter(x => x !== id) };
      }
      const next = [...ids.filter(x => x !== id), id];
      const dropped = next.length > MAX_PUSH_TOKENS ? next.splice(0, next.length - MAX_PUSH_TOKENS) : [];
      const droppedDocs = dropped.length ? await tx.getAll(...dropped.map(x => tokenRef(db, x))) : [];
      const now = FieldValue.serverTimestamp();
      if (foreign) tx.set(foreign.ref, { schemaVersion: 1, tokenIds: foreign.ids, updatedAt: now });
      droppedDocs.forEach((doc, i) => { if (doc.exists && doc.data()?.uid === uid) tx.delete(tokenRef(db, dropped[i]!)); });
      tx.set(ref, { schemaVersion: 1, uid, token, platform,
        createdAt: owner === uid && existing!.data()?.createdAt ? existing!.data()!.createdAt : now, updatedAt: now });
      tx.set(own.devices, { schemaVersion: 1, tokenIds: next, updatedAt: now });
    });
  } catch (error) {
    if (error instanceof HttpsError) throw error;
    throw unexpectedCommandError(error, "registerMyPushToken");
  }
  return { protocolVersion: 1, serverTime: new Date().toISOString(), result: { registered: true } };
}

/** clearMyPushToken (PUSH_TOKEN_CONTRACT §2): removes the token only when it is this user's; always cleared:true. */
export async function clearMyPushTokenCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  assertLocalEnvironment(process.env, true);
  const uid = requireUidAsCommand(auth);
  const { token } = validateClearPushTokenRequest(data);
  const id = pushTokenId(token);
  const own = refs(db, uid), ref = tokenRef(db, id);
  try {
    await db.runTransaction(async tx => {
      const [player, devices, existing] = await tx.getAll(own.player, own.devices, ref);
      assertIdentityRecord(player!.data(), uid);
      const ids = pushTokenIdsOf(devices!.data(), true);
      if (existing!.exists && existing!.data()?.uid === uid) tx.delete(ref);
      if (ids.includes(id)) tx.set(own.devices, { schemaVersion: 1, tokenIds: ids.filter(x => x !== id), updatedAt: FieldValue.serverTimestamp() });
    });
  } catch (error) {
    if (error instanceof HttpsError) throw error;
    throw unexpectedCommandError(error, "clearMyPushToken");
  }
  return { protocolVersion: 1, serverTime: new Date().toISOString(), result: { cleared: true } };
}
