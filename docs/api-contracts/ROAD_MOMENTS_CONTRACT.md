# ROAD_MOMENTS_CONTRACT — `road_moments_v2`: yolda bir tırın başına gelen küçük anlar

Durum: **FINAL, 27 Aralık 2026: kurallar, sayılar ve ekranlar sahip onaylı.** Sahibin sözü: "her şeyin bir bedeli olması lazım". `road_moments_v1` (26 Aralık, dört tür, bedelsiz "devam et" cevapları) hiç canlıya çıkmadan yerini `road_moments_v2`'ye bıraktı. Yalnız emülatör (`demo-logisticore-local`); production/deploy BLOCK aynen geçerlidir ve `resolveRoadMoment` `LIVE_CLOSED_CALLABLES` listesindedir.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci an üretmez, sonucu tahmin etmez: sunucunun gönderdiği anı ve iki cevabı gösterir, "bu cevabı verdim" der. UID yalnız Auth context'inden gelir. `resolveRoadMoment` finansal komuttur: tek idempotency anahtarı, asla otomatik yeniden denenmez.

## 1. Özet

- Bazı teslimatlarda yolda tek bir an olur; sekiz tür vardır: yolda kalmış araç, düğün konvoyu, patlayan lastik, yol üstünde ek koli, kestirme yol, mola zamanı, gevşemiş yük, ucuz mazot. Oyuncunun iki cevabı vardır.
- **Her cevabın bir kazancı ve bir bedeli vardır** (süre, para, XP ya da şans); ikisi de dokunmadan önce düğmenin altında yazar. "Bir şey değişmez" diyen cevap yoktur.
- An, `startDelivery` anında **bir kez** belirlenir ve teslimat belgesinde saklanır (`roadMoment`). Rota değişikliği anı değiştirmez, yeniden zar atılmaz.
- **Cevap vermemenin cezası yoktur.** Cevaplanmayan an hiçbir şeyi değiştirmez: süre, ödeme ve XP aynı kalır. Oyuncu yokken kaybedilen bir şey olmaz.
- Para isteyebilen bir cevapta (şansı kötü giderse isteyecek olan da dahil) bakiye en kötü sonuca yetmezse komut reddedilir. Ret, şansın nasıl gideceğini ele vermez.
- Cevaptan **sonra** oyuncu öteki sürücülerin ne seçtiğini görür (§5a; 27 Aralık, sahip). Önceden gösterilmez, seçimi etkilemez.
- An Şirket Puanı vermez (COMPANY_SCORE_CONTRACT "Diğer hiçbir komut puan yazmaz").
- `road_events_v5`'in haritadaki yol olaylarından ayrıdır: yol olayı herkesin yolundadır, an tek bir tırın başına gelir.

## 2. Politika `road_moments_v2`

Kurallar kod sabitidir (`roadMomentsModel.ts`), özeti testle sabitlenir; değişiklik yeni kimlik ister.

| Kural | Değer |
| --- | --- |
| Çıkma olasılığı, son andan beri başlayan teslimat sayısına göre | 0: %0, 1: %40, 2: %60, 3 ve üstü: %100 |
| Günlük sınır | 8 an (Türkiye günü, sınır 21:00Z) |
| Açılma | yolculuğun %15–40'ı arasında |
| Kapanma | tır **son yola girdiğinde** |
| En kısa cevap süresi | 60 sn; yetmiyorsa açılma %15'e çekilir, o da yetmiyorsa an yoktur |
| Tek yollu teslimat | an yoktur |
| Aynı tür | son üç anın türü yeniden gelmez (başka uygun tür varsa) |
| Para yuvarlama | 10 LGC'ye aşağı, en az 100 LGC |

| Tür | Ağırlık | Koşul | Cevap | Süre | Para (işin ödemesine oranla) | XP |
| --- | --- | --- | --- | --- | --- | --- |
| `stranded_car` | 2 | her yol | `help` | +30 sn | +%8 | 3 |
| | | | `tow` | 0 | −%2 | 8 |
| `convoy` | 3 | devlet yolu; cuma 17–23, hafta sonu 10–23 (Türkiye saati) | `join` | +30 sn | +%5 | 4 |
| | | | `overtake` | %60: −30 sn, yoksa +30 sn | 0 | 0 |
| `flat_tire` | 2 | her yol | `change` | +35 sn | +%4 | 6 |
| | | | `roadside` | −35 sn | −%4 | 0 |
| `extra_parcel` | 2 | varıştan önce geçilecek bir il merkezi var | `take` | +35 sn | +%12 | 1 |
| | | | `squeeze` | 0 | %60: +%10, yoksa −%6 | 0 |
| `shortcut` | 2 | devlet yolu | `shortcut` | %60: −40 sn, yoksa +40 sn | %60: +%3, yoksa 0 | 0 |
| | | | `toll` | −35 sn | −%4 | 0 |
| `rest_stop` | 2 | her yol | `tea` | +35 sn | 0 | 9 |
| | | | `coffee` | −30 sn | −%3 | 0 |
| `loose_load` | 2 | her yol | `tie` | +25 sn | +%5 | 3 |
| | | | `risk` | %65: −20 sn, yoksa 0 | %65: 0, yoksa −%6 | 0 |
| `cheap_fuel` | 2 | her yol | `queue` | +45 sn | +%12 | 0 |
| | | | `haggle` | %55: 0, yoksa +25 sn | %55: +%8, yoksa 0 | 0 |

Bir türün ilk cevabı vakti olana, ikincisi acelesi olana göredir: tırını hemen yeniden yola çıkarmayan oyuncu için birinci, hiç durdurmayan için ikinci cevap daha değerlidir. Bu denge testle sabittir (`roadMoments.unit.test.mjs`). Şanslı cevap XP vermez.

- Zar: `sha256("road_moments_v2|" + companyId + "|" + deliveryId + "|plan")`; şans: aynı biçimde `|luck`. İkisi de teslimata bağlıdır, dokunma anına bağlı değildir: beklemek ya da yeniden denemek sonucu değiştirmez.
- Kazanılan süre, tırın henüz girmediği yolların yarısını geçemez (hiçbir yol normal süresinin yarısından kısa sürmez); az kaldıysa `extraMs` küçülür.
- Ölçüm (27 Aralık, 30 gün, 20 şirket; günde 5 / 16 / 45 teslimat): 1,6 / 5,2 / 8,0 an. Hep en çok para veren cevap seçilirse iş geliri +%2,15 / +%2,15 / +%1,16, hep ikinci cevap seçilirse −%0,25 / −%0,28 / −%0,15. Aynı tür son üç an içinde hiç yinelenmedi. Cevap için ortanca süre ~160 sn.

## 3. Saklama

- `deliveries/{id}.roadMoment = {policy, type, opensAtMs, answer?}`; `answer = {choiceId, answeredAtMs, extraMs, rewardMinor, rewardXp, lucky?}` bir kez yazılır; `lucky` yalnız şanslı cevapta vardır ve zarla yeniden doğrulanır. Okumada kurallarla yeniden doğrulanır; uymayan belge okumayı reddeder.
- `v2Companies/{cid}/roadMoments/pace = {schemaVersion:1, policy, dayKey, today, sinceLast, recent}`: temponun kendisi; `recent` son en çok üç tür, yeniden eskiye. `startDelivery` transaction'ında okunur ve yazılır.
- Para `economyLedger`'a `road_moment` nedeni ve `roadmoment_<deliveryId>` kaynağıyla bir kez yazılır.
- `v2RoadMomentCrowd/{policy}_{type}_{0–4} = {schemaVersion:1, policy, type, counts:{<choiceId>: n}}`: bütün oyuncuların cevap sayısı (§5a). İçinde oyuncu, şirket ya da teslimat yoktur; hesap silinince değişmez.
- İstemci bu belgelere erişemez (default-deny).
- Bu ekten önce başlamış teslimatlarda alan yoktur; an da yoktur.

## 4. `getMyDeliveries`: `roadMoment`

Yalnız cevaplanabilir ya da cevaplanmış anlarda vardır; süresi geçmiş ve cevapsız an satırdan kalkar. İstemci bilmediği türü hiç göstermez.

```json
{"policy":"road_moments_v2","type":"extra_parcel","opensAt":"…Z","closesAt":"…Z","currency":"LGC","scale":2,"cityId":"tr-81-duzce",
 "choices":[{"choiceId":"take","extraMs":35000,"rewardMinor":"49000","rewardXp":1},
            {"choiceId":"squeeze","extraMs":0,"rewardMinor":"41000","rewardXp":0,"luckPct":60,"otherwiseMs":0,"otherwiseMinor":"-24000"}]}
```

- Alan `opensAt`'ten önce de gelir; istemci kendi sunucu saatine göre zamanı gelince gösterir (yeni okuma gerekmez).
- `rewardMinor` işaretli tam sayı metnidir. Şanslı cevap ayrıca `luckPct`, `otherwiseMs` ve `otherwiseMinor` taşır: `luckPct` olasılıkla `extraMs` ve `rewardMinor`, yoksa ötekiler olur.
- `extra_parcel` kolinin gideceği ili `cityId` ile söyler.
- Cevaplanınca `closesAt` ve `choices` yerine `answer {choiceId, answeredAt, extraMs, rewardMinor, rewardXp, lucky?}` gelir ve **tamamlanan teslimatta da kalır** (ödül kartındaki yol günlüğü).

## 5. `resolveRoadMoment`

İstek: standart komut zarfı, `payload` tam olarak `{deliveryId, choiceId}` (`choiceId`: `^[a-z]{2,16}$`).

Yanıt: `{deliveryId, type, choiceId, answeredAt, extraMs, rewardMinor, rewardXp, lucky?, currency, scale, balance, xp, level, expectedArrivalAt}`. Para, XP ve yeni varış aynı transaction'dadır.

| Kod | Ne zaman |
| --- | --- |
| `INVALID_ARGUMENT` | payload bozuk ya da bu türün böyle bir cevabı yok |
| `MOMENT_NOT_ACTIVE` | an yok, henüz açılmadı, süresi geçti ya da teslimat bitti |
| `MOMENT_ALREADY_RESOLVED` | zaten cevaplandı (başka anahtarla) |
| `INSUFFICIENT_FUNDS` | cevabın en kötü sonucuna bakiye yetmiyor |

Süre etkisi, cevaptan sonra girilen ilk yola eklenir; `expectedArrivalAt` ve düğüm saatleri buna göre döner. Cevaptan sonraki rota değişikliği bu süreyi korur.

## 5a. Öteki sürücüler ne seçti (`crowd`, 27 Aralık)

- Her cevap, cevabı yazan **aynı transaction**'da bir kez sayılır (tür başına 5 sayaç belgesi, teslimata göre seçilir; okunmadan artırılır, komutu bekletmez). Yeniden gönderilen aynı anahtar ikinci kez sayılmaz.
- `resolveRoadMoment` yanıtı, o türde en az **50** cevap varsa isteğe bağlı `crowd` taşır: `[{"choiceId":"help","pct":68},{"choiceId":"tow","pct":32}]`. Türün bütün cevapları kural sırasıyla vardır, toplam 100'dür; verilmiş bir cevap %0 görünmez. 50'den azsa alan yoktur ve istemci hiçbir şey göstermez: **uydurma ya da tahmini yüzde yoktur.**
- Sayılar sunucuda 10 dakika bellekte tutulur; oyuncunun kendi cevabı her zaman içindedir. Receipt'e yazılmaz, okunamazsa alan düşer, cevap yine geçerlidir.
- `getMyDeliveries` bu alanı taşımaz: yanıtı kaybolan cevapta yalnız sonuç gösterilir.
- Kural değişirse (yeni politika kimliği) sayım baştan başlar.

## 6. İstemci

- Cevabın sonucu yalnız receipt'ten ya da `getMyDeliveries`'ten gösterilir. Yanıt kaybolursa komut yeniden gönderilmez: teslimatlar okunur, `answer` varsa sonuç gösterilir, yoksa "cevap gitmedi" denir; oyuncunun ikinci dokunuşu aynı anahtarı taşır.
- `crowd` sonuç kartının altında tek satırdır: bir cümle (çoğunluk / ikiye bölünmüş, %45–55 / azınlık), oyuncunun cevabının yüzdesi, bölünmüş çubuk ve kalan yüzde. Bozuk ya da eksik alan hiç gösterilmez. Örnek veride (demo) yalnız editörde ve geliştirme build'inde örnek yüzde vardır.
- `MOMENT_NOT_ACTIVE`: "Bu an geçti, yolculuk olduğu gibi sürüyor."
- Kartı kapatmak hiçbir şey göndermez; tırın üstündeki işaret an bitene kadar kalır ve kartı geri getirir.
- Analitik: `road_moment` (`event_type`, `choice`, `sent`; kart kapatılınca `choice` = `ignore`), gönderim `AnalyticsUpload.Enabled` kapalıyken yoktur.

## 7. Canlı ortam

`resolveRoadMoment` `LIVE_CLOSED_CALLABLES`'tadır ve canlı geçişte sahiple birlikte açılır. Kapalıyken anlar okunur ama cevaplanamaz; bu yüzden canlıda `getMyDeliveries` ile **aynı anda** açılmalıdır.
