# Android ve iOS build ve yayın (İ8)

12 Aralık 2026'da yazıldı, 21 Aralık'ta (İ9) güncellendi. Bu belge bilgi ve adım listesidir. İ9'da `ProjectSettings.asset` içinde yalnız `bundleVersion` `2.0.0` yapıldı (sahibinin isteğiyle, metin düzenlemesi); geri kalanı için aşağıdaki "Sahibin yapacağı ayar değişiklikleri" listesindeki ayarları sahibi Unity'de kendisi yapar. Mağaza hesapları, imza anahtarları ve Firebase dosyaları için ayrıca bkz. `docs/release/sahibin-yapacaklari.md`.

## 1. Canlı uygulamayla karşılaştırma

Kaynak: eski repo `/Users/ethemsincar/Desktop/Apps/-Cursor/logisticoreyeni` (salt okunur okundu, son commit `d8c70c9`, 15 Ekim 2026).

| Alan | Canlı uygulama (eski repo) | Kanıt | Bu proje (`ProjectSettings.asset`) | Durum |
| --- | --- | --- | --- | --- |
| Android paket adı | `com.ethemsincar.logisticore` | `app.json:18`, `app.config.js` (android.package), `android/app/build.gradle:90,92` | `applicationIdentifier.Android: com.ethemsincar.logisticore` (satır 173) | Aynı |
| iOS bundle id | `com.ethemsincar.logisticore` | `app.json:27`, `app.config.js:166`, `ios/LogistiCore.xcodeproj/project.pbxproj:408,443` | `applicationIdentifier.iPhone: com.ethemsincar.logisticore` (satır 175) | Aynı |
| Android versionCode | **33** | `app.json:19`, `android/app/build.gradle:95`; `docs/release-audit/V1_1_PHASE_5_COMBINED_INTERNAL_QA_RELEASE_READINESS.md:42` "`1.0.32 (33)`" | `AndroidBundleVersionCode: 200` | **Yapıldı** (İ9, sahibin kararı 21 Aralık: son kod 33, yenisi 200) |
| Android versionName | `1.0.32` | `app.json:5`, `build.gradle:96` | `bundleVersion: 2.0.0` | **Yapıldı** (İ9) |
| iOS CFBundleShortVersionString | Repoda çelişkili: `app.json` 1.0.32, `project.pbxproj:401,436` `MARKETING_VERSION = 1.0.1` | — | `bundleVersion: 2.0.0` | **Yapıldı** (İ9); App Store Connect'teki son sürümden büyük olduğu yüklemede görülür |
| iOS CFBundleVersion (build) | Repoda `2` (`app.json:28` `"buildNumber": "2"`, `project.pbxproj:387,427`). Eski raporlar App Store Connect geçmişinin repoda olmadığını söylüyor (`docs/release-audit/APP_STORE_REJECTION_DEPLOY_AND_RESUBMIT_REPORT.md:128`) | — | `buildNumber.iPhone: 1` | **Yapıldı** (İ9, sahibin kararı 21 Aralık: sürüm 2.0.0, build 1). Build numarası her sürümde 1'den başlar (bölüm 5) |
| iOS cihaz ailesi | **Yalnız iPhone** | bkz. bölüm 2 | `targetDevice: 0` (iPhone Only) | **Yapıldı** (İ9, sahibin kararı 21 Aralık: iPhone Only; bölüm 2) |
| iOS en düşük sürüm | 15.1 | `project.pbxproj:395` `IPHONEOS_DEPLOYMENT_TARGET = 15.1` | `iOSTargetOSVersionString: 15.0` | Sorun değil (daha geniş) |
| Android minSdk / targetSdk | 24 / 36 (Expo/React Native varsayılanı; `node_modules/react-native/gradle/libs.versions.toml:3-4`, değer build çıktısından doğrulanmadı) | — | `AndroidMinSdkVersion: 25`, `AndroidTargetSdkVersion: 0` (yüklü en yüksek) | minSdk 25: Android 7.0 (API 24) cihazlar güncellemeyi almaz. Bilinçli karar olarak kalabilir |
| Yön | Eski uygulama dikey | `app.json` `"orientation": "portrait"` | Yalnız yatay | Mağaza görüntüleri yeniden çekilecek (vitrin README) |

**Sonuç:** Paket adı ve bundle id canlı uygulamayla birebir aynı. Değiştirilmemeli: başka bir id yeni bir uygulama demektir, mevcut kullanıcılar güncelleme almaz.

## 2. iPad

**Canlı uygulama iPad'i desteklemiyor.** Kanıt:
- `logisticoreyeni/app.json:29` → `"supportsTablet": false,`
- `logisticoreyeni/app.config.js:169` → `supportsTablet: false,`
- `logisticoreyeni/ios/LogistiCore.xcodeproj/project.pbxproj:413` (Debug) ve `:447` (Release) → `TARGETED_DEVICE_FAMILY = 1;` (1 = yalnız iPhone; iPad olsaydı `"1,2"` olurdu)
- `logisticoreyeni/ios/LogistiCore/Info.plist`'te `UIDeviceFamily` anahtarı yok; Xcode bunu `TARGETED_DEVICE_FAMILY`'den üretir.

**Bizim için anlamı:**
- Apple'ın kuralı tek yönlüdür: daha önce desteklenen cihaz bir güncellemede bırakılamaz. Apple'ın arşivlenmiş teknik notu QA1623 (2012, "artık güncellenmiyor"): "iTunes Connect does not allow uploading an updated version of an app when the update runs on fewer devices than the version of the app currently in the App Store. This is by design." ve hata metni "Bundles must continue to support any devices previously supported." — https://developer.apple.com/library/archive/qa/qa1623/_index.html
- Güncel App Review yardım sayfası ayrıca şunu söylüyor: "Adding or removing iPad as a supported destination in Xcode won't change that app's availability on iPad." ve "Apps should only use the UIRequiredDeviceCapabilities key for genuine hardware dependencies, not to indicate distribution preferences." — https://developer.apple.com/help/app-review/before-submitting-for-review/test-compatible-devices/
- Canlı uygulama yalnız iPhone olduğu için **iPad'i bırakma sorunu yok.** iPad eklemek serbest, ama eklendikten sonra bir daha geri alınamaz.
- App Store Review Guideline 2.4.1: "To ensure people get the most out of your app, iPhone apps should run on iPad whenever possible." — https://developer.apple.com/app-store/review/guidelines/ (16 Ekim 2026 sürümü). iPhone uygulamaları iPad'de zaten uyumluluk modunda çalışır; bu yüzden iPhone-only uygulama da iPad'de açılabilir, yatay düzenin orada kırılmadığına bir kez bakılmalı.

**Öneri:** v2.0'da Unity'de `Target Device = iPhone Only` (bugün `iPhone + iPad`). Gerekçe: canlı uygulamayla aynı kalır, 13" iPad ekran görüntüsü (2752×2064) ve iPad testi gerekmez, karar v2.1'de iPad eklenerek değiştirilebilir. Tersi (şimdi iPad açıp sonra kapatmak) mümkün değil.

**Karar (sahip, 21 Aralık): iPhone Only.** `targetDevice: 0` (Unity 6000.3 `iOSTargetDevice.iPhoneOnly = 0`, kurulu `UnityEditor.dll`'den yansımayla doğrulandı) İ9'da yazıldı.

## 3. Unity 6 Personal ve "Made with Unity" açılış logosu

- Unity'nin 12 Eylül 2024 duyurusu (CEO Matt Bromberg, "Unity is canceling the Runtime Fee"): "The Made with Unity splash screen will become optional for Unity Personal games made with Unity 6 when it launches later this year." Aynı yazı Personal sınırını "doubling the current revenue and funding ceiling from $100,000 to $200,000 USD" diye bildiriyor. — https://unity.com/blog/unity-is-canceling-the-runtime-fee
- Unity 6 sürüm notları (6000.0.0f1, https://unity.com/releases/editor/whats-new/6000.0.0) "License: Added the option on Unity Personal to disable or customize the Made with Unity splash screen." satırını içeriyor. Bu satır sayfanın otomatik özetinden geldi, kelimesi kelimesine okunamadı (sayfa çok uzun); tarayıcıda bir kez kontrol edin.
- Unity Personal ürün sayfası: "Unity Personal is for individuals and small organizations with less than $200K USD of revenue" — https://unity.com/products/unity-personal. Fiyat güncellemeleri sayfası: "less than $200K USD of revenue or funds raised in the prior 12 months" (1 Ocak 2025'ten itibaren) — https://unity.com/pricing-updates
- Player Settings'in splash sayfası (`docs.unity3d.com/6000.x/.../class-PlayerSettingsSplashImage.html`) 404 verdi; yeni docs.unity.com 6000.3 kılavuzunda ayarın lisans notu bulunamadı.

**Sonuç:** Unity 6 + Personal ile "Made with Unity" logosu kapatılabilir, şartı Personal'a uygunluktur: son 12 ayda 200.000 USD altı gelir ve yatırım. Sınır aşılırsa Pro gerekir. **Kapatıldı (30 Aralık, sahip: "Evet, kapat"):** `m_ShowUnitySplashScreen: 0`; oyun doğrudan kendi açılış filmiyle başlar ([plan](../design/acilis/plan.md)), Unity ekranına ayrıca logo eklenmez. Editörde kutu gri kalır ya da kendiliğinden açılırsa lisans Personal olarak görünmüyordur: Unity Hub > Licenses'a bakın. Telefon build'inde Unity ekranının çıkmadığı bir kez görülmeli.

## 4. Sahibin yapacağı ayar değişiklikleri (Player Settings)

1–4. satırlar yapıldı (İ9: `bundleVersion: 2.0.0`, sahibin 21 Aralık kararıyla versionCode `200`, iOS Build `1`, iPhone Only). Diğerlerini sahibi Unity'de `Edit > Project Settings > Player` altında yapar, sonra `ProjectSettings.asset` farkını kendisi commit eder.

| # | Yer | Bugün | Olması gereken | Neden |
| --- | --- | --- | --- | --- |
| 1 | Other Settings > Version (her iki platform) | `2.0.0` (İ9'da yapıldı) | `2.0.0` | Canlı 1.0.32'den büyük |
| 2 | Android > Other Settings > Bundle Version Code | `200` (İ9'da yapıldı) | `200` (bkz. bölüm 5) | Canlı 33'ten büyük olmalı |
| 3 | iOS > Other Settings > Build | `1` (İ9'da yapıldı) | `1` (2.0.0'ın ilk build'i; bölüm 5) | Aynı sürüm içinde build numarası tekrar kullanılamaz |
| 4 | iOS > Other Settings > Target Device | iPhone Only (İ9'da yapıldı) | iPhone Only (sahibin kararı, bölüm 2) | Canlı uygulamayla aynı |
| 5 | Splash Image > Show Splash Screen | kapalı (30 Aralık) | kapalı | Yapıldı, bölüm 3 |
| 6 | Other Settings > Company Name | `DefaultCompany` | Şirket/geliştirici adı | Kayıt yolu ve görünen bilgi |
| 7 | Android > Other Settings > Target API Level | Automatic (highest installed) | Kurulu SDK'da **API 36** olmalı | Google Play: "Starting August 31 2026: New apps and app updates must target Android 16 (API level 36) or higher" — https://developer.android.com/google/play/requirements/target-sdk |
| 8 | Android > Publishing Settings > Custom Keystore | kapalı | açık, mevcut yükleme anahtarı (bölüm 6) | Play'e yüklenen AAB imzalı olmalı |
| 9 | Android > Publishing Settings > Minify (Release) | proje varsayılanı | Değiştirmeyin; ancak cihaz build'iyle doğrulanırsa açın | CLAUDE.md: stripping/minify player build ile doğrulanmadan yükseltilmez |
| 10 | iOS > Other Settings > Signing Team ID | `BJ24XW4P9M` (İ9'da yapıldı, sahibin 21 Aralık kararı) | `BJ24XW4P9M` | Xcode projesinde takım önceden seçili gelir. "Automatically manage signing" (`appleEnableAutomaticSigning`) değişmedi: imzalama yöntemi yine Xcode'da seçilir (bölüm 7 adım 6) |

Değişmemesi gerekenler (kontrol edildi): paket adı/bundle id, Scripting Backend IL2CPP (Android `scriptingBackend.Android: 1`; iOS her zaman IL2CPP), Target Architectures ARM64 (`AndroidTargetArchitectures: 2`), Minimum API Level 25, iOS 15.0, yalnız yatay yön.

## 4a. Kontrol menüsü: LogistiCore/Release/Check Release Settings (İ9)

`Assets/Game/Editor/ReleaseSettingsMenu.cs`. Player Settings'i okur, Console'a tek bir rapor yazar, **hiçbir ayarı değiştirmez**. Keystore ve anahtar şifrelerini okumaz; keystore için yalnız dosya adı ve alias görünür. Kurallar saf mantıkta (`ReleaseSettingsCheck.cs`), testleri `ReleaseSettingsCheckTests`.

| Satır | OK şartı |
| --- | --- |
| Version | `MAJOR.MINOR.PATCH` ve canlı `1.0.32`'den büyük |
| Android versionCode | 33'ten büyük |
| iOS build number | Pozitif tamsayı (her sürümde 1'den başlar; Android versionCode'la eşleşmesi gerekmez) |
| Android application id / iOS bundle id | `com.ethemsincar.logisticore` |
| Android keystore | Custom Keystore açık, dosya ve alias seçili |
| Apple team id | Dolu (boşsa imza Xcode'da elle seçilir) |
| Splash logo | Splash kapalı, ya da Unity logosu kapalı ve en az bir kendi logomuz var |
| iOS target device | iPhone Only; değilse DECIDE (bölüm 2) |
| Client environment | `ClientEnvironmentSettings.Load()` (yerel override önce) `Production` ise. LIVE_HOLD kapalı kaldıkça MISSING beklenir |
| iOS app icon | Application ve App Store (Marketing) ikonları dolu |
| Android app icon | Legacy dolu (adaptive boşsa detayda yazar); Android Build Support yoksa MISSING |

Beklenen rapor (30 Aralık, simge konduktan sonra): `10 OK, 2 MISSING, 0 DECIDE`. MISSING yalnız: Android keystore ve client environment (ikisi de build gününde sahiple girilir).

## 4b. Uygulama simgesi: L yol ve tır (30 Aralık, oyunda)

Sahip seçti ("Evet, koy"): turkuaz zeminde L harfi biçiminde yol ve kırmızı tır. Kalıcıdır. Kaynak `docs/design/vitrin/icon/concept-l-road-kaynak.jpg` (2000×2000); `docs/design/vitrin/tools/simge_l.py` boyutları ve Android katmanlarını üretir, `tools/copy-app-icons.py` `Assets/Game/AppIcon/L-Road/` altına kopyalar, **LogistiCore → Release → Apply App Icon → L** Player Settings'e yazar. iPhone'un ve Android'in bütün alanları doludur; `AppIconPlanTests` bunu denetler. Boş bir denemede iki platform için derlendi ve çıkan simge dosyalarına bakıldı.

- Google Play mağaza kaydına yüklenecek simge: `docs/design/vitrin/icon/concept-l-road-512.png`. App Store simgeyi sürümün içinden alır.
- Android 13'ün tek renkli (temalı) simgesi için Unity'de alan yok; katman `android-adaptive-monochrome-432.png` olarak hazır durur, kullanılmaz.

### Eski üç taslak

Üç konsept (`docs/design/vitrin/icon`) `python3 -I tools/copy-app-icons.py` ile `Assets/Game/AppIcon/` altına kopyalandı (`--check` farkı denetler). Kullanılmıyorlar.

| Klasör | iOS | Android Legacy/Round | Android Adaptive |
| --- | --- | --- | --- |
| `A-Dock/` (favori) | `ios-marketing-1024.png` | `android-legacy-512.png` | `android-adaptive-background-432.png`, `-foreground-432.png`, `-monochrome-432.png` |
| `B-Monogram/` | `ios-marketing-1024.png` | `android-legacy-512.png` | **yok** |
| `C-Crate/` | `ios-marketing-1024.png` | `android-legacy-512.png` | **yok** |

- Adaptive katmanlar yalnız favori (A) için çizilmişti; B ya da C seçilirse katmanlar `vitrin_gen.py` (`FAVOURITE`, Pillow gerekir) ile yeniden üretilir ve kopyalama betiği yeniden çalıştırılır. Bunu yapmadan B/C uygulanırsa menü Adaptive alanını boşaltır; Android 8+ başlatıcıları o zaman legacy ikonu kendi maskesine sığdırır (kenarlarda beyaz/küçük görünebilir).
- Diğer boyutlar (iOS 180/120/…, Android mdpi…xxxhdpi) ayrı dosya olarak üretilmedi: menü her alana en büyük dosyayı atar, Unity build'de ölçekler.
- Bir taslağı denemek için Unity'de **LogistiCore → Release → Apply App Icon → A (Dock) / B (Monogram) / C (Crate)** çalıştırır. Menü onay ister, yalnız iOS ve Android ikon alanlarını yazar (`ProjectSettings.asset`), Console'a hangi dosyanın hangi alana gittiğini yazar. Android Build Support kurulu değilse Android atlanır ve raporda yazar.
- Unity 6000.3 Android alanlarını "Adaptive (API 26)" ve "Round (API 25)" diye adlandırır; menü ve denetim adın yalnız ilk kısmına bakar (30 Aralık'a kadar bu iki alan atlanıyordu). Adaptive katman sırası Background, Foreground'dur; derlenmiş çıktıda doğrulandı.

## 5. Sürüm numarası kuralı

- **Görünen sürüm** (`bundleVersion`, iOS CFBundleShortVersionString / Android versionName): `MAJOR.MINOR.PATCH`. v2.0 → `2.0.0`, düzeltme → `2.0.1`, Ocak güncellemesi → `2.1.0`.
Sahibin kararı (21 Aralık): iOS sürüm `2.0.0`, build `1`; Android son sürüm kodu 33, yenisi `200`. İki numara birbirinden bağımsızdır.

- **Android versionCode**: tek yönlü artan tamsayı. Play her yüklemede önceki tüm yüklemelerden büyük ister. v2.0 **200**'le başlar; her yeni AAB yüklemesinde (iç test dahil) +1 (201, 202, ...). v2.1 → 210'dan başla.
- **iOS Build** (CFBundleVersion): her yeni sürümde **1**'den başlar (2.0.0 → 1, 2, 3, ...; 2.0.1 → yine 1). App Store Connect aynı sürüm içinde aynı build numarasını kabul etmez; yüklenmiş ya da reddedilmiş build tekrar yüklenemez, numara +1 artırılır.
- Kullanılan numaralar (güncel tutulur):

| Platform | Sürüm | Numara | Durum |
| --- | --- | --- | --- |
| Android | 2.0.0 | versionCode 200 | **Kullanıldı**: Play iç testi, 1 Ocak 2027. Sıradaki 201 |
| iOS | 2.0.0 | build 1 | Ayarda, henüz yüklenmedi |

- Her yüklemeden sonra kullanılan numara commit mesajına veya `docs/test/unity-test-listesi.md` notuna yazılır.

## 6. Android build adımları

Ön koşul: Unity Hub > Installs > 6000.3.23f1 > Add modules > **Android Build Support** (OpenJDK ve Android SDK & NDK Tools ile). Sahibin bilgisayarında kurulu; ilk sürüm 1 Ocak 2027'de alındı ([ic-test](ic-test.md) bölüm 5).

**Yükleme anahtarı (önemli):** Canlı uygulama zaten Play'de yayında ve eski projede bir yükleme anahtarı kullanılmış: `logisticoreyeni/android/FIREBASE_SHA_CHECKLIST.md` "Upload / release (`android/app/logisticore-upload.keystore`)" diyor, `build.gradle:140-148` şifreleri git dışı `keystore.properties`'ten okuyor. Bu dosya eski repo klasöründe şu an yok, sahibinin elindeki yedekte olmalı.
- Play App Signing açıksa uygulamayı Google'ın uygulama imzalama anahtarı imzalar. Bizim AAB'yi kayıtlı **yükleme anahtarı** ile imzalamamız gerekir: "you need to sign your app bundle with an upload key before uploading it to the Play Console, and Play App Signing takes care of the rest." — https://developer.android.com/studio/publish/app-signing
- **Yeni anahtar oluşturmayın**, eski `logisticore-upload.keystore` dosyasını Unity'de kullanın. Dosya kayıpsa Play Console > Test and release > App integrity > App signing'den **yükleme anahtarı sıfırlama** istenir. Bunun için yeni anahtar şöyle oluşturulur:
  ```sh
  keytool -genkeypair -v -keystore ~/Keys/logisticore-upload-2026.jks -alias upload \
    -keyalg RSA -keysize 2048 -validity 10000
  keytool -export -rfc -keystore ~/Keys/logisticore-upload-2026.jks -alias upload \
    -file ~/Keys/upload_certificate.pem   # sıfırlama isteğine eklenecek sertifika
  ```
- **Güvenli saklama:** anahtar dosyası repo klasörü dışında durur (ör. `~/Keys/`). Şifreler parola yöneticisinde saklanır. Şifreli bir yedek ikinci bir yerde tutulur (ör. şifreli disk imajı + bulut). Repoya, Unity `Assets/` altına veya sohbete asla konmaz. Unity şifreleri `ProjectSettings`'e yazmaz, her editör açılışında tekrar sorar. Bu dalda `.gitignore`'a `*.keystore`, `*.jks` ve `keystore.properties` eklendi.

**Build:**
1. `File > Build Profiles` > Android > **Switch Platform**.
2. `Assets > External Dependency Manager > Android Resolver > Force Resolve` (Firebase'in Gradle bağımlılıkları). `google-services.json` `Assets/` altında olmalı (sahibin listesi). Reklam açılacaksa `LocalAdMob.json` da yerinde olmalı; `AdMobLocalConfig` AdMob kimliğini build sırasında manifest'e ve `Info.plist`'e yazar, repodaki dosyalar Google'ın deneme kimliğinde kalır.
3. Player Settings > Publishing Settings > Custom Keystore: keystore dosyasını seç, alias ve şifreleri gir.
4. Build Profile'da **Build App Bundle (Google Play)** işaretli olsun; Development Build kapalı. "From August 2021, new apps are required to publish with the Android App Bundle on Google Play." — https://developer.android.com/guide/app-bundle
5. Debug Symbols = Public: çökme raporlarını okunur yapar (sembol zip'i AAB'nin yanına çıkar). Aynı zip Crashlytics'e de yüklenir ([canli-ortam](canli-ortam.md) "Öteki anahtarlar").
6. **Build** → `Builds/Android/LogistiCore-2.0.0-200.aab` (`Builds/` git dışı).
7. Play Console > Test and release > Testing > Internal testing > Create new release > AAB'yi yükle. Önce iç test, sonra üretim.

## 7. iOS build adımları

Ön koşullar: Mac'te güncel Xcode (App Store Connect'in o an istediği SDK), CocoaPods (`sudo gem install cocoapods` veya Homebrew), Apple Developer Program üyeliği.

1. `File > Build Profiles` > iOS > Switch Platform. `GoogleService-Info.plist` `Assets/` altında olmalı.
2. `Assets > External Dependency Manager > iOS Resolver > Settings`: Podfile Generation açık, **Cocoapods Integration = Xcode Workspace**.
3. Build Profile'da Development Build kapalı (mağaza için). Hedef klasör `Builds/iOS/LogistiCore-2.0.0-1/` gibi her seferinde yeni bir klasör olsun (`MapDeviceBuild` yalnız cihaz test build'idir ve tek sahneyle Development build üretir; mağaza build'i Build Profiles'tan alınır).
4. Build bittiğinde EDM4U `pod install` çalıştırır. Çalışmadıysa: `cd Builds/iOS/<klasör> && pod install`.
   - Pod hedeflerinin iOS sürümü (22 Aralık): Firebase'in pod'ları (BoringSSL-GRPC, gRPC-C++, gRPC-Core, leveldb-library, nanopb, abseil, GoogleUtilities…) iOS 9–12 hedefiyle gelir; Xcode 27.3 15.0 altını reddeder ("supported deployment target versions is 15.0 to 27.3.x"). `Assets/Game/Editor/IosPodsDeploymentTarget.cs` her iOS build'de, EDM4U Podfile'ı yazdıktan sonra ve `pod install`'dan önce (`[PostProcessBuild(45)]`; EDM4U 1.2.186 `BUILD_ORDER_GEN_PODFILE = 40`, `BUILD_ORDER_INSTALL_PODS = 50`) Podfile'a bir `post_install` adımı ekler: 15.0'ın (Player Settings > iOS > Target minimum iOS Version) altındaki her pod hedefi bu sürüme çekilir. Podfile'da zaten `post_install` varsa onun içine eklenir (CocoaPods tek blok kabul eder); işaret satırı (`# LogistiCore: raise pod deployment targets…`) varsa tekrar eklenmez. Xcode komut satırında `IPHONEOS_DEPLOYMENT_TARGET=15.0` vermek artık gerekmez. `pod install` elle çalıştırılırsa da aynı Podfile kullanıldığı için etkisi sürer.
5. Xcode'da **`Unity-iPhone.xcworkspace`** açılır (`.xcodeproj` değil; Firebase pod'ları workspace'te).
6. `Unity-iPhone` hedefi > Signing & Capabilities: Team (`BJ24XW4P9M`, Player Settings'ten gelir; değilse seç), "Automatically manage signing" açık, Bundle Identifier `com.ethemsincar.logisticore`. İ7 Apple ile giriş açıldığında **+ Capability > Sign in with Apple** eklenir (İ7 bunu bir post-process betiğiyle otomatik yapabilir).
7. Hedef cihaz "Any iOS Device (arm64)" > `Product > Archive` > Organizer > **Distribute App** > App Store Connect > Upload.
8. Şifreleme sorusu: oyun yalnız HTTPS/Firebase kullanıyorsa her gönderimde sorulmaması için `Info.plist`'e `ITSAppUsesNonExemptEncryption = NO` eklenebilir (bkz. sahibin listesi, "İhracat uyumu"). Unity bunu kendisi eklemez; Xcode'da elle veya post-process ile eklenir.
9. TestFlight'ta build "Processing" bittikten sonra iç test grubuna açılır.

## 8. Build öncesi kontrol listesi

- [ ] Sürüm `2.0.0`, Android versionCode ve iOS Build canlıdan büyük (bölüm 5)
- [ ] `ClientEnvironment` canlı ayarı sahibiyle yapıldı, LIVE_HOLD kararı verildi (İ9, `docs/release/canli-ortam.md`; **LogistiCore → Backend → Show Active Environment** ile kontrol). Bu belge canlı bağlantı açmaz
- [ ] Firebase config dosyaları yerelde, `git status` temiz
- [ ] `AnalyticsUpload.Enabled` kapalı (27 Aralık kararı); `StorePurchases`, `CrashReports` ve `RewardedAds` canlı geçiş kararına göre ayarlandı
- [ ] Unity logosu kapalı (Personal uygunluğu teyitli)
- [ ] Target Device kararı verildi
- [ ] Development Build kapalı
- [ ] Gerçek cihazda açılış, giriş (İ7), bir teslimat, hesap silme denendi
