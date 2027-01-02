import { createHash } from "node:crypto";
import { FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { HttpsError, FunctionsErrorCode } from "firebase-functions/v2/https";
import * as logger from "firebase-functions/logger";
import { requireUid } from "./identity";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";

const errors = {
  BANK_RATE_LIMITED: "resource-exhausted", BANK_QUOTE_STALE: "failed-precondition", BANK_ACTIVE_LOAN: "failed-precondition",
  BANK_LOAN_NOT_ACTIVE: "failed-precondition", BANK_NO_CAPACITY: "failed-precondition",
  UNAUTHENTICATED: "unauthenticated", INVALID_ARGUMENT: "invalid-argument",
  // CITY_UNLOCK_CONTRACT §6b (Ş4).
  CITY_NOT_FOUND: "failed-precondition", CITY_ALREADY_OPEN: "already-exists", HEADQUARTERS_REQUIRED: "failed-precondition",
  LEVEL_TOO_LOW: "failed-precondition", HEADQUARTERS_ALREADY_SELECTED: "already-exists",
  UNSUPPORTED_PROTOCOL: "failed-precondition", IDEMPOTENCY_CONFLICT: "already-exists",
  PERMISSION_DENIED: "permission-denied", FAILED_PRECONDITION: "failed-precondition",
  RETRY_LATER: "unavailable", INTERNAL: "internal",
  COMPANY_EXISTS: "already-exists", COMPANY_STATE_INVALID: "failed-precondition",
  MIGRATION_REQUIRED: "failed-precondition",
  // COMPANY_CONTRACT "Şirket adı kuralları" (22 Aralık): createCompany name rejections the client localizes.
  COMPANY_NAME_TOO_SHORT: "invalid-argument", COMPANY_NAME_TOO_LONG: "invalid-argument",
  COMPANY_NAME_INVALID_CHARACTERS: "invalid-argument", COMPANY_NAME_BLOCKED: "invalid-argument",
  // COMPANY_CONTRACT "renameCompany" (2 Jan 2027).
  COMPANY_NAME_UNCHANGED: "failed-precondition",
  // FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027).
  TEAM_GIFT_TAKEN: "already-exists", TEAM_GIFT_LOCKED: "failed-precondition", TEAM_GIFT_FLEET_FULL: "failed-precondition",
  DELIVERY_STATE_INVALID: "failed-precondition", DELIVERY_NOT_ARRIVED: "failed-precondition",
  OFFER_CONSUMED: "failed-precondition", OFFER_NOT_ACTIVE: "failed-precondition", ACQUISITION_INELIGIBLE: "failed-precondition",
  STARTER_FLEET_PENDING: "failed-precondition", ACQUISITION_LEVEL_REQUIRED: "failed-precondition",
  WAREHOUSE_UPGRADE_INVALID: "failed-precondition", ACQUISITION_TARGET_EXISTS: "already-exists", INSUFFICIENT_FUNDS: "failed-precondition",
  OFFER_EXPIRED: "failed-precondition", CONTRACT_NOT_OFFERED: "failed-precondition",
  // CONTRACT_CONTRACT "Her tır işe çıkabilir" (23 Dec).
  NO_AVAILABLE_TRUCK: "failed-precondition", NO_AVAILABLE_DRIVER: "failed-precondition", EQUIPMENT_BUSY: "failed-precondition",
  CONTRACT_INELIGIBLE: "failed-precondition", CONTRACT_QUOTA_REACHED: "resource-exhausted",
  FACILITY_NOT_READY: "failed-precondition", FACILITY_LOCKED: "failed-precondition", FACILITY_LIMIT_REACHED: "resource-exhausted",
  FACILITY_PLACEMENT_INVALID: "failed-precondition", FACILITY_CELL_OCCUPIED: "failed-precondition", FACILITY_QUEUE_BUSY: "failed-precondition",
  FACILITY_STALE: "failed-precondition", CONSTRUCTION_NOT_ACTIVE: "failed-precondition", CONSTRUCTION_NOT_FINISHED: "failed-precondition",
  OFFLINE_EARNINGS_NOT_READY: "failed-precondition", OFFLINE_EARNINGS_STALE: "failed-precondition",
  AD_VERIFICATION_UNAVAILABLE: "failed-precondition", AD_REFUND_LIMIT_REACHED: "resource-exhausted",
  // AD_REWARD_CONTRACT §4, §5 (29 Dec); unlockCity with an ad number uses the last two.
  AD_REWARD_LIMIT_REACHED: "resource-exhausted", AD_REWARD_NOT_AVAILABLE: "failed-precondition", AD_REWARD_NOT_FOUND: "failed-precondition",
  AD_REWARD_PENDING: "failed-precondition",
  STAFF_NOT_READY: "failed-precondition", STAFF_STALE: "failed-precondition", STAFF_LOCKED: "failed-precondition",
  STAFF_LIMIT_REACHED: "resource-exhausted", STAFF_NOT_FOUND: "failed-precondition",
  DAILY_QUESTS_NOT_READY: "failed-precondition", QUEST_NOT_COMPLETE: "failed-precondition", QUEST_ALREADY_CLAIMED: "failed-precondition",
  QUEST_EXPIRED: "failed-precondition", LOGIN_REWARD_CLAIMED: "failed-precondition",
  COMMAND_RATE_LIMITED: "resource-exhausted", READ_RATE_LIMITED: "resource-exhausted",
  ROUTE_NOT_AVAILABLE: "failed-precondition", REROUTE_LIMIT_REACHED: "resource-exhausted",
  // STORE_PURCHASE_CONTRACT §4 (25 Dec), claimStorePurchase only.
  STORE_UNAVAILABLE: "unavailable", STORE_EVIDENCE_INVALID: "invalid-argument", STORE_PURCHASE_PENDING: "failed-precondition",
  STORE_PURCHASE_REFUNDED: "failed-precondition", STORE_PACK_ALREADY_OWNED: "already-exists", STORE_RESTORE_LIMIT: "resource-exhausted",
  STORE_PURCHASE_USED: "already-exists",
  // CITY_UNLOCK_CONTRACT §6b (25 Dec), unlockCity with payWith "gold" only.
  INSUFFICIENT_GOLD: "failed-precondition",
  // FACILITY_MOMENTS_CONTRACT §4; ROAD_MOMENTS_CONTRACT §4 uses the first two.
  MOMENT_NOT_ACTIVE: "failed-precondition", MOMENT_ALREADY_RESOLVED: "already-exists", MOMENT_DAILY_LIMIT: "resource-exhausted",
} as const satisfies Record<string, FunctionsErrorCode>;
export type CommandErrorCode = keyof typeof errors;

/** Only fixed public codes/keys; never forward database errors or arbitrary domain text. */
export class CommandError extends HttpsError {
  constructor(code: CommandErrorCode) {
    super(errors[code], code, { code, messageKey: `errors.${code.toLowerCase()}` });
  }
}

export type Json = null | boolean | number | string | Json[] | { [key: string]: Json };
export const MAX_COMMAND_BYTES = 8192;
export const MAX_RESULT_BYTES = 8192;
/** COMMAND_CONTRACT "Receipt saklama süresi": receipts carry expiresAt = commit time + 30 days for a Firestore TTL policy
 * on the collection group `commands` (set up at the live launch, never by code). Idempotent replay is guaranteed for this period.
 */
export const RECEIPT_RETENTION_MS = 30 * 24 * 60 * 60 * 1000;

/** Canonical JSON: sorted object keys, ordered arrays, finite numbers, bounded depth/size.
 * No Dates, undefined, class instances, prototype keys, getters or cyclic structures.
 */
export function canonicalJson(value: unknown, limit = MAX_COMMAND_BYTES): string {
  let nodes = 0;
  function normalize(input: unknown, depth: number): Json {
    if (++nodes > 2048 || depth > 12) throw new CommandError("INVALID_ARGUMENT");
    if (input === null || typeof input === "boolean") return input;
    if (typeof input === "string") {
      if (Buffer.byteLength(input, "utf8") > limit) throw new CommandError("INVALID_ARGUMENT");
      return input;
    }
    if (typeof input === "number" && Number.isFinite(input)) return Object.is(input, -0) ? 0 : input;
    if (Array.isArray(input)) {
      if (input.length > 2048) throw new CommandError("INVALID_ARGUMENT");
      return Array.from(input, item => normalize(item, depth + 1));
    }
    if (typeof input !== "object" || input === null || Object.getPrototypeOf(input) !== Object.prototype) {
      throw new CommandError("INVALID_ARGUMENT");
    }
    const out: { [key: string]: Json } = {};
    for (const key of Object.keys(input).sort()) {
      const descriptor = Object.getOwnPropertyDescriptor(input, key)!;
      if (["__proto__", "constructor", "prototype"].includes(key) || !('value' in descriptor)) {
        throw new CommandError("INVALID_ARGUMENT");
      }
      out[key] = normalize(descriptor.value, depth + 1);
    }
    return out;
  }
  const encoded = JSON.stringify(normalize(value, 0));
  if (Buffer.byteLength(encoded, "utf8") > limit) throw new CommandError("INVALID_ARGUMENT");
  return encoded;
}

export function parseCommandRequest(data: unknown): { idempotencyKey: string; payload: unknown } {
  canonicalJson(data);
  if (typeof data !== "object" || data === null || Array.isArray(data) ||
      Object.keys(data).sort().join(",") !== "idempotencyKey,payload,protocolVersion") {
    throw new CommandError("INVALID_ARGUMENT");
  }
  const request = data as Record<string, unknown>;
  if (request.protocolVersion !== 1) throw new CommandError("UNSUPPORTED_PROTOCOL");
  if (typeof request.idempotencyKey !== "string" || !/^[A-Za-z0-9_-]{1,128}$/.test(request.idempotencyKey) ||
      /^__.*__$/.test(request.idempotencyKey)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  if (typeof request.payload !== "object" || request.payload === null || Array.isArray(request.payload)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { idempotencyKey: request.idempotencyKey, payload: request.payload };
}

export function requestFingerprint(command: string, companyId: string | null, payload: Json): string {
  return createHash("sha256").update(canonicalJson({ command, protocolVersion: 1, companyId, payload }, 16384)).digest("hex");
}

export interface CommandDefinition<P extends Json> {
  /** Server-selected identity; never taken from request.data. Keep semantics stable for stored receipts. */
  name: string;
  validate(payload: unknown): P;
  /** Optional canonical scope resolution. Read-only, transaction-bound, no external side effects. */
  resolveCompany?(transaction: Transaction, uid: string, payload: P): Promise<string>;
  /** Reads/ownership/preconditions first, then writes. May run repeatedly. No network side effects.
   * Must not write/delete receipts or modify another UID's state. Result must be safe public JSON.
   */
  apply(transaction: Transaction, uid: string, payload: P, companyId: string | null): Promise<Json>;
}

function responseFromReceipt(data: FirebaseFirestore.DocumentData | undefined, hash: string, command: string, scope: string | null) {
  if (!data || data.receiptSchemaVersion !== 1 || data.protocolVersion !== 1 ||
      typeof data.requestFingerprint !== "string" || !/^[a-f0-9]{64}$/.test(data.requestFingerprint) ||
      typeof data.command !== "string" || !(data.committedAt instanceof Timestamp)) {
    throw new CommandError("FAILED_PRECONDITION");
  }
  if (data.requestFingerprint !== hash || data.command !== command || data.companyId !== scope) {
    throw new CommandError("IDEMPOTENCY_CONFLICT");
  }
  let result: Json;
  try { result = JSON.parse(canonicalJson(data.result, MAX_RESULT_BYTES)) as Json; }
  catch { throw new CommandError("FAILED_PRECONDITION"); }
  return { protocolVersion: 1, serverTime: data.committedAt.toDate().toISOString(), result };
}

/** Internal only. No generic callable or production bootstrap is exported. */
export async function executeCommand<P extends Json>(
  db: Firestore, auth: { uid: string } | undefined, data: unknown, definition: CommandDefinition<P>,
) {
  assertRuntimeEnvironment();
  let uid: string;
  try { uid = requireUid(auth); } catch { throw new CommandError("UNAUTHENTICATED"); }
  const request = parseCommandRequest(data);
  try {
    if (!/^[A-Za-z][A-Za-z0-9]{0,63}$/.test(definition.name)) throw new CommandError("INTERNAL");
    const payload = JSON.parse(canonicalJson(definition.validate(request.payload))) as P;
    const ref = db.collection("v2Players").doc(uid).collection("commands").doc(request.idempotencyKey);
    const execution = await db.runTransaction(async transaction => {
      const existing = await transaction.get(ref);
      const scope = definition.resolveCompany ? await definition.resolveCompany(transaction, uid, payload) : null;
      if (scope !== null && (typeof scope !== "string" || !/^[A-Za-z0-9_-]{1,128}$/.test(scope))) {
        throw new CommandError("FAILED_PRECONDITION");
      }
      const hash = requestFingerprint(definition.name, scope, payload);
      if (existing.exists) return { response: responseFromReceipt(existing.data(), hash, definition.name, scope), hash, scope };
      const result = await definition.apply(transaction, uid, payload, scope);
      let bounded: Json;
      try { bounded = JSON.parse(canonicalJson(result, MAX_RESULT_BYTES)) as Json; }
      catch { throw new CommandError("INTERNAL"); }
      transaction.create(ref, {
        receiptSchemaVersion: 1, command: definition.name, protocolVersion: 1,
        requestFingerprint: hash, companyId: scope, result: bounded, committedAt: FieldValue.serverTimestamp(),
        expiresAt: Timestamp.fromMillis(Date.now() + RECEIPT_RETENTION_MS),
      });
      return { response: null, hash, scope };
    });
    // The server timestamp is resolved only after commit. Failure here is safe to retry with the same key.
    if (execution.response) return execution.response;
    return responseFromReceipt((await ref.get()).data(), execution.hash, definition.name, execution.scope);
  } catch (error) {
    if (error instanceof CommandError) throw error;
    // Existing ownership primitives use native callable errors. Normalize without leaking details.
    if (error instanceof HttpsError) {
      if (error.code === "permission-denied") throw new CommandError("PERMISSION_DENIED");
      if (error.code === "not-found" || error.code === "failed-precondition") throw new CommandError("FAILED_PRECONDITION");
    }
    throw unexpectedCommandError(error, definition.name);
  }
}

/** Only recognized transient transport codes are retryable; unexpected failures stay INTERNAL.
 * An INTERNAL failure is logged with fixed fields only: never the UID, token, payload, document path or raw message.
 */
export function unexpectedCommandError(error: unknown, command: string): CommandError {
  const code = typeof error === "object" && error !== null && "code" in error ? error.code : undefined;
  if ([4, 10, 14, "deadline-exceeded", "aborted", "unavailable"].includes(code as number | string)) {
    return new CommandError("RETRY_LATER");
  }
  logInternalFailure("command_internal_failure", "command", command, error);
  return new CommandError("INTERNAL");
}

/** D-6: a read handler's unexpected failure. Behavior is unchanged (always INTERNAL, no RETRY_LATER mapping);
 * it is only logged, with the same fixed redacted fields as commands.
 */
export function unexpectedReadError(error: unknown, read: string): CommandError {
  logInternalFailure("read_internal_failure", "read", read, error);
  return new CommandError("INTERNAL");
}

const SAFE_NAME = /^[A-Za-z][A-Za-z0-9]{0,63}$/;
/** Fixed fields only: event, the server-chosen operation name, the error class name and a numeric gRPC code. */
function logInternalFailure(event: "command_internal_failure" | "read_internal_failure", field: "command" | "read",
  name: string, error: unknown): void {
  const code = typeof error === "object" && error !== null && "code" in error ? error.code : undefined;
  logger.error(event, {
    event,
    [field]: SAFE_NAME.test(name) ? name : "invalid",
    errorName: error instanceof Error && SAFE_NAME.test(error.name) ? error.name : typeof error,
    grpcCode: typeof code === "number" && Number.isSafeInteger(code) ? code : null,
  });
}
