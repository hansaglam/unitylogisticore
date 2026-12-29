# Mağaza planı: üç paket ve Altın

24 Aralık 2026'da tek paket için yazıldı; **25 Aralık'ta kapsam değişti ve plan yeniden yazıldı.** v2.0'da Altın var, üç paket ve üç Altın ürünü satılır. Bütün kararlar bölüm 11'de; aynı gün yazılan altı öneri (Ö1–Ö6) de onaylandı. Paket kurulmadı, mağaza hesaplarına ve canlı projeye dokunulmadı. Teknik kurallar `docs/api-contracts/STORE_PURCHASE_CONTRACT.md` içinde; ikisi ayrışırsa sözleşme geçerlidir, fiyatlar yalnız burada yazar. Web kaynakları 24–25 Aralık 2026'da okundu; liste bölüm 12'de.

## Kısaca

- Oyuncu alt menüdeki **Mağaza** sekmesinde üç paket ve üç Altın ürünü görür. Almadan önce hangi şehrin açılacağı, kaç LGC ve Altın geleceği yazar.
- **Altın yalnız kilitli şehir açar** (her şehir 10 Altın, seviye şartı yok). Satın alınır; ayrıca Kurucu'ya 50, giriş ödülünün 7. gününde 5 Altın gelir. LGC ile açma aynen kalır.
- Ödeme mağazada yapılır, **ürünü sunucu verir**. Paketler kalıcıdır ve geri yüklenir. LGC ve Altın yalnız bir kez verilir, geri yüklenmez.
- **Denge:** satın almak erken günleri hızlandırır, seviye atlatmaz. 30. günde Şirket Puanı farkı ortalama oyuncuda binde 2'nin altında, az oynayanda yaklaşık %2.
- **Altın iadesi iki mağazadan da sorulabiliyor;** anlık bildirim v2.0'da şart değil.
- Hesapta bozuk çıkan yerler düzeltildi: Altın ürünleri 20 / 50 / 130, Altın'dan LGC'ye yol kapalı, işe yaramayacak Altın satılmaz (bölüm 11).
- Gerekli Unity paketi: `com.unity.purchasing` **5.6.2**. Asıl kanıt ilk Android ve iOS build'i olur.

## 1. Ürünler

### Üç paket (kalıcı, şirket başına bir kez)

| | Ege Hattı | Karadeniz Hattı ("Önerilen") | Anadolu Hattı |
|---|---|---|---|
| Şehirler | Manisa, Aydın, Muğla, Balıkesir, Kütahya | Giresun, Rize, Ordu, Artvin, Sinop, Zonguldak | Kocaeli, Eskişehir, Mersin, Konya, Gaziantep, Denizli, Erzurum, Kayseri, Samsun, Van |
| Şehirlerin LGC açma fiyatı | 49.600 | 74.400 | 155.000 |
| LGC | 20.000 | 25.000 | 30.000 |
| Altın | – | 20 | – |
| Rozet | – | – | Anadolu Hattı |
| İlk sevkiyat bonusları (teslimatla kazanılır) | 12.400 LGC | 18.600 LGC | 39.000 LGC |
| **Başlangıç fiyatı** | **119,99 TL** | **199,99 TL** | **299,99 TL** |

### Altın ürünleri (tekrar alınır, süresi dolmaz)

| Altın | 20 | 50 | 130 |
|---|---|---|---|
| **Başlangıç fiyatı** | **59,99 TL** | **119,99 TL** | **299,99 TL** |

- **Zaten açık şehrin yerine** LGC açma fiyatı verilir. Bu sık görülür: 81 merkez seçeneğinin Ege için 12'sinde, Karadeniz için 9'unda, Anadolu için 32'sinde en az bir paket şehri baştan açık. Merkezi İzmir olan oyuncuda iki, Manisa olanda üç Ege şehri açık gelir.
- Seviye şartı yoktur, ilk sevkiyat bonusu geçerlidir. Üç paketin şehirleri çakışmaz: 21 şehir.
- **Kurucu ödülü:** 15.000 LGC + rozet + **50 Altın** (5 şehir). Tek sefer, mevcut Kurucu hakkı kontrolüyle.
- **7. gün girişi:** 10.000 LGC'nin yanında **5 Altın**. Her gün giren oyuncuda ayda yaklaşık 20 Altın, yani iki şehir.
- **Altın satışı ne zaman kapanır:** açacak şehir kalmayınca ya da cüzdandaki Altın kalan kilitli şehirlerin hepsine yetince. Düğme kapanır ve nedeni yazar. Ödemesi yapılmış bir alım bu yüzden asla reddedilmez.
- Bütün içerikler sunucuda **tek sürümlü katalogda** durur (`store_catalog_v1`). Mağaza ürün kimlikleri: `ege_hatti_pack`, `karadeniz_hatti_pack`, `anadolu_hatti_pack`, `altin_kucuk`, `altin_orta`, `altin_buyuk`. Altın kimliklerine miktar yazmadım: kimlik mağazada bir kez açılınca değişmez, miktar ise değişebilir.

## 2. Oyuncu ne görür

### Nerede

1. **Mağaza (alt menüde kendi sekmesi; 25 Aralık, sahip):** Paketler, Altın, Tır ve şoför; her biri kaydırmadan ekrana sığan ayrı sayfa. Filo'daki "Satın al" doğrudan Tır ve şoför sayfasını açar. Karadeniz Hattı "Önerilen" etiketiyle öne çıkar. Bugünkü iki satır (tır + şoför, şoför) kalır.
2. **Kilitli şehir paneli:** iki fiyat yan yana. "15.500 LGC · 4. seviye" ve "10 Altın · seviye şartı yok". Şehir bir paketteyse altında tek satır: "Bu şehir Anadolu Hattı paketinde".
3. **Üst bar:** LGC'nin yanında Altın sayısı.
4. **Kurucu karşılaması:** 15.000 LGC ve rozetin yanında 50 Altın.
5. **Kendiliğinden açılan satış penceresi yok.** Para ya da Altın yetmediğinde düğme Mağaza'ya götürür, pencere önüne çıkmaz.

İki fiyatı yan yana göstermek gerekli: her şehir 10 Altın ama LGC fiyatları 6.200 ile 24.800 arasında. Oyuncu ucuz şehre Altın harcadığını görmeli.

Almanca 1080'de şehir panelinde yer dar ("Tüm işler" bağlantısı zaten gizleniyor). İki fiyat ve paket satırı 3. adımda gerçek ekranda denenir.

### Satın almadan önce

```text
Karadeniz Hattı            Önerilen               Bir kez alınır
----------------------------------------------------------------
Giresun     Açılacak                    Artvin     Açılacak
Rize        Açılacak                    Sinop      Açılacak
Ordu        Açılacak                    Zonguldak  Zaten açık → 18.600 LGC
----------------------------------------------------------------
Alacakların:  5 şehir  +  43.600 LGC  +  20 Altın
              (25.000 paket + 18.600 Zonguldak karşılığı)
                                   [ mağazadan gelen fiyat ]
```

- Listeyi ve toplamları **sunucu hesaplar**; istemci yalnız gösterir.
- Fiyat yazısı mağazadan gelir; koda, oyun metinlerine ve sözleşmeye yazılmaz. Fiyat gelmezse düğme kapalı kalır ve nedeni yazar. Emülatörde görünen fiyat yalnız örnektir.
- **Eski bir iadeden borç varsa** ayrı satırda yazar: "Önceki iadeden düşülecek: −12.000 LGC" ya da "−10 Altın". Toplam, düşülmüş hâliyle görünür.
- Merkez seçilmeden hiçbir şey satılmaz. İlk kurulumda merkez zaten zorunlu.
- Pencere açıkken bir şehir başka yoldan açılırsa **ödeme anındaki durum** geçerlidir; o şehrin karşılığı verilir, değer kaybolmaz.

### Satın alınca

1. Mağazanın kendi ödeme penceresi, ardından "Satın alma doğrulanıyor…".
2. Kutlama: açılan şehirler, gelen LGC ve Altın, varsa rozet. Sayılar sunucunun döndürdüğü bakiyedir.
3. Haritada şehirler açık görünür. Paket "Sende var" durumuna geçer; Altın ürünleri yeniden alınabilir kalır.

**Yeni şehirlerin işleri sırayla gelir.** Bir havuzda en çok iki yeni şehre iş garantili. On şehir beklerken her şehre en geç beş havuzda, 21 şehir beklerken on bir havuzda bir garantili iş düşer. Kuralı değiştirmiyorum; pencerede "işler sırayla gelir" yazar.

**Ödeme beklemede kalırsa** (ebeveyn onayı, Google'da geciken ödeme) hiçbir şey verilmez, "Ödeme onayı bekleniyor" yazar. Onay gelince kendiliğinden işlenir.

## 3. Rozet

- Yalnız **Anadolu Hattı** paketinde vardır (en Anatolian Line, de Anatolien-Linie). Ege ve Karadeniz rozet vermez.
- **Yeri:** Şirket ekranında şirket adının yanı, Kurucu rozetinin yanında.
- v2.0'da oyuncular birbirini görmüyor. Rozeti yalnız sahibi görür; başkalarına görünmesi v2.1'deki haftalık sıralama tablosuyla gelir.
- Rozet puan, para ya da hız vermez. Rengi ödül kehribarı.

## 4. Sunucu doğrulaması ve iade

### Ürün türleri

| | Paketler: kalıcı ürün | Altın: tüketilen ürün |
|---|---|---|
| İkinci kez alınır mı | Hayır, mağaza da engeller | Evet |
| Telefon değişince | "Satın alımları geri yükle" ile şehirler ve rozet gelir | Mağaza geri vermez |
| Apple kuralı | Geri yükleme düğmesi zorunlu [U2] | Satın alınan oyun parasının süresi dolamaz [A10] |

Geri yükleme düğmesinin yeri: Ayarlar → Hesap.

### Akış

1. İstemci `getMyStore` okur: katalog, her paketin bu şirketteki durumu, toplamlar ve şirkete ait **takma kimlik** (e-posta ya da kullanıcı numarası taşımaz; Apple `appAccountToken` [A2], Google `obfuscatedAccountId` [U3]).
2. Ödeme biter. İstemci yalnız mağazanın imzalı kanıtını `claimStorePurchase` ile yollar; ürün, tutar ya da şehir yollamaz.
3. Sunucu kanıtı Apple'ın imza zinciriyle [A1][A3] ya da Google Play'e sorarak [G4] doğrular. Ürünü ve adedi mağaza söyler.
4. Tek işlemde hepsi yazılır: satın alma kaydı, şehirler, LGC, Altın, rozet. Yarım kalmaz.
5. Son olarak mağazaya "teslim edildi" denir.

**Aynı satın alma iki kez işlenmez:** mağaza numarasının özeti belge adıdır ve yalnız "yoksa oluştur" ile yazılır. Google'da bunun için sipariş numarası değil **satın alma belirteci** kullanılır; Google sipariş numarasının her satın almada bulunmadığını yazıyor [G9].

### Yarıda kalan satın alma

| Nerede kesildi | Ne olur |
|---|---|
| Ödeme bitti, oyun kapandı | Mağaza bekletir; oyun açılınca yeniden bildirir [U1], sunucu verir |
| Sunucu verdi, cevap gelmedi | Aynı kanıt yeniden gider, sunucu ilk sonucu döndürür; ikinci LGC ya da Altın yok |
| Sunucuya ulaşılamıyor | "Ödemen alındı, hazırlanıyor" yazar; satın alma bekler |
| Google'da 3 gün onaylanamadı | **Google parayı kendiliğinden iade eder** [G3] |

"Para komutları otomatik yeniden denenmez" kuralının tek istisnası budur; sözleşmede yazılı.

### İade: verilen kararlar

- Paket iade edilince şehirleri kilitlenir, rozet kalkar, LGC'si ve Altın'ı geri alınır. Yoldaki teslimatlar biter ve ödenir. Oyuncunun kendi LGC'siyle açtığı şehirler etkilenmez.
- Altın ürünü iade edilince Altın geri alınır.
- Yetmeyen kısım kaydedilir ve sonraki satın almada düşülür; oyuncu bunu almadan önce görür. Kasa ve Altın eksiye düşmez.
- İade, paketin geri yüklendiği **bütün şirketlerde** geçerlidir.
- Oyuncu tek ve sakin bir mesaj görür; Apple da değişikliği oyuncuya söylememizi istiyor [A4].
- Apple iadeyi sonradan geri çevirebilir [A5]; o zaman alınanlar geri gelir.

### Altınla açılmış şehir, o Altın iade edilince (Ö1, onaylandı)

Kural olmasa açık şu olurdu: 130 Altın al, 13 şehir aç, parayı geri iste. Cüzdanda Altın kalmadığı için şehirler bedava kalırdı.

**Kural:**

1. Önce cüzdandaki Altın alınır.
2. Yetmezse **en son Altınla açılan şehir** kilitlenir ve 10 Altın'ı borca gider. Borç bitene kadar bir öncekiyle sürer. Artan Altın cüzdanda kalır.
3. Kilitlenen şehirde yoldaki işler biter ve ödenir. Alınmış ilk sevkiyat bonusu oyuncuda kalır, ikinci kez ödenmez.
4. Mesaj: "Bir Altın alımın iade edildi. 2 şehir yeniden kilitlendi."

Bu yolla v2.0'da Altın borcu hiç kalmaz, çünkü Altın ya cüzdandadır ya açık bir şehirdedir. Borç kuralı yine yazılır ve denenir; Altın'a başka kullanım gelince gerekecek.

Seçilmeyen yol: şehirler açık kalır, yalnız borç yazılır. Daha yumuşak ama borç ancak oyuncu yeniden satın alırsa kapanır; bir daha almayan 13 şehri bedava tutardı. Google da iadede harcanmamışı geri almayı, harcanmışsa bakiyeyi eksiye düşürüp ilerlemeyi sınırlamayı öneriyor [G9].

### Kısmi iade (Ö2, onaylandı)

Apple paranın bir kısmını iade edebiliyor ve oranı bildiriyor [A11]. **Kural:** LGC ve Altın'ın aynı oranı geri alınır, yuvarlama oyuncunun lehine yapılır. Pakette şehirler ve rozet kalır; paketi yalnız tam iade kapatır. Google'da kısmi iadeyi yalnız siz konsoldan yapabilirsiniz; yapmayın.

### İadeyi nasıl öğreniriz (resmi belgelerden, 25 Aralık)

| | Apple | Google |
|---|---|---|
| Altın iadesi sorulabilir mi | **Evet.** İade geçmişi sorgusu, oyuncunun bu uygulamadaki bütün iadelerini tek çağrıda verir; tüketilen ürünler dahil. Kaçırılan bildirimleri tamamlamak için de bu yol gösteriliyor [A12] | **Evet.** Satın alma tek tek sorulur [G4]; ayrıca uygulamanın iptal listesi okunur [G10] |
| Ne kadar geriye bakar | Süre sınırı yazmıyor | İptal listesi son 30 gün |
| Banka itirazı | Belgede ayrıca yazmıyor | İptal listesinde görünür; diğer kaynaklarda görünmeyebilir |
| Bizim yaptığımız iade | Apple'da iadeye Apple karar verir | Yalnız "geri al" seçilirse görünür |
| Sınır | Saniyede 10 istek | Günde 6.000, 30 saniyede 30 istek |

**Anlık bildirim v2.0'da şart mı? Hayır.** Apple iade bildirimini oyun parası için önemli buluyor [A4], Google da kendi bildirim sistemini öneriyor [G10]; ikisi de zorunlu tutmuyor. v2.0'da sunucu, alımı olan oyuncu Mağaza'yı açtığında ya da teslimat ödülü aldığında günde en çok bir kez sorar. Altın yalnız şehir açtığı için bir günlük gecikme zarar vermez, şehir geri kilitlenir.

- **Ne zaman şart olur:** Altın geri alınamayan bir şey aldığında (hızlandırma). O yüzden v2.1'de gelir ve hızlandırmadan önce açılır. Dışarıya açık bir adres gerektirir.
- **Kaybettiğimiz:** Apple iade kararı verirken bize oyuncunun Altın'ı harcayıp harcamadığını sorabiliyor [A13]. Bildirim adresi olmadan bu soruya cevap veremeyiz.
- **Ek izin:** Google'ın iptal listesi, sunucu hesabına "finansal verileri görme" iznini gerektirir [G10] (bölüm 10, satır 11).

### Veri düzeni (kodlama için)

Ayrıntı sözleşmede (§2, §5). Kısaca: `state/cities` değişmez. Paketler `state/store`'da, Altın `state/gold` ve ayrı defterde durur. Açık şehirler = başlangıç + merkez + ücretsiz komşular + LGC ile + paketle + Altınla açılanlar. Satın alınan LGC puandan düşülür, Altın puana hiç girmez. Apple test ortamındaki alımlar canlı sunucuda "test" işaretiyle kabul edilir [A7]. Anahtarlar Secret Manager'da durur.

## 5. Misafir, telefon değişimi, hesap silme

| Durum | Paketler | Altın |
|---|---|---|
| **Misafir satın almak ister** | Alabilir. Ödemeden önce: "Misafir oynuyorsun. Telefonun değişirse şirketin gelmez." Düğmeler: **Önce hesabımı bağla** / Misafir olarak al | Aynı uyarı + **"Altın geri yüklenmez"** |
| Misafir sonra Apple/Google bağlar | Yerinde | Yerinde |
| Bağlı oyuncu telefon değiştirir | Giriş yapınca gelir | Giriş yapınca gelir |
| **Misafir telefon değiştirir ya da oyunu siler** | Aynı mağaza hesabıyla şehirler ve rozet yeni şirkete gelir; LGC gelmez | **Kaybolur** |
| iPhone'dan Android'e geçiş | Giriş yapmışsa gelir, misafirse gelmez | Aynı |
| **Hesap silinir** | Yeni şirkette şehirler ve rozet geri yüklenir, LGC gelmez | **Kaybolur**; silme penceresi önceden yazar |

- **Neden LGC ve Altın geri gelmiyor:** gelseydi bir kez ödeyen kişi her yeni şirkette yeniden alırdı. Bu, satın almadan önce açıkça yazılır.
- **Paylaşma sınırı:** aynı paket en çok **3 şirkete** geri yüklenir; sonrası destek üzerinden. Aile Paylaşımı kapalı kalır.
- **Hesap silinince kalan kayıt:** kişisel bilgi içermeyen, işlem numarasının özeti. Yanında ürün, adet, iade oranı, verilen ve geri alınan LGC ile Altın ve geri yükleme sayısı durur. **Neden:** tek kullanım, geri yükleme sınırı ve iade bu kayda bağlı. **Ne kadar:** oyun yayında kaldığı sürece. Üst sınır hukukçuya sorulacak.
- Oyunu kurmadan silme sayfasına da Altın ve satın alma cümlesi eklenecek.

## 6. Unity paketi ve çakışma riski

**Paket:** Unity In-App Purchasing, `com.unity.purchasing`, sürüm **5.6.2** (4 Aralık 2026). Unity bu sürümü 6000.3 için "released" olarak listeliyor [U4]. Tüketilen ve kalıcı ürünleri birlikte destekler; Altın için ek paket gerekmez.

| Konu | Bulgu | Risk |
|---|---|---|
| Google ödeme kütüphanesi | Paket 9.0.0 kullanıyor [U5]. Google yeni sürümlerde en az 8 istiyor; 9'un son tarihi 31 Ağustos 2028 [G5] | Düşük |
| Android alt sürümü | En az 23 istiyor [U6]; bizde 25 | Yok |
| `androidx.core` 1.15.0 | Yeni Android derleme araçları istiyor; sorun Unity 2022.3'te görülmüş [U6]. Bizdeki 6000.3.23f1 araçları daha yeni (9.0.0) | Düşük |
| Firebase 13.17.0 ve Google girişi | Ödeme kütüphanesini kullanmıyorlar, çift sürüm görünmüyor. Bilinen bir çakışma kaydı bulamadım | **Düşük–orta**; build ile kanıtlanır |
| İki ayrı bağımlılık çözücü | Firebase EDM4U ile, Unity IAP kendi yöntemiyle ekliyor. İkisi aynı Android projesinde birleşiyor | **Orta**; ilk bakılacak yer |
| iOS | Apple'ın kendi çerçevesini kullanıyor, CocoaPods bağımlılığı yok. "In-App Purchase" yeteneğini build sırasında kendisi ekliyor | Düşük |
| Yanında gelen paketler | `com.unity.services.core` 1.19.1 ve `com.unity.services.deployment` 1.7.2 | Düşük |
| **Gizlilik** | Paketin gizlilik dosyası satın alma geçmişi, kullanıcı ve cihaz kimliği ile kullanım verisi beyan ediyor | **Mağaza formlarına yazılmalı** |

- Unity hesabına bağlanmak gerekmiyor: ürünü kodda tanımlayan proje bu adımı atlayabilir [U7].
- Sunucu için iki kütüphane gerekir: Apple'ın resmi `@apple/app-store-server-library` 4.0.0 (MIT) ve `google-auth-library` (Firebase ile dolaylı olarak kurulu).
- Kurulum **5. adımda, ana klasörden ayrı bir proje kopyasında** yapılır. Önce lisans şartları ve gereken disk alanı sahibe gösterilir. `manifest.json` ve `packages-lock.json` değişikliği onaysız ana dala girmez.

## 7. Fiyatlar

**Karar (25 Aralık):** aşağıdaki başlangıç fiyatlarıyla açılır, **yayından 30 gün sonra** bakılır. Fiyatlar yalnız bu belgede durur.

### Oyuncunun ödediğinden ne kalır

KDV %20 [V1] düşülür, sonra %15 komisyon. Aralık: Google – Apple.

| Mağaza fiyatı | Ürün | KDV'siz | Size kalan | %15 gelir vergisi kesintisi sonrası |
|---|---|---|---|---|
| 59,99 TL | 20 Altın | 50 | 42 – 41 TL | 36 – 35 TL |
| 119,99 TL | Ege Hattı, 50 Altın | 100 | 85 – 82 TL | 72 – 70 TL |
| 199,99 TL | Karadeniz Hattı | 167 | 142 – 137 TL | 120 – 117 TL |
| 299,99 TL | Anadolu Hattı, 130 Altın | 250 | 212 – 206 TL | 181 – 175 TL |

Üç paketi birden alan 619,97 TL öder; size vergi öncesi yaklaşık 439 – 426 TL kalır.

- **KDV'yi siz ödemezsiniz.** Türkiye satışlarında Apple [V2] ve Google [V3] tahsil edip yatırıyor.
- **Apple komisyonu %15:** yalnız "Small Business Program" başvurusu onaylanırsa [A6]; başvurulmazsa %30.
- **Google Türkiye'de 31 Aralık 2026'da yeni ücrete geçiyor** [G1]: yılda ilk 1 milyon dolara %10 + ayrı bir "ödeme ücreti". **Türkiye oranı henüz açıklanmadı**; tabloda %5 saydım.
- **Dijital hizmet vergisi:** 2027'de %2,5 [V4]. Yalnız Apple sütunundan düştüm [V5]; Google'ın bunu nasıl yansıttığını **bulamadım**.
- **Gelir vergisi:** hesap sahibi gerçek kişiyse ve istisna belgesi alıp özel banka hesabı kullanırsa banka %15 keser. 2026 sınırı 5.300.000 TL [V6]. Şirketler yararlanamaz.

**Mali müşavire sorulmalı:** hesaplar kişi adına mı şirket adına mı; 2027 istisna sınırı; gelirin paylaşımı; döviz ve banka kesintileri.

### Benzer oyunlarda fiyatlar (App Store Türkiye, 24 Aralık'ta okundu)

| Oyun | İlk paket | Orta paketler |
|---|---|---|
| Truck Manager 2027 | 99,99 TL | 299,99 – 799,99 TL |
| Moving Baron: Truck Tycoon | 119,99 TL | 499,99 TL (ömür boyu üyelik) |
| Transport Tycoon Empire: City | 199,99 TL | 299,99 – 799,99 TL |
| Logistics Empire Truck Manager | 119,99 – 249,99 TL | 499,99 TL |
| Idle Miner Tycoon | 299,99 TL | 399,99 TL |
| Township | 119,99 TL | 399,99 – 599,99 TL |

Üç paketimiz bu türün ilk paket aralığında (100–300 TL). Bunlar satışla sınanmış sayılar değil.

### Bir lira ne veriyor

Altın, ortalama kilitli şehrin LGC fiyatıyla çevrildi: 10 Altın = 12.910 LGC. Parantez içi, Altın'ı en pahalı şehirlere harcayan oyuncu.

| Ürün | Oyundaki karşılığı | 1 TL'ye LGC değeri | Şehir başına |
|---|---|---|---|
| Ege Hattı | 69.600 LGC | 580 | 24,0 TL + 20.000 LGC |
| **Karadeniz Hattı** | 99.400 LGC + 20 Altın | **626** (745) | 25,0 TL (8 şehir) + 25.000 LGC |
| Anadolu Hattı | 185.000 LGC + rozet | 617 | 30,0 TL + 30.000 LGC + rozet |
| 20 Altın | 2 şehir | 430 (827) | 30,0 TL |
| 50 Altın | 5 şehir | 538 (956) | 24,0 TL |
| 130 Altın | 13 şehir | 559 (878) | 23,1 TL |
| *Kurucu hediyesi: 50 Altın* | *5 şehir, en çok 114.700 LGC* | – | – |

- **Önerilen paket en iyi değeri veriyor** (626). Paketler, ortalama şehirde Altın'dan daha hesaplı.
- **Altın ürünleri büyüdükçe ucuzluyor:** şehir başına 30 → 24 → 23,1 TL. Hiçbirinde Altın artmıyor (25 Aralık'ta 45 ve 125, 50 ve 130 oldu; fiyatlar aynı kaldı).
- Altın'ını en pahalı şehirlere harcayan oyuncu paketten çok LGC değeri çıkarabiliyor (parantez içi). Bu bilerek böyle: her şehir 10 Altın ve bu değer LGC'ye çevrilemiyor.

### Ürün açılırken bakılacaklar

- Altı fiyatın kademesi App Store Connect'te var mı. 59,99 TL'yi doğrulamadım; diğer üçü bu mağazadaki oyunlarda görünüyor.
- Türkiye **temel ülke** olsun; yoksa Apple kur değişince TL fiyatını kendisi değiştirebilir, 3 Aralık'ta böyle bir güncelleme oldu [V7]. Diğer ülkelerde mağazanın otomatik karşılığı.
- Google'da Altın için "çoklu adet" kapalı kalsın.

## 8. Oyun dengesine etkisi

Ekonomi simülasyonunun geçici bir kopyasıyla 30 gün hesaplandı; projedeki dosya değişmedi. Formüller oyunun gerçek formülleri, oyuncu davranışı varsayımdır: merkez Ankara, önce 10 şehir, sonra filo, sonra kalan şehirler. Alımlar ilk gün yapılmış, Altın en pahalı şehirlere harcanmış sayıldı.

### Ne kadar hızlandırıyor

| Oyuncu | | Açılan 10 şehir | 2. tır | 4. tır | 14. günde açılan şehir | Hepsi (71) |
|---|---|---|---|---|---|---|
| **Hafif** (günde 15 dk) | Hiç almayan | 3,8 | 8,8 | 18,8 | 10 | 30 günde bitmez |
| | Karadeniz alan | 2,8 | 4,8 | 15,8 | 10 | bitmez |
| | Üç paketi alan | ilk gün 23 | 4,8 | 13,8 | 23 | bitmez |
| | Eski oyuncu (50 Altın) | 2,8 | 5,8 | 16,8 | 10 | bitmez |
| **Ortalama** (40 dk) | Hiç almayan | 2,4 | 4,4 | 8,8 | 48 | 18,4 |
| | Karadeniz alan | 1,8 | 2,4 | 7,8 | 58 | 17,4 |
| | Üç paketi alan | ilk gün 23 | 2,4 | 6,4 | 71 | 14,8 |
| | Eski oyuncu (50 Altın) | 1,8 | 2,8 | 7,8 | 56 | 17,4 |
| **Yoğun** (75 dk) | Hiç almayan | 1,9 | 3,3 | 5,5 | 71 | 9,6 |
| | Karadeniz alan | 1,5 | 1,9 | 4,5 | 71 | 8,6 |
| | Üç paketi alan | ilk gün 23 | 1,9 | 3,5 | 71 | 7,5 |
| | Eski oyuncu (50 Altın) | 1,5 | 2,3 | 4,6 | 71 | 8,9 |

Sayılar gündür; "2,4" üçüncü günün ortası demektir. 71 = kilitli 73 şehirden iki ücretsiz komşu çıkınca kalan. Üç paketi alanda 21 paket şehrine Karadeniz'in 20 Altın'ıyla iki şehir eklenir.

**Paketteki şehirleri kendi LGC'siyle açmak kaç gün sürer** (yalnız onlara yönelirse):

| | Hafif | Ortalama | Yoğun |
|---|---|---|---|
| Ege Hattı | 7,8 | 2,8 | 2,5 |
| Karadeniz Hattı | 13,8 | 6,4 | 4,3 |
| Anadolu Hattı | 14,8 | 5,8 | 3,9 |
| Üçü birden (21 şehir) | 15,8 | 6,8 | 4,9 |
| En pahalı 5 şehir (50 Altın) | 26,8 | 10,8 | 5,9 |

Karadeniz'i uzatan fiyat değil seviye şartıdır: Sinop ve Zonguldak 6. seviye ister. Paketin asıl verdiği şey de bu şartı atlamaktır; **oyuncunun kendi seviyesi değişmez.**

### Şirket Puanı'na dolaylı etki

Satın alınan LGC ve Altın puana girmez. Erken alınan tırların teslimatları ise puan kazandırır:

| | Hiç almayan: 7 / 14 / 30. gün | Karadeniz | Üç paket | Eski oyuncu |
|---|---|---|---|---|
| Hafif | 18.185 / 43.030 / 90.511 | 23.225 / 44.764 / 92.400 | 24.659 / 46.285 / 92.484 | 22.986 / 44.674 / 92.376 |
| Ortalama | 46.887 / 89.752 / 161.852 | 48.693 / 90.354 / 161.970 | 48.611 / 90.443 / 162.143 | 48.764 / 90.329 / 161.962 |
| Yoğun | 109.016 / 161.562 / 163.561 | 120.171 / 161.780 / 163.671 | 121.534 / 161.969 / 163.773 | 117.594 / 161.752 / 163.656 |

- 7. günde en büyük fark (üç paket): hafif %36, ortalama %4, yoğun %11. 30. günde %2, %0,2 ve %0,1.
- v2.0'da sıralama tablosu olmadığı için sorun değil. **v2.1'in haftalık sıralamasında ilk hafta farkı önemli;** o işten önce yeniden bakılmalı.

### Açık şehir sayısı işleri değiştiriyor mu

Sunucunun kendi iş üreticisiyle ölçüldü (her durumda 300 iş):

| Açılan ek şehir | Ortalama net ücret | Dakika başına | Havuzdaki en iyi iş, dakika başına |
|---|---|---|---|
| 0 | 2.691 LGC | 727 | 938 |
| 6 (Karadeniz) | 4.342 LGC | 776 | 930 |
| 21 (üç paket) | 4.649 LGC | 790 | 950 |
| 71 (hepsi) | 4.869 LGC | 790 | 943 |

Şehir açınca işler uzuyor ve iş başına ücret artıyor; dakika başına kazanç yaklaşık %7–9 yükseliyor, en iyi iş aynı kalıyor. LGC ile açılan şehir de aynı etkiyi yapıyor (en ucuz 5 şehirle ortalama 4.033 LGC). Simülasyon bu farkı içermiyor; kısa girip iş yollayan oyuncuda gerçek etki tablodakinden biraz büyük olabilir.

### Yargım

Dengeyi bozmuyor: ilk iki haftayı hızlandırıyor, seviyeyi atlatmıyor, uzun vadeli puanı değiştirmiyor. Hesapta bulunan üç açık 25 Aralık kararlarıyla kapandı, biri duruyor:

1. **Altın'dan LGC'ye kaçak (Ö3) — kapandı.** Paket şehrini önce 10 Altın'la açıp sonra paketi alan, o şehir için 21.700 LGC'ye kadar para alabilirdi; en uç durumda 21 şehirden 279.000 LGC çıkardı. Artık LGC değil, 10 Altın geri geliyor.
2. **5 Altın artıyordu (Ö4) — kapandı.** Ürünler 50 ve 130 oldu.
3. **Şehirler bitince Altın'ın işi kalmıyordu (Ö5) — kapandı.** Yoğun oyuncu bütün şehirleri 10. günde, ortalama oyuncu 18. günde açıyor. O andan sonra Altın satılmaz.
4. **Duruyor, bizimle ilgisiz:** yoğun oyuncu teslimat puanı tavanına (150.000) 11. günde varıyor; haftalık puanı ilk hafta 109.016 iken üçüncü hafta 1.045'e düşüyor. v2.1 sıralamasından önce çözülmeli.

İş havuzunun tır sayısıyla büyümesi ayrı bir iş olarak bekliyor. O kural değişirse bu hesap yenilenir.

## 9. Ne nerede denenir

| Emülatörde ve Unity Editor'da | Yalnız gerçek telefon ve mağaza test hesabıyla |
|---|---|
| Üç paket, açık şehir karşılığı, rozet, puan dışı tutma | Gerçek ödeme penceresi, altı ürünün mağazadan gelen fiyatı |
| Altın cüzdanı, Altınla açma, Kurucu'nun 50 Altın'ı | Altın'ı art arda iki kez almak |
| Aynı satın almanın iki kez, aynı anda ve kesilip yeniden gönderilmesi | Apple ve Google'dan gelen gerçek kanıtın doğrulanması |
| Sahte, bozuk, başka uygulamaya ya da ürüne ait kanıtın reddi | Oyun kapanınca bekleyen satın almanın geri gelmesi |
| İade, kısmi iade, iadenin geri çevrilmesi, az para ya da az Altın varken iade | Mağazadan verilen iadenin oyuna yansıması |
| Misafir, bağlama, hesap silme, geri yükleme sayısı | "Satın alımları geri yükle" ve yeni telefonda geri gelme |
| Bütün ekranlar üç boyutta ve üç dilde | Ebeveyn onayı (Apple), geciken ve reddedilen ödeme (Google) |

- Emülatörde mağaza taklit edilir; gerçek mağazaya bağlanılmaz.
- **iPhone:** Apple test hesabı ya da TestFlight; para çekilmez [A7]. Test ortamında tam, reddedilen ve kısmi (%50) iade denenebiliyor [A14]. Mac ve gerçek cihaz gerekir.
- **Android:** Play Console'da "license tester" hesabı; test kartlarıyla onay, ret ve gecikme denenir [G6]. Test hesabında onaylanmayan satın alma 3 gün yerine **3 dakikada** iade olur.
- Gerçek kanıtın doğrulanması canlıya geçiş oturumunda, sizinle birlikte yapılır.

## 10. Siz ve Ethem ne yapacak

Mağaza hesaplarının kurulu olduğunu 25 Aralık'ta söylediniz. Satış için **ayrıca** ücretli uygulama sözleşmesi, banka ve vergi bilgisi gerekir; bunların etkin olup olmadığına bakılmalı. "Hesap sahibi" işlerini yalnız o kişi yapabilir. Diğer satırlardaki paylaşım önerimdir.

### Önce (kod beklemeden başlayabilir)

| # | İş | Kim | Not |
|---|---|---|---|
| 1 | Mali müşavirle görüşmek: kişi mi şirket mi, istisna belgesi, gelir paylaşımı | Siz + Ethem | Hesap bilgileri buna bağlı; **ilk iş** |
| 2 | App Store Connect → **Paid Apps Agreement**, banka ve vergi bilgileri etkin mi | Hesap sahibi | Etkin değilken satın alma ürünü gönderilemez [A8] |
| 3 | **App Store Small Business Program** başvurusu | Hesap sahibi | 2'den sonra. İndirim, onaylanan ayın bitiminden 15 gün sonra başlar [A6]; geç kalınan her ay %30 |
| 4 | Play Console → **ödeme profili**, banka ve vergi bilgileri etkin mi | Hesap sahibi | |
| 5 | Play Console → hesap grubu ve **düşük ücret kaydı** | Hesap sahibi | %15 için kayıt gerekiyor [G2]; 31 Aralık sonrası için konsola bakılır |

### Ürün kurulumu (Altın miktarları kesin: 20 / 50 / 130)

| # | İş | Kim | Not |
|---|---|---|---|
| 6 | App Store Connect'te **altı ürün**: üç paket **Non-Consumable**, üç Altın **Consumable**; temel ülke Türkiye, bölüm 1'deki fiyatlar, üç dilde ad ve açıklama, Aile Paylaşımı kapalı | Siz | Metinleri ben hazırlarım. Ürün kimlikleri bölüm 1'de; açıldıktan sonra değişmez |
| 7 | Altı ürünün inceleme görüntüsü | Siz | Oyundan ben çıkarırım |
| 8 | App Store Connect'te **In-App Purchase anahtarı** | Ethem | Dosya repoya girmez, mesajla gönderilmez; canlı geçiş günü Secret Manager'a konur |
| 9 | İç teste ödeme kütüphanesi içeren bir Android sürümü yüklemek | Ethem | Google satış özelliklerini bundan sonra açıyor [G7] |
| 10 | Play Console'da aynı altı ürünü açmak ve etkinleştirmek; "çoklu adet" kapalı | Siz | Ürün kodu değişmez ve yeniden kullanılamaz [G8] |
| 11 | Google Cloud'da Play Developer API'yi açmak; sunucu hesabına Play Console'da sipariş yönetme **ve finansal verileri görme** izni | Ethem | İkincisi iade listesi için [G10]. Yalnız bu uygulama için |
| 12 | Test hesapları: Apple Sandbox, TestFlight, Play license tester | Siz + Ethem | İkinizin telefonu |

### Yayından önce

| # | İş | Kim | Not |
|---|---|---|---|
| 13 | App Privacy ve Data safety: **satın alma geçmişi** ve Unity paketinin beyan ettiği veriler | Siz | Listeyi ben hazırlarım |
| 14 | Yaş anketi: "uygulama içi satın alma var" | Siz | `sahibin-yapacaklari.md` güncellendi |
| 15 | Gizlilik politikası ve kullanım koşullarına satın alma, Altın, iade ve silme cümleleri | Siz | Aşağıdaki listeyle hukukçuya; **bu konuda bilgim yetersiz** |
| 16 | iOS ürünlerini **2.0.0 sürümüyle birlikte** incelemeye göndermek | Hesap sahibi | İlk ürün yeni sürümle gönderilmek zorunda [A9] |
| 17 | Gerçek telefonlarda bölüm 9'daki sağ sütunu denemek | Siz + Ethem | Tek sayfalık deneme listesi vereceğim |

### Hukukçuya sorulacaklar

1. **Hesap silinince kalan kayıt:** kişisel bilgi içermeyen, işlem numarasının özeti. Özet, elinde işlem numarası olan biri tarafından yeniden hesaplanabilir. KVKK ve GDPR bunu yine de kişisel veri sayar mı? Gizlilik metnine hangi cümle yazılmalı?
2. **Saklama süresi:** paketler için "oyun yayında kaldığı sürece" yeterli mi? Geri yüklenmeyen Altın alımları için daha kısa bir süre mi gerekir?
3. **İade sonrası geri alma:** paket şehirlerini ve Altınla açılan şehirleri kilitlemek, LGC ve Altın'ı geri almak, yetmeyeni sonraki satın almadan düşmek kullanım koşullarında nasıl yazılmalı?
4. **Türkiye tüketici hukuku:** dijital içerikte cayma hakkı, ön bilgilendirme ve satıcının kim olduğu.
5. **Reşit olmayanlar:** satın alma için ek bir metin gerekir mi?
6. **Harcanmamış Altın:** hesabını silen oyuncunun Altın'ının kaybolması önceden yazılırsa yeterli mi?
7. **Avrupa Birliği:** tüketici kurumlarının oyun paraları için Mart 2025 tarihli ilkeleri var. Bağlayıcı değil, ama kurumların yasayı nasıl okuduğunu gösteriyor. Oyun parası miktarlarının alınacak şeyin fiyatıyla uyuşmasını, gerçek para karşılığının açık yazılmasını ve 14 günlük cayma hakkına saygı gösterilmesini istiyor [H1]. Oyunu Avrupa'da açarsak ne yapmalıyız? *(Özgün metni açamadım, bir hukuk bürosunun özetinden okudum.)*

## 11. İş adımları ve kararlar

Her adımın sonunda durup size gösteririm. Canlı proje yalnız son adımda, sizinle birlikte.

| # | Adım | Çıktı |
|---|---|---|
| 1 | Sözleşmeler yeni kapsamla | Belge (**bitti**) |
| 2 | Sunucu: katalog ve üç paket; Altın cüzdanı, Altınla şehir açma, Kurucu'nun 50 Altın'ı; iade ve kısmi iade. Mağaza taklidiyle emülatör testleri | Kod, canlıda kapalı (**bitti**, 25 Aralık; emülatörde denendi) |
| 3 | Ekran tasarımı: mağaza, paket ayrıntısı, Altın, şehir panelinde iki fiyat, üst bar, kutlama, rozet, iade mesajı, misafir ve silme uyarıları. **Onayınız** | Gerçek oyun görüntüleri (**bitti**, 25 Aralık; onaylandı) |
| 4 | İstemci, taklit mağazayla: bütün durumlar ve üç dil | Kod (**bitti**, 25 Aralık; editörde yerel sunucuyla denendi, telefonda denenmedi) |
| 5 | Unity IAP'ı ayrı bir proje kopyasında kurmak, Android ve iOS build'i. **Önce** lisans ve disk alanı gösterilir | Build sonucu ve çakışma raporu (**bitti**: 25 Aralık'ta kopyada, 27 Aralık'ta 5.3.1 ana projede; Mac'te Xcode derlemesi bekliyor) |
| 6 | Gerçek mağaza bağlantısı: Apple ve Google doğrulaması, iade sorguları; mağaza çağrılarına süre sınırı (aşağıdaki not) | Kod, canlıda kapalı |
| 7 | Telefonda test hesabıyla deneme (bölüm 9) | Deneme listesi |
| 8 | Canlı geçişte açma: anahtarlar, izinler, komutlar, gerçek bir satın alma ve iadesi | Birlikte |

### 5. adımın sonucu (25 Aralık): deneme kopyasında kurulum

Unity IAP 5.6.2, sahibin şartları kabul etmesinden sonra **yalnız ayrı bir proje kopyasında** kuruldu. Ana projede hiçbir şey değişmedi. Önce paketsiz, sonra paketli derleme alındı ve ikisi karşılaştırıldı.

| Konu | Paketsiz | Paketli | Sonuç |
|---|---|---|---|
| Android derlemesi | Başarılı, 0 hata, 4 uyarı | Başarılı, 0 hata, 4 uyarı | Çakışma çıkmadı |
| APK boyutu (Development) | 107,6 MB | 109,9 MB | **+2,3 MB** |
| İzinler | 15 | 16 | Yalnız `com.android.vending.BILLING` eklendi |
| Ödeme kütüphanesi | yok | `billing` 9.0.0 | Google'ın son tarihi 31 Ağustos 2028 [G5] |
| İki bağımlılık çözücü | EDM4U | EDM4U ve Unity IAP'ın kendi bölümü | Aynı Gradle dosyasında yan yana; AndroidX ve Jetifier satırları iki kez yazılıyor, değerleri aynı |
| iOS Xcode projesi | alınmadı | Üretildi, 3 hata satırı | Üçü de kopyaya bilerek konmayan Firebase ve Google giriş dosyalarının eksikliği; paketten gelen hata yok |
| iOS içeriği | | StoreKit bağlandı, paketin Swift dosyaları eklendi | Firebase ve Google giriş satırları (Podfile), bildirim ve Apple ile giriş izinleri yerinde |

**Denenmeyenler:** iki APK da telefona kurulmadı, satın alma ekranı açılmadı. Xcode projesi Windows'ta derlenemez; son adım Ethem'in Mac'inde (`pod install`, sonra derleme). Projede "In-App Purchase" yeteneği satırını göremedim; Xcode'da "Signing & Capabilities" bölümünde bakılacak, yoksa elle eklenecek.

**Karar bekleyen konu: gizlilik.** Unity'nin kendi sayfasına göre 5.4 ve sonrası kişisel veri toplar ve satın alma olaylarını **oyuncunun izin durumuna bakmadan** gönderir. 5.6.2'nin kodunda da bunu okudum: proje Unity hesabına bağlı olmasa bile işlem numarası, ürün, fiyat, mağaza kanıtı ve cihaz bilgisi Unity'nin analiz adresine gidiyor. Paket ayrıca Firebase Analytics'in cihaz için verdiği numarayı okuyabiliyor. Ağ trafiğini ölçmedim. Aynı sayfaya göre 5.4'ten önceki sürümler kişisel veri toplamıyor; iki sürümün Apple gizlilik dosyası da bunu gösteriyor: 5.6.2 altı tür veri beyan ediyor (satın alma geçmişi, kullanıcı ve cihaz kimliği, kullanım ve tanılama verileri), 5.3.1 hiçbirini.

| Seçenek | İyi yanı | Kötü yanı |
|---|---|---|
| A. 5.6.2 | En yeni sürüm, Google son tarihi 2028 | Oyuncunun satın alma verisi Unity'ye gider, kapatılamaz; gizlilik politikasına ve mağaza formlarına yazılır |
| **B. 5.3.1 (önerim)** | Unity'ye satın alma verisi göndermiyor | Ödeme kütüphanesi 8.3.0: Ağustos 2027'den önce yükseltmek gerekir. Sonradan düzeltilen üç hata var; bizde sunucu her alımı kendisi doğruladığı için etkileri sınırlı, 6. adımda tek tek denenir |
| C. Kendi köprümüz | Üçüncü taraf yok | En çok iş ve bakım; iki mağazayı ayrı ayrı yazmak gerekir |

Yukarıdaki sonuçlar 5.6.2 içindir. Sahip aynı gün 5.3.1'in de denenmesini istedi ("Evet, dene"); sonucu:

#### 5.3.1 ile ikinci deneme (25 Aralık akşamı)

Yine yalnız deneme kopyasında. Ana projenin paket listesi değişmedi.

| Konu | Sonuç |
|---|---|
| Android derlemesi | Başarılı, 0 hata, 5 uyarı |
| APK içeriği (Development) | 110,0 MB (5.6.2 ile 109,7). Arada oyunun resimleri değiştiği için birebir karşılaştırılmaz; kod tarafında pakete düşen pay yaklaşık 1 MB, 5.6.2'dekinden 0,9 MB az. Dosyanın kendisi 118,3 MB görünüyor: 8,1 MB'ı, yeni derlemenin eskisinin üstüne yazılmasından kalan boşluk |
| İzinler | 16; paketsiz hâle göre yalnız `com.android.vending.BILLING` eklendi |
| Ödeme kütüphanesi | `billing` 8.3.0 |
| iOS Xcode projesi | Üretildi. Aynı üç hata satırı: kopyaya bilerek konmayan Firebase ve Google giriş dosyaları. StoreKit bağlı, Firebase ve Google satırları ile bildirim ve Apple ile giriş izinleri yerinde |
| Lisans | Metni 5.6.2'ninkiyle aynı; yeni şart kabul edilmedi |
| Yanında gelen paketler | Yalnız `services.core`. 5.6.2'nin getirdiği `services.deployment` ve `deployment.api` yok |

**Gizlilik, iki yerden bakıldı:**

- **Kaynak kod:** Unity'ye veri gönderebilecek iki yol var ve ikisi de ancak ek bir Unity paketi kurulunca derlenir: satın alma analizi (`com.unity.services.analytics`) ve işlem doğrulama (`com.unity.services.authentication` ile elle açılan bir ayar). İkisi de bizde yok ve kurulmayacak.
- **Çıkan dosyalar:** APK'nın içinde 5.6.2'de görülen satın alma ve analiz adresleri yok, analizin yalnız boş hâli var. Xcode projesindeki gizlilik dosyası 0 tür veri beyan ediyor (5.6.2'de 6).

Ağ trafiği telefonda ölçülmedi. Denenmeyenler ilk denemedekiyle aynı: telefonda açılmadı, satın alma yapılmadı, Xcode derlemesi Ethem'in Mac'ini bekliyor.

**Durum (27 Aralık):** sahip onayladı, 5.3.1 ana projeye kuruldu. Oyunu gerçek mağazaya bağlayan kod da yazıldı (`UnityStoreFront.cs`, sahte kütüphaneyle test edildi) ve `ClientLaunchSwitches.StorePurchases` ile kapalı duruyor. Gerçek mağaza, gerçek ödeme ve telefon denenmedi.

**6. adım için not (25 Aralık, sahip):** iade kontrolü teslimat ödülü alınırken de çalışır, yani oyuncu ödülünü beklerken mağazaya sorulur. Taklit mağaza hemen cevap verir, gerçeği geç kalabilir ya da hiç vermeyebilir. Gerçek bağlantı yazılırken:

- **Süre sınırı:** her mağaza çağrısına kısa bir süre sınırı konur. Süre dolarsa o alım "cevap yok" sayılır, teslimat ödülü beklemeden ödenir.
- **Tek alım hepsini tutmaz:** bugün bir alım bile cevapsız kalırsa sonraki çağrıda bütün alımlar yeniden sorulur. Son sorulma zamanı alım başına tutulacak; cevap verenler 24 saat boyunca yeniden sorulmayacak, yalnız cevap vermeyen, o da aralığı açılarak yeniden denenecek.
- İkisi de testle gösterilir: geç cevap, hiç cevap vermeyen tek alım ve hiç cevap vermeyen mağaza.

**Hesap işleri yetişmezse:** mağaza kartları sunucu ayarıyla gizli kalır, v2.0 yine çıkabilir. LGC ile şehir açma ve Kurucu'nun Altın'ı satıştan bağımsız çalışır. iOS'ta ilk ürün yeni bir sürümle gönderilmek zorunda olduğu için satış o zaman 2.0.1'i bekler.

### v2.0'a eklenen işler (24 Aralık planına göre)

Altın cüzdanı, defteri ve üst bardaki sayı · Altınla şehir açma ve panelde iki fiyat · 7. gün girişinde 5 Altın · üç Altın ürünü · Ege ve Karadeniz Hattı paketleri · Kurucu'ya 50 Altın · Altın iadesi ve kısmi iade · birden çok satın almanın iade kontrolü · mağazalarda bir yerine altı ürün ve denemeleri · silme penceresi ve silme sayfasında Altın uyarısı.

### Verilen kararlar (25 Aralık 2026)

| # | Konu | Karar |
|---|---|---|
| 1 | Altın | **v2.0'da var**; yalnız satın alınır ve şehir açar. Hızlandırma, süsleme ve tır özelleştirme sonraya kalır |
| 2 | Altınla şehir | Her kilitli şehir **10 Altın**; seviye şartı yok, ilk sevkiyat bonusu geçerli. LGC ile açma aynen kalır |
| 3 | Kurucu ödülü | 15.000 LGC + rozet + **50 Altın**, tek sefer |
| 4 | Paketler | **Üç paket**, kalıcı, şirket başına bir kez; içerikleri bölüm 1'de. Karadeniz "Önerilen" |
| 5 | Altın ürünleri | 20, **50** ve **130** Altın (Ö4: aynı fiyata 45 ve 125'in yerine; 5 Altın artmasın, büyük ürün gerçekten hesaplı olsun); tekrar alınır, süresi dolmaz |
| 6 | Fiyatlar | Bölüm 1'deki başlangıç fiyatları; 30 gün sonra bakılır. Koda, oyun metnine ve sözleşmeye yazılmaz; mağaza fiyatı gelmezse düğme kapalı |
| 7 | Şirket Puanı | Satın alınan LGC ve Altın eklenmez |
| 8 | İade | Paketin şehirleri kilitlenir, rozet kalkar, LGC ve Altın geri alınır. Yetmeyen kaydedilir, sonraki alımda düşülür ve önceden gösterilir. Bütün şirketlerde geçerlidir |
| 9 | Geri yükleme | Paketlerin şehirleri ve rozeti gelir; LGC ve Altın gelmez. Misafire ve hesabını silene önceden yazılır |
| 10 | Misafir | Satın alabilir; önce hesabını bağlaması önerilir |
| 11 | Hesap silinince kalan kayıt | Kişisel bilgi içermeyen, işlem numarasının özeti; nedeni ve süresi bölüm 5'te |
| 12 | Yer | Alt menüdeki Mağaza sekmesi ve kilitli şehir paneli; kendiliğinden açılan pencere yok |
| 13 | Unity IAP kurulumu | Evet, ama 5. adımda ve ayrı bir proje kopyasında |
| 14 | Reklamla yarı fiyat | Reklam izleyip şehri yarı LGC'ye açma 29 Aralık'ta **v2.0'a alındı** ([reklam-plani](reklam-plani.md)): günde en çok bir şehir, sunucu doğrulamalı. Pakette o şehir de çıkarsa karşılığı oyuncunun ödediği tutardır |

### Aynı gün onaylanan altı öneri

| # | Konu | Karar | Neden |
|---|---|---|---|
| Ö1 | Altın iade edilince Altınla açılan şehir | Önce cüzdan; yetmezse **en son açılanlar kilitlenir** | Yoksa al, harca, iade et yoluyla 13 şehir bedava kalırdı (bölüm 4) |
| Ö2 | Apple'ın kısmi iadesi | LGC ve Altın'ın **aynı oranı** alınır, şehirler ve rozet kalır | Paranın yarısı döndü diye paketin tamamı kapanmasın |
| Ö3 | Altınla açılmış şehir sonra pakette çıkarsa | LGC yerine **10 Altın geri gelir**, şehir pakete geçer | 10 Altın, 21.700 LGC'ye çevrilemesin (bölüm 8) |
| Ö4 | Altın ürünleri | Aynı fiyata **20, 50 ve 130** | Altın artmaz; şehir başına 30 → 24 → 23,1 TL |
| Ö5 | Açacak şehir kalmayınca | Altın satışı **kapanır**, nedeni yazar. Cüzdandaki Altın kalan kilitli şehirlerin hepsine yetiyorsa da kapanır | İşe yaramayacak Altın satılmasın. Ödemesi yapılmış ama işlenmemiş alım bu yüzden asla reddedilmez |
| Ö6 | 7. gün girişinde Altın | 10.000 LGC'nin yanında **5 Altın** | Ayda iki şehir; dengeyi bozmaz. Tek sefer ödeme ve ayrı defter kuralı geçerli |

## 12. Kaynaklar

**Unity**
- [U1] Satın almalar: https://docs.unity.com/en-us/iap/purchases
- [U2] Geri yükleme: https://docs.unity.com/en-us/iap/restore-purchases
- [U3] Google eklentileri: https://docs.unity.com/en-us/iap/use-google-play-billing-extensions
- [U4] 6000.3 sürüm listesi: https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.purchasing.html
- [U5] Değişiklik listesi: https://docs.unity3d.com/Packages/com.unity.purchasing@5.6/changelog/CHANGELOG.html
- [U6] Android derleme sorunları: https://docs.unity.com/en-us/iap/troubleshoot-iap-unity-2022
- [U7] Kurulum: https://docs.unity.com/en-us/iap/set-up-in-app-purchasing
- Paketin bağımlılıkları, gizlilik dosyası ve iOS yeteneği, paketin kendi dosyalarından okundu (geçici klasörde, projeye kurulmadı).

**Apple**
- [A1] App Store Server API: https://developer.apple.com/documentation/appstoreserverapi
- [A2] appAccountToken: https://developer.apple.com/documentation/appstoreserverapi/appaccounttoken
- [A3] İşlem kaydı alanları: https://developer.apple.com/documentation/appstoreserverapi/jwstransactiondecodedpayload
- [A4] İadeler ve bildirimleri: https://developer.apple.com/documentation/storekit/handling-refund-notifications
- [A5] Bildirim türleri: https://developer.apple.com/documentation/appstoreservernotifications/notificationtype
- [A6] Small Business Program: https://developer.apple.com/app-store/small-business-program/
- [A7] Test ortamı: https://developer.apple.com/help/app-store-connect/test-in-app-purchases/overview-of-testing-in-sandbox/ ve TestFlight: https://developer.apple.com/help/app-store-connect/test-a-beta-version/testing-subscriptions-and-in-app-purchases-in-testflight/
- [A8] Sözleşmeler: https://developer.apple.com/help/app-store-connect/manage-agreements/sign-and-update-agreements/
- [A9] Ürün gönderme: https://developer.apple.com/help/app-store-connect/manage-submissions-to-app-review/submit-an-in-app-purchase/
- [A10] Satın alınan oyun parası (3.1.1): https://developer.apple.com/app-store/review/guidelines/
- [A11] İade oranı: https://developer.apple.com/documentation/appstoreserverapi/revocationpercentage ve türü: https://developer.apple.com/documentation/appstoreserverapi/revocationtype
- [A12] İade geçmişi: https://developer.apple.com/documentation/appstoreserverapi/get-refund-history ve sınırlar: https://developer.apple.com/documentation/appstoreserverapi/identifying-rate-limits
- [A13] Tüketim bilgisi: https://developer.apple.com/documentation/appstoreserverapi/send-consumption-information
- [A14] İade denemesi: https://developer.apple.com/documentation/storekit/testing-refund-requests

**Google**
- [G1] Yeni ücretler ve tarihler: https://support.google.com/googleplay/android-developer/answer/16954621
- [G2] %15 kaydı: https://support.google.com/googleplay/android-developer/answer/10632485
- [G3] Tek seferlik ürünler, 3 gün kuralı: https://developer.android.com/google/play/billing/lifecycle/one-time
- [G4] Satın alma sorgusu: https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.products
- [G5] Kütüphane son tarihleri: https://developer.android.com/google/play/billing/deprecation-faq
- [G6] Test: https://developer.android.com/google/play/billing/test
- [G7] Hazırlık: https://developer.android.com/google/play/billing/getting-ready
- [G8] Ürün açma: https://support.google.com/googleplay/android-developer/answer/1153481
- [G9] Güvenlik ve iadede geri alma: https://developer.android.com/google/play/billing/security
- [G10] İptal listesi (Voided Purchases): https://developers.google.com/android-publisher/voided-purchases

**Vergi, fiyat ve hukuk**
- [V1] KDV %18'den %20'ye: https://developer.apple.com/news/?id=9o2nwe38
- [V2] Apple'ın vergi topladığı ülkeler (Ek B): https://developer.apple.com/support/downloads/terms/exhibits/Exhibits-to-Schedule-2-and-3-English.pdf
- [V3] Google'ın KDV topladığı ülkeler: https://support.google.com/googleplay/android-developer/answer/138000
- [V4] Dijital hizmet vergisi 2026–2027: https://taxnews.ey.com/news/2026-0117-turkiye-revises-digital-service-tax-rate-for-2026-and-2027
- [V5] Apple'ın geliştirici payı duyurusu: https://developer.apple.com/news/?id=gvnljl3f
- [V6] Gelir vergisi istisnası (ikincil kaynak, resmi metinden teyit edilmeli): https://www.muhasebenews.com/?p=171723
- [V7] 3 Aralık fiyat güncellemesi: https://developer.apple.com/news/?id=4o5ie73a
- [H1] AB oyun parası ilkeleri, CMS özeti (ikincil kaynak): https://cms.law/en/gbr/legal-updates/level-up-compliance-video-games-industry-in-the-spotlight-again-for-consumer-law-compliance
- Oyun fiyatları: App Store Türkiye ürün sayfaları (Truck Manager 2027, Moving Baron, Transport Tycoon Empire: City, Logistics Empire, Idle Miner Tycoon, Township).
