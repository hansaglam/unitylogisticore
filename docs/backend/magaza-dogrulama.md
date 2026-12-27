# Mağaza doğrulaması: Apple ve Google

27 Aralık 2026. Sunucunun gerçek mağazalara soracağı sorular yazıldı ve uydurma kanıtlarla denendi. **Hiçbir yere bağlanmadı, hiçbir anahtar yok, oyunda açık değil.** Canlı derlemede de yalnız siz `--apple-store` ya da `--google-store` derseniz açılır (`docs/release/canli-kurulum.md`). Kurallar `STORE_PURCHASE_CONTRACT.md` §4, §6 ve §7'de. Kod: `storeApple.ts`, `storeGoogle.ts`, `storeReal.ts`.

## Sunucu ne sorar

| | Apple | Google |
|---|---|---|
| Telefondan gelen kanıt | Apple'ın imzaladığı işlem kaydı | Yalnız satın alma belirteci |
| Satın alma gerçek mi | İmza, Apple'ın kök sertifikasına kadar burada denetlenir. Kanıt 5 dakikadan eskiyse Apple'a da sorulur | Google Play'e sorulur (`purchases.productsv2`) |
| Nelere bakılır | Uygulama, ürün, tür, adet, gerçek ya da deneme alımı, iade, kimin aldığı (Aile Paylaşımı kabul edilmez) | Ürün, adet, durum (ödendi, bekliyor, iptal), deneme alımı mı, kaç adedi iade edilmiş |
| İade oldu mu (günde en çok bir kez) | "Get Transaction Info"; satın alma kaydındaki ortamın mağazasına (gerçek ya da deneme) | Aynı satın alma sorusu |

- **Eski kanıt bugünü anlatmaz** (27 Aralık). Apple'ın imzaladığı kayıt, imzalandığı andaki durumu gösterir. İadeden önce saklanmış bir kayıt sonradan gönderilirse sunucu Apple'a sorar ve iadeyi görür; ürün verilmez. Yeni yapılan alım kimseyi beklemez.
- Mağaza 5 saniyede cevap vermezse, anahtar yanlışsa ya da eksikse o mağaza kapalı sayılır (`STORE_UNAVAILABLE`). Oyuncunun ödemesi kaybolmaz; mağaza satın almayı yeniden bildirir.
- İade sorusuna cevap gelmezse soru bir saat sonra yinelenir, her çağrıda değil.
- Sahte, bozuk ya da başka uygulamaya ait kanıt reddedilir (`STORE_EVIDENCE_INVALID`).
- Sunucu günlüğüne yalnız sorunun türü yazılır (ör. "izin reddedildi"). Kanıt, işlem numarası, anahtar ve mağazanın cevabı yazılmaz.

## "Teslim edildi" bilgisini kim verir

**Telefondaki mağaza kütüphanesi**, sunucumuz "verdim" dedikten sonra. Sunucu bunu mağazaya kendisi söylemez.

Bu bilgi hiç gitmezse:

- **Google:** 3 gün sonra parayı kendiliğinden iade eder ve satın almayı iptal eder (test hesaplarında 3 dakika). Sunucumuz bunu günlük soruda görür, verilen şehirleri, LGC'yi ve Altın'ı geri alır. LGC harcanmışsa yetmeyen kısım borç kalır.
- **Apple:** satın alma bekler ve oyun her açıldığında yeniden bildirilir. Kendiliğinden iade yoktur.

Oyuncu oyunu yeniden açarsa aynı kanıt yeniden gider, ikinci kez bir şey verilmez ve bilgi mağazaya ulaşır. Bu yüzden sunucudan onay göndermek v2.0'da şart değil. Google bunu yine de öneriyor, çünkü bağlantısı kopan oyuncunun parası boşuna iade edilmez; sonra eklenebilir.

## Sizin açacağınız anahtar ve izinler

**Apple** (Hesap sahibi ya da Admin):

1. App Store Connect → Users and Access → Integrations → **In-App Purchase** → anahtar oluşturun.
2. Dosya (`.p8`) **yalnız bir kez indirilir**. Aynı sayfadan anahtar numarasını (Key ID) ve Issuer ID'yi not edin.
3. Dosya kaybolursa ya da başkasının eline geçerse o anahtarı iptal edip yenisini açın.

**Google** (anahtar dosyası yok, sunucu kendi hesabıyla sorar):

1. Google Cloud'da **Google Play Developer API**'yi açın.
2. Canlı sunucunun çalıştığı hizmet hesabının e-postasını Play Console → Users and permissions → **Invite new users** ile ekleyin.
3. Yalnız bu uygulama için iki izin verin: "View financial data, orders, and cancellation survey responses" ve "Manage orders and subscriptions".

## Nerede saklanır

Secret Manager'da, canlı geçiş günü. Repoya, mesaja ya da e-postaya konmaz. Canlı derleme yalnız açtığınız özelliğin anahtarını ister; olmayan bir anahtarı isteyen derleme yüklenmez.

| Önerilen ad | İçinde ne var |
|---|---|
| `APPLE_IAP_PRIVATE_KEY` | `.p8` dosyasının tamamı |
| `APPLE_IAP_KEY_ID` | Anahtar numarası |
| `APPLE_IAP_ISSUER_ID` | Issuer ID |

Google için saklanacak bir şey yok. Uygulama kimliği gizli değildir, ayardan gelir.

## Gerçek deneme alımı olmadan bilinemeyenler

1. **Apple, ilk sürüm yayınlanmadan gerçek mağaza sorusuna cevap veriyor mu?** Geliştiriciler "yayından önce reddediyor" diye yazıyor; Apple'ın belgesi bunu söylemiyor. Doğruysa TestFlight'ta alım çalışır, iade görünmez.
2. Telefondan gelen Apple kanıtının boyu. Apple'ın gerçek sertifikalarıyla yaklaşık 5.400 karakter ölçtüm; sınır 7.000.
3. Google belirtecinin boyu ve harfleri. Google üst sınır yazmıyor; bizde en çok 2000 karakter kabul ediliyor.
4. Paket iade edilip yeniden alınınca ya da başka telefonda geri yüklenince Apple'ın ilk işlem numarasının ne olduğu.
5. Tüketilen üründe (Altın) iade, tek işlem sorusunda görünüyor mu? Belgeden öyle anlaşılıyor, açık bir cümle yok. Görünmezse iade geçmişi sorusu eklenir.
6. Google'da "geri al" seçilmeden yapılan iade. Google kalan adedi 0 yazarsa kod bunu tam iade sayar. Google 0'ı hiç yazmazsa iade görünmez. Denemede alanın nasıl geldiğine bakılır.
7. Google izinlerinin ne kadar sürede etkin olduğu.
8. Google belirtecinin son harfi değiştirilince Google'ın onu reddettiği. Reddetmezse aynı ödeme iki kez işlenebilir; o zaman sipariş numarası da denetlenir.

**Ücretsiz deneme alımları gerçek şehir ve Altın verir.** TestFlight'taki ve Google'ın test hesaplarındaki alımlar canlı sunucuda da işlenir, çünkü Apple uygulamayı böyle inceler. Bu yüzden TestFlight'ın herkese açık bağlantısını açmayın ve test hesaplarını yalnız tanıdığınız kişilerle sınırlayın.

**Deneme sırası:** iki mağazada birer Altın ve birer paket alın. Sonra Apple'da deneme iadesi isteyin (sebep olarak Other seçip `GRANT_PRORATED` yazınca yarım iade olur). Google'da Play Console'dan "geri al" seçerek iade edin ve yavaş test kartıyla bekleyen ödemeyi deneyin.

## Kaynaklar

- Apple: [işlem kaydı](https://developer.apple.com/documentation/appstoreserverapi/jwstransactiondecodedpayload), [sertifika sırası](https://developer.apple.com/documentation/appstoreserverapi/jwsdecodedheader), [işlem sorusu](https://developer.apple.com/documentation/appstoreserverapi/get-transaction-info), [iade oranı](https://developer.apple.com/documentation/appstoreserverapi/revocationpercentage), [iade denemesi](https://developer.apple.com/documentation/storekit/testing-refund-requests), [anahtar açma](https://developer.apple.com/help/app-store-connect/configure-in-app-purchase-settings/generate-keys-for-in-app-purchases/), [kök sertifikanın parmak izi](https://support.apple.com/en-us/126047), [Apple'ın kendi kütüphanesi](https://github.com/apple/app-store-server-library-node)
- Google: [satın alma sorusu](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2), [3 gün kuralı](https://developer.android.com/google/play/billing/lifecycle/one-time), [güvenlik](https://developer.android.com/google/play/billing/security), [izinler](https://developers.google.com/android-publisher/getting_started), [deneme](https://developer.android.com/google/play/billing/test/one-time), [sunucu hesabının belirteci](https://docs.cloud.google.com/run/docs/container-contract)
