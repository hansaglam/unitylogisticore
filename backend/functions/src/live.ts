// The live project's entry point (PRODUCTION_ENTRYPOINT_PLAN). It is the "main" of the folder scripts/build-live.mjs makes and of
// nothing else; the emulator never loads it. The order matters: first the approval and the build's own file, then the
// environment, and only then the module that opens the database.
import { liveExports } from "./liveCallables";
import { loadLiveBuild } from "./liveBuild";
import { enterLive } from "./runtimeEnvironment";

const build = loadLiveBuild(__dirname);
enterLive(build.project);

import callables = require("./callables");
import stores = require("./liveStores");

stores.openStoresOf(build);
stores.openAdsOf(build);
for (const name of liveExports(build.features)) {
  const callable = (callables as Readonly<Record<string, unknown>>)[name];
  if (typeof callable !== "function") throw new Error(`Live build: ${name} is missing.`);
  exports[name] = callable;
}
