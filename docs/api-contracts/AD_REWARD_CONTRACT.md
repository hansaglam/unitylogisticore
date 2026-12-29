# AD_REWARD_CONTRACT — ödüllü reklam (`ad_rewards_v1`)

Durum: **29 Aralık 2026, sahip onayı "Evet, başla".** Aynı gün ekranları görüp "Evet, koy" dedi; ana projede, yalnız emülatör (`demo-logisticore-local`). Production/deploy **BLOCK** aynen geçerlidir. Dört çağrı da canlıda kapalıdır ve lansman listesinde **değildir**: reklam, canlı build'in `rewarded-ads` özelliğiyle ayrıca açılır, yayını geciktirmez. Tasarım ve gerekçe: `docs/design/reklam-plani.md`.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. Telefonun "izledim" demesi hiçbir şey kazandırmaz. Ödülü yalnız reklam ağının (AdMob) sunucumuza yolladığı **imzalı** onay açar. UID yalnız Auth context'inden gelir. Ödül komutları finansaldır ve asla otomatik yeniden denenmez.

## 1. Kurallar

| Yer (`placement`) | Oyuncu ne kazanır | Türkiye günü başına |
| --- | --- | --- |
| `city_half_price` | Bir kilitli şehri yarı LGC'ye açar (`priceBps: 5000`, minor unit'e aşağı yuvarlanır) | 1 |
| `login_double` | O günün giriş ödülünün LGC'si bir kez daha gelir (7. günün Altın'ı katlanmaz) | 1 |
| `offline_double` | Son bir saatte alınan "Yokken kazandın" tutarı bir kez daha gelir, **en çok 10.000 LGC** | 1 |

- Kurallar kod sabitidir (`adRewardsModel.ts`), değişiklik yeni sürüm ister.
- Katlanan ödüllerde oyuncu **önce normal ödülünü alır**, reklam sonra teklif edilir. `claimLoginReward` ve `claimOfflineEarnings` değişmez; `adDouble`/`adBoost` alanları `"deferred"` kalır, reklamın bütün bilgisi `getMyAdRewards`'tadır.
- Şehirde seviye şartı, ilk sevkiyat bonusu (tam fiyatın %25'i) ve Altınla açma değişmez.
- Hak, reklamın **başlatıldığı güne** yazılır ve ancak ödül alınınca düşer. Yarıda kesilen, yüklenmeyen, onayı gelmeyen reklam hak düşürmez.
- İzlenmiş ama kullanılmamış reklam 7 gün bekler; yeni reklam istenince o geri verilir, oyuncu ikinci kez izlemez. Yer başına en çok bir tane birikir.
- Reklam **Altın, XP ve Şirket Puanı vermez.** `login_double` ve `offline_double` ile gelen LGC, satın alınan LGC gibi puanın net değerinden düşülür (COMPANY_SCORE_CONTRACT §1.4).

### Üst sınırın hesabı (29 Aralık)

30 günlük benzetim (`tools/i6-sim`, `lc_dev_contract_v11`); oyuncu her gün iki katlama reklamını da izler:

| 30. gün kasası (LGC) | Reklamsız | Yalnız giriş | Giriş + yokken, sınırsız | Giriş + yokken, **sınır 10.000** |
| --- | --- | --- | --- | --- |
| Az oynayan | 926 bin | 1,05 M | 1,50 M (+%62) | 1,32 M (+%43) |
| Ortalama | 3,04 M | 3,16 M | 3,73 M (+%23) | 3,44 M (+%13) |
| Çok oynayan | 6,77 M | 6,87 M | 7,53 M (+%11) | 7,18 M (+%6) |

Seviye (7. ve 30. gün) hiçbirinde değişmez; 4. tır az oynayanda 15. yerine 12., ortalamada 7. yerine 6. günde gelir. Sınırsız hâlde ortalama oyuncunun günlük payı ~20.000 LGC'yi buluyordu; bu, en küçük satış paketinin LGC'si kadardır. Şehir indirimi benzetimde yoktur: 73 şehrin toplamında en çok 471.200 LGC, en az 73 güne yayılır.

## 2. Akış

1. `beginAdReward` → sunucu hakkı ve teklifi kontrol eder, rastgele bir numara (`adRewardId`, 32 hex) verir. Numaranın içinde hesap bilgisi yoktur.
2. İstemci numarayı reklamın `custom_data` alanına yazar, reklamı gösterir.
3. Google `adRewardCallback` adresini çağırır. İmza doğruysa kayıt `watched` olur.
4. İstemci `getMyAdRewards`'ı okuyup `watched` görünce ödülü alır: iki katlamada `claimAdReward`, şehirde `unlockCity {cityId, adRewardId}`. Onay gelene kadar "ödülün onaylanıyor" gösterir.

## 3. getMyAdRewards

İstek yalnız `{"protocolVersion":1}`. Salt-okunur. Hazır değilse `{"hasCompany":bool,"economyReady":false}`.

```json
{"hasCompany":true,"economyReady":true,"rulesVersion":"ad_rewards_v1","dayKey":"2026-12-29","nextResetAt":"2026-12-29T21:00:00.000Z","currency":"LGC","scale":2,
 "places":[
  {"placement":"city_half_price","remainingToday":1,"priceBps":5000,"offer":null,"session":null},
  {"placement":"login_double","remainingToday":1,"priceBps":null,"offer":{"amount":"100000"},"session":null},
  {"placement":"offline_double","remainingToday":0,"priceBps":null,"offer":null,"session":{"adRewardId":"<32 hex>","status":"watched","amount":"1000000"}}
 ]}
```

- Üç yer her zaman bu sırayla gelir. `offer` = şimdi başlatılırsa kazanılacak tutar (minor unit string); `null` = şu an katlanacak bir şey yok. Şehirde `offer` hep `null`; şehrin yarı fiyatı `getMyCityState` satırındaki `adPrice`'tadır.
- `session` = bekleyen numara: `open` (reklam izlenmedi ya da onayı gelmedi) ya da `watched` (ödül alınabilir). Süresi dolan görünmez.
- `remainingToday` 0 ise yeni reklam başlatılamaz; bekleyen `watched` yine kullanılır.
- `getMyCityState` satırına `adPrice` eklenir (additive): kilitli şehrin yarı fiyatı, `price` `null` ise `null`. İstemci yarı fiyatı hesaplamaz.

## 4. beginAdReward

Payload `{"placement":"login_double"}`, `{"placement":"offline_double"}` ya da `{"placement":"city_half_price","cityId":"tr-NN-ad"}`; başka alan `INVALID_ARGUMENT`.

Sıra:
1. Şirket/ekonomi hazır değil → `FAILED_PRECONDITION`.
2. Bu yerde bekleyen `watched` varsa **o döner** (gün hakkı bitmiş olsa da).
3. Bugünün hakkı kullanılmış → `AD_REWARD_LIMIT_REACHED`.
4. Boşuna reklam izletilmez; teklif şimdi geçerli olmalı:
   - şehir: `unlockCity` §6b denetimleri **yarı fiyatla** (`CITY_NOT_FOUND`, `CITY_ALREADY_OPEN`, `HEADQUARTERS_REQUIRED`, `LEVEL_TOO_LOW`, `INSUFFICIENT_FUNDS`). İndirim o şehre bağlanmaz: oyuncu vazgeçerse başka şehirde kullanabilir.
   - `login_double`: bugünün giriş ödülü alınmış ve daha önce katlanmamış olmalı; değilse `AD_REWARD_NOT_AVAILABLE`.
   - `offline_double`: son bir saatte alınmış, katlanmamış bir çevrimdışı ödül olmalı; değilse `AD_REWARD_NOT_AVAILABLE`.
5. Bekleyen `open` numara varsa aynı numara yeni teklifle güncellenir; yoksa yeni numara verilir. Tutar bu anda **sabitlenir**: gece yarısı ya da yeni bir ödül onu değiştirmez.

Sonuç: `{"placement":"login_double","adRewardId":"<32 hex>","status":"open","amount":"100000","currency":"LGC","scale":2}`; şehirde `amount` `null`.

## 5. claimAdReward

Payload tam olarak `{"adRewardId":"<32 hex>"}`; yalnız iki katlama yeri. Şehrin numarası burada `AD_REWARD_NOT_AVAILABLE` alır.

| Durum | details.code | Callable code |
| --- | --- | --- |
| Numara yok, başka şirketin, kullanılmış ya da süresi dolmuş | `AD_REWARD_NOT_FOUND` | failed-precondition |
| Google'ın onayı henüz gelmedi | `AD_REWARD_PENDING` | failed-precondition |

Başarıda tek transaction: cüzdan + defter satırı (`login_reward_ad`, kaynak `ad_login_<dayKey>`; ya da `offline_earnings_ad`, kaynak `ad_offline_<claimSeq>`; XP 0), `state/adRewards` (o günün hakkı düşer, `earnedMinor` artar), numaranın kaydı silinir, receipt. Kalıcı kaynak aynı ödülün ikinci kez katlanmasını kalıcı olarak engeller. Sonuç:

```json
{"placement":"offline_double","amount":"1000000","balance":"5310000","currency":"LGC","scale":2,"operationId":"<sha256>"}
```

## 6. unlockCity ile yarı fiyat (CITY_UNLOCK_CONTRACT §6b eki)

Payload `{"cityId":"tr-NN-ad","adRewardId":"<32 hex>"}` (`payWith` ile birlikte gönderilemez). Denetim sırası: §6b 1–6, sonra numara (`AD_REWARD_NOT_FOUND`, `AD_REWARD_PENDING`; başka yerin numarası `AD_REWARD_NOT_FOUND`), sonra bakiye **yarı fiyata** göre. Defter satırı aynı kaynak ve reason ile (`city_unlock_<cityId>`, `city_unlock`), delta ödenen tutardır. Sonuçta `price` ödenen tutardır ve `listPrice` eklenir.

- `state/cities` isteğe bağlı bir alan kazanır: `adCities: [{cityId, paidMinor}]` (yalnız reklamla açılan şehir varsa yazılır; her biri `unlockedCityIds`'te olmalı, `0 < paidMinor < tam fiyat`). Alan yoksa hiç indirim yoktur, eski belgeler geçerli kalır.
- **Paket karşılığı ödenen tutardır** (STORE_PURCHASE_CONTRACT §5c): pakette zaten açık olan şehir reklamla yarı fiyata açıldıysa karşılığı `paidMinor`'dır. Yoksa oyuncu 6.200 LGC ödediği şehir için 12.400 LGC alırdı.

## 7. adRewardCallback (Google'ın çağırdığı adres)

Projenin tek herkese açık HTTP adresi. Oyuncu çağırmaz, kimlik taşımaz.

- Yalnız `GET`, sorgu en çok 4096 karakter. Sorgudaki her parametre adı bir kez geçmelidir.
- İmza: ECDSA P-256 / SHA-256, DER, base64url. İmzalanan içerik, `&signature=` öncesindeki sorgudur; son iki parametre her zaman `signature` ve `key_id`'dir. Açık anahtarlar `https://www.gstatic.com/admob/reward/verifier-keys.json`; bellekte en çok 24 saat, bilinmeyen `key_id` için dakikada en çok bir kez yeniden okunur.
- **`ad_unit` bizim reklam birimlerimizden biri olmalıdır.** Google aynı anahtarla bütün geliştiricilerin reklamlarını imzalar: bu denetim olmazsa biri kendi AdMob hesabında bizim adresimizi yazıp kendine geçerli imzalı onay üretebilir.
- `custom_data` bizim numaramız olmalı ve kaydı `open` olmalıdır; o zaman `watched` olur. Yineleme, bilinmeyen numara, yabancı birim: hiçbir şey değişmez.
- `reward_amount`/`reward_item` okunmaz; tutarı sunucumuz belirler.

| Yanıt | Ne zaman |
| --- | --- |
| 200 | İmza doğru (işe yarasa da yaramasa da; Google yeniden denemesin) |
| 400 / 405 | Biçim ya da yöntem yanlış |
| 403 | İmza yanlış |
| 503 | Anahtar okunamadı ya da veritabanı geçici olarak yanıt vermedi (Google birkaç kez yeniden dener) |

İmza veritabanından önce doğrulanır; sahte istek Firestore okuması yaratmaz. Log yalnız sabit neden sözcüklerini taşır: sorgu, numara, birim ya da imza yazılmaz.

## 8. Saklama

- `v2AdRewards/{adRewardId}`: `{schemaVersion:1, rulesVersion, companyId, placement, dayKey, subject, amountMinor|null, status:"open"|"watched", createdAt, watchedAt|null, expiresAt}`. Ödül alınınca silinir. `expiresAt` 7 gün sonrasıdır (izlenince yeniden 7 gün) ve Firestore TTL alanıdır.
- `v2Companies/{cid}/state/adRewards`: `{schemaVersion:1, companyId, rulesVersion, earnedMinor, places:{<placement>:{adRewardId|null, lastDayKey|null}}, updatedAt}`. İlk `beginAdReward`'da oluşur.
- Hesap silinince bekleyen numaraların kayıtları da silinir (ACCOUNT_CONTRACT).
- Firestore Rules: istemci erişimi yoktur.

## 9. Emülatör

`adFake.ts` (yalnız emülatörde çalışır) Google'ın yerine geçer: kendi ürettiği anahtarla imzalı sorgu yapar, açık anahtarı `v2FakeAds/keys` belgesine yazar. Özel anahtar hiçbir yere yazılmaz. `node scripts/fake-ad.mjs <adRewardId>` izlenmiş bir reklamı yerel adrese bildirir. Emülatör gerçek Google adresine hiç gitmez.

## 10. Canlı

- Build: `npm run build:live -- … --rewarded-ads --ad-units <birim>,<birim>` (AdMob'daki birim kimliğinin `/`'dan sonraki rakamları). Birim verilmeden özellik açılmaz.
- AdMob konsolunda birimin "Server-side verification" adresine `adRewardCallback`'in adresi yazılır; ödül adı düz ASCII (`reward`), miktar 1.
- İstemci anahtarı `ClientLaunchSwitches.RewardedAds` ayrıca açılır. Avrupa mesajı AdMob'da yayımlanmadan açılmaz (`reklam-plani.md`).

## 11. İstemci

- Düğme yalnız şunların hepsi doğruysa görünür: anahtar açık, ülke uygun, reklam yüklü, `remainingToday > 0` ya da bekleyen `watched` var, teklif var.
- Tutar düğmede açıkça yazar ("Reklam izle: +1.000 LGC"); "2 kat" sözü sınıra takılan tutarı yanlış anlatacağı için kullanılmaz.
- Reklam kapandıktan sonra `getMyAdRewards` aralıklı okunur (yaklaşık 1, 2, 3, 5, 8 sn). `watched` gelmezse "ödülün onaylanıyor, birazdan burada olacak" denir; numara kaybolmaz, sonraki açılışta devam eder.
- Bekleme (reklam açılıyor, ödül onaylanıyor, şehir açılıyor) basılan düğmenin üstünde görünür; o sırada öteki düğmeler kapalıdır. Şehir penceresinde iki fiyat varken her düğme kendi fiyatını yazar.
- `claimAdReward` ve `unlockCity` otomatik yeniden denenmez.

## 12. Durum

Bakınız: `docs/design/reklam-plani.md` "Sıra".
