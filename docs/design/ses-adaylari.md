# Ses adayları (14 Aralık hazırlığı)

12 Aralık'ta hazırlandı. Bu belge yalnız aday listesidir; hiçbir ses repoya eklenmedi. Seçilen ses projeye girmeden önce `docs/assets-lisanslar.md` dosyasına satırı yazılır (URL, lisans, indirme tarihi).

Lisanslar kaynak sayfasında tek tek kontrol edildi (2026-12-12). Hepsi **CC0** (ya da kendi ürettiğimiz). CC-BY'a gerek kalmadı. Ajan sesleri dinleyemedi: süre ve biçim dosyadan ölçüldü, uygunluk açıklamaya göre değerlendirildi. Son seçimi sahip dinleyerek yapar.

## Önerilen set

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
