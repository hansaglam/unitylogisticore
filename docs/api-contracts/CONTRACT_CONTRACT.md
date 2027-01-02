# CONTRACT_CONTRACT — BACKEND-06

20 Ekim 2026. IMPLEMENTED yalnız `demo-logisticore-local`, production/deployment/migration BLOCK. Bütün sayısal örnekler sentetik; ürün fiyatı veya route doğrulama kanıtı değildir.

## Authority ve version ilişkisi

Cities için tek kaynak `v2LogisticsCatalog/{version}.cities`. BACKEND-06 logistics schemaVersion 2 ekler; schemaVersion 1 mevcut kayıt/hash davranışı korunur, contract eligibility için yetersizdir. V2 asset definition `{id,kind,capabilities,capacity}` içerir. Capabilities en çok 16 unique safe ID; truck/trailer capacity `{unit,amount}` positive safe integer; driver capacity null. Gerçek specs, maaş, fuel veya kapasite atanmaz. Eski v1 kataloğu yerinde upgrade edilmez; yeni version ID ve hash gerekir.

`v2ContractCatalog/{version}` exact schema: `schemaVersion:1,version,approval:synthetic_emulator_only,logisticsVersion,logisticsHash,economyVersion,economyHash,epochDurationMs,offerTtlMs,maxOffers,maxAcceptedPerEpoch,routes,cargo,templates`. Logistics ve economy hash/version pin'leri doğrulanır. Route/cargo/template listeleri 1..5; pool en çok 5. Epoch duration 1..604800000 ms teknik sınır, TTL 1..duration; acceptance quota 1..maxOffers. Bunlar ürün default'u değildir.

Route `{id,originCityId,destinationCityId,distance,unit,verification:synthetic_fixture}` aynı logistics city authority içindeki farklı şehirleri bağlar. Distance positive safe integer, sentetik unit. Cargo `{id,unit,capability}`. Template `{id,routeId,cargoId,quantity,rewardPerUnit,minLevel,truckCapability,driverCapability,trailerCapability}`; trailerCapability null trailer-free demektir. Reward = quantity × rewardPerUnit, safe integer ve economy.maxBalance içinde; wire decimal string. Maliyet, delivery duration/deadline, toll ve dynamic market uygulanmadı.

Unity remote map dalındaki izmir/istanbul/ankara/bursa/antalya/adana/diyarbakir/trabzon işaretleri yalnız sunumdur; koordinatlardan mesafe veya ekonomi üretilmez. Backend canonical IDs ile route verisini belirler. Gerçek route verification/cargo compatibility ürün verisi UNKNOWN.

## Her tır işe çıkabilir (23 Aralık, sahibin kararı)

Bu bölüm aşağıdaki "Eligibility ve acceptance" bölümünün aday araçla ilgili cümlelerinin yerini alır. Para, XP, puan ve süre hesapları, terms şeması, havuz ve kota kuralları değişmez; migration yoktur.

1. **`terms.candidateAssets` artık yalnız öneridir.** Teklif üretimi başlangıç tırını ve şoförünü yazmaya devam eder (kayıtlı terms ve hash'ler aynı kalır), ama hiçbir komut seçimi bu alanla karşılaştırmaz.
2. **Üretim** araçların boşta olmasını istemez: bütün tırlar yoldayken de yeni havuz kurulur. Seviye, başlangıç filosunun hazır olması, sahiplik ve yük şartları (yetenek, birim, kapasite) aynen aranır.
3. **Kabul** için şirketin şartları karşılayan en az bir boş tırı ve bir boş şoförü olmalıdır (römork isteyen işte bir boş römork). Boş tır yoksa `NO_AVAILABLE_TRUCK`, boş şoför yoksa `NO_AVAILABLE_DRIVER` (ikisi de failed-precondition; tır önce bakılır). Boş araç var ama hiçbiri şartı karşılamıyorsa, seviye veya başlangıç filosu eksikse `CONTRACT_INELIGIBLE`. Kabul yine hiçbir aracı ayırmaz (`equipmentReserved:false`).
4. **Yola çıkış** DELIVERY_CONTRACT "startDelivery" bölümündedir: oyuncunun seçtiği tır ve şoför doğrulanır ve ayrılır.
5. **`getMyContracts` ek alanı `eligibleAssets:[{assetId,kind}]`:** şirketin bu işi şimdi yapabilecek araçları (işler durumda, boşta, yeteneği ve kapasitesi yeten), belge kimliği sırasıyla. `offered` ve `accepted` satırlarda hesaplanır, diğerlerinde `[]`. Okuma anının bilgisidir, söz değildir; yola çıkışta sunucu yeniden bakar. İstemci uygunluğu hesaplamaz: listede olmayan araç seçilemez. `candidateAssets` alanının şekli değişmez.

Sınır: sunucu şirketin en çok 300 varlığına bakar (`MAX_COMPANY_ASSETS`).

## Offer generation ve bounded pool

Internal `generateContractOffers` trusted server plan `{configVersion,epoch,assets}` ve strict boş payload kullanır; public generator/refresh endpoint yoktur. Epoch `floor(serverNow/epochDurationMs)`; caller arbitrary yeni epoch ile mevcut zamanı bypass edemez. Geçerli pencere epoch başlangıcı..başlangıç+TTL, üst sınır hariç. Aynı company/epoch için marker path sabittir: `v2Companies/{companyId}/contractPools/epoch_{epoch}`. ID config version'dan bağımsızdır; aynı epoch'ta config değişikliği ikinci batch yaratmaz. Epoch duration policy değişimi ayrı rollout gerektirir; internal scheduler/activation yoktur.

Template sırası deterministik slot planıdır; randomness yok. Contract ID SHA-256 `{companyId,epoch,slot}`. Source identity templateId+epoch+slot, future rotation/rarity için kullanılabilir; anti-repetition history/LiveOps DEFERRED. Aynı key replay stable; başka key marker varsa reddedilir. Pool marker ve tüm contracts + receipt atomik create edilir. Unexpected existing slot veya partial/corrupt existing pool fail-closed; repair/overwrite yoktur.

Marker exact fields: `schemaVersion,companyId,epoch,epochDurationMs,offerTtlMs,configVersion,configHash,termsHashes,acceptedCount,maxAcceptedPerEpoch,createdAt`. Hash listesi 1..5; slotların tamamı snapshot olarak doğrulanır; acceptedCount non-offered kayıt sayısıyla tutarlı olmalı. Kota company/epoch total accept sayısıdır, active-delivery veya global counter değildir; gelecekte completion quota iadesi yoktur. Marker/receipts/accepted contracts için TTL yoktur.

## Canonical contract ve lifecycle

`v2Companies/{companyId}/contracts/{contractId}` exact schema: `schemaVersion:1,companyId,contractId,status,epoch,slot,terms,termsHash,createdAt,expiresAt`; offered dışı durumlarda ek `acceptedAt` zorunlu.

Terms snapshot: `templateId,route,cargo,quantity,reward,currency,scale,minLevel,requirements:{truck,driver,trailer},candidateAssets:[{assetId,kind}],configVersion,configHash,logisticsVersion,logisticsHash,economyVersion,economyHash`. Immutable termsHash ve pool hash listesi bütünlüğü kontrol edilir. Hash'ler Admin tehdidine karşı imza değildir; trusted backend + default-deny client boundary içindedir.

Status: offered → accepted IMPLEMENTED; in_progress/completed/failed tanınır ama geçiş writer'ı BACKEND-07 için DEFERRED. Gelecek writer acceptedAt ve terms'i korumalı, yeni metadata için schema review yapmalı. Offer expiration derived: yalnız offered ve serverNow >= expiresAt. Accepted işler original offer TTL'den etkilenmez; delivery deadline ayrı gelecekteki modeldir. Scheduler gerekmez.

Creation/expiration/acceptedAt trusted backend clock ile Timestamp olarak yazılır; client clock alanı yoktur. Internal injectable ServerClock yalnız local test kontrolü; callable her zaman Date.now kullanır. Receipt serverTime executor'ın resolved Firestore commit timestamp'idir; replay ilk zamanı korur. Test clock enjeksiyonu production cihaz testi değildir.

## Eligibility ve acceptance

Generation bütün template'ler için current identity, company ownership/mapping, migration, economy progression, starter readiness, server-selected canonical candidate seti (truck+driver, optional trailer), catalog v2 capabilities, operational ve available durum, cargo unit/capacity kontrol eder. Her truck her cargo'yu taşıyamaz. Trailer-free fixture truck cargo capability/capacity + driver qualification ile kanıtlanır.

Acceptance aynı bound candidate setini ve güncel config pin'lerini tekrar doğrular; bütün fleet'i taramaz. Daha iyi başka araç bulmaya çalışan otomatik seçim bu fazda yoktur. Candidate unavailable ise başka araç olsa bile ret mümkündür. **Eligibility reservation değildir:** acceptance asset.assignmentId yazmaz; accepted response equipmentReserved false. BACKEND-07 delivery start güncel physical assignment/ownership/availability/capacity kurallarını yeniden doğrulayıp atomik reserve etmelidir.

`acceptContract` request:
```json
{"protocolVersion":1,"idempotencyKey":"synthetic_accept_001","payload":{"contractId":"<safe-id>"}}
```
Only contractId; UID/company/reward/route/cargo/status/time ek alanları reddedilir. Transaction current authorization → contract/pool integrity → offered → config/terms match → eligibility → trusted expiration → quota → contract accepted + pool count + receipt. No reads after writes. Wallet/XP/ledger/claim/asset reservation değişmez; delivery başlamaz.

Same key/same intent first committed result/time; same key/different contract IDEMPOTENCY_CONFLICT; farklı key duplicate CONTRACT_NOT_OFFERED. Historical replay sadece güncel company authorization/consistency resolver'ına bağlıdır; offered/expiry/asset availability predicates yeniden uygulanmaz. Meşru in_progress geçişi replay'i bozmaz. Read API snapshot terms'i döndürür; current config update accepted reward'u reprice etmez. Yeni offered kabulü config drift'te fail-closed.

Sentetik accept result:
```json
{"contractId":"<safe-id>","status":"accepted","acceptedAt":"2026-10-20T12:00:00.000Z","reward":"6","currency":"TST","scale":2,"equipmentReserved":false}
```

## getMyContracts

Auth zorunlu, LOCAL-only `us-central1`, maxInstances 1. Request `{protocolVersion:1,limit?:1..20,after?:safeDocumentId}`. Default 20. Status filter bu sürümde kabul edilmez: composite index eklenmedi; Unity bounded sayfaları filtreleyebilir, tüm database scan yapılmaz. Order document ID ascending; limit+1 lookahead; nextCursor son dönen ID veya null. Her sayfa ayrı snapshot, eşzamanlı değişiklikte refresh gerekir. Cursor başka company path'i açamaz.

**Açık kayıtlar ilk sayfada (25 Aralık 2026).** Belge kimlikleri özet (hash) olduğu için kimlik sırasındaki ilk sayfa, geçmişi 20 kaydı aşan bir şirkette rastgele bir örnektir; oyun yalnız ilk sayfayı okuduğundan güncel işler listeden düşüyordu. Bu yüzden `limit` ve `after` **ikisi de yokken** (oyunun okuması) sayfa önce açık kayıtları taşır: `in_progress` ve `accepted` sözleşmeler, sonra o an açık havuzun (uzamış önceki havuz dahil) `offered` teklifleri; kalan yer kimlik sırasındaki yürüyüşle dolar, toplam yine en çok 20'dir ve öğeler sayfa içinde kimlik sırasındadır. `nextCursor` yürüyüşü sürdürür (sayfa açık kayıtlarla dolduysa `"0"`), bu yüzden sonraki sayfa açık bir kaydı tekrar verebilir ama hiçbir kaydı atlamaz. `limit` ya da `after` taşıyan istek eskisi gibidir. `getMyDeliveries` aynı kuralı `active` teslimatlar için uygular. İstek ve DTO değişmez. Ek okuma: iki eşitlik sorgusu ve en çok iki havuz.

**`nextOffersAt` (25 Aralık 2026, ek alan).** Aynı okumanın `result`'ı `nextOffersAt` taşır: açık havuzun bitişi (ISO UTC), yani yeni işlerin geleceği an; açık havuz yoksa (merkez seçilmemiş) `null`. İstemci listede iş kalmayınca bu ana sunucu saatine göre geri sayar ("Yeni işler 7 dk sonra") ve an geçince **bir kez** yeniden okur; tekrar tekrar sormaz.

Envelope `{protocolVersion:1,serverTime,result:{items,nextCursor}}`. Item:
```json
{"contractId":"<sha256>","status":"offered","expired":false,"originCityId":"synthetic_city","destinationCityId":"synthetic_destination","routeId":"synthetic_route","cargoId":"synthetic_cargo","quantity":"2","unit":"synthetic_units","reward":"6","currency":"TST","scale":2,"requirements":{"truck":"synthetic_vehicle","driver":"synthetic_license","trailer":null},"candidateAssets":[{"assetId":"starter_driver","kind":"driver"},{"assetId":"starter_truck","kind":"truck"}],"minLevel":1,"configVersion":"synthetic_fixture","logisticsVersion":"synthetic_fixture","economyVersion":"synthetic_fixture","expiresAt":"2026-10-20T12:10:00.000Z","acceptedAt":null}
```
`candidateAssets` additive public field: bound company asset document IDs `{assetId,kind}` from canonical `terms.candidateAssets` after `validateSelection` (sorted `driver,truck` or `driver,trailer,truck`). Catalog IDs, hashes, GPS, assignment, entitlement and other-company assets are not included. protocolVersion remains 1. Since 23 Dec it is only a suggestion: `startDelivery` accepts any truck and driver listed in `eligibleAssets` ("Her tır işe çıkabilir"); the DTO is not an authoritative write. Hash/entitlement/admin kayıtları DTO'da yoktur. Pending company boş contract listesi okuyabilir; eksik identity/company/migration veya corrupt state hata. Read-only transaction; generation/repair/write yoktur. Bounded page'deki her distinct pool en çok 5 point read ile integrity doğrular.

Structured codes: OFFER_EXPIRED, CONTRACT_NOT_OFFERED, CONTRACT_INELIGIBLE, NO_AVAILABLE_TRUCK, NO_AVAILABLE_DRIVER (failed-precondition), CONTRACT_QUOTA_REACHED (resource-exhausted), mevcut UNAUTHENTICATED, INVALID_ARGUMENT, IDEMPOTENCY_CONFLICT, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Message keys `errors.<lowercase_code>`. Unity TR/EN/DE localized city/cargo/requirement adlarını stable ID ile çözer; backend English cümleleri business logic değildir. Map landscape/diğer portrait yalnız UI kararıdır.

## Operasyon maliyeti ve kararlar

Sabit maximum pool 5, selection 3, page 20. Generation mevcut implementation temel 9 receipt/foundation + pool marker checks + config/logistics + N slot read; her template için starter(3), catalog ve candidate(2..3) tekrar doğrulaması vardır. İlk marker yokluğunda ayrıca receipt+5 olası slot corruption check okunur. N+2 write (N contracts+marker+receipt), commit sonrası receipt +1 read. Acceptance 9 foundation/receipt + contract + pool(1+N) + config/logistics + starter/candidate checks; 3 write + post-commit read. Replay accept 9 read/0 write. Read foundation(7/8) + max21 query docs + en çok20 distinct pool×(1+5) point reads; indexes/empty-query minimum/retry ek maliyettir. Bu worst-case sınır üretim fiyat garantisi değildir. Gelecek ölçümle per-attempt shared context optimize edilebilir.

Global locks/counters, cron, PubSub, full scans, new dependencies veya external services yoktur. Aynı pool quota belgesinde bounded company/epoch contention vardır. Gerçek payout/start balance/currency, route data, cargo requirements, quotas, generation interval, delivery duration/reward balance ve migration rollout UNKNOWN. Real activation/payout/penalty/completion/claim, VIP ve BACKEND-07 DEFERRED. General security HOLD; 16–30 Ekim local exception, zorunlu reassessment 23 Ekim; production/deploy/migration BLOCK.

## BACKEND-07 lifecycle eki

accepted→in_progress→completed geçişleri artık delivery start/claim ile atomik uygulanır; contract terms, acceptedAt ve pool acceptedCount korunur. Historical accept replay değişmez. Delivery süreleri original offer expiry'den bağımsızdır. Bkz. [DELIVERY_CONTRACT](DELIVERY_CONTRACT.md). Failed/penalty ve real product activation hâlâ deferred.

## BACKEND-09A — explicit settlement-v2 eki

23 Ekim 2026. Yeni contract catalog schema2 costCatalogVersion/hash ekler; yeni pool/contract schema2 ve terms.settlement zorunludur. V1 terms/ID/hash/receipt ve gross-only davranış korunur. Yeni catalog synthetic-only ve acyclic economy/logistics pin'lidir. Generation tüm templates için positive net ister; geçersiz tek template bütün pool'u writes öncesi reddeder. Accept quote'u yeniden doğrular; start/claim/read pinned version drift'inde fail-closed olur. Pool max5/acceptedCount ve hash listesi aynı garantileri korur.

V2 accept ve getMyContracts DTO'larına settlement breakdown eklenir; mevcut reward gross anlamını korur, netReward decimal string'dir. Acceptance ekonomik write yapmaz. Ayrıntılar [OPERATING_COST_CONTRACT](OPERATING_COST_CONTRACT.md), [SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md). Önceki bölümde ertelenmiş olarak yazılan maliyetler artık yalnız bu sentetik net-at-claim kapsamındadır; gerçek tüketim/fiyatlar hâlâ ertelenmiştir.

## BACKEND-09B — V4 pricing eki

26 Ekim 2026. V1/V2 ve BANK-01 V3 sözleşmeleri korunur. V4 catalog/pool/contract, marketVersion/hash ve terms.market snapshot'ı ekler; gross bir kez destination/cargo market epoch'unda hesaplanır. Company/contract-epoch/slot kimliği ve acceptedCount değişmez. Acceptance/start/claim current market ile fiyat yenilemez. V4 pricing mevcut V3 bank-aware settlement kullanır; settlement V4 yoktur. Public DTO isteğe bağlı market açıklamasını içerir. Ayrıntılar [DYNAMIC_PRICING_CONTRACT](DYNAMIC_PRICING_CONTRACT.md) ve [MARKET_CONTRACT](MARKET_CONTRACT.md). Önceki ertelenmiş dynamic-economy ifadeleri tarihsel kapsamdır; gerçek oyuncu talebi ve production activation hâlâ ertelenmiştir.

## Gün 5 — Soğuk yük ve depo bonusu eki (9 Aralık 2026)

- Katalog (`v2ContractCatalog/{version}`) isteğe bağlı üst alan **`warehouseBonusPolicy:"warehouse_bonus_v1"`** alır; yalnız `schemaVersion >= 2` (settlement'lı) kataloglarda geçerlidir. Alan varsa **her template `coldChain:boolean` taşımak zorundadır**; yoksa hiçbir template `coldChain` taşıyamaz (eski kataloglar ve hash'leri değişmez).
- Politikalı katalogdan üretilen teklifin terms'i `coldChain` ve `warehouse` bloğunu taşır ([SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) Gün 5 eki). Teklif üretimi şirket tesisini read-only okur (`facility/state` + `provisioning/starterFacility` + katalog; ~3 ek point read). Bozuk tesis belgesi teklif üretimini `FAILED_PRECONDITION` ile reddeder; tesis yoksa bonus 0.
- `getMyContracts` ve `acceptContract` yanıtı: her item'da **`coldChain`** (bool; politikasız sözleşmede `false`) ve `settlement.warehouseBonusBps` / `settlement.warehouseBonus`; `settlement.netReward` bonus dahildir.
- Dev katalog `lc_dev_contract_v1` (emülatör seed'i, [backend/README.md](../../backend/README.md)) politikalıdır; bazı template'ler soğuk yüktür (`coldChain:true`).

## İ2 — Türkiye karayolu ağı eki (12 Aralık 2026)

Yeni dev katalog **`lc_dev_contract_v2`** (`schemaVersion:2`, settlement'lı, `warehouseBonusPolicy:"warehouse_bonus_v1"`). Rotalar artık katalogda sabit satır değildir; [ROAD_NETWORK_CONTRACT](ROAD_NETWORK_CONTRACT.md) ağından üretilir. `lc_dev_contract_v1` ve onun belgeleri değişmez ve seed'de kalır: eski teklif, sözleşme ve teslimatlar aynı şekilde okunur, kabul edilir ve tamamlanır. `generateCompanyContractOffers` yeni havuzları `lc_dev_contract_v2` ile üretir.

Katalog şeması (`routes` yerine `roadNetwork`):

```json
{"schemaVersion":2,"version":"lc_dev_contract_v2","approval":"synthetic_emulator_only","logisticsVersion":"lc_dev_fleet_v2","logisticsHash":"<sha256>",
 "economyVersion":"...","economyHash":"<sha256>","epochDurationMs":3600000,"offerTtlMs":3600000,"maxOffers":5,"maxAcceptedPerEpoch":5,
 "roadNetwork":{"version":"lc_tr_roads_v1","hash":"<sha256>","routeKind":"shortest","msPerDriveMinute":600,"minDurationMs":30000,"maxDurationMs":1800000},
 "cargo":[{"id":"lc_dev_general_freight_v1","unit":"kg","capability":"road_freight"}],
 "templates":[{"id":"lc_tr_job_regional_ankara_v1","originCityId":"tr-06-ankara","minKm":100,"maxKm":400,"cargoId":"lc_dev_general_freight_v1","quantity":1000,
   "rewardPerUnitPerKmMilli":1500,"xpBase":10,"xpPer100Km":3,"minLevel":1,"truckCapability":"road_freight","driverCapability":"road_driver","trailerCapability":null,"coldChain":false}],
 "costCatalogVersion":"lc_dev_operating_cost_v2","costCatalogHash":"<sha256>","warehouseBonusPolicy":"warehouse_bonus_v1"}
```

- Template `originCityId` bir il kimliği ya da `"any"`dir. Her slot için çıkış/varış çifti sunucuda seçilir: aday çiftler, en kısa yol uzunluğu `[minKm, maxKm]` aralığındaki il çiftleridir (kavşak hariç, çıkış ≠ varış); ağırlık `(5 − çıkış kademesi) × (5 − varış kademesi)` (büyük şehirler daha sık); seçim `sha256({domain:"road_route_pick_v1",companyId,epoch,slot})` ile deterministiktir. Kabulde aynı seçim ve tüm sayılar yeniden hesaplanır; fark `FAILED_PRECONDITION`.
- Dev slotları: 0 Ankara çıkışlı bölgesel (100–400 km), 1 Ankara çıkışlı bölgesel soğuk yük, 2 Ankara çıkışlı uzun yol (400–1300 km), 3 herhangi bir ilden bölgesel, 4 herhangi bir ilden uzun yol soğuk yük. Hepsi yurt içi ve ROAD.
- Kazanç formülünün biçimi aynı: `reward = quantity × rewardPerUnit`; yalnız girdi değişti: `rewardPerUnit = floor(rewardPerUnitPerKmMilli × distanceKm / 1000)`. Dev oranları: bölgesel 1500, uzun yol 2000 (aday; İ6 yeniden ayarlar).
- Sürüş süresi: rota kenarlarının `driveMinutes` toplamı (otoyol 85, devlet yolu 70, dağ geçidi 55 km/sa). Oyun süresi `durationMs = clamp(driveMinutes × msPerDriveMinute, minDurationMs, maxDurationMs)`. XP `xpBase + floor(distanceKm × xpPer100Km / 100)`.
- Teklifin `terms.route` alanları aynı kalır (`id`, `originCityId`, `destinationCityId`, `distance`, `unit:"km"`), `verification:"tr_road_network"` olur ve terms'e `routing` bloğu eklenir: `{networkVersion, networkHash, kind:"shortest", nodeIds, edgeIds, motorwayKm, mountainPass, driveMinutes, durationMs, xp}`.
- Depo bonusu: tesisin `facilityCityId` değeri (`"ankara"`) teklif üretiminde katalogdaki `legacyId` ile `tr-06-ankara`'ya çevrilir; pinlenen `terms.warehouse.facilityCityId` yeni kimliktir.

DTO (`getMyContracts` item, ek alanlar; protocolVersion 1 aynı):

- **`distanceKm`** (number): her sözleşmede `terms.route.distance` (eski sözleşmelerde de).
- **`routing`** (yalnız ağdan üretilmiş sözleşmede; eskilerde alan yok): `{"routeId":"rt-06-34-shortest","kind":"shortest","networkVersion":"lc_tr_roads_v1","nodeIds":["tr-06-ankara","tr-j-gerede",...],"edgeIds":["e-06-gerede",...],"distanceKm":478,"motorwayKm":478,"mountainPass":true,"driveMinutes":350,"durationMs":210000}`. İstemci çizgiyi `data/geo/tr-roads.json` kenarlarından kurar; süreyi gösterir, hesaplamaz.
- `originCityId` / `destinationCityId` yeni sözleşmelerde `tr-NN-ad` kimlikleridir.

## İ3 — Rota seçimi eki (12 Aralık 2026)

Yeni dev katalog **`lc_dev_contract_v3`**: İ2 şeması + `roadNetwork.routePolicy/eventPolicy/eventPolicyHash/maxReroutes`. Her teklifte 2–3 rota (`shortest`, `fastest`, `nomotorway`), terms'te `routeChoice` bloğu, `acceptContract` payload'ında isteğe bağlı `routeId`, kabul edilen belgede `selectedRouteId`, DTO'da `routeOptions` ve `selectedRouteId`. Kazanç işe (en kısa km) bağlıdır; gider, süre ve XP rotaya. Ayrıntı: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md). `lc_dev_contract_v1`/`v2` değişmez.

## İ6 — Ekonomi ayarı eki (12 Aralık 2026)

Dev üretici `lc_dev_contract_v4` kullanır: 20 dakikalık havuz (5 teklif, 5 kabul), `msPerDriveMinute` 800, `route_choice_v2` (hız primi, %150 sapma sınırı, şablon başına `minRouteOptions`), `road_events_v2`, gider kataloğu `lc_dev_operating_cost_v3`. Ayrıntı: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md) "İ6 eki". Slot 0 haritada alternatifi olmayan çiftte tek rotalı teklif verebilir (owner kararı bekliyor); `routeOptions` o zaman tek elemanlıdır. Okuma DTO'sunun diğer alanları değişmez.

## İ6b — Onaylı ekonomi ayarı eki (12 Aralık 2026)

Dev üretici yeni havuzlar için `lc_dev_contract_v5` kullanır (owner onaylı İ6b): yakın ve bölgesel işler 1,30 LGC/km, XP 10 + 2/100 km; uzun işler 400–900 km, 1,10 LGC/km, XP 12 + 2/100 km. Havuz, rota, gider ve olay kuralları v4 ile aynı. Ayrıntı: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md) "İ6b eki". `lc_dev_contract_v1`–`v4` ve onlardan çıkmış kayıtlar okunmaya devam eder. DTO değişmez.

## FB12 eki — Yük çeşidi ve ağırlık: `lc_dev_contract_v8` (14 Aralık 2026)

Owner Unity testi (geri bildirim 4): her iş "Genel Yük · 1.000 kg" gösteriyordu, soğuk işler de. Bu kasıtlı bir ürün kararı değildi. `lc_dev_contract_v1`–`v7` kataloglarında tek yer tutucu yük (`lc_dev_general_freight_v1`) ve her şablonda sabit `quantity: 1000` var (`DEV_FIRST_CONTRACT_CANDIDATES.quantity`, BACKEND-06'dan kalma emülatör adayı). `quantity` aynı zamanda kazanç formülünün çarpanıdır (`reward = quantity × floor(rewardPerUnitPerKmMilli × km / 1000)`), bu yüzden değişmedi.

### Katalog

`generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v8` ile üretir. Katalog `lc_dev_contract_v7` ile aynıdır: rota, kazanç, XP, gider, süre, havuz, `route_choice_v3`, `minRouteOptions` 1 ve depo bonusu değişmez. Şablon kimlikleri `_v8` sonekini alır. Eklenenler:

- Katalog alanı **`cargoDraw`**: `{"policy":"cargo_draw_v1","stepQuantity":500,"coldCargoIds":[...]}`. Alan varsa `cargo` listesi 1..16 olabilir (yoksa eskisi gibi 1..5). Şablon listesi 1..5 kalır.
- Şablon alanı **`cargoOptions`**: 1..8 adet `{cargoId, minQuantity, maxQuantity}`. Yalnız `cargoDraw` olan katalogda bulunur ve orada zorunludur.
- Şablonun kendi `cargoId` (ilk seçenek) ve `quantity` (1000) alanları **ödeme tabanıdır**: kazanç ve rota seçimi bunlarla hesaplanır, v7 ile birebir aynı.

Doğrulama (bozuk katalog `FAILED_PRECONDITION`):

- Her seçeneğin yükü `cargo` listesindedir. Şablonda yük tekrarlanmaz. İlk seçenek şablonun `cargoId` değeridir.
- `minQuantity` ≥ 1, `maxQuantity` ≥ `minQuantity`, ikisi de `stepQuantity` katıdır.
- Soğuk şablon (`coldChain: true`) yalnız `coldCargoIds` içindeki yükleri, diğer şablonlar yalnız onların dışındakileri çeker.
- Kapasite: logistics kataloğunda işi taşıyabilecek her araç (römorksuz işte `truck`, yük ve şablon yeteneği uyan) aynı birimde en ağır seçeneği (`maxQuantity`) taşır. En az bir araç olmalıdır.

Dev yükleri (kimlikler sabittir, istemci adlarını bu kimliklerle çözer; birim kg, adım 500 kg; yeteneğin hepsi `road_freight`):

| Küme | `cargoId` | kg |
| --- | --- | --- |
| genel (slot 0, 2, 3) | `lc_cargo_general_v1` | 1.500–5.000 |
| | `lc_cargo_textiles_v1` | 1.000–3.500 |
| | `lc_cargo_machinery_v1` | 2.500–5.000 |
| | `lc_cargo_building_v1` | 3.000–5.000 |
| | `lc_cargo_furniture_v1` | 1.000–3.000 |
| soğuk zincir (slot 1, 4) | `lc_cargo_frozen_food_v1` | 2.000–5.000 |
| | `lc_cargo_fresh_produce_v1` | 1.500–4.500 |
| | `lc_cargo_dairy_v1` | 2.000–5.000 |
| | `lc_cargo_pharma_v1` | 500–2.000 |

Üst sınır 5.000 kg'dır, çünkü dev dünyadaki her tır `lc_starter_truck` (`lc_dev_fleet_v2`, kapasite 5.000 kg). Daha ağır yük (ör. 6.000–24.000 kg) için daha büyük kapasiteli bir tır tanımı ve yeni bir filo kataloğu gerekir; bu ayrı bir karardır.

### Seçim

Her slotta yük ve ağırlık sunucuda, rota seçimiyle aynı biçimde deterministik çekilir. `h = sha256({domain:"cargo_draw_v1",companyId,epoch,slot})` alınır. Seçenek `int(h[0..13]) mod n` ile seçilir (eşit olasılık). Ağırlık `minQuantity + stepQuantity × (int(h[13..26]) mod adım sayısı)` olur. Rota seçimi ayrı bir alandır (`road_route_pick_v1` / `route_choice_pick_v1`) ve değişmez. Kabulde terms yeniden hesaplanır, yük ya da ağırlık farkı `FAILED_PRECONDITION` verir.

### Terms ve DTO

Şekil değişmez. `terms.cargo` = çekilen yük (`{id,unit,capability}`), `terms.quantity` = çekilen ağırlık. DTO'da `cargoId`, `quantity` (string, kg) ve `unit` (`"kg"`) bu değerleri taşır; `getMyDeliveries` de aynısını gösterir. Uygunluk kontrolü (`CONTRACT_INELIGIBLE`) artık gerçek ağırlığı tır kapasitesiyle karşılaştırır. Şirket Puanı yük sınıfı `road_freight` olduğundan değişmez.

**Ağırlık şimdilik yalnız sunumdur.** Kazanç, XP, gider, süre ve depo bonusu ağırlıktan bağımsızdır. Ekonomi tablosu ve İ6b hedefleri değişmez (`tools/i6-sim --days 14 --summary` v7 ile aynı kilometre taşlarını verir; ölçüm v2-ekonomi-tablosu.md "FB12").

`lc_dev_contract_v1`–`v7` belgeleri değişmez. Onlardan çıkmış teklif, sözleşme ve teslimatlar `lc_dev_general_freight_v1` · 1.000 kg ile okunur, kabul edilir ve ödenir (emülatör testi `contractV8.emulators.test.mjs`).

## Şehir karakteri eki — `lc_dev_contract_v10` (24 Aralık 2026, sahibin kararı)

Durum: IMPLEMENTED, yalnız emülatör (`docs/design/sehir-karakteri-plani.md`). Her şehrin bir öne çıkan kuru, bir öne çıkan soğuk yükü vardır ve o şehirden **çıkan** işlerde bu yük daha sık çekilir. Değişen tek şey bir slotta hangi yükün (ve ona bağlı hangi ağırlığın) göründüğüdür.

### Katalog

`NEW_OFFER_CONTRACT_VERSION` = `lc_dev_contract_v10` (25 Aralık'tan beri `lc_dev_contract_v11`): geliştirici komutu ve sunucunun kendi üretimi yeni havuzları bununla kurar. Katalog `lc_dev_contract_v9` ile aynıdır (rota, kazanç, XP, gider, süre, havuz, `route_choice_v3`, `road_events_v3`, depo bonusu, slotların kuru/soğuk ayrımı); şablon kimlikleri `_v10` sonekini alır. Farklar:

- Yeni yük **`lc_cargo_dry_food_v1`** (kuru gıda): `kg`, `road_freight`, 1.500–5.000 kg. Kuru slotların (0, 2, 3) `cargoOptions` listesinin **sonuna** eklenir. Ödeme tabanı (ilk seçenek `lc_cargo_general_v1` ve `quantity` 1000) değişmez, bu yüzden kuru gıdanın ücreti diğer kuru yüklerle aynı kuraldadır. Yük sınıfı da aynıdır (`road_freight`, Şirket Puanı "genel").
- **`cargoDraw`** yeni biçimi:

```json
{"policy":"cargo_draw_v2","stepQuantity":500,"coldCargoIds":["…"],"typicalShareBps":5000,
 "cityCargo":[{"cityId":"tr-01-adana","dryCargoId":"lc_cargo_textiles_v1","coldCargoId":"lc_cargo_fresh_produce_v1"}, …]}
```

Doğrulama (bozuk katalog `FAILED_PRECONDITION`; `cargo_draw_v1` kuralları aynen geçerlidir, ek olarak):

- `cargo_draw_v1` kataloğu `typicalShareBps` ve `cityCargo` taşımaz; `cargo_draw_v2` ikisini de taşır.
- `typicalShareBps` 1..10000.
- `cityCargo` şehir kimliği sırasındadır, kimlik tekrarlanmaz ve küme yol ağının şehir kümesiyle birebir aynıdır (81 il).
- `dryCargoId` `cargo` listesinde olup `coldCargoIds` içinde değildir; `coldCargoId` `coldCargoIds` içindedir.
- Her şablonun en az iki `cargoOptions` seçeneği vardır ve tablodaki her şehrin o şablona uyan yükü (soğuk şablonda `coldCargoId`, diğerlerinde `dryCargoId`) bu seçeneklerdendir.

### Seçim

`h = sha256({domain:"cargo_draw_v2",companyId,epoch,slot})`. Öne çıkan yük, teklifin **çıkış şehrine** (`route.originCityId`) göre tablodan alınır.

1. `int(h[0..13]) mod 10000 < typicalShareBps` ise yük = öne çıkan yük.
2. Değilse yük = öne çıkan yük çıkarılmış `cargoOptions` listesinde `int(h[26..39]) mod (n − 1)` (diğerleri eşit olasılık).
3. Ağırlık v1'deki gibi: `minQuantity + stepQuantity × (int(h[13..26]) mod adım sayısı)`.

%50 payla: kuru slotta öne çıkan yük %50, diğer beş tür %10'ar; soğuk slotta öne çıkan yük %50, diğer üç tür yaklaşık %16,7'şer. Rota seçimi yükten önce ve ayrı yapılır, değişmez. Kabulde terms, teklifin kendi kataloğuyla yeniden hesaplanır.

### Değişmeyenler

- **Eski teklifler:** `lc_dev_contract_v1`–`v9` belgeleri değişmez. Onlardan çıkmış teklif, sözleşme ve teslimatlar kendi kataloglarıyla (v8 ve v9 için `cargo_draw_v1`) okunur, kabul edilir ve ödenir. Güncel epoch'un havuzu v9 ile kurulmuşsa o epoch bitene kadar kalır; sonraki havuz v10'dur.
- **Soğuk yük dengesi:** soğuk slotlar şablonla sabittir (1 ve 4: 5 teklifin 2'si). Soğuk oda ve depo bonusu kuralı değişmez.
- **Yeni oyuncunun ilk işleri:** çıkış, varış, rota, kazanç, XP, gider ve süre v9'daki ile aynıdır; yalnız yük ve ağırlık değişebilir. En ağır seçenek 5.000 kg kalır, başlangıç tırı hepsini taşır.
- **Terms ve DTO:** şekil değişmez. Şehirlerin öne çıkan yükleri istemciye `getMyCityState` ile gider (CITY_UNLOCK_CONTRACT §7); istemci tabloyu kendi içinde tutmaz.

### Tablo

| `cityId` | `dryCargoId` | `coldCargoId` |
| --- | --- | --- |
| `tr-01-adana` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-02-adiyaman` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-03-afyonkarahisar` | `lc_cargo_building_v1` | `lc_cargo_frozen_food_v1` |
| `tr-04-agri` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-05-amasya` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-06-ankara` | `lc_cargo_machinery_v1` | `lc_cargo_pharma_v1` |
| `tr-07-antalya` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-08-artvin` | `lc_cargo_furniture_v1` | `lc_cargo_frozen_food_v1` |
| `tr-09-aydin` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-10-balikesir` | `lc_cargo_dry_food_v1` | `lc_cargo_frozen_food_v1` |
| `tr-11-bilecik` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-12-bingol` | `lc_cargo_textiles_v1` | `lc_cargo_dairy_v1` |
| `tr-13-bitlis` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-14-bolu` | `lc_cargo_furniture_v1` | `lc_cargo_frozen_food_v1` |
| `tr-15-burdur` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-16-bursa` | `lc_cargo_machinery_v1` | `lc_cargo_frozen_food_v1` |
| `tr-17-canakkale` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-18-cankiri` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-19-corum` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-20-denizli` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-21-diyarbakir` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-22-edirne` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-23-elazig` | `lc_cargo_building_v1` | `lc_cargo_frozen_food_v1` |
| `tr-24-erzincan` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-25-erzurum` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-26-eskisehir` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-27-gaziantep` | `lc_cargo_textiles_v1` | `lc_cargo_frozen_food_v1` |
| `tr-28-giresun` | `lc_cargo_dry_food_v1` | `lc_cargo_frozen_food_v1` |
| `tr-29-gumushane` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-30-hakkari` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-31-hatay` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-32-isparta` | `lc_cargo_furniture_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-33-mersin` | `lc_cargo_dry_food_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-34-istanbul` | `lc_cargo_textiles_v1` | `lc_cargo_pharma_v1` |
| `tr-35-izmir` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-36-kars` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-37-kastamonu` | `lc_cargo_furniture_v1` | `lc_cargo_dairy_v1` |
| `tr-38-kayseri` | `lc_cargo_furniture_v1` | `lc_cargo_frozen_food_v1` |
| `tr-39-kirklareli` | `lc_cargo_building_v1` | `lc_cargo_pharma_v1` |
| `tr-40-kirsehir` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-41-kocaeli` | `lc_cargo_machinery_v1` | `lc_cargo_pharma_v1` |
| `tr-42-konya` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-43-kutahya` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-44-malatya` | `lc_cargo_dry_food_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-45-manisa` | `lc_cargo_machinery_v1` | `lc_cargo_frozen_food_v1` |
| `tr-46-kahramanmaras` | `lc_cargo_textiles_v1` | `lc_cargo_frozen_food_v1` |
| `tr-47-mardin` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-48-mugla` | `lc_cargo_building_v1` | `lc_cargo_frozen_food_v1` |
| `tr-49-mus` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-50-nevsehir` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-51-nigde` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-52-ordu` | `lc_cargo_dry_food_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-53-rize` | `lc_cargo_dry_food_v1` | `lc_cargo_frozen_food_v1` |
| `tr-54-sakarya` | `lc_cargo_machinery_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-55-samsun` | `lc_cargo_machinery_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-56-siirt` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-57-sinop` | `lc_cargo_furniture_v1` | `lc_cargo_frozen_food_v1` |
| `tr-58-sivas` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-59-tekirdag` | `lc_cargo_textiles_v1` | `lc_cargo_pharma_v1` |
| `tr-60-tokat` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-61-trabzon` | `lc_cargo_dry_food_v1` | `lc_cargo_frozen_food_v1` |
| `tr-62-tunceli` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-63-sanliurfa` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-64-usak` | `lc_cargo_textiles_v1` | `lc_cargo_dairy_v1` |
| `tr-65-van` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-66-yozgat` | `lc_cargo_dry_food_v1` | `lc_cargo_dairy_v1` |
| `tr-67-zonguldak` | `lc_cargo_building_v1` | `lc_cargo_frozen_food_v1` |
| `tr-68-aksaray` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-69-bayburt` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-70-karaman` | `lc_cargo_dry_food_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-71-kirikkale` | `lc_cargo_machinery_v1` | `lc_cargo_dairy_v1` |
| `tr-72-batman` | `lc_cargo_textiles_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-73-sirnak` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-74-bartin` | `lc_cargo_furniture_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-75-ardahan` | `lc_cargo_general_v1` | `lc_cargo_dairy_v1` |
| `tr-76-igdir` | `lc_cargo_general_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-77-yalova` | `lc_cargo_machinery_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-78-karabuk` | `lc_cargo_building_v1` | `lc_cargo_dairy_v1` |
| `tr-79-kilis` | `lc_cargo_dry_food_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-80-osmaniye` | `lc_cargo_building_v1` | `lc_cargo_fresh_produce_v1` |
| `tr-81-duzce` | `lc_cargo_furniture_v1` | `lc_cargo_frozen_food_v1` |

Neden bu yükler: `docs/design/sehir-karakteri-plani.md`.

## Tır sayısıyla büyüyen havuz eki — `lc_dev_contract_v11` (25 Aralık 2026, sahibin kararı)

Durum: IMPLEMENTED, yalnız emülatör; sayılar 25 Aralık'ta sahip tarafından onaylandı. İki sorun: (1) havuz tır sayısından bağımsız 5 işti, ikinci tır yarı boş, dördüncü tır %70 boş duruyordu; (2) aynı rotalar listelerde sık tekrarlanıyordu.

### Katalog

`NEW_OFFER_CONTRACT_VERSION` = `lc_dev_contract_v11`. Slot 0–4 `lc_dev_contract_v10` ile aynıdır (ödeme, XP, gider, süre, km aralığı, yük, şehir karakteri); şablon kimlikleri `_v11` sonekini alır. Yol olayları `road_events_v4`'tür (ROUTE_CHOICE_CONTRACT "Olay çeşitleri eki"). Eklenen alan:

```json
"offerPool":{"policy":"offer_pool_v1","baseOffers":5,"offersPerExtraTruck":2,"recentPools":3,"freshWeight":6}
```

`offerPool` taşıyan katalogda en çok 12 şablon olur; `templates.length = maxOffers = maxAcceptedPerEpoch` (v11'de 11). `offerPool` yoksa eski sınır (5) geçerlidir.

- **Havuzun büyüklüğü** = `min(maxOffers, baseOffers + offersPerExtraTruck × (tır sayısı − 1))`: 1 tır 5, 2 tır 7, 3 tır 9, 4 ve üstü 11. Tır sayısı şirketin `assets` altındaki tırlarıdır, üretim transaction'ında okunur. Havuz ilk N şablondan kurulur; marker'ın `maxAcceptedPerEpoch` değeri N'dir, yani listedeki her iş alınabilir.
- **Ek slotlar:** 5 yakın (merkez, kuru), 6 bölgesel (her yer, soğuk), 7 bölgesel (merkez, kuru), 8 uzun (her yer, kuru), 9 bölgesel (merkez, soğuk), 10 bölgesel (her yer, kuru). Her büyüklükte işlerin en az yarısı merkezden çıkar (3/5, 4/7, 5/9, 6/11), yaklaşık dörtte biri–beşte ikisi soğuktur (2/5, 3/7, 3/9, 4/11). Bir ek slot kendi kademesinin ödeme, XP ve km kuralını kullanır; iş başına kazanç değişmez.

### Rota çeşitliliği (`route_variety_v1`, yalnız merkezi olan şirkette)

1. Yeni şehir garantisinin rotaları (CITY_UNLOCK_CONTRACT §8a) önce ayrılır, değişmez.
2. **Bir listede aynı rota iki kez çıkmaz.** Slotun km aralığında listede olmayan aday kalmadıysa aralığa en yakın, listede olmayan üç açık rotadan biri aynı ağırlıklarla çekilir; o da yoksa (çok az açık şehir) tekrar serbesttir. İş sayısı hiçbir zaman düşmez.
3. **Son 3 listenin rotaları seyrekleşir:** adayın şehir ağırlığı `freshWeight^k` ile çarpılır; `k` rotanın en son görüldüğü listenin yaşıdır (en yeni liste 0, hiçbirinde yoksa 3).

Seçim özeti `sha256({domain:"road_route_pick_v3",companyId,epoch,slot})`; şirket kimliğine bağlı olduğundan aynı merkezdeki iki oyuncunun listeleri farklıdır.

Girdi teklifte sabitlenir ve kabul aynı girdiyle yeniden hesaplar: `terms.routeVariety = {"policy":"route_variety_v1","listed":["rt-06-34-shortest",…],"recent":[{"routeIds":[…]},…]}` (`recent` en yeni liste önce; her liste sıralı ve tekrarsız). İstemciye gitmez. Son listeler `state/offerHistory` belgesindedir (`{schemaVersion:1,companyId,pools:[{epoch,routeIds}],updatedAt}`, en çok 3 havuz, yalnız sunucu). Maliyet: havuz başına bir okuma, bir yazma ve tırların sorgusu. Belge yoksa (ilk havuz, v10'dan geçiş) ağırlık etkisizdir; bozuk belge havuzu reddeder.

### Yeni tır, açık havuz

`buyTruckWithDriver`, `buyVehicle` ve `claimTeamGift` (2 Ocak 2027) başarılı olunca sunucu, o an açık havuza (uzamış önceki havuz dahil) yeni tırın işlerini hemen ekler (`extendContractOffers`, anahtar `auto_extend_e{epoch}_t{tır}`; callable değildir). Eklenen teklifler havuzun kuruluş ve bitiş zamanını taşır, listedeki rotaları tekrarlamaz ve `maxAcceptedPerEpoch` birlikte artar. Ekleme satın almanın sonucunu hiçbir zaman değiştirmez; hata `offer_refresh_failed` (`step: "extend"`) olarak loglanır ve sonraki havuz zaten doğru büyüklükte kurulur. v10 ve eski havuzlara ekleme yapılmaz. İstemci satın almadan sonra `getMyContracts`'ı bir kez yeniden okur.

### Ölçüm (25 Aralık, 30 günlük benzetim ve 24 havuz)

| | v10 | v11 |
|---|---|---|
| Tırların yolda olduğu süre, 4 tır (son hafta; hafif / ortalama / yoğun oyuncu) | %40 / %32 / %49 | %81 / %62 / %79 |
| Aktif LGC/saat, son hafta | 73.800 / 58.700 / 89.600 | 153.900 / 117.600 / 153.500 |
| 2. tır günü | 6 / 3 / 2 | 6 / 3 / 2 |
| 4. tır günü | 17 / 8 / 5 | 15 / 7 / 4 |
| Önceki listeden tekrar (1 tır, dört merkez) | %28–46 | %13–23 |

Tır sayısı arttıkça tekrar doğal olarak artar (4 tırda, 11 açık şehirle %45–53): merkezden çıkan 6 işin ancak 10 varışı vardır. Yeni şehir açmak çeşidi büyütür.

## Sunucunun kendi teklif üretimi (22 Aralık sahip kararı)

Bu ek, yukarıdaki "public generator/refresh endpoint yoktur", "internal scheduler/activation yoktur" ve getMyContracts'taki "generation/repair/write yoktur" cümlelerini daraltır: istemci hâlâ teklif üretemez ve yeni bir komut yoktur, ama **sunucu** iki yerde kendisi üretir. İkisi de aynı iç fonksiyonu (`ensureContractOffers`, `offerRefresh.ts`) ve mevcut `generateContractOffers` havuz kurallarını kullanır (epoch, sabit marker yolu, atomik create, deterministik slot).

### Ne zaman üretilir

Üretim yalnız şu dördü birlikteyken denenir; biri yoksa hiçbir şey yazılmaz ve neden sayılmaz:

1. Şirket ve ekonomi hazır (`initializeCompanyEconomy`).
2. Başlangıç filosu hazır (`provisionCompanyStarterFleet`). Teklifler `starter_truck` ve `starter_driver`'ı öneri olarak yazar; yolda olmaları üretimi durdurmaz (23 Aralık).
3. **Merkez seçilmiş** (`state/cities`, CITY_UNLOCK_CONTRACT §6a). Teklifler yalnız açık şehirler arasında olur: çıkış ve varış açık şehirlerdendir (8 başlangıç ∪ merkez ∪ ücretsiz komşular ∪ parayla açılanlar), kademe yedeği en yakın açık şehirdir ve açık küme terms'e pinlenir (§8). Merkezi olmayan oyuncuya otomatik teklif üretilmez (§8 merkezsiz teklifleri 81 ile sınırsız bırakır; bunu otomatik yapmamak için). İstemci ilk açılışta merkez seçtirir (Ş9).
4. Şirketin **güncel epoch'unda havuzu yok**. Havuz 20 dakikalık epoch'a bağlıdır ve TTL epoch süresine eşittir (`DEV_CONTRACT_V4_POOL`), yani önceki epoch'ların teklifleri epoch sonunda biter. "Açık teklif eşiği" bu yüzden **1**'dir: güncel epoch'ta havuz yoksa açık teklif 0'dır ve üretilir. Havuz varken (içindeki teklifler kabul edilmiş olsa da) aynı epoch'ta ikinci havuz kurulamaz; yeni teklif en geç bir sonraki epoch'ta (≤ 20 dk) gelir. Daha yüksek bir eşik bu tasarımda daha erken üretim yapamaz. İstisna: önceki epoch'un havuzu geç kurulduğu için uzamışsa (aşağıda "Geç kurulan havuz uzar") bu epoch'ta havuz kurulmaz.

Yol ağı kataloğu `NEW_OFFER_CONTRACT_VERSION`'dır (25 Aralık kararıyla `lc_dev_contract_v11`, "Tır sayısıyla büyüyen havuz eki"; öncesinde `lc_dev_contract_v10`; `generateCompanyContractOffers` ile aynı katalog). Yurt içi karayolu kuralı korunur: ağ yalnız Türkiye'nin 81 ilidir.

**Filo kataloğu geçişi:** `lc_dev_contract_v2`+ katalogları filonun `lc_dev_fleet_v2`'ye geçirilmiş olmasını ister (`assertLogisticsRepinComplete`). İstemcinin ilk kurulum zinciri bu geçişi yapamaz (`repinCompanyLogisticsCatalog` callable değildir). Bu yüzden `ensureContractOffers`, başlangıç filosu hazır ve geçiş işareti (`provisioning/logisticsCatalogRepin`) yokken önce mevcut iç geçiş komutunu sabit anahtarla çalıştırır, sonra havuzu kurar. Geçiş kendi BACKEND-03 receipt'iyle idempotenttir ve yalnız aynı iki başlangıç varlığının katalog sürümünü değiştirir (`seed:emulator-player` bugün aynı komutu çalıştırır).

### Nerede

- **Kurulumda (karar 1): `selectHeadquarters` başarısından hemen sonra.** Teklifler ekonomi, filo (ve geçişi), depo bonusu için tesis ve açık şehirler için merkez ister; istemcinin sözleşme sırasında (`createCompany` → `initializeCompanyEconomy` → filo ve tesis → `selectHeadquarters`, CLIENT_CONTRACTS "First setup") bunların hepsinin hazır olduğu ilk komut `selectHeadquarters`'tır. Tesis kurulmadan üretilen havuz depo bonusunu pinlemezdi; merkezsiz havuz açık şehir süzgecini atlardı. Üretim komutun kendi transaction'ından **sonra**, ayrı transaction'larda yapılır (komut içinde komut yoktur); sonucu ve receipt'i değiştirmez, üretim hatası komutu başarısız yapmaz. Aynı anahtarla replay de üretimi dener (havuz varsa hiçbir şey yazmaz).
- **Okumada (karar 2): `getMyContracts`'ın ilk sayfası** (`after` yokken), okuma transaction'ından **önce** `ensureContractOffers`'ı çağırır; böylece yeni havuz aynı okumada görünür. Sonraki sayfalar üretmez.

Merkez başka bir sırayla seçildiyse (filo veya tesisten önce), ilk `getMyContracts` okuması üretimi yapar.

Merkezli oyuncunun havuzu CITY_UNLOCK_CONTRACT §8a'ya göre kurulur (22 Aralık, seçenek B): 5 tekliften 3'ü merkezden çıkar (depo bonusu bunlara), 2'si açık şehirler arasındadır; ilk sevkiyat bonusu bekleyen şehirlere her havuzda merkezden iş gelir (en çok iki şehir, fazlası epoch ile döner). 81 merkez için simülasyon: `docs/backend/teklif-merkez-simulasyonu.md`.

### Geç kurulan havuz uzar (22 Aralık sahip kararı)

Kısa ömürlü teklif olmasın diye: sunucunun kendi üretimi (`ensureContractOffers`; kurulumda ve okumada) epoch'un bitmesine **5 dakikadan az** kala havuz kurarsa, o havuzun teklifleri **bir sonraki epoch'un sonuna kadar** geçerlidir.

- Kalan süre = `(epoch + 1) × 20 dk − şimdi` (sunucu saati, üretim transaction'ındaki saat). Kalan < 300000 ms ise havuz uzar: marker `offerTtlMs = 2 × epochDurationMs` (2400000), her teklif `expiresAt = (epoch + 2) × 20 dk`. Kalan tam 5 dk ya da fazlaysa (epoch başı dahil) havuz bugünkü gibidir (`offerTtlMs = epochDurationMs`). Sınır örnekleri: epoch'un 15:00'inde (kalan tam 5:00) uzamaz; 15:01'inde (kalan 4:59) uzar.
- Kural `expiresAt = epoch × epochDurationMs + offerTtlMs` aynen kalır; havuz okuması `offerTtlMs`'yi en çok `2 × epochDurationMs` kabul eder. Teklifin kendisi (terms, slot, epoch) değişmez; yalnız bitiş zamanı uzar.
- **Bir sonraki epoch'ta ikinci havuz yok.** Uzamış havuz iki epoch'luk tek havuzdur: en çok 5 teklif ve 5 kabul (`maxAcceptedPerEpoch`). Sonraki epoch'ta ön kontrol önceki epoch'un marker'ını da okur ve uzamışsa üretmez. Yarışa karşı üretim transaction'ı iki yönlü okur: her havuz önceki epoch'un marker'ını okur ve o uzamışsa FAILED_PRECONDITION verir (geliştirici komutu dahil); uzayacak havuz sonraki epoch'un marker'ını okur ve varsa kurulmaz. Okunan belgeler transaction'da kilitlendiği için ikisi birlikte commit edemez. Yeni havuz `epoch + 2`'de kurulur.
- Hız sınırı korunur: epoch başına en çok bir havuz; uzamış havuz iki epoch'a bir havuz sayılır.
- Geliştirici komutu (`generateCompanyContractOffers`) ve `seed:emulator-offers` uzatmaz (seed zaten epoch'ta 5 dakikadan az kaldıysa sonraki epoch'u bekler); yalnız önceki epoch'un uzamış havuzu varken kurmaz.

### Okuma–komut ayrımı

Canlıda okumalar açıkken komutlar LIVE_HOLD'dadır (CLIENT_CONTRACTS). Üretim bu yüzden istemcinin komutu değil, **okumanın sunucu tarafındaki yan etkisidir**: istemci yalnız `getMyContracts` okur, isteğin biçimi ve yanıtın şekli değişmez (`{items,nextCursor}`). Okumanın kendi transaction'ı `readOnly` kalır; üretim ondan önce ayrı, yazan transaction'larda olur ve yalnız sunucunun belirlediği planı kullanır (katalog, epoch, aday varlıklar istemciden gelmez; payload boştur).

### İdempotency ve eşzamanlılık

- Anahtarlar sunucunundur ve deterministiktir: havuz `auto_offers_e{epoch}`, filo geçişi `auto_repin_fleet_v2` (oyuncunun `commands` receipt'leri; 30 gün TTL, COMMAND_CONTRACT).
- Aynı epoch'ta iki eşzamanlı okuma aynı anahtarla aynı komutu çalıştırır: biri commit eder, diğeri receipt'i replay eder ya da havuzu görür; havuz marker'ı (`contractPools/epoch_{epoch}`) aynı transaction'da `create` edildiği için **ikinci havuz imkânsızdır**.
- Aynı epoch'ta havuz başka bir anahtarla kurulmuşsa (`generateCompanyContractOffers`, `seed:emulator-offers`) otomatik üretim ön kontrolde durur; yarışta kaybederse FAILED_PRECONDITION alır ve okuma bunu yok sayar.

### Hız sınırı

Şirket başına **epoch başına en çok bir havuz** (20 dakikada bir, günde en çok 72). Bu sınır ayrı bir sayaçla değil, epoch'a bağlı sabit marker yolu ve aynı transaction'daki `create` ile sağlanır. Okumanın kendisi mevcut okuma hız sınırının (READ_RATE_LIMITED) arkasındadır; otomatik üretim komut hız sınırı sayacına yazmaz.

### Maliyet

Her ilk sayfa okumasında ön kontrol 5 belge okur (güncel ve önceki epoch'un havuz marker'ları, `state/cities`, filo ve geçiş işaretleri; transaction dışında). Havuz varsa ya da merkez yoksa başka bir şey olmaz. Üretim epoch başına bir kez: bir yazma transaction'ı (5 teklif + marker + receipt), ilk seferde ayrıca filo geçişi.

### Hata

Üretim hatası okumayı **asla** başarısız yapmaz: hata yakalanır, `offer_refresh_failed` (yalnız sabit adım adı ve hata kodu; UID, şirket kimliği ya da ham metin yok) olarak loglanır ve okuma mevcut tekliflerle normal döner. Bozuk durum okumada yine bugünkü gibi hata verir (okuma kendi doğrulamasını yapar). Komut tarafında da aynı: `selectHeadquarters` sonucunu üretim hatası değiştirmez.

### Geliştirici komutu

`generateCompanyContractOffers` emülatörde kalır; canlıda yoktur. Bugünkü zorunluluk: canlı giriş noktası yalnız `LIVE_CALLABLES`'ı export eder ve bu callable `LIVE_CLOSED_CALLABLES`'tadır (`liveCallables.ts`; `tests/liveLaunch.unit.test.mjs` her export'un tam olarak bir listede olduğunu sabitler). Komutun kendisi de `assertLocalEnvironment(…, true)` ile yalnız Functions emülatöründe çalışır. Otomatik üretim bu callable'ı kullanmaz.

### Canlıda

Bugün canlıda teklifleri yenileyen başka bir mekanizma yoktur (zamanlanmış fonksiyon, worker, trigger yok; eski repo `logisticoreyeni` teklifleri istemcide üretiyordu ve zamanlayıcıları piyasa/sıralama içindir). Canlı geçişte teklif kataloğu, yol ağı ve filo v2 kataloğu canlı Firestore'da bulunmalıdır; bu ve bu ek canlı geçiş kontrol listesinde **zorunlu** maddedir (`docs/release/canli-gecis-kontrol-listesi.md`).

## Mantıklı dünya eki — `lc_dev_contract_v12` (26 Aralık 2026)

`lc_dev_contract_v11`'in aynısı, yalnız `eventPolicy: road_events_v5` (ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"). Fiyat, havuz boyu, rota çeşitliliği ve şehir karakteri değişmez. Verilmiş v11 teklifleri ve teslimatları `road_events_v4` ile biter.
