# ROAD_MOMENTS_CONTRACT — `road_moments_v1`: yolda bir tırın başına gelen küçük anlar

Durum: **FINAL, 26 Aralık 2026: plan, sayılar ve ekranlar sahip onaylı.** Yalnız emülatör (`demo-logisticore-local`); production/deploy BLOCK aynen geçerlidir ve `resolveRoadMoment` `LIVE_CLOSED_CALLABLES` listesindedir.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci an üretmez, sonucu tahmin etmez: sunucunun gönderdiği anı ve iki cevabı gösterir, "bu cevabı verdim" der. UID yalnız Auth context'inden gelir. `resolveRoadMoment` finansal komuttur: tek idempotency anahtarı, asla otomatik yeniden denenmez.

## 1. Özet

- Bazı teslimatlarda yolda tek bir an olur: yolda kalmış araç, düğün konvoyu, patlayan lastik, yol üstünde ek koli. Oyuncunun iki cevabı vardır.
- An, `startDelivery` anında **bir kez** belirlenir ve teslimat belgesinde saklanır (`roadMoment`). Rota değişikliği anı değiştirmez, yeniden zar atılmaz.
- **Ceza yoktur.** Cevaplanmayan an hiçbir şeyi değiştirmez: süre, ödeme ve XP aynı kalır. Oyuncu yokken kaybedilen bir şey olmaz.
- Para isteyen tek cevap yol yardımıdır; bedeli düğmenin altında yazar ve bakiye yetmezse komut reddedilir.
- An Şirket Puanı vermez (COMPANY_SCORE_CONTRACT "Diğer hiçbir komut puan yazmaz").
- `road_events_v5`'in haritadaki yol olaylarından ayrıdır: yol olayı herkesin yolundadır, an tek bir tırın başına gelir.

## 2. Politika `road_moments_v1`

Kurallar kod sabitidir (`roadMomentsModel.ts`), özeti testle sabitlenir; değişiklik yeni kimlik ister.

| Kural | Değer |
| --- | --- |
| Çıkma olasılığı, son andan beri başlayan teslimat sayısına göre | 0: %0, 1: %40, 2: %60, 3 ve üstü: %100 |
| Günlük sınır | 8 an (Türkiye günü, sınır 21:00Z) |
| Açılma | yolculuğun %15–40'ı arasında |
| Kapanma | tır **son yola girdiğinde** |
| En kısa cevap süresi | 60 sn; yetmiyorsa açılma %15'e çekilir, o da yetmiyorsa an yoktur |
| Tek yollu teslimat | an yoktur |
| Aynı tür | art arda iki kez gelmez (başka uygun tür varsa) |
| Para yuvarlama | 10 LGC'ye aşağı, en az 100 LGC |

| Tür | Ağırlık | Koşul | Cevap | Süre | Para (işin ödemesine oranla) | XP |
| --- | --- | --- | --- | --- | --- | --- |
| `stranded_car` | 2 | her yol | `help` | +30 sn | +%8 | 3 |
| | | | `pass` | 0 | 0 | 0 |
| `convoy` | 3 | devlet yolu; cuma 17–23, hafta sonu 10–23 (Türkiye saati) | `join` | +15 sn | +%4 | 4 |
| | | | `overtake` | %60: −25 sn, yoksa +15 sn | 0 | 0 |
| `flat_tire` | 2 | her yol | `change` | +30 sn | +%6 | 2 |
| | | | `roadside` | −25 sn | −%4 | 0 |
| `extra_parcel` | 2 | varıştan önce geçilecek bir il merkezi var | `take` | +35 sn | +%12 | 2 |
| | | | `skip` | 0 | 0 | 0 |

- Zar: `sha256("road_moments_v1|" + companyId + "|" + deliveryId + "|plan")`; şans: aynı biçimde `|luck`. İkisi de teslimata bağlıdır, dokunma anına bağlı değildir: beklemek ya da yeniden denemek sonucu değiştirmez.
- Kazanılan süre, tırın henüz girmediği yolların yarısını geçemez (hiçbir yol normal süresinin yarısından kısa sürmez); az kaldıysa `extraMs` küçülür.
- Ölçüm (26 Aralık, 30 gün, 20 şirket): teslimatların ~%32'sinde an var. Günde 5 / 16 / 45 teslimatta 1,6 / 5,2 / 8,0 an; iş gelirine etkisi +%2,85 / +%2,89 / +%1,58. Cevap için ortanca süre ~160 sn.

## 3. Saklama

- `deliveries/{id}.roadMoment = {policy, type, opensAtMs, answer?}`; `answer = {choiceId, answeredAtMs, extraMs, rewardMinor, rewardXp}` bir kez yazılır. Okumada kurallarla yeniden doğrulanır; uymayan belge okumayı reddeder.
- `v2Companies/{cid}/roadMoments/pace = {schemaVersion:1, policy, dayKey, today, sinceLast, lastType}`: temponun kendisi. `startDelivery` transaction'ında okunur ve yazılır.
- Para `economyLedger`'a `road_moment` nedeni ve `roadmoment_<deliveryId>` kaynağıyla bir kez yazılır.
- İstemci bu belgelere erişemez (default-deny).
- Bu ekten önce başlamış teslimatlarda alan yoktur; an da yoktur.

## 4. `getMyDeliveries`: `roadMoment`

Yalnız cevaplanabilir ya da cevaplanmış anlarda vardır; süresi geçmiş ve cevapsız an satırdan kalkar. İstemci bilmediği türü hiç göstermez.

```json
{"policy":"road_moments_v1","type":"flat_tire","opensAt":"…Z","closesAt":"…Z","currency":"LGC","scale":2,
 "choices":[{"choiceId":"change","extraMs":30000,"rewardMinor":"18000","rewardXp":2},
            {"choiceId":"roadside","extraMs":-25000,"rewardMinor":"-12000","rewardXp":0}]}
```

- Alan `opensAt`'ten önce de gelir; istemci kendi sunucu saatine göre zamanı gelince gösterir (yeni okuma gerekmez).
- `rewardMinor` işaretli tam sayı metnidir. `overtake` ayrıca `luckPct` ve `otherwiseMs` taşır.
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
| `INSUFFICIENT_FUNDS` | yol yardımının bedeline bakiye yetmiyor |

Süre etkisi, cevaptan sonra girilen ilk yola eklenir; `expectedArrivalAt` ve düğüm saatleri buna göre döner. Cevaptan sonraki rota değişikliği bu süreyi korur.

## 6. İstemci

- Cevabın sonucu yalnız receipt'ten ya da `getMyDeliveries`'ten gösterilir. Yanıt kaybolursa komut yeniden gönderilmez: teslimatlar okunur, `answer` varsa sonuç gösterilir, yoksa "cevap gitmedi" denir; oyuncunun ikinci dokunuşu aynı anahtarı taşır.
- `MOMENT_NOT_ACTIVE`: "Bu an geçti, yolculuk olduğu gibi sürüyor."
- Kartı kapatmak hiçbir şey göndermez; tırın üstündeki işaret an bitene kadar kalır ve kartı geri getirir.
- Analitik: `road_moment` (`event_type`, `choice`, `sent`; kart kapatılınca `choice` = `ignore`), gönderim `AnalyticsUpload.Enabled` kapalıyken yoktur.

## 7. Canlı ortam

`resolveRoadMoment` `LIVE_CLOSED_CALLABLES`'tadır ve canlı geçişte sahiple birlikte açılır. Kapalıyken anlar okunur ama cevaplanamaz; bu yüzden canlıda `getMyDeliveries` ile **aynı anda** açılmalıdır.
