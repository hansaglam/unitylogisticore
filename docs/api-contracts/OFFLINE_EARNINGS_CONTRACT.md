# OFFLINE_EARNINGS_CONTRACT — v2.0 çevrimdışı kazanç (taslak)

8 Aralık 2026 taslak; **Gün 3 (8 Aralık 2026): yalnız yerel emülatörde IMPLEMENTED** (`backend/functions/src/offlineEarnings.ts`, `offlineEarningsModel.ts`). **Gün 4: personel bağlandı** ([STAFF_CONTRACT](STAFF_CONTRACT.md)); personel varken üretim sıfırdan büyüktür. Sapmalar §13–§14'tedir. Hedef yalnız `demo-logisticore-local` emülatörü; **production/deploy/migration BLOCK devam eder**, sign-in ve production işleri beklemededir. Sayılar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) kaynaklı **UNAPPROVED CANDIDATE**; JSON örnekleri sentetiktir. Legacy istemcideki çevrimdışı kazanç davranışının anlamı UNKNOWN'dır ve eşlenmez.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "birikeni topla" der. Süre, oran, tavan, maaş ve tutar tamamen server saatinden ve server state'inden hesaplanır. UID yalnız trusted Auth context'inden gelir. `claimOfflineEarnings` finansal komuttur: istemcide **asla otomatik yeniden denenmez**; kayıp yanıt aynı key ve aynı payload ile kullanıcı eylemiyle tekrar gönderilir.

## 1. Model özeti

Tesis, personel varken sürekli "üçüncü taraf yükleme hizmeti" üretir. Üretim zamana bağlı bir **tahakkuk**tur; para ancak `claimOfflineEarnings` ile tek ledger satırında wallet'a geçer. Scheduler, cron, Pub/Sub, timer veya arka plan ödemesi yoktur: hesap claim anında (ve gösterim için read anında) pure fonksiyonla yapılır. Bu, [DELIVERY_CONTRACT](DELIVERY_CONTRACT.md) lazy-completion modelinin aynısıdır.

Personel yoksa üretim 0'dır (hazırlık kapasitesi 0). Personel kataloğu/state'i [STAFF_CONTRACT](STAFF_CONTRACT.md)'ın konusudur; bu belge yalnız ihtiyaç duyduğu özet alanları tanımlar.

## 2. Kurallar kataloğu — PROPOSED

`v2OfflineEarningsRules/{version}` immutable, strict schema1:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only"
economyVersion, economyHash
facilityCatalogVersion, facilityCatalogHash          FACILITY_CONTRACT kataloğu
staffCatalogVersion, staffCatalogHash                 PROPOSED STAFF kataloğu (maaş ve verim)
policy:"offline_facility_v1"
baseArrivalPerHour        aday 6
baseFeePerLoad            aday 50000 (minor)
baseCapMs                 aday 14400000 (4 sa)
managerCapBonusMs         aday 14400000 (+4 sa, depo müdürüyle 8 sa)
premiumCapBonusMs         v2.0'da zorunlu 0 (Premium +4 sa DEFERRED)
minClaimWindowMs          aday 60000
maxClaimMinor             tek claim üst sınırı, ≤ economy.maxBalance
```

Staff kataloğundan okunan alanlar (aday): `warehouse_worker {prepLoadsPerHour:4, salaryPerHour:30000}`, `forklift_operator {rampLoadsPerHour:6, salaryPerHour:45000}`, `warehouse_manager {salaryPerHour:90000, capBonus:true}`. Facility kataloğundan: rampa/bekleme/depo `effects` ve fixed rampa sayısı. Tüm değerler nonnegative safe integer; hash zinciri acyclic (rules → facility/staff/economy). Version içeriği değişirse fail-closed; latest pointer yoktur.

## 3. Canonical state — PROPOSED

`v2Companies/{companyId}/state/offlineEarnings`:

```text
schemaVersion:1, companyId
rulesVersion, rulesHash
anchorAt              canlı tahakkuk penceresinin başlangıcı (trusted server Timestamp)
lastSeenAt            son başarılı claim'in trusted server zamanı ("yokken" süresinin başı)
pendingMinor          rebase ile eski oranlarda dondurulmuş, henüz ödenmemiş tahakkuk (safe integer ≥0)
pendingCreditedMs     pendingMinor'u üreten, tavana sayılmış süre (ms)
claimSeq              monotonic safe integer; her başarılı claim'de +1
createdAt, updatedAt
```

- `lastSeenAt` ve `anchorAt` **yalnız server saatinden** yazılır; istemci zaman, süre, timezone veya "kaç saat yoktum" alanı gönderemez. Cihaz saatini değiştirmek hiçbir şeyi etkilemez.
- `pendingMinor` bakiye değildir ve ikinci para otoritesi değildir; yalnız henüz settle edilmemiş tahakkukun dondurulmuş kaydıdır. Wallet yalnız `state/finance`'tır.
- Oluşturma: `provisionStarterFacility` ile aynı transaction'da `anchorAt=lastSeenAt=now`, pending 0, claimSeq 0 ([FACILITY_CONTRACT](FACILITY_CONTRACT.md) §4).

**Rebase:** Personel işe alma/çıkarma gibi oranı değiştiren ve `finishAt` ile ifade edilemeyen her komut, kendi transaction'ında önce eski girdilerle `[anchorAt, now]` penceresini hesaplar, sonucu `pendingMinor`/`pendingCreditedMs`'e ekler (tavan dahilinde) ve `anchorAt=now` yapar. Ledger/wallet yazmaz. ~~Yapı tamamlanmaları rebase gerektirmez; pencere `finishAt` noktalarında bölünür (§4).~~ **10 Aralık'tan beri (§17):** yapı etkisi claim ile başlar; `claimStructureCompletion` da rebase eden komutlardandır.

## 4. Pure hesap fonksiyonu — PROPOSED

Deterministik, saf, I/O'suz: aynı girdi daima aynı çıktı. Firestore, saat veya rasgelelik okumaz; çağıran trusted `nowMs` verir.

```text
computeOfflineAccrual({
  rules, facilityCatalog, staffCatalog,
  structures: [{type, finishAtMs}],            yalnız claim edilmiş yapılar (§17; eskiden: iptal edilmemiş tüm yapılar)
  staff: {warehouseWorkers, forkliftOperators, warehouseManagers},
  anchorMs, nowMs, pendingMinor, pendingCreditedMs
}) -> {
  capMs, creditedMs, cappedMs, capped,
  grossMinor, salaryMinor, windowNetMinor,
  claimableMinor,                              = pendingMinor + windowNetMinor
  segments: [{fromMs, toMs, loadsPerHour, feePerLoad, salaryPerHour}]
}
```

Hesap:

```text
capMs        = baseCapMs + (warehouseManagers >= 1 ? managerCapBonusMs : 0) + premiumCapBonusMs(=0)
remainingCap = max(0, capMs - pendingCreditedMs)
windowEnd    = min(nowMs, anchorMs + remainingCap)      en erken kısım kredilenir
segments     = [anchorMs, windowEnd] aralığı, içine düşen finishAtMs noktalarında bölünür
her segment için (segment başında etkin yapılarla):
  ramps        = fixedRamps + count(extra_ramp, finishAtMs <= fromMs)
  rampCap      = min(ramps, forkliftOperators) * rampLoadsPerHour
  prepCap      = warehouseWorkers * prepLoadsPerHour
  arrivalCap   = baseArrivalPerHour + count(waiting_area etkin) * arrivalPerHour
  loadsPerHour = min(rampCap, prepCap, arrivalCap)
  feePerLoad   = baseFeePerLoad + count(storage_section etkin) * feePerLoadBonus
  salaryPerHour= Σ rol sayısı * salaryPerHour
grossMinor     = floor( Σ loadsPerHour*feePerLoad*segMs / 3600000 )     BigInt
salaryMinor    = ceil ( Σ salaryPerHour*segMs / 3600000 )               BigInt
windowNetMinor = max(0, grossMinor - salaryMinor)
claimableMinor = min(pendingMinor + windowNetMinor, maxClaimMinor)
```

- Bütün ara işlemler BigInt; sonuçlar `Number.isSafeInteger` ile doğrulanır. Float, yüzde, ondalık saat yok.
- Maaş yalnız kredilenen pencere için tahakkuk eder; oyuncu 3 gün yoksa yalnız tavan süresi kadar maaş düşer. Pencere net'i negatifse 0'a tabanlanır: wallet çevrimdışı hesap yüzünden **asla azalmaz** (soft-lock yok). Tabanlama açık sorudur.
- Müdür tavanı rebase sayesinde yalnız işe alındığı andan sonrasına uygulanır; claim'den hemen önce müdür alıp geçmiş 8 saati kazanmak mümkün değildir.

Sentetik örnek: 1 sabit rampa, 1 operatör, 1 işçi, 1 bekleme alanı, depo bölümü yok; 5 saat yok. `capMs=14400000`, `creditedMs=14400000`, `capped=true`; `loadsPerHour=min(6,4,9)=4`, `feePerLoad=50000`; gross `4*50000*4 = 800000`, maaş `75000*4 = 300000`, net **500000 minor (5000 LGC)**.

## 5. Teslimatlarla etkileşim — çift sayım yok

- Formül **teslimat, sözleşme veya araç belgelerini girdi olarak almaz.** Oyuncunun kendi sevkiyatları (aktif sözleşmeler) yalnız `claimDeliveryReward` ile, kendi `delivery_{deliveryId}` kaynağı ve `delivery_net_reward` ledger satırıyla settle olur.
- `claimOfflineEarnings` hiçbir teslimatı tamamlamaz, assignment bırakmaz, delivery ödülünü toplamaz. Yokken varmış teslimatlar `getMyDeliveries` içinde `arrivalReady:true` görünür ve ayrı ayrı claim edilir.
- "Yokken kazandın" ekranı iki kaynağı yan yana gösterebilir (tesis tahakkuku + hazır teslimatların toplam net'i), fakat bunlar ayrı komut, ayrı source, ayrı ledger satırıdır; tek ledger'da toplanmaz.
- Depo müdürünün "boşalan rampaya otomatik sözleşme" etkisi v2.0'da oranların içinde soyutlanır; hiçbir contract/delivery belgesi yaratılmaz. Gerçek otomatik sözleşme kabulü (v2.3 otomasyon) DEFERRED; eklenirse soyut terim yeni rules version'da kaldırılmalıdır.

## 6. claimOfflineEarnings — PROPOSED

LOCAL authenticated callable, `us-central1`, maxInstances 1, `executeCommand` receipt'li.

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_offline_001","payload":{"claimSeq":7}}
```

Payload allowlist **tam olarak** `claimSeq` (safe integer). Süre, saat, tutar, çarpan, boost, companyId, UID gibi her ek alan `INVALID_ARGUMENT`. `claimSeq` istemcinin okuduğu pencereyi bağlar.

Doğrulama sırası (tüm okumalar ilk yazıdan önce, tek transaction):

1. Envelope/protocol/key/allowlist.
2. Receipt read; aynı key + intent → tarihsel replay (özgün result ve serverTime), farklı intent → `IDEMPOTENCY_CONFLICT`.
3. Trusted UID → `readFoundation` owner/company/identity/economy/migration.
4. Offline state + `v2OfflineEarningsRules/{state.rulesVersion}` hash pin; facility state + katalog pin; staff özeti + katalog pin. Eksik → `OFFLINE_EARNINGS_NOT_READY`; drift → `FAILED_PRECONDITION`.
5. `payload.claimSeq == state.claimSeq`, yoksa `OFFLINE_EARNINGS_STALE` (iki cihaz/çift dokunuşta ikinci farklı key'li claim tek kazananla biter).
6. Trusted `now`; `computeOfflineAccrual`. `pendingMinor == 0` ve canlı pencere `< minClaimWindowMs`, veya `claimableMinor == 0` → `OFFLINE_EARNINGS_NOT_READY` (yazı yok).
7. `planEconomyMutation`: delta `+claimableMinor`, XP 0, reason **`offline_earnings`**, source `offline_{SHA-256(companyId + ':' + claimSeq)}`; claim/ledger yokluğu; wallet maxBalance taşarsa tüm işlem reddedilir (kısmi ödeme/capping yok, delivery politikasıyla aynı).
8. Tek write phase: offline state (`anchorAt=lastSeenAt=now`, pending 0, `claimSeq+1`, updatedAt) + finance/progression/ledger/claim + create-only açıklama kaydı `v2Companies/{companyId}/offlineSettlements/{operationId}` (`schemaVersion, operationId, claimSeq, windowStart, windowEnd, capMs, creditedMs, pendingMinor, grossMinor, salaryMinor, netMinor, rulesVersion, rulesHash, inputsHash, committedAt`) + gerekiyorsa facility completion materialize + receipt.

Açıklama kaydı ikinci wallet veya ikinci claim değildir ([SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) journal modeli). Kaynak claimSeq'e bağlı olduğundan her pencere tek kez ödenir; aynı veya farklı key ikinci ödeme yapamaz.

Result:
```json
{"protocolVersion":1,"serverTime":"2026-12-10T08:00:00.000Z","result":{"claimSeq":7,"status":"claimed","amount":"500000","currency":"LGC","scale":2,"awayMs":18000000,"creditedMs":14400000,"capMs":14400000,"capped":true,"balance":"3310000","operationId":"<sha256>","adBoost":{"status":"deferred"}}}
```

## 7. getMyOfflineEarnings — "Yokken X LGC kazandın" okuma şekli

Request tam olarak `{"protocolVersion":1}`. Read-only transaction; claim, rebase, materialize veya receipt yok. Tutar bir tahmindir; mutation yeniden hesaplar.

```json
{"protocolVersion":1,"serverTime":"2026-12-10T07:59:58.000Z","result":{
 "hasCompany":true,"economyReady":true,"offlineReady":true,
 "claimSeq":7,"lastSeenAt":"2026-12-10T02:59:58.000Z","awayMs":18000000,
 "capMs":14400000,"creditedMs":14400000,"capped":true,
 "estimate":{"grossMinor":"800000","salaryMinor":"300000","pendingMinor":"0","claimableMinor":"500000"},
 "rate":{"loadsPerHour":4,"feePerLoad":"50000","grossPerHour":"200000","salaryPerHour":"75000","netPerHour":"125000"},
 "claimable":true,"minClaimWindowMs":60000,
 "staffReady":true,"staffHire":{"requiredLevel":2,"priceMinor":"300000"},
 "adBoost":{"status":"deferred","multiplierBps":null,"remainingToday":null},
 "premiumCapBonus":"deferred",
 "currency":"LGC","scale":2}}
```

`staffHire` (27 Aralık eki): şirketin ilk alabileceği personel, yani katalogdaki 1. kademelerden önce en düşük `requiredLevel`, eşitse en düşük `hirePrice`. `staffReady` false iken `null`. "Sıradaki hedef" kartı "ilk personelini al" hedefini bu seviyeye gelmeden göstermez; istemci seviye ya da fiyat sabiti tutmaz, alan yoksa hedef eskisi gibi görünür.

Unity "Yokken {amount} kazandın" metnini `claimableMinor` + scale ile yerelleştirir (EN/TR/DE, `LocalizedFormatting`); `awayMs` ve `capped` ile "Tavan doldu, depo müdürü ile 8 saate çıkar" ipucu gösterebilir. Ekran claim sonucu gelen `amount`'u nihai gösterir. İstemci tutarı kendi hesaplamaz.

## 8. Anti-abuse — PROPOSED

- Saat yalnız server: `Date.now` callable içinde; istemci süre/saat alanı reddedilir; cihaz saati önemsiz.
- Tavan: kredilenen süre `capMs`'i aşamaz; tek claim `maxClaimMinor` üst sınırlı.
- Tek pencere tek ödeme: `claimSeq` pin + kalıcı claim/ledger source; çok cihaz eşzamanlılığında Firestore transaction tek kazanan üretir.
- Spam: `minClaimWindowMs` ve sıfır tutar reddi gereksiz yazıyı önler. Rate limit/App Check DEFERRED.
- Geriye dönük oran manipülasyonu yok: personel değişimi ve yapı claim'i rebase eder; yapı etkisi claim anından başlar (§17); iptal yalnız `finishAt` öncesi (geçmişe etkisi yok); gelecekteki hızlandırma `finishAt`'i trusted now'dan geriye çekemez (FACILITY_CONTRACT §10).
- Hesap değiştirme: tahakkuk şirkete bağlıdır, UID→company mapping her işlemde doğrulanır.

## 9. Ödüllü reklam ve Premium

**29 Aralık:** reklam AD_REWARD_CONTRACT'taki ayrı komutlarla yapıldı (`offline_double`): oyuncu önce kazancını alır, son bir saatte aldığı tutar reklamla bir kez daha gelir, **en çok 10.000 LGC**, Türkiye günü başına bir kez. `claimOfflineEarnings` ve payload'ı değişmedi, `adBoost` `"deferred"` kalır. Aşağıdaki eski aday tasarımın reklam kısmı (`{claimSeq, adRewardId}`, günde 3, 2×) **uygulanmaz**; Premium DEFERRED.

- Gelecek payload `{claimSeq, adRewardId}`: `adRewardId`, reklam ağının server-side verification (SSV) callback'iyle server'ın yazdığı tek kullanımlık kayıttır; istemci beyanı kabul edilmez. Çarpan aday `multiplierBps:20000`, günde 3 (server UTC günü). Bonus ayrı source ve ayrı ledger satırı (`offline_earnings_ad_bonus`) ile yazılır ki taban tutar denetlenebilir kalsın. v2.0'da `adRewardId` gönderilirse `INVALID_ARGUMENT`.
- Premium +4 sa: `premiumCapBonusMs` v2.0 rules'ta 0 olmak zorundadır; ileride server'da doğrulanmış abonelik entitlement'ı ile, yeni rules version'da açılır. Premium kazanç oranını artırmaz (sıralama adaleti).

## 10. Hata kodları — PROPOSED

| details.code | Callable code | messageKey |
|---|---|---|
| OFFLINE_EARNINGS_NOT_READY | failed-precondition | errors.offline_earnings_not_ready |
| OFFLINE_EARNINGS_STALE | failed-precondition | errors.offline_earnings_stale |

Mevcutlar: UNAUTHENTICATED, INVALID_ARGUMENT, UNSUPPORTED_PROTOCOL, IDEMPOTENCY_CONFLICT, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Bounds/config/claim hataları generic FAILED_PRECONDITION; details sabit `{code,messageKey}`. STALE/NOT_READY'de otomatik retry yok; istemci state'i yeniden okur.

## 11. Maliyet tahmini — PROPOSED

| İşlem | Read | Write |
|---|---|---|
| claimOfflineEarnings | ~18 (receipt 1, foundation 8, offline state 1, rules 1, facility state+catalog 2, staff özeti+catalog 2, claim+ledger 2, journal 1) | 7 (offline state, finance, progression, ledger, claim, journal, receipt) +1 materialize gerekirse; commit sonrası +1 receipt read |
| Replay | ~9–11 | 0 |
| getMyOfflineEarnings | foundation 7/8 + 6 ≈ 14 | 0 |
| Rebase (personel komutu içinde) | +4 (offline state, rules, facility state, catalog; staff zaten okunur) | +1 (offline state) |

Query, liste taraması, scheduler, global sayaç yoktur. SDK logical sayılarıdır; fiyat garantisi değildir.

## 12. Durum özeti

IMPLEMENTED (yalnız yerel emülatör, Gün 3–4): kurallar kataloğu, state, pure fonksiyon, claim, read şekli, anti-abuse, hata kodları; Gün 4'te STAFF okuyucusu ve `hireStaff`/`fireStaff` içinden `rebaseOffline` (§14). Sapmalar §13. Owner incelemesi bekleniyor. DEFERRED: ödüllü reklam 2×, Premium +4 sa, gerçek otomatik sözleşme, rate limit/App Check. UNKNOWN: nihai oranlar, maaşlar, tavanlar, negatif pencere politikası, legacy çevrimdışı kazanç anlamı. **Production/deploy BLOCK devam eder.**

## 13. Uygulama notu ve sapmalar — Gün 3

Kod: `offlineEarningsModel.ts` (saf `computeOfflineAccrual`, `rateAt`, `claimNotReady`, `rebaseOffline`, kurallar/state doğrulaması), `offlineEarnings.ts` (`claimOfflineEarnings`, `getMyOfflineEarnings`, `readOfflineStaff` uzatma noktası). Rules/index değişmedi.

Sapmalar (owner onayı gerekir):

1. **STAFF pin'i null olabilir**: `staffCatalogVersion` ve `staffCatalogHash` ikisi birlikte `null` olabilir; bu "STAFF kataloğu yok" demektir ve personel sayısı/oranları 0 alınır (üretim 0, claim daima `OFFLINE_EARNINGS_NOT_READY`). Null olmayan pin şu an **fail-closed** reddedilir: `readOfflineStaff` (offlineEarnings.ts) STAFF tarafından `v2StaffCatalog/{version}` + şirket personel özeti okuyucusuyla doldurulacak tek uzatma noktasıdır. Personel işe alma/çıkarma komutları kendi transaction'larında `rebaseOffline` çağırmalıdır.
2. **Oran kaynakları genelleştirildi**: rampa başına yük/saat STAFF `forklift_operator.rampLoadsPerHour`'dan gelir; `ramps = sabit rampa sayısı + Σ etkin extra_ramp.effects.loadingDocks`; `arrivalCap = baseArrivalPerHour + Σ etkin arrivalPerHour`; `feePerLoad = baseFeePerLoad + Σ etkin feePerLoadBonus`. Aday katalogda sonuç §4 formülüyle aynıdır.
3. **Journal kimliği** `offlineSettlements/{operationId}` = ledger operationId'si (`sha256(companyId:source)`). `inputsHash` = hesap girdilerinin canonical digest'i (kurallar hash'i + katalog version'ı ile).
4. **Okuma DTO'su** ek alan `staffReady` (STAFF pin'i var mı); şirket/economy/offline hazır değilse `{hasCompany, economyReady, offlineReady:false}`. `rate.netPerHour` negatif olabilir (decimal string).
5. **Saat geriye giderse** pencere 0 kredilenir (hata yerine). `minClaimWindowMs` kontrolü `now − anchorAt` ile yapılır.
6. **Sınırlar**: `baseCapMs` 1..604800000, `managerCapBonusMs` ≤ 604800000, `minClaimWindowMs` ≤ `baseCapMs`, `maxClaimMinor` 1..maxBalance, `pendingMinor` ≤ `maxClaimMinor`, `premiumCapBonusMs` tam 0.
7. Testler: `tests/offlineEarnings.unit.test.mjs` (§4 sentetik örneği = 500000, segment bölme, tavan/müdür, negatif taban, floor/ceil, pending, maxClaim, saat geri, rebase, kurallar, payload) ve `tests/facilityFlow.unit.test.mjs` (STAFF seam'i üzerinden enjekte edilen personelle claim, replay, STALE, NOT_READY, journal, materialize).

## 14. Gün 4 — STAFF bağlantısı (8 Aralık 2026)

- §13.1 kapandı: `readOfflineStaff` pin'li `v2StaffCatalog/{staffCatalogVersion}`'ı okur, hash'i rules'taki `staffCatalogHash` ile doğrular ve `v2Companies/{companyId}/staff/state` roster'ını katalogla yeniden kanıtlar ([STAFF_CONTRACT](STAFF_CONTRACT.md) §3). Null pin hâlâ "personel yok" demektir.
- Yeni emülatör rules version'ı **`lc_dev_offline_v3`**: v2 ile aynı sayılar + `staffCatalogVersion:"lc_dev_staff_v1"` ve hash'i. Provisioning v3 kullanır; v2 belgeleri geçerli kalır.
- §4 formülü çalışan bazlı kapasiteye genelleşti: `rampCap` = en yüksek `rampLoadsPerHour`'lu `min(ramps, operatör)` operatörün toplamı; `prepCap = Σ işçi.prepLoadsPerHour`; `salaryPerHour = Σ çalışan maaşı`; `capMs` tavan bonusu en az bir `offlineCapBonus=1` çalışan (müdür) varken. Seviye 1 kadroyla §4 örneği aynen 500000 minor'dur.
- Rebase çağıranları: `hireStaff`, `fireStaff` (aynı transaction, wallet/ledger'a dokunmadan; işe alım ücreti ayrı `staff_hire` satırıdır). Maliyet tahmini §11 "Rebase" satırıyla uyumlu.
- Okuma DTO'sundaki `staffReady` artık "STAFF kataloğu pin'li ve okunabilir" demektir.

## 15. Gün 5 — Facility v3 (9 Aralık 2026)

Kurallar `lc_dev_offline_v4` (facility `lc_dev_facility_v3` + staff `lc_dev_staff_v2` pin'li). Şema bir alan kazanır: **`arrivalPerQueueSlot`** (nonnegative safe integer, ≤ 1000000). Facility v3'te yapı etkileri yalnız `loadingDocks`, `queueSlots`, `coldRoom` olduğundan oran formülü:

```text
ramps      = fixed rampalar (2) + Σ loadingDocks (finishAt <= t)
queueSlots = fixed rampalar (2) + Σ queueSlots   (finishAt <= t)       // daima == ramps
arrival    = baseArrivalPerHour + arrivalPerQueueSlot × queueSlots
loadsPerHour = min(en iyi min(ramps, operatör) forkliftlerin toplamı, prepLoadsPerHour, arrival)
feePerLoad = baseFeePerLoad                                             // feePerLoadBonus ve storage kalktı
```

Sentetik değerler: `baseArrivalPerHour 0`, `arrivalPerQueueSlot 3` (2 yer = 6/sa, v2 tabanıyla aynı; 5 yer = 15/sa), diğerleri v3 ile aynı. Soğuk odanın çevrimdışı etkisi yoktur (değeri depo bonusudur, [SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) Gün 5 eki). `lc_dev_offline_v1..v3` facility v1/v2'ye pinlidir ve yeni strict facility şemasında geçersizdir: yerel emülatörde yeniden seed + provision gerekir (migration yok). Null staff pin'i desteği kalır ama seed edilmez (yalnız testler).

## 16. Gün 6 — facility v3.1 repin (10 Aralık 2026)

Kurallar `lc_dev_offline_v5`: facility `lc_dev_facility_v4` + staff `lc_dev_staff_v3` pin'li. Formül ve değerler `lc_dev_offline_v4` ile birebir aynıdır (rampalar, bekleme yerleri, `arrivalPerQueueSlot 3`); yalnız pin'ler değişti. `lc_dev_offline_v4` facility v3'ü pinlediği için geçersizdir (yalnız yerel emülatör; yeniden başlat + seed + provision).

## 17. Claim edilmemiş yapı sayılmaz (10 Aralık 2026 owner kararı)

[FACILITY_CONTRACT](FACILITY_CONTRACT.md) §0.9: süresi bitmiş ama `claimStructureCompletion` ile claim edilmemiş ek rampa/soğuk oda şantiyedir ve çevrimdışı oranı etkilemez.

```text
structures (girdi) = facility.structures içinden xpClaimed=true olanlar
ramps      = fixed rampalar (2) + Σ claim edilmiş extra_ramp.loadingDocks
queueSlots = fixed rampalar (2) + Σ claim edilmiş extra_ramp.queueSlots      // daima == ramps
```

- `claimStructureCompletion` aynı transaction'da, yapıyı claim etmeden önce `rebaseOffline`'ı **claim öncesi** yapılarla çalıştırır (`anchorAt = now`, `pendingMinor`/`pendingCreditedMs` güncellenir; ledger/wallet yok). Bu nedenle claim edilmiş yapının `finishAt`'i hiçbir zaman `anchorAt`'ten sonra değildir ve claim'den önceki süre için geriye dönük kazanç oluşmaz; pencere bölme formülü (§4) değişmez.
- Okuma (`getMyOfflineEarnings`) ve `claimOfflineEarnings` yapı claim etmez; `claimOfflineEarnings` yalnız `status`'ü materialize eder.
- Kurallar/formül değerleri ve `lc_dev_offline_v5` pin'i değişmez (yalnız girdi kümesi daraldı).
