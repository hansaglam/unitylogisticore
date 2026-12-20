# Canlı Yollar ve Tesis Anları — tasarım

20 Aralık 2026. Durum: sahip onayladı (20 Aralık); kalan kararları sahip Claude'a bıraktı ("oyuncuya zevk verecek ve iş yaptıracak şekilde"). Bu belge iki yeni özelliği tarif eder; uygulama planı onaydan sonra ayrı yazılır.

## 1. Niyet ve neden

Sahibin hedefi: oyun **zevkli olsun, oyuncuyu sıkmasın**. Oyuncu her gün geri gelmek için bir sebep bulsun.

- **Canlı Yollar:** Türkiye haritasında yaşayan yollar. Bolu Dağı'nda kar, yolda kaza, ara sıra boş otoyol sürprizi. Olay oyuncunun tırını etkileyecekse oyuncu anlık karar verir: bekle mi, rotayı değiştir mi? Rakiplerde yollar hep aynı; burada her gün farklı bir dert ya da sürpriz var. Günlük görevlerle bağlanır.
- **Tesis Anları:** Tesise her girişte yapacak küçük bir şey. Devrilen palet, kapıda bekleyen tır, mola isteyen çalışan. Oyuncu dokunup çözerse küçük LGC/XP kazanır.

İleride (Avrupa açılınca) Canlı Yollar bütün Avrupa haritasında çalışacak; ilk etap Türkiye. Kapıkule gümrük kuyruğu gibi sınır olayları o zaman gelir.

## 2. Hedefler, hedef olmayanlar, istenmeyenler

**Hedefler**
- Haritada olaylar yer adıyla ve animasyonla görünür.
- Olay oyuncunun tırının önündeyse karar kartı çıkar; seçenekler ve değerleri sunucudan gelir.
- Arada iyi sürpriz olaylar da olur.
- Tesiste günde sınırlı sayıda küçük an çıkar; çözmek tatmin edici ve hızlıdır.
- İkisi de günlük görevlere bağlanır.
- Sistem yola/bölgeye bağlı veriyle çalışır, Türkiye'ye özel kodlanmaz.

**Hedef olmayanlar (bu sürümde yok)**
- Son teslim saati, gecikme cezası, sözleşmenin düşmesi.
- Sınır/gümrük olayları (yurt dışı kapalı).
- Elle yönetilen olay takvimi ve yönetim paneli (yaklaşım B, ileride eklenebilir).
- Altınla olay çözme/hızlandırma.

**İstenmeyenler (çalışsa bile başarısızlık sayılır)**
- Oyuncu yokken cezalandırılması ("yokken tırım kaza yaptı, sözleşmeyi kaybettim").
- Kararın angaryaya dönmesi: her teslimatta kart, sürekli bildirim.
- Tesisin olay işaretleriyle dolup taşması, ekranın kalabalıklaşması; yazıların ve görsellerin birbirini kapatması.
- İstemcinin olay ya da ödül üretmesi (hile açığı; "istemci niyet gönderir, backend karar verir" ilkesini bozar).

## 3. Kısıtlar

- Para, XP, olaylar ve ödüller yalnız backend'de hesaplanır; istemci yalnız gösterir. Finansal komutlar otomatik yeniden denenmez; tek idempotency anahtarı kullanılır.
- Backend'de zamanlayıcı/cron yoktur; mevcut yol olayları sunucu saatinden ve yol kimliğinden deterministik hesaplanır (ROUTE_CHOICE_CONTRACT §4). Yeni sistemler de aynı yöntemi kullanır.
- Sözleşme değişikliği önce `docs/api-contracts/` altında yazılır. Yalnız emulator; deploy, canlı ve migration sahibin onayıyla.
- Yalnız karayolu, yalnız Türkiye içi (v2.x ilk aşama kuralı).
- Görsel kimlik: serin cam; kehribar yalnız ödül tutarlarında ve birincil düğmede (`docs/design/ui-gorsel-cila/gorsel-kimlik.md`). 44 pt dokunma, safe area, çakışma yok, metin taşması yok. İkonlar yalnız Material Symbols Rounded.
- Oyuncuya görünen her metin en/tr/de tablolarında; oyun saati Türkiye (UTC+3), süreler geri sayım olarak.
- Performans: `Update` içinde alloc yok; harita animasyonları mobilde 60 fps bütçesini bozmaz (`docs/design/performans-butcesi.md`).

## 4. Bugün ne var

- **Yol olayları (backend, `road_events_v1/v2`):** `pass_closure` ve `snow` (yalnız dağ geçidi kenarları, yalnız kış), `accident` ve `road_works` (her kenar). Saatlik dilim + kenar kimliğinden sha256 ile hesaplanır, saklanmaz. Gecikme tır kenara girdiği anda belirlenir.
- **`getMyRoadEvents`:** etkin olaylar (`events`) ve oyuncunun teslimatlarının önündeki olaylar (`onMyRoutes`).
- **`rerouteDelivery`:** yolda rota değiştirme, teslimat başına en fazla 2.
- **Para:** gecikme parayı değiştirmez. Gider rotaya bağlıdır; hız primi seçilen rotadan türetilir (SETTLEMENT_CONTRACT).
- **İstemci:** `MapRoadEventLayer`, `MapRoadEventChip`, `ClientRouteChoice` olayları ve rota seçimini gösteriyor.
- **Yol verisi (`trGeoData.ts`):** kenarların görünen adı yok; yalnız kimlik (`e-81-14`), uçlar, km, yol sınıfı ve dağ geçidi bayrağı var. Örnek: `e-81-14` Düzce–Bolu otoyolu, dağ geçidi = Bolu Dağı.
- **Günlük görevler:** türler `delivery`, `city`, `build`, `staff`, `fleet`; ödüller LGC + XP.
- **Tesis anları:** hiçbir şey yok.

## 5. Yaklaşımlar

### Canlı Yollar
| Yol | Ne | Artı | Eksi |
|---|---|---|---|
| **A. Mevcut deterministik sistemi genişlet (seçilen)** | `road_events_v3`: yer adları, iyi sürpriz türü, karar kartı için sunucu karşılaştırması | Temel hazır, ek altyapı yok, hilesiz, Avrupa'ya veriyle genişler | Olaylar "rastgele ama adil"; elle yazılmış hikâye yok |
| B. Elle yönetilen olay takvimi | Ekip panelden olay girer, veritabanında saklanır | Hikâye, özel günler | Zamanlayıcı + panel gerekir (bugün yok), güvenlik HOLD, günlük bakım |

### Tesis Anları
| Yol | Ne | Artı | Eksi |
|---|---|---|---|
| **A. Sunucu saatten hesaplar (seçilen)** | Şirkete göre deterministik an programı + tesis durumu filtresi; okuma + "çöz" komutu | Hilesiz, ucuz, yol olaylarıyla aynı kalıp | Anlar oyuncu eylemine doğrudan bağlı değil (durum filtresi bunu büyük ölçüde telafi eder) |
| B. Anları istemci üretir, sunucu ödülü sayar | — | En hızlı | Saat oynatarak sınırsız an; ilkeyi bozar. Reddedildi |
| C. Anlar oyuncu eylemlerinden doğar | Teslimat/personel komutları an yazar | Oyuna daha bağlı hissettirir | Her komuta ek yazma, sistemler birbirine dolanır |

Sahip 20 Aralık'ta iki özellik için de A'yı onayladı. Sürüm: iki özellik de v2.0'a, tam olarak girer (§8).

## 6. Canlı Yollar — tasarım

### 6.1 Haritada olaylar
- Her etkin olay haritada kenarın ortasında ikon + kısa etiketle görünür: "Bolu Dağı · kar". Etiket yer adı yoksa uç şehirlerden kurulur: "Düzce – Bolu".
- **Animasyonlar** (tür başına, döngülü ve hafif): kar → düşen kar taneleri; yol kapalı → dönen/yanıp sönen uyarı ışığı; kaza → nabız gibi atan işaret; yol çalışması → yavaş dönen uyarı; iyi sürpriz → yolu boyunca akan ışık. Kamera uzaktayken animasyon küçülür ya da durur; ekranda olmayan olay çizilmez.
- Olaya dokununca küçük cam kart: yer, tür, "Bitişe 1 sa 20 dk", ek süre. Kart oyuncunun tırını etkiliyorsa hangi tırı etkilediğini de yazar.
- Bu aşama backend değişikliği gerektirmez **yalnız yer adları hariç**: yer adları için yol verisine görünen ad anahtarı eklenir (bkz. 6.4). İstemci yer adını anahtardan tablolardan okur.

### 6.2 Karar anları
Teslimatlar gerçek zamanda 30 sn – 30 dk sürer (`msPerDriveMinute` 800); bir dağ geçidi kenarı ~25 sn'de geçilir, kar gerçekte ~1 dk ekler. Bu yüzden asıl karar **oyuncu ekrandayken, rota seçerken** verilir; yoldaki karar yalnız uzun yolculuklarda çıkar.

**a) Rota seçerken (ana karar).** İşler panelindeki rota seçeneklerinde etkin olaylar yer adı ve ikonla görünür (`getMyContracts.routeOptions[].activeEventIds` zaten var):
  ```
  Ankara → İstanbul
  [ Otoyol ]      ❄ Bolu Dağı'nda kar · +1 dk · 4.800 LGC gider
  [ Devlet yolu ] olay yok · +3 dk · 4.100 LGC gider · hız primi yok
  [ Kısa yol ]    ✦ Yol bomboş · −1 dk                          ← iyi sürpriz
  ```
  Değerlerin hepsi sunucudan gelir. Seçim mevcut `startDelivery` rota kimliğiyle gönderilir.

**b) Yolda (yalnız uzun yolculuk).** Tırın önündeki, henüz girmediği bir kenarda yeni olay çıkarsa (`onMyRoutes`) ve tırın kenara girmesine en az **2 gerçek dakika** varsa haritada alttan cam şerit çıkar:
  ```
  ❄ Bolu Dağı'nda kar · 06 LX 001 3 dk sonra giriyor
  [ Devam et ]  Varış +1 dk          [ Rotayı değiştir ]  Varış +0 dk · gider +700 LGC
  ```
  Seçenek değerlerini sunucu verir: `getMyDeliveries` öğesindeki `upcomingEvent` ve mevcut `plan.rerouteOptions` (20 Aralık kararı; yeni callable yok, ROUTE_CHOICE_CONTRACT "İ10 eki"). Rota değiştir mevcut `rerouteDelivery`'yi kullanır (teslimat başına en fazla 2); Devam et komut göndermez.
- **Ceza yok:** geç varan tır o süre boyunca yeni iş alamaz; rota değiştiren uzun rotanın giderini öder. Sözleşme düşmez.
- **Oyuncu yoksa "devam et" sayılır;** dönünce teslimat satırında not: "Bolu'da kar yüzünden 1 dk geç vardı".
- Sıklık: aynı teslimat için en fazla bir şerit; kapatılan olay için bir daha sorulmaz. Kısa yolculuklarda şerit çıkmaz, yalnız haritadaki olay ikonu tırın rotasında vurgulanır.

### 6.3 İyi sürpriz olaylar
- Yeni tür (ad önerisi `clear_road`): seyrek; kenara giren tırın süresini kısaltır (eksi ek dakika, üst sınırlı, süre 0'ın altına inmez).
- Deterministik hesap aynı: `road_events_v3` eşik tablosuna eklenir. Tüm olayların yaklaşık %15–20'si iyi olsun (aday değer; ekonomi turu ayarlar).
- Para değişmez; yalnız süre.

### 6.4 Yer adları ve Avrupa'ya hazırlık
- Kenar ve düğüm verisine isteğe bağlı görünen ad anahtarı eklenir (ör. `place.tr.bolu_dagi`). Adlar en/tr/de tablolarında. Önce dağ geçitleri ve bilinen noktalar (Bolu Dağı, Sertavul, Zigana, Kop, İstanbul köprüleri); geri kalanı uç şehirlerden kurulur.
- Olay türleri, kenar uygunluğu ve olasılıklar politika tablosunda veridir; yeni ağ sürümü (Avrupa) yalnız veri ekler. Gelecekte sınır kapısı türü (`border_queue`) bu tabloya eklenir.

### 6.5 Günlük görev bağlantısı
- Yeni görev türü `road` (ör. "Olaylı bir yolu atlayan rotayla teslimat yap", "Yolda bir olayı rota değiştirerek atlat", "Kışın bir dağ geçidinden teslimat yap"). İlerlemeyi backend sayar (20 Aralık kararı): olaylı yolu atlatan rota **teslimat başlatılırken** (`startDelivery`), yolda olayı atlatan rota değiştirme `rerouteDelivery` sırasında, kış geçidi teslimatı `claimDeliveryReward` sırasında. Kış görevi yalnız kış günlerinde seçilir. Ayrıntı DAILY_QUESTS_CONTRACT "İ10 eki".

## 7. Tesis Anları — tasarım

### 7.1 Oyuncu ne görür
- Tesis sahnesinde olayın yerinde küçük işaret + animasyon:
  - **Devrilen palet** (yükü olan bir rampada): yerde yan yatmış palet, üstünde işaret.
  - **Kapıda bekleyen tır:** girişte duran tır, ara sıra korna efekti.
  - **Mola isteyen çalışan:** başının üstünde kahve ikonu.
- Aynı anda ekranda en fazla 2–3 an. Oyuncu yokken biriken anlar girişte en fazla bu sayıda bekler.

### 7.2 Çözme (karma, sahip onayı 20 Aralık)
- Çoğu an **tek dokunuşla** çözülür.
- **Devrilen palet** el hareketiyle: oyuncu paleti parmağıyla kaldırır, palet yerine oturur, küçük "tık" sesi. Hareket **affedici**: yarıya kadar sürüklemek yeter; tek dokunuş da çözer ve ödül aynıdır.
- Animasyon 1 saniyenin altında. Ödül her durumda uçarak üst bardaki paraya gider ("+150 LGC · +5 XP", kehribar tutar).
- Çözülmeyen an süresi dolunca sessizce kaybolur. Ceza yok.

### 7.3 Backend
- **An programı:** şirkete göre deterministik (`sha256(policy | companyId | bucket)`), yol olaylarıyla aynı yöntem; saklanmaz.
- **Durum filtresi:** sunucuda rampa başına yük durumu yok (tesisteki tır hareketi yalnız sunum). Bu yüzden anlar sunucunun bildiği tesis kapasitesine bakar, yeni rampa durumu eklenmez: palet anı teslim alınmış rampa + forklift operatörü varken, mola anı personel varken, kapıdaki tır anı her tesiste çıkar. Anlar dekoratiftir; oyuncunun gerçek tırlarına ya da teslimatlarına bağlanmaz.
- **Okuma:** şu an etkin anlar (kimlik, tür, yer/rampa, bitiş zamanı, ödül).
- **Komut "çöz":** `{momentId}` + idempotency key. Sunucu anın hâlâ etkin olduğunu, aynı anın daha önce ödenmediğini ve günlük sınırı denetler; LGC + XP yazar (ledger, ayrı reason).
- **Günlük sınır:** aday 6–8 ödüllü an/gün (Türkiye günü, günlük görevlerle aynı gün sınırı). Sınırdan sonra an çıkmaz.
- **Ödül:** küçük ve sabit aralık; ekonomi tablosunda ayarlanır. Altınla alınan hiçbir şey ödülü artırmaz.
- **Günlük görev:** yeni tür `facility` ("Tesiste 3 sorunu çöz").
- **Şirket Puanı:** anlar puan vermez (yalnız ödüllü LGC/XP).

## 8. Sürüm

Sahip kararı (20 Aralık): iki özellik **v2.0'a doğru ve tam olarak** girer; ardından v2.0'ın kalan işleri (teslimat ödülü alma, çevrimdışı kazanç, Mağaza alımı, giriş, canlıya geçiş) yapılır ve sürüm hazırlanır.

Yapım sırası (öneri; plan ayrıntılandırır): sözleşmeler → yer adları + `road_events_v3` (iyi sürpriz) → haritada animasyonlu olaylar → rota seçiminde olaylar → yoldaki karar şeridi → Tesis Anları backend → Tesis Anları sahnesi → `road`/`facility` görev türleri.

`getMyRoadEvents` ve yeni okumalar canlıda kapalıdır; canlıya geçişte sahiple birlikte açılır (CLAUDE.md kuralı). Avrupa ile: Avrupa yol verisi ve sınır kapısı olayları (`border_queue`).

## 9. Sahibin verdiği kararlar (20 Aralık)

- Ölçü: oyun zevkli olmalı, oyuncuyu sıkmamalı.
- Geç kalmanın sonucu yumuşak: sözleşme düşmez, oyuncu yokken ceza yok.
- İyi sürpriz olaylar olsun.
- Olaylar haritada animasyonlu gösterilsin.
- İlk etap Türkiye; sistem ileride bütün Avrupa haritasında çalışacak.
- Tesis anları karma çözülür: çoğu tek dokunuş, devrilen palet el hareketiyle.
- İki özellik için yaklaşım A.
- İki özellik v2.0'a tam girer; sonra kalan v2.0 işleri ve sürüm hazırlığı.
- Kalan kararlar Claude'a bırakıldı: oyuncuya zevk veren ve iş yaptıran yönde.

## 10. Claude'un kararları (sahip düzeltebilir)

- **Ana yol kararı rota seçerken verilir;** yolda karar şeridi yalnız tırın olaylı kenara girmesine ≥ 2 gerçek dakika varken çıkar. Neden: bugünkü tempoda (30 sn – 30 dk teslimat) yoldaki karar ya hiç görünmez ya da anlamsız olur; rota seçimi oyuncu ekrandayken gerçek bir seçim yaptırır. Teslimat süreleri uzatılmaz (tempo ve ekonomi değişmez).
- Haritadaki olaylar ve yeni okumalar canlıya geçişte sahiple birlikte açılır.

- **Karar kartındaki takas para cezası değil, süre ve giderdir.** Görüşmede "yalnız hız primi kaybedilsin" dedik; ama bugün hız primi gerçek varış süresine değil seçilen rotaya bağlı. Primi süreye bağlamak yeni bir ekonomi kuralı demek. Bunun yerine mevcut kurallardaki doğal takası kullanıyoruz: bekle = geç varış, rota değiştir = erken varış ama ek gider. Ceza yok; istenmeyenlerle uyumlu.
- İyi sürpriz oranı %15–20 (aday).
- Tesis anları günlük sınırı 6–8, ekranda en fazla 2–3.
- Yer adları önce dağ geçitleri ve bilinen noktalar; geri kalanı uç şehir adlarından.
- Anlar Şirket Puanı vermez.
- Tesis anlarının durum filtresi yeni sunucu durumu eklemeden tesis kapasitesine (rampa, forklift operatörü, personel) bakar; anlar dekoratiftir, oyuncunun gerçek tırlarına bağlanmaz.
- Yeni görev türleri `road` ve `facility`.

## 11. Uygulayıcıya kalanlar

- Callable/alan adları, politika sürüm adları (`road_events_v3`, an politikası), DTO şekli; önce sözleşme belgeleri.
- Animasyonların tekniği (sprite, shader, parçacık) ve mobil bütçe ölçümü.
- Karar kartının tam yerleşimi (844 / 932 / 1920 / iPad görüntüleriyle onaya gelir).
- Ödül ve olasılık sayıları (ekonomi turunda ayarlanır).
- Mevcut `getMyRoadEvents` okuma sıklığı ve karar şeridinin tetiklenme ayrıntısı.
- Yer adı anahtarlarının nerede tutulacağı (ağ hash'ine giren `roadNetwork` verisinin dışında tutmak, yeni ağ sürümünü gereksiz kılar).
