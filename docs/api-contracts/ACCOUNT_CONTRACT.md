# LogistiCore — Account Contract (hesap silme)

Durum: İ7 (12 Aralık 2026), yalnız LOCAL/EMULATOR. Canlıda kapalı: `LIVE_CLOSED_CALLABLES` içinde durur ve İ9'da canlı komutlarla (LIVE_HOLD) birlikte `LIVE_CALLABLES`'a taşınır. 21 Aralık kararı: istemcide "Hesabı sil" giriş ayarından (`AccountFeatures.SignIn`) bağımsızdır; misafir (anonim) oyuncu dahil herkes Ayarlar → Hesap'tan siler. İstek ve yanıt değişmedi. App Store 5.1.1(v) ve Google Play hesap silme kuralı gönderimde uygulama içi silme yolu ister. Giriş seçenekleri ve kararlar: `docs/release/giris.md`.

## IMPLEMENTED — deleteMyAccount

Gen 2 callable; bölge `us-central1`. HTTP test adresi:
`http://127.0.0.1:5001/demo-logisticore-local/us-central1/deleteMyAccount`.

İstek (Unity Callable SDK payload'ı):

```json
{ "protocolVersion": 1, "confirmation": "DELETE_MY_ACCOUNT" }
```

- Yalnız bu iki alan kabul edilir; `confirmation` tam olarak `DELETE_MY_ACCOUNT` olmalıdır (yanlışlıkla yapılan çağrıya karşı sunucu tarafı onay). UID, şirket kimliği veya başka alan reddedilir (`INVALID_ARGUMENT`).
- Kimlik yalnız doğrulanmış `request.auth.uid`'dir. Payload'dan UID alınmaz.
- `idempotencyKey` yoktur: komut receipt'leri oyuncuyla birlikte silindiği için receipt tekrar oynatması anlamsızdır. İşlem kendisi idempotenttir (aşağıda).

Başarılı cevap:

```json
{ "protocolVersion": 1, "serverTime": "2026-12-12T12:00:00.000Z", "result": { "deleted": true } }
```

### Sıra

1. Transaction: `v2Players/{uid}` varsa `identityStatus: "deleting"` yazılır. Kimlik kontrolü `active` istediği için bu andan sonra her komut ve okuma `FAILED_PRECONDITION`/`IDENTITY_CONFLICT` ile reddedilir; o sırada oyuncu belgesini okumuş bir transaction çakışır ve aynı hataya düşer. Böylece silme sürerken yeni veri yazılmaz.
2. Aşağıdaki belgeler alt koleksiyonlarıyla birlikte silinir (`recursiveDelete`), oyuncu belgesi en son.
3. Firebase Auth kullanıcısı Admin SDK ile silinir (`deleteUser`). Kullanıcı zaten yoksa başarılı sayılır.

### Silinen veri

| Yol | İçerik |
|---|---|
| `v2Companies/{co_sha256(uid)}` ve tüm alt koleksiyonları | Şirket, `state` (finans, ilerleme, Şirket Puanı), filo/varlıklar, sözleşmeler, teslimatlar, tesis ve inşaat, personel, depolar, günlük görevler, ledger, claims (Kurucu ödülü `founder_reward` / `founder_v2` dahil), mağaza kaydı (`state/store`, `storePurchases`; mağaza numarasıyla), Altın (`state/gold`, `goldLedger`, `goldClaims`), settlement/bank journal'ları, krediler, `scoreLedger`, `scoreWeeks` |
| `users/{uid}` ve alt koleksiyonları | Eski oyunun kaydı (`serverState` vb.), varsa. v2 bu kayda başka hiçbir durumda yazmaz ya da silmez. Yeni hesap yeni UID alır, Kurucu ödülü yeniden verilmez |
| `v2MigrationRecords/{uid}` | Taşıma işareti, varsa |
| `v2Players/{uid}` ve alt koleksiyonları | Kimlik, komut receipt'leri (`commands`), hız sayaçları (`rateLimits`), bildirim token listesi (`push/devices`) |
| `v2AdRewards/{adRewardId}` (şirketin beklettiği numaralar) | Reklam ödülünün tek kullanımlık kayıtları (29 Aralık, [AD_REWARD_CONTRACT](AD_REWARD_CONTRACT.md) §8) |
| `v2PushTokens/{tokenId}` (listede olup `uid`'si bu kullanıcı olanlar) | Bildirim cihaz token'ları ([PUSH_TOKEN_CONTRACT](PUSH_TOKEN_CONTRACT.md) §5); oyuncu ağaçlarından önce silinir |
| Firebase Auth kullanıcısı | Giriş kaydı (e-posta, sağlayıcı bağlantıları) |

Ortak kataloglar (`v2WorldConfig`, `v2*Catalog`, `v2*Rules`) oyuncu verisi taşımaz, dokunulmaz.

### Saklanan veri

Oyuncuya ait tek istisna mağaza satın almalarıdır (sahip kararı 25 Aralık 2026). Yol anlarına verilen cevapların toplam sayısı (`v2RoadMomentCrowd`, [ROAD_MOMENTS_CONTRACT](ROAD_MOMENTS_CONTRACT.md) §5a) da değişmez: içinde yalnız sayı vardır, kimin cevabı olduğu yazmaz. Paket ya da Altın almış, ya da paket geri yüklemiş oyuncunun hesabı silinince `v2StorePurchases/{özet}` kayıtları kalır: **kişisel bilgi içermeyen, mağaza işlem numarasının özeti** (Google'da satın alma belirtecinin özeti), yanında ürün, mağaza, adet, iade oranı, verilen ve geri alınan LGC ile Altın, geri yükleme sayısı ve zamanlar ([STORE_PURCHASE_CONTRACT](STORE_PURCHASE_CONTRACT.md) §5a). UID, şirket kimliği, ad, e-posta ve numaranın kendisi bu kayıtta yoktur; numara şirketin `storePurchases` belgeleriyle birlikte silinir.

- **Neden:** LGC ve Altın bir kez verilir, geri yükleme sayısı sınırlıdır ve iade bütün şirketlerde geçerlidir. Kayıt olmasa hesabını silen oyuncu aynı ödemeyle her yeni şirkette LGC'yi ve Altın'ı yeniden alırdı.
- **Ne kadar:** oyun yayında kaldığı sürece; mağaza kalıcı paketleri süresiz geri yükletir. Altın kayıtları geri yüklenmez ama aynı satın almanın ikinci kez kullanılmasını engeller; onlar için daha kısa bir sınır hukukçuya sorulacak. Oyun kapanırsa kayıtların hepsi silinir. Üst sınır gerekip gerekmediği ve gizlilik metninin cümlesi hukukçuya sorulacak ([satis-paketi-plani](../design/satis-paketi-plani.md) bölüm 10).
- Silme isteği mağazada iade yapmaz. Yeni hesapta aynı mağaza hesabıyla paketlerin şehirleri ve rozeti geri yüklenir; LGC ve Altın gelmez.
- **Altın geri gelmez:** cüzdandaki Altın ve Altınla açılan şehirler hesapla birlikte silinir. Hesapta Altın ya da mağaza alımı varsa silme penceresi bunu **silmeden önce** açıkça yazar (üç dilde). Oyunu kurmadan silme sayfası (`hesap-silme`) da aynı cümleyi taşır (27 Aralık).

Mağazadan alımı olmayan oyuncuda hiçbir şey saklanmaz; silme makbuzu da yazılmaz. Gerekçe: v2.0'da başka oyunculara görünen ortak bir kayıt yok (haftalık sıralama tablosu v2.1'de). Şirket Puanı ve haftalık puanlar şirketin altında durduğu için şirketle birlikte silinir. Loglar yalnız sabit olay adı (`account_deleted`, `account_auth_delete_failed`) ve hata sınıfı taşır; UID, e-posta veya token yazılmaz.

v2.1 kuralı: haftalık sıralama geçmişi şirket dışında bir koleksiyona kopyalanırsa, silinen oyuncunun satırı silinmez ama anonimleştirilir (şirket adı "Silinmiş şirket", kimlik tek yönlü ve tuzlu bir özetle değiştirilir); sıralama ve ödül geçmişi bu sayede bozulmaz. Bu sözleşme o koleksiyon eklenince güncellenir.

### İdempotentlik ve yeniden deneme

- Her adım zaten silinmiş veriyi kabul eder; yarıda kalan silme (ör. veri silindi, Auth silinemedi) aynı çağrı yeniden yapılınca tamamlanır.
- Auth kullanıcısı silindikten sonra eski token ile yapılan çağrı Functions tarafında hâlâ geçerli sayılabilir (token süresi dolana kadar); bu durumda yine `deleted: true` döner ve hiçbir şey kalmamıştır.
- İstemci bu komutu **asla otomatik yeniden denemez**. Oyuncu hatayı görür ve isterse elle tekrar dener.
- Hız sınırı: komutlarla aynı UID başına pencere (`COMMAND_RATE_LIMITED`, COMMAND_CONTRACT).

### Hatalar

| Callable code | details.code | details.messageKey | Anlamı |
|---|---|---|---|
| unauthenticated | UNAUTHENTICATED | errors.unauthenticated | Oturum yok |
| invalid-argument | INVALID_ARGUMENT | errors.invalid_argument | Payload veya onay kelimesi yanlış |
| resource-exhausted | COMMAND_RATE_LIMITED | errors.command_rate_limited | Çok hızlı |
| unavailable | RETRY_LATER | errors.retry_later | Geçici Firestore hatası ya da veri silindi ama Auth kullanıcısı silinemedi; elle tekrar dene |
| internal | INTERNAL | errors.internal | Beklenmeyen hata |

### İstemci akışı

Ayarlar → "Hesabı sil" → onay penceresi (oyuncu `SIL`/`DELETE`/`LÖSCHEN` yazar) → Apple ile girmişse Apple bağlantısı kesilir (aşağıda) → `deleteMyAccount` → başarıda yerel oturum kapatılır (`FirebaseAuth.SignOut`) ve okuma cache'leri temizlenir. Oyuncu "Hesabın silindi" satırını kapatınca karşılama ekranı yeniden gelir (1 Ocak 2027): karşılama, Firebase giriş yapmış kimse olmadığını söylediği sürece gösterilir, cihazda "görüldü" yazsa da; yeni şirketle rehber baştan başlar. Uygulamayı kurmadan silme isteği için web adresi Ayarlar'da gösterilir (Google Play şartı; adresi sahibi doldurur).

### Apple token iptali (27 Aralık 2026)

Apple, "Apple ile giriş" yapan oyuncu hesabını silince uygulamanın Apple hesabıyla bağının da kesilmesini ister. Bunu **telefon** yapar, server yapmaz; istek ve yanıt değişmedi.

1. Oyuncu onay kelimesini yazıp siler. Pencere, Apple'ın bir kez daha onay isteyeceğini önceden yazar.
2. Apple'ın sayfası açılır ve yeni bir `authorizationCode` verir. Firebase'in iOS kütüphanesi bu kodla bağı keser (`FIRAuth revokeTokenWithAuthorizationCode:completion:`, [Firebase, "Token revocation"](https://firebase.google.com/docs/auth/ios/apple)); oturum açıkken, yani silmeden **önce**. Unity kütüphanesinde bu çağrı yok, kendi iOS köprümüz çağırır (`LCAppleRevokeStart`).
3. Oyuncu Apple'ın sayfasını kapatırsa hiçbir şey silinmez ve hata gösterilmez. Apple'ın cevabı beklenirken "Vazgeç" de silmeyi durdurur; istek gönderildikten sonra "Vazgeç" kapalıdır. Sayfa oyuncunun cevabı olmadan biterse (ör. telefonda Apple hesabı yok) ilk denemede silinmez ve "Tekrar dene" yazar; oyuncu yeniden onaylar ve yine aynı olursa silme yapılır.
4. Bağ kesilemezse (internet, ayar eksik, 15 saniye cevap yok) silme yine yapılır: silmek oyuncunun hakkıdır.

Gereken ayar yalnız Firebase Console'da: Authentication → Apple → **Services ID** ve **OAuth code flow configuration** (Team ID, Key ID, `.p8`). Server'da anahtar saklanmaz. Apple'la girilmiş hesap Android'de silinirse bağ kesilemez; oyuncu Apple hesabı ayarlarından kaldırır.

Gerçek iPhone'da denenmedi (canlı geçiş gününün adımı).

## DEFERRED

- **Son giriş zamanı.** Firebase istemci SDK'sı `requires-recent-login` ister; bu backend silmesinde gerekmez (Admin SDK), ama Apple iptali için yeniden giriş zaten yapılır.
- Canlıda açılış (İ9) ve Firestore TTL gerekmez (silme makbuzu yok).
