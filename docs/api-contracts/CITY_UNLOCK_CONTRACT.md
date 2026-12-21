# CITY_UNLOCK_CONTRACT — merkez şehir ve şehir açma (v2.0)

Durum: **PROPOSED (21 Aralık 2026, Ş1).** Kaynak: sahibin 21 Aralık kararı (madde 4) ve onaylı v2.0 planı (Ş1–Ş12). Ş2'de §2–§5'teki saf hesap (fiyat, halka, seviye kilidi, ücretsiz komşular) backend'de uygulandı; komutlar, okuma ve yazımlar (Ş3–Ş7) sahibin §10'daki açık kararlarını bekler. Tek proje `demo-logisticore-local`; **production/deploy/migration BLOCK.** İstemcide komutlar `LIVE_HOLD` arkasındadır.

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

## 6. Komutlar (Ş3, Ş4 — PROPOSED)

Zarf ve idempotency BACKEND-03 ile aynıdır (`{protocolVersion:1, idempotencyKey, payload}`; aynı key aynı sonucu döndürür).

`selectHeadquarters` payload `{cityId}`. Server doğrular: şehir katalogda, oyuncunun şirketi ekonomi hazır, merkez daha önce seçilmemiş. Tek transaction'da: merkez kaydı, merkez + 2 ücretsiz komşu açık, merkezde 2 rampalı tesis. Sonuç: `{headquartersCityId, openedCityIds, freeNeighbourCityIds}`. Hatalar: `HEADQUARTERS_ALREADY_SELECTED`, `CITY_NOT_FOUND`, `FAILED_PRECONDITION`.

`unlockCity` payload `{cityId}`. Server doğrular: merkez seçilmiş, şehir kapalı, seviye ≥ şart, bakiye ≥ fiyat. Tek transaction'da `planEconomyMutation` ile negatif delta, ledger reason **`city_unlock`**, source `city_unlock_{cityId}` (kalıcı tek kullanım). Sonuç: `{cityId, price, balance, currency, scale}` (para decimal minor-unit string). Hatalar: `CITY_ALREADY_OPEN`, `LEVEL_TOO_LOW`, `INSUFFICIENT_FUNDS`, `HEADQUARTERS_REQUIRED`, `CITY_NOT_FOUND`. Kısmi yazı yoktur.

## 7. Okuma (Ş4 — PROPOSED)

`getMyCityState` istek `{protocolVersion:1}`. Sonuç: `headquartersCityId` (seçilmemişse `null`), `rulesVersion`, ve 81 şehir için `{cityId, open, ring, price, requiredLevel, freeNeighbour, firstDeliveryBonus, firstDeliveryBonusPaid}`; başlangıç şehirlerinde `ring/price/requiredLevel` `null`. Para string, seviye/halka number.

Alan adları (Ş8 istemci okuyucusu bunlara göre yazıldı; 21 Aralık):

```json
{
  "headquartersCityId": "tr-06-ankara" | null,
  "rulesVersion": "city_unlock_v1",
  "currency": "LGC",
  "scale": 2,
  "cities": [
    { "cityId": "tr-71-kirikkale", "open": true, "ring": 1, "price": "620000", "requiredLevel": 2,
      "freeNeighbour": true, "firstDeliveryBonus": "155000", "firstDeliveryBonusPaid": false }
  ]
}
```

- `price` ve `firstDeliveryBonus` minor-unit decimal string'dir, `currency`/`scale` üst düzeydedir. Bonus yoksa (başlangıç şehri, merkez; §10 karar 2) `firstDeliveryBonus` `null`'dır.
- `ring` doluysa `price` ve `requiredLevel` (≥ 1) de doludur; üçü birlikte `null` olur.
- Merkez seçilmişse `headquartersCityId` listede ve `open: true` olarak bulunur. Bir `cityId` listede bir kez geçer.
- İstemci bilinmeyen alanları yok sayar; bu kurallara uymayan yanıtı (eksik `cities`, geçersiz para, tekrarlanan şehir) okunamadı sayar, tahmin etmez.

Komut sonuçları (§6) aynı biçimdedir: `selectHeadquarters` → `{headquartersCityId, openedCityIds: string[], freeNeighbourCityIds: string[]}`, `unlockCity` → `{cityId, price, balance, currency, scale}`. İstemci bir komuttan sonra durumu kendisi değiştirmez, `getMyCityState`'i yeniden okur.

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

## 11. Analytics (Ş12)

`hq_selected {city_id}`, `city_unlocked {city_id, ring, price_lgc, free}`. Para/kimlik içermez; gönderim `AnalyticsUpload.Enabled` ile kapalı kalır.

## 12. Durum

IMPLEMENTED (Ş2, saf, emülatörsüz): §2–§5 hesabı `backend/functions/src/cityUnlockModel.ts` (`CITY_UNLOCK_RULES_V1`, `startCityIds`, `cityTermsTable`/`cityTerms`, `ringForKm`, `levelAllowsUnlock`, `freeNeighbourCityIds`, `firstDeliveryBonusMinor`); `tests/cityUnlock.unit.test.mjs` sayıları sabitler. PROPOSED: §6–§9 ve §11 (Ş3–Ş7 sahibin §10 kararlarını bekler). Production/deploy BLOCK.
