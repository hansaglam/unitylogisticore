# DAILY_QUESTS_CONTRACT — v1: günlük görevler ve giriş ödülü

Durum: **v1 — FINAL (11 Aralık 2026, plan Gün 7).** Uygulama aynı gün (emülatör). Tek proje `demo-logisticore-local`; **production/deploy/migration BLOCK devam eder.** Sayılar CANDIDATE'tir (giriş ödülü tablosu owner kararıdır); her sayı değişikliği yeni kurallar sürümüdür. Kaynak kararlar: `docs/design/yil-sonu-plani.md` "8 Aralık", "9 Aralık", "10 Aralık" kararları; [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) §6. Önceki PROPOSED taslağın yerini alır (ad değişiklikleri §13).

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "bugünün giriş ödülünü al" ve "bu görevin ödülünü al" der. Gün, görev seçimi, ilerleme, seri, ödül ve para server'dadır. UID yalnız Auth context'inden gelir. Claim'ler finansal komuttur: **istemci asla otomatik yeniden denemez.**

## 1. Kapsam (v2.0)

| | v2.0 | Sonra |
|---|---|---|
| 7 günlük giriş ödülü serisi (LGC; 7. günde 10.000 LGC'nin yanında 5 Altın) | VAR (Altın: 25 Aralık sahip kararı, §3.3) | — |
| Günde 3 görev (kolay/orta/zor) | VAR | haftalık zincir, reroll |
| Görev türleri `delivery`, `city`, `build`, `staff`, `fleet` | VAR | — |
| Ödül türleri LGC + XP; Altın yalnız 7. gün girişinde | VAR | Görevlerde Altın, hızlandırma, kozmetik |
| Giriş ödülünün LGC'sini reklamla bir kez daha alma | Ayrı komutlarla, ödül alındıktan **sonra** (`login_double`, AD_REWARD_CONTRACT). Canlıda kapalı (`ClientLaunchSwitches.RewardedAds`) | Sahip açar |
| İlk inşa ödülü | **YOK** (9 Aralık kararı; geri gelmez) | — |
| Bildirim | YOK | v2.1 |

Günlük ödüller ve görev ödülleri **Şirket Puanı vermez** (COMPANY_SCORE_CONTRACT §4).

## 2. Gün (UTC+3)

- `dayKey = "YYYY-MM-DD"` = UTC tarihi(`serverNowMs + 10800000`). Gün sınırı Türkiye saatiyle 00:00 = **21:00:00.000Z**.
- `dayStartsAt` / `nextResetAt` ISO-8601 UTC (`nextResetAt = dayStartsAt + 24 saat`).
- Yalnız server saati kullanılır. İstemci saat/saat dilimi kabul edilmez. Komutlardaki `dayKey` yalnız bayatlık kontrolüdür: server'ın bugünkü `dayKey`'ine eşit değilse `QUEST_EXPIRED` (istemci yeniden okur; otomatik yeniden denemez).

## 3. Kurallar belgesi

`v2DailyQuestRules/{version}` (dev: `lc_dev_daily_quests_v2`, İ6b; önce `lc_dev_daily_quests_v1`. Aktif sürüm server sabitidir, istemci seçemez; sürüm geçişi §3.2). Strict şema, emülatör seed'iyle yazılır, her okumada doğrulanır:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only", economyVersion, economyHash
dayOffsetMs: 10800000 (sabit)        streakGraceDays: 0 (sabit)
slots: ["easy","medium","hard"]
quests: [{questId, type, difficulty, requiredLevel, target, rewardMinor, rewardXp, params}]  1..32
loginRewards: [{day:1..7, rewardMinor, rewardXp:0, altin:0}]  tam 7 kayıt; schemaVersion 2'de 7. gün altin 1..100 (§3.3)
```

- `params` türe göre strict: `delivery {minDistanceKm}`, `city {cityId}`, `build {}`, `staff {}`, `fleet {}`.
- Her zorlukta en az bir `requiredLevel:1` görev bulunur; `target` 1..100.
- `rulesHash = sha256(canonicalJson(doğrulanmış kurallar))` her görev günü belgesine pinlenir. Kurallar belgesi yoksa sistem **hazır değildir** (okuma `dailyReady:false`, claim `DAILY_QUESTS_NOT_READY`, ilerleme kancası hiçbir şey yazmaz). Belge bozuksa veya ekonomi hash'i tutmazsa FAILED_PRECONDITION (fail-closed).

### 3.1 Dev kataloğu (`lc_dev_daily_quests_v1`, CANDIDATE)

Ödüller zorluğa göre: kolay **500 LGC / 20 XP**, orta **1500 LGC / 40 XP**, zor **3000 LGC / 80 XP** (ekonomi tablosu §6).

| questId | zorluk | tür | hedef | params | min. seviye |
|---|---|---|---|---|---|
| `dq_easy_deliver_2` | easy | delivery | 2 | `minDistanceKm:0` | 1 |
| `dq_easy_deliver_3` | easy | delivery | 3 | `minDistanceKm:0` | 1 |
| `dq_medium_city_istanbul` | medium | city | 1 | `cityId:"istanbul"` | 1 |
| `dq_medium_long_1` | medium | delivery | 1 | `minDistanceKm:450` | 1 |
| `dq_medium_staff_1` | medium | staff | 1 | — | 2 |
| `dq_medium_build_1` | medium | build | 1 | — | 3 |
| `dq_hard_deliver_5` | hard | delivery | 5 | `minDistanceKm:0` | 1 |
| `dq_hard_long_2` | hard | delivery | 2 | `minDistanceKm:450` | 1 |
| `dq_hard_fleet_1` | hard | fleet | 1 | — | 3 |

Giriş ödülü (9 Aralık owner kararı), XP 0, Altın 0 (7. günün Altın'ı `v4`'tedir, §3.3):

| Seri günü | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| LGC | 1000 | 1500 | 2000 | 2500 | 3000 | 4000 | 10000 |
| minor | 100000 | 150000 | 200000 | 250000 | 300000 | 400000 | 1000000 |

Bir döngü 24000 LGC.

## 4. Görev seçimi ve ilerleme

- **Seçim deterministik:** her slot (`easy`, `medium`, `hard`) için o zorlukta `requiredLevel ≤ L` olan görevler `questId` sırasıyla dizilir; seçilen = `uint32(SHA-256("companyId:dayKey:rulesVersion:slot")[0..4]) mod n`. Aynı gün her okuma aynı görevleri verir. Reroll yok.
- **Seviye gün içinde sabit:** `L` günün belgesi yaratıldığı andaki seviyedir. Belge, o günün **ilk ilerleme olayında** (eşleşen görev olmasa da) veya ilk görev claim'inde yaratılır; olay, komutun kendi XP'sinden **önceki** seviyeyi kullanır. Seviye yalnız ilerleme olaylarıyla ve görev claim'iyle değişir (giriş ödülü XP vermez), bu yüzden gün içinde görev havuzu değişmez. Belge yokken okuma güncel seviyeyle seçimi gösterir (ilerleme 0).
- **Belge** `v2Companies/{companyId}/dailyQuests/{dayKey}` (Rules: default-deny):
  `{schemaVersion:1, companyId, dayKey, rulesVersion, rulesHash, level, slots:[{slot, questId, progress, claimed}], createdAt, updatedAt}`. Okumada slotlar seçimle yeniden hesaplanıp eşitlik doğrulanır (`progress ≤ target`, `claimed ⇒ progress = target`); uyuşmazlık FAILED_PRECONDITION.
- **İlerleme cron'suz, aynı transaction'da.** Mevcut komutlar kendi okuma fazında kurallar + bugünün belgesini okur (+2 read), yazma fazında belgeyi yazar (+1 write). Komut başarısızsa ilerleme de yazılmaz; ilerleme bozuk belgede komutu da durdurur (fail-closed). Geçmiş eylemler geriye dönük sayılmaz.

| Olay (komut) | İlerleyen görev türleri |
|---|---|
| `claimDeliveryReward` | `delivery` (rota mesafesi ≥ `minDistanceKm`), `city` (çıkış **veya** varış şehri = `cityId`) |
| `claimStructureCompletion` | `build` (ek rampa veya soğuk oda; yalnız teslim alınan tamamlanma sayılır, inşaat başlatma/iptal sayılmaz) |
| `hireStaff` | `staff` |
| `buyVehicle`, `acquireTrailer`, `hireDriver`, `buyTruckWithDriver` (paket = 1 ilerleme) | `fleet` |

  Her eşleşen claim edilmemiş slot `progress = min(target, progress + 1)`. Mesafe pinlenmiş sözleşme şartlarındaki `route.distance` (km) ve şehirler `route.originCityId/destinationCityId`'dir.
- Bu komutların istek ve yanıtları **değişmez** (yeni alan yok). İstemci ilerlemeyi `getMyDailyState` ile okur.

## 5. Okuma: `getMyDailyState`

İstek `{"protocolVersion":1}` (başka alan yok). Zarf `{protocolVersion:1, serverTime, result}`. Salt okunur: belge yaratmaz.

```json
{
  "hasCompany": true, "economyReady": true, "dailyReady": true,
  "dayKey": "2026-12-11", "dayStartsAt": "2026-12-10T21:00:00.000Z", "nextResetAt": "2026-12-11T21:00:00.000Z",
  "rulesVersion": "lc_dev_daily_quests_v1", "level": 3,
  "quests": [
    {"slot":"easy","questId":"dq_easy_deliver_2","type":"delivery","difficulty":"easy","target":2,"progress":1,
     "completed":false,"claimable":false,"claimed":false,"rewardMinor":"50000","rewardXp":20,"params":{"minDistanceKm":0}},
    {"slot":"medium", "...": "..."}, {"slot":"hard", "...": "..."}
  ],
  "login": {
    "streakDay": 0, "claimedToday": false, "claimableToday": true, "todayDay": 1, "todayRewardMinor": "100000",
    "rewards": [{"day":1,"rewardMinor":"100000","rewardXp":0,"altin":0}, "... 7 kayıt"],
    "adDouble": {"status":"deferred"}
  },
  "currency": "LGC", "scale": 2
}
```

- Şirket/ekonomi yoksa veya kurallar yoksa yalnız `{hasCompany, economyReady, dailyReady:false}` döner.
- `level` = seçimde kullanılan seviye (belge varsa pinlenen, yoksa güncel).
- `quests` daima 3 öğe, slot sırasıyla. `completed = progress ≥ target`; `claimable = completed && !claimed`. Para alanları minor unit **string**'dir. Görev metni istemcide `type` + `params` + `target`'tan yerelleştirilir; server metin göndermez. Şehir adı `cityId`'den (`MapContent`).
- `login.streakDay`: bugün claim edildiyse bugünkü seri günü; dün claim edildiyse dünkü seri günü (seri sürüyor); aksi halde 0 (seri kırık / hiç yok). `todayDay`: bugün alınan veya alınacak seri günü (1..7); `todayRewardMinor` onun ödülü. `claimableToday = !claimedToday`.
- `login.adDouble.status` daima `"deferred"` kalır; reklam teklifini istemci buradan değil `getMyAdRewards`'tan okur (29 Aralık, AD_REWARD_CONTRACT).

## 6. Komutlar

Zarf COMMAND_CONTRACT: `{protocolVersion:1, idempotencyKey, payload}`. Aynı `idempotencyKey` + aynı payload özgün sonucu döndürür (receipt); farklı payload `IDEMPOTENCY_CONFLICT`. Ayrıca her ödülün **kalıcı kaynak ID'si** vardır: `claims/{source}` ve `ledger/{opId}` (`opId = sha256("companyId:source")`) create-only'dir; yeni idempotencyKey ile ikinci claim de reddedilir.

### 6.1 `claimLoginReward`

Payload `{"dayKey":"2026-12-11"}` (tek alan; v2.0'da `adRewardId` gönderilmez, gönderilirse tüm istek `AD_VERIFICATION_UNAVAILABLE` ile reddedilir).

- `dayKey` bugünün server dayKey'i değilse `QUEST_EXPIRED`. Kurallar yoksa `DAILY_QUESTS_NOT_READY`.
- State `v2Companies/{companyId}/state/loginStreak` `{schemaVersion:1, companyId, lastDayKey, streakDay 1..7, claims, updatedAt}` (ilk claim'de yaratılır).
- `lastDayKey = bugün` → `LOGIN_REWARD_CLAIMED`. `lastDayKey = dün` → `streakDay = streakDay % 7 + 1` (7'den sonra 1: döngü baştan). Aksi halde `streakDay = 1` (seri kırıldı, grace 0).
- Kaynak `login_reward_{dayKey}`, ledger reason **`login_reward`**, delta `loginRewards[streakDay-1].rewardMinor`, XP 0.
- Sonuç: `{dayKey, status:"claimed", streakDay, rewardMinor, rewardXp:0, currency, scale, balance, xp, level, operationId, adDouble:{status:"deferred"}}`.

### 6.2 `claimQuestReward`

Payload `{"dayKey":"2026-12-11","slot":"easy"}` (`slot` ∈ `easy|medium|hard`; başka alan yok).

- `dayKey` bugün değilse `QUEST_EXPIRED` (dünün tamamlanmış görevi gece yarısından sonra alınamaz). Kurallar yoksa `DAILY_QUESTS_NOT_READY`.
- `progress < target` → `QUEST_NOT_COMPLETE`; `claimed` → `QUEST_ALREADY_CLAIMED`.
- Kaynak `daily_quest_{dayKey}_{slot}`, reason **`daily_quest_reward`**, delta `+rewardMinor`, XP `+rewardXp`. Gün belgesinde slot `claimed:true` olur (belge yoksa bu claim yaratır; ilerleme 0 olduğundan pratikte `QUEST_NOT_COMPLETE`).
- Sonuç: `{dayKey, slot, questId, status:"claimed", rewardMinor, rewardXp, currency, scale, balance, xp, level, operationId}`.

## 7. Hata kodları

| Kod | gRPC | messageKey |
|---|---|---|
| `DAILY_QUESTS_NOT_READY` | failed-precondition | `errors.daily_quests_not_ready` |
| `QUEST_NOT_COMPLETE` | failed-precondition | `errors.quest_not_complete` |
| `QUEST_ALREADY_CLAIMED` | failed-precondition | `errors.quest_already_claimed` |
| `QUEST_EXPIRED` | failed-precondition | `errors.quest_expired` (gün değişti; giriş ödülü dahil) |
| `LOGIN_REWARD_CLAIMED` | failed-precondition | `errors.login_reward_claimed` |
| `AD_VERIFICATION_UNAVAILABLE` | failed-precondition | mevcut kod |

Genel kodlar (`INVALID_ARGUMENT`, `FAILED_PRECONDITION`, `IDEMPOTENCY_CONFLICT`, `RETRY_LATER`, ...) COMMAND_CONTRACT'taki gibidir.

## 8. Anti-abuse

- Saat yalnız server; cihaz saati, saat dilimi veya gece yarısı yarışı etkisizdir (bayat `dayKey` → `QUEST_EXPIRED`).
- Her ödül kalıcı kaynak ID'siyle tek seferlik (claim + ledger + receipt); farklı idempotencyKey ile tekrar reddedilir.
- Görev seçimi server'da deterministik ve depolanan belgeyle doğrulanır; istemci görev, hedef, ilerleme veya ödül gönderemez. Seviye gün içinde sabit.
- İlerleme yalnız server'ın doğruladığı olaylardan gelir (settle edilmiş teslimat, claim edilmiş inşaat, işe alım, katalog fiyatlı satın alma); bu olayların hepsi para/süre maliyetlidir.
- Ödüller Şirket Puanı vermez. Rate limit / App Check DEFERRED (mevcut politika).

## 9. Maliyet

`getMyDailyState` ~10 read (foundation 7 + kurallar + gün + seri). Claim ~12 read / 4 write (+receipt). İlerleme kancası ilgili komuta +2 read / +1 write. Query, index, scheduler yok.

## 10. Seed

- `npm run seed:emulator` dev dünyası `v2DailyQuestRules/lc_dev_daily_quests_v1`, `lc_dev_daily_quests_v2`, (İ10) `lc_dev_daily_quests_v3` ve (25 Aralık) `lc_dev_daily_quests_v4`'ü yazar (eski sürümler değişmez; yeni günler en yeni seed'li sürümle açılır, §3.2).
- `npm run seed:emulator-player` gerçek komutlarla oynar (teslimat, işe alım, rampa): bugünün görev belgesi oluşur, kolay slot çok adımlı bir teslimat görevi (**devam eden**, ör. 1/2 veya 2/3) ya da v3'ten beri tesis görevi (`dq_easy_facility_3`, seed an çözmediği için 0/3) olabilir; giriş ödülü claim edilmez, **alınabilir** görünür. Gün UTC+3 21:00Z'de döndüğü için ertesi gün görevler yeniden 0'dan başlar.

## 11. Durum

IMPLEMENTED (emülatör, 11 Aralık): kurallar seed'i, gün/seri modeli, ilerleme kancaları, `getMyDailyState`, `claimLoginReward`, `claimQuestReward`, unit + emülatör testleri. 7. günün Altın'ı (`v4`, §3.3) IMPLEMENTED (emülatör, 25 Aralık). DEFERRED: reklamla 2 kat, haftalık zincir, reroll, bildirim. **Production/deploy BLOCK.**

## 12. Karar geçmişi

- 8 Aralık: gün sınırı UTC+3, seri kırılınca gün 1 (grace 0), 7. gün Altın gelene kadar LGC.
- 9 Aralık: giriş ödülü 1000/1500/2000/2500/3000/4000/10000 LGC; 7. günden sonra döngü baştan; ilk inşa ödülü kaldırıldı; reklamla 2 kat (doğrulamayla).
- 10 Aralık: ödüllü reklam doğrulaması v2.1'e kaydı → v2.0'da 2 kat gizli/DEFERRED.
- 29 Aralık: reklamlı katlama v2.0'a alındı, AD_REWARD_CONTRACT'taki ayrı komutlarla; `claimLoginReward` değişmedi. 7. günün Altın'ı katlanmaz.
- 25 Aralık: 7. günde 10.000 LGC'nin yanında 5 Altın (`v4`, §3.3).

## 13. PROPOSED taslaktan farklar

`getMyDailyQuests` → **`getMyDailyState`**; `claimDailyQuest` → **`claimQuestReward`**; `slots[].slot` adları `easy|medium|hard`; `login.adDouble` → `{status:"deferred"}`; `login.todayDay`, `login.todayRewardMinor`, `login.claimedToday` eklendi; `nextRewardMinor` kaldırıldı. İlk inşa ödülüne ait hiçbir alan/kod yoktur.

## İ6b eki — `lc_dev_daily_quests_v2` (12 Aralık 2026, APPROVED)

### 3.2 Dev kataloğu v2 ve sürüm geçişi

Owner onaylı İ6b ([v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) "İ6b"): görev XP'si kolay **10**, orta **20**, zor **40**. Görev listesi, hedefler, seviye şartları, LGC ödülleri (500 / 1500 / 3000) ve giriş ödülü tablosu v1 ile aynı; şema değişmez.

- **Aktif sürüm:** `lc_dev_daily_quests_v2`. Seed edilmemişse (İ6b'den önce seed edilmiş emülatör) `lc_dev_daily_quests_v1` aktiftir; ikisi de yoksa sistem hazır değildir (§3).
- **Gün pinlemesi:** gün belgesi kendi `rulesVersion`/`rulesHash`'ini taşır. Bir gün v1 ile açıldıysa (belge yazıldıysa) o gün sonuna kadar **v1 kurallarıyla** sürer: seçim, ilerleme, claim ödülü (20/40/80 XP) ve `getMyDailyState` (`rulesVersion: "lc_dev_daily_quests_v1"`, `quests[].rewardXp` v1). Belgesi olmayan gün aktif sürümle açılır. Pinli sürüm yalnız bilinen dev sürümlerinden (`v1`, `v2`) biri olabilir ve aynı ekonomiye bağlı olmalıdır; aksi halde FAILED_PRECONDITION.
- **Giriş ödülü** her zaman aktif sürümün tablosundan ödenir (iki sürümde aynı).
- İstemci için yeni alan yok: `rulesVersion` ve `rewardXp` zaten okunur; değerler sunucudan gelir.

## İ10 eki — Görev türleri `road` ve `facility` (20 Aralık 2026)

Durum: **FINAL** (20 Aralık 2026; açık sorular sahibin Claude'a bıraktığı kararlarla kapandı). Tasarım [canli-yollar-tesis-anlari.md](../design/canli-yollar-tesis-anlari.md) §6.5 ve §7.3, uygulama planı `docs/superpowers/plans/2026-12-20-canli-yollar-tesis-anlari.md` Görev 6 ve 11. Olaylar ve anlar: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md) "İ10 eki", [FACILITY_MOMENTS_CONTRACT](FACILITY_MOMENTS_CONTRACT.md).

### Türler ve params

`QUEST_TYPES` iki tür kazanır; `params` türe göre strict kalır:

| Tür | params | Anlamı |
| --- | --- | --- |
| `road` | `{kind:"avoid_event"\|"reroute_event"\|"winter_pass"}` | Canlı Yollar görevleri |
| `facility` | `{}` | Tesiste an çözme |

- Mevcut türler (`delivery`, `city`, `build`, `staff`, `fleet`), params'ları ve ilerleme kuralları **değişmez**. `lc_dev_daily_quests_v1` ve `lc_dev_daily_quests_v2` belgeleri ve `rulesHash`'leri değişmez; onlarla açılmış günler kendi kurallarıyla sürer (§3.2 gün pinlemesi).
- Yeni türler yalnız yeni bir kurallar sürümünün görev listesinde bulunur (aşağıda "Dev kataloğu").

### İlerleme

§4 tablosuna eklenen satırlar (aynı transaction, aynı +2 read / +1 write kancası; komutun kendisi başarısızsa ilerleme yazılmaz; istek ve yanıtlar değişmez). "Olay" burada `clear_road` dışındaki yol olaylarıdır (`clear_road` iyi sürprizdir, atlatılacak bir şey değildir).

| Olay (komut) | İlerleyen görev | Koşul (sunucu saati `now`) |
| --- | --- | --- |
| `startDelivery` | `road` / `avoid_event` | Rota seçimli (v3+) sözleşmede başlatılan rotanın kenarlarında `now` anında etkin olay **yok**, aynı sözleşmenin en az bir başka rota seçeneğinde `now` anında etkin olay **var** (`getMyContracts.routeOptions[].activeEventIds` ile aynı hesap) |
| `rerouteDelivery` | `road` / `reroute_event` | `now` anında eski kalan yolun henüz girilmemiş kenarlarında en az bir etkin olay var ve yeni kalan yol bu olayların kenarlarından hiçbirini içermiyor |
| `claimDeliveryReward` | `road` / `winter_pass` | Teslimatın sürülen (birleşik) rotası, yani yeniden rotalamalardan sonraki son planı, en az bir `mountainPass` kenarı içeriyor (geçitli başlayıp geçitsiz rotaya geçen teslimat ilerletmez) ve teslimat kışın başladı (ilk ayağın `startedAtMs`'i, teslimatın kendi olay politikasının kış tanımıyla: Türkiye saatinde Aralık–Mart) |
| `resolveFacilityMoment` | `facility` | Ödül yazıldı (FACILITY_MOMENTS_CONTRACT §4 adım 5) |

- `startDelivery` ve `rerouteDelivery` bugün görev kancası taşımaz; bu ekle ikisi de kurallar + bugünün belgesini okur ve yazar (§9 maliyetine +2 read / +1 write).
- `winter_pass` ödül anında ilerler (20 Aralık sahip kararı): istemci `claimDeliveryReward`'ı çağırmaya başlayana kadar (v2.0'ın kalan işlerinde ilk sıra) bu görev ilerlemez.
- Koşulu sağlayan her komut ilerletir; aynı teslimatın ikinci uygun rota değiştirmesi de sayılır. `lc_dev_daily_quests_v3`'teki `road` görevlerinin hedefi 1 olduğu için bu pratikte tek sayımdır.
- Her eşleşen claim edilmemiş slot `progress = min(target, progress + 1)` (§4 ile aynı). `QuestEvent` iki tür kazanır: `{kind:"road", roadKind}` ve `{kind:"facility"}`.

### `getMyDailyState`

Biçim değişmez. `quests[].type` artık `road` ya da `facility` olabilir; `params` `{kind}` ya da `{}`. Görev metni istemcide `type` + `params.kind` + `target`'tan yerelleştirilir (Görev 11); bilinmeyen tür ya da `kind` eskisi gibi genel satıra düşer.

### Mevsime bakan seçim

§4 seçimine tek süzgeç eklenir: `road` / `winter_pass` görevi yalnız **kış günlerinde** aday havuzuna girer. Gün kışsa = günün başlangıcı (`dayStartsAt`) Türkiye saatinde Aralık, Ocak, Şubat ya da Mart'ta; yol olaylarının kış hesabının aynısıdır (`isWinter`, ROUTE_CHOICE_CONTRACT §4). Kış dışında o görev hiç seçilmez; havuzun geri kalanı ve çekiliş (`sha256("companyId:dayKey:rulesVersion:slot")`) aynıdır. `winter_pass` satırı olmayan kurallarda (v1, v2) süzgeç hiçbir şey değiştirmez, seçim bayt bayt aynıdır. Gün belgesi okumada aynı süzgeçle yeniden doğrulanır. Kurallar şeması değişmez.

### Dev kataloğu: `lc_dev_daily_quests_v3`

Aktif sürüm `lc_dev_daily_quests_v3` olur (`v4` seed edilmişse o, §3.3; `v3` seed edilmemişse `v2`, o da yoksa `v1`; §3.2 geçişi aynen: belgesi açılmış gün kendi sürümüyle biter, pinli sürüm `v1`, `v2` ya da `v3` olabilir). `v3` = `v2`'nin bütün görevleri, giriş ödülü tablosu ve ekonomi bağı aynen + dört yeni görev (ödüller §3.2 v2 değerleri: LGC kolay 500 / orta 1500 / zor 3000, XP 10 / 20 / 40):

| questId | zorluk | tür | hedef | params | min. seviye |
| --- | --- | --- | --- | --- | --- |
| `dq_easy_facility_3` | easy | facility | 3 | — | 1 |
| `dq_medium_road_avoid_1` | medium | road | 1 | `kind:"avoid_event"` | 1 |
| `dq_medium_road_reroute_1` | medium | road | 1 | `kind:"reroute_event"` | 1 |
| `dq_hard_road_winter_1` | hard | road | 1 | `kind:"winter_pass"` | 1 |

Sayılar adaydır (ekonomi turu ayarlar).

## 25 Aralık eki — `lc_dev_daily_quests_v4`: 7. günde 5 Altın (sahip kararı)

### 3.3 Kural ve yazı

`v4` = `v3`'ün bütün görevleri, hedefleri, ödülleri ve LGC giriş tablosu aynen + giriş ödülünün 7. gününde `altin: 5`. Seri kuralı değişmez: her gün giren oyuncu haftada bir kez, ayda yaklaşık 20 Altın (iki şehir) alır; seri kırılırsa 1. güne döner.

- **Şema:** Altın taşıyan belge `schemaVersion: 2`'dir. 1–6. günlerde `altin` 0, 7. günde 1..100 olmalıdır; başka her değer FAILED_PRECONDITION. `schemaVersion: 1` belgelerde (`v1`–`v3`) `altin` her gün 0 kalır; belgeleri ve `rulesHash`'leri değişmez.
- **Aktif sürüm:** seed edilmişse `v4`, yoksa `v3`, `v2`, `v1` (§3.2 geçişi aynen: belgesi açılmış gün kendi sürümüyle biter; giriş ödülü her zaman aktif sürümden ödenir). `v4` dev dünyasının seed'indedir (25 Aralık, sahip onaylı); daha önce seed edilmiş bir emülatör, seed yeniden çalıştırılınca `v4`'ü alır. Görev seçimi kural sürümüne bağlı olduğu için aynı günün görevleri `v3`'tekinden farklı çıkabilir.
- **Yazı:** `claimLoginReward` aynı transaction'da LGC satırının yanında Altın defterine de yazar: reason `gold_login`, kaynak `login_reward_{dayKey}` (`goldClaims` ve `goldLedger`, create-only), `state/gold` ([STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md) §2). LGC ve Altın birlikte yazılır ya da hiçbiri; aynı gün ikinci kez alınamaz. LGC defterine Altın yazılmaz.
- **Sonuç:** Altın verilen günde iki alan eklenir: `"altin":5,"goldBalance":55`. Diğer günlerde alanlar **yoktur**.
- **Okuma:** `getMyDailyState.login.rewards[6].altin` = 5. Yeni alan yoktur; istemci Altın'ı buradan gösterir, sabit yazmaz.- Giriş ödülünün Altın'ı satın alma değildir: iadeyle geri alınacak bir şey yoktur, hesap silinince gider, Şirket Puanı vermez.

### 3.4 27 Aralık eki — `lc_dev_daily_quests_v5`: her gün üç ayrı iş

Yerel sunucuda oynanırken aynı gün iki görev aynı işi istedi (kolay "2 teslimat", zor "5 teslimat"; başka gün orta ve zor "450 km"). `v5` = `v4`'ün bütün görevleri, hedefleri, ödülleri ve giriş tablosu aynen + `schemaVersion: 3` ve `variety: "distinct_subjects"`.

- **Konu:** `delivery` görevlerinde `minDistanceKm > 0` ise "uzun yol", değilse "teslimat"; öbür türlerde görevin türü.
- **Seçim:** yuvalar kolay, zor, orta sırasıyla seçilir (orta havuz en geniş olandır); her yuvada o gün seçilmiş konular havuzdan çıkarılır, geriye bir şey kalmazsa havuzun tamamı kullanılır. Seçim yine şirket, gün, sürüm ve yuvadan belirlenir; yanıtın sırası (`easy`, `medium`, `hard`) değişmez.
- **Uyum:** `v1`–`v4` belgeleri, `rulesHash`'leri ve seçimleri değişmez; `variety` alanı yalnız şema 3'te vardır ve başka bir değer FAILED_PRECONDITION'dır. Aktif sürüm geçişi §3.2'deki gibidir. İstemcide değişiklik yoktur.

