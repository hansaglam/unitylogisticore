# CITY_UNLOCK_CONTRACT — merkez şehir ve şehir açma (v2.0)

Durum: **Ş2–Ş7 IMPLEMENTED (emülatör), §10 kararları verildi (21 Aralık 2026), §12.** Kaynak: sahibin 21 Aralık kararı (madde 4) ve onaylı v2.0 planı (Ş1–Ş12). Ş2'de §2–§5'teki saf hesap (fiyat, halka, seviye kilidi, ücretsiz komşular) backend'de uygulandı; Ş3–Ş7'de merkez seçimi, şehir açma, okuma, depo bonusu, iş üretimi ve ilk sevkiyat bonusu uygulandı (sahibin §10 kararlarıyla). Tek proje `demo-logisticore-local`; **production/deploy/migration BLOCK.** İstemcide komutlar `LIVE_HOLD` arkasındadır.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "şu şehri merkez seç" ve "şu şehri aç" der. Fiyat, halka, seviye şartı, ücretsiz komşular, bakiye ve bonus server'dadır. UID yalnız Auth context'inden gelir. İki komut da finansal/kalıcıdır: **istemci asla otomatik yeniden denemez.**

## 1. Veri kaynağı

- Şehirler: `data/geo/tr-cities.json` → `backend/functions/src/trGeoData.ts` (`TR_CITY_ROWS`, katalog `lc_tr_cities_v1`, 81 il). `populationTier` 1..4, `legacyId`.
- Yollar: `data/geo/tr-roads.json` → `TR_ROAD_ROWS` (`lc_tr_roads_v1`). Mesafe = `roadNetworkModel` en kısa yol (`shortest`, km, tam sayı; kavşaklar yol üstünde olabilir).
- Hesap kuralları sürümlüdür: `city_unlock_v1`. Her kural/sayı değişikliği yeni sürümdür; fiyatlar istemciye okumayla gider, istemci hesaplamaz.

## 2. Başlangıç şehirleri

`legacyId`'si olan 8 il herkese baştan açıktır: Adana, Ankara, Antalya, Bursa, Diyarbakır, İstanbul, İzmir, Trabzon (`tr-01-adana`, `tr-06-ankara`, `tr-07-antalya`, `tr-16-bursa`, `tr-21-diyarbakir`, `tr-34-istanbul`, `tr-35-izmir`, `tr-61-trabzon`). Kalan 73 il kapalıdır ve fiyatlıdır.

## 3. Fiyat ve halka (sabit)

Bir kapalı şehrin halkası, **en yakın başlangıç şehrine** en kısa karayolu mesafesidir (oyuncunun merkezinden bağımsız; fiyatlar herkes için aynıdır):

| Halka | Mesafe (km) | Birim | Seviye şartı | Şehir | Fiyat (LGC) |
|---|---|---|---|---|---|
| 1 | ≤ 150 | 2 | 2 | 19 | 6.200 – 9.300 |
| 2 | 151 – 300 | 4 | 4 | 39 | 12.400 – 15.500 |
| 3 | 301 – 450 | 6 | 6 | 13 | 18.600 – 21.700 |
| 4 | ≥ 451 | 8 | 8 | 2 (Ağrı 455 km, Iğdır 528 km) | 24.800 |

- `populationTier` 1 veya 2 olan şehre **+1 birim**. 1 birim = **3.100 LGC** (minor: 310000).
- `price = units × 3100 LGC`. 73 şehrin toplamı **942.400 LGC**.
- Sınır örnekleri: Balıkesir 151 km → 2. halka; Bartın 301 km → 3. halka.
- **Altınla açma (25 Aralık'ta değişti; önce "yok"tu):** her kilitli şehir **10 Altın** (`store_catalog_v1.cityGoldPrice`, [STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md) §1). Altınla açarken seviye şartı yoktur, ilk sevkiyat bonusu geçerlidir. LGC fiyatları ve seviye şartları aynen kalır; oyuncu ikisinden birini seçer.

## 4. Merkez şehir (HQ)

- Oyuncu ilk açılışta, rehberden önce, 81 ilden birini merkez seçer; v2.0'da **bir kez**, değiştirilemez. Eski oyuncular v2.0'a ilk girişte bir kez seçer.
- Merkez açık olur (başlangıç şehri değilse fiyatı alınmaz). Depo (2 rampa) merkezde kurulur; Ankara deposu verilmez. Depo bonusu (%15 + 2'nin üstündeki her rampaya %2, soğuk yük kuralı aynı) merkezden çıkan işlere uygulanır.

## 5. Ücretsiz komşular

Merkezden en kısa karayoluyla **en yakın 2 kapalı şehir** ücretsiz açılır; seviye şartı yoktur. "Kapalı" = başlangıç şehri değil ve merkez değil. Eşit mesafede küçük şehir id'si önce gelir. Merkez bir başlangıç şehriyse de kural aynıdır.

Örnekler (en kısa yol km): Ankara → Kırıkkale 76, Çankırı 132. İstanbul → Yalova 86, Kocaeli 113. Ağrı → Iğdır 142, Erzurum 177. Nevşehir → Aksaray 75, Kayseri 80 (Niğde de 80; `tr-38` < `tr-51`).

## 6. Saklama: şehir durumu (Ş3 yazar, Ş4 günceller)

`v2Companies/{companyId}/state/cities` — strict şema, her okumada yeniden doğrulanır:

```text
schemaVersion: 1, rulesVersion: "city_unlock_v1"
headquartersCityId: "tr-NN-ad"            katalogda
freeNeighbourCityIds: [2 id]              §5'ten yeniden hesaplanan değere birebir eşit olmalı
unlockedCityIds: [id, …]                  parayla açılanlar, açılış sırasıyla; tekrarsız, ≤73; başlangıç/merkez/ücretsiz komşu olamaz
adCities: [{cityId, paidMinor}]           isteğe bağlı (29 Aralık): reklamla yarı fiyata açılanlar ve ödenen tutar; her biri unlockedCityIds'te
selectedAt, updatedAt: Timestamp          server zamanı
```

Açık şehirler = 8 başlangıç ∪ merkez ∪ ücretsiz komşular ∪ `unlockedCityIds` ∪ **etkin satış paketlerinin açtığı şehirler** (25 Aralık; `state/store`, [STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md) §5b) ∪ **Altınla açılan şehirler** (`state/gold.openedCities`, aynı sözleşme §2). Paket ve Altın şehirleri `unlockedCityIds`'e yazılmaz, `state/cities` şeması değişmez; paket şehirleri tam iadede kendiliğinden kapanır. Paketle ya da Altınla açık bir şehir `unlockCity`'de `CITY_ALREADY_OPEN`'dır; iade yüzünden kilitlenirse LGC ya da Altınla yeniden açılabilir. Belge yoksa oyuncunun merkezi yoktur; açık şehirler yalnız 8 başlangıç şehridir. Belge yalnız `selectHeadquarters` (§6a) ile oluşur. Bozuk belge `FAILED_PRECONDITION`; onarılmaz.

Teklif üretimi §8'e bakar: açık şehir süzgeci yalnız merkezi olan oyuncuya uygulanır; merkezi olmayan oyuncunun teklifleri 81 ilin hepsini kullanabilir.

## 6a. selectHeadquarters (Ş3 — IMPLEMENTED, emülatör)

Gen 2 callable, komut hız sınırlı, zarf BACKEND-03 (`{protocolVersion:1, idempotencyKey, payload}`; aynı anahtar özgün sonucu döndürür). Payload yalnız `{cityId}` (`tr-NN-ad`, değilse `INVALID_ARGUMENT`). 81 ilin hepsi seçilebilir (başlangıç şehirleri dahil); para alınmaz. **Oyuncu başına bir kez**, geri alınmaz.

| Sıra | Koşul | details.code | Callable code |
|---|---|---|---|
| 1 | Şirket/ekonomi hazır değil | `FAILED_PRECONDITION` | failed-precondition |
| 2 | Şehir katalogda yok | `CITY_NOT_FOUND` | failed-precondition |
| 3 | `state/cities` zaten var | `HEADQUARTERS_ALREADY_SELECTED` | already-exists |

Başarıda tek transaction'da `state/cities` oluşur: merkez + §5'in 2 ücretsiz komşusu, `unlockedCityIds: []`. Sonuç:

```json
{"headquartersCityId":"tr-50-nevsehir","freeNeighbourCityIds":["tr-68-aksaray","tr-38-kayseri"],"openCityCount":11}
```

**Tesis merkeze taşınır (karar 1).** Şirketin tek tesisi vardır (`facility/state`: rampalar, soğuk oda, inşaat kuyruğu; çalışanlar `staff/state`, çevrimdışı kazanç `state/offlineEarnings`). Taşıma mantıksaldır: belgeler yerinde kalır, tesisin şehri `state/cities.headquartersCityId` olur. Rampalar, soğuk oda, çalışanlar, süren inşaat ve birikmiş çevrimdışı kazanç kayıpsız gelir; Ankara'da ayrı depo kalmaz (depo bonusu yalnız merkezden çıkan işlere, §10a). Tesis belgesindeki `facilityCityId` alanı yerleşim kataloğunun başlangıç şehridir (`ankara`) ve değişmez; oyuncunun gördüğü şehir `getMyFacilityState.facilityCityId`'dir: merkez varsa merkez (başlangıç şehriyse eski biçimde, ör. `ankara`), yoksa katalog şehri.

**Yeni oyuncu:** tesisi yoksa mevcut `provisionCompanyStarterFacility` (2 rampa) kurar; sıra önemli değildir, tesis her durumda merkezdedir. `selectHeadquarters` tesis kurmaz, tesis kurmak için merkez de gerekmez.

## 6b. unlockCity (Ş4 — IMPLEMENTED, emülatör)

Gen 2 callable, `us-central1`, komut hız sınırlı. Zarf BACKEND-03: aynı `idempotencyKey` + aynı payload özgün sonucu (receipt) döndürür, farklı payload `IDEMPOTENCY_CONFLICT`. Payload `{cityId}` ve isteğe bağlı `payWith` (`"lgc"` | `"gold"`; yoksa `lgc`, 25 Aralık eki). `cityId` `tr-NN-ad` biçiminde değilse ya da `payWith` başka bir değerse `INVALID_ARGUMENT`. Fiyat gönderilemez.

Server sırayla doğrular (ilk tutan hata döner, hiçbir şey yazılmaz):

| Sıra | Koşul | details.code | Callable code |
|---|---|---|---|
| 1 | Şirket/ekonomi hazır değil | `FAILED_PRECONDITION` | failed-precondition |
| 2 | Şehir katalogda yok | `CITY_NOT_FOUND` | failed-precondition |
| 3 | Başlangıç şehri (herkese açık, satın alınamaz) | `CITY_ALREADY_OPEN` | already-exists |
| 4 | Merkez seçilmemiş | `HEADQUARTERS_REQUIRED` | failed-precondition |
| 5 | Merkez, ücretsiz komşu ya da zaten açık (LGC, paket ya da Altınla) | `CITY_ALREADY_OPEN` | already-exists |
| 6 | Yalnız `lgc`: seviye < halkanın şartı | `LEVEL_TOO_LOW` | failed-precondition |
| 7 | `lgc`: bakiye < fiyat | `INSUFFICIENT_FUNDS` | failed-precondition |
| 8 | `gold`: Altın < 10 | `INSUFFICIENT_GOLD` | failed-precondition |

Başarıda tek transaction: `planEconomyMutation` ile `-price` delta (XP 0), ledger reason **`city_unlock`**, kalıcı source `city_unlock_{cityId}` (claim + ledger; aynı şehir ikinci kez ödenemez), `state/cities.unlockedCityIds` sonuna şehir eklenir, receipt. Kısmi yazı yoktur. Şirket Puanı ve günlük görev ilerlemesi vermez. Sonuç:

```json
{"cityId":"tr-71-kirikkale","price":"620000","balance":"880000","currency":"LGC","scale":2,"operationId":"<sha256>","openCityCount":12}
```

**Altınla açma (25 Aralık 2026):** tek transaction'da Altın defterine `gold_city_unlock` satırı (−10), `state/gold.openedCities` sonuna `{cityId, paidGold}` ve receipt yazılır. LGC cüzdanına, LGC defterine ve `state/cities`'e yazılmaz. Sonuç:

```json
{"cityId":"tr-04-agri","payWith":"gold","goldPrice":10,"goldBalance":40,"operationId":"<sha256>","openCityCount":12}
```

LGC ile açmanın sonucu hiç değişmez. Altın, tam sayıdır.

**Reklamla yarı fiyat (29 Aralık 2026):** payload `{cityId, adRewardId}` (`payWith` ile birlikte gönderilemez). Seviye şartı ve sıra aynıdır; bakiye yarı fiyata bakar, defterin reason'ı ve kaynağı değişmez, sonuçta `price` ödenen tutardır ve `listPrice` eklenir. Ayrıntı ve hata kodları: [AD_REWARD_CONTRACT](AD_REWARD_CONTRACT.md) §6.

Para decimal minor-unit string. İstemci bu komutu **asla otomatik yeniden denemez**; istemcide `LIVE_HOLD` arkasındadır, canlıda `LIVE_CLOSED_CALLABLES` içindedir.

## 7. getMyCityState (Ş4 — IMPLEMENTED, emülatör)

İstek yalnız `{"protocolVersion":1}`. Salt-okunur transaction; yazı yok. Şirket/ekonomi hazır değilse `{"hasCompany":bool,"economyReady":false}`. Hazırsa:

```json
{"hasCompany":true,"economyReady":true,"rulesVersion":"city_unlock_v1","headquartersCityId":null,"currency":"LGC","scale":2,
 "openCityCount":8,"cities":[
  {"cityId":"tr-01-adana","open":true,"start":true,"headquarters":false,"freeNeighbour":false,"ring":null,"price":null,"requiredLevel":null,"firstDeliveryBonus":null,"firstDeliveryBonusPaid":null},
  {"cityId":"tr-02-adiyaman","open":false,"start":false,"headquarters":false,"freeNeighbour":false,"ring":2,"price":"1240000","requiredLevel":4,"firstDeliveryBonus":"310000","firstDeliveryBonusPaid":false}
 ]}
```

- **`cityGoldPrice` (25 Aralık, additive):** sonucun tepesinde tek alan, `"cityGoldPrice":10`: her kilitli şehrin Altın fiyatı. Şehir satırlarına alan eklenmez. Kilitli şehir panelinde iki fiyat yan yana gösterilir; istemcide sabit yoktur. Altın bakiyesi `getMyEconomyState.gold`'dadır.
- **`adPrice` (29 Aralık, additive):** her şehir satırında, reklam izleyince ödenecek yarı fiyat (minor-unit string; `price` `null` ise `null`). İstemci yarı fiyatı hesaplamaz; alan yoksa ya da tam fiyattan küçük değilse reklam düğmesi gösterilmez.
- `cities` 81 il, id sırasıyla. Başlangıç şehirlerinde `ring/price/requiredLevel/firstDeliveryBonus` `null`; diğerlerinde merkez ya da açık olsalar da katalog değerleri gelir (görüntü için; ödenmez).
- `headquartersCityId: null` = merkez yok (merkez seçmemiş oyuncular); açık şehirler 8 başlangıç şehridir.
- **Merkez önizlemesi (akış bulgusu 7, 21 Aralık):** `headquartersCityId: null` iken sonuçta `headquartersOptions` da gelir: 81 il, id sırasıyla, her biri `{"cityId":"tr-NN-ad","freeNeighbourCityIds":["tr-…","tr-…"]}`. Liste `selectHeadquarters`'ın kullandığı aynı §5 hesabıyla (`cityUnlockModel.freeNeighbourCityIds`) üretilir; o şehir seçilirse komutun döndürdüğü `freeNeighbourCityIds` ile birebir aynıdır (sıra dahil). Merkez seçildikten sonra alan **hiç gelmez** (`null` değil, yok). İstemci merkez ekranında seçilen şehrin iki ücretsiz komşusunu onaydan önce bu alandan gösterir, kendisi hesaplamaz.

```json
"headquartersOptions":[{"cityId":"tr-01-adana","freeNeighbourCityIds":["tr-33-mersin","tr-80-osmaniye"]}, …]
```
- `firstDeliveryBonus` kataloğun tutarıdır; `firstDeliveryBonusPaid` (bool) o şehrin bonusu ödendiyse `true`, başlangıç şehirlerinde ve merkezde `null` (hiç ödenmez). Ş7 ile eklendi.
- **Öne çıkan yükler (24 Aralık, şehir karakteri; IMPLEMENTED, emülatör):** `cities`'teki 81 satırın hepsinde `typicalCargoIds` da gelir: tam iki yük kimliği, önce kuru sonra soğuk. O şehirden çıkan işlerde en sık çekilen yüklerdir (CONTRACT_CONTRACT "Şehir karakteri eki"; değerler yeni havuzların kataloğundaki `cityCargo` ile aynıdır). Merkez seçilmeden önce de, kilitli şehirde de gelir. Yalnız bilgi içindir: fiyat, seviye ve bonus değişmez.

```json
{"cityId":"tr-20-denizli", …, "typicalCargoIds":["lc_cargo_textiles_v1","lc_cargo_fresh_produce_v1"]}
```
- Seviye/bakiye uygunluğu istemcide hesaplanmaz; panel `requiredLevel`'ı gösterir, karar `unlockCity`'dedir.

**İstemci okuyucusu (Ş8, 21 Aralık; Ş9 birleştirmesinde backend'in uyguladığı biçime eşitlendi):**

- `price` ve `firstDeliveryBonus` minor-unit decimal string'dir; `currency`/`scale` üst düzeydedir. `ring` doluysa `price` ve `requiredLevel` (≥ 1) de doludur; üçü birlikte `null` olur.
- Merkez seçilmişse `headquartersCityId` listede `open: true` olarak bulunur; bir `cityId` listede bir kez geçer.
- `firstDeliveryBonusPaid` bool ya da `null`'dır (`null` = bu şehirde bonus hiç ödenmez); istemci `null`'ı "ödenmedi" değil "bonus yok" okur ve bonus etiketini göstermez.
- `{"hasCompany":…,"economyReady":false}` yanıtı okunamadı sayılmaz: istemci "henüz hazır değil" durumuna geçer ve yavaş yeniden okumayla (10 sn) tekrar dener.
- `headquartersOptions` yalnız `headquartersCityId: null` iken okunur; varsa 81 ili birer kez içermeli ve her satırda 2 farklı, katalogdaki, başlangıç şehri ve o satırın şehri olmayan id bulunmalıdır, değilse okunamadı sayılır.
- `typicalCargoIds` isteğe bağlı okunur: alan yoksa, iki kimlik taşımıyorsa ya da istemcinin adını bilmediği bir yük varsa o şehrin "öne çıkan" satırı gösterilmez ve yanıtın geri kalanı geçerli kalır. İstemcide şehir–yük tablosu yoktur. Gösterildiği yerler: şehir paneli (açık ve kilitli şehir) ve merkez seçme ekranı.
- İstemci bilinmeyen alanları (`start`, `headquarters`, `openCityCount`, `operationId`) yok sayar; kurallara uymayan yanıtı (eksik `cities`, geçersiz para, tekrarlanan şehir) okunamadı sayar, tahmin etmez.
- Komut sonuçları §6a/§6b'deki gibidir: `selectHeadquarters` → `{headquartersCityId, freeNeighbourCityIds, openCityCount}`, `unlockCity` → `{cityId, price, balance, currency, scale, operationId, openCityCount}`. İstemci bir komuttan sonra durumu kendisi değiştirmez; `getMyCityState`'i ve ekonomiyi (üst bar bakiyesi) yeniden okur.

## 8. İş üretimi (Ş6 — IMPLEMENTED, emülatör)

Yalnız yol ağı kataloglarında (`roadNetwork`; lc_dev_contract_v2 ve sonrası) ve yalnız merkezi olan oyuncuda. Merkezi olmayan oyuncunun teklifleri bugünküyle aynıdır (Ş9 ilk açılışta merkez seçtirir).

- Teklif üretilirken açık şehirler (§6) terms'e pinlenir: `cityAccess: {rulesVersion:"city_unlock_v1", openCityIds:[…]}` (id sırasıyla, tekrarsız). Kabul bu pinle aynı terms'i yeniden üretir; teklif ile kabul arasında açılan şehir teklifi değiştirmez.
- Çıkış ve varış açık şehirlerdendir. Şablonun çıkışı `any` ise bütün açık şehirler, belirli ve açık ise o şehir, belirli ve kapalı ise ona en kısa yolla en yakın açık şehir (eşitlikte küçük id).
- **Kademe yedeği (karar 3):** şablonun `minKm–maxKm` bandında açık varış yoksa her çıkış için en yakın açık şehir (en kısa yol km, eşitlikte küçük id) aday olur. Rota seçimi kataloglarında (İ3) aday yine en az `minRouteOptions` seçenek ister; tutmayan sıradaki en yakın açık şehre geçer. Ağırlık ve seçim mevcut `pickRoute` kuralıyla aynıdır. Ödül km'ye göre olduğundan yedek iş kısa ve düşük ücretlidir.
- **Eski teklifler (karar 4):** `cityAccess` taşımayan teklif ve teslimatlar bugünkü kurallarla, şehir kapalı olsa da biter.

### 8a. Teklifler merkezden çıkar ve yeni şehre iş gelir (22 Aralık sahip kararı, seçenek B)

Açık şehir kuralı değişmez (8 başlangıç ∪ merkez ∪ ücretsiz komşular ∪ parayla açılanlar). Merkezi olan oyuncunun **yeni** teklifleri `cityAccess` sürüm 2 ile üretilir:

```json
"cityAccess":{"rulesVersion":"city_unlock_v2","openCityIds":["tr-01-adana","…"],"headquartersCityId":"tr-01-adana","bonusCityIds":["tr-33-mersin","tr-80-osmaniye"]}
```

- **Merkez slotları:** katalogda çıkışı belirli bir şehir olan şablonlar (`lc_dev_contract_v9`'da `…_ankara_v9` adlı slot 0, 1, 2) merkezden çıkar; katalogdaki şehir (Ankara) yok sayılır. Depo bonusu bu işlere uygulanır (§10a). Çıkışı `any` olan şablonlar (slot 3, 4) çeşitlilik içindir ve bütün açık şehirler arasından çekilir (§8). Bölüşüm: **5 tekliften 3'ü merkezden, 2'si açık şehirler arasında.** Tır sayısıyla büyüyen havuzda (`lc_dev_contract_v11`, 25 Aralık; CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki") ilk 5 slot aynıdır; ek merkez slotları 5, 7 ve 9'dur (7 işte 4, 9 işte 5, 11 işte 6 iş merkezden). Güvence yine ilk iki merkez slotundadır ve o rotalar listede ikinci kez çıkmaz. Varış her zaman açık bir şehirdir; bant ve kademe yedeği §8 ile aynıdır.
- **Yeni şehir güvencesi:** ilk sevkiyat bonusu henüz alınmamış her ücretsiz komşu ve parayla açılmış şehir "bekleyen" şehirdir (sıra: ücretsiz komşular kayıtlı sırayla, sonra `unlockedCityIds` açılış sırasıyla, sonra Altınla açılanlar açılış sırasıyla, sonra etkin satış paketlerinin şehirleri katalog sırasıyla; bonusu ödenen çıkar, §9). Her yeni havuzda bekleyen şehirlerin ilk ikisi `bonusCityIds`'e girer; **ilk merkez slotu birinciye, ikinci merkez slotu ikinciye** gider: çıkış merkez, varış o şehir, km bandı uygulanmaz (ücret km'ye göredir). İkiden çok bekleyen şehir varsa pencere epoch ile döner: başlangıç `2·epoch mod n`, sonra bir sonraki (ardışık havuzlar ikişer kayar) (n bekleyen şehir için her şehir en geç ⌈n/2⌉ havuzda bir gelir; n ≤ 2 iken her havuzda). Merkezden o şehre kabul edilir rota yoksa (rota seçimi kataloglarında `minRouteOptions`), varışa en yakın açık şehirden başlayan ilk kabul edilen çift kullanılır; hiçbiri yoksa slot normal kuralına döner.
- Pin teklif anındadır: kabul aynı pinle aynı terms'i üretir; sonradan alınan bonus ya da açılan şehir verilmiş teklifi değiştirmez. `city_unlock_v1` pinli eski teklifler eski kuralla (katalog çıkışı) biter (karar 4).
- `bonusCityIds` 0–2 farklı id, her biri açık, merkez ve başlangıç şehri değil; `headquartersCityId` açık listede. `city_unlock_v3` pini aynı şekildedir. Şekle uymayan pin `FAILED_PRECONDITION`.
- **Merkezden gidilemeyen güvence şehri (`city_unlock_v3`, 22 Aralık sahip kararı):** merkezden o şehre kabul edilir rota yoksa (ör. sürüş süresi katalogdaki en kısa teslimat süresinin altında: Burdur–Isparta 24 dk, İzmir–Manisa 32 dk, Kocaeli–Sakarya 36 dk; sınır 30 sn = 37,5 sürüş dakikası) o şehrin işi merkez slotunu almaz: merkez slotu normal merkez işi olur (bant ve kademe yedeği §8), güvence işi sıradaki **çeşitlilik slotuna** (`any`, slot 3, sonra 4) geçer. O slotta çıkış önce merkez denenir, kabul edilmezse varışa en yakın açık şehir; km bandı uygulanmaz. Hiçbir çıkış kabul edilmezse çeşitlilik slotu normal kuralına döner. Böylece merkezden her zaman 3 iş çıkar ve güvence tutar. Merkezden gidilebilen güvence şehirleri v2 ile aynıdır (81 merkezin 76'sında havuz değişmez). Yeni havuzlar `city_unlock_v3` ile pinlenir; `city_unlock_v2` pinli teklifler v2 kuralıyla (güvence merkez slotunda, gerekirse başka çıkıştan) biter (karar 4).

## 9. İlk sevkiyat bonusu (Ş7 — IMPLEMENTED, emülatör)

- `claimDeliveryReward` sırasında, teslimatın sözleşmesi `cityAccess` taşıyorsa (karar 4: eski teslimatlar bonus almaz), **yalnız varış şehri** için (sahip kararı a, 21 Aralık: yeni açılan şehir teslimatın çıkışıysa bonus yoktur): şehir `state/cities`'te ücretsiz komşu, LGC ile, Altınla ya da etkin satış paketiyle açık **ve** teklif anında açıksa (pinli `openCityIds`), bonus bir kez ödenir. Teslimat başına en çok bir bonus. Merkez ve başlangıç şehirleri almaz (karar 2); ücretsiz komşular kendi fiyatlarının %25'ini alır.
- Tutar: açma fiyatının %25'i, **50 LGC'ye yuvarlanır** (tam ortada yukarı: 9.300 → 2.325 → 2.350), `cityUnlockModel.firstDeliveryBonusMinor`.
- Ledger'da teslimattan ayrı satır: reason `city_first_delivery_bonus`, kalıcı source `city_bonus_{cityId}` (şehir başına tek; claim + ledger). XP vermez, günlük görev ilerletmez; Şirket Puanı'nın teslimat anı net değeri bonus dahil bakiyeyle hesaplanır.
- Sonuçta isteğe bağlı alan (yalnız ödeme olduysa; biçim dizi olarak kalır, en çok bir öğe): `"cityBonuses":[{"cityId":"tr-40-kirsehir","bonus":"310000","operationId":"<sha256>"}]`; `balance` bonus dahildir.
- Etiket anahtarları üç dilde: tr "Yeni şehir bonusu: +{X} LGC · yalnız bu şehre ilk sevkiyatta", en "New city bonus: +{X} LGC · first delivery only", de "Neue-Stadt-Bonus: +{X} LGC · nur bei der ersten Lieferung".

### 9a. Şehri tanıdın (2 Ocak 2027, sahip; telefon notları planı 2.3)

- Şirketin bir şehre yaptığı **ilk teslimat** +15 XP verir (`city_visit_v1`, `cities.CITY_VISIT_V1`). Yalnız varış şehri sayılır, yalnız bir kez; merkez şehri sayılmaz. Başlangıç şehirleri de sayılır. Merkez seçilmeden yapılan teslimat saymaz.
- Ledger'da ayrı satır: reason `city_first_visit`, kalıcı source `city_first_visit_{cityId}` (claim + ledger), `delta` 0. LGC ve Altın vermez. Seviye bu XP'yle atlayabilir; Şirket Puanı o seviyeyle hesaplanır.
- Sonuçta isteğe bağlı alan (yalnız ilk seferinde): `"cityVisit":{"cityId":"tr-40-kirsehir","xp":15}`. `xp` ve `level` bu XP dahil son değerlerdir; `xpGained` yalnız teslimatın kendi XP'sidir.
- XP üst sınırına ulaşmış şirkette teslimat yine ödenir, `cityVisit` gelmez.
- Bu kuraldan önce gidilmiş şehirler de sonraki ilk teslimatta bir kez sayılır (eski ziyaretler tutulmuyordu).

## 10. Sahip kararları — DECIDED (21 Aralık 2026, önerilerin hepsi onaylandı)

1. **Eski tesis:** rampaları, soğuk odası ve çalışanlarıyla seçilen merkeze taşınır; Ankara'da depo kalmaz (§6a).
2. **Merkezin ilk sevkiyat bonusu:** merkez almaz; iki ücretsiz komşu kendi fiyatlarının %25'ini alır (§9).
3. **Açık varışı olmayan kademe:** iş en yakın açık şehre gider (§8).
4. **Eski açık teklif ve teslimatlar:** dokunulmadan biter; yeni kurallar yalnız yeni tekliflere uygulanır (§8, §9).

## 10a. Depo bonusu merkeze bağlanır (Ş5 — IMPLEMENTED, emülatör)

SETTLEMENT_CONTRACT "Gün 5" kuralı değişmez (`warehouse_bonus_v1`: %15, 2'nin üstündeki her rampa +%2, en çok 5 rampa; soğuk yükte soğuk oda yoksa %5, varsa %15 + rampa payı). Değişen yalnız tesisin şehri:

- `state/cities` varsa tesisin şehri **merkezdir**: bonus çıkışı merkez olan tekliflere uygulanır; rampa ve soğuk oda oyuncunun mevcut tesisinden sayılır.
- `state/cities` yoksa (merkez seçmemiş oyuncular) davranış aynen sürer: tesisin şehri tesis kataloğunun `starterCityId`'sidir (Ankara).
- Tesis kurulmamışsa bonus yoktur (değişmedi).
- Pinlenen `warehouse.facilityCityId` teklif anındaki değerdir; kabul ve teslimat pinlenmiş değerle yeniden doğrulanır, sonradan seçilen merkez eski teklifi değiştirmez. Merkez bir başlangıç şehriyse pinlenen id eski biçimdedir (`ankara`), böylece merkezi Ankara olan oyuncunun teklifleri bugünküyle bayt bayt aynıdır; yol ağı teklifleri id'yi zaten kanonik biçime çevirir.
- Tesisin yapıları ve çalışanları merkeze taşınır (§10 karar 1, §6a).

## 11. Analytics (Ş12)

`hq_selected {city_id}`, `city_unlocked {city_id, ring, price_minor, free}` (IMPLEMENTED istemcide, Ş12). Fiyat analitik kuralı gereği backend'in minor-unit tutarıdır (`price_lgc` yerine `price_minor`, docs/design/analytics-olaylari.md). Altınla açılışta `price_minor` 0 gider ve `pay_with: "gold"` eklenir (LGC'de `"lgc"`; 25 Aralık eki, istemciyle birlikte uygulanacak). Kimlik içermez. Olaylar istemcide kaydedilir; Firebase'e gönderim 10 Aralık kararıyla yalnız oturum olaylarıdır ve `AnalyticsUpload.Enabled` kapalı kalır.

## 12. Durum

IMPLEMENTED (emülatör): §2–§5 saf hesap (Ş2), §6a `selectHeadquarters` (Ş3), §6 şehir durumu, §6b `unlockCity`, §7 `getMyCityState` (Ş4; merkez önizlemesi `headquartersOptions`, akış bulgusu 7), §10a depo bonusu merkezde (Ş5), §8 teklifler açık şehirler arasında (Ş6), §9 ilk sevkiyat bonusu (Ş7). §11 (Ş12) istemcide IMPLEMENTED. İstemci ekranları: Ş9 merkez seçimi (`MapHeadquartersPanel`, ilk açılışta) ve Ş10 kilitli şehir (haritada soluk nokta, şehir panelinde "Kilitli · N. seviye", "Aç · fiyat", onay ve kutlama: `MapCityUnlockDialog`); fiyat, seviye ve bonus yalnız §7 okumasından gelir, açılıştan sonra şehir durumu ve bakiye yeniden okunur. §10 kararları verildi. Canlıda `selectHeadquarters`, `unlockCity` ve `getMyCityState` `LIVE_CLOSED_CALLABLES` içindedir; istemcide `LIVE_HOLD` (sahip kararı 22 Aralık (a): istemci `selectHeadquarters`'ı yalnız doğrulanmış yerel emülatör bağlantısında gönderir; backend değişmedi). Altınla açma, `cityGoldPrice` ve satış paketi şehirleri (25 Aralık) sunucuda IMPLEMENTED (emülatör); istemci ekranı satış planının 3–4. adımında. Production/deploy BLOCK.
