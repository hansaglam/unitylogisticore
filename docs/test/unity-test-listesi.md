# Unity test listesi

Kullanıcının toplu Unity testi için tek liste. Her yeni özellik için kısa adım, beklenen sonuç ve dal eklenir. `main`'e birleştirme ancak bu liste test edilip "Tamam" denince yapılır.

Dallar üst üste kurulur: `integration/v2-day7` → `integration/v2-day8` → `integration/v2-day9` … En son dalı test etmek öncekilerin hepsini kapsar.

## Genel sıra (her test turunda)

1. Ana klasörde test edilecek dalı aç (en son `integration/v2-dayN`). Unity dosyaları yeniden yüklesin.
2. Console'u temizle (Clear). Derleme hatası olmamalı.
3. **LogistiCore → Facility → Setup and Recreate Facility Scene** menüsünü çalıştır (sahne ve malzemeler yeniden üretilir).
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
