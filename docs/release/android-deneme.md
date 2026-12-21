# Android deneme build'i (arkadaş için kısa not)

22 Aralık. Android testini sahibin arkadaşı yapıyor. Bu not, yerel bir debug build alıp emülatöre bağlı denemek içindir. Play'e yükleme, gerçek keystore ve canlı proje bu notun dışındadır.

## Hazır APK

- Sahibin makinesinde `e7704ab` ile, bu nottaki düzeltmeler uygulanarak alınan debug build'ler (git dışı, yerel): `LogistiCore-build-android/Builds/Trial/LogistiCore-debug.apk` (90 MB) ve `LogistiCore-debug.aab` (82 MB).
- Özellikleri: Development build, Android debug anahtarıyla imzalı (`CN=Android Debug`), `com.ethemsincar.logisticore` 2.0.0 (200), ARM64, IL2CPP.
- Bu APK `messagingSenderId` alanından (`fc953f8`) önce alındı. Kendi build'ini almak daha doğru.

## Kendi build'ini almak

1. `integration/v2-isler` dalını al. Unity 6000.3.23f1'de Android Build Support, SDK/NDK ve OpenJDK kurulu olmalı. Platformu Android'e geçir; ilk geçiş tüm varlıkları yeniden içe aktarır.
2. `Assets > External Dependency Manager > Android Resolver > Force Resolve`.
   - Firebase AAR'larını `Assets/GeneratedLocalRepo/` altına kopyalar. Bu klasör git dışıdır ve her Resolve'da yeniden üretilir; build'den önce Resolve şarttır.
   - Gradle şablonları (`Assets/Plugins/Android/mainTemplate.gradle`, `settingsTemplate.gradle`, `gradleTemplate.properties`), Firebase Messaging aktivitesi ve manifesti repodadır. Resolve bunları değiştirirse farkı commit etmeden önce sahibe sor.
3. Build Settings: Development Build açık, Custom Keystore kapalı. Unity debug anahtarıyla imzalar. Keystore ve şifre repoya asla girmez.
4. Build → APK. AAB istersen "Build App Bundle" seçeneğini aç.

## Bilinen Kotlin/Gradle notları (çözüldü)

- **Kotlin:** Google girişi eklentisinin `.androidlib`'i Kotlin'dir ve `build.gradle`'ı `kotlin {}` bloğunu kullanır. Unity 6000.3 Gradle özelliklerine `android.builtInKotlin=false` yazar ve şu hata alınır: "Could not find method kotlin()". Bunun ardından "does not specify compileSdk" hatası da gelir. Çözüm: `gradleTemplate.properties` içinde `**ADDITIONAL_PROPERTIES**` satırından sonra `android.builtInKotlin=true` (AGP 9.0.0, Gradle 9.1.0).
- **Manifest:** eklentinin `AndroidManifest.xml`'inde lisans yorumu XML bildiriminden önceydi ve şu hatayı veriyordu: "Unexpected XML declaration". Bildirim ilk satıra alındı.
- **IL2CPP:** yalnız iOS'ta bulunan giriş çağrıları (`LCAppleSignIn*`, `_IOSGoogleSignIn_*`) Android'de "undefined symbol" veriyordu. Artık `#if UNITY_IOS && !UNITY_EDITOR` içinde.
- **Giriş aktivitesi:** Firebase Messaging'in `MessagingUnityPlayerActivity`'si `UnityPlayerGameActivity`'den türer. Proje GameActivity kullanır; ikisi uyumludur.

## Emülatöre bağlanmak

- **Yerel ayar dosyası:** `LocalClientEnvironment.asset` git dışıdır; `LogistiCore/Backend/Ensure Local Emulator Environment` menüsüyle oluşturulur. Android SDK biçimi denetler; bu yüzden **uydurma ama biçimi geçerli** değerler gerekir:
  - `appId`: `1:000000000000:android:0000000000000000`
  - `apiKey`: `AIza` ve ardından 35 karakter
  - `messagingSenderId`: `000000000000`

  Ayrıntı: `canli-ortam.md`. Gerçek kimlik girilmez.
- **Adres:** istemci yalnız `127.0.0.1` adresine bağlanır (güvenlik kuralı). Telefonda ya da Android emülatöründe `127.0.0.1` cihazın kendisidir. Bilgisayardaki emülatöre yönlendirmek için:
  `adb reverse tcp:5001 tcp:5001 && adb reverse tcp:8080 tcp:8080 && adb reverse tcp:9099 tcp:9099`
- **Açık soru (doğrulanmadı):** Android 9+ şifresiz HTTP trafiğini varsayılan olarak engeller. Functions ve Auth emülatörü `http://127.0.0.1` kullanır; APK'da `usesCleartextTraffic` ya da ağ güvenliği yapılandırması yok. Bağlantı "Cleartext HTTP traffic not permitted" ile düşerse sahibe bildir. Yalnız debug için `127.0.0.1`'e izin veren bir yapılandırma eklenmesi gerekecek.
- **Kontrol listesi:** uygulama açılıyor mu, Hoş geldin ekranı geliyor mu, misafirle sıra giriş/misafir → merkez seçimi → rehber mi ve harita açılıyor mu. Google düğmesi `google-services.json` olmadan gizli kalır; bu beklenen davranıştır.
- **Günlük:** `adb logcat -s Unity` (`[LogistiCore]` satırları). Token, UID ya da şifre içeren bir satır görürsen paylaşma, sahibe bildir.
