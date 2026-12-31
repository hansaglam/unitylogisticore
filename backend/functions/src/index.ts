// The local emulator's entry point: every callable, and nothing else but the emulator. The live project's is live.ts.
import { assertLocalEnvironment } from "./localEnvironment";

// Fail before exporting a function or initializing any SDK outside the local environment.
assertLocalEnvironment(process.env, true);

export * from "./callables";
import callables = require("./callables");
import { callsOf } from "./gameDoor";

/** GAME_DOOR_CONTRACT: what the game itself calls, here and in the live project; the callables above stay for the tests and tools. */
export const game = callables.openDoor(callsOf(callables));
