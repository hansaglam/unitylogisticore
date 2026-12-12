# Client backend contracts — CLIENT-API-01

UNITY-01A remains the Firebase connection gate. CLIENT-API-01 adds typed read parsing and a gated callable session. It does **not** authorize a live connection.

The committed environment asset is Unconfigured and empty. `LocalClientEnvironment` is gitignored. Production is always refused.

Verified public callables exist only on `demo-logisticore-local` / Functions emulator `us-central1`. Unity does not invoke them until a later connection approval.

## Read callables (documented + backend-implemented, Unity unwired)

`localHealth`, `getMyCompanyState`, `getMyEconomyState`, `getMyFleetState`, `getMyWarehouseState`, `getMyContracts`, `getMyDeliveries`, `getMyMarketState`, `getMyAcquisitionOffers`, `getMyWorldEvents`, `getMyBankState`.

Request allowlist: `{protocolVersion:1}` plus optional `limit`/`after` where the contract says so. Envelope: `{protocolVersion:1,serverTime,result}`. Unknown response fields are tolerated. Unknown request fields are not sent.

## Command callables (documented, not invoked in CLIENT-API-01)

`ensurePlayerIdentity`, `createCompany`, `acceptContract`, `startDelivery`, `claimDeliveryReward`, `buyVehicle`, `hireDriver`, `acquireTrailer`, `openWarehouse`, `upgradeWarehouse`, bank loan commands.

Financial commands are never auto-retried.

## Türkiye road network (İ2, `docs/api-contracts/ROAD_NETWORK_CONTRACT.md`)

- City ids are `tr-NN-<slug>` (81 provinces). The eight old ids (`ankara`, `istanbul`, …) still resolve through `legacyId` (`MapCities.TryGet` / `Canonical`), so old saved contracts, deliveries, the warehouse and the daily city quest keep showing.
- `getMyContracts` / `getMyDeliveries` rows may carry `distanceKm` and `routing` (`nodeIds`, `edgeIds`, …). Both are optional and read tolerantly (`ClientRouteFields`). The client only displays them: the route line is the pinned corridors joined in order (`MapRoadNetwork.AssembleRoute`, reversing edges against `nodeIds`); a row without `routing` keeps the straight line. The client never computes price, time or distance.

## Holds

- CONNECTION HOLD: no emulator or production call without a new user approval.
- AUTH HOLD: no sign-in / UID bootstrap in this milestone.
- ROAD FILTER CONTRACT HOLD: `getMyDeliveries` has no `transportMode`.
- Region-chip overlap UX debt on the physical iPhone.
- Footer Jobs CTA TOUCH HOLD.
- General backend security audit HOLD; worker reliability HOLD; production/deploy/migration BLOCK.

Backend contract sources live under `docs/api-contracts/`. Do not copy TypeScript business logic into C#.
