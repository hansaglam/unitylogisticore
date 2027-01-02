# FLEET_CONTRACT — BACKEND-08A

20 Ekim 2026. **IMPLEMENTED: trusted LOCAL / `demo-logisticore-local` only. Production BLOCK.**

## 1. Yetki, onboarding ve ürün sınırı

Client intent gönderir; UID yalnız callable Auth context'ten alınır. Backend canonical player→company mapping, owner, geçerli ekonomi ve legacy/migration uygunluğunu transaction içinde kontrol eder. Internal TypeScript fonksiyonlar güvenilir backend kodu içindir; `{uid}` nesnesi tek başına bir auth sistemi değildir. Index yalnız iki yeni read-only callable export eder, hiçbir grant/assignment/admin/config writer export etmez.

Onaylı başlangıç paketi tam **bir truck + bir driver**, şirket mülkiyetinde; warehouse veya trailer otomatik verilmez. VIP **DEFERRED**. Gerçek truck özellikleri, trailer olmadan ilk iş uyumluluğu ve contract eligibility **UNKNOWN**. LGC/2 decimal öneridir; 15.000 LGC başlangıç bakiyesi yalnız tasarım adayıdır. Bu faz hiçbir gerçek para/price/fuel/salary/capacity varsayılanı yayınlamaz. Ekonomi initialization synthetic-emulator-only kalır.

**PROPOSED resumable onboarding:** identity → company foundation → economy initialization → starter provisioning → gelecekteki gameplay eligibility. Şimdiki `economy_ready` sadece BACKEND-05 ekonomisini ifade eder. Yeni `starterFleetReady` ayrı göstergedir; ikisinin true olması bile henüz gerçek job eligibility veya production playable onayı değildir. Economy ready/starter false normal bekleme durumudur; next internal provisioning retry aynı key ile sürdürülür. Otomatik gerçek onboarding aktivasyonu yoktur.

## 2. Synthetic server catalog

`v2LogisticsCatalog/{version}` strict schema:

- `schemaVersion:1`, `version`, `approval:"synthetic_emulator_only"`.
- `assets`: en çok 32 `{id,kind}`; kind `truck|driver|trailer`, unique IDs.
- `starter:{packageVersion,truck,driver}`: tam bir truck ve driver katalog referansı; roller doğrulanır.
- `cities`: en çok 32 unique server-controlled ID; gerçek şehir kataloğu değildir.
- `warehouses`: en çok 32 tanım; [WAREHOUSE_CONTRACT](WAREHOUSE_CONTRACT.md).

ID/version: 1–64 ASCII alfanümerik/alt çizgi/tire, ilk karakter alfanümerik. Ek alan/unknown kind/eksik referans/onaysız config reddedilir. Canonical SHA-256 hash varlıklara/marker'a pin edilir; aynı version içeriği değişirse eski kayıtlar fail-closed olur. Test dışı writer veya active-version pointer yoktur. Gerçek katalog aktivasyonu ayrı ürün/security/migration/rollout onayı ister.

## 3. Canonical asset şeması

`v2Companies/{companyId}/assets/{assetId}`:

| Alan | Kural |
|---|---|
| schemaVersion | 1 |
| assetId | document ID ile aynı |
| kind | truck / driver / trailer, katalogla aynı |
| companyId | Auth UID'den çözülen canonical company |
| catalogId / catalogVersion / catalogHash | server catalog tanımı ve içerik pin'i |
| status | operational / out_of_service |
| assignmentId | null veya server-derived SHA-256 assignment ID |
| acquiredAt | server timestamp |

Availability yalnız `status == operational && assignmentId == null`. Aynı company's canonical documents otoritedir; player inventory array veya client ownership/capacity/status yoktur. DTO operational state, assignmentId, catalog refs ve derived available içerir; timestamp/hash/owner/private entitlement gibi gerekli olmayan metadata içermez. Bilinmeyen schema/status, ek alan, yanlış owner/reference/hash fail-closed. Repair yoktur.

## 4. Starter provisioning

Internal `provisionStarterFleet(db, trustedAuth, commandEnvelope, trustedCatalogVersion)`; client envelope payload `{}`. Selector server tarafından seçilir, fingerprint'e girer. Ekonomi ve migration kontrolü BACKEND-05 readFoundation üzerinden yapılır.

Stable document IDs: `starter_truck`, `starter_driver` (company scope içinde). Permanent marker: `v2Companies/{companyId}/provisioning/starterFleet`:
`schemaVersion:1,companyId,packageVersion,catalogVersion,catalogHash,truckId,driverId,committedAt`.

Tekillik **company başına bir starter package, version ile pin edilmiş**. Marker path'inin sabit olması farklı package/catalog version ile ikinci ücretsiz grant'i de engeller. Bu faz version başına yeniden ödül vermez; gelecekte package migration ayrı onaylı mekanizma gerektirir. Marker/asset/receipt için TTL veya delete yoktur.

İlk başarı truck + driver + marker + receipt'i tek transaction'da create eder. Company lifecycle/wallet/XP yazılmaz. Üç kaydın tamamının yokluğu pending, tamamının geçerliliği ready; eksik/kısmi/corrupt kombinasyon hata. Receipt replay öncesinde de current owner/economy/marker/assets doğrulanır. Aynı key özgün result/serverTime'ı döndürür; farklı key hazır paketi reddeder. Sekiz farklı key concurrency testi tek grant kanıtıdır. Testler dışında creator çalıştırılmaz; production starter provisioning DISABLED.

## 5. Assignment transitions

Internal `assignmentCommand` BACKEND-03 receipt adapter'ıdır; `writeAssignment` aynı transaction'da `readFoundation` ile trusted UID'den türetilmiş CompanyState isteyen reusable primitive'dir. Çağıran tüm ek domain okumalarını ilk yazıdan önce bitirmelidir; helper sonrasında yeni Firestore read yapılmaz.

Server-selected stable source → SHA-256 `{companyId,source}` assignment ID. Client delivery ID'si veya rastgele payload source kabul eden endpoint yoktur. Selection tam bir truck + bir driver + isteğe bağlı bir trailer (2–3 farklı ID). Her varlığın existence/owner/kind/catalog/status/assignment'ı doğrulanır; bütün okumalar bitmeden yazı başlamaz.

Reservation: varlıkların hepsi available olmalı; assignment document absent olmalı. Atomik olarak tüm asset.assignmentId alanları yazılır ve `.../assignments/{id}` create edilir: `schemaVersion,assignmentId,companyId,assets:[{assetId,kind}],status:active,createdAt`.

Release: aynı active assignment, birebir aynı asset seti ve her asset'te expected assignment ID gerekir. Tüm reservation'lar birlikte null olur; assignment `released` ve `releasedAt` ile kalıcı kalır. Released ID tekrar reserve edilemez (ABA/stale-release koruması). Aynı receipt replay tarihsel sonuçtur; canlı varlık durumu değildir. Farklı key eski release, yeni assignment'ı boşaltamaz. Reservation sırasında out_of_service reddedilir; release mevcut sahipliği doğruladığında sonradan out_of_service olmuş asset'i serbest bırakabilir, operational status'u değiştirmez.

Gerçek eşzamanlı işlemler shared truck/shared driver üzerinde tek winner üretir; conflict retry Firestore SDK'ye aittir. Kalıcı assignment kaydı yeniden kullanılmaz. Teslimat zaman/fuel/reward hesapları **DEFERRED**.

## 6. getMyFleetState

LOCAL callable `us-central1`, maxInstances 1. Request:
```json
{"protocolVersion":1,"limit":20,"after":"starter_driver"}
```
`limit` opsiyonel (default/max 20, minimum 1); `after` opsiyonel son document ID, path değildir. UID/company/catalog/amount veya ek alan kabul edilmez. Document-ID ascending order ve limit+1 lookahead; offset veya unbounded scan yoktur. Cursor company scope'unu değiştiremez. Sayfalar arası snapshot garantisi yoktur; concurrent değişiklik varsa Unity listeyi yenilemelidir.

Pending sentetik result:
```json
{"hasCompany":true,"economyReady":false,"starterFleetReady":false,"items":[],"nextCursor":null}
```
Ready sentetik item:
```json
{"assetId":"starter_truck","kind":"truck","catalogId":"test_truck","catalogVersion":"synthetic_fixture","status":"operational","assignmentId":null,"available":true}
```
Envelope `protocolVersion:1,serverTime:<response UTC>,result`. Şirketsiz durumda `hasCompany:false`; legacy/mapping/bozuk state hatadır. Read-only transaction; read işlemi create/repair/receipt yazmaz. Ekonomi yokken bulunan asset kayıtları kabul edilmez. Starter marker/iki sabit asset her sayfada ayrıca doğrulanır; hazır olma cursor'a bağlı değildir.

Mevcut CommandError/HttpsError code/messageKey kullanılır: UNAUTHENTICATED, INVALID_ARGUMENT, IDEMPOTENCY_CONFLICT, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Domain preconditions generic FAILED_PRECONDITION; owner/private veri hata metnine taşınmaz. `errors.<lowercase_code>` Unity TR/EN/DE localization içindir; English sentence parsing yapılmaz.

## 7. Maliyet, sınırlar ve sonraki satın alma entegrasyonu

Company economy-ready validation 8 direct read; pending 7. İlk starter komutu receipt + company(8) + marker/truck/driver(3) + catalog(1) = 13 transaction read, 4 write; commit sonrası receipt +1 read. Ready replay 13 read/0 write. Assignment N=2..3 için 1 receipt + 8 foundation + 1 assignment + N asset + C unique catalog read; N+2 write. Release aynı; retry maliyeti eklenir.

Fleet read foundation(7/8) + 3 starter check + bounded page (en çok 21 doc) + distinct catalog okumaları. Bunlar SDK logical counts; boş query minimum read/index billing ayrıca olabilir. Varlıklar main company array'inde değil ayrı doc'larda büyür. Global lock/counter/scheduler/PubSub/index/sharding eklenmedi. Aynı truck/driver contention domain gereğidir; unrelated şirketler aynı global kaydı yazmaz. Gerçek Android/iOS ağ/cihaz veya production load testi yapılmadı.

**PROPOSED:** ileride purchase/hire/acquire handler server-approved price/catalog, progression eligibility, wallet/ledger, durable receipt ve asset uniqueness'i tek transaction'a bağlar. Fleet modülünde ikinci finans otoritesi yoktur. **UNKNOWN:** gerçek katalog specs, contract compatibility, migration ve rollout; **DEFERRED:** gerçek purchase/public assignment/upgrade, VIP ve production. 16–30 Ekim local-only dependency istisnası (recheck 23 Ekim) production veya untrusted CI yetkisi değildir.

## BACKEND-06 compatibility eki

Yeni logistics catalog schemaVersion 2, asset tanımına `capabilities` (max16 unique safe IDs) ve `capacity` ekler. Truck/trailer capacity `{unit,amount}` positive safe integer; driver capacity null. V1 katalogları ve eski hash davranışı korunur; v1 asset'ler contract eligibility için otomatik yeterli sayılmaz. Yeni katalog yeni version ID ile oluşturulmalı; in-place upgrade pinned state'i bozacağı için yasaktır. Contract generation/acceptance mevcut validateAsset/availability/ownership kontrolünü kullanır, acceptance reservation yapmaz. Ayrıntılar [CONTRACT_CONTRACT](CONTRACT_CONTRACT.md).

## BACKEND-07 transaction composition eki

`prepareAssignment` tüm reads/validation sonrası write-only apply planı döndürür. `writeAssignment` compatibility adapter aynı behavior'ı korur. Delivery start/claim planı kendi executeCommand transaction'ında apply eder; nested transaction yoktur. Exact assignment ownership release'te korunur, released source yeniden kullanılmaz. Arrival tek başına release yapmaz; lazy claim gerekir. [DELIVERY_CONTRACT](DELIVERY_CONTRACT.md).

## BACKEND-08B — satın alınan filo

23 Ekim 2026: LOCAL buyVehicle/hireDriver/acquireTrailer canonical asset schema1 ile create-only edinim sağlar; fiyat/offer/ledger/claim aynı transaction'dadır. Starter grant ve assignment davranışı korunur. Model ID yerine şirket+offer hash'i asset ID'dir; acquired asset mevcut v2 eligibility/delivery akışında kullanılabilir. [COMMERCE_CONTRACT](COMMERCE_CONTRACT.md) ayrıntıları ve sentetik kapsamı tanımlar.

## Plaka ve sürücü adı eki (13 Aralık 2026)

Sahibinin kararı: iş kartı otomatik seçilen tırı ve sürücüyü `06 LX 001 · Murat K.` gibi gösterir. Ek **additive ve opsiyoneldir**; `protocolVersion` 1 kalır, istek değişmez. İstemci bilinmeyen alanları zaten tolere eder; alan yoksa (eski backend) varlık kimliğine düşer.

**`getMyFleetState` item'ına eklenen alanlar** (JSON yolu: `result.items[i]`):

| Alan | Hangi item'da | Biçim |
|---|---|---|
| `plate` | yalnız `kind:"truck"` | `PP LX NNN`; `PP` = merkez şehrinin il kodu `01`–`81` (merkez seçilmemişse `06`), `NNN` = `001`–`999` (üç hane, baştaki sıfırlar dahil). Regex `^(0[1-9]|[1-7][0-9]|8[01]) LX [0-9]{3}$`, `000` yok |
| `plateText` | yalnız `kind:"truck"` | (2 Ocak 2027) oyuncunun gördüğü plaka: `PP LC NN`, ör. `06 LC 01`; aşağıda "Görünen plaka" |
| `plateCountry` | yalnız `kind:"truck"` | (2 Ocak 2027) plakanın mavi bandındaki ülke: merkez şehrinin ülke kodu, büyük harf, ör. `TR` |
| `ownDriverId` | yalnız `kind:"truck"` | (2 Ocak 2027) tırın kendi şoförü: onunla birlikte gelen sürücünün `assetId`'si, yoksa `null`; aşağıda "Tırın kendi şoförü" |
| `driverName` | yalnız `kind:"driver"` | Türkçe ad + boşluk + soyadı baş harfi + nokta, ör. `Murat K.` |

Sürücü ve dorse item'larında `plate`, tır ve dorse item'larında `driverName` hiç gönderilmez (null değil, alan yok). Örnek:

```json
{"assetId":"starter_truck","kind":"truck","catalogId":"lc_starter_truck","catalogVersion":"lc_dev_fleet_v2","status":"operational","assignmentId":null,"available":true,"plate":"06 LX 001","plateText":"06 LC 01","plateCountry":"TR","ownDriverId":"starter_driver"}
{"assetId":"starter_driver","kind":"driver","catalogId":"lc_starter_driver","catalogVersion":"lc_dev_fleet_v2","status":"operational","assignmentId":null,"available":true,"driverName":"Murat K."}
```

**Plaka (kurgusal):** merkez şehrinin il kodu (27 Aralık; İzmir'de kurulan şirketin ilk tırı `35 LX 001`), sabit harf grubu `LX`, üç haneli sıra numarası. İl kodu yalnız okumada konur (`shownPlate`): belgede plaka her zaman `06 LX NNN` olarak durur, çünkü başlangıç tırı merkez seçilmeden verilir. Merkez bir kez seçildiği için oyuncunun gördüğü plaka sonradan değişmez; merkez seçilince istemci filoyu yeniden okur. `X` Türk alfabesinde ve Türk plakalarında kullanılmaz; bu yüzden plaka gerçek bir araçla eşleşmez. Plaka backend'de, tır oluşturulurken atanır ve varlık belgesine `plate` alanı olarak yazılır; sonra değişmez:
- Başlangıç tırı (`starter_truck`) her şirkette `06 LX 001`.
- Satın alınan tır (`buyVehicle`, katalog türü `truck`; 22 Aralık'tan beri şoförüyle birlikte `buyTruckWithDriver`): aynı transaction'da şirketin tır belgeleri (`kind == "truck"`, en çok 1000) okunur ve kullanılmayan en küçük numara verilir. Plaka şirket içinde tektir ve deterministiktir (aynı belgeler → aynı numara). 999 tır doluysa satın alma `FAILED_PRECONDITION` ile reddedilir.

**Görünen plaka (2 Ocak 2027, sahip: "X gerçek durmuyor"):** oyun `plateText` alanını gösterir: merkezin il kodu, iki harf, iki rakam. Türkiye'de iki harfli plakanın üç ya da dört rakamı olur; iki harf ve iki rakam hiçbir gerçek araca verilmez, bu yüzden plaka gerçek bir araçla eşleşmez. Sayı kayıtlı numaradan okunurken çevrilir: 1–99 → `LC 01`–`LC 99`, 100–198 → `LD 01`–`LD 99`, böyle sürer (`plateText`, harf sırası C D E F G H J K L M N, dondurulmuştur). Kayıt `06 LX NNN` olarak kalır, migration yoktur; eski tırlar da yeni biçimde görünür. `plate` alanı, `plateText` bilmeyen eski sürümler için aynen gönderilir; `plateText` bilen istemci onu, yoksa `plate`'i gösterir. Ülke koda yazılmaz, merkez şehrinin kimliğinden gelir: oyun başka ülkelere açılınca her ülkenin plaka biçimi ayrıca kararlaştırılır.

**Tırın kendi şoförü (2 Ocak 2027, sahip):** başlangıç tırı, hediye tır ve mağazadaki "Tır ve şoför" hep bir şoförle gelir. `getMyFleetState` tırın item'ında o şoförü `ownDriverId` ile söyler. Ayrı bir kayıt yoktur: tır ve şoför aynı transaction'da yazıldığı için `acquiredAt` değerleri aynıdır (`ownDrivers`); aynı anda tam bir tır ve bir şoför geldiyse eşleşirler, tek başına alınan tırın ve şoförün eşi yoktur (`null`). Yalnız gösterim ve öneridir: Filo boştaki tırda şoförünü yazar, İşler önce onu önerir. Kural değişmez: her boş tır her boş şoförle gidebilir, seçim oyuncunundur, sunucu eşi aramaz.

**Sürücü adı (kurgusal):** backend'deki sabit 20 Türkçe ad ve 15 soyadı baş harfi listesinden `SHA-256({companyId, assetId})` ile seçilir. Gerçek kişi değildir; ad ve baş harf ayrı listelerden rastgele eşlenir. Ad saklanmaz, her okumada türetilir; liste değişirse adlar değişir, bu yüzden liste dondurulmuştur (`fleetIdentity.ts`). Adın şirket içinde tek olması gerekmez.

**Eski belgeler (backfill yok):** `plate` alanı olmayan tır belgesi geçerlidir; okumada türetilir: `starter_truck` → `06 LX 001`, diğerleri → `SHA-256({companyId, assetId})` ile `500`–`999` aralığında bir numara. Bu türetme yalnız eski emulator verisi içindir; iki eski tır aynı numarayı alabilir (yeni atamalar çakışmaz, çünkü satın alma türetilmiş numaraları da dolu sayar). Belge yazılmaz, migration yoktur.

**Doğrulama:** varlık belgesinde `plate` yalnız `kind:"truck"` için ve yalnız yukarıdaki biçimde kabul edilir; başka türde veya biçimde `plate` fail-closed (`COMPANY_STATE_INVALID`/generic). `schemaVersion` 1 kalır. `catalogHash` ve assignment akışı değişmez.

**Araç join'i:** sözleşme okumalarındaki `eligibleAssets` (23 Aralık; bu işi şimdi yapabilecek bütün araçlar, satın alınanlar dahil) ve öneri olan `candidateAssets` yalnız `{assetId,kind}` taşır. Bir tırın belirli bir şoförü yoktur, her boş tır her boş şoförle gidebilir; aynı araç aynı anda iki işe ayrılamaz (`prepareAssignment`). İstemci aracı ve sürücüyü `getMyFleetState` item'larıyla `assetId` üzerinden eşler (`MapJobsCandidateJoin`), plaka ve ad oradan gelir.

**Maliyet:** `getMyFleetState` merkez şehri için bir belge daha okur (`state/cities`). `buyVehicle` (tır) transaction'ı tır sayısı kadar ek belge okur (sorgu en az 1 okuma).

## İkinci tır hediyesi (2 Ocak 2027, sahip; IMPLEMENTED, emülatör)

Şirket 2. seviyeye gelince bir tır ve şoförü hediyedir (`TEAM_GIFT_V1`: `requiredLevel` 2, `maxTrucks` 4). Her şirkete bir kez verilir; seviyeyi çoktan geçmiş şirketler de alır. Oyuncu kartta "Ekibe al" deyince istemci komutu gönderir, kendiliğinden bir şey verilmez.

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_gift_001","payload":{}}
{"companyId":"<id>","truckId":"gift_truck","driverId":"gift_driver"}
```

- `payload` boştur; dolu payload `INVALID_ARGUMENT`. Plaka ve şoför adı sonuçta yoktur, `getMyFleetState`'ten okunur.
- Tek transaction: iki varlık (`gift_truck` kendi plakasıyla, `gift_driver`), işaret belgesi `v2Companies/{companyId}/provisioning/teamGift` `{schemaVersion:1,companyId,giftVersion,catalogVersion,catalogHash,truckId,driverId,committedAt}` ve makbuz. İşaret ile varlıklar birbirini tutmuyorsa fail-closed (`COMPANY_STATE_INVALID`).
- Para, XP ve Şirket Puanı hareket etmez, defter satırı yoktur. Tır, mağazadaki tırlarla aynı katalogdandır (`lc_dev_fleet_v2`).
- Hatalar: `TEAM_GIFT_LOCKED` (`failed-precondition`; seviye yetmiyor ya da başlangıç filosu hazır değil), `TEAM_GIFT_TAKEN` (`already-exists`; verildi), `TEAM_GIFT_FLEET_FULL` (`failed-precondition`; şirketin zaten 4 tırı var).
- Başarılı olunca yeni tırın işleri açık havuza eklenir (`CONTRACT_CONTRACT` "Yeni tır, açık havuz").
- Hediye beklerken mağaza sıradaki tırı satmaz (`COMMERCE_CONTRACT` `refreshMyAcquisitionOffers`); alınınca sıradaki tır 3. tırdır.
- Durum `getMyCompanyState` `teamGift` alanındadır (`COMPANY_CONTRACT`). İstemci seviye atlayınca şirketi yeniden okumaz: son okuma `locked` ise ve sunucunun bildirdiği seviye `requiredLevel`'a ulaştıysa kartı açar, kararı yine sunucu verir.
