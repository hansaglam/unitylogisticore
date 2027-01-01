# Canlı geçiş (İ9) kontrol listesi

21 Aralık 2026. Temel kod: `integration/v2-isler` (arkadaşın `feature/ui-gorsel-cila` dalını içerir). Bu liste canlı geçişi sırayla anlatır: her adımda **kim yapar** ve **hangi bilgi gerekir**. Ayrıntılar bağlı belgelerdedir; burada tekrar edilmez.

**Kim:**
- **Sahip:** konsol, mağaza, anahtar ve hesap gerektiren her şey; canlı ortama ilişkin bütün kararlar ve deploy onayı.
- **Arkadaş:** arayüz ve görsel işler (UI, şehir paneli, harita görünümü, Filo/Tesis ekranları).
- **Yönetici (Claude ve ajanlar):** gizli bilgi gerektirmeyen kod, ayar, belge ve test. Canlıya bağlanmaz, deploy etmez, LIVE_HOLD'u açmaz.

Kurallar: Gizli dosyalar (`google-services.json`, `GoogleService-Info.plist`, keystore, `.p8`, şifreler) repoya girmez. Deploy ve LIVE_HOLD'un açılması yalnız sahibiyle birlikte yapılır. `main`'e birleştirme sahibinin "Tamam"ından sonra.

## 0. Hazırlık (gizli bilgi gerektirmeyenler)

| # | Adım | Kim | Durum / bağlantı |
|---|---|---|---|
| 0.1 | Sürüm `2.0.0`; Android versionCode ve iOS Build; uygulama kimlikleri `com.ethemsincar.logisticore` | Yönetici | **Yapıldı** `48113e0` (sürüm `2.0.0`) ve `feat/i9-surum-degerleri` (sahibin numaraları: versionCode `200`, iOS Build `1`, iPhone Only); [build-ve-yayin.md](build-ve-yayin.md) bölüm 4–5 |
| 0.2 | Release ayar kontrolü menüsü (`LogistiCore/Release/Check Release Settings`, salt okunur) | Yönetici | **Yapıldı** `48113e0`; [build-ve-yayin.md](build-ve-yayin.md) §4a |
| 0.3 | İstemci ortamı tek yerden (Unconfigured / LocalEmulator / Production), canlı değerler boş | Yönetici | **Yapıldı** `1cc7cd7`; menü `LogistiCore/Backend/Show Active Environment`; [canli-ortam.md](canli-ortam.md) |
| 0.4 | LIVE_HOLD'un ortama göre açılma mekanizması (anahtar kapalı) | Yönetici | **Yapıldı** `499df6c`: `ClientLaunchSwitches.ProductionApproved` ve `LiveCommands`, ikisi de `false`; [canli-ortam.md](canli-ortam.md) |
| 0.5 | Firestore kuralları ve indeksleri canlıya hazır; deploy komut şablonu | Yönetici | **Yapıldı** `d08dd4c`: kurallar tamamen kapalı (istemci Firestore'a doğrudan erişmez), bileşik indeks gerekmiyor, `backend/firebase.production.json` proje adı içermez; [firestore-ve-hosting.md](firestore-ve-hosting.md) |
| 0.6 | Hesap silme web sayfası (Firebase Hosting için, tr/en/de) | Yönetici | **Yapıldı** `b78dc08`: `backend/hosting/public/hesap-silme/`; destek adresi `ethemsincarbusiness@gmail.com`; [firestore-ve-hosting.md](firestore-ve-hosting.md) §4 |
| 0.7 | Uygulama ikonu üç taslağı Assets'te hazır; "Apply App Icon" menüsü | Yönetici | **Yapıldı** `2dd2323`: `Assets/Game/AppIcon/{A-Dock,B-Monogram,C-Crate}`, menü `LogistiCore/Release/Apply App Icon/<A|B|C>` (çalıştırılmadı); B ve C için Android uyarlanabilir katmanlar henüz yok |

## 1. Sahibin kararları ve bilgileri (önce bunlar)

| # | Gereken | Kim | Neden / nerede kullanılır |
|---|---|---|---|
| 1.1 | Canlı Firebase proje kimliği ve bölge (eski oyunun projesi mi, yeni mi) | Sahip | **Karar verildi** (21 Aralık): proje `logisticore-53ab4`; bölge 1 Ocak'ta `europe-west1` oldu (1.10). Kimlik yapılandırmaya ve koda yazılmaz; deploy'da `--project logisticore-53ab4` ile sahip yazar ([firestore-ve-hosting.md](firestore-ve-hosting.md)). Yalnız yerel `LocalClientEnvironment.asset` canlı profiline girer (3.1) |
| 1.2 | Android versionCode ve iOS Build numarası | Sahip | **Karar verildi** (21 Aralık): iOS sürüm `2.0.0`, build `1`; Android son kod 33, yenisi `200`. `ProjectSettings.asset`'e yazıldı; kural [build-ve-yayin.md](build-ve-yayin.md) bölüm 5 |
| 1.3 | Uygulama simgesi: L yol ve tır | Sahip | **Yapıldı** (30 Aralık, "Evet, koy"): iPhone ve Android alanlarının hepsi dolu; telefonda görülecek |
| 1.4 | Target Device | Sahip | **Karar verildi** (21 Aralık): **iPhone Only** (`targetDevice: 0`), canlı uygulamayla aynı; [build-ve-yayin.md](build-ve-yayin.md) bölüm 2 |
| 1.5 | Giriş: Apple için kendi iOS köprümüz mü, `lupidan/apple-signin-unity` mi; Google için `siwg-mobile-unity-plugin` kurulsun mu (paket onayı) | Sahip | [giris.md](giris.md) "Karar bekleyenler" 1–4 |
| 1.6 | İlk açılış: anonim başla + Ayarlar'dan bağla mı, ilk açılışta giriş paneli mi | Sahip | [giris.md](giris.md) karar 4 |
| 1.7 | Destek e-posta adresi (silme sayfası ve mağaza) | Sahip | **Karar verildi:** `ethemsincarbusiness@gmail.com`; silme sayfasına yazıldı. Mağaza destek alanlarına da girilir |
| 1.8 | Analytics gönderimi açılsın mı (`AnalyticsUpload.Enabled`) | Sahip | CLAUDE.md "Paketler" |
| 1.9 | Gönderim tarihi (22 Aralık ve 19 Aralık kod dondurma geçti) | Sahip | Plan |
| 1.10 | Canlı Functions bölgesi | Sahip | **Değişti** (1 Ocak 2027, sahip): `europe-west1`. 21 Aralık'ta `us-central1` seçilmişti; canlı Firestore'un `eur3`'te (Avrupa) olduğu 1 Ocak'ta okundu. Backend `LIVE_REGION` (`callables.ts`), istemci `ClientProtocol.LiveFunctionsRegion`; emülatör `us-central1`'de kalır ([GAME_DOOR_CONTRACT](../api-contracts/GAME_DOOR_CONTRACT.md) §1) |
| 1.11 | Silme sayfası adresi | Sahip | **Karar verildi (21 Aralık):** v2.0'da eski GitHub Pages adresi (`https://hansaglam.github.io/logisticore-legal/account-deletion/`) kalır, mağaza kaydı değişmez. Yeni Hosting sayfası (`/hesap-silme/`) hazır bekler, sonra geçilir. Eski sayfanın metni v2.0'a göre güncellenmeli (aşağıdaki "Bilinen engeller") |
| 1.12 | Eski oyunun 5 bileşik indeksi deploy'da silinmesin (öneri) mi, eski oyun tamamen kalkınca mı silinsin | Sahip | [firestore-ve-hosting.md](firestore-ve-hosting.md) |
| 1.13 | Canlı profilin değerleri nereden gelsin: yalnız yerel `LocalClientEnvironment.asset` (bugün) mi, build anında okunan dosya mı | Sahip | [canli-ortam.md](canli-ortam.md) |

## 2. Konsol ve mağaza işleri

Ayrıntılı adımlar: [sahibin-yapacaklari.md](sahibin-yapacaklari.md).

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 2.1 | Firebase'de Android ve iOS uygulamaları kayıtlı mı kontrol | Sahip | Firebase Console erişimi |
| 2.2 | Apple ile giriş: App ID yeteneği, `.p8` anahtar, Services ID, Firebase'de Apple sağlayıcısı | Sahip | Apple Team ID `BJ24XW4P9M` (21 Aralık; `ProjectSettings.asset` `appleDeveloperTeamID`'ye yazıldı), Key ID, `.p8` (repo dışında) |
| 2.3 | Google ile giriş: OAuth istemcileri, dört SHA parmak izi, Firebase'de Google sağlayıcısı, OAuth onay ekranı | Sahip | Yükleme ve Play imzalama anahtarlarının SHA-1/SHA-256'sı |
| 2.4 | `google-services.json` ve `GoogleService-Info.plist`: 21 Aralık'ta indirildi (proje `logisticore-53ab4`, paket/bundle `com.ethemsincar.logisticore`). Canlı build günü ana klasörde `Assets/Firebase/`'e konur; o güne kadar repo dışında (`~/Keys/LogistiCore-firebase/`). Giriş sağlayıcıları ve SHA parmak izleri eklenince yeniden indirilir | Sahip | `.gitignore` doğrulandı (iki dosya, `.meta`'ları, `FirebaseApp.androidlib`, `google-services-desktop.json`) |
| 2.5 | Android yükleme anahtarı **bulundu** (30 Aralık, [ic-test.md](ic-test.md) bölüm 5); ilk sürüm onunla imzalandı, parmak izi doğru (`039f78`, 1 Ocak) | Sahip | Eski `logisticore-upload.keystore` ve şifreleri; repoya girmez |
| 2.6 | Apple Developer üyeliği, App Store Connect'te mevcut uygulamada 2.0.0 sürümü | Sahip | — |
| 2.7 | Gizlilik politikası URL'si, App Privacy, Data safety, yaş derecelendirmesi, IARC, ihracat uyumu | Sahip | v2.0'da toplanan veriler (sahibin listesi bölüm 5) |
| 2.8 | **Mağazaya göndermeden önce:** App Store Connect → Business'ta AB "trader" (tacir) beyanı; iç testi engellemez (1 Ocak 2027) | Sahip | — |
| 2.9 | **Mağazaya göndermeden önce:** sürümü alan bilgisayarda EDM4U'nun editör kullanım istatistiği kapatılır (Assets → External Dependency Manager → ayarlar; `ProjectSettings/GvhProjectSettings.xml` içinde `…AnalyticsEnabled` `False`). 2 Ocak 2027'de Mac'te yerel olarak açık görüldü; commit'li değil, oyuncu verisiyle ilgisi yok | Sahip (Unity'de) | — |

## 3. Canlıya bağlanma (sahiple birlikte, aynı oturumda)

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 3.1 | `LocalClientEnvironment.asset` (gitignored) canlı profili: proje kimliği, app id, API anahtarı, bölge | Sahip (yönetici yönlendirir) | 1.1 ve indirilen config dosyalarındaki değerler |
| 3.2 | Sunucunun canlı sürümü, Firestore kuralları ve indeksler. **Kod hazır (27 Aralık):** yüklenecek klasörü `npm run build:live` üretir; adımlar ve komutlar [canli-kurulum.md](canli-kurulum.md), kurallar [firestore-ve-hosting.md](firestore-ve-hosting.md) | Sahip çalıştırır | Proje kimliği; sahibin açık onayı (`LIVE_LAUNCH_APPROVED`) |
| 3.3 | Canlı komut listesi. **Kilit açıldı (30 Aralık, sahip);** yüklemeyi sahip yapar. Lansmanda açılan 16 komut `LIVE_LAUNCH_CALLABLES`'da; hepsi `LIVE_LAUNCH_APPROVED` ile aynı anda açılır, teker teker taşınmaz. `getMyMarketState`, `getMyWorldEvents`, `generateCompanyContractOffers`, `localHealth` kapalı kalır | Sahip ("canlıya geçelim") + Yönetici (tek satırlık commit) | CLAUDE.md "Canlı geçiş ayarları" |
| 3.4 | Hesap silme: v2.0'da eski sayfa kalır; `AccountFeatures.DeletionWebUrl`'e eski adres yazılır. Yeni Hosting sayfasının deploy'u sonraya | Yönetici (adres koda) | Karar 1.11 |
| 3.5 | Apple bağının hesap silinince kesilmesi. **Kod hazır (27 Aralık):** telefon Firebase'in iOS kütüphanesiyle yapar, Secret Manager'a anahtar konmaz ([ACCOUNT_CONTRACT](../api-contracts/ACCOUNT_CONTRACT.md) "Apple token iptali") | Sahip (Firebase Console → Apple → Services ID ve OAuth code flow configuration) | `.p8`, Key ID, Team ID yalnız Firebase Console'a girilir. İlk deneme gerçek iPhone'da |
| 3.6 | Eski oyunun kayıtlarının keşfi (canlı projede v2'nin bilmediği koleksiyonlar) ve silme sözleşmesine eklenmesi | Yönetici (salt okuma, sahibin izniyle) | Proje erişimi |
| 3.7 | Giriş bayrağı (`AccountFeatures.SignIn`) ve token kaynaklarının açılması | Yönetici | 1.5 kararı |
| 3.8 | **LIVE_HOLD açıldı (30 Aralık, sahibin onayı):** `ClientLaunchSwitches.cs`'te `ProductionApproved` ve `LiveCommands` `true`; satış, reklam ve çökme raporu kapalı | Sahip karar verir, birlikte yapılır | Cihazda uçtan uca test planı |
| 3.9 | Uygulama içi "Hesabı sil" girişten bağımsız (misafir dahil), Ayarlar'ın en altında "Hesap" başlığı, kırmızı düğme, geri alınamaz uyarılı onay | Yönetici ya da Arkadaş (Ayarlar arayüzü) | **İstemci yapıldı** (21 Aralık, `feat/i9-misafir-silme`; sahibin Unity testi bekliyor, `unity-test-listesi.md` İ9M). Kalan: canlıda `deleteMyAccount` `LIVE_CALLABLES`'a taşınır (3.3) ve LIVE_HOLD açılır (3.8); o zamana kadar onay penceresi "Silme tamamlanmadı" der |
| 3.10 | **Zorunlu — iş teklifi üretimi canlıda çalışıyor mu** (22 Aralık sahip kararı). Canlıda teklifleri yenileyen başka bir mekanizma **yok**: zamanlanmış fonksiyon, worker ya da trigger yok; `generateCompanyContractOffers` canlıda kapalı (`LIVE_CLOSED_CALLABLES`), eski oyun teklifleri istemcide üretiyordu. Teklifleri yalnız sunucunun kendi üretimi getirir ([CONTRACT_CONTRACT](../api-contracts/CONTRACT_CONTRACT.md) "Sunucunun kendi teklif üretimi"): `selectHeadquarters`'tan hemen sonra ilk havuz, sonra `getMyContracts`'ın ilk sayfası her 20 dakikalık epoch'ta havuz yoksa yenisini kurar (merkezli oyuncuda, yalnız açık şehirler arasında, şirket başına epoch'ta bir havuz). Canlıda kontrol: (a) teklif kataloğu (`v2ContractCatalog/<NEW_OFFER_CONTRACT_VERSION>`, bugün `lc_dev_contract_v12`: 5 işten 11 işe büyüyen havuz, `road_events_v5`), yol ağı, filo v1 ve v2, gider, tesis ve ekonomi katalogları canlı Firestore'da var; (b) `getMyContracts` ve `selectHeadquarters` canlı giriş noktasında yerel ortam kontrolü olmadan çalışıyor (üretim ve filo geçişi de; `PRODUCTION_ENTRYPOINT_PLAN`); (c) cihazda: yeni şirket merkez seçince işler görünüyor, 20 dakika sonra Sözleşmeler'i açınca yeni işler geliyor; (d) loglarda `offer_refresh_failed` yok | Yönetici (kod, katalog listesi) + Sahip (deploy, cihaz testi) | Katalogların canlıya yazılması sahibin onayıyla, deploy ile aynı pencerede **27 Aralık:** canlı derleme boş bir veritabanında yerelde denendi; kataloglar kendiliğinden yazıldı ve ilk iş havuzu geldi. Canlıda yine bakılır |
| 3.11 | **Zorunlu — başlangıç filosu geçişi canlıda kalıyor** (22 Aralık sahip kararı). Teklif üretimi, filosu eski katalogda (`lc_dev_fleet_v1`) olan şirketin başlangıç tırını ve sürücüsünü önce `lc_dev_fleet_v2`'ye geçirir (`offerRefresh.ts`, sabit anahtar `auto_repin_fleet_v2`). Şartlar ve testleri (`backend/tests/fleetRepinLive.unit.test.mjs`, eski oyuncu fixture'ı `tests/preV2Fleet.fixtures.mjs`): (a) idempotent: iki kez çalışınca durum değişmez, aynı anahtar aynı makbuzu verir, başka anahtar yazmadan reddedilir; (b) tek transaction: iki varlık, filo işareti, geçiş kaydı ve makbuz tek commit; (c) kayıt: şirket altında `provisioning/logisticsCatalogRepin` (eski/yeni sürüm ve hash, zaman) ve makbuz, logda UID ve şirket kimliği olmadan `fleet_repin_applied`; (d) eski oyuncu verisi: plakasız, v1'e pinli filo geçer; tır eski bir teslimattaysa geçiş hiçbir şey yazmadan bekler, tır boşalınca ilk okumada yapılır. Canlıda kontrol: v1 ve v2 filo katalogları canlı Firestore'da; geçiş komutundaki yerel ortam kontrolü canlı giriş noktasında kalkıyor (`PRODUCTION_ENTRYPOINT_PLAN`); loglarda `fleet_repin_applied` var, `offer_refresh_failed` (step `repin`) yok | Yönetici (kod, testler) + Sahip (deploy, log kontrolü) | Kodda tamam (22 Aralık); canlı adımlar 3.10 ile aynı pencerede |
| 3.12 | **Zorunlu — Mağaza teklifleri canlıda üretiliyor mu** (22 Aralık). Tır + şoför ve şoför tekliflerinin tek kaynağı `refreshMyAcquisitionOffers` komutudur ([COMMERCE_CONTRACT](../api-contracts/COMMERCE_CONTRACT.md) "Mağaza eki"); zamanlanmış üretim ya da okuma içinde üretim yok. O ve `buyTruckWithDriver` bugün `LIVE_CLOSED_CALLABLES` içinde: açılmadan canlıda Mağaza **boş** kalır. Canlı geçişte sırayla: (a) canlı ticaret kataloğu (fiyat, seviye, ekonomi ve filo sürümüne bağlı) sahip onayıyla yazılır; (b) `acquisitionOffers.ts` canlı katalog sürümünü seçer; (c) iki komut `LIVE_CALLABLES`'a taşınır, `liveLaunch.unit.test.mjs` güncellenir; (d) LIVE_HOLD ile birlikte açılır (3.8) | Sahip ve Yönetici birlikte | Canlı test hesabında Mağaza açılınca iki teklif gelir; ikinci açılış yeni teklif yazmaz; bir alım tek tır + tek şoför verir ve bakiye bir kez düşer **27 Aralık:** katalog ve iki komut hazır, 3.3 ile birlikte açılır |
| 3.13 | **Zorunlu — eski oyuncu v2.0'da başlayabiliyor ve Kurucu ödülünü bir kez alıyor** (23 Aralık sahip kararı; [plan](../backend/eski-oyuncular-kurucu-plani.md), [ECONOMY_CONTRACT](../api-contracts/ECONOMY_CONTRACT.md) "Kurucu ödülü"). Sırayla: (a) `readFoundation` değişikliği ve Kurucu kuralı ilk oyuncudan **önce** deploy edildi; (b) sahipler geçiş günü `v2WorldConfig/founder_reward` belgesini yazdı: `schemaVersion` 1, `cutoffAt` = 28 Şubat 2027 gününün sonu, Türkiye saatiyle (timestamp; 30 Aralık kararı), `amount` 1500000, `currency` LGC, `scale` 2 (25 Aralık kararı uygulanınca: `schemaVersion` 2 ve `gold` 50). **İlk oyuncudan önce yazılmalı:** belge yokken şirket kuran eski oyuncu ödülü sonradan alamaz; (c) eski `users` verisi taşınmadı ya da yedekten yüklenmedi (oluşturma zamanı yenilenir); (d) Google/Apple girişi açık (3.7) ve seçenek şirket kurulmadan **önce** çıkıyor; hesap bağlamamış eski misafir büyük olasılıkla tanınmaz | Sahip ve Yönetici birlikte | Kesimden önce açılmış test hesabıyla güncellenmiş uygulamada: UID aynı, şirket kuruluyor, 30.000 LGC, 50 Altın, tek `founder_reward` satırı, rozet görünüyor, eski kayıt değişmemiş. Yeni hesapta 15.000 LGC, rozet yok **27 Aralık:** `founder_reward` belgesini artık elle yazmak gerekmez: ilk çağrı `schemaVersion` 2, 15.000 LGC ve 50 Altın ile yazar; zamanı `build:live --founder-cutoff` verir. Yerelde eski oyuncu ödülü bir kez aldı |
| 3.14 | **Zorunlu — yol anları cevaplanabiliyor mu** (26 Aralık; [ROAD_MOMENTS_CONTRACT](../api-contracts/ROAD_MOMENTS_CONTRACT.md) §7). Anlar `startDelivery` ile başlar ve `getMyDeliveries` içinde gelir; cevabı alan `resolveRoadMoment` bugün `LIVE_CLOSED_CALLABLES` içinde. Teslimat komutlarıyla **aynı anda** açılmazsa oyuncu cevaplayamadığı bir soru görür | Yönetici (kod) + Sahip (deploy) | Test hesabında bir an cevaplanıyor: süre, bakiye ve tek `road_moment` defter satırı doğru; ikinci dokunuş ikinci kez ödemiyor **27 Aralık:** `resolveRoadMoment` 3.3'teki listede, teslimat komutlarıyla aynı anda açılır |

## 4. Build ve cihaz testi

Ayrıntı: [build-ve-yayin.md](build-ve-yayin.md) bölüm 6–8.

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 4.1 | `LogistiCore/Release/Check Release Settings`: her satır OK | Sahip (Unity'de) | — |
| 4.2 | Android (Android Build Support kuruldu, 21 Aralık): Switch Platform, Force Resolve, Custom Keystore, App Bundle, build | Sahip | Keystore yolu ve şifreleri (yalnız Unity'de girilir) |
| 4.3 | iOS: Switch Platform, build, `pod install`, Xcode'da imza ve Sign in with Apple capability, Archive | Sahip | Apple Team |
| 4.4 | Cihazda: açılış, giriş, bir teslimat, hesap silme, yatay ekran, yazı boyları | Sahip + Arkadaş (arayüz bulguları) | Test hesabı |
| 4.5 | İç test (Play Internal testing, TestFlight); eski oyunun kurallarına dokunmadan, adımlar [ic-test.md](ic-test.md) | Sahip | — |
| 4.6 | Canlıda cihazda bir an çöz ve bir kez rota değiştir: Tesiste bir işarete dokun (para ve XP bir kez artar, işaret kalkar), yoldaki bir olayda "Rotayı değiştir"e bas (tek komut gider, varış ve gider sunucudan gelir). İstemciden bu iki komut yerel emülatörde de kapalı olduğu için ilk gerçek deneme budur | Sahip | Test hesabı, etkin bir yol olayı |
| 4.7 | Gerçek çentikli telefonda bak (editör görüntüsünde çentik yok): İşler'de "Yola çık" ile alt menü üst üste binmiyor; karar şeridi çentiğin dışında, iki düğmesi ve altlarındaki bilgi tam okunuyor; Tesiste kapıdaki tır ve işareti ekranın içinde, işarete rahat dokunuluyor | Sahip + Arkadaş | — |
| 4.8 | **Yayından önce karar:** Play, v2.0'ın eski oyunun desteklediği 5.919 cihaz modelini desteklemediğini yazıyor (telefonların %30'u: 3.874 model; model sayısıdır, oyuncu sayısı değil). Olası nedenler: yalnız 64 bit (ARM64) ve en düşük Android 7.1; doğrulanmadı. O telefonlardaki oyuncular güncellemeyi almaz. Play Console'da kaç etkin oyuncuyu etkilediğine bakılır | Sahip | Play Console → Reach and devices |

## 5. Gönderim

| # | Adım | Kim |
|---|---|---|
| 5.1 | Mağaza metinleri ve yatay ekran görüntüleri (vitrin taslakları `docs/design/vitrin/`) | Sahip + Arkadaş |
| 5.2 | İncelemeye gönderme (App Store, Play üretim) | Sahip |
| 5.3 | `integration/v2-isler` → `main` birleştirmesi | Yönetici, sahibin "Tamam"ından sonra |
| 5.4 | Kullanılan build numaralarının `docs/test/unity-test-listesi.md`'ye yazılması | Yönetici |

## Kapanan engeller

- **Canlıda okuma kapısı (karar (a), 21 Aralık):** okumalar artık komutlarla aynı iki anahtara (`ProductionApproved`, `LiveCommands`) ve aynı koşula (`ClientLiveLaunchGate`) bağlı; anahtarlar kapalı. Harita okuyucularında yalnız kapı çağrısı değişti (`feat/i9-okuma-kapisi`).

## Bilinen engeller (21 Aralık)

- **Kural geçişinin zamanı:** canlı projede eski oyunun kuralları eski uygulamanın Firestore'a doğrudan yazmasına izin veriyor. Kapalı kuralların deploy'u eski sürümleri hemen bozar; Functions ile aynı gün, aynı pencerede yapılır.
- **Silme sayfasındaki uygulama içi yol** (Ayarlar → Hesap → Hesabı sil) `AccountFeatures.SignIn` açılınca görünür; sayfa ancak o zaman doğru olur.

- **Eski silme sayfası v2.0 ile kısmen uyuşmuyor** (21 Aralık'ta okundu, son güncelleme 6 Ağustos 2026, yalnız İngilizce):
  - E-posta yolu doğru: `ethemsincarbusiness@gmail.com`, konu "LogistiCore Account Deletion Request", 30 gün içinde işlenir. Silme backend'de `deleteMyAccount` ile aynı verileri kapsar.
  - Uygulama içi yol **yanlış**: sayfa "Company → Account Settings → Dangerous Actions → Delete Account" diyor; v2.0'da yol Ayarlar → Hesap → Hesabı sil.
  - Silinenler listesinde v2.0'da olmayanlar var: araç pazarı ilanları ve pazar verileri (pazar rafa kalktı), kullanıcı adı kaydı.
  - **Uygulama içi silme v2.0'da görünmüyor:** Hesap satırları `AccountFeatures.SignIn` kapalıyken gizli. Apple 5.1.1(v) hesap oluşturan uygulamada uygulama içi silme ister. Giriş v2.0'da açılmayacaksa ve oyuncu anonim hesapla oynuyorsa bu satırın girişten bağımsız gösterilip gösterilmeyeceği karar ister.

- **İş teklifleri (22 Aralık):** canlıda tek teklif kaynağı sunucunun okuma ve merkez seçimi sırasındaki kendi üretimidir (3.10, zorunlu). Kataloglar canlıda yoksa oyuncu hiç iş görmez; okuma yine hata vermez (üretim hatası okumayı bozmaz), bu yüzden sorun yalnız cihazda ya da `offer_refresh_failed` logunda görünür.

## Bugün eksik kalanlar (21 Aralık)

Gizli bilgi isteyen ya da sahibin kararını bekleyen her şey: bölüm 1'in tamamı, bölüm 2'nin tamamı, bölüm 3'te 3.1, 3.2, 3.4, 3.5, 3.8, bölüm 4'te 4.2–4.5. Yönetici tarafında kod işi olarak kalanlar: 3.6 (canlı projeye bakmadan yapılamaz). 3.3 ve 3.5'in kodu 27 Aralık'ta yazıldı.
