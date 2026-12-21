# CITY_UNLOCK_CONTRACT — merkez şehir ve şehir açma (v2.0)

Durum: **Ş1 PROPOSED (21 Aralık 2026); Ş2, Ş4, Ş5 IMPLEMENTED (emülatör), §12.** Kaynak: sahibin 21 Aralık kararı (madde 4) ve onaylı v2.0 planı (Ş1–Ş12). Ş2'de §2–§5'teki saf hesap (fiyat, halka, seviye kilidi, ücretsiz komşular) backend'de uygulandı; Ş4'te `unlockCity` ve `getMyCityState`, Ş5'te depo bonusunun merkeze bağlanması uygulandı; Ş3, Ş6, Ş7 sahibin §10'daki açık kararlarını bekler. Tek proje `demo-logisticore-local`; **production/deploy/migration BLOCK.** İstemcide komutlar `LIVE_HOLD` arkasındadır.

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
- Altınla açma yok (Altın gelince ayrı sürüm).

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
selectedAt, updatedAt: Timestamp          server zamanı
```

Açık şehirler = 8 başlangıç ∪ merkez ∪ ücretsiz komşular ∪ `unlockedCityIds`. Belge yoksa oyuncunun merkezi yoktur; açık şehirler yalnız 8 başlangıç şehridir. Belge `selectHeadquarters` (Ş3) ile oluşur; Ş3 sahibin §10 kararlarını beklediği için bugün yalnız testler bu belgeyi Ş3'ün yazacağı biçimde kurar. Bozuk belge `FAILED_PRECONDITION`; onarılmaz.

## 6a. selectHeadquarters (Ş3 — PROPOSED, sahip kararlarını bekler)

Zarf ve idempotency BACKEND-03 ile aynıdır (`{protocolVersion:1, idempotencyKey, payload}`). Payload `{cityId}`. Server doğrular: şehir katalogda, ekonomi hazır, `state/cities` yok. Tek transaction'da `state/cities` oluşur (merkez + 2 ücretsiz komşu) ve merkezde 2 rampalı tesis kurulur (eski tesisin akıbeti §10 karar 1). Sonuç: `{headquartersCityId, openedCityIds, freeNeighbourCityIds}`. Hata: `HEADQUARTERS_ALREADY_SELECTED`, `CITY_NOT_FOUND`.

## 6b. unlockCity (Ş4 — IMPLEMENTED, emülatör)

Gen 2 callable, `us-central1`, komut hız sınırlı. Zarf BACKEND-03: aynı `idempotencyKey` + aynı payload özgün sonucu (receipt) döndürür, farklı payload `IDEMPOTENCY_CONFLICT`. Payload yalnız `{cityId}`; `cityId` `tr-NN-ad` biçiminde değilse `INVALID_ARGUMENT`.

Server sırayla doğrular (ilk tutan hata döner, hiçbir şey yazılmaz):

| Sıra | Koşul | details.code | Callable code |
|---|---|---|---|
| 1 | Şirket/ekonomi hazır değil | `FAILED_PRECONDITION` | failed-precondition |
| 2 | Şehir katalogda yok | `CITY_NOT_FOUND` | failed-precondition |
| 3 | Başlangıç şehri (herkese açık, satın alınamaz) | `CITY_ALREADY_OPEN` | already-exists |
| 4 | Merkez seçilmemiş | `HEADQUARTERS_REQUIRED` | failed-precondition |
| 5 | Merkez, ücretsiz komşu ya da zaten açılmış | `CITY_ALREADY_OPEN` | already-exists |
| 6 | Seviye < halkanın şartı | `LEVEL_TOO_LOW` | failed-precondition |
| 7 | Bakiye < fiyat | `INSUFFICIENT_FUNDS` | failed-precondition |

Başarıda tek transaction: `planEconomyMutation` ile `-price` delta (XP 0), ledger reason **`city_unlock`**, kalıcı source `city_unlock_{cityId}` (claim + ledger; aynı şehir ikinci kez ödenemez), `state/cities.unlockedCityIds` sonuna şehir eklenir, receipt. Kısmi yazı yoktur. Şirket Puanı ve günlük görev ilerlemesi vermez. Sonuç:

```json
{"cityId":"tr-71-kirikkale","price":"620000","balance":"880000","currency":"LGC","scale":2,"operationId":"<sha256>","openCityCount":12}
```

Para decimal minor-unit string. İstemci bu komutu **asla otomatik yeniden denemez**; istemcide `LIVE_HOLD` arkasındadır, canlıda `LIVE_CLOSED_CALLABLES` içindedir.

## 7. getMyCityState (Ş4 — IMPLEMENTED, emülatör)

İstek yalnız `{"protocolVersion":1}`. Salt-okunur transaction; yazı yok. Şirket/ekonomi hazır değilse `{"hasCompany":bool,"economyReady":false}`. Hazırsa:

```json
{"hasCompany":true,"economyReady":true,"rulesVersion":"city_unlock_v1","headquartersCityId":null,"currency":"LGC","scale":2,
 "openCityCount":8,"cities":[
  {"cityId":"tr-01-adana","open":true,"start":true,"headquarters":false,"freeNeighbour":false,"ring":null,"price":null,"requiredLevel":null,"firstDeliveryBonus":null},
  {"cityId":"tr-02-adiyaman","open":false,"start":false,"headquarters":false,"freeNeighbour":false,"ring":2,"price":"1240000","requiredLevel":4,"firstDeliveryBonus":"310000"}
 ]}
```

- `cities` 81 il, id sırasıyla. Başlangıç şehirlerinde `ring/price/requiredLevel/firstDeliveryBonus` `null`; diğerlerinde merkez ya da açık olsalar da katalog değerleri gelir (görüntü için; ödenmez).
- `headquartersCityId: null` = merkez yok (Ş3 öncesi bütün oyuncular); açık şehirler 8 başlangıç şehridir.
- `firstDeliveryBonus` yalnız bilgidir; ödenip ödenmediği (`firstDeliveryBonusPaid`) Ş7 ile eklenir.
- Seviye/bakiye uygunluğu istemcide hesaplanmaz; panel `requiredLevel`'ı gösterir, karar `unlockCity`'dedir.

## 8. İş üretimi (Ş6 — PROPOSED)

Yeni teklifler yalnız oyuncunun açık şehirleri arasında üretilir: çıkış ve varış açık olmalı. Mesafe kademesinde açık varış yoksa davranış §10 karar 3'e bağlıdır.

## 9. İlk sevkiyat bonusu (Ş7 — PROPOSED)

- Şehir açıldıktan sonra (ücretsiz açılanlar dahil, §10 karar 2'ye bağlı), çıkışı ya da varışı o şehir olan **ilk tamamlanan teslimata bir kez**: açma fiyatının %25'i, **50 LGC'ye yuvarlanır** (tam ortada yukarı: 9.300 → 2.325 → 2.350).
- Ledger'da teslimattan ayrı satır: reason `city_first_delivery_bonus`, source `city_bonus_{cityId}` (şehir başına tek). Başlangıç şehirleri bonus almaz (açılmadılar).
- Etiket anahtarları üç dilde: tr "Yeni şehir bonusu: +{X} LGC · yalnız bu şehre ilk sevkiyatta", en "New city bonus: +{X} LGC · first delivery only", de "Neue-Stadt-Bonus: +{X} LGC · nur bei der ersten Lieferung".

## 10. Açık kararlar (sahip) — PENDING, önerilen varsayılanlarla

Bu kısımlar sahip cevaplayana kadar uygulanmaz.

1. **Eski Ankara tesisi.** Öneri: eski oyuncunun Ankara tesisi rampaları, soğuk odası ve çalışanlarıyla birlikte seçilen merkeze taşınır (kayıp yok; merkez Ankara ise yerinde kalır). Ücretsiz 2 rampalı yeni tesis ayrıca verilmez.
2. **Merkezin ilk sevkiyat bonusu.** Öneri: merkezin kendisi bonus almaz, ücretsiz komşular alır.
3. **Mesafe kademesinde açık varış yoksa.** Öneri: o kademe için en yakın açık şehre düşülür (teklif yine açık şehirler arasında kalır).
4. **Eski açık teklif ve teslimatlar.** Öneri: v2.0 öncesi açık teklif/teslimatlar dokunulmadan biter (şehir kapalı olsa da).

## 10a. Depo bonusu merkeze bağlanır (Ş5 — IMPLEMENTED, emülatör)

SETTLEMENT_CONTRACT "Gün 5" kuralı değişmez (`warehouse_bonus_v1`: %15, 2'nin üstündeki her rampa +%2, en çok 5 rampa; soğuk yükte soğuk oda yoksa %5, varsa %15 + rampa payı). Değişen yalnız tesisin şehri:

- `state/cities` varsa tesisin şehri **merkezdir**: bonus çıkışı merkez olan tekliflere uygulanır; rampa ve soğuk oda oyuncunun mevcut tesisinden sayılır.
- `state/cities` yoksa (Ş3 öncesi bütün oyuncular) davranış aynen sürer: tesisin şehri tesis kataloğunun `starterCityId`'sidir (Ankara).
- Tesis kurulmamışsa bonus yoktur (değişmedi).
- Pinlenen `warehouse.facilityCityId` teklif anındaki değerdir; kabul ve teslimat pinlenmiş değerle yeniden doğrulanır, sonradan seçilen merkez eski teklifi değiştirmez. Merkez bir başlangıç şehriyse pinlenen id eski biçimdedir (`ankara`), böylece merkezi Ankara olan oyuncunun teklifleri bugünküyle bayt bayt aynıdır; yol ağı teklifleri id'yi zaten kanonik biçime çevirir.
- Eski Ankara tesisinin yapılarının merkeze taşınıp taşınmayacağı §10 karar 1'dir; Ş5 yalnız "bonus merkezdeki tesisle hesaplanır" kuralını uygular.

## 11. Analytics (Ş12)

`hq_selected {city_id}`, `city_unlocked {city_id, ring, price_lgc, free}`. Para/kimlik içermez; gönderim `AnalyticsUpload.Enabled` ile kapalı kalır.

## 12. Durum

IMPLEMENTED (emülatör): §2–§5 saf hesap (Ş2, `cityUnlockModel.ts`), §6 şehir durumu okuma/doğrulama, §6b `unlockCity`, §7 `getMyCityState` (Ş4, `cities.ts`), §10a depo bonusunun merkeze bağlanması (Ş5). PROPOSED: §6a `selectHeadquarters` (Ş3), §8 (Ş6), §9 (Ş7), §11 (Ş12) — Ş3, Ş6, Ş7 sahibin §10 kararlarını bekler. Canlıda `unlockCity` ve `getMyCityState` `LIVE_CLOSED_CALLABLES` içindedir. Production/deploy BLOCK.
