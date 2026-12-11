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

Son kurulum: 11 Aralık 2026, `integration/v2-day11` koduyla. Test hesabı: Ankara, kasa **65 LGC**, seviye 3, Şirket Puanı **856** (bu hafta 856), 1 depo işçisi, R3 şantiyesi 23:54'te biter (teslim alınmadı).
Günlük (11 Aralık): 1. gün giriş ödülü **1.000 LGC** alınabilir; görevler kolay "2 teslimat" **1/2**, orta "inşaat bitir" **0/1**, zor "2 uzun teslimat" **0/2**. Gün 00:00'da (UTC+3) değişir; test günü farklıysa yöneticiden güncel değerleri iste.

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
| 7b.5 | Şirket sekmesi | Demo Şirket Puanı kutusu (toplam + bu hafta) ve "Haftalık sıralama yeni sezonla Ocak'ta dönüyor" notu | `integration/v2-day7` |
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
