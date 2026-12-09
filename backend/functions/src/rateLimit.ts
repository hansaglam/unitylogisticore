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

/** COMMAND_CONTRACT "UID başına okuma hızı" (D-3): generous fixed window per trusted UID, kept in instance memory.
 * Zero Firestore operations, so a read stays as cheap as before. The count is per callable instance (each callable
 * runs in its own instance pool), so it caps a single client's burst; it is not a global quota. App Check is the
 * primary bot guard at the live launch.
 */
export const READ_RATE_LIMIT = { windowMs: 60_000, maxReads: 120, maxTrackedUids: 10_000 } as const;
export type ReadRateLimit = { readonly windowMs: number; readonly maxReads: number; readonly maxTrackedUids: number };

export class ReadRateLimiter {
  #window = -1;
  readonly #counts = new Map<string, number>();
  constructor(private readonly limit: ReadRateLimit = READ_RATE_LIMIT, private readonly clock: () => number = Date.now) {}

  /** Throws READ_RATE_LIMITED over the limit. Without a valid Auth UID it does nothing; the read rejects UNAUTHENTICATED. */
  enforce(auth: { uid: string } | undefined): void {
    let uid: string;
    try { uid = requireUid(auth); } catch { return; }
    const now = this.clock();
    if (!Number.isSafeInteger(now) || now < 0) return; // fail open: never block reads on a clock fault
    const window = Math.floor(now / this.limit.windowMs);
    if (window !== this.#window) { this.#window = window; this.#counts.clear(); }
    const count = (this.#counts.get(uid) ?? 0) + 1;
    if (!this.#counts.has(uid) && this.#counts.size >= this.limit.maxTrackedUids) return; // bounded memory: untracked, allowed
    this.#counts.set(uid, count);
    if (count > this.limit.maxReads) throw new CommandError("READ_RATE_LIMITED");
  }

  /** Test seam: tracked UIDs in the current window. */
  get trackedUids(): number { return this.#counts.size; }
}

/** D-7: whole HTTP body limit, checked at the callable boundary before the rate counter, Firestore or any validation.
 * A command's canonical data is at most 8192 bytes; 16 KiB leaves room for the {"data": ...} wrapper.
 */
export const MAX_REQUEST_BYTES = 16_384;

/** Raw body length if the framework kept it, else Content-Length; null when neither is known. */
export function requestBodyBytes(raw: { rawBody?: unknown; headers?: Record<string, unknown> } | undefined): number | null {
  if (Buffer.isBuffer(raw?.rawBody)) return raw.rawBody.length;
  const header = raw?.headers?.["content-length"];
  if (typeof header === "string" && /^\d{1,15}$/.test(header)) return Number(header);
  return null;
}

/** Over the limit: INVALID_ARGUMENT, the same code as an oversized canonical payload. Unknown size: allowed (validators still bound it). */
export function enforceRequestSize(raw: { rawBody?: unknown; headers?: Record<string, unknown> } | undefined,
  limit: number = MAX_REQUEST_BYTES): void {
  const bytes = requestBodyBytes(raw);
  if (bytes !== null && bytes > limit) throw new CommandError("INVALID_ARGUMENT");
}
