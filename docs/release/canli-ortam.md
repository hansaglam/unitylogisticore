# İstemci ortamı ve canlı geçiş anahtarları (İ9)

21 Aralık 2026. Dal: `feat/i9-ortam-livehold`. Bu belge canlı bağlantı açmaz; anahtarların hepsi repoda kapalıdır.

## Ortam tek yerden seçilir

İstemcinin hangi Firebase'e bağlanacağını **tek alan** belirler: `ClientEnvironmentSettings.environment`.

| Değer | Ne olur |
|---|---|
| `Unconfigured` (repodaki değer) | Bağlantı açılmaz, oyun çevrimdışı/demo çalışır |
| `LocalEmulator` | Yalnız `demo-logisticore-local` projesi, `127.0.0.1` (loopback), Auth 9099, Firestore 8080, Functions `http://127.0.0.1:5001`, `us-central1`. Başka proje veya ağ adresi reddedilir |
| `Development` | Eski geliştirme yolu; değişmedi. Canlı okuma ve komut açmaz |
| `Production` | Aşağıdaki iki şart birlikte sağlanmadıkça **reddedilir** |

Production'ın açılması için iki şart:
1. Repoda commit'li anahtar `ClientLaunchSwitches.ProductionApproved` (`Assets/Game/Backend/ClientLaunchSwitches.cs`) `true` olmalı. 30 Aralık'ta sahibin onayıyla açıldı. Yerel (gitignore'lu) bir asset bu anahtarı açamaz.
2. Production profili eksiksiz olmalı: proje kimliği, iOS app id, iOS API key, Android app id, Android API key. Hiçbiri boş olamaz ve proje kimliği `demo-` ile başlayamaz. Eksik profil hiçbir zaman kullanılmaz ve başka bir ortama düşülmez.

## Her değer nereden gelir

| Değer | Nereden | Repoda |
|---|---|---|
| `environment` | `LocalClientEnvironment.asset` (yoksa `ClientEnvironment.asset`) | Commit'li asset'te `Unconfigured` (0) |
| Emülatör değerleri (proje, app id, key, host, portlar, Functions adresi/bölgesi) | `LogistiCore/Backend/Ensure Local Emulator Environment` menüsünün ürettiği `LocalClientEnvironment.asset` | Boş |
| Production profili: proje kimliği | Sahibin kararı (21 Aralık): `logisticore-53ab4`; yalnız yerel `LocalClientEnvironment.asset`'e girilir | Boş (repoya yazılmaz) |
| Production profili: iOS app id / API key | `GoogleService-Info.plist` içindeki `GOOGLE_APP_ID` / `API_KEY` | Boş |
| Production profili: Android app id / API key | `google-services.json` içindeki `mobilesdk_app_id` / `api_key.current_key` | Boş |
| `messagingSenderId` (isteğe bağlı, her ortamda) | Canlıda projenin GCM gönderen kimliği = proje numarası: `GoogleService-Info.plist` içindeki `GCM_SENDER_ID` (`google-services.json` içinde `project_info.project_number`, Firebase Console > Project settings > Cloud Messaging > Sender ID); yalnız yerel `LocalClientEnvironment.asset`'e girilir | Boş (repoya yazılmaz) |
| Functions bölgesi | Koddaki sözleşme sabiti `ClientProtocol.LiveFunctionsRegion` (`europe-west1`) | Sabit (1 Ocak 2027, sahip); emülatör `ClientProtocol.FunctionsRegion` (`us-central1`) |
| `ProductionApproved` | `ClientLaunchSwitches.cs` (commit'li sabit) | `true` (30 Aralık) |

- `Assets/Game/Backend/Resources/LocalClientEnvironment.asset` gitignore'ludur ve varsa her zaman kazanır. Production profili yalnız sürüm build'ini alan makinede, bu dosyanın Inspector'ında doldurulur.
- **Telefon player'ında emülatör (iOS simülatör/cihaz, Android).** `Ensure Local Emulator Environment` menüsünün yazdığı `local-app` / `fake-api-key` editörde yeterlidir, ama Firebase'in iOS ve Android SDK'ları değerlerin biçimini denetler. Biçim tutmazsa uygulama Firebase'i hiç kurmaz ve Demo'da kalır (6154137 iOS simülatör denemesi). Player build'i alınacaksa yerel `LocalClientEnvironment.asset`'e biçimi geçerli **uydurma** değerler girilir: `appId` iOS için `1:000000000000:ios:0000000000000000`, Android için `1:000000000000:android:0000000000000000`; `apiKey` `AIza` ve ardından 35 karakter (toplam 39, ör. `AIza` + 35 × `0`). Bunlar gerçek kimlik değildir ve yalnız yerel dosyaya girilir; koddaki ve testlerdeki uydurma değerler değişmedi. iOS'ta Firebase Messaging varsayılan uygulama kurulurken kendiliğinden yapılandırılır ve gönderen kimliği boşsa uygulamayı yerel bir istisnayla kapatır (`GCMSenderID must not be nil or empty`; 2b34d8b'deki `Available` kapısı bunu önleyemez, 22 Aralık simülatör denemesinde doğrulandı). Bu yüzden iOS player'ı için yerel dosyaya `messagingSenderId: 000000000000` (uydurma) da girilir; bununla uygulama açıldı ve Hoş geldin ekranı geldi. Canlıda gerçek gönderen kimliği (proje numarası) zorunludur.
  - Not (FirebaseMessaging 12.19.0 kaynağı, `FIRMessaging.m`): Messaging iOS'ta `FIRInstantiationTimingEagerInDefaultApp` ile kayıtlıdır. Varsayılan Firebase uygulaması kurulduğu anda Messaging de kurulur ve gönderen kimliği yoksa aynı istisnayı atar. Oyunun Messaging çağrıları artık gönderen kimliği olmadan hiç yapılmaz (`FirebaseNotificationPlatform.AvailableFor`). Biçimi geçerli değerlerle kurulan bir iOS emülatör build'i yine "GCMSenderID must not be nil or empty" ile kapanırsa, yerel `messagingSenderId` alanına da uydurma bir sayı girilmelidir (ör. `000000000000`). O durumda bildirimler emülatörde başlatılmaya çalışılır, ama uydurma gönderen kimliğiyle hiçbir bildirim gelmez.
- `Assets/Game/Backend/Resources/ClientEnvironment.asset` commit'lidir, `Unconfigured` ve tüm değerleri boştur. Testler bunu dosya metninden denetler (`ClientEnvironmentLaunchTests`).
- `messagingSenderId` boşsa Firebase uygulaması gönderen kimliği olmadan kurulur ve bildirimler (Firebase Cloud Messaging) hiç başlatılmaz: izin sorulmaz, konuya abone olunmaz (`FirebaseNotificationPlatform.AvailableFor`). Doluysa `AppOptions.MessageSenderId` olarak verilir. Emülatör ayarlarında yoktur; emülatörde bildirim yoktur. Sebep (6154137 iOS simülatör denemesi): iOS SDK'sı gönderen kimliği olmadan Messaging kurulduğunda "GCMSenderID must not be nil or empty" ile uygulamayı kapatır; bu yerel (native) bir istisnadır, C# yakalayamaz.
- Build anında dosyadan doldurma (ör. CI'nın ortam değişkenleri) bu işte yapılmadı; şimdilik tek kaynak yerel asset'tir.

## Etkin ortamı görmek

Unity menüsü **LogistiCore → Backend → Show Active Environment** salt okunurdur, hiçbir şeyi değiştirmez. Console'a şunları yazar: hangi asset'in kullanıldığı (yerel/commit'li/yok), ortam, bağlantı kararı, neden reddedileceği (anahtar kapalı, profil eksik, emülatör değerleri hatalı), `ProductionApproved` durumu ve her değerin **dolu/boş** olduğu. Değerlerin kendisini (proje kimliği, app id, key, host) asla yazmaz.

## LIVE_HOLD: canlı komutlar

Oyun komutları (sözleşme kabul, teslimat başlat, ödül, tesis, günlük görev, hesap silme) `CallAsync`'ten önce tek kontrolden geçer: `ClientCommandAuthorization.AllowsDispatch`. Kontrol yalnız şunların hepsi doğruysa açılır:

- ayardaki `environment` Production ve Production profili eksiksiz,
- bağlantı durumu Production / `ConnectToProduction` / Ready (bu da `ProductionApproved` ister),
- Firebase uygulaması hazır,
- commit'li anahtar `ClientLaunchSwitches.LiveCommands` açık.

`LiveCommands` 30 Aralık'ta açıldı. Öteki şartlardan biri eksikse (repodaki boş ayar dahil) canlı komut yine `LIVE_HOLD` ile düşer. LocalEmulator, Development ve Unconfigured'da komutlar anahtardan bağımsız kapalı kalır (önceki davranış). İki anahtar artık okumaları ve komutları birlikte açar: Production'da canlı okumalar (`ClientReadAuthorization.AllowsLiveReads`) komutlarla aynı koşulu (`ClientLiveLaunchGate`) kullanır (sahibin 21 Aralık kararı (a)).

## Öteki anahtarlar (27 Aralık)

Hepsi `ClientLaunchSwitches.cs` içinde, repoda kapalı. Her biri canlı ortamla **birlikte** çalışır: `ProductionApproved` kapalıyken açılsa da bir şey yapmaz.

| Anahtar | Açılınca | Açmadan önce |
|---|---|---|
| `StorePurchases` | Mağaza gerçek App Store / Google Play fiyatlarını gösterir ve ödeme alır (`UnityStoreFront`, Unity IAP 5.3.1). Kapalıyken satış düğmeleri kapalı kalır | Altı ürün iki mağazada da kayıtlı, sunucu `--apple-store --google-store` ile yüklü, test hesabıyla deneme bitmiş |
| `CrashReports` | Oyun çökünce Firebase Crashlytics'e teknik rapor gider (`CrashReports.cs`). Kapalıyken hiçbir şey toplanmaz; `AndroidManifest.xml` ve `Info.plist` de varsayılanı kapalı tutar | Yeni gizlilik metni yayında, mağaza formlarında "Diagnostics / Crash logs" işaretli |
| `RewardedAds` (29 Aralık) | Üç reklam düğmesi görünür ve AdMob'dan reklam istenir (`AdMobFront.cs`). Kapalıyken reklam kütüphanesi hiç başlatılmaz, `getMyAdRewards` okunmaz | Sunucu `--rewarded-ads` ile yüklü, AdMob'da Avrupa mesajı yayımlanmış, `LocalAdMob.json` dolu, formlar ve gizlilik metni reklamı yazıyor ([sahibin listesi](sahibin-yapacaklari.md) bölüm 8) |

**Çökme raporunun okunur olması için** (her mağaza build'inde):

- **iPhone:** Xcode projesine "Crashlytics Run Script" adımı kendiliğinden eklenir (`IosCrashSymbols.cs`) ve sembolleri yükler. `GoogleService-Info.plist` Xcode projesinin yanında olmalı; yoksa build durmaz, yalnız uyarı verir ve raporlar satır numarası göstermez.
- **Android:** Unity'nin ürettiği sembol dosyası elle yüklenir. `<ANDROID_APP_ID>`, `google-services.json` içindeki `mobilesdk_app_id` değeridir ([Firebase](https://firebase.google.com/docs/crashlytics/unity/get-deobfuscated-reports)):

```powershell
npx firebase crashlytics:symbols:upload --app=<ANDROID_APP_ID> <symbols.zip yolu>
```

## Canlı geçişte (sahiple birlikte)

1. **LogistiCore → Backend → Connect To Live Server** (31 Aralık) bu adımı iki Firebase dosyasından kendisi yapar ([ic-test](ic-test.md) bölüm 4); kapatmak için **Disconnect From Live Server**. Elle yapılacaksa `LocalClientEnvironment.asset`: `environment = Production`, Production profilini doldur ve `messagingSenderId` alanına projenin GCM gönderen kimliğini (proje numarası, `GoogleService-Info.plist` > `GCM_SENDER_ID`) gir; boş kalırsa canlıda bildirim olmaz. Menüyle kontrol et: "Production profile ... complete yes".
2. `ProductionApproved` ve `LiveCommands` 30 Aralık'ta açıldı (`Assets/Game/Backend/ClientLaunchSwitches.cs`), sunucudaki `LIVE_LAUNCH_APPROVED` ile birlikte. Satış, çökme raporu ve reklam (`StorePurchases`, `CrashReports`, `RewardedAds`) hazır olunca, sahibin onayıyla ayrı bir commit'te açılır.

## Açık kararlar (canlıdan önce)

- Canlı Functions bölgesi: `ClientProtocol.LiveFunctionsRegion`, `europe-west1` (1 Ocak 2027).
- Profil değerlerinin build anında bir dosyadan/CI'dan gelmesi istenirse ayrı iş.
