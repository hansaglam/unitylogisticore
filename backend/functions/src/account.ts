import { Firestore } from "firebase-admin/firestore";
import { getAuth } from "firebase-admin/auth";
import * as logger from "firebase-functions/logger";
import { CommandError, unexpectedCommandError } from "./commands";
import { companyIdForUid } from "./company";
import { requireUid } from "./identity";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import { pushTokenIdsOf } from "./pushTokens";
import { adRewardIdsOf } from "./adRewardsState";

/** ACCOUNT_CONTRACT: the exact confirmation word the request must carry (guards against an accidental call). */
export const DELETE_CONFIRMATION = "DELETE_MY_ACCOUNT";

/** Identity status while a deletion runs: assertIdentityRecord requires "active", so every command and read
 * that goes through the identity check fails from this point on, and a transaction already in flight that read
 * the player document conflicts and retries into that failure. */
export const DELETING_STATUS = "deleting";

export type DeleteAuthUser = (uid: string) => Promise<void>;

/** Admin SDK deletion. A user that is already gone counts as deleted (idempotent). */
export const deleteAuthUser: DeleteAuthUser = async uid => {
  try {
    await getAuth().deleteUser(uid);
  } catch (error) {
    const code = typeof error === "object" && error !== null && "code" in error ? error.code : undefined;
    if (code === "auth/user-not-found") return;
    throw error;
  }
};

export function validateDeleteRequest(data: unknown): void {
  if (typeof data !== "object" || data === null || Array.isArray(data) ||
      Object.keys(data).sort().join(",") !== "confirmation,protocolVersion" ||
      !("protocolVersion" in data) || data.protocolVersion !== 1 ||
      !("confirmation" in data) || data.confirmation !== DELETE_CONFIRMATION) {
    throw new CommandError("INVALID_ARGUMENT");
  }
}

/** The documents a player owns, each deleted with all its subcollections. Fixed paths from the trusted UID only.
 * v2Companies/{co_sha256(uid)}: company, state (finance, progression, score), assets, contracts, deliveries, facility,
 *   staff, warehouses, dailyQuests, ledger, claims, settlementJournals, scoreLedger, scoreWeeks, bank, loans, …
 * v2Players/{uid}: identity, commands (receipts), rateLimits, push (the user's push token list).
 * v2PushTokens/{tokenId} rows the list names are deleted first, in the "deleting" transaction (PUSH_TOKEN_CONTRACT §5), and so are the
 *   v2AdRewards/{adRewardId} rows the company still holds (AD_REWARD_CONTRACT §8).
 * users/{uid} and v2MigrationRecords/{uid}: the old game's record and its migration marker, if any.
 * Shared catalogs (v2WorldConfig, v2*Catalog, …) hold no player data and are not touched. */
export function ownedDocumentPaths(uid: string): string[] {
  const id = requireUid({ uid });
  return [`v2Companies/${companyIdForUid(id)}`, `users/${id}`, `v2MigrationRecords/${id}`, `v2Players/${id}`];
}

/** deleteMyAccount (ACCOUNT_CONTRACT). Identity only from the trusted Auth context. Idempotent: every step tolerates
 * data that is already gone, so a second call after a partial failure finishes the job. Never retried automatically
 * by the client. Order: mark deleting → delete the player's trees (player document last) → delete the Auth user. */
export async function deleteMyAccountCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown,
  removeAuthUser: DeleteAuthUser = deleteAuthUser) {
  assertRuntimeEnvironment();
  const uid = requireUidAsCommand(auth);
  validateDeleteRequest(data);
  const playerRef = db.collection("v2Players").doc(uid);
  try {
    await db.runTransaction(async tx => {
      const player = await tx.get(playerRef);
      // PUSH_TOKEN_CONTRACT §5: the device tokens this user still owns go with the account.
      const devices = await tx.get(db.doc(`v2Players/${uid}/push/devices`));
      const tokenRefs = pushTokenIdsOf(devices.exists ? devices.data() : undefined, false).map(id => db.collection("v2PushTokens").doc(id));
      const tokens = await Promise.all(tokenRefs.map(ref => tx.get(ref)));
      const ads = await tx.get(db.doc(`v2Companies/${companyIdForUid(uid)}/state/adRewards`));
      if (player.exists) tx.update(playerRef, { identityStatus: DELETING_STATUS });
      tokens.forEach((token, i) => { if (token.exists && token.data()?.uid === uid) tx.delete(tokenRefs[i]!); });
      for (const id of adRewardIdsOf(ads.exists ? ads.data() : undefined)) tx.delete(db.collection("v2AdRewards").doc(id));
    });
    for (const path of ownedDocumentPaths(uid)) await db.recursiveDelete(db.doc(path));
  } catch (error) {
    throw unexpectedCommandError(error, "deleteMyAccount");
  }
  try {
    await removeAuthUser(uid);
  } catch (error) {
    // The game data is already gone; the player may try again by hand to remove the sign-in record.
    logger.error("account_auth_delete_failed", { event: "account_auth_delete_failed",
      errorClass: error instanceof Error ? error.constructor.name : typeof error });
    throw new CommandError("RETRY_LATER");
  }
  logger.info("account_deleted", { event: "account_deleted" });
  return { protocolVersion: 1, serverTime: new Date().toISOString(), result: { deleted: true } };
}

function requireUidAsCommand(auth: { uid: string } | undefined): string {
  try { return requireUid(auth); } catch { throw new CommandError("UNAUTHENTICATED"); }
}
