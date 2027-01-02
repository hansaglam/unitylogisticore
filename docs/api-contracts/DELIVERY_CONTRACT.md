# DELIVERY_CONTRACT — BACKEND-07

20 Ekim 2026. **IMPLEMENTED yalnız demo-logisticore-local. Production/real DEV/deploy/migration BLOCK.** Bütün süre/XP/para örnekleri sentetik; ürün default'u değildir.

## Authority ve composition

Client yalnız intent gönderir. Trusted Firebase Auth UID → readFoundation canonical mapping/owner/identity/economy/migration kontrolü → executeCommand receipt. Fleet veya finance için nested transaction açılmaz.

`prepareAssignment` bütün assignment/asset/catalog okumalarını ve doğrulamalarını yapar, ardından yalnız write queue eden `apply()` closure döndürür. Eski `writeAssignment` prepare+apply adapter'ıdır; eski command fingerprint/sonuç davranışı aynı. `planEconomyMutation` mevcut wallet/progression/claim/ledger yazımını tek ortak hesaplama/write planına taşır; `runEconomyCommand` bunu kullanır. Delivery için `prepareEconomyReward` canonical config/currency/scale/hash, bounded amount/XP ve permanent claim/ledger yokluğunu önce okur. Domain caller gerçek reward source'u doğrulamakla yükümlüdür; generic public grant yoktur.

Planlar yalnız hazırlandıkları transaction attempt içinde kullanılır, retry'de yeniden hazırlanır. Start/claim bütün planları hazırlar; ilk apply sonrası hiçbir Firestore read yapmaz. apply closure dış işlem/network/side effect içermez. Receipt mevcut executor tarafından aynı transaction'a eklenir. Başarısız precondition veya exception bütün queued writes'i geri alır.

## Delivery rules

Server lookup `v2DeliveryRules/{contract.terms.configVersion}`; client rules/version seçemez. Strict schema:
`schemaVersion:1,version,approval:synthetic_emulator_only,contractConfigHash,logisticsHash,economyHash,routes`.
Routes en çok 5 unique routeId+cargoId kaydı: `{routeId,cargoId,durationMs,xp}`. Duration positive safe integer, en çok 604800000 ms teknik guard (oyun süresi kararı değildir). XP nonnegative safe integer ve ekonomi maxXp sınırı. Contract/logistics/economy pin'leri accepted terms ile aynı olmalı; route+cargo tam match gerekir. Sıfır XP açıkça seçilebilir; varsayılan XP/süre yoktur. Rules version/hash delivery'ye pin edilir; içerik drift veya missing rules fail-closed. In-place edit yerine ayrı onaylı version/migration gerekir.

Clock callable'da Date.now; internal ServerClock injection yalnız test kontrolüdür. Start zamanı transaction attempt'in son read aşamasından sonra alınır; arrival=start+duration, üst sınır Firestore timestamp yılı9999 sonu ve safe arithmetic ile doğrulanır. Retry'nin yalnız başarılı attempt zamanı commit olur; aynı receipt replay bu zamanı korur. Client elapsed/start/arrival/position/reward alanları reddedilir. Unity map koordinatları duration veya yol mesafesi authority değildir.

## Canonical delivery

Path `v2Companies/{companyId}/deliveries/{deliveryId}`. ID SHA-256 `{companyId,contractId,domain:delivery_v1}`; contract başına bir delivery. Strict alanlar:

- `schemaVersion:1,deliveryId,companyId,contractId,status`
- `assignmentId`, `assets:[{assetId,kind}]` (oyuncunun seçtiği truck+driver, iş isterse trailer). Doğruluğu `terms.candidateAssets` ile değil, aynı transaction'da yazılan `assignments/{assignmentId}` kaydıyla kanıtlanır: her okuma ve komutta kaydın araçları birebir aynı, durumu active teslimatta `active`, completed teslimatta `released` olmalıdır. 23 Aralık'tan önceki teslimatlarda da bu kayıt vardır; değişmeden okunur ve ödenirler
- `termsHash,routeId,cargoId`
- `startedAt,expectedArrivalAt` trusted server Timestamp
- `deliveryRulesVersion,deliveryRulesHash`
- `rewardState` active için unclaimed; completed için claimed
- Yalnız completed'da `completedAt` (arrival'dan önce olamaz).

Delivery'de ikinci balance/XP/reward amount otoritesi yoktur. Reward accepted contract snapshot'tan, XP pinned rules'dan; canonical finance/progression kendi belgelerinde kalır. Assignment ID mevcut SHA-256(company/source) helper'ı ile source=deliveryId'den türetilir; released ID tekrar kullanılamaz. Contract status accepted→in_progress→completed; terms/acceptedAt/pool acceptedCount hiç değiştirilmez. `failed` writer/penalty uygulanmadı.

## startDelivery

LOCAL callable us-central1/maxInstances1. Request:
```json
{"protocolVersion":1,"idempotencyKey":"synthetic_start_001","payload":{"contractId":"<id>","truckId":"starter_truck","driverId":"starter_driver"}}
```
**23 Aralık (sahibin kararı): her tır her şoförle gidebilir.** Oyuncunun seçtiği tır ve şoför kabul edilir; sunucu ikisinin de bu şirketin varlığı olduğunu, türünü, işler durumda ve boşta olduğunu, yeteneğini ve kapasitesini kendi kataloğundan doğrular. Seçilen araç başka bir işteyse `EQUIPMENT_BUSY`; şirkette yoksa, türü yanlışsa veya şartı karşılamıyorsa `CONTRACT_INELIGIBLE`. trailerId yalnız iş römork istiyorsa ve o zaman zorunludur. Payload exactly contractId/truckId/driverId/[trailerId]; extra UID/company/time/price/state/candidateAssets alanları hata. `getMyContracts.eligibleAssets` seçilebilecek araçları söyler; `terms.candidateAssets` ile karşılaştırma yoktur.

Transaction: foundation → accepted contract + readPool integrity → deterministic delivery yokluğu → seçilen araçların sahipliği, türü, durumu, boşta oluşu, v2 yeteneği ve kapasitesi, seviye ve starter readiness → pinned delivery rules/economy → prepareAssignment reserve → trusted clock → apply assignment + create delivery + contract in_progress + receipt. Ekonomi yazısı yok. Bir truck veya driver aynı anda iki delivery'ye atanamaz; acceptance araç garantisi değildir. Expired original offer timestamp accepted işi iptal etmez.

Result `{deliveryId,contractId,status:active,startedAt,expectedArrivalAt}`; zarf protocolVersion/serverTime/result. Same key replay özgün result/commit zamanını tamamlanmadan sonra da korur; farklı key contract status veya deterministic delivery varlığı nedeniyle reddedilir. Replay resolver current company authorization/consistency kontrol eder, active-only şartı uygulamaz.

## claimDeliveryReward

Request:
```json
{"protocolVersion":1,"idempotencyKey":"synthetic_claim_001","payload":{"deliveryId":"<id>"}}
```
Tam deliveryId dışında alan yoktur. Transaction delivery+contract+pool+rules integrity, current company economy, starter readiness, exact active assignment/asset ownership, permanent claim ve ledger yokluğu, accepted reward currency/scale/economy hash, current safe wallet/XP bounds ve trusted now>=arrival kontrol eder.

Tek commit: delivery completed/claimed, contract completed, assignment released/releasedAt, tüm exact reserved assets assignmentId=null, canonical wallet credit, XP/derived level, append-only ledger, permanent reward claim ve receipt. Pool acceptedCount değişmez; non-offered count aynı kalır. Aynı/different key ikinci ödül veremez. Yanlış/stale assignment başka delivery'nin asset'ini boşaltamaz.

Source `delivery_{deliveryId}`; claim `.../claims/{source}`; ledger ID mevcut economy SHA-256(companyId + ':' + source), reason delivery_reward. Mevcut finance schema/configHash/rulesVersion, claim ve ledger şemaları korunur. No TTL/deletion. Claim result `{deliveryId,status:completed,completedAt,reward:<decimal string>,currency,scale,operationId,balance:<decimal string>,xp,level,xpGained}`. `xpGained` (2 Ocak 2027, ek alan): bu teslimatın verdiği XP, `xp` ise şirketin toplamıdır; kart yalnız bu alan gelince "+14 XP" yazar, istemci iki toplamdan hesaplamaz. Varış şehrine ilk teslimatta ayrıca `cityVisit` gelir (`CITY_UNLOCK_CONTRACT` §9a); `xp` ve `level` onu da içerir. Eski makbuzlarda alan yoktur. Bu historical receipt current wallet state değildir.

Wallet veya XP tam yetkili reward'u alamıyorsa işlem tamamen reddedilir: capping, partial payout, release veya completed işareti yoktur. Recovery: authoritative state/rules incelemesi ve ayrı onaylı bounded state/config migration veya gerçek domain işlemi gerekir; client retry bounds hatasını kendi başına çözmez. Otomatik admin bypass/repair yoktur. Rules/catalog drift de ayrı operasyonel inceleme gerektirir.

## Lazy completion ve offline

Arrival yalnız derived readiness; backend timer/scheduler yoktur. Countdown sıfır olsa da active kalır, reward verilmez ve equipment reserved kalır. İlk başarılı claim settlement yapar. Offline Unity estimated progress gösterebilir; reconnect sonrası getMyDeliveries/claim trusted server koşullarını kontrol eder. Retry aynı idempotencyKey ile yapılır. **PROPOSED** bağımsız finalize gelecekte ayrı domain kararıdır; bu fazda uygulanmadı.

## getMyDeliveries

Auth LOCAL-only; request `{protocolVersion:1,limit?:1..20,after?:safeDocumentId}` (default20). UID/company/path/status-filter yok. Document-ID ascending order, limit+1 lookahead, nextCursor son dönen ID veya null; farklı sayfalar ayrı snapshot, concurrent değişimde refresh gerekebilir. `limit` ve `after` yokken ilk sayfa bütün `active` teslimatları taşır (CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada"). Read hiçbir finalize/claim/reward/release/repair yapmaz. Active records için prepareAssignment release kontrolü okunur ama apply çağrılmaz. Tamamlanan asset'ler daha sonra başka delivery'ye atanabilir; history read onları available olmaya zorlamaz.

DTO item:
```json
{"deliveryId":"<sha256>","contractId":"<sha256>","status":"active","originCityId":"synthetic_city","destinationCityId":"synthetic_destination","routeId":"synthetic_route","cargoId":"synthetic_cargo","quantity":"2","unit":"synthetic_units","assets":[{"assetId":"starter_driver","kind":"driver"},{"assetId":"starter_truck","kind":"truck"}],"startedAt":"2026-10-20T12:00:00.000Z","expectedArrivalAt":"2026-10-20T12:00:01.000Z","arrivalReady":false,"completedAt":null,"reward":"6","currency":"TST","scale":2}
```
Envelope `{protocolVersion:1,serverTime,result:{items,nextCursor}}`. active reward expected, completed reward settled contract amount; XP/wallet/admin/entitlement alanları listede yok. Completed arrivalReady false (already settled). Ready türetimi read snapshot ve server clock'tandır; claim yeniden kontrol eder.

Error code/messageKey: yeni DELIVERY_NOT_ARRIVED/errors.delivery_not_arrived, DELIVERY_STATE_INVALID/errors.delivery_state_invalid; EQUIPMENT_BUSY/errors.equipment_busy (23 Aralık); mevcut INVALID_ARGUMENT, UNAUTHENTICATED, CONTRACT_INELIGIBLE, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, IDEMPOTENCY_CONFLICT, RETRY_LATER, INTERNAL. Hata details sabittir; TR/EN/DE localization backend English cümlesine bağlı değildir. Public error'a path/stack/credential eklenmez.

Unity landscape map animation/portrait screens presentation'dır. Stable city/cargo IDs, server timestamps ve reward strings kullanılır. Per-second canonical position yazıları, client clock authorization veya money arithmetic yoktur. Gerçek Android/iOS/device network testi NOT RUN.

## Maliyet ve future scope

P=pool contract sayısı<=5, A=assets2..3, C=distinct catalog<=3. Start yaklaşık 18+P+2A+C direct reads (receipt/foundation, contract/pool, existence, eligibility/starter, rules, assignment); A+4 writes (assets, assignment, delivery, contract, receipt), commit sonrası receipt +1 read. Claim yaklaşık 18+P+A+C read (delivery/contract/pool/rules, starter, assignment, claims/ledger), A+8 write (assets, assignment, wallet/progression, ledger/claim, delivery/contract, receipt), +1 receipt read. Read list 7/8 foundation + max21 query docs + page başına bounded delivery/contract/pool/rules ve active assignment lookups; mevcut implementation aynı pool'u birden çok satır için tekrar okuyabilir. Replay 9 read/0 write. Retry/index/empty query billing ek olabilir; actual bill/performance ölçümü değildir.

IMPLEMENTED: atomic lazy completion, server duration, permanent reward uniqueness ve common two-phase primitives. PROPOSED: bağımsız finalize, shared per-page pool cache, ürün onaylı recovery/migration. DEFERRED/UNKNOWN: real duration/fuel/wages/maintenance/tolls/penalties/failures/XP/balance, VIP ve production rollout. No scheduler/cron/PubSub/Cloud Tasks/new DB/dependency. 16–30 Ekim trusted local exception, mandatory23 Ekim reassessment; general security HOLD, production/DEV/deploy/migration/untrusted CI BLOCK. BACKEND-08B başlamaz.

## BACKEND-09A — net delivery settlement eki

23 Ekim 2026. V1 delivery kayıtları/receipt'leri gross-only kalır. Yeni schema2 delivery, canonical v2 contract'ın aynı settlement snapshot'ını taşır; termsHash ve exact snapshot eşitliği doğrulanır. startDelivery intent/result değişmedi; upfront cost, escrow, wallet/XP değişimi yoktur. Maliyet yalnız başarılı claim'de reward'dan netlenir.

V2 claim ortak prepareDeliverySettlement/planEconomyMutation ile tek net ledger delta'sı yazar; reason delivery_net_reward. Aynı transaction ayrı create-only settlementJournals kaydı ekler. V2 claim result ve getMyDeliveries DTO'sunda settlement breakdown vardır; reward gross olarak kalır. Completed v2 read journal/ledger/claim eşleşmesini doğrular. V1 response ve journal yokluğu normaldir; getMyEconomyState değişmedi. Net/bounds/arrival/claim/source/assignment hatası bütün işlemi geri alır. [SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) yeni davranış için otoriter ektir; önceki gross settlement tanımı v1'e uygulanır.

## Gün 5 — Soğuk yük ve depo bonusu eki (9 Aralık 2026)

`getMyDeliveries` item'ları ve `claimDeliveryReward` sonucu **`coldChain`** (bool) taşır; `settlement` bloğu `warehouseBonusBps` (int) ve `warehouseBonus` (decimal minor string) alır ve `netReward` bonus dahildir. Ödenen tutar teklifte pinlenmiş bonusla aynıdır ([SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) Gün 5 eki); teslimat anındaki tesis durumu bonusu değiştirmez.

## Gün 6 eki — Şirket Puanı (10 Aralık)

`claimDeliveryReward` sonucu `companyScore` nesnesi (`scoreVersion, delta, deliveryPoints, total, weekly, weekKey`) taşır; sonuç kartındaki "Puan" kutusu `delta`'yı gösterir. `getMyDeliveries` completed item'ı `companyScoreDelta` (number veya `null`) taşır. Puan aynı claim transaction'ında yazılır; payload değişmez. Ayrıntı: [COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md).

## İ2 eki — Türkiye karayolu ağı (12 Aralık 2026)

- `v2DeliveryRules/lc_dev_contract_v2` yeni şema: `{schemaVersion:2,version,approval:"synthetic_emulator_only",contractConfigHash,logisticsHash,economyHash,policy:"terms_routing_v1"}`. Rota satırı yoktur: süre ve XP kabul edilen terms'teki `routing.durationMs` / `routing.xp` değerleridir (teklifte ağdan hesaplanıp pinlenir). `schemaVersion:1` kuralları ve onlara bağlı eski teslimatlar değişmez.
- `getMyDeliveries` item'ına `distanceKm` (her teslimatta) ve ağdan üretilmiş sözleşmenin teslimatında `routing` (CONTRACT_CONTRACT İ2 eki ile aynı biçim) eklenir.
- Şirket Puanı (`deliveryPoints`) ve günlük görevlerin mesafe şartı `terms.route.distance` (ağ km'si) kullanır. Şehir görevi (`dq_medium_city_istanbul`, `cityId:"istanbul"`) yeni kimlikle (`tr-34-istanbul`) de eşleşir: karşılaştırma `legacyId` eşlemesiyle yapılır.

## İ3 eki — Rota seçimi, yol olayları, yolda rota değiştirme (12 Aralık 2026)

- `startDelivery` payload'ına isteğe bağlı `routeId`; v3 teslimat belgesine `plan` (`route_plan_v1`, ayaklar). Belgedeki `routeId`, `settlement`, `termsHash` geçerli rotanındır.
- Süre, yol olaylarıyla (`road_events_v1`) uzayabilir; `claimDeliveryReward` tam programın varışını bekler. Yeni komut `rerouteDelivery`, yeni okuma `getMyRoadEvents`; `getMyDeliveries` item'ına `plan` eklenir.
- Ayrıntı: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md). v1/v2 teslimatlar değişmez.

## İ6 eki — Hız primi ve `road_events_v2` (12 Aralık 2026)

`lc_dev_contract_v4` teslimatlarında süre `driveMinutes × 800` ms (+ `road_events_v2` gecikmeleri), ödeme ve DTO `settlement`'ı hız primini içerir (`speedPremiumBps`, `speedPremium`; ROUTE_CHOICE_CONTRACT "İ6 eki"). v3 teslimatları `road_events_v1` ve primsiz ödemeyle aynen devam eder.

## İ6b eki — `lc_dev_contract_v5` (12 Aralık 2026)

`lc_dev_contract_v5` teslimatları v4 ile aynı kuralla çalışır (800 ms/sürüş dk, `road_events_v2`, hız primi); yalnız sözleşmede pinlenen kazanç ve XP farklıdır (ROUTE_CHOICE_CONTRACT "İ6b eki"). v4 teslimatları değişmeden devam eder.

## FB8 eki — `lc_dev_contract_v6` (13 Aralık 2026)

`lc_dev_contract_v6` teslimatları v5 ile aynı kuralla çalışır (800 ms/sürüş dk, `road_events_v2`, hız primi, yolda rota değiştirme); yalnız teklifte sunulan rota seçenekleri `route_choice_v3` süzgecinden geçer (ROUTE_CHOICE_CONTRACT "FB8 eki"). v5 teslimatları değişmeden devam eder.

## FB11 eki — `lc_dev_contract_v7` (14 Aralık 2026)

`lc_dev_contract_v7` teslimatları v6 ile aynı kuralla çalışır; yalnız her slot tek rotalı iş sunabilir (ROUTE_CHOICE_CONTRACT "FB11 eki"). Tek rotalı teslimat da yolda rota değiştirebilir. v6 teslimatları değişmeden devam eder.

## FB12 eki — `lc_dev_contract_v8` (14 Aralık 2026)

`lc_dev_contract_v8` teslimatları v7 ile aynı kuralla çalışır. Teslimat kaydının `cargoId` alanı ve `getMyDeliveries` öğesinin `cargoId`/`quantity`/`unit` alanları sözleşmede çekilen yükü ve ağırlığı (kg) taşır (CONTRACT_CONTRACT "FB12 eki"). Başlatmadaki kapasite kontrolü bu ağırlığı kullanır. Süre, XP ve ödeme değişmez. Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v8` (v7 ile aynı biçim). v7 teslimatları değişmeden devam eder.

## Yol anları eki (26 Aralık 2026)

`startDelivery` bazı teslimatlara tek bir yol anı koyar; `getMyDeliveries` satırı isteğe bağlı `roadMoment` taşır ve `resolveRoadMoment` cevabı alır (ROAD_MOMENTS_CONTRACT). Verilen cevap `expectedArrivalAt`'i değiştirebilir; teslimatın kendi `reward` ve `settlement` değerleri değişmez, anın parası ayrı defter kaydıdır.
