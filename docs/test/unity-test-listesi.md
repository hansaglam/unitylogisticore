# Unity test listesi

Kullanıcının toplu Unity testi için tek liste. Her yeni özellik için kısa adım, beklenen sonuç ve dal eklenir. `main`'e birleştirme ancak bu liste test edilip "Tamam" denince yapılır.

Dallar üst üste kurulur: `integration/v2-day7` → `integration/v2-day8` → `integration/v2-day9` … En son dalı test etmek öncekilerin hepsini kapsar.

## Genel sıra (her test turunda)

1. Ana klasörde test edilecek dalı aç (en son `integration/v2-dayN`). Unity dosyaları yeniden yüklesin.
2. Console'u temizle (Clear). Derleme hatası olmamalı.
3. Menüleri bu sırayla çalıştır (Gün 8'den itibaren):
   1. **LogistiCore → Foundation → Setup** (çeviri tablolarına yeni anahtarlar girer)
   2. **LogistiCore → Map → Setup World Map**
   3. **LogistiCore → Facility → Setup and Recreate Facility Scene** (sahne, malzemeler, model kiti yeniden üretilir)
4. **Window → General → Test Runner → EditMode → Run All**. Hepsi geçmeli. Ardından **PlayMode → Run All** (`AppShellPlayModeTests`).
5. Emulatorsüz testler: `WorldMapVerticalSlice` sahnesini aç, Play.
6. Emulatorlu testler: emulator açıkken (yönetici açar) `WorldMapVerticalSlice` sahnesini aç, Play, **LogistiCore → Dev → Emulator Auth Test** ile giriş yap.
7. Görünüm kontrolleri için Game görünümünde sırayla 2868×1320, 1920×1080 ve 932×430 çözünürlüklerini seç.
8. Kurulum menüsünün değiştirdiği `Facility.unity` ve `Assets/Game/Facility/Generated/*` dosyalarını yönetici commit eder; `ProjectSettings.asset` içindeki cloud/org satırları commit edilmez.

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
| 7c.3 | Günlük → görevler | Kolay **1/3**, orta **1/1 hazır**, zor **0/1** | `integration/v2-day7` |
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
