# İ3 — Alternatif rotalar ve yol olayları (backend)

12 Aralık 2026, dal `feature/i3-rotalar-olaylar` (İ2 dalının üstünde). Sözleşme: [ROUTE_CHOICE_CONTRACT](../api-contracts/ROUTE_CHOICE_CONTRACT.md); ekler: CONTRACT_CONTRACT, DELIVERY_CONTRACT, OPERATING_COST_CONTRACT "İ3 eki", ROAD_NETWORK_CONTRACT rota kimlikleri.

## Özet

- Yeni dev kataloğu `lc_dev_contract_v3` (v2 şablonları + `routePolicy`, `eventPolicy`, `eventPolicyHash`, `maxReroutes:2`). `generateCompanyContractOffers` artık v3 üretir; v1/v2 belgeleri ve onlardan çıkmış sözleşme/teslimatlar değişmeden çalışır.
- Her teklifte 2–3 rota: `shortest` (km), `fastest` (sürüş dakikası), `nomotorway` (otoyolsuz km). Aynı kenar dizisi tekrar edilmez; iki geçerli rotası olmayan il çifti teklif edilmez.
- Kazanç işe bağlı (en kısa km); gider, oyun süresi ve XP seçilen rotaya bağlı. Şirket Puanı ve günlük görevler işin mesafesini kullanır.
- İstemci yalnız `routeId` gönderir (`acceptContract`, `startDelivery`); göndermezse en kısa rota (eski istemci değişmeden çalışır).
- Yol olayları (yol çalışması, kaza, kar, geçit kapanması) saklanmaz; kenar + saat dilimi + ağ sürümünden sha256 ile hesaplanır. Araç bir kenara girdiği sunucu anında o kenarda olay varsa süre uzar.
- Yolda rota değiştirme: yeni komut `rerouteDelivery` (son geçilen düğümden, teslimat başına en çok 2 kez), yeni okuma `getMyRoadEvents`. İkisi de `LIVE_CLOSED_CALLABLES`'ta (İ9'da açılır).
- Teslimat belgesine yalnız `plan.legs` yazılır; geçerli rota, gider, depo bonusu ve program her okumada sözleşme terms'i + ayaklar + ağdan yeniden kurulur ve saklananla karşılaştırılır.

## Tasarım kararları

| Karar | Seçim | Neden |
| --- | --- | --- |
| Kazanç rotaya bağlı mı? | Hayır, işin en kısa km'si | Uzun rota seçip kazanç şişirilemez. Seçim yalnız zaman/gider/XP dengesidir |
| XP | Sürülen km'den | Otoyolsuz uzun yol biraz XP verir; bedeli zaman ve yakıt |
| Puan ve görev mesafesi | İşin mesafesi | Rota seçimi puanı oynatmaz |
| İki rotası olmayan çiftler | Teklif edilmez | "Her işte 2–3 rota" kuralı. Ağ seyrek: 100–1300 km'deki 5524 çiftin 1804'ü (Ankara bölgesel 100–400 km: 25'ten 10'u) |
| Olayın zamanı | Kenara giriş anı (sunucu saati) | Saf ve deterministik; sonradan başlayan olay kenardaki aracı etkilemez |
| Olay gider etkisi | Yok | Gider rotaya bağlı; para yalnız settlement'ta değişir |
| Rota değiştirme noktası | Son geçilen düğüm; kenardaki ilerleme kaybolur | Görev tanımı; geri dönüş bedeli olarak basit ve adil |
| Rota değiştirme sınırı | 2 (katalogda `maxReroutes`) | Aday; İ6 |
| Hata kodları | `ROUTE_NOT_AVAILABLE` (failed-precondition), `REROUTE_LIMIT_REACHED` (resource-exhausted) | İstemci için ayırt edilebilir; genel sınıflara da düşer |
| v3 süre kırpması | Yok; pencere dışındaki rota seçenek olmaz | Program kenar kenar hesaplanır; kırpma kenar zamanlarını bozardı |

## Örnek (dev oranları, aday)

| İş | Rota | km | Otoyol km | Sürüş dk | Oyun süresi | Brüt | Gider | Net (bonussuz) | XP |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Ankara–Nevşehir | shortest (Kırıkkale, Kırşehir) | 275 | 0 | 237 | 2 dk 22 sn | 4120,00 | 1206,25 | 2913,75 | 18 |
| Ankara–Nevşehir | fastest (Aksaray) | 304 | 229 | 227 | 2 dk 16 sn | 4120,00 | 1412,53 | 2707,47 | 19 |
| Ankara–Karabük | shortest (Gerede) | 220 | 139 | 169 | 1 dk 41 sn | 3300,00 | 1014,06 | 2285,94 | 16 |
| Ankara–Karabük | nomotorway (Çankırı, Kastamonu) | 350 | 0 | 326 | 3 dk 16 sn | 3300,00 | 1575,83 | 1724,17 | 20 |

Olay yoğunluğu (14 günlük ortalama, aynı anda etkin): Aralık ~9,4, Temmuz ~5,2 olay.

## İ6'ya bırakılanlar

- `fastest` rotanın kazandırdığı süre dev zaman ölçeğinde (600 ms/dk) saniyelerle sınırlı; otoyol ücreti buna karşı ağır kalabilir. Zamanında teslim ödülü ya da hız bonusu İ6'da düşünülebilir.
- Olay olasılıkları, süreleri, ek dakikaları ve `maxReroutes` adaydır; kural değişikliği yeni politika kimliği (`road_events_v2`) ister.
- Ağ sıklaştıkça (yeni koridorlar) iki rotalı çift sayısı artar; şu an Ankara bölgesel slotu 10 varış ilinden seçer.
