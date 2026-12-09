# PRODUCTION_ENTRYPOINT_PLAN — Canlı giriş noktası planı (D-5 taslağı, 9 Aralık 2026)

Durum: **TASLAK, yalnız belge.** Bu belge kod, yapılandırma veya deploy edebilen bir şey eklemez. CLAUDE.md BLOCK'ları (production, deploy, migration, emulator dışı bağlantı) yerindedir; aşağıdaki her adım **15–18 Aralık canlı gününde sahibin (owner) onayıyla, birlikte** yapılır. Kaynaklar: `SECURITY_AUDIT_V2.md` (D-1…D-11), `docs/api-contracts/COMMAND_CONTRACT.md`, `docs/design/yil-sonu-plani.md` ("Canlı ortama geçiş").

## 0. Bugünkü durum (neden ayrı bir giriş noktası gerekir)

| Konu | Bugün (emulator) | Kanıt |
|---|---|---|
| Proje | Yalnız `demo-logisticore-local`; başka proje modül yüklenirken reddedilir | `functions/src/localEnvironment.ts` `assertLocalEnvironment` |
| Ortam koruması | 26 dosyada 42 çağrı: her handler `assertLocalEnvironment(process.env, true)` çağırır (loopback uçlar, `FUNCTIONS_EMULATOR=true`, kimlik değişkenleri yasak) | `grep -c assertLocalEnvironment functions/src/*.ts` |
| Kimlik bilgisi | Sahte erişim belirteci (`getAccessToken: "owner"`); ADC bilerek kullanılmaz | `functions/src/index.ts` |
| Firestore | `createLocalFirestore()`: emulator host, `ssl: false` | `functions/src/identity.ts` |
| Callable seçenekleri | Tek `CALLABLE_OPTIONS = { region: "us-central1", maxInstances: 1, enforceAppCheck: false }` | `index.ts` (F-2) |
| Kataloglar | `approval: "synthetic_emulator_only"`, `lc_dev_*` sürümleri | D-8 |
| İstemci | `ClientConnectionPolicy` demo dışı projeyi reddeder; `ClientProtocol.FunctionsRegion = "us-central1"`; komutlar `LIVE_HOLD` | `Assets/Game/Backend/` |

**İlke:** Yerel koruma kaldırılmaz ve gevşetilmez. Canlı için ayrı, küçük, gözden geçirilmiş bir giriş noktası eklenir; emulator yolu ve testleri olduğu gibi kalır. Tek bir kod tabanı iki ortamı, açık ve dar bir ortam seçicisiyle ayırır.

## 1. Kod değişiklikleri (canlı gününde ayrı dalda, gözden geçirmeyle)

1. **Ortam seçici.** `localEnvironment.ts` yanına `runtimeEnvironment.ts`: `assertRuntimeEnvironment(env)` iki durumdan birini kabul eder, başka her şeyi reddeder:
   - `local`: bugünkü `assertLocalEnvironment` (aynı kurallar, aynı testler).
   - `production`: `GCLOUD_PROJECT` koddaki **tek** izinli canlı proje kimliğine eşit (sabit, sahiple birlikte yazılır), `FUNCTIONS_EMULATOR` tanımsız, `*_EMULATOR_HOST` değişkenlerinin hiçbiri tanımlı değil, `GOOGLE_APPLICATION_CREDENTIALS` tanımsız (yalnız çalışma hesabının ADC'si).
   - 42 çağrı yeri `assertRuntimeEnvironment` olur (mekanik değişiklik, davranış emulator'da aynı). Unit test: karışık durumlar (canlı proje + emulator host, demo proje + emulator yok, bilinmeyen proje) reddedilir.
2. **Giriş dosyası.** `index.ts` ikiye ayrılır: ortak callable tanımları `callables.ts` (bugünkü `read`/`command` sarmalayıcıları, `CALLABLE_OPTIONS`), `index.ts` yalnız ortamı seçer:
   - local: bugünkü `initializeApp({ projectId: LOCAL_PROJECT, credential: sahte })` + `createLocalFirestore()`.
   - production: `initializeApp()` (ADC, çalışma hesabı) + `getFirestore()`; sahte belirteç yok.
3. **Callable seçenekleri (production).** `{ region: <bölge>, enforceAppCheck: true, consumeAppCheckToken: false, maxInstances: 10, concurrency: 80, memory: "256MiB", timeoutSeconds: 30, cpu: 1 }`. Finansal komutlarda `consumeAppCheckToken: true` (replay koruması) **ayrıca** değerlendirilir; istemci tarafında `limitedUseToken` gerektirir (paket desteği kontrol edilmeli).
4. **Dışa aktarılanlar.** Bkz. bölüm 4. `localHealth` canlıda dışa aktarılmaz.
5. **Kataloglar (D-8).** Canlı kataloglar ayrı sürüm adıyla (`lc_v2_0_*`) ve `approval: "owner_approved_v2_0"` gibi yeni bir değerle; doğrulayıcılar bu değeri production'da kabul edecek şekilde bilinçli değiştirilir. Seed betikleri (`scripts/seed-emulator*.mjs`) canlıya karşı **çalıştırılmaz**; canlı katalog yayını ayrı, tek seferlik, sahibin çalıştırdığı bir adımdır.
6. **Okuma hız sınırı (D-3).** Bellek içi sınır örnek ve callable başınadır; `maxInstances: 10` ile toplam üst sınır en çok 10 katıdır. Kabul edilebilir; App Check asıl korumadır.

## 2. Canlı günü kontrol listesi (sıralı, sahiple)

| # | Adım | Kim | Geri dönüş |
|---|---|---|---|
| 1 | D-1 lockfile yenilemesi (bölüm 8) onaylandı, `npm audit --omit=dev` = 0, `npm run validate` yeşil | Ajan hazırlar, sahip onaylar | Lockfile'ı geri al |
| 2 | Canlı Firebase proje kimliği ve **Firestore konumu** konsoldan okunur. Functions bölgesi Firestore konumuna en yakın bölge seçilir (Firestore konumu sonradan değişmez). Türkiye oyuncuları için Firestore `eur3`/`europe-west*` ise Functions `europe-west1`; `nam5`/`us-*` ise `us-central1` kalır | Sahip | — |
| 3 | Bölüm 1 kod değişiklikleri ayrı dalda; `npm run validate` + yeni ortam seçici unit testleri; gözden geçirme | Ajan + sahip | Dal birleşmez |
| 4 | İstemci: `ClientProtocol.FunctionsRegion` adım 2'deki bölgeye eşitlenir; `ClientConnectionPolicy` canlı projeyi **yalnız** release yapılandırmasında ve tek proje kimliğiyle kabul eder; `GoogleService-Info.plist` / `google-services.json` yerel kalır (commit yok) | UI/istemci ajanı + sahip | Eski build |
| 5 | App Check istemci tarafı: iOS App Attest, Android Play Integrity (Firebase App Check paketi ekleme **sahip onayı**; EDM bağımlılıkları değişir). Debug provider yalnız Development build | Sahip onayı | Paket kaldırılır |
| 6 | App Check konsolda **izleme (unenforced) modunda** açılır; callable'lar önce `enforceAppCheck: false` ile deploy edilir; konsolda doğrulanmış istek oranı izlenir | Sahip | — |
| 7 | Firestore kuralları ve indeksler deploy (`firestore.rules` default-deny değişmeden; `firestore.indexes.json` bölüm 5'teki `fieldOverrides` ile) | Sahip çalıştırır | Önceki kurallar |
| 8 | Canlı kataloglar yayımlanır (adım 1.5) | Sahip çalıştırır | Katalog sürümünü geri işaretle |
| 9 | Functions deploy (yalnız bölüm 4 listesi), `--only functions:<codebase>`; deploy komutu sahibin makinesinde, sahibin oturumuyla | Sahip çalıştırır | Önceki sürüme deploy |
| 10 | Duman testi: gerçek cihazda anonim giriş → `ensurePlayerIdentity` → `createCompany` → `getMyCompanyState`; Cloud Logging'de `command_internal_failure` / `read_internal_failure` satırı yok | Sahip + ajan | — |
| 11 | App Check doğrulanmış oranı ~%100 olunca: `enforceAppCheck: true` ile yeniden deploy (sıra: önce okumalar değil, **hepsi birden**, çünkü tek `CALLABLE_OPTIONS`) | Sahip | `false` ile yeniden deploy |
| 12 | TTL politikaları (bölüm 5) | Sahip çalıştırır | Politikayı kapat |
| 13 | İstemcide `LIVE_HOLD` açılır (`ClientCommandAuthorization.AllowsLiveFunctions`, ortam bazlı) — **en son**, yukarıdakiler yeşilken | Sahip | Build'de kapalı |
| 14 | Bütçe uyarısı (Cloud Billing) ve Functions hata oranı uyarısı kurulur | Sahip | — |

## 3. Ortam ve yapılandırma

- **Kimlik bilgisi:** Yalnız Cloud Functions çalışma hesabının ADC'si. Service account JSON, `.env`, `*.pem`, `*.key` repoya girmez, `GOOGLE_APPLICATION_CREDENTIALS` canlı giriş noktasında yasaktır (seçici reddeder).
- **Çalışma hesabı yetkileri:** `roles/datastore.user` (Firestore okuma/yazma) ve loglama; `Editor`/`Owner` verilmez.
- **Gizli değer:** Bugün yok. v2.1 ödüllü reklam doğrulaması gelirse Secret Manager (`defineSecret`), asla ortam dosyası değil.
- **Parametreler:** Proje kimliği ve bölge kodda sabit (gözden geçirilmiş tek değer); `defineString` ile dışarıdan proje seçimi yapılmaz (yanlış projeye deploy riskine karşı).
- **`firebase.json`:** Bugünkü dosya yalnız emulator içindir (`codebase: "local-foundation"`). Canlı için ayrı `firebase.production.json` ve `.firebaserc` sahibin makinesinde kalır; `.firebaserc` canlı kimliğiyle commit edilmez.

## 4. Dışa aktarılan callable'lar (canlı)

Bugün 42 export. Canlıda:

| Grup | Callable | Canlı |
|---|---|---|
| Kimlik / şirket | `ensurePlayerIdentity`, `createCompany`, `getMyCompanyState` | Evet |
| Ekonomi / başlangıç | `getMyEconomyState`, `initializeCompanyEconomy`, `provisionCompanyStarterFleet`, `provisionCompanyStarterFacility` | Evet (istemcinin ilk açılış akışı) |
| Filo / depo | `getMyFleetState`, `getMyWarehouseState`, `getMyAcquisitionOffers`, `buyVehicle`, `hireDriver`, `acquireTrailer`, `openWarehouse`, `upgradeWarehouse` | Evet |
| Sözleşme / teslimat | `generateCompanyContractOffers`, `acceptContract`, `getMyContracts`, `startDelivery`, `claimDeliveryReward`, `getMyDeliveries` | Evet. Not: `generateCompanyContractOffers` bugün `LOCAL_DEV_CONTRACT_VERSION` katalog adını sabit kullanır (`devContract.ts`); canlı katalog sürümüne bağlanması adım 1.5'in parçasıdır |
| Tesis | `getMyFacilityState`, `placeStructure`, `cancelConstruction`, `claimStructureCompletion` | Evet |
| Personel / çevrimdışı | `getMyStaff`, `getStaffHiringOptions`, `hireStaff`, `fireStaff`, `getMyOfflineEarnings`, `claimOfflineEarnings` | Evet |
| Günlük | `getMyDailyState`, `claimLoginReward`, `claimQuestReward` | Evet |
| Banka | `getMyBankState`, `quoteCompanyLoan`, `cancelCompanyLoanQuote`, `takeCompanyLoan`, `repayCompanyLoan` | Evet |
| Dünya / piyasa | `getMyWorldEvents`, `getMyMarketState` | Evet (salt okuma; piyasa ekranı rafta, okuma zararsız). İstemci çağırmıyorsa dışarıda bırakılabilir — sahip kararı |
| Yerel | `localHealth` | **Hayır** (yalnız emulator sağlık kontrolü) |

Kural: canlı `index.ts` export listesi bu tabloyla birebir aynıdır; unit test listeyi sabitler (bugünkü "callable wiring" testi gibi).

## 5. Firestore TTL ve indeks ayarı (D-4) — canlıda sahip çalıştırır, kod çalıştırmaz

TTL alanı her iki koleksiyon grubunda `expiresAt`'tir (Timestamp). TTL silmesi zaman damgasından sonra genelde 24 saat içinde gerçekleşir; ücreti belge silme ücretidir.

| Koleksiyon grubu | Belge | `expiresAt` | Sözleşme |
|---|---|---|---|
| `rateLimits` | `v2Players/{uid}/rateLimits/commands_{pencere}` | pencere başı + 2 pencere (2 dk) | COMMAND_CONTRACT "UID başına komut hızı" |
| `commands` | `v2Players/{uid}/commands/{key}` (receipt) | commit + 30 gün; eski receipt'lerde alan yok, silinmez | COMMAND_CONTRACT "Receipt saklama süresi" |

Komutlar (örnek; `<LIVE_PROJECT_ID>` sahibin girdiği değer, ajan çalıştırmaz):

```sh
gcloud firestore fields ttls update expiresAt --collection-group=rateLimits --enable-ttl --project=<LIVE_PROJECT_ID>
gcloud firestore fields ttls update expiresAt --collection-group=commands   --enable-ttl --project=<LIVE_PROJECT_ID>
gcloud firestore fields ttls list --project=<LIVE_PROJECT_ID>   # ikisi de ACTIVE olmalı
```

Konsol eşdeğeri: Firestore → TTL → "Create policy" → koleksiyon grubu + `expiresAt`.

Dikkat:
- Koleksiyon grubu adı projedeki **tüm** aynı adlı alt koleksiyonlara uygulanır. Canlı projede eski oyundan kalan `commands` veya `rateLimits` adlı bir koleksiyon grubu varsa ve `expiresAt` alanı taşıyorsa silinir: adım 12'den önce konsolda bu adların yalnız `v2Players/*` altında olduğu kontrol edilir.
- Yalnız TTL alanı değil, değişmez/yüksek boyutlu alanlar için tek alan indeks muafiyeti önerilir (yazma maliyeti ve sıcak nokta için). `firestore.indexes.json` `fieldOverrides` (adım 7 ile):
  - `commands.result` — indeks yok (büyük JSON, hiç sorgulanmaz).
  - `commands.expiresAt`, `rateLimits.expiresAt` — indeks yok (monoton zaman damgası; TTL indeks gerektirmez).
  Bu değişiklik bugün yapılmadı; emulator davranışını etkilemez, canlı deploy dalına eklenir.
- `claims/*`, `ledger/*`, günlük/teslimat geçmişi TTL **almaz** (ödül tekilliği bunlara dayanır).

## 6. Emulator korumaları canlıda nasıl kalır

- Emulator yolu: `assertLocalEnvironment` aynen kalır; `scripts/emulators.mjs` ortamı allow-list ile kurar; `npm run test:emulators` değişmeden geçer.
- Canlı yol emulator değişkenlerinin **hiçbirini** kabul etmez (karışık ortam reddi). Böylece canlı bir fonksiyon yanlışlıkla emulator'a, emulator da canlı projeye bağlanamaz.
- İstemci: `ClientConnectionPolicy` Development build'de yalnız demo projeyi, release build'de yalnız tek canlı projeyi kabul eder; ikisini aynı build'de kabul etmez.
- `firebase-tools` (dev bağımlılığı, D-9) yalnız sahibin güvenilir makinesinde kullanılır; CI'dan deploy yok.

## 7. Açık kararlar (sahip)

1. Canlı proje kimliği ve Firestore konumu → Functions bölgesi (adım 2).
2. Finansal komutlarda `consumeAppCheckToken` (replay koruması) v2.0'da mı, v2.1'de mi.
3. `getMyWorldEvents` / `getMyMarketState` canlıda export edilsin mi.
4. `maxInstances` (öneri 10) ve bütçe uyarı eşiği.
5. Receipt saklama süresi 30 gün (öneri; COMMAND_CONTRACT'ta yazılı) onayı.

## 8. D-1 bağımlılık yenilemesi (hazır komut, çalıştırılmadı)

Kurulum = sahip onayı. Yalnız geçişli üretim paketleri semver aralığı içinde yenilenir; `firebase-admin@14.5.0` ve `firebase-functions@7.4.0` aynı kalır, `package.json` değişmez.

```sh
cd backend
npm update websocket-driver cross-spawn fast-xml-parser glob minimatch brace-expansion rimraf foreground-child \
  gaxios gcp-metadata google-gax --ignore-scripts --no-fund --no-audit
git diff --stat                      # beklenen: yalnız package-lock.json
npm ls firebase-admin firebase-functions   # 14.5.0 / 7.4.0
npm audit --omit=dev                 # beklenen: 0 vulnerabilities
npm run validate                     # check + test:emulators yeşil
```

Bugünkü lockfile (9 Aralık) üretim ağacındaki sürümler: `websocket-driver 0.7.5`, `cross-spawn 7.0.6`, `fast-xml-parser 5.11.2`, `glob 10.5.0`, `glob/minimatch 9.0.9`, `glob/brace-expansion 2.1.7`, `rimraf 5.0.10`, `foreground-child 3.3.1`, `google-gax 5.0.8` (+ `@google-cloud/firestore/google-gax 6.12.1`), `gaxios 7.1.3/7.3.1/8.3.1` (iç içe kopyalar), `gcp-metadata 8.1.4/9.2.1`. Beklenen fark: bu girdilerin `version`/`resolved`/`integrity` satırları registry'deki aralık içi en yeni yamaya çıkar; yeni üst düzey paket yok, `firebase-tools` ağacı (dev, D-9) bu komutla hedeflenmez ama aynı adlı iç içe kopyalar aralık içinde güncellenebilir. Kesin hedef sürümler registry'ye bağlıdır; komut çalıştırıldığında `git diff` ve `npm audit` çıktısı sahibe gösterilir. `npm audit` hâlâ bulgu gösterirse `npm audit fix --omit=dev --ignore-scripts --dry-run` çıktısı incelenir, `--force` kullanılmaz.
