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

- **Fonksiyonlar:** eskinin 70 işlevi var, bizimkilerle aynı adı taşıyan yok (31 Aralık'tan beri bizimki tek: `game`). Bizimki ayrı bir grupta (`game-v2`) yüklenir.
- **Kayıtlar:** yeni oyun kendi alanlarına (`v2...`) yazar. Eski oyunun kaydından yalnız "var mı" diye bakar (Kurucu ödülü).
- **Kurallar:** yeni oyun veritabanına doğrudan bağlanmaz, bu yüzden iç testte **yeni kurallar yüklenmez**. Yüklenirse eski oyun o an çalışmaz. Eski kurallar, listesinde olmayan her alanı zaten kapatıyor.

Dikkat:

- **Eski oyundaki asıl hesabınızla "Hesabı sil"i denemeyin.** O hesabın eski oyundaki kaydı da silinir. Silmeyi misafir ya da deneme hesabıyla deneyin.
- Yayın günü yeni kurallar, gerçek oyuncu gelmeden yüklenir ([firestore-ve-hosting](firestore-ve-hosting.md)).

## 3. Sunucu

**31 Aralık: sahip yükledi, 49 fonksiyon kuruldu ("Deploy complete!").** Canlıdaki eski kurallara bakıldı: listede olmayan her yer kapalı, oldukları gibi kaldı. Aşağısı yeniden yükleme içindir.

Proje **Blaze** planında olmalı (Firebase Console, sol altta); değilse yükleme "could not be upgraded" diye durur ve `--dry-run` bunu göstermez.

Önce Firebase Console → Authentication → Sign-in method: **Anonymous**, **Google** ve **Apple** açık. Firestore → Rules sekmesindeki bugünkü kuralları bir dosyaya kopyalayın. Kurallar arasında `match /{document=**}` altında yazma izni görürseniz durun ve haber verin.

Komutlar `backend` klasöründe. `<PROJE>` canlı proje kimliğidir (`logisticore-53ab4`, [canli-gecis-kontrol-listesi](canli-gecis-kontrol-listesi.md)).

```powershell
npx firebase login
```

```powershell
npx firebase functions:list --project <PROJE>
```

İlk yüklemeden kalan 49 işlev burada görünür (31 Aralık).

```powershell
npm run build:live -- --project <PROJE> --founder-cutoff 2027-03-01T00:00+03:00
```

Çıktıda **`functions  game`**, **`calls  52`** ve "nothing (both stores closed)" yazmalı. `--founder-cutoff` Kurucu ödülünün bitişidir: **28 Şubat 2027 günü dahil** (sahip, 30 Aralık; mağaza onayı gecikirse diye yayın gününden geniş tutuldu). Çıktıda dünya saatiyle `2027-02-28T21:00:00.000Z` görünür, Türkiye'de 28 Şubat gece yarısıdır. Sunucu bunu bir kez yazar. Tarih değişirse Firestore'da `v2WorldConfig/founder_reward` belgesindeki `cutoffAt` elle düzeltilir.

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2 --dry-run
```

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2
```

- `--only functions:game-v2` **her zaman** yazılır. Onsuz komut kuralları da yükler ve eski oyunu durdurur.
- "Would you like to proceed with deletion?" diye sorarsa **N**. Yükleme devam eder.
- "How many days do you want to keep container images…" diye sorarsa **Enter** (1 gün). Eski sunucu kopyalarının depoda birikip küçük bir ücret çıkarmasını önler.

**İkinci iç test (Android 201, iPhone 3; 2 Ocak 2027).** Sıra önemli:

1. Sahip sunucuyu yukarıdaki `build:live` ve `deploy` komutlarıyla yükler; silme sorusuna **N**. `calls  52` yazmalı: iki yeni çağrı var (`renameCompany`, `claimTeamGift`).
2. Sonra Android 201 ve iPhone 3 alınır. Yeni oyun eski sunucuyla açılır, ama ad değiştirme ve hediye tır çalışmaz.
3. Eski sürümle oynayan oynamaya devam eder. Tek fark: 2. seviyeyi geçmiş şirkette Mağaza yeni tır satmaz, çünkü hediye tır yeni sürümde onu bekler.

**Sunucunun Avrupa'ya taşınması (1 Ocak 2027, sahip: "Evet, hazırla").** Canlı veritabanı `eur3`'te (Avrupa), sunucu Amerika'daydı. Sıra önemli:

1. **(Yapıldı, 1 Ocak 2027.)** Sahip yukarıdaki `build:live` ve `deploy` komutlarını bir kez daha çalıştırır; silme sorusuna **N**. `game(europe-west1)` kurulur. Amerika'daki `game` ve eski 49 işlev yerinde kalır, oyunun bugünkü hâli çalışmaya devam eder. Şirketler ve kayıtlar veritabanında olduğu için yerinden oynamaz.
2. **(Yapıldı, 1 Ocak 2027.)** Oyunun Avrupa'ya bağlanan hâli ana projeye alınır ve editörde denenir. Sahibin denemesi: şirket geldi, hata yok; `getMyStart` 3.415 ms (Amerika'daki sunucuda yüklemeden sonraki ilk açılış 24.176 ms'ydi; ikisi de tek ölçüm). Yeni hâl yüklenmemiş sunucuyla çalışmaz, o yüzden önce sunucu.
3. İki bilgisayar da yeni hâle geçer, **sonra** ilk Android ve iPhone sürümü alınır: bölge oyunun içine yazılır.

**49 işlevden tek işleve geçiş (31 Aralık, sahip: "Evet, çevir").** Sıra önemli; 1 Ocak'ta ilk adım bitti, oyunun yeni hâli kodda, sırada editörde deneme var:

1. **(Yapıldı, 1 Ocak.)** Sunucu yukarıdaki komutlarla yüklenir, silme sorusuna **N** denir. Eski 49 işlev yerinde kalır, oyunun bugünkü hâli çalışmaya devam eder.
2. Oyunun yeni hâli (bütün çağrılar `game`'e; 1 Ocak'ta koda alındı) çekilir ve editörde denenir. Yeni oyun yüklenmemiş sunucuyla çalışmaz, o yüzden önce sunucu.
3. Herkes (iki bilgisayar, telefonlar) yeni hâle geçince aynı yükleme komutu bir kez daha çalıştırılır; silinecekler listesinde yalnız bizim 49 adımız ve Amerika'daki `game(us-central1)` olduğuna bakılıp bu kez **y** denir. Dursalar da ücretleri yoktur.

## 4. Oyunun canlı ayarı (sürümü alan bilgisayarda)

1. `google-services.json` ve `GoogleService-Info.plist` → `Assets/Firebase/`. Git'e girmez.
2. Unity'de **LogistiCore → Backend → Connect To Live Server**. Değerleri iki dosyadan kendisi bulur (Android dosyasındaki eski deneme uygulamasını değil, `com.ethemsincar.logisticore`'u alır), proje kimliğini gösterip sorar, onaylayınca `Assets/Game/Backend/Resources/LocalClientEnvironment.asset`'e yazar (Git'e girmez). Dosya eksik, çift ya da başka bir projeninse hiçbir şey yazmaz ve nedenini söyler.
3. Console'da "Decision: ConnectToProduction" ve "complete yes" yazmalı (**Show Active Environment** aynı yazıyı yeniden gösterir).

Bu ayar açıkken editörde Play'e basmak da canlı sunucuya bağlanır ve gerçek kayıt oluşturur. İşiniz bitince **LogistiCore → Backend → Disconnect From Live Server**. Elle girmek isterseniz alanların listesi [canli-ortam](canli-ortam.md)'da.

**Sürüm almadan önce editörde deneyin:** `Assets/Game/Scenes/Opening.unity` → Play → misafir girişi → şirket adı → merkez → ilk iş. Sunucuyla ilgili bir sorun varsa burada, Android sürümünü beklemeden görünür.

İlk açılış yavaştır: 31 Aralık'taki ilk denemede şirketin kurulması yaklaşık bir dakika sürdü (sunucunun her parçası ilk çağrıda ayrı ayrı uyanıyordu: 15,8 + 10,8 + 2,7 + 1,1 sn). Beklerken "Şirketin hazırlanıyor" kartı neyin hazırlandığını yazar. Tek işleve geçince yalnız bir uyanma kalır, oyun onu açılış filmi sırasında başlatır ve ilk dört okumayı tek çağrıda alır. Bilgisayarda ölçülen: 6 sn yerine 1,4–1,8 sn, sunucu uyanıksa 0,2 sn'nin altı; canlıdaki süre Console'daki "[Setup] … answered in … ms" satırında (`getMyStart answered in … ms`) görünür. Misafir girişinden sonra şirket adı, addan sonra merkez seçimi kendiliğinden gelir; o sırada Unity penceresinden ayrılmayın, pencere arkadayken oyun durur. Play'i yarıda keserseniz kayıt kaybolmaz, sonraki Play kaldığı adımdan sürer.

## 5. Android

İmza anahtarı bulundu: `logisticore-upload.keystore` bu bilgisayarda, eski projenin `android/app` klasöründe ve bir yedekte (iki kopya aynı). Yanındaki not, parmak izinin sonunu `039f78` diye yazıyor; Firebase'deki kayıtla aynı. Kesin kontrol, şifreyi kendiniz yazarak:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.23f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -list -v -keystore "$HOME\LogistiCore\android\app\logisticore-upload.keystore" -alias logisticore-upload
```

1. File → Build Profiles → Android → **Switch Platform**.
2. Assets → External Dependency Manager → Android Resolver → **Force Resolve**.
3. Player Settings → Publishing Settings → **Custom Keystore**: dosya, alias `logisticore-upload`, iki şifre. Şifreyi yalnız Unity'ye yazın.
4. **Build App Bundle** açık, **Development Build** kapalı, **Debug Symbols = Public** → `Builds/Android/LogistiCore-2.0.0-<kod>.aab`.
5. Play Console → Test and release → Testing → **Internal testing** → yeni sürüm → AAB'yi yükleyin → test kullanıcılarının e-postaları → bağlantıyı telefonda açın.
6. Play Console → App integrity → **App signing key** SHA-1'inin sonu `64a51f`, `f4e9bf` ya da `d313d4` olmalı. Değilse Google girişi Play'den kurulan oyunda çalışmaz.

Mağazadaki eski oyunu kullanan telefonda yeni sürüm **güncelleme** olarak gelir. Her yeni yüklemede sürüm kodu bir artar; **200 kullanıldı, sıradaki 201**.

**İlk sürüm (1 Ocak 2027):** sahip derledi (Android'e geçişten sonra 20 dk 38 sn, 106 MB) ve Play iç testinden telefonda oynuyor. Dosyada bakılanlar: imza `039f78`, hedef Android 16, 64 bit, 16 KB uyumlu, reklam kimliği izni yok, ölçüm ve çökme raporu kapalı. Öğrenilenler:

- Derlemeden önce öteki Unity projeleri kapatılır; 16 GB bellekte yer kalmıyor.
- "Advertising ID declaration" hatası: **Release without permission** seçilir. "Update declaration" iç testte değiştirilmez: beyan bütün uygulama içindir ve mağazadaki eski oyun reklam kimliği kullanıyor. Yeni oyun herkese açılırken "kullanmıyor" yapılır.
- "No longer supports … devices" uyarısı iç testi engellemez, yayından önce bakılacak ([kontrol listesi](canli-gecis-kontrol-listesi.md) 4.8).
- "Deobfuscation file" uyarısı bizi ilgilendirmez (kod karıştırma kapalı).
- Custom Keystore seçilince dosyanın yolu `ProjectSettings.asset`'e yazılır; bu dosya commit edilmez.

## 6. iPhone (Mac'te)

Uygulama simgesi, Apple ile giriş ve bildirim yetenekleri, en düşük iOS 15.0 ve sürüm (2.0.0, build 2) projede hazır. Simgesiz sürümü Apple geri çevirir; bütün alanlar dolu (30 Aralık).

1. `feature/ui-gorsel-cila` dalının son hâli çekilir. **Avrupa'daki sunucuya bağlanan hâl (`66d9f42`) ya da sonrası olmalı**; daha eskisi Amerika'daki sunucuya bağlanır ve bölge oyunun içine yazılır.
2. Bölüm 4 Mac'te de yapılır: iki Firebase dosyası `Assets/Firebase/`'e, sonra **Connect To Live Server**. Editörde bir kez Play'e basıp şirketin geldiğine bakılır.
3. File → Build Profiles → iOS → **Switch Platform** (ilk geçiş uzun sürer; Windows'ta Android'e geçiş ve ilk derleme böyleydi). Assets → External Dependency Manager → iOS Resolver → Settings: Podfile Generation açık, **Cocoapods Integration = Xcode Workspace**.
4. LogistiCore → Release → **Check Release Settings**: Mac'te yalnız Android keystore satırı MISSING olabilir.
5. App Store Connect → TestFlight: 2.0.0 için daha önce yüklenmiş build varsa Player Settings → iOS → **Build** ondan büyük yapılır. Yoksa 1 kalır.
6. **Development Build** kapalı, **Build** → yeni ve boş bir klasör: `Builds/iOS/LogistiCore-2.0.0-1`. Sonunda klasörde `Unity-iPhone.xcworkspace` olmalı; yoksa o klasörde `pod install`.
7. Xcode'da **`Unity-iPhone.xcworkspace`** (`.xcodeproj` değil) → Signing & Capabilities → Team `BJ24XW4P9M`, "Automatically manage signing" açık. "Sign in with Apple" ve "Push Notifications" listede görünmeli.
8. Hedef "Any iOS Device (arm64)" → Product → **Archive** → Distribute App → App Store Connect → Upload.
9. App Store Connect → TestFlight: "Processing" bitince şifreleme sorusu cevaplanır, build **iç test grubuna** eklenir. Herkese açık bağlantı açılmaz.

Reklam eklentisiyle ilk iPhone derlemesi budur; hata çıkarsa Xcode'un yazdığı **ilk** kırmızı satır yeter. Ayrıntı: [build-ve-yayin](build-ve-yayin.md) bölüm 7.

Her yeni yüklemede build bir artar; **1 ve 2 kullanıldı, sıradaki 3** (Player Settings → iOS → Build; projede hâlâ 2 yazıyor, yeni yüklemeden önce 3 yapılır).

**İlk sürüm (1 Ocak 2027):** sahip 2.0.0 (1)'i `6c944e3f`'ten Mac'te derledi ve TestFlight'a yükledi. Öğrenilenler:

- Yüklemeden önce Apple'ın güncellenen sözleşmesi kabul edildi; kabul edilmeden yükleme yapılamaz.
- "unity-plugin-library.framework dSYM eksik" uyarısı geldi, yüklemeyi engellemedi.
- Yüklemeden sonra **Disconnect From Live Server** çalıştırıldı; Mac canlıya bağlı kalmaz. `Assets/Firebase/` dosyaları yerinde durur, commit edilmez.
- **Apple ile giriş build 1'de çalışmadı:** Apple penceresi tamamlanıyor, sonra "Giriş yapılamadı". Sebep Firebase'in iPhone kitaplığında (FirebaseAuth 12.19.0): Apple erişim anahtarı vermez, kitaplık boş bir `access_token` gönderir, sunucu reddeder (firebase-cpp-sdk #1954, firebase-ios-sdk #17097). Build 2'de `LogistiCoreAppleSignIn.mm` o tek çağrıyı anahtarsız olana çevirir; paket yükseltilmedi. Emülatör bu hatayı göstermez, sonuç yalnız gerçek iPhone'da görülür. **Build 2 (`07b252c7`) 2 Ocak 2027'de TestFlight'a yüklendi ve Apple ile giriş gerçek iPhone'da çalıştı.** Giriş başarısız olursa Xcode kaydında `[Account] … failed, Firebase code N` satırı çıkar; yalnız hata numarası yazar.
- Mağazaya göndermeden önce App Store Connect → Business'ta AB "trader" beyanı verilir ([kontrol listesi](canli-gecis-kontrol-listesi.md) 2.8).

## 7. Deneme

Sırayla: misafir girişi → şirket adı → merkez → ilk iş → ödül → Tesis → bir yol anı → oyunu kapatıp açma → Google / Apple ile bağlama → misafir hesapla hesap silme. Tam liste: [telefon-deneme-listesi](../test/telefon-deneme-listesi.md) (5 ve 5a ikinci turda).

Sorun olursa Google Cloud Console → Logging; hangi kaydın ne demek olduğu [canli-kurulum](canli-kurulum.md) "Yükledikten sonra bakılacaklar".

## 8. Vazgeçmek gerekirse

Play'de iç test sürümünü durdurun, TestFlight'ta build'i kapatın. Sunucudaki yeni fonksiyonlar kendi başına bir şey yapmaz ve eski oyunu etkilemez.
