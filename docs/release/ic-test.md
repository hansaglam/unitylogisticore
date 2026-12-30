# İç test (canlı sunucuyla, yalnız tanıdık kişiler)

30 Aralık 2026. Amaç: v2.0'ı gerçek sunucuya bağlayıp mağazaların kapalı testinden kendi telefonlarımıza kurmak. **Mağazadaki eski oyun bu sırada çalışmaya devam eder.** Komutları sahip, kendi Firebase oturumuyla çalıştırır.

## 1. İlk turda ne açık, ne kapalı

| Açık | Kapalı |
|---|---|
| Misafir, Google ve Apple ile giriş | Satın alma (`StorePurchases`) |
| Şirket kurma, merkez seçimi, işler, teslimat, Tesis, Filo, ödüller | Reklam (`RewardedAds`) |
| LGC ile şehir açma, yol olayları ve yol anları | Çökme raporu (`CrashReports`), kullanım ölçümü |
| Tır varış bildirimi | Yeni Firestore kuralları (bölüm 2) |

Satın alma ve reklam ikinci turda açılır: ikisi de mağaza ve AdMob tarafında hazırlık ister, ilk turu bekletmesin.

Üç kilit **30 Aralık'ta sahibin onayıyla açıldı**: `LIVE_LAUNCH_APPROVED` (sunucu), `ProductionApproved` ve `LiveCommands` (oyun). Kod kendi başına hiçbir yere bağlanmaz: sunucuyu siz yüklersiniz, oyunun canlı ayarı (bölüm 4) repoya girmez. O ayar girilmiş bir sürümü kuran herkes gerçek sunucuda gerçek kayıt oluşturur.

## 2. Eski oyuna etkisi

30 Aralık'ta eski oyunun bu bilgisayardaki koduna bakıldı (son kayıt 15 Ekim 2026; canlı projeye bağlanılmadı):

- **Fonksiyonlar:** eskinin 70, bizim 49 adımımız var, aynı adı taşıyan yok. Bizimki ayrı bir grupta (`game-v2`) yüklenir.
- **Kayıtlar:** yeni oyun kendi alanlarına (`v2...`) yazar. Eski oyunun kaydından yalnız "var mı" diye bakar (Kurucu ödülü).
- **Kurallar:** yeni oyun veritabanına doğrudan bağlanmaz, bu yüzden iç testte **yeni kurallar yüklenmez**. Yüklenirse eski oyun o an çalışmaz. Eski kurallar, listesinde olmayan her alanı zaten kapatıyor.

Dikkat:

- **Eski oyundaki asıl hesabınızla "Hesabı sil"i denemeyin.** O hesabın eski oyundaki kaydı da silinir. Silmeyi misafir ya da deneme hesabıyla deneyin.
- Yayın günü yeni kurallar, gerçek oyuncu gelmeden yüklenir ([firestore-ve-hosting](firestore-ve-hosting.md)).

## 3. Sunucu

Önce Firebase Console → Authentication → Sign-in method: **Anonymous**, **Google** ve **Apple** açık. Firestore → Rules sekmesindeki bugünkü kuralları bir dosyaya kopyalayın. Kurallar arasında `match /{document=**}` altında yazma izni görürseniz durun ve haber verin.

Komutlar `backend` klasöründe. `<PROJE>` canlı proje kimliğidir (`logisticore-53ab4`, [canli-gecis-kontrol-listesi](canli-gecis-kontrol-listesi.md)).

```powershell
npx firebase login
```

```powershell
npx firebase functions:list --project <PROJE>
```

Listede `getMyCompanyState` ya da `createCompany` gibi bizim adlarımızdan biri varsa durun.

```powershell
npm run build:live -- --project <PROJE> --founder-cutoff 2027-03-01T00:00+03:00
```

Çıktıda **49 callable** ve "nothing (both stores closed)" yazmalı. `--founder-cutoff` Kurucu ödülünün bitişidir: **28 Şubat 2027 günü dahil** (sahip, 30 Aralık; mağaza onayı gecikirse diye yayın gününden geniş tutuldu). Çıktıda dünya saatiyle `2027-02-28T21:00:00.000Z` görünür, Türkiye'de 28 Şubat gece yarısıdır. Sunucu bunu bir kez yazar. Tarih değişirse Firestore'da `v2WorldConfig/founder_reward` belgesindeki `cutoffAt` elle düzeltilir.

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2 --dry-run
```

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2
```

- `--only functions:game-v2` **her zaman** yazılır. Onsuz komut kuralları da yükler ve eski oyunu durdurur.
- "Şu fonksiyonlar silinsin mi" diye sorarsa **hayır**.

## 4. Oyunun canlı ayarı (sürümü alan bilgisayarda)

1. `google-services.json` ve `GoogleService-Info.plist` → `Assets/Firebase/`. Git'e girmez.
2. **LogistiCore → Backend → Ensure Local Emulator Environment**, sonra oluşan `Assets/Game/Backend/Resources/LocalClientEnvironment.asset` dosyasında:

| Alan | Değer |
|---|---|
| Environment | `Production` |
| Production → Project Id | canlı proje kimliği |
| Production → Android App Id / Api Key | `google-services.json`: `mobilesdk_app_id` / `current_key` (**paket adı `com.ethemsincar.logisticore` olan bölümden**; dosyada eski bir deneme uygulaması da var) |
| Production → iOS App Id / Api Key | `GoogleService-Info.plist`: `GOOGLE_APP_ID` / `API_KEY` |
| Messaging Sender Id | `GoogleService-Info.plist`: `GCM_SENDER_ID` |

3. **LogistiCore → Backend → Show Active Environment**: "complete yes" yazmalı.

Bu dosya dururken editörde Play'e basmak da canlı sunucuya bağlanır. Sürümü aldıktan sonra Environment'ı `Unconfigured` yapın.

## 5. Android

İmza anahtarı bulundu: `logisticore-upload.keystore` bu bilgisayarda, eski projenin `android/app` klasöründe ve bir yedekte (iki kopya aynı). Yanındaki not, parmak izinin sonunu `039f78` diye yazıyor; Firebase'deki kayıtla aynı. Kesin kontrol, şifreyi kendiniz yazarak:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.23f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -list -v -keystore "$HOME\LogistiCore\android\app\logisticore-upload.keystore" -alias logisticore-upload
```

1. File → Build Profiles → Android → **Switch Platform**.
2. Assets → External Dependency Manager → Android Resolver → **Force Resolve**.
3. Player Settings → Publishing Settings → **Custom Keystore**: dosya, alias `logisticore-upload`, iki şifre. Şifreyi yalnız Unity'ye yazın.
4. **Build App Bundle** açık, **Development Build** kapalı → `Builds/Android/LogistiCore-2.0.0-200.aab`.
5. Play Console → Test and release → Testing → **Internal testing** → yeni sürüm → AAB'yi yükleyin → test kullanıcılarının e-postaları → bağlantıyı telefonda açın.
6. Play Console → App integrity → **App signing key** SHA-1'inin sonu `64a51f`, `f4e9bf` ya da `d313d4` olmalı. Değilse Google girişi Play'den kurulan oyunda çalışmaz.

Mağazadaki eski oyunu kullanan telefonda yeni sürüm **güncelleme** olarak gelir. Her yeni yüklemede sürüm kodu bir artar (201, 202…).

## 6. iPhone (Mac'te)

1. Bölüm 4 Mac'te de yapılır.
2. **Uygulama simgesi oyunda** (30 Aralık). Simgesiz sürümü Apple yüklemede geri çevirir; bütün alanlar dolu.
3. [build-ve-yayin](build-ve-yayin.md) bölüm 7. Reklam eklentisi yeni olduğu için ilk iPhone derlemesi budur; hata çıkarsa Xcode'un yazdığı ilk kırmızı satır yeter.
4. App Store Connect → TestFlight → **iç test grubu**. Herkese açık bağlantı açılmaz.

## 7. Deneme

Sırayla: misafir girişi → şirket adı → merkez → ilk iş → ödül → Tesis → bir yol anı → oyunu kapatıp açma → Google / Apple ile bağlama → misafir hesapla hesap silme. Tam liste: [telefon-deneme-listesi](../test/telefon-deneme-listesi.md) (5 ve 5a ikinci turda).

Sorun olursa Google Cloud Console → Logging; hangi kaydın ne demek olduğu [canli-kurulum](canli-kurulum.md) "Yükledikten sonra bakılacaklar".

## 8. Vazgeçmek gerekirse

Play'de iç test sürümünü durdurun, TestFlight'ta build'i kapatın. Sunucudaki yeni fonksiyonlar kendi başına bir şey yapmaz ve eski oyunu etkilemez.
