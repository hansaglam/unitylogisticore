# Client backend contracts — CLIENT-API-01

UNITY-01A remains the Firebase connection gate. CLIENT-API-01 adds typed read parsing and a gated callable session. It does **not** authorize a live connection.

The committed environment asset is Unconfigured and empty, including its Production profile. `LocalClientEnvironment` is gitignored and wins when present. One field, `environment` (Unconfigured | LocalEmulator | Development | Production), selects the backend. Production is refused unless the committed switch `ClientLaunchSwitches.ProductionApproved` is on (it is off) **and** the Production profile (project id, iOS and Android app id and API key, not a `demo-` project) is complete; it never falls back to another environment. `LogistiCore/Backend/Show Active Environment` logs the active environment and why it would be refused, without printing values. Details: `docs/release/canli-ortam.md`.

Notifications (Firebase Cloud Messaging) start only on a phone player whose Firebase app was created with the settings' optional `messagingSenderId` (the project's GCM sender id, i.e. its project number; empty in the committed asset, never committed). The emulator settings carry none, so notifications are unavailable there: no permission prompt, no topic subscription. The live settings must carry the project's sender id. Without it the iOS SDK would end the app ("GCMSenderID must not be nil or empty").

Verified public callables exist only on `demo-logisticore-local` / Functions emulator `us-central1`. Unity does not invoke them until a later connection approval.

## Read callables (documented + backend-implemented, Unity unwired)

`localHealth`, `getMyCompanyState`, `getMyEconomyState`, `getMyFleetState`, `getMyWarehouseState`, `getMyContracts`, `getMyDeliveries`, `getMyMarketState`, `getMyAcquisitionOffers`, `getMyWorldEvents`, `getMyBankState`.

Request allowlist: `{protocolVersion:1}` plus optional `limit`/`after` where the contract says so. Envelope: `{protocolVersion:1,serverTime,result}`. Unknown response fields are tolerated. Unknown request fields are not sent.

## Command callables (documented, not invoked in CLIENT-API-01)

`ensurePlayerIdentity`, `createCompany`, `acceptContract`, `startDelivery`, `rerouteDelivery`, `claimDeliveryReward`, `buyVehicle`, `hireDriver`, `acquireTrailer`, `openWarehouse`, `upgradeWarehouse`, bank loan commands.

Financial commands are never auto-retried.

## Türkiye road network (İ2, `docs/api-contracts/ROAD_NETWORK_CONTRACT.md`)

- City ids are `tr-NN-<slug>` (81 provinces). The eight old ids (`ankara`, `istanbul`, …) still resolve through `legacyId` (`MapCities.TryGet` / `Canonical`), so old saved contracts, deliveries, the warehouse and the daily city quest keep showing.
- `getMyContracts` / `getMyDeliveries` rows may carry `distanceKm` and `routing` (`nodeIds`, `edgeIds`, …). Both are optional and read tolerantly (`ClientRouteFields`). The client only displays them: the route line is the pinned corridors joined in order (`MapRoadNetwork.AssembleRoute`, reversing edges against `nodeIds`); a row without `routing` keeps the straight line. The client never computes price, time or distance.

## Route choice and road events (İ3 contract, İ4 client; `docs/api-contracts/ROUTE_CHOICE_CONTRACT.md`)

- Reads: `getMyContracts` rows may carry `routeOptions[]` (2–3) and `selectedRouteId`; `getMyDeliveries` rows may carry `plan` (`rerouteCount`, `maxReroutes`, `passedNodeIndex`, `nodeTimes`, `delays`, `eventsAhead`, `rerouteOptions`); `getMyRoadEvents` gives the world summary and `onMyRoutes`. All optional, parsed by `ClientRouteChoiceParser`; a malformed list is dropped whole.
- Commands send ids only: `acceptContract {contractId, routeId?}`, `startDelivery {contractId, truckId, driverId, trailerId?, routeId?}`, `rerouteDelivery {deliveryId, routeId}` (`ClientValue.TryValidateCommandPayload` refuses any other field). Never auto-retried; `ROUTE_NOT_AVAILABLE` → `errors.route_not_available`, `REROUTE_LIMIT_REACHED` → `errors.reroute_limit_reached`.
- The map's warehouse is the player's facility: after sign-in `MapFacilityWarehouseRead` reads `getMyFacilityState` once (the existing facility read, `ClientFacilityReadSession`) and puts one owned row in `facilityCityId` into `MapWarehouseStore`. That is the city the backend's warehouse bonus reads (`warehouseBonus.ts`), legacy `ankara` = `tr-06-ankara`. A facility that is not ready is "no warehouse"; a failed read stays "not loaded" until the next refresh. `getMyWarehouseState` is still not called. The city panel repaints when this read or `getMyContracts` lands.
- İ6b (owner approved, 12 Dec): new pools come from `lc_dev_contract_v5` (lower pay and XP, long jobs 400–900 km), new quest days from `lc_dev_daily_quests_v2` (quest XP 10/20/40) and truck + driver prices from `lc_dev_commerce_v1` (`getMyAcquisitionOffers` `price`). No new fields: the client keeps showing the server's `reward`/`settlement`, `xp`, `rewardXp`, `rulesVersion` and `price` as given and never hard-codes a price or an XP value. A quest day opened under v1 keeps v1 values until the day ends.
- Offers: the client never generates a pool (`generateCompanyContractOffers` stays outside `ClientCallableCatalog`). İ6 pools last 20 minutes, so in emulator tests open a fresh pool with `npm run seed:emulator-offers` (backend/README.md).
- The card shows each option's own numbers (game time, km, toll and net from its `settlement`) and the plan's arrival as given; it never computes them. Commands stay behind LIVE_HOLD. Without a session the Contracts and city panels offer an opt-in demo (`MapDispatchDemo`) that plays the server locally with sample data and never enters the trusted stores.
- İ6 (`route_choice_v2`, ROUTE_CHOICE_CONTRACT "İ6 eki"): every `settlement` DTO may carry `speedPremiumBps` (int) and `speedPremium` (minor-unit string). Both are optional (absent on v3 and older terms); a bad value hides only the premium, never the settlement. `netReward` already includes the premium: the client shows "Speed premium +X" on each route option (and reroute option) and a premium row on the delivery result card, never computes or adds it. `routeOptions` may hold a single row (`minRouteOptions: 1`): the card shows that route preselected ("Only route") and accept/start send its id without a tap.
- 2nd İ4 test (owner decision, 12 Dec): a 2–3 route offer opens with the option whose `kind` is `shortest` preselected (without that kind, the backend's first option); its map line is orange. Accept/start send that id unless the player picks another. No payload or contract change: the client still sends only the chosen `routeId`. The city panel's job cards show that option's `durationMs`, and the line under them shows its `settlement.warehouseBonusBps` (lowest–highest over the city's offers) as given; without one the general hint `ops.city.warehouse.hint`. Nothing is computed.

## Truck plate and driver name (13 Dec owner decision, `docs/api-contracts/FLEET_CONTRACT.md` "Plaka ve sürücü adı eki")

- `getMyFleetState` items may carry `result.items[i].plate` (trucks only, e.g. `06 LX 001`, regex `^06 LX [0-9]{3}$`) and `result.items[i].driverName` (drivers only, e.g. `Murat K.`). Both are optional and fictional; the field is absent (not null) on other kinds. Protocol and request are unchanged.
- The job card shows the auto-picked pair as `plate · driverName` by joining the contract's `candidateAssets` (`assetId`) with the fleet read (`MapJobsCandidateJoin`); `candidateAssets` itself carries no names. Without the field (older backend or a bad value) the client falls back to what it shows today. The client never generates a plate or a name.

## Live roads and facility moments (20 Dec, FINAL; ROUTE_CHOICE_CONTRACT "İ10 eki", FACILITY_MOMENTS_CONTRACT, DAILY_QUESTS_CONTRACT "İ10 eki")

- On-road decision strip: no new callable. An active route-choice row of `getMyDeliveries` may carry `upcomingEvent` `{eventId, edgeId, placeKey?, enterInMs, reroutesLeft, continueArrivalDeltaMs}` (absent when there is no event ahead). The strip opens when `enterInMs ≥ 120000`; its "Change route" list is the existing `plan.rerouteOptions` whose `edgeIds` do not contain `upcomingEvent.edgeId`, each shown with its own `expectedArrivalAt` and `settlement` as given. "Change route" sends the existing `rerouteDelivery` with one idempotency key, never auto-retried; "Continue" sends nothing. `reroutesLeft` 0 or no such option → information only.
- New callables, both in `LIVE_CLOSED_CALLABLES` (closed in live; opened with the owner at live launch), emulator only:
  - `getMyFacilityMoments` (read) `{protocolVersion:1}` → `{policy, dayKey, resolvedToday, dailyLimit, moments:[{momentId, type, anchor:{kind, index}, startsAt, endsAt, rewardMinor, rewardXp, currency, scale}]}`.
  - `resolveFacilityMoment` (financial command) payload `{momentId}`. One idempotency key, never auto-retried. `MOMENT_NOT_ACTIVE` and `MOMENT_DAILY_LIMIT` remove the marker silently (no dialog); `MOMENT_ALREADY_RESOLVED` removes it and re-reads.
- `road_events_v3` (new pools from `lc_dev_contract_v9`) adds `clear_road`, a good surprise with **negative** `extraMinutes` and negative `plan.delays[].extraMs`. The parser must keep negative values (today `ClientRouteChoiceParser` turns a negative `extraMs` into −1; fixed in plan task 7). Older contracts and deliveries keep `road_events_v1`/`v2`, unchanged.
- Road events and `plan.delays[]` items may carry `placeKey` (the event type stays in `type`) (e.g. `place.tr.bolu_dagi`); the client names it from the Map tables and falls back to the edge's end cities when the field is absent.
- Daily quests may carry `type` `road` (`params.kind`: `avoid_event`, `reroute_event`, `winter_pass`) or `facility`; `winter_pass` is only picked on winter days. New quest days use `lc_dev_daily_quests_v3`. An unknown type or kind falls back to the generic row.
- The client never computes events, moments, rewards, durations or costs; all values come from the server.

## Headquarters and city unlock (21 Dec, Ş8; CITY_UNLOCK_CONTRACT §6–§7, PROPOSED)

- `getMyCityState` (read) `{protocolVersion:1}` → `{headquartersCityId|null, rulesVersion, currency, scale, cities:[{cityId, open, ring|null, price|null, requiredLevel|null, freeNeighbour, firstDeliveryBonus|null, firstDeliveryBonusPaid}]}`. `MapCityStateRead` reads it once after sign-in into `MapCityStore` (`ClientCityParser`: unknown fields tolerated; missing `cities`, bad money, a ring without price/level, a repeated city or a headquarters that is not an open row fail the read). Without a headquarters in the read the game's home city is `tr-06-ankara` (`MapCityStore.HeadquartersOrFallback`).
- `selectHeadquarters` and `unlockCity` (permanent; `unlockCity` spends money) payload `{cityId}` only, through `MapCityCommands` → `ClientCitySession` → `ClientCityFunctionsInvoker`: one idempotency key per tap, never auto-retried, LIVE_HOLD while live commands are off (owner, 22 Dec (a): `selectHeadquarters` alone also goes out on the validated local emulator, see LIVE_HOLD below), sent only on a trusted state (never a fixture/demo snapshot). The client never opens a city or changes the headquarters itself: after the backend takes a command it reads `getMyCityState` again. Price, ring, level gate, free neighbours and balance are the server's.

## Holds

- CONNECTION HOLD: no emulator or production call without a new user approval.
- LIVE_HOLD (İ9 mechanism, 21 Dec): every command invoker runs `ClientCommandAuthorization.AllowsDispatch` before `CallAsync`; false fails the command with `LIVE_HOLD` and never retries. It is true only when the settings `environment` is Production, the Production profile is complete, the connection status is Production / `ConnectToProduction` / Ready, the SDK app is ready **and** the committed `ClientLaunchSwitches.LiveCommands` is on. `LiveCommands` and `ProductionApproved` are off, so every live command still fails with `LIVE_HOLD` exactly as before. LocalEmulator, Development and Unconfigured keep their gates unchanged (live commands closed), with one exception (owner, 22 Dec, decision (a)): `createCompany` and `selectHeadquarters` (`ClientCommandAuthorization.EmulatorFirstRunCallables`) are dispatched when the connection is the local emulator (`ClientLocalEmulatorSecurity.AllowsLiveReads`: validated LocalEmulator settings with the demo project, a loopback host and the approved ports, a ready `ConnectToEmulator` connection, never Production) and the SDK app is ready. This comes from the environment, not a build flag. In Production, and for every other command everywhere, `LIVE_HOLD` stays. The client has no `createCompany` dispatcher yet. At launch the owner sets both switches in `ClientLaunchSwitches.cs` to `true` (`docs/release/canli-ortam.md`). Live **reads** (owner's decision (a), 21 Dec) use `ClientReadAuthorization.AllowsLiveReads`: in Production they open through `ClientLiveLaunchGate`, the same predicate as live commands (settings and status Production, complete profile, `ConnectToProduction` / Ready, both `ProductionApproved` and `LiveCommands` on); LocalEmulator keeps the unchanged emulator read gate (`ClientLocalEmulatorSecurity.AllowsLiveReads`); everything else is closed. Both switches are off, so every Production read is still refused. The Map readers call `ClientReadAuthorization.AllowsLiveReads`.
- AUTH HOLD: no sign-in / UID bootstrap in this milestone.
- ROAD FILTER CONTRACT HOLD: `getMyDeliveries` has no `transportMode`.
- Region-chip overlap UX debt on the physical iPhone.
- Footer Jobs CTA TOUCH HOLD.
- General backend security audit HOLD; worker reliability HOLD; production/deploy/migration BLOCK.

Backend contract sources live under `docs/api-contracts/`. Do not copy TypeScript business logic into C#.

## Guest session (owner, 22 Dec)

"Continue as guest" signs in anonymously (`IAccountAuthenticator.SignInAsGuest`, Firebase `SignInAnonymouslyAsync`) only where the build has a Firebase app (`FirebaseClient.SdkAppReady`); an existing user is kept, never a second one. The anonymous user is authenticated for the backend (IDENTITY_CONTRACT). A later Apple/Google sign-in links to it, so the UID and company stay; a collision is the G2 choice, never a merge. The live project needs the Anonymous provider enabled (`docs/release/sahibin-yapacaklari.md` §3a). Open: a brand-new guest has no company or economy, so `getMyCityState` answers `economyReady:false` and the headquarters screen does not open until the first-run commands (`createCompany` with a name, `initializeCompanyEconomy`) have a client flow and an owner decision (`docs/release/giris.md`).
