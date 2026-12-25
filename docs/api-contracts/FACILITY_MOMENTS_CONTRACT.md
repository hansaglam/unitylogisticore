# FACILITY_MOMENTS_CONTRACT — `facility_moments_v2`: tesiste dokunup çözülen küçük anlar

Durum: **FINAL** (20 Aralık 2026). Tasarım [canli-yollar-tesis-anlari.md](../design/canli-yollar-tesis-anlari.md) §7 (sahip onaylı, 20 Aralık), uygulama planı `docs/superpowers/plans/2026-12-20-canli-yollar-tesis-anlari.md` Görev 5, 6 ve 10. Yalnız emulator (`demo-logisticore-local`); **production/deploy/migration BLOCK devam eder.** Sayılar adaydır (ekonomi turu ayarlar); her kural değişikliği yeni politika kimliği ister.

**v2 (25 Aralık 2026, sahibin "arıza" kararı):** iki arıza eklendi (`door_stuck`, `forklift_fault`) ve aynı anda açık anların türleri birbirinden farklı oldu (§2.2). Günlük sınır, süre, dilim, saklama ve eski türlerin ödülleri aynıdır; günlük tavan değişmez (900 LGC + 30 XP). `momentId` biçimi aynı kaldığı için v1 ile ödenmiş an yeniden ödenmez. v1 hiçbir canlı ortamda açılmadı. Arıza ödülleri (150 LGC + 5 XP) aynı gün sahip tarafından onaylandı.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci an üretmez: yalnız sunucunun okuduğu anları çizer ve "bu anı çöz" der. An programı, etkinlik, ödül, günlük sınır ve para sunucudadır. UID yalnız Auth context'inden gelir. `resolveFacilityMoment` finansal komuttur: tek idempotency anahtarı, istemci **asla otomatik yeniden denemez**.

## 1. Özet

- Anlar **saklanmaz**: yol olaylarıyla aynı yöntemle (ROUTE_CHOICE_CONTRACT §4) sunucu saatinden ve şirket kimliğinden sha256 ile deterministik hesaplanır. Aynı girdi → aynı anlar. İstemci saati hiçbir hesapta kullanılmaz.
- Yalnız **ödenen anlar** ve **günlük sayaç** yazılır.
- Anlar dekoratiftir: oyuncunun gerçek tırlarına, teslimatlarına ya da rampa doluluğuna bağlanmaz (sunucuda rampa başına yük durumu yoktur; tesisteki tır hareketi yalnız sunumdur). Yeni sunucu durumu eklenmez.
- Ceza yoktur: çözülmeyen an süresi dolunca kaybolur.
- Anlar Şirket Puanı vermez: `resolveFacilityMoment` puan olayı yazmaz (COMPANY_SCORE_CONTRACT "Diğer hiçbir komut puan yazmaz" kuralı); yalnız LGC + XP verir.

## 2. Politika `facility_moments_v2`

Kurallar kod sabitidir; politika kimliği ve kural nesnesinin sha256 özeti (`policyHash`) kodla sabitlenir. Değişiklik yeni kimlik ister.

| Kural | Değer (aday) |
| --- | --- |
| Dilim (`bucketMs`) | 20 dk (1 200 000 ms) |
| An türleri (sıra) | `pallet_tipped`, `truck_at_gate`, `staff_break`, `door_stuck`, `forklift_fault` |
| An etkin süresi | 30 dk |
| Aynı anda etkin an | en fazla 3 |
| Günlük ödüllü çözüm sınırı (`dailyLimit`) | 6 |
| Gün | Türkiye günü, sınır **21:00:00.000Z** (DAILY_QUESTS_CONTRACT §2 ile aynı `dayKey`) |
| Ödül `pallet_tipped`, `door_stuck`, `forklift_fault` | 150 LGC (`15000` minor) + 5 XP |
| Ödül `truck_at_gate`, `staff_break` | 100 LGC (`10000` minor) + 3 XP |

Ödüller LGC minor unit (scale 2) olarak sabittir. Şirketin ekonomisi başka bir para birimi ya da ölçekteyse okuma ve komut `FAILED_PRECONDITION` verir (fail-closed).

### 2.1 Durum filtresi

Bir tür yalnız tesisin **şu anki** sunucu durumu uygunsa çıkar (yeni durum eklenmez; tesis ve personel okumalarındaki değerler):

| Tür | Koşul | Bağlantı noktası (`anchor`) |
| --- | --- | --- |
| `pallet_tipped` | teslim alınmış rampa ≥ 1 **ve** `forklift_operator` ≥ 1 | `{kind:"ramp", index}`; `index` 0..`loadingDocks`−1 |
| `truck_at_gate` | her tesiste | `{kind:"gate", index:0}` |
| `staff_break` | personel ≥ 1 | `{kind:"staff", index}`; `index` 0..personel−1, işe alım sırasıyla (`hireSeq` artan) |
| `door_stuck` | teslim alınmış rampa ≥ 1 | `{kind:"ramp", index}`; `index` 0..`loadingDocks`−1 |
| `forklift_fault` | teslim alınmış rampa ≥ 1 **ve** `forklift_operator` ≥ 1 | `{kind:"ramp", index}`; `index` 0..`loadingDocks`−1 |

- Arızalar da dekoratiftir: takılan kapı rampayı, bozulan forklift yüklemeyi durdurmaz; onarılmazsa bir şey kaybedilmez. İstemci `door_stuck` için o rampanın kapısını yarı yolda takılı gösterir, `forklift_fault` için bahçede ayrı bir forklift çizer.
- Ramp `index`'i oyuncuya gösterilmez. İstemci devrilen paleti her `index` için aynı açık yere, binanın önüne çizer (24 Aralık): iki rampa arasındaki palet, yanaşmış tırın arkasında kalıyordu.
- "Teslim alınmış rampa" = `facilityCapacity.loadingDocks` (FACILITY_CONTRACT §0.9: yalnız claim edilmiş yapılar; 2 sabit rampa dahil). Sabit rampalar hep sayıldığı için bu koşul bugün her tesiste doğrudur; `pallet_tipped`'in pratik koşulu forklift operatörüdür.
- Filtre okuma/komut anındaki durumla uygulanır ve tür §2.2'deki gibi uygun türler arasından seçildiği için dilimin anı (aynı `momentId`) durum değişince yeniden seçilir. Örn. son personel işten çıkarılırsa o dilimin `staff_break` anı kaybolur; yerine kalan uygun türlerden biri (ör. `truck_at_gate`, kendi ödülüyle) gelir. İstemci okumada geleni çizer.
- Tesis hazır değilse (FACILITY_CONTRACT) hiç an yoktur.

### 2.2 Program (deterministik)

Her dilim `b = floor(t / 1200000)` için tek zar: `h = sha256("facility_moments_v2|" + companyId + "|" + b)`. `uint32(h[i..j])`, özetin o baytlarının big-endian okunuşudur (yol olaylarıyla aynı).

- `momentId = "fm-<b>"` (şirket içinde tekil; istemci için opak).
- `startsAt = b × 20 dk + (uint32(h[4..7]) mod 20) dk`, `endsAt = startsAt + 30 dk`. Etkin: `startsAt ≤ t < endsAt`.
- Tür: uygun `n` tür (§2.1, tablo sırasıyla) şirketin karıştırdığı bir sırayla döner; böylece üç ya da daha çok tür uygunken aynı anda açık olabilen anlar hep farklı türdendir.
  - Karıştırma `S(n, blok)`: `k = sha256("facility_moments_v2|" + companyId + "|types|" + n + "|" + blok)`; `[0..n−1]` dizisinde `i = n−1 … 1` için `j = uint32(k[4(n−1−i)..]) mod (i+1)`, `i` ile `j` yer değiştirir.
  - `n < 5`: sıra `S(n, 0)`, dilimin türü `S(n, 0)[b mod n]`.
  - `n = 5`: `blok = floor(b / 5)`. İlk üç yer, bir önceki bloğun son iki türü (`e`, `s`) ile çakışmayacak biçimde dizilir: birinci yer bu üçünden `e` ve `s` olmayan ilk tür, ikinci yer kalan ikisinden `s` olmayan ilk tür, üçüncü yer kalan. Son iki yer değişmez. Dilimin türü `sıra[b mod 5]`.
  - `truck_at_gate` her zaman uygun olduğu için tesisi hazır her şirkette her dilimde bir an vardır.
- `anchor.index`: `ramp` ve `staff` için `uint32(h[8..11]) mod` (rampa ya da personel sayısı); `gate` için 0.
- Bir an en fazla 3 dilime yayılır (son başlangıç `b×20+19`, bitiş +30 dk), bu yüzden aynı anda en fazla 3 an etkindir: dilim `b`, `b−1`, `b−2`. Oyuncu yokken an birikmez; döndüğünde en fazla bu 3 an bekler.
- Sıra: `startsAt` artan, eşitlikte `momentId`.

## 3. Okuma: `getMyFacilityMoments`

İstek `{"protocolVersion":1}` (başka alan yok). Şirket gerekir (yoksa `FAILED_PRECONDITION`). Salt okunur: hiçbir şey yazmaz. Yanıt:

```json
{"protocolVersion":1,"serverTime":"...","result":{"policy":"facility_moments_v2","dayKey":"2026-12-20","resolvedToday":2,"dailyLimit":6,
  "moments":[{"momentId":"fm-1477470","type":"pallet_tipped","anchor":{"kind":"ramp","index":1},
    "startsAt":"2026-12-20T09:07:00.000Z","endsAt":"2026-12-20T09:37:00.000Z","rewardMinor":"15000","rewardXp":5,"currency":"LGC","scale":2}]}}
```

- `moments`: `now` anında etkin, durum filtresinden geçen ve **daha önce ödenmemiş** anlar (en fazla 3, §2.2 sırasıyla). Ödenmiş an bugünün ve dünün sayaç belgesindeki `resolvedIds` ile çıkarılır (bir an 30 dk sürdüğü için gün sınırını en fazla bir kez geçer).
- `resolvedToday` = bugünün belgesindeki `count` (belge yoksa 0). `resolvedToday ≥ dailyLimit` ise **`moments:[]`**: sınırdan sonra an çıkmaz.
- Tesis hazır değilse `moments:[]`.
- Para alanları minor unit **string**; `rewardXp` tamsayı. Zamanlar ISO-8601 UTC; istemci kalan süreyi geri sayım olarak gösterir (`ClientServerClock`), saati Türkiye saatiyle.
- Ne zaman okunur (istemci, Görev 10): Tesis ekranı açılınca ve bir an çözülünce (başarılı ya da hatalı). Arka planda periyodik okuma yoktur.

## 4. Komut: `resolveFacilityMoment`

Zarf COMMAND_CONTRACT: `{protocolVersion:1, idempotencyKey, payload}`. Payload `{"momentId":"fm-1477470"}` (tek alan; biçim `^fm-[0-9]{1,15}$`, değilse `INVALID_ARGUMENT`). Aynı `idempotencyKey` + aynı payload özgün sonucu döndürür (receipt); farklı payload `IDEMPOTENCY_CONFLICT`.

Doğrulama sırası (sunucu saati `now`, tek transaction):

1. Şirket, ekonomi ve tesis hazır (şirket yoksa mevcut kodlar; ekonomi ya da tesis hazır değilse `FACILITY_NOT_READY`).
2. Bu an daha önce ödendiyse (`claims/moment_{momentId}` var) → `MOMENT_ALREADY_RESOLVED`. Bu kontrol etkinlikten önce gelir: farklı anahtarla gelen ikinci çağrı, an o arada bitmiş olsa bile `MOMENT_ALREADY_RESOLVED` alır.
3. `momentId` `now` anında §2.2 programında etkin ve §2.1 filtresinden geçen bir an değilse → `MOMENT_NOT_ACTIVE` (bakiye değişmez).
4. Bugünün `count` değeri `dailyLimit`'e ulaştıysa → `MOMENT_DAILY_LIMIT`.
5. Ödül: kaynak `moment_{momentId}`, ledger reason **`facility_moment`**, delta `+rewardMinor`, XP `+rewardXp` (DAILY_QUESTS_CONTRACT §6 ile aynı kalıp: `claims/{source}` ve `ledger/{opId}`, `opId = sha256("companyId:source")`, create-only). Bugünün sayaç belgesine `momentId` eklenir, `count + 1`. Günlük görev kancası `facility` türünü ilerletir (DAILY_QUESTS_CONTRACT "İ10 eki"; plan Görev 6 ile gelir, o zamana kadar komut görev ilerletmez).

Yanıt:

```json
{"protocolVersion":1,"serverTime":"...","result":{"momentId":"fm-1477470","type":"pallet_tipped","status":"resolved","rewardMinor":"15000","rewardXp":5,
  "currency":"LGC","scale":2,"balance":"<minor>","xp":1234,"level":4,"resolvedToday":3}}
```

- `type` ödenen anın türüdür (çözüm anındaki durumla, §2.1); `rewardMinor` (minor unit string), `rewardXp`, `currency`, `scale` ödenen ödüldür. İstemci ödülü yalnız bu makbuzdan gösterir.
- `balance` minor unit string; `xp`, `level`, `resolvedToday` tamsayı. Değerler ödemeden sonraki durumdur.
- Şirket Puanı olayı yazılmaz.

## 5. Saklama

- Sayaç: `v2Companies/{companyId}/facilityMoments/{dayKey}` = `{schemaVersion:1, resolvedIds:[...], count}` (Rules: default-deny). `count = resolvedIds.length ≤ dailyLimit`; her okumada doğrulanır, uyuşmazlık `FAILED_PRECONDITION` (fail-closed). Sayaçta listelenip ödenmemiş (`claims/moment_{momentId}` yok) bir an da uyuşmazlıktır. Gün, çözüm anının `dayKey`'idir.
- Ödeme: `claims/moment_{momentId}` ve `ledger/{opId}` (reason `facility_moment`, source `moment_{momentId}`), komut receipt'i.
- An programı yazılmaz; okuma ve komut aynı saf fonksiyonla (`momentsAt`) hesaplar.

## 6. Hata kodları

| details.code | Callable code | messageKey | İstemci |
| --- | --- | --- | --- |
| `MOMENT_NOT_ACTIVE` | failed-precondition | `errors.moment_not_active` | İşareti sessizce kaldırır, pencere açmaz, yeniden okur |
| `MOMENT_ALREADY_RESOLVED` | already-exists | `errors.moment_already_resolved` | İşareti kaldırır, yeniden okur |
| `MOMENT_DAILY_LIMIT` | resource-exhausted | `errors.moment_daily_limit` | Kalan işaretleri sessizce kaldırır, "bugünlük bitti" yazısı göstermez |

Genel kodlar (`INVALID_ARGUMENT`, `FAILED_PRECONDITION`, `FACILITY_NOT_READY`, `IDEMPOTENCY_CONFLICT`, `RETRY_LATER`, …) COMMAND_CONTRACT'taki gibidir. İstemci üç anahtarı en/tr/de tablolarına ekler. Çift dokunuş tek komut gönderir (istemci aynı an için uçuşta komut varken ikincisini göndermez).

## 7. Anti-abuse

- Saat yalnız sunucu; cihaz saatini oynatmak an üretmez (program sunucu saatinden).
- Her an tek ödül: kalıcı kaynak kimliği (`claims` + `ledger`) farklı idempotency anahtarıyla da ikinci ödemeyi reddeder.
- Günde en fazla 6 ödüllü çözüm (günde en çok 900 LGC + 30 XP; aday).
- Altınla alınan hiçbir şey ödülü artırmaz; anlar puan vermez. Rate limit / App Check mevcut politika.

## 8. Maliyet

`getMyFacilityMoments`: şirket temel okumaları + tesis + personel + 2 sayaç belgesi (bugün, dün); yazma yok. `resolveFacilityMoment`: aynı okumalar + claim + ekonomi + günlük görev günü; yazma: claim, ledger, ekonomi, sayaç, görev günü, receipt. Query, index, scheduler yok.

## 9. Canlı ortam

`getMyFacilityMoments` ve `resolveFacilityMoment` `LIVE_CLOSED_CALLABLES` listesine girer; canlıya geçişte sahiple birlikte açılır. İstemcide komut LIVE_HOLD arkasındadır. Oturum yokken Tesis ekranı işaretli demo anları gösterebilir (`FacilityMomentsDemo`, Görev 10); demo güvenilir store'lara girmez ve komut göndermez.

## 10. Değişmeyenler

Mevcut callable'ların istek ve yanıtları, FACILITY_CONTRACT, STAFF_CONTRACT, OFFLINE_EARNINGS_CONTRACT ve COMPANY_SCORE_CONTRACT kuralları değişmez. Anlar çevrimdışı kazancı, inşaatı ya da teslimatları etkilemez.
