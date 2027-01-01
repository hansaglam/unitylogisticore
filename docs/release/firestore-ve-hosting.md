# Canlı Firestore kuralları, indeksler ve hesap silme sayfası (İ9)

21 Aralık 2026. Dal: `feat/i9-kurallar-indeks`. **Deploy yapılmadı.** Bu belgedeki komutları yalnız sahip, kendi makinesinde ve kendi Firebase oturumuyla, canlı geçiş günü çalıştırır. Planın tamamı: `docs/backend/PRODUCTION_ENTRYPOINT_PLAN.md` (adım 7 bu belgedir).

## 1. Ne deploy edilecek

| Dosya | İçerik | Not |
|---|---|---|
| `backend/firestore.rules` | Tek kural: her yol için `allow read, write: if false;` | İstemci Firestore'u hiç okumaz ve yazmaz; her şey Cloud Functions callable'larından geçer (Admin SDK kurallara tabi değildir). Emulator ve canlı aynı dosyayı kullanır; emulator/demo dalı yok. |
| `backend/firestore.indexes.json` | Bileşik indeks yok; üç TTL politikası (`commands.expiresAt`, `rateLimits.expiresAt`, 30 gün; `v2AdRewards.expiresAt`, 7 gün, 29 Aralık) | Aşağıdaki sorgu listesine bakın. |
| `backend/firebase.production.json` | Canlı yapılandırması: `firestore` (kurallar + indeksler) ve `hosting` (hesap silme sayfası, bölüm 4). Proje kimliği **yok**. | `firebase.json` emulator için kalır. `functions` bölümü 27 Aralık'ta eklendi: yalnız `.live/functions` klasörünü yükler; o klasörü `npm run build:live` üretir ve sahip onaylamadan üretmez ([canli-kurulum.md](canli-kurulum.md)). |

`.firebaserc` repoya girmez (`.gitignore`). Proje her komutta `--project <PROJECT_ID>` ile açıkça seçilir.

**Canlı proje (sahibin 21 Aralık kararı):** `<PROJECT_ID>` = `logisticore-53ab4`. Firestore `eur3`'te (Avrupa; yeri değişmez), sunucu `europe-west1`'de (1 Ocak 2027). Proje kimliği yalnız bu belgelerde karar olarak durur; `firebase.production.json`, `.firebaserc`, `ClientEnvironment.asset` ve C# kodu proje kimliği içermez (backend testleri `firebase.production.json` için bunu denetler). Sahip deploy anında komuta kendisi yazar.

### Fonksiyonların çalıştırdığı sorgular

| Dosya | Koleksiyon | Sorgu | Hangi indeks |
|---|---|---|---|
| `commerce.ts` | `acquisitionOffers` | `orderBy(__name__)`, `startAfter`, `limit` | Yerleşik belge kimliği sırası (indeks girişi gerekmez) |
| `contracts.ts` | `contracts` | aynı | aynı |
| `deliveries.ts` | `deliveries` | aynı | aynı |
| `logisticsReads.ts` | `assets`, `warehouses` | aynı | aynı |
| `deliveries.ts` | `deliveries` | `where("status", "==")`, `limit` | Otomatik tek alan indeksi |
| `fleet.ts` | `assets` | `where("kind", "==")`, `limit` | Otomatik tek alan indeksi |
| `account.ts` | oyuncu ağaçları | `recursiveDelete` | Yerleşik belge kimliği |

Geri kalan her okuma belge kimliğiyle doğrudan okumadır. Yeni bir sorgu eklenince `tests/firestoreRules.unit.test.mjs` kırılır; sorgu `tests/firestoreRules.fixtures.mjs` listesine indeksiyle birlikte eklenmeden test geçmez. Bileşik indeks gerektiren sorgu (iki alan, eşitlik + sıralama) gelirse indeks bu dosyaya yazılır.

### Testler

- `tests/firestoreRules.unit.test.mjs` (`npm run check`): kural dosyasında tek `allow ... if false`, `request.`/emulator/demo dalı yok; fonksiyonların kullandığı her koleksiyon test listesinde; her sorgu listede ve bileşik indeks gerektirmiyor; `firebase.production.json` proje adı içermiyor, functions yalnız üretilen canlı klasörden, emulator bölümü yok.
- `tests/firestoreRules.emulators.test.mjs` (`npm run test:emulators`): 48 koleksiyonun her biri için, belgeler önceden yazılmışken, girişsiz, belgenin sahibi, başka oyuncu ve anonim oyuncu ile okuma, liste, koleksiyon grubu sorgusu, oluşturma, üzerine yazma, birleştirme, güncelleme ve silme reddedilir.

## 2. Deploy (sahip çalıştırır)

Önce:

1. **Eski oyunun kuralları.** Canlı projede bugün eski oyunun (`logisticoreyeni`) kuralları ve 5 bileşik indeksi var; eski uygulama Firestore'u doğrudan okuyup yazıyor. Yeni kurallar deploy edildiği an eski sürümü kullanan oyuncuların uygulaması Firestore'a erişemez. Kurallar, yeni sürüm mağazada yayına girdiği gün ve functions deploy'uyla aynı pencerede deploy edilir.
2. Firebase Console > Firestore > **Rules** sekmesinde bugünkü kuralları bir dosyaya kopyalayın (geri dönüş için; Console da geçmiş sürümleri tutar).
3. `PRODUCTION_ENTRYPOINT_PLAN` bölüm 5: TTL için koleksiyon grubu kontrolü bu adımdan önce yapılır.

`backend/` klasöründe:

```sh
npx firebase login
npx firebase deploy --config firebase.production.json --project <PROJECT_ID> --only firestore:rules,firestore:indexes --dry-run
npx firebase deploy --config firebase.production.json --project <PROJECT_ID> --only firestore:rules,firestore:indexes
```

- `<PROJECT_ID>` yerine canlı proje kimliği yazılır: `logisticore-53ab4` (21 Aralık kararı); hiçbir dosyaya kaydedilmez.
- `--force` **kullanılmaz.** CLI, projede olup dosyada olmayan eski bileşik indeksleri (eski oyunun 5 indeksi) listeleyip silinsin mi diye sorar: **Hayır**. Eski indeksler zararsızdır; eski oyun tamamen kalkınca ayrıca karar verilir.
- Kontrol: Console > Firestore > Rules'ta tek `allow read, write: if false;`; Indexes > Single field > Exemptions'ta `commands.expiresAt`, `rateLimits.expiresAt` ve `v2AdRewards.expiresAt` TTL'i "Serving"/"Active".

## 3. Geri dönüş

- **Kurallar:** Console > Firestore > Rules > geçmişten önceki sürümü seçip yayınlayın; ya da 2. adımda kopyaladığınız dosyayı `firestore.rules` yerine koyup aynı deploy komutunu `--only firestore:rules` ile çalıştırın. Repodaki dosya değişmez.
- **İndeksler:** Bu deploy bileşik indeks eklemez ve (`--force` olmadan) silmez; geri alınacak bir şey yoktur. TTL politikası istenmezse Console > Firestore > TTL'den kaldırılır (belgeler silinmez, yalnız otomatik silme durur).

## 4. Hesap silme sayfası (Firebase Hosting)

Dosyalar: `backend/hosting/public/hesap-silme/index.html` ve `style.css`. Tek sayfa, üç dil (tr, en, de; üstteki bağlantılar `#tr`, `#en`, `#de`). JavaScript, form, görsel, web fontu, çerez veya izleme yok; sayfa hiçbir dış adrese istek yapmaz. Hosting yapılandırması yalnız `firebase.production.json`'da (`firebase.json` emulator için kalır).

İçerik `docs/api-contracts/ACCOUNT_CONTRACT.md`'ye göredir: oyunda Ayarlar → Hesap → Hesabı sil, onay kelimesi (SİL / DELETE / LÖSCHEN), silinenler, saklanmayanlar, 30 günlük işlem kaydı kuralı (silmede beklemeden silinir), oyunu açamayanlar için e-posta yolu.

**Destek adresi** (sahibin 21 Aralık kararı): `ethemsincarbusiness@gmail.com`, sayfada üç dilde `mailto:` bağlantısı. Test sayfadaki tek e-posta adresinin bu olduğunu ve yer tutucu kalmadığını denetler.

**Yapılandırma** (`firebase.production.json` `hosting`): `public: hosting/public`; `/` ve `/delete-account` → `/hesap-silme/` yönlendirmesi; başlıklar: `Content-Security-Policy: default-src 'none'; style-src 'self'; img-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`, `Referrer-Policy: no-referrer`, `X-Content-Type-Options: nosniff`, `Permissions-Policy` (kamera, mikrofon, konum kapalı), 5 dakikalık önbellek.

**Mağazanın istediği adres biçimi:** `https://<PROJECT_ID>.web.app/hesap-silme/`, canlı projeyle `https://logisticore-53ab4.web.app/hesap-silme/` (sahip eski GitHub Pages adresini korumayı seçmezse; karar açık, [kontrol listesi](canli-gecis-kontrol-listesi.md) 1.11) (aynı sayfa `https://<PROJECT_ID>.firebaseapp.com/hesap-silme/` adresinden de açılır; özel alan adı bağlanırsa `https://<ALAN_ADI>/hesap-silme/`). Bu adres:
- Google Play Console > App content > **Data safety** > "Delete account URL" alanına girilir (Play şartı: oyunu kurmadan silme isteği yapılabilen, uygulama adını gösteren sayfa);
- oyunda `AccountFeatures.DeletionWebUrl` sabitine yazılır (`Assets/Game/Backend/AccountAuth.cs`; canlı geçişte sahibiyle, bu dalda değiştirilmedi);
- App Store Connect'te zorunlu değildir (Apple uygulama içi silmeyi ister), ama destek sayfası olarak kullanılabilir.

**Deploy (sahip çalıştırır, `backend/` klasöründe):**

```sh
npx firebase deploy --config firebase.production.json --project <PROJECT_ID> --only hosting --dry-run
npx firebase deploy --config firebase.production.json --project <PROJECT_ID> --only hosting
```

Kontrol: `https://logisticore-53ab4.web.app/hesap-silme/` açılır, üç dil görünür, tarayıcı geliştirici araçlarında başka adrese istek yok.

**Geri dönüş:** Firebase Console > Hosting > Release history > önceki sürümde **Rollback**. Projede önceden Hosting yayını yoksa: `npx firebase hosting:disable --project <PROJECT_ID>` siteyi kapatır (sahibin kararı).
