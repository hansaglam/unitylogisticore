# STORE_PURCHASE_CONTRACT — mağaza, paketler ve Altın (v2.0)

Durum: **sahip onaylı (25 Aralık 2026) ve yerel emülatörde uygulandı:** Altın v2.0'da, üç paket, üç Altın ürünü. Planın altı önerisi (Ö1–Ö6) aynı gün onaylandı; gerekçeleri [satis-paketi-plani](../design/satis-paketi-plani.md) bölüm 11'dedir. Bu sözleşme aynı gün yazılan tek paketli sürümün (`store_pack_v1`, `getMyStorePack`) yerini alır; o sürüm hiç commit edilmedi ve yayımlanmadı.

Uygulama yalnız yerel emülatörde ve **mağaza taklidiyle** yapılır; Apple ve Google'ın gerçek doğrulaması planın 6. adımıdır. Canlıda komutlar `LIVE_CLOSED_CALLABLES` içindedir; tek proje `demo-logisticore-local`, **production/deploy/migration BLOCK.**

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız mağazanın kanıtını yollar. Ürünün içeriği, açılacak şehir, LGC, Altın, düşülecek borç ve rozet server'dadır. UID yalnız Auth context'inden gelir.

**Fiyat bu sözleşmede yoktur.** Gerçek para tutarı hiçbir istek, yanıt, belge ya da kodda bulunmaz; oyunda yalnız mağazadan gelen fiyat yazısı görünür. Yazı gelmezse o ürünün düğmesi kapalı kalır.

## 1. Katalog (`store_catalog_v1`)

Bütün ürün içerikleri ve şehrin Altın fiyatı server'da **tek sürümlü sabittedir**. İstemcide kopyası yoktur; gösterilecek her şey §3 okumasıyla gelir. Bir sayı, şehir ya da ürün değişirse yeni sürüm gerekir; verilmiş satın almalar kendi kayıtlarındaki tutarla yaşar.

**Paketler.** Bir kez alınan kalıcı ürün (Apple Non-Consumable, Google one-time). Her paket şirket başına bir kezdir; üçü birlikte alınabilir. Şehirleri çakışmaz.

| | Ege Hattı | Karadeniz Hattı | Anadolu Hattı |
|---|---|---|---|
| `packId` | `ege_hatti_v1` | `karadeniz_hatti_v1` | `anadolu_hatti_v1` |
| `productId` | `ege_hatti_pack` | `karadeniz_hatti_pack` | `anadolu_hatti_pack` |
| Şehirler (bu sırayla) | `tr-45-manisa`, `tr-09-aydin`, `tr-48-mugla`, `tr-10-balikesir`, `tr-43-kutahya` | `tr-28-giresun`, `tr-53-rize`, `tr-52-ordu`, `tr-08-artvin`, `tr-57-sinop`, `tr-67-zonguldak` | `tr-41-kocaeli`, `tr-26-eskisehir`, `tr-33-mersin`, `tr-42-konya`, `tr-27-gaziantep`, `tr-20-denizli`, `tr-25-erzurum`, `tr-38-kayseri`, `tr-55-samsun`, `tr-65-van` |
| LGC | 20.000 (`2000000`) | 25.000 (`2500000`) | 30.000 (`3000000`) |
| Altın | 0 | 20 | 0 |
| Rozet | yok | yok | `anatolian_line` |
| `featured` | hayır | **evet** ("Önerilen") | hayır |

**Altın ürünleri.** Tüketilen ürün (Apple Consumable, Google'da tüketilen one-time); tekrar tekrar alınır, süresi dolmaz.

| `productId` | Altın |
|---|---|
| `altin_kucuk` | 20 |
| `altin_orta` | 50 |
| `altin_buyuk` | 130 |

Kimliklerde miktar yazmaz: mağazada açılan kimlik bir daha değişmez, miktar ise yeni katalog sürümüyle değişebilir.

**Diğer sabitler:** `cityGoldPrice` = **10** (her kilitli şehir). Bir paket, ilk şirketten sonra en çok **3** şirkete geri yüklenir.

## 2. Altın

- Altın'ın v2.0'daki **tek kullanımı şehir açmaktır**. Hızlandırma, süs ve tır özelleştirme yoktur (sonraki sürümler). LGC'ye çevrilmez, LGC ile alınmaz, oyuncular arasında aktarılmaz.
- **Dört kaynağı vardır:** Altın ürünleri, Karadeniz Hattı (20), Kurucu ödülü (50; ECONOMY_CONTRACT "Kurucu ödülü") ve giriş ödülünün 7. günü (5; DAILY_QUESTS_CONTRACT §3.3). Her biri tek sefer ödenir ve Altın defterine yazılır. Beşinci bir kaynak ancak sahip kararıyla eklenir; genel bir "Altın ver" komutu yazılmaz.
- LGC cüzdanından **ayrı cüzdan ve ayrı defter**: `planEconomyMutation` Altın'a, `planGoldMutation` LGC'ye dokunmaz. Tam sayıdır, küsuratı yoktur. Bakiye eksiye düşmez.
- Altın Şirket Puanı vermez, net değere girmez (COMPANY_SCORE_CONTRACT §1.4).

`v2Companies/{companyId}/state/gold` (ilk Altın satırıyla oluşur; yoksa bakiye 0):

```text
schemaVersion: 1, rulesVersion: "store_catalog_v1"
balance: tam sayı ≥ 0
received, takenBack                     bugüne kadar gelen ve iadede geri alınan toplam Altın
openedCities: [{cityId, paidGold}]     Altınla açılan şehirler, açılış sırasıyla, tekrarsız
entries                                 defter kaynağı sayacı
updatedAt
```

Defter `goldLedger/{operationId}` (create-only) ve tek kullanımlık kayıt `goldClaims/{source}`; alanlar LGC defteriyle aynı mantıktadır (`reason, delta, balanceAfter, source, committedAt`). Kaynak adları: Kurucu `founder_v2`, giriş ödülü `login_reward_{dayKey}`, diğer satırlar `gold_{n}` (`n` sayaçtan, hiç tekrarlanmaz).

| reason | delta |
|---|---|
| `gold_purchase` | + Altın ürünü |
| `gold_pack` | + paketin Altın'ı |
| `gold_founder` | + Kurucu ödülü |
| `gold_login` | + giriş ödülünün 7. günü |
| `gold_city_unlock` | − şehir açma |
| `gold_city_return` | + Altınla açılmış şehir pakete geçti (§5c) ya da iade yüzünden kilitlendi (§7) |
| `gold_deduction` | − önceki iadeden kalan Altın borcu |
| `gold_refund` | − iade; iade geri çevrilirse aynı reason ile + |

**Değişmez kural:** bakiye + Altınla açık şehirlere ödenen Altın = gelen Altın − iadede geri alınan Altın (`received − takenBack`). Server bunu her okumada ve her yazmada yeniden hesaplar; tutmazsa `FAILED_PRECONDITION`, hiçbir şey yazılmaz.

Şehir açma komutu ayrı değildir: `unlockCity` isteğe `payWith` alır (CITY_UNLOCK_CONTRACT §6b).

## 3. getMyStore

İstek yalnız `{"protocolVersion":1}`. Önce §7'deki iade kontrolünü yapar (gerekiyorsa yazar), sonra okur. Şirket/ekonomi hazır değilse `{"hasCompany":bool,"economyReady":false}`. Hazırsa:

```json
{"hasCompany":true,"economyReady":true,"rulesVersion":"store_catalog_v1","accountToken":"5f0c…-uuid",
 "headquartersRequired":false,"currency":"LGC","scale":2,"goldBalance":50,"cityGoldPrice":10,"lockedCityCount":71,
 "packs":[
  {"packId":"karadeniz_hatti_v1","productId":"karadeniz_hatti_pack","featured":true,"badgeId":null,"status":"available",
   "cityIds":["tr-28-giresun","…"],
   "offer":{"cities":[{"cityId":"tr-28-giresun","outcome":"open","credit":null,"goldReturn":null},
                      {"cityId":"tr-67-zonguldak","outcome":"credit","credit":"1860000","goldReturn":null},"…"],
            "openCityCount":5,"baseLgc":"2500000","cityCreditLgc":"1860000","deductionLgc":"0","totalLgc":"4360000",
            "gold":20,"goldReturn":0,"deductionGold":0,"totalGold":20}}],
 "goldProducts":[{"productId":"altin_kucuk","gold":20,"deductionGold":0,"totalGold":20,"status":"available"}],
 "refunds":[]}
```

| Paket `status` | Anlamı | Ek alan |
|---|---|---|
| `available` | Alınabilir | `offer` |
| `owned` | Paket etkin | `owned`: `{grantedAt, restored, openedCityIds, creditedCityIds, lgc, gold}` |
| `refunded` | İade edilmiş; yeniden alınabilir | `offer` |

- `headquartersRequired: true` iken hiçbir ürün satılmaz ve `offer` gelmez.
- `offer` satın almadan **önce** gösterilir. `outcome`: `open` = açılacak; `credit` = zaten açık, karşılığı LGC açma fiyatı; `gold_return` = Altınla açılmış, 10 Altın'ı geri gelir (`"goldReturn":10`, §5c). `totalGold` = paketin Altın'ı + geri gelen − borç.
- `deductionLgc` / `deductionGold` = önceki iadeden kalan borcun bu alımda düşülecek kısmı. Toplamlar 0'ın altına inmez. LGC borcu yalnız LGC'den, Altın borcu yalnız Altın'dan düşülür.
- Ödeme anındaki durum geçerlidir: teklif gösterildikten sonra bir şehir açılırsa o şehrin karşılığı verilir.
- Altın ürünü `status`: `available`, ya da satış kapalıysa nedeni: `nothing_to_open` = kilitli şehir kalmadı; `gold_covers_all` = cüzdandaki Altın kalan `lockedCityCount` şehrin hepsine yetiyor. İkisinde de düğme kapanır ve neden yazar. **Bu yalnız satış düğmesini kapatır:** ödemesi yapılmış satın alma (`claimStorePurchase`) bu yüzden asla reddedilmez.
- `refunds`: oyuncuya gösterilecek son iadeler, en çok 5, eskiden yeniye: `{productId, refundedAt, full, takenLgc, owedLgc, takenGold, owedGold, closedCityIds}`. `owed…` = yetmediği için alınamayan, sonraki alımdan düşülecek tutar. Aynı paket yeniden alınınca borcu bitmiş eski satırı kalkar.
- `accountToken`: şirkete ait takma kimlik (UUID biçiminde, server'da şirketten türetilir; e-posta ya da UID taşımaz). İstemci bunu mağazaya ekler (Apple `appAccountToken`, Google `obfuscatedAccountId`). Eşleşme **şart değildir**: yarıda kalan satın alma ve paket geri yükleme başka şirkette tamamlanabilir.
- LGC decimal minor-unit string, Altın JSON tam sayıdır.

## 4. claimStorePurchase

Komut, hız sınırlı, zarf BACKEND-03. Paketler ve Altın ürünleri aynı komuttan geçer. Payload yalnız:

```json
{"store":"apple","evidence":"<mağazanın kanıtı, 1–7000 karakter>"}
```

`evidence` Apple'da imzalı işlem kaydı, Google'da satın alma belirtecidir. Ürün, miktar, tutar, şehir ya da şirket gönderilemez (`INVALID_ARGUMENT`); ürünü ve adedi mağazanın cevabı söyler.

Sıra: kanıt mağazayla doğrulanır (transaction **dışında**, çünkü ağ çağrısıdır) → tek transaction'da satın alma kaydı, şirket kaydı, LGC ve Altın satırları ve receipt yazılır. Hepsi yazılır ya da hiçbiri. Aynı `idempotencyKey` ilk sonucu döndürür.

| Sıra | Koşul | details.code | Callable code |
|---|---|---|---|
| 1 | Şirket/ekonomi hazır değil | `FAILED_PRECONDITION` | failed-precondition |
| 2 | Mağazaya ulaşılamadı | `STORE_UNAVAILABLE` | unavailable |
| 3 | Kanıt sahte, bozuk, başka uygulamaya ait ya da ürün katalogda yok | `STORE_EVIDENCE_INVALID` | invalid-argument |
| 4 | Ödeme henüz onaylanmadı | `STORE_PURCHASE_PENDING` | failed-precondition |
| 5 | Mağaza "iade edildi" diyor | `STORE_PURCHASE_REFUNDED` | failed-precondition |
| 6 | Merkez seçilmemiş | `HEADQUARTERS_REQUIRED` | failed-precondition |
| 7 | Paket: şirkette **başka** bir satın almayla etkin aynı paket var | `STORE_PACK_ALREADY_OWNED` | already-exists |
| 8 | Paket: satın alma 3 kez geri yüklenmiş | `STORE_RESTORE_LIMIT` | resource-exhausted |
| 9 | Altın ürünü: Altın'ı daha önce başka (ya da silinmiş) bir şirkete verilmiş | `STORE_PURCHASE_USED` | already-exists |

Başarı sonucu (paket; Altın ürününde `packId` ve `badgeId` `null`, şehir dizileri boş, `lgc` `"0"`). `lgc` ve `gold` borç düşülmüş tutardır, `goldReturn` pakete geçen şehirlerden dönen Altın'dır, `totalGold` ikisinin toplamıdır (kutlamada görünen sayı):

```json
{"outcome":"granted","productId":"karadeniz_hatti_pack","packId":"karadeniz_hatti_v1","badgeId":null,"grantedAt":"2026-12-25T10:00:00.000Z",
 "openedCityIds":["tr-28-giresun","…"],"creditedCityIds":["tr-67-zonguldak"],"goldReturnedCityIds":[],
 "lgc":"4360000","deductionLgc":"0","balance":"5860000","currency":"LGC","scale":2,
 "gold":20,"deductionGold":0,"goldReturn":0,"totalGold":20,"goldBalance":70,"openCityCount":16}
```

| `outcome` | Ne zaman | LGC ve Altın |
|---|---|---|
| `granted` | Bu satın alma ilk kez işlendi | Katalogdaki tutar + karşılıklar − borç |
| `restored` | Yalnız paket: satın alma daha önce başka şirkete verilmişti | **0**; kapalı şehirler açılır, varsa rozet gelir. Karadeniz'in 20 Altın'ı da gelmez. Oyuncunun kendi Altın'ıyla açtığı paket şehri varsa onun 10 Altın'ı yine döner (§5c) |
| `already_applied` | Bu şirkette zaten işlenmiş | Yeni bir şey yok; ilk işlemin bilgileri döner |

- **Adet:** mağaza bir işlemde birden çok adet bildirirse (Apple `quantity`, Google `quantity`; 1–10) Altın adetle çarpılır. Çoklu adet mağaza ayarında kapalı tutulur; pakette adet 1'den farklıysa kanıt geçersizdir.
- **İstemci mağazaya ne zaman "teslim edildi" der:** bu üç başarıdan sonra ve `STORE_PURCHASE_USED` yanıtında (Altın zaten verilmiştir). Diğer hatalarda demez; satın alma bekler ve mağaza yeniden bildirir. `STORE_PACK_ALREADY_OWNED`'da da demez: Google onaylanmayan ödemeyi 3 gün sonra kendisi iade eder, Apple'da oyuncuya iade yolu gösterilir.
- **Kanıt gelmeden kısmi iade yapılmışsa** iade edilen oran baştan düşülür; satın alma yine işlenir.
- Altın ürünü mağazaya teslim edildi denmeden yeniden alınamaz. Google'da tüketme çağrısını kimin yapacağı (server ya da Unity paketi) 6. adımda gerçek mağazayla belirlenir.

## 5. Yazılanlar

### 5a. Satın alma kaydı: `v2StorePurchases/{purchaseKey}`

`purchaseKey = sha256("{store}:{mağaza numarası}")`. Belge yalnız "yoksa oluştur" ile yazılır; aynı satın almanın iki kez işlenmesini bu engeller.

- **Google'da numara satın alma belirtecidir** (`purchaseToken`), sipariş numarası değil: Google sipariş numarasının her satın almada bulunmadığını ve anahtar olarak kullanılmaması gerektiğini yazar.
- Apple'da Altın için işlem numarası, paket için ilk işlem numarası (`originalTransactionId`; geri yüklemede değişmemesi gerekir). İkisi 6. adımda gerçek kanıtla doğrulanır.

```text
schemaVersion: 1, rulesVersion: "store_catalog_v1", productId
store: "apple" | "google"
environment: "production" | "sandbox" | "fake"     "fake" yalnız yerel emülatörde geçerli (§6)
quantity: 1 … 10                                    pakette 1
refundMilli: 0 … 100000                             iade oranı, yüzdenin binde biri (0 = yok, 50000 = %50, 100000 = tam iade)
lgcMinor, lgcReturnedMinor                          verilen brüt LGC (borç düşülmeden) ve geri alınan kısmı
goldAmount, goldReturned                            verilen brüt Altın ve geri alınan kısmı
restoreCount: 0 … 3
createdAt, refundChangedAt | null, updatedAt       refundChangedAt: oranı değiştiren mağaza cevabının zamanı
```

Kayıtta UID, şirket kimliği, ad, e-posta ve mağaza numarasının kendisi **yoktur**. Hesap silinince kalır; nedeni ve süresi ACCOUNT_CONTRACT "Saklanan veri". Borç ayrı saklanmaz: `floor(verilen × refundMilli / 100000) − geri alınan`. Kayıttakinden eski bir mağaza cevabı oranı değiştiremez.

### 5b. Şirketin kaydı

`v2Companies/{companyId}/state/store`:

```text
schemaVersion: 1, rulesVersion
packs: { packId: {purchaseKey, openedCityIds, grantedAt, closedAt | null} }   en çok 3
purchasedMinor           mağazadan gelip geri alınmamış toplam LGC (Şirket Puanı bunu düşer)
debtKeys: […]            borcu kalmış iadeli satın almalar, eskiden yeniye
refunds: [{purchaseKey, closedCityIds, at}]   gösterilecek son iadeler, en çok 5
entries                  LGC defter kaynağı sayacı
refundCheckedAt, updatedAt
```

`v2Companies/{companyId}/storePurchases/{purchaseKey}`: şirketin satın almaları ve bu satın almanın şirkete verdikleri. `{schemaVersion:1, productId, store, storeRef, granted, creditedCityIds, goldReturnedCityIds, grantMinor, deductionMinor, grantGold, deductionGold, addedAt}`; `storeRef` iade sorusu için gereken mağaza numarası, `granted` LGC ve Altın bu şirkete verildi demektir (geri yüklenen pakette `false`). İkisi de şirketle birlikte silinir.

Bütün belgeler strict şemadır, her okumada yeniden doğrulanır; bozuk belge `FAILED_PRECONDITION`, onarılmaz. İstemci hiçbirini okuyamaz (Rules default-deny).

**Paket ne zaman etkindir:** şirketin paket kaydı açık (`closedAt: null`) **ve** satın alma kaydında `refundMilli < 100000`. Şehirler ve rozet buna bakar. Bu yüzden tam iade bir kez yazılınca paket, geri yüklendiği bütün şirketlerde aynı anda kapanır; o şirketlerin oyuna girmesi beklenmez.

### 5c. Şehirler, LGC ve puan

- Paket şehirleri `state/cities`'e **yazılmaz**; `state/store`'da durur. Altınla açılanlar `state/gold`'dadır. Açık şehir kuralı: CITY_UNLOCK_CONTRACT §6.
- LGC defter satırları (her biri `claims` + `ledger`, XP 0; kaynak `store_{n}…`, `n` sayaçtan, hiç tekrarlanmaz):

| reason | delta |
|---|---|
| `store_pack` | + paketin LGC'si |
| `store_pack_city` | + açık şehirlerin karşılığı, toplam tek satır |
| `store_pack_deduction` | − önceki iadeden kalan LGC borcu |
| `store_pack_refund` | − iadede kasadan alınan; iade geri çevrilirse aynı reason ile + |

- **LGC ve Altın yalnız bir kez:** aynı satın almanın LGC'si ve Altın'ı tek şirkete verilir.
- **Şirket Puanı:** `purchasedMinor` net değerden düşülür; Altın net değere hiç girmez.
- **Zaten açık şehrin karşılığı** o şehrin LGC açma fiyatıdır (CITY_UNLOCK_CONTRACT §3): merkez, ücretsiz komşu ve LGC ile açılmış şehir. **Reklamla yarı fiyata açılmış şehirde (29 Aralık) karşılık ödenen tutardır** (`state/cities.adCities[].paidMinor`, [AD_REWARD_CONTRACT](AD_REWARD_CONTRACT.md) §6); yoksa oyuncu yarısını ödediği şehrin tamamını geri alırdı.
- **Şehir Altınla açılmışsa (Ö3):** şehir pakete geçer (`openedCityIds`), `state/gold.openedCities`'ten çıkar ve ödenen 10 Altın cüzdana döner. LGC verilmez. Gerekçe: yoksa 10 Altın'la açılan 21.700 LGC'lik şehir paketle LGC'ye çevrilirdi; Altın LGC'ye çevrilemez.

## 6. Mağaza bağlantısı ve taklit mağaza

Server mağazayı tek arayüzle görür: `verify(store, evidence)` ve `state(store, numara, ortam)` (ortam satın alma kaydından gelir; Apple'da yalnız o ortamın sunucusuna sorulur); sonuç ürün, adet, ortam, durum (`purchased`, `pending`, `refunded`) ve iade oranıdır.

- Yerel emülatörde **taklit mağaza** bağlanır (`v2FakeStore`; yalnız server ve test betikleri yazar, istemci yazamaz). Kanıt oradaki satın almayla birebir eşleşmezse sahtedir.
- Emülatör dışında taklit mağaza **hiçbir ayarla açılmaz**: bağlantı `STORE_UNAVAILABLE` döndürür, taklit mağazanın kendi kodu çalışmayı reddeder ve `environment: "fake"` taşıyan bir kayıt geçersiz sayılır. Üçü ayrı ayrı test edilir.
- Gerçek bağlantı yazıldı (27 Aralık; `storeApple.ts`, `storeGoogle.ts`, `storeReal.ts`), yalnız canlı derlemede ve sahip o mağazayı açtıysa bağlanır (`build-live --apple-store`, `--google-store`); açılmayan mağaza `STORE_UNAVAILABLE` döndürür. Apple: imza zinciri Apple'ın kök sertifikasına kadar denetlenir, imza 5 dakikadan eskiyse ayrıca App Store Server API "Get Transaction Info" ile sorulur (iadeden önce saklanmış bir kanıt iadeyi geri çeviremez; cevap gelmezse `STORE_UNAVAILABLE`, ürün verilmez, telefon yeniden gönderir). Google: satın alma sorgusu. "Teslim edildi" bilgisini (Google'da onaylama ve tüketme) mağazaya telefondaki kütüphane, sunucu "verdim" dedikten sonra verir. Ayrıntı ve sınanamayanlar: `docs/backend/magaza-dogrulama.md`.
- Apple'ın test ortamındaki satın almalar (`sandbox`) canlıda da kabul edilecek (TestFlight), kayıtta işaretli kalır ve gelir sayılmaz.
- Canlı kanıtın 7000 karakter sınırına sığdığı mağazaların test ortamında gerçek kanıtla ölçülür (sahibin hesapları gerekir). Mağazadaki numara 1–2000 görünür karakterdir (Google'ın belirteci uzundur).

## 7. İade

**Ne zaman öğrenilir.** Mağazadan alımı olan şirket için `getMyStore` ve `claimDeliveryReward` çağrılarında, **24 saatte en çok bir** soru (`refundCheckedAt`); şirketin bütün satın almalarını kapsar. Mağaza bir satın almaya bile cevap vermezse çağrı normal sürer, gelen cevaplar işlenir ve soru bir saat sonra yinelenir (27 Aralık; her çağrıda yeniden sormak, mağaza sustuğunda oyunu yavaşlatırdı). Aynı paketi **başka** bir satın almayla gönderen şirkette etkin paketin durumu 24 saat beklenmeden sorulur; iade edip hemen yeniden alan oyuncu "zaten sende var" yanıtı almaz.

**Anlık bildirim v2.0'da şart değildir** (resmi belgelerden doğrulandı, 25 Aralık; kaynaklar planda):

| | Apple | Google |
|---|---|---|
| Altın iadesi sorulabilir mi | Evet: işlemin kendisi sorulur (Get Transaction Info); iade edilmişse geri alınma tarihi ve oranı döner | Evet: satın alma sorgusu; iade edilen adet `refundableQuantity` ile görülür |
| Kısmi iade | Oran bildirilir | Yalnız biz konsoldan yaparız; yapılmaz |

v2.0'da Altın yalnız şehir açar ve bu geri alınabilir; bir günlük gecikme yeterlidir. Altın geri alınamayan bir şey (hızlandırma) aldığında anlık bildirim gerekir (v2.1). Google'ın uygulama geneli iptal listesi v2.0'da okunmaz (satın alma sorgusu yeterli); banka itirazları için v2.1'de eklenir.

**İade görülünce** (tek transaction):

1. Satın alma kaydının `refundMilli` alanı yazılır. Tam iadede paket bütün şirketlerde kapanır (§5b): şehirler kilitlenir, rozet kalkar.
2. LGC'si bu şirkete verilmişse `min(bakiye, LGC borcu)` geri alınır. Bakiye eksiye düşmez.
3. Altın'ı bu şirkete verilmişse Altın borcu cüzdandan alınır.
4. **Cüzdandaki Altın yetmezse (Ö1):** Altınla **en son açılan** şehir kilitlenir, ona ödenen Altın cüzdana döner ve borca gider; borç bitene kadar bir önceki şehirle sürer. Artan Altın cüzdanda kalır.
5. Hâlâ alınamayan kısım borçtur (`debtKeys`), sonraki satın almada aynı birimden düşülür ve satın almadan önce gösterilir. Ö1 ile v2.0'da Altın borcu kalmaz, çünkü Altın yalnız cüzdanda ya da açık şehirdedir (§2 değişmez kuralı); kural yine de yazılır ve denenir.

LGC'yi ya da Altın'ı almamış (geri yüklenmiş) şirketlerden bir şey alınmaz. Alan şirket o sırada oyunda değilse 2–5 onun ilk çağrısında yapılır.

Kilitlenen şehirde yoldaki teslimatlar ve verilmiş teklifler biter ve ödenir. O şehre yeni iş gelmez, ilk sevkiyat bonusu ödenmez; daha önce ödenmiş bonus oyuncuda kalır ve şehir yeniden açılsa da ikinci kez ödenmez. Oyuncunun kendi LGC'siyle açtığı şehirler hiçbir iadeden etkilenmez.

**Kısmi iade (Ö2; yalnız Apple):** geri alınacak miktar `floor(verilen × oran)`; yuvarlama oyuncunun lehinedir. Pakette şehirler ve rozet kalır, yalnız LGC ve Altın'ın o oranı alınır. Paketi yalnız tam iade kapatır.

**Borç nasıl düşülür:**

- Aynı şirket o birimi veren bir ürün alırsa borç yeni tutardan düşülür ve eski kayıtların "geri alınan" alanına yazılır. Yeni kayıt **brüt** tutarı taşır; o da iade edilirse brüt tutar geri istenir. Böylece al, harca, iade et, yeniden al döngüsü bedava LGC ya da Altın vermez.
- Yeni şirkete geri yüklemede LGC ve Altın hiç verilmediği için düşülecek bir şey yoktur.

**İade geri çevrilirse** (Apple) aynı günlük soru bunu görür: `refundMilli` düşer, fazla alınmış LGC ve Altın geri döner, paket yeniden açılır. İade yüzünden kilitlenmiş Altın şehirleri kendiliğinden açılmaz; dönen Altın'la açılabilir. Bu arada oyuncunun kendi LGC'siyle açtığı bir paket şehri varsa karşılığı LGC olarak eklenir.

Google'da "geri al" seçilmeden yapılan iade bu soruda görünmez; Play Console'dan iade yapılırken "geri al" da seçilmelidir. Kısmi iade yapılmaz.

## 8. Misafir, telefon, hesap silme

| Durum | Paket | Altın |
|---|---|---|
| Misafir alır | Alabilir; istemci ödemeden önce hesap bağlamayı önerir | Aynı; ek satır: **"Altın geri yüklenmez"** |
| Misafir hesabını bağlar | UID ve şirket aynı, yerinde | Yerinde |
| Bağlı oyuncu telefon değiştirir | Şirketiyle gelir | Şirketiyle gelir |
| Yeni şirkette "Satın alımları geri yükle" | `restored` (en çok 3 kez) | Gelmez |
| Hesap silinir | Şirket kaydı silinir, `v2StorePurchases` kaydı kalır | Cüzdan, defter ve Altınla açılan şehirler silinir, **geri gelmez** |

Hesap silme penceresi, hesapta Altın ya da mağaza alımı varsa bunu silmeden önce açıkça yazar. Silme mağazada iade yapmaz.

## 9. İstemci

- Paketler ve Altın Filo → Mağaza'dadır; `featured` paket öne çıkar. Paketteki kilitli şehrin panelinde tek satır olur. Kendiliğinden açılan satış penceresi yoktur.
- Kilitli şehir panelinde iki fiyat **yan yana** görünür: LGC (seviye şartıyla) ve 10 Altın. Oyuncu seçer; Altın'la açma da onay ister. Altın yetmezse düğme Mağaza'ya götürür.
- İstemci hiçbir tutarı hesaplamaz; `offer`, `owned` ve `refunds` aynen gösterilir. Komuttan sonra şehir durumu, LGC, Altın ve mağaza yeniden okunur.
- Bilinmeyen alanlar yok sayılır. İstemcinin adını bilmediği paket ya da ürün gösterilmez; kurala uymayan yanıt okunamadı sayılır ve mağaza kartları gizlenir.
- `getMyCompanyState.packBadge` rozetin, `getMyEconomyState.gold` üst bardaki Altın'ın kaynağıdır.
- Mağaza bekleyen satın almayı yeniden bildirince istemci aynı kanıtı yeniden yollar: COMMAND_CONTRACT "Mağaza satın alması istisnası".

## 10. Açık

Sahipten bekleyen karar yok. Gerçek mağaza doğrulamasının mağazaların test ortamında denenmesi (hesap ve anahtar sahipte). Anlık iade bildirimleri (v2.1). Gizlilik metni, saklama süresi ve Altın'ın iade kuralının yazımı (hukukçu; plan bölüm 10).
