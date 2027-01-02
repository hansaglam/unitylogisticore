# LogistiCore — Yıl Sonu Sürüm Planı

Dec 8, 2026 · @han

## Takvim

Hedef: oyunun temelini kuran güncelleme yeni yıldan önce mağazada yayında olacak, kalan özellikler ardından gelecek güncellemelerle eklenecek. Yıl sonuna 23 gün kaldı. Mağaza incelemesi ve test payı düşülünce geliştirmeye yaklaşık 10 iş günü kalıyor. Bu yüzden yıl sonu sürümü (v2.0) dar tutuluyor, geri kalan her şey Ocak'tan itibaren güncellemelerle geliyor.

| Tarih | Aşama |
| --- | --- |
| 9–11 Aralık | Geliştirme (oyun sistemleri, 1–9. günler) |
| 12–14 Aralık | Görsel ve ses odağı (aşağıdaki bölüm) |
| 15–18 Aralık | Canlı geçiş: giriş, canlı Firebase, LIVE_HOLD'un açılması, Android ve iOS build |
| 19 Aralık | Kod dondurma: yeni özellik yok, sadece hata düzeltme |
| 19–21 Aralık | Cihazda test (iOS + Android), denge ayarı |
| 22 Aralık | App Store ve Google Play'e gönderim |
| 23–31 Aralık | İnceleme ve yayın. Tatil döneminde inceleme gecikebilir, reddedilirse düzeltme payı |

Gönderim 22 Aralık'tan sonraya kayarsa yıl sonu yayını riske girer.

**Güncelleme (12 Aralık):** Artık gün gün değil, iş iş ilerliyoruz (aşağıda "İş listesi (12 Aralık'tan itibaren)"). İşlere gün atanmaz; bir iş bitince sıradakine geçilir, birbirine bağlı olmayan işler paralel yürür. Sabit tarihler yalnız şunlar: İ9 canlı geçiş 15–18 Aralık (sahibiyle birlikte), 19 Aralık kod dondurma, 22 Aralık gönderim. İ9'a gelindiğinde İ2–İ6'dan bitmeyen kısım Ocak güncellemesine kalır. Aşağıdaki gün tabloları geçmiş kaydı olarak duruyor.

**Durum (8 Aralık akşamı):** Plandaki 1–4. günlerin işleri 8 Aralık'ta bitti ve main'e girdi. Takvimin yaklaşık 3 gün önündeyiz. 8 Aralık kararları (aşağıda) yaklaşık 3 ajan-günü paralel iş ekliyor. Bu iş öndeki 3 günü tüketiyor: geliştirme yine 18 Aralık'ta bitiyor, 22 Aralık gönderimi şu an risk altında değil, ama tampon kalmadı. Riskler: günlük Unity kontrolünün bir gün kayması, Firebase Analytics için paket/ayar değişikliği (kullanıcı onayı gerekir), ücretsiz model bulunamazsa yer tutucu modellerle gönderim.

**Güncelleme (24 Aralık):** v2.0'da kalan işler ve sıraları "24 Aralık kararları" bölümündedir.

## Temel kararlar

Aşağıdaki dört karar, kod yazımına başlamadan önce sabitleniyor. Gönderilen görseller referans; hedef aynı his, uygulaması mobilde çalışacak şekilde sadeleştirilmiş.

| Konu | Karar | Neden |
| --- | --- | --- |
| Görsel yaklaşım | 2.5D: düşük poligonlu 3D modeller, sabit izometrik kamera, URP | Kamyon kaplaması ve reklam ihaleleriyle gelen marka giydirmeleri doku değişimine iner; kamyon, forklift ve inşa ızgarası 2D sprite'a göre çok daha az iş |
| Ekran yönü | Yatay (landscape) | Geçiş zaten yapıldı; tüm yeni ekranlar yatay tasarlanır |
| Alt menü | 5 sekme: Dünya Haritası, Tesis, Sözleşmeler, Filo, Şirket | 7–8 sekme telefonda okunmuyor. İnşa modu Tesis'in içinde, İşletmeler Şirket'in içinde. Eski depo ticareti kaldırıldı; Şirket'teki "Pazar" düğmesi kilitli ve "Yakında" (oyuncular arası araç pazarı v2.3) |
| Para birimi | İki birim: LGC (oyunda kazanılan) + Altın (gerçek parayla alınan premium birim) | Ayrıntı: Para birimleri bölümü. Altın v2.0'da yalnız satın alınır ve şehir açar (25 Aralık) |

Görsel varlıklar: Mekanik önce basit yer tutucu modellerle kurulur. Ücretli paket bütçesi yok; v2.0 için asgari varlık seti ücretsiz kaynaklardan ve kendi modellerimizden oluşur (aşağıdaki tablo). Kamyon tasarımları gerçek markalara benzememeli (Vektor gibi kurgusal markalar kalır).

### v2.0 asgari varlık seti

Oyuncunun başlangıçta ihtiyacı olan her şey Aralık'ta hazırlanır; daha fazla araç ve dorse sonraki güncellemelerle eklenir.

| Varlık | v2.0'da adet | Kaynak |
| --- | --- | --- |
| Çekici (tır kabini) | 3 model, her biri renk/giydirme dokusu takabilir | Kenney veya Quaternius ücretsiz paketleri; uygun yoksa Unity ProBuilder ile basit özgün model |
| Dorse | 2 (tenteli, kutu) | ProBuilder ile kendimiz (basit kutu formu) |
| Forklift | 1 | Ücretsiz paket veya ProBuilder |
| Depo binası, rampa, bekleme alanı, depo bölümü | Her biri 1 | Kenney şehir/endüstri paketleri + ProBuilder |
| Çalışan karakteri | 1 model, renkli yelek varyasyonları | Quaternius ücretsiz karakter paketleri |
| Sesler | Motor, geri vites uyarısı, forklift, kutu, para, arayüz tıklaması | Kenney ses paketleri (CC0) + lisansı uygun ücretsiz kütüphaneler |

Kurallar:

- Sadece ticari kullanıma izin veren lisanslar (CC0 tercih); her varlığın kaynağı ve lisansı `docs/assets-lisanslar.md` dosyasına yazılır.
- ProBuilder Unity'nin ücretsiz paketi; basit kutu formundaki dorse, rampa ve yapıları doğrudan Unity içinde çıkarmak için yeterli.
- Üretilen tüm modeller aynı düşük poligon stilinde ve aynı renk paletinde tutulur, böylece farklı kaynaklar bir arada uyumlu görünür.

## Yıl sonu sürümü (v2.0) kapsamı

v2.0, temel döngünün tamamını oynanabilir ve canlı görünür hale getiriyor: Sözleşme al → tesiste hazırla → sevk et → kazan → geliştir. Listede olmayan her şey sonraki güncellemelere kalıyor.

İlk aşamada sadece karayolu açık: oyuncu yalnız kendi ülkesi içinde sözleşme alıp teslimat yapabilir. Tesis sahnesindeki demo sevkiyatlar da haritadaki Türkiye şehirlerine gider. Yurt dışı sözleşmeler, demiryolu ve denizyolu açıldığında sonraki güncellemelerle gelir.

| # | Özellik | v2.0'daki kapsamı |
| --- | --- | --- |
| 1 | Canlı Tesis Sahası (2.5D) | Kamyon gelir, rampaya yanaşır, forklift yükler, yükleme yüzdesi görünür, kamyon çıkar. Akış sözleşme sistemine bağlı |
| 2 | İnşa modu | 2 yapı: ek rampa (tesis 2 rampayla başlar, en fazla 5; her ek rampa 1 bekleme yeri ekler ve binayı dıştan büyütür) ve soğuk oda. Izgaraya yerleştirme, maliyet önizlemesi, etkisi. Kamyon şeridi inşaata kapalı. Backend doğrular |
| 3 | Sözleşmeler | Mevcut akışın yatay ekrana uyarlanması ve sonuç ekranı (net kazanç + gider dökümü, planlanan süre, Şirket Puanı katkısı); sözleşmelerde soğuk yük bilgisi |
| 4 | Filo (temel) | Araç listesi ve durumları (Aktif, Sevkiyatta, Bakımda, Boşta), sürücü atama, bakım |
| 5 | Dünya Haritası | Mevcut dikey dilim + aktif sevkiyatların takibi |
| 6 | Oyuncuyu tutan sistemler | Çevrimdışı kazanç, günlük görevler, bildirimler, ilk oyun rehberi (ayrıntı: sonraki bölüm) |
| 7 | Ekonomi dengesi | Para kazanma ve harcama tablosu; ilk 7 günün ilerleme hızı ayarlanır |
| 8 | Ölçüm | Firebase Analytics açılır: oturum süresi, 1. ve 7. gün geri dönüş, döngünün hangi adımında bırakıldığı |
| 9 | Canlı Yollar (20 Aralık kararı) | Türkiye haritasında yer adlı, animasyonlu yol olayları; iyi sürpriz olay ("yol bomboş"); rota seçerken olaylı yolu görme, uzun yolculukta yolda "Devam et / Rotayı değiştir" kararı; ceza yok. Backend `road_events_v3` ([canli-yollar-tesis-anlari.md](canli-yollar-tesis-anlari.md) §6, ROUTE_CHOICE_CONTRACT "İ10 eki") |
| 10 | Tesis Anları (20 Aralık kararı) | Tesiste devrilen palet, kapıdaki tır, mola isteyen çalışan; 25 Aralık'tan sıkışan rampa kapısı ve bozulan forklift; dokunarak (palet el hareketiyle) çözülür, küçük LGC + XP; ekranda en fazla 3, günde 6 ödüllü. Backend `facility_moments_v2` ([canli-yollar-tesis-anlari.md](canli-yollar-tesis-anlari.md) §7, FACILITY_MOMENTS_CONTRACT). İkisi de günlük görevlere (`road`, `facility`) bağlanır |
| 11 | Tesis gelişimi (24 Aralık; bitti, `5425d31`) | Toplam teslimat sayısıyla avluya beş görsel parça eklenir (3, 10, 25, 60, 150 teslimat). Para, bonus ya da puan vermez. v2.0'da Tesis'e başka süs eklenmez |
| 12 | Şehir karakteri (24 Aralık kararı) | Her şehirden kendine uygun yükler daha sık çıkar (%50); ödeme değişmez. Yeni yük türü "Kuru gıda" ([sehir-karakteri-plani.md](sehir-karakteri-plani.md)) |
| 13 | Mağaza: üç paket ve Altın (25 Aralık'ta değişti; 24 Aralık'ta Altın'sız tek paketti) | Ege, Karadeniz ve Anadolu Hattı; 20/50/130 Altın; şehir başına 10 Altın; Kurucu'ya 50, 7. gün girişine 5 Altın ("25 Aralık kararları") |

### Personel sistemi (v2.0'ın temeli)

Şu an oyunda sadece şoför işe alınabiliyor. v2.0'da depo personeli ekleniyor; personel maaşını LGC ile alıyor ve oyuncu oyunda değilken de tesisi çalıştırıyor. Çevrimdışı kazancın asıl kaynağı personel oluyor.

| Rol | Ne yapar | Etkisi |
| --- | --- | --- |
| Şoför (mevcut) | Aracı sürer | Sevkiyat süresi, yakıt tüketimi |
| Depo işçisi | Yükü hazırlar, rafa dizer | Hazırlık hızı |
| Forklift operatörü | Rampada yükleme ve boşaltma | Yükleme hızı; forklift başına 1 operatör |
| Depo müdürü | Tesisi oyuncu yokken yönetir | Çevrimdışı çalışma süresini uzatır (örn. 4 saat → 8 saat); boşalan rampaya otomatik sözleşme alır |

Kurallar:

- Her çalışanın seviyesi, maaşı (saatlik LGC) ve tek bir uzmanlık alanı var. Maaş, LGC için düzenli bir harcama kalemi olur ve ekonomiyi dengeler.
- Çevrimdışı çalışmayı backend hesaplar: oyuncu döndüğünde personel, rampa ve sözleşmelere göre ne kadar iş yapıldığı tek seferde bulunur. Simülasyon sadece oyuncu ekrandayken görsel olarak oynatılır.
- Rol yöneticisi (vardiya sorumlusu, operasyon müdürü) ve uzmanlaşma v2.1'e kalıyor.

Takvim etkisi: Personel sistemi 5–6. günlerde Backend ajanına, işe alım ekranı Arayüz ajanına ekleniyor. Bunun için Filo'daki kaplama seçimi v2.1'e kayıyor.

### 8 Aralık kararları

**Depo modeli.** Sözleşmeler her şehirden depo şartı olmadan alınır. Yükün çıktığı şehirde oyuncunun deposu varsa teslimat net kârına +%15 depo bonusu eklenir; 2'nin üstündeki her rampa +%2 ekler (5 rampada %21). Soğuk yüklü sözleşmelerde soğuk oda yoksa depo bonusu %5, varsa %15 (+ rampa payı). Sözleşmeler "soğuk yük" bilgisini taşır. Bonusu backend hesaplar.

**İnşa modu.** "Depo bölümü" ve ayrı "bekleme alanı" yapıları kaldırıldı. İnşa edilebilenler: ek rampa ve soğuk oda.
- Rampa: tesis 2 rampayla başlar, en fazla 5. Rampa sayısı ile bekleme yeri sayısı her zaman eşittir. Her ek rampa binayı dıştan büyütür (yeni kapı/kanat). 2. ve 3. kademe fiyatları 1. kademenin 2 ve 3 katı.
- Soğuk oda: depoya kurulan yükseltme; 2.5D sahnede soğutma üniteli ayrı bölüm olarak görünür.
- Kamyon şeridi ızgarada inşaata kapalıdır; yapılar ve süsler yolun üstüne gelmez.
- Rampa sayısı kadar kamyon aynı anda yanaşır; fazlası bekleme yerlerinde sırada görünür.

**Şirket Puanı (kalıcı).** Eski repodaki `logisticoreyeni/backend/src/leaderboardScore.ts` formülü temel alınır: teslimat, seviye, itibar, filo/tesis değeri, kasa, cezalar. Yeni oyuncu 0'dan başlar, her parça tavanlıdır.
- Teslimat puanı = mesafe × yük zorluğu (genel 1,0 / elektronik 1,2 / soğuk 1,3 / ağır 1,5) × teslim durumu (zamanında 1,0 / geç 0,6), azalan getirili.
- Altınla alınan hiçbir şey doğrudan puan vermez.
- Liderlik tablosu haftalık puanı sıralar, toplam puan yanında görünür. Sonuç kartındaki Puan kutusu teslimatın Şirket Puanı katkısını gösterir. Puanı backend hesaplar.

**Personel.** 2–3. seviye maaşları onaylandı (denge sırasında değişebilir). İşten çıkarmada tazminat yok. Maaş bir dönemin kazancını aşarsa o dönemin kazancı sıfır olur, kasadan düşülmez.

**Ekonomi.** Başlangıç parası 15.000 LGC kalır. İlk inşa görev ödülü yok; 1. gün sonu kasası 4.845 LGC kabul edildi (9 Aralık kararı).

### 9 Aralık kararları

- **Başlangıç şehri:** v2.0'da herkes Ankara'dan başlar (tesis Ankara'da). Şehir seçimi v2.2'ye kalır.
- **İnşaat süreleri (gerçek zaman, sunucu saatiyle):** ek rampa 1. kademe 3 dk, 2. kademe 15 dk, 3. kademe 45 dk; soğuk oda 24.800 LGC ve 20 dk. Fiyatlar değişmez.
- **Günlük giriş ödülü:** 1.000 / 1.500 / 2.000 / 2.500 / 3.000 / 4.000 / 10.000 LGC (1–7. gün). Seri kırılırsa 1. güne döner, 7. günden sonra döngü baştan başlar. Ödüllü reklamla o günün ödülü 2 katına çıkar. Altın gelince 7. gün ödülü Altın'a geçer. *(25 Aralık kararı: 7. gün 10.000 LGC'nin yanında 5 Altın verir; LGC'nin yerine geçmez.)*
- **Soğuk yükte rampa payı:** Soğuk yüklü sözleşmelerde de 2'nin üstündeki her rampa +%2 ekler.
- **Tesis görseli düzeltmeleri:** Rampa yerleri arasında en az bir tır genişliği boşluk; yükleme yüzdesi her rampa kapısının üstünde sabit gösterge ("Rampa 1 · %78"); giriş ve çıkış için ayrı şerit, kuyrukta sabit güvenli mesafe, rampaya yanaşmayı aynı anda tek tır yapar, hiçbir tır başka tırın ya da yapının içinden geçmez; şerit arsa girişinde biter, dışarıda ana yol görünür.
- **İnşa modu düzeltmeleri:** Hayalet yapı atanan yerde yarı saydam görünür; döndürme yok; süren inşaat sahnede şantiye görseli, ilerleme yüzdesi ve kalan süreyle görünür; "inşaat kuyruğu dolu" yerine kalan süreyi söyleyen açıklayıcı mesaj; demo modunda inşaat yerel olarak simüle edilir.

**Günlük görevler.** Gün sınırı UTC+3. Seri kırılırsa 1. güne döner. 7. gün ödülü, Altın sistemi gelene kadar büyük bir LGC ödülüdür *(25 Aralık: yanında 5 Altın da var)*.

**Canlı ortam.** İstemcide canlı komutlar (LIVE_HOLD) şimdilik kapalı kalır; canlı ortama geçişte birlikte açılır.

**Tesis görseli (yer tutucu/primitive ve ücretsiz CC0 modellerle).** Depo binası gerçekçi ölçüde (yaklaşık 24×16 m, tırın 2–3 katı); gerekirse arsa büyür ve kamera ayarlanır. Giriş ve çıkışta bariyerli güvenlik kulübesi ve görevli, arsanın çevresinde çit. Arsanın dışı çim ve ağaç; içeride asfalt yol, yön okları, park çizgileri. Bekleme alanı dışında başka firmalarınmış gibi park etmiş birkaç süs tır ve dorse (farklı renkler, hareketsiz), palet yığınları, yürüyen çalışanlar. Kamyon şeridi her zaman boş kalır. Mobil performans için poligon ve ışık sayısı düşük tutulur.

### 10 Aralık kararları (canlı geçiş ayarları)

Kullanıcı ve yönetici 10 Aralık'ta onayladı. Kararlar uygulama izni verir. Deploy ve canlı bağlantı yine kullanıcıyla birlikte yapılır.

- **Kenney modelleri:** Kullanıcı modellere baktıktan sonra karar verecek. O zamana kadar prefab slotlarında basit modeller kalır.
- **Firebase Analytics:** Kurulacak. Paket, mevcut Auth, Functions ve Firestore paketleriyle aynı sürümde (13.17.0) eklenir. v2.0'da yalnız temel oturum ve geri dönüş olayları gönderilir.
- **npm güvenlik güncellemesi:** Onaylandı. Şartlar: `--force` kullanılmaz ve `npm run validate` geçer.
- **Canlı Firebase proje kimliği ve bölge:** Canlı oyunda hangisi kullanılıyorsa o kullanılır. Yönetici değeri bulur, kullanıcı onaylar. Onaydan önce kod veya yapılandırmaya yazılmaz.
- **App Check:** v2.1'e kaldı.
- **Canlıda açık callable'lar:** `getMyMarketState` canlıda kapalı kalır. `getMyWorldEvents` istemci kullanıyorsa açılır.
- **Functions ölçeği ve bütçe:** `maxInstances` 10. Bütçe uyarıları ayda 20$ ve 50$.
- **İşlem kayıtları:** 30 gün saklanır (komut makbuzlarındaki TTL alanı).
- **Ödül ekranı:** Tutarlar küsuratsız gösterilir.
- **Pazar:** v2.3'te (Mart) gelir. Şimdilik kilitli ve "Yakında" etiketli kalır (9 Aralık kararı geçerli).

### 21 Aralık kararları — merkez şehir ve şehir açma (v2.0)

Sahibin 21 Aralık kararı (madde 4) ve onaylı uygulama planı (Ş1–Ş12). Sözleşme: [CITY_UNLOCK_CONTRACT](../api-contracts/CITY_UNLOCK_CONTRACT.md); fiyat tablosu: [v2-ekonomi-tablosu.md](v2-ekonomi-tablosu.md) "Şehir açma". 9 Aralık'taki "herkes Ankara'dan başlar, şehir seçimi v2.2" kararının yerini alır.

- **Başlangıç şehirleri:** Ankara, İstanbul, İzmir, Bursa, Antalya, Adana, Diyarbakır, Trabzon herkese açık (`tr-cities.json`'da `legacyId`'li 8 il).
- **Merkez şehir:** ilk açılışta, giriş ekranından sonra ve rehberden önce, 81 ilden biri bir kez seçilir ("sonradan değiştirilemez" uyarısı ve onay). Depo (2 rampa) orada kurulur, Ankara deposu verilmez. Depo bonusu merkezden çıkan işlere uygulanır. Kodda "tesis şehri herkes için Ankara" olan her yer (tesis, depo bonusu, şehir panelindeki depo satırı, harita açılış odağı) merkeze bağlanır. Eski oyuncular v2.0'a ilk girişte bir kez seçer.
- **Ücretsiz komşular:** merkeze en kısa karayoluyla en yakın 2 kapalı şehir ücretsiz açılır (eşitlikte küçük id); seviye şartı yok.
- **Fiyat:** en yakın başlangıç şehrine karayolu mesafesiyle halka. ≤150 km 2 birim (sv. 2), 151–300 km 4 birim (sv. 4), 301–450 km 6 birim (sv. 6), 451+ km 8 birim (sv. 8); nüfus kademesi 1–2 olana +1 birim; 1 birim = 3.100 LGC. 73 şehir, toplam 942.400 LGC; halkalar 19/39/13/2. Altınla açma yok (22 Aralık: gerçek parayla satılan şehir paketleri ayrı bir yoldur, "22 Aralık kararları"; 24 Aralık: ilk paket v2.0'da çıkar, "24 Aralık kararları"). *25 Aralık'ta değişti: Altınla açma v2.0'da var, her kilitli şehir 10 Altın, seviye şartı yok; LGC fiyatları aynen kalır ("25 Aralık kararları").*
- **İş üretimi:** teklifler yalnız açık şehirler arasında (çıkış ve varış). 22 Aralık: çoğu iş merkezden çıkar ve yeni açılan şehre her havuzda iş gelir ("22 Aralık kararları", teklifler).
- **İlk sevkiyat bonusu:** açılan şehre **varışlı** ilk tamamlanan teslimatta bir kez (çıkışı yeni şehir olan teslimat bonus almaz; sahip kararı a, 21 Aralık), fiyatın %25'i, 50 LGC'ye yuvarlanır; ledger'da ayrı satır.
- **Arayüz:** kapalı şehir haritada soluk ve kilitli; şehir panelinde fiyat, gereken seviye, "Aç" (yetmiyorsa "Seviye N'de açılır"), onay, kısa kutlama. Merkez seçim ekranı Filo kalıbında (harita, liste/arama, ücretsiz komşu önizlemesi).
- **Backend:** merkez seçimi ve açma sunucuda doğrulanır (seviye, bakiye, zaten açık, merkez bir kez); ledger reason `city_unlock`; istemcide LIVE_HOLD arkasında. Analytics `hq_selected`, `city_unlocked`.

İşler: Ş1 sözleşme ve belgeler, Ş2 saf fiyat/halka/komşu/seviye hesabı, Ş3 `selectHeadquarters`, Ş4 `unlockCity` + açık şehir okuması, Ş5 Ankara → merkez (tesis ve bonus), Ş6 teklifler yalnız açık şehirler arasında, Ş7 ilk sevkiyat bonusu, Ş8 istemci okuma modelleri ve komutlar, Ş9 merkez seçim ekranı, Ş10 haritada kilitli şehirler ve açma akışı, Ş11 istemcide Ankara → merkez, Ş12 analytics.

**Sahip kararları (21 Aralık, önerilerin hepsi onaylandı):**
1. Eski tesis merkeze rampaları, soğuk odası ve çalışanlarıyla taşınır; Ankara'da depo kalmaz.
2. Merkezin kendisi ilk sevkiyat bonusu almaz; iki ücretsiz komşu kendi fiyatlarının %25'ini alır.
3. Bir mesafe kademesinde açık varış yoksa iş en yakın açık şehre gider.
4. Eski açık teklif ve teslimatlar dokunulmadan biter; yeni kurallar yalnız yeni tekliflere uygulanır.

### 22 Aralık kararları

Sahibin 22 Aralık kararları. Aşağıdaki yol haritası ve v2.1 listeleri bu sıraya göre güncellendi; satın alma sırası ve paketler 24 Aralık'ta değişti ("24 Aralık kararları").

**Açılış ekranı (yayın öncesi).** Açılıştaki "Made with Unity" ekranı kaldırılacak (Unity 6 Personal'da izinli). Yeni açılış görselini biz hazırlıyoruz. Görsel gelene kadar açılış ekranına ve diğer görsellere dokunulmaz, bu iş başlamaz.

**v2.0 sonrası sıra.** İlk iş Altın, uygulama içi satın alma ve şehir paketleri; hemen ardından haftalık sıralama tablosu. Diğer v2.1 işleri bunlardan sonra gelir. *(24 Aralık'ta değişti: uygulama içi satın alma ve Altın'sız ilk paket v2.0'a alındı. Altın ve diğer paketler v2.1'de kalır; haftalık sıralama yine onların ardından gelir. 25 Aralık'ta yine değişti: Altın ve üç paketin hepsi v2.0'da; v2.1 haftalık sıralamayla başlar.)*

**Şehir paketleri.**
- Gerçek parayla, uygulama içi satın almayla doğrudan satılır; Altın'la alınmaz. *(25 Aralık: paketler için aynen geçerli. Tek tek şehirler Altınla açılabilir.)*
- Her paket birkaç şehri açar, yanında LGC ve Altın verir (örnek: 10 şehir + LGC + 5 Altın; 5 şehir + 50.000 LGC + 10 Altın). *(24 Aralık'ta değişti: v2.0'daki paket Altın vermez; Altın'lı paketler v2.1'de. 25 Aralık'ta değişti: üç paket v2.0'da, Karadeniz Hattı 20 Altın verir.)*
- Paket içeriğini, fiyatını ve hangi şehirlerin açılacağını biz belirleriz (örnek: Ege'den 5 şehir). Oyuncu şehir seçmez.
- Satın alınan LGC ve Altın Şirket Puanı'na eklenmez.
- LGC ile tek tek şehir açma yolu aynen kalır (21 Aralık kararları).
- Satın alma yalnız sunucu doğrulamasıyla işlenir.
- Karar bekleyenler: paket fiyatları ve sayısı; paketteki şehirlerin bir kısmı oyuncuda zaten açıksa karşılığı; paketle açılan şehirlerde seviye şartı ve ilk sevkiyat bonusu. *(24 Aralık'ta v2.0 paketi için karara bağlandı: tek paket, açık şehrin yerine açma fiyatı kadar LGC, seviye şartı yok, ilk sevkiyat bonusu geçerli. Son fiyat açık.)*

**Teklifler merkezden (seçenek B).** Cihaz testinde Adana merkezli yeni oyuncuya Ankara, İstanbul, Bursa ve Antalya arasında işler geldi: katalogdaki "Ankara'dan" işler herkes Ankara'dan başlarken yazılmıştı. Karar:
- Açık şehir kuralı aynı kalır (8 başlangıç + merkez + ücretsiz komşular + açılanlar).
- Katalogda Ankara'dan çıkan işler artık oyuncunun merkezinden çıkar: 5 tekliften 3'ü merkezden (depo bonusu bunlara), 2'si çeşitlilik için açık şehirler arasında.
- Yeni şehir güvencesi: açılan bir şehrin (ücretsiz komşular dahil) ilk sevkiyat bonusu alınana kadar her yenilemede o şehre merkezden en az bir iş gelir. İkiden çok bekleyen şehir sırayla döner. Verilmiş tekliflere dokunulmaz.
- 81 merkez simülasyonu: boş ya da zayıf liste yok, 900 km bandı sınır değil; en zayıf işler çok kısa güvence işleri (Bolu–Düzce 348 LGC). Güvence işine taban ücret önerisi reddedildi (22 Aralık): ilk sevkiyat bonusu zaten ekleniyor, kısa işe taban dakika başı kazancı bozar (`docs/backend/teklif-merkez-simulasyonu.md`).
- Sözleşme: [CITY_UNLOCK_CONTRACT](../api-contracts/CITY_UNLOCK_CONTRACT.md) §8a; ekonomi: [v2-ekonomi-tablosu.md](v2-ekonomi-tablosu.md) "Şehir açma".

**Android testi.** Android testini sahibin arkadaşı yapacak. Android build notu: `docs/release/android-deneme.md`.

**Misafir girişi (aynı gün).** Misafir girişi anonim bir Firebase oturumu açar. `createCompany` ve `selectHeadquarters` yalnız emülatör ortamında izinlidir (28 Aralık'ta değişti: ikisi lansman listesinde, canlıda açılır); bu ortamdan anlaşılır, build bayrağından değil. Canlıda LIVE_HOLD kapalı kalır. Sıra: giriş ya da misafir → merkez seçimi → rehber. Oyuncu sonradan Apple ya da Google ile girerse anonim hesap bu hesaba bağlanır. Canlı Firebase'de Anonymous girişini açma adımı `docs/release/sahibin-yapacaklari.md`'dedir.

### 24 Aralık kararları

Sahibin 24 Aralık kararları. Eski kararların değişen yerleri kendi bölümlerinde "24 Aralık'ta değişti" diye işaretlendi.

**v2.0'da kalan işlerin sırası.** Şehir karakteri, satış paketi, genel görsel, Google/Apple ile giriş, yayın hazırlığı. Tesis gelişimi bitti (`5425d31`); v2.0'da Tesis'e yeni süs eklenmez.

Genel görsel işine not: Almanca 1080'de kilitli şehir panelinde "Tüm işler" bağlantısı yer kalmayınca gizleniyor.

**Yaşayan Şehirler.** Dört adımda gelir; v2.0'da yalnız ilki var.

| Adım | Sürüm | Ne olur |
| --- | --- | --- |
| Şehir karakteri | v2.0 | Her şehirden kendine uygun yükler daha sık çıkar (ör. Denizli tekstil, Mersin taze meyve-sebze, Kayseri mobilya). Ödeme değişmez. Verilmiş teklifler eski kuralla biter |
| Şehrin ihtiyacı | v2.1 | Şehrin ihtiyacını karşılayan iş biraz fazla kazandırır. İhtiyaç teslimatla azalır, zamanla artar. "Günün özel yükü" fikri bunun içine girer. Önce ekonomi hesabı yapılır |
| Şehirle ilişki | v2.1 | Oyuncu bir şehirle çalıştıkça güven artar, daha iyi işler açılır. Önce ekonomi hesabı yapılır |
| Ortak hedef | v2.3 | Bütün oyuncular haftalık bir hedefi birlikte doldurur |

Şehir karakterinin ayrıntısı ve 81 şehirlik tablo: [sehir-karakteri-plani.md](sehir-karakteri-plani.md) (24 Aralık'ta onaylandı).

**Otopark anlaşması (v2.1).** Tesis için bir fikir; ayrıntısı konuşulacak. v2.0'da yok.

**v2.0 satış paketi.** *(25 Aralık'ta değişti: üç paket ve Altın, "25 Aralık kararları". Aşağıdaki paket Anadolu Hattı olarak kaldı.)* v2.0 tek bir satış paketiyle çıkar; Altın yoktur.
- İçerik: 10 şehir + 30.000 LGC + özel rozet.
- Şehirler: Kocaeli, Eskişehir, Mersin, Konya, Gaziantep, Denizli, Erzurum, Kayseri, Samsun, Van. Oyundaki toplam açma fiyatları 155.000 LGC.
- Paketteki bir şehir oyuncuda zaten açıksa yerine o şehrin açma fiyatı kadar LGC verilir.
- Paketle açılan şehirde seviye şartı yoktur; ilk sevkiyat bonusu geçerlidir.
- Satın alınan LGC Şirket Puanı'na eklenmez.
- Satın alma yalnız sunucu doğrulamasıyla işlenir.
- Açık kalanlar: son fiyat (öneri 499 TL), rozetin adı (öneri "Anadolu Hattı") ve görünümü, küçük bir ikinci paket olup olmayacağı.
- Altın ve diğer paketler v2.1'de kalır. *(25 Aralık'ta değişti: hepsi v2.0'da.)*

### 25 Aralık kararları

**İş listesi tır sayısıyla büyür ve kendini tekrar etmez.** (Sahip: "mantıklıysa evet", "sürekli herkese aynı işleri göstermeyelim". Sayılar gece çalışmasında simülasyonla seçildi, sahip 25 Aralık'ta onayladı.)
- 1 tırda 5, 2 tırda 7, 3 tırda 9, 4 ve üstünde 11 iş; hepsi alınabilir. Yeni tır alınca ek işler açık listeye hemen gelir.
- Bir listede aynı yol iki kez çıkmaz; son üç listede çıkan yollar daha seyrek gelir. Şirketlerin listeleri birbirinden farklıdır.
- Liste bitince ekranda yeni işlerin ne zaman geleceği yazar. Ayrıntı: CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki"; hesap: [v2-ekonomi-tablosu.md](v2-ekonomi-tablosu.md) son bölüm.

Sahibin 25 Aralık kararları. **"v2.0'da Altın yok, tek paket" kararı değişti.** Eski metinlerin değişen yerleri kendi bölümlerinde "25 Aralık'ta değişti" diye işaretlendi. Ayrıntı, fiyatlar ve denge hesabı: [satis-paketi-plani.md](satis-paketi-plani.md); teknik kurallar: [STORE_PURCHASE_CONTRACT](../api-contracts/STORE_PURCHASE_CONTRACT.md).

**Altın v2.0'da ve yalnız şehir açar.** Satın alınır; ayrıca Kurucu'ya 50, giriş ödülünün 7. gününde 5 Altın verilir. Hızlandırma, süsleme ve tır özelleştirme sonraya kalır.
- Her kilitli şehir 10 Altın. Altınla açarken seviye şartı yok, ilk sevkiyat bonusu geçerli. LGC ile açma ve fiyatları aynen kalır; oyuncu ikisinden birini seçer.
- Altın ürünleri: 20, 50 ve 130 Altın (önce 20/45/125 idi; fiyatlar aynı). Tekrar alınabilir, süresi dolmaz.
- Açacak şehir kalmayınca ya da cüzdandaki Altın kalan kilitli şehirlerin hepsine yetince Altın satışı kapanır ve nedeni yazar. Ödemesi yapılmış bir alım bu yüzden reddedilmez.
- 7. gün girişi: 10.000 LGC'nin yanında 5 Altın.
- Kurucu ödülü: 15.000 LGC + rozet + 50 Altın. Tek sefer, mevcut Kurucu hakkı kontrolüyle.

**Üç paket**, her biri kalıcı ve şirket başına bir kez:

| Paket | Şehirler | Yanında |
| --- | --- | --- |
| Ege Hattı | Manisa, Aydın, Muğla, Balıkesir, Kütahya | 20.000 LGC |
| Karadeniz Hattı ("Önerilen") | Giresun, Rize, Ordu, Artvin, Sinop, Zonguldak | 25.000 LGC + 20 Altın |
| Anadolu Hattı | Kocaeli, Eskişehir, Mersin, Konya, Gaziantep, Denizli, Erzurum, Kayseri, Samsun, Van | 30.000 LGC + özel rozet |

- Zaten açık şehrin yerine LGC açma fiyatı verilir; seviye şartı yok.
- Satın alınan LGC ve Altın Şirket Puanı'na eklenmez.
- Fiyatlar yalnız satış planında yazar; koda, oyun metnine ve sözleşmeye yazılmaz. Oyunda mağazadan gelen fiyat görünür, gelmezse düğme kapalı kalır. Yayından 30 gün sonra bakılır.
- Ürün içerikleri sunucuda tek sürümlü katalogda durur.

**İade ve geri yükleme.** İadede paketin şehirleri kilitlenir, rozet kalkar, verilen LGC ve Altın geri alınır. Yetmeyen kısım kaydedilir ve sonraki satın almada düşülür; oyuncu bunu almadan önce görür. İade bütün şirketlerde geçerlidir. Paketler geri yüklenir; LGC ve Altın geri yüklenmez, bu misafire ve hesabını silene önceden yazılır.

**v2.1 listesine:** reklam izleyip şehri yarı LGC'ye açma; günde en çok bir şehir, sunucu doğrulamalı.

**Aynı gün onaylanan ayrıntılar** (satış planı bölüm 11): Altın iadesinde önce cüzdan, yetmezse en son Altınla açılan şehirler kilitlenir. Apple'ın kısmi iadesinde LGC ve Altın aynı oranda alınır, şehirler ve rozet kalır. Altınla açılmış şehir pakette çıkarsa 10 Altın geri gelir ve şehir pakete geçer.

**Tesiste uğraş ve pürüzsüz açılış.** (Sahip: arıza ve bakım bu sürümde olsun, güzel efektleri olsun, takılmasın; haritadan Tesis'e geçiş bazen yavaş bazen hızlı. 24 Aralık'taki "Tesis gelişimi bitti" kararı oynanış için genişledi, süs eklenmez. Sayılar gece çalışmasında seçildi, sahip 25 Aralık'ta onayladı.)
- İki arıza: sıkışan rampa kapısı ve duman çıkaran forklift. Dokununca onarılır, devrilen palet gibi 150 LGC + 5 XP verir. Günlük sınır aynıdır (6 ödül), yani toplam kazanç değişmez. Arıza yüklemeyi durdurmaz, dokunulmazsa hiçbir kayıp olmaz.
- Aynı anda görünen anlar hep farklı türdendir (FACILITY_MOMENTS_CONTRACT §2.2).
- Her işaret ait olduğu şeyi ucuyla gösterir; hiçbir işaret şirketin tabelasını kapatmaz.
- Tabelada şirketin kendi adı yazar; açık rampa kapısından aydınlık depo görünür.
- Oturumun ilk Tesis açılışı 2,5 saniyeden 0,3 saniyeye indi, sonrakiler hep aynı sürede ([performans-butcesi.md](performans-butcesi.md) "Sekme geçişi ve bellek").

**Gece çalışmasının onayı.** (Sahip, 25 Aralık: "onaylanabilecek her şeyi sen onaylayabilirsin. Onay veriyorum.") Onaylananlar: iş sayısı 5/7/9/11, `road_events_v4` sayıları, arıza ödülleri, on iki ödülsüz başarım ve "Akşam Seferi" çizgisindeki bütün görüntüler (harita tırı ve olaylar, günlük ödül, Şirket, Filo, rozetler). Bakım ve telefon bildirimi yalnız öneridir. Push, canlı ortam, paket kurulumu, gerçek satın alma ve lisans kabulü bu onayın dışındadır.

### 26 Aralık kararları

**Yol olayları, ikinci tur.** (Sahip: "beklenmedik olayları çeşitlendirip algoritmasını sağlamlaştırmak ve daha eğlenceli kullanışlı hale getirmek istiyorum"; ekranlar ve sayılar aynı gün onaylandı.)
- **Mantıklı dünya** (`road_events_v5`, ROUTE_CHOICE_CONTRACT "Mantıklı dünya eki"): trafik iş giriş ve çıkışında, düğün cuma akşamı ve hafta sonu, sis en çok sabaha karşı; kar, sis ve fırtına bir ilin çevresini kaplar. Aynı yolda aynı olay 6 saat içinde tekrarlanmaz.
- **Yol anları** (`road_moments_v1`, ROAD_MOMENTS_CONTRACT): bazı teslimatlarda tırın başına küçük bir şey gelir ve oyuncu iki cevaptan birini seçer: yolda kalmış araç, düğün konvoyu, patlayan lastik, ek koli. Yaklaşık üç teslimatta bir, günde en çok 8; iş gelirine katkısı %1,6–2,9. Cevap verilmezse hiçbir şey değişmez. Şirket Puanı vermez.
- **Yol durumu:** sağ üstteki kart ve listesi: hangi olay ne zaman bitiyor, hangi tırı etkiliyor.
- **Yol günlüğü:** ödül kartında yolda yaşananlar kısa etiketler hâlinde.
- Dört anın da boyalı resmi var (27 Aralık, sahibin Gemini resmi); "Yol yardımı çağır" cevabının sonucunda ve günlükte servis minibüsü görünür.
- Sonraki iş: oyunu canlı sunucuya bağlamak ve yayın hazırlığı, sahiple birlikte.

### 27 Aralık kararları

**Yol anlarının bedeli var** (`road_moments_v2`, ROAD_MOMENTS_CONTRACT). (Sahip: "her şeyin bir bedeli olması lazım"; çeşitlendirme de istendi. Kurallar, sayılar ve ekranlar aynı gün onaylandı.)
- Her cevabın düğmesinin altında kazancı ve bedeli yazar: süre, para, XP ya da şans. "Bir şey değişmez" diyen cevap kalktı. Kartı kapatmak ya da cevap vermemek yine hiçbir şey kaybettirmez.
- Sekiz tür: yolda kalmış araç, düğün konvoyu, patlayan lastik, ek koli; yeniler kestirme yol, mola zamanı, gevşemiş yük, ucuz mazot. Uygun başka bir an varken son üç türden biri tekrar gelmez.
- İş gelirine katkısı en çok %2,15 (v1'de %2,85); hep hızlı cevabı seçenin geliri %0,3'e kadar azalır.
- Sekiz anın da boyalı resmi var (düğün konvoyu haritadaki resmini kullanır).

**Tırın hareketi.** (Sahip: haritada "titriyor, takılarak gidiyor, yoldan çıkıyor gibi", sahada "kayıyor gibi".)
- Haritada tır, yol çizgisinin küçük kırıklarını izlemez; yumuşatılmış bir izde gider (`MapTruckTrack`) ve sürekli döner. Yol çizgisinin kendisi değişmedi.
- Sahada tır rampaya gerçek manevrayla yanaşır ve çıkar (`FacilityManoeuvre`); tekerlekler yana sürüklenmez. Yanaşma 31–32, çıkış 19 saniye sürer (eskiden 25–28 ve 13–17). Tır çıkarken biraz daha açıldığı için şerit lambaları 0,8 m güneye, çitin dibine alındı. Sahada ziyaretçi tır varken aynı anda en çok 8 tır olur (`FacilityTruckYard.MaxBesideVisitors`); sonraki tır kapının dışında bekler.
- **Sürücüler ne seçti** (sahip, sesli görüşme): yol anına cevap verince öteki sürücülerin yüzdesi görünür. Cevaptan önce gösterilmez, seçimi etkilemez. Her türde 50 cevap birikene kadar satır hiç çıkmaz; uydurma ya da örnek sayı oyuncuya gösterilmez. Kimin ne seçtiği saklanmaz. Kurallar: `ROAD_MOMENTS_CONTRACT` §5a. Arkadaşa bağlantı gönderme fikri bekletildi (`yol-haritasi-fikirler.md`).

**Yayın hazırlığı: yedi karar** (sahip, "Evet, uygula").
- Unity IAP 5.3.1 kuruldu; gerçek mağazaya bağlanan kod hazır ve kapalı (`ClientLaunchSwitches.StorePurchases`).
- **Varış bildirimi** v2.0'da (`com.unity.mobile.notifications` 2.4.3): "Tırın varıyor". Telefonun kendisi kurar, sunucu istemez. Günde en çok 3; 22:00–09:00 arası (Türkiye) susar ve sabah 9'da haber verir; 15 dakika içinde varanlar tek bildirimde. Yukarıdaki "sevkiyat ve inşaat bitişi" planından yalnız sevkiyat yapıldı.
- **Çökme raporu** (Firebase Crashlytics 13.17.0) kuruldu ve kapalı (`ClientLaunchSwitches.CrashReports`); yalnız canlıda, yeni gizlilik metni yayımlanınca açılır. Rapora hesap numarası eklenmez.
- "Haftalık sıralama yeni sezonla **yakında** dönüyor" (tarih kalktı). Şirket ekranındaki "Pazar · Yakında" düğmesi v2.3'e kadar gizli.
- Beş banka komutu canlıda kapalı: 49 komut açılacak. Kullanım ölçümü (Analytics) v2.0'da kapalı.

## Oyuncuyu tutacak sistemler

Tycoon oyunlarında geri dönüşü en çok bu dört sistem belirliyor. Çevrimdışı kazanç ve günlük görevler oyunda zaten var, v2.0'da genişletiliyor; bildirimler ve ilk oyun rehberi yeni ekleniyor.

| Sistem | Oyuncuya ne yaptırır | v2.0 kapsamı |
| --- | --- | --- |
| Çevrimdışı kazanç | Oyun kapalıyken de tesis çalışır; dönünce "Yokken 45.000 LGC kazandın" ekranı | Oyunda zaten var; v2.0'da personele bağlanır (depo müdürü birikme süresini uzatır) |
| Bildirimler | "Sevkiyat tamamlandı", "Rampa inşaatı bitti" ile oyuncuyu geri çağırır | Sevkiyat ve inşaat bitişi, günde en fazla 3 bildirim |
| Günlük görevler | Her gün 3 kısa hedef (örn. 5 sevkiyat yap) ve giriş ödülü | Oyunda var; çeşitlendirilir: 7 görev türü (sevkiyat, inşa, personel, filo, şehir; 20 Aralık'tan yol ve tesis), 3 zorluk seviyesi, haftalık görev zinciri, ödül çeşitleri (LGC, Altın, hızlandırma, kozmetik). Giriş ödülü 7 günde Altın'la biter |
| İlk oyun rehberi | İlk 5 dakikada döngüyü bir kez eksiksiz oynatır | Adım adım: ilk sözleşme, ilk yükleme, ilk sevkiyat, ilk inşa |

Oturum içinde oyuncuyu ekranda tutan küçük dokunuşlar da eklenmeli:

- **Her zaman bir sonraki hedef:** Ekranda hep tek bir "Sonraki hedef" kartı (konseptteki "Üretim Tesisi Aç" kartı gibi).
- **Bekleme süreleri:** İnşaat ve sevkiyat süreleri kısa başlar (30 sn–2 dk), seviyeyle uzar. İlerisi için elmasla hızlandırma ve ödüllü reklam seçeneği.
- **Ödül anı:** Sevkiyat bitince para ve XP animasyonu, seviye atlayınca yeni yapının kilidinin açıldığını gösteren ekran.

Enerji sistemi (120/120) v2.0'dan çıkarılıyor: Oyuncuyu bekletiyor ve yakıt ile aynı işi görüyor. Yakıt oyun içi maliyet olarak kalıyor.

### 28 Aralık kararları

- **Üç paket onaylandı:** Unity IAP 5.3.1, `com.unity.mobile.notifications` 2.4.3 ve Firebase Crashlytics 13.17.0 (27 Aralık'ta kuruldular, açılmaları canlı geçişte).
- **Eski oyuncu sıfırdan başlar** (23 Aralık kararı onaylandı, `d1360e3`). Eski oyunun parası, seviyesi ve tırları taşınmaz. Bir kez Kurucu ödülü verilir: 15.000 LGC, Kurucu rozeti ve 50 Altın (ECONOMY_CONTRACT "Kurucu ödülü", COMPANY_CONTRACT `founder`).
- Haritada tırın şehir adının altından geçerken soluklaşması kabul edildi.
- Rehber açılınca harita merkeze odaklanır.
- **Filo geçişi** (`auto_repin_fleet_v2`): tır teslimattayken geçiş bekler ve o sırada yeni teklif gelmez. Bu kabul edildi. Canlıda yeni kurulan şirkette bu durum oluşmaz, çünkü geçiş ilk teklif havuzundan önce yapılır.
- `createCompany` ve `selectHeadquarters` lansman listesindedir ve canlıda açılır. 22 Aralık'taki "yalnız emülatörde" cümlesinin yerini alır.
- İzmir ve Isparta merkezinde iki işin aynı şehre gidebilmesi kabul edildi; düzeltmesi v2.1 (Ocak) listesinde.
- **Beş ekran düzeltmesi (sahip onayladı):**
  1. Eski oyuncunun Kurucu karşılamasında boyalı Kurucu rozeti ve 50 Altın görünür; rozet Şirket ekranında da aynı resimdir.
  2. Seviyesi yetmeyen şehirde Altınla açma düğmesi, sönük LGC fiyatıyla aynı hizada durur; kilitli şehrin altında demo düğmesi çıkmaz.
  3. Alt menüde yalnız Mağaza renklidir: boyalı küçük dükkân ve arkasında sıcak ışık. Sahte "yeni" işareti ya da sayı konmaz.
  4. "Seviye N gerekli" her ekranda aynı renkli etikettir.
  5. Dorsesi olmayan oyuncuya Filo'da Dorseler sekmesi ve "Dorse yok" satırı görünmez.
- **Tesis paneli yenilendi (sahip onayladı):** inşaat ve personel tek panelin iki sekmesi, beş boyalı resimle. Fiyatlar, süreler ve kurallar değişmedi; hepsi yine sunucudan gelir. Kurallar `ui-gorsel-cila/gorsel-kimlik.md` "Tesis sanatı", görüntüler `tesis-paneli/`.

### 29 Aralık kararları

- **Üç ödüllü reklam v2.0'da** (sahip: "Evet, başla", ekranları görünce "Evet, koy"). Plan ve elenen yerler [reklam-plani.md](reklam-plani.md), kurallar [AD_REWARD_CONTRACT](../api-contracts/AD_REWARD_CONTRACT.md). 10 Aralık'taki "reklamlı seçenekler v2.1'de" ve 25 Aralık'taki "yarı fiyata şehir v2.1'de" kararlarının yerini alır.
  1. Kilitli şehri yarı LGC'ye açma, Türkiye gününde bir şehir. Seviye şartı ve ilk sevkiyat bonusu aynı. Pakette o şehir de çıkarsa karşılığı, oyuncunun ödediği tutardır.
  2. Günlük giriş ödülünün LGC'si bir kez daha, günde bir. 7. gündeki 5 Altın katlanmaz.
  3. "Yokken kazandın" tutarı bir kez daha, günde bir, **en çok 10.000 LGC**. 30 günlük hesapta kasa az oynayanda %43, ortalamada %13, çok oynayanda %6 büyür; seviyeler değişmez.
- Reklam yalnız oyuncu düğmeye basınca açılır. Araya giren reklam ve bant yoktur. Yarıda kapanan reklam hak düşürmez. Altın ve Şirket Puanı vermez. Düğmede gelecek tutar yazar, "2 kat" yazmaz.
- Ödülü sunucu verir: Google'ın imzalı onayı gelmeden hiçbir şey ödenmez.
- iPhone'da izin formu ve takip penceresi açılmaz (eski oyun Eylül'de Apple'dan bu yüzden dönmüştü). Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de reklam düğmesi görünmez.
- Eklenti Google Mobile Ads 11.5.0; Firebase paketleriyle birlikte yükseltilir, tek başına yükseltilmez. `ClientLaunchSwitches.RewardedAds` ve canlı sunucunun `rewarded-ads` özelliği kapalı; canlı geçişte sahiple açılır. Yetişmezse yayın reklamsız çıkar.
- **Oyun küresel olacak:** ileride bütün ülkeler açılır. Uygulama simgesi, logo ve mağaza metni gibi kalıcı işler tek ülkeyi öne çıkarmaz.

### 30 Aralık kararları

- Sahip iç testi başlattı ve üç canlı kilidi açtı ("Evet, aç"): `LIVE_LAUNCH_APPROVED` (sunucu), `ProductionApproved` ve `LiveCommands` (oyun). Satış, reklam, çökme raporu ve kullanım ölçümü kapalı kalır.
- İç testte sunucunun yalnız fonksiyonları yüklenir (`functions:game-v2`); yeni Firestore kuralları yayın gününe kalır, eski oyun çalışmaya devam eder. Adımlar `docs/release/ic-test.md`; yüklemeyi sahip yapar.
- Kurucu ödülü, eski oyuna 28 Şubat 2027 gününün sonuna kadar kaydolanlara verilir; mağaza onayı gecikirse diye yayın gününden geniş tutuldu.
- Açılış filmi oyuna kondu ("Evet, koy"): 5,2 saniye; tır L yoldan iner, ışığın içinde uçağa dönüşür, dünyayı dolanıp turuncu bir yol bırakır, "LogistiCore" patlar, altına "Build your route" gelir. Harita ve sunucu bağlantısı arkada kurulur; ayrı yükleme ekranı yoktur. Dokunan oyuncu isme atlar. Geç kalırsa son karede küçük "Yükleniyor" halkası döner; sunucu cevap vermezse var olan "Tekrar dene" kartı gelir. İsim ve slogan Outfit 700. Ayrıntı [acilis/plan.md](acilis/plan.md).
- "Made with Unity" ekranı kapatıldı ("Evet, kapat"): oyun doğrudan kendi filmimizle başlar. Şartı Unity Personal'ın sınırıdır: son 12 ayda 200.000 USD altı gelir ve yatırım.
- Uygulama simgesi seçildi ve oyuna kondu ("Evet, koy"): turkuaz zeminde L yol ve kırmızı tır, Gemini ile boyandı. Kalıcıdır, tek ülkeyi öne çıkarmaz. Özel günlere özel simge ve açılış ilk yayından sonraya kaldı ([yol haritası](yol-haritasi-fikirler.md)).

### 31 Aralık kararları

- Sunucu tek işleve çevrildi ("Evet, çevir"): 49 ayrı işlev yerine `game`; açılıştaki dört okuma tek çağrı (`getMyStart`), oyun sunucuyu açılış filmi sırasında uyandırır (`docs/api-contracts/GAME_DOOR_CONTRACT.md`). Aylık ek ücreti yoktur. Sunucuyu hep uyanık tutmak (ayda yaklaşık 10 $) şimdilik kapalı (sahip: "Şimdilik kapalı"); sonradan yüklemede `--always-awake` ile açılabilir.

### 1 Ocak kararları

- "İlk dakikalar" paketi oyuna kondu ("Evet, koy"). Merkez seçilene kadar üst göstergeler, alt menü ve yol olayları görünmez; "Demo" yazısı ve örnek bakiye sunucusu olan oyunda hiç çıkmaz. Merkez, 81 boyalı şehir resmiyle seçilir; şehrin yükleri ve ücretsiz açılacak iki şehir, şehre dokununca görünür. Seçimden sonra kutlama kartı gelir. İlk tır yola çıkınca İşler bir kez kendiliğinden kapanır, kamera önce tıra, sonra bütün yola bakar. Sunucu ve ekonomi değişmedi. Ayrıntı [oyuncu-gozuyle/ilk-dakikalar-plan.md](oyuncu-gozuyle/ilk-dakikalar-plan.md).
- Tek işlevli sunucu canlıya yüklendi (sahip) ve oyunun bütün çağrıları `game`'e geçti. Eski 49 işlev, herkes yeni oyuna geçene kadar yerinde kalır (`docs/release/ic-test.md` bölüm 3).
- Sıfırdan başlama düzeltildi (sahibin denemesi). Hesabını silen ya da çıkış yapan oyuncuya karşılama ekranı yeniden gelir; önceden cihazda "görüldü" kaldığı için şirketsiz boş haritada kalıyordu. Firebase "giriş yapmış kimse yok" demeden karşılama geri gelmez, dönen oyuncu onu görmez. Yeni şirket kuran oyuncuya rehber de baştan gelir.
- Canlı sunucu Avrupa'ya taşınıyor ("Evet, hazırla"): veritabanı `eur3`'te olduğu için sunucu `us-central1` yerine `europe-west1`'de (21 Aralık'taki bölge kararının yerini aldı). Emülatör aynı kalır. Bölge oyunun içine yazıldığı için ilk telefon sürümünden önce yapılır; adımlar `docs/release/ic-test.md` bölüm 3.

### 2 Ocak kararları

Plan [telefon-notlari/plan.md](telefon-notlari/plan.md), iki sahip onayladı. Oyuncuya her zaman bir duygu yaşatılır: her işin başında ne hissedeceği yazılır.

- **Şirket adı** bir kez ücretsiz değişir, sonraki her değişiklik 10.000 LGC (22 Aralık'taki "sonradan değiştirilemez" kararının yerini aldı).
- **Plaka** `06 LC 01` biçiminde görünür: beyaz plaka, solda ülke kodlu mavi bant. Eski tırların kaydı değişmez (13 Aralık'taki `LX` kararının yerini aldı).
- **Yeni şehir:** her şehre ilk teslimat +15 XP verir ve "Şehri tanıdın" kartı çıkar.
- **İkinci tır ve şoförü** 2. seviyede hediye gelir; mevcut şirketler de bir kez alır. Sıradaki tır üçüncü tırın fiyatıdır (12 Aralık'taki 80.000 LGC'lik ikinci tırın yerini aldı).
- **Tesis:** bekleyen tır rampada durur, tırı olmayan rampada forklift çalışmaz. Görüntüdür, süre ve kazanç değişmez.
- **İlk kullanım turu** (sahip, 2 Ocak öğleden sonra; ayrıntı [telefon-notlari/gorduklerim.md](telefon-notlari/gorduklerim.md) ve [telefon-notlari/odul-rehberi.md](telefon-notlari/odul-rehberi.md)): "Ödülünü al" rehberi ilk kazancı, günlük ödülü ve ilk görevi birer kez gösterir; bekleyen ödül sayısı Şirket sekmesinde, ilk sırada "Sonraki hedef" kartında durur. Her tırın kendi şoförü vardır (`ownDriverId`, yalnız gösterim ve öneri). Hediye getiren seviye tek kartta kutlanır. Rampadan fazla tır avluda bekler; rampanın ışığı kapıyla açılıp kapanır.
- **Tesis boyandı** (sahip, 2 Ocak akşamı; ayrıntı [telefon-notlari/tesis-boya.md](telefon-notlari/tesis-boya.md)): tırlar, depo, avlu, forklift, yükler ve komşu depolar sahibin kendi resimlerinin boyasını giyer. Yüklenen tır kepenk inip farları yanınca çıkar. Forkliftin şoförü var, personel turkuaz yelekli ve kırmızı şapkalı, çatı altında ince camgöbeği ışık çizgisi var. Ölçüler, yollar, ışık ve kazanç değişmedi.
- **Tır özelleştirme** (sahip, 2 Ocak): ileride ETS'deki gibi tır modifiyesi gelecek; yalnız görünüm, güç vermez. Tesis'teki tırın rengi, şeridi, jantı ve takılan parçası şimdiden ayrı ayrı değişebilir; ekranı ve satışı yok.
- **Yayından önce sırada:** mini oyunlar (günde en çok 40 XP), yolculukta telsiz, elini sür ve yol defteri, tırın teslim ettiği şehirde kalması.
- **Arma** başarım ve LGC ile açılır, Altınla satılmaz. Teslimat hızlandırma reklamı yayından sonra.
- **Özel plakalar** v2.1'de haftalık sıralamayla gelir (Ethem): kendi yazısı 5 Altın, özel tasarım 10 Altın, yazıyı değiştirmek 5 Altın; yalnız görünümdür.

## Sonraki güncellemeler ve çıkarılanlar

Metindeki fikirlerin hepsi işe yarıyor, ama hepsi yıl sonuna sığmıyor. Düzenli güncelleme ayrıca oyuncuyu tutmanın kendisi: her ay yeni bir şey gelmesi geri dönüş sebebi.

| Sürüm | Gelecekler |
| --- | --- |
| v2.1 — Ocak | Önce haftalık sıralama tablosu (25 Aralık'ta değişti: Altın, satın alma ve üç paket v2.0'a alındı); mağazaların anlık iade bildirimleri (Altın'a hızlandırma gibi yeni bir kullanım gelmeden önce); (reklamla yarı fiyata şehir 29 Aralık'ta v2.0'a alındı); Yaşayan Şehirler'den şehrin ihtiyacı ("günün özel yükü" dahil) ve şehirle ilişki, ikisi de ekonomi hesabından sonra (24 Aralık kararı); otopark anlaşması (fikir, ayrıntısı konuşulacak); sonra ekipman yönetimi (forklift, raf, transpalet), vardiyalar ve uzmanlaşma, ek personel rolleri, kaplama mağazası (dorse, logo, üniforma), reklam ihaleleri, Premium üyelik (yetişmezse Şubat'a); düzeltme: İzmir ve Isparta merkezinde iki iş aynı şehre gidebiliyor (28 Aralık'ta kabul edildi; `city_unlock_v3`, `docs/backend/teklif-merkez-simulasyonu.md`) |
| v2.2 — Şubat | Başarılar ve rozetler, şehir atmosferleri: önce Ankara, İstanbul, İzmir |
| v2.3 — Mart | Otomasyon (rutin işlerin personele devri), haftalık etkinlikler, bütün oyuncuların birlikte doldurduğu haftalık ortak hedef (24 Aralık kararı), bölgesel talep (24 Aralık'ta değişti: bu konu v2.1'deki "şehrin ihtiyacı" ile gelir), **Pazar** (oyuncular arası araç alım-satımı: backend doğrulaması, LGC komisyonu, fiyat sınırları, ilan sınırı, yeni alınan araca satış bekleme süresi) |
| v3.0 — Bahar | İşletmeler: ilk olarak E-Ticaret; bölgesel ve global sıralamalar (haftalık sıralama zaten var) |
| Demiryolu/denizyolu ile | Yurt dışı sözleşmeler ve teslimatlar (ilk aşamada yalnız yurt içi karayolu) |
| Uzun vade | Üretim, liman ve perakende işletmeleri; oyuncular arası ekonomi |

### Reklam ihaleleri (v2.1)

Oyuncu kurgusal markaların (örn. Lokola) reklam ihalelerine girer. İhaleyi kazanınca markanın giydirmesi tırlarına uygulanır ve giydirmeli tırların her sevkiyatı ek LGC kazandırır. 2.5D tercihinin ana sebeplerinden biri bu: giydirme tırın 3D modeline doku olarak giydirilir.

- İhale: Süreli teklif penceresi; kazanmak için şirket seviyesi, filo büyüklüğü ve teslimat puanı gerekir.
- Sözleşme: Belirli sayıda tır, belirli süre (örn. 5 tır, 7 gün); süre bitince yenilenir ya da yeni ihale açılır.
- Kazanç: Sevkiyat başına ya da kilometre başına reklam geliri; geç ya da hasarlı teslimat geliri düşürür.
- Markalar kurgusal kalır. İleride gerçek markalarla reklam anlaşması da bu sistemle yapılabilir, ama bu ayrı bir sözleşme ve lisans konusu.

v2.0'da hazırlık: Tır modelleri giydirme dokusu takabilecek şekilde kurulur, böylece v2.1'de sistem kodu değiştirmeden eklenir.

### Premium üyelik (v2.1, yetişmezse v2.2)

Premium, oyuncuya konfor ve görünürlük satıyor, güç satmıyor. Haftalık sıralama gerçek ödül dağıttığı için şirket puanını ya da LGC kazancını doğrudan artıran bir avantaj (örn. "%20 fazla kazanç") Premium'a konmuyor; aksi halde sıralama parayla alınır hale gelir.

| Ayrıcalık | Türü |
| --- | --- |
| Reklam izlemeden reklam ödülleri (hızlandırma, 2 kat ödül; günlük sınırlar aynı) | Konfor |
| Her gün girişte az miktarda Altın | Değer |
| Çevrimdışı çalışma süresi +4 saat | Konfor |
| İkinci inşaat sırası (aynı anda 2 yapı) | Konfor |
| Her ay yeni, sadece Premium'a özel tır giydirmesi; üyelik bitse de kazanılanlar kalır | Kozmetik |
| Sıralamada Premium rozeti ve renkli şirket adı | Görünürlük |

Paket biçimi önerisi: Aylık abonelik + indirimli yıllık abonelik. Ayrıca tek seferlik bir "Başlangıç Paketi" (Altın + bir giydirme), abonelik istemeyen oyuncular için. Fiyatlar ekonomi dengesiyle birlikte belirlenir.

Mağaza kuralları: Abonelik şartları ve yenileme bilgisi satın alma ekranında açıkça yazılır, "Satın alımları geri yükle" düğmesi bulunur, abonelik durumu backend'de doğrulanır.

Bilerek ertelenenler:

- **Oyuncular arası ekonomi:** Hile, enflasyon ve moderasyon yükü getiriyor. Oyuncu sayısı ve aktif bir backend ekibi olmadan riskli.
- **Ülke seçimi:** Her ülke ayrı şehirler, simgeler ve çeviri demek. Başlangıçta Türkiye'deki 3 şehirle sınırlı.
- **Enerji sistemi:** Yukarıda açıklandığı gibi çıkarıldı.

## İş planı ve görev dağılımı

Üç ajan paralel çalışıyor, her biri kendi git dalında. Ana ajan planlama, iş dağıtımı ve birleştirmeyi yapıyor. Unity Editor'ü sadece siz açıyorsunuz ve her günün sonunda sonucu cihazda kontrol ediyorsunuz.

| Gün | Simülasyon ajanı | Arayüz ajanı | Backend ajanı |
| --- | --- | --- | --- |
| 1 (9 Ara) | Yer tutucu modellerle izometrik tesis sahnesi, kamera | 5 sekmeli alt menü, üst bar (para, elmas, yakıt) | Ekonomi tablosu, inşa ve çevrimdışı kazanç için API sözleşmesi |
| 2–4 | Kamyon → rampa → forklift → çıkış akışı, sözleşmeye bağlama | Tesis ekranı HUD'u, sözleşme ekranlarının yatay uyarlaması | İnşa doğrulaması, çevrimdışı kazanç hesabı |
| 5–6 (ilk yarı 8 Ara'da bitti) | İnşa modu ızgarası, yerleştirme | İnşa paneli | Personel sistemi (maaş, çevrimdışı çalışma) |

**8 Aralık kararlarından sonra güncel takvim** (1–4. günler ve 5–6'nın ilk yarısı 8 Aralık'ta bitti):

| Gün | Simülasyon ajanı | Arayüz ajanı | Backend ajanı | Tahmin |
| --- | --- | --- | --- | --- |
| 5 (9 Ara) | Kamyon şeridi inşaata kapalı, rampa 2–5 (bina dıştan büyür), soğuk oda bölümü, rampa sayısı kadar kamyon + bekleme sırası | İnşa paneli demo kartları (ek rampa, soğuk oda), soğuk yük etiketi, depo bonusu satırı | İnşa sadeleştirme (rampa 2–5, soğuk oda), depo bonusu + soğuk yük, 1. gün kasası; emulator testleri | 1 gün |
| 6 (10 Ara) | Tesis görseli 1 + 10 Aralık düzeltmeleri: kamera açılışta bina ve rampalara yakın, belirgin rampa kapıları (renkli kapı, dock ışığı, zemin işareti), yalnız aktif rampa sayısı kadar bekleme yeri, park alanında süs tırlar ve dorseler, palet yığınları, yürüyen çalışanlar, kulübe giriş kapısında, çim dokusu ve doğal ağaç grupları | Filo (temel), personel işe alım ekranı, kısa rampa göstergeleri ("R1 · %78"), sol üstte tüm rampaların özeti, "Haftalık sıralama Ocak'ta dönüyor" duyurusu, reklamlı seçenekler gizli | Şirket Puanı (kalıcı + haftalık birikim), teslimat puanı alanı | 1–1,5 gün |
| 7 (11 Ara) | Tesis görseli 2: ücretsiz (CC0) modeller, animasyonlar | Sonuç kartında Şirket Puanı, günlük görevler ve giriş ödülü ekranı | Günlük görevler ve giriş ödülü (UTC+3, seri, 7 günlük tablo) | 1 gün |
| 12 (12 Ara) | Canlı tesis: kendi low-poly modellerimiz (depo, rampa kapısı, tır, forklift), tırın yanaşma/geri manevra/çıkış animasyonu, kamera yumuşak yakınlaşma | Efektler: egzoz dumanı, toz, ışık/gölge/renk ayarı, efekt kalitesi ayarı | (Backend işi yok) 14 Aralık için ücretsiz ses/müzik adayları ve lisans kontrolü | 1 gün |
| 13 (13 Ara) | İnşaat bitince binanın belirme efekti, ikinci tur modeller (palet, süs araçlar, ağaçlar) | Ödül anları: paranın üst bara uçması ve sayarak artma, seviye kutlaması, buton ve ekran geçiş animasyonları, haritada çizilerek ilerleyen rotalar ve araç ikonları | — | 1 gün |
| 14 (14 Ara) | Sesin sahnede yerleşimi (motor, geri vites uyarısı, forklift, palet, depo ortam sesi) | Arayüz sesleri, müzik, Ayarlar'da müzik/efekt düğmeleri ve titreşim; uygulama ikonu, açılış ekranı ve mağaza görüntüsü taslakları | — | 1 gün |
| 15–18 (15–18 Ara) | Canlı geçiş: Android ve iOS build, cihaz testi, eski cihaz performansı | Canlı geçiş: Apple/Google ile giriş ekranı, LIVE_HOLD'un açılması, yazı boyutlarının cihazda kontrolü | Canlı geçiş: canlı Firebase bağlantısı, deploy (kullanıcıyla), eski kayıtların arşivi, denge ayarı | 4 gün |

### İş listesi (12 Aralık'tan itibaren)

Çalışma şekli:
- İşlere gün atanmaz. Bir iş bitince sıradakine geçilir; bağımlı olmayan işler paralel yürür.
- Her iş kendi dalında yapılır (ör. `feature/i2-turkiye-haritasi`), bitince `integration/v2-isler` dalına birleştirilir. `main`'e birleştirme sahibinin Unity testinden sonra.
- Her iş bitince test listesine (`docs/test/unity-test-listesi.md`) kendi bölümü eklenir (İ2, İ3…) ve kısa rapor verilir.
- Kurallar aynı: ajanlar Unity'yi açmaz, `main`'e birleştirme yok, deploy yok, LIVE_HOLD kapalı.

| İş | Kapsam | Bağımlılık |
| --- | --- | --- |
| İ1 | 12–14 Aralık görsel ve ses odağı ile 15 Aralık ses geri bildirimi düzeltmeleri (bitti, `integration/v2-day15`) | — |
| İ2 Türkiye haritası | 81 il merkezi kataloğu (id, ad tr/en/de, plaka, bölge, koordinat, nüfus kademesi, simge açıklaması) ve Türkiye karayolu ağı (otoyol ve devlet yolu koridorları). Mesafe, süre, yakıt ve kazanç backend'de bu ağdan hesaplanır. Haritada 81 şehir; yakınlaştırmaya göre küçük şehir adları gizlenir. Avrupa ülkeleri görünür ama kilitli ("Yakında"). Emulator seed'i güncellenir. Ayrıntı: "Harita genişlemesi" | — |
| İ3 Alternatif rotalar ve olaylar | Her iş için 2–3 rota (en kısa, en hızlı, otoyolsuz). İstemci yalnız seçtiği rotanın kimliğini gönderir. Olaylar: yol çalışması, kaza, kar, dağ geçidinin kapanması. Olay süreyi uzatır; oyuncu yolda alternatif rotaya geçebilir, backend doğrular | İ2 |
| İ4 Şehir merkezi ve iş kartı | Şehre dokununca panel: şehir adı, plaka, simge, depo durumu, bu şehirden çıkan işler. Sağdaki iş kartında simgeli akış: iş seç → rota seç (2–3 rota, renkli ve süreli) → araç ve sürücü ata → yola çıkar | İ2 (rota seçimi İ3) |
| İ5 81 şehir simgesi | Önce 81 ilin listesi ve her il için seçilen yapı sahibine gösterilir (ör. Ankara Atakule, İstanbul Galata, İzmir Saat Kulesi; bilinen yapısı olmayan illerde tanınan bir bina ya da doğal güzellik). Onaydan sonra hepsi aynı sade, düz çizim tarzında ve aynı renk paletinde, kendi çizimimiz olarak yapılır. Fotoğraf ya da telifli görsel kullanılmaz | Liste: yok; çizim: sahibinin onayı |
| İ6 Ekonomi dengesi | Kazanç, yakıt ve süreler 81 şehre göre ayarlanır; `docs/design/v2-ekonomi-tablosu.md` güncellenir | İ2, İ3 |
| İ7 Giriş | Apple ve Google ile giriş ve hesap silme. Canlı geçişe kadar kapalı bir ayarın arkasında durur, emulatorle test edilir | — |
| İ8 Build ve vitrin | Android ve iOS build ayarları ve adımları belgesi (paket adı ve bundle id canlı uygulamayla aynı; eski repodan kontrol). Canlı uygulamanın iPad desteği (`logisticoreyeni`, salt okunur). Unity 6 ücretsiz lisansta açılış logosunun kapatılabilmesi (resmi kaynak). İkon seçiminden sonra Google Play 1024×500 tanıtım görseli. Sahibinin yapacakları listesi: Firebase ayar dosyaları, Apple ve Google giriş ayarları, Android yükleme anahtarı, mağaza hesapları | Tanıtım görseli: ikon seçimi |
| İ9 Canlı geçiş | 15–18 Aralık, sahibiyle birlikte (aşağıda "Canlı ortama geçiş") | Sabit tarih |

**12 Aralık kararları:** İnşaattan sonraki seviye kutlaması için istemci üst bardaki son seviyeyi kullanır (sözleşme değişikliği yok). Seviye müziği (`ui_levelup_jingle_01`) ve `_gen_` sesler şimdilik kalır.

**12 Aralık kararları (İ4 ikinci test):** İş açılınca en kısa rota baştan seçili ve turuncu gelir. Depo bonusu satırı şehir panelinde işlerin altına küçük bir satır olarak döner. İ5 simge alanı (panel genişliği × ~0,42) onaylandı; çizimler bu ölçüye göre yapılır. Süreler hiçbir ekranda ham tarih olarak gösterilmez; geri sayım kullanılır ("Teklif bitişine 14 dk").

**12 Aralık kararları (İ4 üçüncü test):**
- Tır ve sürücü için sözleşme değişikliği yok; Kabul Et'ten sonra ekran kendiliğinden "Araç ve sürücü" adımına geçer.
- LGC oyuncunun gördüğü her yerde küsuratsızdır (kartlar, iş detayı, ödül, rota satırları).
- Şehir paneli genişlemez. İş kartında "Soğuk yük" yazısı yerine yalnız kar tanesi simgesi, rota sayısı için küçük "2 rota" etiketi.
- Varış her yerde geri sayımdır ("Varışa 12 dk"); detay ekranında yanında Türkiye saati "(17:42)". Ham UTC tarihi hiçbir yerde görünmez.
- Ekonomi hedefi (ortalama oyuncu, günde 2 × 20 dk): 2. tır 3.–4. gün, 3. rampa 2. gün, seviye 8 ikinci hafta. Uzun işin iş başına kazancı yakın işin ~2 katını geçmez; 2.–4. tır fiyatları artar. Yeni değerler simülasyonla önerilir, sahip onaylamadan uygulanmaz (İ6b).

**12 Aralık kararları (dördüncü):** İ6b ana önerisi onaylandı (alternatif B değil): yakın/bölgesel 1,30 LGC/km, uzun 1,10 LGC/km ve 400–900 km, teslimat ve görev XP'si düşer (eşikler aynı), 2./3./4. tır 80.000 / 120.000 / 170.000 LGC. Filo PlayMode testi kendi başına oturumsuz başlar. İngilizce saat 12 saatlik kalır ("5:42 PM"). Tek rotalı işin şehir kartında "Tek rota" etiketi görünür.

**12 Aralık kararları (beşinci):** İş kartındaki adım sekmeleri kart kaydırılırken üstte sabit kalır. Ödül uçuşu testi konumu çok küçük bir toleransla (0,001 tuval birimi) karşılaştırır. Karadeniz etiketi yeni yerinde (Trabzon–Rize'nin kuzeyi) kalır.

**13 Aralık kararları:**
- Kabulden sonra tır ve sürücü otomatik seçildiyse kart doğrudan "Yola çık" adımına geçer; seçilen tır ve sürücü özet olarak görünür ("VK-21 · Murat K.") ve yanında "Değiştir" düğmesi olur. Otomatik seçim ikisini de bulamazsa kart "Araç ve sürücü" adımında kalır.
- Haritadaki bütün denizlerin adı vardır: Karadeniz, Akdeniz, Ege Denizi, Marmara Denizi (en/de karşılıklarıyla). Büyük denizlerin adı denizin ortasında, boydan boya geniş ve harf aralıklı sade yazıdır (kıyıya bağlı değil; 12 Aralık'taki Trabzon–Rize konumunun yerini alır). Ege orta boyda adaların arasındaki boşlukta, Marmara küçük ve yalnız yakınlaşınca görünür. Büyük denizler daha uzaktan, küçükler daha yakından görünür. Deniz adı şehir adı, plaka, rota ya da yol olayı simgesinin üstüne binmez; çakışırsa yer değiştirir ya da o seviyede gizlenir.
- Ek (13 Aralık): Telefonların Türkiye görünümünde Karadeniz adı gizli kalır, kıyıya yedek yer yok. Gri karayolu ağı da deniz adlarını engeller; en/de uzun adlar en küçük telefonda gizlenebilir. Yalnız Marmara Denizi adı için devlet yolları engel sayılmaz, otoyollar sayılır; Marmara'nın yazı boyutu küçültülmez. Özetteki plaka ve sürücü adını backend verir (kurgusal plaka ve ad; sözleşmeye eklenir).

**13 Aralık kararları (9b24db2 testi):**
- İşe tek dokunuş: şehir panelinde ya da İşler listesinde bir işe dokununca doğrudan büyük iş ekranı açılır; ara küçük panel ve büyütme düğmesi zorunluluğu yok. Geri dönünce harita aynı yerde kalır.
- Teslimattaki her tır, rotası (turuncu) üzerinde ilerleyen bir tır simgesiyle görünür. Simgeye dokununca kısa kart: plaka · sürücü, "Ankara → Yalova", "Varışa 12 dk (17:42)". Simge her yakınlıkta okunur, şehir adlarının üstüne binmez; düşük efekt kalitesinde de görünür, yalnız animasyonu sadeleşir.
- İş listesi ve detay panellerinin arka planı tamamen opaktır.
- Büyük iş ekranında detay işin adıyla başlar ("Ankara → Yalova · 433 km"); hiçbir satır kesilmez.
- Rota seçenekleri anlamlı farklıdır: en hızlı rota en kısadan en az %10 daha kısa sürmüyorsa sunulmaz; sunulursa hız primi kartta görünür. Otoyolsuz rota için de benzer bir eşik backend'de belirlenir. Ekonomi tablosu ve simülasyon güncellenir.
- Ulaşım düğmesi şehir adlarını kapatmaz; şehir adı yerleşimi düğmeyi engel sayar.
- "Canlı operasyon bağlantısı yok" satırı yalnız geliştirici sürümünde görünür.
- Demoda üst bardaki LGC, seviye ve XP demo değerleriyle görünür.

**14 Aralık kararları (0e91a0e testi temiz):**
- Rota eşikleri onaylandı: en hızlı rota en az %10 kısa sürmeli, otoyolsuz rota en az %3 fazla kazandırmalı.
- Her iş türünde tek rotalı işe izin verilir; böylece varış şehirleri geri gelir.
- "Hep otoyolsuz" stratejisinin simülasyonda en kârlı çıkması değiştirilmez.
- İ5 çizimleri başlar: önce tarz örneği ve ilk parti, sahip tarzı onaylayınca kalanlar ve oyuna bağlama.

**14 Aralık kararları (0ac3ea7 testi):**
- Telefonda (844×390) büyük iş ekranı kaydırılmış açılmaz. Üst kısım sıkışır: başlık, ödül ve teklif geri sayımı tek satırdır ve adım sekmeleriyle birlikte üstte sabit kalır. İş adı, sekmeler ve ilk rota satırı ilk ekranda kaydırmadan görünür.
- Şehir kartında yük gösterilmez, kartlar iki satır kalır.
- Şehir kartında hedef şehir adı hiç kesilmez; rota etiketi gerekirse alt satıra iner.
- Yük ağırlıkları şimdilik en fazla 5 tondur (tek tır tanımının kapasitesi). Gerçekçi tır yükleri (6–24 ton, büyük tır tanımı, yeni filo kataloğu) v2.1'de ekipman ve araç işleriyle birlikte yapılır.
- İ5 tarzı onaylandı. Kalan 59 simge aynı tarzla çizilir ve hepsi şehir paneline bağlanır. 02 Adıyaman (tek büyük taş baş profili), 05 Amasya (2–3 kaya mezarı), 15 Burdur (alternatif), 18 Çankırı (alternatif), 19 Çorum (aslan biçimi belli) ve 20 Denizli (yuvarlak basamaklı traverten havuzları; olmazsa Denizli horozu) yeniden çizilir.

**v2.1 notu — yeni para çıkışları:** Oyuncu ilerledikçe biriken parayı harcayacağı yeni şeyler gerekir: tır kaplamaları (görünüm), tır ve depo ekipmanı (ör. daha az yakıt, daha hızlı yükleme), yeni şehirde tesis. Altınla alınan hiçbir şey doğrudan Şirket Puanı vermez kuralı geçerlidir.

### Harita genişlemesi

- **v2.0 (İ2):** Türkiye'nin 81 il merkezi ve karayolu ağı (otoyol ve devlet yolu koridorları). Oyuncu yalnız Türkiye içinde karayoluyla iş alır. Mesafe, süre, yakıt ve kazanç backend'de bu ağdan hesaplanır; istemci yalnız gösterir.
- **Şehir kataloğu alanları:** id, ad (tr/en/de), plaka, bölge, koordinat, nüfus kademesi, simge açıklaması (simgeler İ5'te çizilir).
- **Haritada görünürlük:** 81 şehir görünür; yakınlaştırma azaldıkça küçük şehirlerin adları gizlenir, büyükler kalır.
- **Avrupa:** Ülkeler haritada görünür ama kilitli ("Yakında"). Avrupa şehir ve yol verisi v2.0'a eklenmez; plan: önce komşu ve yakın ülkelerin büyük şehirleri ve otoyol koridorları, sınır kapıları ve gümrük süresi, sonra AB içi ağ. Yurt dışı işler demiryolu ve denizyolu ile açılır (CLAUDE.md ilk aşama kuralı).
- **Demiryolu, liman ve havalimanı ağları:** Yalnız planlanır, haritada kilitli kalır. Demiryolu: ana hatlar ve yük istasyonları (mor, traversli çizgi). Denizyolu: büyük limanlar ve hatlar (açık mavi, kesik çizgi). Havayolu: kargo havalimanları (pembe, noktalı yay). Her mod kendi tesisini (istasyon, liman, kargo terminali) ve aracını ister; v2.3 ve sonrası.
- **Veri kaynakları:** Natural Earth (kamu malı); gerekirse OpenStreetMap (ODbL, atıfla). Euro Truck Simulator 2'nin verisi ya da görselleri kullanılmaz. Her kaynak `docs/assets-lisanslar.md` dosyasına yazılır.
- **Ayrıntılı plan (12 Aralık, İ2):** Avrupa, demiryolu, liman ve havalimanı ağlarının ayrıntısı [harita-genisleme.md](harita-genisleme.md) içinde. İ2 verisi ve sözleşmesi: [ROAD_NETWORK_CONTRACT](../api-contracts/ROAD_NETWORK_CONTRACT.md), rapor [I2_TURKIYE_HARITASI](../backend/I2_TURKIYE_HARITASI.md).

### Görsel ve ses odağı (12–14 Aralık)

11 Aralık kararı: 12–14 Aralık görsel ve ses odaklıdır. Canlı geçiş (15–18 Aralık), kod dondurma (19) ve gönderim (22) aynı kalır. Daha önce planlanan 10. gün hazırlıkları (giriş kodu, build ayarları) başlamamıştı; 15 Aralık'a bırakıldı.

**12 Aralık — Canlı tesis**
- Kenney yerine kendi low-poly modellerimiz (ProBuilder). Önce en çok göze çarpanlar: depo binası, rampa kapısı, tır ve forklift. Paletler, süs araçlar, ağaçlar gibi ayrıntılar sonra. Modeller hazır prefab slotlarına girer; ileride değiştirmek kolay kalır.
- Tırın yanaşma, geri manevra ve çıkış animasyonu; forklift, kapı ve işçi animasyonlarının cilası.
- Egzoz dumanı ve toz efektleri; ışık, gölge ve renk ayarı; kameranın yumuşak yakınlaşması.

**13 Aralık — Ödül anları ve arayüz hissi**
- Kazanılan paranın üst bara uçması ve sayının sayarak artması; seviye atlama kutlaması; inşaat bitince binanın belirme efekti.
- Buton basma ve ekran geçiş animasyonları.
- Haritada rotaların çizilerek ilerlemesi ve araç ikonları. Ulaşım renkleri: karayolu turuncu (düz çizgi), demiryolu mor (traversli), denizyolu açık mavi (kesik çizgi), havayolu pembe (noktalı yay).

**14 Aralık — Ses ve vitrin**
- Ses efektleri (motor, geri vites uyarısı, forklift, palet, para, arayüz tıklaması, seviye atlama), depo ortam sesi ve arka plan müziği.
- Ayarlar'a müzik ve efekt sesi düğmeleri; titreşim (haptic).
- Uygulama ikonu, açılış ekranı ve mağaza ekran görüntüleri için taslaklar.

**Kurallar**
- Yalnız ticari kullanıma izin veren ücretsiz varlıklar (CC0 tercih); her model, ses ve müzik `docs/assets-lisanslar.md` dosyasına yazılır.
- Efektler yalnız istemcidedir; backend'e ve ekonomiye dokunulmaz.
- Eski cihazlar için efekt kalitesi ayarı vardır.
- Her gün sonunda test listesine (`docs/test/unity-test-listesi.md`) yeni görsel ve ses maddeleri eklenir.
- Unity'yi ajanlar açmaz, `main`'e birleştirme yok, deploy yok, LIVE_HOLD kapalı.

### Canlı ortama geçiş (9 Aralık planı, 10 Aralık'ta onaylandı)

Takvimde canlı geçiş için ayrılmış gün yoktu. Gerekli işler ve tahmini süreleri (ajan günü; kullanıcı onayı ve mağaza/Firebase konsolu işleri dahil değil):

| İş | Ne gerekir | Tahmin | Bağımlılık / risk |
| --- | --- | --- | --- |
| Apple ve Google ile giriş | Firebase Auth sağlayıcıları, iOS Sign in with Apple yeteneği, Android SHA-1/SHA-256 parmak izleri, istemci giriş akışı, anonim hesaptan bağlama | 1,5–2 | Konsol ayarları kullanıcıda; Apple için App Store Connect yetkisi |
| Eski oyunun canlı Firebase projesine bağlanma | `GoogleService-Info.plist` / `google-services.json` (repoya girmez), istemcinin production reddini kontrollü açma, Functions'ın canlı projeye deploy'u, Firestore kuralları ve indeksler, eski kayıtların arşivlenmesi ve Kurucu ödülü | 2–3 | CLAUDE.md BLOCK/HOLD'ları kullanıcı onayıyla kalkar; genel backend güvenlik denetimi önce yapılmalı |
| LIVE_HOLD'un açılması | `ClientCommandAuthorization.AllowsLiveFunctions` için ortam bazlı açma, komut hatalarında `details.code` eşlemesi, cihazda uçtan uca test | 1 | Canlı bağlantıdan sonra |
| Haftalık sıralamanın taşınması | `logisticoreyeni` sıralama/sezon mantığının v2 Şirket Puanı'na uyarlanması, sezon başlangıcı, istemci ekranı | 1,5–2 | Şirket Puanı (6–7. gün) bitmiş olmalı |
| Android build | Android Build Support modülü, mevcut imza anahtarıyla imzalama (anahtar repoya girmez), EDM4U Gradle çözümü, cihaz testi | 1 | Modül kurulumu ve anahtar kullanıcıda |
| iOS build | Xcode imzalama, CocoaPods, cihaz testi, TestFlight | 1 | Apple hesabı kullanıcıda |

Toplam yaklaşık 8–10 ajan günü; 22 Aralık gönderimine kadar paralel çalışmayla bile mevcut takvime sığmaz. **Öneri:**
- v2.0'da kalsın: canlı Firebase bağlantısı, LIVE_HOLD'un açılması, Apple/Google ile giriş, Android ve iOS build (bunlar olmadan mağazaya gönderilemez). 15–18 Aralık'a yerleşir; 8–9. günlerin işleri buna göre daralır.
- v2.1'e kaysın: haftalık sıralamanın taşınması (v2.0'da Şirket Puanı biriktirilir, tablo v2.1'de açılır), bildirimler, ilk oyun rehberinin ayrıntılı adımları (v2.0'da kısa sürüm), ödüllü reklam doğrulaması (v2.0'da reklamlı seçenekler gizli), Firebase Analytics olaylarının ayrıntısı (v2.0'da yalnız temel oturum ve geri dönüş olayları).
- **10 Aralık ek kararları:** 1. gün sonu kasası ortalama oyuncu için 450 LGC olarak kabul edildi, fiyatlar değişmez. Şirket Puanı'nda seviyenin ağırlığı azalır; ana puan kaynağı teslimattır (mesafe, yük zorluğu, zamanında teslim). Tesisteki yürüyen çalışanlar işe alınan personel sayısını izler, sahnede en fazla 8 çalışan görünür. Teslim alınmamış (bitmiş) rampa ve soğuk oda hiçbir hesapta sayılmaz.
- **Pazar (9 Aralık kararı):** Eski depo ticareti (soğuk/normal depo alım-satım ekranı) kaldırıldı. Şirket ekranındaki düğmenin adı "Pazar"; görünür, kilitli ve "Yakında" etiketli. Pazar, oyuncuların birbirine araç satıp aldığı sistemdir ve v2.3'te (Mart) gelir: backend doğrulaması, LGC komisyonu, fiyat sınırları, ilan sınırı ve yeni alınan araç için birkaç günlük satış bekleme süresi olur. Bu sürümde backend'e ve ekranlara Pazar için başka bir şey eklenmez.
- **Modeller (9 Aralık):** Araç, bina ve konveyör görselleri prefab slotlarından gelir; şimdilik basit modeller. Kenney (CC0) uygun çıkarsa yalnız model dosyası değişir, çıkmazsa kendi low-poly modellerimiz yapılır (karar bekliyor, işi durdurmaz).
- **Test akışı (9 Aralık):** Kullanıcı Unity testlerini sonda topluca yapar (`docs/test/unity-test-listesi.md`). Günler `integration/v2-dayN` dallarında üst üste kurulur; `main`'e birleştirme testlerden sonra "Tamam" ile yapılır.
- **10 Aralık kararı:** Öneri onaylandı. Giriş, canlı Firebase, LIVE_HOLD'un açılması ve iki build v2.0'da (15–18 Aralık). Haftalık sıralama tablosu, bildirimler, ödüllü reklam doğrulaması, ayrıntılı rehber ve Analytics ayrıntısı v2.1'e kaydı. v2.0'da Şirket Puanı birikmeye devam eder; oyunda "Haftalık sıralama yeni sezonla Ocak'ta dönüyor" duyurusu gösterilir. Reklamlı seçenekler gizli kalır. (22 Aralık: v2.1'de önce Altın, uygulama içi satın alma ve şehir paketleri, hemen ardından haftalık sıralama tablosu gelir; "22 Aralık kararları". 24 Aralık'ta değişti: uygulama içi satın alma ve Altın'sız ilk paket v2.0'da; "24 Aralık kararları".)

Her özellik ana dala girmeden önce derleme hatası olmamalı ve Unity'de çalışır durumda görülmeli.

## Konsept görsellere göre değişiklikler

Üç konsept ekranın yönü doğru; değişiklikler çoğunlukla sadeleştirme. Telefonda yatay ekranda her ekran tek bir ana işe odaklanmalı.

| Ekran | Kalsın | Çıkarılsın / sadeleşsin | Eklensin |
| --- | --- | --- | --- |
| Üst bar (tüm ekranlar) | LGC, Altın, yakıt, bildirim, ayarlar | Enerji (120/120); her birimin yanındaki "+" yalnızca Altın'da kalsın | Şirket seviyesi ve XP çubuğu (zaten var, korunsun) |
| Filo | Araç listesi ve durum etiketleri, seçili aracın büyük görseli, atanan sürücü, mevcut operasyon ve "Takip Et" | "Aynı Araç Her Yerde" paneli; Sigorta sekmesi ve "Kirala" düğmesi (sonraki sürüm); seviye ile 5 yıldızdan biri (ikisi aynı şeyi anlatıyor) | 5 alt sekme 3'e iner: Genel Bilgi, Geliştir (Modifiye + Geliştirme), Görünüm (Kaplama + Aksesuar) |
| Tesis / İnşa modu | Hayalet yerleştirme (yeşil onay), yapının etkisi ve maliyeti, Yerleştir / İptal, yükleme yüzdesi etiketi | — | Izgara çizgileri, döndürme düğmesi, inşaat süresi göstergesi, yerleştirilemeyen yerde kırmızı uyarı |
| İşletmeler | Kilitli iş kolları ve gereken seviye (uzun vadeli hedef olarak çok değerli) | E-Ticaret'in "Aktif" ve istatistikli hali v2.0'da yok | Kilitli kartlarda "Yakında" etiketi; v2.0'da ekran "Şirket" sekmesinin içinde |
| Genel atmosfer | Atakule gibi şehir simgeleri, çalışan ve forklift hareketi | Konseptlerdeki küçük yazılar (telefonda en az 14–16 pt) | Gün/gece döngüsü (v2.2'de, şehir atmosferleriyle birlikte) |

Dikkat: Konseptteki tır kabini gerçek bir markaya çok benziyor. Asset paketlerinden seçilen modeller ve logolar özgün olmalı.

## Para birimleri

Oyunda iki ayrı birim olacak: oynayarak kazanılan **LGC** ve gerçek parayla satın alınan **Altın**. Konseptlerdeki altın para simgesi (1.860) zaten bu rolü görüyor.

|  | LGC | Altın |
| --- | --- | --- |
| Nasıl elde edilir | Sevkiyat, çevrimdışı kazanç, görevler; satış paketlerinin içinde (24 Aralık) | v2.0: Altın ürünleri, Karadeniz Hattı paketi, Kurucu ödülü, 7. gün girişi (25 Aralık). Başarılardan az miktar: ayrı karar |
| Neye harcanır | Araç, inşa, bakım, yakıt, maaş | v2.0: yalnız şehir açma, şehir başına 10 Altın (25 Aralık). Sonra: süre hızlandırma, özel kaplamalar |
| Ekonomideki yeri | Sürekli döner, oyunun ana ekonomisi | Kıt ve değerli, gelir kaynağı |

Neden bu şekilde:

- **LGC ücretli yapılmamalı:** Oyuncu her sevkiyatta LGC kazanıyor. Satın alınan birim bol kazanılırsa kimse para vermez; az kazanılırsa oyun ilerlemez. *(24 Aralık'ta değişti: v2.0 satış paketi şehirlerin yanında 30.000 LGC verir. Bu LGC Şirket Puanı'na eklenmez. 25 Aralık: üç paket 20.000, 25.000 ve 30.000 LGC verir; LGC tek başına satılmaz.)*
- **TL ya da dolar kullanılmamalı:** Gerçek para birimi isimleri oyuncuyu karıştırır (oyun içi para ile gerçek para karışır), global oyuncuya da yabancı gelir. Konseptlerdeki ₺ işaretleri LGC simgesiyle değiştirilir.
- **İsim:** Premium birimin adı Altın olarak kararlaştırıldı; simgesi konseptteki altın para.

## Mevcut oyuncular ve sıralama

Dikey sürümü oynayan oyuncular (App Store'da 215+ indirme, reklamsız) v2.0'da sıfırdan başlıyor ve karşılığında bir Kurucu ödülü alıyor. Mevcut sürümde fazla ilerleme olmadığı için kayıp küçük; sıfırlama yeni ekonomiyi temiz başlatıyor.

| Kurucu ödülü | Neden |
| --- | --- |
| +15.000 LGC, bir kez (23 Aralık kararı; normal başlangıçla birlikte 30.000) | Hızlı bir başlangıç, ekonomiyi bozmadan |
| "Kurucu" rozeti (v2.0) ve özel Kurucu giydirmesi (v2.1, kaplama sistemiyle) | Sadece eski oyuncularda olan, satın alınamayan bir ayrıcalık; paradan daha kalıcı bir teşekkür |

Uygulama:

- **23 Aralık sahip kararı:** eski kaydı olan oyuncu sıfırdan başlar, bir kez +15.000 LGC ve Kurucu rozeti alır. v2.0'da Altın yok; v2.1'de ayrıca ele alınır. *(25 Aralık'ta değişti: ödüle 50 Altın eklendi, v2.0'da verilir.)* Uygulama planı: `docs/backend/eski-oyuncular-kurucu-plani.md` (onaylandı, yerel emülatörde uygulandı).
- Kurucu hakkı, Firebase hesabında eski kaydı bulunan oyunculara backend tarafından bir kez verilir.
- Eski kayıtlar silinmez, arşivlenir.
- İlk açılışta kısa bir ekran sıfırlamanın nedenini ve ödülü anlatır.
- Eski sürümde gerçek parayla satın alma yok; iade gerekmiyor.

Haftalık liderlik sıralaması (şirket puanına göre, haftalık ödüllü) korunuyor. v2.0 yayınıyla yeni bir sezon başlar; şirket puanının formülü yeni sistemlere (tesis, personel, inşa) göre güncellenir.

## Gelir modeli

Oyun iki yoldan gelir elde ediyor: Altın gerçek parayla satılıyor, reklamlar ise tamamen isteğe bağlı. Zorunlu reklam yok. *(24 Aralık'ta değişti: v2.0'da satılan tek şey Altın'sız satış paketidir; Altın satışı v2.1'de başlar. 25 Aralık'ta değişti: v2.0'da üç paket ve üç Altın ürünü satılır.)* Reklamlar, oyuncunun beklemek ile devam etmek arasında kaldığı anlara yerleştiriliyor. Reklam sistemi oyunda zaten var; v2.0'da yerleşimler sabitleniyor ve daha kararlı çalışması sağlanıyor.

| Reklam yeri | Oyuncu ne kazanır | Günlük sınır |
| --- | --- | --- |
| Teslimat hızlandırma | Kalan sevkiyat süresinden 30 dk düşülür | 5 |
| İnşaat hızlandırma | Kalan inşaat süresinden 30 dk düşülür | 5 |
| Günlük ödül | Günlük giriş ödülü 2 katına çıkar | 1 |
| Çevrimdışı kazanç | "Yokken kazandın" ekranında tutar 2 katına çıkar | 3 |

Süreler ve sınırlar ilk değerlerdir; ekonomi dengesi sırasında ayarlanır.

Kararlı çalışma için:

- **Önceden yükleme:** Reklam düğmesi sadece reklam hazırsa görünür; hazır değilse düğme gizlenir, oyuncu boşa beklemez.
- **Ödülü backend verir:** Ödül, reklam ağının sunucuya gönderdiği doğrulamayla verilir (sunucu tarafı doğrulama). "İstemci niyet gönderir, backend karar verir" ilkesine uygun ve hileyi önler.
- **Hata durumu:** Reklam yarıda kesilirse ya da yüklenmezse hak düşmez, oyuncuya kısa bir mesaj gösterilir.
- **Ölçüm:** Her yerleşim için gösterim, izlenme ve tamamlanma oranı Analytics'e yazılır.

## Açık sorular

- [x] Premium birimin adı: Altın (karar verildi)
- [x] Para biriminin adı: LGC (karar verildi)
- [x] Gelir modeli: Altın satışı + isteğe bağlı ödüllü reklam (karar verildi) — 24 Aralık'ta değişti: v2.0 Altın'sız tek satış paketiyle çıkar, Altın v2.1'de; 25 Aralık'ta değişti: Altın ve üç paket v2.0'da
- [x] Model bütçesi: ücretli paket yok; v2.0 ücretsiz CC0 paketler ve kendi modellerimizle (karar verildi)
- [x] Mevcut oyuncular: sıfırdan başlar, bir kez +15.000 LGC ve Kurucu rozeti alır, Altın yok (23 Aralık) — 25 Aralık'ta değişti: 50 Altın da alır
- [x] Kurucu oyunculara verilecek Altın miktarı: Altın sistemi oyuna eklenirken para birimleriyle birlikte yeniden ele alınacak — 25 Aralık: 50 Altın
- [x] authdiag yamaları: artık gerekmiyor, dosyalar silindi (kapatıldı)
- [x] Başlangıç: v2.0'da herkes Türkiye/Ankara'dan başlar; şehir seçimi v2.2 (9 Aralık) — 21 Aralık'ta değişti: v2.0'da merkez şehir seçimi ve şehir açma (yukarıda "21 Aralık kararları")
- [x] Personel 2–3. seviye maaşları, tazminat, negatif dönem (8 Aralık: onaylandı)
- [x] 1. gün kasası: başlangıç 15.000 LGC, ilk inşa ödülü yok, gün sonu 4.845 LGC (9 Aralık)
- [x] Günlük görevler: UTC+3, seri kırılınca 1. gün, 7. gün büyük LGC ödülü (8 Aralık)
- [x] Canlı komutlar (LIVE_HOLD): canlı ortama geçişte birlikte açılacak (8 Aralık)
- [x] Canlı geçiş ayarları: Analytics, npm güncellemesi, App Check, açık callable'lar, maxInstances, bütçe, kayıt süresi (10 Aralık)
- [ ] Kenney modelleri: kullanıcı modellere bakınca karar verilecek
- [ ] Canlı Firebase proje kimliği ve bölge: yönetici bulacak, kullanıcı onaylayacak
- [x] Şehir paketleri: fiyatlar ve paket sayısı, pakette zaten açık şehirlerin karşılığı, paketle açılan şehirlerde seviye şartı ve ilk sevkiyat bonusu (22 Aralık kararları) — 24 Aralık'ta v2.0 paketi için karara bağlandı; kalanlar aşağıdaki iki satırda
- [x] v2.0 paketleri: üç paket, içerikleri ve başlangıç fiyatları (25 Aralık kararları, `satis-paketi-plani.md` bölüm 1)
- [x] Altın'ın v2.0'daki yeri, şehir başına Altın ve Altın ürünleri (25 Aralık kararları)
- [x] Altın ayrıntıları: iadede Altınla açılan şehir, kısmi iade, pakette çıkan Altın şehri, 50/130 Altın, açacak şehir kalmayınca satış, 7. gün girişinde 5 Altın (25 Aralık, `satis-paketi-plani.md` bölüm 11, Ö1–Ö6)
- [x] Şehir açma kararları (21 Aralık, onaylandı): eski Ankara tesisi, merkezin ilk sevkiyat bonusu, açık varışı olmayan mesafe kademesi, eski açık teklif/teslimatlar — önerilen varsayılanlar "21 Aralık kararları"nda
