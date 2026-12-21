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
| 0.1 | Sürüm `2.0.0`; Android versionCode ve iOS Build için yer tutucu; uygulama kimlikleri `com.ethemsincar.logisticore` | Yönetici | İ9 işi `[i9-surum]`; [build-ve-yayin.md](build-ve-yayin.md) bölüm 4–5 |
| 0.2 | Release ayar kontrolü menüsü (`LogistiCore/Release/Check Release Settings`, salt okunur) | Yönetici | `[i9-surum]` |
| 0.3 | İstemci ortamı tek yerden (Unconfigured / LocalEmulator / Production), canlı değerler boş | Yönetici | `[i9-ortam]` |
| 0.4 | LIVE_HOLD'un ortama göre açılma mekanizması (anahtar kapalı) | Yönetici | `[i9-livehold]` |
| 0.5 | Firestore kuralları ve indeksleri canlıya hazır; deploy komut şablonu | Yönetici | `[i9-kurallar]` |
| 0.6 | Hesap silme web sayfası (Firebase Hosting için, tr/en/de) | Yönetici | `[i9-silme-sayfasi]` |
| 0.7 | Uygulama ikonu üç taslağı Assets'te hazır; "Apply App Icon" menüsü | Yönetici | `[i9-ikon]` |
| 0.8 | Arayüzün son hali, açık beş karar (karttaki yük, "İşe git", yarı saydam panel, afişler, gizli altın/zil) | Arkadaş + Sahip | Sahibin onayı bekleniyor |

## 1. Sahibin kararları ve bilgileri (önce bunlar)

| # | Gereken | Kim | Neden / nerede kullanılır |
|---|---|---|---|
| 1.1 | Canlı Firebase proje kimliği ve bölge (eski oyunun projesi mi, yeni mi) | Sahip | Deploy komutu, istemci canlı profili. CLAUDE.md "Canlı proje kimliği/bölge kararı bekliyor" |
| 1.2 | Android versionCode ve iOS Build numarası (canlı 1.0.32 (33)'ten büyük; öneri 200) | Sahip | `[i9-surum]` yer tutucularının yerine |
| 1.3 | Uygulama ikonu seçimi (A rampa ve tır / B "LC" monogramı / C koli ve rota oku) | Sahip | `LogistiCore/Release/Apply App Icon/<A|B|C>` |
| 1.4 | Target Device: yalnız iPhone (canlı uygulama gibi, öneri) mi, iPhone + iPad mi | Sahip | [build-ve-yayin.md](build-ve-yayin.md) bölüm 2 |
| 1.5 | Giriş: Apple için kendi iOS köprümüz mü, `lupidan/apple-signin-unity` mi; Google için `siwg-mobile-unity-plugin` kurulsun mu (paket onayı) | Sahip | [giris.md](giris.md) "Karar bekleyenler" 1–4 |
| 1.6 | İlk açılış: anonim başla + Ayarlar'dan bağla mı, ilk açılışta giriş paneli mi | Sahip | [giris.md](giris.md) karar 4 |
| 1.7 | Destek e-posta adresi (silme sayfası ve mağaza) | Sahip | Silme sayfasındaki `<DESTEK_EPOSTA>` |
| 1.8 | Analytics gönderimi açılsın mı (`AnalyticsUpload.Enabled`) | Sahip | CLAUDE.md "Paketler" |
| 1.9 | Gönderim tarihi (22 Aralık ve 19 Aralık kod dondurma geçti) | Sahip | Plan |

## 2. Konsol ve mağaza işleri

Ayrıntılı adımlar: [sahibin-yapacaklari.md](sahibin-yapacaklari.md).

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 2.1 | Firebase'de Android ve iOS uygulamaları kayıtlı mı kontrol | Sahip | Firebase Console erişimi |
| 2.2 | Apple ile giriş: App ID yeteneği, `.p8` anahtar, Services ID, Firebase'de Apple sağlayıcısı | Sahip | Apple Team ID, Key ID, `.p8` (repo dışında) |
| 2.3 | Google ile giriş: OAuth istemcileri, dört SHA parmak izi, Firebase'de Google sağlayıcısı, OAuth onay ekranı | Sahip | Yükleme ve Play imzalama anahtarlarının SHA-1/SHA-256'sı |
| 2.4 | `google-services.json` ve `GoogleService-Info.plist`'i giriş ayarlarından **sonra** indirip yalnız yerelde `Assets/` altına koymak | Sahip | — (`git status`'ta görünmemeli) |
| 2.5 | Android yükleme anahtarını bulmak; yoksa Play'den sıfırlama istemek (onay günler sürebilir) | Sahip | Eski `logisticore-upload.keystore` ve şifreleri |
| 2.6 | Apple Developer üyeliği, App Store Connect'te mevcut uygulamada 2.0.0 sürümü | Sahip | — |
| 2.7 | Gizlilik politikası URL'si, App Privacy, Data safety, yaş derecelendirmesi, IARC, ihracat uyumu | Sahip | v2.0'da toplanan veriler (sahibin listesi bölüm 5) |

## 3. Canlıya bağlanma (sahiple birlikte, aynı oturumda)

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 3.1 | `LocalClientEnvironment.asset` (gitignored) canlı profili: proje kimliği, app id, API anahtarı, bölge | Sahip (yönetici yönlendirir) | 1.1 ve indirilen config dosyalarındaki değerler |
| 3.2 | Functions, Firestore kuralları ve indekslerinin deploy'u (komut şablonu `[i9-kurallar]` belgesinde, `<PROJECT_ID>` ile) | Sahip çalıştırır, yönetici hazırlar | Proje kimliği; sahibin açık onayı |
| 3.3 | Canlı callable listesi: `deleteMyAccount` ve açılacak komutlar `LIVE_CLOSED_CALLABLES`'tan `LIVE_CALLABLES`'a; `getMyMarketState` kapalı kalır | Yönetici (kod) + Sahip (deploy) | CLAUDE.md "Canlı geçiş ayarları" |
| 3.4 | Hesap silme sayfasının Hosting'e deploy'u; adresin `AccountFeatures.DeletionWebUrl`'e ve Play Data safety'ye yazılması | Sahip deploy eder, yönetici adresi koda yazar | Yayınlanan URL |
| 3.5 | Apple token iptali için `.p8`'in Secret Manager'a konması ve kodu | Sahip (anahtar) + Yönetici (kod) | `.p8`, Key ID, Team ID |
| 3.6 | Eski oyunun kayıtlarının keşfi (canlı projede v2'nin bilmediği koleksiyonlar) ve silme sözleşmesine eklenmesi | Yönetici (salt okuma, sahibin izniyle) | Proje erişimi |
| 3.7 | Giriş bayrağı (`AccountFeatures.SignIn`) ve token kaynaklarının açılması | Yönetici | 1.5 kararı |
| 3.8 | **LIVE_HOLD'un açılması:** `[i9-livehold]`'daki tek anahtar | Sahip karar verir, birlikte yapılır | Cihazda uçtan uca test planı |

## 4. Build ve cihaz testi

Ayrıntı: [build-ve-yayin.md](build-ve-yayin.md) bölüm 6–8.

| # | Adım | Kim | Gereken bilgi |
|---|---|---|---|
| 4.1 | `LogistiCore/Release/Check Release Settings`: her satır OK | Sahip (Unity'de) | — |
| 4.2 | Android: Switch Platform, Force Resolve, Custom Keystore, App Bundle, build | Sahip | Keystore yolu ve şifreleri (yalnız Unity'de girilir) |
| 4.3 | iOS: Switch Platform, build, `pod install`, Xcode'da imza ve Sign in with Apple capability, Archive | Sahip | Apple Team |
| 4.4 | Cihazda: açılış, giriş, bir teslimat, hesap silme, yatay ekran, yazı boyları | Sahip + Arkadaş (arayüz bulguları) | Test hesabı |
| 4.5 | İç test (Play Internal testing, TestFlight) | Sahip | — |

## 5. Gönderim

| # | Adım | Kim |
|---|---|---|
| 5.1 | Mağaza metinleri ve yatay ekran görüntüleri (vitrin taslakları `docs/design/vitrin/`) | Sahip + Arkadaş |
| 5.2 | İncelemeye gönderme (App Store, Play üretim) | Sahip |
| 5.3 | `integration/v2-isler` → `main` birleştirmesi | Yönetici, sahibin "Tamam"ından sonra |
| 5.4 | Kullanılan build numaralarının `docs/test/unity-test-listesi.md`'ye yazılması | Yönetici |

## Bugün eksik kalanlar (21 Aralık)

Gizli bilgi isteyen ya da sahibin kararını bekleyen her şey: bölüm 1'in tamamı, bölüm 2'nin tamamı, bölüm 3'te 3.1, 3.2, 3.4, 3.5, 3.8, bölüm 4'te 4.2–4.5. Yönetici tarafında kod işi olarak kalanlar: 3.3, 3.5'in kodu, 3.6, 3.7 (kararlardan sonra).
