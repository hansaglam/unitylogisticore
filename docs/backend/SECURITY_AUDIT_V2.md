# SECURITY_AUDIT_V2 — Backend güvenlik denetimi (v2.0, 9 Aralık 2026)

Kapsam: `backend/` (Firestore kuralları, 42 callable, ortak komut yürütücüsü, transaction'lar, bağımlılıklar, ortam korumaları, repodaki sırlar). Canlıya geçiş (15–18 Aralık) öncesi hazırlıktır. **Hâlâ yalnız emulator** (`demo-logisticore-local`); deploy, login veya gerçek proje yok. Önceki karar belgeleri: `BACKEND-08B_SECURITY_REASSESSMENT.md`, `BANK-01_SECURITY-02_REPORT.md`.

**Karar:** Emulator için PASS. Canlı ortam için **koşullu**: aşağıdaki "Canlıya geçmeden önce" listesi (özellikle D-1 bağımlılık yenilemesi, D-2 App Check, D-5 production giriş noktası) kullanıcı onayıyla yapılmadan deploy yapılmaz. Critical veya High seviyede açık bulgu yok.

Seviyeler: **High** = gerçek oyuncu verisi/parası için doğrudan istismar. **Medium** = kötüye kullanım veya canlıda engelleyici risk. **Low** = sınırlı etki, savunma derinliği. **Info** = not.

## 1. Düzeltilen bulgular (bu dal)

| # | Seviye | Bulgu | Düzeltme | Test |
|---|---|---|---|---|
| F-1 | Medium | Genel UID başına komut hızı sınırı yoktu (yalnız banka teklif bütçesi `BANK_RATE_LIMITED`). Kimliği doğrulanmış bir istemci saniyede çok sayıda komut gönderip transaction/okuma maliyeti ve contention üretebiliyordu. | `functions/src/rateLimit.ts`: callable adaptöründe, komut çalışmadan önce **60 sn'de 60 komut / UID** sabit penceresi. Aşınca `COMMAND_RATE_LIMITED` (`resource-exhausted`); komut çalışmaz, receipt yazılmaz. Sayaç `v2Players/{uid}/rateLimits/commands_{pencere}`, transaction dışı atomik artırma (komut transaction'ına contention eklemez), `expiresAt` TTL için. Okumalar sayılmaz. Sözleşme önce güncellendi: `COMMAND_CONTRACT.md` "UID başına komut hızı". | `tests/security.unit.test.mjs` (sınır, pencere, UID bağımsızlığı, kimliksiz istek, depo hatası); `tests/emulators.test.mjs` "command rate limit…" (HTTP 429, receipt/şirket yok, okuma ve başka UID etkilenmez); default-deny listesine `rateLimits` eklendi. |
| F-2 | Low | App Check hazırlığı: 42 callable'ın her biri kendi seçenek nesnesini taşıyordu; canlıda App Check'i tek yerden açmak mümkün değildi. | `index.ts`: tüm callable'lar tek `CALLABLE_OPTIONS` (`enforceAppCheck: false`, emulator) ve `read()`/`command()` sarmalayıcılarıyla tanımlanır. Export adları aynı (42). | Unit: her durum değiştiren callable `command()` ile sarılı, okumalar `read()`, tüm `onCall` aynı seçenekle. |
| F-3 | Low | Beklenmeyen hatalar istemciye doğru biçimde `INTERNAL` dönüyordu ama sunucuda hiç iz bırakmıyordu (canlıda teşhis edilemez). | `commands.ts` `unexpectedCommandError`: `INTERNAL` yalnız sabit alanlarla loglanır `{event, command, errorName, grpcCode}`. UID, token, payload, belge yolu, ham mesaj **loglanmaz**. Geçici gRPC kodları önceki gibi `RETRY_LATER`. | Unit: log satırında UID/yol/mesaj yok; alan listesi sabit. |

Genel sonuç: `npm run check` yeşil (218 unit test). Emulator testleri yöneticide çalışır (`npm run test:emulators`).

## 2. Kontrol listesi (doğrulanan, değişiklik gerekmedi)

| Alan | Durum | Kanıt |
|---|---|---|
| Firestore kuralları | OK | `firestore.rules` tek kural: her yol `allow read, write: if false`. İstemci hiçbir belgeyi okuyamaz/yazamaz; tüm durum callable üzerinden. Emulator testi 41 yol + liste sorgularını kimliksiz/kimlikli reddeder. |
| Kimlik zorunlu | OK | Her komut `executeCommand → requireUid`; her okuma `requireUid` ile başlar. `localHealth` kendi kontrolünü yapar. |
| UID yalnız Auth context'ten | OK | UID hiçbir payload alanından okunmaz; `readFoundation` şirketi `sha256(uid)` ile türetir, `ownerUid === uid` doğrular. Emulator testleri `uid/ownerUid/companyId/balance/...` sahteciliğini `INVALID_ARGUMENT` ile reddeder. |
| Payload allow-list ve tip | OK | Zarf tam olarak `protocolVersion,idempotencyKey,payload`; her validator anahtar kümesini birebir kontrol eder (`exact`, `Object.keys(...).join`). Kimlikler regex (`versionId`, `^[a-f0-9]{64}$`, `^st_[a-f0-9]{24}$`), sayılar `Number.isSafeInteger`, enum'lar sabit listeler. Okumalar yalnız `protocolVersion` (+ `limit ≤ 20`, `after`). |
| Boyut sınırları | OK | Kanonik JSON ≤ 8192 byte, derinlik 12, 2048 düğüm; sonuç ≤ 8192 byte; şirket adı 2–64 kod noktası, kontrol/biçim karakterleri reddedilir. |
| İdempotency | OK | Receipt `v2Players/{uid}/commands/{key}` domain yazılarıyla **aynı transaction'da**; SHA-256 parmak izi; farklı payload `IDEMPOTENCY_CONFLICT`; replay domain'i tekrar çalıştırmaz. Ödül tekilliği ayrıca `claims/{source}` + `ledger/{opId}` ile (farklı key ile çift ödül yok). |
| Otomatik yeniden deneme yok | OK | Sözleşme ve istemci (`NonRetryableCommand`): finansal komut otomatik tekrarlanmaz. Sunucu hiçbir komutu kendisi tekrarlamaz; Firestore transaction yeniden denemesi yalnız aynı transaction'ın yeniden okunmasıdır. |
| Transaction ve eşzamanlılık | OK | Tüm durum değişiklikleri tek transaction'da, okumalar yazılardan önce (fake Firestore bunu zorlar). Emulator testlerinde 6–8 paralel yarış: tam olarak bir kazanan, bakiye negatife düşmez. |
| Yalnız sunucu saati | OK | Saat `Date.now()` (Functions süreci); istemci zaman göndermez. İstemcinin gönderdiği `dayKey` sunucu gününe eşit değilse `QUEST_EXPIRED`; sözleşme dönemi, inşaat ve çevrimdışı süreler sunucu saatiyle. |
| Tam sayı para | OK | Bakiye/ödül/fiyat minor unit tam sayı; `safe()`/`checkedAdd()` `maxBalance` ve güvenli tam sayı sınırı; yanıtlarda para string. Float yok. |
| Katalog sabitleme | OK | Her belge `catalogVersion` + `catalogHash`/`configHash` taşır ve her okumada yeniden hesaplanan özetle karşılaştırılır; kayma `FAILED_PRECONDITION`. Seçiciler sunucu sabitleridir, istemciden gelmez. |
| Hata sızıntısı | OK | `CommandError` yalnız sabit kod + `messageKey`; ham hata, yığın, belge yolu dönmez. Okumalar beklenmeyen hatayı `INTERNAL`'a çevirir. `identity.ts` mesajları sabit metindir. |
| Loglama | OK | `src/` içinde `console.*` yok; yeni tek log satırı F-3'teki redakte satırdır. |
| Ortam korumaları | OK | `assertLocalEnvironment` modül yüklenirken ve her handler'da: yalnız `demo-logisticore-local`, loopback uçlar, `FUNCTIONS_EMULATOR=true`; kimlik bilgisi değişkenleri yasak. Başlatıcı (`scripts/emulators.mjs`) ortamı allow-list ile kurar. İstemci `ClientConnectionPolicy` demo dışı projeyi reddeder (`Refused`). |
| Repodaki sırlar | OK | `git ls-files`: `.env`, `*.pem`, `*.key`, service account, `google-services.json`, `GoogleService-Info.plist`, `LocalClientEnvironment.asset` yok. `.gitignore` `backend/.local/` ve `*-debug.log`'u kapsar. |

## 3. Ertelenen ve Low bulgular (öneriyle)

| # | Seviye | Bulgu | Öneri / zaman |
|---|---|---|---|
| D-1 | Medium | `npm audit --omit=dev` (9 Aralık, registry'den): **2 critical, 7 moderate**, hepsi `firebase-admin@14.5.0` alt bağımlılığı. `websocket-driver@0.7.5` (admin → database-compat → faye-websocket; Realtime Database kullanılmıyor, açıklar websocket **sunucusu** tarafında), `cross-spawn@7.0.6` (yalnız Windows; google-gax → rimraf → glob → foreground-child, istek yolunda çağrılmaz), `fast-xml-parser@5.11.2` (Storage, kullanılmıyor), glob/minimatch/rimraf/gaxios/gcp-metadata/google-gax. Bugünkü kod yolundan erişim bulunmadı; hepsi semver aralığı içinde düzeltilebilir (`fixAvailable: true`). | Bugün kurulum yasak olduğu için yapılmadı. **Canlıdan önce** kullanıcı onayıyla: lockfile'da yalnız geçişli paketleri aralık içinde yenile (`npm update <paket>`, `firebase-admin`/`firebase-functions` sürümleri aynı kalır), `npm audit --omit=dev` = 0, `npm run validate`. |
| D-2 | Medium (canlı) | App Check uygulanmıyor; canlıda herhangi bir istemci (bot) geçerli anonim kimlikle callable çağırabilir. | 15–18 Aralık: istemciye App Check (iOS App Attest / Android Play Integrity) eklendikten sonra `CALLABLE_OPTIONS.enforceAppCheck = true`. Finansal komutlarda ayrıca `consumeAppCheckToken` (replay koruması) değerlendirilsin. Firebase paket ekleme kullanıcı onayı gerektirir. |
| D-3 | Low | Okumalar hız sınırsız; her okuma 5–40 belge okur (maliyet kötüye kullanımı). | App Check + bütçe uyarısı yeterli başlangıç. Gerekirse ayrı, daha yüksek okuma sınırı (ör. 240/dk) — her okumaya bir yazma ekler, şimdilik yapılmadı. |
| D-4 | Low | Receipt'ler kalıcı (TTL yok); sayaç belgeleri birikir. | Canlıda Firestore TTL politikası: `rateLimits.expiresAt` hemen; `commands` için saklama süresi (ör. 30 gün) sözleşmede kararlaştırıldıktan sonra. |
| D-5 | Info (canlı engeli) | `index.ts` bilerek yalnız emulator için: sahte erişim belirteci, `createLocalFirestore`, `maxInstances: 1`, modül yüklenirken `assertLocalEnvironment`. | Canlı için ayrı, gözden geçirilmiş production giriş noktası (ADC, bölge, `maxInstances`/eşzamanlılık, App Check) — CLAUDE.md BLOCK'u kullanıcıyla kalkar. Yerel koruma kaldırılmaz, yalnız production girişinde yer değiştirir. |
| D-6 | Low | Okuma handler'larındaki beklenmeyen hatalar (14 yer) loglanmadan `INTERNAL`'a çevrilir. | Aynı redakte log yardımcısını okumalara da uygula (davranış değişmez). Canlı hazırlık işi. |
| D-7 | Low | Çok büyük istek gövdesi, 8 KB kanonik kontrolden önce çerçeve tarafından ayrıştırılır (platform sınırı ~10 MB). | App Check ile birlikte yeterli; gerekirse önde istek boyutu sınırı. |
| D-8 | Info | Katalog/ekonomi belgeleri `approval: "synthetic_emulator_only"` ve `lc_dev_*` sürümleri. | Canlı kataloglar ayrı sürüm ve onayla yayımlanmalı; doğrulayıcılar bu değeri bekler, canlı yayın için bilinçli değişiklik gerekir. |
| D-9 | Info | Dev bağımlılıkları (`firebase-tools` ağacı): 3 high (`tar`, `ws`, `re2js`) + moderate. Deploy paketine girmez (functions yalnız `firebase-admin` + `firebase-functions`). | BACKEND-08B koşulları sürer: güvenilir makine, loopback, güvenilmeyen checkout yok. CLI yükseltmesi ayrı onayla. |
| D-10 | Info | İstemci `errors.command_rate_limited` anahtarını kod adından türetir (`ClientProtocol.MessageKey`); istemcide henüz `errors.*` çeviri tablosu yok, genel hata metnine düşer. | UI: canlı açılırken kısa bir "Çok hızlı, biraz bekleyin" metni (en/tr/de). |
| D-11 | Info | Ödüllü reklam alanları (`adRewardId`) şemada var ama v2.0'da her zaman `AD_VERIFICATION_UNAVAILABLE` ile reddedilir. | Doğru davranış; v2.1 doğrulamasıyla birlikte yeniden denetlenmeli. 29 Aralık: `unlockCity` artık `adRewardId`'yi Google'ın imzalı onayıyla kabul eder ([AD_REWARD_CONTRACT](../api-contracts/AD_REWARD_CONTRACT.md) §6–7); tesis iptalinde red aynen kalır. |

## 3b. 9 Aralık (gün 9) takip işleri — durum

| # | Durum | Ne yapıldı | Test |
|---|---|---|---|
| D-3 | Yapıldı | Okuma callable'larında UID başına **bellek içi** sabit pencere: callable ve örnek başına 60 sn'de 120 okuma, aşınca `READ_RATE_LIMITED` (`resource-exhausted`). Firestore işlemi eklemez (okuma maliyeti aynı); örnek başına en çok 10.000 UID izlenir. Küresel kota değildir; App Check asıl korumadır. `COMMAND_CONTRACT` "UID başına okuma hızı". | Unit `security.unit.test.mjs` "D-3 read rate"; emulator "day 9 hardening" (429, Firestore sayacı yok, başka UID ve komut etkilenmez) |
| D-4 | Yapıldı (kod) / canlıda (politika) | Receipt'lere `expiresAt = commit + 30 gün`; `rateLimits` zaten `expiresAt` taşıyor. TTL politikası komutları ve dikkat edilecekler `PRODUCTION_ENTRYPOINT_PLAN.md` §5 — uygulanmadı. Diğer sayaç (`facility/adCancelRefunds`) tek belgedir, birikmez; TTL gerekmez. | Unit "D-4"; emulator "day 9 hardening" (receipt `expiresAt − committedAt ≈ 30 gün`) |
| D-5 | Taslak | `PRODUCTION_ENTRYPOINT_PLAN.md`: ortam seçici, ADC, bölge, App Check sırası, export listesi, 14 adımlı canlı günü listesi. Kod yok. | — |
| D-6 | Yapıldı | 13 okuma catch yeri (14 okuma) `unexpectedReadError` ile `{event: "read_internal_failure", read, errorName, grpcCode}` loglar; ayrıca `read()` sarmalayıcısı HttpsError dışı her hatayı aynı şekilde loglar. Davranış aynı (`INTERNAL`). | Unit "D-6 read failures", "D-6 every read handler" |
| D-7 | Yapıldı | Her callable'da ham gövde > 16.384 byte → `INVALID_ARGUMENT`, kimlik/sayaç/Firestore/doğrulamadan önce. Çerçeve sınırı (32 MiB) değişmez. | Unit "D-7 request size"; emulator "day 9 hardening" (boşlukla şişirilmiş geçerli gövde 400, sayaç/receipt yok) |
| D-1 | Hazır, çalıştırılmadı | Kesin komut ve beklenen fark `PRODUCTION_ENTRYPOINT_PLAN.md` §8; sahip onayı bekler. | — |

`npm run check`: 223 unit test yeşil. Emulator testleri yöneticide.

## 3c. 10 Aralık kararları — backend durumu

| # | Durum | Ne yapıldı | Test |
|---|---|---|---|
| D-1 | Yapıldı (`--force` yok) | `npm audit fix --ignore-scripts` yalnız `package-lock.json`'ı değiştirdi; `package.json` sürümleri ve `firebase-admin@14.5.0` / `firebase-functions@7.4.0` aynı. Tüm ağaç 22 → 15 bulgu (2 critical, 3 high → 0 critical, 1 high); `--omit=dev` 9 → 6 moderate. Kalanlar yalnız major yükseltmeyle kapanır: `glob@10.5.0`/`minimatch@9.0.9` (google-gax → rimraf@5, firebase-tools; düzeltme glob ≥14, minimatch ≥11 ister), `tar@7.5.24` (firebase-tools'un sabit bağımlılığı, düzeltme tar ≥8.0.2), `uuid@9` ve `@opentelemetry/core` (firebase-tools ağacı; npm `--force` ile firebase-tools 15.39.0 önerir, sabit sürüm aralığı dışında). Yapılmadı. Düzelenler: websocket-driver, cross-spawn, fast-xml-parser, ws, re2js, hono, @hono/node-server. | `npm run check` |
| D-4 | Yapıldı (yapılandırma) | `firestore.indexes.json` `fieldOverrides`: `commands.expiresAt` ve `rateLimits.expiresAt` için `ttl: true`, `indexes: []`. Canlıda indeks deploy'uyla (sahip) etkin olur; emulator uygulamaz. | Unit `liveLaunch.unit.test.mjs` "Firestore TTL" |
| D-5 / F-2 | Yapıldı (kısmi) | Canlı `maxInstances` 10: `liveCallables.ts` `LIVE_MAX_INSTANCES`. Emulator `CALLABLE_OPTIONS.maxInstances` 1'de kalır (10 ile emulator testleri soğuk başlangıçta 20 sn sınırını aşıyordu). Bölge, App Check ve canlı giriş noktası değişmedi (sahip HOLD). | Unit `liveLaunch` "maxInstances 10", `security` "callable wiring" |
| D-5 | Yapıldı (liste) | `functions/src/liveCallables.ts`: canlıda açık 39 callable ve gerekçeli kapalı liste (`getMyMarketState`, `getMyWorldEvents` — Unity istemcisi çağırmıyor, `localHealth`). Yalnız veri; emulator 42 callable'ı dışa aktarmaya devam eder. | Unit `liveLaunch` "live callable list" |

## 4. Canlıya geçmeden önce (sıralı)

1. D-1 lockfile yenilemesi + `npm audit --omit=dev` temiz + `npm run validate`.
2. D-5 production giriş noktası ve kimlik bilgisi yönetimi (kullanıcıyla).
3. D-2 App Check istemci + `enforceAppCheck: true`.
4. D-4 TTL politikaları: 10 Aralık'tan beri `firestore.indexes.json`'da; indeks deploy'uyla açılır (`PRODUCTION_ENTRYPOINT_PLAN.md` §5; D-6 okuma logları 9 Aralık'ta yapıldı).
5. Canlı kataloglar (D-8) ve Firestore kuralları/indeksleri deploy'u — kurallar değişmeden default-deny kalır.
