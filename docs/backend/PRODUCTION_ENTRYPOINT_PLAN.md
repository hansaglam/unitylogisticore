# PRODUCTION_ENTRYPOINT_PLAN — Canlı giriş noktası planı (D-5 taslağı, 9 Aralık 2026)

**27 Aralık 2026: kod yazıldı ve yerelde denendi. 30 Aralık: kilit sahibin onayıyla açıldı, henüz hiçbir şey yüklenmedi.** Canlı geçiş gününün adımları: [`docs/release/canli-kurulum.md`](../release/canli-kurulum.md). Aşağıdaki plan 9 Aralık'taki hâliyle durur; uygulanan hâlin farkları:

- Ortam seçici `runtimeEnvironment.ts`, ortak komutlar `callables.ts`, canlı giriş `live.ts`. Canlı proje kimliği **koda yazılmadı** (21 Aralık kararı): yüklenecek klasör üretilirken `--project` ile verilir ve yalnız o klasördeki `liveBuild.json`'da durur; klasör başka projede çalışmaz.
- Kilit `LIVE_LAUNCH_APPROVED` (`liveCallables.ts`), 30 Aralık'ta `true`. Açılınca 33 komutun yanına lansman için gereken 16 komut da aynı anda açılır (`LIVE_LAUNCH_CALLABLES`), toplam 49. Beş banka komutu canlıda **kapalı** (sahip, 27 Aralık): v2.0'da banka ekranı yok, oyun onları hiç çağırmıyor.
- 31 Aralık: canlıda tek işlev var, `game` ([GAME_DOOR_CONTRACT](../api-contracts/GAME_DOOR_CONTRACT.md)). Aşağıdaki "dışa aktarılan callable" listesi artık bu kapıdan geçen adların listesidir: `getMyStart` ile 34 + 16 = 50 (`liveCalls`); dışa aktarılanlar `liveFunctions`. Reklam özelliğinde `adRewardCallback` ayrı işlev olarak kalır.
- Kataloglar ayrı bir adım değildir: yüklemeden sonraki ilk çağrı eksikleri yazar, var olanı değiştirmez (`liveCatalogs.ts`). Sürüm adları yerelle aynı kaldı (`lc_dev_*`), `approval` değeri canlıda `owner_approved_v2_0`.
- Ayarlar: 512 MiB, 60 sn, en çok 10 kopya, App Check kapalı (v2.1). Mağaza anahtarları Secret Manager'dan, yalnız o mağaza açılırsa.

Bu belge kod, yapılandırma veya deploy edebilen bir şey eklemez. CLAUDE.md BLOCK'ları (production, deploy, migration, emulator dışı bağlantı) yerindedir; aşağıdaki her adım **15–18 Aralık canlı gününde sahibin (owner) onayıyla, birlikte** yapılır. Kaynaklar: `SECURITY_AUDIT_V2.md` (D-1…D-11), `docs/api-contracts/COMMAND_CONTRACT.md`, `docs/design/yil-sonu-plani.md` ("Canlı ortama geçiş").

## 0. Bugünkü durum (neden ayrı bir giriş noktası gerekir)

| Konu | Bugün (emulator) | Kanıt |
|---|---|---|
| Proje | Yalnız `demo-logisticore-local`; başka proje modül yüklenirken reddedilir | `functions/src/localEnvironment.ts` `assertLocalEnvironment` |
| Ortam koruması | 26 dosyada 42 çağrı: her handler `assertLocalEnvironment(process.env, true)` çağırır (loopback uçlar, `FUNCTIONS_EMULATOR=true`, kimlik değişkenleri yasak) | `grep -c assertLocalEnvironment functions/src/*.ts` |
| Kimlik bilgisi | Sahte erişim belirteci (`getAccessToken: "owner"`); ADC bilerek kullanılmaz | `functions/src/index.ts` |
| Firestore | `createLocalFirestore()`: emulator host, `ssl: false` | `functions/src/identity.ts` |
| Callable seçenekleri | Emulator: tek `CALLABLE_OPTIONS = { region: "us-central1", maxInstances: 1, enforceAppCheck: false }`. Canlı bölge `LIVE_REGION = "europe-west1"` (1 Ocak 2027; Firestore `eur3`). Canlı değer `LIVE_MAX_INSTANCES = 10` (10 Aralık kararı) `liveCallables.ts`'te; emulator 1'de kalır, çünkü fazla örnek emulator'da yeni işçi açtırıyor ve soğuk başlangıç emulator testlerinin 20 sn sınırını aşıyordu | `index.ts`, `liveCallables.ts` (F-2) |
| Kataloglar | `approval: "synthetic_emulator_only"`, `lc_dev_*` sürümleri | D-8 |
| İstemci | `ClientConnectionPolicy` demo dışı projeyi reddeder; `ClientProtocol.LiveFunctionsRegion = "europe-west1"`, emülatörde `FunctionsRegion = "us-central1"`; komutlar `LIVE_HOLD` | `Assets/Game/Backend/` |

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
| 2 | Canlı Firebase proje kimliği ve **Firestore konumu** konsoldan okunur. Functions bölgesi Firestore konumuna en yakın bölge seçilir (Firestore konumu sonradan değişmez). Türkiye oyuncuları için Firestore `eur3`/`europe-west*` ise Functions `europe-west1`; `nam5`/`us-*` ise `us-central1` kalır. **Okundu (1 Ocak 2027): `eur3`; Functions `europe-west1`** | Sahip | — |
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
- **Gizli değer:** Bugün yok. v2.1 ödüllü reklam doğrulaması gelirse Secret Manager (`defineSecret`), asla ortam dosyası değil. 29 Aralık: ödüllü reklam doğrulaması gizli değer istemiyor, Google'ın herkese açık imza anahtarıyla çalışıyor.
- **Parametreler:** Proje kimliği ve bölge kodda sabit (gözden geçirilmiş tek değer); `defineString` ile dışarıdan proje seçimi yapılmaz (yanlış projeye deploy riskine karşı).
- **`firebase.json`:** Bugünkü dosya yalnız emulator içindir (`codebase: "local-foundation"`). Canlı için ayrı `firebase.production.json` ve `.firebaserc` sahibin makinesinde kalır; `.firebaserc` canlı kimliğiyle commit edilmez. 21 Aralık (İ9): `backend/firebase.production.json` yazıldı (proje kimliği yok; bugün yalnız Firestore kuralları + indeksler, functions canlı giriş noktasıyla eklenir), `.firebaserc` `.gitignore`'da; deploy komutu ve geri dönüş: `docs/release/firestore-ve-hosting.md`.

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
| Banka | `getMyBankState`, `quoteCompanyLoan`, `cancelCompanyLoanQuote`, `takeCompanyLoan`, `repayCompanyLoan` | **Hayır** (27 Aralık, sahip): v2.0'da banka ekranı yok; o ekranla birlikte açılır |
| Dünya / piyasa | `getMyWorldEvents`, `getMyMarketState` | **Hayır** (10 Aralık kararı). `getMyMarketState` canlıda kapalı (pazar v2.3). `getMyWorldEvents` yalnız istemci kullanıyorsa açılacaktı; Unity istemcisi onu hiç çağırmıyor (`ClientProtocol.cs`'te yalnız ad sabiti ve `ReadKind` eşlemesi var), bu yüzden kapalı. İstemci çağırmaya başlarsa listeye eklenir |
| Yerel | `localHealth` | **Hayır** (yalnız emulator sağlık kontrolü) |

Kural: canlı `index.ts` export listesi bu tabloyla birebir aynıdır. Liste kodda `functions/src/liveCallables.ts` içindedir (10 Aralık): `LIVE_CALLABLES` (33 callable; 27 Aralık'a kadar banka komutlarıyla 38) ve gerekçeli `LIVE_CLOSED_CALLABLES` (`generateCompanyContractOffers` — dev teklif üreteci, 10 Aralık sahip kararıyla canlıda yok —, `getMyMarketState`, `getMyWorldEvents`, `localHealth`; 12 Aralık İ7: `deleteMyAccount` — istemcideki giriş ayarıyla birlikte İ9'da `LIVE_CALLABLES`'a taşınır, mağazalar gönderimde ister). Modül yalnız veridir; proje kimliği, bölge veya deploy ayarı taşımaz ve emulator giriş noktası onu kullanmaz (emulator 43 callable'ın hepsini dışa aktarmaya devam eder). `tests/liveLaunch.unit.test.mjs` bugünkü her export'un iki listeden tam birinde olduğunu sabitler; yeni callable eklenince karar verilmeden test geçmez. Canlı giriş noktası (bölüm 1.2) yalnız `LIVE_CALLABLES`'ı dışa aktarır.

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
  10 Aralık: TTL politikaları `firestore.indexes.json`'a yazıldı (`commands.expiresAt` ve `rateLimits.expiresAt`: `ttl: true`, `indexes: []` yani tek alan indeksi de yok). Böylece adım 7'deki indeks deploy'u TTL'i de açar; yukarıdaki `gcloud` komutları yalnız doğrulama/elle kurtarma içindir ve koleksiyon grubu kontrolü adım 7'den **önce** yapılır. `commands.result` muafiyeti kararlarda yok, eklenmedi. Emulator TTL ve indeks muafiyetlerini uygulamaz; test `tests/liveLaunch.unit.test.mjs`.
- `claims/*`, `ledger/*`, günlük/teslimat geçmişi TTL **almaz** (ödül tekilliği bunlara dayanır).

## 6. Emulator korumaları canlıda nasıl kalır

- Emulator yolu: `assertLocalEnvironment` aynen kalır; `scripts/emulators.mjs` ortamı allow-list ile kurar; `npm run test:emulators` değişmeden geçer.
- Canlı yol emulator değişkenlerinin **hiçbirini** kabul etmez (karışık ortam reddi). Böylece canlı bir fonksiyon yanlışlıkla emulator'a, emulator da canlı projeye bağlanamaz.
- İstemci: `ClientConnectionPolicy` Development build'de yalnız demo projeyi, release build'de yalnız tek canlı projeyi kabul eder; ikisini aynı build'de kabul etmez.
- `firebase-tools` (dev bağımlılığı, D-9) yalnız sahibin güvenilir makinesinde kullanılır; CI'dan deploy yok.

## 7. Açık kararlar (sahip)

1. Canlı proje kimliği ve Firestore konumu → Functions bölgesi (adım 2).
2. Finansal komutlarda `consumeAppCheckToken` (replay koruması) v2.0'da mı, v2.1'de mi.
3. ~~`getMyWorldEvents` / `getMyMarketState` canlıda export edilsin mi.~~ 10 Aralık: ikisi de kapalı (bölüm 4).
4. ~~`maxInstances` ve bütçe uyarı eşiği.~~ 10 Aralık: `maxInstances` 10 (`liveCallables.ts` `LIVE_MAX_INSTANCES`; emulator `index.ts` 1'de kalır), bütçe uyarıları ayda 20$ ve 50$.
5. ~~Receipt saklama süresi.~~ 10 Aralık: 30 gün onaylandı; TTL politikası `firestore.indexes.json`'da (bölüm 5).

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

10 Aralık: onaylandı ve uygulandı (`npm audit fix --ignore-scripts`, `--force` yok); sonuç ve kalan bulgular `SECURITY_AUDIT_V2.md` §3c.
