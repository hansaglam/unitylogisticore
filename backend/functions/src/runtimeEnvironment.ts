import { assertLocalEnvironment } from "./localEnvironment";

/** Where this process runs: on the local emulator (the default) or, after live.ts has said so once, in the one live
 * project the owner built the deploy for. Everything else is refused, a mixture of the two as well, so a live function can
 * never reach an emulator and the emulator never a live project. */
type Environment = Readonly<Record<string, string | undefined>>;

let liveProject: string | null = null;

const PROJECT_ID = /^[a-z][a-z0-9-]{4,28}[a-z0-9]$/;
/** Only the account the function runs as is used; a key file or a token in the environment is a mistake. */
const FOREIGN_CREDENTIALS = ["GOOGLE_APPLICATION_CREDENTIALS", "FIREBASE_TOKEN", "GOOGLE_OAUTH_ACCESS_TOKEN"];

/** True for a project id the live build may be made for. The demo project is the emulator's. */
export const isLiveProjectId = (project: unknown): project is string => typeof project === "string" && PROJECT_ID.test(project) && !project.startsWith("demo-");

export function assertLiveEnvironment(project: string, env: Environment): void {
  if (!isLiveProjectId(project)) throw new Error("Live isolation: not a live project id.");
  if (env.GCLOUD_PROJECT !== project) throw new Error("Live isolation: this build is for another project.");
  for (const key of ["GOOGLE_CLOUD_PROJECT", "GCP_PROJECT", "FIREBASE_PROJECT_ID"]) {
    if (env[key] !== undefined && env[key] !== project) throw new Error(`Live isolation: unexpected ${key}.`);
  }
  if (env.FIREBASE_CONFIG !== undefined) {
    let config: unknown;
    try { config = JSON.parse(env.FIREBASE_CONFIG); } catch { throw new Error("Live isolation: FIREBASE_CONFIG must be inline JSON."); }
    if (typeof config !== "object" || config === null || !("projectId" in config) || config.projectId !== project) {
      throw new Error("Live isolation: unexpected FIREBASE_CONFIG project.");
    }
  }
  for (const key of FOREIGN_CREDENTIALS) if (env[key]) throw new Error(`Live isolation: ${key} must be unset.`);
  if (env.FUNCTIONS_EMULATOR !== undefined || Object.keys(env).some(key => key.endsWith("_EMULATOR_HOST") && env[key])) {
    throw new Error("Live isolation: emulator settings are not allowed.");
  }
}

/** Called once, by the live entry point only, before any other module is loaded. There is no way back. */
export function enterLive(project: string, env: Environment = process.env): void {
  assertLiveEnvironment(project, env);
  if (liveProject !== null && liveProject !== project) throw new Error("Live isolation: already in another project.");
  liveProject = project;
}

export const isLive = (): boolean => liveProject !== null;

/** Every handler's first line. On the emulator these are exactly the rules of assertLocalEnvironment. */
export function assertRuntimeEnvironment(env: Environment = process.env): void {
  if (liveProject === null) assertLocalEnvironment(env, true);
  else assertLiveEnvironment(liveProject, env);
}

export type CatalogApproval = "synthetic_emulator_only" | "owner_approved_v2_0";
/** The mark every catalog document carries. The emulator refuses the live ones and live refuses the emulator's. */
export const catalogApproval = (): CatalogApproval => liveProject === null ? "synthetic_emulator_only" : "owner_approved_v2_0";
