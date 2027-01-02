# LogistiCore — Company Contract

Durum: BACKEND-04, **IMPLEMENTED / LOCAL-ONLY**. `createCompany` ve `getMyCompanyState` Gen 2 callable'ları `us-central1` bölgesindedir. Tek proje `demo-logisticore-local`; Functions `127.0.0.1:5001`, Auth `127.0.0.1:9099`, Firestore `127.0.0.1:8080`. Production API veya migration izni değildir.

## Kimlik, şirket ID ve şema

Trusted callable Auth UID zorunludur. BACKEND-02 `v2Players/{uid}` belgesinin schemaVersion=1, authUid=uid, identityStatus=active ve createdAt=Firestore Timestamp invariant'ları korunur. Eksik kimlik oluşturulmaz; önce ensurePlayerIdentity gerekir. Bootstrap yalnız `companyId` ekler; diğer metadata ve createdAt değiştirilmez. Identity schemaVersion yükseltilmez.

Şirket ID politikası: `co_` + trusted UID UTF-8 baytlarının tam SHA-256 küçük harf hex özeti (67 ASCII karakter). Aynı UID her anahtarda aynı ID; farklı UID farklı digest. Bu bir yetki veya gizlilik kanıtı değildir; güvenlik server ownership kontrolünden gelir. UID hash çakışması halinde owner/mapping invariant'ı fail-closed olur; belge overwrite edilmez.

Canonical yollar:

- `v2Players/{uid}.companyId` → deterministic ID.
- `v2Companies/{companyId}` → yalnız schemaVersion=1, ownerUid=uid, name, bootstrapStatus=`foundation_pending_economy`, createdAt=serverTimestamp.
- `v2Players/{uid}/commands/{key}` → BACKEND-03 durable receipt.

updatedAt/stateVersion eklenmedi; henüz metadata mutation yok. Şirketin finans/progression/inventory alt belgesi oluşturulmaz. `economyReady:false` API'nin derived sabit bilgisidir; finansın sıfırlandığı anlamına gelmez. Tanınmayan şirket status/schema, ek alanlar veya uyumsuz name/owner/createdAt güvenli hata verir.

## createCompany — IMPLEMENTED

Unity Callable SDK payload:

```json
{"protocolVersion":1,"idempotencyKey":"synthetic-company-request-001","payload":{"name":"Synthetic Logistics"}}
```

Sentetik SDK başarı cevabı:

```json
{
  "protocolVersion":1,
  "serverTime":"2026-10-16T12:00:00.000Z",
  "result":{
    "companyId":"co_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    "name":"Synthetic Logistics",
    "schemaVersion":1,
    "bootstrapStatus":"foundation_pending_economy",
    "economyReady":false
  }
}
```

ID örneği sentetik biçim fixture'ıdır; gerçek ID server tarafından trusted UID'den üretilir, client input değildir. HTTP test zarfı request `data`, response dış `result`; Unity SDK bunları elle eklemez.

Strict envelope BACKEND-03 ile aynı; payload yalnız name. uid, ownerUid, companyId, balance, cash, money, xp, level, reputation, isAdmin, role, startingFunds ve diğer ek alanlar hem üst seviyede hem payload'da reddedilir. Protokol yalnız numeric 1; anahtar ve 8192-byte request sınırları COMMAND_CONTRACT ile aynıdır.

### Şirket adı kuralları (22 Aralık sahip kararı 1; `createCompany` ve 2 Ocak 2027'den beri `renameCompany`)

Ad sunucuda bu sırayla işlenir; ilk tutmayan kural hatayı belirler:

1. `name` string değilse (eksik, sayı, null…) → `INVALID_ARGUMENT` (bozuk istek; ad ekranı bunu göstermez).
2. Ham değer 512 UTF-8 byte'ı aşarsa → `COMPANY_NAME_TOO_LONG`.
3. Unicode **NFC**; Zs boşluk dizileri (normal boşluk, NBSP vb.) **tek ASCII boşluğa indirilir** (iç boşluklar birleşir: `Yıldız   Lojistik` → `Yıldız Lojistik`); baştaki ve sondaki boşluklar silinir.
4. Kalan her karakter Unicode **harf** (`\p{L}`), **ondalık rakam** (`\p{Nd}`) ya da ASCII boşluk olmalı; değilse → `COMPANY_NAME_INVALID_CHARACTERS`. Noktalama (`.` `-` `&` `'`), sembol, emoji, sekme/satır sonu, kontrol ve görünmez karakterler (zero-width, yön işaretleri), birleşik işaretler (NFC sonrası kalan `\p{M}`) reddedilir. TR/EN/DE harfleri (ç ğ ı İ ö ş ü ä ß) NFC'de tek harftir ve kabul edilir.
5. Uzunluk 3. adımdan sonraki **Unicode code point** sayısıdır: 3'ten az → `COMPANY_NAME_TOO_SHORT` (yalnız boşluk ya da boş ad dahil), 20'den çok → `COMPANY_NAME_TOO_LONG`.
6. Küfür süzgeci (tr/en/de, küçük ve belgeli bir liste, `company.ts` `BLOCKED_NAME_WORDS`) → `COMPANY_NAME_BLOCKED`. Yalnız **tam kelime** eşleşir (Scunthorpe sorunu yok: `Sikke`, `Classic`, `Scunthorpe` geçer). Karşılaştırmadan önce kelime küçük harfe çevrilir (`İ`→`i`, `I`→`i`; `ı` ayrı harf kalır, `sık` geçer), `ß`→`ss`, basit leet rakamları harfe çevrilir (`0`→o, `1`→i, `3`→e, `4`→a, `5`→s, `7`→t). Aksanlar silinmez (ör. `göt` engelli, `Got` geçer). Bitişik yazılmış kelimeler yakalanmaz; süzgeç kasıtlı olarak basittir.

Saklanan ve sonuçta dönen ad, 3. adımın çıktısıdır (büyük/küçük harf korunur). Örnek `  Yıldız  Lojistik ` → `Yıldız Lojistik`, decomposed `Mu\u0308ller` → `Müller`. Global ad tekilliği yok. Ad literal display verisidir; Unity markup olarak yorumlamamalı, rich-text'i kapatmalı/escape etmelidir. Ad `renameCompany` ile değişir (2 Ocak 2027; öncesinde v2.0'da değişmezdi).

**Mevcut şirketler adlarını korur:** kurallar yalnız yeni `createCompany` ve `renameCompany` isteğine uygulanır. Kayıtlı ad okunurken (`getMyCompanyState`, tüm komutların şirket okuması) eski kural sürer: NFC, Zs birleşmiş, kırpılmış, 2–64 code point, en az bir harf/rakam, kontrol/görünmez karakter yok. Doğrulama idempotency replay'inden önce çalışır; aynı key ile yeni kurallara uymayan adla gelen tekrar, eski receipt'i değil ad hatasını alır.

## renameCompany (2 Ocak 2027, sahip; IMPLEMENTED, emülatör)

Şirketin adını değiştirir. İlk değişiklik her şirkete ücretsizdir (yeni kurulanlar dahil), sonraki her değişiklik **10.000 LGC**'dir (`COMPANY_RENAME_V1`).

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_rename_001","payload":{"name":"Kuzey Yıldızı"}}
{"companyId":"<id>","name":"Kuzey Yıldızı","price":"1000000","balance":"4000000","currency":"LGC","scale":2,"operationId":"<sha256>","nextPrice":"1000000"}
```

- Ad kuralları ve hataları `createCompany` ile aynıdır (yukarıda). Şirketi ya da ekonomisi olmayan oyuncuda `FAILED_PRECONDITION`; ad şimdikiyle aynıysa `COMPANY_NAME_UNCHANGED` (`failed-precondition`, para alınmaz); para yetmezse `INSUFFICIENT_FUNDS`.
- Ücretsiz değişiklikte `price` `"0"`dır, defter satırı ve `operationId` yoktur. Ücretlide defter satırı: reason `company_rename`, kalıcı source `company_rename_{kaçıncı değişiklik}` (claim + ledger). XP ve Şirket Puanı vermez.
- Tek transaction: şirket belgesinde yalnız `name`, sayaç `v2Companies/{companyId}/state/name` `{schemaVersion:1, changes, updatedAt}`, defter ve makbuz. Şirket belgesinin biçimi değişmez; sayaç yoksa hiç değişiklik yapılmamıştır (migration yok).
- Finansal komuttur: istemci kendiliğinden yeniden denemez.
- `getMyCompanyState` ek alanı (additive): ekonomisi hazır şirkette `"nameChange":{"price":"0","laterPrice":"1000000","currency":"LGC","scale":2}`: sıradaki değişikliğin bedeli ve ondan sonrakilerinki (ücretsiz hak kullanılmadan önce oyuncuya söylenir). Alan yoksa (eski sunucu) istemci değiştirme düğmesini göstermez; bedel istemcide yazılı değildir.
- `getMyCompanyState` ek alanı (additive, 2 Ocak 2027): ekonomisi hazır şirkette `"teamGift":{"status":"ready","requiredLevel":2}`. `status`: `locked` (seviye yetmiyor), `ready` (bekliyor), `taken` (alındı), `fleet_full` (4 tır var). Alan yoksa (eski sunucu) hediye yoktur. Kurallar: [FLEET_CONTRACT](FLEET_CONTRACT.md) "İkinci tır hediyesi".

## Atomiklik, concurrency ve replay

`executeCommand` tekrar kullanılır; ayrı idempotency mekanizması yok. Transaction receipt'i okur; scope resolver aynı transaction'da üç sabit belgeyi okur: player, deterministic company, v2MigrationRecords/{uid} (eski oyun kaydı 23 Aralık'tan beri burada okunmaz, bkz. "Eski oyuncu"). Kimlik/eligibility/mapping/company invariant'ları doğrulanır. Bu snapshot yalnız çağrı/transaction-attempt kapsamındaki WeakMap'te tutulur; SDK retry'ında resolver tekrar okur, stale process cache yoktur. Apply aynı snapshot'ı kullanır; yinelenen DB okuması yok.

Geçerli kimliğin companyId alanı hiç yok ve deterministic şirket yoksa create uygundur. Null/boş/farklı companyId, mapping var/company yok veya mapping yok/company var hata verir. Foreign mapping takip edilmez; başka UID şirketi okunmaz. Geçerli mevcut şirket farklı key'de COMPANY_EXISTS döndürür. İlk bootstrap company create + yalnız player.companyId update + receipt create olarak aynı commit'te tamamlanır. Bütün okumalar yazılardan öncedir. Aynı UID+farklı key yarışı da player/company contention sayesinde yalnız tek şirket ve tek başarılı receipt üretir.

Aynı key + aynı normalize name, **güncel kimlik/eligibility/kayıt tutarlılığı geçerliyken**, original committed result ve original serverTime'ı replay eder. Farklı name aynı key'de IDEMPOTENCY_CONFLICT; normalizasyonda eşit ad aynı istektir. Yeni key ad değiştirmez. Replay yazı yapmaz. Daha sonra suspension, migration marker veya kayıt bozulması oluşursa eski receipt bu kontrolleri aşamaz; receipt silinmez/onarılmaz. Receipt geçmiş sonucu gösterir, güncel state yerine geçmez. Kayıp cevapta aynı key/payload ile retry; farklı key ile ikinci bootstrap yok.

## getMyCompanyState — IMPLEMENTED

Request yalnız:

```json
{"protocolVersion":1}
```

Şirketsiz geçerli oyuncu:

```json
{"protocolVersion":1,"serverTime":"2026-10-16T12:00:00.000Z","result":{"hasCompany":false}}
```

Şirketi olan oyuncu `hasCompany:true` ile createCompany result alanlarını alır. Ad/ID yalnız canonical mapping ve ownerUid aynı trusted UID için tutarlıysa döner. Read-only Firestore transaction sabit belgeleri tutarlı snapshot'tan okur; create/update/receipt yazısı yapmaz. Taze response serverTime üretir; create replay zamanından farklıdır. Arbitrary UID/companyId kabul etmez; list/query scan yoktur. Foreign/missing/malformed kayıtlar ortak COMPANY_STATE_INVALID ile reddedilir; başka şirket adı/owner/veri dönmez.

### `foundedAt` ek alanı (21 Aralık 2026, additive)

`hasCompany:true` result'una `foundedAt` eklenir; istek değişmez:

```json
"foundedAt":"2026-12-01T09:30:00.000Z"
```

- Kaynak, `createCompany` transaction'ının yazdığı mevcut `v2Companies/{companyId}.createdAt` alanıdır (`FieldValue.serverTimestamp()`, sunucu saati). Yeni alan saklanmaz; okuma bu Timestamp'i ISO 8601 UTC string'e (`toDate().toISOString()`, milisaniyeli, `Z`) çevirir. İstemci saati hiçbir aşamada kullanılmaz.
- `readFoundation` şirket belgesinde `createdAt`'in Timestamp olmasını zaten zorunlu tutar; geçersizse okuma `COMPANY_STATE_INVALID` ile reddedilir, yani `hasCompany:true` iken alan her zaman vardır. Pending ve ready şirkette aynıdır.
- Unity bunu oyuncuya ham ISO olarak göstermez: Şirket kartındaki "Kuruluş" satırı yalnız tarihi, Türkiye saatine (sabit UTC+3, `LocalizedFormatting`) göre gösterir. Alan yoksa (eski backend) satır boş kalır.

### `founder` ek alanı (23 Aralık 2026, additive)

Yalnız Kurucu ödülü almış şirkette `hasCompany:true` result'una eklenir; istek değişmez, diğer herkeste alan **yoktur**:

```json
"founder":{"grantedAt":"2026-12-31T09:30:00.000Z","amountMinor":"1500000","currency":"LGC","scale":2,"gold":50}
```

- Kaynak, ödülün defter satırıdır (`ledger`, reason `founder_reward`; [ECONOMY_CONTRACT](ECONOMY_CONTRACT.md) "Kurucu ödülü"). Şirket belgesine alan eklenmez. Satır bozuksa okuma fail-closed olur.
- Unity: alan varsa Şirket ekranında adın yanında Kurucu rozeti görünür ve ilk açılışta bir kez karşılama ekranı çıkar; tutar buradan gelir, istemcide sabit yoktur.
- `gold` (25 Aralık 2026, additive; IMPLEMENTED, emülatör): ödülün Altın'ı, tam sayı; kaynağı Altın defterindeki `gold_founder` satırıdır. Satır yoksa alan **yoktur**.

### `packBadge` ek alanı (25 Aralık 2026, additive; IMPLEMENTED, emülatör)

Yalnız **rozetli** paketi (v2.0'da Anadolu Hattı) etkin olan şirkette `hasCompany:true` result'una eklenir ([STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md) §5b); Ege ve Karadeniz Hattı'nda, diğer herkeste ve tam iadeden sonra alan **yoktur**:

```json
"packBadge":{"badgeId":"anatolian_line","grantedAt":"2026-12-25T10:00:00.000Z"}
```

- Unity: Şirket ekranında adın yanında "Anadolu Hattı" rozeti görünür; Kurucu rozeti de varsa ikisi yan yanadır. v2.0'da rozeti yalnız sahibi görür. İstemcinin tanımadığı `badgeId` gösterilmez.

## Eski oyuncu (23 Aralık 2026 sahip kararı)

Eski oyunun kaydı (`users/{uid}`, `users/{uid}/serverState/current`) artık hiçbir okuma veya komutu durdurmaz: oyuncu v2.0'da sıfırdan başlar. Eski para, seviye ve filo okunmaz, çevrilmez, taşınmaz; v2 `users/` altına hiçbir şey yazmaz (tek istisna oyuncunun kendi hesap silme isteği). Kaydın yalnız varlığı ve sunucu oluşturma zamanı, ekonomi kurulurken Kurucu hakkı için okunur.

## Migration ve progress koruması

`v2MigrationRecords/{uid}` belgesinin herhangi bir varlığı; player veya company üzerindeki `migration` ile başlayan herhangi bir field (case-insensitive, false/completed dahil) MIGRATION_REQUIRED üretir. Bu konservatif yerel gate'tir: marker anlamını yorumlamaz, tamamlandığını varsaymaz. Unknown legacy money/cash, level/companyLevel değerleri dönüştürülmez. Mapping inconsistency otomatik repair edilmez. Missing/suspended/malformed identity FAILED_PRECONDITION'dır.

Bu sabit yollar dışında üretimde kalmış orphan şirketleri veya bilinmeyen legacy şemaları keşfetmez. Gerçek kullanıcı eligibility kanıtı, UID/owner mapping, authorized discovery, backup/restore ve cutover/migration tasarımı tamamlanmadan production bootstrap **BLOCK**. Sentetik fixture başarısı production discovery/migration kanıtı değildir.

## Hatalar ve localization

| details.code | Callable code | messageKey |
|---|---|---|
| UNAUTHENTICATED | unauthenticated | errors.unauthenticated |
| INVALID_ARGUMENT | invalid-argument | errors.invalid_argument |
| UNSUPPORTED_PROTOCOL | failed-precondition | errors.unsupported_protocol |
| IDEMPOTENCY_CONFLICT | already-exists | errors.idempotency_conflict |
| COMPANY_EXISTS | already-exists | errors.company_exists |
| COMPANY_NAME_TOO_SHORT | invalid-argument | errors.company_name_too_short |
| COMPANY_NAME_TOO_LONG | invalid-argument | errors.company_name_too_long |
| COMPANY_NAME_INVALID_CHARACTERS | invalid-argument | errors.company_name_invalid_characters |
| COMPANY_NAME_BLOCKED | invalid-argument | errors.company_name_blocked |
| COMPANY_NAME_UNCHANGED | failed-precondition | errors.company_name_unchanged |
| TEAM_GIFT_LOCKED | failed-precondition | errors.team_gift_locked |
| TEAM_GIFT_TAKEN | already-exists | errors.team_gift_taken |
| TEAM_GIFT_FLEET_FULL | failed-precondition | errors.team_gift_fleet_full |
| COMPANY_STATE_INVALID | failed-precondition | errors.company_state_invalid |
| MIGRATION_REQUIRED | failed-precondition | errors.migration_required |
| FAILED_PRECONDITION | failed-precondition | errors.failed_precondition |
| RETRY_LATER | unavailable | errors.retry_later |
| INTERNAL | internal | errors.internal |

Ad hataları (22 Aralık) zarfı değiştirmez: callable code `invalid-argument`, `details` her zaman yalnız `{"code","messageKey"}` taşır; reddedilen ad, sınır değerleri veya eşleşen kelime dönmez. İstemci `details.code`'u kendi en/tr/de anahtarına çevirir (ör. "Ad en az 3 karakter olmalı", "Ad en fazla 20 karakter olabilir", "Yalnız harf, rakam ve boşluk", "Bu ad kullanılamaz"). Sınırlar (3, 20) sözleşmede sabittir. Ad hataları receipt yazmaz ve hiçbir şey oluşturmaz; oyuncu adı düzeltip yeniden gönderir (istemci düzeltilmiş ad için yeni key kullanır; aynı key de çalışır, çünkü reddedilen istekte receipt yoktur).

```json
{"code":"COMPANY_NAME_BLOCKED","messageKey":"errors.company_name_blocked"}
```

Create protokol hatası UNSUPPORTED_PROTOCOL; read'in tek-alan validator'ı BACKEND-02 ile uyumlu biçimde INVALID_ARGUMENT üretir. Read beklenmeyen altyapı hatası INTERNAL; create transient eşlemesi BACKEND-03 ile aynı. Framework token/network hatası details taşımayabilir. EN/TR/DE client key mapping ve güvenli fallback kullanmalı; raw error text/stack gösterilmez.

Sentetik details fixture:

```json
{"code":"MIGRATION_REQUIRED","messageKey":"errors.migration_required"}
```

Company exists/invalid/migration hatasında yeni key ile otomatik bootstrap döngüsü açılmaz. Geçici network hatasında aynı intent/key, bounded backoff. Başarısız işlemler successful receipt oluşturmaz.

## Unity başlangıç akışı ve gelecek sınırı

IMPLEMENTED local akış: SDK Auth → ensurePlayerIdentity → getMyCompanyState → hasCompany=false ise kullanıcı ad intent'i ve yeni key ile createCompany. MIGRATION_REQUIRED/invalid durumda dur ve destek/review göster. Foundation şirketine gameplay satın alma/ödül ekranı hazır kabul edilmez. Cache UID'ye bağlı, non-authoritative; sign-out/UID değişiminde temizlenir. Direct Firestore read/write default-deny, client owner/finans hesaplamaz. Aynı Auth user'a email linking UID'yi/şirket bağını korur; ayrı UID sign-in transfer değildir.

PROPOSED BACKEND-05 transition: versioned, ürünce onaylı finans/progression kuralları ile ayrı authoritative transaction; yalnız uygun foundation şirketini initialize edip explicit economy-ready lifecycle'a geçirir. Bugünkü read strict status/schema nedeniyle bu değişim öncesinde uyumlu sözleşme/review gerekir. Zero balance/XP veya başlangıç currency icat edilmedi.

DEFERRED: name-change ayrı authorized command; company transfer deterministic UID-ID politikasının ayrı migration/ownership tasarımını gerektirir, mevcut create tekrar kullanılamaz. Account merge, ekonomi, oyun varlıkları ve production deployment yok. UNKNOWN: legacy marker anlamı ve production canonical mappings.

## Okuma/yazma maliyeti

Contention retry ve index maliyeti hariç yaklaşık belge sayıları:

| Akış | Reads | Writes |
|---|---:|---:|
| İlk create | 6 transaction (receipt + 5 state) + 1 post-commit receipt | 3 (company/player/receipt) |
| Aynı key replay | 6 | 0 |
| Farklı key duplicate | 6 | 0 |
| getMyCompanyState | 5 | 0 |

Ek read'ler legacy ve replay eligibility koruması içindir. Transaction retry'ları ek read maliyeti getirir; UID başına contention vardır, global counter/hotspot yok. Heartbeat/job/index değişikliği yok. Ölçülmüş production latency veya parasal bütçe iddiası değildir.

## BACKEND-05 lifecycle eki (16 Ekim 2026)

Yukarıdaki BACKEND-04 pending davranışı korunur. IMPLEMENTED: internal economy initializer `economy_ready` durumuna geçebilir; yalnız açık synthetic emulator config ile, public mutation API olmadan. `getMyCompanyState` bu durumda `bootstrapStatus:economy_ready,economyReady:true` döndürür; finance/progression/config kaydı ve pinned hash doğrulanmadan ready kabul edilmez. Pending/companiesiz durumda kısmi ekonomi kaydı fail-closed olur.

`createCompany` ilk receipt replay'i eski pending result/serverTime'ı korur; şirketin güncel durumunu geri almaz. Güncel durum için read API kullanılmalıdır. Farklı key ikinci şirket yaratamaz. Owner/mapping/legacy/migration kontrolleri devam eder. Ayrıntılar: [ECONOMY_CONTRACT](ECONOMY_CONTRACT.md). Gerçek başlangıç değerleri ve üretim initialization hâlâ onaysız ve kapalıdır.

## Gün 6 eki — Şirket Puanı (10 Aralık)

`getMyCompanyState`, `economyReady:true` iken `companyScore` alanı (toplam, haftalık, bileşenler, hafta sınırları, `leaderboard:"deferred_v2_1"`) döndürür; istek değişmez, yeni callable yoktur. Ekonomi kurulmadan alan yoktur. Ayrıntı: [COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md) §5.3.
