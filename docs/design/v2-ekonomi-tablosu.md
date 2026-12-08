# v2.0 — Ekonomi tablosu (gelir ve harcama)

8 Aralık 2026. **PROPOSED. Hiçbir şey uygulanmadı.** Bu belgedeki **her sayı UNAPPROVED CANDIDATE**'tir: ürün kararı, production config veya runtime default'u değildir. Production/deploy/migration **BLOCK** devam eder; sign-in ve production çalışmaları beklemededir. Kaynak plan: [yil-sonu-plani.md](yil-sonu-plani.md) (madde 7 "Ekonomi dengesi").

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. Bütün miktarlar integer minor unit'tir (LGC scale 2; `15000 LGC = 1500000 minor`). Tablolarda okunabilirlik için LGC yazılır; tüm değerler tam LGC olduğundan minor karşılığı ×100'dür. Float, yüzde ile çarpılmış ondalık veya istemci tarafı hesap yoktur; oranlar basis point ve BigInt ara işlemle uygulanır.

Kullanıcı kararları bu belgeye uygulandı:

- Premium birim **Altın**'dır ("elmas" kullanılmaz). Altın bu tabloda yalnız yer tutucu olarak geçer; cüzdanı yoktur, bkz. [altin-para-birimi-notu.md](altin-para-birimi-notu.md).
- **Yakıt yalnız teslimat başına bir maliyettir** (`fuelCost`, IMPLEMENTED kategori). Kaynak/stok değildir, üst barda gösterilmez, dolum/satın alma yoktur. Plan'daki Gün-1 "üst bar (para, elmas, yakıt)" satırı bu kararla güncellenmelidir: üst bar = LGC + Altın (+ seviye/XP).
- **Enerji sistemi yoktur.**

## 1. Mevcut durum (IMPLEMENTED, yalnız emülatör)

- Tek wallet `v2Companies/{companyId}/state/finance`; tek yazar `planEconomyMutation` ([ECONOMY_CONTRACT](../api-contracts/ECONOMY_CONTRACT.md)).
- Teslimat geliri: başarılı claim'de **tek net delta** `grossReward − (fuelCost + driverCost + maintenanceCost + tollCost)`, ledger reason `delivery_net_reward` ([OPERATING_COST_CONTRACT](../api-contracts/OPERATING_COST_CONTRACT.md), [SETTLEMENT_CONTRACT](../api-contracts/SETTLEMENT_CONTRACT.md)). Start'ta upfront debit yoktur; lazy completion (scheduler yok, claim'de settle).
- Harcama: `buyVehicle/hireDriver/acquireTrailer/openWarehouse/upgradeWarehouse`, ledger reason `commerce_purchase` ([COMMERCE_CONTRACT](../api-contracts/COMMERCE_CONTRACT.md)).
- Yapı (inşa), personel maaşı, çevrimdışı kazanç, günlük görev ve giriş ödülü için v2 backend'de kod **yoktur**. Legacy istemcideki çevrimdışı kazanç/görev davranışı v2 otoritesi değildir; anlamı **UNKNOWN**, eşlenmez.

## 2. Teslimat net geliri — PROPOSED

R1, ECONOMY-00 base adayının aynısıdır (gross 4500, gider 1400, net 3100). R2/R3 aynı gider oranlarıyla ölçeklenmiş yeni adaylardır. Süreler plandaki "kısa başlar (30 sn–2 dk), seviyeyle uzar" kuralına göre seçildi.

| Rota kademesi | Açılış seviyesi | Süre (aday) | Gross | Yakıt | Şoför | Bakım | Otoyol | Toplam gider | **Net** | XP (aday) |
|---|---|---|---|---|---|---|---|---|---|---|
| R1 kısa (şehir içi) | 1 | 2 dk (120000 ms) | 4500 | 700 | 400 | 200 | 100 | 1400 | **3100** | 20 |
| R2 bölgesel | 4 | 10 dk (600000 ms) | 12000 | 1900 | 1000 | 500 | 400 | 3800 | **8200** | 35 |
| R3 şehirlerarası | 7 | 45 dk (2700000 ms) | 36000 | 5600 | 3000 | 1500 | 1400 | 11500 | **24500** | 60 |

- R1 düşük/yüksek bantları ECONOMY-00'dan aynen: low gider 2000 → net 2500; high gider 700 → net 3800.
- Kurallar korunur: `gross > totalCosts` (pozitif net), maliyetler sözleşme kabulünde pinlenir, claim'de tek net ledger satırı.
- Verim sınırı: kontrat havuzu en çok 5 teklif/epoch (IMPLEMENTED üst sınır). Aday `epochDurationMs = 1200000` (20 dk), `maxAcceptedPerEpoch = 5` → R1 ile şirket başına saatte en çok 15 iş. Bu sınır olmazsa 2 dk'lık R1 saatte ~93000 LGC net üretir ve ilk günü bozar.
- Yakıt dinamik değildir (DEFERRED); tüketim formülü, araç verimi, şoför becerisine bağlı yakıt etkisi yoktur.

## 3. İnşa modu yapıları — PROPOSED

Katalog ve doğrulama ayrıntısı: [FACILITY_CONTRACT](../api-contracts/FACILITY_CONTRACT.md). "Seviye" v2.0'da aynı türden **kaçıncı yapı** olduğudur (ordinal); mevcut yapının yükseltilmesi (`upgradeStructure`) DEFERRED. Başlangıç tesisi 1 sabit rampa içerir (ücretsiz, inşa edilmez).

**Fiyat birimi (owner kararı, 8 Aralık 2026): 1 teslimat = erken oyun R1 tipik net kazancı = 3100 LGC (310000 minor)** (§2). Fiyatlar bu birimin tam katlarıdır. Başlangıç arsası 12×12 hücre (genişletilebilir; genişleme DEFERRED). #1 değerleri owner kararı; #2/#3 aday (ordinal n = n × #1, fiyat ve süre).

| Yapı | Ölçü | Ordinal | Açılış seviyesi | Maliyet LGC (minor) | ≈ teslimat | İnşa süresi | Etki |
|---|---|---|---|---|---|---|---|
| Ek rampa | 3×2 | #1 | 3 | 15500 (1550000) | 5 | 10 dk | Eşzamanlı yükleme +1 rampa; operatörlü rampa +6 yük/saat |
| Ek rampa | 3×2 | #2 | 6 | 31000 (3100000) | 10 | 20 dk | aynı |
| Ek rampa | 3×2 | #3 | 9 | 46500 (4650000) | 15 | 30 dk | aynı |
| Bekleme alanı | 4×3 | #1 | 1 | 9300 (930000) | 3 | 5 dk | Kuyruk +2 tır; çevrimdışı varış kapasitesi +3 yük/saat |
| Bekleme alanı | 4×3 | #2 | 5 | 18600 (1860000) | 6 | 10 dk | aynı |
| Bekleme alanı | 4×3 | #3 | 8 | 27900 (2790000) | 9 | 15 dk | aynı |
| Depo bölümü | 4×4 | #1 | 4 | 24800 (2480000) | 8 | 30 dk | Depolama +50 birim; yük başına hizmet ücreti +100 LGC |
| Depo bölümü | 4×4 | #2 | 7 | 49600 (4960000) | 16 | 60 dk | aynı |

- Depo bölümü başlangıç arsasında 2 yere sığar; #3 arsa genişlemesiyle gelir. Tek inşaat kuyruğu (aynı anda 1 yapı). Premium ikinci kuyruk DEFERRED.
- İptal iadesi: reklamsız **%50**; doğrulanmış ödüllü reklamla **%100**, şirket başına günde **3** (server UTC günü). Reklam doğrulaması (SSV) Gün 7–8; o zamana kadar reklamlı iptal `AD_VERIFICATION_UNAVAILABLE` ile reddedilir.
- Harcama ledger reason `facility_construction`; iptal iadesi `facility_construction_refund`, reklamlı iade `facility_construction_refund_ad` (bkz. FACILITY_CONTRACT).
- Altın ile hızlandırma ve ödüllü reklam hızlandırması (−30 dk, günde 5) **DEFERRED**.

### 3a. Gün 5 güncellemesi — facility v3 (9 Aralık 2026)

8 Aralık kararıyla **bekleme alanı ve depo bölümü kaldırıldı**; yukarıdaki tablonun o satırları geçmiş kayıttır. Facility v3 ([FACILITY_CONTRACT](../api-contracts/FACILITY_CONTRACT.md) §0) inşa edilebilenleri:

| Yapı | Ordinal | Açılış seviyesi | Maliyet LGC (minor) | ≈ teslimat | Süre | Etki |
|---|---|---|---|---|---|---|
| Ek rampa | #1 | 3 | 15500 (1550000) | 5 | 10 dk | +1 rampa, +1 bekleme yeri; depo bonusu +%2 |
| Ek rampa | #2 | 6 | 31000 (3100000) | 10 | 20 dk | aynı |
| Ek rampa | #3 | 9 | 46500 (4650000) | 15 | 30 dk | aynı (5 rampa) |
| Soğuk oda | #1 | 4 | 24800 (2480000) | 8 | 30 dk | Soğuk yüklü sözleşmede depo bonusu %5 → %15 (**aday**; eski depo bölümü #1 fiyat/süresi) |

Tesis 2 sabit rampayla başlar (2 bekleme yeri). **Depo bonusu** (backend, [SETTLEMENT_CONTRACT](../api-contracts/SETTLEMENT_CONTRACT.md) Gün 5): çıkış şehri tesis şehriyse net kâra +%15, 2'nin üstündeki her rampa +%2 (5 rampa %21); soğuk yükte soğuk oda yoksa %5, varsa %15, rampa payı soğuk yükte de eklenir (9 Aralık kararı). R1 net 3100 → bonus 465 (2 rampa) … 651 (5 rampa).

**Gün 6 güncellemesi (9 Aralık kararları, `lc_dev_facility_v4`):** süreler gerçek zaman, sunucu saatiyle: ek rampa #1 **3 dk**, #2 **15 dk**, #3 **45 dk**; soğuk oda **24.800 LGC, 20 dk** (fiyat artık aday değil, owner kararı). Rampa fiyatları değişmedi. Tesis şehri herkes için **Ankara**.

## 4. Personel — PROPOSED yer tutucular

Saatlik maaş LGC/saat; işe alım ücreti tek seferlik harcamadır (ledger reason `staff_hire`). Gün 4'te yalnız emülatörde uygulandı: [STAFF_CONTRACT](../api-contracts/STAFF_CONTRACT.md) (fixture `lc_dev_staff_v1`). Aşağıdaki tablo seviye 1'dir; seviye 2–3 adayları STAFF_CONTRACT §2'dedir (işçi L2 6000/450/6 yük, L3 10000/600/8 yük; operatör L2 8000/650/8 yük, L3 13000/850/10 yük; açılış 5/8 ve 6/9).

| Rol | Durum | İşe alım | Maaş | Açılış seviyesi | Üst sınır | Çevrimdışı etkisi |
|---|---|---|---|---|---|---|
| Şoför | IMPLEMENTED (hireDriver) | 5000 (ECONOMY-00 adayı) | Saatlik yok; teslimat başına `driverCost` (R1 400) | 1 | Tır sayısı | Yok (teslimat süresi/yakıt etkisi DEFERRED) |
| Depo işçisi | PROPOSED | 3000 | 300/saat | 2 | 2 + 2×depo bölümü | Hazırlık +4 yük/saat |
| Forklift operatörü | PROPOSED | 4000 | 450/saat | 3 | Rampa sayısı (forklift başına 1) | Rampa yükleme +6 yük/saat |
| Depo müdürü | PROPOSED | 15000 | 900/saat | 6 | 1 | Birikme tavanı 4 sa → 8 sa; boşalan rampaya otomatik iş (v2.0'da formül içinde soyutlanır) |

- Maaş **yalnız tesis üretim penceresinde** tahakkuk eder ve aynı pencerenin üretiminden netlenir ([OFFLINE_EARNINGS_CONTRACT](../api-contracts/OFFLINE_EARNINGS_CONTRACT.md)). Ayrı periyodik payroll, cron veya zamanla bakiye eriten günlük kesinti yoktur (ECONOMY-00'ın soft-lock kararı korunur). Pencere net'i negatifse 0'a tabanlanır (açık soru).
- Şoförün maaşı v2.0'da teslimat başına `driverCost` olarak kalır; saatlik maaşa çevirmek çift sayım yaratır (açık soru).

## 5. Çevrimdışı kazanç — PROPOSED

Saatlik tesis verimi (pure fonksiyon, ayrıntı OFFLINE_EARNINGS_CONTRACT):

```text
rampCap    = min(ramps, forkliftOperators) * 6        yük/saat
prepCap    = warehouseWorkers * 4                      yük/saat
arrivalCap = 6 + 3 * waitingAreas                      yük/saat
loadsPerHour = min(rampCap, prepCap, arrivalCap)
feePerLoad   = 500 + 100 * storageSections             LGC
grossPerHour = loadsPerHour * feePerLoad
salaryPerHour = Σ maaş (işçi, operatör, müdür)
netPerHour = max(0, grossPerHour - salaryPerHour)       pencere bazında, BigInt, floor
```

| Kural | Aday |
|---|---|
| Birikme tavanı | 4 saat (14400000 ms) |
| Depo müdürüyle | 8 saat (28800000 ms) |
| Premium +4 saat | DEFERRED |
| En küçük claim penceresi | 60 sn |
| Ödüllü reklam 2× (günde 3) | DEFERRED, sunucu tarafı reklam doğrulaması gerekir |

Örnek: 1 rampa, 1 operatör, 1 işçi, 1 bekleme alanı → `min(6,4,9)=4` yük × 500 = 2000/saat − 750 maaş = **1250 LGC/saat**; 4 saat = 5000 LGC.

## 6. Günlük görev ve giriş ödülü — UYGULANDI (DAILY_QUESTS_CONTRACT v1, 11 Aralık; görev ödülleri CANDIDATE)

| Kalem | Ödül (aday) | XP (aday) |
|---|---|---|
| Kolay görev (örn. 3 sevkiyat) | 500 LGC | 20 |
| Orta görev (örn. 1 inşa bitir) | 1500 LGC | 40 |
| Zor görev (örn. 2 R2 sevkiyat) | 3000 LGC | 80 |
| Günlük 3 görev toplamı | 5000 LGC | 140 |
| Giriş ödülü gün 1–7 (9 Aralık kararı) | 1000 / 1500 / 2000 / 2500 / 3000 / 4000 / 10000 LGC; seri kırılırsa gün 1, 7. günden sonra döngü baştan; ödüllü reklamla 2 kat v2.1'e kaldı (v2.0'da gizli); Altın gelince 7. gün Altın'a geçer ([DAILY_QUESTS_CONTRACT](../api-contracts/DAILY_QUESTS_CONTRACT.md) §3.1) | 0 |
| Haftalık zincir, hızlandırma ve kozmetik ödüller | DEFERRED | — |

Her ödül server-side kaynak ID'siyle (`daily_quest_{dayKey}_{slot}`, `login_reward_{dayKey}`; ledger operationId şirketi içerir) tek seferlik claim + ledger + receipt'tir; reason `daily_quest_reward`, `login_reward`. Gün sınırı server saatiyle UTC+3 00:00'dır (8 Aralık kararı); istemci saat dilimi kabul edilmez. Görev ve giriş ödülleri Şirket Puanı vermez. Dev kataloğu: kolay = 2 veya 3 teslimat, orta = İstanbul'a/İstanbul'dan teslimat, 450 km+ teslimat, işçi al (sv. 2+) veya inşaat bitir (sv. 3+), zor = 5 teslimat, 2 uzun teslimat veya araç/römork/şoför al (sv. 3+).

## 7. XP eşikleri — PROPOSED yer tutucu

ECONOMY_CONTRACT XP eşiklerini UNKNOWN bırakır. 7 günlük tabloyu hesaplamak için aday: L1 0, L2 100, L3 250, L4 500, L5 850, L6 1300, L7 1900, L8 2600, L9 3500, L10 4600. Yapı tamamlama XP adayı 30. Hepsi UNAPPROVED.

## 8. İlk 7 gün ilerleme hedefi — PROPOSED

Varsayım: günde ~40–45 dk aktif oyun (2–3 oturum), gece bir çevrimdışı pencere, 3 günlük görev ve giriş ödülü alınır, ikinci/üçüncü/dördüncü tır+şoför adayları 50000/65000/85000 LGC (tır 45000/60000/80000 + şoför 5000). El hesabıdır; economy-sim yapı/personel/çevrimdışı modellemez.

| Gün | Hedef seviye (gün sonu) | Filo | Tamamlanan yapılar | Personel | Gelir (aktif + görev + giriş + çevrimdışı) | Ana harcama | Gün sonu bakiye ≈ | Gece çevrimdışı (tavan) |
|---|---|---|---|---|---|---|---|---|
| 1 | 3 | 2 tır (gün sonu) | Bekleme #1 | — | 40300 + 5000 + 1000 = 46300 | Bekleme 9300, 2. tır+şoför 50000 | 2000 | 0 (personel yok) |
| 2 | 4 | 2 | + Ek rampa #1 | 1 işçi, 1 operatör | 34100 + 5000 + 1500 = 40600 | Rampa 15500, personel 7000 | 20100 | 1250/sa → 5000 (4 sa) |
| 3 | 5 | 2 | + Depo bölümü #1 | 2 işçi, 2 operatör | 5000 + 35000 + 5000 + 2000 = 47000 | Depo 24800, personel 7000 | 35300 | 3300/sa → 13200 (4 sa) |
| 4 | 6 | 3 | + Bekleme #2 | 3 işçi, 2 operatör | 13200 + 43200 + 5000 + 3000 = 64400 | 3. tır+şoför 65000, bekleme 18600, işçi 3000 | 13300 | 5400/sa → 21600 (4 sa) |
| 5 | 7 | 3 | + Ek rampa #2 | + depo müdürü, 3. operatör | 21600 + 51400 + 5000 + 4000 = 82000 | Müdür 15000, rampa 31000, operatör 4000 | 45300 | 4050/sa → 32400 (8 sa) |
| 6 | 7 | 4 | + Depo bölümü #2 | 4 işçi | 32400 + 61500 + 5000 + 5000 = 103900 | Depo 49600, 4. tır+şoför 85000, işçi 3000 | 11600 | 4950/sa → 39600 (8 sa) |
| 7 | 8 | 4 | + Bekleme #3 | aynı | 39600 + 86000 + 5000 + 20 Altın = 130600 LGC | Bekleme 27900 | 114300 | 7050/sa → 56400 (8 sa) |

Hedef ilkeleri:

- Gün 1: ilk oyun rehberi (ilk sözleşme, yükleme, sevkiyat, inşa) ilk 5 dakikada biter; gün sonunda ikinci tır alınabilir (ECONOMY-00 "10–15 starter delivery" yönüyle uyumlu, rezerv ≥ 5000). **8 Aralık fiyatlarıyla Gün 1 rezervi ≈ 2000 LGC'ye düşer (bekleme alanı 9300); hedefin altında.** Öneri (Gün 4, PROPOSED): yapı fiyatlarına dokunmadan **başlangıç bakiyesi adayını 15000 → 18000 LGC'ye** (`startingBalance` 1500000 → 1800000 minor) çıkarmak: Gün 1 rezervi tam 5000 olur, ilk oyun rehberindeki "ilk inşa" Gün 1'de kalır, yeni ödül kaynağı veya kod gerekmez (tek config değeri). Bekleme #1'i Gün 2'ye kaydırmak rehberin ilk inşa adımıyla çelişir; 2. tırı ertelemek Gün 1 filo hedefini bozar. Alternatif: başlangıç bakiyesi sabit kalacaksa rehber "ilk inşa" adımına tek seferlik 3000 LGC ödül (Gün 5 görev/ödül işinde server kaynağı `onboarding_first_build`). Gelir sütunları değişmedi; bakiyeler yalnız yeni yapı fiyatlarıyla yeniden hesaplandı.
- Gün 2–3: personel ve çevrimdışı kazanç tanıtılır; "Yokken X LGC kazandın" ilk kez anlamlı tutara (5000–13000) ulaşır.
- Gün 5: depo müdürü 8 saatlik tavanı açar; gece kazancı plandaki "Yokken 45.000 LGC" örneğine Gün 6–7'de yaklaşır.
- Aktif oyun çevrimdışından her gün daha kârlıdır (çevrimdışı/aktif oranı Gün 2'de ~%15, Gün 7'de ~%65); oran %100'ü geçerse aktif oynamanın anlamı azalır.
- Hiçbir gün zorunlu bekleme veya enerji yoktur; inşa süreleri Gün 1–3'te ≤ 2 dk.

### 8a. Gün 1 kasası — Gün 5 yeniden hesap (9 Aralık 2026)

Varsayımlar §8 ile aynı (Gün 1: ~13 R1 teslimat = 40300 net aktif gelir, 3 görev 5000, giriş 1000; gün sonu seviye 3; 2. tır+şoför 50000). Değişenler: başlangıç bakiyesi **15000 LGC kalır** (owner kararı; §8'deki 18000 önerisi düştü), bekleme alanı yok, Gün 1'in ilk inşası **ek rampa #1** (seviye 3, 15500) ve R1 teslimatlarına depo bonusu.

| Kalem | Bonussuz (eski varsayım) | R1'lerin hepsi tesis şehrinden | Yarısı tesis şehrinden |
|---|---|---|---|
| Başlangıç | 15000 | 15000 | 15000 |
| Aktif teslimat neti | 40300 | 40300 | 40300 |
| Depo bonusu (13 × 465 / 6 × 465) | 0 | 6045 | 2790 |
| Görevler + giriş | 6000 | 6000 | 6000 |
| Ek rampa #1 | −15500 | −15500 | −15500 |
| 2. tır + şoför | −50000 | −50000 | −50000 |
| **Gün sonu kasa** | **−4200** | **1845** | **−1410** |

Sonuç: depo bonusuyla da Gün 1 kasası **5000 LGC'nin altında** kalır. 8 Aralık'ta önerilen ilk inşa görev ödülü (3000 LGC) **9 Aralık owner kararıyla kaldırıldı**; 4845 LGC'lik "kabul edilen" kasa bu ödülle hesaplanmıştı (1845 + 3000). Ödülsüz güncel hesap aşağıdaki "Gün 1 varsayımları" bölümündedir.

### Gün 1 varsayımları (10 Aralık 2026, ilk inşa ödülü yok)

Ortak: başlangıç 15000; yalnız R1 (gross 4500 − yakıt 700 − şoför 400 − bakım 200 − otoyol 100 = **net 3100**); Ankara çıkışlı R1'de depo bonusu %15 = **465** (rampa #1 gün sonunda biter, +%2 hesaba katılmadı); giriş ödülü gün 1 = 1000; görev ödülleri kolay/orta/zor 500/1500/3000; ödüllü reklam yok (doğrulama kapalı); çevrimdışı kazanç yok (personel yok).

| | Hafif | **Ortalama** | Yoğun |
|---|---|---|---|
| Oturum | 1 (~15 dk) | 2 (~20 dk) | 3 (~25 dk) |
| R1 teslimat | 6 | 13 | 20 |
| Ankara çıkışlı (bonus payı) | 4 (%67) | 10 (%77) | 20 (%100) |
| Teslimat neti | 18600 | 40300 | 62000 |
| Depo bonusu | 1860 | 4650 | 9300 |
| Görevler + giriş | 500 + 1000 | 5000 + 1000 | 5000 + 1000 |
| Gün sonu seviye (XP) | 2 (140) | 3 (430) | 4 (570) |
| Alımlar | yok (rampa L3 kilitli; 2. tır yetmez) | ek rampa #1 15500, 2. tır + şoför 50000 | ek rampa #1 15500, 2. tır + şoför 50000, depo işçisi 3000 |
| **Gün sonu kasa** | **36960** | **450** | **23800** |

- Referans (§8a en iyi durum: 13 R1'in hepsi Ankara'dan, aynı alımlar): **1845 LGC**. Kaldırılan 3000'lik ödülle 4845 olurdu.
- Ortalama oyuncu 2. tırı Gün 1 sonunda ancak alır, kasada ~450 kalır; 5000 rezerv hedefi tutmaz. Hafif oyuncu 2. tırı alamaz (Gün 2'ye kalır). Yoğun oyuncu soğuk odaya (seviye 4, 24800) Gün 2 sabahı yaklaşır.

## 9. economy-sim ile sağlama — RUN

Bağımlılıksız Node 22 ile kurulum yapmadan çalıştırıldı (node v22.23.4, worktree kökünden):

```text
node backend/tools/economy-sim/run.mjs
node backend/tools/economy-sim/run.mjs --input <scratch>/v2-input.json
```

- Varsayılan rapor checked-in [ECONOMY-00_SIMULATION_REPORT.md](../backend/ECONOMY-00_SIMULATION_REPORT.md) ile birebir aynı çıktı verdi (exit 0): base net 3100 ile ikinci tır+şoför 13. teslimatta, satın alma sonrası nakit 5300; low 16, high 11.
- Özel girdi (`candidate({costTiming:'net_completion'})`, IMPLEMENTED net-at-claim politikasına uygun): 13. teslimatta satın alma, nakit 5300; 30. işte nakit 58000. Kurucu ödülü adayıyla (`startingCash` 30000, 2×): 9. teslimatta satın alma, nakit 7900.
- Sağlanan şey yalnız R1 teslimat ekonomisi ve ikinci tır eşiğidir. Yapılar, personel, maaş, çevrimdışı kazanç, görevler ve XP simülatörde **modellenmez**; §8 tablosu el hesabıdır. Simülatöre bu kalemleri eklemek ayrı bir iş olarak PROPOSED.

## 9a. Şirket Puanı ölçeği (Gün 6, CANDIDATE)

Formül [COMPANY_SCORE_CONTRACT](../api-contracts/COMPANY_SCORE_CONTRACT.md) §1'dedir. Ekonomiyle bağlantılı ölçek:

| Olay | Puan |
| --- | --- |
| R1 teslimat Ankara–Bursa 385 km (genel) | 196 |
| R2 teslimat Ankara–İstanbul 453 km | 212 |
| Soğuk teslimat Ankara–Antalya 542 km | 302 |
| Seviye 2 / 3 / 5 / 10 (toplam ilerleme) | 500 / 882 / 1600 / 3300 |
| 1. ek rampa (15 500 LGC) | 995 |
| + soğuk oda (toplam tesis 40 300 LGC) | 1605 (varlık toplamı) |
| Net değer 15 000 → 18 565 LGC (ilk teslimat sonrası) | 96 |

Yaklaşık oran: bir ek rampa ≈ 5 R1 teslimatı, bir seviye ≈ 2–3 teslimat. Tavanlar: teslimat 60 000, ilerleme 20 000, varlık 24 000, finans 8 000.

## 10. Açık sorular (kullanıcı kararı)

1. Rota süreleri (R1 2 dk) ve epoch kotası (20 dk'da 5 iş) — ilk günün hızı bu ikisine bağlı.
2. Negatif çevrimdışı pencere: 0'a tabanlama mı, yoksa bakiyeden maaş düşme mi? (Öneri: tabanlama; soft-lock yok.)
3. Şoför saatlik maaşa geçsin mi, yoksa teslimat başına `driverCost` mı kalsın? (Öneri: kalsın.)
4. ~~Yapı iptalinde iade oranı~~ — karar: %50, reklamla %100 (günde 3).
5. ~~Günlük görev/giriş gün sınırı~~ — karar (8 Aralık): UTC+3.
6. Kurucu ödülü 2× başlangıç (30000 LGC) — sim'e göre ikinci tır 13 yerine 9. teslimata iner; kabul edilebilir mi?
7. ~~Gün 7 Altın ödülü~~ — karar: Altın gelene kadar büyük LGC ödülü (DAILY_QUESTS_CONTRACT §11).
8. ~~Gün 1 rezervi~~ — karar: başlangıç 15000 kalır; ilk inşa görev ödülü yok (9 Aralık). 1. gün sonu kasası 4845 LGC kabul edildi, ama bu sayı kaldırılan 3000'lik ödülü içeriyordu; ödülsüz hesap "Gün 1 varsayımları"nda (owner'a soru).
9. Personel seviye 2–3 fiyat/maaş/verim adayları ve işten çıkarmada iade/tazminat olmaması (STAFF_CONTRACT §2/§7).

**Production/deploy BLOCK devam eder.** Bu tablo onaylanmadan hiçbir sayı `v2WorldConfig`, katalog veya istemciye konmaz.
