# Filo + Mağaza — sunucu planı (v2.0)

18 Aralık 2026 (2. tur kararlarıyla güncellendi). **PLAN, kod yok.** Yalnız emulator (`demo-logisticore-local`); deploy, canlı proje ve migration yok. Onaydan sonra ayrı turda yapılır. Kararlar: `docs/design/ui-gorsel-cila/filo-magaza.md` (18 Aralık, karar 5 ve 6).

## Bugün (koddan okundu)

- `getMyAcquisitionOffers` çalışıyor ama teklif üreten kod yok (COMMERCE "Public offer publisher … yoktur"). Gerçek oturumda Mağaza boş gelir. Teklifleri yalnız testlerin fixture'ı yazar.
- `lc_dev_commerce_v1`: tır 75.000 / 115.000 / 165.000, şoför 5.000; hepsi seviye 3. Dorse kalemi yok.
- `lc_dev_fleet_v2` içinde dorse tanımı da yok, `devWorld` sözleşmelerinin hepsi `trailerCapability: null`. Yani bugün dorse satın alınsa bile hiçbir işe yaramaz.
- Uygunluk: `commerce.ts:71` seviye eksikliği ile başlangıç filosu hazır değil durumunu tek kodda toplar: `ACQUISITION_INELIGIBLE`.
- Tır ve şoför ayrı teklif, ayrı komut (`buyVehicle`, `hireDriver`). Şirket Puanı `buyVehicle` ve `acquireTrailer` içinde eklenir.

## 1. Teklif üretici

- Yeni iç fonksiyon `publishAcquisitionOffers(companyId, now)`. İstemci kataloğuna girmez; `generateCompanyContractOffers` gibi bir dev komutu olarak çalışır. Ayrıca `getMyAcquisitionOffers` boş döndüğünde **okuma içinde değil**, ayrı bir komutla çağrılır (COMMERCE "read işleminden teklif üretilmez" kuralı korunur).
- Kural: tır sayısına göre sıradaki tır + şoför kalemi (2. tır → `lc_dev_truck_2` …, 4'ten sonra tır teklifi yok) ve her zaman bir şoför. v2.0'da dorse teklifi yayınlanmaz. Şirket başına her türden en çok bir `available` teklif.
- Teklif kimliği deterministiktir (`SHA-256 {domain:offer_publisher_v1, companyId, itemId, sıra}`). Aynı çağrı ikinci kez yeni teklif yazmaz.
- Süre: 7 günlük teknik üst sınır içinde (öneri 24 saat). Bir teklif tüketilince sıradaki aynı komutla yazılır.
- Emulator için `npm run seed:emulator-offers` kalıbında `seed:emulator-shop` betiği.

## 2. Katalogda dorse — v2.1

**18 Aralık kararı: v2.0'da dorse satılmaz.** Dorse kalemi v2.1'de araç ve dorse çeşitliliğiyle birlikte gelir. Aşağıdaki notlar o tur için saklanır.


- Katalog değişmez (immutable). Yeni sürümler gerekir: `lc_dev_fleet_v3` (bir dorse tanımı: `lc_starter_trailer`, yetenek/kapasite) ve `lc_dev_commerce_v2` (v1'in dört kalemi + `lc_dev_trailer`, `acquireTrailer`, fiyat ve seviye **sahip onayı bekliyor**; istemci demosu 30.000 LGC / seviye 5 kullanıyor, bu bir yer tutucudur).
- Filo v3'e geçiş `repinCatalog.ts` ile yapılır (mevcut sürüm geçiş yolu); şirket verisi taşınmaz, eski varlıklar v2 ile doğrulanmaya devam eder.
- v2.0'da hiçbir sözleşme dorse istemiyor; dorsenin oyuncuya faydası v2.1 tasarımında belirlenir.

## 3. Tır + şoför tek komut: `buyTruckWithDriver`

- Yeni callable, aynı istek biçimi: `{protocolVersion:1, idempotencyKey, payload:{offerId}}`. Payload yalnız `offerId`.
- Yeni teklif türü `buyTruckWithDriver`. Katalog kalemi bir tır ve bir şoför `catalogId` taşır; fiyat toplamdır (80.000 / 120.000 / 170.000, İ6b onaylı).
- **Tek transaction:** iki asset (tır + `plate`, şoför), tek debit, tek ledger satırı, tek claim, teklif tüketimi, Şirket Puanı, receipt.
- **Şirket Puanı (18 Aralık kararı):** yalnız tırın payı eklenir (ör. 80.000'lik pakette 75.000). Paket ya da ayrı alım fark etmez; şoför işe alımdır, varlık değildir. Kalem şeması bu yüzden tır payını ayrı taşır (`truckPrice`); toplam `price`. Mevcut write fazına iki asset yazma eklenir; read/write sırası korunur.
- Idempotency mevcut `executeCommand` ile: aynı anahtar aynı sonucu döndürür, ikinci debit yok. Asset hedef kimlikleri `{domain:commerce_v1, companyId, offerId, role:"truck"|"driver"}`.
- **Otomatik yeniden deneme yok** (istemci ve sunucu). İstemci ağ hatasında aynı anahtarla elle yeniden deneme sunar.
- Sonuç: mevcut alanlar + `truckId`, `driverId`, `companyScore`.
- `buyVehicle` ve `hireDriver` kalır (yedek şoför alımı için `hireDriver` gerekli). Tek başına `buyVehicle` teklifi yayınlanmaz.

## 4. Seviye kilidi için ayrı kod

- `ACQUISITION_LEVEL_REQUIRED`: seviye `requiredLevel` altında.
- `STARTER_FLEET_PENDING`: başlangıç filosu hazır değil.
- Sıra: önce başlangıç filosu, sonra seviye. `ACQUISITION_INELIGIBLE` diğer hedef koşulları için kalır. Üç kod da `failed-precondition`, `errors.<kod>` anahtarları en/tr/de.
- İstemci iki yeni kodu zaten tanıyor (`MapShopOffer.CodeLevel`, `CodeStarterPending`); eski kodu "Şu an alınamaz" olarak gösteriyor.

## COMMERCE_CONTRACT.md'de değişecek satırlar

| Bölüm | Değişiklik |
| --- | --- |
| Authority | "Public offer publisher … yoktur" → üretici (dev komutu, okuma içinde değil). |
| Kind listesi (`Kind yalnız …`) | `buyTruckWithDriver` eklenir; kalem şeması iki `catalogId` için genişler. |
| Beş mutation API | Altı API; `buyTruckWithDriver` sonuç alanları. |
| Write fazı | İki asset yazımı; maliyet bölümü (yaklaşık +2 okuma, +1 yazma). |
| Error codes | `ACQUISITION_LEVEL_REQUIRED`, `STARTER_FLEET_PENDING`. |
| getMyAcquisitionOffers | `ineligibilityCode` değer listesi. |
| Gün 6 eki | `buyTruckWithDriver` puanı: yalnız tır payı (`truckPrice`); `hireDriver` puan vermez (değişmez). |
| İ6b eki | `lc_dev_commerce_v2` tablosu (tır+şoför kalemleri; dorse yok, v2.1). |

`COMPANY_SCORE_CONTRACT.md` §1.3 ve `FLEET_CONTRACT.md` (plaka eki) birer satır.

## Etkilenen testler

- `tests/commerce.emulators.test.mjs` (11 test): `ACQUISITION_INELIGIBLE` beklentileri yeni kodlara; yeni testler: atomik alım, replay, eksik bakiye, iki asset'in birlikte yazılması, yarım yazım yok.
- `tests/economyI6b.emulators.test.mjs:103`: `ACQUISITION_INELIGIBLE` → `ACQUISITION_LEVEL_REQUIRED`.
- `tests/commerce.fixtures.mjs`: yeni kalem ve teklif fixture'ları.
- `tests/seedEmulator.unit.test.mjs`: commerce v2 tohumu (tır+şoför kalemleri).
- `tests/security.unit.test.mjs`: yeni callable'ın payload ve auth reddi.
- Yeni: üretici unit + emulator testleri, `seed:emulator-shop` unit testi.
- Unity: `ClientCallableCatalog` (yeni komut adı, `LIVE_HOLD` kalır), istemci `errors.*` anahtar testleri.

## Tahmini iş

| Parça | Süre |
| --- | --- |
| Hata kodlarını ayırma + testler | 0,5 gün |
| `buyTruckWithDriver` + testler | 1,5 gün |
| Teklif üretici + seed betiği + testler | 1,5 gün |
| Sözleşme belgeleri | 0,5 gün |
| **Toplam (v2.0)** | **yaklaşık 4 gün** |
| Dorse: fleet v3 + commerce kalemi + repin | v2.1, yaklaşık 1 gün |

Sıra (18 Aralık, onaylı): 4 (hata kodları) → 3 (`buyTruckWithDriver`) → 1 (teklif üretici). Dorse (2) v2.1'e. Her adım `npm run check` ve `npm run test:emulators` ile kapanır.
