# COMMERCE_CONTRACT — BACKEND-08B

23 Ekim 2026. **IMPLEMENTED: synthetic-emulator-only**. Project demo-logisticore-local; trusted Auth, canonical company, fail-closed guards ve default-deny Rules. Gerçek DEV/PROD/deploy/migration BLOCK. Bütün sayısal örnekler sentetiktir.

## Authority ve konfigürasyon

Client yalnız offerId intent gönderir. Fiyat, owner, level, stats, target, config ve zaman server tarafından belirlenir. Teklifleri `refreshMyAcquisitionOffers` komutu üretir (aşağıda "Mağaza eki"); ne üretileceğine sunucu karar verir. Generic spend/grant endpoint yoktur. Read işleminden teklif veya ücretsiz asset üretilmez.

`v2CommerceCatalog/{version}` strict schema:
`schemaVersion:1,version,approval:synthetic_emulator_only,economyVersion,economyHash,rulesVersion,logisticsVersion,logisticsHash,items`.

Mevcut economy config/hash/rulesVersion ve logistics **v2** version/hash ile tam bağ gerekir. Items 1..32 unique ID:
`{id,kind,catalogId,price,requiredLevel,expectedLevel}`.
Kind yalnız buyVehicle/hireDriver/acquireTrailer/openWarehouse/upgradeWarehouse/buyTruckWithDriver (son türün ek alanları: "Mağaza eki"). Price positive safe integer minor units, economy.maxBalance üst sınırı; ücretsiz offer yoktur. RequiredLevel 1..configured threshold count. Asset kind catalog tarafından doğrulanır; driver qualification ve trailer capabilities/capacity mevcut v2 tanımından gelir, client stats yoktur. Asset expectedLevel=0. Warehouse open expectedLevel=0 ve catalog level1; upgrade expectedLevel≥1 ve target definition level=expected+1. Bunlar sentetik versiyonun açık koşullarıdır; production price/capacity/qualification/unlock default'u yoktur.

Immutable katalog in-place değiştirilmez. Hash drift/missing/unapproved config fail-closed. Yeni onaylı version ayrı document olarak yayınlanmalıdır; bu faz publisher/migration uygulamaz.

## Şirket teklifi

Path `v2Companies/{companyId}/acquisitionOffers/{offerId}`, strict fields:
`schemaVersion:1,offerId,companyId,catalogVersion,catalogHash,itemId,kind,price,currency,scale,requiredLevel,expectedLevel,targetId,sourceId,createdAt,expiresAt,status`.
Yalnız consumed durumunda ayrıca `consumedAt,operationId`. Available'da bu alanlar yasaktır. Price/kind/requirements tam pinned item ile, currency/scale canonical economy ile eşleşir. Timestamps server-owned Firestore Timestamp, created<expires, azami7 gün teknik TTL bound (oyun teklif süresi kararı değildir). İşlem anında `createdAt <= trustedNow < expiresAt`; exact expiry reddedilir. ConsumedAt bu aralık içinde olmalı. Expired available teklif silinmez/yenilenmez.

Asset target ID SHA-256 canonical `{domain:commerce_v1,companyId,offerId}`. Model ID inventory ID değildir; iki ayrı teklif aynı modelden iki ayrı asset sağlar. Source `commerce_{hash}`; aynı offerId config/item değiştirerek tekrar kullanılamaz. Warehouse target mevcut SHA-256 `{cityId,type}` ve company collection scope. Bu local policy nihai şehir başına depo ürün kararı değildir.

## Mutation API

(Altıncısı `buyTruckWithDriver`: "Mağaza eki".)

LOCAL authenticated callables, us-central1/maxInstances1:
`buyVehicle`, `hireDriver`, `acquireTrailer`, `openWarehouse`, `upgradeWarehouse`.

Aynı request biçimi:
```json
{"protocolVersion":1,"idempotencyKey":"synthetic_purchase_001","payload":{"offerId":"synthetic_offer_001"}}
```
Payload exactly offerId; extra price/owner/UID/company/level/time/config/target reddedilir. Endpoint kind ile teklif kind aynı olmalıdır. Protocol/idempotency formatı COMMAND_CONTRACT ile aynıdır.

Result: `{offerId,kind,targetId,status:consumed,price:<decimal minor-unit string>,currency,scale,balance:<decimal minor-unit string>,operationId}`. Zarf protocolVersion/serverTime/result. Command serverTime receipt committedAt'ten gelir ve replay'de **aynıdır**; current server clock olarak kullanılmaz.

Resolver: readFoundation UID/company/identity/economy/legacy/migration + starter integrity + offer/catalog/target + permanent claim/ledger. Eligible fresh apply: available, trusted expiry, required level, target prerequisites, yeterli wallet. Bütün reads ve bounded calculation bitince tek write phase çalışır:

1. Asset create veya warehouse create/update.
2. Ortak planEconomyMutation ile exact signed debit, canonical wallet/progression, ledger ve claim.
3. Offer consumed/consumedAt/operationId.
4. executeCommand durable receipt.

Nested transaction veya write sonrası read yok. Retry planı aynı attempt içinde yeniden hesaplar; external side effect yok. XP delta0, derived level aynı; common economy writer progression.updatedAt'i yeniler fakat XP ödülü vermez. Claim schema mevcut source/operation/config/committedAt; ledger reason commerce_purchase, delta=-price, balanceAfter ve currency/scale. Operation ID mevcut SHA-256(companyId+':'+source). TTL/pruning/repair yok.

## Asset ve warehouse invariants

Truck/driver/trailer mevcut asset schema1 ile create-only: canonical owner, logistics version/hash/catalogId, operational, assignmentId=null, acquiredAt serverTimestamp. Starter asset/marker'a yazılmaz. Existing target overwrite edilmez. Aktif delivery/assignment satın alma ile değiştirilmez. Yeni asset'ler mevcut validateAsset/eligibility/prepareAssignment/start/claim tarafından doğrudan kullanılabilir.

Warehouse open existing strict schema1, level1, usedCapacity0; ücret zorunlu ve duplicate city/type reddedilir. Upgrade stable ID/owner/city/type/status/acquiredAt/usedCapacity korur; yalnız catalogId/version/hash, level ve aynı capacityModelId güncellenir. Current warehouse eski immutable katalogla doğrulanır, sonra yeni definition için expected old level, one-step transition, operational status, **capacity shrink olmaması** ve used≤newMax kontrol edilir. Aynı katalogdaki farklı tanım veya ayrı immutable katalog version kullanılabilir; mevcut şema extension/migration gerekmez. Next catalog aynı city/type ID'ye bağlanmalıdır. Stale offer/skip/model change/corruption fail-closed.

## Replay, hata ve recovery

Same key+intent original result ve committed serverTime; different valid intent IDEMPOTENCY_CONFLICT. Different key+same consumed offer ikinci debit/grant yapamaz. Distinct offers bağımsızdır ama ortak wallet transaction contention ile korunur; overspend/negative balance yok.

Bu fazın resolver'ı replay'de de consumed teklifin canonical target ve permanent claim/ledger bütünlüğünü doğrular. Asset atanmış/out_of_service olabilir; historical purchase bunu değiştirmez. Warehouse legitimate sonraki yükseltmelerde replay geçerli kalır. Silinmiş/bozuk asset, kayıp claim/ledger veya config drift halinde historical replay de fail-closed olur; receipt repair/grant yoktur. Kayıp post-commit response için aynı key ile tekrar çağırın. Corrupt kayıtlar ayrı yetkili recovery gerektirir, client yeni key ile bypass edemez.

Yeni structured error codes: OFFER_CONSUMED, OFFER_NOT_ACTIVE, STARTER_FLEET_PENDING, ACQUISITION_LEVEL_REQUIRED, ACQUISITION_INELIGIBLE, WAREHOUSE_UPGRADE_INVALID, ACQUISITION_TARGET_EXISTS, INSUFFICIENT_FUNDS; mevcut OFFER_EXPIRED, FAILED_PRECONDITION, MIGRATION_REQUIRED, INVALID_ARGUMENT, UNAUTHENTICATED, IDEMPOTENCY_CONFLICT, RETRY_LATER, INTERNAL korunur. `errors.<lowercase_code>` TR/EN/DE localization key; path/stack/admin detay yok.

## getMyAcquisitionOffers

Request `{protocolVersion:1,limit?:1..20,after?:safeDocumentId}`; default20, document-ID ascending, limit+1 lookahead. Arbitrary UID/company/status query yok. Economy ready zorunlu; sağlam ancak starter pending company için teklifler ineligible, boş collection items[]. Max20 DTO:
`offerId,kind,itemId,catalogId,targetId,price,currency,scale,requiredLevel,expectedLevel,cityId,nextLevel,catalogVersion,logisticsVersion,rulesVersion,createdAt,expiresAt,status,expired,eligible,ineligibilityCode`.

Price decimal minor-unit string. City/nextLevel nonwarehouse için null. Status consumed ise eligible=false. Eligibility sunucu saati, wallet/level/starter ve warehouse/target koşullarından türetilir; satın alma garantisi değildir, mutation yeniden doğrular. Corrupt state satırı gizlemek yerine request'i reddeder. Ledger/balance/private identity read DTO'ya çıkmaz. Envelope taze serverTime ve result `{items,nextCursor}`. Sayfalar ayrı snapshot; refresh gerekebilir. Read-only transaction offer oluşturmaz/tüketmez, para/asset/warehouse yazmaz.

Unity mevcut fleet/warehouse/economy/contracts/deliveries API'lerini kullanmaya devam eder. UI fiyatı server minor-unit string+scale ile gösterir; submit yalnız offerId/key. Purchase sonucu historical balance'tır; current state tekrar okunmalıdır. Map animasyonu/canonical pozisyon yazımı bu fazda yoktur. Android/iOS integration testi yapılmadı.

## Maliyet ve kapsam

Fresh acquisition yaklaşık19 direct transaction read (receipt1, foundation8, starter3+catalog1, offer1, commerce1, logistics1, target1, claim+ledger2); current target farklı catalog'daysa ek1 read. Common starter/catalog lookup iki ayrı cache kullanabilir. Her beş mutation7 write (target, finance, progression, ledger, claim, offer, receipt), commit sonrası receipt+1 read. Consumed replay yaklaşık19..20 read/0 write; config/target integrity doğrulaması maliyetidir.

List foundation8 +starter4 +en çok21 query doc; satır başına4 point read (offer reread,target,claim,ledger) +distinct commerce/logistics/current-target catalog reads. Catalog cache yalnız transaction attempt içindedir. Query document reread bounded duplication'dır; future optimize edilebilir. Retry/empty query/index billing ek olabilir; bu gerçek billing benchmark değildir. Global counter/unbounded scan/worker/scheduler/dependency yok.

IMPLEMENTED: synthetic vertical slice, atomic spending, strict pinned offers, compatible upgrades. PROPOSED: future authenticated publisher/admin recovery ayrı review. DEFERRED: satış/marketplace/trading/transfer/loan/payroll/fuel/repair/IAP/VIP/dynamic repricing/production catalog. UNKNOWN: gerçek LGC balance/prices/salary/cities/capacity/progression unlocks. 15000 LGC production onaylı değildir. Security ayrıntısı BACKEND-08B_SECURITY_REASSESSMENT.md; full audit HOLD, yalnız mevcut30 Ekim'e kadar local istisna. BACKEND-09 başlamaz.

## Gün 6 eki — Şirket Puanı (10 Aralık)

`buyVehicle` ve `acquireTrailer` aynı transaction'da Şirket Puanı filo değerine fiyatı ekler ve sonuca `companyScore` koyar. `hireDriver`, `openWarehouse`, `upgradeWarehouse` puan vermez. Ayrıntı: [COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md) §1.3.

## İ6b eki — Tır ve şoför fiyatları: `lc_dev_commerce_v1` (12 Aralık 2026, APPROVED)

Owner onaylı İ6b: 2., 3. ve 4. tır **şoförüyle birlikte** 80.000 / 120.000 / 170.000 LGC. Bu fiyatların zorlandığı yer ticaret kataloğudur: `buyVehicle`/`hireDriver` teklifin pinlediği `price`'ı (= katalog kalemi) düşer, başka fiyat kaynağı yoktur. Bugüne kadar dev dünyasında ticaret kataloğu yoktu (yalnız testlerin sentetik belgeleri); `npm run seed:emulator` artık `v2CommerceCatalog/lc_dev_commerce_v1`'i yazar (yukarıdaki strict şema, `lc_dev_economy_v1` ve `lc_dev_fleet_v2`'ye bağlı):

| `id` | `kind` | `catalogId` | `price` (minor) | LGC | `requiredLevel` | Not |
|---|---|---|---|---|---|---|
| `lc_dev_truck_2` | buyVehicle | `lc_starter_truck` | 7500000 | 75.000 | 3 | 2. tır (+ şoför = 80.000) |
| `lc_dev_truck_3` | buyVehicle | `lc_starter_truck` | 11500000 | 115.000 | 3 | 3. tır (+ şoför = 120.000) |
| `lc_dev_truck_4` | buyVehicle | `lc_starter_truck` | 16500000 | 165.000 | 3 | 4. tır (+ şoför = 170.000) |
| `lc_dev_driver` | hireDriver | `lc_starter_driver` | 500000 | 5.000 | 3 | Her yeni tırın şoförü (ekonomi tablosu §4, ECONOMY-00 adayı) |

- Bölünme (tır = toplam − 5.000 şoför) ekonomi tablosu §8'in "tır + şoför 5000" varsayımıyla aynıdır; toplamlar owner onaylıdır. Seviye 3: §8 ve İ6 simülasyonuyla aynı açılış.
- `expectedLevel` 0. Kalem kimliği tırın kaçıncı olduğunu söyler; **hangi kalemin hangi şirkete teklif edileceğine** (tır sayısına göre) teklif yayıncısı karar verir. Yayıncı 22 Aralık'ta geldi ("Mağaza eki"); bu ek yalnız fiyatı kataloğa koyar. 5. tır ve sonrası için kalem yoktur.
- İstemci fiyat hesaplamaz: `getMyAcquisitionOffers` `price` (minor string) + `scale` gösterilir.

## Plaka eki (13 Aralık 2026)

`buyVehicle` ile oluşan tır belgesine aynı transaction'da `plate` yazılır (`06 LX NNN`; oyuncu merkez şehrinin il kodunu görür, `FLEET_CONTRACT` "Plaka ve sürücü adı eki"; şirket içinde kullanılmayan en küçük numara; okuma yazmadan önce yapılır). Sonuç DTO'su değişmez; plaka `getMyFleetState` item'ında `plate` olarak okunur. `hireDriver` belgesi değişmez, sürücü adı okumada türetilir (`driverName`). Ayrıntı: [FLEET_CONTRACT](FLEET_CONTRACT.md) "Plaka ve sürücü adı eki".

## Mağaza eki — tır + şoför paketi ve teklif üretici (22 Aralık 2026, APPROVED)

Yalnız emulator. İki yeni komut (`buyTruckWithDriver`, `refreshMyAcquisitionOffers`) canlıda `LIVE_CLOSED_CALLABLES` içindedir; canlıda teklif üretimi `docs/release/canli-gecis-kontrol-listesi.md` 3.12'dir.

### Katalog `lc_dev_commerce_v2`

Zarf v1 ile aynıdır; v1 değişmez. `buyTruckWithDriver` kalemi:
`{id,kind,catalogId,driverCatalogId,price,truckPrice,truckNumber,requiredLevel,expectedLevel:0}`. `catalogId` tır, `driverCatalogId` şoför tanımıdır; `1 <= truckPrice <= price`; `truckNumber` (2..32) alınacak tırın şirketteki sırasıdır.

| `id` | `kind` | `price` | LGC | `truckPrice` | `truckNumber` | `requiredLevel` |
|---|---|---|---|---|---|---|
| `lc_dev_truck_driver_2` | buyTruckWithDriver | 8000000 | 80.000 | 7500000 | 2 | 3 |
| `lc_dev_truck_driver_3` | buyTruckWithDriver | 12000000 | 120.000 | 11500000 | 3 | 3 |
| `lc_dev_truck_driver_4` | buyTruckWithDriver | 17000000 | 170.000 | 16500000 | 4 | 3 |
| `lc_dev_driver` | hireDriver | 500000 | 5.000 | — | — | 3 |

Tek başına tır (`buyVehicle`) ve dorse kalemi yoktur (dorse v2.1).

### `buyTruckWithDriver`

İstek diğer alımlarla aynıdır (`payload` yalnız `offerId`). Tek transaction: iki asset (tır + `plate`, şoför), tek debit (`price`), tek ledger satırı, tek claim, teklif tüketimi, Şirket Puanı, filo görevi ilerlemesi (tek alım = 1), receipt. Hepsi yazılır ya da hiçbiri.

- Asset kimlikleri SHA-256 canonical `{domain:commerce_v1,companyId,offerId,role:"truck"|"driver"}`. Teklifin `targetId`'si tırdır.
- Sonuç: ortak alanlar + `truckId`, `driverId`, `companyScore`. Plaka ve şoför adı sonuçta yoktur; `getMyFleetState`'ten okunur.
- Puan yalnız `truckPrice` üzerinden ([COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md) §1.3).
- Alım anında şirketin tır sayısı `truckNumber − 1` değilse `ACQUISITION_INELIGIBLE` (eski bir teklif başka sıranın fiyatıyla kullanılamaz).

### Uygunluk kodları

Sıra: `OFFER_CONSUMED`, `OFFER_NOT_ACTIVE`, `OFFER_EXPIRED`, `STARTER_FLEET_PENDING` (başlangıç filosu hazır değil), `ACQUISITION_LEVEL_REQUIRED` (seviye `requiredLevel` altında), hedef koşulları (`ACQUISITION_INELIGIBLE`, `WAREHOUSE_UPGRADE_INVALID`, `ACQUISITION_TARGET_EXISTS`), `INSUFFICIENT_FUNDS`. Hem komut hatası hem `getMyAcquisitionOffers` `ineligibilityCode` bu listeyi kullanır; hepsi `failed-precondition` (`ACQUISITION_TARGET_EXISTS` hariç, `already-exists`).

### `refreshMyAcquisitionOffers`

İstek `{protocolVersion:1,idempotencyKey,payload:{}}`; dolu payload reddedilir. İstemci bunu yalnız Mağaza açıkken, geçerli teklif eksikse gönderir. Sunucu iki yuvayı doldurur:

1. Tır + şoför: tır sayısı + 1 = `truckNumber` olan kalem. 4 tırdan sonra teklif yok. Hediye tır beklerken de teklif yok (2 Ocak 2027, [FLEET_CONTRACT](FLEET_CONTRACT.md) "İkinci tır hediyesi").
2. Bir yedek şoför: her zaman.

Yuvadaki teklif hâlâ alınabilir durumdaysa (`available`, süresi dolmamış, doğru kalem) dokunulmaz ve yeni teklif **yazılmaz**; eşzamanlı ve tekrar çağrılar ikinci teklif üretmez. Tüketilmiş veya süresi dolmuş teklifin yerine yenisi yazılır, eskisi silinmez. Süre 24 saat. Seviye ve bakiye üretimi etkilemez (kilit teklifte görünür). Başlangıç filosu hazır değilse `STARTER_FLEET_PENDING`.

Sonuç: `{created:<yeni teklif sayısı>,offers:[{offerId,kind,itemId,expiresAt}]}`. Fiyat ve uygunluk `getMyAcquisitionOffers`'tan okunur.

Durum belgesi `v2Companies/{companyId}/state/acquisitionPublisher`: `{schemaVersion:1,companyId,sequence,truckOfferId,driverOfferId,updatedAt}`. Teklif kimliği `offer_{99999999-sıra, 8 hane}_{SHA-256 canonical {domain:"offer_publisher_v1",companyId,itemId,sequence} ilk 40 hane}`: deterministiktir, süresi dolanın yerine yeni kimlik verir ve belge kimliği sıralamasında **yeni teklif önce** gelir; istemcinin okuduğu ilk sayfa güncel teklifleri her zaman içerir (yuvadaki teklif 18 sıra geride kalırsa yenilenir).

Maliyet: `buyTruckWithDriver` yaklaşık +1 point read ve tır sorgusu, 9–10 write (puan ve görev dahil). Yenileme yaklaşık 14 read + tır sorgusu; değişiklik yoksa yalnız receipt yazar.
