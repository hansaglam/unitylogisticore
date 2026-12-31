// The live project's entry point (PRODUCTION_ENTRYPOINT_PLAN). It is the "main" of the folder scripts/build-live.mjs makes and of
// nothing else; the emulator never loads it. The order matters: first the approval and the build's own file, then the
// environment, and only then the module that opens the database.
import { AD_CALLBACK, LIVE_DOOR, liveCalls, liveFunctions } from "./liveCallables";
import { loadLiveBuild } from "./liveBuild";
import { enterLive } from "./runtimeEnvironment";

const build = loadLiveBuild(__dirname);
enterLive(build.project);

import callables = require("./callables");
import { callsOf } from "./gameDoor";
import stores = require("./liveStores");

stores.openStoresOf(build);
stores.openAdsOf(build);
// GAME_DOOR_CONTRACT: the game's calls all come in through one function; only the ad network's address stands beside it.
exports[LIVE_DOOR] = callables.openDoor(callsOf(callables, liveCalls(build.features)));
if (liveFunctions(build.features).includes(AD_CALLBACK)) exports[AD_CALLBACK] = callables.adRewardCallback;
