# ROUTE_CHOICE_CONTRACT — İ3 alternatif rotalar, yol olayları ve yolda rota değiştirme

12 Aralık 2026. [ROAD_NETWORK_CONTRACT](ROAD_NETWORK_CONTRACT.md) (`lc_tr_roads_v1`) üstüne kurulur. Rotalar, olaylar, süre uzaması ve rota değiştirme **yalnız backend'de** hesaplanır. İstemci yalnız seçtiği rotanın kimliğini gönderir; süreyi, gideri, XP'yi ve olayları hesaplamaz, yalnız gösterir. Yalnız karayolu, yalnız Türkiye içi (CLAUDE.md ilk aşama kuralı). Sayılar adaydır; İ6 ayarlar.

## 1. Katalog: `lc_dev_contract_v3`

Yeni dev sözleşme kataloğu `v2ContractCatalog/lc_dev_contract_v3`. Şema `lc_dev_contract_v2` ile aynıdır (CONTRACT_CONTRACT "İ2 eki"); yalnız `roadNetwork` bloğuna dört alan eklenir:

```json
"roadNetwork":{"version":"lc_tr_roads_v1","hash":"<sha256>","routeKind":"shortest","msPerDriveMinute":600,"minDurationMs":30000,"maxDurationMs":1800000,
  "routePolicy":"route_choice_v1","eventPolicy":"road_events_v1","eventPolicyHash":"<sha256>","maxReroutes":2}
```

- `generateCompanyContractOffers` yeni havuzları `lc_dev_contract_v3` ile üretir. `lc_dev_contract_v1` ve `lc_dev_contract_v2` belgeleri değişmez ve seed'de kalır; onlardan çıkmış teklif, sözleşme ve teslimatlar eskisi gibi okunur, kabul edilir ve tamamlanır (rota seçimi yok, olay yok).
- Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v3`: `schemaVersion:2`, `policy:"terms_routing_v1"` (İ2 ile aynı biçim). Gider kataloğu `lc_dev_operating_cost_v2` (değişmez).
- `eventPolicyHash` = kaynak koddaki `road_events_v1` kurallarının sha256 özeti (§4). Kod farklıysa üretim, kabul ve teslimat okuması `FAILED_PRECONDITION` verir (sessizce yeniden hesaplanmaz).

## 2. Rota türleri (`route_choice_v1`)

Her teklif için çıkıştan varışa en fazla üç rota hesaplanır:

| Tür | Kimlik | Hesap |
| --- | --- | --- |
| `shortest` | `rt-06-34-shortest` | Uzunluğa (km) göre en kısa yol (İ2 ile aynı Dijkstra) |
| `fastest` | `rt-06-34-fastest` | `driveMinutes` toplamına göre en kısa; eşitlikte km, sonra düğüm kimliği. Otoyol 85, devlet yolu 70, dağ geçidi 55 km/sa olduğu için otoyollar öne çıkar |
| `nomotorway` | `rt-06-34-nomotorway` | Otoyol kenarları hiç kullanılmadan uzunluğa göre en kısa |

- Kenar dizisi (`edgeIds`) aynı olan rotalar tektir: sıra `shortest`, `fastest`, `nomotorway`; aynı olan sonraki tür atılır. Otoyolsuz yol yoksa `nomotorway` atılır.
- Bir rota seçeneği ayrıca şu iki koşulu sağlamalıdır, yoksa atılır: oyun süresi `driveMinutes × msPerDriveMinute` `[minDurationMs, maxDurationMs]` içinde (v3'te kırpma yoktur), ve brüt kazanç giderden büyük.
- **Aday çift kuralı:** İ2'deki aday çift kuralına (en kısa yol `[minKm, maxKm]` içinde, kademe ağırlığı) ek olarak çiftin **en az iki** geçerli rota seçeneği olmalıdır. Böylece her teklifte 2–3 rota vardır. Seçim `sha256({domain:"route_choice_pick_v1",companyId,epoch,slot})` ile deterministiktir. Not: `lc_tr_roads_v1` seyrek bir ağ (152 koridor, 23 otoyol); 100–1300 km aralığındaki 5524 il çiftinin 1804'ünde iki ya da üç farklı rota var. Ağ sıklaştıkça (İ6 ya da sonrası) aday sayısı artar.

### Kazanç, gider, süre ve XP (adil seçim)

- **Kazanç işe bağlıdır, rotaya değil:** `reward = quantity × floor(rewardPerUnitPerKmMilli × shortestKm / 1000)`. Uzun rota seçip daha çok kazanç alınamaz.
- **Gider rotaya bağlıdır** (OPERATING_COST_CONTRACT İ2 eki oranları): yakıt ve bakım rota km'si, otoyol ücreti rotanın otoyol km'si, sürücü ücreti rotanın sürüş dakikası. Sonuç: en hızlı rota zaman kazandırır ama otoyol ücreti öder; otoyolsuz rota ücret ödemez ama daha uzun sürer (sürücü ücreti, çoğu zaman yakıt).
- **Süre rotaya bağlıdır:** `durationMs = driveMinutes × msPerDriveMinute`.
- **XP sürülen km'ye bağlıdır:** `xp = xpBase + floor(routeKm × xpPer100Km / 100)`. Daha uzun rota biraz daha XP verir; bedeli zaman ve yakıttır.
- **Şirket Puanı ve günlük görevler** işin mesafesini (`terms.route.distance`, en kısa km) kullanır; rota seçimi puanı değiştirmez.
- Depo bonusu her seçenekte o seçeneğin net kârından hesaplanır (aynı `warehouse_bonus_v1` kuralı, aynı tesis girdileri).

## 3. Sözleşme terms ve DTO

`lc_dev_contract_v3` teklifinin terms'i İ2 terms'idir; üst düzey `route`, `routing`, `settlement`, `warehouse` **en kısa rotadır** (eski istemci için varsayılan). İki fark:

- `routing` bloğuna `distanceKm` eklenir (rotanın km'si; `terms.route.distance` her zaman işin, yani en kısa rotanın km'sidir).
- Yeni `routeChoice` bloğu:

```json
"routeChoice":{"policy":"route_choice_v1","eventPolicy":"road_events_v1","eventPolicyHash":"<sha256>","msPerDriveMinute":600,"maxReroutes":2,
  "xpBase":10,"xpPer100Km":3,
  "options":[{"routeId":"rt-06-34-shortest","kind":"shortest","nodeIds":["tr-06-ankara","..."],"edgeIds":["e-06-gerede","..."],
    "distanceKm":478,"motorwayKm":478,"mountainPass":true,"driveMinutes":350,"durationMs":210000,"xp":24,"settlement":{"settlementVersion":2,"...":"cost quote"}}]}
```

`options[0]` her zaman `shortest`'tir ve üst düzey alanlarla aynıdır. Kabulde bütün terms (seçenekler dahil) yeniden hesaplanır; fark `FAILED_PRECONDITION`.

### `getMyContracts` item ek alanları (protocolVersion 1 aynı)

- `routeOptions` (yalnız v3): `[{"routeId","kind","nodeIds","edgeIds","distanceKm","motorwayKm","mountainPass","driveMinutes","durationMs","xp","settlement":{...},"activeEventIds":["ev-..."]}]`. `settlement` getMyContracts'taki `settlement` ile aynı biçimdedir (string tutarlar, depo bonusu dahil `netReward`). `activeEventIds`: okuma anında bu rotanın kenarlarında etkin olaylar (§4).
- `selectedRouteId` (yalnız v3): kabul edilmiş sözleşmede seçilen rota; teklifte `null`.
- Eski alanlar (`routeId`, `routing`, `distanceKm`, `settlement`) aynı kalır ve en kısa rotayı gösterir.

## 4. Yol olayları (`road_events_v1`)

Olaylar saklanmaz; **sunucu saatinden** ve kenar kimliğinden hesaplanır (aynı girdi → aynı olay). İstemci saati hiçbir hesapta kullanılmaz.

- Her kenar ve her saat dilimi (`bucket = floor(t / 3600000)`) için bir zar: `h = sha256("road_events_v1|lc_tr_roads_v1|<edgeId>|<bucket>")`. `roll = uint32(h[0..3]) mod 10000`; başlangıç `bucket × 3600000 + (uint32(h[4..7]) mod 60) dk`; süre ve ek dakika türün aralığından `uint32(h[8..11])`, `uint32(h[12..15])` ile seçilir.
- Kış: dilimin başlangıcı Türkiye saatinde (UTC+3) Aralık, Ocak, Şubat ya da Mart'taysa.
- Türler, `roll` sırasıyla eşik toplamına göre (yalnız kenara uyan türler sayılır):

| Tür | Kenar | Mevsim | Olasılık (bps/saat) | Süre (dk, gerçek) | Ek sürüş (dk) |
| --- | --- | --- | --- | --- | --- |
| `pass_closure` | yalnız `mountainPass` | yalnız kış | 300 | 60–150 | 180–240 |
| `snow` | yalnız `mountainPass` | yalnız kış | 1200 | 120–240 | 60–120 |
| `accident` | hepsi | her zaman | 40 | 20–45 | 20–45 |
| `road_works` | hepsi | her zaman | 150 | 90–180 | 30–60 |

- Olay kimliği `ev-<bucket>-<edgeId>`. Etkin: `startsAt ≤ t < endsAt`. Aynı kenarda aynı anda birden çok olay varsa ek dakikası büyük olan (eşitlikte erken başlayan, sonra kimlik) sayılır.
- Beklenen yoğunluk (aday): kışın aynı anda Türkiye genelinde ~5 yol çalışması, ~0–1 kaza, 12 geçit kenarından ~4'ünde kar, ~1 geçit kapanması.

### Teslimata etkisi

- Araç bir kenara girdiği anda (sunucu saatiyle hesaplanan giriş zamanı) o kenarda etkin olay varsa o kenarın süresi `extraMinutes × msPerDriveMinute` uzar. Olay sonradan biterse ya da araç kenardayken başlarsa etki değişmez/eklenmez: gecikme giriş anında belirlenir ve bir daha değişmez.
- Program (schedule): `startedAt`'tan başlayarak her kenar `driveMinutes × msPerDriveMinute` (+ gecikme) sürer. Varış = son kenarın bitişi. Hesap saf ve deterministiktir; teslimat belgesine yalnız ayaklar (§5) yazılır, gecikmeler politikadan (`eventPolicy` + `eventPolicyHash`) her okumada aynı çıkar.
- `claimDeliveryReward`: `now` tam programın varışından önceyse `DELIVERY_NOT_ARRIVED`. Gecikme parayı değiştirmez (gider rotaya bağlıdır, süreye değil).
- Saklanan `expectedArrivalAt` son yazma anına kadar girilmiş kenarların gecikmesini içerir; okuma DTO'su `now`'a kadar girilmiş kenarlarınkini içerir. `now ≥ varış` ise ikisi tam programla aynıdır.

### `getMyRoadEvents` (yeni okuma callable'ı)

İstek `{"protocolVersion":1}`. Şirket gerekir. Yanıt:

```json
{"protocolVersion":1,"serverTime":"...","result":{"networkVersion":"lc_tr_roads_v1","eventPolicy":"road_events_v1","winter":true,
  "events":[{"eventId":"ev-493000-e-08-75","edgeId":"e-08-75","type":"snow","extraMinutes":90,"startsAt":"...","endsAt":"..."}],
  "onMyRoutes":[{"eventId":"ev-493000-e-08-75","deliveryIds":["<id>"]}]}}
```

- `events`: şu an etkin bütün olaylar (dünya özeti, haritada kenar renklendirme için), kenar kimliği sırasıyla; kenar başına en fazla bir olay. `extraMinutes` sürüş dakikasıdır; oyun süresine çevrimi (`× msPerDriveMinute`) sözleşmeye bağlıdır ve teslimatın `plan.delays[].extraMs` alanında verilir.
- `onMyRoutes`: oyuncunun etkin teslimatlarının **henüz girilmemiş** kenarlarındaki etkin olaylar (en fazla 20 etkin teslimat okunur). Sözleşme seçeneklerindeki olaylar `getMyContracts.routeOptions[].activeEventIds`'tedir.
- Hiçbir şey yazılmaz; oyuncu başına olay belgesi yoktur.

## 5. Kabul, başlatma ve yolda rota değiştirme

### `acceptContract` ve `startDelivery`

- `acceptContract` payload: `{"contractId", "routeId"?}`. `startDelivery` payload: `{"contractId","truckId","driverId","trailerId"?,"routeId"?}`.
- `routeId` yoksa: kabulde `shortest`; başlatmada kabulde seçilen rota (eski istemci değişmeden çalışır).
- `routeId` biçimi yanlışsa (`^rt-[0-9]{2}-[0-9]{2}-(shortest|fastest|nomotorway)$` değil) `INVALID_ARGUMENT`. Biçim doğru ama bu sözleşmenin seçeneklerinden biri değilse (başka sözleşmenin rotası, atılmış tür) `ROUTE_NOT_AVAILABLE` (failed-precondition).
- v1/v2 sözleşmelerinde `routeId` yalnız sözleşmenin kendi rota kimliği olabilir; başka değer `ROUTE_NOT_AVAILABLE`.
- Kabul edilen v3 sözleşme belgesine `selectedRouteId` yazılır. Başlatmada gönderilen `routeId` kabuldeki seçimi geçersiz kılabilir (araç henüz yola çıkmadı); teslimat başlatma anındaki rotayı sabitler.
- Yanıtlar: `acceptContract` yanıtına `routeId` eklenir ve `settlement` seçilen rotanınkidir; `startDelivery` yanıtına `routeId` eklenir, `expectedArrivalAt` seçilen rotanın programıdır.

### Teslimat belgesi (v3)

İ2 teslimat belgesine `plan` eklenir:

```json
"plan":{"policy":"route_plan_v1","legs":[{"routeId":"rt-06-34-fastest","fromNodeIndex":0,"startedAtMs":1765500000000}]}
```

- `routeId` (belgede) = son ayağın rota kimliği; `settlement` = geçerli rotanın gider teklifi; `termsHash` = geçerli rotaya göre kurulmuş "etkin terms"in özeti (terms + seçilen/birleşik rota, gider, depo bonusu).
- Etkin rota her okumada sözleşme terms'inden, ayaklardan ve ağdan yeniden kurulur ve saklananla karşılaştırılır; fark `FAILED_PRECONDITION`.

### `rerouteDelivery` (yeni komut)

Payload `{"deliveryId","routeId"}`; idempotency anahtarı diğer komutlarla aynı (COMMAND_CONTRACT). İstemci otomatik yeniden denemez.

- `routeId` biçimi: `rt-<nereden>-<varış plakası>-<tür>`; `<nereden>` aracın son geçtiği düğümün il plakası (`06`) ya da kavşak adı (`gebze`). Biçim yanlışsa `INVALID_ARGUMENT`.
- Doğrulama sırası: teslimat etkin ve v3 (değilse `DELIVERY_STATE_INVALID`); `now` varıştan önce (değilse `DELIVERY_STATE_INVALID`); kullanılan rota değiştirme sayısı `maxReroutes`'tan az (değilse `REROUTE_LIMIT_REACHED`, resource-exhausted); `<nereden>` sunucunun `now` anındaki son geçilmiş düğüm, `<varış>` işin varışı; o düğümden o türde yol var; yol şimdiki kalan yoldan farklı; birleşik rota 128 düğümü aşmıyor; brüt kazanç yeni giderden büyük. Bunlardan biri tutmazsa `ROUTE_NOT_AVAILABLE`.
- **İlerleme noktası:** `now` anında programda varış zamanı `≤ now` olan son düğüm. Araç bir kenarın ortasındaysa o kenardaki ilerleme kaybolur: yeni ayak `now` anında son geçilen düğümden başlar (geri dönüş bedeli).
- Birleşik rota = geçilen düğümlere kadar eski yol + yeni yol. Km, otoyol km, sürüş dakikası, `xp` ve gider birleşik rotadan yeniden hesaplanır; kazanç değişmez. Gider değişimi yalnız teslimat ödemesinde (settlement) uygulanır; rota değiştirme anında para hareketi yoktur.
- Yazılanlar tek transaction'da: `plan.legs`'e `{routeId, fromNodeIndex, startedAtMs: now}`, `routeId`, `settlement`, `termsHash`, `expectedArrivalAt`.
- Yanıt: `{"deliveryId","routeId","kind","rerouteCount","maxReroutes","expectedArrivalAt","settlement":{...}}`.

### `getMyDeliveries` item ek alanları (v3 teslimatlar)

- `routeId`, `routing`: geçerli (birleşik) rota; `routing.kind` son ayağın türü.
- `plan`: `{"policy":"route_plan_v1","rerouteCount":0,"maxReroutes":2,"passedNodeIndex":3,"nodeTimes":["ISO", ...],"delays":[{"eventId","edgeId","type","extraMinutes","extraMs","appliedAt"}],"eventsAhead":["ev-..."],"rerouteOptions":[{"routeId":"rt-gerede-34-nomotorway","kind":"nomotorway","fromNodeId":"tr-j-gerede","nodeIds":[...],"edgeIds":[...],"distanceKm":..,"motorwayKm":..,"driveMinutes":..,"xp":..,"expectedArrivalAt":"ISO","settlement":{...}}]}`. `expectedArrivalAt` (item) etkin teslimatta `now`'a kadar bilinen gecikmelerle hesaplanır; `arrivalReady` tam programın varışına göredir.
  - `nodeTimes`: her düğüme varış zamanı (bilinen gecikmelerle). İstemci aracı bunlarla çizer, hesaplamaz.
  - `delays`: `now`'a kadar girilmiş kenarlarda uygulanmış gecikmeler.
  - `rerouteOptions`: şu anki ilerleme noktasından geçerli seçenekler (rota değiştirme hakkı bittiyse, araç varmışsa ya da ayak bu milisaniyede başladıysa boş). `nodeIds`/`edgeIds` kalan yoldur (son geçilen düğümden varışa); `distanceKm`, `settlement` ve `xp` birleşik rotanın tamamınındır; `expectedArrivalAt` şimdi seçilirse bilinen olaylarla varış.
  - Aynı milisaniyede ikinci ayak açılamaz (`ROUTE_NOT_AVAILABLE`).

## 6. Hata kodları (yeni)

| details.code | Callable code | messageKey |
| --- | --- | --- |
| ROUTE_NOT_AVAILABLE | failed-precondition | errors.route_not_available |
| REROUTE_LIMIT_REACHED | resource-exhausted | errors.reroute_limit_reached |

İstemci bu iki anahtarı en/tr/de tablolarına ekler (ui ajanı). Eski istemci için kod sınıfı genel `failed-precondition` / `resource-exhausted` eşlemesine düşer.

## 7. Canlı ortam

`rerouteDelivery` ve `getMyRoadEvents` `LIVE_CLOSED_CALLABLES` listesindedir; İ9'da istemci rota seçimini kullanınca açılır. `acceptContract` ve `startDelivery` canlı listede kalır; `routeId` alanı geriye uyumludur.
