# Canlı Firestore kuralları ve indeksler (İ9)

21 Aralık 2026. Dal: `feat/i9-kurallar-indeks`. **Deploy yapılmadı.** Bu belgedeki komutları yalnız sahip, kendi makinesinde ve kendi Firebase oturumuyla, canlı geçiş günü çalıştırır. Planın tamamı: `docs/backend/PRODUCTION_ENTRYPOINT_PLAN.md` (adım 7 bu belgedir).

## 1. Ne deploy edilecek

| Dosya | İçerik | Not |
|---|---|---|
| `backend/firestore.rules` | Tek kural: her yol için `allow read, write: if false;` | İstemci Firestore'u hiç okumaz ve yazmaz; her şey Cloud Functions callable'larından geçer (Admin SDK kurallara tabi değildir). Emulator ve canlı aynı dosyayı kullanır; emulator/demo dalı yok. |
| `backend/firestore.indexes.json` | Bileşik indeks yok; iki TTL politikası (`commands.expiresAt`, `rateLimits.expiresAt`, 30 gün) | Aşağıdaki sorgu listesine bakın. |
| `backend/firebase.production.json` | Canlı yapılandırması: yalnız `firestore` (kurallar + indeksler). Proje kimliği **yok**. | `firebase.json` emulator için kalır. `functions` bölümü canlı giriş noktası (`PRODUCTION_ENTRYPOINT_PLAN` bölüm 1.2) yazılınca eklenir; bugünkü `index.ts` emulator dışında yüklenmeyi reddeder, bu yüzden bu dosyadan functions deploy edilemez. |

`.firebaserc` repoya girmez (`.gitignore`). Proje her komutta `--project <PROJECT_ID>` ile açıkça seçilir.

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

- `tests/firestoreRules.unit.test.mjs` (`npm run check`): kural dosyasında tek `allow ... if false`, `request.`/emulator/demo dalı yok; fonksiyonların kullandığı her koleksiyon test listesinde; her sorgu listede ve bileşik indeks gerektirmiyor; `firebase.production.json` proje adı içermiyor, functions/emulator bölümü yok.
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

- `<PROJECT_ID>` yerine canlı proje kimliği yazılır (karar bekliyor); hiçbir dosyaya kaydedilmez.
- `--force` **kullanılmaz.** CLI, projede olup dosyada olmayan eski bileşik indeksleri (eski oyunun 5 indeksi) listeleyip silinsin mi diye sorar: **Hayır**. Eski indeksler zararsızdır; eski oyun tamamen kalkınca ayrıca karar verilir.
- Kontrol: Console > Firestore > Rules'ta tek `allow read, write: if false;`; Indexes > Single field > Exemptions'ta `commands.expiresAt` ve `rateLimits.expiresAt` TTL'i "Serving"/"Active".

## 3. Geri dönüş

- **Kurallar:** Console > Firestore > Rules > geçmişten önceki sürümü seçip yayınlayın; ya da 2. adımda kopyaladığınız dosyayı `firestore.rules` yerine koyup aynı deploy komutunu `--only firestore:rules` ile çalıştırın. Repodaki dosya değişmez.
- **İndeksler:** Bu deploy bileşik indeks eklemez ve (`--force` olmadan) silmez; geri alınacak bir şey yoktur. TTL politikası istenmezse Console > Firestore > TTL'den kaldırılır (belgeler silinmez, yalnız otomatik silme durur).
