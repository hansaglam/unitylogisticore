# FACILITY_CONTRACT — v2.0 inşa modu (taslak)

8 Aralık 2026 taslak; **Gün 3 (8 Aralık 2026): yalnız yerel emülatörde IMPLEMENTED** (`backend/functions/src/facility.ts`, `facilityModel.ts`, `devFacilityCatalog.ts`). Sapmalar §12'dedir. Hedef ortam yalnız `demo-logisticore-local` emülatörü; **production/deploy/migration BLOCK devam eder**, sign-in ve production işleri beklemededir. Bütün sayılar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) kaynaklı **UNAPPROVED CANDIDATE**'tir; JSON örnekleri sentetiktir.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "şu yapıyı şu hücreye şu yönle koymak istiyorum" der. Fiyat, süre, seviye kilidi, hücre uygunluğu, bitiş zamanı, etki ve para server'dadır. UID yalnız trusted Auth context'inden gelir. Finansal komutlar (place/cancel) istemcide **asla otomatik yeniden denenmez**; kayıp yanıt aynı idempotencyKey ve aynı payload ile kullanıcı eylemiyle tekrar gönderilir ([COMMAND_CONTRACT](COMMAND_CONTRACT.md)).

## 1. Kapsam

v2.0'da üç inşa edilebilir yapı: **ek rampa**, **bekleme alanı**, **depo bölümü**. Başlangıç tesisi sabit bir depo binası ve bir başlangıç rampası içerir (ücretsiz, inşa edilmez, kaldırılamaz). Yapı taşıma, yıkma, yükseltme (`upgradeStructure`), ikinci inşaat kuyruğu, Altın/reklam hızlandırması **DEFERRED**.

## 2. Server katalog — PROPOSED

`v2FacilityCatalog/{version}` immutable, strict schema1:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only"
economyVersion, economyHash, rulesVersion            canonical EconomyConfig pin'i
plotId                                                başlangıç arsası kimliği, ör. "starter_12x12" (genişleme uzatma noktası, §3)
grid:{width,height}                                   arsa boyutu, 1..32 hücre
fixed:[{fixedId,type,x,y,w,h}]                        starter_building, starter_ramp; 1..8
zones:{dock:[rect], yard:[rect], storage:[rect]}      rect={x,y,w,h}; tür başına 1..8
maxConstructionQueue:1
cancelRefundBps                                       0..10000 (reklamsız iptal iadesi)
adCancelRefund:{refundBps, dailyLimit}                refundBps cancelRefundBps..10000; dailyLimit 0..100 (server UTC günü)
structures:[StructureDef]                             tam 3 kayıt, unique type
```

`StructureDef`:

```text
type            "extra_ramp" | "waiting_area" | "storage_section"
zone            "dock" | "yard" | "storage"
footprint       {w,h} 1..8 hücre (rotation 0 iken)
allowedRotations  alt küme [0,90,180,270]
effects         {loadingDocks, rampLoadsPerHour, queueSlots, arrivalPerHour, storageUnits, feePerLoadBonus}
                tümü nonnegative safe integer; feePerLoadBonus minor unit
tiers           1..8 kayıt, ordinal 1..n ardışık:
                {ordinal, requiredLevel, price, durationMs, xp}
```

Doğrulama: price positive safe integer ≤ economy.maxBalance (ücretsiz yapı yok); durationMs 1000..604800000 (teknik guard, oyun süresi kararı değildir); requiredLevel 1..threshold sayısı; xp ≤ maxXp; maxCount = tiers uzunluğu. Fixed ve zone rect'leri grid içinde, fixed'ler birbiriyle çakışmaz. Ek alan, eksik alan, float, string sayı, unsafe integer, bilinmeyen tür/zone/rotation reddedilir. Canonical JSON SHA-256 hash facility state'e pinlenir; aynı version içeriği değişirse fail-closed. Active pointer, publisher callable veya kaynak kodunda fiyat default'u yoktur.

Sentetik katalog (owner kararı, Gün 3 düzeltmesi; değerler hâlâ UNAPPROVED CANDIDATE ekonomi dengesi açısından).

**Fiyat birimi: 1 teslimat = erken oyun R1 rotasının tipik net kazancı = 3100 LGC = 310000 minor** ([v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) §2: gross 4500 − gider 1400). Fiyatlar bu birimin tam katlarıdır. Tier 1 fiyat/süreleri owner kararıdır; tier 2–3 adaydır (fiyat ve süre tier numarasıyla doğrusal: tier n = n × tier 1).

| type | zone | footprint | rotations | effects | tiers (ordinal: seviye / fiyat minor / süre ms / xp) |
|---|---|---|---|---|---|
| extra_ramp | dock | 3×2 | 0,180 | loadingDocks 1, rampLoadsPerHour 6 | 1: L3/1550000 (≈5 teslimat)/600000 (10 dk)/30 · 2: L6/3100000/1200000/30 · 3: L9/4650000/1800000/30 |
| waiting_area | yard | 4×3 | 0,90,180,270 | queueSlots 2, arrivalPerHour 3 | 1: L1/930000 (≈3)/300000 (5 dk)/30 · 2: L5/1860000/600000/30 · 3: L8/2790000/900000/30 |
| storage_section | storage | 4×4 | 0,90,180,270 | storageUnits 50, feePerLoadBonus 10000 | 1: L4/2480000 (≈8)/1800000 (30 dk)/30 · 2: L7/4960000/3600000/30 |

Depo bölümü başlangıç arsasında yalnız 2 yere sığar (§3); bu yüzden 2 tier'dır. Üçüncü yer arsa genişlemesiyle gelir.

İptal iadesi: reklamsız `cancelRefundBps = 5000` (%50). Ödüllü reklam doğrulanmışsa `adCancelRefund.refundBps = 10000` (%100), şirket başına günde `dailyLimit = 3` (server UTC günü). Ayrıntı §5.2.

## 3. Izgara modeli — PROPOSED

- Başlangıç arsası **12×12** hücre (`plotId:"starter_12x12"`). Koordinat orijini sol üst `(0,0)`, x sağa, y aşağı; integer hücre. Unity hücre→dünya dönüşümü yalnız sunumdur.
- Fixed: `starter_building {x:0,y:4,w:5,h:4}`, `starter_ramp {x:5,y:5,w:3,h:2}` (binanın doğu yüzüne bitişik).
- Zones: `dock [{x:5,y:0,w:3,h:12}]` (binaya bitişik 3 hücrelik şerit; sabit rampa dışında 4 adet 3×2 rampa yeri: y=0, 2 ve y=7, 9), `yard [{x:8,y:0,w:4,h:12}]` (4 adet 4×3 bekleme alanı), `storage [{x:0,y:0,w:5,h:4},{x:0,y:8,w:5,h:4}]` (her birinde bir 4×4 depo bölümü). Hepsi 12×12 içinde, fixed'ler çakışmaz; testler tüm tier'ların aynı anda yerleşebildiğini doğrular.
- **Genişleme uzatma noktası (DEFERRED, özellik yok):** arsa yalnız sağa/aşağı büyür, orijin ve mevcut koordinatlar değişmez; böylece yerleşmiş yapılar genişlemeden sonra da geçerlidir. Genişleme yeni katalog version'ı (daha büyük `grid`, yeni `plotId`, ek zone rect'leri) ve state'e `plotId` + server doğrulamalı `expandPlot` komutu (schemaVersion artışı, migration) gerektirir. v2.0'da `grid` = başlangıç arsasıdır.
- Rotation 0/90/180/270. 90 ve 270'te footprint `{w:h, h:w}` olur; anchor `(x,y)` daima dönmüş dikdörtgenin sol üst hücresidir. Kapladığı hücreler `[x, x+w') × [y, y+h')`.
- Uygunluk: dönmüş dikdörtgen tamamen grid içinde **ve** tamamen yapının zone rect'lerinden birinin içinde olmalı; fixed veya mevcut (inşaatta olanlar dahil) hiçbir yapıyla tek hücre bile çakışmamalı. Occupancy ayrı saklanmaz; yapı listesinden deterministik türetilir (en çok 2 fixed + 9 yapı; O(n) dikdörtgen kesişimi).

## 4. Canonical Firestore — PROPOSED

Tek belge, şirket başına: `v2Companies/{companyId}/facility/state`

```text
schemaVersion:1, companyId
catalogVersion, catalogHash
layoutVersion                        starter layout kimliği
placementSeq                         monotonic safe integer; her yerleştirmede +1, asla azalmaz
structures:[Structure]               0..16
createdAt, updatedAt                 server timestamp
```

`Structure` (strict):

```text
structureId      SHA-256 {domain:"facility_v1", companyId, type, ordinal, placementSeq}
type, ordinal, x, y, rotation
status           "under_construction" | "completed"   (kalıcı durum; etkili durum §6'ya göre türetilir)
price            pinlenmiş tier fiyatı (minor)
durationMs       pinlenmiş tier süresi
placedAt         trusted server Timestamp
finishAt         placedAt + durationMs (trusted), yıl 9999 sınırı ve safe arithmetic
completedAt      yalnız status=completed iken; daima == finishAt (materialize zamanı değildir)
xpClaimed        boolean
sourceId         "facility_build_" + structureId
```

Tek belge seçimi: bounded liste (≤16), overlap ve kuyruk kontrolü tek point read ile atomik, query yok; contention yalnız aynı şirketin kendi komutları arasındadır. Global sayaç/lock yoktur. Rules default-deny; istemci doğrudan okuyamaz/yazamaz.

Başlangıç: internal `provisionStarterFacility` (public değil, payload `{}`; [FLEET_CONTRACT](FLEET_CONTRACT.md) starter provisioning modeli) state'i `structures:[]`, `placementSeq:0` ile create eder; marker `v2Companies/{companyId}/provisioning/starterFacility`. Fixed yapılar katalogdan gelir, state'e kopyalanmaz. Onboarding orkestrasyonu yokken gerçek aktivasyon kapalıdır.

## 5. Komutlar — PROPOSED

Tümü LOCAL authenticated callable, `us-central1`, maxInstances 1, BACKEND-03 `executeCommand` receipt'li. Zarf `{protocolVersion:1, idempotencyKey, payload}`.

### 5.1 placeStructure

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_place_001","payload":{"structureType":"extra_ramp","ordinal":1,"x":6,"y":3,"rotation":0}}
```

Payload allowlist **tam olarak** `structureType, ordinal, x, y, rotation`. `ordinal` istemcinin gördüğü "sıradaki" yapıdır; server'ın hesapladığıyla eşleşmezse `FACILITY_STALE` (eski ekrandan çift satın almayı önler). price/duration/finishAt/level/companyId/UID/structureId/zone gibi ek alanlar `INVALID_ARGUMENT`. x,y,ordinal safe integer; rotation 0|90|180|270.

Doğrulama sırası (bütün okumalar ilk yazıdan önce, tek transaction):

1. Envelope/protocol/key/payload allowlist (`INVALID_ARGUMENT`, `UNSUPPORTED_PROTOCOL`).
2. Receipt read; aynı key + aynı intent → tarihsel replay, farklı intent → `IDEMPOTENCY_CONFLICT`.
3. **Owner:** trusted UID → `readFoundation` canonical company, owner, identity, economy ready, legacy/migration (`MIGRATION_REQUIRED`, `COMPANY_STATE_INVALID`).
4. **Katalog/hash pin:** facility state var (`FACILITY_NOT_READY`), strict schema; `v2FacilityCatalog/{state.catalogVersion}` okunur, hash == `state.catalogHash`, economyVersion/hash == canonical config. Drift → `FAILED_PRECONDITION`, yeniden fiyatlama yok.
5. **Katalog kuralları:** tür katalogda; `ordinal == count(type)+1` yoksa `FACILITY_STALE`; ordinal > maxCount → `FACILITY_LIMIT_REACHED`; `tier.requiredLevel > progression.level` → `FACILITY_LOCKED`.
6. **Hücre:** rotation türün allowedRotations'ında, dikdörtgen grid ve zone içinde (`FACILITY_PLACEMENT_INVALID`); fixed/mevcut yapıyla çakışma yok (`FACILITY_CELL_OCCUPIED`).
7. **Tek inşaat kuyruğu:** trusted now ile, `status=under_construction && now < finishAt` olan yapı varsa `FACILITY_QUEUE_BUSY`. `now >= finishAt` olanlar bu yazıda `completed` olarak materialize edilir (§6).
8. **Para:** `planEconomyMutation` hazırlığı: signed delta `-price`, XP 0, reason `facility_construction`, source `facility_build_{structureId}`; claim ve ledger yokluğu, bakiye yeterliliği (`INSUFFICIENT_FUNDS`, kısmi yazı yok).
9. Trusted clock son okumadan sonra: `placedAt=now`, `finishAt=now+durationMs`.
10. Tek write phase: facility state (yeni yapı, `placementSeq+1`, materialize'lar, updatedAt) + finance/progression/ledger/claim + receipt. Nested transaction, write sonrası read, dış side effect yok.

Result:
```json
{"protocolVersion":1,"serverTime":"2026-12-09T10:00:00.000Z","result":{"structureId":"<sha256>","structureType":"extra_ramp","ordinal":1,"status":"under_construction","placedAt":"2026-12-09T10:00:00.000Z","finishAt":"2026-12-09T10:01:30.000Z","price":"1500000","currency":"LGC","scale":2,"balance":"2810000","operationId":"<sha256>"}}
```
Para alanları decimal minor-unit string. Replay özgün result ve committed serverTime'ı döndürür; balance tarihseldir, güncel state tekrar okunmalıdır.

### 5.2 cancelConstruction

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_cancel_001","payload":{"structureId":"<sha256>"}}
```

Payload **tam olarak** `{structureId}` veya `{structureId, adRewardId}`. `adRewardId` 1..128 karakter `[A-Za-z0-9_-]`; istemcinin "reklam izledim" beyanı tek başına hiçbir şey kazandırmaz (aşağıya bakın). Koşul: yapı `under_construction` ve trusted `now < finishAt` (aksi `CONSTRUCTION_NOT_ACTIVE`). Yapı listeden çıkarılır; `placementSeq` geri alınmaz, böylece aynı ordinal yeniden yerleştirilirse yeni structureId/source üretir ve kalıcı claim çakışmaz. İade `floor(price * cancelRefundBps / 10000)`, BigInt; `planEconomyMutation` signed `+refund`, reason `facility_construction_refund`, source `facility_cancel_{structureId}`; aynı yapı için ikinci iade claim ile engellenir. İade 0 ise yine zero-delta ledger kanıtı yazılır. Wallet maxBalance taşarsa tüm işlem reddedilir. Result `{structureId,status:"cancelled",refund,refundBps,adRefund,adRefundsRemainingToday,currency,scale,balance,operationId}`.

**Reklamlı %100 iade yolu** (`adRewardId` varsa):

1. Yapı aktif inşaat olmalı (yukarıdaki koşul).
2. Günlük sayaç `v2Companies/{companyId}/facility/adCancelRefunds` (strict: `schemaVersion:1, companyId, day:"YYYY-MM-DD", count, updatedAt`) trusted now'un **server UTC günü** ile okunur; farklı gün → count 0 sayılır. `count >= adCancelRefund.dailyLimit` → `AD_REFUND_LIMIT_REACHED` (reklam tüketilmez).
3. `AdRewardVerifier.prepare({adRewardId, placement:"facility_cancel_refund", subjectId:structureId, companyId, nowMs})` aynı transaction'da okur ve doğrular; yalnız reklam ağının server-side verification (SSV) callback'iyle **server'ın yazdığı** tek kullanımlık ödül kaydı kabul edilir. Doğrulayıcı yazma aşamasında kaydı tüketir.
4. **Gün 7–8'e kadar doğrulayıcı daima `AD_VERIFICATION_UNAVAILABLE` ile reddeder.** Ret tüm iptali reddeder; %50'ye sessiz düşüş yoktur. Oyuncu reklamsız iptali ayrı bir kullanıcı eylemi olarak (yeni idempotencyKey, `adRewardId`'siz payload) gönderir; istemci otomatik yeniden denemez.
5. Başarıda iade `floor(price * adCancelRefund.refundBps / 10000)`, reason `facility_construction_refund_ad`, aynı source `facility_cancel_{structureId}` (yapı başına tek iade); sayaç `count+1` yazılır.

### 5.3 claimStructureCompletion (XP anı)

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_complete_001","payload":{"structureId":"<sha256>"}}
```

Koşul `now >= finishAt` (`CONSTRUCTION_NOT_FINISHED`), `xpClaimed=false`. Materialize + `xpClaimed=true` + `planEconomyMutation` delta 0, `xpDelta=tier.xp`, reason `facility_completion`, source `facility_complete_{structureId}`. Claim, yapının **etkisini** başlatmak için gerekmez (etki finishAt'te başlar); yalnız XP ve "inşaat bitti" ödül ekranı içindir. Result `{structureId,status:"completed",completedAt,xp,level,operationId}`.

## 6. Lazy completion — PROPOSED

Scheduler, cron, Pub/Sub, Cloud Tasks veya timer yoktur ([DELIVERY_CONTRACT](DELIVERY_CONTRACT.md) modeli).

- **Etkili durum** her okumada ve komutta türetilir: `status=completed` **veya** `now >= finishAt` ise completed.
- Kalıcı `status` geçişi, o şirketin bir sonraki facility yazı komutunda (place/cancel/claimStructureCompletion veya OFFLINE_EARNINGS claim'i) yapılır; `completedAt` daima `finishAt`'e eşittir, materialize anına değil. Bu yüzden materialize gecikmesi etkileri, çevrimdışı kazanç hesabını veya kuyruğu değiştirmez.
- Read callable hiçbir zaman yazmaz; sadece türetir.
- Etkiler (yükleme kapasitesi, kuyruk, depolama, hizmet ücreti) `finishAt`'ten itibaren geçerlidir; [OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) pencereyi `finishAt` sınırlarında parçalara böler.

## 7. getMyFacilityState — PROPOSED

Request tam olarak `{"protocolVersion":1}`; UID/company/catalog alanı reddedilir. Read-only transaction; create/repair/materialize/receipt yok.

```json
{"protocolVersion":1,"serverTime":"2026-12-09T10:00:45.000Z","result":{
 "hasCompany":true,"economyReady":true,"facilityReady":true,"catalogVersion":"synthetic_fixture",
 "plotId":"starter_12x12","grid":{"width":12,"height":12},
 "fixed":[{"fixedId":"starter_building","type":"building","x":0,"y":4,"w":5,"h":4},{"fixedId":"starter_ramp","type":"ramp","x":5,"y":5,"w":3,"h":2}],
 "zones":{"dock":[{"x":5,"y":0,"w":3,"h":12}],"yard":[{"x":8,"y":0,"w":4,"h":12}],"storage":[{"x":0,"y":0,"w":5,"h":4},{"x":0,"y":8,"w":5,"h":4}]},
 "structures":[{"structureId":"<sha256>","structureType":"extra_ramp","ordinal":1,"x":5,"y":0,"rotation":0,"w":3,"h":2,"status":"under_construction","placedAt":"2026-12-09T10:00:00.000Z","finishAt":"2026-12-09T10:10:00.000Z","completedAt":null,"xpClaimable":false}],
 "construction":{"structureId":"<sha256>","finishAt":"2026-12-09T10:10:00.000Z","remainingMs":555000},
 "capacity":{"loadingDocks":1,"queueSlots":0,"storageUnits":0},
 "nextBuilds":[{"structureType":"extra_ramp","nextOrdinal":2,"price":"3100000","durationMs":1200000,"requiredLevel":6,"w":3,"h":2,"allowedRotations":[0,180],"locked":true,"limitReached":false,"effects":{"loadingDocks":1,"rampLoadsPerHour":6}}],
 "cancelRefund":{"refundBps":5000,"ad":{"refundBps":10000,"dailyLimit":3,"usedToday":0,"remainingToday":3,"verification":"unavailable"}},
 "speedUp":{"altin":"deferred","rewardedAd":"deferred"},
 "currency":"LGC","scale":2}}
```

`status` türetilmiş etkili durumdur; `capacity` yalnız etkili completed yapıları sayar (fixed rampa dahil `loadingDocks`). `nextBuilds` her tür için bir satır; `locked/limitReached` sunum ipucudur, mutation yeniden doğrular. Şirketsiz `hasCompany:false`; facility provision edilmemiş `facilityReady:false` ve boş alanlar. Bozuk state satırı gizlemez, request'i reddeder. Unity önizleme (yeşil/kırmızı hayalet) için bu geometriyi kullanabilir, fakat istemci uygunluk sonucu otorite değildir.

## 8. Hata kodları — PROPOSED

| details.code | Callable code | messageKey |
|---|---|---|
| FACILITY_NOT_READY | failed-precondition | errors.facility_not_ready |
| FACILITY_LOCKED | failed-precondition | errors.facility_locked |
| FACILITY_LIMIT_REACHED | resource-exhausted | errors.facility_limit_reached |
| FACILITY_PLACEMENT_INVALID | failed-precondition | errors.facility_placement_invalid |
| FACILITY_CELL_OCCUPIED | failed-precondition | errors.facility_cell_occupied |
| FACILITY_QUEUE_BUSY | failed-precondition | errors.facility_queue_busy |
| FACILITY_STALE | failed-precondition | errors.facility_stale |
| CONSTRUCTION_NOT_ACTIVE | failed-precondition | errors.construction_not_active |
| CONSTRUCTION_NOT_FINISHED | failed-precondition | errors.construction_not_finished |
| AD_VERIFICATION_UNAVAILABLE | failed-precondition | errors.ad_verification_unavailable |
| AD_REFUND_LIMIT_REACHED | resource-exhausted | errors.ad_refund_limit_reached |

Mevcutlar korunur: INSUFFICIENT_FUNDS, UNAUTHENTICATED, INVALID_ARGUMENT, UNSUPPORTED_PROTOCOL, IDEMPOTENCY_CONFLICT, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Config/hash/claim/bounds hataları generic FAILED_PRECONDITION. Details sabit `{code,messageKey}`; path/stack/private state yok. Unity EN/TR/DE anahtarları üç tabloya eklenir. Conflict/invalid/stale/busy hatalarında otomatik retry yok.

## 9. Maliyet tahmini — PROPOSED

SDK logical point read sayıları; fiyat garantisi değildir, retry/index ek olabilir.

| İşlem | Transaction read | Write | Not |
|---|---|---|---|
| placeStructure | ~13 (receipt 1, foundation 8, facility state 1, facility catalog 1, claim+ledger 2) | 6 (facility, finance, progression, ledger, claim, receipt) | commit sonrası +1 receipt read |
| cancelConstruction | ~13 | 6 | aynı |
| claimStructureCompletion | ~13 | 6 | delta 0, XP |
| Replay | ~9–11 | 0 | current foundation + receipt (+state integrity) |
| getMyFacilityState | foundation 7/8 + state 1 + catalog 1 ≈ 10 | 0 | query yok |

Liste taraması, scheduler, global lock/counter, yeni dependency yoktur.

## 10. Hızlandırma kancası — DEFERRED

Gelecekte `speedUpConstruction` komutu: payload `{structureId, method}`; `method` `"altin"` veya `"rewarded_ad"`.

- Invariant: yeni `finishAt' = max(now, finishAt − reductionMs)`; **finishAt asla trusted now'dan geriye çekilmez**, böylece geçmiş çevrimdışı pencereler ve settle edilmiş hesaplar değişmez.
- `rewarded_ad`: reductionMs aday 1800000 (30 dk), günde 5. Yalnız reklam ağının server-side verification (SSV) callback'iyle server'ın yazdığı tek kullanımlık reklam ödül kaydı tüketilerek; istemcinin "izledim" beyanı kabul edilmez. Günlük sayaç server UTC gününe bağlı.
- `altin`: ayrı Altın cüzdanı ve ledger'ından server fiyatıyla debit ([altin-para-birimi-notu.md](../design/altin-para-birimi-notu.md)); LGC wallet'a dokunmaz.
- Structure şemasına ileride `speedUps:[{method,reductionMs,at,sourceId}]` (bounded) eklenir; bu schemaVersion artışı ve migration gerektirir. v2.0 şeması bu alanı içermez.
- Premium ikinci inşaat kuyruğu: `maxConstructionQueue` katalog alanı 2'ye çıkar, entitlement server'da doğrulanır — DEFERRED.

## 11. Durum özeti

IMPLEMENTED (yalnız yerel emülatör, Gün 3): katalog doğrulaması, ızgara, state şeması, provisioning, place/cancel/claimStructureCompletion, lazy completion, getMyFacilityState, hata kodları; sapmalar §12. Owner incelemesi bekleniyor. DEFERRED: upgrade/taşıma/yıkma, hızlandırma, ikinci kuyruk, gerçek katalog yayımı. UNKNOWN: nihai grid boyutu, zone yerleşimi, fiyat/süre/etki değerleri, iptal iade oranı. **Production/deploy BLOCK devam eder.**

## 12. Uygulama notu ve sapmalar — Gün 3

Kod: `facilityModel.ts` (saf katalog/ızgara/state/yerleştirme kuralları), `facility.ts` (callable'lar, okuma), `devFacilityCatalog.ts` (emülatör fixture'ı). Callable'lar (LOCAL, `us-central1`, maxInstances 1): `provisionCompanyStarterFacility`, `placeStructure`, `cancelConstruction`, `claimStructureCompletion`, `getMyFacilityState`. Rules/index değişmedi (default-deny yeterli, query yok).

Sözleşmeden sapmalar (owner onayı gerekir):

1. **`Structure.placementSeq`** alanı eklendi. structureId `{domain,companyId,type,ordinal,placementSeq}` hash'i olduğundan, okumada kimliği yeniden kanıtlamak için yerleştirme anındaki seq saklanır. Strict şema bu alanı zorunlu tutar.
2. **`layoutVersion`** = katalog version'ı (ayrı layout kimliği yok; fixed/zone katalogdadır).
3. **Provisioning callable'ı**: §4'teki internal `provisionStarterFacility`, `provisionCompanyStarterFleet` modeliyle LOCAL callable `provisionCompanyStarterFacility` olarak açıldı (payload `{}`; seçiciler server sabiti `lc_dev_facility_v2` / `lc_dev_offline_v3` (Gün 4: staff pin'li kurallar, [STAFF_CONTRACT](STAFF_CONTRACT.md); Gün 3'te `lc_dev_offline_v2`, düzeltmeden önce v1). Aynı transaction'da facility state + `state/offlineEarnings` + marker `provisioning/starterFacility` `{schemaVersion,companyId,catalogVersion,catalogHash,rulesVersion,rulesHash,committedAt}` yazılır. Economy hazır değilse FAILED_PRECONDITION; ikinci paket FAILED_PRECONDITION.
4. **Hata eşlemeleri**: economy hazır değil veya facility yok → `FACILITY_NOT_READY`. `count == maxCount` iken her ordinal `FACILITY_LIMIT_REACHED` (STALE'den önce). `cancelConstruction` bilinmeyen/tamamlanmış structureId → `CONSTRUCTION_NOT_ACTIVE`. `claimStructureCompletion` bilinmeyen structureId veya ikinci claim → generic `FAILED_PRECONDITION`. maxXp taşması → FAILED_PRECONDITION.
5. **Katalog sınırları** (sözleşmede yoktu): toplam tier sayısı ≤ 16 (= state structures üst sınırı); effect değerleri ≤ 1000000 (feePerLoadBonus ≤ maxBalance); allowedRotations unique ve sıralı saklanır.
6. **getMyFacilityState ek alanları**: `nextBuilds[].zone`, `cancelRefundBps`; limit dolmuş satırda `nextOrdinal/price/durationMs/requiredLevel` null; `effects` yalnız sıfır olmayan anahtarları içerir ve `feePerLoadBonus` decimal string'dir; `construction` aktif inşaat yoksa null. Economy hazır değilse `{hasCompany, economyReady:false, facilityReady:false}`.
7. **Fiyat fixture'ı kaynak kodda**: `devFacilityCatalogDocument(economy)` yalnız emülatör seed'i ve testler içindir (`devFleetCatalog.ts` modeli); callable'lar yalnız Firestore'daki doğrulanmış katalog belgesini okur, runtime default'u yoktur. Gün 4: emülatöre seed eden guard'lı araç `backend/scripts/seed-emulator.mjs` eklendi (yalnız `demo-logisticore-local` + `FIRESTORE_EMULATOR_HOST`).
8. Testler: `tests/facility.unit.test.mjs` (saf kurallar), `tests/facilityFlow.unit.test.mjs` (bellek içi Firestore sahtesiyle uçtan uca komut akışları: provisioning, place/replay/conflict/busy/stale/occupied, lazy completion, claim XP, cancel/refund, lock/fon/allowlist). Java bu makinede yok; emülatör integration testi yazılmadı/koşulmadı.

## 13. Gün 3 düzeltmesi — owner kararları (8 Aralık 2026)

- Başlangıç arsası 12×12, `plotId` katalog alanı ve genişleme uzatma noktası (§3). Yapı ölçüleri ve fiyatları §2 (birim: 1 teslimat = R1 net 3100 LGC).
- İptal iadesi %50; doğrulanmış ödüllü reklamla %100, günde 3 (§5.2). Doğrulama arayüzü (`AdRewardVerifier`, `facility.ts`) şimdilik daima `AD_VERIFICATION_UNAVAILABLE` döner; gerçek SSV doğrulaması Gün 7–8.
- getMyFacilityState ek alanları: `plotId`, `cancelRefund{refundBps, ad{refundBps, dailyLimit, usedToday, remainingToday, verification}}` (`verification:"unavailable"` doğrulayıcı hazır olana kadar). `cancelRefundBps` geriye uyum için korunur.
- Katalog şeması: `plotId` ve `adCancelRefund` alanları eklendi (schemaVersion 1 korunur; emülatör fixture'ı yeni version `lc_dev_facility_v2`). Eski `lc_dev_facility_v1` belgeleri yeni strict şemada geçersizdir; emülatörde yeniden seed + provision gerekir (yalnız yerel; migration yok). Offline kuralları facility hash'ini pinlediği için fixture `lc_dev_offline_v2` oldu.

## 14. Gün 4 — personel etkisi

Yapılar personel kadro sınırlarını belirler ([STAFF_CONTRACT](STAFF_CONTRACT.md) §2/§5): tamamlanmış her **ek rampa** forklift operatörü sınırını +1, her **depo bölümü** depo işçisi sınırını +2 artırır (sentetik katalog); inşaattaki yapı saymaz. Personel komutları tesis belgesine yazmaz ve `getMyFacilityState` şekli değişmez. Tesis üretim oranları yalnız çevrimdışı tahakkuk formülünde birleşir ([OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) §14).
