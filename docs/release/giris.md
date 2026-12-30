# Giriş (Apple, Google) ve hesap silme — İ7

12 Aralık 2026. Dal: `feature/i7-giris`. Kaynaklar 12 Aralık 2026'da okundu. Hesap silme sözleşmesi: `docs/api-contracts/ACCOUNT_CONTRACT.md`. Sahibin konsol işleri: `docs/release/sahibin-yapacaklari.md` bölüm 2–3.

## Kısa özet

- **Paket eklenmedi.** Firebase Unity SDK 13.17.0 Auth, Apple ve Google kimlik bilgisiyle girişi zaten yapabiliyor. Eksik olan tek şey, cihazda Apple'dan ve Google'dan **ID token'ı almak**. Bunun için ya kendi yerel (native) kodumuz ya da bir eklenti gerekiyor. Bu seçim sahibin onayına bağlı (aşağıda "Karar").
- Paket gerektirmeyen her şey yapıldı: `deleteMyAccount` backend komutu, istemcide giriş arayüzü (seam), giriş paneli, Ayarlar → Hesap satırları, yazarak onaylanan silme penceresi, emulatorle uçtan uca test.
- Giriş **kapalı bir ayarın** arkasında: `AccountFeatures.SignIn` (varsayılan `false`). İ9'dan (21 Aralık) beri "Hesabı sil" bu ayara bağlı değil: misafir dahil herkes Ayarlar → Hesap'ta görür; çağrı LIVE_HOLD kalkana kadar oyundan çıkmaz. Backend'de `deleteMyAccount` canlı listede kapalı (`LIVE_CLOSED_CALLABLES`). İkisi de canlı geçişte açılır.

## 1. Paket eklemeden neler mümkün

Kurulu `Firebase.Auth.dll` (13.17.0) içinde doğrulandı (sembol listesi ve Roslyn derlemesi):

| API | Ne işe yarar |
|---|---|
| `GoogleAuthProvider.GetCredential(idToken, accessToken)` | Google ID token'ından Firebase kimlik bilgisi |
| `OAuthProvider.GetCredential("apple.com", idToken, rawNonce, accessToken)` | Apple ID token'ı + ham nonce'tan kimlik bilgisi |
| `FirebaseAuth.SignInAndRetrieveDataWithCredentialAsync` | Kimlik bilgisiyle giriş |
| `FirebaseUser.LinkWithCredentialAsync` | Anonim hesaba bağlama (UID ve şirket korunur) |
| `FederatedOAuthProvider` + `SignInWithProviderAsync` | Web görünümüyle OAuth girişi (Firebase'in Android için Apple yöntemi) |
| `FirebaseUser.DeleteAsync`, `ReauthenticateAsync` | İstemci tarafı silme/yeniden doğrulama (bizde silme backend'de) |

Firebase'in Unity belgeleri ne diyor:
- Apple: "Install a third party plugin to handle Apple sign in nonce and token generation, such as the Unity's Sign In With Apple Asset Storage Package" ve kimlik bilgisi `Firebase.Auth.OAuthProvider.GetCredential("apple.com", appleIdToken, rawNonce, appleAuthorizationCode)`. Android'de: "authenticate your users with Firebase by integrating web-based generic OAuth Login", `ProviderId = "apple.com"`, `FederatedOAuthProvider`, `SignInWithProviderAsync`. — https://firebase.google.com/docs/auth/unity/apple
- Google: "Download GoogleSignInNative.unitypackage" (https://github.com/googlesamples/siwg-mobile-unity-plugin), yerel bağımlılıklar "googleid" ve "androidx Credential Manager"; kimlik bilgisi `GoogleAuthProvider.GetCredential(idToken, null)`. Web client ID token'ın `aud` değeridir ve "is required for both Android and iOS". — https://firebase.google.com/docs/auth/unity/google-signin
- Emulator: Auth emulator Google ve Apple için imzasız JSON token kabul eder: "use a literal JSON string in place of the token for `signInWithCredential`", örnek `'{"sub": "abc123", "email": "foo@example.com", "email_verified": true}'`; bu token'lar "will be rejected by production Firebase services". — https://firebase.google.com/docs/emulator-suite/connect_auth

Sonuç: Kimlik bilgisini Firebase'e verme ve hesap bağlama kodu hazır. Token'ı getiren parça (`IProviderTokenSource`) seçilen yönteme göre yazılacak.

## 2. Apple ile giriş seçenekleri

| Seçenek | Ne | Artı | Eksi | Lisans |
|---|---|---|---|---|
| **A. Kendi iOS köprümüz** | `Assets/Plugins/iOS/` altında küçük bir `.mm` (AuthenticationServices: `ASAuthorizationAppleIDProvider`, nonce'ın SHA-256'sı isteğe, dönüşte `identityToken` + `authorizationCode`) ve C# `DllImport` | Paket yok, üçüncü taraf yok, kod ~150 satır ve tamamen bizde; Apple'ın kendi çerçevesi | Objective-C bakımı bizde; cihazda test şart | Yok (kendi kodumuz) |
| B. `lupidan/apple-signin-unity` | Hazır Unity eklentisi, sürüm 1.5.0; nonce destekler ve Firebase örneği var ("Supports setting custom Nonce") | Hızlı, yaygın (≈750 yıldız) | Üçüncü taraf paket (onay gerekir), yalnız iOS ("only supports native Sign In With Apple on iOS") | MIT |
| C. Asset Store "Sign In With Apple" paketi | Firebase belgesinin örnek verdiği paket | — | Asset Store lisansı ve bakım durumu ayrıca incelenmeli | Asset Store EULA |
| D. Android'de Apple | `FederatedOAuthProvider("apple.com")` web akışı | SDK içinde, paket yok | Web görünümü açılır; Apple konsolunda Services ID ve dönüş adresi gerekir | — |

**Öneri:** iOS'ta **A** (kendi köprümüz), Android'de **D** (Apple girişi Android'de istenirse). Gerekçe: paket eklemeden yapılabiliyor, kod küçük ve Apple'ın resmi çerçevesi. B, A'nın yetişmeme riskine karşı yedek.

## 3. Google ile giriş seçenekleri

| Seçenek | Ne | Artı | Eksi | Lisans |
|---|---|---|---|---|
| **A. Firebase'in önerdiği eklenti** (`googlesamples/siwg-mobile-unity-plugin`, `GoogleSignInNative.unitypackage`) | Android'de Credential Manager + `googleid`, iOS'ta GoogleSignIn SDK; ID token döner | Firebase belgesinin bugünkü yolu; Android'deki yeni Credential Manager'ı kullanır | Paket ve yerel bağımlılıklar (EDM4U ile Gradle/CocoaPods'a girer) → onay gerekir | Doğrulanmadı; kurulumdan önce LICENSE okunmalı |
| B. Eski `googlesamples/google-signin-unity` | Eski eklenti | — | "This repository was archived by the owner on Apr 19, 2026" — bakımı yok, önerilmez | — |
| C. Kendi köprümüz | Android: `.androidlib` içinde Kotlin/Java ile Credential Manager (`androidx.credentials`, `googleid`); iOS: GoogleSignIn pod'u | Kod bizde | A ile aynı yerel bağımlılıkları ekler (yine onay gerekir), daha çok iş | Bağımlılıklar Apache 2.0 |
| D. `FederatedOAuthProvider("google.com")` | Web akışı | Paket yok | Firebase'in Unity Google sayfası bu yolu anlatmıyor; mobilde Google için desteklendiği doğrulanmadı. Önerilmez | — |

**Öneri:** **A**. Google girişi her yolda yeni yerel bağımlılık istiyor; o zaman Firebase'in bugünkü önerdiği ve bakımı süren eklenti en az riskli yol. Kurulumdan önce lisansı okunur ve `docs/assets-lisanslar.md`'ye satır eklenir.

**Apple 4.8 kuralı:** iOS'ta Google girişi sunulursa Apple girişi de sunulmalı (sahibin listesi bölüm 2). Yani iOS'ta ikisi birlikte açılır.

## 4. Akış (istemci)

- **Bugün:** Oyun cihazda hiç giriş yapmıyor; canlı komutlar kapalı (LIVE_HOLD). Emulator testinde editördeki **LogistiCore → Dev → Emulator Auth Test** e-posta/parola ile giriyor. Bu yol artık `FirebaseAccountAuthenticator.SignInWithEmulatorPassword` üzerinden geçiyor (davranış aynı).
- **Arayüz (seam):** `IAccountAuthenticator` (`IsAvailable`, `SignIn`, `SignInAsGuest`, `IsSignedIn`, `SignOut`) ve sağlayıcı başına `IProviderTokenSource`. Firebase uygulaması: token kaynağından ID token alır, kimlik bilgisi kurar; oturumda **anonim** kullanıcı varsa hesaba **bağlar** (UID ve şirket korunur, IDENTITY_CONTRACT), yoksa giriş yapar. Sağlayıcı hesabı başka bir kullanıcıya aitse "Collision" döner; birleştirme yapılmaz.
- **Giriş paneli:** başlık, bir satır açıklama, "Apple ile giriş", "Google ile giriş", durum satırı. Bir düğme yalnız ayar açıksa **ve** o sağlayıcının token kaynağı varsa görünür. Bugün oyunda token kaynağı olmadığı için ayar açılsa bile düğme çıkmaz.
- **Ayarlar → Hesap (İ9, sahip kararı 21 Aralık):** Ses sütununun en altı "Hesap" bölümü; herkes görür, misafir (anonim) dahil, `AccountFeatures.SignIn` ne olursa olsun. Başlık (Dil ve Ses başlıklarıyla aynı simge + yazı) Oyun rehberi hizasında; altında, Efekt kalitesi hizasında ortak düğme setinin geri alınamaz ikincil düğmesi "Hesabı sil" (`UiButtons.Secondary(..., irreversible: true)`, paletin uyarı rengi `MapHudPalette.Warn`). "Giriş yap" / "Çıkış yap" satırı İ7'deki gibi yalnız ayar açıkken görünür; o zaman aynı hizayı paylaşırlar (solda giriş, sağda silme). Kart boyu değişmedi; 844×390'da da hiçbir satır küçülmez.
- **Hesabı sil penceresi:** kaybedilenler ve "Bu işlem geri alınamaz.", altında uyarı renginde misafir satırı ("Misafir olarak oynuyorsan bu cihazdaki ilerlemen de silinir."; `IAccountAuthenticator` misafiri ayırt etmediği için herkese gösterilir ve misafire hitap eder), "Onaylamak için SİL yaz" (dile göre DELETE / SİL / LÖSCHEN; büyük-küçük harf ve Türkçe i/ı fark etmez), metin kutusu, Vazgeç ve "Kalıcı olarak sil". Bir dokunuş = bir `deleteMyAccount` çağrısı; **otomatik yeniden deneme yok**. Başarıda yerel oturum kapanır (okuma cache'leri Auth StateChanged ile temizlenir) ve "Hesabın silindi" görünür. Oyun içindeki çağrı LIVE_HOLD kalkana kadar reddedilir.
- **Web silme adresi (Google Play şartı):** `AccountFeatures.DeletionWebUrl` sabiti. Bugün boş; boşken pencerede web satırı görünmez. Sahibi sayfayı yayınlayınca adres buraya yazılır, aynı adres Play Console → Data safety'ye girilir.
- **Simgeler:** Material Symbols Rounded `login`, `logout`, `delete_forever` (Apache 2.0). Apple ve Google'ın resmi düğme görselleri (logo) Material setinde yok; markaların kendi düğme kuralları var. Bkz. açık kararlar.

- **İlk açılış (G1, sahip kararı 21 Aralık):** Sıra: giriş/misafir ekranı → merkez seçimi → rehber (`AppFirstRun`). Hoş geldin ekranı aynı `AccountSignInPanel`'dir (`OpenWelcome`): başlık "LogistiCore'a hoş geldin", bir satır açıklama, "Apple ile giriş", "Google ile giriş", "Misafir olarak devam et"; kapatma düğmesi yok. Yalnız bir kez (cihazda `PlayerPrefs` `logisticore.welcome.seen`) ve yalnız `AccountFeatures.SignIn` açık, cihazda en az bir sağlayıcının token kaynağı var ve oyuncu henüz bağlı değilken çıkar. Misafir, başarılı giriş ya da çakışma seçimi ekranı "görüldü" yapar. Token kaynağı olmayan build'de (G4 öncesi) ekran hiç çıkmaz; oyun misafir olarak açılır.
- **Misafir = anonim oturum (sahip kararı 22 Aralık):** "Misafir olarak devam et" `SignInAsGuest` ile `SignInAnonymouslyAsync` çağırır, cevap gelene kadar düğme meşguldür, sonra ekran kapanır. Yalnız bu build'in bir Firebase uygulaması varken (`FirebaseClient.SdkAppReady`: bugün doğrulanmış yerel emülatör, canlı proje ancak canlı geçişten sonra) gider; zaten bir kullanıcı varsa (önceki çalıştırmanın misafiri ya da bağlı oyuncu) o kalır, ikinci kullanıcı açılmaz. Firebase yoksa (demo) ekran eskisi gibi kapanır. Auth `StateChanged` yeni kullanıcıyı bütün okumalara iletir. Sonra Ayarlar → Hesap'taki Apple/Google girişi bu anonim kullanıcıya **bağlanır** (`LinksToCurrentUser`). Editör test pencerelerinin `ClientEmulatorAuthPolicy.MaySignInAnonymously` kuralı (`LOGISTICORE_EMU_LIVE=mutate`) değişmedi; o yalnız geliştirici araçlarını ve canlı testleri korur, ürün yolu ondan geçmez. Canlıda Firebase Console'da Anonymous sağlayıcısı açılmalı (`sahibin-yapacaklari.md` §3a).
- **Emülatörde ilk çalıştırma komutları (sahip kararı 22 Aralık, (a)):** ilk kurulum komutları `createCompany`, `initializeCompanyEconomy`, `provisionCompanyStarterFleet`, `provisionCompanyStarterFacility` ve `selectHeadquarters` (22 Aralık ikinci tur; listede yalnız ilk kurulum komutları var) yalnız yerel emülatörde gönderilir (`ClientCommandAuthorization.EmulatorFirstRunCallables`; doğrulanmış LocalEmulator ayarı ve hazır ConnectToEmulator bağlantısından çıkar, build bayrağından değil). Canlıda ve diğer bütün komutlar için LIVE_HOLD aynen kalır.
- **İlk kurulum (sahip kararı 22 Aralık, ikinci tur; önceki "Açık" maddesinin yerini aldı):** Giriş veya misafir → `ensurePlayerIdentity` → `getMyCompanyState` → şirket yoksa **şirket adı ekranı** (`CompanyNamePanel`, Filo kalıbında yan kart; alanda dile göre öneri, tr "Yıldız Lojistik", tek dokunuşla Devam) → `createCompany {name}` → `initializeCompanyEconomy` → başlangıç filosu ve tesisi → `getMyCityState` → merkez seçimi → rehber. İstemci adı yalnız kırpar; 3–20 harf/rakam/boşluk ve küfür süzgeci backend'dedir, reddin nedeni oyuncunun dilinde ad ekranında görünür. Şirketi olan oyuncu ad ekranını görmez, merkezi yoksa yalnız merkez seçimini görür. Komutlar kendiliğinden yeniden denenmez; başarısız adımda "Tekrar dene" durumu yeniden okur ve gerekiyorsa aynı anahtarla gönderir. Ad Şirket kartında görünür, v2.0'da değiştirilemez. Teklifleri sunucu kendisi üretir (sahip kararı 22 Aralık): ilk havuz `selectHeadquarters` sonrası, yenisi her 20 dakikalık dönemde `getMyContracts`'ın ilk sayfası okunurken, yalnız açık şehirler arasında (CONTRACT_CONTRACT "Sunucunun kendi teklif üretimi"). İstemcide yeni komut yok; geliştirici komutu `generateCompanyContractOffers` yalnız emülatörde kalır.
- **Açılış yarışı (22 Aralık, cihazda görüldü):** Firebase başlarken hoş geldin henüz kararlaştırılamıyordu ve rehber önce açılıyordu. Artık hoş geldin belirsizken (giriş açık, görülmemiş, cihazda sağlayıcı var, Firebase Idle/Starting) rehber ve merkez en çok 20 sn bekler; hiçbir ekran açık bir rehberin üstüne hoş geldin açmaz (`AppTutorial.AnyOpen`).
- **Çakışma (G2):** Misafir Apple/Google bağlarken hesap başka bir kullanıcıya (şirkete) aitse `AccountSignInOutcome.Collision` döner ve `AccountCollisionDialog` sorar: "Bu cihazdaki şirketle devam et" (hiçbir şey gönderilmez, misafir kalır) ya da "Hesaptaki şirkete geç" (Firebase'in döndürdüğü güncel kimlik bilgisiyle, yoksa bizimkiyle, hesabın kendi kullanıcısına giriş). Hiçbir şey birleştirilmez ve sessizce silinmez; metin misafir şirketin silinmediğini ama bir daha açılamayacağını söyler. Geçiş yalnız dokunuşla ve bir kez gider; başarısızsa seçim açık kalır.

- **Token kaynakları (G4):** iOS'ta Apple: kendi köprümüz (`Assets/Game/Plugins/iOS/LogistiCoreAppleSignIn.mm`, AuthenticationServices, iOS 13+; `AppleNativeTokenSource`). Her istekte işletim sisteminin kriptografik üreticisinden 32 karakterlik yeni nonce; Apple'a SHA-256'sı, Firebase'e ham hali gider. Ad ve e-posta istenmez. Kaynak iOS player'da açılışta kaydolur; düğme ve hoş geldin ekranı ayrıca Firebase uygulaması kullanılabilir olduğunda (bugün yalnız emulator) görünür, yani canlı geçişe kadar cihazda çıkmaz. Xcode capability `IosBuildCapabilities` ile yazılır. Google (21 Aralık, sahibin onayı, seçenek A): Firebase'in önerdiği `siwg-mobile-unity-plugin`, Unity'siz kuruldu (`Assets/GoogleSignInNative/`, `Assets/Plugins/Android/GoogleSignInNativeAndroid.androidlib/`; kaynak ve SHA-256 `docs/assets-lisanslar.md`). Eklentinin C# betikleri Assembly-CSharp'a derlenir, `LogistiCore.Runtime` onları göremez; örnek yöneticisi ID token'ı loglar. Bu yüzden onları kullanmıyoruz: `GoogleNativeTokenSource` aynı yerel giriş noktalarını çağırır (iOS `_IOSGoogleSignIn_Initialize`/`_IOSGoogleSignIn_SignIn`, Android `com.google.mobilesiwgunity.GoogleSignInHelper.initialize`/`attemptSignIn`), yanıtlar yerel kodun beklediği `GoogleSignInManager` adlı gizli nesnedeki `GoogleSignInReceiver`'a gelir. Kimlik bilgisi `GoogleAuthProvider.GetCredential(idToken, null)`. Android'de kapatılan sayfa "vazgeçildi", diğer hatalar "başarısız". Editör ve emulator yolu değişmedi (imzasız JSON token, `AccountEmulatorTokenSource`). Android'de Apple girişi yok.
- **İstemci kimlikleri (G4 Google):** Kodda ve commit'li ayarda yok; çalışırken Firebase'in yerel dosyalarından okunur (`GoogleSignInConfig`). Android: Firebase'in `google-services.json`'dan ürettiği `default_web_client_id` kaynağı (OAuth istemcisi tip 3), yoksa yerel ayarın `webClientId`'si. iOS: `GoogleService-Info.plist`'teki `CLIENT_ID` ve `REVERSED_CLIENT_ID`, gitignore'lu yerel ayar `Assets/Game/Backend/Resources/LocalGoogleSignIn.json` üzerinden. Bu dosyayı her Android/iOS build'inden önce `GoogleSignInLocalConfig` (editör, `IPreprocessBuildWithReport`; elle: **LogistiCore → Build → Write Google Sign-In Local Config**) Assets altındaki o iki dosyadan yazar; dosyalar yoksa veya kimlik yoksa yerel ayarı siler. iOS build'inden sonra `REVERSED_CLIENT_ID` Info.plist'e URL scheme olarak eklenir; eklentinin kendi Info.plist adımı (`iOSBuildConfig`) commit'li ayardaki `YOUR_` yer tutucusu yüzünden hata yazmasın diye değer ona yalnız bellekte, kaydedilmeden ödünç verilir ve hemen geri alınır. Kimlik yoksa Google kaynağı kaydolmaz, düğme bugünkü "kullanılamıyor" hâlinde kalır; çökme yok. Firebase uygulaması kullanılamayan build'de (bugün, LIVE_HOLD) düğme yine görünmez.

## 5. Ayar (bayrak)

| Ayar | Yer | Varsayılan | İ9'da |
|---|---|---|---|
| `AccountFeatures.SignIn` | `Assets/Game/Backend/AccountAuth.cs` | `false` (her Play başında sıfırlanır) | Token kaynakları eklenince açılır (ör. açılışta `AccountFeatures.SignIn = true;` ve `AccountProviders.Register(...)`) |
| `AccountFeatures.DeletionWebUrl` | aynı dosya | `""` | Sahibin yayınladığı silme sayfası |
| `deleteMyAccount` | `backend/functions/src/liveCallables.ts` | `LIVE_CLOSED_CALLABLES` | `LIVE_LAUNCH_APPROVED` ile öbür 15 komutla birlikte açıldı (30 Aralık) |
| LIVE_HOLD | `ClientCommandAuthorization.AllowsLiveFunctions` | Anahtarlar açık (30 Aralık); canlı ayarı olmayan sürümde komut gitmez | Açıldı |

`AnalyticsUpload.Enabled` ve `UiFeatures.RewardedAds` ile aynı kalıp. Testler açar ve kapatır.

## 6. Hesap silme (backend)

Ayrıntı `ACCOUNT_CONTRACT.md`. Özet: kimlik yalnız doğrulanmış Auth bağlamından; istek `{protocolVersion: 1, confirmation: "DELETE_MY_ACCOUNT"}`. Önce oyuncu `deleting` olarak işaretlenir (o andan sonra her komut reddedilir), sonra şirket ağacı, eski oyunun kaydı (`users/{uid}`), taşıma işareti ve oyuncu ağacı silinir, en son Firebase Auth kullanıcısı Admin SDK ile silinir. İdempotent (yarıda kalırsa elle tekrar çağrı tamamlar), komut hız sınırına tabi. Hiçbir şey saklanmaz: v2.0'da başka oyunculara görünen ortak kayıt yok (haftalık sıralama v2.1'de; o zaman satırlar anonimleştirilecek, sözleşmede yazılı).

**Apple token iptali (27 Aralık, kod hazır):** Apple ile girmiş oyuncu hesabını silerken Apple bir kez daha onay ister; iPhone'daki Firebase kütüphanesi yeni kodla bağı keser, sonra hesap silinir. Sunucuda anahtar yok; `.p8` yalnız Firebase Console → Authentication → Apple → "OAuth code flow configuration"a girilir. Oyuncu Apple'ın sayfasını kapatırsa hiçbir şey silinmez; bağ kesilemezse silme yine yapılır. Ayrıntı `ACCOUNT_CONTRACT.md`. Gerçek iPhone'da denenmedi.

## 7. Emulator testi

- Backend: `npm run test:emulators` içinde `tests/account.emulators.test.mjs`: Google ve Apple JSON token'larıyla `accounts:signInWithIdp`, `ensurePlayerIdentity`, `deleteMyAccount` ile şirket ağacı + eski kayıt + kimlik + Auth kullanıcısının silinmesi, eski token'la ikinci çağrı, yanlış onay, başka oyuncunun etkilenmemesi, `deleting` durumunda komut reddi.
- Unity: **LogistiCore → Dev → Account Emulator Test** (Play Mode, yalnız `demo-logisticore-local` emulator). "Flag on + emulator token sources" ayarı yalnız o Play oturumu için açar; Google/Apple emulator girişi, `ensurePlayerIdentity`, `DELETE_MY_ACCOUNT` yazıp silme, çıkış. Pencere UID, e-posta veya token göstermez.

## Karar bekleyenler (sahip)

1. **Apple:** kendi iOS köprümüz (öneri) mi, `lupidan/apple-signin-unity` (MIT) mi?
2. **Google:** ~~eklenti kurulsun mu?~~ Kuruldu (21 Aralık, sahibin onayı; G4 Google). Açık kalan: Android'de Apple girişi de olsun mu (web akışı)?
3. **Düğme görselleri:** Apple ve Google'ın resmi düğme/logo görselleri kullanılsın mı? Material Symbols kuralının istisnası olur ve `docs/assets-lisanslar.md`'ye marka kullanım koşullarıyla satır girer. Kullanılmazsa düğmeler bugünkü gibi `login` simgesiyle kalır (mağaza incelemesi için riskli olabilir).
4. **İlk açılış akışı (İ9):** Oyuncu anonim başlayıp sonra Ayarlar'dan mı bağlar, yoksa ilk açılışta giriş paneli mi çıkar? Kod iki yolu da destekliyor (anonimse bağlar). Karar (22 Aralık): ilk açılışta hoş geldin ekranı; "Misafir olarak devam et" anonim oturum açar, sonraki Apple/Google girişi ona bağlanır.
5. **Web silme sayfası** adresi (Google Play şartı).
6. ~~Apple token iptali için `.p8` anahtarının sunucuda tutulması.~~ Gerekmiyor (27 Aralık): telefon Firebase üzerinden yapar.
7. **Eski oyunun kayıtları:** silmede `users/{uid}` ağacı ve `v2MigrationRecords/{uid}` silinir. Canlı projede eski şemanın başka koleksiyonları (ör. eski sıralama satırları) varsa İ9 keşfinde listelenip sözleşmeye eklenmeli.
