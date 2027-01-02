# Telefon notları: düzeltme ve geliştirme planı

2 Ocak 2027. **Sahip onayladı (2 Ocak).** **Oyunda (2 Ocak gecesi):** Paket 1'in tamamı, 2.2 (rampa ve forklift), 2.3 (yeni şehir XP'si) ve 2.4 (ikinci tır hediye). 2.6 (Tesis'in boyası) 2 Ocak akşamı girdi. Sunucu yüklemesi ve yeni sürüm bekliyor. Sırada 2.1 ve 2.5. Yöneticinin kendi gördükleri değiştirilmez, [ayrı listeye](gorduklerim.md) yazılır ve plan bitince birlikte bakılır. İki sahibin iç testte (Android 200, iPhone 2) bulduğu 12 madde ve Ethem'in plaka tasarımı tek sırada. Sebepler kodda arandı, telefonda denenmedi.

**İlke (sahip, 2 Ocak):** oyuncuya her zaman bir duygu yaşatmalıyız. Her işin başında oyuncunun ne hissedeceği yazar.

## Kısa özet

| Sıra | Paket | Oyuncu ne hisseder | Sunucu yüklemesi |
| --- | --- | --- | --- |
| 1 | Hatalar ve küçük eksikler | "Bu oyun beni tanıyor, bana haber veriyor" | Evet |
| 2 | İlk saat: tesis, yolculuk, hızlı seviyeler | "Burası benim depom, şoförüm beni arıyor" | Evet |
| 3 | Tır yerinde kalır, dönüş yükü, pazarlık | "Tırım orada, şimdi ne yapsam?" | Evet |
| 4 | Şirket arması | "Bu tabela benim" | Evet |
| 5 | Özel plakalar (v2.1, haftalık sıralamayla) | "Herkes benim plakamı görüyor" | Evet |
| Yanında | Mağaza ve reklam | — | Evet, sizin adımlarınızdan sonra |

Öneri: 1, 2 ve 3 yayından önce. 3 oyunun temel kuralını değiştirir; yayından sonra değişirse oyuncu alıştığı düzeni kaybeder. 4 yetişmezse ilk güncellemeye kalabilir. 5, Ethem'in kararıyla haftalık sıralamayla birlikte gelir; yalnız ücretsiz standart plaka şimdi yapılır (1.5).

## Paket 1: Hatalar ve küçük eksikler

### 1.1 Android'de "Tırın varıyor" bildirimi
- **Duygu:** merak. Telefon cebindeyken tırı aklına gelir.
- **Sebep:** bildirim eklentisi oyunun Android'deki açılış ekranını adından tanıyamıyor ve bildirimi hiç kurmuyor.
- **Yapılacak:** eklentinin ayarına o ekranın adı yazılır. Yeni sürüm (201) gerekir.
- **Yanında:** izin reddedildiyse Ayarlar'daki anahtar "açık" görünmez, telefonun kendi ayarına götüren bir satır çıkar.
- **iPhone (sahip, 2 Ocak: orada da gelmiyor):** sebep başka. Firebase, izin sorusunun cevabını değil, telefonun Apple'a kaydının sonucunu bekliyor; kayıt olmayınca oyun izin verilmemiş sanıyordu. Artık izne telefonun kendi ayarından bakılır. iPhone'da ancak 3. sürümle denenebilir.
- **Duyurular** (elle gönderilen) iPhone'da APNs anahtarı ister; bu sizin adımınız.

### 1.2 Eski oyuncunun Kurucu ödülü
- **Duygu:** hatırlanmak. "Beni unutmamışlar."
- **Sebep:** ödül, hesabın ilk şirketi kurulurken verilir. Android'de önce misafir başlandı; misafirin şirketi kurulmuştu, sonradan yapılan Google girişi bir şey vermedi.
- **Yapılacak:**
  - Karşılamada en üstte "Eski oyuncu musun? Kurucu ödülün hesabında bekliyor" yazar ve giriş düğmeleri öne çıkar.
  - Misafir sonradan eski hesabıyla girince çıkan pencerede ana düğme hesaba geçmek olur, ödül orada yazar. Misafir şirkete ne olacağı da açıkça yazar.
- **Açık soru:** Google ile girerken "Bu hesabın zaten bir şirketi var" penceresi çıktı mı? Çıkmadıysa o Google hesabı eski oyunda kayıtlı değil demektir ve ödül hakkı yoktur.
- **Sınır:** eski oyuna Apple ile girmiş oyuncu Android'de aynı hesabı açamaz; Android'de Apple düğmesi yok.

### 1.3 İş bitince kazanılan XP
- **Duygu:** ilerliyorum.
- **Sebep:** karta hiç konmamış; sunucu yalnız toplam XP'yi gönderiyor.
- **Yapılacak:** sunucu kazanılan XP'yi de gönderir. Kartta "+14 XP" yazar, XP seviye rozetine uçar, çubuk dolar.

### 1.4 Şirket adı
- **Duygu:** sahiplenme. Oyundaki ilk karar oyuncunun kendi adı olur.
- **Sebep:** alan çalışıyor (klavye açılıyor), ama içinde hazır bir ad ve yenileme simgesi olduğu için hazır liste gibi duruyor.
- **Yapılacak:** alan boş gelir, klavye kendiliğinden açılır, altında üç öneri küçük düğme olarak durur. Mevcut şirketler adını bir kez ücretsiz değiştirir, sonraki her değişiklik 10.000 LGC. "Sonradan değiştirilemez" yazısı kalkar.

### 1.5 Standart plaka (ücretsiz, her tırda)
- **Duygu:** gerçeklik. Kendi şehrinin plakası tırda.
- **Sebep:** plaka `06 LX 001` biçiminde. X bilerek seçilmişti: Türk plakasında olmadığı için hiçbir gerçek araçla eşleşmiyor.
- **Yapılacak:** `06 LC 01`. Önceki önerim `06 LC 001` gerçek bir aracın plakası olabilirdi; gerçek plakalarda iki harften sonra üç ya da dört rakam gelir, iki rakam gelmez. Eski tırlar da böyle görünür, kayıtları değişmez.
- **Görünüş:** düz yazı yerine Ethem'in "Standart" tasarımı: beyaz plaka, solda mavi bant. Filo'da, İşler'de ve yol kartlarında çıkar. Banttaki "TR" merkezin ülkesinden gelir, çünkü oyun ileride başka ülkelere de açılacak. Oyundaki Barlow yazı tipiyle yapılır, yeni dosya gerekmez.

### 1.6 Apple ile giriş
Ethem düzeltti; iPhone'da 2. sürümde çalışıyor. Yapılacak iş yok.

## Paket 2: İlk saat

### 2.1 Mini oyunlar
- **Duygu:** huzur ve gurur. "Burası benim depom, ben topladım."
- **Rafları topla** (1. seviye) ve **Dorseyi doldur** (2. seviye), günde en çok 4 ödüllü tur, tur başına 10 XP. Kendi depomuz, kendi yüklerimiz, kendi seslerimiz. Süre, can ve kaybetmek yok.
- **Rafları topla:** karışık raflardaki kolileri türüne göre ayırırsın. Yalnız öndeki koli alınır, forklift taşır; bir raf tek türle dolunca tamamlanır. Merkez şehrinin yükleri daha sık gelir.
- **Dorseyi doldur:** değişik biçimli yükleri (palet, kanepe, halı rulosu, makine sandığı) boşluk kalmadan dorseye yerleştirirsin. Dolunca kapaklar kapanır.
- Geri alma ve baştan başlama ücretsizdir. Ödül yalnız XP'dir, LGC ve Şirket Puanı vermez; bulmacayı sunucu dağıtır ve denetler.
- Önce birer resim, sonra oynanabilir küçük deneme; beğenilirse oyuna girer.
- **Küçük ekler:** devrilen palet 1. seviyede de çıkar; "Personel al" kilitliyken gereken seviyeyi yazar; "Rafları topla" bitince kapı önündeki koliler kalkar.

### 2.2 Rampa ve forklift (sahip yeniden istedi, 2 Ocak)
- **Duygu:** sahiplenme ve uğurlama. "Tırım beni bekliyor."
- **Yapılacak:** tır merkezdeyse rampada durur. "Yola çık" deyince son palet yüklenir, kapak kapanır, farlar yanar, tır kapıdan çıkar. Tır yoksa forklift dışarı çıkmaz. Yalnız görüntüdür, teslimat süresi değişmez.
- **Sebep:** tesis sakinken canlı görünsün diye 24 Aralık'ta eklendi; yaklaşık 22 saniyede bir forklift palet çıkarıp geri alıyor (`FacilityPalletErrands`).
- **Rampa boşken:** kapı kapalı, bant duruyor, forklift içeride. Kapı ancak tır yanaşınca açılır, forklift o zaman çalışır.
- **3. paketle birlikte:** tır başka şehirdeyken rampa boş kalır. Merkeze dönünce kapıdan girip rampaya yanaşır ("eve döndü"); boş saatleri mini oyunlar, arızalar ve depo içi doldurur.

### 2.3 İlk seviyeler
- **Duygu:** keşif. Her yeni şehir bir olay olur.
- **Yapılacak:** her şehre ilk teslimat +15 XP verir ve o şehrin resmiyle "Şehri tanıdın" kartı çıkar.

| Ortalama oyuncu | Bugün | Öneriyle (şehir +15, mini oyun 40) |
| --- | --- | --- |
| 2. seviye | 6. iş | 4. iş |
| 3. seviye | 10. iş (2. gün) | 7. iş (1. gün) |
| 8. seviye | 10. gün | 7. gün |

Kaba hesap: oyunun hesap aracının bir kopyasıyla, 5 işlik eski havuzla yapıldı.

### 2.4 İkinci tır hediye
- **Duygu:** "Büyüdük." İlk ekip arkadaşı gelir.
- **Yapılacak:** ikinci tır ve şoförü baştan değil, 2. seviyede hediye gelir. Baştan verilirse kazanılmış hissi kaybolur. Sıradaki tır bugünkü üçüncü tır fiyatıdır (120.000 LGC), en çok 4 tır kuralı aynıdır. 2. seviyeyi geçmiş mevcut şirketler de bir kez alır.
- **Etkisi:** ortalama oyuncunun 14. gündeki kasası en az %18 büyür; seviye hızı hemen hemen aynı kalır.

### 2.5 Tır yoldayken oyuncu ne yapar? (plana alındı, sahip, 2 Ocak)

- **Duygu:** "Şoförüm beni arıyor, bana ihtiyacı var." Oyuncu izleyici değil, sevk memurudur.
- **Sorun (sahip):** iş alınınca yalnız haritada tır izleniyor.
- **Ölçüm** (sunucunun kendi kuralıyla, Ankara merkezli 33 yol, 4.000 deneme şirketi): yol ortanca 3,7 dakika. İki cevaplı yol anı ilk teslimatta hiç çıkmıyor, sonra yaklaşık her üç teslimatta bir. İlk an en erken 2., çoğu zaman 2.–4. teslimatta geliyor.

**Benzer oyunlardan öğrendiğimiz**

| Oyun | Ne yapıyor | Bize dersi |
| --- | --- | --- |
| [112 Operator](https://www.pocketgamer.com/112-operator/review) (911 Operator'ın devamı) | Haritada aracı izletmez; sürekli yeni çağrı gelir, oyuncu konuşur ve karar verir | Yolculuğu değil, çağrıyı oyna |
| [911 Emergency Dispatcher](https://apps.apple.com/us/app/1542531182) | Doğru ekibi yollayınca bazen küçük bir el oyunu açılır (kapı kırma gibi) | Karardan sonra elini de kullandır |
| [The Oregon Trail](https://www.pocketgamer.com/the-oregon-trail-gameloft/review) | İncelemeye göre en güçlü yanı yoldaki rastgele olaylar | Yol, hikâyenin yeridir |
| [TrainStation 2](https://www.pocketgamer.com/trainstation-2-railway-empire/review) | Gönder, bekle, topla. Puanı 5 üzerinden 2; eleştirisi "bekleme oyunu" | Bugünkü hâlimize en yakın uyarı |

Bu tür oyunların ortak zayıflığı da çağrıların tekrar etmesi; çeşit baştan planlanmalı.

**Karar: üç katman**

1. **Telsiz.** Yol anları şoförün çağrısına dönüşür: "Patron, Bolu'da yük kaydı, ne yapayım?" Adı ve resmi görünür. İlk teslimatta mutlaka kolay bir çağrı gelir. Sıklık tıra göre değil zamana göre: bütün filoda 2–3 dakikada en çok bir çağrı. Böylece tek tırı olan boş kalmaz, dört tırı olan boğulmaz.
2. **Elini sür.** Bazı çağrılarda "ben hallederim" seçilir ve 10–20 saniyelik bir iş açılır: kayışı sıkmak, lastiği değiştirmek, sürüyü yoldan geçirmek. Olmazsa ceza yok, yalnız normal sonuç gelir. Önce üç iş.
3. **Yol defteri.** Tır bir ilden geçerken o şehrin boyalı resmi küçük bir kart olarak çıkar; dokununca deftere damga vurulur. 81 şehirlik bir koleksiyon olur. Resimler hazır. Bir yolculukta ortanca 1–2 ara şehir geçiliyor, varış şehriyle 2–3 damga.

**Yanında:** yola çıkınca küçük bir satır sıradaki işi söyler: "Yol 4 dakika. Depoda raflar karıştı." Dokununca mini oyun açılır (2.1).

**Örnek, 4 dakikalık yol:** tır rampadan çıkar → 40. saniyede telsiz → 1,5. dakikada Bolu damgası → arada depoda raf oyunu → varışta "Şehri tanıdın".

**Sınırlar**
- Cevapsız çağrının cezası yoktur; oyunu kapatan hiçbir şey kaybetmez.
- 20 Aralık'taki "her teslimatta kart çıkmasın" kuralı değişir; yerine 2–3 dakika kuralı gelir.
- Bugün en çok para veren cevaplar iş gelirini yaklaşık %2 artırıyor ve günde 8 an sınırı var. Çağrı sıklaşınca ödül küçülür ya da yalnız ilk 8'i para verir; sayılar yapılmadan önce hesaplanıp size gösterilir.
- El oyununun sonucunu sunucu tam denetleyemez; bu yüzden ödülü küçük ve günlük sınırlı kalır.

**Sonraya:** "Acil çağrı". Haritada bir şehir yanıp söner, en yakın boş tırı yollarsın. Tırların yerinde kalması (Paket 3) gerekir.

### 2.6 Tesis'in yüzeyleri (**oyunda, 2 Ocak akşamı**; [ne yapıldı](tesis-boya.md))

- **Duygu:** "Burası resimlerdeki depom." Oyuncu Mağaza'da gördüğü tırı avluda da görür.
- **Durum:** 25 Aralık'ta yalnız ağaçlar, çalılar, çiçekler ve çim boyandı (`f5475ae`). O gün sahip Tesis'in geri kalanını beğendiği için depo, tır, forklift, palet ve beton 12 Aralık'taki düz renkli hâliyle kaldı. Sonra oyundaki öteki resimler de boyandı ve fark büyüdü ([karşılaştırma](tesis-doku-karsilastirma.jpg)).
- **Karar:** yapılacak; mini oyunlardan önce, çünkü onlar da bu depoda geçecek.
  - **Tır:** bizim tırımızın boyası (kırmızı kabin, camgöbeği çizgi, dorsede iki eğik şerit), ızgara, far, kapı çizgisi.
  - **Depo:** duvarda sac panel izi, çatıda saç dalgası, rampada kir ve aşınma.
  - **Forklift, palet, koli ve beton:** hafif fırça izi, lastik izi.
- **Değişmeyen:** binaların ve araçların ölçüsü, tırların yolu, ışık ve tesisin düzeni. Yeni süs eklenmez.
- **Sınır:** bütün yüzeyler tek ortak resim sayfasını paylaşır; dosya boyutu ve kare hızı önce/sonra ölçülür. Ziyaretçi tırların renkleri ayrı kalır.
- **Önce:** yalnız bir tır ve rampa duvarı boyanır, gerçek oyun ekranında gösterilir. Beğenilirse gerisi yapılır.

## Paket 3: Tır yerinde kalır

- **Duygu:** merak ve tatlı gerilim. "Tırım Kütahya'da. Yük bulup eve mi dönsem, daha uzağa mı gitsem?"
- **Sebep:** sunucu tırın yerini hiç tutmuyor. Haritadaki dönüş yalnız resim; işler herhangi bir açık şehirden çıkabiliyor. Tır Afyon'dayken Bursa–İstanbul bu yüzden geliyor.

### 3.1 Yer ve dönüş yükü
- Tır teslim ettiği şehirde bekler; haritada, Filo'da ve İşler'de aynı yerde görünür.
- İşler tıra göre gelir: her tırın altında bulunduğu şehirden çıkan işler, mümkünse biri merkeze dönüş yükü.
- İsteyen merkeze boş döner: yakıtını öder, yolda vakit geçirir. Parası olmayan da dönebilir, hiçbir tır mahsur kalmaz.
- Yeri bilinmeyen eski tırlar merkezde sayılır. Verilmiş işler eski kuralla biter.

### 3.2 İş sayısı ve kazanç
20 dakikada verilen iş sayısı bugünkü gibi kalmalı (tır sayısına göre 5, 7, 9, 11). Ölçüm (kaba, 14 gün):

| Kural | Az oynayan, saatlik kazanç | Ortalama oyuncu |
| --- | --- | --- |
| Bugün | 86.000 | 96.000 |
| Her varışta sınırsız yeni iş | 109.000 | 162.000 |
| Aynı iş sayısı | 62.000 | 58.000 |
| Aynı iş sayısı, dönüş yükü +%30 | 84.000 | 74.000 |

Sınırsız iş ekonomiyi bozar. Aynı sayıda ise depo bonusu azaldığı ve seçenek daraldığı için kazanç düşer. Hedef: bugünkü kazancın %10 yakınında kalmak. Dönüş yükü ödemesi ve şehir başına iş sayısı, gerçek hesap aracıyla uygulamadan önce ayarlanır ve sayılar size gösterilir.

### 3.3 Pazarlık: başkasının yükü (sahibin fikri)
- Tır başka şehirdeyken bazen o şehirden bir nakliyeci, elindeki yükü devretmek ister. Üç adımlık kısa bir pazarlık oynanır: fazla istersen sabrı azalır, az istersen kazancın düşer. Teklif masadan kalkarsa bir şey kaybetmezsin.
- Yük kilitli bir şehre de gidebilir. Varınca "Şehri tanıdın" kartı ve "Bu şehri aç" düğmesi çıkar; şehir kilitli kalır. Oradaki tır dönüş yüküyle ya da boş döner.
- Sonucu sunucu belirler. Şansa dayalı bahis gibi olmaz; bu mağaza yaş sınırını da korur.
- Önce oynanabilir deneme. Beğenilmezse 3.1 tek başına da çalışır.

## Paket 4: Şirket arması

- **Duygu:** aidiyet. "Bu bayrak benim şirketimin."
- Oyuncu hazır şekillerden birini ve iki renk seçer. Arma tesisin bayrağında, tabelada ve Şirket kartında görünür.
- Altı şekil baştan açıktır; bir kısmı başarımlarla (bugün ödülleri yok), bir kısmı LGC ile açılır. Altınla satılmaz: plaka Altınla, arma oynayarak alınır.
- Serbest çizim ve resim yükleme yok; uygunsuz içerik riski.

## Paket 5: Özel plakalar (v2.1)

Ethem'in 2 Ocak kararları ve tasarımları ([taslaklar](https://claude.ai/artifact/Ni5aE6oG7pq6dEyvLpuwkK)).

- **Duygu:** gösteriş ve gurur. "Bu plakayı ben yazdım, herkes görüyor."

![Sekiz plaka](plakalar.png)

![Sıralamada plaka](plakalar-siralama.png)

### 5.1 Karara bağlananlar (Ethem)
- Kendi yazısı 5 Altın, özel tasarım 10 Altın (yazı dahil), yazıyı sonradan değiştirmek 5 Altın.
- Yalnız görünümdür; kazanca ve sıralamaya etkisi yoktur.
- Plaka tıra değil oyuncuya aittir. İstediği kadar alır, biri aynı anda tek tırda durur, taşımak ücretsizdir. Tır satılınca "Plakalarım" bölümüne döner ve satış ekranı bunu yazar.
- Haftalık sıralamayla aynı güncellemede çıkar. Seçilen plaka tabloda şirket adının yanında görünür; dokununca büyük hâli, "Kendi plakanı yap" ve "Plakayı şikâyet et" açılır.
- Sekiz tasarım: Standart, Gece Altını, Neon, Nostalji, Kamyon Arkası, Düğün Konvoyu, Bayram Çinisi (bayramda), Yılbaşı (aralıkta).

### 5.2 Yapılmadan önce çözülecekler (önerilerim)

| Konu | Bugün | Öneri |
| --- | --- | --- |
| Altın satışı | Açılacak şehir kalmayınca ya da cüzdandaki Altın hepsine yetince kapanıyor | Plaka gelince satış açık kalır |
| Altın iadesi | Hesap yalnız şehirleri sayıyor; plakaya harcanan Altın hesabı bozar ve işlem durur | Plaka da deftere girer; cüzdan yetmezse Altınla en son alınan, şehir ya da plaka, geri alınır |
| Yazı uzunluğu | Taslaklarda en uzun yazı 5 harf, Kamyon Arkası'nda yer tam dolu | İl kodu + 2–5 harf + 2 rakam |
| Uygunsuz yazı | Şirket adında yasak kelime listesi var | Aynı liste plakaya da uygulanır, sunucu denetler; kaldırılan plakanın tasarımı kalır, yazısı standarda döner |
| Şikâyet | Yok | Şikâyetler bir listede toplanır; kimin bakacağını siz belirlersiniz |
| Tesiste görünmesi | Çıkış sahnesinde tırın arkası kameraya dönmüyor | Kabinin önüne de küçük plaka; arkadan görünüş "Plakalarım" ekranında |
| Plakası olmayan | Taslakta "Plakası yok" yazıyor | Ücretsiz standart plakası görünür, kimse eksik hissetmez |
| Bayram ve yılbaşı | Belli dönemde satılıyor | Her yıl geri gelir ve bu yazar; alınan plaka kalıcıdır |
| Yazı tipleri | Beş yeni yazı tipi gerekiyor | Lisansları ve Türkçe harfleri bakılır, dosyalar sizin onayınızla eklenir |

- **Herkes deneyebilir:** giriş ödülünün 7. günündeki 5 Altın tam bir plaka yazısına yeter. Kurucu ödülündeki 50 Altın da burada harcanabilir.

## Yanında: mağaza ve reklam

İkisi de hazır ve bilerek kapalı; seviyeyle ilgisi yok. Açmak için önce sizin adımlarınız, sonra ayrıca onayınız, sunucu yüklemesi ve yeni sürüm gerekir.

| Ne | Sizin adımlarınız |
| --- | --- |
| Paketler ve Altın | Ücretli uygulama sözleşmesi, banka ve vergi; iki mağazada altı ürün; Apple satın alma anahtarı; Google izinleri ([ayrıntı](../../backend/magaza-dogrulama.md)) |
| Üç reklam | AdMob hesabı, telefon başına bir ödüllü reklam birimi, Avrupa izin mesajı ([ayrıntı](../../release/sahibin-yapacaklari.md), bölüm 8) |

- **Teslimat hızlandırma reklamı:** 29 Aralık'ta elenmişti; işler 2,5–7 dakika sürüyor, reklam izlemek beklemek kadar. Öneri: yayından sonra, yalnız 5 dakikadan fazla yolu kalan tır için.
- Mağaza açılana kadar oyuncu Mağaza'da yalnız kilitli iki kart görüyor. Satış hazır değilken sekmedeki sıcak ışık da sönük dursun (öneri).

## Değişecek eski kararlar

Plan onaylanırsa şu kararlar değişir ve `CLAUDE.md` ile sözleşmelere yazılır:

1. Boştaki tır haritada hep merkezde görünür (1 Ocak) → tır bulunduğu şehirde görünür.
2. Tekliflerin çoğu merkezden çıkar (22 Aralık) → işler tırın bulunduğu şehirden çıkar.
3. Şirket adı değiştirilemez (22 Aralık) → bir kez ücretsiz, sonra LGC ile.
4. v2.0'da Tesis'e yeni süs eklenmez (24 Aralık) → bayrak ve tabelaya arma.
5. İkinci tır 80.000 LGC'ye alınır (12 Aralık) → 2. seviyede hediye.
6. Plaka harfleri `LX` (13 Aralık) → `LC` ve iki rakam.
7. Altın yalnız şehir açar (25 Aralık) → v2.1'de plaka da alır.
8. Her teslimatta kart çıkmaz (20 Aralık) → bütün filoda 2–3 dakikada en çok bir çağrı.

## Çalışma sırası

1. Her pakette önce sözleşme ve sunucu, sonra deneme projesinde oyun, sonra gerçek ekran görüntüleri ve onay, sonra ana proje.
2. Sunucuyu siz yüklersiniz; eski sürümle oynayanlar bozulmasın diye sunucu önce yüklenir ve eski oyunla da çalışır.
3. Aynı dosyada iki kişi çalışmasın: plaka çizimleri Ethem'de, oyuna konması ve geri kalanı burada (öneri).
4. Paket 1 ve 2 bitince Android 201 ve iPhone 3 ile ikinci iç test.

## Karar bekleyenler

| # | Soru | Önerim |
| --- | --- | --- |
| 1 | Tır teslim ettiği yerde kalsın mı, yayından önce mi? | Evet, yayından önce |
| 2 | İkinci tır baştan mı, 2. seviyede hediye mi? | 2. seviyede hediye |
| 3 | Yeni şehir +15 XP ve mini oyun günde 40 XP | Evet |
| 4 | Ad değiştirme: bir kez ücretsiz, sonra 10.000 LGC | Evet |
| 5 | Arma: başarım ve LGC ile, Altınsız | Evet |
| 6 | Teslimat hızlandırma reklamı | Yayından sonra |
| 7 | Plaka: standart olan şimdi, özel olanlar v2.1'de sıralamayla | Evet, Ethem'in kararı gibi |
| 8 | Yoldayken: telsiz, elini sür, yol defteri | **Plana alındı (2 Ocak).** Önce oynanabilir deneme, ödül sayıları ayrıca onaya gelir |
| 9 | Tesis'te depo, tır ve forklift de boyansın mı? | **Yapıldı (2 Ocak).** Önce tek tır ve rampa duvarı gösterildi, sonra tamamı boyandı |
