// The local emulator's entry point: every callable, and nothing else but the emulator. The live project's is live.ts.
import { assertLocalEnvironment } from "./localEnvironment";

// Fail before exporting a function or initializing any SDK outside the local environment.
assertLocalEnvironment(process.env, true);

export * from "./callables";
