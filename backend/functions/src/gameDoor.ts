import { Firestore } from "firebase-admin/firestore";
import { CallableRequest, HttpsError } from "firebase-functions/v2/https";
import * as logger from "firebase-functions/logger";
import { CommandError } from "./commands";
import { validateIdentityRequest } from "./identity";
import { readyForPlayers } from "./liveCatalogs";
import { enforceRequestSize } from "./rateLimit";

/** One callable behind the door: `run` is its whole handler, size check, rate limits and all. */
type DoorCall = { run(request: CallableRequest<unknown>): unknown };
export type DoorCalls = ReadonlyMap<string, DoorCall>;
/** GAME_DOOR_CONTRACT §2: the door's own call, before anybody has signed in. */
export const WAKE = "wake";
export const SLOW_CALL_MS = 1000;

const isCallable = (value: unknown): value is DoorCall => typeof value === "function" && "run" in value && typeof value.run === "function" &&
  "__endpoint" in value && typeof value.__endpoint === "object" && value.__endpoint !== null && "callableTrigger" in value.__endpoint;

/** The callables of a module by their export names: all of them, or exactly the given ones. */
export function callsOf(module: Readonly<Record<string, unknown>>, names?: readonly string[]): DoorCalls {
  const calls = new Map<string, DoorCall>();
  for (const name of names ?? Object.keys(module)) {
    const value = Object.hasOwn(module, name) ? module[name] : undefined;
    if (isCallable(value) && name !== WAKE) calls.set(name, value);
    else if (names) throw new Error(`Game door: ${name} is missing.`);
  }
  return calls;
}

function doorRequest(data: unknown): { call: string; data: unknown } {
  if (typeof data !== "object" || data === null || Array.isArray(data) || Object.keys(data).sort().join() !== "call,data" ||
      !("call" in data) || typeof data.call !== "string" || !("data" in data)) throw new CommandError("INVALID_ARGUMENT");
  return { call: data.call, data: data.data };
}

/** Finds the call and hands it over unchanged. Its answer and its errors are its own. */
export function doorHandler(db: Firestore, calls: DoorCalls, clock: () => number = () => performance.now()) {
  let first = true;
  return async (request: CallableRequest<unknown>): Promise<unknown> => {
    enforceRequestSize(request.rawRequest);
    const { call, data } = doorRequest(request.data);
    const callable = calls.get(call);
    if (!callable && call !== WAKE) throw new HttpsError("not-found", "NOT_FOUND", { code: "NOT_FOUND", messageKey: "errors.not_found" });
    const started = clock(), cold = first;
    first = false;
    try {
      if (callable) return await callable.run({ ...request, data });
      validateIdentityRequest(data);
      await readyForPlayers(db);
      return { protocolVersion: 1, serverTime: new Date().toISOString(), result: { status: "awake" } };
    } finally {
      const ms = Math.round(clock() - started);
      // Fixed fields only, like the failures in commands.ts: never the player, the request or a path.
      if (ms >= SLOW_CALL_MS) logger.info("slow_call", { event: "slow_call", call, ms, cold });
    }
  };
}
