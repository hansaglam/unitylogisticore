# Piyasa araştırması: oyuncular ne istiyor (27 Aralık 2026)

Yayın öncesi son bakış. 12 benzer mobil oyunun 2026 tarihli 185 Google Play yorumu okundu, 57'si Türkçe. App Store ve Reddit metinlerine bu ortamdan ulaşılamadı. Sayılar bu 185 yorumdaki kabaca sıklıktır; bilimsel örneklem değildir.

## Kısaca

Bu türde oyunlar en çok dört şeyden ceza alıyor: ilerlemenin parayla kilitlenmesi, zorla reklam, uzun bekleme ve açılmayan ya da çöken oyun. Bizim tasarımımız ilk üçünden zaten uzak. Eksiklerimiz oyuncuya ulaşma ve güven tarafındaydı: destek yolu, şirketin kaybolmaması, sunucu yokken dürüst mesaj. Üçü de bu turda eklendi.

## Oyuncu isteği ve bizdeki karşılığı

| # | İstek | Yorum | Bizde |
| --- | --- | --- | --- |
| 1 | İlerleme parayla kilitlenmesin | 19 | Her şehir LGC ile de açılır; paketler isteğe bağlı |
| 2 | Zorla ya da uzun reklam olmasın | 16 | v2.0'da reklam yok |
| 3 | Bekleme kısa olsun | ~13 | İlk işler kısa. İnşaat süreleri canlıda izlenmeli |
| 4 | Çok tırda tek tek uğraşmayayım | büyük filolar | En çok dört tır; İşler ekranı sıradaki boş tıra kendi geçer |
| 5 | Oyun açılsın, çökmesin, kesinti söylensin | ~10 | **Eklendi:** "Bağlantı yok" kartı ve yeniden dene |
| 6 | Ne zaman döneceğimi söyle | Transit King'de +679 beğeni | **Eksik:** tır vardığında telefon bildirimi. Paket onayı ister |
| 7 | Hesabım kaybolmasın | | **Eklendi:** misafire giriş hatırlatması |
| 8 | Daha çok tır, süsleme, derinlik | | Yol haritasında (tır süsleme, yeni iş kolları) |
| 9 | Türkçe ve 81 il | | Var; mağaza metninde ikinci sırada |

## Bu turda eklenenler

1. Ayarlar'da **Yardım** kartı: oyuncu numarası, kopyala, destek e-postası, gizlilik bağlantısı.
2. Misafir oyuncuya, şirketi büyüyünce **bir kez** giriş hatırlatması.
3. Bağlantı ve sunucu kesintisinde **dürüst kart** ve yeniden dene.
4. **Pil tasarrufu:** düşük pil modunda ya da dokunulmadığında kare hızı düşer.
5. Mağaza metni "zorla reklam yok" ile başlıyor ([metin](../release/metinler/magaza-metni.md)).

## Karar bekleyen öneriler

| Öneri | Neden | Ne gerekiyor |
| --- | --- | --- |
| Tır vardığında telefon bildirimi | En çok beğeni alan istek | Unity paketi (`com.unity.mobile.notifications`) onayı |
| Çökme raporu | Yayından sonra neyin bozulduğunu görmek | Firebase Crashlytics onayı ve gizlilik metnine bir satır |
| "Haftalık sıralama Ocak'ta dönüyor" yazısını yumuşatmak | Tutulmayan tarih kötü yoruma döner | Sahibin kararı |
| Yayını kademeli açmak | Hata az kişiye değer | Play Console'da yüzde seçmek |
| Dört tırı da alan oyuncuya yeni hedef | Uzun oynayan sıkılmasın | v2.1 planı |

## Yapmayacaklarımız

Zorla reklam, parayla rastgele kutu, ilk günde saatlerce bekleme, satın almayı görev yapmak, çalışmayan özelliğe düğme koymak.

## Karşılaştırma sayıları

| Grup | 1. gün | 7. gün | 30. gün | Kaynak |
| --- | --- | --- | --- | --- |
| Türkiye, bütün oyunlar, 2026 ilk yarı | %20 | %6 | %1 | [Adjust özeti](https://gamedevreports.substack.com/p/adjust-the-mobile-market-of-turkiye-58c) |
| Dünyada en iyi dörtte bir | ~%30 | %6–7 | %1,6–1,8 | GameAnalytics |
| Yönetim ve boşta kazanma oyunları | %40+ | %8–12 | ~%6 | AppQuantum |

İlk hedef önerisi: 1. gün %30, 7. gün %8. App Store Connect ve Play Console bunu kendileri gösterir.

## Yayın kuralları (27 Aralık'ta okundu)

- **Google kapalı test:** 13 Kasım 2023'ten sonra açılmış kişisel hesaplarda 12 kişiyle 14 gün ([Google](https://support.google.com/googleplay/android-developer/answer/14151465)). Hesabın türü ve tarihi kontrol edilmeli.
- **Hedef API 36** ([Google](https://support.google.com/googleplay/android-developer/answer/11926878)).
- **Billing Library 8 ve üstü**, 1 Kasım 2026'dan beri zorunlu ([Google](https://developer.android.com/google/play/billing/deprecation-faq)). Unity IAP 5.3.1 **8.3.0** getiriyor: uygun.
- **16 KB bellek sayfası** ([Google](https://developer.android.com/guide/practices/page-sizes)); 1 Şubat 2027'den sonra güncellemeler engellenir. 25 Aralık deneme dosyalarındaki 13 kütüphanenin hepsi uygun.
- **Apple:** Xcode 26 ve iOS 26 SDK; yeni yaş anketi (son tarih 12 Ocak 2027); satın alma varsa geri yükleme düğmesi (var); Avrupa'da satış için tüccar bilgisi (onayı haftalar sürebilir).
- **Türkiye:** 1 Mayıs 2026 yasası ([Resmî Gazete](https://www.resmigazete.gov.tr/eskiler/2026/05/20260501-1.htm)); hukukçu bakmalı.
