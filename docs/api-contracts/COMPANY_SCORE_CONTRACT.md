# LogistiCore — Company Score Contract (Şirket Puanı)

Durum: **IMPLEMENTED / LOCAL-ONLY** (10 Aralık 2026, Gün 6). Tek proje `demo-logisticore-local`; production/deploy/migration **BLOCK** devam eder. Bütün sayılar **CANDIDATE**'tir (denge sırasında değişebilir; her değişiklik yeni `scoreVersion`). Plan ve gerekçe: [docs/backend/COMPANY_SCORE_PLAN.md](../backend/COMPANY_SCORE_PLAN.md). Kaynak kararlar: `docs/design/yil-sonu-plani.md` "Şirket Puanı", "8 Aralık kararları", 10 Aralık kapsam kararı (CLAUDE.md).

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. Şirket Puanı yalnız backend'de, puanı değiştiren domain komutunun **kendi transaction'ında** hesaplanır ve yazılır. İstemci puan, delta, hafta anahtarı, bileşen veya sıra göndermez; hiçbir komut payload'ı yeni alan almaz. Ayrı puan komutu, cron, trigger veya istemci submit'i yoktur.

## 0. Kapsam (v2.0 / v2.1)

| | v2.0 (bu sözleşme) | v2.1 |
|---|---|---|
| Toplam (kalıcı) Şirket Puanı | IMPLEMENTED | — |
| Haftalık puan birikimi (şirket başına hafta toplamı) | IMPLEMENTED (yalnız yazılır) | sıralamada kullanılır |
| Haftalık sıralama tablosu / leaderboard callable | **YOK** | DEFERRED (`getWeeklyLeaderboard`, index, sezon kapanışı, görünen ad politikası) |
| Teslimat sonuç kartı "Puan" kutusu | IMPLEMENTED (`companyScore.delta`) | — |
| Reputation bileşeni | 0 (v2'de reputation yok; ECONOMY_CONTRACT DEFERRED) | DEFERRED |
| Gecikme / başarısızlık cezası | 0 (v2.0'da teslimat süresi aşımı ve başarısızlık yok) | DEFERRED |

v2.0 istemcisi haftalık tablo yerine "Haftalık sıralama yeni sezonla Ocak'ta dönüyor" duyurusunu gösterir (istemci metni; backend alanı yoktur).

## 1. Formül (scoreVersion 1)

Eski repo `leaderboardScore.ts` (v3) temel alındı: teslimat, ilerleme (seviye), varlık (filo + tesis), finans (kasa), reputation, cezalar; her bileşen tavanlı, yeni oyuncu 0'dan başlar. v2 farkları:

- Puan **anlık görüntü değil, olayla biriken** değerdir. Bileşenler monotondur (yalnız artar); bu yüzden toplam asla düşmez ("kalıcı").
- **Tamamı integer** (safe integer, ara işlemler BigInt `isqrt`); float `ln/sqrt` yoktur. Para girdileri minor unit'tir; ölçekleme `floor(minor / 10^scale)` ile major LGC'ye yapılır.
- Kurallar kod sabitidir (`functions/src/companyScoreModel.ts`, `SCORE_RULES`); `rulesHash = sha256(canonicalJson(SCORE_RULES))` her puan belgesine yazılır ve okumada doğrulanır. Kural değişikliği = yeni `scoreVersion` + yeni hash; eski belgeler fail-closed olur (yalnız emülatör; migration yok).

`isqrt(n)` = `floor(√n)` (BigInt Newton). `sqrtMilli(n)` = `isqrt(n × 1 000 000)` = `floor(1000·√n)`.

### 1.1 Teslimat (`delivery`, tavan 60 000)

Her başarılı `claimDeliveryReward` için:

```
deliveryPoints = min(1000, floor(10 × sqrtMilli(distanceKm) × cargoBps × statusBps / (1000 × 10000 × 10000)))
```

- `distanceKm` = pinlenmiş sözleşme şartlarındaki `route.distance` (KGM il merkezi mesafesi). Karekök azalan getiri sağlar: uzun rota daha çok, ama doğrusal olmayan puan verir.
- Yük zorluğu `cargoBps`: genel 10000 (1,0) / elektronik 12000 (1,2) / soğuk 13000 (1,3) / ağır 15000 (1,5). Sınıf: `terms.coldChain === true` → soğuk; `cargo.capability` `electronics` → elektronik; `heavy_haul` veya `heavy` → ağır; diğer her şey genel. Birden çok sınıf uyarsa en büyüğü.
- Teslim durumu `statusBps`: zamanında 10000 (1,0) / geç 6000 (0,6). v2.0'da teslimat son tarihi olmadığından her claim zamanındadır.
- Bileşen = `min(60000, Σ deliveryPoints)`. Teslimatın sonuç kartındaki katkısı tavan sonrası gerçek artıştır.

Dev dünyası örnekleri (Ankara çıkışlı): Ankara–Bursa 385 km genel → **196**; Ankara–İstanbul 453 km → **212**; Ankara–Adana 491 km soğuk → **288**; Ankara–Antalya 542 km soğuk → **302**.

### 1.2 İlerleme (`progression`, tavan 20 000)

```
progression(L) = min(20000, 300 × (L − 1) + floor(200 × sqrtMilli(L − 1) / 1000))
```

Seviye 1 → 0, 2 → 500, 3 → 882, 5 → 1600, 10 → 3300. Her puan olayında trusted progression seviyesinden yeniden hesaplanır ve en yüksek görülen seviye saklanır (seviye düşmez). Seviye atlatan teslimatın sonuç kartı katkısı bu artışı da içerir.

### 1.3 Varlık (`assets`, tavan 24 000)

```
assetPoints(valueMinor) = floor(8 × sqrtMilli(floor(valueMinor / 10^scale)) / 1000)
assets = min(24000, assetPoints(facilityValue) + assetPoints(fleetValue))
```

- `facilityValue` = tesiste tamamlanıp `claimStructureCompletion` ile claim edilmiş yapıların (ek rampa, soğuk oda) pinlenmiş LGC fiyatları toplamı. Başlangıç tesisi (2 sabit rampa) 0'dır. Örnek: 1. ek rampa 15 500 LGC → 995; + soğuk oda 24 800 LGC → toplam 40 300 LGC → 1605.
- `fleetValue` = `buyVehicle` ve `acquireTrailer` ile LGC'yle satın alınan varlıkların katalog fiyatları toplamı. Başlangıç tırı/sürücüsü 0'dır. `hireDriver` (personel), `openWarehouse`/`upgradeWarehouse` (eski v1 depo modeli) puan vermez.
- İptal edilen inşaat puan almaz (yalnız tamamlanma claim'i sayılır). Araç satışı v2.0'da yoktur.

### 1.4 Finans (`finance`, tavan 8 000)

```
cashCurve(M) = floor(7 × sqrtMilli(min(M, 80000)) / 1000) + floor(2 × sqrtMilli(max(0, M − 80000)) / 1000)
finance = min(8000, max(0, cashCurve(peakNetWorthMajor) − cashCurve(startingBalanceMajor)))
```

- **Net değer** = cüzdan bakiyesi − açık banka borcu (kalan anapara + kalan ücret). Kredi çekmek net değeri artırmaz (anti-abuse).
- Yalnız `claimDeliveryReward` sonrasında (bakiye ve banka geri ödemesi uygulanmış hâliyle) ölçülür; en yüksek görülen net değer (`peakNetWorth`) saklanır. Harcama (inşaat, araç) finansı düşürmez; varlık bileşeni artar.
- Başlangıç bakiyesi (15 000 LGC) baseline'dır: yeni oyuncu 0 alır.

### 1.5 Reputation ve cezalar

`reputation = 0`, `penalty = 0` (alanlar ayrılmıştır). Eski formüldeki geç teslim (−110) / başarısız teslim (−320) cezaları, v2'de teslimat süresi aşımı ve başarısızlık eklendiğinde yeni `scoreVersion` ile gelir; toplam o zaman da 0'ın altına inmez.

### 1.6 Toplam

```
total = delivery + progression + assets + finance + reputation − penalty   (0 ≤ total ≤ 112 000)
```

## 2. Hafta

- Hafta sınırı **Pazartesi 00:00 UTC+3** (Türkiye saati; günlük görev gün sınırıyla aynı ofset). Yarı açık aralık `[weekStartsAt, weekEndsAt)`.
- `weekKey` = (server saati + 3 saat) anının ISO-8601 haftası, `"YYYY-Www"` (ör. `"2026-W50"`). Anahtar yalnız trusted server saatinden türetilir.
- **Haftalık puan** = o hafta içinde puan olaylarının ürettiği toplam artışların toplamı (tüm bileşenler). Yeni haftanın ilk olayı haftalık puanı sıfırdan başlatır. Olay yoksa o hafta için belge yoktur.
- v2.1 sıralaması `scoreWeeks` belgelerinden (`weekKey` eşitliği, `weekly DESC, companyId ASC`) okunacaktır; v2.0'da query/index/callable yoktur.

## 3. Saklama (Rules: default-deny, istemci doğrudan okuyamaz/yazamaz)

- `v2Companies/{companyId}/state/companyScore` (şirket başına tek belge; ilk puan olayında oluşturulur):
  `schemaVersion:1, companyId, scoreVersion:1, rulesHash, inputs:{deliveryPoints, deliveries, level, facilityValue, fleetValue, peakNetWorth}, components:{delivery, progression, assets, finance, reputation, penalty}, total, weekKey, weekly, weekEvents, events, updatedAt`. `weekly`/`weekEvents` yalnız `weekKey` haftasına aittir.
  Okumada `exact` şema + `components`/`total` girdilerden yeniden hesaplanıp eşitlik doğrulanır; uyuşmazlık `FAILED_PRECONDITION`.
- `v2Companies/{companyId}/scoreLedger/{operationId}` create-only; `operationId = sha256(companyId:source)` (ekonomi ledger'ıyla aynı türetim, ayrı koleksiyon):
  `schemaVersion:1, companyId, operationId, source, reason ("delivery"|"facility"|"fleet"), delta, deliveryPoints, totalAfter, weekKey, weeklyAfter, scoreVersion, committedAt`.
- `v2Companies/{companyId}/scoreWeeks/{weekKey}` (v2.1 sıralaması için hafta toplamı):
  `schemaVersion:1, companyId, weekKey, weekStartsAt, weekEndsAt, weekly, totalAfter, events, scoreVersion, updatedAt`.

Kaynaklar (`source`): `delivery_{deliveryId}`, `facility_complete_{structureId}`, `commerce_{acquisitionId}` (ekonomi claim kaynaklarıyla aynı).

## 4. Puan olayları (aynı transaction)

| Komut | reason | Değişen girdiler |
|---|---|---|
| `claimDeliveryReward` | `delivery` | `deliveryPoints`, `deliveries`, `level`, `peakNetWorth` |
| `claimStructureCompletion` | `facility` | `facilityValue` (claim edilmiş yapılardan yeniden), `level` |
| `buyVehicle`, `acquireTrailer` | `fleet` | `fleetValue += price`, `level` |

Her olay okuma fazında `state/companyScore`, `scoreLedger/{operationId}` (yokluğu) ve gerekiyorsa banka durumunu okur; yazma fazında puan belgesini, ledger satırını ve hafta belgesini yazar (+2/3 okuma, +3 yazı). Domain komutu başarısızsa puan da yazılmaz. Sıfır artışlı olay (tavan) da ledger'a yazılır (kanıt).

Diğer hiçbir komut puan yazmaz: personel, kredi al/öde, çevrimdışı kazanç, günlük ödül, giriş ödülü, inşaat iptali/iadesi, reklam ödülleri ve gelecekteki Altın harcamaları (hızlandırma dahil). **Altınla alınan hiçbir şey doğrudan puan vermez**; Altın sistemi geldiğinde Altın'la ödenen bir satın alma `fleet`/`facility` puan olayı üretmez.

## 5. İstemciye açılış

### 5.1 `claimDeliveryReward` sonucu — ek alan

```json
"companyScore": {"scoreVersion":1, "delta":1174, "deliveryPoints":196, "total":1174, "weekly":1174, "weekKey":"2026-W50"}
```

- `delta` = bu teslimatın Şirket Puanı katkısı (teslimat puanı + bu claim'le gelen seviye/finans artışı). **Sonuç kartındaki "Puan" kutusu bunu gösterir.** `deliveryPoints` yalnız teslimat bileşenine eklenen kısımdır.
- Örnek dev oyuncu seed'inin ilk teslimatıdır (seviye 3'te ilk puan olayı): 196 teslimat + 882 ilerleme + 96 finans. Seviye 1'deki yeni bir oyuncunun Ankara–Bursa teslimatı `delta:196` (+ varsa finans artışı) alır.
- Sayılar JSON number (safe integer). Idempotent replay özgün değerleri döndürür (BACKEND-03 receipt).
- Aynı `companyScore` nesnesi `claimStructureCompletion` sonucuna ve `buyVehicle`/`acquireTrailer` sonucuna da eklenir (`deliveryPoints` orada 0).

### 5.2 `getMyDeliveries` completed item — ek alan

`companyScoreDelta`: number veya `null`. Kaynak `scoreLedger` satırıdır, okumada yeniden hesaplanmaz. Active item'da ve Şirket Puanı'ndan önce tamamlanmış teslimatlarda `null`.

### 5.3 `getMyCompanyState` — ek alan (yeni callable yok)

`hasCompany:true` sonucuna `companyScore` eklenir; istek değişmez (`{"protocolVersion":1}`):

```json
"companyScore": {
  "scoreVersion":1, "total":1174, "weekly":1174, "weekKey":"2026-W50",
  "weekStartsAt":"2026-12-06T21:00:00.000Z", "weekEndsAt":"2026-12-13T21:00:00.000Z",
  "components":{"delivery":196,"progression":882,"assets":0,"finance":96,"reputation":0,"penalty":0},
  "deliveries":1, "leaderboard":"deferred_v2_1"
}
```

- `companyScore` yalnız `economyReady:true` iken döner (ekonomi kurulmadan alan yoktur). Puan belgesi yoksa (yeni oyuncu) bütün sayılar 0'dır. Saklanan `weekKey` güncel hafta değilse `weekly` 0 döner (geçmiş hafta toplamı `scoreWeeks`'te kalır).
- `leaderboard:"deferred_v2_1"`: haftalık tablo v2.0'da yoktur; istemci duyuruyu gösterir.
- `companyScore` yalnız trusted UID'nin kendi şirketi içindir; başka şirketin puanı okunamaz.

İstemci yanıtlardaki bilinmeyen alanları tolere eder; eski istemciler etkilenmez.

## 6. Idempotency ve tutarlılık

- Komut tekrarları BACKEND-03 receipt'iyle özgün sonucu döndürür; puan ikinci kez yazılmaz.
- Bir `source` en çok bir kez puanlanır: `scoreLedger/{operationId}` önceden varsa transaction `FAILED_PRECONDITION` ile durur. Domain'in kendi tekillik kontrolleri (delivery claim, structure `xpClaimed`, offer `consumed`) ilk savunmadır.
- Puan belgesi transaction içinde okunup yazıldığından eşzamanlı olaylar Firestore tarafından serileştirilir.

## 7. Anti-abuse

- İstemci hiçbir puan girdisi gönderemez; payload'lar değişmedi (strict allowlist).
- Puan yalnız server tarafından doğrulanmış olaylardan gelir: settle edilmiş teslimat (pinlenmiş mesafe/yük), katalog fiyatlı LGC satın alma, süresi dolmuş ve claim edilmiş inşaat.
- Kredi kasayı şişiremez (net değer = bakiye − borç); harca-geri al döngüsü yoktur (inşaat iptali puan almaz, araç satışı yok).
- Teslimat başına 1000 ve bileşen tavanları; sözleşme havuzu kotası haftalık hızı sınırlar.
- Başlangıç paketi (bakiye, seviye 1, tır, sürücü, 2 rampa) 0 puandır.
- Rate limit / App Check DEFERRED (mevcut backend politikası).

## 8. Durum

IMPLEMENTED (emülatör): formül v1, puan/ledger/hafta belgeleri, üç olay, üç okuma alanı, dev oyuncu seed'i. DEFERRED (v2.1+): haftalık sıralama callable'ı ve index, sezon kapanışı/ödüller, görünen ad politikası, reputation, gecikme/başarısızlık cezaları, Altın. **Production/deploy BLOCK.**
