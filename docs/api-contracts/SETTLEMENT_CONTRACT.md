# SETTLEMENT_CONTRACT — BACKEND-09A

23 Ekim 2026. **IMPLEMENTED synthetic LOCAL/EMULATOR. GENERAL SECURITY HOLD; PRODUCTION BLOCK.** BANK-01 uygulanmadı.

## Authority ve version uyumu

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. claimDeliveryReward aynı envelope/protocol/key ve yalnız `{deliveryId}` payload'ını korur. UID/company/amount/cost/rate/XP/time client girdisi olamaz. Trusted Auth → canonical foundation/ownership/migration → strict delivery/contract/pool/rules/cost integrity → equipment assignment → safe finance/progression.

V1 delivery/contract gross-only kalır, reason delivery_reward, journal yokluğu normaldir. V2 explicit schema/snapshot, reason delivery_net_reward ve zorunlu journal kullanır. Tarihsel v1/v2 receipt replay özgün result ve committed serverTime döndürür. Read serverTime tazedir. Fresh claim mutable source/state doğrular; historical receipt replay mevcut foundation authorization/consistency kontrolünden sonra eski sonucu verir, fiyatı yeniden hesaplayıp ikinci etki yaratmaz.

## Hesaplama ve prepare/apply

```text
totalOperatingExpenses = fuelCost + driverCost + maintenanceCost + tollCost
netOperatingProfit = grossReward - totalOperatingExpenses
finalWalletDelta = netOperatingProfit
newBalance = previousBalance + finalWalletDelta
newXp = previousXp + pinnedEligibleXp
```

Tüm miktarlar integer minor units; toplam BigInt ara işlem, stored değerler safe integer ve canonical maxBalance/maxXp sınırında. Reward source quantity×per-unit ve maxBalance kontrollerini korur. V2 üretimde net>0; XP delivery rules'daki yetkili miktardır, net/gross çarpanından türetilmez. Currency/scale/economy hash tam eşleşir. Harcama ve net gelir iki ayrı wallet hareketi değildir: bir net credit, başka expense debit yoktur.

Internal `settlementAccounting` grossRevenue,totalOperatingExpenses,netOperatingProfit,finalWalletDelta,eligibleXp,source döndürür. Çağıran validated canonical terms/rules vermelidir. `prepareDeliverySettlement` aynı transaction'da journal yokluğu ve existing prepareEconomyReward claim/ledger yokluğunu okur; planEconomyMutation canonical finance yazarı olarak kalır. Bütün reads ve planlar, arrival/bounds kontrolü ilk write'tan önce tamamlanır. Apply closure yalnız writes yapar; nested transaction, background payout veya dış side effect yoktur.

Tek commit:

- Delivery completed/claimed, contract completed.
- Exact assignment release ve ilgili asset assignmentId=null.
- Canonical finance net balance; progression XP/derived level.
- Existing schema1 ledger ve permanent delivery claim.
- V2 immutable settlement journal.
- Mevcut executor durable command receipt.

Any error/overflow/arrival öncesi claim hiçbir partial write bırakmaz. Retry her transaction attempt için güncel wallet ve aynı pinned terms ile planı tekrar hazırlar. Diğer delivery/commerce işlemleri aynı wallet'a yazdığında Firestore conflict/retry güncel bakiyeyi korur.

## Immutable accounting journal

Path `v2Companies/{companyId}/settlementJournals/{operationId}`. Create-only schema:

```text
schemaVersion:1, settlementVersion:2
companyId, deliveryId, source, operationId
termsHash, quote (exact pinned settlement object)
currency, scale, economyVersion, economyHash, logisticsVersion, logisticsHash
previousBalance, balanceAfter, eligibleXp, committedAt
```

Quote dört kategori/gross/total/net ile policy/costCatalog version+hash içerir. termsHash contract config pin'leri dahil full accepted terms'e bağlar. Timestamp gerçek server commit timestamp'tır. Journal ikinci wallet değildir; state/finance tek balance otoritesidir. Aynı commit'in ledger.delta=quote.netReward ve ledger.balanceAfter=journal.previousBalance+quote.netReward=journal.balanceAfter. Journal, ledger ve claim timestamp/source/operation eşleşir.

Source mevcut `delivery_{deliveryId}`; operationId SHA256(companyId+':'+source). İkinci claim veya yeni source yaratılmaz. Existing ledger schema1 exact fields değişmedi; yalnız yeni reason delivery_net_reward kullanılır. Yeni journal version ile gelecekte daha fazla breakdown eklenebilir; geçmiş schema1 journal veya ledger yerinde upgrade edilmez. V2 completed delivery read journal/ledger/claim tutarlılığını point-read ile doğrular; bozuk/eksik kayıt fail-closed, auto repair yoktur.

## Idempotency, concurrency, hata davranışı

Aynı key+intent historical result; aynı key farklı intent IDEMPOTENCY_CONFLICT. Farklı key aynı delivery status/claim/ledger/journal varlığı nedeniyle ikinci payment yapamaz. Kayıp response sonrası aynı key tekrar edilir. Kalıcı receipt/source/claim silinmez. Equipment release current assignmentId'yi doğrular; eski delivery başka atamayı bırakamaz. Catalog drift fail-closed; accepted sözleşme latest fiyatla değiştirilmez. Offer TTL kabul edilmiş işi iptal etmez.

Yeni public error code yok. Cost/catalog/schema/hash/amount/journal/bounds corruption FAILED_PRECONDITION (`errors.failed_precondition`); intent ekstra alan INVALID_ARGUMENT; mevcut auth/ownership/migration/DELIVERY_NOT_ARRIVED/DELIVERY_STATE_INVALID/IDEMPOTENCY_CONFLICT/RETRY_LATER korunur. TR/EN/DE UI sabit messageKey kullanır; private path/stack/raw accounting state hata içine konmaz.

## Read uyumu ve operasyon maliyeti

V1 getMyContracts/getMyDeliveries alanları değişmez. V2 ek settlement DTO'su gross ile neti açıkça ayırır; tüm para string'dir. getMyEconomyState API aynı. Read-only transaction, page1..20, limit+1 lookahead ve default-deny Rules korunur. Read finalize/pay/repair yapmaz. Journal/private bank/admin dokümanı public DTO'ya açılmaz.

V1 ek Firestore okuma/yazısı yok. V2 claim eski akışa göre yaklaşık **3 ek point read** (cost catalog, pinned logistics, journal absence) ve **1 ek write** (journal) yapar. Start+2 read, acceptance/generation+1 read. V2 completed delivery read+5 point read (cost/logistics+journal/ledger/claim); active delivery read+2. N<=20 list item için bu ek okumalar N ile bounded. Receipt sonrası existing1 read değişmedi; retry/index/network maliyeti ayrıca gelir. Per-document boyutları bounded config5 entries; command/result8192-byte ve mevcut transaction sınırları korunur. Gerçek production fatura/latency ölçümü değildir.

## BANK-01 sınırı

APPROVED yön: onboarding sonrası no-wait credit, selected principal/canonical level cap, bir aktif loan, payoff sonrası hemen reborrow. Bu faz loan collection/anchor/quote/loan callable/disbursement/repayment eklemez.

Future extension: `netOperatingProfit → capped loan repayment → finalWalletDelta`. Loan reads ve repayment planı aynı prepare aşamasında; debt reduction/closure, repayment history ve yeni version journal aynı delivery transaction'ına eklenmelidir. Teslimattan sonra ayrı tahsilat yasaktır. Mevcut journal'lar bank-aware hale getirilecek diye rewrite edilmez; future writer/reader explicit version dispatch ve legacy drain testleri gerekir.

## Sınırlamalar

Sentetik costs gerçek tüketim/maaş değildir. Failed/cancelled refund/penalty, dynamic economy, bank, production/migration/backfill, gerçek kullanıcı ve cihaz testleri yok. Positive net wallet/XP cap soft-lock'unu tamamen çözmez; otomatik rescue grant/repair yok. Dar LOCAL exception30 Ekim2026'da sona erer; general HOLD, gerçek DEV/production/untrusted CI/deploy/migration BLOCK.

## BANK-01 durum eki — 24 Ekim 2026

V1/V2 tarihsel davranışı yukarıda korunur. Yeni V3 kod taslağı [BANK_SETTLEMENT_CONTRACT](BANK_SETTLEMENT_CONTRACT.md) içindedir; yeni güvenlik bulguları nedeniyle HOLD, emulator doğrulaması tamamlanmadı. Yukarıdaki BANK-01 uygulanmadı ifadeleri BACKEND-09A tarihsel teslim durumunu anlatır; V3 için tamamlanma/PASS iddiası değildir.

## BANK-01 final review eki — 26 Ekim 2026

Yukarıdaki24 Ekim HOLD/not-run notu ilk uygulama anına aittir. SECURITY-02 remediation ve final review tamamlandı: functional PASS, trusted LOCAL security CONDITIONAL PASS, general audit HOLD; production/migration BLOCK. Son validate30 unit/95 emulator ve75 offline PASS. Tam kanıt ve75 gereksinim matrisi [BANK-01_FINAL_REVIEW](../backend/BANK-01_FINAL_REVIEW.md). Tarihsel BANK-00/BACKEND-09A sonuçları ve numeric onay durumu değiştirilmedi.

## BACKEND-09B — Dynamic gross eki

26 Ekim 2026. Contract/delivery schema4, original market epoch'unda sabitlenmiş adjusted gross ve mevcut pinned costs ile çalışır. Cost quote V2, bank-aware settlement V3, journal schema2 korunur; yeni settlement version veya wallet yoktur. Loan yoksa repayment0; varsa mevcut BANK-01 capped repayment aynı transaction içindedir. Market değişimi costs, loan policy, XP veya historical receipt'i yeniden hesaplatmaz. Pinned market/config drift fail-closed; current selector tarihsel delivery'yi değiştirmez. Bkz. [DYNAMIC_PRICING_CONTRACT](DYNAMIC_PRICING_CONTRACT.md) ve [BACKEND-09B_REPORT](../backend/BACKEND-09B_REPORT.md).

## Gün 5 — Depo bonusu ve soğuk yük eki (9 Aralık 2026)

8 Aralık "Depo modeli" kararını uygular. Yalnız yerel emülatör; production BLOCK devam eder. Bonusu **backend hesaplar**; istemci yalnız gösterir.

**Kural (`warehouse_bonus_v1`, kaynak kod sabiti; politika id'si sözleşme kataloğuna pinlenir):**

```text
facilityCityId == null veya route.originCityId != facilityCityId      -> bonusBps = 0
aksi halde:
  base = coldChain ? (coldRoom ? 1500 : 500) : 1500
  ramps = clamp(loadingDocks, 2, 5)
  bonusBps = base + 200 × (ramps − 2)                                  (5 rampa: 2100; soğuk yük + soğuk oda yok + 5 rampa: 1100)
netOperatingProfit = grossReward − totalOperatingCosts                (> 0, makeCostQuote garantisi)
warehouseBonus     = floor(netOperatingProfit × bonusBps / 10000)     BigInt, aşağı yuvarlama
netReward (ödenen) = netOperatingProfit + warehouseBonus
```

**Tesisin şehri (Ş5, 21 Aralık):** oyuncunun merkezi varsa (`state/cities`) tesisin şehri merkezdir; yoksa tesis kataloğunun `starterCityId`'si (Ankara). Kural ve politika id'si değişmez. Ayrıntı [CITY_UNLOCK_CONTRACT](CITY_UNLOCK_CONTRACT.md) §10a.

**Soğuk yükte rampa payı (9 Aralık owner kararı):** soğuk yüklü sözleşmede de 2'nin üstündeki her rampa +200 bps ekler; taban %5 (soğuk oda yok) veya %15 (soğuk oda var) üstüne eklenir. Uygulama `warehouse_bonus_v1` ile aynıdır; politika id'si değişmez.

**Ne zaman hesaplanır:** teklif üretiminde (`generateContractOffers`), şirketin tesis durumu (`facilityCityId`, `loadingDocks`, `coldRoom`) okunarak **terms'e pinlenir**. `loadingDocks = 2 + claim edilmiş extra_ramp` ve `coldRoom = claim edilmiş cold_room var`: süresi bitmiş ama `claimStructureCompletion` ile claim edilmemiş rampa/soğuk oda bonusa (soğuk yük dahil) katılmaz ([FACILITY_CONTRACT](FACILITY_CONTRACT.md) §0.9, 10 Aralık owner kararı). Kabul edilmiş/başlamış sözleşme yeniden fiyatlanmaz; teklif sonrası claim edilen rampa yalnız sonraki tekliflere yansır. `acceptContract` terms'i pinlenmiş girdilerle yeniden üretir (canlı tesisle değil). Tesisi provision edilmemiş şirkette `facilityCityId:null`, bonus 0.

**Pinlenen terms bloğu** (yalnız katalogda `warehouseBonusPolicy` varsa; [CONTRACT_CONTRACT](CONTRACT_CONTRACT.md) Gün 5 eki):

```text
coldChain: bool
warehouse: { policy:"warehouse_bonus_v1", facilityCityId:string|null, loadingDocks:2..5, coldRoom:bool, bonusBps:0..2100, bonus:int }
```

`bonus` ve `bonusBps` okumada girdilerden yeniden hesaplanır; uyuşmazlık `FAILED_PRECONDITION` (repair yok). `facilityCityId:null` iken `loadingDocks:2, coldRoom:false, bonusBps:0, bonus:0` zorunludur.

**Ödeme:** `claimDeliveryReward` cüzdana `netReward` (bonus dahil) yazar; ledger `delta`, settlement journal `balanceAfter` ve banka geri ödeme tabanı (`repaymentBps × netReward`) bonus dahil tutardır. Journal şekli değişmez (bonus termsHash ile kanıtlanır).

**DTO (`settlement`, settlementVersion 2 ve 3):** iki alan eklenir, `netReward` bonusu içerir:

```json
"settlement":{"settlementVersion":2,"policy":"synthetic_net_claim_v1","grossReward":"450000","fuelCost":"80000","driverCost":"30000",
 "maintenanceCost":"20000","tollCost":"10000","totalOperatingCosts":"140000","warehouseBonusBps":1500,"warehouseBonus":"46500",
 "netReward":"356500","currency":"LGC","scale":2}
```

`warehouseBonusBps` integer, `warehouseBonus` decimal minor-unit string. Politikasız (eski) sözleşmelerde `0` / `"0"` ve `netReward` eskisiyle aynıdır. İstemci bonus veya net hesaplamaz.

## İ6 eki — Hız primi (12 Aralık 2026)

`route_choice_v2` sözleşmelerinde ödenen net = `settlement.netReward` + `warehouse.bonus` + hız primi ([ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md) "İ6 eki"). Prim terms'ten (seçenekler + geçerli rota) saf olarak türetilir, ayrıca saklanmaz; journal `quote` alanı değişmez, ledger `delta` ve `balanceAfter` primi içerir. Banka geri ödemesi (BANK-01) aynı ödenen net üzerinden çalışır. DTO'ya yalnız v2 terms'te `speedPremiumBps`, `speedPremium` eklenir.

## FB8 eki — `route_choice_v3` (13 Aralık 2026)

Hız primi ve ödenen net `route_choice_v3` sözleşmelerinde `route_choice_v2` ile aynıdır; DTO'daki `speedPremiumBps`, `speedPremium` alanları v2 ve v3 terms'inde bulunur ([ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md) "FB8 eki").
