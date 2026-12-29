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
- İptal iadesi: reklamsız **%50**; doğrulanmış ödüllü reklamla **%100**, şirket başına günde **3** (server UTC günü). Reklam doğrulaması (SSV) Gün 7–8; o zamana kadar reklamlı iptal `AD_VERIFICATION_UNAVAILABLE` ile reddedilir (29 Aralık: gizli kalır, reklam planında elendi).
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
| Ödüllü reklam | 29 Aralık: alınan tutar bir kez daha, Türkiye gününde **1**, en çok **10.000 LGC** ([AD_REWARD_CONTRACT](../api-contracts/AD_REWARD_CONTRACT.md) §1) |

Örnek: 1 rampa, 1 operatör, 1 işçi, 1 bekleme alanı → `min(6,4,9)=4` yük × 500 = 2000/saat − 750 maaş = **1250 LGC/saat**; 4 saat = 5000 LGC.

## 6. Günlük görev ve giriş ödülü — UYGULANDI (DAILY_QUESTS_CONTRACT v1, 11 Aralık; görev ödülleri CANDIDATE)

| Kalem | Ödül (aday) | XP (aday) |
|---|---|---|
| Kolay görev (örn. 3 sevkiyat) | 500 LGC | 20 |
| Orta görev (örn. 1 inşa bitir) | 1500 LGC | 40 |
| Zor görev (örn. 2 R2 sevkiyat) | 3000 LGC | 80 |
| Günlük 3 görev toplamı | 5000 LGC | 140 |
| Giriş ödülü gün 1–7 (9 Aralık kararı) | 1000 / 1500 / 2000 / 2500 / 3000 / 4000 / 10000 LGC; seri kırılırsa gün 1, 7. günden sonra döngü baştan; 29 Aralık: LGC'si ödüllü reklamla günde bir kez daha alınır ([AD_REWARD_CONTRACT](../api-contracts/AD_REWARD_CONTRACT.md)); 25 Aralık: 7. günde 10.000 LGC'nin yanında 5 Altın ([DAILY_QUESTS_CONTRACT](../api-contracts/DAILY_QUESTS_CONTRACT.md) §3.3) | 0 |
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

## İ6 — 81 il ağına göre ekonomi ayarı (12 Aralık 2026)

**CANDIDATE.** Bütün sayılar yalnız emülatör dev dünyasındadır (`synthetic_emulator_only`); production/deploy BLOCK sürer. Sözleşmeler: [ROUTE_CHOICE_CONTRACT](../api-contracts/ROUTE_CHOICE_CONTRACT.md) "İ6 eki", [OPERATING_COST_CONTRACT](../api-contracts/OPERATING_COST_CONTRACT.md) "İ6 eki". Yeni belgeler (eskiler değişmez, onlardan çıkmış sözleşme ve teslimatlar çalışmaya devam eder):

| Belge | Ne değişti |
| --- | --- |
| `v2OperatingCostCatalog/lc_dev_operating_cost_v3` | Yakıt, bakım, otoyol ücreti, sürücü oranları |
| `v2ContractCatalog/lc_dev_contract_v4` | Slotlar, kazanç, XP, 20 dk havuz, 800 ms/sürüş dk, `route_choice_v2`, `road_events_v2` |
| `v2DeliveryRules/lc_dev_contract_v4` | v3 ile aynı biçim |
| Kod politikası `route_choice_v2` | Hız primi, %150 sapma sınırı, slot başına `minRouteOptions` |
| Kod politikası `road_events_v2` | Daha hafif kış (kar, geçit kapanması), daha az yol çalışması |

Değişmeyenler: depo bonusu (`warehouse_bonus_v1`: +%15, 2'nin üstündeki her rampa +%2, en çok %21; soğuk yükte soğuk oda yoksa %5, varsa %15), Şirket Puanı v2 (işin mesafesinden; rota seçimi ve hız primi puana girmez), yapı/personel fiyatları, XP eşikleri, giriş ödülleri ve görevler, başlangıç bakiyesi 15000 LGC, 3100 LGC fiyat birimi.

### İ6.1 Hedefler ve sonuç

| Hedef | Nasıl | Sonuç (simülasyon, §İ6.9) |
| --- | --- | --- |
| Yeni Ankara oyuncusunun ilk işleri açıkça kârlı ve kısa | Slot 0 "Ankara yakın iş" 80–300 km; 800 ms/sürüş dk | İlk teslimat ilk oturumun 3.–6. dakikası; yakın iş ortalama 2,5 dk, ≈ 2.780 LGC (bonus dahil) |
| Uzun yol iş başına çok, saat başına ölçülü fazla kazandırır | Bölgesel 1,45, uzun 1,60 LGC/km (kg birimi başına milli 1450/1600); gider km ve saatle doğrusal | Uzun iş ≈ 3,5 kat net/iş, ≈ 1,13–1,3 kat net/dk |
| "En hızlı" rotanın gerçek bir nedeni | Hız primi: standart süreden kazanılan payın 3 katı, en çok brütün %15'i | En hızlı rota tekliflerin %67–100'ünde dakika başına, %60–86'sında toplamda da daha çok kazandırır |
| "Otoyolsuz" rota gerçek bir takas | Otoyol ücreti 0,60 → 1,80 LGC/km; %150'den uzun sapmalar sunulmaz | Otoyolsuz rota ücret ödemez; kısa sapmalarda daha çok para, ama daha uzun sürer (ve biraz daha XP) |
| Depo bonusu ve Şirket Puanı v2 aynı | Dokunulmadı | — |
| 450 LGC (1. gün kasası) ve seviye hızı korunur | 20 dk havuz + 800 ms/dk: bir tır bir havuzu ≈ 26 dk'da bitirir | §İ6.9 tablosu |
| Teklif çeşitliliği (Ankara bölgesel 25 ilin 10'u) | Slot 0 tek rotalı teklife izin verir (owner kararı); soğuk slot 100–480 km | Slot 0: 13 ilin hepsi |

### İ6.2 Kazanç ve XP (şablonlar)

`reward = 1000 × floor(milli × enKısaKm / 1000)` minor (yani `milli/1000` LGC/km). Kazanç işe bağlıdır, rotaya değil (İ3 kuralı). XP = taban + floor(rotaKm × /100 km / 100).

| Slot | Şablon | Çıkış | km | Soğuk | Rota | LGC/km | XP taban + /100 km |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | `lc_tr_job_near_ankara_v4` | Ankara | 80–300 | — | 1–3 | 1,45 | 12 + 3 |
| 1 | `lc_tr_job_regional_ankara_cold_v4` | Ankara | 100–480 | evet | 2–3 | 1,45 | 12 + 3 |
| 2 | `lc_tr_job_long_ankara_v4` | Ankara | 400–1300 | — | 2–3 | 1,60 | 15 + 4 |
| 3 | `lc_tr_job_regional_any_v4` | herhangi | 100–400 | — | 2–3 | 1,45 | 12 + 3 |
| 4 | `lc_tr_job_long_any_cold_v4` | herhangi | 400–1300 | evet | 2–3 | 1,60 | 15 + 4 |

Gerekçe: v3'te bölgesel 1,50, uzun 2,00 LGC/km idi; uzun iş dakika başına ≈ 1,5 kat kazandırıyordu ve saatlik havuzda (5 iş/saat) iş başına kazanç belirleyici olduğu için uzun slot ilk günü domine ediyordu. 1,60/1,45 ile uzun iş dakika başına ≈ %10–15 fazla (yolda geçen zamanın ve tek işe bağlanmanın karşılığı), iş başına ≈ 3,5 kat. Bölgesel ortalama net (bonussuz) ≈ 3.100–3.250 LGC: 3100 LGC fiyat birimi ve yapı fiyatları geçerli kalır. XP tabanı 10 → 12: bölgesel iş ≈ 19–22 XP, eski R1'in 20 XP'siyle aynı; 1. gün seviye 3 hedefi korunur.

### İ6.3 Giderler (`lc_dev_operating_cost_v3`)

| Oran | v2 (İ2/İ3) | v3 (İ6) | Neden |
| --- | --- | --- | --- |
| Yakıt | 2,30 LGC/km | 1,70 LGC/km | Kazanç düşürüldüğü için marjı koru (net/brüt ≈ %70–76) |
| Bakım | 0,65 LGC/km | 0,50 LGC/km | aynı |
| Otoyol ücreti | 0,60 LGC/otoyol km | 1,80 LGC/otoyol km | Otoyolsuz rotaya gerçek bir para avantajı ver; otoyolun bedeli zamanla (hız primi) ödensin |
| Sürücü | 100 LGC/sürüş saati | 90 LGC/sürüş saati | Küçük düzeltme; zamanın değeri asıl hız priminde |

Kural aynı: bir rota seçeneği ancak brüt > gider ise sunulur (simülasyonda bütün slotlarda kârlı teklif payı %100).

### İ6.4 Süreler

| Ayar | v3 | v4 | Neden |
| --- | --- | --- | --- |
| `msPerDriveMinute` | 600 (1 sürüş saati = 36 sn) | 800 (48 sn) | 20 dk havuzla bir tırın bir oturumda kazandığı, 1. gün tablosundaki (≈ 13 R1 ≈ 45.000 LGC / 40 dk) düzeyde kalsın |
| `minDurationMs` / `maxDurationMs` | 30 sn / 30 dk | aynı | Pencere dışındaki rota seçenek olmaz (kırpma yok); 1300 km ≈ 15 dk |
| Havuz | 60 dk, 5 teklif, 5 kabul | **20 dk**, 5 teklif, 5 kabul | Saatlik havuzda tır 15 dk çalışıp 45 dk bekliyordu ve zamanın değeri yoktu (en hızlı rotanın anlamı kalmıyordu). 20 dk'da bir oturum (15–25 dk) en az bir taze havuz görür, tek tır dolu çalışır |
| Yolda rota değiştirme | 2 | 2 | Yeterli; değişiklik gerekmedi |

Örnek süreler (800 ms): Ankara–Kırıkkale/Çankırı ≈ 1,5 dk, Ankara–Eskişehir 2 dk 46 sn, Ankara–Nevşehir 3 dk 10 sn, Ankara–Gaziantep 8 dk 9 sn, Ankara–Van ≈ 14 dk.

### İ6.5 Rota seçimi teşvikleri (`route_choice_v2`)

**Hız primi.** İşin standart süresi en kısa rotanın sürüş dakikasıdır. Daha kısa sürede teslim eden rota için müşteri `min(%15, 3 × kazanılan süre payı)` × brüt öder (BigInt, aşağı yuvarlama). Yalnız planlanan sürüş dakikası sayılır: yol olayı gecikmesi primi düşürmez, böylece prim kartta seçim anında kesin gösterilir. Yolda rota değiştirmede birleşik rotanın dakikası kullanılır. Prim depo bonusuna girmez; ödenen nete eklenir (tek ledger satırı).

Neden prim, neden 3 kat: v3'te en hızlı rota otoyol ücreti öderken kazandırdığı süre (ör. Nevşehir'de 10 sürüş dk = 6 sn) hiçbir şey kazandırmıyordu; 15 Ankara teklifinin hiçbirinde dakika başına daha iyi değildi. Prim katsayısı 1 ve 2 denendi: 1'de en hızlı rota bölgesel işlerde hâlâ kaybettiriyordu, 2'de yarısında. 3 ile en hızlı rota tekliflerin çoğunda dakika başına, yarıdan fazlasında toplamda da daha çok kazandırır; %15 tavanı çok farklı yollarda primin kazancı ikiye katlamasını önler. Gerçekçi karşılığı: müşteri hızlı teslimata ekspres ücreti öder.

**Sapma sınırı.** En kısa rotanın %150'sinden uzun seçenek sunulmaz (ör. Ankara–Düzce otoyolsuz 618 km'ye karşı 235 km; Ankara–Karabük otoyolsuz 350'ye karşı 220). Bunlar hem daha yavaş hem daha az kazandıran, gerçek bir seçim olmayan rotalardı.

Örnekler (bonussuz, `lc_dev_operating_cost_v3`, 800 ms):

| İş | Rota | km | Otoyol km | Sürüş dk | Oyun süresi | Brüt | Yakıt + bakım | Otoyol | Sürücü | Hız primi | **Ödenen net** | LGC/dk | XP |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Ankara–eskisehir | shortest | 241 | 0 | 207 | 2 dk 46 sn | 3.490,00 | 530,20 | 0,00 | 310,50 | 0,00 (0 bps) | **2.649,30** | 959,89 | 19 |
| Ankara–nevsehir | shortest | 275 | 0 | 237 | 3 dk 10 sn | 3.980,00 | 605,00 | 0,00 | 355,50 | 0,00 (0 bps) | **3.019,50** | 955,54 | 20 |
| Ankara–nevsehir | fastest | 304 | 229 | 227 | 3 dk 2 sn | 3.980,00 | 668,80 | 412,20 | 340,50 | 502,67 (1263 bps) | **3.061,17** | 1.011,40 | 21 |
| Ankara–nigde | shortest | 340 | 229 | 258 | 3 dk 26 sn | 4.930,00 | 748,00 | 412,20 | 387,00 | 0,00 (0 bps) | **3.382,80** | 983,37 | 22 |
| Ankara–nigde | nomotorway | 355 | 0 | 306 | 4 dk 5 sn | 4.930,00 | 781,00 | 0,00 | 459,00 | 0,00 (0 bps) | **3.690,00** | 904,41 | 22 |
| Ankara–karabuk | shortest | 220 | 139 | 169 | 2 dk 15 sn | 3.190,00 | 484,00 | 250,20 | 253,50 | 0,00 (0 bps) | **2.202,30** | 977,35 | 18 |
| Ankara–karabuk | nomotorway (sunulmaz: sapma) | 350 | 0 | 326 | 4 dk 21 sn | 3.190,00 | 770,00 | 0,00 | 489,00 | 0,00 (0 bps) | **1.931,00** | 444,25 | 22 |
| Ankara–kocaeli | shortest | 365 | 365 | 276 | 3 dk 41 sn | 5.290,00 | 803,00 | 657,00 | 414,00 | 0,00 (0 bps) | **3.416,00** | 928,26 | 22 |
| Ankara–kocaeli | nomotorway | 521 | 0 | 449 | 5 dk 59 sn | 5.290,00 | 1.146,20 | 0,00 | 673,50 | 0,00 (0 bps) | **3.470,30** | 579,67 | 27 |
| Ankara–yalova | shortest | 433 | 365 | 335 | 4 dk 28 sn | 6.270,00 | 952,60 | 657,00 | 502,50 | 0,00 (0 bps) | **4.157,90** | 930,87 | 24 |
| Ankara–yalova | fastest | 444 | 444 | 333 | 4 dk 26 sn | 6.270,00 | 976,80 | 799,20 | 499,50 | 110,97 (177 bps) | **4.105,47** | 924,66 | 25 |
| Ankara–yalova | nomotorway | 453 | 0 | 390 | 5 dk 12 sn | 6.270,00 | 996,60 | 0,00 | 585,00 | 0,00 (0 bps) | **4.688,40** | 901,62 | 25 |
| Ankara–gaziantep | shortest | 709 | 0 | 611 | 8 dk 9 sn | 11.340,00 | 1.559,80 | 0,00 | 916,50 | 0,00 (0 bps) | **8.863,70** | 1.088,02 | 43 |
| Ankara–gaziantep | fastest | 718 | 718 | 547 | 7 dk 18 sn | 11.340,00 | 1.579,60 | 1.292,40 | 820,50 | 1.701,00 (1500 bps) | **9.348,50** | 1.281,79 | 43 |
| Ankara–hatay | shortest | 714 | 593 | 562 | 7 dk 30 sn | 11.420,00 | 1.570,80 | 1.067,40 | 843,00 | 0,00 (0 bps) | **7.938,80** | 1.059,45 | 43 |
| Ankara–hatay | nomotorway | 861 | 0 | 741 | 9 dk 53 sn | 11.420,00 | 1.894,20 | 0,00 | 1.111,50 | 0,00 (0 bps) | **8.414,30** | 851,65 | 49 |
| Ankara–sanliurfa | shortest | 841 | 0 | 725 | 9 dk 40 sn | 13.450,00 | 1.850,20 | 0,00 | 1.087,50 | 0,00 (0 bps) | **10.512,30** | 1.087,48 | 48 |
| Ankara–sanliurfa | fastest | 865 | 865 | 651 | 8 dk 41 sn | 13.450,00 | 1.903,00 | 1.557,00 | 976,50 | 2.017,50 (1500 bps) | **11.031,00** | 1.270,85 | 49 |

Okuma: Nevşehir ve Şanlıurfa/Gaziantep'te en hızlı rota hem daha çabuk hem daha kârlı (otoyol ücretini prim öder); Yalova'da en hızlı rota yalnız 2 dk kazandırdığı için prim küçük, en kısa rota biraz daha iyi. Niğde, Kocaeli, Yalova ve Hatay'da otoyolsuz rota daha çok para bırakır ama dakikası daha az kazandırır: zamanı olan (tır boşta bekleyecek, oyundan çıkacak) oyuncunun seçimi. Karabük'ün otoyolsuz rotası sapma sınırına takılır.

### İ6.6 Yol olayları (`road_events_v2`)

| Tür | v1 olasılık (bps/saat) / ek sürüş dk | v2 |
| --- | --- | --- |
| Geçit kapanması (yalnız kış, geçit) | 300 / 180–240 | 200 / 120–180 |
| Kar (yalnız kış, geçit) | 1200 / 60–120 | 800 / 45–90 |
| Kaza | 40 / 20–45 | aynı |
| Yol çalışması | 150 / 30–60 | 120 / 30–60 |

Neden: v2.0 kışın (22 Aralık) çıkıyor; v1 ile 12 geçit kenarının yaklaşık üçte birinde sürekli kar vardı ve bir geçit kapanması kısa bir işi iki katına çıkarıyordu. v2 ile olay yine sık görülür (haritada canlılık, rota değiştirme anlamlı) ama kısa işleri cezalandırmaz. Ek dakikalar 800 ms ile oyun süresine çevrilir (kar 45–90 dk = 36–72 sn).

### İ6.7 Teklif çeşitliliği: Ankara'dan 25 bölgesel ilin 10'u — **owner kararı**

Sorun: `lc_tr_roads_v1` seyrek bir ağ; "her işte 2–3 rota" kuralıyla Ankara'dan 100–400 km'deki 25 ilin yalnız 10'u teklif edilebiliyordu (sapma sınırıyla daha da azalır). Yeni oyuncu hep aynı birkaç şehri görüyordu.

Seçilen çözüm (uygulandı, geri alınabilir): **slot 0 "Ankara yakın iş" (80–300 km) haritada alternatifi olmayan ile tek rotayla da iş verir** (`minRouteOptions: 1`); alternatifi varsa yine 2–3 rota gösterilir. Diğer dört slot kurala uyar (`minRouteOptions: 2`). Sonuç: slot 0'da 13 ilin hepsi (Kırıkkale, Çankırı, Kırşehir, Bolu, Yozgat, Karabük, Aksaray, Kastamonu, Çorum, Eskişehir, Düzce, Konya, Afyonkarahisar, Nevşehir…); soğuk slot 100–480 km'de 8 il; uzun ve "herhangi il" slotları zaten çeşitli.

Neden: (1) yeni oyuncunun ilk işleri bu slottan gelir; kısa, anlaşılır, kârlı ve hep farklı şehirler olmalı; (2) rota seçimini öğretmek için kısa işte iki rota şart değil, diğer slotlarda her zaman var; (3) tek rotalı işte de yol olayları ve yoldan rota değiştirme çalışır (kavşaktan başka yol varsa). Bu, sahibin "her işe 2–3 rota" kuralına bilinçli bir istisnadır: **karar gerekiyor.** Reddedilirse: yeni katalogda slot 0 `minRouteOptions: 2` (kod değişmez; slot 0 Nevşehir dışında teklif veremez, 100–480 km'ye genişletilmesi gerekir). Uzun vadeli çözüm: ağa yeni devlet yolu koridorları (İ2 devamı) ya da k-en-kısa "alternatif" rota türü (v2.1; sözleşme ve istemci değişikliği ister).

### İ6.8 Seviye ve 1. gün

XP eşikleri, giriş ödülleri, görevler, yapı ve personel fiyatları değişmedi. Simülasyonda ortalama oyuncu (2 × 20 dk) 1. gün sonunda seviye 3'e ulaşır ve ilk ek rampayı kurar; 2. tır 2. gün sabah gelir (§İ6.9). 10 Aralık'ta kabul edilen 450 LGC kasası 13 R1'e göre hesaplanmıştı; v4'te iş sayısı daha az ama iş başına kazanç benzer (uzun iş ve hız primi dahil).

### İ6.9 Simülasyon

Araç: `backend/tools/i6-sim/run.mjs` (Node 22, bağımlılıksız; derlenmiş backend kodunu kullanır: seed belgeleri, `makeTerms`, `road_events_v2` programı, çevrimdışı kazanç). Çalıştırma: `backend/` içinde `npm run build`, sonra `node tools/i6-sim/run.mjs --days 7`. Varsayımlar: oturum saatleri (hafif 1 × 15 dk, ortalama 2 × 20 dk, yoğun 3 × 25 dk), oyuncu her boş tıra havuzdaki en yüksek LGC/dk teklifini ve rotasını verir, oturum sonunda yoldaki işler sonraki oturumda alınır, görevler (hafif yalnız kolay) ve giriş ödülü alınır, satın alma sırası: ek rampa → işçi/operatör → 2./3./4. tır (50000/65000/85000 LGC, sv. 3, ekonomi tablosu §8 adayı; dev ticaret kataloğu yok) → soğuk oda → ek rampalar → müdür. Başlangıç 22 Aralık 2026 (kış).

`node tools/i6-sim/run.mjs --days 7` çıktısı (değişmeden):

İ6 ekonomi simülasyonu — 7 gün, başlangıç 2026-12-22 (kış, road_events_v2), katalog lc_dev_contract_v4, gider lc_dev_operating_cost_v3, 800 ms/sürüş dk, havuz 20 dk × 5.

#### Oyuncu: light (20:00 15 dk)

| Gün | Teslimat | Net (gider sonrası) | Depo bonusu | Hız primi | Görev + giriş | Çevrimdışı | Harcama | Aktif LGC/saat | Gün sonu kasa | Seviye (XP) | Tır | Rampa | Soğuk oda | İşçi/Op./Müdür |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 2 | 8.728 | 1.309 | 246 | 1.500 | 0 | 0 | 41.135 | 26.784 | 1 (76) | 1 | 2 | — | 0/0 |
| 2 | 2 | 21.297 | 0 | 2.829 | 2.000 | 0 | 6.000 | 96.504 | 46.910 | 2 (201) | 1 | 2 | — | 2/0 |
| 3 | 5 | 18.763 | 2.476 | 0 | 2.500 | 0 | 30.500 | 84.955 | 40.149 | 3 (377) | 1 | 3 | — | 3/3 |
| 4 | 5 | 40.547 | 2.884 | 4.436 | 3.000 | 8.806 | 74.800 | 191.469 | 25.022 | 4 (630) | 2 | 3 | var | 3/3 |
| 5 | 6 | 24.573 | 2.328 | 246 | 3.500 | 9.000 | 0 | 108.589 | 64.669 | 4 (804) | 2 | 3 | var | 3/3 |
| 6 | 5 | 24.295 | 1.910 | 599 | 4.500 | 9.000 | 65.000 | 107.218 | 39.974 | 5 (970) | 3 | 3 | var | 3/3 |
| 7 | 5 | 20.900 | 2.041 | 205 | 10.500 | 9.000 | 0 | 92.584 | 82.620 | 5 (1123) | 3 | 3 | var | 3/3 |

| Kilometre taşı | Ne zaman |
| --- | --- |
| ilk teslimat | gün 1 20:06 |
| işçi 1 | gün 2 20:00 |
| işçi 2 | gün 2 20:00 |
| operatör 1 | gün 3 20:04 |
| operatör 2 | gün 3 20:04 |
| rampa 3 | gün 3 20:07 |
| işçi 3 | gün 3 20:08 |
| operatör 3 | gün 3 20:08 |
| 2. tır | gün 4 20:00 |
| soğuk oda | gün 4 20:33 |
| 3. tır | gün 6 20:00 |

#### Oyuncu: average (09:00 20 dk, 20:00 20 dk)

| Gün | Teslimat | Net (gider sonrası) | Depo bonusu | Hız primi | Görev + giriş | Çevrimdışı | Harcama | Aktif LGC/saat | Gün sonu kasa | Seviye (XP) | Tır | Rampa | Soğuk oda | İşçi/Op./Müdür |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 7 | 36.079 | 3.680 | 2.113 | 6.000 | 0 | 29.500 | 62.808 | 33.372 | 3 (383) | 1 | 3 | — | 2/2 |
| 2 | 11 | 63.292 | 4.121 | 1.221 | 6.500 | 18.617 | 81.800 | 102.951 | 45.323 | 5 (903) | 2 | 3 | var | 3/3 |
| 3 | 10 | 56.520 | 5.052 | 1.436 | 7.000 | 18.000 | 96.000 | 94.511 | 37.330 | 6 (1389) | 3 | 4 | var | 3/3 |
| 4 | 10 | 47.374 | 5.443 | 0 | 7.500 | 30.925 | 107.000 | 79.224 | 21.571 | 6 (1809) | 4 | 4 | var | 4/4/M |
| 5 | 10 | 46.031 | 5.427 | 503 | 8.000 | 33.600 | 0 | 77.942 | 115.132 | 7 (2227) | 4 | 4 | var | 4/4/M |
| 6 | 10 | 52.143 | 4.798 | 2.495 | 9.000 | 33.600 | 0 | 89.153 | 217.168 | 8 (2673) | 4 | 4 | var | 4/4/M |
| 7 | 10 | 57.839 | 5.095 | 5.682 | 15.000 | 33.600 | 0 | 102.923 | 334.383 | 8 (3135) | 4 | 4 | var | 4/4/M |

| Kilometre taşı | Ne zaman |
| --- | --- |
| ilk teslimat | gün 1 09:04 |
| işçi 1 | gün 1 20:00 |
| işçi 2 | gün 1 20:00 |
| operatör 1 | gün 1 20:20 |
| operatör 2 | gün 1 20:20 |
| rampa 3 | gün 1 20:23 |
| işçi 3 | gün 2 09:00 |
| operatör 3 | gün 2 09:00 |
| 2. tır | gün 2 09:07 |
| soğuk oda | gün 2 09:38 |
| 3. tır | gün 3 09:08 |
| rampa 4 | gün 3 20:35 |
| işçi 4 | gün 4 09:00 |
| operatör 4 | gün 4 09:00 |
| depo müdürü | gün 4 09:00 |
| 4. tır | gün 4 20:04 |

#### Oyuncu: heavy (08:00 25 dk, 13:00 25 dk, 21:00 25 dk)

| Gün | Teslimat | Net (gider sonrası) | Depo bonusu | Hız primi | Görev + giriş | Çevrimdışı | Harcama | Aktif LGC/saat | Gün sonu kasa | Seviye (XP) | Tır | Rampa | Soğuk oda | İşçi/Op./Müdür |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 16 | 101.973 | 8.304 | 6.279 | 6.000 | 8.465 | 111.300 | 93.245 | 34.721 | 4 (748) | 2 | 3 | var | 3/3 |
| 2 | 29 | 156.905 | 16.084 | 7.133 | 6.500 | 32.044 | 203.000 | 144.098 | 50.387 | 6 (1816) | 4 | 4 | var | 4/4/M |
| 3 | 30 | 166.420 | 17.472 | 6.358 | 7.000 | 44.100 | 0 | 152.200 | 291.736 | 8 (2897) | 4 | 4 | var | 4/4/M |
| 4 | 29 | 147.369 | 14.352 | 10.251 | 7.500 | 44.100 | 46.500 | 137.578 | 468.809 | 9 (3934) | 4 | 5 | var | 4/4/M |
| 5 | 30 | 159.152 | 17.263 | 12.941 | 8.000 | 64.725 | 7.000 | 151.484 | 723.889 | 10 (4996) | 4 | 5 | var | 5/5/M |
| 6 | 30 | 160.185 | 17.648 | 11.618 | 9.000 | 59.850 | 0 | 151.561 | 982.191 | 10 (6049) | 4 | 5 | var | 5/5/M |
| 7 | 31 | 156.397 | 19.303 | 11.597 | 15.000 | 59.850 | 0 | 149.838 | 1.244.338 | 10 (7108) | 4 | 5 | var | 5/5/M |

| Kilometre taşı | Ne zaman |
| --- | --- |
| ilk teslimat | gün 1 08:03 |
| işçi 1 | gün 1 08:23 |
| işçi 2 | gün 1 08:23 |
| operatör 1 | gün 1 13:18 |
| operatör 2 | gün 1 13:18 |
| rampa 3 | gün 1 13:21 |
| işçi 3 | gün 1 13:25 |
| operatör 3 | gün 1 13:25 |
| 2. tır | gün 1 21:00 |
| soğuk oda | gün 1 21:38 |
| 3. tır | gün 2 08:04 |
| rampa 4 | gün 2 13:38 |
| işçi 4 | gün 2 21:00 |
| operatör 4 | gün 2 21:00 |
| depo müdürü | gün 2 21:00 |
| 4. tır | gün 2 21:00 |
| rampa 5 | gün 4 21:45 |
| işçi 5 | gün 5 08:00 |
| operatör 5 | gün 5 08:00 |

#### Rota stratejisi (ortalama oyuncu, ilk 3 gün)

| Strateji | Teslimat | Net + bonus + prim | Aktif LGC/saat | 3. gün sonu kasa |
| --- | --- | --- | --- | --- |
| en iyi LGC/dk | 28 | 173.513 | 86.757 | 37.330 |
| hep shortest (yoksa en kısa) | 27 | 163.820 | 81.910 | 27.636 |
| hep fastest (yoksa en kısa) | 28 | 169.047 | 84.523 | 32.864 |
| hep nomotorway (yoksa en kısa) | 28 | 169.556 | 84.778 | 33.372 |

#### Teklif analizi — yeni oyuncu (Ankara, 2 rampa, soğuk oda yok), 400 havuz

| Slot | Şablon | Varış ili | Kârlı (bütün rotalar net > 0) | Ort. net (en kısa, bonus dahil) | Ort. süre dk | LGC/dk | Ort. rota | Tek rota | Fastest var | Fastest daha iyi LGC/dk | Fastest ≥ para | Otoyolsuz var | Otoyolsuz daha çok para |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | lc_tr_job_near_ankara_v4 | 13 | %100 | 2.783 | 2.5 | 1.093 | 1.03 | %97 | %3 | %100 | %0 | %0 | — |
| 1 | lc_tr_job_regional_ankara_cold_v4 | 8 | %100 | 3.649 | 3.7 | 987 | 2.12 | %0 | %37 | %67 | %67 | %75 | %66 |
| 2 | lc_tr_job_long_ankara_v4 | 13 | %100 | 9.865 | 8.0 | 1.233 | 2.04 | %0 | %75 | %90 | %86 | %29 | %100 |
| 3 | lc_tr_job_regional_any_v4 | 42 | %100 | 3.130 | 3.3 | 949 | 2.03 | %0 | %51 | %74 | %60 | %52 | %50 |
| 4 | lc_tr_job_long_any_cold_v4 | 74 | %100 | 9.967 | 9.3 | 1.070 | 2.20 | %0 | %58 | %90 | %83 | %62 | %62 |

#### Teklif analizi — gelişmiş tesis (5 rampa, soğuk oda), 400 havuz

| Slot | Şablon | Varış ili | Kârlı (bütün rotalar net > 0) | Ort. net (en kısa, bonus dahil) | Ort. süre dk | LGC/dk | Ort. rota | Tek rota | Fastest var | Fastest daha iyi LGC/dk | Fastest ≥ para | Otoyolsuz var | Otoyolsuz daha çok para |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | lc_tr_job_near_ankara_v4 | 13 | %100 | 2.928 | 2.5 | 1.150 | 1.03 | %97 | %3 | %100 | %0 | %0 | — |
| 1 | lc_tr_job_regional_ankara_cold_v4 | 8 | %100 | 4.205 | 3.7 | 1.137 | 2.12 | %0 | %37 | %67 | %0 | %75 | %66 |
| 2 | lc_tr_job_long_ankara_v4 | 13 | %100 | 10.379 | 8.0 | 1.297 | 2.04 | %0 | %75 | %90 | %71 | %29 | %100 |
| 3 | lc_tr_job_regional_any_v4 | 42 | %100 | 3.153 | 3.3 | 956 | 2.03 | %0 | %51 | %74 | %60 | %52 | %50 |
| 4 | lc_tr_job_long_any_cold_v4 | 74 | %100 | 10.000 | 9.3 | 1.073 | 2.20 | %0 | %58 | %90 | %82 | %62 | %62 |

Okuma:
- **İlk işler:** ilk teslimat ilk oturumun 3.–6. dakikasında alınır; yakın işin ortalaması 2,5 dk ve ≈ 2.780 LGC (bonus dahil). Bütün slotlarda teklif edilen her rota kârlı (%100).
- **Uzun yol:** iş başına ≈ 3,5 kat (9.865'e karşı 2.783), dakika başına yakın işin ≈ 1,13, bölgesel işlerin ≈ 1,25–1,3 katı. Uzun işler süre olarak da uzun (8–9 dk) olduğu için oturumu kısa olan oyuncu yine kısa işleri seçer.
- **En hızlı rota:** sunulduğu tekliflerin %67–100'ünde dakika başına, %60–86'sında toplamda da daha çok kazandırır (yeni oyuncu). Tam soğuk depo bonuslu tesiste bölgesel soğuk işte toplam para en kısa rotada kalır (bonus cost net'ten hesaplanır), dakika başına yine en hızlı önde.
- **Otoyolsuz rota:** sunulduğu tekliflerin %50–100'ünde daha çok para bırakır, hemen her zaman daha yavaştır. Strateji tablosunda "hep otoyolsuz" ile "hep en hızlı" birbirine yakın, ikisi de "hep en kısa"dan iyi, en iyisi ikisini duruma göre seçmek: üç rota türünün de bir rolü var.
- **İlerleme:** ortalama oyuncu 1. gün seviye 3, ilk ek rampa; 2. gün 2. tır ve soğuk oda; 4. gün 4 tır ve müdür. Hafif oyuncu 2. tırı 4. gün alır. Yoğun oyuncu 5. gün seviye 10'a ve 5 rampaya ulaşır ve sonra parayı harcayacak yer kalmaz (≈ 1,2 M LGC 7. gün): v2.0 için kabul edilebilir, v2.1'de yeni para çıkışı (ör. araç yükseltmeleri, yeni şehirde tesis) gerekir.
- **450 LGC kararı:** 10 Aralık'taki 450 LGC, oyuncunun 1. gün kazandığı neredeyse her şeyi (2. tır dahil) harcadığı senaryoydu. Simülasyonda ortalama oyuncu 1. gün ≈ 39.700 LGC net + bonus kazanır (tablo: 13 R1 ≈ 40.300) ve 2. tırı 2. gün sabah alır; kasa harcamadan sonra yine düşer (4. gün 21.571). Kazanç düzeyi korundu, sayı birebir aynı değil.
- "Aktif LGC/saat" oturum süresine bölünür; oturum sonunda yolda kalan işler sonraki oturumda ödendiği için günden güne oynar.

### İ6.10 Açık kararlar (owner)

1. **Slot 0 tek rotalı teklif** (§İ6.7) — "her işe 2–3 rota" kuralına istisna. Öneri: kabul.
2. **Hız primi** (§İ6.5) — oran (3 kat, en çok %15) ve kartta "Hız primi" satırı (ui işi). Planlanan süreye bağlı; gerçek varışa bağlamak ("zamanında teslim") v2.1 önerisi.
3. **20 dakikalık havuz ve 800 ms/sürüş dk** (§İ6.4) — ilk günün hızını belirler (§10 soru 1'in güncel hali).
4. 2.–4. tır fiyatları hâlâ aday (dev ticaret kataloğu yok); simülasyon §8 adaylarını kullanır. **12 Aralık İ6b:** 80.000 / 120.000 / 170.000 onaylandı, `lc_dev_commerce_v1`.

## İ6b aday ayar — APPROVED (12 Aralık 2026)

**APPROVED (12 Aralık 2026), oyuna uygulandı.** Owner ana adayı onayladı (alternatif B değil); sayılar aşağıdaki tablodaki gibidir. Uygulama (yalnız emülatör, önce sözleşmeler güncellendi):

| Ne | Nerede | Sözleşme |
| --- | --- | --- |
| Kazanç, XP, uzun iş 400–900 km | `v2ContractCatalog/lc_dev_contract_v5` (+ `v2DeliveryRules/lc_dev_contract_v5`); dev üretici yeni havuzları bununla açar | ROUTE_CHOICE_CONTRACT "İ6b eki" |
| Görev XP 10 / 20 / 40 | `v2DailyQuestRules/lc_dev_daily_quests_v2`; v1 ile açılmış gün v1 ile biter | DAILY_QUESTS_CONTRACT "İ6b eki" |
| 2.–4. tır + şoför 80.000 / 120.000 / 170.000 | `v2CommerceCatalog/lc_dev_commerce_v1` (ilk dev ticaret kataloğu): tır 75.000 / 115.000 / 165.000 + şoför 5.000, seviye 3 | COMMERCE_CONTRACT "İ6b eki" |

Eski sürümler (`lc_dev_contract_v1`–`v4`, `lc_dev_daily_quests_v1`) değişmez; onlardan çıkmış teklif, sözleşme, teslimat ve görev günleri kendi pinlenmiş değerleriyle okunur ve ödenir. Simülasyonun varsayılan çalıştırması (`node tools/i6-sim/run.mjs --days 14 --summary`) artık bu onaylı dünyayı kullanır ve aşağıdaki "aday" satırlarını birebir verir; "şimdi" satırları `--before` ile alınır. `i6b-candidate.json` geçmiş kaydı olarak kalır (`--candidate` aynı sonucu verir). Açık kalan: teklif yayıncısı yok (hangi şirkete hangi tır kalemi sunulacağı), 5. tır ve sonrası fiyatı.

Owner hedefi (ortalama oyuncu, 2 × 20 dk/gün): 3. rampa 2. gün, 2. tır 3.–4. gün, seviye 8 ikinci hafta (8.–14. gün); uzun işin iş başına kazancı yakın işin ≈ 2 katını geçmesin (şu an ≈ 3,5 kat).

### Aday değerler

| Ayar | Şimdi (v4 / görev v1) | Aday | Neden |
| --- | --- | --- | --- |
| Yakın + bölgesel kazanç (slot 0, 1, 3) | 1,45 LGC/km | **1,30** | Genel kazancı ≈ %15 düşür |
| Uzun kazanç (slot 2, 4) | 1,60 LGC/km | **1,10** | İş başına uzun/yakın ≈ 2,0× |
| Uzun mesafe aralığı (slot 2, 4) | 400–1300 km | **400–900 km** | 1300 km'de kalınca oran 2× için km fiyatı 1,00'e iner ve uzun iş dakikada yakın işin ≈ %62'sine düşer (aşağıda alternatif B) |
| Teslimat XP (yakın/bölgesel; uzun) | 12 + 3/100 km; 15 + 4/100 km | **10 + 2/100 km; 12 + 2/100 km** | Seviye 3 (3. rampa şartı) 1. gün değil 2. gün sabah gelsin |
| Görev XP (kolay / orta / zor) | 20 / 40 / 80 | **10 / 20 / 40** | Seviye 8 ikinci haftaya kaysın; görev LGC ödülleri aynı |
| 2. / 3. / 4. tır + şoför | 50.000 / 65.000 / 85.000 | **80.000 / 120.000 / 170.000** | 2. tır 3.–4. gün; 3. ve 4. tır ikinci haftaya yayılır |
| Değişmeyen | — | XP eşikleri (owner onaylı), giderler `lc_dev_operating_cost_v3`, yapı/personel fiyatları, depo bonusu, hız primi, çevrimdışı kazanç, giriş ödülleri, başlangıç 15.000 LGC, 20 dk havuz, 800 ms/sürüş dk | — |

**XP eşikleri değişmedi (owner onaylı); yalnız kazanılan XP azaltıldı.** Ölçüm: ortalama oyuncu şimdi günde ≈ 450 XP alır (L8 = 2600 XP 6. gün); adayla ≈ 265 XP (teslimat ≈ 160–180 + görev 70 + inşaat). 1. gün aday XP'si 223 (L3 eşiği 250: bir teslimatlık pay). Eşiklere dokunmadan iki hedef için teslimat XP'si de görev XP'si de düşmek zorunda; yalnız biri düşerse (diğer aday değerler aynı) iki durumda da L3 ve 3. rampa 1. gün akşam, L8 8. gün gelir.

### Önce / sonra (14 gün, 22 Aralık kış başlangıcı)

Komutlar (`backend/` içinde, `npm run build` sonrası): önce (İ6b öncesi) `node tools/i6-sim/run.mjs --days 14 --summary --before`, sonra (onaylı İ6b) aynısı `--before` olmadan (12 Aralık onayına kadar: `--candidate tools/i6-sim/i6b-candidate.json`; sonuç aynı). `--summary` olmadan gün gün tablolar ve teklif analizi de basılır.

| Oyuncu | Durum | 3. rampa | 2. tır | Soğuk oda | Seviye 5 | Seviye 8 | Kasa gün 1 | Kasa gün 7 | Kasa gün 14 | Seviye gün 7 / 14 | Aktif LGC/saat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| hafif (1 × 15 dk) | şimdi | gün 3 20:07 | gün 4 20:00 | gün 4 20:33 | gün 6 | — | 26.784 | 82.620 | 309.524 | 5 / 7 | 117.362 |
| | **aday** | gün 4 20:03 | gün 6 20:00 | gün 7 20:20 | gün 9 | — | 24.154 | 31.896 | 98.175 | 4 / 6 | 70.636 |
| **ortalama (2 × 20 dk)** | şimdi | gün 1 20:23 | gün 2 09:07 | gün 2 09:38 | gün 2 | gün 6 | 33.372 | 334.383 | 1.113.464 | 8 / 10 | 93.037 |
| | **aday** | **gün 2 09:05** | **gün 3 20:07** | gün 2 20:40 | gün 4 | **gün 10** | 40.395 | 112.858 | 460.767 | 6 / 9 | 53.847 |
| yoğun (3 × 25 dk) | şimdi | gün 1 13:21 | gün 1 21:00 | gün 1 21:38 | gün 2 | gün 3 | 34.721 | 1.244.338 | 3.059.816 | 10 / 10 | 146.430 |
| | **aday** | gün 1 21:08 | gün 2 21:00 | gün 2 08:44 | gün 2 | gün 5 | 43.320 | 479.874 | 1.763.234 | 9 / 10 | 86.116 |

İş başına (yeni Ankara oyuncusu, 2 rampa, en kısa rota, depo bonusu dahil, 400 havuz):

| İş | Durum | Ort. km | Ort. süre dk | LGC/iş | Yakına oran | LGC/dk | XP/iş |
| --- | --- | --- | --- | --- | --- | --- | --- |
| yakın (slot 0) | şimdi | 232 | 2,5 | 2.783 | 1,00× | 1.093 | 18,5 |
| | aday | 232 | 2,5 | 2.383 | 1,00× | 936 | 14,0 |
| bölgesel (slot 1, 3) | şimdi | 324 | 3,5 | 3.389 | 1,22× | 968 | 21,2 |
| | aday | 324 | 3,5 | 2.886 | 1,21× | 824 | 16,1 |
| uzun (slot 2, 4) | şimdi | 769 | 8,7 | 9.916 | 3,56× | 1.151 | 45,2 |
| | aday | 644 | 7,2 | 4.813 | **2,02×** | 670 | 24,4 |

Okuma:
- **Ortalama oyuncu üç hedefi de tutturur:** 3. rampa 2. gün sabah, 2. tır 3. gün akşam, seviye 8 10. gün. 3. tır 5. gün, 4. tır 8. gün; 14. gün 4 tır, 5 rampa, ≈ 460.000 LGC kasa (şimdi ≈ 1,1 M). Aktif kazanç saatte ≈ 54.000 LGC (şimdi ≈ 93.000, %42 düşük; fark tır sayısının geç artmasından da gelir).
- **Hafif oyuncu (günde 15 dk, yalnız kolay görev):** 2. tır 6. gün, seviye 5 9. gün, 14 günde seviye 6 ve 3 tır; seviye 8'e ilk iki haftada ulaşmaz. Yavaş ama her gün bir şey alır; daha hızlı istenirse tek kaldıraç görev/giriş ödülü olur (hafif oyuncunun gelirinin büyük payı).
- **Yoğun oyuncu (günde 75 dk):** 2. tır 2. gün, seviye 8 5. gün, 14. gün seviye 10 ve ≈ 1,76 M LGC. Şimdiye göre yarı hızda; v2.1'de para çıkışı ihtiyacı (§İ6.9) azalır ama kalkmaz.
- **Uzun iş artık dakika başına yakın işin ≈ %72'si.** İş başına 2× sınırı ve uzun işin daha uzun sürmesi (7,2'ye karşı 2,5 dk) birlikte bunu zorunlu kılar. Uzun işin karşılığı: bir tırı oturum boyunca (ve oturum sonrası) meşgul tutar, "450 km+" görevlerini açar, XP/iş en yüksek. **Owner kararı:** bu kabul mü?
- **Alternatif B** (aynı araçla denendi, diğer aday değerler aynı): 400–1300 km'yi koruyup uzun 1,00 LGC/km → oran 2,09×, uzun iş 4.985 LGC / 8,7 dk, dakikada yakın işin %62'si; varış illeri aynı kalır (13 / 74). Ortalama oyuncu hedefleri aynı tutar (3. rampa gün 2 09:05, 2. tır gün 3 20:07, seviye 8 gün 10; kasa gün 14 ≈ 486.000). Seçim: çeşitlilik (B) mi, uzun işin dakika değeri ve 2× sınırına yakınlık (aday) mı. Öneri: aday (900 km), çünkü 1000+ km işler 10–15 dk tırı bağlayıp daha az kazandırınca seçilmeye değmez.
- **Yan etkiler:** Ankara çıkışlı uzun slotun varış ili 13 → 10, herhangi-çıkışlı uzun soğuk slotun 74 → 68. Brüt düştüğü için hız primi (brütün yüzdesi) otoyol ücretini daha az karşılar: Ankara uzun slotta "en hızlı rota toplamda ≥ para" %86 → %17 (dakika başına daha iyi %90 → %65); bölgesel soğuk slotta (1) %67 → %0, diğerlerinde %50–56. Rota seçiminin anlamı kalıyor ama uzun işte en hızlı rota artık çoğunlukla "zaman için para ödemek". Strateji tablosunda 3 günlük açgözlü "en iyi LGC/dk" seçimi "hep en kısa"nın biraz gerisine düştü (99.946'ya karşı 107.401): kısa işleri önce alıp havuzun uzun işlerini oturum sonuna bırakıyor; simülasyon oyuncu davranışı, kural sorunu değil.
- 1. gün kasası adayla daha yüksek (40.395): oyuncu 1. gün seviye 3'e ulaşmadığı için rampa ve operatör alamaz; para 2. gün harcanır (2. gün sonu 33.652).

### Açık kararlar (owner) — 12 Aralık'ta karara bağlandı

Owner 12 Aralık'ta ana adayı olduğu gibi onayladı (1–4 kabul, alternatif B reddedildi). Aşağıdaki liste karar kaydıdır.

1. Aday değerlerin tamamı (yukarıdaki tablo): onay, değişiklik veya ret.
2. Uzun işin dakika başına yakın işten ≈ %28 düşük kalması (iş başına 2× sınırının sonucu) ve uzun mesafenin 900 km'de kesilmesi.
3. XP: eşikler aynı kalır, teslimat ve görev XP'si düşer (eşikleri değiştirmek de bir yoldur; owner onaylı oldukları için önerilmedi).
4. Tır fiyatları 80.000 / 120.000 / 170.000 (tır + şoför; dev ticaret kataloğu hâlâ yok).
5. Simülasyon varsayımı: oyuncu 2. tırı ilk ek rampadan sonra, 3. ve 4. tırı her yeni yapıdan sonra alır (aynı satın alma sırası, §İ6.9).

## FB8 — Anlamlı rota seçenekleri: `route_choice_v3` (13 Aralık 2026)

**Uygulandı (yalnız emülatör), İ6b onaylı ekonomi değişmedi.** Owner geri bildirimi (Unity testi 5): rota seçenekleri gerçekten farklı olmalı. Ankara → Yalova'da "En hızlı" 2 sürüş dakikası (oyunda 1,6 sn) kazandırıp 52 LGC daha az bırakıyordu; "Otoyolsuz" en çok parayı bırakıyordu. Sözleşme: ROUTE_CHOICE_CONTRACT "FB8 eki". Yeni katalog `lc_dev_contract_v6` = `lc_dev_contract_v5` (kazanç, XP, mesafe, gider, havuz, `minRouteOptions` aynı) + `route_choice_v3`; dev üretici ve seed'ler bunu kullanır. v5 ve öncesinden çıkmış teklif, sözleşme ve teslimatlar pinlenmiş seçenek ve primleriyle aynen çalışır.

### Kurallar

| Seçenek | v2 (v5) | v3 (v6) | Neden |
| --- | --- | --- | --- |
| En kısa | her zaman | her zaman | İşin standardı |
| En hızlı | en kısadan farklı yol ise (çoğu zaman %0,1–5 hızlı) | yalnız sürüş süresi en kısanınkinden **≥ %10 kısaysa**; o zaman hız primi her zaman tavanda (%15) ve kartta görünür | Owner kuralı. %10 altında kazanılan süre 2–20 sn'dir, prim otoyol ücretini çoğu zaman karşılamaz |
| Otoyolsuz | farklı yol ve sapma ≤ %150 | ayrıca en kısa rotadan **≥ %3 daha çok para** bırakmalı (gider net + prim, depo bonusu hariç) | Otoyolsuz rota hemen her zaman daha yavaş; para kazandırmıyorsa hem yavaş hem pahalıdır (v5'te sunulan otoyolsuz rotaların ≈ yarısı). Eşik: %3 ≈ bölgesel işte 80–100, uzun işte 130–150 LGC; altı (ör. Ankara–Kocaeli +%1,6, 108 sn daha uzun) gürültü |

Eşik seçimi (il çifti taraması, ağırlıklı): otoyolsuz için %0 / %1 / %2 / %3 / %5 denendi. %5 Ankara soğuk slotunu 2 ile kalan bölgesel slotu 14 çifte indiriyor; %0–1 Kocaeli/Sakarya gibi "%62 daha uzun, %1–4 fazla para" rotalarını bırakıyor. "Otoyolu ne kadar kaçırdığı" (otoyol km payı) ölçütü denendi ve bırakıldı: otoyolsuz rota tanımı gereği bütün otoyolları kaçırır ve en kısa rotayla ortak km'si %0–70; asıl anlamsızlık ekonomik (yavaş ve para kazandırmıyor).

**`minRouteOptions` korunur:** slot 0 tek rotalı olabilir; slot 1–4 en az iki **anlamlı** seçenek ister. Süzgeçten sonra iki seçeneği kalmayan il çifti o slotta aday değildir, slot başka bir çift çeker (aynı deterministik çekiliş). Bedeli varış ili çeşitliliğidir (aşağıda); bir slotun hiç adayı kalmasaydı katalog seed'de reddedilirdi (her slotta aday var).

### Önce / sonra (14 gün, 22 Aralık kış başlangıcı, ortalama oyuncu = 2 × 20 dk)

Komutlar (`backend/` içinde, `npm run build` sonrası): önce `node tools/i6-sim/run.mjs --days 14 --summary --v5`, sonra aynısı `--v5` olmadan. `--summary` olmadan gün gün tablolar ve teklif analizi.

| Ölçüt | v5 (`route_choice_v2`) | **v6 (`route_choice_v3`)** |
| --- | --- | --- |
| En hızlı seçeneği olan teklif | %42 | **%17** |
| En hızlının ortalama kazandırdığı süre | %4,3 (17 sn) | **%10,9 (41 sn)** |
| En hızlının ortalama hız primi | %8,9 | **%15,0** |
| En hızlı dakika başına daha iyi | %71 | **%100** |
| Otoyolsuz seçeneği olan teklif | %46 | %63 |
| Otoyolsuzun en kısaya göre parası / ek süresi | +%2,3 / +114 sn | **+%10,0 / +85 sn** |
| Tek rotalı teklif (yalnız slot 0) | %19 | %20 |
| Varış ili (slot 0 / 1 / 2 / 3 / 4) | 13 / 8 / 10 / 42 / 68 | 13 / **3** / **6** / **16** / **42** |

LGC/aktif dakika, strateji başına (ortalama oyuncu, 14 gün; net + bonus + prim / oturum dakikası):

| Strateji | v5 | v6 |
| --- | --- | --- |
| Her teklifte en iyi LGC/dk (açgözlü) | 897 | 903 |
| Hep en kısa | 938 | 858 |
| Hep en hızlı (yoksa en kısa) | 910 | 864 |
| Hep otoyolsuz (yoksa en kısa) | 892 | **933** |

Oyuncu kilometre taşları (İ6b hedefleri: 3. rampa 2. gün, 2. tır 3.–4. gün, seviye 8 ikinci hafta):

| Oyuncu | Durum | 3. rampa | 2. tır | Soğuk oda | Seviye 5 | Seviye 8 | Kasa gün 1 | Kasa gün 7 | Kasa gün 14 | Seviye gün 7 / 14 | Aktif LGC/saat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| hafif (1 × 15 dk) | v5 | gün 4 20:03 | gün 6 20:00 | gün 7 20:20 | gün 9 | — | 24.154 | 31.896 | 98.175 | 4 / 6 | 70.636 |
| | v6 | gün 3 20:18 | gün 5 20:13 | gün 6 20:29 | gün 9 | — | 27.463 | 48.482 | 91.241 | 4 / 6 | 65.814 |
| **ortalama (2 × 20 dk)** | v5 | gün 2 09:05 | gün 3 20:07 | gün 2 20:40 | gün 4 | gün 10 | 40.395 | 112.858 | 460.767 | 6 / 9 | 53.847 |
| | **v6** | **gün 2 09:03** | **gün 3 20:00** | gün 2 20:40 | gün 4 | **gün 10** | 44.705 | 131.595 | 468.878 | 7 / 9 | 54.185 |
| yoğun (3 × 25 dk) | v5 | gün 1 21:08 | gün 2 21:00 | gün 2 08:44 | gün 2 | gün 5 | 43.320 | 479.874 | 1.763.234 | 9 / 10 | 86.116 |
| | v6 | gün 1 21:14 | gün 2 21:00 | gün 2 08:39 | gün 2 | gün 5 | 44.349 | 423.530 | 1.665.296 | 9 / 10 | 80.648 |

Okuma:
- **Ortalama oyuncu İ6b hedeflerini tutturmaya devam eder** (3. rampa 2. gün sabah, 2. tır 3. gün akşam, seviye 8 10. gün); kasa ve aktif kazanç ±%5 içinde. Hafif oyuncu biraz öne, yoğun oyuncu biraz geriye kayar (iş karması değişti), ikisi de İ6b aralığında.
- **En hızlı rota artık her sunulduğunda gerçek bir seçim:** ortalama 41 sn kazandırır, %15 prim alır ve sunulduğu her teklifte dakika başına en kısa rotadan iyidir. Toplam para açısından yarı yarıya (ücret ≈ prim): "zaman için para" seçimi.
- **Otoyolsuz rota artık her sunulduğunda ≥ %3 (ortalama %10) daha çok para bırakır**, ortalama 85 sn daha uzun sürer. Simülasyonda "hep otoyolsuz" 14 günde en çok kazandıran strateji oldu (933 LGC/aktif dk): simüle oyuncu oturum bitince tırı yolda bırakır, uzun süre ona bedava gelir. Oturumda bekleyen oyuncu için en hızlı rota daha iyi. İki rota türünün de rolü var; ikisinin dengesi owner'ın teste göre karar vereceği bir nokta (aşağıda).
- **Bedel: varış ili çeşitliliği.** Ankara soğuk bölgesel slotu (1) 8 ilden 3 ile iner (Niğde, Yalova, Sakarya), Ankara uzun slotu 10'dan 6'ya, herhangi-çıkışlı bölgesel 42'den 16'ya, uzun soğuk 68'den 42'ye. Sebep ağın seyrekliği (§İ6.7): çoğu il çiftinde ikinci yol ya neredeyse aynı süredir ya da para kazandırmaz. Slotlara tek rotaya izin vermek (`minRouteOptions` 1) çeşitliliği geri getirir (slot 1: 33 il) ama o zaman tekliflerin %81–98'i tek rotalı olur.

### Açık kararlar (owner) — 14 Aralık'ta karara bağlandı (aşağıda "FB11")

1. **Eşikler** %10 (en hızlı) ve %3 (otoyolsuz): onay ya da değişiklik. Değişiklik yeni politika kimliği ister (`route_choice_v4`), kod sabitleri pinlidir.
2. **Çeşitlilik kaybı** (özellikle Ankara soğuk slotunda 3 il): kabul mü, yoksa (a) o slotta `minRouteOptions` 1 (çoğunlukla tek rota), (b) slot 1'in mesafe aralığını genişletmek, (c) ağı sıklaştırmak (yeni koridorlar, İ6.7'deki karar) mı?
3. **Otoyolsuz rotanın ağırlığı:** simülasyonda "hep otoyolsuz" en iyi 14 günlük strateji. Daha az cazip olması istenirse kaldıraç otoyol ücreti (`lc_dev_operating_cost_v3` 1,80 LGC/km) ya da otoyolsuz eşiğini yükseltmek; öneri: Unity testinde hissi görmeden değiştirmemek.

## FB11 — Tek rotalı işler her slotta: `lc_dev_contract_v7` (14 Aralık 2026)

**Uygulandı (yalnız emülatör).** Sözleşme: ROUTE_CHOICE_CONTRACT "FB11 eki". Yeni katalog `lc_dev_contract_v7` = `lc_dev_contract_v6`, tek fark her slotta `minRouteOptions` 1 (şablon kimlikleri `_v7`). Kazanç, XP, mesafe, gider, havuz ve `route_choice_v3` aynı. Dev üretici ve üç seed bunu kullanır. v1–v6'dan çıkmış teklif, sözleşme ve teslimatlar pinlenmiş seçenekleri ve en az seçenek sayısıyla çalışmaya devam eder (emülatör testi `contractV7.emulators.test.mjs`).

### Owner kararları (FB8 açık noktaları)

| # | Karar | Uygulama |
| --- | --- | --- |
| 1 | Eşikler olduğu gibi onaylandı: en hızlı ≥ %10 daha kısa sürüş, otoyolsuz ≥ %3 daha çok para | `route_choice_v3` değişmedi |
| 2 | Seçenek (a), **bütün iş türlerinde**: her slot tek rotalı iş sunabilir, varış illeri geri gelir | `lc_dev_contract_v7`, slot 0–4 `minRouteOptions` 1 |
| 3 | Simülasyonda en iyi stratejinin "hep otoyolsuz" olması kabul; ücret ve eşik değişmez | Değişiklik yok (v7'de bu strateji artık "en iyi LGC/dk" ile eşit, aşağıda) |

### Önce / sonra: v6 → v7 (14 gün, 22 Aralık kış başlangıcı)

Komutlar (`backend/` içinde, `npm run build` sonrası): önce `node tools/i6-sim/run.mjs --days 14 --summary --v6`, sonra aynısı `--v6` olmadan. Teklif tabloları: yeni Ankara oyuncusu, 400 havuz.

Slot başına teklifler:

| Slot | İş | Varış ili v6 → **v7** | Tek rotalı teklif v6 → **v7** | En hızlı seçeneği olan v6 → v7 | Otoyolsuz seçeneği olan v6 → v7 |
| --- | --- | --- | --- | --- | --- |
| 0 | yakın Ankara | 13 → 13 | %100 → %100 | %0 → %0 | %0 → %0 |
| 1 | bölgesel Ankara soğuk | 3 → **33** | %0 → **%92** | %0 → %0 | %100 → %9 |
| 2 | uzun Ankara | 6 → **40** | %0 → **%82** | %41 → %6 | %59 → %12 |
| 3 | bölgesel herhangi | 16 → **75** | %0 → **%97** | %31 → < %1 | %70 → %3 |
| 4 | uzun herhangi soğuk | 42 → **74** | %0 → **%90** | %13 → %1 | %87 → %9 |
| bütün slotlar | | | %20 → **%92** | %17 → **%1** | %63 → **%6** |

Seçenek sunulduğunda değeri aynı kalır (süzgeç aynı): en hızlı ortalama %10,9 → %10,4 kazandırır (41 → 52 sn), primi her zaman %15 ve sunulduğu her teklifte dakika başına daha iyidir. Otoyolsuz en kısaya göre +%10,0 / +85 sn → +%11,7 / +98 sn.

İş başına (en kısa rota, depo bonusu dahil):

| İş | Ort. km v6 → v7 | LGC/iş v6 → v7 | Yakın işe oran v6 → v7 | LGC/dk v6 → v7 | XP/iş v6 → v7 |
| --- | --- | --- | --- | --- | --- |
| yakın (slot 0) | 232 → 232 | 2.383 → 2.383 | 1,00× → 1,00× | 936 → 936 | 14,0 → 14,0 |
| bölgesel (slot 1, 3) | 310 → 303 | 2.637 → 2.798 | 1,11× → 1,17× | 817 → 833 | 15,6 → 15,5 |
| uzun (slot 2, 4) | 645 → 634 | 4.628 → 4.856 | 1,94× → 2,04× | 666 → 682 | 24,4 → 24,2 |

LGC/aktif dakika, strateji başına (ortalama oyuncu, 14 gün; net + bonus + prim / oturum dakikası):

| Strateji | v6 | **v7** |
| --- | --- | --- |
| Her teklifte en iyi LGC/dk (açgözlü) | 903 | **945** |
| Hep en kısa | 858 | 908 |
| Hep en hızlı (yoksa en kısa) | 864 | 891 |
| Hep otoyolsuz (yoksa en kısa) | 933 | **945** |

Oyuncu kilometre taşları (İ6b hedefleri, ortalama oyuncu: 3. rampa 2. gün, 2. tır 3.–4. gün, seviye 8 ikinci hafta):

| Oyuncu | Durum | 3. rampa | 2. tır | Soğuk oda | Seviye 5 | Seviye 8 | Kasa gün 1 | Kasa gün 7 | Kasa gün 14 | Seviye gün 7 / 14 | Aktif LGC/saat |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| hafif (1 × 15 dk) | v6 | gün 3 20:18 | gün 5 20:13 | gün 6 20:29 | gün 9 | — | 27.463 | 48.482 | 91.241 | 4 / 6 | 65.814 |
| | v7 | gün 4 20:03 | gün 6 20:00 | gün 7 20:20 | gün 9 | — | 25.090 | 35.122 | 80.298 | 4 / 6 | 65.514 |
| **ortalama (2 × 20 dk)** | v6 | gün 2 09:03 | gün 3 20:00 | gün 2 20:40 | gün 4 | gün 10 | 44.705 | 131.595 | 468.878 | 7 / 9 | 54.185 |
| | **v7** | **gün 2 09:03** | **gün 3 20:00** | gün 2 20:40 | gün 4 | **gün 10** | 46.626 | 147.141 | 497.524 | 6 / 9 | 56.678 |
| yoğun (3 × 25 dk) | v6 | gün 1 21:14 | gün 2 21:00 | gün 2 08:39 | gün 2 | gün 5 | 44.349 | 423.530 | 1.665.296 | 9 / 10 | 80.648 |
| | v7 | gün 1 21:12 | gün 2 21:00 | gün 2 13:20 | gün 2 | gün 5 | 42.019 | 444.422 | 1.694.746 | 9 / 10 | 82.221 |

Okuma:
- **Ortalama oyuncu İ6b hedeflerini aynı saatlerde tutturur** (3. rampa 2. gün 09:03, 2. tır 3. gün 20:00, seviye 8 10. gün). 14. gün kasası %6 yüksek (497.524), aktif kazanç saatte +%5. Hafif oyuncu v5'teki zamanlarına döner (2. tır 6. gün, İ6b aralığında), yoğun oyuncu ±%2.
- **Varış illeri geri geldi**, v5'i de geçti (v5: 13 / 8 / 10 / 42 / 68; v7: 13 / 33 / 40 / 75 / 74). Ankara soğuk slotu 3 ilden 33 ile çıktı.
- **Bedel: rota seçimi seyrek.** Tekliflerin %92'si tek rotalı. En hızlı seçenek tekliflerin %1'inde, otoyolsuz %6'sında. Sunulduklarında yine gerçek bir seçimdir. FB8'de öngörülen buydu ("%81–98 tek rotalı"). Seçim daha sık istenirse kaldıraç ağın sıklaştırılmasıdır (İ6.7 (c)), eşikler değil.
- **Strateji farkı daraldı:** "hep otoyolsuz" artık açgözlü "en iyi LGC/dk" ile eşit (945), tek başına öne çıkmıyor. Karar 3'e göre ücret değişmedi.
- **Uzun/yakın iş başına oran 2,04×** (v5 2,02×, v6 1,94×): İ6b'nin "≈ 2×" sınırında. Uzun slotların ortalama mesafesi 645 → 634 km ile neredeyse aynı kaldı, iş başına kazanç %5 arttı.
- **Seed yan etkisi (düzeltildi):** v7'de soğuk slot 100–200 km'lik tek rotalı iş de çekebiliyor. Yakın iş ile soğuk iş birlikte işçi ve rampayı (18.500 LGC) karşılamayınca `seed:emulator-player` dönemlerin ≈ %2'sinde `INSUFFICIENT_FUNDS` ile duruyordu (3 günde 216 dönemin 4'ü). Seed artık bu durumda Ankara'dan üçüncü bir işi (uzun slot) da teslim eder. İş yeni idempotency anahtarlarıyla yapılır, eski anahtarlar aynı kalır; 3 + 11 günde 1.008 dönemin hepsi geçer.


## FB12 — Yük çeşidi ve ağırlık: `lc_dev_contract_v8` (14 Aralık 2026)

**Uygulandı (yalnız emülatör).** Sözleşme: CONTRACT_CONTRACT "FB12 eki". Owner testi: her iş "Genel Yük · 1.000 kg" gösteriyordu. Bu kasıtlı değildi: v1–v7 kataloglarında tek yer tutucu yük (`lc_dev_general_freight_v1`) ve sabit `quantity` 1000 vardı. `lc_dev_contract_v8` = v7, artı her teklifte yük çeşidi ve ağırlık. Soğuk slotlar (1, 4) dondurulmuş gıda, taze ürün, süt ürünü ya da ilaç; diğerleri genel yük, tekstil, makine, yapı malzemesi ya da mobilya çeker. Ağırlık 500 kg adımlarla, yüke göre 500–5.000 kg'dır. 5.000 kg, dev dünyadaki tek tır tanımının (`lc_starter_truck`) kapasitesidir.

**Ağırlık şimdilik yalnız sunumdur.** Kazanç, XP, gider, süre, depo bonusu ve rota seçimi v7 ile birebir aynıdır. Ödeme tabanı şablonun `quantity` 1000 değeri olarak kalır.

Kanıt (`backend/` içinde, `npm run build` sonrası): `node tools/i6-sim/run.mjs --days 14 --summary --v7` ve `--v7` olmadan (v8) koşuldu. İki çıktı yalnız başlık satırındaki katalog adında ayrılıyor. Bütün kilometre taşları, kasa, seviye, iş başına LGC/XP, rota seçeneği ve strateji tabloları aynı (FB11 tablosundaki v7 değerleri). FB12 öncesi v7 koşusu da değişmedi. Birim testi `contractV8.unit.test.mjs` her slotta 300 teklifte v8 teklifinin `reward`, `route`, `routing`, `settlement`, `warehouse` ve rota seçeneklerinin v7 teklifiyle aynı olduğunu doğrular.

Çekiliş dağılımı (5 slot × 2.000 teklif): genel yüklerin her biri genel slotlarda ≈ %20, soğuk yüklerin her biri soğuk slotlarda ≈ %25. Ortalama ağırlık: genel 3.256 kg, tekstil 2.303, makine 3.746, yapı malzemesi 4.009, mobilya 2.022, dondurulmuş gıda 3.538, taze ürün 2.995, süt ürünü 3.484, ilaç 1.243 kg.

Açık karar (owner): daha gerçekçi tır yükleri (ör. 6.000–24.000 kg) ve ağırlığın ödemeye etkisi. İkisi de daha büyük kapasiteli tır tanımı ve yeni bir filo kataloğu (`lc_dev_fleet_v3`, repin) ister, ekonomi tablosunu da etkiler.


## Şehir açma — `city_unlock_v1` (21 Aralık 2026, PROPOSED)

Sahibin 21 Aralık kararı; sözleşme [CITY_UNLOCK_CONTRACT](../api-contracts/CITY_UNLOCK_CONTRACT.md). Yeni bir **harcama** kalemi (ledger reason `city_unlock`) ve yeni bir **gelir** kalemi (`city_first_delivery_bonus`) getirir.

**Kural.** Halka = en yakın başlangıç şehrine (8 `legacyId`'li il) en kısa karayolu km'si. 1. halka ≤150 km 2 birim, sv. 2; 2. halka 151–300 km 4 birim, sv. 4; 3. halka 301–450 km 6 birim, sv. 6; 4. halka ≥451 km 8 birim, sv. 8. Nüfus kademesi 1–2: +1 birim. 1 birim = 3.100 LGC. Fiyatlar herkes için sabittir, merkezden bağımsızdır. Merkez ve en yakın 2 kapalı komşusu ücretsiz açılır.

**İlk sevkiyat bonusu** = fiyat × %25, 50 LGC'ye yuvarlanır (tam ortada yukarı). Şehir başına bir kez, yalnız varışı o şehir olan ilk teslimatta (çıkış sayılmaz; sahip kararı a, 21 Aralık), ayrı ledger satırı. Birime göre: 2 → 1.550, 3 → 2.350, 4 → 3.100, 5 → 3.900, 6 → 4.650, 7 → 5.450, 8 → 6.200 LGC.

| Halka | Şehir | Fiyat aralığı (LGC) | Halka toplamı (LGC) | Seviye |
|---|---|---|---|---|
| 1 | 19 | 6.200 – 9.300 | 130.200 | 2 |
| 2 | 39 | 12.400 – 15.500 | 511.500 | 4 |
| 3 | 13 | 18.600 – 21.700 | 251.100 | 6 |
| 4 | 2 | 24.800 | 49.600 | 8 |
| **Toplam** | **73** | | **942.400** | |

73 şehrin hepsi parayla açılırsa ilk sevkiyat bonuslarının toplamı 236.000 LGC'dir (ücretsiz açılan 2 komşunun bonusu ayrıca verilir, kendi fiyatlarının %25'i; merkez bonus almaz — 21 Aralık kararı 2).

Etki (yorum, simülasyon değil): Gün 1 kasası 4.845 LGC (8a) ile 1. halkanın en ucuz şehri (6.200) seviye 2'de ve ilk birkaç günde açılabilir; 4. halka 8. seviyeyi ve 24.800 LGC'yi ister. İ6 simülasyonu teklifleri Ankara'dan ve bütün iller arasında üretir; Ş6 sonrası teklifler yalnız açık şehirler arasında olacağından kazanç tabloları Ş6 ile yeniden koşulmalıdır (`tools/i6-sim`).

**Teklifler merkezden (22 Aralık, sahip kararı, seçenek B; CITY_UNLOCK_CONTRACT §8a).** Açık şehir kuralı aynı. Katalogda çıkışı sabit şehir (Ankara) olan 3 slot (yakın 80–300 km, bölgesel soğuk 100–480 km, uzun 400–900 km) merkezden çıkar ve depo bonusu bunlara uygulanır; 2 "her yerden" slotu açık şehirler arasındadır (5 tekliften 3'ü merkezden). İlk sevkiyat bonusu henüz alınmamış her ücretsiz komşu ve parayla açılmış şehre her havuzda merkezden bir iş gelir: ilk iki bekleyen şehir ilk iki merkez slotuna, km bandı uygulanmadan; ikiden çok bekleyen şehir havuzdan havuza ikişer döner. Ücret kuralı değişmedi (km'ye göre). 81 merkez simülasyonu ([teklif-merkez-simulasyonu.md](../backend/teklif-merkez-simulasyonu.md)), yeni oyuncu, 24 havuz: her yenilemede 5 kabul edilebilir teklif; yenileme başına en düşük kazanç 8.590 LGC (Adana) – 14.215 LGC (Çanakkale), ortanca 10.947 (Ankara 9.432); 22 Aralık `city_unlock_v3` ile 81 merkezin hepsinden 3 iş çıkar (merkezden gidilemeyen güvence şehri çeşitlilik slotuna geçer); teklif başına 348 LGC (Bolu–Düzce güvence işi) – 7.738 LGC. 900 km bandı hiçbir merkezde sınır değil. Güvence işine ~1.000 LGC taban ücret önerisi **reddedildi (22 Aralık): ilk sevkiyat bonusu zaten ekleniyor, kısa işe taban dakika başı kazancı bozar.**

Şehir başına tablo (sıra: halka, km, id). Kaynak `data/geo` + `trGeoData`; Ş2 birim testleri bu sayıları sabitler.

| Halka | Şehir | En yakın başlangıç | km | Nüfus kademesi | Birim | Fiyat (LGC) | İlk sevkiyat bonusu (LGC) | Seviye |
|---|---|---|---|---|---|---|---|---|
| 1 | tr-45-manisa | izmir | 44 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-77-yalova | bursa | 66 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-33-mersin | adana | 70 | 2 | 3 | 9.300 | 2.350 | 2 |
| 1 | tr-53-rize | trabzon | 76 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-71-kirikkale | ankara | 76 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-29-gumushane | trabzon | 90 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-47-mardin | diyarbakir | 90 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-11-bilecik | bursa | 97 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-72-batman | diyarbakir | 100 | 2 | 3 | 9.300 | 2.350 | 2 |
| 1 | tr-09-aydin | izmir | 103 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-80-osmaniye | adana | 104 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-41-kocaeli | istanbul | 113 | 2 | 3 | 9.300 | 2.350 | 2 |
| 1 | tr-15-burdur | antalya | 115 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-18-cankiri | ankara | 132 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-28-giresun | trabzon | 133 | 4 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-32-isparta | antalya | 143 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-26-eskisehir | bursa | 146 | 2 | 3 | 9.300 | 2.350 | 2 |
| 1 | tr-23-elazig | diyarbakir | 148 | 3 | 2 | 6.200 | 1.550 | 2 |
| 1 | tr-59-tekirdag | istanbul | 148 | 3 | 2 | 6.200 | 1.550 | 2 |
| 2 | tr-10-balikesir | bursa | 151 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-69-bayburt | trabzon | 161 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-54-sakarya | istanbul | 164 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-43-kutahya | bursa | 167 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-51-nigde | adana | 179 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-52-ordu | trabzon | 182 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-63-sanliurfa | diyarbakir | 185 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-56-siirt | diyarbakir | 186 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-40-kirsehir | ankara | 188 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-14-bolu | ankara | 193 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-48-mugla | izmir | 208 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-08-artvin | trabzon | 215 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-66-yozgat | ankara | 215 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-62-tunceli | diyarbakir | 217 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-78-karabuk | ankara | 220 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-24-erzincan | trabzon | 224 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-46-kahramanmaras | adana | 224 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-31-hatay | adana | 225 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-13-bitlis | diyarbakir | 229 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-27-gaziantep | adana | 229 | 1 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-68-aksaray | ankara | 229 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-22-edirne | istanbul | 233 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-37-kastamonu | ankara | 234 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-81-duzce | ankara | 235 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-19-corum | ankara | 239 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-20-denizli | izmir | 239 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-42-konya | antalya | 239 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-44-malatya | diyarbakir | 255 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-39-kirklareli | istanbul | 257 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-50-nevsehir | adana | 259 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-64-usak | izmir | 259 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-03-afyonkarahisar | ankara | 269 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-73-sirnak | diyarbakir | 273 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-25-erzurum | trabzon | 278 | 2 | 5 | 15.500 | 3.900 | 4 |
| 2 | tr-17-canakkale | izmir | 286 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-79-kilis | adana | 287 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-70-karaman | adana | 288 | 3 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-12-bingol | diyarbakir | 289 | 4 | 4 | 12.400 | 3.100 | 4 |
| 2 | tr-02-adiyaman | diyarbakir | 294 | 3 | 4 | 12.400 | 3.100 | 4 |
| 3 | tr-74-bartin | ankara | 301 | 3 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-38-kayseri | adana | 311 | 2 | 7 | 21.700 | 5.450 | 6 |
| 3 | tr-75-ardahan | trabzon | 311 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-49-mus | diyarbakir | 312 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-05-amasya | ankara | 329 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-55-samsun | trabzon | 341 | 2 | 7 | 21.700 | 5.450 | 6 |
| 3 | tr-67-zonguldak | ankara | 344 | 3 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-65-van | diyarbakir | 382 | 2 | 7 | 21.700 | 5.450 | 6 |
| 3 | tr-58-sivas | trabzon | 393 | 3 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-36-kars | trabzon | 396 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-30-hakkari | diyarbakir | 407 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-57-sinop | ankara | 414 | 4 | 6 | 18.600 | 4.650 | 6 |
| 3 | tr-60-tokat | ankara | 440 | 3 | 6 | 18.600 | 4.650 | 6 |
| 4 | tr-04-agri | trabzon | 455 | 4 | 8 | 24.800 | 6.200 | 8 |
| 4 | tr-76-igdir | trabzon | 528 | 3 | 8 | 24.800 | 6.200 | 8 |

## Tır sayısıyla büyüyen iş listesi — `lc_dev_contract_v11` (25 Aralık 2026)

Sorun: tır sayısı ne olursa olsun 20 dakikada 5 iş vardı; ikinci tırdan sonrası çoğunlukla boş duruyordu. Kural: 5 iş + her ek tır için 2 iş, en çok 11. Ücret, süre ve gider kuralları v10 ile aynıdır; ek slotlar mevcut kademelerin ücretini kullanır.

| Tır | Tırların dolu olduğu süre, 5 iş | Yeni iş sayısı | Yeni dolu süre |
| --- | --- | --- | --- |
| 1 | %95 | 5 | %95 |
| 2 | %59 | 7 | %73 |
| 3 | %39 | 9 | %67 |
| 4 | %30 | 11 | %63 |

30 günlük simülasyon (az / ortalama / çok oynayan):

| Ölçü | v10 | v11 |
| --- | --- | --- |
| 2. tır, gün | 6 / 3 / 2 | 6 / 3 / 2 |
| 4. tır, gün | 17 / 8 / 5 | 15 / 7 / 4 |
| Son hafta tırların yolda olma payı | %40 / %32 / %49 | %81 / %62 / %79 |
| Oynanan saat başına LGC | 73.800 / 58.700 / 89.600 | 153.900 / 117.600 / 153.500 |
| 30. gün kasası | 537 bin / 1,96 M / 4,57 M | 926 bin / 3,04 M / 6,77 M |

Okuma: ilk günler değişmiyor, kazanç tır sayısı arttıkça artıyor; yani tır almak artık gerçekten işe yarıyor. Açık nokta: oyunun ilerisinde para birikiyor (v10'da da birikiyordu); yeni harcama yerleri fikir defterinde. Çok oynayan oyuncu teslimat puanı sınırına (150.000) 11. günde ulaşıyor.

## Yol anları — `road_moments_v1` ve `lc_dev_contract_v12` (26 Aralık 2026)

Kurallar ROAD_MOMENTS_CONTRACT'ta. Para, işin brüt ödemesinin payıdır (−%4 ile +%12), 10 LGC'ye yuvarlanır, en az 100 LGC. v12 yalnız olay politikasını değiştirir; ücret, süre ve gider v11 ile aynıdır.

30 günlük benzetim (20 şirket, hep para veren cevap):

| Günde teslimat | Günde an | Günde LGC | İş gelirine oranı | Günde XP |
| --- | --- | --- | --- | --- |
| 5 | 1,6 | 1.210 | %2,85 | 3,9 |
| 16 | 5,2 | 3.922 | %2,89 | 12,7 |
| 45 | 8,0 (sınır) | 6.031 | %1,58 | 19,4 |

Okuma: çok oynayanın payı günlük sınır yüzünden düşer; ekonomiye etkisi küçüktür. Teslimatların yaklaşık üçte birinde an çıkar (%32; çok oynayanda %18).

### `road_moments_v2` (27 Aralık 2026, v1'in yerini aldı)

Her cevabın bir bedeli var, türler sekize çıktı. Para, işin brüt ödemesinin payıdır (−%6 ile +%12). Aynı 30 günlük benzetim (20 şirket):

| Günde teslimat | Günde an | Hep ilk cevap (en çok para): iş gelirine oranı | Günde XP | Hep ikinci cevap: iş gelirine oranı | Günde XP |
| --- | --- | --- | --- | --- | --- |
| 5 | 1,6 | +%2,15 | 5,0 | −%0,25 | 1,8 |
| 16 | 5,2 | +%2,15 | 16,6 | −%0,28 | 5,7 |
| 45 | 8,0 (sınır) | +%1,16 | 26,0 | −%0,15 | 9,2 |

Okuma: ilk cevap para kazandırır ama anın başına ortalama 29 saniye geciktirir; ikinci cevap 13–14 saniye kazandırır, gelirden biraz alır. Hangisinin iyi olduğu oyuncunun acelesine bağlıdır.
