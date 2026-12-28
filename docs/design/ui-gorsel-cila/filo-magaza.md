# Filo ve Mağaza (v2.0) — tasarım notu

Durum (18 Aralık): **3. tur, istemci tamam (demo).** 1. tur görüntüleri `adim8/`, 2. tur `adim8/tur2/` (844×390), 3. tur `adim8/tur3/` (844, 932, 1920, iPad Pro 11; repoya girmez). Satın alma komutu henüz yok: onay penceresi kapanır, bir şey göndermez. Sunucu planı: `docs/backend/filo-magaza-sunucu-plani.md`. Kod 20 Aralık'ta commit edildi (push yok). Görsel kurallar `gorsel-kimlik.md` ("serin cam") içinden gelir.

## Kapsam A (sahibin kararı, 18 Aralık)

- v2.0'da **tek tır modeli** vardır. Mağaza üç şey satar: **tır + şoför**, **şoför**, **dorse**.
- Araç ve dorse çeşitliliği (hafif / çekici / ağır, soğutmalı dorse vb.) **v2.1'e** kalır.
- Para birimi LGC'dir. Yakıt ve bakım teslimat başına otomatik maliyettir; oyuncu bunları ayrıca yönetmez.

## v1 → v2

| v1'de | v2.0'da | Neden |
| --- | --- | --- |
| Kamyonlar / Şoförler / Dorseler sekmeleri | **Kalıyor:** Tırlar / Şoförler / Dorseler (28 Aralık: Dorseler yalnız dorsesi olana görünür) | Aynı üç varlık türü (`getMyFleetState` `kind`). |
| Üstte özet sayılar | **Kalıyor:** tır, şoför, boşta | Üçü de sunucunun listesinden sayılır (`kind`, `available`); yeni veri yok. |
| Büyük tır kartı | **Değişiyor:** sağda detay (tır resmi kuyusu, plaka, durum, şoför, dorse, rota, "Varışa 12 dk (19:48)", "Haritada göster") | Yatay ekranda liste ve detay yan yana sığar. Varış sunucunun `expectedArrivalAt` değerinden, Türkiye saatiyle. |
| Mağaza kartları, seviye kilidi, "Nakit yetersiz" | **Kalıyor, sadeleşiyor:** üç durum (alınabilir, LGC yetersiz, seviye kilidi) | Durumlar yalnız teklif verisinden (`eligible`, `ineligibilityCode`, `requiredLevel`). "Nakit" yerine "LGC". |
| Mağaza ayrı sekme | **Değişiyor:** Filo'nun içinden "Satın al" ile açılır; alt menüye sekme eklenmez | Alt menü beş yerde kalır. |
| Yakıt Al, yakıt göstergesi | **Yok** | Yakıt teslimat başına otomatik maliyet. |
| Kondisyon / Bakım, Geliştir | **Yok** | v2.0'da bakım yönetimi yok; sunucuda yükseltme yok. |
| Kirala | **Yok** | Sözleşmede kiralama yok. |
| Araç değeri / satış, Piyasa | **Yok** | Satış ve piyasa v2.0 dışında (COMMERCE: satış DEFERRED, piyasa rafta). |
| $ fiyat | **Yok** | Para birimi LGC. |
| Kapasite, hız, araç değeri | **Yazılmaz** | Sunucu göndermiyor; istemci uydurmaz. |

Bugünkü v2 Filo ekranında olup karar bekleyenler: kapalı "Sürücü ata" ve "Bakım" düğmeleri ve altındaki "canlı oyunla açılır" notu (rehber "dokununca bir şey yapmayan düğme gösterilmez" diyor), "Bakımda" durumu (sunucunun `out_of_service` değeri). Önerilerde bu düğmeler yok; kod silinmedi, karar soruldu.

## v2.1'e kalanlar

Araç ve dorse çeşitleri, soğutmalı dorse, tıra dorse/şoför atama ekranı (sunucuda atama yalnız teslimat içinde), tır resmi (bugün ikon), ödüllü reklamlı seçenekler.

## Satın alma kuralları

1. **Onay adımı.** "Satın al" doğrudan komut göndermez; ortada bir karar penceresi açılır: "Tır + şoför — 50.000 LGC. Satın alınsın mı?" (Vazgeç ikincil, Satın al ana düğme). Karar penceresi dışına dokununca kapanmaz.
2. **Tek niyet, tek anahtar.** Onaylanınca `ClientValue.NewIdempotencyKey()` ile bir anahtar üretilir; istek yalnız `{protocolVersion:1, idempotencyKey, payload:{offerId}}` taşır. Fiyat, seviye, şirket, UID gönderilmez.
3. **Asla otomatik yeniden deneme yok.** Ağ hatasında düğme "Gönderiliyor…" durumundan çıkar, pembe satır görünür. Oyuncu yeniden denerse **aynı anahtar** kullanılır (sunucu aynı sonucu döndürür, ikinci kez para düşmez); yeni teklif seçilince yeni anahtar.
4. **Alımdan sonra yeniden okuma.** Sonuçtaki `balance` tarihseldir; gösterilmez. Başarıdan sonra `getMyFleetState`, `getMyEconomyState` ve `getMyAcquisitionOffers` yeniden okunur; yeni tır listede sunucudan gelince görünür.
5. **Canlı komutlar kapalı (`LIVE_HOLD`).** Bu tur ve canlı geçişe kadar istemci satın alma komutu göndermez; ana düğme LIVE_HOLD yanıtında mevcut "canlı komutlar kapalı" satırını gösterir.
6. **İstemci hesap yapmaz.** Fiyat `price` (minor-unit dize) + `scale` ile biçimlenir (`MapJobsMoney.TryFormatWhole`). Alınabilirlik `eligible`, kilidin seviyesi `requiredLevel`'dır; bakiye ile fiyat istemcide karşılaştırılmaz.

## Bugünkü veri (koddan okundu)

- **Filo:** `MapFleetStore` ← `MapFleetStateRead` (`getMyFleetState`): `assetId, kind, catalogId, status, assignmentId, available`, tırda `plate`, şoförde `driverName`. Konum ve kapasite alanları istemcide opsiyonel; sunucu bugün göndermiyor. Görev durumu `MapFleetDuties` ile sunucu alanlarından okunur (bakımda / sevkiyatta / aktif / boşta). Rota ve varış `MapRoadDeliveryStore` (`getMyDeliveries`: kalkış, varış şehri, `truckId`, `expectedArrivalAt`).
- **Teklifler:** istemcide yalnız çağrı adı (`ClientCallableCatalog.GetMyAcquisitionOffers`) ve okuma türü (`ReadKind.AcquisitionOffers`) var; DTO, okuyucu veya store **yok**. `buyVehicle`, `hireDriver`, `acquireTrailer` yalnız komut listesinde; hiçbir yerden çağrılmıyor.
- **Sunucu:** teklif yayıncısı yok; gerçek bir oturumda mağaza bugün **boş** gelir. `lc_dev_commerce_v1` kataloğunda tır kalemleri (75/115/165 bin) ve şoför (5 bin) var, dorse kalemi yok. "Tır + şoför" tek teklif değildir: iki ayrı teklif ve iki ayrı komut.

## Kodlanması önerilen yol (onaydan sonra, bu turda yok)

1. `docs/api-contracts/COMMERCE_CONTRACT.md` istemci eki: hangi alanlar okunur, paket kararı.
2. `MapAcquisitionOffer` (salt okunur DTO) + `MapAcquisitionOffersRead` (diğer `*Read` sınıfları gibi, `ClientFunctionsReadInvoker`, sayfa en çok 20) + `MapShopStore`.
3. `MapShopPurchase`: `MapJobsAccept` kalıbı — tek `ClientCommandSession`, `ActiveIdempotencyKey`, `InFlight` iken ikinci dokunuş yok, sonuçta üç okumayı tazeleme, LIVE_HOLD ve hata kodlarını (`INSUFFICIENT_FUNDS`, `OFFER_EXPIRED`, `OFFER_CONSUMED`, `ACQUISITION_INELIGIBLE`) `errors.*` anahtarlarıyla gösterme.
4. Bu turdaki prototip `MapFleetPanel` sınıfı kaldırılır; düzen `MapFleetView` / `MapManagementPanel` içine taşınır; haritanın şehir ve deniz adları Filo panelinin altından da çekilir (bugün yalnız şehir paneli için).

## 18 Aralık kararları (sahip)

1. Mağaza düzeni **B** (satırlar).
2. Filo ve Mağaza **geniş paneli** kullanır; gezinme kuralına istisna (`gorsel-kimlik.md` Panel maddesi).
3. Kapalı "Sürücü ata" ve "Bakım" düğmeleri kaldırıldı (anahtarlar `FacilityStaffLayoutTests` kullandığı için tabloda kaldı).
4. `out_of_service`: "Hizmet dışı" / "Out of service" / "Außer Betrieb".
5. Tır + şoför sunucuda **tek komut** olacak: `buyTruckWithDriver` (önerilen ad).
6. Kilit metni "Seviye {0} gerekli". Seviye kilidi `ACQUISITION_LEVEL_REQUIRED`, başlangıç filosu hazır değil `STARTER_FLEET_PENDING` (önerilen adlar); istemci ikisini ve eski `ACQUISITION_INELIGIBLE`'ı tanır.
7. Türkçede her yerde **Tır / Şoför**; "Kamyon" ve "Sürücü" kalmadı. İngilizce ve Almanca değişmedi.
8. Dorse ikonu: Material Symbols adayları `adim8/tur2/dorse-ikon-adaylari.png`; seçilen **`rv_hookup`** (`UiIcons.Trailer`). `pallet` yalnız personel rolünde kalır.
9. Filo/Mağaza açıkken altta kalan harita adları gizlenir.

## 2. tur — istemcide olan

- `MapFleetView`: Tırlar / Şoförler / Dorseler sekmeleri, cam liste + detay, yükleniyor / hata / boş durumları, Mağaza sayfası (B), onay penceresi. Prototip `MapFleetPanel` silindi.
- `MapAcquisitionOffersRead` → `MapShopStore` (`getMyAcquisitionOffers`): Mağaza açılınca ve "Tekrar Dene" ile okunur; bilinmeyen alanlar yok sayılır. Fiyat, seviye ve alınabilirlik yalnız teklif verisinden gelir. Demo: `MapShopDemo`.
- Satır durumu: alınabilir (ana düğme) · LGC yetersiz · başlangıç filosu hazırlanıyor · şu an alınamaz (kapalı düğme ve neden) · seviye kilidi (kilit + "Seviye N gerekli").
- Demo Mağaza iki satırdır: tır + şoför (LGC yetersiz) ve şoför (alınabilir).
- Harita adları: `MapCommandShell.KeepNamesOut` şehir, deniz ve ülke adlarının bakış alanını Filo panelinin sol kenarında keser.

## 18 Aralık kararları, 2. tur (sahip)

1. Dorse ikonu `rv_hookup` (eklendi, lisans satırı `docs/assets-lisanslar.md`).
2. Filo testleri sekmeli düzene göre güncellendi (6 test).
3. Adlar onaylı: `buyTruckWithDriver`, `ACQUISITION_LEVEL_REQUIRED`, `STARTER_FLEET_PENDING`.
4. **v2.0'da dorse satılmaz.** Mağaza demosunda dorse satırı yok. Filo'daki Dorseler sekmesi dorsesi olmayana görünmez (28 Aralık, sahip; önceden boş sekme "Henüz dorsen yok" yazıyordu). Dorse kalemi **v2.1'de**, araç ve dorse çeşitliliğiyle birlikte gelir.
5. Şirket Puanı yalnız tırın payından eklenir; şoför işe alımdır, varlık değildir (sunucu planı).
6. Geniş paneldeki küçült ve kapat düğmeleri cam ikon düğmelerdir (30 pt cam kutu, 20 pt ikon, 44 pt dokunma alanı).
7. Sunucu sırası: hata kodları → `buyTruckWithDriver` → teklif üretici. Dorse adımı v2.1'e kaldı.

## 3. tur — istemcide değişen

- Filo camı büyük ekranda üst bar ve alt menüyle aynı nokta ölçeğini (`UiScale`) kullanır. Önceden yönetim panelinin eski dokunma ölçüsü 1920×1080 ve iPad'de 1 kalıyor, Filo paneli üst bara göre küçük çiziliyordu. Diğer modüller (İşler, Depolar, Yol) değişmedi.
- Liste, Mağaza satırları ve detay içeriği, içindeki yazılar kısaltılmadan önce tam genişliğe alınır. Önceden iPad'de tır adları yer varken "…" oluyordu.
