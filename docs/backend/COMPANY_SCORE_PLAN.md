# COMPANY_SCORE_PLAN — Şirket Puanı ve haftalık lider tablosu (plan)

> **10 Aralık 2026 güncellemesi:** v2.0 kısmı uygulandı; bağlayıcı kaynak artık [COMPANY_SCORE_CONTRACT](../api-contracts/COMPANY_SCORE_CONTRACT.md). Bu plandan farklar (8 Aralık owner kararları ve 10 Aralık kapsam kararı sonucu): seviye ve kasa (net değer = bakiye − banka borcu, tepe değer) bileşendir; teslimat puanı mesafe × yük zorluğu × teslim durumu formülüdür; tesis yapıları varlık sayılır; hafta sınırı Pazartesi 00:00 UTC+3; kurallar katalog belgesi değil kod sabiti + hash'tir; haftalık tablo, leaderboard entry'leri ve sezon kapanışı v2.1'e kaldı (v2.0 yalnız şirket başına hafta toplamını `scoreWeeks`'e yazar). Aşağıdaki metin tarihsel plandır.

8 Aralık 2026. **PROPOSED. Uygulama yok**: kod, callable, Rules, index veya katalog yok. Hedef yalnız `demo-logisticore-local` emülatörü; **production/deploy/migration BLOCK devam eder**. Bütün sayılar **UNAPPROVED CANDIDATE**'tir. Uygulamaya geçmeden önce `docs/api-contracts/COMPANY_SCORE_CONTRACT.md` yazılmalı ve owner onayı alınmalıdır.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. Şirket Puanı tamamen backend'de, domain komutlarının kendi transaction'larında hesaplanır. İstemci puan, delta, hafta anahtarı veya sıralama göndermez; yalnız sonucu gösterir (sonuç kartında "+120 Şirket Puanı", yerelleştirilmiş anahtarla).

## 1. Mevcut durum (v2 backend)

- v2 backend'de Şirket Puanı, reputation, leaderboard, season veya score alanı **yoktur** (`backend/functions/src` ve `docs/api-contracts` taraması, 8 Aralık 2026). `ECONOMY_CONTRACT` reputation'ı **DEFERRED** olarak bırakır; `COMPANY_CONTRACT` `reputation` alanını istekte reddeder.
- Teslimat claim'i (`claimDeliveryReward`) bugün tek net ledger satırı + XP yazar; settlement journal'ı vardır. Puan buraya eklenecektir.
- Delivery okuması (`getMyDeliveries`) completed item'da settlement alanlarını döndürür; puan alanı yoktur.

## 2. Eski repodan çıkarılan dersler (referans, salt okunur)

Kaynak: eski repo `backend/src/leaderboardScore.ts`, `leaderboard.ts`, `leaderboardSeason.ts`, `seasonClose.ts`, `seasonRewards.ts`, `canonicalCompanyProgression.ts`, `scripts/recalculateCurrentLeaderboardV3.ts` ve testleri. Hiçbir dosya değiştirilmedi, script çalıştırılmadı.

- **Formül (score v3)**: şirket durumunun anlık görüntüsüdür, birikimli puan değildir. Altı bileşen (teslimat, ilerleme, varlık, reputation, finans, haftalık aktivite) float `ln/sqrt` ile hesaplanıp `Math.round` edilir; toplam 0..120000. Başlangıç varlık/nakit baseline'ı düşülür (yeni hesap 0).
- **Teslimat başına katkı saklanmaz**: yalnız `completedDeliveries += 1`; puan tüm state'ten yeniden hesaplanır. "+N puan" göstermek için güvenilir bir kaynak yoktur.
- **Haftalık tablo aslında kümülatiftir**: yalnız haftalık aktivite bileşeni ISO haftasında sıfırlanır; diğerleri taşınır.
- **Bayat girdiler**: level/reputation/failed/late alanları serverState oluştuktan sonra güncellenmiyor; leaderboard canonical progression'ı okumuyor.
- **Yenileme istemciye bağlı**: skor yalnız istemci `submitLeaderboardScore` çağırınca veya haftalık seed'de güncelleniyor; season close son yazılanı dondurur. Haftalık baseline tembel kurulduğu için haftanın ilk submit'inden önceki teslimatlar kaybolabiliyor.
- İyi taraflar (korunacak): istemci skor/uid gönderemez; doğrudan yazma Rules ile kapalı; sıralama `score DESC, id ASC`; ISO hafta (UTC, Pazartesi 00:00, yarı açık aralık); season close resumable/idempotent, mevcut sonuçla uyuşmazlıkta `integrity-conflict`; ödül entitlement'ları ayrı ve idempotent; minimum katılımcı eşiği.

v2 planı bu kusurları şu şekilde kapatır: puan **olay anında**, aynı transaction'da, **integer** aritmetikle yazılır; haftalık tablo **hafta içinde kazanılan puanı** sıralar; istemci submit'i ve toplu yeniden hesaplama script'i gerekmez.

## 3. Bileşenler ve formül adayı

Bütün değerler safe integer, ara işlemler BigInt, float yok. Kurallar immutable `v2CompanyScoreRules/{version}` belgesinde (strict schema, `approval:"synthetic_emulator_only"`, economy/logistics/contract hash pin'leri). Her puan yazısı `scoreVersion` + `rulesHash` taşır.

| Bileşen | Ne zaman değişir | Aday hesap | Not |
|---|---|---|---|
| **Teslimat** (`deliveries`) | `claimDeliveryReward` başarılı | `base 60 + floor(20 × netMinor / 310000) + routeTierBonus {R1 0, R2 30, R3 60} + onTimeBonus 40`, en çok 500 | R1 tipik net (3100 LGC = 310000 minor): 60 + 20 + 0 + 40 = **120**. Net bileşeni 1 teslimat birimiyle ölçeklenir (FACILITY_CONTRACT fiyat birimiyle aynı). v2'de gecikme olmadığından on-time daima verilir; gecikme/başarısızlık eklendiğinde ceza yeni rules version'ıdır. |
| **Sözleşme** (`contracts`) | sözleşmenin tüm teslimatları settle olduğunda | `contractCompletionBonus 0` (v2.0) | v2.0'da bir sözleşme = bir teslimat; ayrı bonus çift sayım olur. Çok ayaklı/çok teslimatlı sözleşmeler gelince (DEFERRED) tamamlanma bonusu buraya yazılır. Bileşen alanı şimdiden ayrılır. |
| **Araç** (`vehicles`) | `buyVehicle` (ve ileride satış/kayıp) | `Σ vehicleScorePoints[catalogId]` operational owned truck'lar için; başlangıç tırı 0 | Puan değeri lojistik kataloğunda (`scorePoints`) server tarafındadır; satın almada delta = yeni araç puanı. Kiralık/kilitli araç sayılmaz (eski repo ile aynı). Satışta negatif delta (lifetime azalabilir, haftalık 0'ın altına inmez). |
| **Reputation** (`reputation`) | reputation sistemi gelince | 0 (DEFERRED) | ECONOMY_CONTRACT'ta DEFERRED. Eklendiğinde ±sınırlı bileşen ve yeni scoreVersion. Eski repodaki gibi negatif reputation'ın diğer bileşenlerin bir oranıyla sınırlanması önerilir. |

`companyScore = deliveries + contracts + vehicles + reputation` (lifetime, ≥ 0). Para bakiyesi bileşen **değildir** (eski repodaki finans bileşeni kredi/borç ile oynanabilir; v2 bankası var). Seviye/XP ayrı ilerleme göstergesi olarak kalır, puana eklenmez (çift sayım).

## 4. Saklama — PROPOSED

- `v2Companies/{companyId}/state/companyScore` (tek belge, şirket başına):
  `schemaVersion:1, companyId, scoreVersion, rulesVersion, rulesHash, lifetime, components:{deliveries, contracts, vehicles, reputation}, week:{key:"2026-W50", points}, updatedAt`.
- `v2Companies/{companyId}/scoreLedger/{operationId}` create-only: `schemaVersion, operationId, source, reason ("delivery"|"contract"|"vehicle"|"reputation"), delta, breakdown:{base, net, routeTier, onTime}, weekKey, lifetimeAfter, scoreVersion, rulesHash, committedAt`. `operationId` ekonomi ledger'ıyla aynı source'tan türetilir (`sha256(companyId:source)`), böylece bir teslimat en fazla bir kez puan alır.
- Tek yazar yardımcı `planScoreMutation(tx, state, source, reason, breakdown)`: okuma fazında state + ledger yokluğu, yazma fazında state update + ledger create + leaderboard entry. `planEconomyMutation` ile aynı transaction'da çağrılır (ayrı komut, cron, trigger yok).
- Teslimat settlement journal'ına `companyScoreDelta` alanı eklenir (açıklama kaydı).
- Rules default-deny; istemci doğrudan okuyamaz/yazamaz.

## 5. İstemciye açılış — PROPOSED

- `claimDeliveryReward` sonucu: ek `companyScore:{delta:"120", lifetime:"8420", weekPoints:"1340", weekKey:"2026-W50"}` (string integer). Replay özgün değerleri döndürür.
- `getMyDeliveries` completed item: ek `companyScoreDelta` (yalnız `rewardState:"claimed"` iken; active item'da `null`). Kaynak ledger/journal'dır, okumada yeniden hesaplanmaz.
- `getMyCompanyScore` (read-only, `{protocolVersion:1}`): lifetime, bileşenler, bu hafta puanı ve sırası.
- `getWeeklyLeaderboard` (read-only, `{protocolVersion:1, after?}`): yalnız güncel hafta; sayfa 50 (en çok 100); cursor `{weekPoints, companyId}`.
- Unity: sonuç kartında `ops.result.company_score_delta` gibi bir anahtar (EN/TR/DE) ile "+{0} Şirket Puanı"; sayı yalnız `LocalizedFormatting` ile biçimlenir, istemci puanı hesaplamaz.

## 6. Haftalık lider tablosu ve sezon — PROPOSED

- **Hafta anahtarı**: ISO-8601 hafta, UTC, Pazartesi 00:00 dahil – sonraki Pazartesi hariç (eski repo ile aynı). Anahtar daima trusted server saatinden türetilir.
- **Sıralama puanı**: hafta içinde kazanılan puan (`week.points`, tüm bileşen delta'larının o haftaki toplamı, 0 tabanlı). Yeni oyuncular her hafta yarışabilir; lifetime puan profil/rozet içindir. (Açık soru: owner haftalık tabloyu lifetime anlık görüntüsüyle mi istiyor?)
- **Entry**: `v2Leaderboards/{weekKey}/entries/{companyId}` `{companyId, displayName, weekPoints, lifetime, level, updatedAt, scoreVersion}`; puanı değiştiren transaction'da yazılır. Hafta değişince ilk puan yazısı yeni hafta belgesini oluşturur ve `week` sıfırlanır; olay yoksa entry yoktur (yalnız aktif şirketler listelenir). İstemci submit'i, seed cron'u veya toplu recalculation script'i gerekmez.
- **Sıra**: `weekPoints DESC, companyId ASC`; oyuncunun kendi sırası count query ile. **Composite index gerekir** (uygulama fazında `firestore.indexes.json`).
- **Sezon kapanışı**: hafta bittikten sonra ilk okuma veya yerel bir internal komut, önceki haftanın entry'lerini sıralı sayfalarla `v2Seasons/{weekKey}/results/{companyId}` `{finalPoints, finalRank, participantCount}` olarak dondurur; meta `closing → closed`, cursor ile resumable, mevcut sonuçla uyuşmazlıkta fail-closed. Kapanmış haftanın entry'leri artık yazılmaz (geç gelen claim yeni haftaya sayılır, çünkü anahtar claim anının server saatidir).
- **Ödüller**: DEFERRED. Gelirse ayrı entitlement belgesi + idempotent claim + `planEconomyMutation` (ayrı ledger reason); minimum katılımcı eşiği; Altın ödülü yalnız Altın cüzdanı geldikten sonra.
- **Görünen ad**: public tabloda şirket adı moderasyonu/raporlama ve gizlilik (UID/companyId gösterilmez, opak sıra kimliği) uygulama öncesi karar gerektirir.

## 7. Anti-abuse

- İstemci hiçbir puan alanı gönderemez; tüm komut payload'ları strict allowlist.
- Puan yalnız server tarafından doğrulanmış olaylardan gelir (settle edilmiş teslimat, katalog fiyatlı satın alma). Bir source bir kez puanlanır (ledger operationId).
- Teslimat başına üst sınır ve sözleşme havuzu kotası (epoch başına 5) haftalık puan hızını sınırlar.
- Araç al–sat döngüsü: satış negatif delta yazar; haftalık puan 0'ın altına inmez fakat aynı hafta içindeki al–sat net 0 olur (alış delta − satış delta). Satış özelliği gelince ayrıca incelenmeli.
- Rate limit / App Check DEFERRED (mevcut backend politikası).

## 8. Maliyet

Teslimat claim'ine ~+3 okuma (score state, score ledger, leaderboard entry) ve +3 yazı (state, ledger, entry). Query yok; okuma tarafında sıralama sayfası 1 query + count.

## 9. Açık sorular (owner)

1. Haftalık tablo: hafta içinde kazanılan puan (öneri) mi, lifetime anlık görüntü mü?
2. Teslimat puanı formülü ve 120 örneği (R1) uygun mu? Rota kademesi bonusları?
3. Araç puan değerleri (katalog `scorePoints`) ve satışta negatif delta.
4. Reputation ne zaman ve hangi olaylarla (geç teslim, iptal)?
5. Sezon ödülleri ve public görünen ad politikası.

## 10. Durum özeti

IMPLEMENTED: yok. PROPOSED: bileşenler, integer formül adayı, saklama, olay anında yazım, okuma alanları, ISO-hafta tablosu, sezon kapanışı. DEFERRED: reputation, çok ayaklı sözleşme bonusu, ödüller, rate limit. **Production/deploy BLOCK devam eder.**
