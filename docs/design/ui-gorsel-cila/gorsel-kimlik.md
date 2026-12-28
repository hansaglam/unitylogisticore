# LogistiCore sanat yönetimi rehberi: serin cam

Durum (16 Aralık): **harita ve şehir paneli taslakları onaylandı; adım 1 (ölçek doğrulaması) ve adım 2 (Barlow) bitti ve commit edildi.** Bu belge sekiz bölümlük sanat yönetimi rehberidir; **sekiz bölümün hepsi 16 Aralık'ta onaylandı** (taslaklar `yonler.html` bölüm 15–26). Adım 3 (ortak değerler) bu onaylı kararlardan çıkar; sıradaki adım odur.

| # | Rehber bölümü | Bu belgede | Taslak (`yonler.html`) | Durum |
| --- | --- | --- | --- | --- |
| 1 | Yazı hiyerarşisi | 3 | bölüm 19 | **Onaylandı (16 Aralık): ölçek B** |
| 2 | Düğme sistemi | 5 | bölüm 20 | **Onaylandı (16 Aralık)** |
| 3 | Menü ve gezinme | 7 | bölüm 21 | **Onaylandı (16 Aralık)** |
| 4 | İkonlar | 5 | bölüm 22 | **Onaylandı (16 Aralık)** |
| 5 | Hareket ve geri bildirim | 8 | bölüm 23 | **Onaylandı (16 Aralık)** |
| 6 | Harita sanatı | 6 | bölüm 15 (genel düzen), bölüm 24 (ayrıntı) | **Onaylandı (16 Aralık)** |
| 7 | Tesis sanatı | 7 | bölüm 25 | **Onaylandı (16 Aralık): B, mavi saat** |
| 8 | Boş ve özel durumlar | 7 | bölüm 26 | **Onaylandı (16 Aralık)** |

Önceki taslaklar: bölüm 15 (harita, genel düzen), bölüm 16 (şehir paneli, son hâli), bölüm 17 (ölçek ölçümü), bölüm 18 (Barlow denemesi). Bölüm 6–14'teki mor Alacakaranlık taslakları eski yöndür.

Ana referans: `referans-gemini-harita.webp`. İstenen his: soft, sade, anlaşılır, oyuncuyu bunaltmayan, akıcı. Tarih baskısı yok; sahibi "içimize sindi" diyene kadar sürer.

## 1. Tek cümle

Koyu lacivert bir harita, üstünde kenardan boşluklu yüzen cam paneller ve tek bir camgöbeği vurgu. Sıcak renk iki yerde: ödül tutarı ve ana düğme. Şehir banner'ları sıcaklığı kendileri taşır; arayüz onlarla yarışmaz.

Referanstan alınanlar: yüzen cam paneller, önem sırası (küçük etiket, büyük ad, küçük rozetler, altta tek ana düğme), ince ışıkla çizili yol ağı, belirgin halkalı seçili şehir, gerçek teslimatlarda kamyon ikonu, ortada kompakt alt menü, ikonlu ulaşım segmenti.

Alınmayanlar: "Depo Satın Al" (v2.0'da yok), altın miktarı (v2.0'da gizli), fotoğraf gibi şehir görseli (kendi boyalı banner'larımız kalır), backend'de olmayan her veri.

## 2. Palet

| Ad | Değer | Nerede |
| --- | --- | --- |
| Zemin | `#0B1622` | Harita dışı ekran zemini, karartma |
| Cam panel | `#0D1926` %80 | Panel, üst kutular, alt menü, ulaşım kutusu |
| Kart | `#1C2E40` %72 | İş kartı, kapat düğmesi |
| Kuyu | `#050C14` %62 | Rozet zemini, segment zemini, ikon yuvası |
| Çizgi | `#96CDEB` %22 (sakin %13) | Panel ve kart kenarı |
| Üst ışık | beyaz %7 | Panelin üst kenarında 1 pt |
| Yazı | `#F2F7FB` | Başlık, değer |
| Yazı ikincil | `#B4C6D4` | Açıklama, ikon |
| Yazı soluk | `#8499AB` | Küçük etiket, birim, pasif sekme |
| **Camgöbeği** | `#5CD6F2` | Seçim, seçili sekme, seçili şehir, bağlantı, bonus rozeti, marka "Core" |
| **Kehribar** | `#FFB347` (düğmede `#FFC56B` → `#F5953F`, alt kenar `#A9501D`, üstündeki yazı `#2A1608`) | Yalnızca ödül tutarı ve ana düğme; haritada tek istisna oyuncunun kendi depo işareti |
| **Rota turuncusu** | `#FF8F24` | Yalnızca haritada: seçili işin rotası ve yoldaki teslimat çizgisi |
| Buz | `#CFEFFF` | Soğuk yük ikonu |
| Uyarı | `#F2A0B4` | Demo etiketi, bağlantı yok noktası, "Bakımda" |

### Renk kuralları

1. **Kehribar iki yerdedir:** ödül tutarı ve ana eylem düğmesi ("İşe Git", "Kabul Et", "Takip Et", "İnşa"). Başka hiçbir öğe kehribar olmaz. **Tek istisna (17 Aralık kararı): haritada yalnız oyuncunun kendi depo işareti** kehribardır ve hafif ışır; başka hiçbir şehir işareti, halka ya da ad kehribar olmaz. **İkinci istisna (28 Aralık, sahip: "mağaza sekmesi dikkat çeksin"):** alt menüde yalnız Mağaza sekmesinin arkasında sönük, sıcak bir ışık vardır; Mağaza açıkken söner. Sekmeye "yeni" ya da sayı işareti konmaz.
2. **Camgöbeği "seçili ve canlı" demektir:** seçili şehir halkası, seçili kart kenarı, seçili sekme, açık ulaşım modu. Düz metin ve çerçeveler camgöbeği olmaz; her şey vurgulu olursa hiçbir şey vurgulu olmaz.
3. **Rota turuncudur (17 Aralık kararı):** seçili işin rotası ve yoldaki teslimatın çizgisi rota turuncusuyla çizilir ve haritanın en parlak çizgisidir; yol ağının geri kalanı sönük kalır. Rota turuncusu kehribar değildir ve arayüzde (düğme, yazı, rozet) kullanılmaz.
4. Bir görünümde tek tür ana düğme bulunur; şehir panelinde tek bir düğme vardır.
5. Renk tek başına anlam taşımaz; durum her zaman yazı ya da ikonla birlikte verilir.
6. Parlama yok. "Işık" izlenimi, ince çizginin altına çizilen geniş ve çok soluk ikinci bir çizgiyle verilir (bulanıklık değil).

## 3. Yazı

Yazı tipi **Barlow**, iki kalınlık: Regular ve SemiBold (16 Aralık onayı; Bold projeye alınmadı). SIL OFL 1.1; lisans satırı `docs/assets-lisanslar.md`, dosyalar `Assets/Game/UI/Resources/Fonts/`. Oyunun kodu henüz Unity'nin yerleşik yazısını kullanıyor; geçiş adım 3'te.

Motorun sınırları (hiyerarşiyi bunlar biçimlendirir):

- Unity'nin "Bold" stili Barlow'un kalın dosyasını bulmuyor, normal yazıyı yapay kalınlaştırıyor. Kalın yazıya SemiBold dosyası atanır ve stil "Normal" kalır.
- Harf aralığı verilemiyor; tamamı büyük harfli etiket kullanılmaz (ayrıca Türkçe i/İ ve Almanca ß sorunu).
- Rakamlar eşit genişlikte değil ("1" 350, "0" 565 birim). Sayan sayılar sağa hizalı ve sabit genişlikte kutuda durur.
- → (U+2192) Barlow'da yok; rota › ile yazılır. Türkçe ve Almanca harflerin tamamı var.
- Doğal satır yüksekliği yazı boyunun 1,2 katı.

### Yazı hiyerarşisi (onaylandı 16 Aralık: ölçek B; `yonler.html` bölüm 19)

Ölçüler tasarım pt'si / satır yüksekliği (844×390'da 1 pt = 1 piksel; her cihazda yükseklik / 390 ile büyür). Onaylanan ölçek B'dir: onaylı ilk taslaklara göre okunan her şey 1 pt, başlıklar 2 pt büyük; kutu ve satır yükseklikleri aynı. Elenen A seçeneği bölüm 19'da kayıtlıdır.

| Rol | pt / satır | Kalınlık · renk | Örnek |
| --- | --- | --- | --- |
| Ekran başlığı | 22 / 26 | SemiBold · yazı | "İşler" |
| Şehir adı | 22 / 24 | SemiBold · yazı | "Sivas" |
| Panel başlığı | 18 / 22 | SemiBold · yazı | "Ayarlar" |
| Bölüm başlığı | 13 / 16 | SemiBold · ikincil | "Bu şehirden çıkan işler" |
| Küçük etiket | 12 / 14 | Regular · soluk | "Şehir", "Ulaşım", "LGC" |
| Kart başlığı | 15 / 18 | Kalkış Regular ikincil, › soluk, varış SemiBold yazı | "Sivas › Kayseri" |
| Metin | 14 / 17 | Regular · yazı | "Bir tır ve sürücü seç." |
| İkincil metin | 13 / 16 | Regular · ikincil | "Yapı malzemesi · 14,5 t" |
| Rozet | 12 / 18 | Plaka SemiBold, diğerleri Regular | "58", "İç Anadolu Bölgesi" |
| Sayı: ödül | 16 / 19 | SemiBold · kehribar | "1.860 LGC" |
| Sayı: bakiye | 15 / 18 | SemiBold · yazı | "15.000" |
| Sayı: süre | 13 / 16 | Regular · ikincil | "2dk 40sn", "Varışa 12 dk (17:42)" |
| Düğme yazısı: ana | 16 / 19 | SemiBold · `#2A1608` | "İşe Git" |
| Düğme yazısı: ikincil | 15 / 18 | SemiBold · yazı | "Rotayı değiştir" |
| Yazı düğmesi | 14 / 17 | SemiBold · camgöbeği | "Tüm işler ›" |
| Alt menü | 12 / 14 | Regular soluk; seçili SemiBold yazı | "Dünya Haritası" |
| Harita şehir adı | 12 / 14 | Regular · yazı, koyu hale; seçili ve depo 13 SemiBold | "Kayseri" |

Kurallar (onaylandı):

- Hiçbir yazı telefonda 12 pt'nin altına inmez.
- Regular okunan metindir; SemiBold yalnız başlık, sayı, düğme ve seçili öğededir. Bir satırda en çok bir kalın parça.
- Sayan sayılar (para sayacı, geri sayım) sağa hizalı ve sabit genişlikte kutuda durur.
- Büyük harfe çevirme ve harf aralığı kullanılmaz.
- Her rol tek satırdır (uzun açıklamalar dışında). Sığmayan başlık önce biraz küçülür (12'nin altına inmez), sonra "…" ile kesilir; diğer tek satırlık yazılar boyunu korur ve "…" ile kesilir (`MapTextFit`, bugünkü kural).
- Para ve süre her yerde `LocalizedFormatting` ile; ödülde küsurat yok.

İlgili adımlarda çözülecekler (16 Aralık onayı): Almanca alt menü 12 pt'de sığıyor ama sıkışık (adım 4'te sekme payları yazıya göre dağıtılacak). 243 pt'lik dar panelde (1920×1080 editör görüntüsü) Almanca depo satırı taşıyor (5. adımda çözüldü: depo satırı tek satır kalır, dar panelde rampa sayısı çıkar).

### Tek ölçek kuralı (onaylandı)

Bütün ölçüler pt olarak tanımlanır ve tek çarpanla büyür: `s = en az 1, yükseklik / 390` (bölen 16 Aralık'ta 440'tan 390'a çekildi). 844×390'da s = 1; 932×430'da 1,10; 1920×1080'de 2,77; 2532×1170'te 3,00; 2868×1320'de 3,38. Böylece iPhone 13/15 tam olarak 844×390 taslağı gibi görünür.

Kuralın şartları (16 Aralık):

- Kapat düğmesi dahil her dokunulabilir öğenin dokunma alanı her cihazda en az 44 pt'dir; görünen ikon küçük kalabilir.
- Okunan yazılar telefonda en az 12 pt'dir; haritadaki şehir adları da.
- 1920×1080 editör görüntüsünde şehir paneli 243 pt'ye daralır; kabul edildi, uygulamada ekran görüntüsüyle kontrol edilir.
- Büyük ekranlar için üst sınır (16 Aralık onayı): s en fazla 1,25 × (dpi / 160). Panellerin en büyük genişliği 360 pt'dir; şehir paneli adımında iPad görüntüsüyle gösterilir. Telefonlar sınırın altında kalır (en büyüğü 1,18); iPad'de öğeler 44–45 pt'ye iner. Sınırsız kuralda iPad Pro 12,9" için "44 pt" 115 pt olur ve ekrana telefondan az şey sığar. Sınır yalnızca cihazda ve Device Simulator'da uygulanır; Game view'da dpi anlamsız olduğu için uygulanmaz.

Gerekçe: bugün yazı ekran yüksekliğiyle büyürken dokunma alanı yalnızca kısa kenarı 1200 pikselden büyük ekranlarda üçe katlanıyor (`MapCommandLayout.PointScale`).

**Device Simulator doğrulaması (16 Aralık, adım 1): doğrulandı.** Oyun çalışırken, harita ve Ankara şehir paneli açıkken ölçüldü; ayrıntı ve ekran görüntüleri `yonler.html` bölüm 17'de.

| Öğe | iPhone 13 sınıfı 2532×1170 | iPhone 15 2556×1179 | Android 1080p 2340×1080 | Büyük iPhone 2778×1284 |
| --- | --- | --- | --- | --- |
| Bölge kutusu yüksekliği | 44 px = 14,7 pt | 44 px = 14,7 pt | 44 px = 16,0 pt | 132 px = 44 pt |
| Bildirim, ayar, altın "+" | 17,7 × 23,3 pt | 17,7 × 23,7 pt | 19,3 × 25,1 pt | 44 × 44 pt |
| Şehir paneli kapat | 18,3 pt | 18,7 pt | 19,3 pt | 19,7 pt |
| Ulaşım düğmesi yüksekliği | 27,3 pt | 27,7 pt | 29,1 pt | 52,7 pt |
| Alt menü yüksekliği | 34,0 pt | 34,0 pt | 36,0 pt | 48,3 pt |
| Şehir paneli iş kartı yüksekliği | 51,3 pt | 52,0 pt | 53,5 pt | 54,7 pt |
| En küçük yazı | 5,2 pt | 4,8 pt | 5,6 pt | 8,3 pt |
| Haritadaki şehir adı | 9,2 pt | 9,2 pt | 7,6 pt | 11,8 pt |

Android sütununda birim dp'dir (piksel × 160 / dpi). iPhone 13 sınıfı, Android ve büyük iPhone Unity'nin kendi genel cihaz tanımlarıdır; iPhone 15 tanımı `Assets/Game/Editor/DeviceSimulator/LogistiCore-iPhone15.device` (elle yazıldı). Ölçüm betikleri: `tools/unity/`.

Bölen kararı: 440 ile gerçek telefonda 44 pt'lik alan 39 pt'ye, 12 pt'lik yazı 10,6 pt'ye iniyordu; 390 ile iPhone 13/15'te 44 pt gerçekten 44 pt, 1080p Android'de 44,3 dp. Büyük ekran ölçümü (iPad Pro 12,9" ve 11", büyük iPhone) bölüm 17'de.

## 4. Boşluk, köşe, derinlik

| Değer | pt |
| --- | --- |
| Ekran kenarı boşluğu | 8 (her yüzen öğe için) |
| Boşluk basamakları | 4 (ikon ile yazı), 6 (bölümler ve kartlar arası), 8–10 (panel iç kenarı) |
| Dokunma alanı | en az 44 × 44 (görünen şekil daha küçük olabilir) |
| Köşe: panel / alt menü | 14 / 16 |
| Köşe: üst kutu, kart, ana düğme, şehir görseli | 10–11 |
| Köşe: kapat düğmesi, segment | 8–9 |
| Köşe: rozet | 6 |
| Kenar çizgisi | 1 (seçili kartta 1,4, camgöbeği) |
| Ana düğme alt kenarı | 3 |

Üç kat vardır:

1. **Cam panel:** yarı saydam düz renk, ince açık çizgi, üstte 1 pt ışık, altında yumuşak koyu gölge. Harita arkadan seçilir.
2. **Kart ve kutu:** panelin içinde bir ton açık yarı saydam yüzey, sakin çizgi; gölgesiz.
3. **Ana düğme:** kehribar dolgu, üstte ışık, altında 3 pt sert koyu kenar. Basınca 3 pt iner. Ekrandaki tek "kalın" nesne budur.

Uygulama notu: "cam" bulanıklık değildir. Tam ekran bulanıklık ve pahalı shader kullanılmaz; paneller yarı saydam renk ve küçük 9 dilimli sprite'larla (panel, kart, düğme, rozet, gölge) çizilir. Yazının altındaki harita görüntüsü okunurluğu bozmasın diye panel saydamlığı %80'in altına inmez.

Unity notu (16 Aralık, 3. adımda bulundu): proje Linear renk uzayında çalışır. Bu rehberdeki saydamlık yüzdeleri onaylı taslaklardaki görünümdür; aynı sayı Unity'de başka görünür (koyu cam %80 yazılırsa haritanın yarısı görünür, açık çizgi %22 yazılırsa üç kat parlak olur). Bu yüzden kodda her yarı saydam renk, üzerinde durduğu yüzeye göre aynı görünümü veren değerle tutulur (`MapHudPalette.LinearAlpha`): cam %80 → 0,91; kart %72 → 0,69; kuyu %62 → 0,71; çizgi %22 → 0,08; sakin çizgi %13 → 0,05; üst ışık %7 → 0,015; gölge %50 → 0,70. Rehberdeki yüzdeler kodda `...Alpha` sabitleri olarak durur ve testle sabitlenir. Cam, haritanın açık bir tonuna göre ayarlıdır; böylece açık bölgelerde de %80'den saydam görünmez.

## 5. Ortak bileşenler

| Bileşen | Tanım |
| --- | --- |
| **Cam panel** | Kat 1. Ekran kenarından 8 pt içeride yüzer; hiçbir kenarı ekrana yapışmaz. |
| **Üst kutu** | 34 pt yüksek cam kutu; ikon 16 pt, yazı 13 pt. İkon düğmesi 34 pt kare (dokunma alanı 44). |
| **Kart** | Kat 2, 44 pt yüksek, tamamı dokunulabilir. Seçiliyken camgöbeği kenar ve bir ton açık zemin. |
| **Ana düğme** | Kehribar, 40 pt + 3 pt kenar, panel genişliğinde. Pasifken kart camı rengi, soluk yazı, nedeni altında. |
| **İkincil düğme** | Kart renginde düz cam düğme, açık çizgi, kalın kenarsız. |
| **Kapat düğmesi** | 44 pt alan içinde 30 pt yuvarlak köşeli kare, beyaz çarpı. Bugünkü 9 ayrı uygulamanın yerine tek stil. |
| **Küçük etiket** | 12 pt soluk yazı, başlığın üstünde ("Şehir", "Ulaşım"). |
| **Rozet** | 18 pt yüksek, 6 pt köşe, kuyu zemini (plaka, bölge, "Demo"). Bonus rozeti camgöbeği yazılı ve camgöbeği çizgilidir. |
| **Seviye etiketi** | "Seviye 4 gerekli" her ekranda aynı etikettir (`UiLevelTag`, 28 Aralık, sahip): kilit ikonu ve yazı seviye rengi olan camgöbeğinde, soluk camgöbeği zeminde, 12 pt. Şehir paneli ve şehir açma penceresi, Filo'nun Mağaza kartları, Tesis. |
| **Sayaç** | İkon (16 pt, ikincil renk) ve kalın sayı. Yalnızca store'da olan sayılar; veri yoksa gizlenir. |
| **Segment** | Kuyu zeminli şerit içinde ikon hücreleri; açık olan camgöbeği, kapalılar soluk. |
| **İkon** | Yalnızca Material Symbols Rounded (`UiIcons`); boyalı resimlerin listesi bölüm 12'de. Dönen işaret için `progress_activity` ve "bağlantı yok" hapı için `cloud_off` 16 Aralık'ta eklendi (53 ikon). |

### Düğme sistemi (onaylandı 16 Aralık; `yonler.html` bölüm 20)

Dört tür, her birinin dört durumu (normal, basılı, pasif, yükleniyor).

| Tür | Görünüm | Kullanım |
| --- | --- | --- |
| Ana | Kehribar geçiş, 40 pt yüz + 3 pt koyu kenar, köşe 11 | Panelde ya da ekranda en çok bir tane: "İşe Git", "Kabul Et", "Yola çık" |
| İkincil | Cam (kart rengi), 36 pt, köşe 10, ince çizgi | "Vazgeç", "Rotayı değiştir". Geri alınmayan işte yazı ve çizgi pembe |
| Yazı düğmesi | Zeminsiz, camgöbeği SemiBold yazı ve › | "Tüm işler ›", "Şehri göster ›" |
| İkon düğmesi | 30 pt cam kutu, 20 pt ikon, köşe 9 | Kapat, bildirim, ayarlar, harita düğmeleri |

- **Dokunma alanı** her düğmede en az 44 × 44 pt; görünen kutu küçük kalabilir. Komşu küçük düğmelerin merkezleri arasında en az 44 pt olur (üst bardaki kare kutuların arası 10 pt).
- **Pasif:** ana düğme cam rengine döner ve basılmış konumda durur; nedeni hemen altında pembe 12 pt yazar. Neden yazılamıyorsa düğme gösterilmez.
- **Basılı:** ana düğme çöker (yüz 3 pt iner, kenar kapanır, hafif kararır); küçülmez. Düğmenin kapladığı alan 43 pt olarak sabit kalır. İkincil ve yazı düğmesi 0,97'ye küçülür ve kararır; ikon düğmesi 0,94'e.
- **Yükleniyor:** düğme basılı kalır, dokunmaya kapanır, dönen işaret (`progress_activity`) çıkar ve yazı "Gönderiliyor…" olur (tablodaki metin). İstek ikinci kez gönderilmez (finansal komutlar otomatik yeniden denenmez).
- **Süre:** basış 0,07 sn, bırakış 0,14 sn (`UiPressFeel`, bugünkü değerler). Düşük efekt kalitesinde yalnız renk değişir.
- **Ses:** bugünkü kurallar kalır (`UiPressFeel` + `UiSoundBank`): dokunma sesi; kapat ve geride geri sesi; kart, sekme ve panel kendi sesini dokunma sesinin yerine çalar; pasif düğme sessizdir. Yeni ses dosyası yok.
- **Titreşim:** bugün yalnız ödül toplama, seviye atlama ve günlük ödülde (`UiHaptics`, `Handheld.Vibrate`).

**Açık iş (unutulmasın):** hafif "tık" titreşimi (ana düğme ve ödül anları) gerçek cihaz testinde eklenecek. Bugünkü `Handheld.Vibrate` tek tip ve uzun; hafif titreşim için iOS ve Android'e küçük bir yerel kod gerekir (`IHapticsDevice` bunun için hazır). O zamana kadar titreşim yalnız ödül anlarındadır.

### İkon kuralları (onaylandı 16 Aralık; `yonler.html` bölüm 22)

Set tutarlı: 53 ikonun hepsi Material Symbols Rounded, dolu, aynı kalınlık (kaynak `_fill1_24px`, setin varsayılan kalınlığı 400). Dağınıklık kullanımda.

Bugün (koddan okundu): ikon boyu beş ayrı yöntemle hesaplanıyor (pt, sabit tuval birimi, yazı boyunun katı, kutunun yüzdesi, ölçeksiz piksel); kapat ikonu 7 boyda ve 4 renkte; kilit 4, soğuk yük 3 boyda; haritadaki yol olayı (26 px) ve şehir işareti (34 px) ekran ölçeğiyle büyümüyor; rota oku "→" sekiz yerde yazı olarak geçiyor ve Barlow'da yok ("›" olacak); durum noktaları bir yerde kare, bir yerde ikon; `person_add`, `build`, `my_location`, `trending_up`, `zoom_in`, `zoom_out`, `location_on` görünen hiçbir ekranda kullanılmıyor.

Kurallar:

- **Tek stil:** Rounded, dolu, kalınlık 400. Durum renkle gösterilir, dolu/boş değişimiyle değil; alt menüde seçili sekme renk ve zeminle belli olur. Boş (çizgili) ikon projeye girmez.
- **Beş boy:** 12 (satır içi), 16 (kutu, satır), 20 (gezinme, ikon düğmesi), 24 (pencere başlığı, boş durum), 32 pt (ödül anı, en büyük). 32 pt telefonda tam 96 piksel, yani kaynak dosyanın boyu. Onaylı taslaklardaki ara boylar bu beşe yuvarlanır; ikon düğmesindeki ikon 20 pt, kutusu 30 pt, dokunma alanı 44 pt.
- **Renk:** ikon yanındaki yazının rengini alır; camgöbeği yalnız seçili ya da dokunulabilir olanda, pembe uyarıda, buz soğuk yükte. Kapat her yerde aynı ikon düğmesidir ve yazı rengindedir.
- **Bir kavram, bir ikon:** ek rampa `warehouse` (bugün kamyon), personel her yerde `badge` (panel başlığı bugün `groups`), rehberin Şirket adımı `apartment` (bugün `redeem`), rota seçeneklerinde olayın kendi ikonu (bugün hep `warning`), kamyon yalnız araç ve Filo için.
- **Durum noktası** 6 pt yuvarlak, yanında her zaman yazı. **Geri işareti** ikon değil yazı: "‹ İşler".
- Açık not: uçan paralar ve Altın aynı ikonu (`paid`) kullanıyor; Altın geri geldiğinde ayrılmalı.

## 6. Harita

Harita koyulaşır ve sadeleşir; aydınlık olan tek şey yol ağıdır. Taslaktaki harita, oyunun bugünkü harita görüntüsünün tonu değiştirilerek hazırlandı; yollar oyunun kendi yol verisinden çizildi. Oyunda aynı sonuç harita dokularının yeni renklerle yeniden pişirilmesiyle alınır (çalışma zamanında ek maliyet yok).

| Öğe | Bugün | Öneri |
| --- | --- | --- |
| Deniz | Orta lacivert | Çok koyu lacivert `#0A1622` |
| Türkiye | Açık mavi kabartma | Koyu lacivert kabartma (`#14263A` – `#3A5870`), denizden bir ton açık |
| Komşu ülkeler | Gri-mavi kabartma | Aynı ton, biraz daha koyu |
| Türkiye sınırı | Parlak camgöbeği | Sakin çelik mavisi ince çizgi |
| Yollar | Soluk bej / mavi | İnce açık çizgi (0,7 pt, %34) ve altında çok soluk geniş çizgi; otoyol 1 pt, %62 |
| Seçili işin rotası | Turuncu | Turuncu kalır (17 Aralık kararı; taslaktaki camgöbeği önerisi geri çekildi) |
| Yoldaki teslimat | Turuncu çizgi, kamyon | Turuncu çizgi ve üstünde bizim tırımız (25 Aralık gecesi, aşağıda) |

Kamyon rozeti yalnızca gerçek bir teslimat için görünür (`MapRoadDeliveryStore`); süs trafiği yoktur.

Şehir işaretleri (6. adımda uygulandı, 17 Aralık; ölçüler `MapCityMarks`):

1. **Deponuzun olduğu şehir:** 12 pt kehribar elmas ve çevresinde 34 pt yumuşak kehribar ışıma (kehribar kuralının tek istisnası). Biçimiyle de ayrılır, yalnız rengiyle değil.
2. **İş çıkan şehir:** 8,5 pt açık mavi dolu nokta. İş sayısı yazılmaz.
3. **Diğer şehirler:** 6 pt gri-mavi, sessiz nokta.
4. **Seçili şehir:** büyük bulanık leke yok; 17 pt ve 27 pt çapında iki ince camgöbeği halka. Dokununca dış halka iç halkadan çıkıp 0,4 sn'de bir kez yayılır ve sabit kalır (nabız yok; efektler Düşük'te hemen yerindedir). Adı beyazlaşır ve öne gelir. Panel açıkken kamera şehri panelin yanında tutar: yalnız kayar, uzaklaşmaz; panel kapanınca oyuncu haritayı kendisi oynatmadıysa eski yerine döner.

Durum yalnız mevcut okumalardan gelir: depo şehri depo okumasından, iş çıkan şehirler açık işler listesinden. İstemci hesap yapmaz; okuma gelmeden bütün şehirler sessiz noktadır. Her karede değil, okuma yenilenince bakılır.

Şehir adı: kutu (plaka) yok; Barlow, çevresinde ince koyu kontur. En büyük 6 şehir (kademe 1) ve depo şehri 13 pt SemiBold beyaz; diğerleri 12 pt Regular ve sönük; seçili şehir 15 pt SemiBold beyaz. Ad noktanın üstüne, yanına ya da altına, dört yanı doluysa son seçenek olarak çaprazına yerleşir. Bir ad başka bir adın, bir şehir noktasının, panelin, alt menünün, durum kutusunun ya da yol olayı simgesinin üstüne gelmez; sığmazsa gizlenir. Dokunma alanı noktadan bağımsızdır: şehir başına en az 48 pt (24 pt yarıçap), alanlar çakışırsa parmağa en yakın şehir kazanır.

Etiket genişliği hatası düzeltildi (`f75b6f9`): şehir adı plakaya sonradan geldiğinde plaka yeniden ölçülmüyordu; artık ad değişince etiketler bir sonraki karede yeniden yerleştiriliyor. Önce/sonra görüntüsü: `etiket-duzeltme-once-sonra.png`.

### Harita sanatı ayrıntısı (onaylandı 16 Aralık; `yonler.html` bölüm 24)

Üretici: `tools/rehber_bolumu_3.py`.

- **Dört şehir işareti:** boş 5 pt soluk nokta; işi olan 11 pt camgöbeği halka ve adın yanında iş sayısı; depo 20 pt açık disk ve 12 pt depo ikonu; seçili şehirde camgöbeği halka (her durumun üstüne gelir, 0,18 sn'de açılır, nabız atmaz). Uzak görünümde küme rozeti 22 pt.
- **Veri:** depo şehri tesis okumasından, iş sayısı açık işler listesinden gelir; yalnız sayılır, her karede değil liste yenilenince. Liste gelmeden bütün şehirler "boş" görünür.
- **Boy ve dokunma:** boylar pt ile ölçeklenir; dokunma alanı şehir başına en az 48 pt, alanlar çakışırsa parmağa en yakın şehir kazanır. (Bugün işaret 34, dokunma yarıçapı 48 ham piksel: 3× telefonda yaklaşık 11 pt ve 16 pt.)
- **Depo diski** editördeki pişirme aracıyla üretilir (harita işareti; ikon kuralı Material Symbols içindir).
- **Rota (B):** aktif teslimat 2 pt dolu camgöbeği (`#7FE0F7`) ve 6 pt soluk hale; gidilen kısım soluk (%38), kalan kısım dolu. Seçili işin önizlemesi 1,8 pt kesikli; öteki seçenekler 1,2 pt soluk buz. Yeni çizgi 1,2 sn'de çizilir, önizleme 0,35 sn'de; biten teslimatın çizgisi ve kamyonu 0,35 sn'de solar.
- **25 Aralık gecesi yenilendi (sahibin verdiği karar yetkisiyle, sabah birlikte bakılacak):** kamyon rozeti ve olay rozetleri kalktı. Haritada bizim tırımız yukarıdan görünür (48 yön, dorse virajda arkadan gelir, soğuk yükte buz mavisi dorse), **her zaman kendi yolunun üstündedir**; bir şehir adının altına girince yarı saydam olur. Gidilen yol soluk, kalan yol parlak ve üstünde kısa bir ışık ilerler. Yol olayı kendi küçük resmiyle, gerçek geçidinde ya da yolunun tam ortasında durur; etkilediği yolun tamamı boyanır (pembe yavaşlatır, camgöbeği açık yol). Resim uzakta 26 pt, yakında 36 pt, oyuncunun rotasında ×1,18. Aynı resim bilgi etiketinde, karar şeridinde ve iş kartında kullanılır. Aşağıdaki kamyon ve yol olayı satırları eski halidir.
- **Kamyon (A):** 18 pt rozet, 12 pt ikon, yön oku yok; sola giderken aynalanır. Aynı yerdeki kamyonlar tek rozet ve sayı.
- **Yol olayı (A):** uyarı pembesi rozet, 18 pt; oyuncunun rotasındaysa 22 pt. Olayın kendi ikonu.
- **Adlar:** Barlow 12 pt, plakasız, koyu gölgeli; seçili ve depo 13 pt SemiBold, cam plakalı. Görünme sırası: seçili, depo, işi olanlar, sonra büyüklük. Ad hiçbir işaretin, kamyonun ya da rozetin üstüne binmez; sığmazsa gizlenir. Kademe kuralı (uzakta büyük şehirler) bugünkü gibi kalır.
- **Kehribar yok;** harita lacivert, buz ve camgöbeği, uyarı için pembe. Kara ve deniz renklerine dokunulmaz.
- **Uygulamada:** sahne dosyasına dokunulmaz (çalışma anında uygulanır). Değişecek testler harita adımında tek tek sorulacak: `MapMarkerLodTests`, `MapTruckOnRoadTests`, `MapRouteTests`, `MapCityLabelLodTests`.

Not (17 Aralık): bu alt bölüm 16 Aralık taslağının kaydıdır. Şehir işaretleri, adlar, kehribar ve rota rengi için geçerli olan, yukarıdaki "Şehir işaretleri (6. adımda uygulandı)" ve bölüm 2'deki renk kurallarıdır; taslaktaki depo diski, iş sayısı, plakalı adlar ve camgöbeği rota uygulanmadı. Kamyon ve yol olayı rozetleri henüz taslaktaki gibi değil.

### Sonraki görsel tur notları (17 Aralık; bu turda dokunulmadı)

- **Küçük şehir adlarının okunurluğu:** 12 pt Regular sönük adlar küçük telefonda ince kalıyor; boy, ağırlık ya da ton yeniden bakılacak.
- **Beyaz kademe:** kalın beyaz adlar bugün 6 şehir ve depo şehri; 8-10 şehre çıkarılması değerlendirilecek.
- **iPad deniz adları:** "Karadeniz" gibi adlar hâlâ eski ölçek kuralıyla iri ve geniş aralıklı; pt ölçeğine alınacak.
- **Yol olayı simgeleri:** ekran yoğunluğundan bağımsız 26 piksel çiziliyor; 3× telefonda yaklaşık 9 pt kalıyor. pt ölçeğine ve taslaktaki rozet görünümüne alınacak.
- **Filo detay alanı (18 Aralık):** büyük ekranlarda (1920, iPad) Filo'nun detay alanı boş kalıyor, tır görseli küçük bir ikon. Low-poly tır görüntüsü geldiğinde görsel kutusu büyüsün ve alanı doldursun.

## 7. Ekran kuralları

**Üst.** Tek bir bar yok; 8 pt içeride ayrı cam kutular: marka ("Logisti" beyaz, "Core" camgöbeği), bölge kutusu, seviye kutusu (rozet, ince camgöbeği çubuk, XP); sağda para kutusu (cüzdan ikonu, tutar, "LGC", demo etiketi), bildirim ve ayar. Altın kutusu v2.0'da gizli olduğu için yok. Kutuların arasından harita görünür.

**Alt menü.** Ortada yüzen kompakt cam çubuk (344 × 48 pt; uzun adlarda genişler), altı sekme (en sonda Mağaza; 25 Aralık, sahip), ikon ve 12 pt yazı. Seçili sekme camgöbeği çerçeveli açık hücre. Mağaza'nın ikonu ikon değil boyalı küçük dükkândır ve yazısı hep parlaktır (28 Aralık). Şehir paneli açıkken çubuk, haritanın boş kalan bölümüne ortalanır (panelle birlikte kayar).

**Ulaşım ve durum (17 Aralık kararları).** Ulaşım düğmesi yalnız karayolu açıkken haritada yoktur; ikinci mod (demiryolu) açılınca sol altta, alt menünün üstünde cam stille geri gelir: küçük etiket ve seçili mod adı, açılan listede kilitli modlar ve "Yakında". Kodu yerinde durur (`MapTransportMenu.HasChoice`). Durum kutusu operasyon bağlı değilken hiçbir sürümde görünmez ("Canlı operasyon bağlantısı yok" yazısı kalktı); yalnız söyleyecek bir şey olduğunda çıkar: yoldaki teslimat, süren okuma ya da okuma gerçekten başarısız olduğunda sade uyarı.

**Şehir paneli (16 Aralık kararlarıyla; 5. adımda uygulandı).** Sağda yüzen cam (%80); genişliği ekranın %35'i, en çok 360 pt; güvenli alanın 8 pt içinde, üst kutuların altından ekranın altına kadar. Panelin kapladığı alandaki harita adları gizlenir. Yukarıdan aşağı:

1. Başlık tek satır (36 pt): şehir adı (22 pt), yanında plaka ve bölge rozetleri, sağ üstte kapat (dokunma alanı 44 pt). "Şehir" etiketi yok. Rozet ya bütündür ya da yoktur: dar panelde önce bölge rozeti, sonra plaka çıkar; hiçbiri kesilmez.
2. Şehir görseli: **açılışta tamamı görünür.** 768:328 (2,34:1) oranında; kırpma yok. Üstünde hiçbir şey yok: yazı, koyu geçiş ve büyütme işareti yok. Tam ekran ya da büyük görünüm yok. Yer varsa panelin iç genişliğindedir. Yer yoksa küçülür ama yine bütündür (en az %60); o zaman ortada, ince cam çerçeveli (3 pt), iş kartlarıyla aynı köşe yuvarlaklığında bir kart gibi durur.
3. Depo satırı, tek satır (22 pt). Deponuz varsa: depo ikonu, "Deponuz", rampa sayısı, bonus rozeti, sağda filo toplamı (kamyon, sürücü). Bonus rozeti yalnız backend yüzdeyi gönderdiyse görünür; sığarsa "+%15 net kâr bonusu", dar yerde yalnız "+%15". Daralınca sırayla: rozet kısalır, rampa sayısı çıkar. Depo bilgisi geldiyse ve burada deponuz yoksa tek sakin satır: "Burada deponuz yok". **Depo bilgisi henüz gelmediyse satır hiç yoktur** ("Depo durumu yüklenmedi" yazılmaz); boşalan yer görsele kalır.
4. Bölüm başlığı, sayı ve "Tüm işler ›" bağlantısı: listenin ilk satırıdır ve yalnız aşağıdaki açılış kuralı bozulmadan sığıyorsa görünür. Görsel hiçbir zaman bu satır için küçültülmez. Telefonlarda dört işli şehirde gizlidir (İşler sekmesi aynı yeri açar).
5. İş kartları, iki satır, 44 pt: solda "Ankara › **Yalova**" ve altında yük · ağırlık; sağda ödül (kehribar) ve altında süre. Kamyon ikonu ve rota sayısı etiketi yok (rota iş ekranında seçilir); soğuk yük ikonu varış adının yanında. Varış adı, ödül, süre ve ağırlık hiçbir zaman kesilmez; dar kartta önce "Ankara ›" çıkar, çok uzun yük adı ağırlıktan önce "…" ile kısalır. Karta dokununca kart seçilir ve rotası haritada görünür; hiçbir şey açılmaz. Panel açılınca ilk kart seçili gelir.
6. En altta tek ana düğme: "İşe Git"; seçili işi açar.

**Açılış kuralı (FB14'teki "ilk iki kart" kuralının yeni hâli):** "İşe Git" panelin altında sabittir ve her zaman görünür. Panel açıldığında ilk iki kart tam, üçüncünün üstü (14–20 pt) görünür; böylece listenin kaydığı anlaşılır. Yer yetmezse sırayla: bölüm başlığı gizlenir, üçüncü kartın görünen kısmı 14 pt'ye iner, görsel küçülür.

**Kaydırınca küçülen görsel:** liste yukarı kaydıkça görsel yumuşakça ince bir şeride (36 pt, panel genişliğinde, ortasından kırpılmış, yazısız) iner; depo satırı hemen altında onu izler ve daha çok iş görünür. Liste en üste dönünce görsel tam boyuna döner. Çerçeveli görsel şeride inerken genişler, çerçevesi incelir. Kaydırma sırasında yerleşim yeniden yapılmaz, bellek ayrılmaz.

**Listenin alt kenarı:** kaydırılacak iş varken liste "İşe Git"in hemen üstünde 14 pt boyunca solarak biter; yarım görünen kartın yazısı kesik durmaz. Listenin sonunda solma yoktur (son kart bütün görünür). Listenin üst kenarı keskindir.

Ölçüler (5. adım): 844×390 ve 932×430'da panel 295 pt; depo bilgisi yokken görsel tam genişlikte, depolu şehirde yaklaşık %77. 1920×1080'de panel 243 pt: bölge rozeti çıkar, depo satırında rampa sayısı çıkar. iPad Pro 11'de panel 360 pt; dört iş kaydırmadan sığar, görsel küçülmez.

Görselin netliği: banner dokularında mipmap açık, sıkıştırma yüksek kalite (iOS ASTC 4x4 ya da 5x5, Android yüksek kalite); `tools/copy-city-banners.py` içindeki `.meta` şablonu güncellenir, GUID'ler değişmez. Kaynak boyutu (bugün 768×328) yalnızca ölçüm gerektirirse büyütülür; ölçüm ve uygulama boyutundaki artış şehir paneli adımında yazılır. Taslak ölçüsü `yonler.html` bölüm 16'da.

**İşler ekranı tırlardan başlar (26 Aralık, sahip onayladı; `MapJobsBoard`).** Büyük İşler ekranının yapısı budur; alttaki "İşler ekranı" maddelerindeki liste ve detay, Geçmiş'te, küçük panelde ve yoldaki tırın sağ tarafında kalır.

- **Sol, tırlar:** her tır bir kart: resim (evdeyken tır, yoldayken gittiği şehir), plaka, durum (Boşta ve iş sayısı, geri sayım ve yol çizgisi, Vardı, Bakımda). Varan tırın amber "Ödülü al" düğmesi kendi kartındadır; o tır masadaysa düğme sağdadır, iki kez görünmez. Uzun şehir adı sığmazsa kartta yalnız durum yazar. Tırlar sığmazsa listenin alt kenarı bir kartın ortasına denk gelir (devamı olduğu anlaşılsın), hiçbir zaman ödül düğmesini kesmez.
- **Sağ, masa:** seçili boş tırın alabileceği işler şehir kartları olarak durur; kimin neyi alabileceğini backend söyler (`eligibleAssets`), istemci hesaplamaz. Altında rotalar (süre ve net), seçili rotanın km'si, geçidi, otoyol ücreti ve yol olayı, sonra Kalkış, Varış, şoför ve tek amber düğme ("06 LC 001 yola çıksın").
- **Tek dokunuş:** düğme önce işi kabul eder, okuma işi kabul edilmiş gösterince aynı tır, şoför ve rotayla yola çıkarır (`MapJobsDeparture`). İki komutun her biri bir kez gider. Reddedilen ya da cevapsız kalan hiçbir şey kendiliğinden yeniden gönderilmez: kabul edilip yola çıkamayan iş tırın ilk kartında "Yola çıkmadı" diye bekler. Şoför yoksa iş de alınmaz.
- **Sıradaki tır:** tır yola çıkınca işin kartı onun kartına uçar ve masaya sıradaki boş tır gelir (Düşük efektte uçuş yok). Hepsi yoldaysa masa yolu gösterir.
- **Boş durum:** iş yoksa ya da tır bakımdaysa masada tırın büyük resmi, altında tek cümle ve biliniyorsa yeni işlerin kaç dakika sonra geleceği.
- **Okuma sürerken** ekran olduğu gibi kalır; cevap gelince aynı tır ve aynı işle yeniden çizilir. Başka oyuncu girince eski ekran gösterilmez.
- "Açık" ve "Aktif" sekmeleri yoktur; "Geçmiş" başlık satırında düğmedir, orada yerini "Tırlarım" alır. İlk iş rehberi bu ekranda beş adımdır.

**İşler ekranı (26 Aralık, sahip onayladı: "daha kompakt, kullanıcı dostu, modern, karmaşık gözükmesin").**

- **Liste:** her satırın solunda işin gittiği şehrin kendi resmi durur (`MapCityBanners`, 40 pt, şehrin tanındığı yere yakın kesilir); soğuk yük işareti resmin köşesindedir. 844×390'da üç iş bütün görünür. Uzun şehir adı sığmazsa önce yazı, sonra ödül birkaç birim küçülür; yük satırı "…" ile bitmez, alt satıra geçer. "Demoyu bitir" başlık satırındadır.
- **Başlık:** gidilen şehrin resmi sağ üstte, işin adının bittiği yerde başlar ve kartın içine erir (`UiPictureMelt`: doku ya da shader yok, köşe renkleriyle solar). Resmin üstünde yazı durmaz. Geri sayım resmin üstüne geliyorsa ya da iş yoldaysa resim sönükleşir.
- **Rota kartları:** önce süre ve net kazanç (yer varsa saat ve cüzdan ikonuyla), ince çizgi, sonra küçük bilgiler. Yer daralınca sırayla çizgi, ikonlar ve boşluklar gider; hiçbir bilgi kalkmaz, 12 pt'nin altına inilmez.
- **Yola çık adımı:** tırın resmi, plaka ve şoför tek kartta; altında seçilen rotanın türü, km'si, süresi ve neti. Kabul edilmiş iş doğrudan bulunduğu adımda açılır.
- **Yolda:** en üstte giden tırın resmi üzerinde büyük geri sayım ve ayağında yolun ne kadarının bittiğini gösteren çizgi (backend'in çıkış ve varış saatinden); her gecikmenin yanında o olayın resmi. "Rotayı değiştir" ile kullanılan hak aynı satırdadır.
- Resimler oyunda zaten var olanlardır (şehir banner'ları, `FleetPictures`, `MapEventSheet`); uygulama boyutu büyümez. Liste açılırken yalnız iki satırın resmi okunur, kalanlar her karede bir tane gelir.

**Filo, Şirket, Tesis.** Aynı cam, rozet, kart ve düğme kurallarıyla yeniden çizilecek; şehir paneli ve harita onaylandıktan sonra. Tesis'in 3B sahnesi için önerim, arayüzle uyumlu serin bir alacakaranlık (mavi saat) ve rampalarda sıcak lamba ışığı; bu ayrıca taslakla gösterilecek.

### Menü ve gezinme (onaylandı 16 Aralık; `yonler.html` bölüm 21, tıklanabilir)

Bugün (koddan okundu): üç ekran var (harita, Tesis, Şirket), İşler ve Filo haritanın üstünde panel; haritaya her dönüşte kamera, bölge ve seçili şehir sıfırlanıyor; Android geri tuşunu dinleyen yer yok; arka plana dokunmanın üç ayrı davranışı var; iş detayında iki ayrı kapat düğmesi var; zil ve altın "+" ölü düğme; aynı panel girilen yere göre farklı boyda; panel içindeki açılır kutu alt menüyü tekrarlıyor ve oradaki "Tesis" depo listesini açıyor; bölge ve ulaşım menüleri dışına dokununca kapanmıyor.

Üç katman:

1. **Yer:** alt menüdeki beş yer. Alt menü her yerde aynı yerde; haritaya dönüş tek dokunuş.
2. **Panel:** sağda tek yuva, aynı anda tek panel (şehir, İşler, Filo). İşler bu yuvada açılır. **İstisna (18 Aralık kararı):** Filo ve Mağaza geniş paneli kullanır (sol kenardan tam genişlik); açıkken altta kalan şehir, deniz ve ülke adları gizlenir, dar paneldeyse adlar panelin sol kenarında kesilir. Geniş Filo panelinin küçült ve kapat düğmeleri cam ikon düğmelerdir (30 pt cam kutu, 20 pt ikon, 44 pt dokunma alanı). Detay aynı panelin içinde açılır, sol üstte "‹ geldiğin yerin adı". Panel açılınca alt menü boş harita alanının ortasına kayar.
3. **Pencere:** ortada, arkası kararır, her şeyi kapatır (Ayarlar, günlük ödüller, teslimat sonucu, seviye, onay soruları).

**Ayarlar penceresi (25 Aralık, sahibin isteği: "daha kompakt"; görüntüler `docs/design/ayarlar-derli-toplu/`):** telefonda kaydırmadan sığan üç sütun: Dil, Ses, Hesap. Üç dil tek şeritte durur, açık olan yanar; altında Oyun rehberi, Efekt kalitesi ve Bildirimler. Ses sütununda iki ses çubuğu ve Titreşim. Hesap sütununda oyuncunun satırları, en altta Hesabı sil; bağlı hesap başlığın yanında yazar. Satırlar sütunun ortak kutusunda ince çizgiyle ayrılır, her satır 44 pt dokunma alanıdır. Yazı oyunun kendi yazı tipinde 14 pt, değerler turkuaz. Üç sütuna yetmeyen dar ekranda Hesap, Ses'in altına iner ve pencere kayar.

Kurallar: × her zaman düz haritaya döner, ‹ bir adım geri gider; Android geri tuşu aynı sırayla en üstteki katmanı kapatır (pencere, detay, panel, yer). Bilgi pencereleri dışına dokununca da kapanır; karar ve sonuç pencereleri yalnız kendi düğmesiyle. Aynı sekmeye tekrar dokunmak o yerin başına döndürür. Boş haritaya dokunmak yalnız şehir panelini kapatır. Açılır menüler dışına dokununca kapanır. Panel içi sekmeler (Açık / Aktif / Geçmiş) geri sırasına girmez. Dokununca bir şey yapmayan düğme gösterilmez.

Ayrıca onaylananlar: haritada açık hiçbir şey yokken geri tuşu oyunu arka plana alır. Haritaya dönünce kamera ve bölge kaldığı yerde durur. Zil ve altın "+" v2.0'da gizlidir. Panel içindeki açılır kutu (Filo / İşler / Tesis / Karayolu) kalkar; yer değiştirmenin tek yolu alt menüdür. "Karayolu" teslimat listesi İşler › Aktif'e taşınır (7. adımda çizilecek).

Doğrulanacak (koddan çıkarım, oyunda denenmedi): oyuncu Tesis ya da Şirket'teyken biten teslimatın sonuç penceresi hiç çıkmayabilir. 7. adımda oyunda denenecek.

### Tesis sanatı (onaylandı 16 Aralık; `yonler.html` bölüm 25)

Bölüm 25'teki resimler Unity görüntüsü değildir (temiz bir Tesis görüntüsü `tools/tesis_isik.py` ile renklendirildi). Seçilen yön 8. adımda Unity'de kurulup üç çözünürlükte gösterilecek; kesin değerler orada belirlenir.

- **Işık yönü B: mavi saat.** Sahne arayüzle aynı lacivert tonda; rampa lambaları sıcak yanar. Işık sabittir, gün döngüsü yok.
- **Sıcak rampa lambaları sahnenin ışığıdır;** arayüzde kehribar kuralı aynen sürer (yalnız ödül tutarı ve ana düğme).
- **Uygulanan değerler (24 Aralık, sahibin "daha aydınlık mavi saat" kararı):** hepsi tek yerde, `FacilityLight.BlueHour`. Ana ışık `#C9D9F2` güç 1,25; ortam gök `#8C9EBA`, ufuk `#707D91`, zemin `#4A5261`; gök ve sis `#1B2C44`; renk sıcaklığı −5, doygunluk 0, karşıtlık 8; gölge gücü 0,42. Gündüz-gece döngüsü yok; ileride istenirse aynı yere yeni değer takımı eklenir.
- **Zeminler ayrı tonda:** ana yol en koyu, park ve bekleme alanı koyu gri, iç şerit orta gri, rampa betonu daha açık, avlu kaplaması en açık.
- **3-5. rampaların yeri** baştan betondur ve kesik çizgiyle belirtilir; yalnız sıradaki rampanın numarası yerde yazar. Rampa açılınca kesik çizgi ve numara kalkar.
- **Bina:** üst pencerelerin dörtte üçü ışıklı, ön cephede LogistiCore tabelası (`FacilitySign.png`). Rampa lambası kapının üstünde, duvarda ve zeminde sıcak bir ışık lekesi bırakır (`FacilityRampLamp.mat`, gerçek ışık değil).
- **Çevre (24 Aralık):** çitin güneyinde ana yola bağlanan dar bir yan sokak, iki yolun karşısında koyu depo siluetleri (kendi binamızdan alçak, birkaç sönük pencereli) ve sokak lambaları. Lamba ışığı serin ve zayıftır (`FacilityStreetLight.mat`), sahnenin en parlak yeri rampalar kalır. Yan sokağı hiçbir tır kullanmaz. Yerler `FacilitySurroundings` içinde; hiçbir parça şeritleri, dönüş alanını ya da ana yolu kameradan gizlemez (test eder).
- **Çit:** alçak beton üstünde ince tel (`FacilityFenceWire.png`, kodla üretilir). Tel ince kutu değil resimdir; küçük ekranda titremez.
- **Doğu ucu:** üç konteyner ve iki boş dorse, tırların hiç kullanmadığı kuzeydoğu köşede. Koyu renklidirler; "Aktif sevkiyat" kartının arkasında yazıyı bozmazlar.
- **16 Aralık başlangıç değerleri** (telefonda fazla karanlık kaldı, kullanılmadı): ana ışık `#9DB8E8` güç 0,55; ortam ufku `#3A4C68`; gök ve sis `#1B2C44`; renk sıcaklığı −12, doygunluk −5; gölge gücü 0,35. Bugün: `#FFE6C2` güç 1,3, gök `#9EC2DB`, sıcaklık +6.
- **Serin malzeme paleti** (başlangıç): duvar `#C6CED8`, çatı `#3F5873`, rampa kapısı `#3A6E96`, beton `#9AA3AD`, avlu şeridi `#3A4250`, yol `#2E3542`, çim `#3F6B4E`, ağaç `#3A6650`, güvenlik sarısı `#E3B93A`, rampa lambası `#FFB347`; kamyon kabini aynı.
- **Yeni gerçek ışık eklenmez;** lambalar ışık saçmayan yüzey ve parıltı resmi olarak kalır, parlama kapalı. "Düşük" kalitede renk ayarı kapalı olduğu için serinlik malzeme ve ışıktan gelir.
- **Göstergeler** ortak değerlerden okur: rampa etiketi cam hap ve 6 pt durum noktası (camgöbeği dolu ya da yanaşıyor, soluk boş, pembe sorun; yazı hep yanında). Tesis ekranında ana düğme yok; "İnşa" ikincil düğme, ana düğme inşa panelinde.
- **Tesis paneli (28 Aralık, sahip onayladı; görüntüler `docs/design/tesis-paneli/`):** İnşaat ve Personel tek panelin iki sekmesidir (`FacilityPanelHeader`), sekme değişince panel yeniden açılıyormuş gibi oynamaz. **İnşaat:** solunda resmi olan iki kart (ek rampa, soğuk oda); süre resmin köşesinde, kazandırdığı ikonlu satırlarda, fiyat düğmenin üstünde. **Personel:** üç rol yan yana üç kart, kaydırma yok; resim, sayı ("1 / 2"), ne kazandırdığı, maaş, "Sv 1-2-3" seçimi, "İşe al · fiyat". Sayıya dokununca o rolün çalışanları kartın yanında açılır; "Çıkar" önce sorar. Seçilen seviye kilitliyse kart seviye etiketini gösterir. **Tek kehribar düğme kuralı:** İnşaat'ta yapılabilen ilk kart, Personel'de çevrimdışı kazanç için eksik olan rol kehribardır; öbürleri cam düğmedir (`FacilityPriceButton`). Personel açıkken panel "Rampalar" kutusunun üstüne gelirse kutu gizlenir, kapanınca döner. Personel listesi okunamazsa kartların yerinde sebep ve "Tekrar dene" vardır.
- **Dokununca bilgi (24 Aralık):** rampaya, boş rampa yerine ya da binaya dokununca tek bir cam kart açılır (`FacilityInfoCard`). Rampa: durumu ve üstündeki yük. Boş yer: fiyat ile süre, gereken seviye, kazandırdığı, depo ve soğuk yük bonusu (inşa kartıyla aynı sunucu alanı), "Yalnız merkez şehrinden çıkan yüklerde" notu ve ikincil "İnşa" düğmesi; sırası gelmemiş yerde "Önce 3. rampa yapılır." Bina: personel, maaş, biriken kazanç, sıradaki yapılar. Kart yalnız ekranın zaten okuduğu sunucu verisini gösterir; demo veride "Demo" yazar. Sağda sevkiyat satırının altında durur, dokunulan yeri örtecekse solda açılır. Aynı yere ya da boş zemine dokununca kapanır. Tesis Anları simgeleri dokunmada önceliklidir; kartın altında kalan simge kart kapanana kadar gizlenir.
- **İnşa kartında depo bonusu (24 Aralık):** "Depo bonusu %15 → %17" ve "Soğuk yük bonusu %5 → %7". İki değer de sunucudan gelir (`nextBuilds[].depotBonus`, FACILITY_CONTRACT §0.7); istemci hesaplamaz, değişmeyen satırı göstermez. Yazı rengi ikincildir, kehribar değildir (ödül değil, bilgi). Sekmelerin yanındaki satır koşulu söyler: "Bonus yalnız merkez şehrinden çıkan yüklerde geçerli." Satır, kartlardan en az birinde bonus varken görünür.
- **İnşaat etiketi** yalnız yazısı kadar yer kaplar ve önünde bir şey varsa sağa ya da yukarı kayar; rampalardaki tırların üstüne inmez. Yer yoksa gizlenir, kalan süre inşaat kutusunda yazar.
- **İnşaat kutusu** (kalan süre ve "İptal") sağ altta, düğme sırasının hemen üstünde durur. Kapıyı ve tırın kapıdan rampaya giden yolunu hiçbir ekranda ve rampa sayısında örtmez (test eder).
- **Büyüyen avlu:** 2'nin üstündeki her rampa tır başına 3 palet daha yükletir (5, 8, 11, 14 palet), böylece 5 rampada çoğu zaman 2-3 tır birlikte yüklenir. Yalnız görüntüdür: teslimat süresi, ödül ve sunucu değişmez. Aynı anda yine tek tır yanaşır. Giriş yapmış oyuncunun avlusuna yalnız kendi bekleyen sözleşmelerinin tırı gelir, sözleşme başına bir tır. Örnek ("Demo") tırlar yalnız giriş yapılmamışken görünür.
- **Sakin avlu (24 Aralık):** giriş yapmış oyuncunun bekleyen sözleşmesi yokken avlu dekorla yaşar. Arada bir mavi ya da yeşil kabinli bir ziyaretçi tır girer, bekleme yerinde durur ve çıkar (4 ve 5 rampada en çok iki tır); bir forklift paleti kapıdan rampaya çıkarır, bırakır ve geri alır. Oyuncunun kendi tırı hep kırmızıdır. Ziyaretçi rampaya yanaşmaz: adı, yüzdesi, "Aktif sevkiyat" kartı ve "Demo" yazısı yoktur, rampalar "Boş" görünür. Ziyaretçi yalnız iki sözleşme okuması arasında yola çıkar; bu yüzden yeni sözleşmenin tırı yolda ona takılmaz. Duran ziyaretçi kimsenin yolunu kapatmaz, forklift de tır yanaşmadan içeri döner (test eder). Sözleşme listesi okunamadıysa dekor da yoktur.
- **Tesis gelişimi (24 Aralık):** toplam teslimat sayısıyla avluya beş parça eklenir: 3 bayrak, 10 bahçe, 25 ışıklı giriş, 60 dinlenme köşesi, 150 güneş panelleri. Sayı yalnız sunucudan gelir (`getMyCompanyState` şirket puanı, `deliveries`); alan yoksa aşama da ilerleme de gösterilmez. Para, bonus ya da puan vermez. Yeni parça açılınca Tesis düğmesinde camgöbeği nokta çıkar, Tesis açılınca kaybolur; parçalar sırayla yükselir ve hepsi için tek cam mesaj gelir ("Tesisin gelişti: Bahçe, Işıklı giriş", 6 saniye). Görüldüğü cihazda şirket başına saklanır, kutlama tekrar etmez. Sıradaki parça binanın kartında yazar: "Sıradaki: Bahçe · 3/10 teslimat". Yerler `FacilityGrowthLayout` içindedir; hiçbiri tır yolunda, bekleme yerinde ya da çalışan yolunda durmaz (test eder). LogistiCore tabelası aşama değildir, herkeste vardır.
- **Görünmeyen yüz çizilmez (24 Aralık):** Tesis kamerası dönmez; bu yüzden hiç görünmeyen yüzler sahne ve model üretilirken çıkarılır (`FacilityUnseenFaces`). Güneşin gölge için gördüğü yüzler kalır. Yeni ışık yönü ya da dönen kamera eklenirse `ToSuns` ve `ToCamera` güncellenip modeller ve sahne yeniden üretilir.
- **İnşa modu:** yerleştirilebilir alan camgöbeği, yerleştirilemez alan uyarı pembesi.
- **Uygulamada:** renk ve ışık `FacilitySceneSetup.EnsureMaterials` ve `FacilityEffectsSetup` değerlerine yazılır, sahne yeniden üretilir; `Facility.unity` bu kez gerçekten değişir ve **commit'ten önce sorulur.** Değişecek testler 8. adımda tek tek sorulacak (`FacilityEffectsSetupTests` içindeki sıcak ışık ve ısıtan renk ayarı testleri, çim rengi testi, gösterge renk testleri).

### Boş ve özel durumlar (onaylandı 16 Aralık; `yonler.html` bölüm 26)

- **Durum bloğu:** listenin yerinde, ortada; 24 pt ikon, başlık (kart başlığı boyu), en çok bir satır açıklama, en çok bir düğme. Söz veren cümle yazılmaz.
- **Yükleniyor:** listelerde hareketsiz iskelet kartlar; pencerelerde ve tek değerli yerlerde dönen işaret ve "Yükleniyor…". İlk 0,3 sn hiçbir şey gösterilmez; üst barda değer gelene kadar "—".
- **Boş:** şehirde "Bu şehirden çıkan açık iş yok" ve "Tüm işler ›"; İşler › Açık "Şu an açık iş yok", Aktif "Aktif işin yok" ve "Açık işlere bak ›", Geçmiş "Henüz tamamlanan iş yok".
- **Okuma hatası:** uyarı pembesi ikon, "İşler yüklenemedi", ikincil "Tekrar Dene". Yalnız okuma yenilenir; para ve iş komutları asla kendiliğinden yeniden gönderilmez.
- **Bağlantı yok:** üst barın altında pembe hap (`cloud_off` ikonu, 16 Aralık'ta sete eklendi), bağlantı gelince 0,12 sn'de solar; o sırada ana düğmeler kapalı görünür ve altında "Bağlantı yok" yazar. Bağlantının nasıl algılanacağı uygulamada doğrulanacak.
- **Komut hatası:** düğmenin yanında pembe satır ve hata sesi; kehribar ve camgöbeği hata satırları kalkar. Hata bildirimi 4 sn, başarı 3 sn.
- **Demo:** tek işaret (üst bardaki "Demo" rozeti) ve tek cümle ("Demo: canlı bağlantı yok."); "test modu" sözü oyuncuya görünmez.
- **İlk açılış:** sıra bugünkü gibi. Rehber kartı anlattığı sekmenin üstünde durur, sekme camgöbeği çerçeveli, gerisi kararır; "İleri" kartın ana düğmesi, "Geç" yazı düğmesi. Açılış ekranının zemini arayüz laciverti (`#0B1622`); bu ProjectSettings değişikliği o adımın commit'inde ayrıca gösterilecek.
- **Kilitli:** soluk yazı, 16 pt kilit, "Yakında" rozeti (büyük harf yok); dokununca 3 sn'lik bildirim.
- **Süre biçimi** her yerde boşluklu: "12 dk", "1 sa 5 dk", "4 dk 30 sn". Komut gönderilirken her yerde "Gönderiliyor…".
- **Metin sadeleştirmeleri** (bölüm 26'daki tablo) onaylandı; uygulama adımlarında üç dil tablosuna (en/tr/de) birlikte eklenir. Rehber metinlerinde "Sözleşmeler" yerine "İşler".

## 8. Hareket ve geri bildirim

**Onaylandı (16 Aralık);** `yonler.html` bölüm 23 (oynatılabilir, oyunun kendi sesleriyle). Bu bölümün eski tablosu (24 pt kayma, sıralı kart belirmesi, halka nabzı, 400 ms sayaç) kalktı.

Bugün (koddan okundu): açılış hareketli (0,18 sn), kapanış anında; İşler paneli belirirken şehir paneli, teslimat penceresi ve inşa tepsisi bir anda çıkıyor; aynı tür geçiş için dört ayrı süre (0,18 / 0,20 / 0,35 / 0,40 sn) ve üç ayrı "yay" eğrisi var; teslimat sonucu sessiz ve titreşimsiz açılıyor; sözleşme kabulü başarıda da hatada da sessiz; para azalınca sayı anında değişiyor; "Düşük" efekt kalitesi ödül kartını, bölge menüsünü ve harita uçuşunu kapatmıyor. Hiçbir yerde sarsıntı ya da boşta dönen animasyon yok.

| Ad | Süre | Eğri | Nerede |
| --- | --- | --- | --- |
| Basış / bırakış | 0,07 / 0,14 sn | çıkış | Düğmeler (bugünkü) |
| Kapanış | 0,12 sn | giriş | Panel, pencere, menü (bugün anında) |
| Açılış | 0,18 sn | çıkış | Panel, pencere, menü, ekran değişimi (bugünkü) |
| Kayma | 0,20 sn | çıkış | Alt menünün boş alana kayması (onaylı) |
| Sekme örtüsü | anında | yok | Başka ekrana götüren sekmeye (Tesis, Şirket, Harita'ya dönüş) dokunulan karede sekme seçili görünür ve bırakılan ekranın üstüne metinsiz, hafif bir örtü gelir (zemin rengi, %45; `MapHudPalette.Veil`); örtü yeni ekran yüklenene kadar kalır, o sırada başka sekmeye dokunmak ikinci bir yükleme başlatmaz. Harita Tesis ve Şirket'in arkasında yüklü kalır (gizli ve duraklatılmış), dönüşte bırakıldığı gibi gelir. İşler ve Filo'da örtü yok (17 Aralık) |
| Ödül kartı | 0,35 sn | yay | Yalnız ödül ve seviye penceresi |
| Rota önizlemesi | 0,35 sn | yumuşak | Karta dokununca çizilen rota (bugün 1,2 sn) |
| Harita uçuşu | 0,48 sn | yumuşak | Bölgeye ve şehre gidiş (şehre gidiş bugün anında sıçrıyor) |
| Sayaç | 0,80 sn | çıkış | Üst bardaki para ve XP (bugünkü) |
| Rota çizimi | 1,20 sn | yumuşak | Yeni teslimatın çizgisi (bugünkü) |
| Bildirim şeridi | 3 sn durur | çıkış / düz | 0,18 sn belirir, 0,35 sn solar; hata 4 sn |

Eğriler: çıkış = `UiFeel.EaseOutCubic` (beliren her şey), giriş = kübik giriş (kaybolan her şey), yay = `UiFeel.EaseOutBack` (yalnız ödül anı), yumuşak = bugünkü kamera eğrisi.

Kurallar: açılan her şey kapanırken de hareket eder, daha kısa. Panel geldiği yönden gelir (sağdan 16 pt), pencere yerinde hafifçe büyür. İçerik ilk karede yerindedir; kartlar sırayla belirmez, halka nabız atmaz. Boşta animasyon yok ("yükleniyor" işareti ve yoldaki kamyon dışında). Hata: sarsıntı yok, pembe neden satırı ve hata sesi, her yerde aynı. "Düşük" efekt kalitesi her hareketi anında yapar; sesler kalır. Hareket `Update` içinde bellek ayırmaz.

Ödül anları (tutarları yalnız backend verir, sayaç iki backend değeri arasında sayar):

- **Teslimat bitti:** pencere 0,35 sn'de yaylanarak açılır, ödül sesi çalar (bugün sessiz). "Devam"da titreşim, pencere solar, altı para tutardan cüzdana uçar (0,62 sn; "Düşük" kalitede hiç uçmaz. Bugün yüksek 10, orta 5; onaylı yeni sayılar yüksek 6, orta 3), ilk para varınca para sesi, cüzdan kutusu bir kez büyür, sayı 0,8 sn'de sayar.
- **Para sayacı:** artışta sayar ve tıkırdar; azalışta 0,4 sn'de sessizce geri sayar.
- **Seviye atlama:** oyunun tek büyük anı; kart yaylanır, rozet büyür, melodi çalar, konfeti 1 sn: 18 parça, serin renkler (camgöbeği, buz, beyaz), aralarında birkaç kehribar parça. Bu, kehribar kuralının sahibince onaylanan tek istisnasıdır.

**Uygulamada denetlenecek (sahibin notu, 16 Aralık):** sayaç tıkırtısı Unity'de aşırı tekrarlanmamalı; uygulanırken ayrıca kontrol edilir (bugünkü kural: tıklar arası en az 0,075 sn).

Doğrulanacak: teslimat sonucunda backend XP veriyorsa XP parçaları da uçar (bugün uçmuyor); 7. adımda sözleşmeden okunacak.

## 9. Tutarlılık: ad farkları

Onaylanan: iş ekranının tek adı **İşler** (alt menü, panel, düğme "İşe Git"; en: Jobs; de: Aufträge).

Önerilen diğer birleştirmeler (onay bekliyor):

| Konu | Bugün | Öneri |
| --- | --- | --- |
| Görev | Üç anlam: araç ataması, personel rolü, günlük görev | Atama: "İşte". Rol: "Rol". "Görev" yalnızca günlük görevler. |
| Tesis / Depo | Sekme "Tesis"; harita modu "Depolar"; panelde "deponuz" | Bina ve ekran: **Tesis**. Bonus terimi: **Depo bonusu**. Harita modu "Tesis". |
| Hitap | "deponuz" (siz) ile "paran" (sen) karışık | Tek hitap; önerim "sen". Taslaklar bugünkü metinle çizildi. |
| Araç | "Kamyon", "tır", "araç" | Tür adı **Kamyon**; "tır" kalkar. |
| Yük | "Yük" ve "Kargo"; "Genel Yük" ve "Genel yük" | Her yerde **Yük**. |
| Sevkiyat / Teslimat | "Aktif sevkiyat", "Sevkiyatta", "Teslimat tamamlandı" | Yoldaki iş: **Teslimat**; "Sevkiyatta" → "Yolda". |
| Rampa durumu | "Geliyor" ve "Yanaşıyor" | **Yanaşıyor**. |
| Otoyol ücreti | "Otoyol" ve "Otoyol ücreti" | **Otoyol ücreti**. |
| Net | "Net kazanç" ve "net kâr" | **Net kâr**. |
| Vazgeçme | "İptal" ve "Vazgeç" | Geri alınabilir adım: **Vazgeç**; inşaat iptali: **İptal et**. |
| Büyük harf | "Kabul Et", "Takip Et" ile "Yola çık", "Sürücü ata" | Tek düzen (hangisi olacağı kararını bekliyor; taslakta "İşe Git"). |
| Marka | Ekranda "LogistiCore", sabitte "LOGISTICORE" | **LogistiCore**. |
| Almanca | "Flotte" ve "Fuhrpark"; "Prämie", "Vergütung", "Belohnung"; "XP" ve "EP"; `ops.fleet.error` içinde Türkçe "Filo" | Flotte, Vergütung ve Belohnung, XP; hata düzeltilir. |
| İngilizce | "Warehouses" ve "Depots" | Facility. |

## 10. Veri sınırları (sahte veri yok)

- Nüfus, ekonomi gücü, talep, risk ve Pazar verisi yok; gösterilmez.
- **Rampa sayısı (onaylandı):** backend gönderiyor; haritanın okuma modeline rampa sayısı ve soğuk oda alanları eklenir. Backend değişmez.
- **Araç sayıları (onaylandı):** yalnızca depo şehrinde filo toplamı (kamyon, sürücü). Şehir bazında sayı ve çekici/kamyon ayrımı yok; backend sözleşmesine dokunulmaz.
- **Yük ve ağırlık (onaylandı):** kartta görünür; FB13'teki "kartta yük yok" kararı bilerek geri alındı.
- **Bonus yüzdesi:** backend'in gönderdiği değer; istemci hesaplamaz, en küçük ve en büyüğünü gösterir.
- **Kamyon ikonları:** yalnızca gerçek teslimatlar.
- **Şehir alt başlıkları:** kullanılmıyor (16 Aralık). Banner üstünde yazı yok; `sehir-alt-basliklari.md` yalnızca kayıt.

## 11. Uygulama (taslak onayından sonra)

Değerler tek yerde toplanır: `MapHudPalette` yeni adlarla genişletilir (`ShellPalette` ona bağlanır), ölçüler `ShellTypography` yanına eklenir. Yeni yönetici sınıf yok.

Sıra (16 Aralık'ta onaylandı):

1. Device Simulator ölçek doğrulaması (iPhone 13/15, 1080p Android).
2. Barlow: lisans satırı ve Türkçe/Almanca harf denemesi.
3. Ortak değerler (renk, yazı, boşluk, köşe, cam panel, düğme). **Tamamlandı (16 Aralık, commit `bfba440`):** `MapHudPalette` (yeni renkler), `UiScale`, `UiMetrics`, `UiType`, `UiFonts`, `UiFeel` (hareket süreleri), `UiShapes`, `UiGlass`, `UiButtons` + `UiButtonFace`, `UiSpinner`. Ekranlar bu değerlere kendi adımlarında geçer.
4. Üst kutular ve alt menü.
5. Şehir paneli (yukarıdaki görsel kararlarıyla).
6. Harita (yol ağı, seçili şehir halkası, gerçek teslimatlarda kamyon ikonu). **Tamamlandı (17 Aralık):** kutusuz adlar, üç durumlu şehir noktaları, iki halkalı seçim, sönük yol ağı, panel açıkken kayan kamera; Ulaşım düğmesi ve bağlantı yazısı gizli.
7. İşler, Filo, Şirket.
8. Tesis.

Her adım ayrı commit; her adımdan sonra 1920×1080, 932×430 ve 844×390'da önce/sonra görüntüsü alınır ve onay beklenir. Değişecek testler adımdan önce listelenir; hiçbiri onaysız değişmez.

Kontrol: Roslyn derlemesi, `python -I tools/check-unity-messages.py` (0 bulgu), ilgili EditMode testleri.

Gösterim kuralı (16 Aralık): onaya yalnızca gerçek oyun ekranlarının önce/sonra görüntüleri sunulur; katalog ya da örnek sayfa gösterilmez. Her görüntünün altına oyuncunun gözünden 2-3 cümleyle "ne değişti, neden daha iyi" yazılır.

Karar (16 Aralık, 5. adımda uygulandı): **panelin altından hiçbir harita yazısı okunmaz.** Cam %80'de kaldı; panelin kapladığı alandaki harita adları gizlenir.

### Bugünkü kırmızı testler (15 Aralık, tam EditMode koşusu: 1535 testten 4'ü)

| Test | Durum |
| --- | --- |
| `MapTopHudTests.ProtectedFiles_UnchangedAndNoFakeChrome` | Bilinen: yerel ProjectSettings değişikliği. |
| `MapTurkeyNetworkTests.Bake_IsDeterministicAndMatchesTheCommittedCatalog` | Bilinen: satır sonu (CRLF). |
| `Fb13CityCardAndIconTests.CityCard_ShowsNoCargoAndStaysTwoLines_844And1920_EnTrDe` | Kod değişikliği değil, ortam farkı: sonuç editördeki Game view boyutuna bağlı (aşağıda). 5. adımda yerini `CityCard_ShowsCargoAndWeightAndStaysTwoLines_844And1920_EnTrDe` aldı (kartta yük adı ve ağırlık var; ödül ve süre ayrı satırlarda). |
| `MapCountryLabelTests.Margin_KeepsSeparatedEuropeanNamesCenteredAndMeasuresRegionalCost` | Kararsız: bellek ölçümü koşu sırasına duyarlı (bir yeşil, bir kırmızı). Şimdilik dokunulmuyor. |

FB13 testinin nedeni (16 Aralık): test paneli 1920×1080 için kurar, ama yazı genişliği editördeki gerçek Game view ölçeğiyle ölçülür (`MapTextFit.Width`, `Text.pixelsPerUnit`). Almanca "12.840 LGC · 11Std 32Min" satırı en küçük yazıda bile sınırda: yaklaşık 363 birimlik yere, ölçeğe göre ya sığıyor ya da birkaç birim taşıyor (örneğin 0,62 ölçekte 372). Aynı kodla ölçek 0,5 / 0,8 / 1,083 iken kart 2 satır (yeşil); 0,398 (844×390) / 0,62 (Free Aspect, küçük pencere) / 1,0 (1920×1080) / 1,195 (2532×1170) / 2,0 (4K) iken süre alt satıra iniyor (kırmızı). Kod `ebc3328` ile aynı; yerelleştirme tablolarındaki yerel fark bu metinleri etkilemiyor. Yeni kartta ödül ve süre ayrı satırlarda olacağı için bu sınır durumu ortadan kalkar; yeni testler ölçüyü Game view'dan bağımsız kuracak.

## 12. "Akşam Seferi": resimlerin ve sahnelerin çizgisi (25 Aralık)

**Durum: 25 Aralık gecesi, sahibin verdiği karar yetkisiyle kabul edildi; sahip aynı gün onayladı.** Serin cam arayüzün çizgisidir; bu bölüm arayüzün arkasındaki dünyayı anlatır: paket resimleri, Tesis'in çevresi, sonra gelecek sahneler. Çıkış noktası oyunda zaten duran iki şeydir: şehir resimleri (`Assets/Game/Map/Resources/CityBanners`, ör. `53.jpg`) ve Tesis'in mavi saati (bölüm 7).

Tek cümle: **gün batmış, gökyüzü hâlâ sıcak, ışıklar yeni yanmış; bizim tırımız yola çıkıyor.**

| | Kural |
| --- | --- |
| **Işık** | Alacakaranlık. Gölge siyah değil lacivert; sıcaklık yalnız ufuktan, pencereden, fardan ve sokak lambasından gelir. Her resimde en az bir yanan ışık vardır ve çevresini gerçekten aydınlatır. Işık halesi küçüktür. |
| **Renk** | Gökyüzü ufukta turuncu, yukarıda mor ve lacivert. Yeşiller koyu ve sakin, gündüz yeşili yok. En doygun şey tırın kırmızısıdır; göz önce onu bulur. Arayüzün kehribarı resimde düğme gibi durmaz. |
| **Biçim** | Gerçek oranlar, yumuşak kenarlar. Ağacın dalı ve yaprak kümesi, çayın sırası, evin tahtası seçilir. Uzaklık havayla anlatılır: arkadaki her tepe daha soluk ve mavi, vadide sis. |
| **Doku** | Her yüzeyde fırça izi, ton geçişi ve biraz kir; düz tek renk yüzey yok. Fotoğraf da değil: ayrıntı uzaktan okunur, yakından boyadır. |
| **Tır** | Tek bir LogistiCore tırı var: kırmızı kabin, camgöbeği ince çizgi, beyaz dorsede lacivert ve camgöbeği iki eğik şerit; ızgara, far, güneşlik, ayna, basamak, tampon, dorse rayları. Gerçek bir markaya benzemez, üstünde yazı ya da plaka yoktur. |

**Yapılmayacaklar:** köşeli bulut, ağaç ve tepe; parlak gündüz yeşili; önü boş oyuncak araç; düz tek renk yüzey; fotoğraf ya da başka bir oyunun tarzı; resmin içinde yazı, logo, plaka; her yere parlama.

**Haritanın küçük resimleri:** tır aynı atölyede çizilir (`EveningTokens`); oyuna yalnız iki resim sayfası girer (`Resources/MapRoad`, birlikte yaklaşık 1,3 MB). **On yol olayı 26 Aralık'ta değişti (sahip onayladı):** artık Gemini ile üretilen boyalı küçük sahnelerdir (`gemini-prompt.md`), atölyenin çizimi yalnız örnek olarak tasarım klasörüne yazılır. Her sahne yolun üstünde durur (`MapEventSheet.Road`: tekerleğin, ayağın, kar yığınının altı); üç arabalık trafik ×1,25, kapalı yol ×1,12 çizilir ki diğerlerinin yanında küçük kalmasın. Hepsinin küçük bir hareketi vardır (`MapRoadEventFx`): kepçede toz ve titreme, kazada uyarı halkası, çamlara kar, girilmez tabelasında ışık, bomboş yolda akan ışık, siste süzülen araba, fırtınada şimşek, yağmur ve sarsılan bulut, zıplayan sürü, trafikte önden arkaya yanan fren ışıkları, konvoyda konfeti. Yeni resim gelirse bu yerler yeniden ölçülür. Bunlar ikon değil resimdir, Material Symbols kuralının dışındadır; düğme ve menü ikonları kurala uymaya devam eder.

**Günlük ödüllerin resimleri** (`DailyPictures`, tek sayfa, yaklaşık 1 MB; 25 Aralık akşamından beri Gemini ile üretilen boyalı resimler, `EveningPrizes` yalnız tasarım klasörüne örnek çizer): yedi günün LGC'si gözle büyür (bir deste, üç deste, koli, taşan koli, açık çanta, kayışlı palet, kapıları açık konteyner ve önünde üç külçe) ve her görev türünün kendi resmi vardır; şehir görevi o şehrin kendi resmini gösterir. Para banknot rengindedir (camgöbeği yeşili): sarı para Altın sanılır. Sıcak ışık yalnız alınmayı bekleyen ödülün arkasındadır, alınınca yarının ödülü serin ışıkta durur.

**Başarım rozetleri** (`AchievementPictures`, tek sayfa, yaklaşık 1 MB; aynı akşamdan beri boyalı, `EveningBadges` yalnız tasarım klasörüne örnek çizer): on ikisi aynı dalgalı kenarı ve lacivert mineyi paylaşır, yalnız metal değişir: dört bronz, dört gümüş, dört altın. Tır sayısı resimde de doğrudur (iki ve dört). Takvimdeki "30" ve depo tabelasındaki "5" resme oyunun yazı tipiyle eklenir, çünkü üretilen resimde yazı istenmez.

**Şirket ekranının resimleri** (`CompanyPictures`, üç sayfa, yaklaşık 1,8 MB PNG; 25 Aralık akşamından beri Gemini ile üretilen boyalı resimler, `EveningCompany` yalnız tasarım klasörüne örnek çizer): ekran şirketin kendi deposuyla açılır; akşamüstü, rampalarda şirketin tır sayısı kadar kırmızı tır (0-4), tabelada şirketin adı (ad oyunda yazılır, resimde boş pano vardır). Yazılar resmin karartılmış solunda durur; resmin üstündeki fazladan gökyüzü yalnız yüksek kartta görünür. Dört sayının yanında ikon yerine nesne durur: gümüş kupa, kürsü, iki tır, şoför kartı. Kehribar yalnız bekleyen günlük ödüldedir. Resim kırpılmaz: sağındaki boş duvar kesilince tabela, "Başarımlar" düğmesinin altında kalır.

**Filo ekranının resimleri** (`FleetPictures`, yedi JPG, yaklaşık 0,9 MB; 25 Aralık akşamından beri Gemini ile üretilen boyalı resimler, metinler `docs/design/aksam-seferi/gemini-prompt.md`; `EveningFleet` yalnız tasarım klasörüne örnek çizer): resim, varlığın o an ne yaptığını gösterir. Tır sevkiyattaysa yolda, aktifse ışıklı rampada, boştaysa farları kapalı avluda, hizmet dışıysa motor kapağı açık, yanında lamba, takım dolabı ve dubalarla durur; listedeki küçük resmi ötekilerden daha yakındır ki park halinden ayrılsın. Şoför kendi koltuğundan bakar (sevkiyatta yol, değilse depo), boştaki dorse ayakları üstündedir. Durum bilinmiyorsa park hali gösterilir, bir şey uydurulmaz. Önemli olan resmin sağındadır, yazılar karartılmış solda durur; listedeki küçük resim aynı dosyanın kırpılmış parçasıdır. Tır adı plaka gibi çizilir (açık zemin, mavi şerit), diğer adlar düz yazıdır. Yolun ne kadarının bittiği kartın altındaki ince çizgidedir ve sunucunun başlangıç ile varış zamanından gelir. Mağaza satırı, onay penceresi ve "Yeni tırın hazır" penceresi aynı resimleri kullanır.

**Tesis panelinin resimleri** (`FacilityPictures`, beş JPG, yaklaşık 0,26 MB; 28 Aralık, Gemini): ek rampa ve soğuk oda dik, işçi, forklift operatörü ve müdür yatay resimdir. Hepsi Şirket ekranındaki deponun aynısında geçer; çalışanlar arkadan ya da yandandır, yüz öne çıkmaz; turkuaz yelek ve kırmızı şapka şoförle aynıdır. Yazı resmin karartılmış yerinde durur.

**Mağaza sekmesi ve Kurucu rozeti** (`UiPictures`, iki PNG, yaklaşık 0,22 MB; 28 Aralık, Gemini): rozet Kurucu karşılamasında ve Şirket ekranında görünür, başarım rozetleriyle aynı altın kenarı taşır.

**Paket resimleri (25 Aralık öğleden sonra değişti):** sahip atölyede çizilenleri beğenmedi; üç paket resmi artık şehir banner'ları gibi Gemini ile üretilen boyalı resimdir (`docs/design/aksam-seferi/gemini-prompt.md`). Üçünde aynı kırmızı tır aynı yöne, yolun sağ şeridinde gider; ön tekerlekler resmin %82 yüksekliğindedir (`MapPackPictures.WheelLine`). Manzara paketin kendi şehirlerindendir: Rize'nin çay bahçeleri, Bodrum'un değirmenleri, Erciyes. "Rozet" etiketi Anadolu kartında sağ üsttedir, solda Erciyes'in tepesi vardır. Tırda gerçek marka işareti olmaz. Filo, Altın, Mağaza (`shop_truck`: tırını bekleyen şoför, `shop_driver`: şoför depoda) ve Şirket resimleri de, günlük ödül ve rozet resimleri de aynı akşam aynı yolla değişti; 26 Aralık'ta yol olayları da değişti; atölyenin çizimi olarak yalnız haritadaki tır kaldı.

**Nerede nasıl:** oyunda yalnız bitmiş resim görünen yerde (paketler) ayrıntıdan kaçınılmaz, çizim editörde yapılır (`Assets/Game/Editor/EveningStudio`), oyuna yalnız resim girer. Canlı sahnede (Tesis) önce akıcılık gelir: kamera dönmediği için ağaç, çalı ve çiçek aynı atölyede çizilmiş kesme resimlerdir, üçgen harcamaz.

**Yol anları, Yol durumu ve yol günlüğü (26 Aralık, sahip onayladı):** an kartı (`MapRoadMomentStrip`) sekme çubuğunun üstünde, kar kararının kartıyla aynı yerde ve aynı düzende durur: solda resim (`MapMomentSheet`; konvoyunki haritadaki resim, yol yardımı çağrılınca servis minibüsü), ortada başlık ve tek cümle, sağda iki düğme, altta kalan süre çizgisi. Para veren cevap sağda kehribar düğmedir; her düğmenin altında ne değişeceği yazar. Tırın üstündeki yuvarlak işaret (38 pt cam, camgöbeği kenar) kartı geri getirir, haritadaki adlar altından çekilir. "Yol durumu" kartı sağ üstte, "Sıradaki hedef" kartının karşısındadır; listesi haritanın sağ yanında açılır, harita görünür kalır. Bir bölgedeki hava haritada tek resimdir. Yol günlüğü ödül kartında güzergâhla aynı satırda, sağa yaslı küçük etiketlerdir; sığmayanlar "+2" gibi sayılır. Kartlar birbirini bekler, üst üste binmez.
