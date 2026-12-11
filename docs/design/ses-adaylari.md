# Ses adayları (14 Aralık hazırlığı)

12 Aralık'ta hazırlandı; 13 Aralık planının ses hazırlığıyla seçilen sesler repoya eklendi (aşağıda "Repoya eklenen son liste"). Her dosyanın satırı `docs/assets-lisanslar.md` içinde (URL, lisans, tarih). Bu adımda yalnız ses dosyaları ve `.meta` ayarları eklendi; sesleri çalan kod 14 Aralık işidir.

## Repoya eklenen son liste

Klasör: `Assets/Game/Audio/`. Toplam 34 dosya, 3,8 MB. Adında `_gen_` geçenler bizim ürettiğimiz yer tutuculardır: freesound'daki seçimler giriş gerektirdiği için indirilemedi. Sahip freesound'dan indirirse aynı amaçla değiştirilebilirler (aşağıdaki tabloda "Yerine geçebilecek" sütunu). Değiştirirken dosya adı ve `.meta` GUID'i korunursa sahnelerdeki bağlantılar bozulmaz; yeni kaydın satırı `docs/assets-lisanslar.md` içinde güncellenir.

| Dosya | Amaç | Kaynak | Yerine geçebilecek |
| --- | --- | --- | --- |
| `Sfx/sfx_engine_idle_gen_loop_01.wav` | Tır motoru rölanti döngüsü (sürüşte pitch 1,2–1,5) | Kendi üretimimiz | qubodup, Truck Engine Idle Loops (freesound 187564) |
| `Sfx/sfx_air_brake_gen_01.wav` | Havalı fren, yanaşma bitince bir kez | Kendi üretimimiz | rabbydaw, air_brakes_loud_fade_out (freesound 504865) |
| `Sfx/sfx_forklift_motor_gen_loop_01.wav` | Forklift elektrik motoru döngüsü | Kendi üretimimiz | be_a_hero_not_a_patriot, forklift lifting fork arm (freesound 460770) |
| `Ambience/amb_warehouse_gen_loop_01.wav` | Depo ortam sesi döngüsü | Kendi üretimimiz | fimrod, Large Warehouse/Factory Ambience (freesound 278987) |
| `Sfx/sfx_reverse_beeper_gen_loop_01.wav` | Geri vites uyarısı döngüsü | Kendi üretimimiz (12 Aralık) | Gerek yok; istenirse Disasteradio 197166 |
| `Sfx/sfx_air_hiss_loop_01.ogg` | Fren tıslaması katmanı (isteğe bağlı) | OpenGameArt, 0new4y (CC0) | — |
| `Sfx/sfx_pallet_drop_01…05.ogg` | Palet bırakma, rastgele seçilir | Kenney Impact Sounds `impactWood_heavy_000…004` | — |
| `Sfx/sfx_metal_clank_01…03.ogg` | Rampa kapısı, çatal metal sesi | Kenney Impact Sounds `impactMetal_heavy_000…002` | — |
| `Sfx/sfx_coins_01.ogg`, `sfx_coins_02.ogg` | Para ödülü, paranın üst bara uçuşu | Kenney RPG Audio `handleCoins`, `handleCoins2` | — |
| `Sfx/sfx_counter_tick_01…03.ogg` | Sayı sayarak artarken kısa tık | Kenney Casino Audio `chips-stack-1…3` | — |
| `Ui/ui_click_01…03.ogg` | Buton basma | Kenney Interface Sounds `click_001…003` | — |
| `Ui/ui_select_01/02.ogg`, `ui_confirm_01`, `ui_back_01`, `ui_error_01` | Seçim, onay, geri, hata | Kenney Interface Sounds `select_001/002`, `confirmation_001`, `back_001`, `error_001` | — |
| `Ui/ui_panel_open_01.ogg`, `ui_panel_close_01.ogg`, `ui_tab_switch_01.ogg` | Panel aç/kapa, sekme değişimi | Kenney Interface Sounds `open_001`, `close_001`, `switch_001` | — |
| `Ui/ui_levelup_jingle_01…03.ogg` | Seviye atlama kutlaması; sahip dinleyip birini seçer | Kenney Music Jingles `jingles_STEEL01`, `STEEL02`, `PIZZI03` | — |
| `Music/music_calm_01.ogg` | Arka plan müziği, sakin lofi döngü (1:37) | OpenGameArt, "Chill lofi inspired [loop edit]" (CC0) | — |

Üretilen seslerin tarifi (Python stdlib, sabit tohumlu, 16 bit mono 44,1 kHz WAV; döngülerde her periyodik bileşen döngü süresine tam sayı kez sığar, gürültü sondan başa çapraz geçişlidir, olaylar döngü sonundan başa sarar):
- Motor (2 sn): 36 Hz ateşleme frekansı ve 2/3/4/6/8/12. harmonikleri, ateşleme darbesiyle genliği değişen 450 Hz altı gürültü, hafif 1,5 Hz salınım.
- Havalı fren (2,2 sn): 85 Hz valf tıkı, 1,8–7 kHz arası süzülmüş gürültü patlaması (0,18 sn sönüm) ve uzun tıslama kuyruğu (0,65 sn sönüm), sonda 0,25 sn kısılma.
- Forklift (2 sn): 720 Hz motor vınlaması (3 Hz hafif titreşim, 2. ve 3. harmonik), 98 Hz dişli uğultusu, yumuşak teker gürültüsü.
- Depo ortamı (6 sn): 260 Hz altı havalandırma uğultusu, çok hafif 50/100 Hz şebeke uğultusu, üç uzak metal tıkırtısı (alçak geçiren süzgeç ve iki yankıyla).

Biçim notu: Bu makinede ffmpeg yok, bu yüzden dönüştürme yapılmadı. Kenney ve OpenGameArt dosyaları özgün OGG olarak kopyalandı (bazıları stereo, `handleCoins` 48 kHz); üretilen sesler WAV. Unity içe aktarırken hepsini aşağıdaki ayarlarla yeniden sıkıştırır, build boyutunu repo dosyası değil bu ayar belirler. Müzik 2 "Cozy Puzzle" (MintoDog) eklenmedi: 5,2 MB MP3, 6 MB sınırını aşıyordu ve küçültülemedi. Gerekirse sahip OGG'ye çevirip ekler.

`.meta` içe aktarma ayarları (her dosyada ayrı, yeni GUID'li):
- `Sfx/` ve `Ui/`: Decompress On Load, Vorbis kalite 0,5, Force To Mono açık, Preload Audio Data açık.
- `Music/` ve `Ambience/`: Streaming, Vorbis kalite 0,4, Preload kapalı, Load In Background açık; müzik stereo kalır.
- Hepsinde 3D kapalı (sahne konumlu sesler için `AudioSource.spatialBlend` kodda ayarlanır).

Lisanslar kaynak sayfasında tek tek kontrol edildi (2026-12-12). Hepsi **CC0** (ya da kendi ürettiğimiz). CC-BY'a gerek kalmadı. Ajan sesleri dinleyemedi: süre ve biçim dosyadan ölçüldü, uygunluk açıklamaya göre değerlendirildi. Son seçimi sahip dinleyerek yapar.

## Önerilen set (12 Aralık araştırması)

| Amaç | Dosya | Kaynak URL | Lisans | Süre / biçim | Not |
| --- | --- | --- | --- | --- | --- |
| Tır motoru, rölanti döngüsü | Truck Engine Idle Loops.flac (qubodup) | https://freesound.org/people/qubodup/sounds/187564/ | CC0 | 38 sn, FLAC | İş makinesi rölanti döngüleri; kaynağı ABD kamu kurumu videosu (kamu malı). Sürüş için aynı döngü Unity'de pitch 1.2–1.5 ile kullanılır. **Elle indirilmeli** (freesound girişi gerekir) |
| Tır motoru, yedek | Diesel Truck Idling Front.wav (ibirdfilm) | https://freesound.org/people/ibirdfilm/sounds/128160/ | CC0 | 34 sn, WAV | Dışarıdan kayıt dizel rölanti; döngü noktası Unity'de/Audacity'de kesilir. **Elle indirilmeli** |
| Geri vites uyarısı | reverse_beeper_loop.wav (kendi üretimimiz) | — (Python stdlib ile üretildi, betik raporda) | Proje varlığı | 2 sn, WAV mono 44.1 kHz, kesintisiz döngü | 1 kHz bip, 0,5 sn açık / 0,5 sn kapalı. Taslak: `audio-candidates/generated/`. Lisans riski yok |
| Geri vites, yedek | Truck Reverse Beeper.wav (Disasteradio) | https://freesound.org/people/Disasteradio/sounds/197166/ | CC0 | 12,5 sn, WAV | Sentezlenmiş, temiz, döngülenebilir, ortam sesi yok. **Elle indirilmeli** |
| Havalı fren | air_brakes_loud_fade_out.wav (rabbydaw) | https://freesound.org/people/rabbydaw/sounds/504865/ | CC0 | 5,5 sn, WAV | Gerçek tır havalı fren boşaltması, arkada rölanti. Yanaşma bitince bir kez çalar. **Elle indirilmeli** |
| Forklift motoru / çatal | forklift, lifting fork arm, electric (be_a_hero_not_a_patriot) | https://freesound.org/people/be_a_hero_not_a_patriot/sounds/460770/ | CC0 | 28,8 sn, WAV | Elektrikli forklift çatal kaldırma, kısa ve uzun kayıtlar; kaldırma anı ve hareket döngüsü buradan kesilir. **Elle indirilmeli** |
| Forklift, yedek uğultu | loop_generator_1.mp3 (YCbCr) | https://opengameart.org/content/generator-loop | CC0 | 5,5 sn, MP3 mono, döngü | Alçak frekans motor uğultusu; forklift sürüşü için pitch ile. İndirildi |
| Palet bırakma (ahşap) | impactWood_heavy_000…004.ogg (Kenney Impact Sounds) | https://kenney.nl/assets/impact-sounds | CC0 | ~0,3 sn, OGG | 5 varyasyon, rastgele seçilir. İndirildi |
| Palet / metal tıkırtı | impactPlate_heavy_000…004.ogg, impactMetal_heavy_000…003.ogg (aynı paket) | https://kenney.nl/assets/impact-sounds | CC0 | 0,2–0,5 sn, OGG | Rampa kapısı ve çatal metal sesleri için de |
| Para / kasa | handleCoins.ogg, handleCoins2.ogg (Kenney RPG Audio) | https://kenney.nl/assets/rpg-audio | CC0 | 0,85 / 0,34 sn, OGG | Sözleşme ödülü, para uçuşu. İndirildi |
| Para, alternatif | chips-stack-1…6.ogg (Kenney Casino Audio) | https://kenney.nl/assets/casino-audio | CC0 | ~0,3 sn, OGG | Sayaç artarken kısa "tık" tekrarı için |
| Arayüz tıklaması | click_001…005.ogg, select_001…008.ogg (Kenney Interface Sounds) | https://kenney.nl/assets/interface-sounds | CC0 | 0,04–0,1 sn, OGG mono | Buton basma; aynı pakette `confirmation_*`, `back_*`, `error_*`, `open_*`/`close_*` panel sesleri var |
| Arayüz, alternatif | click1…5.ogg, switch1…38.ogg (Kenney UI Audio) | https://kenney.nl/assets/ui-audio | CC0 | ~0,1 sn, OGG | Sekme ve anahtar sesleri |
| Seviye atlama jingle'ı | jingles_STEEL01/02.ogg veya jingles_PIZZI03.ogg (Kenney Music Jingles) | https://kenney.nl/assets/music-jingles | CC0 | 1,0–1,4 sn, OGG | 85 jingle (8-bit, Hit, Pizzicato, Sax, Steel). Steel/Pizzicato sakin müzikle en uyumlu görünüyor; sahip dinleyip seçmeli |
| Depo ortam sesi (döngü) | Large Warehouse/Factory Ambience.wav (fimrod) | https://freesound.org/people/fimrod/sounds/278987/ | CC0 | 22,4 sn, WAV | Açıklamada "mükemmel döngü". **Elle indirilmeli** |
| Ortam, yedek | Roomtone Warehouse Fans Vents Large (leonelmail) | https://freesound.org/people/leonelmail/sounds/427861/ | CC0 | 2:03, MP3 | Büyük depo havalandırma uğultusu; daha yumuşak alternatif. **Elle indirilmeli** |
| Arka plan müziği 1 | chilllofir-loop.ogg ("Chill lofi inspired [loop edit]", qubodup; özgün eser omfgdude) | https://opengameart.org/content/chill-lofi-inspired-loop-edit | CC0 (özgün eser de CC0: https://opengameart.org/content/chill-lofi-inspired) | 1:37, OGG, kesintisiz döngü | Sakin lofi. İndirildi |
| Arka plan müziği 2 | cozy_puzzle_in-game_1_bpm118 (MintoDog) | https://opengameart.org/content/cozy-puzzle-in-game-1 | CC0 | 2:10, OGG/MP3 | Rahat bulmaca oyunu müziği, 118 BPM. İndirildi |

## Diğer adaylar (yedek)

| Amaç | Dosya | Kaynak URL | Lisans | Süre / biçim | Not |
| --- | --- | --- | --- | --- | --- |
| Motor (düşük kalite) | Car_Engine_Loop(_2).ogg, Car_Parking_Brake.ogg (GGBotNet) | https://opengameart.org/content/car-sound-effects-pack-low-quality | CC0 | 3–4 sn, OGG 64 kb/s | Binek araç; tır için ince. Yalnız acil yedek |
| Geri vites, alternatif | Truck safety backup beeps.wav (SEF7) | https://freesound.org/people/SEF7/sounds/702098/ | CC0 | 25 sn, WAV | Saha kaydı |
| Forklift geri bip | Forklift reverse beeping (peridactyloptrix) | https://freesound.org/people/peridactyloptrix/sounds/221927/ | CC0 | 21 sn, WAV | Şantiye ortamı arkada; kendi bip sesimiz daha temiz |
| Forklift, uzun kayıt | Take28.wav (jocorok) | https://freesound.org/people/jocorok/sounds/370763/ | CC0 | 5:32, WAV | Elektrikli forklift, hidrolik, streç folyo |
| Transpalet / depo | PalletJack_PANNED.wav (mtbusler) | https://freesound.org/people/mtbusler/sounds/488128/ | CC0 | 2:50, WAV | Transpalet yükleme/indirme; 1:13–1:19 arası depo ortamı |
| Havalı fren, alternatif | bus coach ext pull up brake air release idle.wav (kyles) | https://freesound.org/people/kyles/sounds/454420/ | CC0 | 47,6 sn, WAV | Yanaşma + fren + rölanti tek kayıtta |
| Hava tıslaması | compressed_gas_leak.ogg (0new4y) | https://opengameart.org/content/compressed-gas-leak-sfx | CC0 | 2 sn, OGG mono, döngü | Fren tıslamasına eklenebilir |
| Müzik, alternatif | little_cafe (Coffee House Bump, OatCog) | https://opengameart.org/content/coffee-house-bump | CC0 | 2:32, WAV | Hafif caz döngüsü |
| Müzik, alternatif | Ambient-Loop-isaiah658 | https://opengameart.org/content/ambient-relaxing-loop | CC0 | 24,5 sn, OGG | Kısa ambient döngü; menü için |

## Kaynak notları

- **Kenney** (kenney.nl) bu oturumda erişilebilirdi; tüm paketlerin `License.txt` dosyası "Creative Commons Zero, CC0" yazıyor. İndirme ücretsiz ("Continue without donating").
- **OpenGameArt**: sayfadaki lisans alanı kontrol edildi. Birden çok lisans gösteren sayfalarda (ör. OGA-BY + CC0) yalnız CC0 seçeneği kullanılır.
- **Freesound**: sayfalar herkese açık, indirme için ücretsiz hesap gerekir. Listedekiler sayfada "Creative Commons 0" gösteriyor.
- **Pixabay** ve **Sonniss GDC** yedek olarak bırakıldı. İkisi de ticari oyunda ücretsiz ve atıfsız kullanıma izin veriyor, ama Pixabay "Standalone" dağıtımı ve lisansı sonradan değiştirme hakkını saklı tutuyor, Sonniss ise ham dosyaları "ses efekti olarak" dağıtmayı yasaklıyor (oyun içinde kullanım serbest) ve yapay zekâ eğitimini yasaklıyor. CC0 adaylar yeterli olduğu için gerek yok.
- **sfxr/jsfxr**: ürettiğimiz sesler bizimdir. Geri vites bip sesi stdlib ile üretildi; gerekirse para ve tıklama sesleri de jsfxr ile üretilebilir.

## Unity içe aktarma önerisi (mobil)

- Kısa efektler: mono, Vorbis, "Decompress On Load". Döngüler (motor, ortam): mono, Vorbis, "Compressed In Memory". Müzik: stereo, Vorbis kalite ~%50–70, "Streaming".
- FLAC ve WAV dosyaları içe aktarmadan önce OGG'ye çevrilebilir; Unity zaten yeniden sıkıştırır, ama repo boyutu küçük kalır.
- Freesound kayıtlarının çoğu uzun saha kaydıdır; kullanılacak bölüm Audacity ile kesilip normalize edilir. Kesilmiş dosya yine aynı CC0 satırıyla listelenir ("kırpıldı, normalize edildi" notuyla).
