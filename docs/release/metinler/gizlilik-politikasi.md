# Gizlilik politikası taslağı (v2.0)

27 Aralık 2026, reklam cümleleri 29 Aralık. **Taslaktır, yayımlanmadı.** Yayındaki metin (`https://hansaglam.github.io/logisticore-legal/privacy-policy/`, 5 Eylül 2026) eski oyunu anlatıyor: AdMob reklamı, reklam kimliği, araç pazarı, kullanıcı adı ve sıralama tablosu yazıyor; satın alma, bildirim ve saklama süreleri yazmıyor. v2.0 bununla uyuşmaz.

**Öneri:** Adres değişmesin, aynı sayfanın metni bununla değiştirilsin. "Privacy Choices" ve "Support" sayfalarındaki pazar bölümleri de çıkarılsın; AdMob bölümleri aşağıdaki "Reklamlar" paragrafına göre kısaltılsın. Oyundaki "Gizlilik politikası" düğmesi `AccountFeatures.PrivacyUrl` boş olduğu sürece görünmez; adres kesinleşince oraya yazılır.

**Reklam bu sürümde açılmazsa** (`ClientLaunchSwitches.RewardedAds` kapalı kalırsa) üç dilde şunlar çıkarılır: "Kısaca"daki reklam cümlesinin yerine "Reklam göstermeyiz" yazılır; "Reklamlar" paragrafı, dayanaktaki reklam cümlesi, hizmet listesindeki "AdMob" ve saklama listesindeki reklam satırı silinir.

**Hukukçuya sorulacaklar:** kişiselleştirilmemiş reklam için Türkiye'de oyuncudan ayrıca izin almak gerekir mi (metinde meşru menfaat yazıyor); Türkiye'de KVKK aydınlatma metni olarak yeterli mi, veri sorumlusunun açık adresi gerekir mi, yurt dışına aktarım için ne yazılmalı; Avrupa Birliği'nde temsilci gerekir mi; Avrupa'da çökme raporu için oyuncudan önce izin istemek gerekir mi (metinde meşru menfaat yazıyor); satın alma kaydının özeti kişisel veri sayılır mı ve ne kadar saklanabilir ([satis-paketi-plani](../../design/satis-paketi-plani.md) bölüm 10).

**Metin kodla nasıl eşleşiyor**

| Cümle | Dayanak |
| --- | --- |
| Reklam yalnız istenince; kişiselleştirilmemiş | `AdMobFront.cs`: `npa=1`, kişiselleştirme kapalı, G sınırı. Kütüphane ancak ülke uygunsa ve oyuncunun izleyebileceği reklam varsa başlar. `ClientLaunchSwitches.RewardedAds` kapalıyken hiç başlamaz |
| Reklam kimliği okunmuyor | `AndroidManifest.xml` AD_ID iznini çıkarır; iPhone'da takip izni istenmez |
| Avrupa'da reklam yok | `AdMobFront.Ask`: Google'ın ülke kontrolü "izin gerekir" derse ya da cevap vermezse reklam kapalı |
| Google'ın reklamda topladıkları | [Android](https://developers.google.com/admob/unity/privacy/play-data-disclosure) ve [iPhone](https://developers.google.com/admob/ios/privacy/data-disclosure) sayfaları, 29 Aralık'ta okundu |
| Reklam numarası bir hafta | [AD_REWARD_CONTRACT](../../api-contracts/AD_REWARD_CONTRACT.md) §8 |
| Kullanım ölçümü yok | `AnalyticsUpload.Enabled` kapalı; paket `AndroidManifest.xml` ve `Info.plist` ile varsayılan kapalı. **Açılırsa aşağıdaki ek bölüm eklenir** |
| Apple'dan ad ve e-posta istenmiyor | `LogistiCoreAppleSignIn.mm` `requestedScopes = @[]` |
| Bildirim adresi bizde durmuyor | `FirebaseNotificationPlatform`: belirteç okunmaz, yalnız konuya abone olunur |
| Çökme raporu | `CrashReports.cs`: yalnız canlı sürümde ve `ClientLaunchSwitches.CrashReports` açıkken. Bizden hesap numarası ya da ek bilgi eklenmez. Google'ın topladıkları ve 90 günlük süre: [Firebase gizlilik sayfası](https://firebase.google.com/support/privacy), 27 Aralık'ta okundu |
| Varış bildirimi telefonda kurulur | `DeviceNotifications`, `MapArrivalNotices`: sunucuya ya da Google'a bir şey gitmez |
| İşlem kayıtları 30 gün | `RECEIPT_RETENTION_MS` ve Firestore TTL ([firestore-ve-hosting](../firestore-ve-hosting.md)) |
| Satın alma özeti kalır | [ACCOUNT_CONTRACT](../../api-contracts/ACCOUNT_CONTRACT.md) "Saklanan veri" |
| Bildirimde ve girişte Google'ın topladıkları | [Android listesi](https://firebase.google.com/docs/android/play-data-disclosure), [iOS listesi](https://firebase.google.com/docs/ios/app-store-data-collection), 27 Aralık'ta okundu |
| Oyun kayıtları Avrupa'da, giriş bilgileri ABD'de | Firestore `eur3` (Belçika ve Hollanda; canlı projede 1 Ocak 2027'de okundu), sunucu `europe-west1` (Belçika; yeniden yüklemeden sonra). Firebase Authentication yalnız ABD'de çalışır, bildirim ve çökme raporu Google'ın herhangi bir veri merkezinde işlenebilir ([Firebase gizlilik sayfası](https://firebase.google.com/support/privacy)) |

## Türkçe

```text
LogistiCore Gizlilik Politikası
Son güncelleme: [yayın tarihi]

LogistiCore'u Ethem Sincar geliştirir ("biz"). Bu metin, LogistiCore mobil oyununda hangi bilgilerin neden işlendiğini anlatır.
İletişim: ethemsincarbusiness@gmail.com

1. Kısaca
• Reklam yalnız sen düğmeye basarsan açılır. Telefonunun reklam kimliğini okumayız, kişiye özel reklam istemeyiz, verini satmayız.
• Konumunu, rehberini, fotoğraflarını, kameranı ve mikrofonunu istemeyiz.
• Misafir olarak, ad ya da e-posta vermeden oynayabilirsin.
• Hesabını ve oyun verilerini oyunun içinden istediğin an silebilirsin.

2. Hangi bilgileri işliyoruz ve neden
Hesap: Oyunu açtığında sana rastgele bir hesap numarası verilir. Google ile giriş yaparsan Google bize hesap numaranı, adını, e-posta adresini ve profil resmi bağlantını iletebilir. Apple'dan adını ve e-postanı istemeyiz; Apple yine de bir hesap numarası verir. Neden: şirketini sana bağlamak ve başka telefonda açabilmen için.
Oyun verileri: Şirket adın, tırların, şoförlerin, tesisin, sözleşmelerin, teslimatların, oyun paran, ödüllerin ve ilerlemen. Neden: oyunun çalışması için. Şirket adına gerçek adını yazman gerekmez. Yoldaki sorulara verilen cevapları bütün oyuncular için toplu sayarız ("sürücülerin çoğu bunu seçti"); bu sayıda kimin ne seçtiği yazmaz.
Satın almalar: Ödemeyi Apple ya da Google alır; kart bilgini görmeyiz. Bize ürün, işlem numarası, tarih ve iade bilgisi gelir. Neden: satın aldığını vermek, geri yüklemek ve iadeleri işlemek için.
Bildirimler: İzin verirsen tırın varınca haber veririz; bu bildirimi telefonun kendisi kurar, bize bir şey gitmez. Telefonun duyuru konularımıza da abone olur. Aboneliği; telefon modeli, dil, saat dilimi ve uygulama sürümüyle birlikte Google'ın bildirim servisi tutar. İzni telefonun ayarlarından her an kapatabilirsin.
Teknik kayıtlar: Sunucumuz her bağlantıda IP adresi, zaman ve hata türü gibi kayıtlar tutar. Neden: güvenlik, kötüye kullanımı önleme ve arızaları bulma.
Çökme raporları: Oyun kapanır ya da hata verirse Google'ın Firebase Crashlytics servisine teknik bir rapor gider: hatanın kodda nerede olduğu, telefon modeli, işletim sistemi, oyun sürümü ve rastgele bir kurulum numarası. Adın, e-postan ve hesap numaran bu raporda yoktur. Neden: hatayı bulup düzeltmek.
Reklamlar: Bazı ödülleri kısa bir reklam izleyerek artırabilirsin; istemezsen hiç izlemezsin. Reklamları Google'ın AdMob servisi verir ve yalnız kişiselleştirilmemiş reklam isteriz. Reklam hazır olsun diye Google, sen düğmeye basmadan önce de IP adresini (bundan yaklaşık bölgen anlaşılabilir), uygulamaya özel bir numarayı, telefonun ve oyunun çalışmasıyla ilgili teknik bilgileri ve reklamla ne yaptığını işler. Neden: reklamı göstermek, ölçmek ve sahteciliği önlemek. Reklam bitince Google sunucumuza rastgele bir numarayla haber verir; bu numarada adın ya da hesabın yazmaz. Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de reklam göstermeyiz; orada Google'a yalnız hangi ülkede olduğun sorulur.
Destek: Bize yazarsan e-posta adresini ve yazdıklarını cevap vermek için kullanırız.

3. Hukuki dayanak
Hesap, oyun verisi ve satın almalar: seninle aramızdaki sözleşmeyi yerine getirmek. Teknik kayıtlar ve çökme raporları: oyunu güvende ve çalışır tutmaktaki meşru menfaatimiz. Reklamlar: oyunu ücretsiz sunabilmekteki meşru menfaatimiz. Bildirimler: iznin. Mali kayıtlar: yasal yükümlülüklerimiz.

4. Kimlerle paylaşılıyor
Verini satmayız. Reklam için yalnız "Reklamlar" bölümünde yazanları AdMob alır; adın, e-postan ve şirketin gitmez. Oyunu çalıştıran hizmetler:
• Google (Firebase: giriş, veritabanı, sunucu, bildirim, çökme raporu; Google ile giriş; Google Play ödemeleri; AdMob reklamları)
• Apple (Apple ile giriş; App Store ödemeleri)
Yasa gerektirirse yetkili kurumlarla da paylaşılabilir.

5. Nerede tutuluyor
Oyun kayıtların Google'ın Avrupa'daki veri merkezlerindedir. Giriş bilgilerini Google, Amerika Birleşik Devletleri'nde işler; bildirim ve çökme raporu için başka ülkelerdeki veri merkezlerini de kullanabilir. Bilgilerin bu yüzden ülkenin dışında da işlenir. Bağlantılar şifrelidir.

6. Ne kadar saklanıyor
• Hesap ve oyun verileri: hesabını silene kadar.
• Oyun içi işlem kayıtları: 30 gün.
• Teknik kayıtlar: en çok 30 gün.
• Çökme raporları: 90 gün; sonra Google silmeye başlar.
• Reklam ödülünün numarası: ödülü alınca silinir; almazsan yaklaşık bir hafta sonra kendiliğinden silinir.
• Satın alma: hesabını silsen de işlem numarasının geri çevrilemeyen bir özeti, ürün ve iade bilgisi kalır. İçinde adın, e-postan ya da hesap numaran yoktur. Aynı ödemenin ikinci kez kullanılmasını önler.
• Destek yazışmaları: konu kapandıktan sonra en çok [süre].

7. Hesabını silme
Oyunda Ayarlar → Hesap → Hesabı sil. Silme hemen yapılır ve geri alınamaz; Altın ve LGC geri gelmez, satın alınan paketler aynı mağaza hesabıyla geri yüklenebilir. Oyunu açamıyorsan: https://hansaglam.github.io/logisticore-legal/account-deletion/

8. Hakların
Bilgilerine erişmeyi, düzeltilmesini, silinmesini, bir kopyasını almayı ve işlenmesine itiraz etmeyi isteyebilirsin. ethemsincarbusiness@gmail.com adresine yaz; en geç 30 gün içinde cevap veririz. Türkiye'de Kişisel Verileri Koruma Kurumu'na, Avrupa'da yaşadığın ülkenin veri koruma kurumuna şikâyet edebilirsin.

9. Çocuklar
LogistiCore 13 yaşından küçüklere yönelik değildir ve onlardan bilerek bilgi toplamaz. Çocuğunun bize bilgi verdiğini düşünüyorsan yaz, sileriz.

10. Değişiklikler
Bu metni değiştirirsek tarihi günceller, önemli bir değişikliği oyunda da duyururuz.
```

## English

```text
LogistiCore Privacy Policy
Last updated: [release date]

LogistiCore is developed by Ethem Sincar ("we"). This page explains which information the LogistiCore mobile game processes, and why.
Contact: ethemsincarbusiness@gmail.com

1. In short
• An ad opens only when you press its button. We do not read your phone's advertising identifier, do not ask for personalised ads and do not sell your data.
• We do not ask for your location, contacts, photos, camera or microphone.
• You can play as a guest, without giving a name or an e-mail address.
• You can delete your account and game data inside the game at any time.

2. What we process, and why
Account: When you open the game you get a random account number. If you sign in with Google, Google may pass us your account number, name, e-mail address and a link to your profile picture. We do not ask Apple for your name or e-mail; Apple still gives an account number. Why: to tie your company to you and open it on another phone.
Game data: your company name, trucks, drivers, depot, contracts, deliveries, in-game money, rewards and progress. Why: the game needs it to run. You do not have to use your real name as company name. Answers to questions on the road are counted for all players together ("most drivers chose this"); the count does not say who chose what.
Purchases: Apple or Google takes the payment; we never see your card. We receive the product, transaction number, date and refund status. Why: to deliver, restore and refund what you bought.
Notifications: If you allow them, we tell you when a truck arrives; your phone sets that notification itself and nothing is sent to us. Your phone also subscribes to our announcement topics. Google's notification service keeps the subscription, together with your phone model, language, time zone and app version. You can switch it off in your phone's settings at any time.
Technical records: Our server records the IP address, time and kind of error of each connection. Why: security, preventing abuse and finding faults.
Crash reports: If the game closes or runs into an error, a technical report goes to Google's Firebase Crashlytics service: where in the code it happened, phone model, operating system, game version and a random installation number. It holds no name, e-mail or account number. Why: to find and fix the fault.
Ads: You can raise some rewards by watching a short ad; if you do not want to, you never have to. Google's AdMob service supplies the ads, and we ask only for non-personalised ones. To have an ad ready, Google processes your IP address (which can show your approximate area), a number specific to this app, technical details about how the phone and the game are running, and what you do with the ad, also before you press the button. Why: to show and measure the ad and to prevent fraud. When the ad ends, Google tells our server with a random number that holds neither your name nor your account. We show no ads in the European Economic Area, the United Kingdom and Switzerland; there Google is only asked which country you are in.
Support: If you write to us, we use your e-mail address and message to answer you.

3. Legal basis
Account, game data and purchases: performing our contract with you. Technical records and crash reports: our legitimate interest in keeping the game safe and working. Ads: our legitimate interest in offering the game for free. Notifications: your consent. Financial records: our legal obligations.

4. Who receives it
We do not sell your data. For ads, AdMob receives only what the "Ads" paragraph lists; your name, e-mail and company are not sent. These services run the game:
• Google (Firebase: sign-in, database, server, notifications, crash reports; Google Sign-In; Google Play payments; AdMob ads)
• Apple (Sign in with Apple; App Store payments)
We may also share data with authorities when the law requires it.

5. Where it is kept
Your game data is kept in Google data centres in Europe. Google processes your sign-in details in the United States and may use data centres in other countries for notifications and crash reports, so your information is also processed outside your country. Connections are encrypted.

6. How long we keep it
• Account and game data: until you delete your account.
• In-game transaction records: 30 days.
• Technical records: at most 30 days.
• Crash reports: 90 days; then Google starts removing them.
• Ad reward number: deleted when you take the reward; otherwise it is removed by itself after about a week.
• Purchases: even after you delete your account, an irreversible digest of the transaction number, the product and the refund status remain. They hold no name, e-mail or account number, and stop the same payment from being used twice.
• Support messages: at most [period] after the matter is closed.

7. Deleting your account
In the game: Settings → Account → Delete account. Deletion is immediate and cannot be undone; Gold and LGC do not come back, packs you bought can be restored with the same store account. If you cannot open the game: https://hansaglam.github.io/logisticore-legal/account-deletion/

8. Your rights
You can ask to see, correct, delete or receive a copy of your information, and object to its processing. Write to ethemsincarbusiness@gmail.com; we answer within 30 days. You can also complain to the data protection authority of your country.

9. Children
LogistiCore is not directed at children under 13 and does not knowingly collect information from them. If you believe your child has given us information, write to us and we will delete it.

10. Changes
If we change this text we update the date, and announce important changes in the game as well.
```

## Deutsch

```text
LogistiCore Datenschutzerklärung
Letzte Aktualisierung: [Veröffentlichungsdatum]

LogistiCore wird von Ethem Sincar entwickelt („wir“). Diese Seite erklärt, welche Daten das Handyspiel LogistiCore verarbeitet und warum.
Kontakt: ethemsincarbusiness@gmail.com

1. Kurz gesagt
• Werbung öffnet sich nur, wenn du auf ihren Knopf tippst. Wir lesen die Werbe-ID deines Handys nicht, fordern keine personalisierte Werbung an und verkaufen deine Daten nicht.
• Wir fragen nicht nach Standort, Kontakten, Fotos, Kamera oder Mikrofon.
• Du kannst als Gast spielen, ohne Namen oder E-Mail-Adresse anzugeben.
• Du kannst dein Konto und deine Spieldaten jederzeit im Spiel löschen.

2. Was wir verarbeiten und warum
Konto: Beim Öffnen des Spiels bekommst du eine zufällige Kontonummer. Meldest du dich mit Google an, kann Google uns deine Kontonummer, deinen Namen, deine E-Mail-Adresse und einen Link zu deinem Profilbild übermitteln. Apple fragen wir nicht nach Name oder E-Mail; Apple gibt dennoch eine Kontonummer weiter. Warum: damit deine Firma dir gehört und auf einem anderen Handy geöffnet werden kann.
Spieldaten: Firmenname, Lkw, Fahrer, Standort, Aufträge, Lieferungen, Spielgeld, Belohnungen und Fortschritt. Warum: Das Spiel braucht sie. Du musst als Firmennamen nicht deinen echten Namen verwenden. Antworten auf Fragen unterwegs zählen wir für alle Spieler zusammen („die meisten Fahrer wählten das“); wer was gewählt hat, steht dort nicht.
Käufe: Die Zahlung übernimmt Apple oder Google; deine Karte sehen wir nie. Wir erhalten Produkt, Transaktionsnummer, Datum und Erstattungsstatus. Warum: um Gekauftes zu liefern, wiederherzustellen und Erstattungen zu bearbeiten.
Mitteilungen: Wenn du sie erlaubst, melden wir uns, wenn ein Lkw ankommt; diese Mitteilung stellt dein Handy selbst, an uns wird nichts gesendet. Außerdem abonniert dein Handy unsere Ankündigungen. Das Abo speichert der Mitteilungsdienst von Google zusammen mit Handymodell, Sprache, Zeitzone und App-Version. Du kannst sie jederzeit in den Einstellungen deines Handys abschalten.
Technische Protokolle: Unser Server speichert bei jeder Verbindung IP-Adresse, Zeit und Fehlerart. Warum: Sicherheit, Schutz vor Missbrauch und Fehlersuche.
Absturzberichte: Wenn das Spiel abstürzt oder ein Fehler auftritt, geht ein technischer Bericht an den Dienst Firebase Crashlytics von Google: die Stelle im Code, Handymodell, Betriebssystem, Spielversion und eine zufällige Installationsnummer. Name, E-Mail und Kontonummer stehen nicht darin. Warum: um den Fehler zu finden und zu beheben.
Werbung: Einige Belohnungen kannst du erhöhen, indem du eine kurze Werbung ansiehst; du musst es nie. Die Werbung liefert der Dienst AdMob von Google, und wir fordern nur nicht personalisierte Werbung an. Damit eine Werbung bereitsteht, verarbeitet Google auch schon vor dem Tippen deine IP-Adresse (daraus lässt sich deine ungefähre Gegend erkennen), eine nur für diese App geltende Nummer, technische Angaben zum Betrieb von Handy und Spiel und was du mit der Werbung machst. Warum: um Werbung zu zeigen, zu messen und Betrug zu verhindern. Am Ende der Werbung meldet Google unserem Server eine zufällige Nummer, in der weder dein Name noch dein Konto steht. Im Europäischen Wirtschaftsraum, im Vereinigten Königreich und in der Schweiz zeigen wir keine Werbung; dort wird Google nur gefragt, in welchem Land du bist.
Support: Wenn du uns schreibst, nutzen wir deine E-Mail-Adresse und Nachricht, um zu antworten.

3. Rechtsgrundlage
Konto, Spieldaten und Käufe: Erfüllung unseres Vertrags mit dir. Technische Protokolle und Absturzberichte: unser berechtigtes Interesse an einem sicheren und funktionierenden Spiel. Werbung: unser berechtigtes Interesse, das Spiel kostenlos anzubieten. Mitteilungen: deine Einwilligung. Finanzunterlagen: unsere gesetzlichen Pflichten.

4. Wer die Daten erhält
Wir verkaufen deine Daten nicht. Für Werbung erhält AdMob nur, was im Absatz „Werbung“ steht; Name, E-Mail und Firma werden nicht übermittelt. Diese Dienste betreiben das Spiel:
• Google (Firebase: Anmeldung, Datenbank, Server, Mitteilungen, Absturzberichte; Google-Anmeldung; Zahlungen über Google Play; Werbung über AdMob)
• Apple (Mit Apple anmelden; Zahlungen über den App Store)
Wenn das Gesetz es verlangt, geben wir Daten auch an Behörden weiter.

5. Wo die Daten liegen
Deine Spieldaten liegen in Rechenzentren von Google in Europa. Deine Anmeldedaten verarbeitet Google in den USA; für Mitteilungen und Absturzberichte kann Google auch Rechenzentren in anderen Ländern nutzen. Deine Daten werden daher auch außerhalb deines Landes verarbeitet. Verbindungen sind verschlüsselt.

6. Wie lange wir sie speichern
• Konto und Spieldaten: bis du dein Konto löschst.
• Buchungen im Spiel: 30 Tage.
• Technische Protokolle: höchstens 30 Tage.
• Absturzberichte: 90 Tage; danach beginnt Google mit dem Löschen.
• Nummer der Werbebelohnung: wird gelöscht, sobald du die Belohnung nimmst, sonst nach etwa einer Woche von selbst.
• Käufe: Auch nach dem Löschen bleiben ein nicht umkehrbarer Prüfwert der Transaktionsnummer, das Produkt und der Erstattungsstatus gespeichert. Sie enthalten weder Namen noch E-Mail noch Kontonummer und verhindern, dass dieselbe Zahlung zweimal verwendet wird.
• Support-Nachrichten: höchstens [Zeitraum] nach Abschluss.

7. Konto löschen
Im Spiel: Einstellungen → Konto → Konto löschen. Das geschieht sofort und lässt sich nicht rückgängig machen; Gold und LGC kommen nicht zurück, gekaufte Pakete lassen sich mit demselben Store-Konto wiederherstellen. Wenn du das Spiel nicht öffnen kannst: https://hansaglam.github.io/logisticore-legal/account-deletion/

8. Deine Rechte
Du kannst Auskunft, Berichtigung, Löschung oder eine Kopie deiner Daten verlangen und der Verarbeitung widersprechen. Schreib an ethemsincarbusiness@gmail.com; wir antworten innerhalb von 30 Tagen. Du kannst dich auch bei der Datenschutzbehörde deines Landes beschweren.

9. Kinder
LogistiCore richtet sich nicht an Kinder unter 13 Jahren und sammelt wissentlich keine Daten von ihnen. Wenn du glaubst, dass dein Kind uns Daten gegeben hat, schreib uns, und wir löschen sie.

10. Änderungen
Wenn wir diesen Text ändern, aktualisieren wir das Datum und kündigen wichtige Änderungen auch im Spiel an.
```

## Yalnız kullanım ölçümü açılırsa eklenecek

Bugün kapalı. `AnalyticsUpload.Enabled` açılırsa birinci bölüme dokunulmaz, ikinci bölüme şu eklenir. **Avrupa'daki oyuncuya ölçümden önce izin sorulması gerekir; oyunda bugün böyle bir soru yok.** Bu yüzden önerim v2.0'da kapalı kalması: App Store Connect ve Play Console geri dönüş oranlarını kendi başlarına gösterir.

```text
Kullanım ölçümü: İznin varsa oyunun açılışını ve son oynadığın günden bu yana geçen gün sayısını Google Analytics for Firebase ile ölçeriz. Google buna telefon modeli, işletim sistemi, dil, ülke ve rastgele bir kurulum numarası ekler. Reklam kimliği kullanılmaz.
```
