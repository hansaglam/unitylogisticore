# LogistiCore — Game Door Contract (tek kapı)

Durum: 31 Aralık 2026, sahip onayladı ("Evet, çevir"). Neden: canlıda her komut ayrı bir Cloud Functions işleviydi (49 tane). Her işlev kendi sunucusunu, kendi veritabanı bağlantısını ve kendi ilk hazırlığını ilk çağrısında kurduğu için yeni oyuncu bunları sırayla bekliyordu (ilk gerçek deneme: 15,8 + 10,8 + 2,7 + 1,1 sn).

## 1. `game`

Canlıda oyunun **tek** callable'ı `game`'dir. Emülatör de `game`'i dışa aktarır; tek tek callable'lar orada testler ve araçlar için durmaya devam eder. Oyun her iki yerde de yalnız `game`'i çağırır.

İstek tam olarak iki alandır:

```json
{ "call": "acceptContract", "data": { "protocolVersion": 1, "idempotencyKey": "…", "payload": { } } }
```

- `call`: çağrının adı (öteki sözleşmelerdeki callable adı). `data`: o sözleşmenin istediği istek, olduğu gibi.
- Yanıt ve hata, o çağrının kendi sözleşmesindekinin aynısıdır; kapı yanıtı sarmaz, değiştirmez.
- Kapı kural koymaz. Çağrı, tek başına olduğu zamanki kodun aynısından geçer: istek boyu, UID başına okuma ya da komut hızı, kuralların hazır olması, kimlik, komut fişi. UID yalnız doğrulanmış Auth bağlamından gelir.
- Fazla ya da eksik alan, metin olmayan `call`: `INVALID_ARGUMENT`. Bilinmeyen ya da canlıda kapalı ad: `not-found` / `NOT_FOUND` (kapalı bir işlevin eskiden verdiği yanıt).
- Canlıda kapıdan geçen adlar `liveCallables.ts` listesidir (`liveCalls`). Listede olmayan bir ad kapıdan geçmez.
- Finansal komutların **otomatik yeniden denenmemesi** kuralı aynen geçerlidir.

**Bölge (1 Ocak 2027, sahip: "Evet, hazırla").** Canlıda `game` ve `adRewardCallback` `europe-west1`'dedir (Belçika): canlı Firestore `eur3`'tedir (Avrupa) ve veritabanının yeri değişmez; sunucu Amerika'dayken her okuma ve yazma okyanusu geçiyordu. Emülatör `us-central1`'de kalır (adresinin parçası). Sunucu `callables.ts` `LIVE_REGION`, oyun `ClientProtocol.LiveFunctionsRegion` ile aynı adı söyler. Bölge oyunun içine yazılıdır: sonradan değiştirmek bütün oyuncuların oyunu güncellemesini ister.

Kapının dışında tek adres reklam ağının `adRewardCallback`'idir (AD_REWARD_CONTRACT §7); çağıran oyuncu değildir ve yalnız reklam özelliği açık yüklemede vardır.

## 2. `wake`

`{ "call": "wake", "data": { "protocolVersion": 1 } }` → `{ protocolVersion: 1, serverTime, result: { status: "awake" } }`

Sunucuyu uyandırır ve veritabanı bağlantısı kurulup kurallar doğrulanana kadar bekler. Kimlik istemez, oyuncu verisi okumaz ve yazmaz; sunucu başına en çok bir veritabanı okuması yapar. Oyun bunu açılış filmi sırasında bir kez gönderir, yanıtını beklemez ve yinelemez.

## 3. `getMyStart`

Okuma. İstek `{ "protocolVersion": 1 }`. Oyuncunun açılışta sırayla yaptığı dört okuma tek yanıtta:

```json
{ "identity": { }, "company": { }, "fleet": { }, "facility": { } }
```

- `identity`: `ensurePlayerIdentity` sonucu (kayıt yoksa aynı kurallarla oluşur). `company`: `getMyCompanyState` sonucu.
- `fleet` (`getMyFleetState`) ve `facility` (`getMyFacilityState`) yalnız `company.economyReady` iken vardır, yoksa ikisi de `null`'dır.
- Her parça kendi sözleşmesindeki sonuçtur. Parçalardan biri okunamazsa bütün çağrı o hatayla döner.
- UID başına okuma hızı sınırında tek okuma sayılır.

## 4. Kayıt

1 saniyeden uzun süren çağrı sunucu kaydına yazılır: `slow_call`, çağrının adı, süresi (ms), sunucunun ilk çağrısı olup olmadığı. UID, istek içeriği ve belge yolu yazılmaz.

## 5. Uyanık tutma

`always-awake` yükleme özelliği `game` için `minInstances: 1` verir: ilk oyuncu da soğuk başlangıç beklemez, ama aylık ücreti vardır. Kapalıdır; sahibin kararıyla yüklemede `--always-awake` ile açılır.
