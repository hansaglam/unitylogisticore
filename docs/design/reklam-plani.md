# Ödüllü reklam planı

29 Aralık 2026. **Sahip onayladı ("Evet, başla"): üç reklam, önce deneme projesinde.** Sahibin isteği: "reklamları eklemedik ama ekstra olarak onu da halledelim." Aynı gün gerçek ekranları görüp "Evet, koy" dedi: ana projede, anahtarı kapalı. Kararlar: [yil-sonu-plani](yil-sonu-plani.md) "29 Aralık kararları". Kurallar: `docs/api-contracts/AD_REWARD_CONTRACT.md`.

## Değişmeyen kurallar

- Reklam yalnız oyuncu düğmeye basınca açılır. Araya giren reklam ve sürekli duran bant yok (mağaza metni "zorla reklam yok" diyor).
- Ödülü sunucu verir. Telefonun "izledim" demesi yetmez; Google'ın sunucumuza gönderdiği imzalı onay beklenir.
- Reklam Şirket Puanı ve Altın vermez.
- Reklam hazır değilse düğme görünmez. Yarıda kesilen ya da yüklenmeyen reklam hak düşürmez.

## Reklam yerleri: bütün oyunun taraması

Ölçü: oyuncu o anda gerçekten bir şey istiyor mu, günde kaç kez karşısına çıkıyor, ekonomiyi ne kadar oynatıyor, başka bir kuralı bozuyor mu.

### v2.0'daki üç yer (günde en çok 3 reklam)

| Yer | Oyuncu ne kazanır | Günde | Neden |
| --- | --- | --- | --- |
| **Kilitli şehir paneli** | Şehri yarı LGC'ye açar: 6.200 yerine 3.100, en pahalısı 24.800 yerine 12.400 | 1 şehir | Sahibin 25 Aralık kararı (o gün v2.1'e yazılmıştı). En güçlü an: oyuncu şehri istiyor, parası yetmiyor. 1. gün kasası yaklaşık 4.845 LGC; ilk şehir reklamla ilk gün açılabilir |
| **Günlük giriş ödülü** | O günün LGC'si 2 kat (1.000–10.000). 7. gündeki 5 Altın katlanmaz | 1 | 9 Aralık kararı. Ekran belli, sınırı doğal |
| **"Yokken kazandın" kartı** | Aldığı tutar bir kez daha, **en çok 10.000 LGC** | 1 (eski öneri 3) | Büyük tesiste tek alım on binlerce LGC olabiliyor (5 bekleme yeri: saatte en çok 15 yük × 500 LGC, müdürle 8 saat, maaştan önce 60.000). Günde 3 kez 2 kat ekonomiyi şişirir; sınırsız bir kez de az oynayanın kasasını %62 büyütüyor |

10.000 LGC sınırı 29 Aralık'ta yapılan 30 günlük hesaptan çıktı (sahibe açıkça söylenir, değiştirilebilir). 30. gün kasası, reklamsız → iki katlama reklamı her gün izlenince:

| Oyuncu | Reklamsız | Sınırsız | Sınır 10.000 |
| --- | --- | --- | --- |
| Az oynayan | 926 bin | 1,50 M (+%62) | 1,32 M (+%43) |
| Ortalama | 3,04 M | 3,73 M (+%23) | 3,44 M (+%13) |
| Çok oynayan | 6,77 M | 7,53 M (+%11) | 7,18 M (+%6) |

Seviyeler değişmiyor. Düğmede "2 kat" değil gelecek tutar yazar.

Şehir indiriminin kuralları:
- Seviye şartı aynen kalır; reklam yalnız LGC fiyatını yarıya indirir. Altınla açmanın üstünlüğü (seviye beklemeden, istediği kadar, hemen) korunur.
- İlk sevkiyat bonusu değişmez (tam fiyatın %25'i).
- **Kapatılacak açık:** bugün paketteki şehir zaten LGC ile açıksa oyuncuya o şehrin tam fiyatı veriliyor (`storeModel.cityCredit`). Yarı fiyata açılan şehir için tam fiyat verilirse oyuncu ödediğinin iki katını geri alır. Sunucu ödenen tutarı saklar, paket karşılığı **ödenen tutar** olur (Altınla açılan şehirde 10 Altın'ın dönmesiyle aynı mantık).
- Etkisi: 73 şehrin toplamı 942.400 LGC, yani indirimle en çok 471.200 LGC, o da en az 73 güne yayılır. Ortalama oyuncunun 30. gün kasası yaklaşık 3 milyon. İleride küçük, ilk günlerde değerli.

### Yayından sonraki ilk güncelleme için adaylar

| Yer | Oyuncu ne kazanır | Günde | Not |
| --- | --- | --- | --- |
| **Teslimat ödülü alındıktan sonra** | O teslimatın ödülüne +%50 | 3 | En çok görülen an, izlenme en çok buradan gelir. Kaba hesap: ilk gün gelire yaklaşık %12, sonra %6. Önce ekonomi hesabı; teslimat kartı bugün dolu, düğmenin sığması denenmeli |
| **İşler listesi bitince** | Sıradaki listeyi beklemeden getirir | 1–2 | Liste 20 dakikada bir geliyor; boş tırı olan oyuncu için değerli. Ama fazladan iş fazladan Şirket Puanı demek: haftalık sıralama gelmeden önce sahibin kararı gerekir |
| **Günlük görevler** | Beğenmediği bir görevi değiştirir | 1 | Para vermez, ekonomiyi bozmaz |
| Mağaza'da günün küçük hediyesi | 1.000–1.500 LGC gibi sabit tutar | 1 | Oyuncuyu Mağaza'ya getirir. İçeriği yazılı ve sabit olur, rastgele kutu olmaz |

### Önerilmeyenler

| Yer | Neden |
| --- | --- |
| Teslimatı 30 dakika hızlandırma (eski plan) | Eski sürelere göre yazılmıştı. Bugün teslimat ortalama 2,5–7 dakika; reklamı izlemek neredeyse beklemek kadar sürer |
| İnşaat hızlandırma | Bir şirket bütün oyunda en çok 4 inşaat yapar (3 rampa, 1 soğuk oda; 3–45 dk) |
| İnşaat iptalinde %100 iade | Aynı sebep. Kodu hazır, gizli kalır |
| Yol anında bedelsiz cevap | "Her cevabın bir bedeli olsun" kararını bozar (27 Aralık) |
| Reklamla Altın | Altın satılıyor, kaynakları sayılı (25 Aralık) |
| Araya giren reklam, sürekli bant, açılışta reklam | Oyuncunun en çok şikâyet ettiği ikinci konu ([araştırma](piyasa-arastirmasi.md)); mağaza metnimiz "zorla reklam yok" diyor. Bant haritayı ve dokunma alanlarını da kapatır |

## Sağlayıcı: AdMob

- Eski oyun AdMob kullanıyordu, hesap var. Firebase ile aynı şirket; imzalı sunucu onayı var.
- Elenen: Unity LevelPlay. Birden çok reklam ağını yarıştırır ve ileride geliri artırabilir, ama yeni hesap, her ağ için ek paket ve Unity'ye yeni veri yolu demek (27 Aralık'ta Unity'ye veri göndermemeyi seçtik).
- **Eklenti sürümü 11.5.0** (3 Eylül 2026, `GoogleMobileAds-v11.5.0.unitypackage`, GitHub `googleads/googleads-mobile-unity`, 2,1 MB). 11.6.0 ve sonrası yardımcı paketi `com.unity.external-dependency-manager` 2.1.x olarak getiriyor; bizde Firebase'in kullandığı `com.google.external-dependency-manager` 1.2.186 var, ikisi yan yana kurulursa çakışır. 11.5.0 `com.google` olanı istiyor (1.2.187; bizdekiyle denenecek). En yeni sürüme Firebase paketleriyle birlikte, ayrı bir işte geçilir.
- 11.8.0 iPhone'da hata nesnesine geç bakınca çökmeyi düzeltiyor. 11.5.0'da kodumuz bu nesneyi saklamaz, metnini hemen alır.

## Apple, Google ve Avrupa

- Eski oyun Eylül 2026'da Apple'dan 5.1.2(i) reddi almıştı: Google'ın izin formu iPhone'da açılıyordu. **iPhone'da izin formu da takip izni penceresi de açılmaz**, yalnız kişiselleştirilmemiş reklam istenir.
- **Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de** kişiselleştirilmemiş reklam için bile oyuncunun izni gerekiyor (https://support.google.com/admob/answer/9760862); formsuz yalnız "sınırlı reklam" kalıyor. v2.0'da o ülkelerde reklam düğmesi hiç görünmez; ödüller reklamsız hâliyle aynıdır.
- Ülke kontrolü Google'ın kendi izin denetimiyle yapılır, form açılmaz. **Tuzak:** AdMob konsolunda Avrupa mesajı kurulmamışsa denetim her ülkeye "izin gerekmez" der. Mesaj konsolda yayımlanmadan reklam anahtarı açılmaz. Denetim hata verirse düğme gizlenir.
- Reklam kimliği kapalı kalır (`AD_ID` izni manifest'ten çıkarılı, 27 Aralık).
- Eklenti kuruluyken uygulama kimliği boşsa oyun açılışta çöker. Anahtar kapalıyken de kimlik build'de bulunmalı; geliştirmede Google'ın deneme kimliği kullanılır. Gerçek kimlik build kontrolüne eklenir.

## Nasıl çalışır

1. Oyuncu reklam düğmesine basar ("Reklam izle, yarı fiyatına aç" gibi). İstemci sunucudan izin ister; sunucu günlük hakkı kontrol eder ve tek kullanımlık rastgele bir numara verir (içinde hesap bilgisi yok).
2. İstemci bu numarayı reklama yazar ve reklamı açar.
3. Reklam bitince Google sunucumuza imzalı onay yollar. Sunucu imzayı Google'ın açık anahtarıyla doğrular (anahtar en çok 24 saat saklanır), numarayı "izlendi" yapar. Aynı onay ikinci kez gelirse bir şey değişmez.
4. İstemci ödülü bu numarayla alır; sunucu numarayı tüketir ve reklam payını ayrı defter satırına yazar. Onay gecikirse oyuncu "ödülün onaylanıyor" görür, hak kaybolmaz.

**Katlanan ödüllerde sıra:** oyuncu önce normal ödülünü alır, reklam sonra teklif edilir ve payı ayrıca gelir. Böylece reklam sorunu asıl ödülü hiç bekletmez ve bugünkü ödül komutları değişmez. Şehirde ise onay, açma komutundan önce gerekir.

Yeni olan: sunucunun dışarıya açık ilk adresi (Google'ın çağırdığı). Yalnız imzası doğru isteği işler; ayrı güvenlik denetiminden geçer.

## Anahtar

Yeni `ClientLaunchSwitches.RewardedAds`, kapalı gelir; sunucudaki komutlar da canlıda kapalı listede başlar. **Reklam yayını geciktirmez:** hesap ya da mağaza formları yetişmezse v2.0 reklamsız çıkar, sonra bir güncellemeyle açılır.

## Sıra

1. Sözleşme (`docs/api-contracts/AD_REWARD_CONTRACT.md`) ve ekonomi hesabı.
2. Sunucu: izin, imza doğrulama, 2 kat ödeme, şehir indirimi ve paket karşılığının ödenen tutara bağlanması; yerel denemede sahte Google imzası.
3. Eklenti önce deneme projesinde: Firebase ile çakışma, Android build, boyut farkı.
4. Oyundaki üç düğme, üç dil, gerçek oyun ekranlarıyla onay.
5. Ana proje, mağaza formları ve gizlilik taslağı; iPhone'da deneme.

1–5 yapıldı (29 Aralık). Kalan: gerçek Google reklamı, gerçek telefon, Mac'te iPhone derlemesi ve sahiplerin AdMob adımları.

## Sahiplerden gerekenler

- AdMob hesabı duruyor mu, iki uygulama kayıtlı mı; ödeme ve vergi bilgisi dolu mu.
- iPhone ve Android için **birer** ödüllü reklam birimi (üç düğme aynı birimi kullanır, hangi düğme olduğunu sunucunun numarası bilir). Sunucu adresi canlı geçişte yazılır.
- AdMob → Privacy & messaging: Avrupa mesajı yayımlanır.
- Geliştirici sitesine `app-ads.txt`.
- Formlar: Play'de "Reklam içeriyor: Evet"; Data safety ve App Privacy'ye reklam satırları (IP'den yaklaşık konum, cihaz kimliği, reklam verisi, kullanım). "Takip" yine **Hayır**; son karar formu dolduranındır.
- Gizlilik politikasına AdMob bölümü geri gelir.

## Kaynaklar (29 Aralık 2026'da okundu)

- https://github.com/googleads/googleads-mobile-unity/releases ve etiketlerdeki `package.json` (11.5.0, 11.6.0)
- https://developers.google.com/admob/unity/ssv
- https://developers.google.com/admob/unity/privacy
- https://support.google.com/admob/answer/13554020
- https://developers.google.com/admob/unity/privacy/play-data-disclosure
- https://developers.google.com/admob/ios/privacy/data-disclosure
- Eski oyun: `logisticoreyeni/docs/release-audit/APPLE_5_1_2_IOS_UMP_REMOVAL.md`
