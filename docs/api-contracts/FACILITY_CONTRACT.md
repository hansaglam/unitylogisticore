# FACILITY_CONTRACT — v2.0 inşa modu (taslak; v3.1 yerleşimi §0)

8 Aralık 2026 taslak; **Gün 3 (8 Aralık 2026): yalnız yerel emülatörde IMPLEMENTED** (`backend/functions/src/facility.ts`, `facilityModel.ts`, `devFacilityCatalog.ts`). Sapmalar §12'dedir. Hedef ortam yalnız `demo-logisticore-local` emülatörü; **production/deploy/migration BLOCK devam eder**, sign-in ve production işleri beklemededir. Bütün sayılar [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) kaynaklı **UNAPPROVED CANDIDATE**'tir; JSON örnekleri sentetiktir.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "şu yapıyı şu hücreye şu yönle koymak istiyorum" der. Fiyat, süre, seviye kilidi, hücre uygunluğu, bitiş zamanı, etki ve para server'dadır. UID yalnız trusted Auth context'inden gelir. Finansal komutlar (place/cancel) istemcide **asla otomatik yeniden denenmez**; kayıp yanıt aynı idempotencyKey ve aynı payload ile kullanıcı eylemiyle tekrar gönderilir ([COMMAND_CONTRACT](COMMAND_CONTRACT.md)).

## 0. Facility v3.1 yerleşimi — Gün 6 (10 Aralık 2026), GEÇERLİ

Bu bölüm 8 ve 9 Aralık kararlarını ("İnşa modu", "Tesis görseli düzeltmeleri", [yil-sonu-plani.md](../design/yil-sonu-plani.md)) uygular ve **§1–§3, §4 state şeması, §5.1 payload ve §7 DTO'nun v2 tanımlarının yerine geçer**. Aşağıdaki v2 metni geçmiş kayıt olarak durur; çelişkide §0 geçerlidir. Emülatör fixture'ı **`lc_dev_facility_v4`** (katalog schemaVersion 3). Gün 5'in v3 düzeni (`lc_dev_facility_v3`, 30×22 arsa, tek `truck_lane`) ve daha eski `lc_dev_facility_v1/v2` belgeleri yeni strict şemada geçersizdir; yerel emülatör yeniden başlatılıp seed + provision edilir (migration yok, production BLOCK).

### 0.1 Kapsam

- İnşa edilebilen yalnız iki yapı türü vardır: **`extra_ramp`** ve **`cold_room`**.
- **Kaldırılan türler:** `waiting_area`, `storage_section`. Katalogda, state'te, DTO'da, istemci tiplerinde, UI'da ve testlerde yer almazlar; payload'da gelirse `INVALID_ARGUMENT`.
- Tesis **2 sabit rampayla** başlar (inşa edilmez, kaldırılamaz), en fazla **5 rampa**. `extra_ramp` tier 1..3 sıradaki boş rampa yerine gider.
- **Rampa sayısı == bekleme yeri sayısı**, her zaman. Her ek rampa tam 1 bekleme yeri ekler ve binaya dıştan bir **kanat** (`wing`) ekler: bina rampa yüzü boyunca doğuya büyür.
- `cold_room`: tek seferlik yükseltme (tek tier), binaya bitişik ayrı bölüm + soğutma ünitesi.
- Giriş şeridi, çıkış şeridi, rampa önü ve bekleme alanı inşaata kapalıdır; hiçbir şey yerleştirilemez.
- İstemci hücre seçmez: yerler sabittir ve server sıradaki yeri atar (CLIENT SENDS INTENT: "sıradaki ek rampayı / soğuk odayı inşa et").
- Başlangıç şehri **Ankara** (`starterCityId:"ankara"`, 9 Aralık kararı; şehir seçimi v2.2).

### 0.2 Izgara ve ölçü

- **Hücre = 2 m.** Koordinat orijini sol üst `(0,0)`, x sağa (doğu), y aşağı (güney); integer hücre; `rect={x,y,w,h}` `[x, x+w) × [y, y+h)` hücrelerini kaplar. Unity hücre→dünya dönüşümü yalnız sunumdur.
- **Arsa:** `plotId:"starter_46x24"`, `grid:{width:46, height:24}` = 92 m × 48 m. Kenarda 1 hücrelik pay (x=0 / x=45 sütunları, y=0 / y=23 satırları) çit ve kulübe içindir. Kapı x=0 sütunundadır; şeritler oradan başlar.
- **Ana yol** arsanın dışında, batıda (x<0), kapıya bağlanır. Izgaranın parçası değildir, yalnız görseldir ve inşa edilemez.
- **Arsa yalnız sağa/aşağı büyür** kuralı korunur: kapı, bina, sabit rampalar ve bekleme yerleri batı/kuzeyde sabit; gelecekteki genişleme yeni katalog version'ı (daha büyük `grid`, yeni `plotId`, uzayan şeritler) ile gelir, mevcut koordinatlar değişmez.

### 0.3 Sabit geometri (`lc_dev_facility_v4`)

Dikey bantlar (y): `0` çit · `1..8` bina (kanatlar `3..8`) · `9..10` rampalar · `11..18` rampa önü + bekleme alanı (tır bandı) · `19..20` giriş şeridi · `21..22` çıkış şeridi · `23` çit.

| Öğe | Rect (hücre) | Metre | Not |
|---|---|---|---|
| Bina `building` (temel) | `{x:17, y:1, w:12, h:8}` | 24 × 16 m | Sabit depo binası; slot 1–2 bunun üzerinde. Rampa yüzü **güney** (`dockFace:"south"`, y=9 kenarı) |
| Soğuk oda yeri `coldRoomSlot` | `{x:13, y:2, w:4, h:6}` | 8 × 12 m | Binanın **batı** yüzüne bitişik (x=17 kenarı) |
| Kapı `gate` | `{x:0, y:19, w:1, h:4}` | 2 × 8 m | Batı çitinde; y=19..20 giriş, y=21..22 çıkış. Dışarıda ana yola bağlanır |
| Giriş şeridi `entry_lane` (kapalı) | `{x:0, y:19, w:45, h:2}` | 90 × 4 m | Kapıdan doğuya; bekleme yerlerine ve rampa önüne erişim, yanaşma manevrası bu şeritten |
| Çıkış şeridi `exit_lane` (kapalı) | `{x:0, y:21, w:45, h:2}` | 90 × 4 m | Doğudan batıya kapıya; bina/yapıya kapalı |
| Bekleme alanı `waiting_yard` (kapalı) | `{x:2, y:11, w:18, h:8}` | 36 × 16 m | 5 bekleme yeri, kapı ile rampalar arasında |
| Rampa önü `dock_apron` (kapalı) | `{x:20, y:11, w:25, h:8}` | 50 × 16 m | 5 `bay` + bekleme/rampa arası boşluk (x=20..21) + bay 5'in doğusunda dönüş payı (x=40..44) |

Rampa yerleri (`dockSlots`, tam 5 kayıt, `slot` 1..5 sırası = doldurma sırası). Her kayıt dört alan taşır: `ramp` (bina/kanat güney kenarına bitişik kapı + rampa modülü), `bay` (yanaşmış tırın durduğu yer, rampanın hemen güneyi, giriş şeridine açılır), `waiting` (o rampaya karşılık gelen bekleme yeri) ve `wing` (sabit slotlarda `null`; ek slotlarda binayı büyüten kanat):

| slot | wing | ramp | bay | waiting | başlangıç |
|---|---|---|---|---|---|
| 1 | `null` | `{x:22, y:9, w:2, h:2}` | `{x:22, y:11, w:2, h:8}` | `{x:18, y:11, w:2, h:8}` | sabit (`fixed:true`) |
| 2 | `null` | `{x:26, y:9, w:2, h:2}` | `{x:26, y:11, w:2, h:8}` | `{x:14, y:11, w:2, h:8}` | sabit (`fixed:true`) |
| 3 | `{x:29, y:3, w:4, h:6}` | `{x:30, y:9, w:2, h:2}` | `{x:30, y:11, w:2, h:8}` | `{x:10, y:11, w:2, h:8}` | `extra_ramp` tier 1 |
| 4 | `{x:33, y:3, w:4, h:6}` | `{x:34, y:9, w:2, h:2}` | `{x:34, y:11, w:2, h:8}` | `{x:6,  y:11, w:2, h:8}` | `extra_ramp` tier 2 |
| 5 | `{x:37, y:3, w:4, h:6}` | `{x:38, y:9, w:2, h:2}` | `{x:38, y:11, w:2, h:8}` | `{x:2,  y:11, w:2, h:8}` | `extra_ramp` tier 3 |

Aralıklar (hepsi sabit, katalog doğrulamasıyla zorunlu):

- **Rampa genişliği 2 hücre (4 m), rampa adımı (pitch) 4 hücre (8 m):** ardışık iki rampa arasında en az 2 hücre (4 m) boşluk; tır genişliği 2,55 m'den fazla. Bay'ler rampalarla aynı x'te, aralarında da 4 m boşluk.
- **Bekleme yerleri** 2 × 8 hücre, aralarında 2 hücre (4 m) sabit güvenli boşluk; slot 1 rampalara en yakın yer (x=18), slot 5 kapıya en yakın (x=2). Bekleme yeri 1 ile bay 1 arasında da 2 hücre boşluk (x=20..21).
- Bir tır (çekici + dorse) 2 × 8 hücre (4 × 16 m) yer kaplar. Bay'ler ve bekleme yerleri kuzey-güney yönlüdür ve giriş şeridine (y=19) açılır.
- **Kanatlar:** her kanat 4 × 6 hücre (8 × 12 m), güney kenarı binanınkiyle aynı hizada (y=9), doğuya doğru bir öncekine (slot 3 için temel binaya) bitişik. Rampa kanadın güney kenarında, kanadın ortasında (kanat.x+1). Kanat yalnız o slotun rampası inşaatta veya tamamlanmışken görünür (`state != "empty"`); inşaattayken şantiye olarak çizilir.
- Tır yolu (sunum, server doğrulamaz): kapı → giriş şeridi (doğuya) → boş rampa varsa bay'e geri geri yanaşma, yoksa sıradaki bekleme yerine; yükleme bitince bay'den ileri çıkış, giriş şeridini geçip çıkış şeridi (batıya) → kapı. Kamyonlar yalnız kapalı bölgelerin hücrelerini kullanır; hiçbir tır başka tırın ya da yapının içinden geçmez, rampaya aynı anda tek tır yanaşır.

`bay`/`waiting` dikdörtgenleri kapalı bölgelerin içindedir; bina, kanatlar, `ramp` ve `coldRoomSlot` hiçbir kapalı bölgeyle ve birbiriyle çakışmaz (katalog doğrulaması). Arsanın geri kalanı (ör. `x:1..12, y:1..10` batı avlu: güvenlik kulübesi, süs tırlar, palet yığınları; kanatların kuzeyi `x:29..44, y:1..2`; doğu `x:41..44, y:1..10`) süs/dekor ve yürüme alanıdır; v2.0'da orada inşa edilebilir yapı yoktur.

Etkili rampa sayısı `loadingDocks = 2 + claim edilmiş extra_ramp sayısı` (2..5); etkili bekleme yeri `queueSlots == loadingDocks`. Görselde açık rampalar slot 1..loadingDocks, açık bekleme yerleri slot 1..queueSlots'tur. İnşaattaki rampa yeri (state `under_construction`) şantiye (iskele, bariyer, şerit) + ilerleme yüzdesi + kalan süre ile gösterilir ama sayılmaz. Süresi bitmiş ama claim edilmemiş rampa (`status:"completed"`, `xpClaimable:true`) da hâlâ şantiyedir ve sayılmaz (§0.9).

### 0.4 Katalog şeması — `v2FacilityCatalog/{version}`, schemaVersion 3

```text
schemaVersion:3, version, approval:"synthetic_emulator_only"
economyVersion, economyHash, rulesVersion          canonical EconomyConfig pin'i
plotId, grid:{width,height}                         1..64 hücre
cellMeters:2
starterCityId                                       tesisin şehri; provisioning bunu state.facilityCityId'ye kopyalar
building:{x,y,w,h}, dockFace:"south"
gate:{x,y,w,h}                                      arsa kenarında; her hücresi entry_lane veya exit_lane içinde, iki şeridin ikisine de değer
dockSlots:[{slot,wing,ramp,bay,waiting,fixed}]      tam 5; slot 1..5 ardışık; fixed=true olanlar başta (v4: 2 adet)
coldRoomSlot:{x,y,w,h}
closedZones:[{zoneId,x,y,w,h}]                      1..8; zoneId unique ("entry_lane" ve "exit_lane" zorunlu)
maxConstructionQueue:1
cancelRefundBps, adCancelRefund:{refundBps,dailyLimit}   v2 ile aynı (§5.2)
structures:[StructureDef]                           tam 2 kayıt, sıra: extra_ramp, cold_room
```

Geometri doğrulaması: sabit slotta `wing:null` ve rampa temel binanın güney kenarında, bina x aralığında; ek slotta `wing` zorunlu, güney kenarı bina güney kenarıyla aynı, kuzey kenarı bina içinde (`wing.y >= building.y`), batı kenarı bir önceki gövdenin (temel bina veya önceki kanat) doğu kenarına bitişik; rampa kanadın güney kenarında ve kanat x aralığında. Bay rampanın hemen güneyinde, aynı x/w. Ardışık rampalar arasında ≥ 2 hücre; herhangi iki tır yeri (bay/waiting) arasında yatayda ≥ 2 hücre boşluk. Bina, kanatlar, rampalar ve soğuk oda birbiriyle ve kapalı bölgelerle çakışmaz; soğuk oda temel binaya bitişik.

`StructureDef` (strict): `{type, effects:{loadingDocks, queueSlots, coldRoom}, tiers:[{ordinal, requiredLevel, price, durationMs, xp}]}`. Kurallar: `extra_ramp.effects = {loadingDocks:1, queueSlots:1, coldRoom:0}` ve tier sayısı = `5 − fixed rampa sayısı` (= 3); `cold_room.effects = {loadingDocks:0, queueSlots:0, coldRoom:1}` ve tam 1 tier. Fiyat/süre/seviye/xp doğrulaması v2 ile aynı (price ≥ 1, durationMs 1000..604800000, requiredLevel 1..threshold, xp ≤ maxXp). Ek/eksik alan, float, bilinmeyen tür reddedilir; canonical SHA-256 hash state'e pinlenir.

Fiyat ve süreler (fiyatlar UNAPPROVED CANDIDATE ekonomi dengesi açısından; süreler 9 Aralık owner kararı, gerçek zaman, sunucu saatiyle; birim 1 teslimat = 310000 minor, [v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md)):

| type | tier | requiredLevel | price minor (LGC) | durationMs | xp |
|---|---|---|---|---|---|
| extra_ramp | 1 | 3 | 1550000 (15.500, ≈5 teslimat) | 180000 (3 dk) | 30 |
| extra_ramp | 2 | 6 | 3100000 (31.000) | 900000 (15 dk) | 30 |
| extra_ramp | 3 | 9 | 4650000 (46.500) | 2700000 (45 dk) | 30 |
| cold_room | 1 | 4 | 2480000 (24.800, ≈8 teslimat) | 1200000 (20 dk) | 30 |

Katalog hash'i değiştiği için hash pin'leyen kurallar da yeni version alır: personel `lc_dev_staff_v3` ([STAFF_CONTRACT](STAFF_CONTRACT.md)), çevrimdışı `lc_dev_offline_v5` ([OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md)); değerleri değişmez.

### 0.5 State şeması — `v2Companies/{companyId}/facility/state`, schemaVersion 2

```text
schemaVersion:2, companyId, catalogVersion, catalogHash, layoutVersion (= catalogVersion)
facilityCityId                     provisioning anında catalog.starterCityId'den kopya; değişmez
placementSeq, structures:[Structure] (0..4), createdAt, updatedAt
```

`Structure` v2 ile aynıdır ama **`x`, `y`, `rotation` alanları yoktur**: `{structureId, placementSeq, type, ordinal, status, price, durationMs, placedAt, finishAt, [completedAt], xpClaimed, sourceId}`. Yer deterministik türetilir: `extra_ramp` ordinal n → `dockSlots[fixedRamps + n − 1]` (v4: slot 2+n; rect = rampa); `cold_room` → `coldRoomSlot`. İptal edilen rampa listeden çıkar, sonraki yerleştirme aynı yeri alır. State şeması v3'ten değişmedi; yalnız pinlenen katalog yenidir.

### 0.6 placeStructure payload (v3/v4)

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_place_001","payload":{"structureType":"extra_ramp","ordinal":1}}
```

Payload allowlist **tam olarak** `structureType, ordinal`. `x/y/rotation` artık `INVALID_ARGUMENT`. Doğrulama sırası §5.1 ile aynı, 6. adım (hücre) kalkar: yer server'dan gelir ve katalog doğrulaması zaten kapalı bölgelerle çakışmayı dışlar. Result'a `slot` (rampa için 3..5, soğuk oda için `null`) ve `rect` eklenir. `FACILITY_PLACEMENT_INVALID` ve `FACILITY_CELL_OCCUPIED` kodları v3'ten beri üretilmez (tablolarda geriye uyum için kalır). `cancelConstruction` ve `claimStructureCompletion` değişmez.

### 0.7 getMyFacilityState (v4 alanları)

`result` (facilityReady iken) şunları taşır; v2'deki `fixed`, `zones` kaldırıldı, v4'te `gate` ve `dockSlots[].wing` eklendi:

```text
catalogVersion, plotId, grid, cellMeters, facilityCityId
building, dockFace, gate:{x,y,w,h}
dockSlots:[{slot, wing, ramp, bay, waiting, fixed, state}]
       wing: {x,y,w,h} | null; state: "fixed" | "completed" | "under_construction" | "empty"   (türetilmiş, §6 lazy completion)
coldRoomSlot:{x,y,w,h,state}                                          state: "completed" | "under_construction" | "empty"
closedZones:[{zoneId,x,y,w,h}]                                        entry_lane, exit_lane, waiting_yard, dock_apron
structures:[{structureId, structureType, ordinal, slot, x, y, w, h, status, placedAt, finishAt, completedAt, xpClaimable}]
construction, nextBuilds, cancelRefundBps, cancelRefund, speedUp, currency, scale     (v2 ile aynı anlam)
capacity:{loadingDocks, queueSlots, coldRoom}                         loadingDocks 2..5, queueSlots == loadingDocks, coldRoom bool
                                                                      yalnız claim edilmiş yapılar (§0.9)
```

`construction` aktif inşaatta `{structureId, finishAt, remainingMs}`; istemci şantiye yüzdesini `placedAt`/`finishAt` ve sunucu saatinden (zarf `serverTime` ile hizalanmış yerel saat) yalnız görüntü için hesaplar, otorite değildir. `nextBuilds[]`: `{structureType, nextOrdinal, slot, price, durationMs, requiredLevel, locked, limitReached, effects, depotBonus}` (`depotBonus` 24 Aralık eki, aşağıda); `effects` yalnız sıfır olmayan id'leri taşır: `extra_ramp → {loadingDocks:1, queueSlots:1}`, `cold_room → {coldRoom:1}`. Etki id'leri: **`loadingDocks`, `queueSlots`, `coldRoom`**.

**`nextBuilds[].depotBonus` (24 Aralık 2026 owner kararı; salt okunur sunum alanı, yalnız yerel emülatör):** bu yapının depo bonusunu kaçtan kaça çıkardığı. Limit dolmuşsa (`limitReached:true`) `null`, değilse:

```json
"depotBonus":{"standard":{"fromBps":1500,"toBps":1700},"coldChain":{"fromBps":500,"toBps":700}}
```

- `standard` normal yük, `coldChain` soğuk yük içindir. Değerler integer bps (1500 = %15), `0 ≤ fromBps ≤ toBps ≤ 2100`; değişmeyen satırda ikisi eşittir (soğuk odada `standard` gibi).
- Backend, ödemede kullanılan kuralın kendisiyle hesaplar (`warehouse_bonus_v1`, [SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) "Depo bonusu"): `fromBps` şirketin bugüne kadar yerleştirdiği bütün yapılar claim edilmiş sayılarak, `toBps` buna bu yapı da eklenerek. Böylece fark her zaman yalnız bu yapının katkısıdır; süren ya da claim bekleyen bir inşaat varken de doğru kalır.
- Bonusun koşulu değişmez: yalnız çıkış şehri `facilityCityId` olan sözleşmede uygulanır ve teklif üretilirken claim edilmiş yapılarla pinlenir (§0.9). Bu alan hiçbir ödemeyi, state'i veya kataloğu değiştirmez; komutlar onu okumaz.
- İstemci bonusu hesaplamaz: iki değeri gösterir, `fromBps == toBps` satırı gizler. Alan yoksa (eski sunucu) satır hiç görünmez.

### 0.8 Bağlantılar

- **Depo bonusu:** sözleşmenin çıkış şehri `facilityCityId` ise backend teslimat net kârına bonus ekler; rampa sayısı ve `coldRoom` buradan (yalnız claim edilmiş yapılar, §0.9) okunur ([SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) "Depo bonusu" eki). Soğuk yükte de 2'nin üstündeki her rampa +%2 ekler (9 Aralık owner kararı).
- **Personel:** forklift operatörü sınırı 2 + 1 × claim edilmiş ek rampa; depo işçisi 2 + 1 × claim edilmiş ek rampa + 2 × claim edilmiş soğuk oda ([STAFF_CONTRACT](STAFF_CONTRACT.md) §14, `lc_dev_staff_v3`).
- **Çevrimdışı kazanç:** claim edilmiş rampalar ve bekleme yerleri ([OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) §15–§16, `lc_dev_offline_v5`).
- `facilityCityId` katalog sabitidir: v2.0'da herkes **Ankara**'dan başlar (`starterCityId:"ankara"`). Şehir seçimi v2.2'de gelir; o zaman şirket kaydından gelir.

### 0.9 Claim kuralı — yapı claim edilene kadar şantiyedir (10 Aralık 2026 owner kararı), GEÇERLİ

Süresi bitmiş (`now >= finishAt`) ama `claimStructureCompletion` ile **claim edilmemiş** ek rampa veya soğuk oda hâlâ şantiyedir: **sayılmaz ve kullanılmaz**. Etkisi yalnız başarılı `claimStructureCompletion` ile (`xpClaimed=true`) başlar. Bu kural §5.3 ve §6'daki "etki finishAt'te başlar" ifadelerinin yerine geçer.

Yapı sayısından / soğuk oda varlığından türeyen her kural yalnız claim edilmiş yapıları sayar:

| Kural | Girdi | Kaynak |
|---|---|---|
| `getMyFacilityState.capacity` | `loadingDocks = 2 + claim edilmiş extra_ramp`, `queueSlots == loadingDocks`, `coldRoom = claim edilmiş cold_room var` | `facilityCapacity` |
| Depo bonusu (soğuk yük dahil) | teklifte pinlenen `warehouse.loadingDocks`, `warehouse.coldRoom` | [SETTLEMENT_CONTRACT](SETTLEMENT_CONTRACT.md) "Depo bonusu" |
| Personel kadro sınırı | `base + Σ claim edilmiş yapı × perStructure` | [STAFF_CONTRACT](STAFF_CONTRACT.md) §2/§14 |
| Çevrimdışı kazanç oranı | rampa sayısı, bekleme yeri (varış), forklift rampası | [OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) §16 |
| Personel okumaları `totals.rampLoadsPerHour/activeForklifts` | rampa sayısı | STAFF_CONTRACT §8 |
| Şirket Puanı `facilityValue` | claim edilmiş yapıların pinlenmiş fiyatları (zaten claim tabanlıydı) | [COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md) §1.3 |

- `xpClaimed=true` yalnız tamamlanmış yapıda olabilir (strict state doğrulaması), dolayısıyla "claim edilmiş" = "tamamlanmış ve claim edilmiş".
- **Çevrimdışı pencere:** `claimStructureCompletion` oranı değiştiren bir komuttur; aynı transaction'da, yapıyı claim etmeden önce çevrimdışı pencereyi eski (claim öncesi) yapılarla dondurur (`rebaseOffline`: `pendingMinor`/`pendingCreditedMs` güncellenir, `anchorAt = now`). Böylece claim'den önceki süre yeni rampayla geriye dönük kazanç üretmez. Ledger/wallet'a çevrimdışı yazı yapılmaz.
- **DTO:** şekil değişmez. Süresi bitmiş/claim edilmemiş yapı `status:"completed"`, `xpClaimable:true` ile gelir ve `dockSlots[].state`/`coldRoomSlot.state` `"completed"` olur, ama `capacity` onu saymaz. İstemci `xpClaimable:true` yapıyı şantiye + "Tamamla" eylemiyle gösterir; bekleme yeri/rampa olarak açmaz.
- Okumalar (`getMyFacilityState`, `getMyOfflineEarnings`, staff okumaları, teklif üretimi) hiçbir zaman claim etmez; otomatik claim yoktur.

## 1. Kapsam (v2 — §0 ile değişti)

v2.0'da üç inşa edilebilir yapı: **ek rampa**, **bekleme alanı**, **depo bölümü**. Başlangıç tesisi sabit bir depo binası ve bir başlangıç rampası içerir (ücretsiz, inşa edilmez, kaldırılamaz). Yapı taşıma, yıkma, yükseltme (`upgradeStructure`), ikinci inşaat kuyruğu, Altın/reklam hızlandırması **DEFERRED**.

## 2. Server katalog — PROPOSED

`v2FacilityCatalog/{version}` immutable, strict schema1:

```text
schemaVersion:1, version, approval:"synthetic_emulator_only"
economyVersion, economyHash, rulesVersion            canonical EconomyConfig pin'i
plotId                                                başlangıç arsası kimliği, ör. "starter_12x12" (genişleme uzatma noktası, §3)
grid:{width,height}                                   arsa boyutu, 1..32 hücre
fixed:[{fixedId,type,x,y,w,h}]                        starter_building, starter_ramp; 1..8
zones:{dock:[rect], yard:[rect], storage:[rect]}      rect={x,y,w,h}; tür başına 1..8
maxConstructionQueue:1
cancelRefundBps                                       0..10000 (reklamsız iptal iadesi)
adCancelRefund:{refundBps, dailyLimit}                refundBps cancelRefundBps..10000; dailyLimit 0..100 (server UTC günü)
structures:[StructureDef]                             tam 3 kayıt, unique type
```

`StructureDef`:

```text
type            "extra_ramp" | "waiting_area" | "storage_section"
zone            "dock" | "yard" | "storage"
footprint       {w,h} 1..8 hücre (rotation 0 iken)
allowedRotations  alt küme [0,90,180,270]
effects         {loadingDocks, rampLoadsPerHour, queueSlots, arrivalPerHour, storageUnits, feePerLoadBonus}
                tümü nonnegative safe integer; feePerLoadBonus minor unit
tiers           1..8 kayıt, ordinal 1..n ardışık:
                {ordinal, requiredLevel, price, durationMs, xp}
```

Doğrulama: price positive safe integer ≤ economy.maxBalance (ücretsiz yapı yok); durationMs 1000..604800000 (teknik guard, oyun süresi kararı değildir); requiredLevel 1..threshold sayısı; xp ≤ maxXp; maxCount = tiers uzunluğu. Fixed ve zone rect'leri grid içinde, fixed'ler birbiriyle çakışmaz. Ek alan, eksik alan, float, string sayı, unsafe integer, bilinmeyen tür/zone/rotation reddedilir. Canonical JSON SHA-256 hash facility state'e pinlenir; aynı version içeriği değişirse fail-closed. Active pointer, publisher callable veya kaynak kodunda fiyat default'u yoktur.

Sentetik katalog (owner kararı, Gün 3 düzeltmesi; değerler hâlâ UNAPPROVED CANDIDATE ekonomi dengesi açısından).

**Fiyat birimi: 1 teslimat = erken oyun R1 rotasının tipik net kazancı = 3100 LGC = 310000 minor** ([v2-ekonomi-tablosu.md](../design/v2-ekonomi-tablosu.md) §2: gross 4500 − gider 1400). Fiyatlar bu birimin tam katlarıdır. Tier 1 fiyat/süreleri owner kararıdır; tier 2–3 adaydır (fiyat ve süre tier numarasıyla doğrusal: tier n = n × tier 1).

| type | zone | footprint | rotations | effects | tiers (ordinal: seviye / fiyat minor / süre ms / xp) |
|---|---|---|---|---|---|
| extra_ramp | dock | 3×2 | 0,180 | loadingDocks 1, rampLoadsPerHour 6 | 1: L3/1550000 (≈5 teslimat)/600000 (10 dk)/30 · 2: L6/3100000/1200000/30 · 3: L9/4650000/1800000/30 |
| waiting_area | yard | 4×3 | 0,90,180,270 | queueSlots 2, arrivalPerHour 3 | 1: L1/930000 (≈3)/300000 (5 dk)/30 · 2: L5/1860000/600000/30 · 3: L8/2790000/900000/30 |
| storage_section | storage | 4×4 | 0,90,180,270 | storageUnits 50, feePerLoadBonus 10000 | 1: L4/2480000 (≈8)/1800000 (30 dk)/30 · 2: L7/4960000/3600000/30 |

Depo bölümü başlangıç arsasında yalnız 2 yere sığar (§3); bu yüzden 2 tier'dır. Üçüncü yer arsa genişlemesiyle gelir.

İptal iadesi: reklamsız `cancelRefundBps = 5000` (%50). Ödüllü reklam doğrulanmışsa `adCancelRefund.refundBps = 10000` (%100), şirket başına günde `dailyLimit = 3` (server UTC günü). Ayrıntı §5.2.

## 3. Izgara modeli — PROPOSED

- Başlangıç arsası **12×12** hücre (`plotId:"starter_12x12"`). Koordinat orijini sol üst `(0,0)`, x sağa, y aşağı; integer hücre. Unity hücre→dünya dönüşümü yalnız sunumdur.
- Fixed: `starter_building {x:0,y:4,w:5,h:4}`, `starter_ramp {x:5,y:5,w:3,h:2}` (binanın doğu yüzüne bitişik).
- Zones: `dock [{x:5,y:0,w:3,h:12}]` (binaya bitişik 3 hücrelik şerit; sabit rampa dışında 4 adet 3×2 rampa yeri: y=0, 2 ve y=7, 9), `yard [{x:8,y:0,w:4,h:12}]` (4 adet 4×3 bekleme alanı), `storage [{x:0,y:0,w:5,h:4},{x:0,y:8,w:5,h:4}]` (her birinde bir 4×4 depo bölümü). Hepsi 12×12 içinde, fixed'ler çakışmaz; testler tüm tier'ların aynı anda yerleşebildiğini doğrular.
- **Genişleme uzatma noktası (DEFERRED, özellik yok):** arsa yalnız sağa/aşağı büyür, orijin ve mevcut koordinatlar değişmez; böylece yerleşmiş yapılar genişlemeden sonra da geçerlidir. Genişleme yeni katalog version'ı (daha büyük `grid`, yeni `plotId`, ek zone rect'leri) ve state'e `plotId` + server doğrulamalı `expandPlot` komutu (schemaVersion artışı, migration) gerektirir. v2.0'da `grid` = başlangıç arsasıdır.
- Rotation 0/90/180/270. 90 ve 270'te footprint `{w:h, h:w}` olur; anchor `(x,y)` daima dönmüş dikdörtgenin sol üst hücresidir. Kapladığı hücreler `[x, x+w') × [y, y+h')`.
- Uygunluk: dönmüş dikdörtgen tamamen grid içinde **ve** tamamen yapının zone rect'lerinden birinin içinde olmalı; fixed veya mevcut (inşaatta olanlar dahil) hiçbir yapıyla tek hücre bile çakışmamalı. Occupancy ayrı saklanmaz; yapı listesinden deterministik türetilir (en çok 2 fixed + 9 yapı; O(n) dikdörtgen kesişimi).

## 4. Canonical Firestore — PROPOSED

Tek belge, şirket başına: `v2Companies/{companyId}/facility/state`

```text
schemaVersion:1, companyId
catalogVersion, catalogHash
layoutVersion                        starter layout kimliği
placementSeq                         monotonic safe integer; her yerleştirmede +1, asla azalmaz
structures:[Structure]               0..16
createdAt, updatedAt                 server timestamp
```

`Structure` (strict):

```text
structureId      SHA-256 {domain:"facility_v1", companyId, type, ordinal, placementSeq}
type, ordinal, x, y, rotation
status           "under_construction" | "completed"   (kalıcı durum; etkili durum §6'ya göre türetilir)
price            pinlenmiş tier fiyatı (minor)
durationMs       pinlenmiş tier süresi
placedAt         trusted server Timestamp
finishAt         placedAt + durationMs (trusted), yıl 9999 sınırı ve safe arithmetic
completedAt      yalnız status=completed iken; daima == finishAt (materialize zamanı değildir)
xpClaimed        boolean
sourceId         "facility_build_" + structureId
```

Tek belge seçimi: bounded liste (≤16), overlap ve kuyruk kontrolü tek point read ile atomik, query yok; contention yalnız aynı şirketin kendi komutları arasındadır. Global sayaç/lock yoktur. Rules default-deny; istemci doğrudan okuyamaz/yazamaz.

Başlangıç: internal `provisionStarterFacility` (public değil, payload `{}`; [FLEET_CONTRACT](FLEET_CONTRACT.md) starter provisioning modeli) state'i `structures:[]`, `placementSeq:0` ile create eder; marker `v2Companies/{companyId}/provisioning/starterFacility`. Fixed yapılar katalogdan gelir, state'e kopyalanmaz. Onboarding orkestrasyonu yokken gerçek aktivasyon kapalıdır.

## 5. Komutlar — PROPOSED

Tümü LOCAL authenticated callable, `us-central1`, maxInstances 1, BACKEND-03 `executeCommand` receipt'li. Zarf `{protocolVersion:1, idempotencyKey, payload}`.

### 5.1 placeStructure

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_place_001","payload":{"structureType":"extra_ramp","ordinal":1,"x":6,"y":3,"rotation":0}}
```

Payload allowlist **tam olarak** `structureType, ordinal, x, y, rotation`. `ordinal` istemcinin gördüğü "sıradaki" yapıdır; server'ın hesapladığıyla eşleşmezse `FACILITY_STALE` (eski ekrandan çift satın almayı önler). price/duration/finishAt/level/companyId/UID/structureId/zone gibi ek alanlar `INVALID_ARGUMENT`. x,y,ordinal safe integer; rotation 0|90|180|270.

Doğrulama sırası (bütün okumalar ilk yazıdan önce, tek transaction):

1. Envelope/protocol/key/payload allowlist (`INVALID_ARGUMENT`, `UNSUPPORTED_PROTOCOL`).
2. Receipt read; aynı key + aynı intent → tarihsel replay, farklı intent → `IDEMPOTENCY_CONFLICT`.
3. **Owner:** trusted UID → `readFoundation` canonical company, owner, identity, economy ready, legacy/migration (`MIGRATION_REQUIRED`, `COMPANY_STATE_INVALID`).
4. **Katalog/hash pin:** facility state var (`FACILITY_NOT_READY`), strict schema; `v2FacilityCatalog/{state.catalogVersion}` okunur, hash == `state.catalogHash`, economyVersion/hash == canonical config. Drift → `FAILED_PRECONDITION`, yeniden fiyatlama yok.
5. **Katalog kuralları:** tür katalogda; `ordinal == count(type)+1` yoksa `FACILITY_STALE`; ordinal > maxCount → `FACILITY_LIMIT_REACHED`; `tier.requiredLevel > progression.level` → `FACILITY_LOCKED`.
6. **Hücre:** rotation türün allowedRotations'ında, dikdörtgen grid ve zone içinde (`FACILITY_PLACEMENT_INVALID`); fixed/mevcut yapıyla çakışma yok (`FACILITY_CELL_OCCUPIED`).
7. **Tek inşaat kuyruğu:** trusted now ile, `status=under_construction && now < finishAt` olan yapı varsa `FACILITY_QUEUE_BUSY`. `now >= finishAt` olanlar bu yazıda `completed` olarak materialize edilir (§6).
8. **Para:** `planEconomyMutation` hazırlığı: signed delta `-price`, XP 0, reason `facility_construction`, source `facility_build_{structureId}`; claim ve ledger yokluğu, bakiye yeterliliği (`INSUFFICIENT_FUNDS`, kısmi yazı yok).
9. Trusted clock son okumadan sonra: `placedAt=now`, `finishAt=now+durationMs`.
10. Tek write phase: facility state (yeni yapı, `placementSeq+1`, materialize'lar, updatedAt) + finance/progression/ledger/claim + receipt. Nested transaction, write sonrası read, dış side effect yok.

Result:
```json
{"protocolVersion":1,"serverTime":"2026-12-09T10:00:00.000Z","result":{"structureId":"<sha256>","structureType":"extra_ramp","ordinal":1,"status":"under_construction","placedAt":"2026-12-09T10:00:00.000Z","finishAt":"2026-12-09T10:01:30.000Z","price":"1500000","currency":"LGC","scale":2,"balance":"2810000","operationId":"<sha256>"}}
```
Para alanları decimal minor-unit string. Replay özgün result ve committed serverTime'ı döndürür; balance tarihseldir, güncel state tekrar okunmalıdır.

### 5.2 cancelConstruction

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_cancel_001","payload":{"structureId":"<sha256>"}}
```

Payload **tam olarak** `{structureId}` veya `{structureId, adRewardId}`. `adRewardId` 1..128 karakter `[A-Za-z0-9_-]`; istemcinin "reklam izledim" beyanı tek başına hiçbir şey kazandırmaz (aşağıya bakın). Koşul: yapı `under_construction` ve trusted `now < finishAt` (aksi `CONSTRUCTION_NOT_ACTIVE`). Yapı listeden çıkarılır; `placementSeq` geri alınmaz, böylece aynı ordinal yeniden yerleştirilirse yeni structureId/source üretir ve kalıcı claim çakışmaz. İade `floor(price * cancelRefundBps / 10000)`, BigInt; `planEconomyMutation` signed `+refund`, reason `facility_construction_refund`, source `facility_cancel_{structureId}`; aynı yapı için ikinci iade claim ile engellenir. İade 0 ise yine zero-delta ledger kanıtı yazılır. Wallet maxBalance taşarsa tüm işlem reddedilir. Result `{structureId,status:"cancelled",refund,refundBps,adRefund,adRefundsRemainingToday,currency,scale,balance,operationId}`.

**Reklamlı %100 iade yolu** (`adRewardId` varsa):

1. Yapı aktif inşaat olmalı (yukarıdaki koşul).
2. Günlük sayaç `v2Companies/{companyId}/facility/adCancelRefunds` (strict: `schemaVersion:1, companyId, day:"YYYY-MM-DD", count, updatedAt`) trusted now'un **server UTC günü** ile okunur; farklı gün → count 0 sayılır. `count >= adCancelRefund.dailyLimit` → `AD_REFUND_LIMIT_REACHED` (reklam tüketilmez).
3. `AdRewardVerifier.prepare({adRewardId, placement:"facility_cancel_refund", subjectId:structureId, companyId, nowMs})` aynı transaction'da okur ve doğrular; yalnız reklam ağının server-side verification (SSV) callback'iyle **server'ın yazdığı** tek kullanımlık ödül kaydı kabul edilir. Doğrulayıcı yazma aşamasında kaydı tüketir.
4. **Gün 7–8'e kadar doğrulayıcı daima `AD_VERIFICATION_UNAVAILABLE` ile reddeder.** Ret tüm iptali reddeder; %50'ye sessiz düşüş yoktur. Oyuncu reklamsız iptali ayrı bir kullanıcı eylemi olarak (yeni idempotencyKey, `adRewardId`'siz payload) gönderir; istemci otomatik yeniden denemez.
5. Başarıda iade `floor(price * adCancelRefund.refundBps / 10000)`, reason `facility_construction_refund_ad`, aynı source `facility_cancel_{structureId}` (yapı başına tek iade); sayaç `count+1` yazılır.

### 5.3 claimStructureCompletion (XP anı)

```json
{"protocolVersion":1,"idempotencyKey":"synthetic_complete_001","payload":{"structureId":"<sha256>"}}
```

Koşul `now >= finishAt` (`CONSTRUCTION_NOT_FINISHED`), `xpClaimed=false`. Materialize + `xpClaimed=true` + `planEconomyMutation` delta 0, `xpDelta=tier.xp`, reason `facility_completion`, source `facility_complete_{structureId}`. ~~Claim, yapının **etkisini** başlatmak için gerekmez (etki finishAt'te başlar); yalnız XP ve "inşaat bitti" ödül ekranı içindir.~~ **10 Aralık'tan beri geçersiz (§0.9):** claim yapının etkisini başlatır; claim öncesi çevrimdışı pencere aynı transaction'da eski yapılarla dondurulur. Result `{structureId,status:"completed",completedAt,xp,level,operationId,companyScore}`.

## 6. Lazy completion — PROPOSED

Scheduler, cron, Pub/Sub, Cloud Tasks veya timer yoktur ([DELIVERY_CONTRACT](DELIVERY_CONTRACT.md) modeli).

- **Etkili durum** her okumada ve komutta türetilir: `status=completed` **veya** `now >= finishAt` ise completed.
- Kalıcı `status` geçişi, o şirketin bir sonraki facility yazı komutunda (place/cancel/claimStructureCompletion veya OFFLINE_EARNINGS claim'i) yapılır; `completedAt` daima `finishAt`'e eşittir, materialize anına değil. Bu yüzden materialize gecikmesi etkileri, çevrimdışı kazanç hesabını veya kuyruğu değiştirmez.
- Read callable hiçbir zaman yazmaz; sadece türetir.
- ~~Etkiler (yükleme kapasitesi, kuyruk, depolama, hizmet ücreti) `finishAt`'ten itibaren geçerlidir; [OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) pencereyi `finishAt` sınırlarında parçalara böler.~~ **§0.9 ile değişti:** lazy completion yalnız `status`/`completedAt`'i türetir; etkiler claim ile başlar.

## 7. getMyFacilityState — PROPOSED

Request tam olarak `{"protocolVersion":1}`; UID/company/catalog alanı reddedilir. Read-only transaction; create/repair/materialize/receipt yok.

```json
{"protocolVersion":1,"serverTime":"2026-12-09T10:00:45.000Z","result":{
 "hasCompany":true,"economyReady":true,"facilityReady":true,"catalogVersion":"synthetic_fixture",
 "plotId":"starter_12x12","grid":{"width":12,"height":12},
 "fixed":[{"fixedId":"starter_building","type":"building","x":0,"y":4,"w":5,"h":4},{"fixedId":"starter_ramp","type":"ramp","x":5,"y":5,"w":3,"h":2}],
 "zones":{"dock":[{"x":5,"y":0,"w":3,"h":12}],"yard":[{"x":8,"y":0,"w":4,"h":12}],"storage":[{"x":0,"y":0,"w":5,"h":4},{"x":0,"y":8,"w":5,"h":4}]},
 "structures":[{"structureId":"<sha256>","structureType":"extra_ramp","ordinal":1,"x":5,"y":0,"rotation":0,"w":3,"h":2,"status":"under_construction","placedAt":"2026-12-09T10:00:00.000Z","finishAt":"2026-12-09T10:10:00.000Z","completedAt":null,"xpClaimable":false}],
 "construction":{"structureId":"<sha256>","finishAt":"2026-12-09T10:10:00.000Z","remainingMs":555000},
 "capacity":{"loadingDocks":1,"queueSlots":0,"storageUnits":0},
 "nextBuilds":[{"structureType":"extra_ramp","nextOrdinal":2,"price":"3100000","durationMs":1200000,"requiredLevel":6,"w":3,"h":2,"allowedRotations":[0,180],"locked":true,"limitReached":false,"effects":{"loadingDocks":1,"rampLoadsPerHour":6}}],
 "cancelRefund":{"refundBps":5000,"ad":{"refundBps":10000,"dailyLimit":3,"usedToday":0,"remainingToday":3,"verification":"unavailable"}},
 "speedUp":{"altin":"deferred","rewardedAd":"deferred"},
 "currency":"LGC","scale":2}}
```

`status` türetilmiş etkili durumdur; `capacity` yalnız etkili completed yapıları sayar (fixed rampa dahil `loadingDocks`). `nextBuilds` her tür için bir satır; `locked/limitReached` sunum ipucudur, mutation yeniden doğrular. Şirketsiz `hasCompany:false`; facility provision edilmemiş `facilityReady:false` ve boş alanlar. Bozuk state satırı gizlemez, request'i reddeder. Unity önizleme (yeşil/kırmızı hayalet) için bu geometriyi kullanabilir, fakat istemci uygunluk sonucu otorite değildir.

## 8. Hata kodları — PROPOSED

| details.code | Callable code | messageKey |
|---|---|---|
| FACILITY_NOT_READY | failed-precondition | errors.facility_not_ready |
| FACILITY_LOCKED | failed-precondition | errors.facility_locked |
| FACILITY_LIMIT_REACHED | resource-exhausted | errors.facility_limit_reached |
| FACILITY_PLACEMENT_INVALID | failed-precondition | errors.facility_placement_invalid |
| FACILITY_CELL_OCCUPIED | failed-precondition | errors.facility_cell_occupied |
| FACILITY_QUEUE_BUSY | failed-precondition | errors.facility_queue_busy |
| FACILITY_STALE | failed-precondition | errors.facility_stale |
| CONSTRUCTION_NOT_ACTIVE | failed-precondition | errors.construction_not_active |
| CONSTRUCTION_NOT_FINISHED | failed-precondition | errors.construction_not_finished |
| AD_VERIFICATION_UNAVAILABLE | failed-precondition | errors.ad_verification_unavailable |
| AD_REFUND_LIMIT_REACHED | resource-exhausted | errors.ad_refund_limit_reached |

Mevcutlar korunur: INSUFFICIENT_FUNDS, UNAUTHENTICATED, INVALID_ARGUMENT, UNSUPPORTED_PROTOCOL, IDEMPOTENCY_CONFLICT, MIGRATION_REQUIRED, COMPANY_STATE_INVALID, FAILED_PRECONDITION, RETRY_LATER, INTERNAL. Config/hash/claim/bounds hataları generic FAILED_PRECONDITION. Details sabit `{code,messageKey}`; path/stack/private state yok. Unity EN/TR/DE anahtarları üç tabloya eklenir. Conflict/invalid/stale/busy hatalarında otomatik retry yok.

## 9. Maliyet tahmini — PROPOSED

SDK logical point read sayıları; fiyat garantisi değildir, retry/index ek olabilir.

| İşlem | Transaction read | Write | Not |
|---|---|---|---|
| placeStructure | ~13 (receipt 1, foundation 8, facility state 1, facility catalog 1, claim+ledger 2) | 6 (facility, finance, progression, ledger, claim, receipt) | commit sonrası +1 receipt read |
| cancelConstruction | ~13 | 6 | aynı |
| claimStructureCompletion | ~18 (+ offline state, offline rules, staff catalog, staff roster; §0.9) | 7 (+ offline state rebase) | delta 0, XP |
| Replay | ~9–11 | 0 | current foundation + receipt (+state integrity) |
| getMyFacilityState | foundation 7/8 + state 1 + catalog 1 ≈ 10 | 0 | query yok |

Liste taraması, scheduler, global lock/counter, yeni dependency yoktur.

## 10. Hızlandırma kancası — DEFERRED

(25 Aralık: Altın v2.0'da var ama yalnız şehir açar; hızlandırma v2.0'da **yok**.) Gelecekte `speedUpConstruction` komutu: payload `{structureId, method}`; `method` `"altin"` veya `"rewarded_ad"`.

- Invariant: yeni `finishAt' = max(now, finishAt − reductionMs)`; **finishAt asla trusted now'dan geriye çekilmez**, böylece geçmiş çevrimdışı pencereler ve settle edilmiş hesaplar değişmez.
- `rewarded_ad`: reductionMs aday 1800000 (30 dk), günde 5. Yalnız reklam ağının server-side verification (SSV) callback'iyle server'ın yazdığı tek kullanımlık reklam ödül kaydı tüketilerek; istemcinin "izledim" beyanı kabul edilmez. Günlük sayaç server UTC gününe bağlı.
- `altin`: ayrı Altın cüzdanı ve ledger'ından server fiyatıyla debit ([altin-para-birimi-notu.md](../design/altin-para-birimi-notu.md)); LGC wallet'a dokunmaz.
- Structure şemasına ileride `speedUps:[{method,reductionMs,at,sourceId}]` (bounded) eklenir; bu schemaVersion artışı ve migration gerektirir. v2.0 şeması bu alanı içermez.
- Premium ikinci inşaat kuyruğu: `maxConstructionQueue` katalog alanı 2'ye çıkar, entitlement server'da doğrulanır — DEFERRED.

## 11. Durum özeti

IMPLEMENTED (yalnız yerel emülatör, Gün 3): katalog doğrulaması, ızgara, state şeması, provisioning, place/cancel/claimStructureCompletion, lazy completion, getMyFacilityState, hata kodları; sapmalar §12. Owner incelemesi bekleniyor. DEFERRED: upgrade/taşıma/yıkma, hızlandırma, ikinci kuyruk, gerçek katalog yayımı. UNKNOWN: nihai grid boyutu, zone yerleşimi, fiyat/süre/etki değerleri, iptal iade oranı. **Production/deploy BLOCK devam eder.**

## 12. Uygulama notu ve sapmalar — Gün 3

Kod: `facilityModel.ts` (saf katalog/ızgara/state/yerleştirme kuralları), `facility.ts` (callable'lar, okuma), `devFacilityCatalog.ts` (emülatör fixture'ı). Callable'lar (LOCAL, `us-central1`, maxInstances 1): `provisionCompanyStarterFacility`, `placeStructure`, `cancelConstruction`, `claimStructureCompletion`, `getMyFacilityState`. Rules/index değişmedi (default-deny yeterli, query yok).

Sözleşmeden sapmalar (owner onayı gerekir):

1. **`Structure.placementSeq`** alanı eklendi. structureId `{domain,companyId,type,ordinal,placementSeq}` hash'i olduğundan, okumada kimliği yeniden kanıtlamak için yerleştirme anındaki seq saklanır. Strict şema bu alanı zorunlu tutar.
2. **`layoutVersion`** = katalog version'ı (ayrı layout kimliği yok; fixed/zone katalogdadır).
3. **Provisioning callable'ı**: §4'teki internal `provisionStarterFacility`, `provisionCompanyStarterFleet` modeliyle LOCAL callable `provisionCompanyStarterFacility` olarak açıldı (payload `{}`; seçiciler server sabiti `lc_dev_facility_v2` / `lc_dev_offline_v3` (Gün 4: staff pin'li kurallar, [STAFF_CONTRACT](STAFF_CONTRACT.md); Gün 3'te `lc_dev_offline_v2`, düzeltmeden önce v1). Aynı transaction'da facility state + `state/offlineEarnings` + marker `provisioning/starterFacility` `{schemaVersion,companyId,catalogVersion,catalogHash,rulesVersion,rulesHash,committedAt}` yazılır. Economy hazır değilse FAILED_PRECONDITION; ikinci paket FAILED_PRECONDITION.
4. **Hata eşlemeleri**: economy hazır değil veya facility yok → `FACILITY_NOT_READY`. `count == maxCount` iken her ordinal `FACILITY_LIMIT_REACHED` (STALE'den önce). `cancelConstruction` bilinmeyen/tamamlanmış structureId → `CONSTRUCTION_NOT_ACTIVE`. `claimStructureCompletion` bilinmeyen structureId veya ikinci claim → generic `FAILED_PRECONDITION`. maxXp taşması → FAILED_PRECONDITION.
5. **Katalog sınırları** (sözleşmede yoktu): toplam tier sayısı ≤ 16 (= state structures üst sınırı); effect değerleri ≤ 1000000 (feePerLoadBonus ≤ maxBalance); allowedRotations unique ve sıralı saklanır.
6. **getMyFacilityState ek alanları**: `nextBuilds[].zone`, `cancelRefundBps`; limit dolmuş satırda `nextOrdinal/price/durationMs/requiredLevel` null; `effects` yalnız sıfır olmayan anahtarları içerir ve `feePerLoadBonus` decimal string'dir; `construction` aktif inşaat yoksa null. Economy hazır değilse `{hasCompany, economyReady:false, facilityReady:false}`.
7. **Fiyat fixture'ı kaynak kodda**: `devFacilityCatalogDocument(economy)` yalnız emülatör seed'i ve testler içindir (`devFleetCatalog.ts` modeli); callable'lar yalnız Firestore'daki doğrulanmış katalog belgesini okur, runtime default'u yoktur. Gün 4: emülatöre seed eden guard'lı araç `backend/scripts/seed-emulator.mjs` eklendi (yalnız `demo-logisticore-local` + `FIRESTORE_EMULATOR_HOST`).
8. Testler: `tests/facility.unit.test.mjs` (saf kurallar), `tests/facilityFlow.unit.test.mjs` (bellek içi Firestore sahtesiyle uçtan uca komut akışları: provisioning, place/replay/conflict/busy/stale/occupied, lazy completion, claim XP, cancel/refund, lock/fon/allowlist). Java bu makinede yok; emülatör integration testi yazılmadı/koşulmadı.

## 13. Gün 3 düzeltmesi — owner kararları (8 Aralık 2026)

- Başlangıç arsası 12×12, `plotId` katalog alanı ve genişleme uzatma noktası (§3). Yapı ölçüleri ve fiyatları §2 (birim: 1 teslimat = R1 net 3100 LGC).
- İptal iadesi %50; doğrulanmış ödüllü reklamla %100, günde 3 (§5.2). Doğrulama arayüzü (`AdRewardVerifier`, `facility.ts`) şimdilik daima `AD_VERIFICATION_UNAVAILABLE` döner; gerçek SSV doğrulaması Gün 7–8.
- getMyFacilityState ek alanları: `plotId`, `cancelRefund{refundBps, ad{refundBps, dailyLimit, usedToday, remainingToday, verification}}` (`verification:"unavailable"` doğrulayıcı hazır olana kadar). `cancelRefundBps` geriye uyum için korunur.
- Katalog şeması: `plotId` ve `adCancelRefund` alanları eklendi (schemaVersion 1 korunur; emülatör fixture'ı yeni version `lc_dev_facility_v2`). Eski `lc_dev_facility_v1` belgeleri yeni strict şemada geçersizdir; emülatörde yeniden seed + provision gerekir (yalnız yerel; migration yok). Offline kuralları facility hash'ini pinlediği için fixture `lc_dev_offline_v2` oldu.

## 14. Gün 4 — personel etkisi

Yapılar personel kadro sınırlarını belirler ([STAFF_CONTRACT](STAFF_CONTRACT.md) §2/§5): claim edilmiş (§0.9) her **ek rampa** forklift operatörü sınırını +1, her **depo bölümü** depo işçisi sınırını +2 artırır (sentetik katalog); inşaattaki yapı saymaz. Personel komutları tesis belgesine yazmaz ve `getMyFacilityState` şekli değişmez. Tesis üretim oranları yalnız çevrimdışı tahakkuk formülünde birleşir ([OFFLINE_EARNINGS_CONTRACT](OFFLINE_EARNINGS_CONTRACT.md) §14).

## Gün 6 eki — Şirket Puanı (10 Aralık)

`claimStructureCompletion` aynı transaction'da Şirket Puanı varlık bileşenini günceller (claim edilmiş yapıların pinlenmiş fiyatları) ve sonuca `companyScore` ekler. İptal edilen inşaat puan almaz. Ayrıntı: [COMPANY_SCORE_CONTRACT](COMPANY_SCORE_CONTRACT.md) §1.3.
