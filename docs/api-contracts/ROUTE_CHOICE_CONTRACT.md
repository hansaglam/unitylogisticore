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

- `routeOptions` (yalnız v3): `[{"routeId","kind","nodeIds","edgeIds","distanceKm","motorwayKm","mountainPass","driveMinutes","durationMs","xp","settlement":{...},"activeEventIds":["ev-..."]}]`. `settlement` getMyContracts'taki `settlement` ile aynı biçimdedir (string tutarlar, depo bonusu dahil `netReward`). `activeEventIds`: okuma anında bu rotanın kenarlarında etkin olaylar (§4). `activeEvents` (Görev 8 eki): aynı olaylar, sunucunun gerçek zamanlı ek süresiyle (`extraMs`).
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

- `events`: şu an etkin bütün olaylar (dünya özeti, haritada kenar renklendirme için), kenar kimliği sırasıyla; kenar başına en fazla bir olay. `extraMinutes` sürüş dakikasıdır; oyun süresine çevrimi (`× msPerDriveMinute`) sözleşmeye bağlıdır ve teslimatın `plan.delays[].extraMs` alanında verilir. Görev 8 eki: her olay ayrıca yeni işlerin zamanlamasıyla `extraMs` taşır.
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

## İ6 eki — Ekonomi ayarı: `lc_dev_contract_v4`, `route_choice_v2`, `road_events_v2` (12 Aralık 2026)

Sayılar adaydır (UNAPPROVED CANDIDATE); gerekçe ve tablolar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) "İ6". Eski kataloglar (`lc_dev_contract_v1`–`v3`, `lc_dev_operating_cost_v1`–`v2`, `road_events_v1`) değişmez; onlardan çıkmış teklif, sözleşme ve teslimatlar eskisi gibi okunur, kabul edilir, rota değiştirilir ve ödenir.

### Katalog

`generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v4` ile üretir. Şema v3 ile aynıdır, şu farklarla:

```json
"epochDurationMs":1200000,"offerTtlMs":1200000,"maxOffers":5,"maxAcceptedPerEpoch":5,
"roadNetwork":{"version":"lc_tr_roads_v1","hash":"<sha256>","routeKind":"shortest","msPerDriveMinute":800,"minDurationMs":30000,"maxDurationMs":1800000,
  "routePolicy":"route_choice_v2","eventPolicy":"road_events_v2","eventPolicyHash":"<sha256>","maxReroutes":2},
"costCatalogVersion":"lc_dev_operating_cost_v3"
```

- Havuz her **20 dakikada** bir yenilenir (v3: 60 dk); teklif bütün epoch boyunca geçerlidir. Havuz belgesi `epochDurationMs` taşıdığı için eski saatlik havuzlar aynen okunur.
- `msPerDriveMinute` **800** (bir sürüş saati 48 sn oyun süresi; v3: 600).
- `route_choice_v2` kataloğunda her şablona bir alan eklenir: `"minRouteOptions": 1 | 2`. 2: İ3 kuralı (en az iki rota). 1: o slot, haritada alternatifi olmayan il çiftini **tek rotayla** da sunabilir (alternatifi olan çiftte yine 2–3 rota gösterilir). Dev kataloğunda yalnız slot 0 ("Ankara yakın iş", 80–300 km) 1'dir. **Owner kararı bekliyor** (sahibin kuralı "her işte 2–3 rota"); reddedilirse yeni katalogda 2 yapılır, kod değişmez.
- Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v4` (v3 ile aynı biçim, `terms_routing_v1`).

Dev slotları (`lc_dev_contract_v4`):

| Slot | Şablon | Çıkış | km | Soğuk | `minRouteOptions` | `rewardPerUnitPerKmMilli` | XP (taban + /100 km) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | `lc_tr_job_near_ankara_v4` | Ankara | 80–300 | hayır | 1 | 1450 | 12 + 3 |
| 1 | `lc_tr_job_regional_ankara_cold_v4` | Ankara | 100–480 | evet | 2 | 1450 | 12 + 3 |
| 2 | `lc_tr_job_long_ankara_v4` | Ankara | 400–1300 | hayır | 2 | 1600 | 15 + 4 |
| 3 | `lc_tr_job_regional_any_v4` | herhangi | 100–400 | hayır | 2 | 1450 | 12 + 3 |
| 4 | `lc_tr_job_long_any_cold_v4` | herhangi | 400–1300 | evet | 2 | 1600 | 15 + 4 |

### `route_choice_v2` kuralları

Kurallar kod sabitidir (politika kimliğiyle sabitlenir; değişiklik yeni kimlik ister): `premiumPerSavedPct:300`, `maxPremiumBps:1500`, `maxDetourPct:150`.

1. **Sapma sınırı:** rota uzunluğu en kısa rotanın %150'sini aşan seçenek sunulmaz (ör. Ankara–Düzce otoyolsuz 618 km'ye karşı 235 km). Diğer koşullar (süre penceresi, brüt > gider, kenar dizisi farklı) v1 ile aynı.
2. **Hız primi** (`speedPremium`): işin **standart süresi** en kısa rotanın (`options[0]`) `driveMinutes`'idir. Teslim edilen rotanın planlanan `driveMinutes`'i standarttan kısaysa müşteri prim öder:
   - `savedBps = floor((standart − rota) × 10000 / standart)`
   - `speedPremiumBps = min(1500, floor(savedBps × 300 / 100))` (kazanılan sürenin 3 katı, en çok brütün %15'i)
   - `speedPremium = floor(reward × speedPremiumBps / 10000)` (BigInt)
   - Yalnız planlanan sürüş dakikası sayılır: yol olayı gecikmesi primi düşürmez; tutar rota seçilirken bilinir. Yolda rota değiştirmede birleşik rotanın dakikası kullanılır (kazanç ve standart değişmez). En kısa rotada prim 0'dır.
3. `routeChoice` bloğu `route_choice_v2`'de `minRouteOptions` alanını da taşır; seçenek sayısı `minRouteOptions`–3. Okumada yapı kontrol edilir, kabulde bütün terms yeniden hesaplanır (fark `FAILED_PRECONDITION`).

### Ödeme ve DTO

- Ödenen net = cost quote `netReward` + depo bonusu + **hız primi** (tek ledger satırı `delivery_net_reward`, aynı settlement journal). Depo bonusu hâlâ cost quote net'inden hesaplanır (prim bonusa girmez).
- `settlement` DTO'su (`getMyContracts` `settlement` ve `routeOptions[].settlement`, `acceptContract`, `getMyDeliveries` ve `rerouteOptions[].settlement`, `rerouteDelivery`, `claimDeliveryReward`) yalnız `route_choice_v2` terms'inde iki alan ekler: `"speedPremiumBps": <int>`, `"speedPremium": "<minor>"`. `netReward` primi içerir. Eski sözleşmelerin DTO'su bayt bayt aynıdır. İstemci bilinmeyen alanı tolere eder; kart "Hız primi +X" gösterebilir (ui işi).

### `road_events_v2`

Biçim ve hesap §4 ile aynıdır; zar özeti `sha256("road_events_v2|<ağ>|<kenar>|<dilim>")`. Değişen satırlar:

| Tür | v1 olasılık / ek dk | v2 olasılık / ek dk |
| --- | --- | --- |
| `pass_closure` | 300 bps / 180–240 | 200 bps / 120–180 |
| `snow` | 1200 bps / 60–120 | 800 bps / 45–90 |
| `accident` | 40 / 20–45 | aynı |
| `road_works` | 150 bps / 30–60 | 120 bps / 30–60 |

- Her sözleşme ve teslimat kendi `eventPolicy`'sini kullanır (v3: `road_events_v1`, v4: `road_events_v2`).
- `getMyRoadEvents.eventPolicy` artık `road_events_v2`; `events` (dünya özeti) bu politikadır. `onMyRoutes` her teslimatın kendi politikasıyla hesaplanır; bu yüzden eski (v3) bir teslimatın `onMyRoutes` olayı `events` listesinde olmayabilir (yalnız geçiş dönemi).

## İ6b eki — Onaylı ekonomi ayarı: `lc_dev_contract_v5` (12 Aralık 2026, APPROVED)

Owner İ6b ana adayını onayladı (alternatif B değil); gerekçe ve simülasyon [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) "İ6b". `generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v5` ile üretir. Şema, havuz (20 dk, 5 teklif, 5 kabul), `roadNetwork` bloğu (`msPerDriveMinute` 800, `route_choice_v2`, `road_events_v2`, `maxReroutes` 2), gider kataloğu (`lc_dev_operating_cost_v3`), depo bonusu, hız primi ve `minRouteOptions` **v4 ile aynıdır**; yalnız şablon kimlikleri, kazanç, XP ve uzun işin üst mesafesi değişir. Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v5` (v4 ile aynı biçim).

| Slot | Şablon | Çıkış | km | Soğuk | `minRouteOptions` | `rewardPerUnitPerKmMilli` | XP (taban + /100 km) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | `lc_tr_job_near_ankara_v5` | Ankara | 80–300 | hayır | 1 | 1300 | 10 + 2 |
| 1 | `lc_tr_job_regional_ankara_cold_v5` | Ankara | 100–480 | evet | 2 | 1300 | 10 + 2 |
| 2 | `lc_tr_job_long_ankara_v5` | Ankara | 400–**900** | hayır | 2 | 1100 | 12 + 2 |
| 3 | `lc_tr_job_regional_any_v5` | herhangi | 100–400 | hayır | 2 | 1300 | 10 + 2 |
| 4 | `lc_tr_job_long_any_cold_v5` | herhangi | 400–**900** | evet | 2 | 1100 | 12 + 2 |

- `lc_dev_contract_v1`–`v4` belgeleri değişmez. v4'ten çıkmış teklifler epoch sonuna kadar kabul edilir; v4 sözleşme ve teslimatları kendi pinlenmiş kazancı, XP'si ve kurallarıyla rota değiştirir ve ödenir.
- Okuma DTO'sunda yeni alan yoktur; istemci yalnız sunucunun hesapladığı kazanç, `xp` ve `settlement` değerlerini gösterir.

## FB8 eki — Anlamlı rota seçenekleri: `route_choice_v3`, `lc_dev_contract_v6` (13 Aralık 2026)

Owner geri bildirimi (Unity testi 5): rota seçenekleri gerçekten farklı olmalı. Ör. Ankara → Yalova'da "En hızlı" yalnız 2 sürüş dakikası (oyunda ≈ 2 sn) kazandırıp daha pahalıydı. Gerekçe ve ölçüm [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) "FB8". Eski kataloglar (`lc_dev_contract_v1`–`v5`) ve politikalar (`route_choice_v1`, `route_choice_v2`) değişmez; onlardan çıkmış teklif, sözleşme ve teslimatlar eskisi gibi okunur, kabul edilir, rota değiştirilir ve ödenir.

### Katalog

`generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v6` ile üretir. v5 ile **aynıdır** (havuz 20 dk × 5, `msPerDriveMinute` 800, `road_events_v2`, `maxReroutes` 2, `lc_dev_operating_cost_v3`, kazanç, XP, mesafeler, `minRouteOptions`: slot 0 → 1, diğerleri → 2); yalnız `roadNetwork.routePolicy` `"route_choice_v3"` ve şablon kimlikleri `_v6` sonekiyle (`lc_tr_job_near_ankara_v6` …). Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v6` (v5 ile aynı biçim). İ6b onaylı ekonomi değişmez.

### `route_choice_v3` kuralları

`route_choice_v2`'nin bütün kuralları (sapma sınırı %150, hız primi 3 kat / en çok %15, `minRouteOptions`, `routeChoice.minRouteOptions` alanı) aynen geçerlidir. Kod sabitleri: `minFastestSavedBps: 1000`, `minNoMotorwayGainBps: 300`. Seçenekler v2 süzgecinden (süre penceresi, brüt > gider, kenar dizisi farklı, sapma sınırı) sonra şu iki koşula da bakılır:

1. **En hızlı (`fastest`)** yalnız sürüş dakikası en kısa rotanınkinden **en az %10 kısaysa** sunulur: `(standart − rota) × 10000 ≥ 1000 × standart` (standart = `options[0].driveMinutes`). Sunulduğunda hız primi kendiliğinden en az %15'tir (tavan; kazanılan sürenin 3 katı ≥ %30) ve DTO'daki `speedPremiumBps` / `speedPremium` alanlarıyla kartta görünür (alanlar v2 ile aynı). Fark %10'dan küçükse `fastest` seçeneği **hiç sunulmaz**.
2. **Otoyolsuz (`nomotorway`)** yalnız oyuncuya **en az %3 daha çok para** bırakıyorsa sunulur. Karşılaştırma depo bonusu olmadan yapılır (bonus oyuncunun tesisine bağlıdır; teklif çifti şirketten bağımsız seçilir; bonus net ile orantılı olduğu için sıra değişmez): `ödenen = cost quote netReward + hız primi`; koşul `(ödenen_otoyolsuz − ödenen_enKısa) × 10000 ≥ 300 × ödenen_enKısa`. Otoyolsuz rota tanımı gereği bütün otoyol kenarlarından kaçınır ve neredeyse her zaman daha yavaştır; daha yavaş **ve** para kazandırmayan (ya da %3'ten az kazandıran, ör. Ankara–Kocaeli %62 daha uzun sürüp %1,6 fazla para) bir rota gerçek bir seçim değildir.
3. `shortest` her zaman sunulur ve `options[0]`'dır. Kenar dizisi aynı olduğu için v1 kuralıyla atılmış bir tür yeniden değerlendirilmez (sıra `shortest`, `fastest`, `nomotorway`).
4. **`minRouteOptions`:** süzgeçten sonra seçenek sayısı şablonun `minRouteOptions` değerinin altına düşen il çifti o slotta **aday çift değildir** (İ3 aday çift kuralı); slot yerine (aynı deterministik çekilişle, `route_choice_pick_v1`) en az o kadar seçeneği olan başka bir çift seçer. Slot 0 (`minRouteOptions` 1) her çifti tek rotayla da sunabilir. Bir slotun hiç aday çifti kalmazsa katalog seed'de reddedilir (`assertRoadConfigOnNetwork`); `lc_dev_contract_v6`'nın her slotunda aday vardır. Bedeli: bazı slotlarda varış ili çeşitliliği azalır (tablo: v2-ekonomi-tablosu "FB8").
5. Okumada (`validateRouteChoice`) aynı iki koşul pinlenmiş seçenek verilerinden yapısal olarak denetlenir; kabulde bütün terms yeniden hesaplanır (fark `FAILED_PRECONDITION`).
6. **Yolda rota değiştirme (`rerouteDelivery`, `rerouteOptions`) değişmez:** iki koşul yalnız teklif seçeneklerine uygulanır. Yolda olay çıkınca her tür (v2'deki gibi) önerilir; hız primi birleşik rotanın dakikasıyla hesaplanır.

### DTO

Yeni alan yoktur. `routeChoice.policy` `"route_choice_v3"`, `routeChoice.minRouteOptions` v2'deki gibi bulunur; `settlement` DTO'sundaki `speedPremiumBps` ve `speedPremium` alanları `route_choice_v2` **ve** `route_choice_v3` terms'inde bulunur (eski sözleşmelerin DTO'su bayt bayt aynı). İstemcide değişiklik gerekmez: kart seçenek listesini ve primi sunucudan aldığı gibi gösterir; `fastest` gelmezse kart göstermez.

## FB11 eki — Tek rotalı işler her slotta: `lc_dev_contract_v7` (14 Aralık 2026)

Owner kararı (FB8 açık noktaları, 14 Aralık): (1) `route_choice_v3` eşikleri (%10 en hızlı, %3 otoyolsuz) olduğu gibi onaylandı, politika değişmez; (2) seçenek (a) **bütün iş türlerinde**: her slot tek rotalı iş sunabilir, böylece FB8'de kaybolan varış illeri geri gelir; (3) "hep otoyolsuz" stratejisi için ücret/eşik değişikliği yok. Ölçüm [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) "FB11".

### Katalog

`generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v7` ile üretir. `lc_dev_contract_v6` ile **aynıdır** (`route_choice_v3`, havuz 20 dk × 5, `msPerDriveMinute` 800, `road_events_v2`, `maxReroutes` 2, `lc_dev_operating_cost_v3`, depo bonusu politikası, kazanç, XP, mesafeler, kargo, seviye ve yetenek şartları); yalnız **her şablonun `minRouteOptions` değeri 1** ve şablon kimlikleri `_v7` sonekiyle:

| Slot | Şablon | Çıkış | km | Soğuk | `minRouteOptions` (v6 → v7) |
| --- | --- | --- | --- | --- | --- |
| 0 | `lc_tr_job_near_ankara_v7` | Ankara | 80–300 | hayır | 1 → 1 |
| 1 | `lc_tr_job_regional_ankara_cold_v7` | Ankara | 100–480 | evet | 2 → **1** |
| 2 | `lc_tr_job_long_ankara_v7` | Ankara | 400–900 | hayır | 2 → **1** |
| 3 | `lc_tr_job_regional_any_v7` | herhangi | 100–400 | hayır | 2 → **1** |
| 4 | `lc_tr_job_long_any_cold_v7` | herhangi | 400–900 | evet | 2 → **1** |

Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v7` (v6 ile aynı biçim).

### Kurallar

- `route_choice_v3` süzgeci aynen uygulanır (FB8 eki madde 1–6): sunulan "En hızlı" hâlâ ≥ %10 hızlı, "Otoyolsuz" hâlâ ≥ %3 daha çok para bırakır. Anlamlı ikinci seçeneği olmayan il çifti artık **aday çifttir** ve yalnız `shortest` seçeneğiyle (`options.length` 1) sunulur; `routeChoice.minRouteOptions` 1'dir.
- Tek rotalı teklif kabul edilir, yola çıkar, yolda olay çıkarsa rota değiştirebilir (`rerouteOptions` değişmedi) ve v6 ile aynı ödenir (en kısa rota hız primi almaz).
- `lc_dev_contract_v1`–`v6` belgeleri değişmez; onlardan çıkmış teklifler epoch sonuna kadar kabul edilir, sözleşme ve teslimatlar kendi pinlenmiş seçenek, prim ve `minRouteOptions` değerleriyle okunur, rota değiştirir ve ödenir.

### DTO

Yeni alan yoktur. İstemci seçenek listesini sunucudan aldığı gibi gösterir; tek seçenekli iş v6'nın slot 0'ında olduğu gibi tek rota kartıyla görünür.

## FB12 eki — `lc_dev_contract_v8` (14 Aralık 2026)

`lc_dev_contract_v8`, `lc_dev_contract_v7` ile aynı rota kurallarını kullanır (`route_choice_v3`, her slotta `minRouteOptions` 1). Tek fark teklif başına çekilen yük ve ağırlıktır (CONTRACT_CONTRACT "FB12 eki"). Rota seçimi, seçenekler, hız primi ve rota değiştirme değişmez. Rota seçeneklerinin gider teklifi yükten bağımsızdır, çünkü oran kataloğu yük kimliğine bakmaz.

## İ10 eki — `road_events_v3`, yer adları, yoldaki olay özeti (20 Aralık 2026)

Durum: **FINAL** (20 Aralık 2026; açık sorular sahibin Claude'a bıraktığı kararlarla kapandı). Tasarım [canli-yollar-tesis-anlari.md](../design/canli-yollar-tesis-anlari.md) §6 (sahip onaylı, 20 Aralık), uygulama planı `docs/superpowers/plans/2026-12-20-canli-yollar-tesis-anlari.md` Görev 2–4 ve 6. Sayılar adaydır (ekonomi turu ayarlar); her kural değişikliği yeni politika kimliği ister. Yalnız karayolu, yalnız Türkiye içi; yalnız emulator (`demo-logisticore-local`).

### Değişmeyenler

- `road_events_v1` ve `road_events_v2` kural nesneleri ve `eventPolicyHash` değerleri **bayt bayt aynı** kalır; aynı girdi aynı olayı verir. `clear_road` yalnız `road_events_v3`'te vardır.
- `lc_dev_contract_v1`–`lc_dev_contract_v8` katalog ve `v2DeliveryRules` belgeleri **değişmez** ve seed'de kalır. Onlardan çıkmış teklif, sözleşme ve teslimatlar kendi pinlenmiş politikasıyla (`road_events_v1`/`v2`) eskisi gibi okunur, kabul edilir, rota değiştirilir ve ödenir. Eski bir teslimatta iyi sürpriz olay hiç çıkmaz.
- `lc_tr_roads_v1` ağ verisi ve hash'i değişmez: yer adları ağ hash'ine giren `roadNetwork` verisinin dışında tutulur (yeni ağ sürümü gerekmez).
- `acceptContract`, `startDelivery`, `rerouteDelivery`, `claimDeliveryReward` istek ve yanıtları değişmez. Para kuralları (kazanç, gider, hız primi, depo bonusu) değişmez: olaylar yalnız süreyi değiştirir.
- Yeni callable yoktur.

### Katalog: `lc_dev_contract_v9`

`generateCompanyContractOffers` yeni havuzları `v2ContractCatalog/lc_dev_contract_v9` ile üretir. Katalog `lc_dev_contract_v8`'in aynısıdır (rota, kazanç, XP, gider, süre, havuz, `route_choice_v3`, `minRouteOptions` 1, yük çekilişi, depo bonusu); yalnız:

- `roadNetwork.eventPolicy` `"road_events_v3"` ve `roadNetwork.eventPolicyHash` `road_events_v3` kurallarının sha256 özetidir. Teklif terms'indeki `routeChoice.eventPolicy` / `eventPolicyHash` buna göre `road_events_v3` olur.
- Şablon kimlikleri `_v9` sonekini alır (`lc_tr_job_near_ankara_v9` …), önceki kataloglardaki gibi.

Teslimat kuralları `v2DeliveryRules/lc_dev_contract_v9` (v8 ile aynı biçim). Pinlenen hash koddakiyle tutmazsa §1'deki gibi `FAILED_PRECONDITION` (sessizce yeniden hesaplanmaz).

### `road_events_v3` kuralları

Biçim ve hesap §4 ile aynıdır; zar özeti `sha256("road_events_v3|<ağ>|<kenar>|<dilim>")`, dilim 1 saat, kış Türkiye saatinde Aralık–Mart. Türler ve sıra (eşik toplamı bu sırayla; yalnız kenara ve mevsime uyan türler sayılır):

| Tür | Kenar | Mevsim | Olasılık (bps/saat) | Süre (dk, gerçek) | Ek sürüş (dk) |
| --- | --- | --- | --- | --- | --- |
| `pass_closure` | yalnız `mountainPass` | yalnız kış | 200 | 60–150 | 120–180 |
| `snow` | yalnız `mountainPass` | yalnız kış | 800 | 120–240 | 45–90 |
| `accident` | hepsi | her zaman | 40 | 20–45 | 20–45 |
| `road_works` | hepsi | her zaman | 120 | 90–180 | 30–60 |
| `clear_road` (yeni, iyi sürpriz) | yalnız `roadClass:"motorway"` | her mevsim | 270 | 60–120 | **−25…−10** |

İlk dört satır `road_events_v2` ile aynıdır. `lc_tr_roads_v1`'de 23 otoyol kenarı vardır; 270 bps ile aynı anda etkin olayların kış dışında ≈ %17'si, kışın ≈ %11'i iyi sürprizdir (tasarım hedefi %15–20).

**`clear_road` kuralları**

- Kenara giren aracın o kenardaki süresini kısaltır: `extraMinutes` negatiftir (−25 ile −10 arası, aralıktan `uint32(h[12..15])` ile seçilir).
- **Alt sınır:** kenarın süresi taban sürüşünün %50'sinin altına inmez: uygulanan değer `max(extraMinutes, −floor(edge.driveMinutes / 2))`. Olay kenara özgü olduğu için DTO'daki `extraMinutes` (ve `plan.delays[].extraMs`) bu sınırlanmış değerdir. Sınır kural nesnesinde (`minEdgeDurationPct: 50`) durur ve politika hash'ine girer.
- Para değişmez: gider, kazanç ve hız primi rotaya bağlıdır, süreye değil (hız primi yalnız planlanan sürüş dakikasını sayar; İ6 eki).
- Aynı kenarda aynı anda birden çok olay etkinse §4 kuralı aynen geçerlidir: ek dakikası büyük olan sayılır. Bu yüzden kenarda kötü bir olay varsa `clear_road` sayılmaz.
- `clear_road` bir "olay" değil sürprizdir: `upcomingEvent`'te olay sayılmaz, günlük görevlerin `avoid_event` / `reroute_event` koşullarında olay sayılmaz (DAILY_QUESTS_CONTRACT "İ10 eki").

**Politikalar arası:** her sözleşme ve teslimat kendi `eventPolicy`'sini kullanır (v3–v8 kataloglar: `road_events_v1`/`v2`; v9: `road_events_v3`). `getMyRoadEvents.eventPolicy` ve dünya özeti (`events`) artık `road_events_v3`'tür; `onMyRoutes` her teslimatın kendi politikasıyla hesaplanır (İ6 eki geçiş notu aynen geçerli).

### Yer adları: `placeKey`

- Kenar başına isteğe bağlı görünen ad anahtarı, biçim `^place\.[a-z]{2}\.[a-z0-9_]+$` (ör. `e-81-14` → `place.tr.bolu_dagi`). Tablo sunucu kodunda ağ verisinin dışındadır (`ROAD_PLACE_KEYS`); önce dağ geçitleri ve bilinen noktalar (Bolu Dağı, Sertavul, Zigana, Kop, İstanbul köprüleri). Adlar istemcinin Map tablolarında (en/tr/de); sunucu metin göndermez.
- Anahtar politika kuralı değildir, hash'e girmez; bu yüzden olayın politikasından bağımsız olarak (v1/v2/v3) adı olan kenarın olayında bulunur.
- **Olay DTO'su** (`getMyRoadEvents.events[]`): `"placeKey":"place.tr.bolu_dagi"` isteğe bağlı. Kenarın adı yoksa alan **yazılmaz** (`null` değil). İstemci adı yoksa etiketi uç şehirlerden kurar ("Düzce – Bolu").
- **`getMyDeliveries` `plan.delays[]`**: her öğeye aynı kuralla isteğe bağlı `placeKey` eklenir. Olayın türü bugünkü gibi `type` alanındadır (ayrı bir `eventType` alanı yoktur). Gecikme notu ("Bolu Dağı'nda kar yüzünden 1 dk geç vardı"; `clear_road` için "erken vardı") istemcide bu alanlardan yerelleştirilir; değerler DTO'dan aynen alınır.
- `clear_road` gecikmesi `plan.delays[]`'te negatif `extraMinutes` ve negatif `extraMs` ile görünür. İstemci notu: bugünkü `ClientRouteChoiceParser` negatif `extraMs`'i −1'e çeviriyor; Görev 7 negatif değeri olduğu gibi okur.

### `getMyDeliveries`: `upcomingEvent` (yoldaki karar şeridi)

Yeni callable yazılmaz. Etkin, rota seçimli (v3+) teslimat öğesi isteğe bağlı `upcomingEvent` alanını taşır (öğe düzeyinde, `plan`'ın yanında):

```json
"upcomingEvent":{"eventId":"ev-493000-e-81-14","edgeId":"e-81-14","placeKey":"place.tr.bolu_dagi","enterInMs":180000,"reroutesLeft":2,"continueArrivalDeltaMs":72000}
```

- **Olay:** teslimatın kalan yolunda, aracın **henüz girmediği** (programdaki giriş zamanı `> now`) kenarlarda `now` anında etkin, `clear_road` olmayan olaylardan aracın en önce gireceği kenarınki. `eventId`, `edgeId`, `placeKey` (kenarın adı varsa) o olayın.
- `enterInMs` = o kenara programdaki giriş zamanı (`plan.nodeTimes` ile aynı bilinen program) − `now`; her zaman > 0.
- `reroutesLeft` = `maxReroutes − rerouteCount` (≥ 0).
- `continueArrivalDeltaMs`: rota değiştirilmezse bu olayın eklemesi beklenen süre: `extraMinutes × msPerDriveMinute`, olay planlanan girişten önce bitiyorsa 0. Bu bir önizlemedir; gerçek gecikme §4'teki gibi araç kenara girdiği anda belirlenir.
- Alan yalnız böyle bir olay varken bulunur; yoksa (olay yok, teslimat etkin değil, rota seçimli değil, araç varmış) **yazılmaz**. Eski istemci bilinmeyen alanı yok sayar.
- **Seçenekler** yeni alan değildir: mevcut `plan.rerouteOptions` (§5). Karar şeridinin "Rotayı değiştir" listesi yalnız kalan yolu (`edgeIds`) `upcomingEvent.edgeId`'yi **içermeyen** seçeneklerden oluşur; seçeneğin `expectedArrivalAt` ve `settlement` değerleri sunucunun verdiği gibi gösterilir. `reroutesLeft` 0 ise ya da böyle bir seçenek yoksa şerit yalnız bilgi gösterir, düğme yoktur. "Devam et" komut göndermez; "Rotayı değiştir" mevcut `rerouteDelivery`'yi tek idempotency anahtarıyla gönderir, otomatik yeniden denenmez; `ROUTE_NOT_AVAILABLE` gelirse istemci yeniden okur, komutu tekrar göndermez.
- **İstemci tetiği** (sözleşme değil, Görev 9): `upcomingEvent.enterInMs ≥ 120000` iken şerit açılır; teslimat başına en fazla bir şerit; kapatılan `eventId` oturum boyunca hatırlanır.
- Ek maliyet yoktur: değerler `getMyDeliveries`'in zaten kurduğu programdan çıkar.

### Canlı ortam

Yeni callable yoktur. `getMyRoadEvents` ve `rerouteDelivery` `LIVE_CLOSED_CALLABLES` listesinde kalır; canlıya geçişte sahiple birlikte açılır. `getMyDeliveries` canlı listededir; yeni alanlar isteğe bağlıdır.

### Hata kodları

Yeni kod yoktur. `ROUTE_NOT_AVAILABLE` ve `REROUTE_LIMIT_REACHED` §6 ile aynı. Başka şirketin teslimatı bugünkü gibi o şirketin yolunda bulunmaz ve mevcut teslimat komutları gibi `FAILED_PRECONDITION` verir.

## Olay çeşitleri eki — `road_events_v4` (25 Aralık 2026)

Durum: sahibin 25 Aralık isteği ("daha çeşitli, daha eğlenceli"); sayılar aynı gün sahip tarafından **onaylandı**. Yalnız emulator.

- `road_events_v1`–`v3` kural nesneleri, hash'leri ve olayları **bayt bayt aynı** kalır; `lc_dev_contract_v1`–`v10` ve onlardan çıkmış teklif, sözleşme ve teslimatlar kendi politikasıyla sürer.
- `lc_dev_contract_v11`'in (CONTRACT_CONTRACT "Tır sayısıyla büyüyen havuz eki") `roadNetwork.eventPolicy` değeri `"road_events_v4"`tür. Dünya özeti (`getMyRoadEvents.eventPolicy`, `events`) de `road_events_v4`'e geçer.
- Biçim ve hesap §4 ve "İ10 eki" ile aynıdır; zar özeti `sha256("road_events_v4|<ağ>|<kenar>|<dilim>")`. `minEdgeDurationPct` 50 aynen geçerlidir. Yeni süzgeç `stateRoadOnly`: otoyol kenarında çıkmaz.

| Tür | Kenar | Mevsim | Olasılık (bps/saat) | Süre (dk, gerçek) | Ek sürüş (dk) |
| --- | --- | --- | --- | --- | --- |
| `pass_closure` | yalnız `mountainPass` | yalnız kış | 200 | 60–150 | 120–180 |
| `snow` | yalnız `mountainPass` | yalnız kış | 800 | 120–240 | 45–90 |
| `accident` | hepsi | her zaman | **30** (v3: 40) | 20–45 | 20–45 |
| `road_works` | hepsi | her zaman | **50** (v3: 120) | 90–180 | 30–60 |
| `fog` (yeni) | hepsi | her zaman | 40 | 60–150 | 15–30 |
| `storm` (yeni) | hepsi | her zaman | 35 | 45–120 | 20–40 |
| `flock` (yeni) | otoyol dışı | her zaman | 40 | 30–60 | 10–20 |
| `wedding_convoy` (yeni) | otoyol dışı | her zaman | 30 | 30–60 | 10–20 |
| `traffic` (yeni) | yalnız otoyol | her zaman | 80 | 45–90 | 15–35 |
| `clear_road` | yalnız otoyol | her zaman | 270 | 60–120 | −25…−10 |

Ölçüm (30 gün, bütün ağ): haritada aynı anda ortalama tür sayısı yazın 1,9 → 3,6, kışın 3,1 → 4,9; yavaşlatan olay 4,4 → 4,7 (yaz) ve 7,2 → 7,7 (kış); toplam ek sürüş 191 → 148 dk (yaz) ve 411 → 394 dk (kış). Yani yollar daha çeşitli, daha yavaş değil.

Beş yeni tür her yerde "olay"dır (yalnız `clear_road` değildir): `upcomingEvent`, `rerouteDelivery` ve günlük görev koşulları aynen işler. İstemci bilmediği türü genel olay ikonuyla gösterir. Para kuralı değişmez; yeni callable ve hata kodu yoktur.

## Görev 8 eki — Gerçek zamanlı ek süre: `routeOptions[].activeEvents`, `events[].extraMs` (21 Aralık 2026)

Durum: **APPROVED** (sahip, 21 Aralık 2026). Neden: oyuncu rota süresini gerçek zamanla görüyordu ("3dk 21sn", `durationMs`), olay gecikmesini ise sürüş dakikasıyla ("+1sa 30dk", `extraMinutes`); "3 dakikalık yolda 1,5 saat gecikme mi?" sorusu doğuyordu. İstemci dakikayı ms'e çevirmez (oyun kuralı kopyalanmaz); ms değerini sunucu verir. Yalnız alan eklenir: `protocolVersion` 1, istekler, komutlar, para ve süre kuralları, politika hash'leri ve katalog belgeleri değişmez. Yeni callable ve hata kodu yoktur.

### `getMyContracts`: `routeOptions[].activeEvents`

```json
"activeEventIds":["ev-493000-e-81-14"],"activeEvents":[{"eventId":"ev-493000-e-81-14","extraMs":72000}]
```

- Rota seçimli (v3+) her seçenek `activeEvents` taşır. Olaylar ve sıraları `activeEventIds` ile aynıdır (seçeneğin kenar sırası); `activeEventIds` aynen kalır.
- `extraMs = extraMinutes × msPerDriveMinute`. `msPerDriveMinute` **o sözleşmenin** pinlenmiş `routeChoice.msPerDriveMinute` değeridir (v3 katalogunda 600, v4–v9'da 800). `extraMinutes` olayın DTO'daki değeridir (`clear_road`'da alt sınırla kırpılmış ve negatif); bu yüzden `clear_road`'da `extraMs` de negatiftir.
- Bu bir önizlemedir: gerçek gecikme §4'teki gibi araç kenara girdiği anda belirlenir ve teslimatın `plan.delays[].extraMs` alanında görünür; olay o ana kadar biterse gecikme hiç uygulanmaz.
- Olaysız seçenekte `[]`. Rota seçimi olmayan sözleşmede `routeOptions` gibi bu alan da yoktur.

### `getMyRoadEvents`: `events[].extraMs` (yeni işler için)

- Dünya özetindeki her olay `extraMs` taşır: `extraMinutes × msPerDriveMinute`, burada `msPerDriveMinute` **yeni tekliflerin** kataloğununkidir (`generateCompanyContractOffers`'ın kullandığı katalog; bugün `lc_dev_contract_v9`, 800). Haritadaki olay etiketi bu değeri gösterir.
- Daha eski bir katalogdan çıkmış sözleşme ve teslimatın ek süresi farklı olabilir. Sözleşmenin kendi değeri `routeOptions[].activeEvents[].extraMs`, teslimatın kendi değeri `plan.delays[].extraMs` (uygulanmış) ve `upcomingEvent.continueArrivalDeltaMs` (önizleme) alanlarındadır.
- Yeni teklif kataloğu değişirse bu değer onunla birlikte değişir; sunucudaki sabit ile kataloğun değeri birim testiyle eşit tutulur.
- `onMyRoutes` ve olayın öteki alanları değişmez.

### İstemci

- Ek süre her yerde rota süresiyle aynı biçimlendiriciden yazılır (ms → "54sn", "1dk 12sn"); `clear_road` kazancı eksiyle ("−12sn"). Alan yoksa süre yazılmaz; istemci dakikadan çevirmez.
- Rota değiştirme seçeneklerinin başlığı sürüş dakikası yerine seçeneğin `expectedArrivalAt` değerinden "Varışa X" geri sayımıdır (sunucu saatine göre); yeni alan gerekmez.

### Canlı ortam

`getMyContracts` canlı listededir, yeni alan isteğe bağlıdır ve eski istemci onu yok sayar. `getMyRoadEvents` `LIVE_CLOSED_CALLABLES`'ta kalır.

## Mantıklı dünya eki — `road_events_v5` (26 Aralık 2026)

Durum: FINAL, plan ve sayılar sahip onaylı (26 Aralık). Aynı on tür; değişen yalnız **ne zaman ve nerede** çıktıkları. `lc_dev_contract_v12` sabitler (CONTRACT_CONTRACT). v1–v4 satırları, özetleri ve onlara bağlı sözleşme ve teslimatlar değişmez.

### Saat

- Her türün olasılığı Türkiye saatine göre ağırlıklıdır (`hoursPct`: hafta içi, varsa cuma, hafta sonu; UTC+3 sabit). Yoğun trafik iş giriş ve çıkışında, düğün konvoyu cuma akşamı ve hafta sonu, sürü gündüz, yol çalışması mesai saatlerinde, sis sabaha karşı, fırtına öğleden sonra daha sıktır.
- `noRepeatBuckets: 6`: bir yolda aynı tür olay 6 saat içinde yeniden çıkmaz.

### Bölge

- Kar, sis ve fırtına tek yolda değil bir **ilin çevresinde** çıkar (`roadWeatherModel.ts`): zar il merkezi ve saat başınadır, yarıçap içindeki yolların %85'i aynı başlangıç ve bitişi paylaşır. Kar bölgeye göre ağırlıklıdır (Doğu Anadolu en çok, Akdeniz en az).

| Tür | Yarıçap | Süre | Ek süre (sürüş dk) | Dağ geçidinde |
| --- | --- | --- | --- | --- |
| `snow` (kış) | 120 km | 120–240 dk | 10–25 | 40–75 |
| `fog` | 90 km | 60–180 dk | 8–15 | 15–25 |
| `storm` | 110 km | 45–120 dk | 10–20 | 15–30 |

### DTO

- `getMyRoadEvents` `events[]`: bölgeden gelen olayda isteğe bağlı `areaCityId` (il kimliği). Aynı `type`, `areaCityId` ve `endsAt` taşıyan satırlar tek havadır; istemci onları haritada tek resimle, "Yol durumu" listesinde tek satırla gösterir, süreleri **toplamaz**. Diğer olaylarda alan yoktur.
- Başka alan değişmez.

### Ölçüm (2500 sefer, oyuncular 08–24 arası)

| | v4 kış | v5 kış | v4 yaz | v5 yaz |
| --- | --- | --- | --- | --- |
| Geciken sefer | %20,6 | %28,8 | %13,7 | %20,2 |
| Gecikince ortalama ek süre | 47 sn | 29 sn | 27 sn | 21 sn |
| Sefer başına ek süre | 9,7 sn | 8,4 sn | 3,7 sn | 4,2 sn |
| Haritada aynı anda olay (ortanca / en çok) | 8 / 19 | 14 / 46 | 5 / 13 | 8 / 35 |

Yani yolda daha sık bir şey olur, ama her biri daha kısa sürer; toplam gecikme aynı kalır.
