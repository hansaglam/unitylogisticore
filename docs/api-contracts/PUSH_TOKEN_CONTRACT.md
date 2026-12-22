# PUSH_TOKEN_CONTRACT — bildirim cihaz token'ı (B2)

Durum: **IMPLEMENTED / LOCAL-ONLY (21 Aralık 2026, B2).** Onaylı v2.0 planı "Bildirim (FCM)": B1 paketi ve izinler, **B2 token'ın kullanıcıya bağlanması (bu belge)**, B3 izin akışı, B4 konular, B5 sahibin adımları. Tek proje `demo-logisticore-local`. Canlıda kapalı: iki callable `LIVE_CLOSED_CALLABLES` içindedir ve bildirimler canlıya sahiple birlikte açılınca `LIVE_CALLABLES`'a taşınır; istemcide çağrılar `LIVE_HOLD` arkasındadır. **Production/deploy BLOCK.**

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İstemci yalnız "bu cihazın token'ı şu" ve "bu cihazın token'ını unut" der. UID yalnız Auth context'inden gelir; payload'da UID/şirket kimliği kabul edilmez. Token gizli sayılır: cevapta geri dönmez, loglara yazılmaz.

## 1. registerMyPushToken

Gen 2 callable, `us-central1`. İstek (yalnız bu üç alan):

```json
{ "protocolVersion": 1, "token": "<FCM registration token>", "platform": "ios" }
```

- `token`: string, 32–4096 karakter, yalnız `A–Z a–z 0–9 _ : -` (FCM kayıt token'ı biçimi). Boşluk, kontrol karakteri veya başka alan `INVALID_ARGUMENT`.
- `platform`: `"ios"` veya `"android"`.
- `idempotencyKey` yoktur: işlem doğası gereği idempotenttir (aynı token tekrar kaydedilince yalnız `updatedAt` yenilenir).

Cevap:

```json
{ "protocolVersion": 1, "serverTime": "2026-12-21T12:00:00.000Z", "result": { "registered": true } }
```

Server doğrular: oturum var; `v2Players/{uid}` kimliği `active` (silinmekte olan hesap kaydedemez, `FAILED_PRECONDITION`/`IDENTITY_CONFLICT`). Şirket gerekmez (bildirim izni şirketten önce de alınabilir).

## 2. clearMyPushToken

İstek: `{ "protocolVersion": 1, "token": "<aynı token>" }` (yalnız bu iki alan, aynı token kuralı). Cevap `{ "cleared": true }`. Token bu kullanıcıya bağlıysa silinir; bağlı değilse (başkasının ya da hiç kaydedilmemiş) hiçbir şey değişmez ve yine `cleared: true` döner (başka hesabın varlığı sızmaz). Kimlik `active` olmalıdır. İstemci bunu bildirimler kapatılınca ve oturum kapatılmadan önce çağırır.

## 3. Saklama

| Yol | Alanlar | Not |
|---|---|---|
| `v2PushTokens/{tokenId}` | `schemaVersion:1, uid, token, platform, createdAt, updatedAt` | `tokenId = sha256(token)` hex. Bir token en çok bir kullanıcıya bağlıdır. |
| `v2Players/{uid}/push/devices` | `schemaVersion:1, tokenIds:[…], updatedAt` | Kullanıcının token kimlikleri, eskiden yeniye; en çok **10**. |

- Hepsi tek transaction'da ve sabit yollarla yazılır; sorgu (query) yoktur, yeni index gerekmez.
- Token başka bir kullanıcıya bağlıysa (aynı cihazda hesap değişimi) önce o kullanıcının listesinden çıkarılır, sonra bu kullanıcıya bağlanır. Böylece eski hesap o cihaza bildirim almaz.
- Liste 10'u geçerse en eski token kimliği listeden ve (hâlâ bu kullanıcınınsa) `v2PushTokens`'tan silinir.
- Zamanlar server zamanıdır (`serverTimestamp`).

## 4. Kurallar

`firestore.rules` değişmez: her yol için `allow read, write: if false`. İstemci bu belgeleri doğrudan okuyamaz/yazamaz; yalnız callable'lar (Admin SDK) erişir. Rules matrisinde iki koleksiyon da kayıtlıdır (`tests/firestoreRules.fixtures.mjs`).

## 5. Hesap silme

`deleteMyAccount` ([ACCOUNT_CONTRACT](ACCOUNT_CONTRACT.md)) "deleting" işaretinden sonra, oyuncu ağaçlarını silmeden önce kullanıcının listesindeki her `v2PushTokens/{tokenId}` belgesini siler (yalnız `uid`'si bu kullanıcı olanları). Liste `v2Players/{uid}` ağacıyla birlikte silinir. Yarıda kalan silme tekrar çağrılınca tamamlanır.

## 6. Hatalar

| Callable code | details.code | Anlamı |
|---|---|---|
| unauthenticated | UNAUTHENTICATED | Oturum yok |
| invalid-argument | INVALID_ARGUMENT | Alan fazla/eksik, token veya platform geçersiz |
| failed-precondition | IDENTITY_CONFLICT | Kimlik yok, aktif değil ya da siliniyor |
| resource-exhausted | COMMAND_RATE_LIMITED | Çok hızlı (komut hız sınırı) |
| unavailable | RETRY_LATER | Geçici Firestore hatası |
| internal | INTERNAL | Beklenmeyen hata |

İstemci bu komutları **otomatik yeniden denemez**; token yenilenince (FCM `TokenReceived`) ya da sonraki açılışta tekrar kaydeder.

## 7. Sonra

DEFERRED: sunucudan hedefli gönderim (v2.1; v2.0'da yalnız konsoldan konu gönderimi, B4/B5), geçersiz token temizliği (gönderim hatasında), App Check (v2.1).
