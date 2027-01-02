# "Ödülünü al" rehberi

Sahibin isteği (2 Ocak 2027): "ödüller ve görevler için yönlendirme yapalım, ödülü al gibi, başlangıçta alışsın oyuncu."

**Duygu:** "Beni bekleyen bir şey var" → "aldım, benim oldu" → "yarın da geleyim".

Ödül miktarları ve kuralları değişmedi. Rehber hiçbir şeyi kendisi almaz, düğmeye oyuncu basar.

## Üç kısa ders (her biri bir kez)

| Ders | Ne zaman | Oyuncu ne görür |
| --- | --- | --- |
| İlk kazanç | İlk tır varınca, haritada | Halka "Ödülü al" düğmesinde: "İlk kazancın hazır" |
| Günlük ödül | İlk teslimattan sonra haritada; oyuncu Şirket'e kendisi girerse hemen | Halka önce Şirket sekmesinde, sonra "Günlük ödüller" kartında, sonra ödülün düğmesinde. Ödül alınınca son söz: "Bugünün görevleri: birini bitirince ödülünü buradan alırsın" |
| İlk görev | İlk görev bitince | Halka Şirket sekmesinde, kartta, sonra görevin "Al" düğmesinde |

- "Geç" o dersi kalıcı kapatır.
- Başka bir pencere açıkken çıkmaz; seviye, hediye ve bildirim pencereleri önce gelir.
- Bu ödülü daha önce kendisi almış oyuncuya ve 3. seviyeyi geçmiş şirkete çıkmaz. Yeni şirket kuran baştan görür.

## Hep kalan işaretler

- **Şirket sekmesinde kehribar sayı:** bekleyen günlük ödül ve görev sayısı. Şirket ekranındayken görünmez, orada kart söyler.
- **Haritadaki "Sonraki hedef" kartı:** ödül beklerken ilk sırada "Günlük ödülün hazır" ya da "Görev ödülün hazır". Dokununca Şirket açılır, günlük ekranı kendiliğinden gelir. İlk teslimattan önce çıkmaz.

## Nasıl çalışır

Sayılar sunucunun `getMyDailyState` cevabındandır (`DailyWaiting`). Haritada bu okuma şirket hazır olunca, teslimat toplanınca, ekrana dönünce ve gün değişince yapılır; iki okuma arasında en az 15 saniye vardır. Yeni sunucu çağrısı yok. Rehber `RewardGuide`, ilk iş rehberiyle aynı görünümü `GuideStrip`'ten alır.
