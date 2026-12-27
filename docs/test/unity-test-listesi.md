# Unity test listesi

Kullanıcının toplu Unity testi için tek liste. Her yeni özellik için kısa adım, beklenen sonuç ve dal eklenir. `main`'e birleştirme ancak bu liste test edilip "Tamam" denince yapılır.

Dallar üst üste kurulur: `integration/v2-day7` → `integration/v2-day8` → `integration/v2-day9` … En son dalı test etmek öncekilerin hepsini kapsar.

## Genel sıra (her test turunda)

1. Ana klasörde test edilecek dalı aç (en son `integration/v2-dayN`). Unity dosyaları yeniden yüklesin.
2. Console'u temizle (Clear). Derleme hatası olmamalı.
3. Menüleri bu sırayla çalıştır (Gün 8'den itibaren):
   1. **LogistiCore → Foundation → Setup** (çeviri tablolarına yeni anahtarlar girer)
   2. **LogistiCore → Map → Setup World Map**
   3. (Gün 12'den itibaren, isteğe bağlı) **LogistiCore → Facility → Build Low-Poly Models** (kendi modellerimizi üretir ve Facility kurulumunu kendisi çalıştırır; atlanırsa basit modeller kullanılır)
   4. **LogistiCore → Facility → Setup and Recreate Facility Scene** (sahne, malzemeler, model kiti ve efektler yeniden üretilir)
4. **Window → General → Test Runner → EditMode → Run All**. Hepsi geçmeli. Ardından **PlayMode → Run All** (`AppShellPlayModeTests`).
5. Emulatorsüz testler: `WorldMapVerticalSlice` sahnesini aç, Play.
6. Emulatorlu testler: emulator açıkken (yönetici açar) `WorldMapVerticalSlice` sahnesini aç, Play, **LogistiCore → Dev → Emulator Auth Test** ile giriş yap.
7. Görünüm kontrolleri için Game görünümünde sırayla 2868×1320, 1920×1080 ve 932×430 çözünürlüklerini seç.
8. Kurulum menüsünün değiştirdiği `Facility.unity` ve `Assets/Game/Facility/Generated/*` dosyalarını yönetici commit eder; `ProjectSettings.asset` içindeki cloud/org satırları commit edilmez.

## Emulator durumu (yönetici her yeniden kurulumda günceller)

Son kurulum: 12 Aralık 2026 (13:00 TSİ), `integration/v2-isler` koduyla (`beef5e5`). Test hesabı: Ankara (depo Ankara'da), kasa **3.142,89 LGC**, seviye 3 (XP 290), Şirket Puanı **1.394** (2026-W50), 1 depo işçisi, ek rampa R3 şantiyesi 13:03 TSİ'de biter (teslim alınmadı). Seed'deki iki teslimat tamamlandı, aktif operasyon yok.
Günlük (12 Aralık): 1. gün giriş ödülü alınabilir; görevler kolay **2/2**, orta **0/1**, zor **0/2**. Gün 00:00'da (UTC+3) değişir.
**Teklifler 20 dakikada sona erer** ve istemci LIVE_HOLD yüzünden yeni havuz açamaz. Unity testinden hemen önce yöneticiden yeni teklif iste ya da `backend/` içinde: `npm run build && FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers` (çıktının son satırı tekliflerin açık kalacağı saati yazar).

## Gün 7 — dal: `integration/v2-day7`

Sıra: önce yukarıdaki 1–4 (kurulum menüsü zorunlu: kapı/bariyer animasyonları, 8 kişilik çalışan havuzu ve yeni model ayrıntıları ancak böyle sahneye girer), sonra aşağıdakiler.

### 7a. Kurulum
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 7a.1 | Console'u temizle, **LogistiCore → Facility → Setup and Recreate Facility Scene** | Hata yok; `Facility.unity` yeniden üretilir | `integration/v2-day7` |
| 7a.2 | EditMode: özellikle `FacilityAnimatedPartsTests`, `FacilityModelKitTests`, `FacilitySceneSetupTests`, `FacilityYardAnimationTests`, `FacilityTruckYardTests`, `CompanyDailyTests`, `ClientDailyTests`, `CompanyScoreParserTests`, `DailyLayoutTests`, `AppShellTests` | Hepsi geçer | `integration/v2-day7` |

### 7b. Emulatorsüz Play (`WorldMapVerticalSlice` → Tesis sekmesi, sonra Şirket)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 7b.1 | Tesis sekmesi | 2 yürüyen çalışan (demo personel sayısı) | `integration/v2-day7` |
| 7b.2 | Bir tırın yanaşmasını izle | Rampa kapısı yanaşırken açılır, tır ayrılınca kapanır | `integration/v2-day7` |
| 7b.3 | Kapıya gelen tırı izle | Giriş/çıkış bariyeri tır gelince kalkar | `integration/v2-day7` |
| 7b.4 | Yanaşık tırı izle | Forklift paletleri tırla bina kapısı arasında taşır | `integration/v2-day7` |
| 7b.5 | Şirket sekmesi | Demo Şirket Puanı kutusu (toplam + bu hafta) ve "Haftalık sıralama yeni sezonla yakında dönüyor" notu (27 Aralık'a kadar "Ocak'ta") | `integration/v2-day7` |
| 7b.6 | Şirket → **Günlük** | 7 günlük giriş şeridi (bugün vurgulu), 3 görev (ilerleme çubuğu, ödül, teslim al), yeni güne kalan süre; reklam düğmesi yok | `integration/v2-day7` |

### 7c. Emulatorlu Play (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 7c.1 | Şirket sekmesi | Şirket Puanı toplam **856**, bu hafta **856** | `integration/v2-day7` |
| 7c.2 | Şirket → Günlük | 1. gün **1.000 LGC** teslim alınabilir | `integration/v2-day7` |
| 7c.3 | Günlük → görevler | Görevler güne göre değişir; bu günün değerleri aşağıdaki "Emulator durumu" bölümünde (9 Aralık'ta: kolay **1/3**, orta **1/1 hazır**, zor **0/1**) | `integration/v2-day7` |
| 7c.4 | Giriş ödülü veya görev için Teslim al | "Canlı komutlar kapalı (test modu)" mesajı (LIVE_HOLD) | `integration/v2-day7` |
| 7c.5 | Sözleşmeler → Geçmiş → Ankara→Bursa → Sonucu gör | Sonuç kartında **Puan +490** | `integration/v2-day7` |
| 7c.6 | Tesis sekmesi | **1** yürüyen çalışan (1 depo işçisi işe alınmış) | `integration/v2-day7` |
| 7c.7 | Tesis sekmesi → 3. rampa yeri | **R3** şantiyesi "teslim almaya hazır"; R3 göstergesi yok, sol üst özet "Rampalar · 2", tırlar 3. yeri kullanmaz | `integration/v2-day7` |
| 7c.8 | Günlük ve Şirket ekranları, üç çözünürlükte | Taşma ve üst üste binme yok | `integration/v2-day7` |

## Gün 8 — dal: `integration/v2-day8` (Gün 7'yi de içerir)

Sıra: Genel sıra 1–4 (üç kurulum menüsü dahil), sonra aşağıdakiler. Emulatorsüz adımlar `WorldMapVerticalSlice` sahnesinde.

### 8a. Kurulum ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 8a.1 | **LogistiCore → Facility → Setup and Recreate Facility Scene** | Hata yok; `Assets/Game/Facility/Models/FacilityModelKit.asset` ve `Models/Default/` altında 10 prefab oluşur | `integration/v2-day8` |
| 8a.2 | `FacilityModelKit.asset`'i seç | Inspector'da 10 slot, her biri kendi `Default/<Slot>` prefabıyla dolu | `integration/v2-day8` |
| 8a.3 | EditMode: `FacilityModelSlotTests`, `FacilityMotionPolishTests`, `FacilityModelKitTests`, `FacilitySceneSetupTests`, `FacilityAnimatedPartsTests`, `FacilityYardAnimationTests`, `FacilityYardTrafficTests`, `FacilityTruckYardTests`, `Day8IntegrationTests`, `AppTutorialTests`, `RewardMomentTests`, `CompanyPazarTests`, `Day8KeysTests`, `FacilityShellTests`, `FacilityHudTests`, `FacilityBuildPanelTests`, `AppShellTests`, `AppChromeTests`, `MapManagementPanelTests`, `CompanyDailyTests`, `ClientApiFoundationTests` | Hepsi geçer (`PerFrameAnimation_DoesNotAllocate` dahil) | `integration/v2-day8` |

### 8b. Tesis görünümü ve animasyon (emulatorsüz, Tesis sekmesi)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 8b.1 | Tesis sekmesi | Önceki görünüm + her rampa kapısının solunda küçük bir konveyör bant | `integration/v2-day8` |
| 8b.2 | Bir tırın yanaşıp ayrılmasını izle | Kapı tır gelmeden biraz önce açılmaya başlar, tır durduğunda tam açıktır, tır ayrılınca yumuşakça kapanır; kapı açıkken bant ve silindirler döner | `integration/v2-day8` |
| 8b.3 | Hareket eden tırları izle | Tekerler döner, ön tekerler virajda döner, frenlemede kabin hafifçe öne eğilir; tırlar iç içe geçmez | `integration/v2-day8` |
| 8b.4 | Dorsedeki forklifti izle | Palet yumuşakça iner, taşırken direk geriye yatık, palet dorsede kalır, boş çatal geri döner | `integration/v2-day8` |
| 8b.5 | Yürüyen çalışanlar | Hafif sekme, yana salınım ve öne eğilme | `integration/v2-day8` |
| 8b.6 | (İsteğe bağlı) `FacilityModelKit.asset`'te `Forklift` slotuna herhangi bir prefab/FBX sürükle, Play | Forkliftler yeni modelle aynı boyutta görünür, çatal ve palet animasyonu sürer. Sonra slotu temizle ve Facility Setup menüsünü yeniden çalıştır | `integration/v2-day8` |

### 8c. Rehber, Pazar, ödül ekranları (emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 8c.1 | **LogistiCore → UI → Reset Game Guide**, sonra `WorldMapVerticalSlice` → Play | Rehber açılır: "1 / 5", Harita sekmesi vurgulu; İleri ile Sözleşmeler → Tesis → Filo → Şirket; son düğme kapatır; sonraki Play'de tekrar çıkmaz | `integration/v2-day8` |
| 8c.2 | Rehber açıkken Game görünümü boyutunu değiştir (1920×1080 → 2868×1320) | Alt menü rehberin altında sönük ve dokunulamaz kalır; rehber kartı onun üstüne yeniden yerleşir | `integration/v2-day8` |
| 8c.3 | Rehberi bitir, Tesis'e geç, kamerayı sürükle, İnşa panelini aç | Görünmez bir katman dokunuşu engellemez; göstergeler, panel ve animasyonlar eskisi gibi | `integration/v2-day8` |
| 8c.4 | Ayarlar (dişli) → "Oyun rehberi" | Ayarlar kapanır, rehber 1. adımdan başlar | `integration/v2-day8` |
| 8c.5 | Şirket → **Pazar** düğmesi | Kilit ikonu ve "Yakında" etiketi; dokununca Mart notu alt menünün üstünde ~3 sn görünür; hiçbir ekran açılmaz. Eski depo ticareti ekranı hiçbir yerde açılmaz | `integration/v2-day8` |
| 8c.6 | Play'deyken **LogistiCore → UI → Demo Reward Popup (Play Mode)**, sonra **Demo Level-Up Screen (Play Mode)** | Ödül kartı "+1.500 LGC", "+40 XP" ve "Demo" etiketiyle açılır; seviye ekranı "Seviye 3" ve ek rampa kilidinin açıldığını gösterir; dokununca geçer/kapanır; reklam düğmesi yok | `integration/v2-day8` |
| 8c.7 | Tesis'teyken Demo Level-Up Screen | Ekran HUD ve İnşa panelinin üstünde; kamera sürükleme duraklar; kapanınca Tesis tekrar tepki verir | `integration/v2-day8` |
| 8c.8 | Ayarlardan dili tr ve de yap, 8c.5 ve 8c.6'yı tekrarla; üç çözünürlükte bak | "Pazar / Yakında", "Marktplatz / Demnächst" ve ödül metinleri çevrili; kesilme yok | `integration/v2-day8` |

### 8d. Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 8d.1 | Şirket → Günlük → Teslim al | "Canlı komutlar kapalı (test modu)"; ödül ekranı açılmaz (LIVE_HOLD) | `integration/v2-day8` |
| 8d.2 | Tesis sekmesi | Görseller 8b ile aynı; rampalar kitten gelen kapı ve konveyörle | `integration/v2-day8` |
| 8d.3 | Backend değişikliği (komut hız sınırı) Unity'de görünmez; komutlar yine "Canlı komutlar kapalı (test modu)" | Değişiklik yok | `integration/v2-day8` |

## Gün 9 — dal: `integration/v2-day9` (Gün 7 ve 8'i de içerir)

Sıra: Genel sıra 1–4 (üç kurulum menüsü dahil), sonra aşağıdakiler.

### 9a. Kurulum ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 9a.1 | Kurulum menülerinden sonra Ops tablosu | `errors.command_rate_limited` ve `errors.read_rate_limited` en/tr/de mevcut | `integration/v2-day9` |
| 9a.2 | **LogistiCore → Facility → Setup and Recreate Facility Scene** | Hata yok; `Facility.unity` içinde `Site/Ground` nesnesinde MeshCollider yok | `integration/v2-day9` |
| 9a.3 | EditMode: `FacilityPerformanceTests` (4), `AnalyticsEventsTests`, `ReadRateLimitTests`, `BackendErrorCopyTests`, `FacilityMotionPolishTests`, `FacilityAnimatedPartsTests`, `FacilityBuildTests`, `FacilitySceneSetupTests`, `FacilityTruckYardTests`, `FacilityHudTests`, `FacilityBuildPanelTests`, `CompanyDailyTests`, `AppTutorialTests`, `RewardMomentTests`, `MapTransportMenuTests`, `MapOperationHudTests`, `ClientProtocol*` | Hepsi geçer | `integration/v2-day9` |
| 9a.4 | EditMode: `MapJobsPanelTests`, `MapRegionFrameTests` | Geçmeli. Ajanların test çalıştırıcısında `TryApplyTrusted_DropsMissingSelectionAndKeepsCategory` ve `FocusFrames_KeepMainlandCoastlinesInTheMapHole` kalıyordu (eski, muhtemelen ortam kaynaklı); kırmızıysa bildir | `integration/v2-day9` |

### 9b. Analytics (paketsiz, yalnız Console'a debug satırı; emulatorsüz `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 9b.1 | Play | Console'da `[LogistiCore] [Analytics] session_start {first_session=…}`; ikinci Play'den itibaren `session_return {days_since_last=…}` | `integration/v2-day9` |
| 9b.2 | Alt sekmeler: Sözleşmeler → Filo → Şirket | Her dokunuşta bir `screen_view {screen_name=…}` satırı; hata yok | `integration/v2-day9` |
| 9b.3 | Ayarlar → Oyun rehberi, İleri ×2, Atla | 1–3 için `tutorial_step` satırları (`replay=1`), sonra `tutorial_skip {step=3…}` | `integration/v2-day9` |
| 9b.4 | Şirket → Günlük (demo) | `daily_open {demo=1, streak_day=…}`; teslim al "Canlı komutlar kapalı (test modu)" | `integration/v2-day9` |
| 9b.5 | Tesis → İnşa → bir kart → geçerli yere Yerleştir (demo) | Tek bir `build_place_intent {structure_type=…, demo=1}` satırı (her karede değil); göstergeler kapıların üstünde | `integration/v2-day9` |

### 9c. Performans (emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 9c.1 | Tesis sekmesi; kapılar, bariyerler, inşa ve teslim alma (demo) | Davranış 8. gündeki gibi; zemine dokunma/sürükleme çalışır | `integration/v2-day9` |
| 9c.2 | Tesis 10 sn boşta, Profiler açık (Window → Analysis → Profiler) | PlayerLoop'ta GC Alloc karede 0 B | `integration/v2-day9` |
| 9c.3 | Bir harita paneli (ör. Sözleşmeler) açık bırak, Profiler'da UI/Canvas | Karede Canvas yeniden sıralama veya GC alloc yok; HUD boyutları aynı | `integration/v2-day9` |
| 9c.4 | (İsteğe bağlı, cihazda) `docs/design/performans-butcesi.md` kontrol listesi | CPU/GPU ms, GC, batch ve SetPass değerlerini belgenin sonuna yaz | `integration/v2-day9` |

### 9d. Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 9d.1 | Harita, Şirket, Günlük ekranları | Okumalar eskisi gibi çalışır (Emulator durumu bölümündeki değerler); komutlar "Canlı komutlar kapalı (test modu)" | `integration/v2-day9` |
| 9d.2 | Bir ekranda yenilemeye normal hızda birkaç kez bas | Yeni hata yok (okuma sınırı dakikada 120, normal kullanımın çok üstünde) | `integration/v2-day9` |

## Gün 11 — dal: `integration/v2-day11` (Gün 7–9 + arkadaşın `feature/v2-day10-fixes` dalı)

Not: Bu dalda Apple/Google ile giriş kodu **yok**. Dal, 10 Aralık canlı geçiş kararlarını, Firebase Analytics paketini (gönderim kapalı), yüzde/para biçimi düzeltmelerini ve test düzeltmelerini getiriyor. Giriş akışı 15 Aralık'ta (canlı geçiş) yapılınca adımları buraya eklenecek.

Sıra: Dalı aç → Unity **Firebase Analytics 13.17.0** paketini içe aktarır (Package Manager'da görünmeli; EDM4U çözümleme isteyebilir: **Assets → External Dependency Manager → iOS Resolver / Android Resolver → Resolve**) → Console'u temizle → Genel sıra 3–4 (üç kurulum menüsü, testler) → aşağıdakiler.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 11.1 | Dalı açınca Package Manager | `Google Analytics` (com.google.firebase.analytics) 13.17.0 kurulu; Console'da derleme hatası yok | `integration/v2-day11` |
| 11.2 | EditMode: `FirebaseAnalyticsUploadTests` (6), `LocalizedFormattingTests`, `RewardMomentTests`, `EditModeLocaleSetUp` kullanan testler, `MapCountryLabelTests`, `MapWaterLabelTests`, `MapJobsPanelTests`, `MapRegionFrameTests`, `MapWarehousePanelTests`, `FacilityTruckYardTests`, `FacilityHudTests`, `ShellTopBarTests`, `AppShellTests` | Hepsi geçer (arkadaşın dalı daha önce kalan EditMode testlerini düzeltti) | `integration/v2-day11` |
| 11.3 | `WorldMapVerticalSlice` → Play (emulatorsüz) | Console'da `[Analytics] session_start` debug satırı; Firebase'e gönderim yok (`AnalyticsUpload.Enabled` kapalı); ağ hatası yok | `integration/v2-day11` |
| 11.4 | Play'deyken **LogistiCore → UI → Demo Reward Popup (Play Mode)** | Tutarlar küsuratsız: "+1.500 LGC" | `integration/v2-day11` |
| 11.5 | Tesis sekmesi, dil tr / en / de | Rampa göstergesi yüzdeleri her dilin biçiminde: tr "%78", en "78%", de "78 %" | `integration/v2-day11` |
| 11.6 | Uzun metinli etiketler (bölge seçici, sonuç kartı), 932×430 | Metin ölçülerek "…" ile kesilir, taşma yok | `integration/v2-day11` |
| 11.7 | Tesis'te tırlar | Yeni tırlar bahçe adımına göre gelir; rampa değişince ani sıçrama yok; iç içe geçme yok | `integration/v2-day11` |
| 11.8 | **LogistiCore → Facility → Setup and Recreate Facility Scene** sonrası | Statik süsler birleştirilmiş; `FacilityPerformanceTests` geçer (renderer bütçesi içinde) | `integration/v2-day11` |
| 11.9 | Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**) | Okumalar eskisi gibi; komutlar "Canlı komutlar kapalı (test modu)" | `integration/v2-day11` |

## Gün 12 — sim dalı: `feature/v2-day12-models-trucks` (modeller, tır mafsalı, kamera)

Sıra: Dalı aç → Unity **ProBuilder 6.1.2** paketini içe aktarır → Console'u temizle → aşağıdakiler.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 12s.1 | Package Manager | `ProBuilder` 6.1.2 kurulu, derleme hatası yok | `feature/v2-day12-models-trucks` |
| 12s.2 | **LogistiCore → Facility → Setup and Recreate Facility Scene** (modeller üretilmeden) | Sahne primitive varsayılanlarla eskisi gibi kurulur | `feature/v2-day12-models-trucks` |
| 12s.3 | **LogistiCore → Facility → Build Low-Poly Models** | Console: "Facility low-poly models written: 6 of 6"; `Assets/Game/Facility/Models/` altında 6 prefab; Facility sahnesi yeni modellerle açılır | `feature/v2-day12-models-trucks` |
| 12s.4 | Facility sahnesi → Play | Kamera hafif geniş başlar, ~1 sn'de kadraja süzülür; tırlar yumuşak kalkıp durur, rampaya geri manevrada kabin dorseden ayrı döner, yanaşınca düzelir; iç içe geçme yok, aynı anda tek yanaşma | `feature/v2-day12-models-trucks` |
| 12s.5 | Fare tekerleği / pinch, sürükleyip bırak | Zoom yumuşak; bırakınca kayıp yavaşça durur, sınır dışına çıkmaz; dokununca durur | `feature/v2-day12-models-trucks` |
| 12s.6 | Forklift, kapı, çalışanlar | Tekerlekler döner, kalkışta gövde eğilir, sürerken tepe lambası yanıp söner; kapı kapanınca hafif seker; çalışanlar köşede yumuşak döner, kol/bacak sallar | `feature/v2-day12-models-trucks` |
| 12s.7 | EditMode: `FacilityArticulationTests`, `FacilityCameraFeelTests`, `FacilityCameraEasingTests`, `FacilityModelMotionTests`, `FacilityModelBlueprintTests`, `FacilityModelBuilderTests`, `FacilityYardTrafficTests`, `FacilityModelKitTests`, `FacilitySceneSetupTests`, `FacilityCameraRigTests`, `FacilityPerformanceTests` | Hepsi geçer | `feature/v2-day12-models-trucks` |
| 12s.8 | Profiler, Tesis 10 sn boşta | GC Alloc karede 0 B; renderer/üçgen bütçesi içinde | `feature/v2-day12-models-trucks` |


## Gün 12 — Canlı tesis — dal: `integration/v2-day12` (Gün 7–11'i de içerir)

Sıra: Dalı aç → Unity **ProBuilder 6.1.2** paketini içe aktarır (`packages-lock.json`'ı Unity günceller, yönetici commit eder) → Console'u temizle → **Foundation Setup** → **Map Setup World Map** → **Facility → Build Low-Poly Models** → **Facility → Setup and Recreate Facility Scene** → testler → aşağıdakiler.

### 12a. Kurulum ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 12a.1 | Dalı aç | Package Manager'da ProBuilder 6.1.2; derleme hatası yok | `integration/v2-day12` |
| 12a.2 | **Map → Setup World Map** sonrası haritayı aç | Harita eskisi gibi (2D renderer, post-processing ve sis yok); `Company` sahnesi de aynı | `integration/v2-day12` |
| 12a.3 | **Facility → Build Low-Poly Models** | Console: "Facility low-poly models written: 6 of 6…"; `Assets/Game/Facility/Models/` altında 6 prefab (WarehouseBase, Wing, RampDoor, TruckCab, Trailer, Forklift); Facility sahnesi yeni modellerle açılır | `integration/v2-day12` |
| 12a.4 | **Facility → Setup and Recreate Facility Scene** | `Site/Effects` (Exhaust, Dust, DockGlow, FacilityPostVolume) oluşur; `Assets/Game/Facility/Effects/Generated/` dolar; süs tırlar diğer firmaların renklerini korur | `integration/v2-day12` |
| 12a.5 | (İsteğe bağlı) Bir slotun prefabını sil (`Models/<Slot>.prefab`), 12a.4'ü tekrarla | O slot basit modele döner | `integration/v2-day12` |
| 12a.6 | EditMode: `FacilityArticulationTests`, `FacilityCameraFeelTests`, `FacilityCameraEasingTests`, `FacilityCameraRigTests`, `FacilityModelMotionTests`, `FacilityModelBlueprintTests`, `FacilityModelBuilderTests`, `FacilityModelKitTests`, `FacilityYardTrafficTests`, `FacilityTruckYardTests`, `FacilityEffectsTests`, `FacilityEffectsSetupTests` (`GeneratedFacilityScene_HasTheEffectsWhenTheHookIsInstalled` artık atlanmaz), `FacilityEffectsSettingsTests`, `AppSettingsEffectsTests`, `AppSettingsPanelTests`, `AppTutorialTests`, `FacilityPerformanceTests` | Hepsi geçer | `integration/v2-day12` |

### 12b. Görsel (Facility sahnesi → Play, emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 12b.1 | Sahne görünümü | Yeni depo, kanatlar, rampa kapıları, tırlar ve forklift; sıcak güneş ışığı ve yumuşak gölgeler (bina, rampa, tır, forklift); ağaç, çit, palet ve çalışanlar gölge düşürmez; uzak kenarda hafif sis | `integration/v2-day12` |
| 12b.2 | Play | Kamera ~1 sn'de yumuşakça yerine kayar | `integration/v2-day12` |
| 12b.3 | Tırları izle | Yumuşak kalkış ve duruş; rampaya geri manevrada çekici dorseden ayrı döner, yanaşınca düzelir; tırlar iç içe geçmez; aynı anda tek tır yanaşır; çıkışta düzgün ayrılır | `integration/v2-day12` |
| 12b.4 | Egzoz ve toz | Kabin bacasından gri duman (kalkışta yoğun, rölantide ince), dönen kabini izler; kalkış, frenleme ve virajda tekerlerde toz; forklift arkasında toz; ekran dışındaki araçlardan efekt yok | `integration/v2-day12` |
| 12b.5 | Rampa ışığı | Kapı açıkken amber dock ışığı parlar, kapalıyken söner | `integration/v2-day12` |
| 12b.6 | Fare tekerleği / trackpad ile yakınlaş, sürükleyip bırak | Yakınlaşma yumuşak ve imleç altında kalır; bırakınca kamera kayarak sınırlar içinde durur; dokununca hemen durur | `integration/v2-day12` |
| 12b.7 | Forklift, kapı, çalışanlar | Forklift tekerleri döner, frenlemede gövde eğilir, paletle direk geriye yatar, sürüşte tepe lambası yanıp söner; kapı kapanınca hafif sekme; çalışanlar köşelerde yumuşak döner, kol ve bacak sallar | `integration/v2-day12` |

### 12c. Efekt kalitesi (Ayarlar)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 12c.1 | Dişli → Ayarlar | Yeni satır "Efekt kalitesi" (eski cihazda Düşük, çoğu telefonda Orta, güçlü cihazda Yüksek); dil satırları ve Oyun rehberi aynı boyutta | `integration/v2-day12` |
| 12c.2 | Tesis açıkken satıra art arda dokun | Düşük → Orta → Yüksek → Düşük; ~0,5 sn içinde: Düşük = parçacık yok, gölge yok, renk ayarı yok, forklift/çalışan ayrıntı hareketleri durur (tırlar ve kamera yine yumuşak); Orta = yarı parçacık, sert gölge; Yüksek = tam efekt, yumuşak gölge | `integration/v2-day12` |
| 12c.3 | Dili Türkçe / Deutsch yap | "Efekt kalitesi" Düşük/Orta/Yüksek; "Effektqualität" Niedrig/Mittel/Hoch; metin sığar | `integration/v2-day12` |
| 12c.4 | Play'i yeniden başlat | Seçilen seviye korunur | `integration/v2-day12` |

### 12d. Uygulama içinde ve emulatorlu
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 12d.1 | `WorldMapVerticalSlice` → Play → Tesis sekmesi (emulatorsüz) | 12b–12c ile aynı; HUD boyutları değişmez | `integration/v2-day12` |
| 12d.2 | Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**) → Tesis | Aynı efektler; okumalar eskisi gibi; komutlar "Canlı komutlar kapalı (test modu)" | `integration/v2-day12` |
| 12d.3 | Profiler, Tesis 10 sn boşta, Yüksek | Karede 0 B GC Alloc; renderer, gölge düşüren nesne ve üçgen sayısı `docs/design/performans-butcesi.md` bütçesinde; parçacıklar 3 draw call | `integration/v2-day12` |

## Gün 13 — Ödül anları ve arayüz hissi — dal: `integration/v2-day13` (Gün 7–12'yi de içerir)

Sıra: Dalı aç (34 ses dosyası içe aktarılır) → Console'u temizle → **Foundation Setup** → **Map Setup World Map** → **Facility → Build Low-Poly Models** → **Facility → Setup and Recreate Facility Scene** → testler → aşağıdakiler.

### 13a. Kurulum ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13a.1 | Dalı aç | Derleme hatası yok; `Assets/Game/Audio/**` içe aktarılır, "meta file has no corresponding asset" veya GUID çakışması uyarısı yok | `integration/v2-day13` |
| 13a.2 | **Facility → Build Low-Poly Models** | Console "… written: 13 of 13"; `Models/` altında ek olarak `Pallet`, `CurtainTrailer`, `Van`, `TreeRound`, `TreeConifer`, `TreePoplar`, `Booth` | `integration/v2-day13` |
| 13a.3 | **Facility → Setup and Recreate Facility Scene** | Otoparkta iki tır, tek perdeli dorse, perdeli dorseli tır ve sarı bir van (her firma kendi renginde); ahşap paletler; üç tür ağaç; yeni kulübe | `integration/v2-day13` |
| 13a.4 | EditMode: `FacilityCommandFailuresTests`, `FacilityAppearEffectTests`, `FacilityEffectsTests`, `FacilityEffectsSetupTests`, `RewardFeelTests`, `UiFeelTests`, `MapRouteTests`, `RewardMomentTests`, `AnalyticsEventsTests`, `Day8IntegrationTests`, `MapTopHudTests`, `ShellTopBarTests`, `FacilityModelBlueprintTests`, `FacilityModelBuilderTests`, `FacilityModelKitTests`, `FacilityModelSlotTests`, `FacilitySceneSetupTests`, `FacilityYardDecorTests`, `FacilityYardTrafficTests`; PlayMode tam takım | Hepsi geçer | `integration/v2-day13` |

### 13b. İnşaatın belirmesi (Facility sahnesi → Play, emulatorsüz, Efekt kalitesi Yüksek)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13b.1 | İnşa → Ek rampa → onayla, 3 dk bekle, Teslim al | İskele yere iner, rampa ve kanat hafif taşmayla yükselir, toz ve parıltılı bir flaş çıkar; **ayrıca** "inşaat tamamlandı" kartı XP ile çıkar; ikisi de **bir kez** | `integration/v2-day13` |
| 13b.2 | Kartı kapat; Play'i durdurup yeniden başlat | Rampa doğrudan yapılmış görünür; efekt ve kart tekrar çıkmaz | `integration/v2-day13` |
| 13b.3 | Efekt kalitesi Düşük; sonraki rampayı veya soğuk odayı inşa edip teslim al | Şantiye → bina anında değişir, toz/flaş yok; kart çıkar ama konfeti, uçan para veya sayaç yok | `integration/v2-day13` |
| 13b.4 | Efekt kalitesi Orta; inşa edip teslim al | Aynı animasyon, daha az toz ve parıltı; yarı konfeti | `integration/v2-day13` |
| 13b.5 | Profiler, 13b.1 sırasında | Bina yükselirken ve kart animasyonunda karede 0 B GC | `integration/v2-day13` |

### 13c. Arayüz hissi ve ödül anları (`WorldMapVerticalSlice` → Play, emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13c.1 | Play | Harita koyu kabuk renginden kısa bir geçişle açılır | `integration/v2-day13` |
| 13c.2 | Üst bar veya alt menüde herhangi bir düğmeye bas, basılı tut, bırak | Düğme hafifçe küçülür ve koyulaşır, sonra aynı boyuta yaylanarak döner | `integration/v2-day13` |
| 13c.3 | Alt menü → Şirket, sonra → Tesis; Şirket'te Günlük, Tesis'te Personel | Her ekran kabuk renginden belirir (~0,2 sn); paneller de belirerek açılır | `integration/v2-day13` |
| 13c.4 | Harita → Sözleşmeler, panel menüsünde Filo / Depolar / Teslimatlar | Her sekmenin içeriği ~0,2 sn'de belirir | `integration/v2-day13` |
| 13c.5 | **LogistiCore → UI → Demo Reward Popup (Play Mode)**, dokunup topla | Kart kapanır, altın paralar ve kupa işaretleri eğri yollarla LGC kutusuna ve seviye rozetine uçar; inince kutu nabız gibi atar (oturum yok, sayı değişmez) | `integration/v2-day13` |
| 13c.6 | **LogistiCore → UI → Demo Level-Up Screen (Play Mode)** (harita, Şirket veya Tesis) | Rozetin arkasından konfeti yükselir, rozet hafif taşmayla belirir, kilit açılan satır belirir; patlama sırasında dokunmak hemen bitirir | `integration/v2-day13` |
| 13c.7 | Efekt kalitesi Orta, sonra Düşük; 13c.5–13c.6'yı tekrarla | Orta: yarı konfeti; Düşük: konfeti ve uçan para yok, her şey anında; ekran ve panel geçişleri sert kesme; düğme basışı yalnız renk | `integration/v2-day13` |

### 13d. Haritada rotalar
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13d.1 | Play'de **LogistiCore → UI → Demo Route Lines (Play Mode)** | Dört çizgi ~1,2 sn'de başlangıçtan çizilir, ucunda araç ikonu: turuncu düz karayolu Ankara→İstanbul (tır), mor traversli demiryolu Ankara→İzmir (tren), açık mavi kesik denizyolu, pembe noktalı yay havayolu | `integration/v2-day13` |
| 13d.2 | **LogistiCore → UI → Clear Demo Route Lines (Play Mode)** | Demo çizgileri kaybolur | `integration/v2-day13` |
| 13d.3 | Efekt kalitesi Düşük, 13d.1'i tekrarla | Çizgiler bir anda tam görünür, araçlar yolun ortasında durur | `integration/v2-day13` |

### 13e. Ses dosyaları (yalnız içe aktarma; oyunda çalınmaları 14 Aralık'ta)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13e.1 | `Assets/Game/Audio/Sfx/sfx_pallet_drop_01` seç | Inspector: Force To Mono ✓, Decompress On Load, Vorbis, Quality 50, Preload ✓ | `integration/v2-day13` |
| 13e.2 | `Audio/Music/music_calm_01` ve `Audio/Ambience/amb_warehouse_gen_loop_01` | Streaming, Vorbis 40; müzik stereo, ortam sesi mono 6 sn | `integration/v2-day13` |
| 13e.3 | `*_loop_*` dosyalarını Inspector önizlemesinde döngüyle çal (motor, forklift, geri vites uyarısı, hava tıslaması, ortam, müzik) | Döngü noktasında tık veya boşluk yok | `integration/v2-day13` |
| 13e.4 | Kısa sesleri dinle: `sfx_air_brake_gen_01`, `sfx_coins_01/02`, `sfx_counter_tick_01…03`, `sfx_pallet_drop_01…05`, `sfx_metal_clank_01…03`, `Ui/` tıklama ve panel sesleri | Kısa ve temiz; her birini yer tutucu olarak tut veya reddet. `*_gen_*` dosyaları bizim ürettiğimiz seslerdir | `integration/v2-day13` |
| 13e.5 | `ui_levelup_jingle_01…03` dinle | Seviye kutlaması için birini seç ve yöneticiye söyle | `integration/v2-day13` |

### 13f. Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 13f.1 | Tesis sekmesi | Okumalar çalışır; sunucuda zaten teslim alınmış yapılar efektsiz görünür; Teslim al "Canlı komutlar kapalı (test modu)" (kart ve efekt yok) | `integration/v2-day13` |
| 13f.2 | Not | Gerçek teslimat/günlük ödülde para uçuşu ve sayacın sunucu değerinde durması LIVE_HOLD açılınca (15–18 Aralık) test edilecek | `integration/v2-day13` |

## Gün 14 — Ses ve vitrin — dal: `integration/v2-day14` (Gün 7–13'ü de içerir)

Sıra: Dalı aç → Console'u temizle → **Foundation Setup** (7 yeni `shell.settings.*` anahtarı) → **Map Setup World Map** → **Facility → Build Low-Poly Models** → **Facility → Setup and Recreate Facility Scene** (`Site/Audio` oluşur) → testler → aşağıdakiler. Sesleri duymak için bilgisayarın sesini aç.

### 14a. Kurulum ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14a.1 | Dalı aç | Derleme hatası yok; `Assets/Game/UI/Audio/Resources/UiSoundBank` seçilince tıklama, panel, sekme, para, sayaç ve Level Up Jingle (`ui_levelup_jingle_01`) alanları dolu. Banka içe aktarılamazsa: Create → LogistiCore → UI Sound Bank ile aynı yere `UiSoundBank` adıyla oluştur | `integration/v2-day14` |
| 14a.2 | **Facility → Setup and Recreate Facility Scene** | `Site/Audio` altında `FacilityAudio`; motor, geri vites uyarısı, forklift, ortam, havalı fren, 5 palet ve 3 metal sesi ve kamera alanları dolu | `integration/v2-day14` |
| 14a.3 | EditMode: `FacilityAudioMixTests`, `FacilityAudioTests`, `FacilityAudioSetupTests`, `AudioPreferencesTests`, `UiSoundTests`, `AppSettingsAudioTests`, `AppSettingsEffectsTests`, `AppSettingsPanelTests`, `AppTutorialTests`, `UiIconsTests`, `UiFeelTests`, `RewardFeelTests` (veya tam takım) | Hepsi geçer | `integration/v2-day14` |

### 14b. Arayüz sesleri ve müzik (`WorldMapVerticalSlice` → Play, emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14b.1 | Play | Sakin müzik ~0,6 sn'de yükselerek başlar; Console hatası yok | `integration/v2-day14` |
| 14b.2 | Üst bar, alt menü ve harita paneli düğmelerine bas | Kısa tıklama; dişli Ayarlar'ı tek bir panel sesiyle açar (çift ses yok); X tek "geri" sesi; karanlık arka plana dokunmak panel kapanma sesi | `integration/v2-day14` |
| 14b.3 | Harita → Tesis → Şirket → Harita | Her ekranda sekme sesi; müzik baştan başlamaz, kaldığı yerden devam eder; Tesis'te biraz daha yüksek | `integration/v2-day14` |
| 14b.4 | **LogistiCore → UI → Demo Reward Popup** ve **Demo Level-Up Screen** (Play Mode) | Kart sesi, paralar inince para sesi, sayaçta tıkırtı; seviye müziğinde arka plan müziği belirgin kısılır, bitince ~0,6 sn sonra geri gelir | `integration/v2-day14` |
| 14b.5 | Seviye müziğini değiştir: `UiSoundBank` → Level Up Jingle alanına `ui_levelup_jingle_02` sürükle, 14b.4'ü tekrarla | Yeni müzik çalar. (`UiSoundTests.ShippedBank_…` bilerek kırılır; seçimi yöneticiye söyle, varsayılan güncellenir) | `integration/v2-day14` |

### 14c. Ayarlar: Ses ve titreşim
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14c.1 | Dişli → Ayarlar; Game view 2868×1320, 1920×1080, 932×430 | Sol sütun aynı (Dil, Oyun rehberi, Efekt kalitesi); sağda "Ses": Müzik %75, Ses efektleri %100, Titreşim Açık; tüm satırlar aynı yükseklikte, kart aynı boyutta | `integration/v2-day14` |
| 14c.2 | Müzik satırına art arda dokun | %100 → Kapalı → %25 → %50 → %75; müzik hemen uyar; Kapalı'da sessiz, geri açınca kaldığı yerden | `integration/v2-day14` |
| 14c.3 | Ses efektleri → Kapalı, sonra düğmelere bas | Hiç arayüz sesi yok; %100'e dönünce sesler geri gelir | `integration/v2-day14` |
| 14c.4 | Dili Türkçe / Deutsch yap | "Ses / Müzik / Ses efektleri / Titreşim", `%75`, `Kapalı`, `Açık`; Almanca "Ton / Musik / Soundeffekte / Vibration", `75 %`, `Aus`, `An`; metin sığar | `integration/v2-day14` |
| 14c.5 | Play'i durdurup yeniden başlat | Müzik, Ses efektleri ve Titreşim seçimleri korunur | `integration/v2-day14` |

### 14d. Tesis sesleri (Tesis sekmesi, emulatorsüz; varsayılan müzik %75, efekt %100)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14d.1 | Tesis'i aç | Depo ortam sesi yükselerek gelir, müziğin altında kalır; rölantideki motorlar müziğin altında, geçen bir tır yaklaşık müzik kadar | `integration/v2-day14` |
| 14d.2 | Rampaya geri manevra yapan bir tırı izle | Geri vites uyarısı yalnız geri giderken; yanaşınca susar | `integration/v2-day14` |
| 14d.3 | Tır yanaşınca ve kapıda/kuyrukta durunca | Her duruşta bir kez havalı fren; beklerken tekrar etmez; ileri-geri dönüşün ortasında çıkmaz | `integration/v2-day14` |
| 14d.4 | Forklift yüklemesi ve rampa kapısı | Forklift giderken motor uğultusu, durunca söner; her palet bırakışta ahşap sesi; kapı en üste ve yere değince hafif metal sesi | `integration/v2-day14` |
| 14d.5 | Hareketli bir yeri ekranın sağına/soluna, sonra ekran dışına kaydır; uzaklaş | Ses ekran tarafına göre sağa/sola gider, kenarda azalır, ekran dışında susar; uzakta her şey biraz kısılır, ortam sesi biraz artar | `integration/v2-day14` |
| 14d.6 | 4 rampa dolu (veya tam demo döngüsü) | Ses karmaşası yok: en fazla 6 döngü sesi; geri vites uyarısı motorlardan önce gelir | `integration/v2-day14` |
| 14d.7 | Ayarlar → Ses efektleri Kapalı, sonra %50 | Kapalı: tüm tesis sesleri ~0,5 sn içinde susar, müzik devam eder; %50: yarı seviyede geri gelir | `integration/v2-day14` |
| 14d.8 | Ayarlar → Müzik Kapalı | Müzik susar, tesis sesleri aynı kalır | `integration/v2-day14` |
| 14d.9 | Efekt kalitesi Düşük | Ortam sesi söner, aynı anda daha az motor; ses yine açık; müzik etkilenmez | `integration/v2-day14` |
| 14d.10 | Tesis'ten Harita'ya, sonra Şirket'e geç ve dön | Ayrılınca tesis sesleri hemen susar; dönünce ortam sesi yükselir, motorlar devam eder, yersiz fren sesi yok | `integration/v2-day14` |

### 14e. Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14e.1 | Tesis sekmesi | 14d ile aynı, gerçek rampa sayısıyla; ses hiçbir backend çağrısı yapmaz | `integration/v2-day14` |
| 14e.2 | LIVE_HOLD'a takılan bir komut (Teslim al veya günlük ödül) | "Canlı komutlar kapalı" için hata sesi **çalmaz**; gerçek bir hata (ör. emulator durdurulmuş, ağ hatası) bir kez hata sesi çalar | `integration/v2-day14` |
| 14e.3 | Not | Gerçek ödülde para sesi, sayaç tıkırtısı ve seviye müziği LIVE_HOLD açılınca (15–18 Aralık) test edilecek | `integration/v2-day14` |

### 14f. Yalnız cihazda (iOS/Android build)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14f.1 | Tesis açıkken uygulamayı arka plana al, bekle, geri dön | Arka planda müzik ve tesis sesleri susar; dönünce kaldığı yerden devam eder, yersiz fren sesi yok | `integration/v2-day14` |
| 14f.2 | Titreşim Açık: günlük ödül al, ödül kartını topla, seviye atla | Her biri için bir kısa titreşim (0,6 sn'den sık değil); Titreşim Kapalı → hiç; Editörde hiç | `integration/v2-day14` |

### 14g. Vitrin taslakları (Unity gerekmez; `docs/design/vitrin/`)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 14g.1 | `docs/design/vitrin/README.md` oku | Dosya listesi, ekran görüntüsü planı, App Store ve Google Play boyutları (resmi kaynak bağlantılarıyla), Unity'de ikon/açılış ekranı ayarlama adımları | `integration/v2-day14` |
| 14g.2 | `icon/preview-small-sizes.png` | Üç ikon fikri, açık ve koyu zeminde, kare ve daire maskede; 60 ve 40 px'te tanınır | `integration/v2-day14` |
| 14g.3 | `icon/concept-a-dock-1024.png`, `-512.png`, `icon/android-adaptive/preview-masks.png` | 1024×1024 (saydamlıksız) ve 512×512, köşeler kare; uyarlanabilir ikonda işaret güvenli dairenin içinde | `integration/v2-day14` |
| 14g.4 | `splash/splash-2868x1320.png`, `splash-1920x1080.png` | İşaret + "LogistiCore" ("Core" mavi), koyu lacivert zeminde ortalı | `integration/v2-day14` |
| 14g.5 | `screenshots/previews/frame-04-tr.png` (`-en`, `-de`), `screenshots/templates/frame-06-2752x2064.png` | Üstte açıklama metni, altta ekran görüntüsü yeri ve hangi ekranın çekileceği notu; iPad 4:3 çerçevesi | `integration/v2-day14` |
| 14g.6 | (İsteğe bağlı) Seçtiğin ikon ve açılış görselini README'deki "Sahibin adımları"na göre Player Settings'e koy | ProjectSettings'teki cloud/org satırları commit edilmez | `integration/v2-day14` |

## Gün 15 — Ses geri bildirimi düzeltmeleri — dal: `integration/v2-day15` (Gün 7–14'ü de içerir)

Sıra: Dalı aç (`UiVolumeSlider.cs` içe aktarılır) → Console'u temizle → **Foundation Setup** (yeni anahtar yok) → **Map Setup World Map** → **Facility → Build Low-Poly Models** → **Facility → Setup and Recreate Facility Scene** → testler → aşağıdakiler. Bilgisayarın sesini aç; Game view 1920×1080.

### 15a. Testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 15a.1 | EditMode: `UiSoundTests`, `AppSettingsAudioTests`, `AudioPreferencesTests`, `FacilityAudioTests`, `AppSettingsEffectsTests`, `AppSettingsPanelTests`, `AppChromeTests`, `UiFeelTests`, `RewardFeelTests`, `RewardMomentTests` (veya tam takım) | Hepsi geçer (bu testler yalnız derlendi, henüz hiç çalıştırılmadı) | `integration/v2-day15` |

### 15b. Ayarlar → Ses kaydırma çubukları (`WorldMapVerticalSlice` → Play, emulatorsüz)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 15b.1 | Dişli → Ayarlar; Game view 1920×1080, 2868×1320, 932×430 | Kart 14. gündekiyle aynı boyutta, sol sütun aynı; Müzik ve Ses efektleri satırlarında üstte ad + yüzde, altta kaydırma çubuğu, aynı satır yüksekliğinde; Titreşim satırı aynı | `integration/v2-day15` |
| 15b.2 | Müzik çubuğunu yavaşça sağdan sola ve geri sürükle | Yüzde her adımda değişir (ör. %37, %63); müzik sürüklerken uyar; en solda **Kapalı** yazar ve müzik susar; sürüklerken ve bırakınca örnek ses çalmaz | `integration/v2-day15` |
| 15b.3 | Ses efektleri çubuğunu sürükle, ~%30'da bırak | Sürüklerken ses yok; bırakınca **bir** kısa örnek ses, daha kısık | `integration/v2-day15` |
| 15b.4 | Ses efektleri çubuğunu 0'da (Kapalı) bırak; düğmelere bas, sekme değiştir | Örnek ses yok; hiç arayüz sesi yok; 0'ın üstüne çekince sesler geri gelir | `integration/v2-day15` |
| 15b.5 | Müzik satırındaki nota ikonuna bas; sonra satırın herhangi bir yerine bas ve sürükle | İkona basmak değeri 0'a atlatmaz; satırın üstüne veya çubuğa basınca tutamak oraya gelir ve sürüklenir (parmakla kolay) | `integration/v2-day15` |
| 15b.6 | Müzik %75'teyken dili Türkçe, Deutsch, English yap | `%75` / `Kapalı`; `75 %` / `Aus`; `75%` / `Off`; metin sığar | `integration/v2-day15` |
| 15b.7 | Müzik 37, Ses efektleri 58 yap, Ayarlar'ı kapat, Play'i durdurup yeniden başlat | Çubuklar 37 ve 58'de (kaydedildi); eski 25/50/75/100 ayarları aynı sayıyla gelir | `integration/v2-day15` |
| 15b.8 | Çubuğu sürüklerken parmağı/fareyi kaldırmadan arka plana dokunarak Ayarlar'ı kapat, sonra yeniden aç | Ulaşılan değer korunur | `integration/v2-day15` |

### 15c. Alt menü sekme sesleri ve üst üste binme
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 15c.1 | Sekmelere bu sırayla, birkaç kez dokun: Dünya Haritası → Sözleşmeler → Filo → Sözleşmeler → Dünya Haritası → Filo → Dünya Haritası | **Her dokunuşta aynı tek sekme sesi**; panel açma/kapama sesi yok, üstüne tıklama yok, Filo'da farklı ses yok | `integration/v2-day15` |
| 15c.2 | Devam: Filo → Tesis → Şirket → Filo → Tesis → Dünya Haritası | Her dokunuşta aynı ses bir kez; Tesis ve Şirket'te yeni ekran açılırken çalar; hiçbir dokunuşta iki ses yok | `integration/v2-day15` |
| 15c.3 | Zaten açık olan sekmeye dokun (ör. haritadayken Dünya Haritası) | Aynı sekme sesi bir kez, tıklama yok | `integration/v2-day15` |
| 15c.4 | Düğmelere hızlı art arda bas (dişli → X → dişli, harita yan düğmeleri) | Her dokunuş bir kez duyulur, sesler üst üste binmez; X yalnız "geri" sesi verir | `integration/v2-day15` |
| 15c.5 | Efekt kalitesi Düşük, 15c.1'i tekrarla | Yine her sekmede aynı tek ses | `integration/v2-day15` |

### 15d. Emulatorlu (giriş: **LogistiCore → Dev → Emulator Auth Test**) ve cihaz
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| 15d.1 | 15c.1–15c.2'yi emulatorlu tekrarla | Aynı sonuç; okumalar çalışır | `integration/v2-day15` |
| 15d.2 | Not | Günlük ödülde (tek ödül sesi, tıklamayı keser) ve seviye müziğinde üst üste binme olmaması LIVE_HOLD açılınca test edilecek | `integration/v2-day15` |
| 15d.3 | Cihaz build'i (iOS): 15c.1 ve 15b.2–15b.5'i parmakla tekrarla | Dokunuş başına tek sekme sesi; çubuklar satırın her yerinden kolay tutulur; örnek ses yalnız bırakınca | `integration/v2-day15` |

## İş listesi bölümleri — dal: `integration/v2-isler` (Gün 7–15'i de içerir)

12 Aralık'tan itibaren işler gün yerine iş adıyla (İ2, İ3…) eklenir. Genel sıra aynı: dalı aç → Console'u temizle → Foundation Setup → Map Setup World Map → Facility → Build Low-Poly Models → Facility Setup → testler → bölüm adımları.

### Karar: İnşaattan sonra seviye kutlaması (üst bardaki son seviye)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| K1.1 | EditMode: `FacilityBuildPanelAdapterTests` (`Claim_TakesTheTopBarLevelAsTheLevelBefore`, `Claim_WithoutATrustedTopBarLevel_ShowsNoLevelUp`, `TopBarLevel_IsUnknownWithoutATrustedPositiveLevel`), `FacilityCommandFailuresTests` | Hepsi geçer | `integration/v2-isler` |
| K1.2 | **LogistiCore → UI → Demo Reward Popup / Demo Level-Up Screen (Play Mode)** | 13–14. günlerdeki gibi | `integration/v2-isler` |
| K1.3 | Emulatorsüz: `Facility` → Play → biten bir inşaatı teslim al (demo) | Eskisi gibi; bozulma yok | `integration/v2-isler` |
| K1.4 | Emulatorlu (**LogistiCore → Dev → Emulator Auth Test**): Tesis'te seviye atlatacak bir inşaatı teslim al | Şimdilik "Canlı komutlar kapalı" (LIVE_HOLD). LIVE_HOLD açılınca: "İnşaat tamamlandı", ardından **bir** seviye kutlaması; üst barda seviye yoksa yalnız "İnşaat tamamlandı" | `integration/v2-isler` |

### İ5 (adım 1): 81 il simge listesi — onayını bekliyor
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ5.1 | `docs/design/sehir-simgeleri.md` oku (Unity gerekmez) | Plaka sırasıyla 81 satır: simge, neden, alternatif; "Sahibinin karar vermesi gerekenler" sorularını yanıtla. Çizim onaydan sonra | `integration/v2-isler` |

### İ8: Build ve vitrin belgeleri
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ8.1 | `docs/release/build-ve-yayin.md` oku | Canlı uygulamayla karşılaştırma, iPad, açılış logosu, Player Settings değişiklik listesi, Android ve iOS build adımları | `integration/v2-isler` |
| İ8.2 | `docs/release/sahibin-yapacaklari.md` oku | Onay kutulu yapılacaklar listesi; her zorunlulukta resmi bağlantı | `integration/v2-isler` |
| İ8.3 | Firebase ayar dosyalarını `Assets/Firebase/` altına kopyala, `git status` | Dosyalar görünmez (yeni `.gitignore` kuralları) | `integration/v2-isler` |
| İ8.4 | Unity: Edit → Project Settings → Player → Splash Image | "Show Unity Logo" Personal lisansla değiştirilebilir durumda (yalnız bak, değiştirme) | `integration/v2-isler` |
| İ8.5 | Player → iOS → Target Device; Player → Android → Version / Bundle Version Code | Bugün "iPhone + iPad" ve 1.0 / 1. Kararından sonra sen değiştirirsin (öneri: yalnız iPhone; 2.0.0 / 200) | `integration/v2-isler` |

### İ7: Giriş (Apple, Google) ve hesap silme — dal: `integration/v2-isler`
Ayar (`AccountFeatures.SignIn`) kapalı geliyor: ayarı açmadan oyunda hiçbir şey değişmemeli. Ayrıntı: `docs/release/giris.md`.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ7.1 | Console'u temizle, **LogistiCore → Foundation → Setup** | Hata yok; `shell.account.*` anahtarları üç dilde tabloda | `integration/v2-isler` |
| İ7.2 | EditMode: `AccountTests`, `AppSettingsPanelTests`, `AppSettingsAudioTests`, `AppSettingsEffectsTests`, `AppShellTests`, `EmulatorAuthTestGateTests` | Hepsi geçer | `integration/v2-isler` |
| İ7.3 | Emulatorsüz: `WorldMapVerticalSlice` → Play → üst bardaki dişli (Ayarlar) | Panel bugünküyle aynı: Ses sütununda Titreşim'in altında **hiçbir** hesap satırı yok | `integration/v2-isler` |
| İ7.4 | Emulatorlu (emulator açık): `WorldMapVerticalSlice` → Play → **LogistiCore → Dev → Account Emulator Test** | Pencere açılır; uyarı yok; "Flag: off", "Signed in: no" (ya da önceki giriş) | `integration/v2-isler` |
| İ7.5 | Pencerede **Flag on + emulator token sources** → oyunda Ayarlar'ı aç | Ses sütununda Titreşim'in altında, soldaki "Oyun rehberi" hizasında **Giriş yap** satırı (login simgesi); "Hesabı sil" yok (giriş yok) | `integration/v2-isler` |
| İ7.6 | **Giriş yap** satırına dokun | Giriş paneli açılır (yatay, ortada): "Şirketini koru", **Apple ile giriş** ve **Google ile giriş** düğmeleri; Türkçe/İngilizce/Almanca dil değişince metinler değişir | `integration/v2-isler` |
| İ7.7 | **Google ile giriş** | Panel kapanır; pencerede "Signed in: yes (google.com…)"; Ayarlar'da satır **Çıkış yap** olur, altında kırmızı simgeli **Hesabı sil** satırı görünür | `integration/v2-isler` |
| İ7.8 | Pencerede **ensurePlayerIdentity** | "ensurePlayerIdentity: ok" | `integration/v2-isler` |
| İ7.9 | Ayarlar → **Hesabı sil** | Pencere: "Hesap silinsin mi?", kaybedilenler, "Onaylamak için SİL yaz"; "Kalıcı olarak sil" soluk. Web satırı yok (adres boş) | `integration/v2-isler` |
| İ7.10 | Kutuya `sil` yaz → **Kalıcı olarak sil** | Düğme `sil` yazınca etkinleşir; oyun içinden çağrı **LIVE_HOLD** ile reddedilir: "Silme tamamlanmadı. Tekrar dene." (canlı komutlar kapalı; beklenen). Otomatik yeniden deneme yok | `integration/v2-isler` |
| İ7.11 | Pencerede kutuya `DELETE_MY_ACCOUNT` yaz → **Delete account (deleteMyAccount)** | "deleteMyAccount: Deleted"; "Signed in: no". Hemen ardından **ensurePlayerIdentity** "UNAUTHENTICATED" ya da giriş yok uyarısı verir (Auth kullanıcısı silindi; emulator UI kapalı olduğu için silinen veri backend emulator testinde doğrulanıyor) | `integration/v2-isler` |
| İ7.12 | Aynı akışı **Sign in with Apple (emulator)** ile tekrarla | Giriş "SignedIn", silme "Deleted" | `integration/v2-isler` |
| İ7.13 | Önce **LogistiCore → Dev → Emulator Auth Test** ile parolayla gir | Eskisi gibi "Signed in" (giriş artık seam üzerinden; davranış aynı) | `integration/v2-isler` |
| İ7.14 | Play'i durdurup yeniden başlat → Ayarlar | Hesap satırları yine gizli (ayar her Play başında kapanır) | `integration/v2-isler` |
| İ7.15 | Game görünümünde 2868×1320, 1920×1080, 932×430 | Giriş paneli ve silme penceresi safe area içinde, yazılar okunur, düğmeler parmakla basılacak boyutta | `integration/v2-isler` |
### İ2: Türkiye haritası — dal: `integration/v2-isler`

Backend (81 il kataloğu, yol ağı, ağdan hesaplanan sözleşmeler) ve harita (81 şehir, yollar, kilitli Avrupa) birlikte birleştirildi. Önce menü: **LogistiCore → Map → Bake Türkiye Network**, sonra **Map → Setup World Map**. Emulator, İ2 seed'iyle yeniden kurulmalı (İ2a.3–İ2a.4).

#### İ2a. Komut satırı (Unity gerekmez, `backend/` içinde)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ2a.1 | `npm ci --ignore-scripts --no-fund --no-audit`, sonra `npm run check` | Build, typecheck ve 235 birim testi geçer (yeni: `roadNetwork.unit.test.mjs`) | `integration/v2-isler` |
| İ2a.2 | `npm run test:emulators` (8080/9099/5001/4400 boş) | 162 test geçer; yeni "İ2 network contracts on the emulator" testi dahil | `integration/v2-isler` |
| İ2a.3 | Taze emülatör: `npm run emulators`; başka terminalde `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator` | `created v2RoadNetworkCatalog/lc_tr_roads_v1`, `v2OperatingCostCatalog/lc_dev_operating_cost_v2`, `v2ContractCatalog/lc_dev_contract_v2`, `v2DeliveryRules/lc_dev_contract_v2` satırları; eski v1 belgeleri de oluşturulur | `integration/v2-isler` |
| İ2a.4 | `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player` | `accept tr-06-ankara-tr-..` iki satırı (biri `(cold chain)`), teslimat için en çok birkaç dakika bekler, `claim delivery ... warehouse bonus ... (1500 bps)` | `integration/v2-isler` |
| İ2a.5 | Aynı komutu ikinci kez çalıştır | Hepsi `replayed`/`exists`; bakiye değişmez | `integration/v2-isler` |
| İ2a.6 | `data/geo/tr-cities.json` ve `data/geo/tr-roads.json` dosyalarına bak | 81 şehir (plaka sırası), 7 bölge; 152 koridor, her birinde `polyline` | `integration/v2-isler` |

#### İ2b. Unity, emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**, sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ2b.1 | İ2a.3–İ2a.4'ten sonra Sözleşmeler sekmesini aç | Okuma hatasız; yeni `tr-..` teklifleri listede ve haritada görünür. Eski seed'li bir emülatörde v1 teklifleri görünür | `integration/v2-isler` |
| İ2b.2 | ui İ2 işiyle birlikte: Sözleşmeler'de bir Ankara işi seç | Varış şehri 81 ilden biri; mesafe (`distanceKm`) ve süre backend'den gelir; rota çizgisi `routing.edgeIds` koridorlarından | ui İ2 + `integration/v2-isler` |

#### İ2c. Harita (`WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ2c.1 | **LogistiCore → Map → Bake Türkiye Network** | Hata yok; `MapTurkeyCatalog.cs` değişmez (git diff boş) | `integration/v2-isler` |
| İ2c.2 | **Map → Setup World Map** | Map tablosunda 147 anahtar (il adları en/tr/de); sahne dosyası değişmez | `integration/v2-isler` |
| İ2c.3 | EditMode tam takım (`MapTurkeyNetworkTests`, `MapCityLabelLodTests` dahil) ve PlayMode | Hepsi geçer (Unity'de hiç çalıştırılmadı, yalnız derlendi) | `integration/v2-isler` |
| İ2c.4 | Emulatorsüz Play | Açılış Türkiye çerçevesi; 81 il noktası; yalnız büyük il adları (İstanbul, Ankara, İzmir, Bursa, Adana, Gaziantep ve 2. kademe) | `integration/v2-isler` |
| İ2c.5 | Yakınlaş (~%75), sonra en yakın zoom | Önce 3. kademe, sonra 4. kademe adlar belirir; çakışma yok; pinch sırasında adlar yanıp sönmez; tesis şehri (Ankara) her zoom'da görünür | `integration/v2-isler` |
| İ2c.6 | Ülke ölçeğinde bak, sonra dünya ölçeğine uzaklaş | Soluk otoyol (kum rengi) ve devlet yolu (mavi) çizgileri; dünya ölçeğinde gizli. Renk ve kalınlık cihazda göz kararı ayarlanacak | `integration/v2-isler` |
| İ2c.7 | Bulgaristan/Yunanistan'a dokun; kamerayı Avrupa'ya kaydır | Kilit + "Yakında" çipi ~2,6 sn; ortadaki ülkede kilit; Türkiye'ye dönünce kaybolur; Edirne/Ankara'ya dokununca çıkmaz | `integration/v2-isler` |
| İ2c.8 | Dili en / de yap | Çip "Coming soon" / "Demnächst"; il adları dile göre (Istanbul / İstanbul) | `integration/v2-isler` |
| İ2c.9 | Game view 844×390 ve 2532×1170 | Adlar ekran içinde, çakışmasız; büyük şehirler panelin altında kalmaz (844×390'da Hatay/Kilis sağ panel altına düşebilir: bildir) | `integration/v2-isler` |
| İ2c.10 | Emulatorlu: Sözleşmeler | `tr-NN-…` şehirli işler görünür; başlıkta ör. "Ankara → Amasya · 329 km" | `integration/v2-isler` |
| İ2c.11 | Emulatorlu: kabul et, teslimatı başlat (komutlar LIVE_HOLD'a takılırsa seed'deki aktif teslimata bak) | Rota çizgisi yol koridorlarını izler (düz değil), turuncu çizgi ilerleyerek çizilir, tır çizgi boyunca gider; Ankara→İstanbul gibi ters kayıtlı koridorda çizgi kesintisiz | `integration/v2-isler` |
| İ2c.12 | Emulatorlu: eski kimlikli (routing'siz) sözleşme/teslimat, Ankara tesisi, günlük şehir görevi | Eski kayıt görünür, düz çizgiyle; tesis ve görev şehir adları doğru | `integration/v2-isler` |

### İ3: Alternatif rotalar ve yol olayları (backend) — dal: `integration/v2-isler`

Backend işi; rota seçim ekranı ve olayların haritada çizimi ui ajanının İ3/İ4 işinde gelir. Bugünkü istemci `routeId` göndermez: her şey en kısa rotayla eskisi gibi çalışır; yeni alanlar (`routeOptions`, `selectedRouteId`, `plan`) okunmadan geçilir. Yol olayı teslimat süresini uzatabilir: varış zamanı okumada ileri kayabilir. `rerouteDelivery` ve `getMyRoadEvents` canlıda kapalı (İ9).

#### İ3a. Komut satırı (Unity gerekmez, `backend/` içinde)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ3a.1 | `npm ci --ignore-scripts --no-fund --no-audit`, sonra `npm run check` | Build, typecheck ve 252 birim testi geçer (İ3: `routeChoice.unit.test.mjs`) | `integration/v2-isler` |
| İ3a.2 | `npm run test:emulators` (8080/9099/5001/4400 boş) | 171 test geçer; "İ3 route choice on the emulator" testi dahil | `integration/v2-isler` |
| İ3a.3 | Taze emülatör: `npm run emulators`; başka terminalde `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator` | İ2 satırlarına ek `created v2ContractCatalog/lc_dev_contract_v3` ve `v2DeliveryRules/lc_dev_contract_v3`. İ2 ile seed'lenmiş emülatörde yalnız bu ikisi `created`, gerisi `exists` | `integration/v2-isler` |
| İ3a.4 | `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player` | İki `accept tr-06-ankara-tr-..` satırı; `claim delivery ... (1500 bps)`. İlk işin neti işçi + rampaya yetmezse ek `start delivery ... (cold chain)` ve `claim cold delivery ... (500 bps)` satırları; sonra işçi ve rampa | `integration/v2-isler` |
| İ3a.5 | Aynı komutu ikinci kez çalıştır | Hepsi `replayed`/`exists`; bakiye değişmez | `integration/v2-isler` |

#### İ3b. Unity, emülatörsüz (sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ3b.1 | Sahneyi aç, haritada gez | İ3'ten değişiklik yok (İ3 istemciye dokunmaz; harita İ2c gibi) | `integration/v2-isler` |

#### İ3c. Unity, emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**, sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ3c.1 | İ3a.3–İ3a.4'ten sonra Sözleşmeler sekmesini aç | Okuma hatasız; `tr-NN-…` şehirli teklifler listelenir (İ2c.10 gibi) | `integration/v2-isler` |
| İ3c.2 | Bir teklifi kabul et, araçla yola çıkar (istemci rota göndermez) | Kabul ve başlatma hatasız; teslimat en kısa rotada; varış süresi gösterilir | `integration/v2-isler` |
| İ3c.3 | Teslimat sürerken Sözleşmeler/teslimat panelini yenile | Varış zamanı ya aynı kalır ya ileri kayar (yol olayı); geri gitmez | `integration/v2-isler` |
| İ3c.4 | Varışta ödülü al | Ödül alınır; erken basılırsa "henüz varmadı" hatası | `integration/v2-isler` |
| İ3c.5 | ui İ3/İ4 işiyle birlikte: bir işte 2–3 rota seç, yolda rota değiştir, haritada olayları gör | Rotalar renkli ve süreli; seçilen rota `routeId` ile gider; rota değiştirme en çok 2 kez; olaylar `getMyRoadEvents`'ten | ui İ3/İ4 + `integration/v2-isler` |

### İ6: Ekonomi dengesi (backend) — dal: `integration/v2-isler`

Backend işi; sayılar aday, gerekçe `docs/design/v2-ekonomi-tablosu.md` "İ6". Yeni teklifler `lc_dev_contract_v4`'ten gelir: havuz 20 dakikada bir yenilenir, işler biraz daha uzun sürer (1 sürüş saati = 48 sn), "yakın iş" slotu tek rotalı olabilir, hızlı rotada hız primi var. Prim alanlarını (`speedPremiumBps`, `speedPremium`) ve tek rotalı teklifleri istemci "İ6-ui" bölümündeki işle gösterir. Eski (İ3) teklif ve teslimatlar aynen biter.

#### İ6a. Komut satırı (Unity gerekmez, `backend/` içinde)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6a.1 | `npm ci --ignore-scripts --no-fund --no-audit`, sonra `npm run check` | Build, typecheck ve 256 birim testi geçer (İ6: `economyI6.unit.test.mjs`) | `integration/v2-isler` |
| İ6a.2 | `npm run test:emulators` (8080/9099/5001/4400 boş) | 172 test geçer; "İ6 economy on the emulator" dahil | `integration/v2-isler` |
| İ6a.3 | `node tools/i6-sim/run.mjs --days 7` (önce `npm run build`) | Üç oyuncu tablosu, rota stratejisi ve teklif analizi; ekonomi belgesindeki §İ6.9 ile aynı | `integration/v2-isler` |
| İ6a.4 | Taze emülatör: `npm run emulators`; başka terminalde `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator` | İ3 satırlarına ek `created v2OperatingCostCatalog/lc_dev_operating_cost_v3`, `v2ContractCatalog/lc_dev_contract_v4`, `v2DeliveryRules/lc_dev_contract_v4`. Eski seed'li emülatörde yalnız bu üçü `created` | `integration/v2-isler` |
| İ6a.5 | `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player` | `accept tr-06-ankara-…` satırları (yakın iş ve soğuk iş, `_v4` şablonları); ilk teslimat birkaç dakikada biter; sonra işçi ve rampa. İkinci çalıştırmada hepsi `replayed`/`exists` | `integration/v2-isler` |

#### İ6b. Unity, emülatörsüz (sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6b.1 | Sahneyi aç, haritada gez | Harita aynı; rota demosundaki değişiklikler İ6-ui bölümünde | `integration/v2-isler` |

#### İ6c. Unity, emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**, sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6c.1 | İ6a.4–İ6a.5'ten sonra Sözleşmeler sekmesini aç | Okuma hatasız; 5 teklif; Ankara çıkışlı ilk teklif 80–300 km'lik bir il (Kırıkkale, Eskişehir, Bolu…) | `integration/v2-isler` |
| İ6c.2 | Yakın işi kabul et, yola çıkar | Hatasız; süre 1,5–4 dk; ödülde net kâr pozitif | `integration/v2-isler` |
| İ6c.3 | 20 dakika sonra `backend/` içinde `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers`, sonra Sözleşmeler'i yenile | Yeni bir havuz (farklı iller); eski kabul edilmiş işler sürer. İstemci havuzu kendisi açmaz (FB1) | `integration/v2-isler` |
| İ6c.4 | ui rota seçimi işiyle birlikte: "en hızlı" rotalı bir teklif seç | Kartta hız primi (ör. "+%12,6"); ödülde net prim kadar yüksek | ui + `integration/v2-isler` |
### İ6b uygulama: Onaylı ekonomi (backend) — dal: `feat/i6b-ekonomi-uygula`

Owner 12 Aralık'ta İ6b ana adayını onayladı; gerekçe `docs/design/v2-ekonomi-tablosu.md` "İ6b". Yeni teklifler `lc_dev_contract_v5`'ten gelir (yakın/bölgesel 1,30 LGC/km, XP 10 + 2/100 km; uzun 400–900 km, 1,10 LGC/km, XP 12 + 2/100 km), yeni görev günleri `lc_dev_daily_quests_v2`'den (görev XP 10/20/40, LGC aynı), 2.–4. tır + şoför fiyatları `lc_dev_commerce_v1`'den (80.000 / 120.000 / 170.000). İstemci kodu değişmedi.

#### İ6bA. Komut satırı (Unity gerekmez, `backend/` içinde)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6bA.1 | `npm run check` | Build, typecheck ve 265 birim testi geçer | `feat/i6b-ekonomi-uygula` |
| İ6bA.2 | `npm run test:emulators` (8080/9099/5001/4400 boş) | Bütün testler geçer; "İ6b on the emulator" dahil | `feat/i6b-ekonomi-uygula` |
| İ6bA.3 | `npm run build`, sonra `node tools/i6-sim/run.mjs --days 14 --summary` | Ortalama oyuncu: 3. rampa gün 2 09:05, 2. tır gün 3 20:07, seviye 8 gün 10 20:20; uzun iş yakın işin 2,02× (ekonomi belgesi "İ6b" aday satırları) | `feat/i6b-ekonomi-uygula` |
| İ6bA.4 | Aynısı `--before` ile | İ6b öncesi "şimdi" satırları (ortalama: 2. tır gün 2 09:07, seviye 8 gün 6) | `feat/i6b-ekonomi-uygula` |
| İ6bA.5 | Taze emülatör: `npm run emulators`; başka terminalde `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator` | İ6 satırlarına ek `created v2ContractCatalog/lc_dev_contract_v5`, `v2DeliveryRules/lc_dev_contract_v5`, `v2CommerceCatalog/lc_dev_commerce_v1`, `v2DailyQuestRules/lc_dev_daily_quests_v2`; eski emülatörde tekrar çalıştırınca eskiler `unchanged`, yeniler `created` | `feat/i6b-ekonomi-uygula` |
| İ6bA.6 | `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player` | `accept` satırları `_v5` şablonlarıyla; özet `wallet` ≈ 2141.99 LGC, XP 281, seviye 3 (varış şehri saate göre değişebilir); `daily` satırında kolay görev 2/2 | `feat/i6b-ekonomi-uygula` |
| İ6bA.7 | `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers` | Yeni havuz `lc_dev_contract_v5`, 5 teklif | `feat/i6b-ekonomi-uygula` |

#### İ6bB. Unity, emülatörsüz (sahne `WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6bB.1 | Günlük panelini aç (demo) | Demo görevleri eski XP'yi (20/40/80) gösterir: demo verisi istemcide sabit, backend'den gelmez (beklenen; ayrı iş) | `feat/i6b-ekonomi-uygula` |

#### İ6bC. Unity, emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**, sahne `WorldMapVerticalSlice` → Play; İ6bA.5–İ6bA.7'den sonra)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6bC.1 | Sözleşmeler sekmesini aç | 5 teklif; yakın iş (241 km gibi) ödülü v4'tekinden ≈ %10 düşük; uzun işler en çok 900 km | `feat/i6b-ekonomi-uygula` |
| İ6bC.2 | Bir işi kabul et, teslim et, ödülü al | XP artışı 10 + 2/100 km (uzun işte 12 + 2/100 km); net pozitif | `feat/i6b-ekonomi-uygula` |
| İ6bC.3 | Günlük paneli | Görevler `lc_dev_daily_quests_v2`: kolay +10 XP, orta +20, zor +40; LGC ödülleri aynı (500/1500/3000) | `feat/i6b-ekonomi-uygula` |

### İ6-ui: Hız primi satırı ve tek rotalı iş (istemci) — dal: `integration/v2-isler`

Yalnız gösterim: prim ve net backend'den gelir, istemci hesaplamaz ve toplamaz. Eski (İ3) sözleşmelerde prim alanları yoktur, satır görünmez. Önce menü: **LogistiCore → Map → Setup World Map** (yeni 4 anahtar tablolara yazılır; sahne değişmez). Ayrıca `Ops Shared Data` ve `Map Shared Data` tablolarında İ2/İ4'ten kalan iki bozuk girinti düzeltildi: Unity açılışında yerelleştirme tablosu hatası görülmemeli.

#### İ6-ui-a. Testler (Unity Test Runner, EditMode)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6u.a1 | `MapSpeedPremiumTests` | 11 test geçer (Unity dışında da çalıştırıldı: 11/11) | `integration/v2-isler` |
| İ6u.a2 | `MapSpeedPremiumViewTests` | 4 test geçer (yalnız derlendi, Unity'de çalıştırılmadı) | `integration/v2-isler` |
| İ6u.a3 | `MapRouteChoiceTests`, `ColdChainWarehouseBonusTests`, EditMode tam takım ve PlayMode | Hepsi geçer (demo artık 5 iş; Ankara'da 4 teklif) | `integration/v2-isler` |

#### İ6-ui-b. Emülatörsüz (`WorldMapVerticalSlice` → Play, **Rota demosunu dene**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6u.b1 | Ankara'ya dokun | 4 iş: Yalova, Kayseri, Antalya, Çankırı | `integration/v2-isler` |
| İ6u.b2 | Kayseri işini aç | En kısa: "Net 1.530,00 LGC", prim satırı yok. En hızlı: "Net 1.298,44 LGC · Hız primi +291,44 LGC" | `integration/v2-isler` |
| İ6u.b3 | Çankırı işini aç | Tek rota (En kısa, 132 km), "Tek rota" işaretli ve vurgulu, haritada tek çizgi; boş durum ya da "Önce bir rota seç." yok | `integration/v2-isler` |
| İ6u.b4 | Rotaya dokunmadan **Kabul et**, sonra tır/sürücü ile **Yola çık** | Kabul olur; iş Aktif; yola çıkınca "Rotayı değiştir" görünmez (başka rota yok) | `integration/v2-isler` |
| İ6u.b5 | Dili en / de yap | "Speed premium +291.44 LGC", "Only route" / "Tempoprämie …", "Einzige Route" | `integration/v2-isler` |

#### İ6-ui-c. Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; İ6a.4–İ6a.5 seed'iyle)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ6u.c1 | Sözleşmeler'de `_v4` teklifleri | En hızlı rotada "Hız primi +X" (backend'in tutarı); en kısa rotada prim yok; netler backend'in | `integration/v2-isler` |
| İ6u.c2 | Yakın iş (slot 0) tek rotalıysa | Tek rota önceden seçili, "Tek rota"; Kabul et LIVE_HOLD mesajını gösterir (komut gönderilmez, tekrar denenmez) | `integration/v2-isler` |
| İ6u.c3 | Primli bir teslimatın sonuç kartı (seed'de yoksa atla) | Kırılımda "Hız primi +%X" satırı ve tutarı; manşet backend'in neti; 844×390'da kart ekrana sığar | `integration/v2-isler` |

### İ4: Şehir paneli ve iş kartı (İ3'ün istemci kısmı dahil) — dal: `integration/v2-isler`

Önce menü: **LogistiCore → Map → Setup World Map** (sahne değişmez). İstemci yalnız rota kimliğini gönderir; sayıların hepsi backend'den (demoda örnek sabitlerden) gelir. Komutlar LIVE_HOLD arkasında: emülatörde de kabul/başlat/rota değiştir "canlı komutlar kapalı" mesajını gösterir. Emülatörsüz yol için Sözleşmeler ya da şehir panelinde **Rota demosunu dene** düğmesi var (yalnız oturum yokken).

#### İ4a. Testler (Unity Test Runner, EditMode)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ4a.1 | `MapRouteChoiceTests` | 16 test geçer (ayrıca Unity dışında derlenip çalıştırıldı: 16/16) | `integration/v2-isler` |
| İ4a.2 | `MapRouteChoiceViewTests` | 9 test geçer (yalnız derlendi, Unity'de çalıştırılmadı) | `integration/v2-isler` |
| İ4a.3 | EditMode tam takım ve PlayMode | Hepsi geçer; `MapCommandShellTests` raycast listesi `City…` adlarını kabul eder | `integration/v2-isler` |

#### İ4b. Emülatörsüz (`WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ4b.1 | Haritada İstanbul'a dokun | Sağ panel: şehir adı, ikon, "Plaka 34 · Marmara Bölgesi", "Depo durumu yüklenmedi", bonus ipucu, "İşler yüklenmedi.", **Rota demosunu dene**; panel açılış sesi bir kez | `integration/v2-isler` |
| İ4b.2 | **Rota demosunu dene**, sonra Ankara'ya dokun | "Demo · örnek veri" etiketi; yalnız Ankara çıkışlı 3 iş (Yalova, Kayseri, Antalya); haritada kar/yol çalışması/kaza ikonları koridorların ortasında | `integration/v2-isler` |
| İ4b.3 | Yalova satırına dokun | Sözleşmeler paneli açılır, iş kartında 3 rota: En kısa (turuncu), En hızlı (mavi), Otoyolsuz (yeşil); her birinde süre, km, dağ geçidi, otoyol ücreti, net; en kısa ve en hızlıda "Bu rotadaki yol olayları: Kar"; haritada üç renkli çizgi | `integration/v2-isler` |
| İ4b.4 | Rota seçmeden Kabul et | "Önce bir rota seç." | `integration/v2-isler` |
| İ4b.5 | En kısa rotaya dokun, Kabul et | Seçilen çizgi kalınlaşıp ilerleyerek çizilir (Efektler Düşük: hemen); iş Aktif'e geçer; adım çipi "Araç ve sürücü" | `integration/v2-isler` |
| İ4b.6 | Tır ve sürücü seçili; **Yola çık** | "Yola çıktı."; kartta varış zamanı, "Rotanda ileride: Kar", "Rotayı değiştir", "Kullanılan rota değişikliği: 0 / 2" | `integration/v2-isler` |
| İ4b.7 | ~12 sn bekle | "Varış ertelendi" ve "Kar: +<90 dakikalık süre>" satırı; varış saati ileri kayar | `integration/v2-isler` |
| İ4b.8 | **Rotayı değiştir** → listeden Otoyolsuz | Liste iki rota gösterir (varış saatiyle), haritada çizilir; seçince "Rota değişti.", sayaç 1 / 2 | `integration/v2-isler` |
| İ4b.9 | Bir kez daha değiştir, sonra tekrar dene | Sayaç 2 / 2; üçüncüde "Bu teslimat için tüm rota değiştirme haklarını kullandın." | `integration/v2-isler` |
| İ4b.10 | Kayseri işi (2 rota) ve İstanbul → İzmir | 2 seçenek; olaylar: yol çalışması (en hızlı), kaza (en kısa) | `integration/v2-isler` |
| İ4b.11 | Dili en / de yap | "Change route" / "Route ändern"; bölge ve olay adları dile göre | `integration/v2-isler` |
| İ4b.12 | Game view 844×390, 1920×1080, 2532×1170 | Şehir paneli ve kart ekran içinde, satırlar parmak boyunda, üst bar ve alt menü boyu değişmez | `integration/v2-isler` |
| İ4b.13 | **Demoyu bitir** | Örnek işler, olay ikonları ve çizgiler kaybolur; Sözleşmeler "yapılandırılmadı" durumuna döner | `integration/v2-isler` |

#### İ4c. Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; İ3a.3–İ3a.4 seed'iyle)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ4c.1 | Sözleşmeler'de bir `tr-06-ankara` teklifi | İş kartında backend'in 2–3 rotası, her biri kendi süre/km/ücret/netiyle; demo düğmesi yok | `integration/v2-isler` |
| İ4c.2 | Rota seç, Kabul et | LIVE_HOLD mesajı (canlı komutlar kapalı); hiçbir şey gönderilmez, tekrar denenmez | `integration/v2-isler` |
| İ4c.3 | Seed'deki aktif teslimatı seç | Varış zamanı `expectedArrivalAt`'tan; olay varsa "Varış ertelendi" ve gecikme satırı; `getMyRoadEvents` olayları haritada | `integration/v2-isler` |
| İ4c.4 | Ankara'ya dokun | Depo durumu depo okumasından ("Burada deponuz var" ya da "Burada deponuz yok"); Ankara çıkışlı teklifler listelenir | `integration/v2-isler` |

### İ4-fb1: Sahibinin İ4 testi düzeltmeleri (şehir paneli, iş kartı sırası, Start() hatası, yol olayı balonu) — dal: `integration/v2-isler`

Sahibinin 12 Aralık Unity testindeki geri bildirim. İ4b'deki renkler değişti: seçilen rota turuncu, diğerleri gri (mavi/yeşil yok); rota bölümü artık araç ve sürücünün üstünde. Haritadaki sarı ikonlar `getMyRoadEvents` yol olaylarıdır (emülatörde backend her saat koridor başına yeniden zar atar; Türkiye'de aynı anda ~6–12 olay; emülatörsüz demoda Bolu, Aksaray, Balıkesir).

#### İ4-fb1a. Menü ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb1a.1 | Editör açılınca Console | "Script error (MapRouteLayer): Start() can not take parameters." artık yok (EditMode'da da) | `integration/v2-isler` |
| fb1a.2 | Terminal: `python3 -I tools/check-unity-messages.py` | `check-unity-messages: 0 finding(s)`, çıkış 0 | `integration/v2-isler` |
| fb1a.3 | Test Runner: `UnityMessageSignatureTests` | 3 test geçer (Unity dışında da çalıştırıldı: 3/3) | `integration/v2-isler` |
| fb1a.4 | Test Runner: `MapCityPanelFeedbackTests` | 6 test geçer (yalnız derlendi; Unity motoru gerektirir) | `integration/v2-isler` |
| fb1a.5 | Test Runner: `MapRouteChoiceTests`, `MapRouteChoiceViewTests`, `MapCommandShellTests`, `MapRegionSelectorTests`, `MapCompositingTests` | Geçer (renk ve koordinat beklentileri güncellendi) | `integration/v2-isler` |
| fb1a.6 | **LogistiCore → Map → Setup World Map**, sonra EditMode tam takım | Hepsi geçer | `integration/v2-isler` |

#### İ4-fb1b. Emülatörsüz (`WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb1b.1 | Kahramanmaraş'a dokun | Koordinat yok. Üstte görsel alanı (şehir ikonu yer tutucusu), altında tek satır "Plaka 46 · Akdeniz Bölgesi", altında kısa depo satırı; şehir adı tek satırda, kelime ortasından bölünmez | `integration/v2-isler` |
| fb1b.2 | Afyonkarahisar'a dokun; dili de, sonra en yap | Ad ve satırlar panele sığar; çok uzunsa "…" ile biter, kelime bölünmez; yazı boyları önceki panelle aynı | `integration/v2-isler` |
| fb1b.3 | **Rota demosunu dene** → Ankara | "Bu şehirden çıkan işler" altında kartlar: "→ Yalova", altında "ödül · 3 rota" (Kayseri: "· Soğuk yük"); her kart parmak boyunda | `integration/v2-isler` |
| fb1b.4 | Yalova kartına dokun | Sağda iş kartı: sırayla Rota seç (En kısa / En hızlı / Otoyolsuz, hepsi gri) → Araç ve sürücü → Yola çık; haritada üç gri çizgi | `integration/v2-isler` |
| fb1b.5 | En kısa rotaya dokun | Kartta seçili rota turuncu, diğerleri gri; haritada seçilen çizgi turuncu ve kalın, diğerleri gri ve ince | `integration/v2-isler` |
| fb1b.6 | Kabul et | Rota bölümü üstte kalır; altında Araç ve sürücü seçimi; en altta **Yola çık** | `integration/v2-isler` |
| fb1b.7 | Yola çık → **Rotayı değiştir** | Alternatif rotalar gri; teslimatın kendi çizgisi turuncu | `integration/v2-isler` |
| fb1b.8 | Haritadaki kar ikonuna (Bolu) dokun | İkonun üstünde kısa balon: "Kar · +<süre>"; ~3 sn sonra solarak kaybolur; şehir paneli değişmez. İkonun yanına (dışına) dokunmak balonu açmaz | `integration/v2-isler` |
| fb1b.9 | Dili en / de yap, aynı ikona dokun | "Snow · +…" / "Schnee · +…" | `integration/v2-isler` |
| fb1b.10 | Game view 844×390, 1920×1080, 2532×1170 | Panel genişliği, üst bar ve alt menü boyu değişmez; görsel alanı ve kartlar panel içinde | `integration/v2-isler` |

#### İ4-fb1c. Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb1c.1 | Haritadaki sarı ikonlar | Backend yol olayları; saat başı yerleri değişebilir (ör. Sakarya, Kahramanmaraş çevresi koridorlar) | `integration/v2-isler` |
| fb1c.2 | Bir ikona dokun | Balonda olay adı ve DTO'daki `extraMinutes` (ör. "Yol çalışması · +44 dk"); hiçbir şey gönderilmez | `integration/v2-isler` |
| fb1c.3 | Ankara paneli | Depo satırı ve işler sim ajanının düzeltmesine bağlı (bu dal veri/yenileme mantığına dokunmaz) | `integration/v2-isler` |
#### FB1. Ankara şehir paneli: depo ve açık işler (sahibin 12 Aralık testi) — dal: `integration/v2-isler`

Bulgu: emülatörlü testte Ankara paneli "Depo durumu yüklenmedi" ve "Şu an bu şehirden çıkan açık iş yok" dedi. İki ayrı neden vardı: (1) haritanın depo deposu (`MapWarehouseStore`) girişten sonra hiç doldurulmuyordu, satır her zaman "yüklenmedi" kalıyordu; artık tesis okuması (`getMyFacilityState`, `facilityCityId`) depoyu verir. (2) Seed'in teklif havuzu 20 dakikalıktı (02:00 UTC'de bitti) ve istemci yeni havuz açamaz (bilerek); artık `npm run seed:emulator-offers` taze havuz açar. "Aktif operasyon yok" doğrudur: seed'in iki teslimatı da tamamlanıp ödülü alınmış.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB1.1 | Unity Test Runner (EditMode): `MapFacilityWarehouseReadTests` | 5 test geçer (Unity dışında derlendi ve çalıştırıldı) | `integration/v2-isler` |
| FB1.2 | `backend/` içinde `npm run check` | Build, typecheck, birim testleri geçer (`seedEmulatorOffers.unit.test.mjs` dahil) | `integration/v2-isler` |
| FB1.3 | Emülatörsüz: `WorldMapVerticalSlice` → Play, Ankara'ya dokun | Önceki gibi: "Depo durumu yüklenmedi", "İşler yüklenmedi.", **Rota demosunu dene** | `integration/v2-isler` |
| FB1.4 | Emülatör çalışırken, `backend/` içinde: `npm run build`, sonra `FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers` | `done contract offers: epoch …, 5 offers`, 5 `offer slot …` satırı (ilk üçü `tr-06-ankara ->`), son satır `offers open until <saat UTC>`. Saat 5 dakikadan yakınsa önce `waiting` satırı | `integration/v2-isler` |
| FB1.5 | **LogistiCore → Dev → Emulator Auth Test** ile gir; `WorldMapVerticalSlice` → Play | Üst bar 2.563 LGC ve seviye 3 (değişmedi) | `integration/v2-isler` |
| FB1.6 | Ankara'ya dokun | "Burada deponuz var" (vurgulu renk); "Bu şehirden çıkan işler" altında Ankara çıkışlı 3 (ya da 4) iş, her satırda "→ <il>" ve ödül; soğuk zincirli olanda "Soğuk zincir"; demo düğmesi yok | `integration/v2-isler` |
| FB1.7 | İstanbul'a (ya da depo olmayan bir ile) dokun | "Burada deponuz yok"; o ilden çıkan iş yoksa "Şu an bu şehirden çıkan açık iş yok." | `integration/v2-isler` |
| FB1.8 | Ankara panelinde bir iş satırına dokun | Sözleşmeler paneli o işle açılır; iş kartında backend'in rotaları (yakın işte tek rota olabilir: "Tek rota"), her birinde süre, km, ücret, net, hız primi varsa prim satırı; haritada rota çizgileri | `integration/v2-isler` |
| FB1.9 | Bir rota seç, **Kabul et** | Canlı komutlar kapalı mesajı (LIVE_HOLD); hiçbir şey gönderilmez | `integration/v2-isler` |
| FB1.10 | Alttaki operasyon şeridi | "Aktif operasyon yok." (seed'in teslimatları bitti) | `integration/v2-isler` |
| FB1.11 | FB1.4'teki saatten sonra Ankara'ya yeniden dokun (ya da Sözleşmeler'i yenile) | İşler süresi dolduğu için kaybolur ("açık iş yok"); FB1.4'ü yeniden çalıştırıp yenileyince yeni işler gelir | `integration/v2-isler` |
#### FB2. İş kartı düğmeleri ve geri sayımlar (sahibin 2. testi, 49ab031) — dal: `fix/i4-fb2-butonlar` → `integration/v2-isler`

Bulgu: iş kartında "Kalkışı göster", "Varışı göster", "Kabul Et" ve üstteki adım sekmeleri ("Araç ve sürücü", "Yola çık") dokunuşa tepki vermedi; teklif bitişi ham ISO saat olarak ("2026-12-12T12:20:00.000Z") göründü. Nedenler: adım sekmeleri düğme değil süs resmiydi (`raycastTarget` kapalı, `Button` yok); "Kabul Et" canlı komut gönderilemediğinde gri ve dokunulmaz yapılıyordu, mesaj da çıkmıyordu; "Kalkışı/Varışı göster" kamerayı kaydırıyordu ama genişletilmiş panel haritanın tamamını örttüğü için kayma görünmüyordu (Filo sekmesi paneli önce küçültüyordu, İşler ve Teslimatlar küçültmüyordu).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB2.1 | Unity Test Runner (EditMode): `OwnerFeedback2Tests`, `MapJobsViewLifecycleTests`, `MapJobsPanelTests`, `MapRouteChoiceViewTests` | Hepsi geçer | `fix/i4-fb2-butonlar` |
| FB2.2 | Unity Test Runner (PlayMode): `MapJobDetailButtonsPlayModeTests` | Geçer: her düğme kendi merkezinde en üstteki ışın hedefi ve tıklama kendi işini yapar | `fix/i4-fb2-butonlar` |
| FB2.3 | Emülatörsüz: `WorldMapVerticalSlice` → Play → Sözleşmeler → **Rota demosunu dene** → genişlet → Yalova işini seç | Adım sekmeleri basılınca hafifçe kararır; "Araç ve sürücü" → "Araç ve sürücü, sözleşme kabul edilince seçilir."; "Yola çık" → "Önce sözleşmeyi kabul et, sonra araç ve sürücü seç." | `fix/i4-fb2-butonlar` |
| FB2.4 | Aynı işte **Kabul Et** | Demo kabul eder; kartta Araç ve sürücü seçimi ve **Yola çık** çıkar | `fix/i4-fb2-butonlar` |
| FB2.5 | "Araç ve sürücü" sekmesi, sonra "Yola çık" sekmesi | Kart araç/sürücü seçimine, sonra Yola çık düğmesine kayar (kısa ekranda); seçim düğmeleri çalışır | `fix/i4-fb2-butonlar` |
| FB2.6 | **Kalkışı göster** | Panel küçülür, harita görünür, kamera Ankara'ya gider; genişlet düğmesiyle kart geri gelir. **Varışı göster** aynı şekilde Yalova'ya | `fix/i4-fb2-butonlar` |
| FB2.7 | Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; önce `npm run seed:emulator-offers`): Ankara → bir iş → genişlet | Ayrıntıda "Teklif bitişine 14 dk" gibi geri sayım; ham ISO saat yok; dakika değişince kendiliğinden güncellenir; 1 dakikanın altında "Teklif bitişine 1 dk'dan az", süre bitince "Süresi doldu" | `fix/i4-fb2-butonlar` |
| FB2.8 | Aynı işte **Kabul Et** | Düğme basılır; panelin üst satırında "Canlı komutlar kapalı (test modu)"; hiçbir şey gönderilmez | `fix/i4-fb2-butonlar` |
| FB2.9 | Dili en / de yap | "Offer ends in 14 min" / "Angebot endet in 14 Min."; 60 dakikadan fazlasında "1 sa 5 dk" / "1 h 5 min" / "1 Std. 5 Min." | `fix/i4-fb2-butonlar` |

### İ4-fb2-ui: Sahibinin 2. İ4 testi — büyük İşler paneli yazı boyu, iki satırlı şehir kartları, en kısa rota seçili, depo bonusu satırı — dal: `integration/v2-isler`

Neden küçüktü: Sözleşmeler (İşler) paneli yazı boylarını eski üst sınırlarla tutuyordu (gövde ≤ 19, başlık ≤ 24, etiket ≤ 16 tuval birimi). 844×390'da sorun yoktu, ama 1920×1080 ve 2532×1170'te şehir paneli ve Filo 33–37 birimle yazarken İşler yarı boyda kalıyordu. Artık İşler, Filo ve şehir paneliyle aynı boyları kullanır (gövde ve düğmeler `CanvasFont`, adlar ve ödül `CanvasTitle`, etiketler gövdenin %92'si). Panel ve kart genişlikleri değişmedi. Satırlar uzayınca liste ve ayrıntı kaydırılır. Satır başlığı en çok 3 birim küçülür, sonra "…" alır. Rota seçeneklerinin bilgi satırı sözcük sınırında alt satıra geçer ve seçenek kutusu metnin tamamını gösterecek kadar uzar.

#### İ4-fb2a. Menü ve testler
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb2a.1 | Terminal: `python3 -I tools/check-unity-messages.py` | `check-unity-messages: 0 finding(s)` | `integration/v2-isler` |
| fb2a.2 | **LogistiCore → Map → Setup World Map** | Çalışır, sahne değişmez | `integration/v2-isler` |
| fb2a.3 | Test Runner (EditMode): `MapCityCardsModelTests` | 3 test geçer (Unity dışında da çalıştı: 3/3) | `integration/v2-isler` |
| fb2a.4 | Test Runner: `MapCityCardsAndJobsTypeTests` | 2 test geçer: kartlar 3 çözünürlük × en/tr/de, Kahramanmaraş/Afyonkarahisar; büyük İşler paneli yazı boyu. Yalnız derlendi, Unity motoru gerekir | `integration/v2-isler` |
| fb2a.5 | Test Runner: `MapCityPanelFeedbackTests`, `MapRouteChoiceTests`, `MapRouteChoiceViewTests`, `MapJobsLandscapeTests`, sonra EditMode tam takım | Hepsi geçer. Sıra testleri artık dünya koordinatıyla ölçülüyor; `HitRect` yalnız boyut verir ve her zaman 0,0'dan başlar | `integration/v2-isler` |

#### İ4-fb2b. Emülatörsüz (`WorldMapVerticalSlice` → Play)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb2b.1 | Game view 2532×1170: **Sözleşmeler**'i aç (büyük görünüm), **Rota demosunu dene** | Liste ve ayrıntı yazıları şehir paneli ve Filo ile aynı boyda, telefonda okunur. Panel genişliği ve liste/ayrıntı bölünmesi aynı | `integration/v2-isler` |
| fb2b.2 | Aynısını 1920×1080 ve 844×390'da yap | 1920'de büyür; 844'te önceki gibi kalır (zaten okunuyordu). Kesik sözcük yok; "Kalkışı göster / Varışı göster / Kabul Et" sığar (gerekirse biraz küçülür) | `integration/v2-isler` |
| fb2b.3 | Ankara → Yalova işini aç | **En kısa** seçili gelir: kartta turuncu ve "Seçildi"; haritada turuncu kalın çizgi, diğerleri gri. Tek rotalı işte o rota seçili | `integration/v2-isler` |
| fb2b.4 | **En hızlı**'ya dokun | Turuncu En hızlı'ya geçer; harita çizgisi de geçer | `integration/v2-isler` |
| fb2b.5 | Rota seçeneklerindeki bilgi satırı (km · otoyol ücreti · net, hız primi) | Tamamı görünür; gerekirse sözcük sınırında ikinci satıra geçer, hiçbir satır gizlenmez | `integration/v2-isler` |
| fb2b.6 | Ankara'ya dokun (demo açıkken) | Her kart iki satır: 1. satır "→ Yalova" (Kayseri'nin sonunda kar tanesi ikonu), 2. satır "4.125 LGC · 3dk 21sn" gibi ödül · süre; ikisi asla kesilmez. Rota sayısı ya da "Soğuk yük" yalnız sığarsa eklenir (2532 ve 1920'de genelde sığmaz) | `integration/v2-isler` |
| fb2b.7 | Kartların altı | Küçük satır: "Deponuzun olduğu şehirden çıkan işler bonus kazandırır." (demoda backend bonusu yok) | `integration/v2-isler` |
| fb2b.8 | Dili en, sonra de yap; 844×390, 1920×1080, 2532×1170 | Kartlar aynı kurala uyar; yalnız şehir adı "…" alabilir | `integration/v2-isler` |
| fb2b.9 | Kayseri kartına dokun, işte En hızlı'yı seç, Ankara panelini tekrar aç | Kayseri kartındaki süre seçilen rotanın süresine döner | `integration/v2-isler` |

#### İ4-fb2c. Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; önce `npm run seed:emulator-offers`)
| # | Adım | Beklenen | Dal |
|---|---|---|---|
| fb2c.1 | Ankara'ya dokun | Kartlar "→ <il>" / "9.920 LGC · <süre>" (küsurat sıfırsa yazılmaz; küsuratlı ödül "9.920,50 LGC" kalır). Uzun adlarda (Kahramanmaraş, Afyonkarahisar) yalnız ad "…" alabilir | `integration/v2-isler` |
| fb2c.2 | Kartların altı (Ankara'da depon var) | "Depo bonusu: net kâra +%15" (soğuk yüklü iş ve soğuk oda yoksa "+%5–+%15"). Değer backend'in teklif settlement'ındaki `warehouseBonusBps`; istemci hesaplamaz | `integration/v2-isler` |
| fb2c.3 | Depo olmayan bir ilin paneli | Bonus satırı genel açıklamayı gösterir | `integration/v2-isler` |
| fb2c.4 | Bir kartı aç, rotaya dokunmadan **Kabul Et** | En kısa rotanın kimliğiyle gider; LIVE_HOLD mesajı, hiçbir şey gönderilmez, tekrar denenmez. (Kabul Et düğmesinin tıklanması sim ajanının dalında düzeltiliyor) | `integration/v2-isler` |

#### FB3 (sim). Kırmızı testler ve varış geri sayımı + Türkiye saati (sahibin 3. testi, 2a38cb3) — dal: `fix/fb3-testler-sim` → `integration/v2-isler`

Karar (sahip): varış her yerde geri sayımdır ("Varışa 12 dk"); detay ekranlarında yanına Türkiye saati eklenir ("Varışa 12 dk (17:42)"). Türkiye saati backend'in UTC değerinden sabit UTC+3; cihaz saat dilimi kullanılmaz. Oyuncuya ham UTC/ISO tarih gösterilmez.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB3s.1 | Unity Test Runner (EditMode): `OwnerFeedback3Tests`, `OwnerFeedback2Tests`, `MapRouteChoiceViewTests`, `MapRouteChoiceTests`, `LocalizedFormattingTests`, `MapJobsPanelTests` | Hepsi geçer | `fix/fb3-testler-sim` |
| FB3s.2 | Unity Test Runner (PlayMode): `MapJobDetailButtonsPlayModeTests` | Geçer. Kalırsa hata mesajı dokunuş noktasını, düğmenin, panelin ve görünüm alanının ekran dikdörtgenlerini, alfa değerlerini ve tüm isabetleri yazar: bu mesajı ilet | `fix/fb3-testler-sim` |
| FB3s.3 | PlayMode: `MapFleetPlayModeTests` | Emülatörde oturum açıkken (Emulator Auth Test ile giriş yapılmış) kırmızı kalır: oturum varken demo filo gösterilmez (doğru davranış). Oturumu kapatıp ya da `LocalClientEnvironment` olmadan çalıştırınca geçer | `fix/fb3-testler-sim` |
| FB3s.4 | Emülatörsüz: `WorldMapVerticalSlice` → Play → Sözleşmeler → **Rota demosunu dene** → genişlet → Yalova → Kabul Et → Yola çık | Kartta "Varışa 1 sa 5 dk (17:42)" biçimi; tarih ya da "Z" yok. Dakika geçince sayı kendiliğinden azalır | `fix/fb3-testler-sim` |
| FB3s.5 | Aynı kartta **Rotayı değiştir** | Her seçenekte "… · Varışa … (SS:dd)"; ham tarih yok | `fix/fb3-testler-sim` |
| FB3s.6 | Dili en / de yap, FB3s.4 | "Arrives in 1 h 5 min (5:42 PM)" / "Ankunft in 1 Std. 5 Min. (17:42)" | `fix/fb3-testler-sim` |
| FB3s.7 | Mac'in saat dilimini değiştir (ör. Berlin), FB3s.4 | Parantezdeki saat değişmez (Türkiye saati) | `fix/fb3-testler-sim` |
| FB3s.8 | Emülatörlü: teslimatı süren bir iş → Sözleşmeler ayrıntısı ve Teslimatlar ayrıntısı | İkisinde de "Varışa … (SS:dd)" | `fix/fb3-testler-sim` |

#### FB3 (ui). Kırmızı AppShell testleri, kabulden sonra "Araç ve sürücü", küsuratsız LGC, kar tanesi ve "2 rota" etiketi — dal: `fix/fb3-testler-ui` → `integration/v2-isler`

Kararlar (sahip): tır/sürücü için sözleşme değişikliği yok, Kabul Et'ten sonra kart kendiliğinden "Araç ve sürücü" adımına geçer. LGC her yerde küsuratsız (küsurat atılır, yukarı yuvarlanmaz). Şehir paneli genişlemez; kartta "Soğuk yük" yazısı yok, yalnız kar tanesi; rota sayısı küçük "2 rota" etiketi.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB3u.1 | Test Runner (EditMode): `LocalizedFormattingTests`, `OwnerFeedback2Tests`, `MapCityCardsAndJobsTypeTests`, `MapContractResultTests`, `MapSpeedPremiumTests`, `ColdChainWarehouseBonusTests`, `MapJobsViewLifecycleTests`, `MapJobsPanelTests`, `FacilityBuildPanelTests` | Hepsi geçer | `fix/fb3-testler-ui` |
| FB3u.2 | PlayMode: `AppShellPlayModeTests.MapAndCompany_TenCyclesKeepOneEventSystemAndTheRequestedLayout` | Geçer (Marketplace / Pazar / Marktplatz) | `fix/fb3-testler-ui` |
| FB3u.3 | PlayMode: `AppShellPlayModeTests.RegionNavigation_RendersLocalesAndFocusesEveryPreset` | Geçer; kalırsa uzun tanı mesajı (screen=… turkeyFrame=… Label_istanbul=… openLabels=…) çıkar: bu mesajı ilet | `fix/fb3-testler-ui` |
| FB3u.4 | Emülatörsüz: Play → Ankara'ya dokun | Panel eskisi kadar geniş. Kart 1. satır "→ şehir" (soğuk işte kar tanesi, "Soğuk yük" yazısı yok); 2. satır "ödül · süre" kesilmeden, yanında küçük "2 rota" etiketi (dar ekranda 1. satırda). Tek rotalı işte etiket yok | `fix/fb3-testler-ui` |
| FB3u.5 | Dil en / de | "2 routes" / "2 Routen"; ödül · süre "…" ile bitmez | `fix/fb3-testler-ui` |
| FB3u.6 | Ekrandaki bütün paralar: şehir kartları, iş detayı ödülü, rota satırları, üst bar, teslimat sonucu, günlük ödüller, tesis ve personel fiyatları | Yalnız tam LGC: "9.920 LGC" (tr/de), "9,920 LGC" (en). ",00" yok; 9.920,99 → 9.920 | `fix/fb3-testler-ui` |
| FB3u.7 | Demo iş → Kabul Et | "Araç ve sürücü" adımı vurgulanır, detay kendiliğinden tır/sürücü seçimine kayar | `fix/fb3-testler-ui` |
| FB3u.8 | Emülatörlü, LIVE_HOLD kapalı: teklif → Kabul Et | "Canlı komutlar kapalı" satırı; kart rota adımında kalır, kaymaz, hiçbir şey gönderilmez | `fix/fb3-testler-ui` |

#### FB4 (sim). Filo PlayMode testi her makinede oturumsuz başlar — dal: `fix/fb4-filo-testi` → `integration/v2-isler`

Karar (sahip): `MapFleetPlayModeTests.Fleet_ShowsTheDemoWithoutTouchingTheStore` kendi başına **oturumsuz** başlar; editörde emülatör girişi ya da `LocalClientEnvironment` olsa da yeşildir. Beklentiler gevşetilmedi. Test seam'i: `ClientJobsRuntime.HoldNoSessionForTests()` backend'i test süresince Unconfigured/çevrimdışı gösterir (SDK hazır sayılmaz, okumalar oturumdan çıkar), `ReleaseNoSessionForTests()` gerçek durumu geri getirir (emülatör oturumu varsa yeniden bağlanır ve okur). Aynı seam'i "oturum yok" varsayan diğer testler de kullanır: PlayMode `MapWarehousePlayModeTests`, `MapJobsPlayModeTests`, `MapOperationPlayModeTests`; EditMode `MapFleetPanelTests`, `MapFleetLandscapeTests`, `MapRouteChoiceTests`, `MapIos04cTests`, `MapWarehousePanelTests`, `MapJobsPanelTests`, `MapOperationHudTests`, `CompanyDailyTests`. İngilizce saat 12 saatlik kalır ("5:42 PM").

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB4s.1 | Test Runner (EditMode): `ClientJobsRuntimeTests` (yeni: `HoldNoSession_*` üç test) | Hepsi geçer | `fix/fb4-filo-testi` |
| FB4s.2 | Test Runner (EditMode): `MapFleetPanelTests`, `MapFleetLandscapeTests`, `MapRouteChoiceTests`, `MapIos04cTests`, `MapWarehousePanelTests`, `MapJobsPanelTests`, `MapOperationHudTests`, `CompanyDailyTests` | Hepsi geçer | `fix/fb4-filo-testi` |
| FB4s.3 | Emülatörsüz, `LocalClientEnvironment` yokken: PlayMode `MapFleetPlayModeTests`, `MapWarehousePlayModeTests`, `MapJobsPlayModeTests`, `MapOperationPlayModeTests` | Hepsi geçer | `fix/fb4-filo-testi` |
| FB4s.4 | Emülatörlü: **LogistiCore → Dev → Emulator Auth Test** ile giriş yap (editör emülatöre bağlı, `LocalClientEnvironment` var), sonra aynı dört PlayMode testi | Hepsi geçer (FB3s.3'teki kırmızı artık yok) | `fix/fb4-filo-testi` |
| FB4s.5 | FB4s.4'ten sonra `WorldMapVerticalSlice` → Play → Filo | Gerçek filo (demo etiketi yok): test bittikten sonra oturum geri gelir | `fix/fb4-filo-testi` |
#### FB4 (ui). Tek rotalı işte "Tek rota" etiketi — dal: `fix/fb4-tek-rota` → `integration/v2-isler`

Karar (sahip): şehir paneli kartında tek rotalı iş, "2 rota" ile aynı küçük etiketi alır: "Tek rota" (en "Single route", de "Eine Route"; yeni anahtar `ops.city.offer.single_route`). Yerleşim aynı: sığarsa ödül · süre yanında, sığmazsa 1. satırın sağında. Ödül · süre hiç kesilmez; "…" yalnız şehir adına gelir. Rota seçeneği hiç olmayan (eski) işte etiket yok.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB4u.1 | Test Runner (EditMode): `MapCityCardsAndJobsTypeTests` (3 çözünürlük × en/tr/de), `MapSpeedPremiumTests`, `MapSpeedPremiumViewTests` | Hepsi geçer | `fix/fb4-tek-rota` |
| FB4u.2 | Emülatörsüz: Play → Ankara'ya dokun → panelde **Rota demosunu dene** | Çankırı kartında (tek rotalı demo işi) küçük "Tek rota" etiketi, "2 rota" ile aynı boy ve stil; ödül · süre kesilmeden | `fix/fb4-tek-rota` |
| FB4u.3 | Dil en / de; 844×390, 1920×1080, 2532×1170 | "Single route" / "Eine Route"; etiket kartın içinde, yazısı tam; yalnız şehir adı "…" alabilir | `fix/fb4-tek-rota` |
| FB4u.4 | Emülatörlü (`npm run seed:emulator-offers`): Ankara'ya dokun | Tek rotalı tekliflerde "Tek rota", çok rotalılarda "N rota" | `fix/fb4-tek-rota` |

#### FB5 (sim). Sahibin tam Unity koşusundaki 19 kırmızı (sahibin klasörü 2a38cb3'teydi) — dal: `fix/fb5-kirmizi-sim` → `integration/v2-isler`

Beklentiler gevşetilmedi, test silinmedi/atlanmadı. Nedenler:
- **İ2 il kimlikleri (4f60667):** odaklanma ve işaretçi seçimi artık kanonik `tr-35-izmir` / `tr-06-ankara` verir; eski `izmir` kimliği aynı ile eşlenir. `MapFleetPanelTests`, `MapJobsPanelTests`, `MapWarehousePanelTests`, `FacilityHudAdapterTests.CargoAndCityKeys_MapToTheTables`, PlayMode `AppShellPlayModeTests.RegionNavigation…` beklentileri İ2 kimliğine çekildi.
- **Okuma sayıları:** oturum açılınca beş okuma gider (dfaa95d'den beri `getMyRoadEvents` da). `ClientJobsRuntime.ResetForTests` yol olayları okumasını sıfırlamıyordu, sayı test sırasına bağlıydı (4 ya da 5). Sıfırlama eklendi, sayılar 5 (ve `getMyRoadEvents` bir kez).
- **Silinmiş harita kabuğu:** `MapCommandShell` kurulurken de ekonomi olayına abone olur; edit modda `DestroyImmediate` OnDisable çalıştırmaz, silinmiş kabuk olayda kalıyordu (MissingReferenceException, "Initialization failed"). İşleyici artık silinmişse kendini çıkarır.
- **Giriş belirteci:** `default(ProviderToken)` (emülatör hazır değilken) `HasToken`'da NullReferenceException veriyordu; alanlar boşsa "" okunur.
- **Tesis kamerası:** 54 × 1/60 sn float toplamı 0,8999998 sn; açılış kayması bir kare uzun sürüyordu. Küçük toleransla biter.
- **Efekt kalitesi:** test Medium'u doğrudan uyguluyordu, efektler 0,5 sn'de bir ayarı okuyup High'a dönüyordu; test Medium'u oyuncu gibi ayardan seçer.
- **Model seti:** "Build Low-Poly Models" (cbc91a0) `Models/Pallet.prefab`, `Models/WarehouseBase.prefab` yazar; set bunları, testler başka klasöre baksa da "tasarımcı seçimi" sayıp tutuyordu. Modeller klasöründeki yuva adlı dosya artık bırakılmış model sayılır; testler yine ilkel varsayılanlarla kurar, sonra gerçek modelleri geri koyar.
- **Açık karar:** `MapJobDetailButtonsPlayModeTests` — adım sekmeleri kaydırılan ayrıntının içinde; "Araç ve sürücü" sekmesi ayrıntıyı seçiciye kaydırınca sekmeler görünümün üstünde kalıyor, "Yola çık" sekmesine dokunulamıyor. Öneri: adım sekmeleri kaydırınca ayrıntının üstünde sabit kalsın. Hata mesajı artık dokunuş noktası, kaydırma ve geometriyi yazar.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB5s.1 | Test Runner (EditMode): `ClientJobsRuntimeTests`, `EmulatorAuthTestGateTests`, `ClientApiFoundationTests`, `OwnerFeedback2Tests`, `AccountTests` | Hepsi geçer, tek tek ya da tümü birlikte çalıştırılınca da | `fix/fb5-kirmizi-sim` |
| FB5s.2 | EditMode: `MapFleetPanelTests`, `MapJobsPanelTests`, `MapWarehousePanelTests`, `FacilityHudAdapterTests` | Hepsi geçer | `fix/fb5-kirmizi-sim` |
| FB5s.3 | EditMode: `FacilityCameraFeelTests`, `FacilityEffectsTests`, `FacilityModelKitTests`, `FacilitySceneSetupTests` (Low-Poly modeller kurulu olsa da) | Hepsi geçer; sonra Facility sahnesi yine kurulu modellerle açılır | `fix/fb5-kirmizi-sim` |
| FB5s.4 | PlayMode: `AppShellPlayModeTests` | Geçer | `fix/fb5-kirmizi-sim` |
| FB5s.5 | PlayMode: `MapJobDetailButtonsPlayModeTests` | Açık karar: kalırsa mesajdaki "detail scrolled to …" ve geometri satırını ilet | `fix/fb5-kirmizi-sim` |
#### FB5 (ui). Sahibin tam Unity koşusundaki 22 kırmızı ui testi (koşu 2a38cb3 üzerindeydi) — dal: `fix/fb5-kirmizi-ui` → `integration/v2-isler`

Ortak neden: Edit Mode'da Unity, `[ExecuteAlways]` olmayan bileşenlerde `OnEnable`/`OnDisable` çağırmaz. `OnEnable`'da bağlanan `LocalizedString.StringChanged` ve store olayları testlerde hiç gelmez, metin boş kalır ("Sound" → ""). Ayarlar paneli artık açılışta ve dil değişince metni yüklü tablodan doğrudan yazar (hesap satırları gibi); `SetOpen(false)` sürgüdeki kaydedilmemiş sesi kaydeder. Şehir paneli rota seçimini paneli gösterirken de dinler; yol olayı katmanı store sürümüne bakar. Oyundaki (Play mode) davranış değişmez. Karadeniz etiketi 81 il plakalarına çarpmasın diye Trabzon–Rize kuzeyine (39.5° D, 41.95° K) taşındı.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB5u.1 | Test Runner (EditMode): `AppSettingsAudioTests`, `AppSettingsEffectsTests`, `AppShellTests`, `MapCommandShellTests`, `MapRouteChoiceViewTests`, `MapCityPanelFeedbackTests`, `MapCityCardsAndJobsTypeTests`, `MapIos04aTests`, `MapWaterLabelTests`, `UiFeelTests` | Hepsi geçer | `fix/fb5-kirmizi-ui` |
| FB5u.2 | EditMode: `MapTopHudTests.ProtectedFiles_UnchangedAndNoFakeChrome` | Ana klasördeki `ProjectSettings/ProjectSettings.asset` değişikliği (cloudProjectId, projectName, organizationId) geri alınınca geçer; değişiklik dururken kırmızı kalması doğru | ortam |
| FB5u.3 | EditMode: `MapCompositingTests.Labels_StayAboveTheirMarkers_AcrossPanAndZoom` | Game görünümü açık ve en az 200×200 piksel iken geçer (koşuda `Screen.height` 72 idi) | ortam |
| FB5u.4 | EditMode: `RewardFeelTests` | `PressFeel_…` geçer. `Fly_EndsOnTheLgcSlotAtAllThreeResolutions` açık karar (rapora bak) | `fix/fb5-kirmizi-ui` |
| FB5u.5 | PlayMode: `AppShellPlayModeTests.MapAndCompany_TenCyclesKeepOneEventSystemAndTheRequestedLayout` | Geçer (Marketplace / Pazar / Marktplatz; b5565e7'den beri) | `integration/v2-isler` |
| FB5u.6 | Emülatörsüz: Play → Ayarlar → dili tr / de yap | Ses, Müzik, Ses efektleri, Titreşim, Efekt kalitesi ve Açık/Kapalı hemen yeni dilde | `fix/fb5-kirmizi-ui` |
| FB5u.7 | Ayarlar'da müzik sürgüsünü sürüklerken paneli kapat, tekrar aç | Son değer kalır | `fix/fb5-kirmizi-ui` |
| FB5u.8 | Play → Türkiye görünümü (2868×1320 ve 1920×1080) | "Karadeniz" Trabzon–Rize'nin kuzeyinde, hiçbir şehir plakasının üstünde değil | `fix/fb5-kirmizi-ui` |
| FB5u.9 | Play → Ankara → **Rota demosunu dene** → Yalova → Kabul Et → Yola çık | Kart teslimat görünümüne geçer ve "Yola çıktı" mesajını gösterir | `fix/fb5-kirmizi-ui` |

#### FB6 (sim). Sahibin c2a30b0 koşusundaki 7 kırmızı ve sabit adım sekmeleri — dal: `fix/fb6-kirmizi-sim` → `integration/v2-isler`

Beklentiler gevşetilmedi, test silinmedi/atlanmadı. Nedenler:
- **Ayırma testleri (3):** `AudioPreferencesTests`, `FacilityEffectsSettingsTests`, `MapTurkeyNetworkTests.Route_…` ölçülen kodu ilk kez ölçüm içinde çalıştırıyordu. Bu üç testin ölçülen bloğu sabit metin içeren tek bloklar; ilk çalıştırmada JIT derlemesi ve metin yüklemesi bir kez bellek ayırır, okuma ayırmaz. Ölçülen blok bir kez önceden çalıştırılır, sonra aynı blok ölçülür; her okuma hâlâ sıfır ayırmalı.
- **Kabulden sonra "Araç ve sürücü" (sahibin fb3 a kararı):** seçici oyuncunun boş tırını ve sürücüsünü kendisi seçtiği için kart hemen "Yola çık" adımına geçiyordu. İş kartının gönderdiği kabul başarılı olunca "Araç ve sürücü" geçerli kalır; oyuncu seçici düğmesine, "Yola çık" sekmesine ya da Yola çık'a dokununca ilerler.
- **LIVE_HOLD altında kabul:** komut, Functions çağrısından önce bekletmede reddediliyordu ama iş kartı "gönderildi" diyordu (analitik de). Hemen reddedilen kabul artık gönderilmiş sayılmaz.
- **Varış satırı:** test Türkçe metinleri editörün dilinin (İngilizce) saat biçimiyle karıştırıyordu ("Varışa 3 min (5:33 PM)"). Test o adım için Türkçe dili seçip geri alır.
- **Sahibin kararı 1 (sabit adım sekmeleri):** iş kartının adım sekmeleri ayrıntı kaydırılınca üstte sabit kalır ve her zaman dokunulur. Sekme satırı ayrıntının görünümünde, kaydırılan içerikten sonra çizilir; yerine kadar kart içindeki yerinde durur, geçince üstte arka planıyla sabitlenir. Sekmeyle kaydırılan seçici ve Yola çık düğmesi sekmelerin altına gelir.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB6s.1 | Test Runner (EditMode): `AudioPreferencesTests`, `FacilityEffectsSettingsTests`, `MapTurkeyNetworkTests`, `OwnerFeedback2Tests`, `OwnerFeedback3Tests`, `MapRouteChoiceViewTests` | Hepsi geçer (yeni: `OwnerFeedback2Tests.StepTabs_StayAtTheTopOfTheScrolledDetailAndTakeTaps`) | `fix/fb6-kirmizi-sim` |
| FB6s.2 | PlayMode: `MapJobDetailButtonsPlayModeTests` | Geçer; kabulden sonra üç sekme de en üstteki isabet | `fix/fb6-kirmizi-sim` |
| FB6s.3 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** → Yalova → Kabul Et | Ayrıntı seçiciye kayar; sekmeler üstte sabit, "Araç ve sürücü" geçerli | `fix/fb6-kirmizi-sim` |
| FB6s.4 | Aynı kartta ayrıntıyı parmakla aşağı/yukarı kaydır, sonra sırayla Rota / Araç ve sürücü / Yola çık sekmelerine dokun | Sekmeler kaydırırken üstte kalır, altından içerik görünmez; her sekme kendi bölümüne kaydırır, bölüm sekmelerin altında görünür | `fix/fb6-kirmizi-sim` |
| FB6s.5 | Seçicide başka bir tır ya da sürücü seç | "Yola çık" geçerli adım olur | `fix/fb6-kirmizi-sim` |
| FB6s.6 | Emülatörlü, canlı komutlar bekletmede (LIVE_HOLD): bir teklifte Kabul Et | Bekletme satırı görünür; kart Rota adımında kalır, ayrıntı kaymaz | `fix/fb6-kirmizi-sim` |
#### FB6 (ui). Sahibin c2a30b0 koşusundaki 10 kırmızı ui testi — dal: `fix/fb6-kirmizi-ui` → `integration/v2-isler`

Şehir kartında rota etiketi ("3 routes") ve kar tanesi, 2532×1170'te (sağ güvenli alan payı paneli daraltıyor) varış yerine yalnız "→…" bırakıyordu. Etiket artık 1. satıra ancak varış yeri "→ " ve ilk üç harfini sığdırabiliyorsa çıkar; sığmıyorsa 2. satırın altında kendi kısa satırına, sağa geçer. Diğerleri eski test (Almanca yüzdede bölünmez boşluk U+00A0, Ankara'dan 4 demo iş), ortam (Editör görünüm boyu) ya da sahibin kararları (ödül parçası 0.001 tolerans, Karadeniz yeni yerinde kalır).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB6u.1 | Test Runner (EditMode): `AppSettingsAudioTests`, `MapCityCardsAndJobsTypeTests`, `MapCityPanelFeedbackTests`, `MapRouteChoiceViewTests`, `MapCountryLabelTests`, `MapWaterLabelTests`, `RewardFeelTests` | Hepsi geçer | `fix/fb6-kirmizi-ui` |
| FB6u.2 | Önce Game sekmesini görünür yap, çözünürlüğü Full HD (1920×1080) seç, bir kez tıkla; sonra EditMode: `MapCompositingTests.Labels_StayAboveTheirMarkers_AcrossPanAndZoom` | Geçer. Görünüm 200 pikselden kısaysa mesaj ne açılacağını söyler (koşuda `Screen.height` 72 idi) | ortam |
| FB6u.3 | Emülatörsüz: Play, 2532×1170 → Ankara → **Rota demosunu dene** | 4 kart (Yalova, Kayseri, Antalya, Çankırı). Hiçbir kartta varış yeri yalnız "→…" değil. Etiket 1. satıra sığmazsa 2. satırın altında sağda | `fix/fb6-kirmizi-ui` |
| FB6u.4 | Aynı ekranda dili de yap → Ayarlar → Müzik sürgüsü | Değer "50 %" (yüzde işareti sayıdan ayrı satıra düşmez) | `fix/fb6-kirmizi-ui` |
| FB6u.5 | Play → Türkiye görünümü, 932×430 | "Karadeniz" gösterilmez (kıyı plakalarına yer veriyor); 1920×1080 ve 2868×1320'de Trabzon–Rize kuzeyinde görünür. **13 Aralık kararıyla değişti:** bkz. "Deniz adları" (DA.4–DA.6) | `fix/fb6-kirmizi-ui` |
#### FB7 (sim). Sahibin 41f8050 koşusundaki 1 kırmızı sim testi — dal: `fix/fb7-kirmizi-sim` → `integration/v2-isler`

`OwnerFeedback2Tests.Accept_UnderLiveHoldLeavesTheCardOnTheRouteStep` (sınıf b, test verisi): FB6'dan sonra kabul doğru reddediliyor. Ancak testin canlı teklifinde `routeOptions` yoktu. Rota seçeneği olmayan (v1/v2) sözleşmede iş kartı tasarım gereği hiç gösterilmez; bu yüzden kart kabulden önce de Rota adımında değildi. FB6'nın sabit sekme ve `FocusAssignStep` değişiklikleri sebep değil: reddedilen kabul odak koymaz ve kartın adımını değiştirmez. Testin teklifi artık v4 sözleşmesi gibi tek rota seçeneği taşıyor (`rt-06-16-shortest`). Test kabulden önce de kartın gösterildiğini ve Rota adımında olduğunu doğruluyor. Ürün kodu değişmedi.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB7s.1 | Test Runner (EditMode): `OwnerFeedback2Tests` | Hepsi geçer, `Accept_UnderLiveHoldLeavesTheCardOnTheRouteStep` dahil | `fix/fb7-kirmizi-sim` |
| FB7s.2 | Emülatörlü, canlı komutlar bekletmede (LIVE_HOLD): bir teklif aç → Kabul Et | Bekletme satırı görünür; kart Rota adımında kalır, ayrıntı kaymaz | `fix/fb7-kirmizi-sim` |

#### FB7 (ui). Sahibin 41f8050 koşusundaki 2 kırmızı ui testi — dal: `fix/fb7-kirmizi-ui` → `integration/v2-isler`

Şehir kartında rota etiketi 1. satıra ya da kendi satırına geçince "reward · duration" küçülebiliyordu, ama etiket kartın küçük boyunda (29) kalıyordu. Artık etiket bu durumda 2. satırla birlikte küçülür; her yerde 2. satırdan büyük değildir, metni yine tamdır. `MapCompositingTests` artık Editör görünümüne bakmaz: 1920×1080'i kendisi kurar (kamera, katman görünümü, güvenli alan `PosedSafeArea`, tuval ölçeği). Etiketlerin işaretlerin üstünde kalma doğrulamaları aynen sıkıdır.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB7u.1 | Test Runner (EditMode): `MapCityCardsAndJobsTypeTests.CityCards_ColdIsOnlyTheIconAndRoutesAreASmallTag_ThreeResolutionsEnTrDe` | Geçer | `fix/fb7-kirmizi-ui` |
| FB7u.2 | Game sekmesi kapalı ya da küçükken EditMode: `MapCompositingTests.Labels_StayAboveTheirMarkers_AcrossPanAndZoom` | Geçer (görünüm boyundan bağımsız) | `fix/fb7-kirmizi-ui` |
| FB7u.3 | Emülatörsüz: Play, 2532×1170 → Ankara → **Rota demosunu dene**, dil en/tr/de | Rota etiketi ("3 routes" / "3 rota" / "3 Routen") hiçbir kartta ödül · süre yazısından büyük değil; metni tam | `fix/fb7-kirmizi-ui` |
| FB7u.4 | Play, 1920×1080 → Türkiye görünümü, kaydır ve yakınlaştır | Şehir adları işaretlerinin yanında kalır | `fix/fb7-kirmizi-ui` |

#### Kabul → Yola çık (sim). Sahibin 13 Aralık kararı — dal: `feat/kabul-yola-cik` → `integration/v2-isler`

Kabul başarılı olunca seçici oyuncunun boştaki tırını **ve** sürücüsünü bulduysa kart doğrudan "Yola çık" adımına geçer: adım geçerli olur, ayrıntı bu adıma kayar. Adımda seçilen ikili tek satırda görünür, yanında **Değiştir** düğmesi vardır. Bu karar fb3 a'nın yerini alır (fb3 a: kabulden sonra "Araç ve sürücü" adımı geçerli kalıyordu). Filo okuma modelinde plaka ya da kişi adı yok; bu yüzden satır, Filo panelindeki adları kullanır ("Kamyon 1 · Sürücü 1" / "Truck 1 · Driver 1" / "Lkw 1 · Fahrer 1"). İş dorse istiyorsa dorse de satıra eklenir. **Değiştir** ("Change", "Ändern") kartı "Araç ve sürücü" adımına döndürür ve seçiciye kaydırır; komut göndermez. Oyuncu bir araç seçince, "Yola çık" sekmesine dokununca ya da yola çıkınca kart yeniden "Yola çık" adımına geçer. Seçici ikisini birden bulamazsa kart eskisi gibi "Araç ve sürücü" adımında kalır. LIVE_HOLD'un reddettiği kabulde kart Rota adımında kalır.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| KY.1 | Test Runner (EditMode): `OwnerFeedback2Tests`, `AcceptToDepartTests`, `MapRouteChoiceViewTests`, `MapCityPanelFeedbackTests` | Hepsi geçer. Yeniler: `Accept_DemoSuccessWithTruckAndDriverPickedGoesStraightToTheDepartStep`, `Accept_DemoSuccessWithoutAFreeTruckAndDriverStaysOnTheTruckAndDriverStep`, `AcceptToDepartTests.*` (3 çözünürlük × en/tr/de) | `feat/kabul-yola-cik` |
| KY.2 | PlayMode: `MapJobDetailButtonsPlayModeTests` | Geçer. Kabulden sonra "Yola çık" geçerli adımdır; üç sekme, Değiştir ve Yola çık en üstteki isabettir. Değiştir'e tıklayınca "Araç ve sürücü" adımı geçerli olur ve seçici en üstteki isabettir | `feat/kabul-yola-cik` |
| KY.3 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** → Yalova → Kabul Et | Kart "Yola çık" adımına geçer, ayrıntı bu adıma kayar. "Kamyon 1 · Sürücü 1" satırı, yanında Değiştir, altında Yola çık görünür | `feat/kabul-yola-cik` |
| KY.4 | Aynı kartta Değiştir | "Araç ve sürücü" geçerli adım olur, ayrıntı seçiciye kayar, özet satırı kaybolur; hiçbir komut gönderilmez | `feat/kabul-yola-cik` |
| KY.5 | Seçicide bir tır ya da sürücü seç (ya da "Yola çık" sekmesine dokun) | Kart yeniden "Yola çık" adımına geçer, özet satırı görünür | `feat/kabul-yola-cik` |
| KY.6 | Yalova ve Kayseri'yi yola çıkar, sonra Antalya → Kabul Et | Boş tır ya da sürücü yok: kart "Araç ve sürücü" adımında kalır, ayrıntı seçiciye kayar, özet satırı yok | `feat/kabul-yola-cik` |
| KY.7 | 844×390, 1920×1080 ve 2532×1170'te dili en/tr/de yap, KY.3'ü tekrarla | Özet tek satır; gerekirse yalnız adların sonu "…" olur. Değiştir tam okunur ve Yola çık ile aynı yükseklikte | `feat/kabul-yola-cik` |
| KY.8 | Emülatörlü, canlı komutlar bekletmede (LIVE_HOLD): bir teklif → Kabul Et | Bekletme satırı görünür; kart Rota adımında kalır, ayrıntı kaymaz | `feat/kabul-yola-cik` |
#### Deniz adları (ui). Sahibin 13 Aralık kararı — dal: `feat/deniz-isimleri` → `integration/v2-isler`

Haritadaki her denizin adı var: Karadeniz, Akdeniz, Ege Denizi, Marmara Denizi (en Black Sea, Mediterranean Sea, Aegean Sea, Sea of Marmara; de Schwarzes Meer, Mittelmeer, Ägäisches Meer, Marmarameer). Karadeniz ve Akdeniz denizin ortasından geçen şeritlerde, denizin ekranda görünen kısmının ortasında durur; harfler aralıklı, ad şeridin yaklaşık %60'ını kaplar (kıyıya yapışmaz; 39,5°D kıyı yeri kaldırıldı). Ege orta boy, önce İkarya–Patmos–Nakşa arasındaki boşlukta. Marmara küçük, yalnız Türkiye görünümünden daha yakında. Büyük denizler daha uzaktan, Ege Türkiye görünümünden önce, Marmara en son görünür. Hiçbir ad şehir işaretinin ya da plakasının, rota çizgisinin (teslimatlar ve rota önizlemesi), yol olayı simgesinin ya da sol alttaki ulaşım düğmesinin üstüne gelmez; çakışırsa sıradaki yere geçer, yer yoksa o yakınlıkta gizlenir. Telefonlarda (844×390, 932×430, 2868×1320) Türkiye görünümü Karadeniz'i üst barın altında kestiği için "Karadeniz" orada gizli, bir adım uzaklaşınca denizin ortasında görünür.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| DA.1 | Test Runner (EditMode): `MapSeaNameTests`, `MapWaterLabelTests`, `MapIos04aTests.BlackSea_SitsInTheMiddleOfTheSeaAndYieldsToCities` | Hepsi geçer | `feat/deniz-isimleri` |
| DA.2 | PlayMode: `MapWaterLabelPlayModeTests` | Geçer; deniz adları dokunuşu engellemez | `feat/deniz-isimleri` |
| DA.3 | Emülatörsüz: Play, 1920×1080 → Türkiye görünümü, dil tr / en / de | "Karadeniz" Kırım ile Sinop arasında denizin ortasında, harfleri aralıklı ve geniş; "Akdeniz" Girit ve Kıbrıs'ın güneyinde, ortada, geniş; "Ege Denizi" adalar arasında daha küçük; "Marmara Denizi" görünmez. Hiçbiri şehir adına, plakasına ya da sol alttaki ulaşım düğmesine değmez | `feat/deniz-isimleri` |
| DA.4 | Aynı, 2868×1320 ve 932×430 | "Akdeniz" Rodos–Kıbrıs arasındaki şeritte, "Ege Denizi" adalar arasında; "Karadeniz" gizli (üst barın altında kalıyor) | `feat/deniz-isimleri` |
| DA.5 | Aynı, 844×390 | tr'de "Akdeniz" ve "Ege Denizi" görünür; en/de'de uzun ad sığmazsa gizlenir, hiçbir şeyin üstüne binmez | `feat/deniz-isimleri` |
| DA.6 | Telefon çözünürlüklerinde Türkiye görünümünden bir adım uzaklaş (iki parmakla küçült) | "Karadeniz" denizin ortasında belirir, Akdeniz de görünür kalır | `feat/deniz-isimleri` |
| DA.7 | İstanbul'a en yakına kadar yaklaş (844×390, 1920×1080, 2868×1320) | "Marmara Denizi" küçük harflerle denizin içinde, İstanbul, Yalova, Bursa ve Tekirdağ plakalarına değmez. **13 Aralık kararıyla güncellendi:** bkz. "Marmara ve devlet yolları" (MD.1–MD.4) | `feat/deniz-isimleri` |
| DA.8 | Ankara → **Rota demosunu dene** → bir iş aç, rotalar görünürken haritaya bak; Avrupa ve Dünya görünümlerine geç | Rota çizgileri ve yol olayı simgeleri üstünde deniz adı yok; Avrupa'da Akdeniz/Karadeniz, Dünya'da okyanus adları önceki gibi | `feat/deniz-isimleri` |
| DA.9 | Emülatörlü (Emulator Auth Test girişi): Play → aktif teslimatı olan hesap | Teslimat rota çizgisi ve araç ikonu deniz adlarıyla çakışmaz | `feat/deniz-isimleri` |
#### Plaka ve sürücü adı (sim). Sahibin 13 Aralık kararı — dal: `feat/ozet-plaka-surucu` → `integration/v2-isler`

"Yola çık" adımındaki özet satırı (`ManagementJobsRouteCrew`) ve "Araç ve sürücü" seçicisinin satırları backend'in kurgusal plakasını ve sürücü adını gösterir: `06 LX 001 · Murat K.`. Değerler `getMyFleetState` item'larının opsiyonel `plate` (yalnız tır) ve `driverName` (yalnız sürücü) alanlarından gelir (FLEET_CONTRACT "Plaka ve sürücü adı eki", backend dalı `feat/filo-plaka-surucu`); sözleşmenin `candidateAssets[].assetId` değeri filo item'ıyla eşlenir. İstemci plaka ya da ad üretmez. Alan yoksa, biçimi bozuksa (plaka `^06 LX [0-9]{3}$` değil ya da `000`; ad boş, 32 karakterden uzun ya da kontrol karakterli) veya yanlış türdeyse (sürücüde plaka, tırda ad) okuma bozulmaz, yalnız o alan düşer: özet o parça için eski adı ("Kamyon 1", "Sürücü 1"), seçici satırı eski tür adını ("Kamyon", "Sürücü") gösterir. Dorse satırı ve Filo paneli değişmez. Demo verileri (rota demosu, Filo demosu, editör fixture'ları) aynı biçimde kurgusal değerler taşır: rota demosu `06 LX 001 · Murat K.` ve `06 LX 002 · Zeynep A.`.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| PS.1 | Test Runner (EditMode): `FleetPlateDriverNameTests` | 6 test geçer: alanlı/alansız ayrıştırma, bozuk ve yanlış türdeki değerlerin düşmesi, özetin alan başına geri düşmesi, demo değerlerinin biçimi | `feat/ozet-plaka-surucu` |
| PS.2 | Test Runner (EditMode): `MapJobsCandidateTests`, `AcceptToDepartTests`, `OwnerFeedback2Tests` | Hepsi geçer. Yeniler: `Picker_ShowsTheBackendPlateAndDriverName_InEveryLocale`, `Picker_FallsBackToTheKindPerMissingField`, `Picker_ALongDriverNameEndsWithEllipsis_ThePlateStaysWhole`; `AcceptToDepartTests` özet beklentisi artık `06 LX 001 · Murat K.` ve seçici satırları da 3 çözünürlükte sığar | `feat/ozet-plaka-surucu` |
| PS.3 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** → Yalova → Kabul Et | Özet satırı `06 LX 001 · Murat K.`, yanında Değiştir; en/tr/de'de aynı | `feat/ozet-plaka-surucu` |
| PS.4 | Aynı kartta Değiştir | Seçici satırlarında `Murat K.` ve `06 LX 001` görünür (önceden "Sürücü" ve "Kamyon") | `feat/ozet-plaka-surucu` |
| PS.5 | Yalova'yı yola çıkar, Kayseri → Kabul Et | Özet `06 LX 002 · Zeynep A.` | `feat/ozet-plaka-surucu` |
| PS.6 | 844×390, 1920×1080, 2532×1170'te PS.3–PS.4 | Özet ve seçici satırları tek satır; plaka hep tam, gerekirse yalnız adın sonu "…" | `feat/ozet-plaka-surucu` |
| PS.7 | Emülatörlü, backend `feat/filo-plaka-surucu` ile (Emulator Auth Test girişi): kabul edilmiş bir sözleşme aç | Özet `06 LX 001 · <ad>` (ad backend'in türettiği, ör. `Murat K.`); seçicide aynı plaka ve ad | `feat/ozet-plaka-surucu` |
| PS.8 | Emülatörlü, alanları göndermeyen eski backend (`integration/v2-isler`) ile aynı adım | Özet "Kamyon 1 · Sürücü 1", seçici "Kamyon"/"Sürücü"; hata yok | `feat/ozet-plaka-surucu` |

#### Deniz adları ve gri yollar (ui). Sahibin 13 Aralık cevapları — dal: `feat/deniz-yol-engeli` → `integration/v2-isler`

Haritadaki gri karayolu ağı (otoyol ve devlet yolu koridorları) da deniz adlarını engeller; ağ yalnız Türkiye ölçeğinde ve daha yakında göründüğü için yalnız orada engeller, Dünya görünümünde değil. Yollar teslimat rotalarıyla aynı payla (araç ikonunun yarısı + 4 px) sayılır; yalnız ekrana giren yol parçaları toplanır ve kamera ya da ekran değişmedikçe yeniden hesaplanmaz. Çakışan ad önce şeridi boyunca kayar (ortaya yakından uçlara), sonra şeridin biraz kuzeyine ya da güneyine, Ege/Marmara noktasında batıya, doğuya, güneye ya da kuzeye kayar (nokta adın içinde kalır); yer yoksa o yakınlıkta gizlenir. Karadeniz telefonun Türkiye görünümünde gizli kalır (kıyı yedeği yok); en/de uzun adlar en küçük telefonda gizlenebilir. 844×390 ve 932×430'da İstanbul'a en yakın zoomda Marmara havzası ~180 px genişliğinde; her nokta bir plakaya ya da Gelibolu/Tekirdağ kıyı yoluna değdiği için "Marmara Denizi" orada gizlenir (DA.7'nin telefon kısmı değişti); 1920×1080 ve 2868×1320'de görünür. **Sonraki kararla değişti:** Marmara için devlet yolları engel değil, telefonlarda da görünür; bkz. "Marmara ve devlet yolları".

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| DY.1 | Test Runner (EditMode): `MapSeaNameTests` (yeni: `Roads_BlockOnlyWhileTheyShow_AndOnlyThePiecesInView`, `Road_MovesTheNameAlongThenOffTheLaneThenHidesIt`, `Road_ShiftsASpotNameWestThenHidesIt`, `Roads_CollectAndChoose_AreDeterministicAndAllocateNothing`, dört ekranda), `MapWaterLabelTests`, `MapIos04aTests` | Hepsi geçer | `feat/deniz-yol-engeli` |
| DY.2 | Emülatörsüz: Play, 1920×1080 ve 2868×1320 → Türkiye görünümü, dil tr / en / de | Deniz adları gri yol çizgilerine değmez; 2868'de en "Mediterranean Sea" Anamur kıyı yolundan uzaklaşıp biraz güneye kayar | `feat/deniz-yol-engeli` |
| DY.3 | Aynı, 844×390 ve 932×430 | tr'de "Akdeniz" ve "Ege Denizi" görünür, yollara değmez ("Ege Denizi" gerekirse batıya kayar); en/de'de uzun ad gizlenebilir | `feat/deniz-yol-engeli` |
| DY.4 | İstanbul'a en yakına kadar yaklaş: 1920×1080 ve 2868×1320, sonra 844×390 ve 932×430 | Büyük ekranlarda "Marmara Denizi" denizin içinde, plakalara ve yollara değmez; ~~küçük telefonlarda gizli~~ küçük telefonlarda da görünür (MD.3) | `feat/deniz-yol-engeli` |
| DY.5 | Dünya görünümüne uzaklaş | Gri yollar görünmez, deniz/okyanus adları önceki gibi | `feat/deniz-yol-engeli` |
| DY.6 | Unity Profiler (Play, harita kaydırma/zoom) | `MapWaterLabelLayer.LateUpdate` GC Alloc 0 B | `feat/deniz-yol-engeli` |
| DY.7 | Emülatörlü: aktif teslimatı olan hesap | Deniz adları teslimat rotasına, araç ikonuna ve gri yollara binmez; çakışmada ad kayar ya da gizlenir | `feat/deniz-yol-engeli` |

#### Marmara ve devlet yolları (ui). Sahibin 13 Aralık kararı — dal: `feat/marmara-devlet-yolu` → `integration/v2-isler`

Yalnız "Marmara Denizi" adı için gri devlet yolları (devlet yolu sınıfı koridorlar) engel değildir; otoyollar engellemeye devam eder. Diğer engeller aynen kalır: plakalar, şehir işaretleri ve adları, teslimat rotaları, rota önizlemesi, yol olayı simgeleri, ulaşım düğmesi. Marmara'nın yazı boyutu küçültülmedi. Diğer denizleri her iki yol sınıfı da engellemeye devam eder. Kare başına bellek ayırma yok. Sonuç (İstanbul'a en yakın zoom, motorsuz test pozları): 844×390 ve 932×430'da ad son noktada (Marmara Adası'nın batısı, kaymasız) görünür ve Edirne–Çanakkale (`e-22-17`) ile Tekirdağ–Çanakkale (`e-59-17`) devlet yollarının, yani Gelibolu kıyı yollarının üstüne biner; plakalara, otoyollara ve rotalara değmez. 1920×1080'de ilk noktada, 2868×1320'de ilk noktanın biraz batısında görünür; ikisinde de hiçbir yola değmez (önceki yerleşimle aynı).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| MD.1 | Test Runner (EditMode): `MapSeaNameTests` (yeni: `StateRoads_DoNotBlockMarmara_MotorwaysDo_OtherSeasKeepClearOfBoth`; değişen: `ZoomedOnIstanbul_ShowsASmallMarmara` dört ekranda), `MapWaterLabelTests`, `MapIos04aTests` | Hepsi geçer | `feat/marmara-devlet-yolu` |
| MD.2 | Emülatörsüz: Play, 1920×1080 ve 2868×1320 → İstanbul'a en yakına kadar yaklaş, dil tr / en / de | "Marmara Denizi" küçük, denizin içinde; plakalara ve gri yollara değmez (öncekiyle aynı) | `feat/marmara-devlet-yolu` |
| MD.3 | Aynı, 844×390 ve 932×430 | "Marmara Denizi" artık görünür, Marmara Adası'nın batısında; Gelibolu/Tekirdağ kıyısındaki ince gri devlet yolunun üstüne binebilir, plakalara, otoyollara ve şehir adlarına değmez; yazı boyutu büyük ekranlardakiyle aynı oranda | `feat/marmara-devlet-yolu` |
| MD.4 | Türkiye görünümü, tüm ekranlar | Karadeniz, Akdeniz ve Ege adları önceki gibi; hiçbir gri yola (devlet yolu dahil) değmez | `feat/marmara-devlet-yolu` |
| MD.5 | Ankara → **Rota demosunu dene** → İstanbul/Tekirdağ yönünde bir iş aç, rotalar görünürken İstanbul'a yaklaş | Rota çizgisi Marmara adının altından geçiyorsa ad kayar ya da gizlenir (rotalar engel olmaya devam eder) | `feat/marmara-devlet-yolu` |
| MD.6 | Unity Profiler (Play, İstanbul çevresinde kaydırma/zoom) | `MapWaterLabelLayer.LateUpdate` GC Alloc 0 B | `feat/marmara-devlet-yolu` |
| MD.7 | Emülatörlü: aktif teslimatı İstanbul çevresinden geçen hesap | Teslimat rotası ve araç ikonu Marmara adının altında kalmaz | `feat/marmara-devlet-yolu` |

### FB8: Anlamlı rota seçenekleri (backend, `route_choice_v3`) — dal: `feat/fb8-rota-ayrimi`

Sahibin 5. Unity testi: Ankara → Yalova'da "En hızlı" yalnız 2 sn kazandırıyordu. Yeni havuzlar `lc_dev_contract_v6`: "En hızlı" yalnız en kısa rotadan en az %10 hızlıysa (o zaman hız primi %15, kartta görünür), "Otoyolsuz" yalnız en az %3 daha çok para bırakıyorsa sunulur. İstemci değişmedi. Ayrıntı: `docs/design/v2-ekonomi-tablosu.md` "FB8".

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB8.1 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** | Önceki gibi (demo veri, değişiklik yok) | `feat/fb8-rota-ayrimi` |
| FB8.2 | Emülatörlü: emülatörü yeniden başlat, `npm run seed:emulator`, `seed:emulator-player`, `seed:emulator-offers` → Play → Ankara şehir paneli / İşler | Teklifler `lc_dev_contract_v6`; "En hızlı" kartı görünüyorsa süresi en kısadan belirgin kısa (≥ %10) ve "Hız primi +…" satırı var; Ankara → Yalova işinde yalnız "En kısa" ve "Otoyolsuz" | `feat/fb8-rota-ayrimi` |
| FB8.3 | Aynı, "Otoyolsuz" seçeneği olan bir iş | Otoyolsuz kartının neti en kısa rotanınkinden belirgin fazla (≥ %3), süresi uzun | `feat/fb8-rota-ayrimi` |
| FB8.4 | Aynı, yakın Ankara işi (ilk kart) | Çoğu zaman tek rota (önceki gibi) | `feat/fb8-rota-ayrimi` |
| FB8.5 | FB8'den önce seed'lenmiş emülatörde v5 teklifi kabul edilmiş hesap | v5 sözleşme eski seçenek ve primiyle başlar, varır, ödenir | `feat/fb8-rota-ayrimi` |
#### fb8 (sim): Tek dokunuşla iş ve yoldaki tırlar. Sahibin 9b24db2 testi, madde 1–2 — dal: `feat/fb8-tek-dokunus-tir` → `integration/v2-isler`

**1. Tek dokunuşla iş:** Şehir panelindeki bir işe ya da küçük (kompakt) İşler listesindeki bir satıra dokununca doğrudan büyük iş ekranı o işte açılır (rota, araç ve sürücü, yola çık). Ara kompakt panel ve büyütme düğmesi yok. Büyük ekranın kapat (X), geri ve panelin kendi kapat düğmesi oyuncuyu geldiği yere döndürür: şehir panelinden açıldıysa şehir paneline, kompakt listeden açıldıysa kompakt listeye. Kamera hiç oynamaz (konum ve zoom aynı, yeniden odaklama yok). İşler sekmesinden büyük açılan listede geri eskisi gibi listeye döner. "Kalkışı göster" / "Varışı göster" eskisi gibi paneli katlar ve kamerayı kaydırır; bu açık bir kaydırma olduğu için sonrasında geri dönüş hafızası silinir. Oyuncu büyüt/küçült düğmesine kendisi basarsa da dönüş hafızası silinir.

**2. Yoldaki tırlar:** Her aktif teslimatın tırı haritada `local_shipping` simgesiyle turuncu rota çizgisi üzerinde durur. Yeri yalnız backend zamanlarından gelir: planın düğüm zamanları (`plan.nodeTimes`, ROUTE_CHOICE_CONTRACT "İstemci aracı bunlarla çizer") varsa iki düğüm arasında, yoksa `startedAt` ile `expectedArrivalAt` arasında, backend saatine göre (`ClientServerClock`; rota demosunda demonun kendi saati) rota geometrisi boyunca ara değerlenir; yalnız gösterimdir. `arrivalReady` olunca varışta bekler. Zamanı olmayan eski teslimatlar ve mod demosu eski "yolda" döngüsünü korur. Simge her zoomda ve her ekranda aynı boyda kalır (26 nokta); bir şehir adı plakasının üstüne gelirse yolun yanına kayar, yer yoksa o an gizlenir (şehir adı kazanır). Dokunma alanı 52 noktalık daire. Şehir işaretine yapılan dokunuş tırdan önce gelir (şehirde bekleyen tır şehrin dokunuşunu almaz). Tıra dokununca küçük kart: `06 LX 001 · Murat K.` (getMyFleetState `plate` / `driverName`; yoksa genel "Kamyon"), `Ankara → Yalova`, `Varışa 12 dk (17:42)` (ortak geri sayım ve Türkiye saati). Kart 5 sn görünür, tırı izler, solar; geri sayım dakikası değişince güncellenir. Efekt kalitesi Düşük: tır görünür kalır, çizgi bir anda çizilir ve tır 5 sn'lik adımlarla ilerler. Rota demosunun teslimatları da görünür. Kare başına bellek ayırma yok. Sözleşme değişikliği yok: `startedAt`, sürücü varlığı, `plate` ve `driverName` zaten okumada vardı.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB8.1 | Test Runner (EditMode): `MapOneTapJobTests` (3 test, 3 çözünürlük), `MapTruckOnRoadTests` (11 test), `MapTruckMathTests` (3 test) | Hepsi geçer | `feat/fb8-tek-dokunus-tir` |
| FB8.2 | Test Runner (EditMode): `MapRouteTests`, `MapRouteChoiceViewTests`, `MapTurkeyNetworkTests`, `MapRouteChoiceTests`, `MapJobsPanelTests`, `MapJobsLandscapeTests`, `UnityMessageSignatureTests` | Hepsi önceki gibi geçer | `feat/fb8-tek-dokunus-tir` |
| FB8.3 | Test Runner (PlayMode): `MapOneTapJobPlayModeTests` (2 test), `MapJobDetailButtonsPlayModeTests` | Hepsi geçer (ekran testte 1920×1080 olarak verilir, Game view'a bağlı değil) | `feat/fb8-tek-dokunus-tir` |
| FB8.4 | Emülatörsüz: Play → Ankara'ya dokun → **Rota demosunu dene** → şehir panelinde Yalova işine bir kez dokun | Büyük iş ekranı doğrudan Yalova'da açılır; rota, araç ve sürücü, yola çık adımları görünür; büyütme düğmesine basmak gerekmez | `feat/fb8-tek-dokunus-tir` |
| FB8.5 | Aynı ekranda X'e (ya da dar ekranda Geri'ye) bas | Ankara şehir paneline dönülür; harita aynı yerde ve aynı zoomda (kayma, yeniden odaklanma yok) | `feat/fb8-tek-dokunus-tir` |
| FB8.6 | Haritayı biraz kaydırıp yakınlaştır, sonra FB8.4–FB8.5'i tekrarla; bir kez de panelin sağ üstteki kapat düğmesiyle çık | Her seferinde şehir paneline dönülür, harita oyuncunun bıraktığı yerde kalır | `feat/fb8-tek-dokunus-tir` |
| FB8.7 | Alt çubuktaki işler şeridine dokun (kompakt İşler listesi) → bir satıra dokun → Geri / X | Satır doğrudan büyük ekranı açar; geri kompakt listeye döner; harita oynamaz | `feat/fb8-tek-dokunus-tir` |
| FB8.8 | Büyük iş ekranında "Kalkışı göster" / "Varışı göster" | Eskisi gibi panel katlanır ve kamera şehre kayar | `feat/fb8-tek-dokunus-tir` |
| FB8.9 | Rota demosunda Yalova'yı kabul et → Yola çık → paneli kapat | Turuncu rota çizilir, tır simgesi Ankara'dan çıkar ve süre ilerledikçe rota boyunca yavaşça ilerler (döngü değil); demo yolculuğu ~3,5 dk (kar gecikmesiyle ~4,5 dk) sürer, varışta Yalova'da bekler. Demoda kar gecikmesi 12. sn'de eklenince tır çok az geri gelebilir; demoda rota değiştirmek yolculuğu Ankara'dan yeniden başlatır (demonun sadeleştirmesi, backend'de geçilen düğümlerin zamanı değişmez) | `feat/fb8-tek-dokunus-tir` |
| FB8.10 | Yoldaki tıra dokun | Kart: `06 LX 001 · Murat K.` / `Ankara → Yalova` / `Varışa … (SS:DD)`; en/tr/de'de şehir adları ve geri sayım o dilde, ham tarih yok | `feat/fb8-tek-dokunus-tir` |
| FB8.11 | 844×390, 932×430, 1920×1080, 2868×1320'de Türkiye görünümünden en yakına kadar zoom | Tır simgesi her zoomda aynı boyda ve okunur; şehir adlarının ve plakalarının üstüne binmez (yanına kayar ya da o an gizlenir) | `feat/fb8-tek-dokunus-tir` |
| FB8.12 | Ankara'ya (tır yeni çıkmışken) dokun | Şehir seçilir (tır kartı değil) | `feat/fb8-tek-dokunus-tir` |
| FB8.13 | Ayarlar → Efekt kalitesi Düşük, FB8.9'u tekrarla | Rota bir anda çizilir, tır görünür kalır ve ~5 sn'de bir adım atar | `feat/fb8-tek-dokunus-tir` |
| FB8.14 | Unity Profiler (Play, tır yoldayken kaydırma/zoom) | `MapRouteLayer.Update` GC Alloc 0 B | `feat/fb8-tek-dokunus-tir` |
| FB8.15 | Emülatörlü (Emulator Auth Test girişi): bir sözleşmeyi kabul et, tır ve sürücü ata, yola çıkar, haritaya dön | Tır backend'in `startedAt` / `nodeTimes` zamanına göre doğru yerde; uygulamayı kapatıp açınca da aynı yerde (cihaz saatine değil backend saatine göre) | `feat/fb8-tek-dokunus-tir` |
| FB8.16 | Emülatörlü: tıra dokun | Kart backend plakası ve sürücü adını gösterir (`06 LX 001 · <ad>`); eski backend alanları göndermezse "Kamyon" | `feat/fb8-tek-dokunus-tir` |
| FB8.17 | Emülatörlü: yolda rota değiştir (İ3) | Tır yeni rotada, backend'in yeni düğüm zamanlarına göre konumlanır; çizgi yeniden çizilmeden yer değiştirir | `feat/fb8-tek-dokunus-tir` |
#### Sahibin 9b24db2 testi, ui maddeleri (fb8: 3, 4, 6, 7, 8) — dal: `fix/fb8-panel-ui` → `integration/v2-isler`

- **3 Opak paneller:** Sözleşmeler (İşler) panelinin zemini artık tam opak (alfa 0,96 → 1); liste, iş detayı ve sabitlenen adım sekmelerinin zemini de aynı opak yüzey. Harita adları, yollar ve işaretler kompakt ya da genişletilmiş panelin arkasından görünmez. Şehir paneli zaten opaktı, öyle kalır.
- **4 Büyük iş ekranı:** Detay iş başlığıyla başlar: "Ankara → Yalova · 433 km". Km, seçilen rotanın backend km'sidir (oyuncunun seçtiği, kabul edilen ya da önceden seçili en kısa rota); rota seçeneği yoksa sözleşmenin kendi `distanceKm` değeri. Detay kaydırıldığında görünüm alanı 0 kaydırmada hiçbir satırı kesmeyen yerde biter (alttaki satırlara kaydırarak ulaşılır; butonların üstünde boş panel şeridi kalabilir). İstemcinin kendi kaydırmaları (kabul sonrası "Yola çık", adım sekmeleri) artık içerik boyuyla kırpılmaz: hedef bir satır başıdır ve içerik gerekirse altta uzar, üst kenar satır kesmez.
- **6 Ulaşım düğmesi:** Şehir adları sol alttaki Ulaşım düğmesini ve açık listesini engel sayar (deniz adlarındaki gibi): ad başka bir yana geçer, yer yoksa gizlenir. Liste açılıp kapanınca adlar yeniden yerleşir.
- **7 Geliştirici satırı:** "Canlı operasyon bağlantısı yok / No live operations are connected" yalnız editörde ve Development build'de görünür. Mağaza/release build'de operasyonlar bağlı değilken alt şerit hiç görünmez; yükleniyor/hata/aktif durumlarında şerit eskisi gibi.
- **8 Demo üst bar:** Canlı oturum yokken (Play, emülator girişi yok) üst barda LGC, seviye ve XP tire yerine demo şirket değerleriyle görünür: 15.000 LGC · Demo, Sv/Lv 3, XP 40 (demo ödül ekranının `RewardMoments` değerleri; bakiye backend'in geliştirme başlangıç bakiyesi). "Demo" işareti üç dilde. Canlı oturum açık ama okuma gelmediyse tire kalır; güvenilir backend okuması her zaman önce gelir. Değerler yalnız gösterimdir, hiçbir yere yazılmaz ve gönderilmez.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB8U.1 | Test Runner (EditMode): `OwnerFeedback8UiPureTests` | 5 test geçer: başlık km'si seçilen rotadan, şehir adı engelden kaçar/gizlenir, `DevBuild` seam'i, demo şirket değerleri, `ops.hud.demo` üç dilde | `fix/fb8-panel-ui` |
| FB8U.2 | Test Runner (EditMode): `OwnerFeedback8UiTests` | 6 test geçer: paneller opak (3 ekran, kompakt/genişletilmiş), detay başlıkla başlar ve hiçbir satır kesilmez (844×390, 1920×1080, 2532×1170 × en/tr/de; kabul ve adım sekmelerinden sonra da), İzmir Ulaşım düğmesinin altında değil (844×390, 1920×1080, liste açık/kapalı), geliştirici satırı yalnız development'ta, demo üst bar ve yerelleştirilmiş "Demo" işareti | `fix/fb8-panel-ui` |
| FB8U.3 | Test Runner (EditMode): `OwnerFeedback2Tests`, `AcceptToDepartTests`, `MapCityCardsAndJobsTypeTests`, `MapTopHudTests`, `ShellTopBarTests`, `MapCommandShellTests`, `MapCompositingTests`, `MapWaterLabelTests`, `MapTransportMenuTests` | Hepsi geçer (değişen davranışın komşuları) | `fix/fb8-panel-ui` |
| FB8U.4 | Emülatörsüz: Play `WorldMapVerticalSlice`, Game view 844×390 → Sözleşmeler sekmesi (kompakt ve genişletilmiş) | Panelin arkasından harita adı/yolu görünmez | `fix/fb8-panel-ui` |
| FB8U.5 | Aynı: Ankara → **Rota demosunu dene** → Yalova kartı; 844×390, 1920×1080, 2532×1170; dil en/tr/de | Detay "Ankara → Yalova · 433 km" ile başlar; altta yarım satır yok (Ödül satırı ya tam görünür ya kaydırınca gelir) | `fix/fb8-panel-ui` |
| FB8U.6 | Aynı kartta "En hızlı" rotayı seç | Başlık "· 444 km" olur | `fix/fb8-panel-ui` |
| FB8U.7 | Kabul Et → (detay "Yola çık"a kayar) → Rota, Araç ve sürücü, Yola çık sekmelerine dokun | Her konumda üst kenar satır kesmez; sabitlenen sekmelerin arkasından yazı görünmez | `fix/fb8-panel-ui` |
| FB8U.8 | Türkiye görünümü, 844×390 ve 1920×1080 | "İzmir" Ulaşım düğmesinin altında değil (düğmenin üstünde/yanında ya da başka bir yanda) | `fix/fb8-panel-ui` |
| FB8U.9 | Ulaşım düğmesine dokun (liste açılır), sonra kapat | Açık listenin altında şehir adı kalmaz; kapanınca İzmir yine görünür | `fix/fb8-panel-ui` |
| FB8U.10 | Editörde Play, emülatörsüz | Alt şeritte "Canlı operasyon bağlantısı yok" görünür (development) | `fix/fb8-panel-ui` |
| FB8U.11 | Development build olmayan iOS build (cihaz) | O satır ve boş alt şerit görünmez | `fix/fb8-panel-ui` |
| FB8U.12 | Emülatörsüz Play, en/tr/de; Şirket ve Tesis ekranlarına geç | Üst barda "15.000 LGC · Demo" (yerel biçimde), seviye 3, XP 40; tire yok | `fix/fb8-panel-ui` |
| FB8U.13 | Emülatörlü (Emulator Auth Test girişi): Play | Okuma gelene kadar tire, sonra backend'in bakiyesi/seviyesi/XP'si; "Demo" yok | `fix/fb8-panel-ui` |

#### FB9 (ui). 14 Aralık tam Unity koşusundaki kırmızılar ve görsel bulgular — dal: `fix/fb9-ui` → `integration/v2-isler`

- **Harita katmanları sahneyle biter:** Rota, yol ağı, yol olayı ve rota önizleme katmanları (`HideFlags.DontSave` kök nesneler) harita sahnesi kapanınca yaşamaya devam ediyordu. Her sekme değişiminde dörder kopya birikiyor, Play'den çıkınca da kalıyordu. Kalanlar eski olay dinleyicileriyle her karede NullReferenceException atıyor ve sonraki EditMode testlerini düşürüyordu (`AcceptToDepartTests`, `OwnerFeedback2Tests`, şehir kartı ve ülke adı testleri bu yüzden kırmızıydı). Yeni `MapSceneOwned` bileşeni katmanı sahnesi kapanınca ve uygulama kapanınca (editörde Play'den çıkış) yok eder.
- **İş seçimi kategoriyi izler:** Başka bir iş yola çıktıktan sonra kategori "Aktif"te kalıyordu; "Açık" bir işi seçmek sessizce yok sayılıyor, kabul de olmuyordu. Seçilen iş başka kategorideyse liste o kategoriye geçer.
- **Detay kaydırması:** İçerik görünüm alanına sığıyorsa adım sekmeleri detayı kaydırmaz (önceden boşluğa 152 birim kayıyordu). Kabul ya da kalkıştan sonra kart boyu değişince eski kaydırma tutması bırakılır (kalkıştan sonra boş detay görünüyordu).
- **844×390 detay alanı:** "Demoyu bitir" kendi satırını kaplamaz, kategori sekmelerinin sonuna geçer. Detay görünüm alanı yaklaşık 101'den 190 birime çıkar. Adım sekmeleri her ekranda sabitlenir (sahip kararı fb6 1); sabitlenen ya da en üstteki sekmeler detayın × düğmesine kadar uzanmaz (sekmeler satırın üçte birleridir). ~~**Açık karar:** 844×390'da sabitlenen sekme satırı 65 birim; 147 birimlik bir rota seçeneği altına sığmıyor, `OwnerFeedback8UiTests.JobDetail…` en 844×390'da kırmızı kalır (fb8 4 "satır kesilmez" ile fb6 1 çatışıyor).~~ FB10'da çözüldü (bkz. FB10).
- **Araç adı:** Detayda "Atanan araç demo_route_truck_1" yerine filodaki plaka görünür ("06 LX 001"), plaka yoksa genel "Kamyon".
- **Şehir paneli ilk açılış:** Panelin metni yerleşim olmadan yenilendiğinde satırlar "…" almadan kenarda kesiliyor, "→ Antalya" "2 rota" etiketinin üstüne biniyordu. Panel bayat metni bir sonraki karede son yerleşimle yeniden sığdırır (genişlik değişince ve yazı tipi atlası yenilenince de).
- **Yoldaki tır isim plakasından kenara çekilir:** Kenara çekilme tek simge boyuyla sınırlıydı (29 pt); 30 pt yüksek bir isim plakasından hiç kurtulamıyordu. Şimdi 1, sonra 1,5 simge boyu dener; yine yer yoksa tır gizlenir.
- **Şehir görseli:** `SetCityImage` sonrası panel bir sonraki karede yeniden yerleşir; çizim görsel alanını doldurur (önceden yer tutucunun %22 iç boşluğuyla küçük kalıyordu).
- **Test düzeltmeleri:** İzmir testi etiket tuvalini doğru yerde arar (önceden NRE). Şehir kartı etiket testi etiket genişliğini yerel birimde ölçer; dünya ölçüsü Game görünümü boyutuna göre değiştiği için test makineye göre geçip kalıyordu.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB9U.1 | Test Runner (PlayMode): `AppShellPlayModeTests.MapAndCompany_TenCyclesKeepOneEventSystemAndTheRequestedLayout` | Geçer: her Şirket ziyaretinde rota/yol/olay/önizleme katmanı kalmaz | `fix/fb9-ui` |
| FB9U.2 | Test Runner (EditMode): `AcceptToDepartTests`, `OwnerFeedback2Tests`, `OwnerFeedback8UiTests`, `MapTruckOnRoadTests`, `MapCityCardsAndJobsTypeTests` | Hepsi geçer, `OwnerFeedback8UiTests.JobDetail…` en 844×390 hariç (açık karar) (yeni: `Departed_DetailNamesTheTruckByItsPlateNeverItsId`, `CityPanel_FitsCopyThatCameWithoutALayout_844And1920`, `ClearSpot` plakadan kaçma adımı) | `fix/fb9-ui` |
| FB9U.3 | Play `WorldMapVerticalSlice`; Şirket sekmesi → Dünya Haritası birkaç kez; Play'i durdur | Console'da `MapRouteLayer.Tick` NullReferenceException yok; Hierarchy'de `MapRoutes`/`MapRoadNetwork`/`MapRoadEvents`/`MapRoutePreview` birer tane | `fix/fb9-ui` |
| FB9U.4 | Game view 1920×1080 ve 844×390, en/tr: ilk Play'de Ankara → **Rota demosunu dene** | Şehir panelinde kesik satırlar "…" ile biter; "→ Antalya" ile "2 rota" üst üste binmez | `fix/fb9-ui` |
| FB9U.5 | 844×390: Yalova kartı → Kabul Et | "Demoyu bitir" kategori satırının sağında; sabitlenen sekmeler × ile çakışmaz | `fix/fb9-ui` |
| FB9U.6 | 1920×1080: aynı akış | Sabitlenen sekmeler × düğmesine kadar uzanmaz | `fix/fb9-ui` |
| FB9U.7 | **Yola çık** → Aktif sekmesinde iş detayı | "Atanan araç 06 LX 001" (ham kimlik yok) | `fix/fb9-ui` |

#### FB10 (sim). Sahibin `origin/fix/fb9-ui` 2af0b91 koşusundaki PlayMode kırmızısı — dal: `fix/fb10-kirmizi-sim` → `integration/v2-isler`

- **`MapOneTapJobPlayModeTests.TruckOnTheRoad_TapOpensItsCard` ("the map scene has its truck card … was null"): eskimiş/hatalı test (b), kod hatası değil, fb9 kaynaklı değil.** Tır kartı (`MapTruckCard.AttachTo`, fb8 0a98c84) sahne yüklenince harita tuvalinin altında `HideFlags.DontSave` bir nesne olarak kurulur. `Object.FindAnyObjectByType` DontSave nesneleri döndürmez (fb9 `AppShellPlayModeTests.CountLive` yorumu da aynı şeyi söyler), bu yüzden test kartı bulamıyordu. Aynı kancayla kurulan rota katmanı bulunuyordu (`MapRouteLayer.Current` statik). Test artık kartı harita sahnesinin kendi hiyerarşisinde arar (kökler altında `GetComponentInChildren(true)`). Testin geri kalanı değişmedi. Kart kendiliğinden kurulmazsa test yine kırmızı olur. fb9'un `MapSceneOwned` ve kenara çekilme değişikliği karta dokunmaz: kart tuvalin çocuğudur, test `Place`'i etiketsiz çağırır.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB10s.1 | Test Runner (PlayMode): `MapOneTapJobPlayModeTests` (2 test) | İkisi de geçer; `TruckOnTheRoad_TapOpensItsCard` kartı bulur, tır dokunuşu kartı açar ("06 LX 001 · Murat K." ile başlar, 3 satır) | `fix/fb10-kirmizi-sim` |
| FB10s.2 | Test Runner (PlayMode): tümü | `MapOneTapJobPlayModeTests` kaynaklı kırmızı yok | `fix/fb10-kirmizi-sim` |
| FB10s.3 | Emülatörsüz Play `WorldMapVerticalSlice` → Hierarchy | `Canvas` altında `MapTruckCard` (DontSave) bir tane; Ankara → Rota demosu → Yalova kabul → Yola çık → paneli kapat → yoldaki tıra dokun: kart açılır | `fix/fb10-kirmizi-sim` |
#### FB10 (ui). 14 Aralık koşusundaki iş detayı kırmızısı — dal: `fix/fb10-kirmizi-ui` → `integration/v2-isler`

- **Sınıf (a) kod hatası, test aynen kaldı:** `OwnerFeedback8UiTests.JobDetail_StartsWithTheTitleAndCutsNoRow_ThreeScreensEnTrDe` en 844×390'da "ManagementJobsRouteOption0 [655.89, 802.89] is never whole (viewport 190.8, room 927.5, pinned tabs 68.74)" ile kırmızıydı. fb6 1 (sekmeler sabit) ve fb8 4 (satır kesilmez) ikisi de geçerli; çatışma değildi. Detayın tam görünüm alanı 844×390'da 220,1 birim (≈ 88 pt). fb8 4 düzeltmesi alt kenarın kestiği satırı (Ödül/Yük bölgesi) önlemek için görünüm alanını o satırın üstüne, 190,8'e kısaltıyordu. Sabit sekme satırı (68,7) + rota seçeneği (147) = 215,7 ancak tam alana sığıyordu.
- **Yeni yerleşim:** Görünüm alanı kısaltılmaz. Kaydırma 0'da alt kenarın keseceği satır ve altındaki her şey katlama çizgisine kadar aşağı itilir. Önceden butonların üstünde kalan boş şerit aynı boyda içerikte kalır; kaydırınca o satır ile üstündeki satır arasında bu kadar (844×390'da ~12 pt) ek boşluk görünür. Kesilen satır iş kartının ya da araç/sürücü seçicinin içindeyse (blok katlama çizgisini aşıyorsa) eskisi gibi görünüm alanı kısaltılır. Yazı boyları, sekme yüksekliği, rota seçeneği kutusu ve testin kuralı değişmedi.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB10U.1 | Test Runner (EditMode): `OwnerFeedback8UiTests` | 6 test geçer; `JobDetail_StartsWithTheTitleAndCutsNoRow_ThreeScreensEnTrDe` 844×390, 1920×1080, 2532×1170 × en/tr/de yeşil | `fix/fb10-kirmizi-ui` |
| FB10U.2 | Test Runner (EditMode): `OwnerFeedback2Tests`, `AcceptToDepartTests`, `MapCityCardsAndJobsTypeTests`, `MapOneTapJobTests` | Hepsi geçer (sekme kaydırmaları ve kart bölüm yerleri katlamayla birlikte kayar) | `fix/fb10-kirmizi-ui` |
| FB10U.3 | Test Runner (PlayMode): `MapJobDetailButtonsPlayModeTests` | Geçer (sekmeler her ekranda sabit) | `fix/fb10-kirmizi-ui` |
| FB10U.4 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view 844×390: Ankara → **Rota demosunu dene** → Yalova kartı | Detay başlıkla açılır; altta yarım satır yok, butonların hemen üstünde ince boş şerit yok, içerik butonlara kadar iner | `fix/fb10-kirmizi-ui` |
| FB10U.5 | Aynı, detayı rota seçeneklerine kadar kaydır | Sabit sekmelerin altında "En kısa" seçeneği bütün görünür (başlık, km/ücret, prim satırı); Ödül satırının üstünde ~12 pt ek boşluk | `fix/fb10-kirmizi-ui` |
| FB10U.6 | Aynı, Kabul Et → Rota / Araç ve sürücü / Yola çık sekmelerine dokun | Her dokunuşta bölüm sabit sekmelerin hemen altında başlar, üst kenar satır kesmez | `fix/fb10-kirmizi-ui` |
| FB10U.7 | 1920×1080 ve 2532×1170, dil en/tr/de: FB10U.4–6 | Aynı; geniş ekranda görünüm alanı kısalmaz | `fix/fb10-kirmizi-ui` |

### FB11: Tek rotalı işler her slotta (backend, `lc_dev_contract_v7`). Dal: `feat/fb11-tek-rota`

Owner kararı (14 Aralık): FB8 eşikleri aynı kalır. Her iş türü tek rotalı olabilir, böylece varış illeri geri gelir. Yeni havuzlar `lc_dev_contract_v7` (v6 ile aynı, yalnız `minRouteOptions` her slotta 1). Teklifler artık çoğunlukla (≈ %92) tek rotalıdır. "En hızlı" ve "Otoyolsuz" seyrek görünür, göründüğünde FB8 kuralıyla gelir. İstemci değişmedi. `seed:emulator-player` iki iş işçi ve rampayı karşılamazsa üçüncü bir Ankara işini de teslim eder. Ayrıntı: `docs/design/v2-ekonomi-tablosu.md` "FB11".

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB11.1 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** | Önceki gibi (demo veri, değişiklik yok) | `feat/fb11-tek-rota` |
| FB11.2 | Emülatörlü: emülatörü yeniden başlat, `npm run seed:emulator`, `seed:emulator-player`, `seed:emulator-offers` → Play → Ankara şehir paneli / İşler | Teklifler `lc_dev_contract_v7`. Ankara soğuk işi artık farklı illere de gider (v6'da yalnız Niğde, Yalova, Sakarya). Çoğu iş tek rota kartı gösterir, tek rotalı iş kabul edilir ve yola çıkar | `feat/fb11-tek-rota` |
| FB11.3 | Aynı, birkaç havuz boyunca (`seed:emulator-offers` her 20 dk) | Ara sıra iki-üç rotalı iş görünür. "En hızlı" süresi en kısadan ≥ %10 kısa ve "Hız primi +…" satırı var. "Otoyolsuz" neti ≥ %3 fazla | `feat/fb11-tek-rota` |
| FB11.4 | FB11'den önce seed'lenmiş emülatörde v6 teklifi kabul edilmiş hesap | v6 sözleşmesi eski seçenekleriyle başlar, varır ve ödenir | `feat/fb11-tek-rota` |


### FB12: Yük çeşidi ve ağırlık (backend, `lc_dev_contract_v8`). Dal: `feat/fb12-yuk-cesidi`

Owner geri bildirimi 4: her iş "Genel Yük · 1.000 kg" gösteriyordu. Yeni havuzlar `lc_dev_contract_v8`: her teklifin kendi yükü ve ağırlığı var. Soğuk işler yalnız soğuk zincir yükü taşır (dondurulmuş gıda, taze ürün, süt ürünü, ilaç). Diğer işler genel yük, tekstil, makine, yapı malzemesi ya da mobilya taşır. Ağırlık 500–5.000 kg, 500 kg adımlarla. Kazanç, XP, süre ve gider değişmedi. Yük adları istemcide ui dalından gelir; o dal birleşmeden istemci yeni kimlikleri ham ya da yedek adla gösterebilir. Ayrıntı: `docs/design/v2-ekonomi-tablosu.md` "FB12".

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB12.1 | Emülatörsüz: Play → Ankara → **Rota demosunu dene** | Önceki gibi (demo veri, değişiklik yok) | `feat/fb12-yuk-cesidi` |
| FB12.2 | Emülatörlü: emülatörü yeniden başlat, `npm run seed:emulator`, `seed:emulator-player`, `seed:emulator-offers` → Play → Ankara şehir paneli / İşler | Teklifler `lc_dev_contract_v8`. İşler farklı yük ve ağırlık gösterir, hepsi "1.000 kg" değil. Soğuk işler (kar tanesi işaretli) yalnız soğuk zincir yükü taşır. Ağırlık 500 kg katı ve en çok 5.000 kg | `feat/fb12-yuk-cesidi` |
| FB12.3 | Aynı işin kazancı, süresi ve XP'si | v7'deki aynı rota ile aynı (ağırlık ödemeyi değiştirmez) | `feat/fb12-yuk-cesidi` |
| FB12.4 | Bir işi kabul et → yola çıkar → Teslimatlar | Kabul ve başlatma başarılı (ağırlık tır kapasitesi içinde). Teslimat satırı aynı yükü ve ağırlığı gösterir, varışta ödeme kabuldeki gibi | `feat/fb12-yuk-cesidi` |
| FB12.5 | FB12'den önce seed'lenmiş emülatörde v7 teklifi kabul edilmiş hesap | v7 sözleşmesi "Genel Yük · 1.000 kg" ile başlar, varır ve ödenir | `feat/fb12-yuk-cesidi` |
#### FB12 (sim). Büyük iş ekranının ilk karesi ve Kabul sonucu bildirimi — dal: `fix/fb12-is-ekrani` → `integration/v2-isler`

- **1, ilk açılışta yanlış yerleşim (tr, Ankara → Manisa, emülatör teklifi, tek rota).** Kök neden: metin, satır gerçek genişliğini almadan ölçülüyordu.
  - Adım sekmeleri ("…"): sekme satırı görünüm alanına taşınmış durumda. Satır gerçek boyunu `PinSteps` → `PlaceSteps` ile yerleşimden *sonra* alıyor. İlk açılışta satır yeni nesnenin varsayılan 100×100 boyundaydı; her sekme ~13 birimdi ve `ClipLabel` üç sekmenin yazısını da "…" ile değiştiriyordu. Etiketler artık satırın yerleştiği yerde (`PlaceSteps`/`FitSteps`) tam metinden sığdırılıyor. Genişlik değişince (× düğmesinin yanında daralma) yeniden sığdırılıyor.
  - Başlıkla "Durum" arasındaki boşluk ve görünmeyen rota satırı: `StackDetail`, kartın `Stack`'i ve detay gövdesi `preferredHeight`'i `PlaceTop`'tan önce, yani eski (ilk açılışta 100 birim) genişlikte ölçüyordu. Bu yüzden başlık 2,6 satır, gövde 6 satır ölçülüyordu. Fazla ~200 birim, 1920×1080'de rota seçeneğini katlama çizgisinin altına itiyordu ve fb10 katlaması görünüm alanını o satırın üstünde kısaltıyordu. Artık önce genişlik veriliyor, sonra ölçülüyor.
  - "Bir kare bekle" çözümü yok; ekran açıldığı çağrının içinde son hâlindedir.
- **2, Kabul sonucu.** Her sonuç (gönderiliyor, kabul edildi, sunucu hatası, LIVE_HOLD reddi, doğrulanamadı) Kabul düğmesinin hemen üstünde, detay genişliğinde, opak bir bildirimdir.
  - Yazı boyu düğme yazısıyla aynı ve kalın. Renk: başarı vurgu rengi, hata turuncu.
  - Düğmeyi örtmez, dokunuş almaz. 4 sn sonra ya da oyuncunun bir sonraki eyleminde (sekme, rota, satır, geri, kapat, kategori, araç seçimi) kaybolur.
  - Kabul edilen iş Mevcut sekmesinden çıkıp detay kapanırsa bildirim panelin altında görünür.
  - Başlığın altındaki küçük satır artık kabul sonucunu tekrar etmez.
  - Yeni anahtar `ops.jobs.accept.done` ("Sözleşme kabul edildi." / "Contract accepted." / "Auftrag angenommen."). Diğerleri mevcut anahtarlar.
- **Testler neden yeşil kaldı:** Ayrıntı raporda.
  - Testler ya ekranı birden çok yerleşim geçişinden sonra ölçüyordu (aynı görünüm döngüde yeniden kullanılıyor, `Select`'ten önce başka bir iş zaten yerleşmiş oluyordu) ya da yalnız `DetailVisible`/`RouteCard.Visible` bayraklarına bakıyordu.
  - Sekme yazısı, satır yüksekliği ve "ikinci geçiş bir şey değiştirir mi" hiç sorulmuyordu.
  - Gerçek DTO yerine demo verisi kullanılıyordu.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB12s.1 | Test Runner (EditMode): `JobScreenFirstFrameTests` (6 test) ve `Fb12EmulatorOffersTests` | Hepsi geçer. Her dil/ekran için yeni yüklenmiş sahnede tek dokunuşla açılan Manisa işi: sekmeler tam ("Rota / Araç ve sürücü / Yola çık"), başlık–durum arası 6 birim, 1920×1080'de sekmeler ve rota satırı görünüm alanında, ikinci yerleşim geçişi hiçbir şeyi değiştirmez. Kabul: LIVE_HOLD, sunucu hatası, başarı ve demo bildirimleri düğmenin üstünde, 4 sn sonra ve sonraki dokunuşta kaybolur | `fix/fb12-is-ekrani` |
| FB12s.1b | Test Runner (EditMode): `JobScreenFirstFrameTests.OneTapOnARealOffer_EveryCargoRowIsWhole_TrEnDe_844And1920` | 9 yük türü × en/tr/de × 844×390/1920×1080, 14,5 t: Yük satırı metni kadar uzar (ör. de "Frisches Obst und Gemüse · 14,5 t" iki satır, kesilmez), hiçbir detay satırı "…" ile bitmez, ilk kare denetimleri geçer | `fix/fb12-is-ekrani` |
| FB12s.2 | Test Runner (PlayMode): `MapOneTapJobPlayModeTests.CityJob_RealSingleRouteOffer_TheFirstFrameIsWhole_TrEnDe_844And1920` | Geçer (tıklamadan sonraki ilk karede aynı denetimler; sonraki 3 kare hiçbir şeyi değiştirmez) | `fix/fb12-is-ekrani` |
| FB12s.3 | Eski kodla kırmızı doğrulaması (isteğe bağlı): `8eb332f` commit'ini (yalnız testler, düzeltmeden önce) aç, FB12s.1'in ilk testini ve FB12s.2'yi koş | İkisi de kırmızı; ilk ileti "tab 0 is not just \"…\"" | `fix/fb12-is-ekrani` |
| FB12s.4 | **LogistiCore/Foundation/Run Edit Mode Tests** | Bu daldan yeni kırmızı yok | `fix/fb12-is-ekrani` |
| FB12s.5 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view 1920×1080, tr: Ankara → **Rota demosunu dene** → bir işe tek dokun | Açıldığı anda sekmeler tam, rota satırı görünür, başlığın altında boşluk yok; kaydırmadan doğru | `fix/fb12-is-ekrani` |
| FB12s.6 | Aynı, **Kabul Et** | Düğmenin hemen üstünde "Sözleşme kabul edildi." bildirimi; ~4 sn sonra ya da bir sekmeye dokununca kaybolur | `fix/fb12-is-ekrani` |
| FB12s.7 | Emülatörlü (Emulator Auth Test girişi, LIVE_HOLD kapalı kalır), 1920×1080, tr: Ankara → Manisa (ya da herhangi bir tek rotalı iş) → tek dokunuş | İlk karede sekmeler "Rota / Araç ve sürücü / Yola çık", "Rota seç" altında "Tek rota" satırı, başlık–durum arası normal | `fix/fb12-is-ekrani` |
| FB12s.8 | Aynı, **Kabul Et** | Düğmenin üstünde turuncu "Canlı komutlar kapalı (test modu)" bildirimi; başlık altındaki küçük satırda değil; 4 sn sonra kaybolur; kart Rota adımında kalır | `fix/fb12-is-ekrani` |
| FB12s.9 | FB12s.5–8'i 844×390'da ve en/de'de tekrarla | Sekmeler tam ya da yalnız gerçekten sığmayan sekme "…" ile biter; bildirim düğmenin üstünde, kelime kesilmez. 844×390'da rota satırı ilk ekranda değildir (başlıkla açılır), "Rota" sekmesiyle gelir | `fix/fb12-is-ekrani` |
#### FB12 (ui). Şehir paneli kesik satırlar ve yük türleri/ağırlık (sahibin 5e48160 testi, madde 3 ve 4-istemci) — dal: `fix/fb12-sehir-yuk` → `integration/v2-isler`

- **Madde 3, şehir paneli:** İngilizcede "Plate 06 · Central Ana…" ve "Your warehouse is…" "…" ile kesiliyordu. Artık plaka · bölge sığarsa tek satır, sığmazsa 1. satır plaka, 2. satır bölge ("·" olmadan). Depo satırı, "Bu şehirden çıkan işler" başlığı ve "+N iş daha" satırı kelime sınırında alt satıra geçer. Panelde "…" ile biten tek metin kartın varış şehri (eski sahip kararı). Her etiket çizdiği metin kadar yüksektir ve dikeyde kesilmez (satırın üstü kırpılmaz). Yeni açılan şehir paneli en üstten başlar (önceden başka şehirde kaydırılmış konum kalıyordu ve plaka satırının üstü görünüm alanının üst kenarında kesilebiliyordu).
- **Testler neden yeşil kaldı:** Eski test eski tasarımı doğruluyordu ("plaka tek satır", "depo tek kısa satır"). "…" ile kesilmiş satırı da "sığdı" sayıyordu. Demo verisi kullanıyordu ve etiket yüksekliğini çizilen metnin yüksekliğiyle ya da görünüm alanının üst kenarıyla hiç karşılaştırmıyordu. Yeni testler gerçek sahneyi kullanır. Emülatör DTO'su istemcinin kendi ayrıştırıcısından geçer. Kontrol, dokunuştan sonraki ilk karede yapılır (yeniden sığdırma ve LateUpdate yok). en/tr/de, 844×390 ve 1920×1080.
- **Madde 4, yük türleri:** Backend'in 9 yük kimliği (`lc_cargo_general_v1` … `lc_cargo_pharma_v1`) üç tabloda `ops.jobs.cargo.<id>` anahtarıyla var. Eski `lc_dev_general_freight_v1` duruyor, bilinmeyen kimlik "Bilinmeyen yük" olarak görünür. Miktar kg (`unit:"kg"`) ve mevcut `LocalizedFormatting.Weight` ile ağırlık olarak gösterilir: 1000 kg ve üstü ton ("14,5 t" tr/de, "14.5 t" en), altı kg ("850 kg"). Görüldüğü yerler: İşler satırı (açık/aktif/geçmiş), iş detayı "Yük" satırı, tesis yükleme kartı (backend işi: "14,5 t", demo işi eskisi gibi "24 birim"). Şehir paneli kartları yük göstermez (sahibin fb2/fb3 iki satırlı kart kararı, değişmedi). Rota demosu da çeşitli yükler taşır (yalnız görüntü).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB12U.1 | Test Runner (EditMode): `Fb12CityPanelAndCargoTests` (5 test + 1 UnityTest) | Hepsi geçer | `fix/fb12-sehir-yuk` |
| FB12U.2 | Test Runner (EditMode): `MapCityPanelFeedbackTests`, `MapCityCardsAndJobsTypeTests`, `MapJobsViewLifecycleTests`, `MapRouteChoiceViewTests`, `ColdChainWarehouseBonusTests`, `FacilityHudTests`, `FacilityContractShipmentSourceTests` | Hepsi geçer (eski "plaka tek satır" yerine "tek satır ya da plaka/bölge iki satır, hiç …"; "1.000 kg" yerine "1 t") | `fix/fb12-sehir-yuk` |
| FB12U.3 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view 1920×1080, dil **English** → Ankara | "Plate 06 · Central Anatolia" bütün (ya da "Plate 06" / "Central Anatolia" iki satır), "Your warehouse is here"/"No warehouse here" bütün, satırların üstü kesik değil | `fix/fb12-sehir-yuk` |
| FB12U.4 | Aynı, 844×390, en/tr/de; Ankara, Gaziantep, Erzurum | Panelde kartın varış şehri dışında "…" yok; satırlar üst üste binmez | `fix/fb12-sehir-yuk` |
| FB12U.5 | 844×390: Ankara → demoyu aç → paneli aşağı kaydır → haritada Gaziantep'e dokun | Gaziantep paneli en üstten (görsel, sonra plaka) açılır | `fix/fb12-sehir-yuk` |
| FB12U.6 | Ankara → **Rota demosunu dene** → İşler: Yalova / Kayseri / Antalya / Çankırı | Satır ve detayda "Tekstil · 18 t", "Süt ürünleri · 12,4 t", "Mobilya · 16,5 t", "Yapı malzemesi · 14,5 t" (en: "Textiles · 18 t"…) | `fix/fb12-sehir-yuk` |
| FB12U.7 | Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; backend FB12 dalı seed'lenmiş) → İşler | Her iş backend'in yük adı ve ağırlığıyla ("Dondurulmuş gıda · 14,5 t"); bilinmeyen kimlik "Bilinmeyen yük"; ham kimlik ya da "14.500 kg" yok | `fix/fb12-sehir-yuk` + backend FB12 |
| FB12U.8 | Emülatörlü: bir işi kabul et → Tesis sekmesi → rampaya yanaşan tır | Kart "Yük: <ad>", "Miktar: 14,5 t" (birim değil) | `fix/fb12-sehir-yuk` + backend FB12 |

#### FB13 (sim). Telefonda büyük iş ekranının üstü: tek satırlık sabit başlık ve sekmeler — dal: `fix/fb13-telefon-ust` → `integration/v2-isler`

Sahip kararı (fb12 açık nokta 1): kısa görünüm alanında iş ekranı kaydırılmış açılmaz, üst kısım sıkışır. FB12s.9'daki "844×390'da rota satırı ilk ekranda değildir" maddesinin yerini alır.

- **Eşik görünüm alanı yüksekliğidir, cihaz değil.** İşler paneli 320 pt'den kısaysa (`MapJobsLayout.CompactDetail`) kısa görünüm sayılır. 844×390'da panel ~180 pt, 932×430'da ~220 pt; 1920×1080 (~850 pt) ve tabletler eski düzende kalır.
- **Sabit başlık (detayın en üstü, kaymaz):**
  - Tek satır: `Ankara → Manisa · 602 km · 5.196 LGC · 14 dk`. Her parça mevcut metin ve biçimlendiricilerden gelir: başlık + km (`MapRouteDistance`), ödül (`MapJobsMoney`, küsuratsız), geri sayım (`LocalizedFormatting.Countdown`; bir dakikadan az kalınca "1 dk'dan az").
  - İş adı her zaman kendi boyunda ve tamdır, asla "…" ile bitmez.
  - Ödül · geri sayım sığmazsa sırayla: değer boyuna (15 pt), sonra etiket boyuna (13 pt) küçülür; yine sığmazsa geri sayım düşer (aşağıdaki teklif satırında kalır); o da olmazsa ödül düşer (Ödül satırında kalır). Başlıkta görünen şey aşağıda tekrar edilmez.
  - İş adı tek başına bile sığmazsa alt satıra geçer (başlık uzar).
  - Altında adım sekmeleri tam etiketleriyle ("Rota / Araç ve sürücü / Yola çık"), × düğmesinin solunda. Kaydırınca başlık ve sekmeler yerinde kalır.
- **Kayan kısım rota seçenekleriyle başlar:** rota satırları, araç ve sürücü, yola çık; işin bilgileri (durum, yük, soğuk zincir, teklif satırı) onların altında. Kartın "Rota seç" başlığı telefonda gösterilmez; yanan "Rota" sekmesi bölümün adıdır.
- **Liste yanında:** kategoriler (Mevcut/Aktif/Geçmiş) ve demo düğmesi yalnız liste sütununda durur; detay panelin en üstünden başlar. Demo düğmesi bu durumda kategorilerin üstünde kendi satırındadır.
- fb8-4 (kesik satır yok), fb6-1 (sekmeler sabit) ve fb12 ilk kare doğruluğu korunur. 1920×1080 değişmedi.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB13s.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | Bu daldan yeni kırmızı yok | `fix/fb13-telefon-ust` |
| FB13s.2 | Test Runner (EditMode): `JobScreenFirstFrameTests` (8 test) | Hepsi geçer. Ekranlar artık 844×390, 932×430, 1920×1080. Yeni: `Fb13_OneTapOnAPhone_…` (Manisa: telefonda satır tam olarak "ad · km · ödül · geri sayım", sabit başlık, tam sekmeler, ilk rota satırı görünümde, kaydırınca başlık yerinde) ve `Fb13_LongCityNames_…` (Ankara → Kahramanmaraş, Kahramanmaraş → Afyonkarahisar; ad tam, "…" yok) | `fix/fb13-telefon-ust` |
| FB13s.3 | Test Runner (EditMode): `OwnerFeedback8UiTests`, `MapCityCardsAndJobsTypeTests`, `MapJobsLandscapeTests`, `MapRouteChoiceViewTests`, `MapOneTapJobTests`, `AcceptToDepartTests`, `OwnerFeedback2Tests`, `Fb12CityPanelAndCargoTests`, `Fb12EmulatorOffersTests` | Hepsi geçer | `fix/fb13-telefon-ust` |
| FB13s.4 | Test Runner (PlayMode): `MapOneTapJobPlayModeTests` (4 test) | Hepsi geçer; yeni `CityJob_OnAPhone_TheFirstFrameHasThePinnedHeadTabsAndRouteRow_TrEnDe_844And932` tıklamadan sonraki ilk karede | `fix/fb13-telefon-ust` |
| FB13s.5 | Eski kodla kırmızı (isteğe bağlı): `5d2aea8` commit'ini (yalnız testler ve test erişimcileri) aç, FB13s.2'nin iki yeni testini ve FB13s.4'ün yeni testini koş | Kırmızı: "a short viewport opens the compact head" | `fix/fb13-telefon-ust` |
| FB13s.6 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view **844×390**, tr: Ankara → **Rota demosunu dene** → bir işe tek dokun | Kaydırmadan: üstte tek satır "Ankara → Yalova · 433 km · … LGC · .. dk" (ya da sığan kısa biçim), altında tam sekmeler, onların altında ilk rota satırı bütün | `fix/fb13-telefon-ust` |
| FB13s.7 | Aynı, detayı aşağı kaydır, sonra "Rota" sekmesine dokun | Başlık satırı ve sekmeler yerinde kalır; altında durum, yük, teklif satırı görünür; "Rota" rota satırlarına geri getirir | `fix/fb13-telefon-ust` |
| FB13s.8 | Aynı, 932×430 ve en/de | Aynı; ad hiç "…" ile bitmez, × düğmesine binmez | `fix/fb13-telefon-ust` |
| FB13s.9 | Aynı, 1920×1080 | Eski düzen: başlık, durum, yük, ödül satırları, "Rota seç", sekmeler, rota satırı (FB12s.5 gibi) | `fix/fb13-telefon-ust` |
| FB13s.10 | **Emülatörlü** (Emulator Auth Test girişi, LIVE_HOLD kapalı), 844×390, tr: Ankara → Manisa → tek dokunuş | İlk karede "Ankara → Manisa · 602 km · 5.196 LGC · 14 dk" tek satır, sekmeler tam, "Tek rota" satırı görünümde | `fix/fb13-telefon-ust` |
| FB13s.11 | Emülatörlü, 844×390 ve 932×430: Kahramanmaraş'ın panelinde (ya da Ankara → Kahramanmaraş) bir iş | Uzun ad tam; ödül/geri sayım küçük boyda ya da kendi satırlarında; sekmeler ve rota satırı ilk karede | `fix/fb13-telefon-ust` |
| FB13s.12 | Emülatörlü, 844×390: **Kabul Et** | Turuncu "Canlı komutlar kapalı (test modu)" bildirimi düğmenin üstünde (FB12s.8); başlık satırı ve sekmeler yerinde | `fix/fb13-telefon-ust` |
#### FB13 (ui). Şehir kartında varış şehri hiç kesilmez, kartlar yük göstermez; İ5 şehir simgeleri şehir panelinde — dal: `feat/fb13-kart-simge`

- **Sahip kararı 2:** Şehir paneli kartları yük göstermez ve iki satır kalır ("→ varış" / ödül · süre). Değişiklik yok, test bunu sabitler.
- **Sahip kararı 3:** Kartta varış şehrinin adı hiçbir zaman kesilmez ve "…" ile bitmez. Seçilen yerleşim:
  - Rota etiketi ("2 rota" / "Tek rota") artık hiçbir zaman 1. satıra çıkmaz. 2. satırda ödül · sürenin sağında durur.
  - Yan yana sığmazlarsa 2. satır ve etiket birlikte okunabilir alt sınıra kadar küçülür.
  - O da yetmezse etiket 2. satırın altında, sağda kendi kısa satırına iner.
  - 1. satırda yalnız kamyon simgesi, "→ varış" ve kar tanesi kalır. Ad kar tanesiyle birlikte okunabilir alt sınırda bile sığmazsa kar tanesi 2. satıra, etiketin sağına iner.
- **İ5:** 22 şehir simgesi (01–20, 34, 35) `tools/copy-city-icons.py` ile `Assets/Game/Map/Resources/CityIcons/NN.png` olarak kopyalandı.
  - Şehir panelinin görsel alanında, simgelerin çizildiği koyu kart renginde (#0C1622) gösterilir: ortalanmış, kare, alan yüksekliğinin %84'ü, gerilmeden.
  - Simgesi olmayan şehirde (ör. Kahramanmaraş) eski yer tutucu kalır.
  - Her şehrin simgesi bir kez yüklenir.
  - 81 simge bitince betik yeniden çalıştırılır; GUID'ler değişmez.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB13U.1 | Test Runner (EditMode): `Fb13CityCardAndIconTests` (5 test) | Hepsi geçer. Bir test kırmızıysa ilk iletisini gönder (test hiç çalıştırılmadı) | `feat/fb13-kart-simge` |
| FB13U.2 | Test Runner (EditMode): `Fb12CityPanelAndCargoTests`, `MapCityPanelFeedbackTests`, `MapCityCardsAndJobsTypeTests`, `MapRouteChoiceViewTests`, `UnityMessageSignatureTests` | Hepsi geçer. Eski "İ5'e kadar yer tutucu" yerine artık "simgesi varsa simge, yoksa yer tutucu" denetlenir | `feat/fb13-kart-simge` |
| FB13U.3 | **LogistiCore/Foundation/Run Edit Mode Tests** | Bu daldan yeni kırmızı yok | `feat/fb13-kart-simge` |
| FB13U.4 | Proje penceresi: `Assets/Game/Map/Resources/CityIcons/06` seç | Texture Type "Sprite (2D and UI)", Generate Mip Maps kapalı, Filter Bilinear, Max Size 256, Compression Normal. İçe aktarmadan sonra `git status` temiz (Unity `.meta` dosyalarını yeniden yazmaz) | `feat/fb13-kart-simge` |
| FB13U.5 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view 1920×1080, tr → Ankara | Görsel alanında Atakule simgesi: koyu zeminde, ortada, kare, gerilmemiş. Plaka/bölge ve depo satırı eskisi gibi bütün | `feat/fb13-kart-simge` |
| FB13U.6 | Aynı: İstanbul, İzmir, Afyonkarahisar, Denizli; sonra Kahramanmaraş, Gaziantep | İlk dördünde kendi simgesi, son ikisinde eski şehir yer tutucusu | `feat/fb13-kart-simge` |
| FB13U.7 | Ankara → **Rota demosunu dene**, 844×390 ve 1920×1080, en/tr/de | Kartlarda varış adı hiçbir dilde "…" ile bitmez. Rota etiketi 2. satırın sağında (ya da onun altında, sağda). 1. satırda etiket yok. Kart yük göstermez | `feat/fb13-kart-simge` |
| FB13U.8 | Emülatörlü (giriş: **LogistiCore → Dev → Emulator Auth Test**; backend seed'lenmiş), 844×390 ve 1920×1080, en/tr/de → Ankara | "→ Afyonkarahisar" ve "→ Kahramanmaraş" kartlarda bütün. Kar tanesi adın sonunda ya da 2. satırda etiketin sağında; ada, ödüle ve etikete binmez | `feat/fb13-kart-simge` + backend |
| FB13U.9 | Aynı, Kahramanmaraş (2 rota) kartı | "2 rota" etiketi ödül · sürenin sağında ya da altında, bütün; 1. satırda değil | `feat/fb13-kart-simge` + backend |

#### FB14 (sim). Telefonda iş ekranı: başlıktaki geri sayım "Teklif 14 dk", sağ üstte tek × — dal: `fix/fb14-is-telefon` → `integration/v2-isler`

Sahip testi (integration `89a0863`, 844×390, tr). Yalnız kısa görünüm alanı (FB13'teki kural, `MapJobsLayout.CompactDetail`); 1920×1080 değişmedi.

- **Madde 2:** Sabit başlık satırındaki geri sayım artık teklifin süresi olduğunu söyler: `Ankara → Manisa · 602 km · 5.196 LGC · Teklif 14 dk` (en "Offer 14 min", de "Angebot 14 Min.").
  - Yeni anahtar `ops.countdown.offer_short` ("Teklif {0}" / "Offer {0}" / "Angebot {0}"), üç tabloda. Değer mevcut biçimlendiriciden (`LocalizedFormatting.Countdown`); bir dakikadan az kalınca "Teklif 1 dk'dan az".
  - FB13 sırası aynı: ad hiç kesilmez; kuyruk sırayla 15 pt, 13 pt'ye küçülür; sığmazsa geri sayım aşağıdaki bilgi satırına iner ("Teklif bitişine 14 dk"), sonra ödül kendi satırına.
- **Madde 3:** Detayın sağ üstünde artık tek × var: **panelin ×'i** (en üstteki). Detayın kendi ×'i kısa görünümde gizlenir.
  - Neden bu: köşedeki en üst düğme, her panelde aynı yerde duran ve oyuncunun bildiği düğme. Tek dokunuşla açılan işte ikisi zaten aynı şeyi yapıyordu: oyuncuyu geldiği şehir paneline (ya da küçük listeye) döndürür; aksi halde paneli kapatır. Liste zaten yanda olduğu için "yalnız detayı kapat" telefonda gerekmez.
  - Dokunma alanı 44×44 pt (panelin `CloseHitPixels`).
  - Detayın ×'inin tuttuğu genişlik artık başlık satırına kalır; "Teklif" etiketi Manisa satırına bu sayede sığar (844×390'da satır ~1061 birim; tr ~1007, en ~1023, de 13 pt'de ~1046 birim, Arial Bold ölçüsüyle).
- 1920×1080: başlık eski düzende, bilgi satırı "Teklif bitişine 14 dk", detayın kendi ×'i detayın sağ üstünde, panelin ×'i üstünde (iki ×, eskisi gibi).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB14s.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | Bu daldan yeni kırmızı yok | `fix/fb14-is-telefon` |
| FB14s.2 | Test Runner (EditMode): `JobScreenFirstFrameTests` (9 test) ve `Fb14OfferLabelTests` (2 test) | Hepsi geçer. Yeni: `Fb14_OnAPhone_TheHeadNamesTheOfferCountdownAndOneCloseStays_TrEnDe_844And932_1920Unchanged` (844×390, 932×430: satır "… · Teklif 18 dk" ile biter, sağ üstte tek ×, panelinki, ≥44 pt, dokununca şehir paneline döner; 1920×1080: eski düzen ve iki ×). `Fb13_OneTapOnAPhone_…` artık "… · Teklif .. dk" bekler | `fix/fb14-is-telefon` |
| FB14s.3 | Test Runner (EditMode): `OwnerFeedback2Tests`, `MapJobsLandscapeTests`, `MapOneTapJobTests`, `MapJobsCandidateTests`, `MapJobsViewLifecycleTests`, `UnityMessageSignatureTests` | Hepsi geçer | `fix/fb14-is-telefon` |
| FB14s.4 | Test Runner (PlayMode): `MapOneTapJobPlayModeTests` (4 test) | Hepsi geçer; `CityJob_OnAPhone_…_844And932` gerçek sahnede ilk karede etiketli geri sayımı ve tek ×'i de denetler | `fix/fb14-is-telefon` |
| FB14s.5 | Eski kodla kırmızı (isteğe bağlı): `44bc84c` commit'ini (yalnız testler, anahtar ve test erişimcisi) aç, FB14s.2'nin `Fb14_…` ve `Fb13_OneTapOnAPhone_…` testlerini ve FB14s.4'ün telefon testini koş | Kırmızı: "the head's countdown is labelled as the offer's" ya da "one close control in the detail's top right, found … ManagementClose … ManagementJobsDetailClose" | `fix/fb14-is-telefon` |
| FB14s.6 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view **844×390**, tr: Ankara → **Rota demosunu dene** → bir işe tek dokun | Başlık satırı "Ankara → Yalova · 433 km · … LGC · Teklif .. dk" (ya da sığan kısa biçim; sığmayan geri sayım aşağıda "Teklif bitişine .. dk"). Sağ üstte tek × | `fix/fb14-is-telefon` |
| FB14s.7 | Aynı, sağ üstteki ×'e dokun | Şehir paneline döner (Ankara), harita kıpırdamaz | `fix/fb14-is-telefon` |
| FB14s.8 | Aynı, 932×430 ve en/de | "Offer .. min" / "Angebot .. Min."; tek ×; ad "…" ile bitmez | `fix/fb14-is-telefon` |
| FB14s.9 | Aynı, 1920×1080 | Değişmedi: başlık, durum, yük, ödül satırları, "Teklif bitişine .. dk", detayın kendi ×'i detayın sağ üstünde, panelin ×'i onun üstünde | `fix/fb14-is-telefon` |
| FB14s.10 | **Emülatörlü** (Emulator Auth Test girişi, LIVE_HOLD kapalı), 844×390, tr: Ankara → Manisa → tek dokunuş | İlk karede tek satır "Ankara → Manisa · 602 km · 5.196 LGC · Teklif 14 dk"; sağ üstte tek ×; × şehir paneline döndürür | `fix/fb14-is-telefon` + backend |
| FB14s.11 | Emülatörlü, 844×390 de: aynı iş | "… · Angebot 14 Min." tek satırda (küçük boyda olabilir); sığmazsa geri sayım aşağıda "Angebot endet in 14 Min." | `fix/fb14-is-telefon` + backend |
| FB14s.12 | Emülatörlü, Sekmeler (Sözleşmeler) üzerinden açılan bir iş, 844×390 | Tek ×; dokununca panel kapanır (eskisi gibi) | `fix/fb14-is-telefon` + backend |
#### FB14 (ui). Telefonda üst bar düğmeleri ve şehir panelinde iki iş kartı — dal: `fix/fb14-ustbar-sehir`

Sahibin 89a0863 testi (844×390, Türkçe), madde 1 ve 4. Kısa görünüm alanı kuralı fb13'teki gibidir: eşik cihaz değil, nokta cinsinden yüksekliktir. 1920×1080 değişmedi.

- **Madde 1, üst bar:**
  - Altın'ın "+", zil ve dişli düğmelerinin dokunma alanı zaten 44×44 pt'ydi. Simgeler ise tuval biriminde 16–22 ile sınırlıydı. Tuval ölçeği ~0,4 olduğundan telefonda yalnız ~9 pt çiziliyordu (844×390'da 8,8 pt, 932×430'da 9,7 pt).
  - Ekran 600 pt'den kısaysa (`MapTopHud.CompactBar`: 844×390, 932×430, 2868×1320) simgeler nokta cinsinden ölçülür. "+", zil ve dişli 24 pt, cüzdan ve altın simgesi 20 pt olur.
  - Dokunma alanları en az 44×44 pt kalır. "Türkiye" seçicisi kısaltılmadı, çünkü yer yetiyor.
  - Harita üst barı ve harita dışındaki `ShellTopBar` aynı kodu kullanır.
- **Madde 4, şehir paneli:**
  - Şehir panelinin görünüm alanı 320 pt'den kısaysa (`MapCityPanel.CompactPanel`: 844×390'da ~190–212 pt, 932×430'da ~230–250 pt) görsel artık tam genişlikte üstte durmaz. Sol üstte kare olur; plaka · bölge sağında, kare üst kenarıyla aynı hizadan başlar.
  - Telefonda "Bu şehirden çıkan işler" başlığı gösterilmez. Kartlar varış şehrini zaten söyler (fb13'te telefonda gizlenen "Rota seç" başlığı gibi).
  - Düzen sırayla denenir ve ilk iki kartı kaydırmadan bütün gösteren ilk düzen seçilir. Sıra en büyük görselden başlar:
    1. Kare 3,6 sonra 3,0 yazı boyu; plaka ve depo satırı sağında.
    2. Kare 3,0 sonra 2,4 yazı boyu; yalnız plaka sağında, depo satırı altta tam genişlikte.
    3. Son çare (844×390 ve iPhone kenar boşlukları): kare 2,2 yazı boyu, plaka/depo satırı panelin en küçük yazı boyunda, çizim kenar payı daha ince.
  - Hesaba göre (Arial ölçüleriyle) çizim 844×390'da ~38–46 pt, kenar boşluklu 844×390'da ~31 pt, 932×430'da ~45 pt olur. Kare, ortada, gerilmemiş kalır.
- **1920×1080 değişmedi:** Görsel üstte tam genişlikte (panel genişliği × 0,42, eski yazı boyu sınırlarıyla), başlık görünür. Üst bar simgeleri 22, düğme boyları eskisi gibi. İkisini de testler sabitler.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB14U.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | Bu daldan yeni kırmızı yok | `fix/fb14-ustbar-sehir` |
| FB14U.2 | Test Runner (EditMode): `Fb14PhoneTopBarAndCityPanelTests` (6 test) | Hepsi geçer. Bir test kırmızıysa ilk iletisini gönder (testler henüz Unity'de çalıştırılmadı). En dar durum: kenar boşluklu 844×390'da şehir paneli ("insets" yazan satırlar) | `fix/fb14-ustbar-sehir` |
| FB14U.3 | Test Runner (EditMode): `MapCityPanelFeedbackTests`, `Fb12CityPanelAndCargoTests`, `Fb13CityCardAndIconTests`, `MapTopHudTests`, `ShellTopBarTests`, `AppChromeTests`, `MapCityCardsAndJobsTypeTests` | Hepsi geçer. `MapCityPanelFeedbackTests`'teki "plaka görselin altında" kuralı kısa görünümde "plaka karenin sağında, üst kenarından" oldu | `fix/fb14-ustbar-sehir` |
| FB14U.4 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view **844×390**, tr | Üst barda "+", zil, dişli belirgin büyük (~24 pt). Her birine dokununca kendi işi açılır; komşusuna değmez. Hiçbir şey üst üste binmez | `fix/fb14-ustbar-sehir` |
| FB14U.5 | Aynı, Ankara'ya dokun | Atakule solda kare, yanında "Plaka 06 / İç Anadolu Bölgesi", depo satırı. "Bu şehirden çıkan işler" başlığı yok. Kaydırmadan en az **iki** iş kartı bütün görünür | `fix/fb14-ustbar-sehir` |
| FB14U.6 | Aynı, **Rota demosunu dene** | Kartlar görselin ve depo satırının altında; kaydırınca diğerleri ve bonus satırı gelir. Demoda başlığın yerinde "Demo" işareti satırı durur. Bu yüzden 844×390'da ikinci demo kartının altı kaydırmadan biraz kesik kalabilir (yalnız demo; gerçek tekliflerde FB14U.5 ve FB14U.10 geçerli) | `fix/fb14-ustbar-sehir` |
| FB14U.7 | Aynı, 932×430 ve dil en/de | Aynı; görsel biraz daha büyük, yazılar "…" ile bitmez | `fix/fb14-ustbar-sehir` |
| FB14U.8 | Şirket sekmesine geç (844×390) | Üst bar haritadakiyle aynı: büyük "+", zil, dişli; hiçbiri binmez | `fix/fb14-ustbar-sehir` |
| FB14U.9 | 1920×1080, tr: Ankara | Eski düzen: Atakule üstte tam genişlikte, "Bu şehirden çıkan işler" başlığı var. Üst bar simgeleri eskisi kadar | `fix/fb14-ustbar-sehir` |
| FB14U.10 | **Emülatörlü** (giriş: **LogistiCore → Dev → Emulator Auth Test**; LIVE_HOLD kapalı), 844×390, tr: Ankara (5 teklif) | İlk iki kart kaydırmadan bütün; "Tek rota" etiketi kartın içinde; görsel solda kare | `fix/fb14-ustbar-sehir` + backend |
| FB14U.11 | Emülatörlü, 844×390 ve 932×430: 2 teklifi olan bir şehir (ör. Kahramanmaraş ya da seed'de 2 işi olan şehir) | İki kart da kaydırmadan bütün; deposu olmayan şehirde "Burada deponuz yok" satırı | `fix/fb14-ustbar-sehir` + backend |

#### FB15 (sim). İş ekranı kırmızıları — dal: `fix/fb15-kirmizi-sim`

Sahibin 6312d80 koşusundaki (EditMode 10, PlayMode 2 kırmızı) iş ekranı kırmızıları. 1920×1080 düzen kodu değişmedi; hiçbir test gevşetilmedi, atlanmadı ya da silinmedi.

- **`JobScreenFirstFrameTests.Accept_BackendError_…` (kod hatası):** İş kartı, çağrının içinde biten her başarısız kabulü "gönderilmedi" sayıyordu. Bu kural LIVE_HOLD reddi içindi. Ama backend hatası da aynı anda dönebilir (testteki eşzamanlı invoker). `MapJobsView.TryAccept` artık yalnız komut hiç çıkmadıysa (`InvokeCount` artmadı) ya da adaptör LIVE_HOLD dediyse "gönderilmedi" der. Kabul giderse ve backend hata dönerse, kabul gönderilmiş sayılır ve uyarı yine düğmenin üstünde görünür.
- **`MapOneTapJobPlayModeTests` iki testi (test ortamı):** Çalışan haritada `MapCommandShell.LateUpdate` her karede Game view boyutuna göre yeniden yerleşir. Test 1920×1080 pozlasa da bir kare sonra Game view'in boyutu (telefon testinden kalan kısa görünüm) geçerli oluyordu: 1920 kontrolü kompakt düzeni görüyordu, detayın kendi ×'i gizliydi. Yeni test seam'i `MapCommandShell.HoldPosedScreenForTests` (internal) bu testlerde pozu tutar. Kapatma testi telefonda fb14 kararına göre panelin ×'ine basar.
- **Motorsuz harness bunları neden görmedi:** Üçü de motor ister. EditMode testi sahne açar ve Firebase.Auth yükler (harness'te "OTHER"). PlayMode testleri harness'te hiç koşmaz.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB15s.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `JobScreenFirstFrameTests` 9/9 geçer; bu daldan yeni kırmızı yok (kalan kırmızılar ui dalının alanı) | `fix/fb15-kirmizi-sim` |
| FB15s.2 | Test Runner (EditMode): `JobScreenFirstFrameTests`, `OwnerFeedback2Tests`, `MapJobsViewLifecycleTests` | Hepsi geçer (LIVE_HOLD reddi hâlâ "gönderilmedi") | `fix/fb15-kirmizi-sim` |
| FB15s.3 | Game view'i **844×390** bırak; Test Runner (PlayMode): `MapOneTapJobPlayModeTests` (4) | Dördü de geçer: 1920 kontrolleri Game view boyutundan bağımsız | `fix/fb15-kirmizi-sim` |
| FB15s.4 | Aynı, Game view **1920×1080** | Dördü de geçer | `fix/fb15-kirmizi-sim` |
| FB15s.5 | Emülatörsüz Play `WorldMapVerticalSlice`, Game view'i oyun sırasında 1920×1080 ↔ 844×390 değiştir | Düzen anında yeni boyuta geçer (seam yalnız testlerde açık) | `fix/fb15-kirmizi-sim` |
| FB15s.6 | **Emülatörlü** (Emulator Auth Test, LIVE_HOLD kapalı), 844×390, tr: Ankara → Manisa → **Kabul et** | LIVE_HOLD uyarısı düğmenin hemen üstünde, birkaç saniye sonra kaybolur; başlık altındaki küçük satırda değil (değişmedi) | `fix/fb15-kirmizi-sim` + backend |
#### FB15 (ui). 6312d80 kırmızıları (şehir paneli, yük, tesis) ve telefonda depo satırı ile küçük iş başlığı — dal: `fix/fb15-kirmizi-ui`

Sahibin 6312d80 koşusundaki ui kırmızıları ve iki yeni istek (yalnız telefon; 1920×1080 düzeni değişmedi).

- **Ortak neden (8 kırmızının 6'sı):** `Fb12OfferFixture` sayfaları istemcinin okuduğu gibi `ClientStoreBridge` ile kurar; bu "güvenilir" (sentetik olmayan) bir anlık görüntüdür. `MapJobsStore.Override` / `MapWarehouseStore.Override` böylesini sessizce yok sayar (canlı oturumu yalnız fixture ezebilir). Paneller bu yüzden kart çizmedi ve "Warehouse status isn't loaded" yazdı. Fixture artık aynı veriyi fixture olarak koyar ve yüklendiğini doğrular (`Fb12OfferFixture.Show`, `ShowAnkaraWarehouse`). Override canlı emülatör verisinin de önüne geçtiği için sonuç test sırasına bağlı değil.
- **Tesis kartı (tr İngilizce):** Edit modunda OnEnable çalışmaz; HUD dil değişimini duymaz. Test artık `FacilityHudTests` gibi `Apply` ile kopyayı kirletip tablo gelene kadar bekliyor.
- **`CityPanel_FitsCopy…` 1920:** fb13'ten beri her açılışta `SetCityImage` "bir daha yerleştir" bayrağını kuruyordu ve `Layout` bunu silmiyordu (kod hatası; her açılışta ikinci, gereksiz yerleşim). `Layout` artık bayrağı siliyor. Ölçüm sırasında font atlası yenilenirse bayrak yine kurulur. Görünen düzen aynı.
- **`CityPanel_ShowsTheCity…` 844:** Test kendi "anahtar = metin" çözücüsünü kullanıyor. fb14'te plaka telefonda karenin yanına geçince boşluksuz uzun anahtar "ops.city.plate 3…" diye kesildi. Çözücü artık kısa yer tutucu veriyor ("P{0}", bölge "R"). Plakanın "…" ile kesilmediği de ayrıca denetleniyor.
- **Depo satırı (telefon):** "Burada deponuz var" telefonda kısa kopyaya geçti ve tek satırda kalıyor, gerekirse panelin en küçük boyuna iniyor. Kısa kopyalar: "Deponuz var" / "Your warehouse" / "Dein Lager"; yok için "Deponuz yok" / "No warehouse" / "Kein Lager". Yeni anahtarlar `ops.city.warehouse.yes_short` ve `.no_short`. 1920×1080 tam cümleyi korur.
- **"Bu şehirden çıkan işler" (telefon):** Her düzen önce küçük başlıkla denenir (kartların okunur alt sınırı, ~12 pt). İlk iki kart bütün kalıyorsa başlık gösterilir, kalmıyorsa gizlenir. Görsel başlık için küçülmez. Hesaba göre (Arial):
  - 932×430: başlık her yerde görünür.
  - 844×390 kenar boşluksuz: Ankara tr dışında görünür.
  - 844×390 kenar boşluklu: görünmez.
  - Test her durumda sayıları çıktıya yazar.

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| FB15U.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `Fb12CityPanelAndCargoTests`, `Fb13CityCardAndIconTests`, `Fb14PhoneTopBarAndCityPanelTests`, `MapCityCardsAndJobsTypeTests`, `MapRouteChoiceViewTests` yeşil; bu daldan yeni kırmızı yok | `fix/fb15-kirmizi-ui` |
| FB15U.2 | Test Runner: `Fb14…CityPanel_OnPhones…` çıktısı | Her ekran/dil/şehir için "title=shown/hidden viewport=… cards bottom=…" satırı; gizliyse "with the title" değeri görünüm alanını aşar | `fix/fb15-kirmizi-ui` |
| FB15U.3 | Emülatörsüz Play `WorldMapVerticalSlice`, 932×430, tr: Rota demosunu dene → Ankara | Atakule solda kare; "Deponuz var" tek satır; altında küçük "Bu şehirden çıkan işler"; iki kart kaydırmadan bütün | `fix/fb15-kirmizi-ui` |
| FB15U.4 | Aynı, 844×390, tr/en/de | Depo satırı tek satır (yalnız kalan kelime yok). Başlık yalnız iki kart bütün kalıyorsa görünür | `fix/fb15-kirmizi-ui` |
| FB15U.5 | 1920×1080, tr: Ankara | Değişmedi: görsel üstte tam genişlik, "Burada deponuz var", büyük başlık | `fix/fb15-kirmizi-ui` |
| FB15U.6 | Emülatörlü (**LogistiCore → Dev → Emulator Auth Test**, LIVE_HOLD kapalı), 844×390 ve 932×430: Ankara (5 teklif), Kayseri ya da 2 teklifli şehir | Ankara'da "Deponuz var", depo olmayan şehirde "Deponuz yok", tek satır; ilk iki kart bütün | `fix/fb15-kirmizi-ui` + backend |
| FB15U.7 | Tesis sahnesi, dil tr, kabul edilmiş soğuk iş yanaşınca | Kartta "Dondurulmuş gıda · Soğuk yük" ve "14,5 t" | `fix/fb15-kirmizi-ui` |

### Unity koşusu: `feature/ui-gorsel-cila` (`cf1cce9`), 21 Aralık — dal: `integration/v2-isler`

Ana klasörde, Unity 6000.3.23f1 (Mac), yönetici tarafından Unity MCP ile çalıştırıldı. Kod değiştirilmedi.

| Adım | Sonuç |
|---|---|
| Derleme (yenileme sonrası) | 0 hata; 6 uyarı (4 eski, 2 yeni CS0414: `MapCommandShell._cityRight`, `MapFleetView._placed`) |
| LogistiCore/Foundation/Setup | Hatasız |
| LogistiCore/Map/Bake Türkiye Network | "Türkiye network is up to date" |
| LogistiCore/Map/Setup World Map | Hatasız |
| EditMode Run All | 1625 test: 1616 geçti, 0 kaldı, 9 atlandı (elle çalıştırılan canlı emulator testleri) |
| PlayMode Run All | 28 test: 28 geçti, 0 kaldı |
| Console | Yeni hata yok; yalnız beklenen "google-services.json / GoogleService-Info.plist bulunamadı" bilgisi |

Arkadaşın notundaki bilinen 3 kırmızı (ProjectSettings hash'i, satır sonu, ülke adı bellek ölçümü) bu koşuda çıkmadı. Unity'siz kontroller: 4 assembly 0 hata, Unity mesaj kontrolü 0 bulgu, motorsuz testler 503/0; backend birim 336/336, emulator 188/188.

### İ9 [i9-ortam]: istemci ortamı tek yerden — dal: `feat/i9-ortam-livehold`

`ClientEnvironmentSettings.environment` tek seçim (Unconfigured / LocalEmulator / Development / Production). Yeni Production profili (proje, iOS/Android app id ve key) commit'li asset'te boş; yalnız gitignore'lu `LocalClientEnvironment` doldurur. Production, commit'li `ClientLaunchSwitches.ProductionApproved` (kapalı) ve eksiksiz profil olmadan reddedilir. Yeni salt okunur menü: **LogistiCore → Backend → Show Active Environment**. Ayrıntı: `docs/release/canli-ortam.md`. Unity'siz: 4 assembly 0 hata, mesaj kontrolü 0, motorsuz 510/0 (5 yeni test motor ister).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ9O.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ClientEnvironmentLaunchTests` (12) ve `ClientConnectionPolicyTests`, `FirebaseClientTests` yeşil | `feat/i9-ortam-livehold` |
| İ9O.2 | **LogistiCore → Backend → Show Active Environment** (yerel emülatör asset'i varken) | Console: "Source: LocalClientEnvironment", "Environment: LocalEmulator", "Decision: ConnectToEmulator", "Local emulator values pass"; hiçbir değer yazılmaz ("set/empty") | `feat/i9-ortam-livehold` |
| İ9O.3 | `LocalClientEnvironment` Inspector'ı | Yeni "Production" bölümü boş görünür; commit'li `ClientEnvironment` asset'i değişmez, `git status` temiz | `feat/i9-ortam-livehold` |
| İ9O.4 | Emülatörlü Play (**LogistiCore → Dev → Emulator Auth Test**) | Öncekiyle aynı: bağlanır, okur; komutlar LIVE_HOLD | `feat/i9-ortam-livehold` |

### İ9 [i9-livehold]: LIVE_HOLD ortama bağlı — dal: `feat/i9-ortam-livehold`

`ClientCommandAuthorization.AllowsLiveFunctions` artık sabit `false` değil: yalnız Production + eksiksiz profil + hazır `ConnectToProduction` bağlantısı + commit'li `ClientLaunchSwitches.LiveCommands` açıkken `true`. Anahtar kapalı, yani davranış aynı: her canlı komut `LIVE_HOLD`. Dört komut çağırıcısı (harita, tesis, günlük, hesap silme) tek kontrol `AllowsDispatch` kullanıyor; emülatör kapısı değişmedi. Ayrıntı: `docs/release/canli-ortam.md`. Unity'siz: 4 assembly 0 hata, mesaj kontrolü 0, motorsuz 515/0 (başlangıçta geçen hiçbir test düşmedi; 3 yeni test motor ister).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ9L.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ClientLiveHoldSwitchTests` (8) yeşil; mevcut LIVE_HOLD testleri (`LiveHoldMessageTests`, `ClientCommandSessionTests.LiveFunctionsInvoker_StaysHold`, `FacilityCommandFailuresTests`, `ClientDailyTests`, `AccountTests`, `MapJobsAcceptTests`) değişmeden yeşil | `feat/i9-ortam-livehold` |
| İ9L.2 | Emülatörlü Play (**LogistiCore → Dev → Emulator Auth Test**): bir iş kabul et, günlük ödül al, tesiste inşa dene | Öncekiyle aynı: komutlar LIVE_HOLD mesajıyla düşer, okumalar çalışır | `feat/i9-ortam-livehold` |

#### İ9 sürüm (ui). Sürüm 2.0.0 ve sürüm ayarları kontrol menüsü — dal: `feat/i9-surum-build`

`ProjectSettings.asset` içinde yalnız `bundleVersion` `1.0` → `2.0.0` oldu. Android versionCode (1) ve iOS Build (0) bilerek yer tutucu kaldı; gerçek sayıları sahibi verir. Paket adı/bundle id değişmedi (`com.ethemsincar.logisticore`). Yeni salt okunur menü: **LogistiCore/Release/Check Release Settings** (ayrıntı `docs/release/build-ve-yayin.md` bölüm 4a).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ9S.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ReleaseSettingsCheckTests` yeşil (28 test), yeni kırmızı yok | `feat/i9-surum-build` |
| İ9S.2 | Player Settings > Other Settings > Version | `2.0.0` (iOS ve Android) | `feat/i9-surum-build` |
| İ9S.3 | **LogistiCore/Release/Check Release Settings** | Console'da tek sarı rapor: Version, Android application id, iOS bundle id OK; versionCode, iOS build, keystore, team id, splash, environment, iOS/Android ikon MISSING; iOS target device DECIDE. Şifre hiçbir yerde görünmez | `feat/i9-surum-build` |
| İ9S.4 | Menüden sonra `git status` | `ProjectSettings/` değişmemiş (menü salt okunur) | `feat/i9-surum-build` |

#### İ9 ikon (ui). Üç uygulama ikonu konsepti projede, seçim yapılmadı — dal: `feat/i9-surum-build`

`tools/copy-app-icons.py` üç konsepti `Assets/Game/AppIcon/<A-Dock|B-Monogram|C-Crate>/` altına kopyaladı (iOS 1024, Android legacy 512; Android adaptive katmanları yalnız A'da). Player Settings'te ikon atanmadı. Yeni menü **LogistiCore/Release/Apply App Icon/A (Dock) | B (Monogram) | C (Crate)** yalnız sahibi çalıştırınca ve onaylayınca `ProjectSettings.asset` yazar (ayrıntı `docs/release/build-ve-yayin.md` bölüm 4b).

| # | Adım | Beklenen | Dal |
|---|---|---|---|
| İ9I.1 | Unity açılınca Console | `Assets/Game/AppIcon` içe aktarılırken hata/uyarı yok; `.meta` dosyaları değişmiyor (`git status` temiz) | `feat/i9-surum-build` |
| İ9I.2 | **LogistiCore/Foundation/Run Edit Mode Tests** | `AppIconPlanTests` yeşil (6 test) | `feat/i9-surum-build` |
| İ9I.3 | Project penceresinde `Assets/Game/AppIcon/A-Dock/ios-marketing-1024.png` | Inspector: Texture Type Default, Mip Maps kapalı, Compression None, Non-Power of 2 None | `feat/i9-surum-build` |
| İ9I.4 | (Seçim yapıldığında) **LogistiCore/Release/Apply App Icon/<seçilen>** → Apply | Console'da iOS Application/Settings/Notifications/Spotlight/Marketing ve Android Legacy/Round/Adaptive satırları; Player Settings → iOS/Android → Icon alanları dolu. Android'de Adaptive'in arka planı arkada, işaret önde | `feat/i9-surum-build` |
| İ9I.5 | Ardından **LogistiCore/Release/Check Release Settings** | iOS app icon ve Android app icon OK; `git diff ProjectSettings` yalnız ikon satırlarını gösterir, sahibi commit eder | `feat/i9-surum-build` |
| İ9I.6 | Cancel ile çık | Hiçbir şey değişmez | `feat/i9-surum-build` |

#### İ9 sürüm değerleri. Sahibin numaraları ve iPhone Only — dal: `feat/i9-surum-degerleri`

Sahibin kararı (21 Aralık): iOS sürüm 2.0.0, build 1; Android versionCode 200 (son canlı kod 33); iPhone Only. `ProjectSettings.asset`'te yalnız üç satır değişti: `targetDevice: 0`, `buildNumber.iPhone: 1`, `AndroidBundleVersionCode: 200`. Kontrol artık iOS build'i Android versionCode'la karşılaştırmaz (iOS build her sürümde 1'den başlar). Bu satırlar İ9S.3'ün yerine geçer.

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| İ9V.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ReleaseSettingsCheckTests` yeşil (30 test), yeni kırmızı yok | `feat/i9-surum-degerleri` |
| İ9V.2 | Player Settings > iOS > Other Settings | Build `1`, Target Device **iPhone Only**; Android > Bundle Version Code `200`; Version `2.0.0` | `feat/i9-surum-degerleri` |
| İ9V.3 | **LogistiCore/Release/Check Release Settings** | Sarı rapor `6 OK, 6 MISSING, 0 DECIDE`. MISSING yalnız: Android keystore, Apple team id, splash logo, client environment, iOS app icon, Android app icon (ikonu sahibi sonra seçecek) | `feat/i9-surum-degerleri` |
| İ9V.4 | Unity'yi açıp kapattıktan sonra `git diff ProjectSettings` | Fark yok (Unity değerleri yeniden yazmaz) | `feat/i9-surum-degerleri` |

#### İ9 canlı proje ve Team ID. Sahibin kararları — dal: `feat/i9-proje-team`

Sahibin kararı (21 Aralık): canlı proje `logisticore-53ab4`, bölge `us-central1`, Apple Team ID `BJ24XW4P9M`. `ProjectSettings.asset`'te yalnız `appleDeveloperTeamID` satırı değişti (`appleEnableAutomaticSigning`, `cloudProjectId`, `organizationId` aynı). Proje kimliği yalnız belgelerde karar olarak durur; yapılandırma, `ClientEnvironment.asset` ve C# kodu değişmedi. Bölge istemci sabiti ve backend varsayılanıyla aynı. Bu satırlar İ9V.3'ün yerine geçer.

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| İ9T.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ReleaseSettingsCheckTests` yeşil (30 test; `CommittedProjectSettings_HaveTheOwnersV2Numbers` Team ID'yi de denetler), yeni kırmızı yok | `feat/i9-proje-team` |
| İ9T.2 | Player Settings > iOS > Other Settings > Signing Team ID | `BJ24XW4P9M`; Automatically Sign kapalı (değişmedi) | `feat/i9-proje-team` |
| İ9T.3 | **LogistiCore/Release/Check Release Settings** | Sarı rapor `7 OK, 5 MISSING, 0 DECIDE`. MISSING yalnız: Android keystore, splash logo, client environment, iOS app icon, Android app icon | `feat/i9-proje-team` |
| İ9T.4 | Unity'yi açıp kapattıktan sonra `git diff ProjectSettings` | Fark yok | `feat/i9-proje-team` |

### İ9 backend: Firestore kuralları ve indeksler — dal: `feat/i9-kurallar-indeks`

Unity'de kontrol edilecek bir şey yok (istemci kodu değişmedi). Backend: `npm run check` ve `npm run test:emulators` (yeni `firestoreRules` testleri). Deploy komutu ve geri dönüş: `docs/release/firestore-ve-hosting.md`.

### İ9 backend: hesap silme web sayfası — dal: `feat/i9-kurallar-indeks`

Unity'de kontrol edilecek bir şey yok. Sahip isterse `backend/hosting/public/hesap-silme/index.html` dosyasını tarayıcıda açıp üç dili okuyabilir (sayfa dış adrese istek yapmaz). Test: `npm run check` içinde `deletionPage.unit.test.mjs`.

#### İ9 uygulama içi hesap silme, misafir dahil — dal: `feat/i9-misafir-silme`

Sahibin kararı (21 Aralık): Ayarlar'ın en altında "Hesap" başlığı ve "Hesabı sil" düğmesi herkese görünür, misafir (anonim) dahil, `AccountFeatures.SignIn` kapalı olsa da. Başlık Ses sütununda Oyun rehberi hizasında; düğme Efekt kalitesi hizasında. Düğme ortak düğme setinin geri alınamaz ikincil düğmesidir (`UiButtons.Secondary(..., true)`, paletin uyarı rengi `MapHudPalette.Warn`; palette ayrı bir kırmızı yok). "Giriş yap / Çıkış yap" satırı İ7'deki gibi yalnız ayar açıkken görünür; o zaman aynı hizayı paylaşırlar (solda giriş, sağda silme). Kartın boyu değişmedi, hiçbir satır küçülmedi. Onay penceresinde "Bu işlem geri alınamaz." metni ve altında uyarı renginde misafir satırı var. SİL yazarak onay, bir dokunuş = bir çağrı ve otomatik yeniden denemenin olmaması aynı kaldı. Canlı komutlar kapalıyken çağrı LIVE_HOLD ile reddedilir; pencere "Silme tamamlanmadı. Tekrar dene." der. Unity'siz kontroller: 4 assembly 0 hata, mesaj kontrolü 0, motorsuz harness 551/0 (yeni 14 test vakası motor ister).

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| İ9M.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `AccountTests` yeşil: yeni `AccountSection_*` (11 vaka) ve `DeleteDialog_SaysItCannotBeUndone_AndWarnsGuests` (3 dil), güncellenen 4 İ7 testi; yeni kırmızı yok | `feat/i9-misafir-silme` |
| İ9M.2 | Play, haritada dişli → Ayarlar (Game view 844×390 ve 1920×1080) | Sağ sütunun altında "Hesap" başlığı, altında pembe çizgili/yazılı "Hesabı sil" düğmesi. Kesilmiş metin yok; Dil, Ses ve diğer satırlar eskisiyle aynı yerde ve boyda | `feat/i9-misafir-silme` |
| İ9M.3 | Dili English ve Deutsch yap | Başlık "Account" / "Konto", düğme "Delete account" / "Konto löschen"; yazı düğmeye sığar | `feat/i9-misafir-silme` |
| İ9M.4 | "Hesabı sil"e dokun | Onay penceresi: "Bu işlem geri alınamaz." metni, uyarı renginde "Misafir olarak oynuyorsan bu cihazdaki ilerlemen de silinir.", "Onaylamak için SİL yaz"; "Kalıcı olarak sil" SİL yazılana kadar kapalı | `feat/i9-misafir-silme` |
| İ9M.5 | SİL yaz, "Kalıcı olarak sil"e bir kez dokun | "Silme tamamlanmadı. Tekrar dene." (LIVE_HOLD; oyundan çağrı çıkmaz). Kendiliğinden tekrar denemez; ikinci dokunuş yeni bir deneme | `feat/i9-misafir-silme` |
| İ9M.6 | (İsteğe bağlı) **LogistiCore → Dev → Account Emulator Test** ile ayar açıkken Ayarlar | "Giriş yap" solda, "Hesabı sil" sağda, aynı hizada; ikisi de sığar | `feat/i9-misafir-silme` |

#### Şirket kartı XP eşiği ve kuruluş tarihi — dal: `feat/xp-esik-kurulus`

Sahibin kararı (21 Aralık): Şirket kartında XP çubuğu ve "Kuruluş" dolsun. `getMyEconomyState` artık `levelFloorXp` ve `nextLevelXp` (son seviyede `null`) gönderir; değerler şirketin config'indeki `thresholds` eğrisinden gelir. `getMyCompanyState` `foundedAt` gönderir; kaynak şirket belgesinde zaten saklanan `createdAt` sunucu zaman damgasıdır. Çubuk `(xp - taban) / (sonraki - taban)` kadar dolar, son seviyede tam doludur. Kuruluş Türkiye saatine göre yalnız tarih olarak görünür, ham ISO görünmez. Alanları göndermeyen eski backend'de çubuk boş kalır, Kuruluş "—" yazar. Kart düzeni c21851b ile aynıdır. Unity'siz kontroller: 4 assembly 0 hata, mesaj kontrolü 0, motorsuz harness 608/0 (yeni 2 kart testi motor ister).

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| XPK.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `CompanyLevelBandTests` (6) ve `CompanyCardTests` yeşil; yeni `ReadBandAndFoundedAt_FillTheXpBarAndFounded` ve `FoundedAt_FollowsTheLanguage` dahil; yeni kırmızı yok | `feat/xp-esik-kurulus` |
| XPK.2 | Emülatörü bu dalın backend'iyle başlat, dev oyuncuyla Play → Şirket sekmesi (844×390 ve 1920×1080) | XP çubuğu seviye içindeki ilerleme kadar dolu; "Kuruluş" altında şirketin kurulduğu gün (ör. 21.12.2026). Kesilmiş metin yok | `feat/xp-esik-kurulus` |
| XPK.3 | Dili English ve Deutsch yap | Tarih dilin kısa tarih biçiminde (en: 12/21/2026); çubuk değişmez | `feat/xp-esik-kurulus` |
| XPK.4 | Emülatörsüz Play → Şirket sekmesi | Demo: çubuk boş, Kuruluş "—" (eskisi gibi) | `feat/xp-esik-kurulus` |

#### Ş8 şehir açma istemci okuma modeli ve komutları — dal: `feat/sehir-acma-s8`

Görünen bir değişiklik yok; Ş9–Ş11 ekranları bunu okuyacak. İstemci `getMyCityState`'i girişte okur (merkez, açık şehirler, kapalı şehrin fiyatı ve seviye şartı) ve `MapCityStore`'da tutar. Okuma merkez vermezse (giriş yok, okuma gelmedi, oyuncu henüz seçmedi) ev şehri Ankara sayılır. `selectHeadquarters` ve `unlockCity` yalnız şehir id'si gönderir; yalnız güvenilir okumada çıkar (demo veya fixture'da çıkmaz); canlı komutlar kapalıyken LIVE_HOLD ile reddedilir; bir dokunuş bir çağrıdır, kendiliğinden tekrar denenmez. Backend kabul ederse istemci şehri kendisi açmaz, durumu yeniden okur. Sözleşmede §7'nin alan adları (`cities`, `currency`, `scale`) sabitlendi; backend Ş3/Ş4 bunlara göre yazılmalı. Unity'siz kontroller: 4 assembly 0 hata, mesaj kontrolü 0, motorsuz harness 618/0 (yeni 13 testin 10'u geçti, 3'ü motor ister).

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| Ş8.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `ClientCityTests` (13) yeşil; özellikle motor isteyen `Session_CommandIsOneIntentAndLiveHoldIsNeverRetried`, `FunctionsInvoker_HoldsCommandsWhileLiveCommandsAreOff`, `Commands_GoOutOnlyOnATrustedStateOncePerTapAndReadAgain`; yeni kırmızı yok | `feat/sehir-acma-s8` |
| Ş8.2 | Play (emülatörsüz ve emülatörle) | Harita, İşler, Şirket eskisi gibi; Console'da yeni hata yok (backend `getMyCityState` henüz yoksa okuma sessizce hata durumunda kalır; girişte bir kez okunur, yeniden okuma Ş10 ekranlarıyla bağlanır) | `feat/sehir-acma-s8` |

#### Misafir anonim oturum (sahip kararları 22 Aralık) — dal: `feature/misafir-anonim`

"Misafir olarak devam et" anonim Firebase oturumu açar; `createCompany` ve `selectHeadquarters` yalnız yerel emülatörde gönderilir; sonraki Apple/Google girişi misafire bağlanır. Yepyeni misafirde merkez ekranı henüz açılmaz (şirket adı ve ekonomi kurulumu için sahip kararı bekleniyor, `docs/release/giris.md` "Açık (22 Aralık)").

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| MA.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | `AccountGuestSessionTests`, `AccountGuestLinkTests`, `ClientEmulatorFirstRunCommandsPureTests`, `ClientEmulatorFirstRunCommandsTests` (3), `AccountFirstRunTests` (yeni: `Welcome_AGuestWithoutABackendStillPlaysOn`, `Guest_LaterSignsInFromSettings_TheProviderTapReachesTheAuthenticator`) yeşil | `feature/misafir-anonim` |
| MA.2 | Emülatörle, yeni kurulum (PlayerPrefs ve Auth emülatörü temiz): Play → hoş geldin → **Misafir olarak devam et** | Düğme kısa süre meşgul, ekran kapanır. Auth emülatöründe yeni bir **anonim** kullanıcı (arayüz kapalı; terminalde `curl -s -H 'Authorization: Bearer owner' -X POST http://127.0.0.1:9099/identitytoolkit.googleapis.com/v1/projects/demo-logisticore-local/accounts:query -H 'Content-Type: application/json' -d '{}'` sayıyı ve sağlayıcısız kullanıcıyı gösterir); Functions emülatör günlüğünde okumalar artık kimlikli (auth MISSING yok) | `feature/misafir-anonim` |
| MA.3 | MA.2'den sonra Stop/Play | Hoş geldin bir daha çıkmaz; Auth emülatöründe ikinci anonim kullanıcı açılmaz | `feature/misafir-anonim` |
| MA.4 | Emülatörsüz Play → Misafir olarak devam et | Ekran eskisi gibi kapanır, demo oynanır; Console'da yeni hata yok | `feature/misafir-anonim` |

#### İlk kurulum ve şirket adı (sahip kararları 22 Aralık, ikinci tur) — dal: `feature/ilk-kurulum`

Giriş/misafir → şirket yoksa şirket adı ekranı → `createCompany` → ekonomi → başlangıç filosu ve tesisi → merkez seçimi → rehber. Şirketi olan ad ekranını görmez. Açılışta rehber artık hoş geldinden önce açılmaz.

| # | Ne yapılır | Beklenen | Dal |
| --- | --- | --- | --- |
| İK.1 | **LogistiCore/Foundation/Run Edit Mode Tests** | Yeşil: `MapCompanySetupTests` (12), `ClientCompanySetupPureTests` (6), `ClientCompanySetupSessionTests` (5), `ClientEmulatorFirstRunCommandsTests`, `CompanyNamePureTests`, `CompanyNamePanelTests` (844×390 ve 1920×1080 dahil), `AppFirstRunStartupTests` (5), `AppFirstRunCompanyTests` (6), `AppTutorialTests.AnyOpen_FollowsTheGuideOnEveryScreen`, `CompanyCardTests.CreatedCompanyName_ShowsAsTheBackendStoredIt` (2) | `feature/ilk-kurulum` |
| İK.2 | Emülatörle (backend `feature/sirket-adi` ile), yeni kurulum (PlayerPrefs ve Auth emülatörü temiz): Play → hoş geldin → **Misafir olarak devam et** | Hoş geldinden önce rehber açılmaz. Sonra şirket adı kartı açılır, alanda "Star Logistics" (tr: "Yıldız Lojistik"). **Devam** → kart "Şirketin kuruluyor…" der, Functions günlüğünde sırayla `createCompany`, `initializeCompanyEconomy`, `provisionCompanyStarterFleet`, `provisionCompanyStarterFacility` birer kez; kart kapanır, merkez seçimi açılır; seçimden sonra rehber | `feature/ilk-kurulum` |
| İK.3 | İK.2'de **Devam**'dan önce alana `Ab` yaz | "Ad en az 3 karakter olmalı." (en: "The name needs at least 3 characters."); yazı alanda kalır; düzeltip Devam → şirket kurulur. `Ab@c` → "Yalnız harf, rakam ve boşluk."; 21+ karakter → "Ad en fazla 20 karakter olabilir." | `feature/ilk-kurulum` |
| İK.4 | İK.2'den sonra Stop/Play | Ad ekranı çıkmaz (şirket var); merkez seçildiyse hiçbir ilk kurulum ekranı çıkmaz; Functions günlüğünde yalnız okumalar, yeni komut yok. Şirket sekmesinde ad görünür | `feature/ilk-kurulum` |
| İK.5 | Emülatörsüz Play | Ad ekranı çıkmaz, demo eskisi gibi; rehber hemen gelir (Firebase "Offline": bekleme yok); Console'da yeni hata yok | `feature/ilk-kurulum` |
| İK.6 | Yeni şirkette İşler sekmesi | Teklif yoksa boş: teklifleri `npm run seed:emulator-offers` (onaylı test kullanıcısı) üretir; istemci `generateCompanyContractOffers` göndermez | `feature/ilk-kurulum` |

#### Canlı Yollar ve Tesis Anları — bilinen, commit'i engellemeyen kırmızılar (sahip kararı 22 Aralık) — dal: `feature/ui-gorsel-cila`

Bu iki testin beklentisi değiştirilmedi. Kırmızı çıkarlarsa önce aşağıdaki nedene bak; neden başkaysa gerçek bir hatadır.

| Test (EditMode) | Neden kırmızı olur | Nasıl ayırt edilir |
| --- | --- | --- |
| `MapTopHudTests.ProtectedFiles_UnchangedAndNoFakeChrome` | Android modülü kurulu bilgisayarda Unity açılırken `ProjectSettings/ProjectSettings.asset` dosyasına boş Android simge satırları (`m_Textures: []`) ekler; test çalışma kopyasının özetini karşılaştırır. | `git diff ProjectSettings/ProjectSettings.asset` yalnız bu satırları gösterir ve `git show HEAD:ProjectSettings/ProjectSettings.asset \| sha256sum` testin beklediği değerdir. Dosya commit edilmez, `git checkout --` ile geri alınır. |
| `MapCountryLabelTests.Margin_KeepsSeparatedEuropeanNamesCenteredAndMeasuresRegionalCost` | Belleği `GC.GetTotalMemory` ile, yani tüm Unity süreci için ölçer; başka iş parçacıkları o sırada bellek ayırınca 8192 sınırı aşılır. Tek başına batch'te 3 koşunun 2'sinde kırmızıydı, aşan bölge her seferinde değişti. | Yalnız `bytes` denetimi (bölge adı ve "less than 8192") kırmızıdır. Aynı seçimin kendi iş parçacığındaki ayırmasını `MapPanelCoverTests.CountryNamesAndPanelCovers_AllocateNothing` ölçer; o yeşil kalmalıdır. |
