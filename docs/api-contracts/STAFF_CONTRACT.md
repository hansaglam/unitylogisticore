# STAFF_CONTRACT — v2.0 tesis personeli (taslak)

8 Aralık 2026 (plan Gün 4, "Gün 5–6" bloğu). **PROPOSED**; yalnız yerel emülatörde uygulanır (`backend/functions/src/staff.ts`, `staffModel.ts`, `staffRoster.ts`, `devStaffCatalog.ts`). Hedef yalnız `demo-logisticore-local`; **production/deploy/migration BLOCK devam eder**. Bütün sayılar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) §4 kaynaklı **UNAPPROVED CANDIDATE**; JSON örnekleri sentetiktir. Uygulama sapmaları §13'tedir.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "bu rolden bu seviyede birini işe al" veya "bu çalışanı çıkar" der. İşe alım ücreti, maaş, seviye kilidi, kadro üst sınırı, etki ve para server'dadır. UID yalnız trusted Auth context'inden gelir. `hireStaff` finansal komuttur, `fireStaff` çevrimdışı tahakkuku dondurur: ikisi de istemcide **asla otomatik yeniden denenmez**; kayıp yanıt aynı key ve aynı payload ile kullanıcı eylemiyle tekrar gönderilir ([COMMAND_CONTRACT](COMMAND_CONTRACT.md)).

## 1. Kapsam

Tesis personeli: **depo işçisi** (hazırlık hızı), **forklift operatörü** (rampada yükleme hızı; forklift/rampa başına 1 operatör), **depo müdürü** (çevrimdışı birikme tavanını uzatır; boşalan rampaya otomatik iş etkisi v2.0'da oran formülü içinde soyutlanır). Her çalışanın bir **seviyesi**, saatlik LGC **maaşı** ve tek bir **uzmanlığı** vardır (v2.0'da uzmanlık rolden türetilir: `preparation`, `loading`, `management`).

- **Şoför bu sözleşmenin dışındadır**: mevcut `hireDriver` ([COMMERCE_CONTRACT](COMMERCE_CONTRACT.md)) ve teslimat başına `driverCost` ([OPERATING_COST_CONTRACT](OPERATING_COST_CONTRACT.md)) aynen kalır. Şoförü saatlik maaşa çevirmek çift sayım yaratır (açık soru, ekonomi tablosu §10.3).
- Personel **tesis** personelidir: başlangıç tesisi provision edilmeden ([FACILITY_CONTRACT](FACILITY_CONTRACT.md) §4) işe alım yapılamaz.
- DEFERRED (v2.1+): vardiya sorumlusu, operasyon müdürü, uzmanlaşma/ikinci uzmanlık, terfi (seviye yükseltme), eğitim, çalışan adı/portresi, kıdem tazminatı, gerçek otomatik sözleşme kabulü (v2.3 otomasyon), Altın ile işe alım.

## 2. Server katalog — PROPOSED

`v2StaffCatalog/{version}` immutable, strict schema1:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only"
economyVersion, economyHash                       canonical EconomyConfig pin'i
facilityCatalogVersion, facilityCatalogHash       kadro sınırları yapı türlerine bağlıdır
maxStaffTotal                                     1..32 (tek belge sınırı)
roles:[RoleDef]                                   tam 3 kayıt, sıra sabit:
                                                  warehouse_worker, forklift_operator, warehouse_manager
```

`RoleDef`:

```text
role          "warehouse_worker" | "forklift_operator" | "warehouse_manager"
specialty     rolün sabit eşi: "preparation" | "loading" | "management"
limit         {base, perStructure:{extra_ramp, cold_room}}   (Gün 5 §14; v1: extra_ramp, waiting_area, storage_section)
              rol başına üst sınır = base + Σ (claim edilmiş yapı sayısı × perStructure[tür])   (§16)
levels        1..5 kayıt, level 1..n ardışık:
              {level, requiredLevel, hirePrice, salaryPerHour, effects}
effects       {prepLoadsPerHour, rampLoadsPerHour, offlineCapBonus}
```

Doğrulama: `hirePrice` positive safe integer ≤ economy.maxBalance (ücretsiz işe alım yok); `salaryPerHour` positive safe integer ≤ economy.maxBalance (minor/saat); `requiredLevel` 1..threshold sayısı ve level ile azalmaz; `limit` değerleri 0..32. Etkiler rolle kısıtlıdır: işçi yalnız `prepLoadsPerHour ≥ 1`, operatör yalnız `rampLoadsPerHour ≥ 1`, müdür yalnız `offlineCapBonus = 1`; diğer etki alanları 0 olmak zorundadır. Ek/eksik alan, float, string sayı, bilinmeyen rol reddedilir. Canonical JSON SHA-256 hash `v2OfflineEarningsRules.staffCatalogHash` ve şirket personel belgesine pinlenir; aynı version içeriği değişirse fail-closed. Active pointer, publisher callable veya kaynak kodunda runtime default'u yoktur (fixture yalnız emülatör seed'i ve testler içindir).

Sentetik katalog (`lc_dev_staff_v1`; birim LGC, minor = ×100):

| Rol | Uzmanlık | Seviye | Açılış (şirket seviyesi) | İşe alım LGC (minor) | Maaş LGC/sa (minor) | Etki | Üst sınır |
|---|---|---|---|---|---|---|---|
| Depo işçisi | preparation | 1 | 2 | 3000 (300000) | 300 (30000) | hazırlık 4 yük/sa | 2 + 2 × depo bölümü |
| Depo işçisi | preparation | 2 | 5 | 6000 (600000) | 450 (45000) | hazırlık 6 yük/sa | aynı |
| Depo işçisi | preparation | 3 | 8 | 10000 (1000000) | 600 (60000) | hazırlık 8 yük/sa | aynı |
| Forklift operatörü | loading | 1 | 3 | 4000 (400000) | 450 (45000) | rampa 6 yük/sa | 1 + 1 × ek rampa (= rampa sayısı) |
| Forklift operatörü | loading | 2 | 6 | 8000 (800000) | 650 (65000) | rampa 8 yük/sa | aynı |
| Forklift operatörü | loading | 3 | 9 | 13000 (1300000) | 850 (85000) | rampa 10 yük/sa | aynı |
| Depo müdürü | management | 1 | 6 | 15000 (1500000) | 900 (90000) | tavan +4 sa (4 → 8 sa) | 1 |

Seviye 1 satırları ekonomi tablosu §4'ün aynısıdır; seviye 2–3 yeni adaydır (verim/maaş oranı korunur, işe alım ücreti verim artışından hızlı büyür). `maxStaffTotal = 16`.

## 3. Canonical state — PROPOSED

`v2Companies/{companyId}/staff/state` (ilk işe alımda `create`; yokluğu "personel yok, staffSeq 0" demektir):

```text
schemaVersion:1, companyId
catalogVersion, catalogHash      offline rules'un staff pin'i ile aynı olmak zorunda
staffSeq                          monotonic safe integer; her başarılı hire/fire'da +1
employees:[Employee]              0..maxStaffTotal, hireSeq artan sırada
createdAt, updatedAt
```

`Employee`:

```text
staffId        "st_" + SHA-256(companyId + ":" + hireSeq) ilk 24 hex; deterministik, tekrar kullanılmaz
hireSeq        işe alındığı andaki staffSeq + 1
role, specialty, level
hirePrice, salaryPerHour          katalogdan kopya; okumada katalogla birebir eşleşmezse fail-closed
hiredAt                           trusted server Timestamp
sourceId                          "staff_hire_" + staffId (ledger/claim kaynağı)
```

Bir şirketin kullanacağı staff kataloğu **istemci tarafından seçilmez**: `state/offlineEarnings.rulesVersion` → `v2OfflineEarningsRules/{v}.staffCatalogVersion/Hash`. Staff pin'i null olan kurallarla provision edilmiş şirket personel alamaz (`STAFF_NOT_READY`).

## 4. Maaş nasıl kesilir — PROPOSED

**Scheduler, cron, Pub/Sub, timer veya arka plan bordrosu yoktur.** Maaş zamana bağlı bir tahakkuktur ve tesis üretimiyle aynı pencerede, aynı pure fonksiyonla ([OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) §4) hesaplanır:

```text
salaryPerHour (segment) = Σ çalışan.salaryPerHour
salaryMinor  (pencere)  = ceil( Σ salaryPerHour × segMs / 3600000 )   BigInt
windowNetMinor          = max(0, grossMinor − salaryMinor)
```

İyi tanımlı settle noktaları:

1. **`claimOfflineEarnings`**: pencerenin net'i (üretim − maaş) tek `offline_earnings` ledger satırıyla wallet'a geçer; `offlineSettlements` journal'ı `grossMinor` ve `salaryMinor`'u ayrı saklar (denetlenebilir maaş kaydı).
2. **`hireStaff` / `fireStaff`**: kendi transaction'larında **önce `rebaseOffline`** çağrılır: eski kadroyla `[anchorAt, now]` penceresi hesaplanır, net'i `pendingMinor`/`pendingCreditedMs`'e dondurulur, `anchorAt = now`. Ardından kadro değişir. Wallet/ledger yazılmaz (işe alım ücreti hariç, §6). Böylece yeni maaş ve yeni verim yalnız değişiklik anından sonrasına uygulanır; geriye dönük oran manipülasyonu yoktur.
3. Maaş yalnız **kredilenen pencere** (birikme tavanı içinde) için tahakkuk eder. Oyuncu 3 gün yoksa yalnız tavan süresi kadar maaş düşer.
4. Pencere net'i negatifse 0'a tabanlanır: wallet maaş yüzünden **asla azalmaz** (ECONOMY-00 soft-lock kararı; açık soru ekonomi tablosu §10.2). Her pencere ayrı tabanlanır; hire/fire ile pencere bölmek işe alım ücretine mal olur.

Sonuç: maaş, LGC ekonomisinde düzenli bir gider kalemidir (net tesis gelirini düşürür) fakat bakiye eriten zamanlı kesinti değildir. Aktif ve çevrimdışı süre aynı tahakkuktur (tesis oyuncu ekrandayken de aynı formülle çalışır; Unity simülasyonu yalnız görseldir).

## 5. Personelin tesis oranlarına etkisi — PROPOSED

Her segment için (OFFLINE_EARNINGS_CONTRACT §4 genelleştirmesi, sapma §13 orada):

```text
ramps         = sabit rampa sayısı + Σ claim edilmiş extra_ramp.effects.loadingDocks   (§16)
rampCap       = en yüksek rampLoadsPerHour'lu min(ramps, operatör sayısı) operatörün rampLoadsPerHour toplamı
prepCap       = Σ işçi.prepLoadsPerHour
arrivalCap    = baseArrivalPerHour + Σ etkin arrivalPerHour
loadsPerHour  = min(rampCap, prepCap, arrivalCap)
capMs         = baseCapMs + (en az 1 çalışan offlineCapBonus=1 ise managerCapBonusMs : 0)
```

- Personel yoksa `loadsPerHour = 0` (üretim yok, maaş yok).
- Claim edilmiş yapı kadro üst sınırını artırır (`limit.perStructure`); inşaattaki veya süresi bitmiş ama claim edilmemiş yapı saymaz (§16). Claim edilmiş yapı iptal edilemediğinden üst sınır hiç düşmez; mevcut kadro hiçbir zaman zorla çıkarılmaz.
- `getMyFacilityState` değişmez. Unity simülasyonu hazırlık/yükleme animasyon hızını yalnız görsel olarak `getMyStaff.totals` alanlarından türetebilir; hiçbir oyun kuralı istemcide hesaplanmaz.

## 6. hireStaff — PROPOSED

LOCAL authenticated callable, `us-central1`, maxInstances 1, `executeCommand` receipt'li.

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_hire_001","payload":{"role":"warehouse_worker","level":1,"staffSeq":0}}
```

Payload allowlist **tam olarak** `role` (katalog rolü), `level` (safe integer ≥1), `staffSeq` (safe integer ≥0). Fiyat, maaş, companyId, UID, isim veya her ek alan `INVALID_ARGUMENT`. `staffSeq` istemcinin okuduğu kadroyu bağlar: çift dokunuş veya iki cihaz farklı key'lerle ikinci kez işe alamaz.

Doğrulama sırası (tüm okumalar ilk yazıdan önce, tek transaction):

1. Envelope/protocol/key/allowlist.
2. Receipt; aynı key + intent → tarihsel replay, farklı intent → `IDEMPOTENCY_CONFLICT`.
3. Trusted UID → `readFoundation`. Economy yok → `STAFF_NOT_READY`.
4. Facility state + katalog pin, offline state + rules pin (yok → `STAFF_NOT_READY`; drift → FAILED_PRECONDITION). Rules staff pin'i null → `STAFF_NOT_READY`. Staff kataloğu + hash, staff state (varsa) + pin.
5. `payload.staffSeq == state.staffSeq`, yoksa `STAFF_STALE`.
6. Katalogda `role`/`level` yok → `INVALID_ARGUMENT`. `requiredLevel > şirket seviyesi` → `STAFF_LOCKED`. Rol sayısı ≥ rol üst sınırı veya toplam ≥ `maxStaffTotal` → `STAFF_LIMIT_REACHED`.
7. Kaynak `staff_hire_{staffId}` claim/ledger yokluğu; trusted `now`.
8. Bakiye < `hirePrice` → `INSUFFICIENT_FUNDS`. `planEconomyMutation` delta `−hirePrice`, XP 0, reason **`staff_hire`**.
9. Tek write phase: `rebaseOffline` sonucu offline state'e (`anchorAt=now`, `pendingMinor`, `pendingCreditedMs`, updatedAt) + staff state create/update (`staffSeq+1`, yeni çalışan) + finance/progression/ledger/claim + receipt.

Result:

```json
{"protocolVersion":1,"serverTime":"2026-12-10T08:00:00.000Z","result":{"staffId":"st_<24hex>","role":"warehouse_worker","specialty":"preparation","level":1,
 "hirePrice":"300000","salaryPerHour":"30000","hiredAt":"2026-12-10T08:00:00.000Z","staffSeq":1,
 "currency":"LGC","scale":2,"balance":"1200000","operationId":"<sha256>"}}
```

## 7. fireStaff — PROPOSED

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_fire_001","payload":{"staffId":"st_<24hex>","staffSeq":1}}
```

Payload allowlist tam olarak `staffId`, `staffSeq`. Adım 1–5 hireStaff ile aynı; bilinmeyen `staffId` → `STAFF_NOT_FOUND`. İşten çıkarma **parasızdır**: işe alım ücreti iade edilmez, tazminat yoktur, ledger satırı yazılmaz. Write phase: `rebaseOffline` (çıkarılan çalışanın verimi ve maaşı değişiklik anına kadar sayılır) + staff state (`staffSeq+1`, çalışan listeden çıkar) + receipt. `staffId` tekrar kullanılmaz.

Result: `{"staffId":"st_…","status":"fired","staffSeq":2}`.

## 8. getMyStaff — PROPOSED

Request tam olarak `{"protocolVersion":1}`. Read-only transaction; rebase, materialize veya receipt yok.

```json
{"protocolVersion":1,"serverTime":"2026-12-10T08:00:00.000Z","result":{
 "hasCompany":true,"economyReady":true,"staffReady":true,"catalogVersion":"lc_dev_staff_v1","staffSeq":2,
 "employees":[{"staffId":"st_…","role":"warehouse_worker","specialty":"preparation","level":1,"salaryPerHour":"30000",
   "effects":{"prepLoadsPerHour":4},"hiredAt":"2026-12-10T08:00:00.000Z"}],
 "roles":[{"role":"warehouse_worker","specialty":"preparation","hired":1,"limit":2}, …],
 "totalHired":1,"maxStaffTotal":16,
 "totals":{"salaryPerHour":"30000","prepLoadsPerHour":4,"rampLoadsPerHour":0,"activeForklifts":0,"offlineCapBonus":false},
 "currency":"LGC","scale":2}}
```

`totals.rampLoadsPerHour` yalnız rampa sayısıyla sınırlanmış (en iyi `activeForklifts` operatörün) toplamıdır. Hazır değilse `{hasCompany, economyReady, staffReady:false}`.

## 9. getStaffHiringOptions — işe alım adayları/katalog okuması

Request tam olarak `{"protocolVersion":1}`. Read-only. v2.0'da aday havuzu **katalog satırlarıdır** (rol × seviye); rastgele aday, yenileme veya isim yoktur.

```json
{"protocolVersion":1,"serverTime":"…","result":{"hasCompany":true,"economyReady":true,"staffReady":true,
 "catalogVersion":"lc_dev_staff_v1","staffSeq":2,"companyLevel":4,"balance":"1200000","totalHired":1,"maxStaffTotal":16,
 "roles":[{"role":"forklift_operator","specialty":"loading","hired":0,"limit":1,
   "options":[{"level":1,"requiredLevel":3,"hirePrice":"400000","salaryPerHour":"45000","effects":{"rampLoadsPerHour":6},
     "canHire":true,"blockedReason":null}, …]}, …],
 "currency":"LGC","scale":2}}
```

`blockedReason`: `null` | `"locked"` | `"limit_reached"` | `"insufficient_funds"` (bu öncelikle). Yalnız bilgidir: mutation her şeyi yeniden doğrular. `effects` yalnız sıfır olmayan anahtarları içerir; para alanları decimal string'dir.

## 10. Hata kodları — PROPOSED

| details.code | Callable code | messageKey |
|---|---|---|
| STAFF_NOT_READY | failed-precondition | errors.staff_not_ready |
| STAFF_STALE | failed-precondition | errors.staff_stale |
| STAFF_LOCKED | failed-precondition | errors.staff_locked |
| STAFF_LIMIT_REACHED | resource-exhausted | errors.staff_limit_reached |
| STAFF_NOT_FOUND | failed-precondition | errors.staff_not_found |

Mevcutlar: UNAUTHENTICATED, INVALID_ARGUMENT, UNSUPPORTED_PROTOCOL, IDEMPOTENCY_CONFLICT, INSUFFICIENT_FUNDS, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Hiçbirinde otomatik retry yok; STALE'de istemci `getMyStaff`'ı yeniden okur.

## 11. Maliyet tahmini — PROPOSED

| İşlem | Read | Write |
|---|---|---|
| hireStaff | ~17 (receipt 1, foundation 8, facility state+marker+catalog 3, offline state+rules 2, staff catalog+state 2, claim+ledger 2) | 7 (offline state, staff state, finance, progression, ledger, claim, receipt) |
| fireStaff | ~15 | 3 (offline state, staff state, receipt) |
| getMyStaff / getStaffHiringOptions | ~15 | 0 |

Query, liste taraması, scheduler, global sayaç yoktur. SDK logical sayılarıdır.

## 12. Durum özeti

PROPOSED, yalnız yerel emülatör. DEFERRED: §1 listesi. UNKNOWN: nihai maaş/ücret/verim değerleri, seviye 2–3 açılışları, negatif pencere politikası, şoför maaş modeli. **Production/deploy BLOCK devam eder.**

## 13. Uygulama notu ve sapmalar — Gün 4 (8 Aralık 2026)

Kod: `staffModel.ts` (saf katalog/roster/kapasite/sınır/hire kontrolü, payload'lar), `staffRoster.ts` (pin'li katalog + roster okuyucusu), `staff.ts` (callable'lar), `devStaffCatalog.ts` (emülatör fixture'ı), `offlineEarnings.ts` (`readOfflineStaff` artık `readStaffRoster`'ı çağırır). Callable'lar (LOCAL, `us-central1`, maxInstances 1): `hireStaff`, `fireStaff`, `getMyStaff`, `getStaffHiringOptions`. Rules/index değişmedi (default-deny, query yok). Emülatör seed'i: `backend/scripts/seed-emulator.mjs` ([backend/README.md](../../backend/README.md)).

Sapmalar ve kararlar (owner onayı gerekir):

1. **Yeni offline rules version'ı**: staff pin'i için `lc_dev_offline_v3` eklendi; `provisionCompanyStarterFacility` artık v3 ile provision eder. `lc_dev_offline_v2` (null pin) geçerli kalır; onunla provision edilmiş şirket `STAFF_NOT_READY` alır (yalnız yerel; migration yok — emülatör kalıcı değildir, yeniden provision yeterli). Gün 3'teki `lc_dev_facility_v1 → v2` emsaliyle aynı.
2. **Çevrimdışı model genelleştirildi**: seviyeler farklı verim taşıdığı için `StaffHeadcount/StaffRates` yerine çalışan bazlı `StaffCapacity {prepLoadsPerHour, forkliftLoadsPerHour[], salaryPerHour, capBonus}` kullanılır; rampa kapasitesi en iyi `min(rampa, operatör)` operatörün toplamıdır (§5). Seviye 1 kadroda sonuç Gün 3 formülüyle birebir aynıdır (sözleşme örneği 500000 minor korunur).
3. **Katalog seçimi**: staff kataloğu şirketin pin'li offline rules'undan gelir; callable'da seçici yoktur.
4. **Hata sırası**: hire'da `STAFF_STALE` → bilinmeyen seviye `INVALID_ARGUMENT` → `STAFF_LOCKED` → `STAFF_LIMIT_REACHED` → `INSUFFICIENT_FUNDS`. Payload'da `level` 1..5 dışı ve katalog dışı rol `INVALID_ARGUMENT`; fire'da `staffId` biçimi `^st_[a-f0-9]{24}$`.
5. **Okuma**: `getMyStaff` ve `getStaffHiringOptions` ortak alanları `catalogVersion`, `staffSeq`; tesis/offline/staff hazır değilse `{hasCompany, economyReady, staffReady:false}`. Bozuk roster/katalog okumada da `FAILED_PRECONDITION` (fail-closed).
6. **Yapı materialize edilmez**: hire/fire tesis belgesine yazmaz; sınır hesabı `finishAt` ile türetilir.
7. Testler: `tests/staff.unit.test.mjs` (saf model), `tests/staffFlow.unit.test.mjs` (bellek içi Firestore: not-ready/v2 rules, hire debit/ledger/replay/conflict/stale, lock/limit/fon, tamamlanan ek rampa ile sınır artışı, "Yokken" 500000, fire/hire rebase, müdür tavanı, bozuk roster), `tests/offlineEarnings.unit.test.mjs` (karışık seviye operatörler), `tests/seedEmulator.unit.test.mjs`. Java yok; emülatör integration testi yazılmadı/koşulmadı.

## 14. Gün 5 — Facility v3 kadro sınırları (9 Aralık 2026)

`limit.perStructure` anahtarları facility v3 yapı türleridir: **`{extra_ramp, cold_room}`** (`waiting_area`, `storage_section` kaldırıldı; eski anahtarlar reddedilir). Katalog `lc_dev_staff_v2` (facility v3 pin'li); seviye/fiyat/maaş/etki satırları `lc_dev_staff_v1` ile aynıdır, yalnız sınırlar değişir:

| Rol | base | + ek rampa | + soğuk oda | Gerekçe |
|---|---|---|---|---|
| Depo işçisi | 2 | 1 | 2 | Depo bölümü kalktı; hazırlık kapasitesi rampa ve soğuk odayla büyür (en fazla 2+3+2 = 7) |
| Forklift operatörü | 2 | 1 | 0 | Rampa başına 1 operatör; tesis 2 rampayla başlar (en fazla 5) |
| Depo müdürü | 1 | 0 | 0 | Değişmedi |

`maxStaffTotal = 16` (en fazla 7 + 5 + 1 = 13). Sınırlar yalnız claim edilmiş yapılarla büyür (inşaattaki ve claim bekleyen yapı saymaz; §16).

## 15. Gün 6 — facility v3.1 repin (10 Aralık 2026)

Katalog `lc_dev_staff_v3`: facility `lc_dev_facility_v4` (FACILITY_CONTRACT §0, v3.1 yerleşimi) hash'ini pinler. Roller, sınırlar, fiyat ve maaşlar `lc_dev_staff_v2` ile birebir aynıdır; yalnız `facilityCatalogVersion/Hash` değişti. `lc_dev_staff_v2` facility v3'ü pinlediği için yeni katalogla geçersizdir (yalnız yerel emülatör; yeniden başlat + seed).

## 16. Claim edilmemiş yapı sayılmaz (10 Aralık 2026 owner kararı)

[FACILITY_CONTRACT](FACILITY_CONTRACT.md) §0.9: süresi bitmiş ama `claimStructureCompletion` ile claim edilmemiş ek rampa/soğuk oda şantiyedir.

- Kadro sınırı (`hireStaff` 6. adım `STAFF_LIMIT_REACHED`, `getMyStaff.roles[].limit`, `getStaffHiringOptions` `limit_reached`) yalnız claim edilmiş (`xpClaimed=true`) yapıları sayar.
- `getMyStaff.totals.rampLoadsPerHour/activeForklifts` rampa sayısı olarak claim edilmiş rampaları kullanır.
- Hesap trusted saate bağlı değildir (claim kalıcı bir state alanıdır). Katalog, şema ve payload değişmez.
