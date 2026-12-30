# Sahibin yapacakları (mağaza ve canlı geçiş öncesi)

12 Aralık 2026. Bu adımlar hesap, anahtar veya konsol yetkisi istediği için ajanlar yapamaz. Kaynaklar 12 Aralık 2026'da okundu. "[özet]" işaretli olanlar sayfanın otomatik özetinden alındı; tarayıcıda bir kez bakın. Build adımları: `docs/release/build-ve-yayin.md`.

## Tek liste: yayına kadar sizden gerekenler (27 Aralık)

Oyun ve sunucu tarafı hazır; kalanlar hesap, anahtar, imza, karar ya da gerçek telefon istiyor. Sıra önemlidir: üsttekiler beklemesi uzun olanlardır. Ayrıntılar aşağıdaki numaralı bölümlerde.

### A. Hemen başlatılacaklar (bekleme süresi var)

| # | İş | Kim | Ayrıntı |
|---|---|---|---|
| A1 | **Android yükleme anahtarı bulundu** (30 Aralık, Windows bilgisayarda). Kalan: şifresiyle açılıp parmak izinin `039f78` ile bittiğini görmek | Sahipler | [ic-test](ic-test.md) bölüm 5 |
| A2 | **Kapalı test gerekiyor mu:** Play hesabı kişisel mi ve 13 Kasım 2023'ten sonra mı açıldı? Öyleyse 12 kişi, 14 gün | Ethem | [Google](https://support.google.com/googleplay/android-developer/answer/14151465) |
| A3 | Satış yapılacaksa: ücretli uygulama sözleşmesi, banka ve vergi bilgileri; Avrupa'da satış için tüccar bilgisi | Hesap sahibi | [satis-paketi-plani](../design/satis-paketi-plani.md) bölüm 10 |
| A4 | Hukukçu ve mali müşavir görüşmesi | Sahipler | Aynı belge, "Hukukçuya sorulacaklar" ve [gizlilik taslağı](metinler/gizlilik-politikasi.md) |

### B. Kararlar (yedisi de 27 Aralık'ta cevaplandı ve uygulandı)

| # | Soru | Karar |
|---|---|---|
| B1 | Satın alma paketi (Unity IAP 5.3.1) ana projeye kurulsun mu | **Kuruldu.** Gerçek mağazaya bağlanan kod hazır (`UnityStoreFront`), `ClientLaunchSwitches.StorePurchases` ile kapalı duruyor |
| B2 | Tır varınca telefon bildirimi (`com.unity.mobile.notifications`) eklensin mi | **Eklendi**: "Tırın varıyor". Günde en çok 3, 22:00–09:00 arası susar, 15 dakika içinde varanlar tek bildirimde. Sunucu istemez |
| B3 | Çökme raporu (Firebase Crashlytics) eklensin mi | **Eklendi**, `ClientLaunchSwitches.CrashReports` ile kapalı. Gizlilik metni taslağına ve formlara satırı yazıldı |
| B4 | "Haftalık sıralama yeni sezonla Ocak'ta dönüyor" yazısı | "Haftalık sıralama yeni sezonla yakında dönüyor" oldu |
| B5 | Şirket ekranındaki "Pazar · Yakında" düğmesi | Gizlendi (`CompanyShellLayout.Marketplace`) |
| B6 | Sunucudaki beş banka komutu canlıda açılıyor ama oyunda kullanılmıyor | Kapalı; canlıda 54 yerine 49 komut var |
| B7 | Kullanım ölçümü (Analytics) | v2.0'da kapalı kalıyor. Açılırsa Avrupa'daki oyuncuya önce izin sorusu gerekir |

### C. Konsollar

| # | İş | Ayrıntı |
|---|---|---|
| C1 | Firebase: Blaze planı, 20 $ ve 50 $ bütçe uyarısı, Anonymous + Google + Apple girişi açık | Bölüm 2, 3, 3a |
| C2 | Firebase'de Apple için **Services ID ve OAuth code flow configuration** (Team ID, Key ID, `.p8`) | Hesap silinince Apple bağının kesilmesi buna bağlı |
| C3 | Google ile giriş **büyük ölçüde hazır** (27 Aralık'ta dosyadan bakıldı, bölüm 3): dört Android parmak izi, web ve iPhone tanımları kayıtlı. Kalan tek kontrol: Play Console → App integrity → **App signing key** SHA-1'inin son altı hanesi `64a51f`, `f4e9bf` ya da `d313d4` mü? Biriyse yeni dosya indirmek gerekmez | Bölüm 3 |
| C4 | Bildirim: APNs anahtarı Firebase'e | Bölüm 7 |
| C5 | Satın alma açılacaksa: altı ürün, App Store In-App Purchase anahtarı, Play Developer API ve hesap izinleri | [magaza-dogrulama](../backend/magaza-dogrulama.md) |
| C6 | TestFlight'ın **herkese açık bağlantısını açmamak**, Google test hesaplarını tanıdık kişilerle sınırlamak | Ücretsiz deneme alımları canlıda gerçek şehir ve Altın verir; Apple incelemesi için böyle olmak zorunda |
| C7 | Çökme raporu: Firebase Console → **Crashlytics** sayfası bir kez açılır; ilk rapor telefonda denenir | [canli-ortam](canli-ortam.md) "Öteki anahtarlar" |
| C8 | **Reklam (AdMob)**, yalnız reklam açılacaksa; yayını bekletmez: hesap ve iki uygulama kaydı duruyor mu, ödeme ve vergi bilgisi dolu mu; iPhone ve Android için **birer ödüllü reklam birimi**; Privacy & messaging'de **Avrupa mesajı yayımlanmış**; geliştirici sitesinde `app-ads.txt` | Bölüm 8 |

### D. Mağaza kaydı

| # | İş | Hazır taslak |
|---|---|---|
| D1 | Açıklama, anahtar kelime, sürüm notu, ürün adları | [magaza-metni](metinler/magaza-metni.md) |
| D2 | Gizlilik politikası: yayındaki sayfa eski oyunu (reklam, pazar) anlatıyor, metni değişmeli | [gizlilik-politikasi](metinler/gizlilik-politikasi.md) |
| D3 | Hesap silme sayfası: uygulama içi yol artık Ayarlar → Hesap → Hesabı sil; Altın ve satın alma cümleleri | `backend/hosting/public/hesap-silme/index.html` metni kopyalanabilir |
| D4 | App Privacy, Data safety, yaş anketi, reklam kimliği beyanı; reklam açılacaksa **[Reklam]** satırları | [formlar](metinler/formlar.md) |
| D5 | Uygulama simgesi seçildi ve oyunda (30 Aralık); Play mağaza kaydına yüklenecek dosya `docs/design/vitrin/icon/concept-l-road-512.png`. Kalan: Apple logosunun kullanım kuralı | Arkadaş |
| D6 | Ekran görüntüleri ve 1024×500 tanıtım görseli | [vitrin](../design/vitrin/README.md) |

### E. Birlikte, aynı gün

0. **İç test:** canlı sunucuyla, yalnız tanıdık kişilerle, eski oyuna dokunmadan. Adımlar: [ic-test](ic-test.md).
1. Telefonda deneme: [telefon-deneme-listesi](../test/telefon-deneme-listesi.md).
2. Canlı geçiş: [canli-kurulum](canli-kurulum.md) sırasıyla. Yüklemeyi siz çalıştırırsınız.

---

## 1. Firebase ayar dosyaları

- [ ] Firebase Console > Project settings > Your apps: canlı projede Android (`com.ethemsincar.logisticore`) ve iOS (`com.ethemsincar.logisticore`) uygulamaları kayıtlı mı? Eski uygulama aynı id'leri kullandığı için büyük olasılıkla kayıtlı.
- [ ] `google-services.json` (Android) ve `GoogleService-Info.plist` (iOS) indirilir. Giriş sağlayıcıları ve SHA parmak izleri eklendikten **sonra** indirilmeli (OAuth istemcileri dosyanın içine yazılır).
- [ ] Yerel konum: Unity projesinin `Assets/` klasörü altında (ör. `Assets/Firebase/`). Firebase Unity SDK dosyayı orada bulur ve Android için `Assets/Plugins/Android/FirebaseApp.androidlib/` altına bir kopya üretir. Kaynak: https://firebase.google.com/docs/unity/setup [özet]
- [ ] **Asla commit edilmez.** Bu dalda `.gitignore`'a eklendi: `google-services.json`, `GoogleService-Info.plist` (ve `.meta`'ları), `google-services-desktop.json`, `Assets/Plugins/Android/FirebaseApp.androidlib/`. Kopyaladıktan sonra `git status`'ta görünmediğini kontrol edin.
- [ ] Eski repoda (`logisticoreyeni/`) iki dosya da kökte duruyor. Aynı canlı projeye aitlerse bu dosyalar kullanılabilir, ama giriş ayarlarından sonra yenisini indirmek daha güvenli.
- [ ] `LocalClientEnvironment.asset` canlı ayarı İ9'da birlikte yapılır: `environment = Production` ve Production profili (proje kimliği, iOS/Android app id ve API key). İstemci `ClientLaunchSwitches.ProductionApproved` kapalıyken production'ı reddediyor; bu bilinçli. Ayrıntı: `docs/release/canli-ortam.md`.

## 2. Apple ile giriş (Sign in with Apple)

Neden zorunlu: Google ile giriş sunan uygulama Apple'ın 4.8 maddesine tabidir. "Apps that use a third-party or social login service (such as ... Google Sign-In ...) to set up or authenticate the user's primary account with the app must also offer as an equivalent option another login service with the following features:" — https://developer.apple.com/app-store/review/guidelines/#login-services. Eski uygulamada da açıktı (`app.config.js` `usesAppleSignIn: true`).

- [ ] developer.apple.com > Certificates, Identifiers & Profiles > Identifiers > `com.ethemsincar.logisticore` App ID'de **Sign In with Apple** yeteneği açık mı? (Eski uygulama için açılmış olmalı.) Firebase: "Enable Sign In with Apple for your app on the Certificates, Identifiers & Profiles page of Apple's developer site." — https://firebase.google.com/docs/auth/ios/apple
- [ ] **Keys** > Sign in with Apple yetkili bir anahtar (`.p8`) var mı? Yoksa oluşturulur. `.p8` bir kez indirilir, parola yöneticisi veya şifreli yedekte saklanır, repoya konmaz. Key ID ve Team ID not edilir.
- [ ] **Services ID**: Firebase sayfası kurulumda bir Service ID istiyor (dönüş URL'si `https://<proje>.firebaseapp.com/__/auth/handler`). Eski repoda `docs/release-audit/APPLE_SIGNIN_SECRET_*.md` raporları var; mevcut değerler oradan kontrol edilebilir.
- [ ] Firebase Console > Authentication > Sign-in method > **Apple** etkin: "specify your Apple Team ID and the private key and key ID you created in the previous section." — aynı Firebase sayfası.
- [ ] Hesap silmede Apple token'ı iptal edilmeli. Firebase: kullanıcının silmeden önce Apple ile tekrar giriş yapması gerekir. **Kod hazır (27 Aralık):** bağı telefon keser, sunucuya anahtar konmaz. Sizden yalnız yukarıdaki Firebase Apple ayarının dolu olması gerekir ([ACCOUNT_CONTRACT](../api-contracts/ACCOUNT_CONTRACT.md) "Apple token iptali").
- [x] Apple girişini cihazda alma yöntemi: kendi iOS köprümüz (sahip kararı 21 Aralık, G4). Kod: `Assets/Game/Plugins/iOS/LogistiCoreAppleSignIn.mm` + `AppleNativeTokenSource`. Ek paket yok.
- [x] Xcode'da **Sign in with Apple** capability: her iOS build'inde `IosBuildCapabilities` (post-process) `Unity-iPhone/LogistiCore.entitlements` dosyasına yazar; elle eklemek gerekmez. İmzalama Xcode'da seçilir.
- [ ] İlk cihaz denemesi (canlı geçişte, LIVE_HOLD kalktıktan sonra): Ayarlar → Hesap → "Apple ile giriş" → Apple sayfası açılır → misafir şirket Apple'a bağlanır ("Apple ile bağlı"). Firebase'e bağlanılamayan build'de (bugünkü durum) Apple düğmesi görünmez.

## 3. Google ile giriş

**27 Aralık'ta bu bilgisayardaki `logisticoreyeni/google-services.json` ve `GoogleService-Info.plist` dosyalarına bakıldı (15 Ekim tarihli, canlıya bağlanılmadı):**

| Ne | Durum |
|---|---|
| Proje ve uygulama kimliği | Doğru: canlı proje, `com.ethemsincar.logisticore` |
| Android için web istemcisi (Google girişinin istediği) | Var |
| iPhone istemcisi ve dönüş adresi | Var |
| Android parmak izleri | Dört SHA-1 kayıtlı. Sonları `039f78` (**yükleme anahtarı**), `64a51f`, `f4e9bf`, `d313d4` |
| Play'in kendi imza anahtarı | Bu dördünden biri mi, yalnız Play Console'dan görülür: App integrity → App signing key certificate → SHA-1. Değilse Firebase'e eklenir ve dosya yeniden indirilir |

Yükleme anahtarının dosyası 30 Aralık'ta bulundu (A1): eski projenin `android/app` klasöründe ve bir yedekte, iki kopya aynı. Doğru dosya olduğu, SHA-1'inin `039f78` ile bitmesinden anlaşılır.

- [ ] Google Cloud / Firebase'de OAuth istemcileri: **Web client** (Firebase'in otomatik oluşturduğu, Android'de `requestIdToken` için gerekir), **iOS client** (bundle id `com.ethemsincar.logisticore`; ters istemci kimliği URL scheme olur; eski uygulamada `com.googleusercontent.apps.363783837598-...`, `app.config.js`'te), **Android client** (paket adı + SHA-1 ile Firebase'in oluşturduğu).
- [ ] **SHA parmak izleri.** Firebase Console > Android uygulaması > Add fingerprint. Dördü de eklenir: yükleme anahtarının SHA-1 ve SHA-256'sı, **Play uygulama imzalama anahtarının** SHA-1 ve SHA-256'sı. Play'den kurulan uygulamayı Google yeniden imzalar; yalnız yükleme anahtarı eklenirse mağazadan kuranlarda Google girişi çalışmaz. Kaynaklar:
  - "Specify your app's SHA-1 fingerprint if you haven't already." — https://firebase.google.com/docs/auth/android/google-signin
  - "When using Play App Signing, the upload key certificate will be different than the app signing key certificate." — https://developers.google.com/android/guides/client-auth
  - "The MD5, SHA-1 and SHA-256 fingerprints of the upload and app signing certificates can be found on the app signing page of the Play Console." — https://developer.android.com/studio/publish/app-signing
  - Eski repoda `android/FIREBASE_SHA_CHECKLIST.md` aynı adımları ve yükleme anahtarının parmak izlerini içeriyor. O dosyadaki "yükleme anahtarı kayıtlı değil" notu eskidir: 15 Ekim tarihli `google-services.json`'da vardır (yukarıdaki tablo).
  - Yerel anahtarın parmak izi: `keytool -list -v -keystore <dosya> -alias <alias>`.
- [ ] Firebase Console > Authentication > Sign-in method > **Google** etkin, destek e-postası seçili.
- [x] Google girişini cihazda alma yöntemi: Firebase'in önerdiği `siwg-mobile-unity-plugin` kuruldu (21 Aralık, onayınla; `docs/release/giris.md`). Repoda istemci kimliği yok; aşağıdaki dosyalardan build sırasında okunur.
- [ ] Google sağlayıcısı etkinleştirildikten ve SHA parmak izleri eklendikten **sonra** `google-services.json` ve `GoogleService-Info.plist` yeniden indirilir (bölüm 1): içlerinde Google OAuth istemcileri (Android'de tip 3 web client, iOS'ta `CLIENT_ID` ve `REVERSED_CLIENT_ID`) olmalı. Bu dosyalar `Assets/` altında bir yerde durur, commit edilmez.
- [ ] Unity'de **Assets > External Dependency Manager > Android Resolver > Force Resolve** (eklentinin `GoogleSignInDependencies.xml`'i: `androidx.credentials` 1.3.0, `credentials-play-services-auth` 1.3.0, `googleid` 1.2.1). iOS'ta Xcode projesi üretilince CocoaPods `GoogleSignIn ~> 10.0.0` pod'unu ekler; `.xcworkspace` açılır. Firebase pod'larıyla sürüm çakışması çıkarsa haber verin, pod sürümünü birlikte seçelim.
- [ ] Her Android/iOS build'inden önce `GoogleSignInLocalConfig` gitignore'lu `Assets/Game/Backend/Resources/LocalGoogleSignIn.json`'u o iki dosyadan yazar (elle: **LogistiCore → Build → Write Google Sign-In Local Config**). Konsolda "no client IDs found" uyarısı görünürse dosyalar eksik veya Google etkin değil: Google düğmesi o build'de "kullanılamıyor" kalır. `git status`'ta bu JSON görünmemeli.
- [ ] İlk Android build'i: eklentinin `.androidlib`'i Kotlin ile derlenir. Eklentinin README'si Unity 6.5+ ile test edildiğini, daha eski Unity'de Kotlin'in varsayılan açık olmayabileceğini söylüyor (biz 6000.3). Gradle "Kotlin" hatası verirse bana iletin; Gradle şablonu ekleme kararını birlikte verelim (ProjectSettings/şablon değişikliği). README minimum API 34 diyor; Credential Manager kütüphanesi daha eski sürümlerde de çalışır, Min SDK 25'i değiştirmedim. Unity içe aktarırken `.androidlib` içindeki dosyalara `.meta` üretirse onları commit edin.
- [ ] Eklentinin `Window > Google Sign-In Native > Settings` penceresi **kullanılmaz**: oraya yazılan kimlik commit'li `GoogleSignInNativeSettings.asset`'e kaydedilir. `GoogleSignInManager` bileşeni de sahneye eklenmez (ID token'ı loglar); oyunun kendi kaynağı aynı yerel kodu çağırır.
- [ ] İlk deneme (canlı geçişte): cihazda Ayarlar → Hesap → "Google ile giriş"; Android'de hesap seçim sayfası, iOS'ta Google sayfası açılır, dönünce hesap bağlanır.
- [ ] OAuth onay ekranı (Google Cloud Console > OAuth consent screen): uygulama adı, gizlilik politikası URL'si, yayın durumu "In production".

## 3a. Misafir girişi (anonim, sahip kararı 22 Aralık)

"Misafir olarak devam et" anonim bir Firebase oturumu açar; misafir sonra Apple/Google ile giriş yaparsa aynı kullanıcıya bağlanır (UID ve şirket korunur, `docs/release/giris.md`).

- [ ] Canlı Firebase Console > **Authentication > Sign-in method** > **Anonymous** sağlayıcısını etkinleştir. Kapalıysa canlıda misafir oturumu açılamaz ve oyun demo verisinde kalır. Emülatörde ek iş yok: Auth emülatörü anonim girişi her zaman kabul eder. Repoya kimlik/kimlik bilgisi yazılmaz.

## 4. Android yükleme anahtarı

- [x] Eski `logisticore-upload.keystore` dosyası bulundu (30 Aralık; [ic-test](ic-test.md) bölüm 5). Şifresi denenmedi. **Yeni uygulama değil, güncelleme olduğu için aynı yükleme anahtarı gerekir.**
- [ ] Bulunamazsa: Play Console > App integrity > App signing > "Request upload key reset". Yeni anahtar ve `.pem` sertifikası nasıl üretilir: build belgesi bölüm 6. Sıfırlama onaylanıp yürürlüğe girene kadar yükleme yapılamaz, bu yüzden 22 Aralık'tan önce başlatılmalı.
- [ ] Saklama: repo dışı klasör, şifreler parola yöneticisinde, şifreli ikinci yedek. Kaybolursa yalnız sıfırlama ile kurtarılır.

## 5. Mağaza hesapları

**Apple**
- [ ] Apple Developer Program üyeliği aktif ve yıllık ücreti ödenmiş (süresi dolarsa uygulama mağazadan kalkar).
- [ ] App Store Connect'te mevcut uygulama kaydı (`com.ethemsincar.logisticore`) üzerinden **yeni sürüm** (2.0.0) açılır. Yeni uygulama kaydı açılmaz.
- [ ] TestFlight'taki son build numarasını not edin. Bizim Build bundan büyük olacak (build belgesi bölüm 5).
- [ ] Gizlilik politikası URL'si ve App Privacy ("nutrition label") yanıtları güncel. v2.0'da toplanan veriler: hesap kimliği (Firebase Auth), oyun ilerlemesi, Analytics açılırsa oturum olayları. Reklam açılacaksa AdMob'un topladıkları da yazılır, izleme (tracking) beyanı "Hayır" kalır ([formlar](metinler/formlar.md), 29 Aralık).
- [ ] Hesap silme: "If your app supports account creation, you must also offer account deletion within the app." — App Store Review Guideline 5.1.1(v), https://developer.apple.com/app-store/review/guidelines/. İ7'de yapılıyor.
- [ ] **Yaş derecelendirmesi**: App Store Connect'te anketi yeniden yanıtlayın. Apple 2 Kasım 2026 duyurusu: "Starting November 16, 2026, App Store Connect will include new content descriptors to help ensure your app's age ratings accurately reflect its features." ve "All apps must have these declarations completed by January 12, 2027." — https://developer.apple.com/news/?id=yxkh08us. Gönderim 22 Aralık olduğu için bu sürümde yanıtlanmalı.
- [ ] **İhracat uyumu (şifreleme)**: "When you submit a new version of your app, you'll need to answer questions in App Store Connect about your app's use of encryption." [özet] — https://developer.apple.com/help/app-store-connect/manage-app-information/overview-of-export-compliance. Oyun yalnız standart HTTPS (Firebase) kullanıyorsa genelde muafiyet kapsamındadır. Yanıt bir kez belirlenip `Info.plist`'e `ITSAppUsesNonExemptEncryption = NO` yazılırsa soru her build'de sorulmaz. Muafiyet kararı hukuki bir beyandır, sahibinindir.
- [ ] Ekran görüntüleri yatay ve yeni (vitrin README). iPad desteği açılırsa 13" iPad görüntüleri de gerekir.

**Google Play**
- [ ] Play Console'da mevcut uygulama (`com.ethemsincar.logisticore`) üzerinden yeni sürüm. Geliştirici hesabı doğrulamaları güncel.
- [ ] **Veri güvenliği formu (Data safety)**: "must complete this form and provide a link to their privacy policy." — https://support.google.com/googleplay/android-developer/answer/10787469. Reklam ve veri toplama [formlar](metinler/formlar.md)'a göre güncellenir.
- [ ] **Gizlilik politikası URL'si**: "All apps must post a privacy policy link in the designated field within Play Console" — https://support.google.com/googleplay/android-developer/answer/13316080. Eski repoda `logisticore-legal/` klasörü ve `LEGAL_PAGES_RESULTS.md` var; mevcut URL'ler kullanılabilir, metin v2.0'a göre güncellenmeli (piyasa kalktı; reklam yalnız oyuncu isterse, 29 Aralık).
- [ ] **Hesap silme URL'si (Play)**: "If your app enables account creation, you must:" ... "provide users with an in-app path to delete their app accounts and associated data" ve "provide a web link resource where users can request app account deletion and associated data deletion." — https://support.google.com/googleplay/android-developer/answer/13327111. Uygulama içi yol İ7'de yapıldı (Ayarlar → Hesabı sil). Web sayfası (oyunu kurmadan silme isteği) hazır: `backend/hosting/public/hesap-silme/` (21 Aralık, İ9; destek adresi `ethemsincarbusiness@gmail.com`, deploy `docs/release/firestore-ve-hosting.md` bölüm 4), adres `https://<PROJECT_ID>.web.app/hesap-silme/`; URL Data safety bölümüne girilir ve oyunda `AccountFeatures.DeletionWebUrl` sabitine yazılır (boşken oyunda web satırı görünmez).
- [ ] **İçerik derecelendirmesi (IARC anketi)**: Play Console > Policy > App content > Content rating. Oyun değiştiği için anket yeniden doldurulur (simülasyon/tycoon, şiddet yok, kullanıcılar arası etkileşim yok, **uygulama içi satın alma var**: üç paket ve Altın, 25 Aralık kararı).
- [ ] Hedef kitle ve içerik, reklam beyanı ("Contains ads": reklam anahtarı açık çıkıyorsa Evet, kapalıysa Hayır), uygulama erişimi (giriş gerekiyorsa inceleme için test hesabı veya "anonim başla" açıklaması).
- [ ] Hedef API: yeni güncellemeler API 36 hedeflemeli (build belgesi bölüm 4, satır 7).
- [ ] Öne çıkan görsel 1024×500 (simge hazır; vitrin README).

## 6. Unity lisansı

- [ ] Unity Hub > Licenses: lisans **Personal**, ve son 12 ayda gelir + yatırım 200.000 USD altında. Bu, Unity logosunu kapatmanın şartı (build belgesi bölüm 3).

## 7. Bildirimler (v2.0 plan B5)

Kod hazır (B1–B4): Firebase Cloud Messaging 13.17.0, ilk teslimattan sonra bir kez sorulan açıklama ("Tırın varınca haberin olsun"), Ayarlar → Bildirimler anahtarı, `all` ve `lang_tr` / `lang_en` / `lang_de` konuları, bildirime dokununca dünya haritası. Cihaz belirteci okunmaz, backend'e gitmez; gönderim yalnız konuya yapılır. Firebase'e bağlanılamayan build'de (bugünkü durum, LIVE_HOLD) hiçbir konuya abone olunmaz.

**Varış bildirimi (27 Aralık).** "Tırın varıyor" telefonun kendi zamanlayıcısıyla gelir: oyun arka plana geçerken, sunucunun verdiği varış saatlerine göre kurulur; sunucu, Firebase ve APNs anahtarı gerekmez. Aynı izni ve aynı Ayarlar anahtarını kullanır. Kurallar: günde en çok 3, 22:00–09:00 (Türkiye) arasında varan tır sabah 9'da haber verilir, 15 dakika içinde varanlar tek bildirimde, hesap değişince eski hesabın bildirimleri silinir. Android'de saat birkaç dakika kayabilir (özel "kesin alarm" izni istemiyoruz). İnşaat bitişi için bildirim yok.

- [ ] **Gönderen kimliği (canlı build makinesinde).** `LocalClientEnvironment.asset` > `messagingSenderId`: projenin GCM gönderen kimliği, yani proje numarası (`GoogleService-Info.plist` > `GCM_SENDER_ID`; Firebase Console > Project settings > Cloud Messaging > Sender ID). Yalnız bu yerel dosyaya girilir, repoya yazılmaz. Boşsa bildirimler hiç başlatılmaz (iOS SDK'sı gönderen kimliği olmadan Messaging'i kurarken uygulamayı kapatıyor, 6154137 simülatör denemesi); emülatör ayarlarında bu alan boştur, emülatörde bildirim yoktur.
- [ ] **APNs anahtarı (iOS).** developer.apple.com > Keys > yeni anahtar, **Apple Push Notifications service (APNs)** işaretli. `.p8` bir kez indirilir; parola yöneticisinde veya şifreli yedekte saklanır, **repoya ve paylaşılan klasörlere konmaz**. Key ID ve Team ID (`BJ24XW4P9M`) not edilir. Sign in with Apple anahtarıyla aynı anahtar da olabilir (iki yetki birden işaretlenirse).
- [ ] Firebase Console > Project settings > **Cloud Messaging** > Apple app configuration > **APNs Authentication Key**: `.p8` dosyası, Key ID, Team ID yüklenir. Anahtar yalnız Firebase'de durur.
- [ ] developer.apple.com > Identifiers > `com.ethemsincar.logisticore`: **Push Notifications** yeteneği açık. Xcode tarafı her build'de `IosBuildCapabilities` ile gelir (Push Notifications + Background Modes → Remote notifications); Development build'de development, diğerlerinde production APNs ortamı.
- [ ] Android: ek iş yok. FCM kütüphanesi `POST_NOTIFICATIONS` iznini kendi manifest'inde bildirir; Android 13+ cihazda izin açıklamadan sonra sorulur. İlk Android build'inde `Assets > External Dependency Manager > Android Resolver > Resolve` gerekebilir; Firebase eklentisi `Assets/Plugins/Android` altına dosya üretirse inceleyip commit kararını birlikte verelim.
- [ ] İlk deneme (canlı geçişte): cihazda bir teslimat bitir → açıklamada "Bildirimleri aç" → sistem izni. Firebase Console > **Messaging** > New campaign > Notification, hedef **Topic** `lang_tr` (önce yalnız kendi cihazının dili), başlık/metin Türkçe. Bildirime dokununca oyun dünya haritasında açılmalı. Herkese gönderim `all`; dile göre gönderim `lang_tr` / `lang_en` / `lang_de`.
- [ ] Gönderim kuralı önerisi: duyuru metni üç dilde ayrı kampanya olarak konulara gönderilir (`all`'a tek dilde metin gönderilmez). Sıklık ve saat kararı sahipte.

## 8. Reklam (AdMob, 29 Aralık)

Oyundaki üç reklam düğmesi hazır ve kapalı (`ClientLaunchSwitches.RewardedAds`). Bu bölüm yetişmezse oyun reklamsız çıkar, düğmeler sonraki güncellemede açılır. Plan: [reklam-plani](../design/reklam-plani.md).

- [ ] AdMob hesabı açık mı, eski oyunun iki uygulaması (iPhone ve Android) kayıtlı mı? Ödeme ve vergi bilgisi dolu mu?
- [ ] Her uygulama için **bir** ödüllü (Rewarded) reklam birimi. Üç düğme aynı birimi kullanır. Ödül adı `reward`, miktar `1`; oyuncunun alacağı tutarı bizim sunucumuz belirler.
- [ ] **Privacy & messaging → European regulations** mesajı yayımlanmış olmalı. Mesaj oyunda hiç açılmaz; ama yayımlanmazsa Google her ülke için "izin gerekmez" der ve Avrupa'da da reklam çıkar. **Bu yapılmadan anahtar açılmaz.**
- [ ] `LocalAdMob.json`: sürüm build'inin alındığı bilgisayarda `Assets/Game/Backend/Resources/LocalAdMob.json` dosyasına dört kimlik yazılır (`androidAppId`, `androidUnitId`, `iosAppId`, `iosUnitId`). Repoya girmez, sohbete yazılmaz. Anahtar açıkken eksikse build durur.
- [ ] Sunucu yüklendikten sonra: iki birimin **Server-side verification** adresine `adRewardCallback`'in adresi yazılır ([canli-kurulum](canli-kurulum.md) "Reklam da açılacaksa").
- [ ] Geliştirici sitesinin köküne `app-ads.txt` (içeriği AdMob gösterir).
- [ ] Formlar ve gizlilik metni: D2 ve D4.
- [ ] Kendi telefonunuzu AdMob'da **test cihazı** olarak ekleyin; kendi gerçek reklamlarınıza dokunmak hesabı kapattırabilir.
