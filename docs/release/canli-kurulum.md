# Canlı geçiş günü: sunucu

27 Aralık 2026. Sunucunun canlı sürümü yazıldı ve bilgisayarda denendi. **Hiçbir şey yüklenmedi, canlı projeye hiç bağlanılmadı.** Bu sayfadaki komutları sahip, kendi bilgisayarında ve kendi Firebase hesabıyla çalıştırır. Yapay zekâ canlıya yükleme yapmaz.

## Kısaca

- Canlı sunucu, oyunu yerelde denediğimiz kodun aynısıdır. Yalnız giriş kapısı farklıdır (`functions/src/live.ts`).
- Yüklenecek klasörü `npm run build:live` komutu üretir: `backend/.live/functions` (repoya girmez).
- **Kilit:** `functions/src/liveCallables.ts` içindeki `LIVE_LAUNCH_APPROVED` 30 Aralık'ta sahibin onayıyla açıldı (`true`), önce iç test için ([ic-test.md](ic-test.md)). `false` yapılırsa klasör üretilmez; o hâliyle üretilmiş bir klasör de çalışmaz.
- **Tek işlev** (31 Aralık): oyunun bütün çağrıları `game` adlı tek bir işlevden geçer ([GAME_DOOR_CONTRACT](../api-contracts/GAME_DOOR_CONTRACT.md)). İlk yüklemede 49 ayrı işlev vardı; her biri kendi başına uyanıyordu.
- Oyunun kuralları ve fiyatları (kataloglar) için ayrı bir betik çalıştırmazsınız. Yüklemeden sonraki ilk çağrı, eksik olanları kendisi yazar; var olanı değiştirmez.

## Önceden hazır olması gerekenler

| Ne | Neden |
|---|---|
| Firebase projesinde Blaze (kullandıkça öde) planı | Cloud Functions bununla çalışır |
| Authentication → **Anonymous** açık | Misafir girişi |
| Authentication → **Google** ve **Apple** açık. Apple'da Services ID ile "OAuth code flow configuration" dolu | Giriş; hesap silinince Apple bağının kesilmesi |
| Bütçe uyarıları: ayda 20 $ ve 50 $ | 10 Aralık kararı |
| Mağaza anahtarları (yalnız satın alma açılacaksa) | [magaza-dogrulama.md](../backend/magaza-dogrulama.md) |
| Eski oyunun Firestore kurallarının bir kopyası | Geri dönüş |

Satın alma sonraya kalabilir. O zaman klasörü `--apple-store` ve `--google-store` olmadan üretirsiniz; Mağaza açılır ama ödeme alınmaz.

## Sıra

Hepsi `backend` klasöründe. `<PROJE>` yerine canlı proje kimliği yazılır; hiçbir dosyaya kaydedilmez.

**1. Son kontrol** (yaklaşık 20 dakika; canlıya bağlanmaz)

```powershell
npm ci --ignore-scripts --no-fund --no-audit
```

```powershell
npm run validate
```

**2. Yüklenecek klasörü üretmek.** Zaman, Kurucu ödülünün bitişidir: o andan **önce** eski oyuna kayıtlı oyuncular Kurucu sayılır. Sahip 30 Aralık'ta 28 Şubat 2027 gününün sonunu seçti.

```powershell
npm run build:live -- --project <PROJE> --founder-cutoff 2027-03-01T00:00+03:00 --apple-store --google-store
```

Çıktıda proje adını, `functions  game`, `calls  50` ve açılan mağazaları okuyun.

**Sunucu hep uyanık kalsın istenirse** komutun sonuna `--always-awake` eklenir: kimse oynamazken de bir kopya açık durur, ilk oyuncu beklemez. Google'ın fiyat listesine göre ayda yaklaşık 10 $ (31 Aralık). Sahip karar vermeden eklenmez.

**Reklam da açılacaksa** (29 Aralık; sonraya da kalabilir) aynı komutun sonuna `--rewarded-ads --ad-units <iPhone birimi>,<Android birimi>` eklenir. Birim, AdMob'daki kimliğin `/` işaretinden sonraki rakamlarıdır. O zaman üç çağrı daha açılır (`getMyAdRewards`, `beginAdReward`, `claimAdReward`; `calls  53`) ve `game`'in yanında Google'ın çağırdığı `adRewardCallback` işlevi görünür. Yüklemeden sonra konsolda `adRewardCallback`'in adresi AdMob'daki iki birimin "Server-side verification" alanına yazılır. Bu, projenin herkese açık tek adresidir; imzası Google'ın olmayan hiçbir isteği işlemez.

**3. Oturum**

```powershell
npx firebase login
```

**4. Ad çakışması kontrolü.** Eski oyunun fonksiyonları aynı projede duruyor. 31 Aralık'ta bakıldı, çakışma yok. Listede bizim yüklemediğimiz bir `game` varsa **durun**: yükleme eskisinin üstüne yazar.

```powershell
npx firebase functions:list --project <PROJE>
```

Bizim yüklememiz `game-v2` adlı ayrı bir gruptadır. Eski oyunun fonksiyonlarını silmez.

**5. Mağaza anahtarları** (yalnız `--apple-store` kullandıysanız). Komut değeri sorar; değer ekrana ve dosyaya yazılmaz.

```powershell
npx firebase functions:secrets:set APPLE_IAP_PRIVATE_KEY --data-file <p8 dosyasının yolu> --project <PROJE>
```

```powershell
npx firebase functions:secrets:set APPLE_IAP_KEY_ID --project <PROJE>
```

```powershell
npx firebase functions:secrets:set APPLE_IAP_ISSUER_ID --project <PROJE>
```

**6. Önce deneme, sonra yükleme**

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2 --dry-run
```

```powershell
npx firebase deploy --config firebase.production.json --project <PROJE> --only functions:game-v2
```

CLI "Would you like to proceed with deletion?" diye sorarsa **N** deyin: yükleme devam eder. Listede 31 Aralık'taki ilk yüklemeden kalan 49 işlev görünür; ne zaman silinecekleri [ic-test.md](ic-test.md) bölüm 3'te.

**7. Firestore kuralları ve otomatik silme süreleri.** Ayrıntı: [firestore-ve-hosting.md](firestore-ve-hosting.md).

> Yeni kurallar yüklendiği an eski uygulama Firestore'a ulaşamaz, yani eski sürüm çalışmaz. Bu adım, yeni sürüm mağazada yayına girdiği gün yapılır. Eski kurallar her yere yazmaya izin veriyorsa (`match /{document=**}` altında `allow write`), gerçek oyuncu gelmeden önce mutlaka yüklenmelidir.

**8. İlk deneme.** Canlı ayarlı oyun, sahibin telefonunda ([canli-ortam.md](canli-ortam.md)). Sırayla: misafir girişi → şirket adı → merkez seçimi → ilk iş → Mağaza → bir yol anı → hesap silme.

## Yükledikten sonra bakılacaklar

Google Cloud Console → Logging. Kayıtlarda oyuncu kimliği, e-posta ve anahtar yoktur.

| Kayıt | Anlamı | Ne yapılır |
|---|---|---|
| `live_catalogs_ready` | Kurallar ve fiyatlar yazıldı | Bir kez görünmesi beklenir |
| `live_catalog_conflict` | Aynı adla farklı bir içerik duruyor; dokunulmadı | Bize yazın, oyunu açmayın |
| `live_catalogs_failed` | Yazılamadı, sonraki çağrı yeniden dener | Sürerse bize yazın |
| `store_no_answer` | Mağaza cevap vermedi; yanında nedeni yazar (`refused` = anahtar ya da izin) | [magaza-dogrulama.md](../backend/magaza-dogrulama.md) |
| `slow_call` | Bir çağrı 1 saniyeden uzun sürdü; adı, süresi ve sunucunun ilk çağrısı olup olmadığı (`cold`) yazar | Uyanık sunucuda (`cold: false`) sık görünürse bize yazın |
| `offer_refresh_failed` | İş listesi yenilenemedi | Bize yazın |
| `command_internal_failure`, `read_internal_failure` | Beklenmeyen hata | Bize yazın |

Kurucu ödülünün zamanı sonradan değişirse Firestore'da `v2WorldConfig/founder_reward` belgesindeki `cutoffAt` elle düzeltilir. Sunucu bu belgeyi bir kez yazar, sonra dokunmaz.

## Geri dönüş

- **Sunucu:** önceki commit'ten klasör yeniden üretilir ve aynı komutla yüklenir. İlk yüklemenin geri dönüşü, oyunun canlı ayarını kapatmaktır; fonksiyonlar dururken zarar vermez.
- **Kurallar:** Firebase Console → Firestore → Rules → geçmiş sürüm.
- **Reklamı kapatmak:** klasörü `--rewarded-ads` olmadan üretip yükleyin; oyundaki düğmeler bir sonraki okumada kaybolur. İzlenmiş ama alınmamış ödül 7 gün bekler.
- **Bir mağazayı kapatmak:** klasörü o mağazanın seçeneği olmadan üretip yükleyin. Bekleyen ödemeler kaybolmaz; mağaza açılınca işlenir.

## Bilinen sınırlar

- Uzun süre kimse oynamayınca ilk açılış yavaş olur, çünkü sunucu uykudan kalkar. Oyun onu açılış filmi sırasında uyandırır. Sürekli açık tutmak aylık ücret ister (`--always-awake`).
- Sunucu en çok 10 kopya çalışır (10 Aralık kararı), her kopya aynı anda 80 çağrıya bakar. Yeni projelerde Google'ın işlemci kotası düşük olabilir; yükleme "quota" hatası verirse kota artışı istenir.
- App Check v2.1'de.
- Hesap silen oyuncunun eski oyundaki başka koleksiyonlarda satırı kalıp kalmadığı ancak canlı projeye bakınca görülür ([kontrol listesi](canli-gecis-kontrol-listesi.md) 3.6).

## Bilgisayarda denenenler (27 Aralık)

- Üretilen klasör, boş bir veritabanıyla yerelde çalıştı: kataloglar kendiliğinden yazıldı, yeni oyuncu ilk gününü oynadı, eski oyuncu Kurucu ödülünü aldı, 26 saat sonra başka bir sunucu kopyası teslimatın parasını verdi (`tests/liveFlow.emulators.test.mjs`).
- Firebase aracının yüklemeden önce okuduğu liste alındı: o gün 54 komut (beş banka komutu aynı gün çıkarıldı, şimdi 49), `us-central1`, en çok 10 kopya, yalnız Apple mağaza anahtarlarının adları.
- Yanlış proje, onaysız derleme, eksik ayar ve değişmiş katalog reddediliyor (`tests/liveEntry.unit.test.mjs`).

Denenmeyenler: gerçek proje, gerçek mağaza cevabı, gerçek telefon.
