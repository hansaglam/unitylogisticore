# LogistiCore — Command Contract

> 31 Aralık 2026: oyun komutları ve okumaları tek işlevden gönderir; istek ve yanıt değişmedi. Adres: [GAME_DOOR_CONTRACT](GAME_DOOR_CONTRACT.md).

Durum: BACKEND-03. **IMPLEMENTED:** yalnız internal TypeScript `executeCommand`; callable endpoint eklenmedi. `localHealth` ve `ensurePlayerIdentity` sözleşmeleri değişmedi. Aşağıdaki request/response örnekleri gelecekteki komuta özgü Unity entegrasyonuna hazırlıktır; bugün çağrılabilir oyun endpoint'i değildir.

## Request ve trusted sınır

```json
{"protocolVersion":1,"idempotencyKey":"synthetic-request-0001","payload":{"label":"proof"}}
```

Komut adı server'ın sabit CommandDefinition nesnesinden gelir, request'ten gelmez. Yalnız üç üst alan kabul edilir. UID yalnız callable adapter'ın doğrulanmış request.auth context'inden alınmalıdır. CommandDefinition.validate payload'ın alanlarını/tiplerini allowlist ile doğrulayıp normalize etmek zorundadır; client UID/owner/role, nihai fiyat, ödül veya bakiye kabul edilemez. Sentetik label yalnız test fixture'ındadır; para API'si değildir. Ortak executor komuta özgü validator'ın yerine geçmez.

Protokol yalnız numeric 1. Key 1–128 ASCII karakter: A–Z, a–z, 0–9, underscore, hyphen; `__...__` reserved biçimi reddedilir. Slash/space/unicode key yok. Unity yeni intent için en az 128-bit rastgele key üretmeli ve aynı intent'in retry'larında aynı key/payload'ı saklamalı; biçim kontrolü entropy garantisi değildir. UID değişiminde eski hesabın intent/cache'i yeni UID'ye taşınmaz.

Request canonical JSON UTF-8 en fazla 8192 byte, result en fazla 8192 byte; azami depth 12 ve 2048 ziyaret edilen değer. Yalnız plain JSON, finite numbers, ordered arrays; object key'leri sıralanır, -0 → 0. Undefined, Date, class, getter, cycle ve prototype anahtarları reddedilir. Domain string normalizasyonu (trim/case vb.) command validator'a aittir; generic executor rastgele metni değiştirmez. Validator sonrası payload da bounded/canonical JSON kopyasıdır.

SHA-256 fingerprint: canonical `{command, protocolVersion:1, companyId, payload}`. Scope yoksa companyId=null. Client'ın şirket ID'si yalnız intent olabilir; optional resolveCompany aynı transaction içinde canonical mapping okur. Scope 1–128 ASCII alnum/underscore/hyphen. Resolver read-only olmalı ve aynı mantıksal intent için kararlı scope çözmelidir. Mapping değişip farklı scope çözerse eski key IDEMPOTENCY_CONFLICT verir; yeni scope'a eski etki taşınmaz. Resolver replay sırasında da çalışır; erişilebilirliği ve bu scope kararlılığı replay önkoşuludur. Gelecek şirket transferi/remapping politikası ayrı review gerektirir.

## Receipt — IMPLEMENTED schema v1

`v2Players/{trustedUid}/commands/{idempotencyKey}`:

| Alan | Tür / kural |
|---|---|
| receiptSchemaVersion | 1 |
| command | Server-selected sabit komut adı, 1–64 ASCII alnum; ilk harf |
| protocolVersion | 1 |
| requestFingerprint | 64 karakter SHA-256 hex |
| companyId | resolved canonical scope veya null |
| result | En fazla 8192 byte public JSON |
| committedAt | Firestore serverTimestamp |
| expiresAt | Commit anı (sunucu saati) + 30 gün; Firestore TTL politikası için (9 Aralık 2026, D-4). Eski receipt'lerde yoktur. |

Receipt toplamı metadata dahil yaklaşık 10 KiB altında tutulur. Key belge yolundadır; tokens, credentials, email veya raw request saklanmaz. Result whitelist'inin sensitive veri taşımamasından command yazarı sorumludur. Receipt saklama süresi (9 Aralık 2026, D-4): yeni receipt'ler `expiresAt = commit + 30 gün` taşır. Süre 10 Aralık 2026'da onaylandı (30 gün). TTL politikası `backend/firestore.indexes.json` `fieldOverrides` içinde tanımlıdır: `commands` ve `rateLimits` koleksiyon gruplarında `expiresAt` için `ttl: true`, tek alan indeksi yok. Politika canlı projede yalnız Firestore indeksleri **kullanıcıyla** deploy edildiğinde etkin olur (`docs/backend/PRODUCTION_ENTRYPOINT_PLAN.md` §5); emulator TTL uygulamaz. Kod hiçbir receipt silmez, delete job yoktur. TTL açılana kadar ve `expiresAt` taşımayan eski receipt'ler kalıcıdır. Idempotent replay en az 30 gün garantilidir; 30 günden eski bir key'in yeniden gönderilmesi yeni komut sayılabilir. İstemci her niyet için yeni key üretir ve finansal komutu otomatik tekrarlamaz, bu yüzden pratik replay penceresi dakikalardır. Ödül tekilliği receipt'e değil kalıcı `claims/{source}` + `ledger/{opId}` belgelerine dayanır; bunlara TTL uygulanmaz. Bozuk receipt overwrite/repair edilmez; FAILED_PRECONDITION. Semantik/protocol/normalizasyon değişiklikleri eski receipt'lerle uyum gerektirir; aynı komut adı altında sessiz semantik değişimi yapılmamalıdır.

## Transaction garantisi ve replay

Auth/envelope/validator → transaction receipt read → optional scope read → fingerprint → mevcut receipt doğrulama/replay veya domain apply → receipt create. Domain callback ownership ve tüm değişebilir önkoşulları aynı transaction içinde, bütün yazılardan önce okumalıdır. `requireCompanyOwner(db, auth, companyId, transaction)` bu read aşamasında kullanılabilir. Native permission-denied normalize edilir; not-found/failed-precondition ortak FAILED_PRECONDITION olur, özel şirket bilgisi sızmaz.

Domain writes ve receipt **aynı transaction** ile commit olur. Callback tekrar çalışabilir; dış HTTP, mail, log tabanlı etki, rastgele business sonucu veya transaction dışı write yapamaz. Callback trusted server kodudur; executor keyfi server kodunu sandbox etmez. Callback receipt silmemeli/değiştirmemeli ve farklı UID'nin state'ine yazmamalıdır. Firestore read-after-write'ı reddeder; test bunu rollback ile doğrular. [Resmi transaction davranışı](https://firebase.google.com/docs/firestore/manage-data/transactions).

İlk başarıda serverTimestamp commit sonrası receipt read ile çözülür. Bu ek read başarısız olsa bile commit geri alınmış sayılmaz; aynı key ile retry yapılır. Replay receipt result ve özgün committedAt-derived serverTime'ı döndürür; yeni response zamanı üretmez ve domain callback'i çalıştırmaz. Scope aynı kaldığında aynı UID+key+normalize request aynı committed outcome verir. Farklı payload/command/scope IDEMPOTENCY_CONFLICT. Farklı UID bağımsız namespace'tir.

```json
{"protocolVersion":1,"serverTime":"2026-10-16T12:00:00.000Z","result":{"count":1,"status":"recorded"}}
```

Bu sentetik internal başarı örneği ve replay cevabı aynıdır. serverTime UTC ISO-8601 millisecond gösterimidir; Firestore timestamp nanosecond hassasiyeti receipt'te korunur. Replay saati güncel zaman senkronizasyon kaynağı değildir. BACKEND-02 identity callable'ının her yanıtta taze serverTime üretmesi değişmedi.

Başarısız transaction başarılı receipt bırakmaz. Önkoşullar sonradan sağlanırsa daha önce hata veren key başarılı olabilir. **Farklı key'ler aynı reward'ı iki kez talep etmeyi engellemez:** gelecekte claim marker/domain uniqueness aynı transaction'a eklenmelidir. Şirket tekilliği ve finans invariant'ları uygulanmış değildir.

## Hatalar ve Unity retry

| details.code | Callable code | messageKey |
|---|---|---|
| UNAUTHENTICATED | unauthenticated | errors.unauthenticated |
| INVALID_ARGUMENT | invalid-argument | errors.invalid_argument |
| UNSUPPORTED_PROTOCOL | failed-precondition | errors.unsupported_protocol |
| IDEMPOTENCY_CONFLICT | already-exists | errors.idempotency_conflict |
| PERMISSION_DENIED | permission-denied | errors.permission_denied |
| FAILED_PRECONDITION | failed-precondition | errors.failed_precondition |
| RETRY_LATER | unavailable | errors.retry_later |
| INTERNAL | internal | errors.internal |
| COMMAND_RATE_LIMITED | resource-exhausted | errors.command_rate_limited |
| STORE_UNAVAILABLE | unavailable | errors.store_unavailable (yalnız `claimStorePurchase`) |
| STORE_EVIDENCE_INVALID | invalid-argument | errors.store_evidence_invalid (yalnız `claimStorePurchase`) |
| STORE_PURCHASE_PENDING | failed-precondition | errors.store_purchase_pending (yalnız `claimStorePurchase`) |
| STORE_PURCHASE_REFUNDED | failed-precondition | errors.store_purchase_refunded (yalnız `claimStorePurchase`) |
| STORE_PACK_ALREADY_OWNED | already-exists | errors.store_pack_already_owned (yalnız `claimStorePurchase`) |
| STORE_RESTORE_LIMIT | resource-exhausted | errors.store_restore_limit (yalnız `claimStorePurchase`) |
| STORE_PURCHASE_USED | already-exists | errors.store_purchase_used (yalnız `claimStorePurchase`, Altın ürünleri) |
| INSUFFICIENT_GOLD | failed-precondition | errors.insufficient_gold (yalnız `unlockCity`, `payWith:"gold"`) |
| AD_REWARD_LIMIT_REACHED | resource-exhausted | errors.ad_reward_limit_reached (yalnız `beginAdReward`) |
| AD_REWARD_NOT_AVAILABLE | failed-precondition | errors.ad_reward_not_available (`beginAdReward`, `claimAdReward`) |
| AD_REWARD_NOT_FOUND | failed-precondition | errors.ad_reward_not_found (`claimAdReward`, `unlockCity` + `adRewardId`) |
| AD_REWARD_PENDING | failed-precondition | errors.ad_reward_pending (`claimAdReward`, `unlockCity` + `adRewardId`) |
| READ_RATE_LIMITED | resource-exhausted | errors.read_rate_limited (yalnız okuma callable'ları) |

```json
{"code":"IDEMPOTENCY_CONFLICT","messageKey":"errors.idempotency_conflict"}
```

Örnek HttpsError.details'tır; yeni callable wire endpoint'i değildir. EN/TR/DE client localization. Stack, DB path, private state veya raw exception public hata içine konmaz. Tanınan transient gRPC 4/10/14 unavailable olarak eşlenir; bilinmeyen hatalar INTERNAL kalır, beklenen domain hatası diye sunulmaz. Framework/network hatası details taşımayabilir; client fallback gerekir. Production observability/redaction politikası ertelendi.

Timeout/kayıp cevap/RETRY_LATER için bounded exponential backoff+jitter ve aynı key/intent kullanın; hatada yeni key üretmeyin. INTERNAL commit sonucunu belirsiz bırakabilir; aynı key korunmalı, sonsuz otomatik döngü yapılmamalı. Conflict/invalid/protocol hatasında otomatik retry yok. UID'ye bağlı pending intent cache'i client yetki kanıtı değildir. Direct Firestore read/write default-deny; receipt istemci tarafından değiştirilemez.

## Mağaza satın alması istisnası (25 Aralık 2026 sahip kararı)

"Finansal komut otomatik yeniden denenmez" kuralının tek istisnası `claimStorePurchase`'tır ([STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md)). Oyuncu parasını ödemiştir; oyun kapansa da cevap kaybolsa da paketin ya da Altın'ın teslim edilmesi gerekir.

- İstemci aynı kanıtı yalnız **mağaza bekleyen satın almayı yeniden bildirdiğinde** (oyun açılışı, mağazaya yeniden bağlanma, "Satın alımları geri yükle") yeniden yollar. Kendi zamanlayıcısıyla döngü kurmaz.
- Güvenlidir: server receipt'ten bağımsız olarak mağaza işlem numarasının özetine bakar. Aynı satın alma farklı key ile gelse de ikinci LGC ya da Altın yazılmaz (`already_applied`; Altın başka şirkete verilmişse `STORE_PURCHASE_USED`).
- Başka hiçbir finansal komut bu istisnaya girmez; Altınla şehir açma (`unlockCity`) da girmez.

## UID başına komut hızı (v2.0, 9 Aralık 2026 güvenlik denetimi) — IMPLEMENTED

Her **komut** callable'ı (idempotencyKey taşıyan, durum değiştiren uç) callable adaptöründe, komut işlenmeden önce doğrulanmış UID başına sabit pencereli bir sayaçtan geçer: **60 saniyede en fazla 60 komut**. Okuma callable'ları (`getMy*`, `getStaffHiringOptions`, `localHealth`, `ensurePlayerIdentity`) sayılmaz. Kimliksiz istek sayılmaz; komutun kendisi UNAUTHENTICATED döner. Geçersiz payload, replay ve reddedilen komutlar da sayılır (sayaç kötüye kullanım sınırıdır, iş kuralı değildir). İstek gövdesi boyut sınırını aşan istek sayaca ulaşmadan reddedilir (aşağıda).

- Sınır aşılınca `COMMAND_RATE_LIMITED` (`resource-exhausted`, `errors.command_rate_limited`) döner. Komut **çalıştırılmamıştır**: domain yazısı ve receipt yoktur. İstemci otomatik yeniden denemez (finansal komut kuralı); kullanıcıya kısa bir "çok hızlı" mesajı gösterilir, sonraki elle deneme aynı key/intent ile yapılabilir.
- Sayaç `v2Players/{trustedUid}/rateLimits/commands_{pencere}` belgesidir (`schemaVersion`, `count`, `windowStartsAt`, `expiresAt`). Transaction dışında atomik artırma ile yazılır; komut transaction'ına contention eklemez. İstemci bu belgeyi okuyamaz/yazamaz (default-deny). `expiresAt` canlı ortamda Firestore TTL politikası için ayrılmıştır.
- Sayaç deposu geçici hata verirse `RETRY_LATER`, beklenmeyen hata verirse `INTERNAL` döner; ikisinde de komut çalışmamıştır.
- Bankanın kendi teklif bütçesi (`BANK_RATE_LIMITED`) ayrıca geçerlidir.

Gözlemlenebilirlik: beklenmeyen hata (`INTERNAL`) sunucu loguna yalnız `{event, command, errorName, grpcCode}` alanlarıyla yazılır; UID, token, payload, belge yolu veya ham hata mesajı loglanmaz. Okuma callable'larında aynı kural geçerlidir (9 Aralık 2026, D-6): `{event: "read_internal_failure", read, errorName, grpcCode}`, `read` callable'ın export adıdır. Okumaların davranışı değişmedi: beklenmeyen hata yine `INTERNAL` (okumalarda `RETRY_LATER` eşlemesi yok).

## UID başına okuma hızı (v2.0, 9 Aralık 2026, D-3) — IMPLEMENTED

Okuma callable'ları (`getMy*`, `getStaffHiringOptions`, `ensurePlayerIdentity`) doğrulanmış UID başına cömert bir sabit pencereden geçer: **her okuma callable'ı için 60 saniyede en fazla 120 çağrı**. `localHealth` sayılmaz. Sayaç sunucu örneğinin belleğindedir: Firestore okuma/yazma eklemez, okuma maliyeti değişmez. Bu yüzden sınır callable ve sunucu örneği başınadır (canlıda birden çok örnek açılırsa toplam üst sınır örnek sayısıyla çarpılır); küresel kota değildir, tek istemcinin ani yükünü keser. Asıl bot koruması canlıda App Check'tir.

- Sınır aşılınca `READ_RATE_LIMITED` (`resource-exhausted`, `errors.read_rate_limited`) döner; okuma çalışmamıştır. Normal istemci bu sınıra yaklaşmaz (ekran başına birkaç okuma, yoklama aralıkları ≥ 1 sn). İstemci sıkı döngüde tekrar denememeli; bir sonraki yenilemede okuma yeniden yapılır.
- Kimliksiz istek sayılmaz; okumanın kendisi UNAUTHENTICATED döner. Bellek sınırlıdır (örnek başına en fazla 10.000 UID izlenir; fazlası izlenmez ve geçer), saat hatasında sınır uygulanmaz (fail open).

## İstek gövdesi boyutu (v2.0, 9 Aralık 2026, D-7) — IMPLEMENTED

Her callable (komut, okuma, `localHealth`) adaptörde, kimlik/sayaç/Firestore/doğrulamadan **önce** ham HTTP gövdesini ölçer (`rawBody`, yoksa `Content-Length`): **16.384 byte** üstü `INVALID_ARGUMENT` (`errors.invalid_argument`) döner; komut çalışmaz, komut hız sayacı artmaz, receipt yazılmaz. Kanonik komut verisi zaten ≤ 8192 byte'tır; 16 KiB `{"data": ...}` sarmalayıcısına ve boşluklara pay bırakır. Boyut bilinmiyorsa geçer (doğrulayıcılar sınırlamaya devam eder). Not: gövde bu noktada çerçeve tarafından zaten ayrıştırılmıştır (emulator ve Cloud Run sınırı 32 MiB); daha erken bir sınır yalnız `onRequest` ile mümkündür ve gerekmiyor.

## Kapsam, maliyet ve ertelenen işler

IMPLEMENTED: internal executor, canonical fingerprint, durable receipt, bounded result, structured errors, gerçek emülatör transaction kanıtı. Test operasyonu sadece tests dosyasında; runtime export veya admin/grant callable yok.

Receipt overhead: ilk başarıda transaction içinde 1 receipt read + 1 receipt write ve commit sonrası 1 receipt read; replay 1 receipt read/0 write. Scope resolver ve domain okumaları eklenir; contention callback retry'ları ek read maliyeti getirir. UID+key başına contention var, global sayaç/hotspot yok. Index fan-out maliyeti bu sayıların dışındadır; retention 30 gün TTL (yukarıda); receipt `result` alanı için index exemption canlı plana yazıldı (`PRODUCTION_ENTRYPOINT_PLAN.md`).

PROPOSED: gelecek komuta özgü callable adapter'ları; immutable scope policy ve Unity retry UX.
DEFERRED: BACKEND-04 company/player bootstrap; BACKEND-05 finans/progression; App Check/IAM, domain uniqueness/ledger, migration eligibility, production observability ve release review.
UNKNOWN: legacy UID/company canonical mapping, money/cash ve level/companyLevel anlamları. Gerçek Firebase DEV/PROD veya gerçek player data kullanılmadı. Yalnız demo-logisticore-local ve mevcut loopback guard. Yerel risk istisnası 16–30 Ekim 2026, ilk kontrol 23 Ekim; CI/untrusted/production'a taşınmaz.
