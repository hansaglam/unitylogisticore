# DAILY_QUESTS_CONTRACT — v2.0 günlük görevler ve giriş ödülü (öneri)

8 Aralık 2026 (plan Gün 4 sonu; uygulama Gün 5). **PROPOSED — kod yok.** Hedef yalnız `demo-logisticore-local` emülatörü; **production/deploy/migration BLOCK devam eder**. Sayılar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) §6 kaynaklı **UNAPPROVED CANDIDATE**. Legacy istemcideki görev davranışının anlamı UNKNOWN'dır ve eşlenmez.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "bu görevin ödülünü al" / "bugünün giriş ödülünü al" der. Görev seçimi, ilerleme, gün sınırı, ödül ve para server'dadır. UID yalnız Auth context'inden gelir. Claim'ler finansal komuttur: **asla otomatik yeniden denenmez**.

## 1. Kapsam

- Her gün 3 görev: kolay, orta, zor (plan: 5 görev türü × 3 zorluk). Türler: `delivery` (sevkiyat), `build` (inşa), `staff` (personel), `fleet` (filo), `city` (şehir: belirli bir yurt içi şehirden/şehre teslimat).
- 7 günlük giriş ödülü serisi; 7. gün Altın (Altın cüzdanı yoksa DEFERRED, §6).
- DEFERRED: haftalık görev zinciri, hızlandırma/kozmetik ödüller, görev yenileme (reroll), reklamla 2× ödül, bildirim.

## 2. Gün sınırı — karar: UTC+3 (§11)

`dayKey = YYYY-MM-DD` server saatinden ve rules'taki sabit `dayOffsetMs`'ten türetilir: `dayKey = utcDate(nowMs + dayOffsetMs)`. İstemci saat dilimi/tarih kabul edilmez. **Öneri: `dayOffsetMs = 10800000` (UTC+3, Europe/Istanbul; Türkiye 2016'dan beri yaz saati uygulamıyor)** — ilk aşama yalnız Türkiye'dir ve gece yarısı oyuncunun yerel gece yarısıdır. Alternatif UTC (0). Owner kararı (ekonomi tablosu §10.5).

## 3. Kurallar kataloğu — PROPOSED

`v2DailyQuestRules/{version}` immutable, strict schema1, hash'i şirket quest state'ine pinlenir:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only"
economyVersion, economyHash
dayOffsetMs                         0..50400000
quests:[QuestDef]                   1..32
  {questId, type, difficulty:"easy"|"medium"|"hard", requiredLevel, target, rewardMinor, rewardXp, params}
  params: type'a özel strict alanlar (ör. city: {cityId}, delivery: {minRouteTier})
slots:["easy","medium","hard"]
loginRewards:[{day:1..7, rewardMinor, rewardXp, altin}]   altin v2.0'da 0 zorunlu
streakGraceDays                     0 veya 1 (öneri 0: bir gün kaçırılırsa seri gün 1'e döner)
```

Aday değerler (§6 tablosu): kolay 500 LGC/20 XP (örn. 3 sevkiyat), orta 1500 LGC/40 XP (örn. 1 inşa bitir), zor 3000 LGC/80 XP (örn. 2 R2 sevkiyat); giriş gün 1–6: 1000/1500/2000/3000/4000/5000 LGC.

## 4. Görev seçimi ve ilerleme — PROPOSED

- **Seçim deterministik, depolanmadan önce bilinir**: her slot için `requiredLevel ≤ seviye` olan aynı zorluktaki görevlerden `SHA-256(companyId:dayKey:rulesVersion:slot) mod n`. Aynı gün tekrar okuma aynı görevleri verir; reroll yok.
- **State** `v2Companies/{companyId}/dailyQuests/{dayKey}` (gün ilk ilerleme/claim'de create): `{schemaVersion, companyId, dayKey, rulesVersion, rulesHash, level (seçimde kullanılan, gün içinde sabit), slots:[{questId, progress, claimed}], createdAt, updatedAt}`.
- **İlerleme cron'suz, aynı transaction'da**: ilgili mevcut komutlar (`claimDeliveryReward` → delivery/city, `claimStructureCompletion` → build, `hireStaff` → staff, `buyVehicle`/`hireDriver` → fleet) kendi transaction'larında bugünün quest belgesini okur (+1 read) ve eşleşen slotların `progress`'ini `min(target, progress+1)` yapar (+1 write). Görev işlemi başarısız olursa ilerleme de yazılmaz. Geçmiş eylemler geriye dönük sayılmaz; ilerleme yalnız o dayKey'e yazılır.
- Hook başarısızlığı ana komutu bozmamalıdır mı? Hayır: aynı transaction tek gerçek kaynak olduğu için quest belgesi bozuksa ana komut da `FAILED_PRECONDITION` olur (fail-closed). Bunu istemiyorsak hook yalnız rules pin'i varken çalışır (öneri: Gün 5'te rules pin'li şirketlerde aktif).

## 5. Komutlar — PROPOSED

`claimDailyQuest` payload `{dayKey, slot}`: dayKey bugünün server dayKey'i olmalı (dünün görevi gece yarısından sonra claim edilemez → `QUEST_EXPIRED`), `progress ≥ target` (`QUEST_NOT_COMPLETE`), `claimed=false` (`QUEST_ALREADY_CLAIMED`). Kaynak `daily_quest_{dayKey}_{slot}` (companyId ledger operationId'ye zaten girer), reason **`daily_quest_reward`**, `planEconomyMutation` delta `+rewardMinor`, XP `+rewardXp`.

`claimLoginReward` payload `{dayKey}`: bugünün dayKey'i; state `v2Companies/{companyId}/state/loginStreak {schemaVersion, companyId, rulesVersion, rulesHash, lastDayKey, streakDay 0..7, updatedAt}`. Dün claim edildiyse `streakDay = streakDay % 7 + 1`, aksi halde 1. Aynı gün ikinci claim `LOGIN_REWARD_CLAIMED`. Kaynak `login_reward_{dayKey}`, reason **`login_reward`**.

Okuma `getMyDailyQuests` `{protocolVersion:1}`: `{dayKey, nextResetAt, slots:[{slot, questId, type, difficulty, target, progress, claimable, claimed, rewardMinor, rewardXp, params}], login:{streakDay, claimableToday, nextRewardMinor, rewards[7]}, currency, scale}`. Görev metni istemcide `type`+`params`'tan yerelleştirilir (EN/TR/DE anahtarları, ör. `ops.quests.delivery`), sunucu metin göndermez.

## 6. Altın — DEFERRED

Altın cüzdanı yokken 7. gün ödülü verilemez. Öneri: v2.0 kurallarında 7. gün `altin:0` ve geçici LGC ödülü (aday 6000 LGC); Altın cüzdanı geldiğinde yeni rules version'ı ([altin-para-birimi-notu.md](../design/altin-para-birimi-notu.md)). Owner kararı (ekonomi tablosu §10.7).

## 7. Hata kodları — PROPOSED

`DAILY_QUESTS_NOT_READY`, `QUEST_NOT_COMPLETE`, `QUEST_ALREADY_CLAIMED`, `QUEST_EXPIRED`, `LOGIN_REWARD_CLAIMED` (hepsi failed-precondition). Mevcut genel kodlar aynen.

## 8. Anti-abuse

Saat yalnız server; dayKey istemciden gelir ama yalnız bugünün server dayKey'iyle eşleşirse kabul edilir (gece yarısı yarışında `QUEST_EXPIRED`, istemci yeniden okur). Her ödül kalıcı kaynak ID'siyle tek seferlik (claim + ledger + receipt). Seviye gün içinde sabitlenir (gün içinde seviye atlayıp görev havuzunu değiştirmek yok). Cihaz saati, saat dilimi veya hesap değiştirme etkisizdir.

## 9. Maliyet

claim: ~13 read / 6 write. İlerleme hook'u: ilgili komuta +1–2 read (quest belgesi + rules) / +1 write. Okuma ~12 read. Query/scheduler yok.

## 10. Açık sorular

1. Gün sınırı UTC+3 mü UTC mi (öneri UTC+3)?
2. Seri kaçırınca sıfırlansın mı (öneri evet, grace 0)?
3. 7. gün Altın yerine geçici LGC (öneri 6000 LGC)?
4. Görev türü `city`: hangi şehir listesi (yalnız `MapContent` yurt içi şehirleri)?

## 11. Owner kararları — 8 Aralık 2026 (Gün 5'te uygulandı)

- **Gün sınırı UTC+3:** `dayOffsetMs = 10800000` sabittir (§2 açık sorusu kapandı). `dayKey = utcDate(nowMs + 10800000)`; `nextResetAt` her gün 21:00:00.000Z.
- **Seri kırılırsa 1. güne döner:** `streakGraceDays = 0`. Dün (dayKey − 1) claim edilmediyse bugünkü claim `streakDay = 1`; 7. günden sonra seri yine 1'e döner (`streakDay % 7 + 1`).
- **7. gün ödülü:** Altın gelene kadar büyük LGC ödülü. Aday **10000 LGC** (1000000 minor), XP 0, `altin: 0`. 6000 LGC önerisinin yerine (gün 6'nın 5000'inin iki katı; seri tamamlamanın fark edilir ödülü). Altın cüzdanı geldiğinde yeni rules version'ı.
- **İlk inşa ödülü (tek seferlik):** ekonomi tablosu §8a'ya göre Gün 1 kasası 5000 LGC altında kaldığı için, şirketin ilk tamamlanan yapısı için bir kerelik **3000 LGC** (300000 minor), XP 0. Kurallar kataloğu alanı `firstBuildRewardMinor`. Claim komutu `claimFirstBuildReward` payload `{}`: koşul şirketin en az bir effectively completed yapısı olması (`FIRST_BUILD_NOT_COMPLETE`), kaynak `onboarding_first_build` (şirket başına tek; ikinci claim `FIRST_BUILD_REWARD_CLAIMED`), reason **`onboarding_reward`**. `getMyDailyQuests` yanıtı `firstBuild:{rewardMinor, claimable, claimed}` taşır. Günlük görevlerden bağımsızdır (gün sınırı yok). Uygulama Gün 7 (plan satırı "ilk inşa görev ödülü").
- §3 aday değerleri güncellenir: `loginRewards` gün 1–6 aynı, gün 7 `10000 LGC`.
