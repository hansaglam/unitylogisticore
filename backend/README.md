# LogistiCore — yerel backend temeli

BACKEND-01 yalnız yerel geliştirmedir. Unity dosyalarına bağımlı değildir. Oyun komutu, veri geçişi veya production dağıtımı içermez. `CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES.`

## Gereksinimler ve bağımlılıklar

- Node.js **22.x**, npm 10.x; global Firebase CLI gerekmez.
- Java **21 veya üstü**, `java` PATH üzerinde olmalı. Makine araçları otomatik kurulmaz.
- İlk `npm ci` için npm registry; ilk Firestore emulator çalışması için resmi emulator indirme sunucusuna erişim.
- Auth 9099, Firestore 8080/9150, Functions 5001, hub 4400, logging 4500 portları boş olmalı. UI kapalıdır.

Node 22, [Functions runtime belgesinde](https://firebase.google.com/docs/functions/manage-functions) desteklenir. Paketler npm engine/peer metadata kontrolüyle seçildi: Functions 7.4.0, Admin 14.5.0, CLI 15.34.0, Rules test SDK 5.0.2, Firebase test istemcisi 12.19.0, TypeScript 5.9.3. Rules test SDK 6.x Node 24 gerektirdiğinden seçilmedi. Exact manifest sürümleri ve tek kök workspace `package-lock.json` geçişli bağımlılıkları sabitler. Functions altında ikinci lockfile oluşturmayın.

## Yapı

```text
backend/
  package.json / package-lock.json    tooling + npm workspace
  firebase.json                      yalnız demo emulator config
  firestore.rules / firestore.indexes.json
  functions/
    package.json / tsconfig.json
    src/index.ts                     yerel, auth zorunlu localHealth
    src/localEnvironment.ts          fail-closed kontroller
    lib/                             üretilmiş, Git dışında
  scripts/emulators.mjs              kontrollü CLI başlatıcısı
  tests/unit.test.mjs                guard ve entrypoint testleri
  tests/emulators.test.mjs           Rules + Auth + Callable integration
  .local/                            özel CLI config ve binary cache, Git dışında
```

Test çerçevesi Node'un yerleşik `node:test` modülüdür. Ayrı lint framework'ü yerine strict TypeScript, unused kontrolleri ve testler kullanılır. `src` yalnız TS, test/başlatıcılar küçük ESM JavaScript dosyalarıdır. Build çıktısı `functions/lib/` dışına çıkmaz.

## Windows PowerShell

Tüm komutlar açıkça backend kökünde çalışır:

```powershell
Set-Location 'D:\Projects\unitylogisticore\backend'
node --version
npm --version
java -version
npm ci --ignore-scripts --no-fund --no-audit
npm run check
npm run test:emulators
```

`check`: build + typecheck + unit. `test:emulators`: build + port/config/environment guard + CLI `emulators:exec` + integration testleri + emulator kapatma. Tam yerel kontrol `npm run validate` ile yapılır. `npm run test:unit` mevcut derleme çıktısını kullanır; kaynak değişikliğinden sonra `npm run check` tercih edin. Başlatıcı build'i otomatik yapar.

Elle geliştirme:

```powershell
Set-Location 'D:\Projects\unitylogisticore\backend'
npm run emulators
```

Aynı terminalde **Ctrl+C** ile kapatın; CLI emülatörleri sonlandırır. `emulators:exec` testler bittiğinde kendisi kapatır. Başlatıcı dolu portta durur; ilgisiz süreçleri öldürmez. Açık elle çalışan suite varken ikinci `test:emulators` çalıştırmayın; önce kendi suite'inizi kapatın. Java veya Node yoksa runtime testleri BLOCKED olur; derleme tek başına BACKEND-01 PASS sayılmaz.

CLI yerel `node_modules/firebase-tools/lib/bin/firebase.js` dosyasından, açık `--project demo-logisticore-local --config <backend/firebase.json> --only auth,firestore,functions --non-interactive` ile çalışır. Başlatıcı serbest argüman almaz; proje değiştirme veya deploy script'i yoktur. `.firebaserc` gerekmez. `firebase login`, gerçek proje seçimi ve deploy bu fazın parçası değildir.

## İzolasyon ve güvenlik

Tek izinli ID **demo-logisticore-local**. Auth/Firestore/Functions adresleri yalnız `127.0.0.1` ve sabit portlardır. Başlatıcı mevcut proje/endpoint override'larını doğrular; farklı veya eksik runtime config fail-closed sonuç verir. Credentials/token environment değişkeni mevcutsa değerini göstermeden reddeder. Farklı bir çalışma için ayarlanmışsa o işi etkilemeden ayrı temiz terminal kullanın.

CLI child environment allowlist ile kurulur; kullanıcı Firebase login ayarları için ayrı `.local/config` XDG config dizini kullanılır. ADC credential yolu aktarılmaz. Admin SDK uygulaması guard sonrasında açık emulator-only credential ile oluşturulur; ADC keşfi kullanılmaz. `localHealth` dosyası yanlış ortamda export/SDK initialization öncesinde hata verir ve her istekte ortamı tekrar doğrular. Bu entrypoint production için hazır değildir; daha sonraki production backend tasarımı yerel sağlık endpoint'ini kaldırmalı veya ayrı tutmalıdır.

Her başlatmada `.local/config/run-*` altında yeni XDG/APPDATA dizini seçilir; önceki CLI login dosyaları tekrar kullanılmaz. Metadata server keşfi `METADATA_SERVER_DETECTION=none` ile kapalıdır. Functions discovery alt süreci özel Functions client endpoint değişkenini taşımadığından runtime guard Auth/Firestore adreslerini ve `FUNCTIONS_EMULATOR=true` değerini zorunlu tutar; test runner üç endpoint'i de zorunlu tutar. Emulator token doğrulaması production kriptografik doğrulaması değildir; handler ayrıca boş/eksik trusted UID'yi reddeder.

Demo projeler yerel test amacı taşır; [Firebase emulator rehberi](https://firebase.google.com/docs/emulator-suite/connect_functions) proje ID tutarlılığını açıklar. Koruma mekanizmaları desteklenen kod yolunu güvenli kılar; geliştiricinin repo kodunu değiştirip doğrudan CLI çalıştırmasını engelleyen bir işletim sistemi sandbox'ı değildir. Yeni servis SDK'sı eklenirse endpoint ve egress sınırı yeniden incelenmelidir.

Rules tüm belge get/list/create/update/delete işlemlerini hem anonymous hem authenticated istemci için reddeder. Index listesi boştur; TTL veya varsayımsal index yoktur. **Admin SDK Rules'ı aşar**; ileride her komutta trusted Auth UID + ayrı company ownership + domain doğrulaması gerekir. App Check şu anda uygulanmadı; production Auth/authorization yerine geçmez.

Health fonksiyonu veri okumaz/yazmaz, oyuncu kimliğini cevapta döndürmez. Integration testi yalnız Auth Emulator'da geçici anonim sentetik kimlik üretir ve sonunda siler; gerçek provider credential kullanılmaz. Rules testleri yalnız reddedilmesi beklenen sentetik erişimler yapar; kanonik gameplay koleksiyonları seed edilmez. Emulator verisi export edilmez.

## Bağımsız çalışma ve sonraki sınır

Backend geliştiricisi yalnız `backend/` ve ilgili belgelerde çalışır; Unity geliştiricisi API sözleşmesindeki sentetik örnekleri kullanabilir. `Assets/`, `Packages/`, `ProjectSettings/`, mevcut `ARCHITECTURE.md` ve BACKEND-00 değişmez. Bütün ortam/test/derleme dosyaları backend altında kalır.

Auth kimliği trusted request context'ten alınır; payload UID'si kabul edilmez. Company authorization ve anonymous linking BACKEND-02'ye, command idempotency BACKEND-03'e aittir. Başlangıç schema veya financial ledger henüz uygulanmaz. `money/cash` ve `level/companyLevel` eşdeğerliği UNKNOWN; mapping yapılmaz. Her domain mutation'da merkezi company stateVersion yazılması zorunlu değildir; domain bazlı version seçimi gelecekte transaction sınırları ve ölçümle kararlaştırılacak.

Geçici API sözleşmesi: [FOUNDATION_CONTRACT](../docs/api-contracts/FOUNDATION_CONTRACT.md). Gerçek test sonuçları: [BACKEND-01_REPORT](../docs/backend/BACKEND-01_REPORT.md). BACKEND-02 otomatik başlamaz.

## Bilinen bağımlılık sınırlaması

16 Ekim 2026 kontrolünde `npm audit --omit=dev --audit-level=high --json` sıfır bulgu döndürdü. Tam audit, Firebase CLI'nin development bağımlılıklarında 3 high + 4 moderate paket kaydı döndürüyor (üç temel advisory'nin bağımlılık zincirine yayılımı). Bunlar temiz sonuç olarak raporlanmadı; ayrıntılar BACKEND-01 raporunda. Untrusted repo/glob/URL girdileri bu yerel CLI'ye verilmemeli. Otomatik `npm audit fix --force` çalıştırmayın.

Firebase test istemcisinin eski gRPC sürümü için yalnız `@firebase/firestore → @grpc/grpc-js` yolu 1.13.6'ya override edildi; aynı major içindeki güvenlik düzeltmesi Rules emulator testinden geçti. Bu override upstream düzeltildiğinde kaldırılmak üzere belgelenmiştir. CLI'nin kalan bulguları için sürüm düzeltmesi veya kapsamı belgelenmiş risk kabulü gerekir; işlevsel test başarısı genel güvenlik onayı değildir.

## BACKEND-02 — yerel identity eklemesi

`ensurePlayerIdentity` ve sunucu içi `requireCompanyOwner` uygulanmıştır; ayrıntılı sözleşme [IDENTITY_CONTRACT](../docs/api-contracts/IDENTITY_CONTRACT.md), güncel doğrulamalar [BACKEND-02_REPORT](../docs/backend/BACKEND-02_REPORT.md). Yukarıdaki BACKEND-01 kapsam açıklamaları tarihsel başlangıç durumudur. Komutlar, dependency sürümleri, lockfile ve launcher aynıdır.

`src/identity.ts` trusted UID/payload doğrulaması, transaction ile minimal identity ve ownership kontrolünü içerir. Testler yalnız geçici sentetik kimlik/company/legacy fixtures kullanır; anonymous→email linking, ikinci oturum ve collision SDK üzerinden sınanır. Her test yalnız kendi kayıtlarını temizler; genel reset/export yoktur.

Firestore, Admin SDK'nin export ettiği `Firestore` constructor'ından guard sonrasında sabit demo proje/loopback host ve `ssl:false` ile oluşturulur. Kurulu SDK'nin emulator transport'u `Bearer owner` kullanır; ADC veya gerçek sertifika gerekmez. `getFirestore(app)` mevcut özel health credential nesnesini kabul etmediği için kullanılmaz. Guard ve sabit endpoint olmadan bu istemci başka ortama taşınmamalıdır.

Firestore tip zincirindeki CommonJS/ESM uyumu için `module` ve `moduleResolution` NodeNext oldu; strict ve skipLibCheck=false korunur. Doğrulanan ortam Node 22.23.2, TypeScript 5.9.3; eski Node 22 minor sürümleri ayrıca doğrulanmadı. Yeni dependency, Pub/Sub, tracing, glob, telemetry veya remote emulator erişimi eklenmedi. Üç advisory ve BACKEND-01 §19 süreli yerel risk koşulları geçerliliğini korur; production/CI onayı değildir.

## BACKEND-03 — internal command execution

`src/commands.ts` trusted Auth UID, strict protocol/envelope, bounded canonical JSON/SHA-256 fingerprint ve atomik domain-effect/receipt yürütücüsünü içerir. Yeni callable export edilmez; test-only synthetic operasyon yalnız integration test dosyasındadır. Receipt `v2Players/{uid}/commands/{key}` altında kalıcıdır, TTL yoktur. Command replay result ve ilk commit zamanını korur; identity callable davranışı değişmez.

Mevcut `npm run validate` komutuyla bütün eski ve yeni testler çalışır; manifest, dependency, lockfile ve launcher değişmez. Contract: [COMMAND_CONTRACT](../docs/api-contracts/COMMAND_CONTRACT.md); sonuçlar: [BACKEND-03_REPORT](../docs/backend/BACKEND-03_REPORT.md). BACKEND-04/05 uygulanmadı. Mevcut local-only güvenlik istisnası CI/deployment izni değildir.

## BACKEND-04 — company foundation

`createCompany` ve `getMyCompanyState` yalnız mevcut demo emulator ortamında `us-central1` callable'larıdır. İlk API BACKEND-03 executor ile deterministic UID-derived şirket, player mapping ve receipt'i atomik yazar; ikinci API read-only snapshot döndürür. Kimlik invariant'ı ortak helper'a ayrıldı; eski callable davranışı korunur. Lifecycle `foundation_pending_economy`: finans/progression/inventory oluşturulmaz.

Legacy/migration işaretleri ve tutarsız mapping fail-closed; aynı key replay sırasında da güncel eligibility doğrulanır. Contract: [COMPANY_CONTRACT](../docs/api-contracts/COMPANY_CONTRACT.md); kanıt: [BACKEND-04_REPORT](../docs/backend/BACKEND-04_REPORT.md). Aynı `npm run validate`, sabit bağımlılıklar/lockfile/launcher kullanılır. BACKEND-05 başlamaz; production hâlâ BLOCK.

## BACKEND-05 — local authoritative economy

`economyModel.ts` versioned synthetic config, exact bounded integer money ve XP/level doğrulamasını; `economy.ts` internal atomic initialization/entitlement/ledger/claim yürütmesini ekler. Tek yeni callable read-only `getMyEconomyState`; para/XP grant veya init callable yoktur. Gerçek ürün değerleri ve production initialization kapalıdır. [ECONOMY_CONTRACT](../docs/api-contracts/ECONOMY_CONTRACT.md), [BACKEND-05_REPORT](../docs/backend/BACKEND-05_REPORT.md). Yukarıdaki faz kapsamları tarihsel kayıttır.

Aynı `npm run validate` ile tüm testler çalışır. Bağımlılıklar/lockfile/launcher/Rules değişmez; 16–30 Ekim local-only risk istisnası ve 23 Ekim yeniden kontrol koşulu korunur.

## BACKEND-08A — local fleet ve warehouse foundation

`getMyFleetState` ve `getMyWarehouseState` authenticated, salt okunur, document-ID cursor ile en fazla 20 kayıt döndüren local callable'lardır. `starterFleetReady` ekonomiden ayrı doğrulanır. Internal starter provisioning tek truck + tek driver ve permanent marker/receipt'i atomik oluşturur; farklı key veya catalog version ikinci paketi veremez. Public grant/purchase/assignment endpoint yoktur; warehouse/trailer otomatik verilmez.

`fleet.ts` transaction-bound reserve/release, `warehouses.ts` yalnız sentetik warehouse creation, `logisticsModel.ts` strict katalog/asset/capacity/pagination validators içerir. Gerçek katalog/ekonomi/rollout kapalıdır; LGC ve başlangıç bakiyesi önerileri default yapılmadı. Mevcut `npm run validate`, sabit dependency/lockfile/guard/Rules/launcher korunur. Sözleşmeler: [FLEET_CONTRACT](../docs/api-contracts/FLEET_CONTRACT.md), [WAREHOUSE_CONTRACT](../docs/api-contracts/WAREHOUSE_CONTRACT.md); kanıt: [BACKEND-08A_REPORT](../docs/backend/BACKEND-08A_REPORT.md). Genel security HOLD, production BLOCK; 23 Ekim reassessment gereklidir.

## BACKEND-06 — local contract foundation

Internal epoch-bound generator en çok 5 deterministik company offer'ı marker/receipt ile atomik oluşturur. Public generator/refresh yoktur. `acceptContract` strict contractId intent ile ownership/config/eligibility/server expiry/quota doğrular; wallet/XP veya fleet reservation değişmez. `getMyContracts` read-only, max20 document-ID pagination; status filter henüz yoktur. DTO additive `candidateAssets` ({assetId,kind} from canonical terms; hashes/GPS yok); startDelivery digest authority değişmez. Logistics catalog v2 capabilities destekler, v1 davranışı korunur. Gerçek route/economy/katalog aktivasyonu kapalıdır. [CONTRACT_CONTRACT](../docs/api-contracts/CONTRACT_CONTRACT.md), [BACKEND-06_REPORT](../docs/backend/BACKEND-06_REPORT.md). Aynı npm run validate ve sabit dependencies; BACKEND-07 başlatılmaz.

## BACKEND-07 — local authoritative deliveries

Yeni callable'lar `startDelivery`, `claimDeliveryReward`, read-only `getMyDeliveries`. Internal two-phase fleet/economy planları aynı command transaction'ında atomik reservation/settlement sağlar. Synthetic rules dışında duration/XP default'u yoktur; lazy claim öncesi equipment reserved kalır. Wallet overflow tam rollback yapar. Mevcut npm run validate/dependencies/guard/Rules korunur. [DELIVERY_CONTRACT](../docs/api-contracts/DELIVERY_CONTRACT.md), [BACKEND-07_REPORT](../docs/backend/BACKEND-07_REPORT.md). Production BLOCK; BACKEND-08B başlamaz.

## BACKEND-08B — sentetik yerel edinim

LOCAL buyVehicle/hireDriver/acquireTrailer/openWarehouse/upgradeWarehouse ve read-only getMyAcquisitionOffers eklendi. Public offer publisher yok; config/offer yalnız kontrollü sentetik test setup'ında hazırlanır. Mevcut npm run validate komutu commerce suite'i de çalıştırır. [Sözleşme](../docs/api-contracts/COMMERCE_CONTRACT.md), [23 Ekim güvenlik yeniden değerlendirmesi](../docs/backend/BACKEND-08B_SECURITY_REASSESSMENT.md).

## v2.0 Gün 3 — tesis inşa modu ve çevrimdışı kazanç (yerel)

LOCAL callable'lar: `provisionCompanyStarterFacility`, `placeStructure`, `cancelConstruction`, `claimStructureCompletion`, read-only `getMyFacilityState`, `claimOfflineEarnings`, read-only `getMyOfflineEarnings`. Saf kurallar `facilityModel.ts` / `offlineEarningsModel.ts`; katalog ve kurallar yalnız Firestore'daki doğrulanmış belgelerden okunur (`v2FacilityCatalog/lc_dev_facility_v2`, `v2OfflineEarningsRules/lc_dev_offline_v2`, fixture `devFacilityCatalog.ts`). Personel (STAFF) Gün 5–6'dır; o zamana kadar çevrimdışı üretim 0'dır (`readOfflineStaff` uzatma noktası). Unit testler bellek içi Firestore sahtesiyle (`tests/fakeFirestore.mjs`) komut akışlarını Java olmadan sınar. Sözleşmeler ve sapmalar: [FACILITY_CONTRACT](../docs/api-contracts/FACILITY_CONTRACT.md) §12, [OFFLINE_EARNINGS_CONTRACT](../docs/api-contracts/OFFLINE_EARNINGS_CONTRACT.md) §13. Production BLOCK.

## v2.0 Gün 4 — tesis personeli (STAFF, yerel)

LOCAL callable'lar: `hireStaff {role, level, staffSeq}`, `fireStaff {staffId, staffSeq}`, read-only `getMyStaff` ve `getStaffHiringOptions`. Saf kurallar `staffModel.ts`; Firestore okuyucusu `staffRoster.ts` (`readOfflineStaff` artık bunu kullanır); fixture `devStaffCatalog.ts` (`v2StaffCatalog/lc_dev_staff_v1`). Hire/fire kendi transaction'ında `rebaseOffline` ile eski pencereyi dondurur; maaş cron'suz, çevrimdışı tahakkukla aynı pencerede netlenir. Başlangıç tesisi artık staff pin'li `v2OfflineEarningsRules/lc_dev_offline_v3` ile provision edilir; `lc_dev_offline_v2` (null pin) ile provision edilmiş şirketler personel alamaz (`STAFF_NOT_READY`; emülatörü yeniden başlatıp yeniden provision et). Sözleşme: [STAFF_CONTRACT](../docs/api-contracts/STAFF_CONTRACT.md). Production BLOCK.

### Emülatöre katalog seed'i

`scripts/seed-emulator.mjs` taze bir emülatörü Unity'den oynanabilir yapan **tam dev dünyasını** yalnız çalışan yerel Firestore emülatörüne yazar (sırayla): `v2WorldConfig/lc_dev_economy_v1`, `v2LogisticsCatalog/lc_dev_fleet_v1` ve `lc_dev_fleet_v2`, `v2RouteNetworkCatalog/lc_dev_route_network_v2`, `v2OperatingCostCatalog/lc_dev_operating_cost_v1`, `v2ContractCatalog/lc_dev_contract_v1` (5 yurt içi ROAD işi, `warehouseBonusPolicy`, 2'si soğuk yük, 4'ü ankara çıkışlı), `v2DeliveryRules/lc_dev_contract_v1`, İ2 Türkiye ağı: `v2RoadNetworkCatalog/lc_tr_roads_v1` (81 il, karayolu koridorları), `v2OperatingCostCatalog/lc_dev_operating_cost_v2` (km/saat oranları), `v2ContractCatalog/lc_dev_contract_v2` (5 slot: 3'ü Ankara çıkışlı, 2'si herhangi bir ilden; rota ağdan seçilir) ve `v2DeliveryRules/lc_dev_contract_v2`, İ3 rota seçimi: `v2ContractCatalog/lc_dev_contract_v3` (aynı şablonlar; her teklifte 2–3 rota, yol olayları, en çok 2 rota değiştirme) ve `v2DeliveryRules/lc_dev_contract_v3`, İ6 ekonomi ayarı: `v2OperatingCostCatalog/lc_dev_operating_cost_v3` (yeni oranlar), `v2ContractCatalog/lc_dev_contract_v4` (20 dakikalık havuz, 800 ms/sürüş dk, `route_choice_v2` hız primi ve %150 sapma sınırı, `road_events_v2`, slot 0 tek rotalı olabilir) ve `v2DeliveryRules/lc_dev_contract_v4`, İ6b onaylı ekonomi (12 Aralık): `v2ContractCatalog/lc_dev_contract_v5` (v4 kuralları; yakın/bölgesel 1,30 LGC/km, uzun 400–900 km 1,10 LGC/km, düşük XP) ve `v2DeliveryRules/lc_dev_contract_v5`, `v2CommerceCatalog/lc_dev_commerce_v1` (2.–4. tır + şoför 80.000 / 120.000 / 170.000 LGC fiyatları; teklif yayıncısı yok), `v2FacilityCatalog/lc_dev_facility_v4` (v3.1 yerleşimi, ankara), `v2StaffCatalog/lc_dev_staff_v3`, `v2OfflineEarningsRules/lc_dev_offline_v5`, `v2DailyQuestRules/lc_dev_daily_quests_v1` ve İ6b `lc_dev_daily_quests_v2` (görev XP 10/20/40; yeni günler v2 ile açılır). Belgeler `functions/src/devWorld.ts` içinde üretilir ve callable'ların kullandığı modelle doğrulanır (UNAPPROVED CANDIDATE sayılar, ekonomi tablosu §2/§7). Firestore istemcisi emülatör testleriyle aynı desendir (credential nesnesi yok).

Not: `generateCompanyContractOffers` dev kataloğu için şirketin `lc_dev_fleet_v1 → v2` repin'ini (`repinCompanyLogisticsCatalogCommand`, index'ten dışa açık değil) şart koşar; bu adım istemciden çağrılamaz (açık konu, Gün 5 raporu).

```bash
FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 npm run seed:emulator
```

Güvenlik: `FIRESTORE_EMULATOR_HOST` tam olarak `127.0.0.1:8080` olmalı; `demo-logisticore-local` dışındaki her proje değişkeni, credential değişkeni (`GOOGLE_APPLICATION_CREDENTIALS`, `FIREBASE_TOKEN`…) veya argüman reddedilir. Version'lar immutable'dır: aynı içerik "unchanged" geçer, farklı içerik yazılmaz (emülatörü yeniden başlat). Belge üretimi ve guard `tests/seedEmulator.unit.test.mjs` ile emülatörsüz sınanır; script 9 Aralık'ta çalışan emülatöre karşı koşuldu (ilk koşu 10 create, ikinci koşu 10 unchanged).

### Emülatörde oynanmış dev hesabı (Unity'de gerçek veri)

`scripts/seed-emulator-player.mjs`, onaylı emülatör test hesabını (`EmulatorAuthTestGate.ExpectedUid`, e-posta `ClientEmulatorAuthCredentials.Email`) **gerçek komut koduyla**, sunucu tarafında ilerletir. İstemci komutları LIVE_HOLD kalır; Unity yalnız okur. `seed:emulator`'dan sonra çalıştırılır:

```bash
FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player
```

- Auth hesabı yoksa sabit UID ile Auth emülatöründe oluşturulur. Parola uydurulmaz: Unity'nin kullandığı `LOGISTICORE_EMU_AUTH_PASSWORD` ya da `LOGISTICORE_EMU_AUTH_FILE` (repo dışında mutlak yol, en az 12 karakter) okunur, loglanmaz. Hesap varsa parola gerekmez; e-postası farklıysa script durur.
- Sıra: kimlik → şirket ("LogistiCore Dev") → ekonomi (15000 LGC) → başlangıç filosu (`lc_dev_fleet_v1`) → `lc_dev_fleet_v2` repin'i (iç `repinCompanyLogisticsCatalogCommand`, callable değil) → facility v3.1 (`lc_dev_facility_v4`, ankara) → seviye 3 entitlement'ı (yalnız XP, ECONOMY_CONTRACT "Gün 5") → teklifler (İ6b'den beri `lc_dev_contract_v5`; İ6b öncesi seed edilmiş emülatörde aynı key v4 havuzunu replay eder: rotalar 81 il ağından, 20 dakikalık havuz; yakın iş slotu tek rotalı olabilir, diğerlerinde 2–3 rota) → Ankara çıkışlı yakın iş ve soğuk zincirli Ankara çıkışlı bölgesel iş kabulü (depo bonusu görünür; varış şehri şirket ve saate göre değişir; en kısa rota) → ilk işin teslimatı (varışa kadar en çok birkaç dakika bekler; yol olayı süreyi uzatabilir) ve ödülü → ilk işin ödenecek neti işçi + rampa (18500 LGC) için yetmiyorsa soğuk zincirli işin de teslimatı ve ödülü → depo işçisi → ek rampa #1 inşaatı. Rampa 3 dakikada biter; o zamandan sonra yeniden çalıştırmak tamamlanma XP'sini claim eder.
- **İsteğe bağlı merkez (HQ):** `LOGISTICORE_SEED_HQ=tr-42-konya` (biçim `tr-NN-ad`, 81 ilden biri) verilirse script en son adımda gerçek `selectHeadquartersCommand`'ı sabit key `devseed_select_headquarters` ile çalıştırır. Ankara işleri, cüzdan ve XP merkezsiz koşuyla aynı kalır; bundan sonraki havuzlar (`seed:emulator-offers`) yalnız açık şehirler arasındadır (CITY_UNLOCK_CONTRACT §8). Değişken yoksa ya da boşsa (varsayılan) merkez seçilmez ve teklifler 81 ilin hepsini kullanabilir. Merkez oyuncu başına bir kez seçilir: başka bir şehirle yeniden çalıştırmak durur; değiştirmek için emülatörü yeniden başlat. Biçimi bozuk değer çalıştırmadan reddedilir.

  ```bash
  LOGISTICORE_SEED_HQ=tr-42-konya FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-player
  ```
- Idempotent: her komut sabit idempotency key ve sabit payload kullanır; ikinci çalıştırma receipt'leri replay eder (çift ödeme yok), başka yolla oluşmuş durumu "exists" diye raporlar. Tek doğrudan yazım entitlement belgesidir (immutable).
- Emülatörde eski bir tesis varsa (ör. Gün 5'in izmir v3 tesisi) script durur ve emülatörü yeniden başlatmanı söyler (veri kalıcı değildir; taze koşu Ankara durumunu üretir).
- Guard: `FIRESTORE_EMULATOR_HOST` ve `FIREBASE_AUTH_EMULATOR_HOST` tam yerel değerler, yalnız demo proje, credential değişkeni ve argüman yok.
- Unity'nin bu veriyi görmesi için Functions emülatörünün bu daldan derlenmiş `lib` ile çalışması gerekir (facility v3.1, depo bonusu).
- Akış emülatörsüz `tests/seedEmulatorPlayer.unit.test.mjs` içinde gerçek komutlarla ve gerçek dev dünyasıyla sınanır.

### Emülatörde taze teklif havuzu (Unity testinden hemen önce)

İ6/İ6b havuzları (`lc_dev_contract_v5`, v4 ile aynı süre) 20 dakikalık bir dönem sürer; istemci havuz üretmez (`generateCompanyContractOffers` istemci kataloğunda yok, istemci komutları LIVE_HOLD). Bu yüzden `seed:emulator-player`'dan birkaç dakika sonra şehir paneli ve Sözleşmeler "açık iş yok" der. Unity testinden hemen önce:

```bash
FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-offers
```

- Gerçek dev komutunu (`generateCompanyContractOffersCommand`) test hesabı için şimdiki döneme çalıştırır: 5 teklif, ilk üçü Ankara çıkışlı. Dönemin bitmesine 5 dakikadan az kaldıysa önce sonraki dönemi bekler (en çok ~5 dk), böylece teklifler en az 5 dakika açık kalır. Son satır tekliflerin açık kaldığı saati (UTC) yazar.
- Idempotency key dönemi içerir (`devseed_offers_e<dönem>`): aynı dönemde ikinci çalıştırma `replayed` der, ikinci havuz açmaz; dönemde zaten havuz varsa (ör. `seed:emulator-player`'ınki) yalnız raporlar. Cüzdana dokunmaz; parola gerekmez (hesap `seed:emulator-player` ile oluşmuş olmalı).
- Guard `seed:emulator-player` ile aynı. Akış emülatörsüz `tests/seedEmulatorOffers.unit.test.mjs` içinde gerçek komutla sınanır.

### Emülatörde Mağaza teklifleri

`FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 npm run seed:emulator-shop`

Test hesabı için gerçek `refreshMyAcquisitionOffersCommand`'ı çalıştırır (tır + şoför ve bir şoför, 24 saat). Geçerli teklif varken yenisini yazmaz; cüzdana dokunmaz. Oyun da Mağaza açılınca aynı komutu ister.

### Emülatörde taklit mağaza

`STORE_PURCHASE_CONTRACT` §6'daki taklit mağazaya satın alma yazar ya da durumunu değiştirir; oyuncuya bir şey vermez, yalnız telefonun göndereceği kanıtı yazdırır (önce `npm run build`):

```
FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 node scripts/fake-store.mjs buy karadeniz_hatti_pack
FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 FIREBASE_AUTH_EMULATOR_HOST=127.0.0.1:9099 node scripts/fake-store.mjs set apple <işlem no> refunded 100000
```

Unity'de menü `LogistiCore > Store > Pretend Store (local emulator)` işaretliyken Play'e girilince oyun bu mağazadan alır (`FakeStoreFront`, yalnız editör; fiyat yerine "Örnek fiyat" yazar). Guard `seed:emulator-player` ile aynı.

## İ6 ekonomi simülasyonu

`tools/i6-sim/run.mjs` gerçek backend formülleriyle (derlenmiş `functions/lib`, seed belgeleri, `makeTerms`, olay programı, çevrimdışı kazanç) N oyun günü oynar: Ankara'dan başlayan hafif/ortalama/yoğun oyuncu, ilk rampalar, personel, soğuk oda, ek tırlar. Firebase, ağ ve kimlik bilgisi kullanmaz. `backend/` içinden: `npm run build`, sonra `node tools/i6-sim/run.mjs --days 7`. Varsayılan dünya owner onaylı İ6b'dir (`lc_dev_contract_v5`, `lc_dev_daily_quests_v2`, `lc_dev_commerce_v1` tır fiyatları); `--before` İ6b öncesini (v4, görev v1, §8 tır adayları) oynar, `--candidate <dosya>` bir öneriyi `--before` üstüne bellekte uygular, `--summary` yalnız özet tabloyu basar. Çıktı ve gerekçe: `docs/design/v2-ekonomi-tablosu.md` "İ6" ve "İ6b".
