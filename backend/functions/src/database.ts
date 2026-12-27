import { initializeApp } from "firebase-admin/app";
import { Firestore, getFirestore } from "firebase-admin/firestore";
import { createLocalFirestore } from "./identity";
import { LOCAL_PROJECT } from "./localEnvironment";
import { assertRuntimeEnvironment, isLive } from "./runtimeEnvironment";

/** Starts the Admin SDK for the place this process runs in and opens its database. Called once, by callables.ts. */
export function openDatabase(): Firestore {
  assertRuntimeEnvironment();
  if (isLive()) {
    // Same reason as createLocalFirestore: nobody reads the SDK's traces.
    process.env.FIRESTORE_ENABLE_TRACING = "off";
    // The account the function runs as; the environment check refuses key files and tokens.
    initializeApp();
    return getFirestore();
  }
  // Explicit emulator-only credential: never discover ADC or a developer's cloud credentials.
  initializeApp({
    projectId: LOCAL_PROJECT,
    credential: { getAccessToken: async () => ({ access_token: "owner", expires_in: 3600 }) },
  });
  return createLocalFirestore();
}
