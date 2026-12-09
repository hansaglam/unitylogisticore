import { DocumentReference, FieldValue, Firestore, Timestamp } from "firebase-admin/firestore";
import { CommandError, unexpectedCommandError } from "./commands";
import { requireUid } from "./identity";
import { assertLocalEnvironment } from "./localEnvironment";

/** COMMAND_CONTRACT "UID başına komut hızı": fixed window per trusted UID, commands only (reads are not counted). */
export const COMMAND_RATE_LIMIT = { windowMs: 60_000, maxCommands: 60 } as const;
export type CommandRateLimit = { readonly windowMs: number; readonly maxCommands: number };

export function commandRateRef(db: Firestore, uid: string, windowIndex: number): DocumentReference {
  return db.collection("v2Players").doc(uid).collection("rateLimits").doc(`commands_${windowIndex}`);
}

/** Callable boundary, before the command runs. Atomic increment outside any transaction:
 * it adds no contention to the command transaction. Over the limit the command is not executed (no writes, no receipt).
 * Without a valid Auth UID it does nothing; the command itself then rejects with UNAUTHENTICATED.
 */
export async function enforceCommandRate(db: Firestore, auth: { uid: string } | undefined,
  clock: () => number = Date.now, limit: CommandRateLimit = COMMAND_RATE_LIMIT): Promise<void> {
  assertLocalEnvironment(process.env, true);
  let uid: string;
  try { uid = requireUid(auth); } catch { return; }
  const now = clock();
  if (!Number.isSafeInteger(now) || now < 0 || !Number.isSafeInteger(limit.windowMs) || limit.windowMs < 1 ||
      !Number.isSafeInteger(limit.maxCommands) || limit.maxCommands < 1) throw new CommandError("INTERNAL");
  const window = Math.floor(now / limit.windowMs), ref = commandRateRef(db, uid, window);
  let count: unknown;
  try {
    await ref.set({
      schemaVersion: 1, count: FieldValue.increment(1),
      windowStartsAt: Timestamp.fromMillis(window * limit.windowMs),
      // Reserved for a Firestore TTL policy at the live launch.
      expiresAt: Timestamp.fromMillis((window + 2) * limit.windowMs),
    }, { merge: true });
    count = (await ref.get()).data()?.count;
  } catch (error) {
    throw unexpectedCommandError(error, "commandRateLimit");
  }
  if (typeof count !== "number" || !Number.isSafeInteger(count) || count < 1) throw new CommandError("INTERNAL");
  if (count > limit.maxCommands) throw new CommandError("COMMAND_RATE_LIMITED");
}
