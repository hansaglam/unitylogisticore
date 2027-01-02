# CLAUDE.md — LogistiCore

Bu dosya bu repoda çalışan Claude Code oturumları içindir. Ayrıntılı kaynaklar: `ARCHITECTURE.md` (Unity temeli), `docs/api-contracts/` (backend sözleşmeleri), `docs/backend/` (faz raporları ve kararlar), `backend/README.md`, `Assets/Game/Backend/CLIENT_CONTRACTS.md`.

## Oyun özeti

LogistiCore, mobil (iOS/Android) bir lojistik şirketi yönetim/tycoon oyunudur. Oyuncu bir şirket kurar, bir başlangıç tırı ve sürücüyle başlar; dünya haritasında kontrat alır, teslimat yapar, filo (araç, sürücü, römork), tesis (rampa, soğuk oda) ve personel büyütür, banka kredisi kullanır. Alım-satım piyasası rafa kalktı. Para birimi LGC'dir (LogistiCore Credits): kurgusal, gerçek paraya çevrilemez, scale 2 (15000.00 LGC = 1500000 minor unit). Ulaşım modları ROAD/RAIL/SEA/AIR olarak planlanmıştır; şu an istemcide ROAD akışı vardır.

İlk aşama kuralı: yalnız karayolu (ROAD) açıktır ve oyuncu yalnız kendi ülkesi içinde sözleşme alıp teslimat yapar. Demo ve yer tutucu veriler de yurt içi şehirleri (haritadaki `MapContent` şehirleri) kullanır. Yurt dışı sözleşmeler demiryolu/denizyolu açıldığında gelecek. v2.0'da herkes Türkiye'de başlar ve merkez şehrini seçer (21 Aralık).

Ürün kuralları (8 Aralık; ayrıntı ve gerekçe `docs/design/yil-sonu-plani.md` "8 Aralık kararları"):
- Sözleşmeler her şehirden depo şartı olmadan alınır. Yükün çıktığı şehirde oyuncunun deposu varsa +%15 net kâr, 2'nin üstündeki her rampa +%2 (en fazla 5 rampa, %21). Soğuk yüklü sözleşmede soğuk oda yoksa depo bonusu %5, varsa %15. Bonusu backend hesaplar.
- İnşa edilebilenler yalnız ek rampa ve soğuk oda. Tesis 2 rampayla başlar, en fazla 5; rampa sayısı = bekleme yeri sayısı; her ek rampa binayı dıştan büyütür. Kamyon şeridi inşaata kapalıdır.
- Şirket Puanı kalıcıdır ve backend'de hesaplanır (eski repo `leaderboardScore.ts` temel alınır); liderlik tablosu haftalık puanı sıralar, toplam yanında görünür. Altınla alınan hiçbir şey doğrudan puan vermez.
- Canlı kilitler 30 Aralık'ta sahibin onayıyla iç test için açıldı (`LIVE_LAUNCH_APPROVED`, `ProductionApproved`, `LiveCommands`; adımlar `docs/release/ic-test.md`). Satış, reklam ve çökme raporu kapalıdır. Canlıya yüklemeyi sahip yapar.
- Canlı açık (1 Ocak 2027, sahip; "LIVE_HOLD kapalı kalır" kuralının yerini aldı): yönetici ve ajanlar canlı projeye istek göndermez, bu Mac'e canlı profil yazmaz (`Connect To Live Server` çalıştırmaz, `Assets/Firebase/` ve canlı `LocalClientEnvironment.asset` koymaz), deploy yapmaz. Bunlar yalnız sahiplerin elindedir. Ajanların bütün denemeleri yalnız `demo-logisticore-local` emülatörüne karşıdır.
- v2.0'da oyuncu ilk açılışta merkez şehri bir kez seçer, tesis orada kurulur; şehirler LGC ile ya da Altınla (şehir başına 10 Altın, 25 Aralık) açılır (21 Aralık, `docs/api-contracts/CITY_UNLOCK_CONTRACT.md`; 9 Aralık'taki "herkes Ankara'dan başlar, şehir seçimi v2.2" kararının yerini aldı). İnşaat süreleri gerçek zamanlıdır ve sunucu saatiyle sayılır.
- v2.0 kapsamı (10 Aralık): haftalık sıralama tablosu, bildirimler, ödüllü reklam doğrulaması v2.1'de (22 Aralık: v2.1'de önce Altın ve satın alma, sonra sıralama; 25 Aralık'ta değişti: Altın, satın alma ve üç paket v2.0'da; v2.1 haftalık sıralamayla başlar). v2.0'da Şirket Puanı birikir, oyunda "Haftalık sıralama yeni sezonla yakında dönüyor" duyurusu görünür (27 Aralık; önceden "Ocak'ta"), reklamlı seçenekler gizlidir (29 Aralık'ta değişti: üç ödüllü reklam v2.0'da, aşağıda).
- Canlı geçiş ayarları (10 Aralık, ayrıntı aynı belgede "10 Aralık kararları"): Firebase Analytics kurulabilir (13.17.0). npm güvenlik güncellemesi `--force` kullanılmadan ve testler geçerse yapılır. App Check v2.1'de. Canlıda `getMyMarketState` kapalı kalır, `getMyWorldEvents` istemci kullanıyorsa açılır. `maxInstances` 10, işlem kayıtları 30 gün saklanır, ödül ekranında küsurat yok. Canlı proje logisticore-53ab4, bölge europe-west1 (1 Ocak 2027; veritabanı `eur3`'te, 21 Aralık'taki us-central1'in yerini aldı; emülatör us-central1'de kalır); kimlik yapılandırmaya ve koda yazılmaz, deploy'da --project ile verilir. Tesis modelleri Kenney değil, ProBuilder ile ürettiğimiz kendi low-poly modellerimizdir (12 Aralık kararı).
- 22 Aralık (ayrıntı aynı belgede "22 Aralık kararları"): "Made with Unity" açılışı kalkacak (30 Aralık'ta kapatıldı). v2.0'dan sonra önce Altın, uygulama içi satın alma ve şehir paketleri, ardından haftalık sıralama (25 Aralık'ta değişti: Altın ve üç paket v2.0'da). Misafir girişi anonim oturumdur; `createCompany`/`selectHeadquarters` LIVE_HOLD süresince yalnız emülatörde çalışır, lansman listesindedir ve canlı geçişte açılır: canlıda yeni oyuncu şirket kurar ve merkez seçer (28 Aralık, sahip). Teklifler merkezden çıkar (katalogdaki sabit Ankara çıkışı = oyuncunun merkezi; 5 tekliften 3'ü) ve ilk sevkiyat bonusu alınmamış her açık şehre her havuzda iş gelir (`CITY_UNLOCK_CONTRACT` §8a).
- 24 Aralık (ayrıntı aynı belgede "24 Aralık kararları"): v2.0'da kalan sıra şehir karakteri, satış paketi, genel görsel, Google/Apple giriş, yayın hazırlığı. Tesis gelişimi bitti (`5425d31`); v2.0'da Tesis'e yeni süs eklenmez. Şehir karakteri: her şehirden kendine uygun yükler daha sık çıkar, ödeme değişmez, verilmiş teklifler eski kuralla biter; şehrin ihtiyacı ve şehirle ilişki v2.1'de (önce ekonomi hesabı), ortak hedef v2.3'te. ("Altın'sız tek paket" kararı 25 Aralık'ta değişti.)
- 25 Aralık (ayrıntı aynı belgede "25 Aralık kararları", plan `docs/design/satis-paketi-plani.md`, kurallar `docs/api-contracts/STORE_PURCHASE_CONTRACT.md`): Altın v2.0'da var ve yalnız şehir açar (her kilitli şehir 10 Altın, seviye şartı yok; LGC ile açma aynen kalır). Dört kaynağı var: Altın ürünleri, Karadeniz Hattı, Kurucu ödülü ve giriş ödülünün 7. günü (10.000 LGC'nin yanında 5 Altın); her biri tek sefer ve ayrı defterde. Hızlandırma, süs ve tır özelleştirme sonraya. Altın LGC'den ayrı cüzdan ve defterdedir, LGC'ye çevrilmez. Üç paket, kalıcı ve şirket başına bir kez: Ege Hattı (5 şehir + 20.000 LGC), Karadeniz Hattı (6 şehir + 25.000 LGC + 20 Altın, "Önerilen"), Anadolu Hattı (10 şehir + 30.000 LGC + rozet); zaten açık şehrin yerine LGC açma fiyatı, ilk sevkiyat bonusu geçerli. Altın ürünleri 20/50/130; açacak şehir kalmayınca ya da cüzdan kalan kilitli şehirlere yetince satış kapanır, ödenmiş alım yine işlenir. Kurucu ödülüne 50 Altın eklendi. İçerikler sunucuda tek sürümlü katalogda; fiyatlar yalnız planda durur, koda, oyun metnine ve sözleşmeye yazılmaz, oyunda mağazadan gelen fiyat görünür, gelmezse düğme kapalı. Satın alma yalnız sunucu doğrulamasıyla işlenir; satın alınan LGC ve Altın Şirket Puanı'na eklenmez. İadede verilenler geri alınır, yetmeyen kısım sonraki alımdan düşülür ve önceden gösterilir; paketler geri yüklenir, LGC ve Altın geri yüklenmez. Altın iadesinde önce cüzdan, yetmezse en son Altınla açılan şehirler kilitlenir; kısmi iadede aynı oran alınır, şehirler ve rozet kalır; Altınla açılmış şehir pakette çıkarsa 10 Altın döner. Değişmez kural: bakiye + şehirlere harcanan Altın = gelen − geri alınan. Reklamla şehri yarı LGC'ye açma 29 Aralık'ta v2.0'a alındı.
- 26 Aralık (ayrıntı aynı belgede "26 Aralık kararları"): yol olayları saate ve bölgeye göre çıkar (`road_events_v5`, `lc_dev_contract_v12`); yol anları (`road_moments_v2`, `docs/api-contracts/ROAD_MOMENTS_CONTRACT.md`; 27 Aralık, sahip: "her şeyin bir bedeli olması lazım") tek bir tırın başına gelir, sekiz türü ve iki cevabı vardır, her cevabın bir kazancı ve bir bedeli yazar ("bir şey değişmez" cevabı yok), günde en çok 8; cevaplanmayan an hiçbir şeyi değiştirmez ve Şirket Puanı vermez. Cevaptan **sonra** öteki sürücülerin yüzdesi görünür (27 Aralık, sahip; §5a): sunucu sayar, türde 50 cevaptan önce hiçbir şey gösterilmez, uydurma sayı yoktur. `resolveRoadMoment` finansal komuttur, canlıda teslimat komutlarıyla aynı anda açılır.
- 27 Aralık, yayın hazırlığı (ayrıntı aynı belgede "27 Aralık kararları"): Unity IAP 5.3.1, telefon bildirimi ve Crashlytics kuruldu. Satış `ClientLaunchSwitches.StorePurchases`, çökme raporu `ClientLaunchSwitches.CrashReports` ile kapalı; ikisi de canlı geçişte sahiple açılır. "Tırın varıyor" bildirimi yalnız telefonda kurulur (`MapArrivalNotices`): günde en çok 3, 22:00–09:00 (Türkiye) arası susar, 15 dakika içindekiler birleşir, "ödülün hazır" demez. "Pazar · Yakında" düğmesi v2.3'e kadar gizli (`CompanyShellLayout.Marketplace`). Beş banka komutu canlıda kapalı (49 komut), Analytics v2.0'da kapalı.
- 28 Aralık (ayrıntı aynı belgede "28 Aralık kararları"): üç yeni paket (Unity IAP, telefon bildirimi, Crashlytics) onaylandı. Eski oyuncu sıfırdan başlar; yalnız Kurucu ödülü (15.000 LGC + Kurucu rozeti + 50 Altın) verilir, para, seviye ve tır taşınmaz. Haritada tır şehir adının altında soluklaşır (kabul). Rehber açılınca harita merkez şehre odaklanır. Aynı varışa iki iş çıkabilmesi (İzmir, Isparta) kabul, v2.1 listesinde. Ekranlar (sahip): Tesis'te inşaat ve personel tek panelin iki sekmesi, resimli kartlarla; "Seviye N gerekli" her yerde aynı camgöbeği etiket (`UiLevelTag`); alt menüde yalnız Mağaza renkli resim ve arkasında sıcak ışık; dorsesi olmayana Dorseler sekmesi görünmez; Kurucu karşılamasında boyalı rozet ve 50 Altın yazar.
- 29 Aralık (ayrıntı aynı belgede "29 Aralık kararları", plan `docs/design/reklam-plani.md`, kurallar `docs/api-contracts/AD_REWARD_CONTRACT.md`): v2.0'da üç ödüllü reklam, her biri Türkiye gününde bir kez: kilitli şehri yarı LGC'ye açma; günlük giriş ödülünün LGC'sini bir kez daha alma (Altın katlanmaz); "Yokken kazandın" tutarını bir kez daha alma, en çok 10.000 LGC. Reklam yalnız oyuncu düğmeye basınca açılır, araya giren reklam ve bant yoktur; ödülü yalnız Google'ın imzalı onayıyla sunucu verir; reklam Altın ve Şirket Puanı vermez. Düğmede gelecek tutar yazar, "2 kat" yazmaz. iPhone'da izin formu ve takip penceresi açılmaz; Avrupa Ekonomik Alanı, Birleşik Krallık ve İsviçre'de düğme görünmez. `ClientLaunchSwitches.RewardedAds` ve canlı build'in `rewarded-ads` özelliğiyle kapalı, canlı geçişte sahiple açılır; yetişmezse yayın reklamsız çıkar. Oyun küresel olacak: simge, logo ve mağaza metni gibi kalıcı işler tek ülkeyi öne çıkarmaz.
- 30 Aralık (ayrıntı aynı belgede "30 Aralık kararları", plan `docs/design/acilis/plan.md`): oyun 5,2 saniyelik açılış filmiyle başlar (tır L yoldan iner, uçağa dönüşür, dünyayı dolanır, isim patlar); harita ve sunucu bağlantısı arkada kurulur, ayrı yükleme ekranı yoktur, dokunan oyuncu isme atlar. Geç kalırsa son karede "Yükleniyor" halkası döner, harita hazır olduktan sonra en çok 12 saniye beklenir. İsim ve slogan Outfit 700'dür. Kalıcıdır, tek ülkeyi öne çıkarmaz. Uygulama simgesi seçildi ve oyunda: turkuaz zeminde L yol ve kırmızı tır (`Assets/Game/AppIcon/L-Road`, kaynak `docs/design/vitrin/icon`); kalıcıdır, değiştirilmez. Özel gün simgesi ve açılışı ilk yayından sonra.
- 31 Aralık (kurallar `docs/api-contracts/GAME_DOOR_CONTRACT.md`): sunucu canlıda tek işlevdir (`game`); oyunun her çağrısı `{call, data}` olarak ondan geçer, çağrıların kendi kuralları değişmez. Açılıştaki dört okuma tek çağrıdır (`getMyStart`), oyun sunucuyu açılış filmi sırasında `wake` ile uyandırır. Yeni callable eklenince `liveCallables.ts` listesine yazılır, ayrı işlev açılmaz. Sunucuyu hep uyanık tutmak (`--always-awake`, aylık ücretli) sahibin kararıdır, kapalıdır.
- 1 Ocak 2027 (plan `docs/design/oyuncu-gozuyle/ilk-dakikalar-plan.md`): ilk açılışta merkez seçilene kadar üst göstergeler, alt menü ve yol olayları görünmez (`FirstRunCurtain`); sunucusu olan oyunda "Demo" ve örnek bakiye hiç çıkmaz. Merkez seçimi 81 boyalı şehir resmiyledir; şehrin yükleri şehre dokununca görünür. İşler yalnız ilk işte, bir kez kendiliğinden kapanır ve kamera tırı gösterir. Boştaki tır haritada merkezin yolunda durur (`MapParkedTruck`): yalnız görüntüdür, konum iddiası değildir.
- 2 Ocak 2027 (plan `docs/design/telefon-notlari/plan.md`, iki sahip onayladı; kararlar `yil-sonu-plani.md` "2 Ocak kararları"): şirket adı bir kez ücretsiz, sonra 10.000 LGC'ye değişir (`renameCompany`); plaka `06 LC 01` görünür, kayıttaki `LX` değişmez (`fleetIdentity.ts`); her şehre ilk teslimat +15 XP (`CITY_UNLOCK_CONTRACT` §9a); ikinci tır ve şoförü 2. seviyede hediyedir, hediye beklerken Mağaza tır satmaz (`claimTeamGift`, `FLEET_CONTRACT` "İkinci tır hediyesi"); Tesis'te bekleyen tır rampada, fazlası avluda durur; tırı olmayan rampada forklift çalışmaz. Tesis boyalıdır (`FacilityPaint.cs` ile `tools/tesis-boya/boya.py` aynı hücre tablosunu kullanır; `docs/design/telefon-notlari/tesis-boya.md`); tır ileride özelleştirmeye hazırdır (`FacilityTruckLook`: renk, şerit, jant, parça), ekranı ve satışı sahip isteyince yapılır, yalnız görünümdür. "Ödülünü al" rehberi ilk kazancı, günlük ödülü ve ilk görevi birer kez gösterir (`RewardGuide`, `docs/design/telefon-notlari/odul-rehberi.md`); her tırın kendi şoförü vardır (`ownDriverId`, yalnız gösterim ve öneri). Her işte oyuncunun ne hissedeceği önce yazılır. Planda olmayan bir şey sorulmadan değişmez, `gorduklerim.md`'ye yazılır.
- Ajanlar derleme kontrolü için ana klasördeki Unity `Library` DLL'lerini salt okunur kullanabilir; dosya değiştirmez, Unity'yi başlatmaz.
- Beceri (skill) kuralı (1 Ocak, sahip): `find-skills` yalnız arama ve öneri için kullanılır. Hiçbir beceri, paket ya da eklenti sahibin açık onayı olmadan kurulmaz: önce adı, kaynak deposu, ne yaptığı ve kurulum sayısı yazılır, sahip "kur" deyince kurulur. Onaylanan beceri proje içine kurulur (`-g` yok), `-a claude-code` ile. Ajanlar kendi başına beceri aramaz ve kurmaz; yalnız yönetici önerir.

Temel ilke: **CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES.**
- İstemci (Unity): sunum, input, kamera, animasyon, interpolasyon, okuma cache'i, dil seçimi ve görüntü biçimlendirme.
- Backend (Firebase Cloud Functions + Firestore): para, XP, ilerleme, kontratlar, teslimatlar, varlıklar, piyasa, ekonomi, event'ler ve kalıcı tüm durum.
- İstemcide oyun kuralı/ekonomi hesabı yazma. TypeScript iş mantığını C#'a kopyalama.

## Teknoloji

- Unity **6000.3.23f1** (Unity 6.3 LTS), URP 2D (`Assets/Settings/UniversalRP.asset`, Renderer2D).
- Backend: Node **22.x**, TypeScript 5.9.3, firebase-functions 7.4.0, firebase-admin 14.5.0, firebase-tools 15.34.0 (repo içinde, global CLI gerekmez), Java 21+ (Firestore emulator).

## Klasör yapısı

```text
ARCHITECTURE.md             Unity foundation mimarisi (UNITY-00)
Assets/
  Game/                     Tüm oyun kodu ve içerik
    LogistiCore.Runtime.asmdef   rootNamespace: LogistiCore
    Core/                   RuntimeFoundation, MobileFrameRate, GameLog
    UI/                     Company shell, ShellTopBar, AppTabBar, AppNavigation, SafeArea, ScreenLayouts, UiIcons, palette/typography
    Map/                    Dünya haritası: kamera, jestler, HUD, katmanlar, Fleet/Jobs/Market/Warehouse/RoadDelivery store+view, shader'lar
      Generated/ Resources/ Source/   Bake edilmiş coğrafya verisi ve kaynakları
    Backend/                FirebaseClient, ClientCommandSession, Read/Command invoker'lar, ClientProtocol, read model'ler
      Resources/ClientEnvironment.asset        commit'li, Unconfigured
      Resources/LocalClientEnvironment.asset   gitignored yerel override — commit ETME
    Localization/           LocaleService, LocaleCodes, LocalizedFormatting, *Content.cs anahtar sınıfları, Tables/ (Foundation, Map, Ops × en/tr/de)
    Editor/                 LogistiCore.Editor: FoundationSetup, MapSceneSetup, MapDeviceBuild, fixture'lar, geography baker, emulator test pencereleri
    Tests/                  LogistiCore.Tests (EditMode) + PlayMode/ (LogistiCore.PlayModeTests)
    Opening/                Açılış filmi (kodla çizilir) ve arkada harita yükleme (`OpeningGate`)
    Scenes/                 Opening (ilk sahne), WorldMapVerticalSlice (harita), Company, FoundationVerification
  Scenes/, Settings/, AddressableAssetsData/   Template sahnesi, URP ayarları, Addressables
  _Recovery/                Unity'nin otomatik kurtarma sahnesi (untracked) — commit etme
backend/                    Firebase backend (npm workspace)
  functions/src/            TypeScript Cloud Functions (lib/ üretilir, git dışı)
  firestore.rules, firestore.indexes.json, firebase.json (yalnız demo emulator config)
  scripts/emulators.mjs     Kontrollü emulator başlatıcı
  tests/                    node:test unit + emulator integration testleri
docs/
  api-contracts/            *_CONTRACT.md — istemci/backend sözleşmeleri (tek doğruluk kaynağı)
  backend/                  BACKEND-xx / BANK-xx / ECONOMY-00 rapor, tasarım ve kararlar
GooglePackages/             Firebase/EDM Unity paketleri (.tgz, manifest'ten file: ile referanslı)
Packages/                   manifest.json, packages-lock.json
ProjectSettings/
Builds/                     Yerel build çıktıları (gitignored)
```

## Kod kuralları

### C# / Unity
- Assembly'ler: `LogistiCore.Runtime`, `LogistiCore.Editor`, `LogistiCore.Tests`, `LogistiCore.PlayModeTests`. Namespace'ler `LogistiCore.<Alan>` (`LogistiCore.Map`, `LogistiCore.Backend`, `LogistiCore.Localization`, `LogistiCore.EditorTools`).
- Stil: 4 boşluk girinti, Allman süslü parantez, varsayılan erişim için `private` yazılmaz, sabitler `PascalCase`, private static/instance alanlar `_camelCase`. Mevcut dosyalardaki stile uy.
- Test seam'leri `internal` ve `InternalsVisibleTo` ile açılır (bkz. `Assets/Game/Backend/AssemblyInfo.cs`); test için `public` yapma.
- Game manager, singleton servis veya DI container yok. Yeni global yönetici ekleme; mevcut `RuntimeFoundation` / store / view yapısını izle.
- `Update` içinde alloc ve per-frame log yok. `GameLog.Info` release player'da derlenmez; hatalar kalır. Loglara asla credential, token veya UID yazma.
- Domain değerleri sayısal kalır (para minor unit integer, float yok); biçimlendirme yalnız görüntü katmanında (`LocalizedFormatting`). Para birimi açık ISO kodudur, locale'den türetilmez. Tarihler çağıranın verdiği `DateTimeOffset` ile, cihaz saat dilimine kaydırılmadan gösterilir. Oyun saat dilimi v2.0'da Türkiye'dir: oyuncuya ham UTC/ISO tarih gösterilmez; varış her yerde geri sayımdır ("Varışa 12 dk"), detay ekranlarında yanına Türkiye saati eklenir ("Varışa 12 dk (17:42)"). Türkiye saati backend'in UTC değerinden sabit UTC+3 ile hesaplanır (`LocalizedFormatting.GameUtcOffset`, Türkiye'de yaz saati yok), cihaz saat diliminden değil; geri sayım backend saatine göredir (`ClientServerClock`).
- Yeni/taşınan/yeniden adlandırılan her asset ve `.cs` için `.meta` dosyasını birlikte commit et; GUID'leri koru.
- Ekran yönü: tüm ana ekranlar (dünya haritası, Company, Facility) yataydır ve `ScreenLayouts.Apply(Landscape)` ister. Ana Sayfa ekranı yok; oyun açılış filminden sonra dünya haritasıyla açılır. Tam ekran UI `SafeAreaRect` ile safe area'ya oturur. Ortak alt menü `AppTabBar`; üst bar her ekranda aynıdır (marka, bölge seçici, `MapTopHud` kümeleri; harita dışında `ShellTopBar`).
- İkonlar yalnız Material Symbols Rounded setinden gelir (`UiIcons`, `Assets/Game/UI/Resources/Icons`, Apache 2.0, `docs/assets-lisanslar.md`). Kodla piksel ikon çizme. Tek istisna (25 Aralık, sahip) resimlerdir (çizgi kuralları `gorsel-kimlik.md` bölüm 12): Altın külçesi ve külçe yığınları, üç paket resmi, Filo ekranının yedi ve Mağaza'nın iki resmi (`FleetPictures`), Şirket ekranının depo ve sayı resimleri (`CompanyPictures`), günlük ödül ve görev resimleri (`DailyPictures`), on iki başarım rozeti (`AchievementPictures`), haritadaki on yol olayı (`MapEventSheet`, 26 Aralık), yol anlarının sekiz resmi (`MapMomentSheet`, iki sayfa, 27 Aralık), Tesis panelinin beş resmi (`FacilityPictures`), alt menünün Mağaza resmi ve Kurucu rozeti (`UiPictures`, 28 Aralık), şehir banner'ları gibi Gemini ile sahibin ürettiği boyalı resimdir (metinler `docs/design/aksam-seferi/gemini-prompt.md`); `StorePictureStudio`, `EveningFleet`, `EveningCompany`, `EveningPrizes` ve `EveningBadges` yalnız tasarım klasörüne örnek çizer, oyundaki resmin üstüne yazmaz (`EveningTokens`'ın yol olayları da öyle). Atölyenin kendi çizimi olarak yalnız haritadaki tır kaldı (`EveningTokens`, 48 yön); 25 Aralık, sahip onayladı.

### Yerelleştirme
- Ana dil `en`; `tr` ve `de` V1 dilleri, eksik anahtar İngilizceye düşer. Locale'ler bölge değil dil kodudur.
- Oyuncuya görünen hiçbir metin hard-code edilmez. Anahtarlar `*Content.cs` içinde `const string` olarak tanımlanır (ör. `OpsContent`, tablo `Ops`) ve **üç tabloya da** (en/tr/de) eklenir. Eksik anahtar regresyonları testlerle yakalanır (bkz. son commit `fix(unity): add missing OpsContent HUD keys`).
- Anahtar biçimi: `<alan>.<bölüm>.<ad>` (ör. `ops.fleet.title`, `ui.verification.*`).

### Backend iletişimi
- Tüm çağrılar Firebase callable'larıdır ve tek kapıdan (`game`) gider; zarf `{protocolVersion:1, serverTime, result}`. İstek yalnız sözleşmede izinli alanları gönderir; yanıttaki bilinmeyen alanlar tolere edilir.
- UID payload'dan alınmaz; kimlik her zaman trusted Auth context'tendir.
- Finansal komutlar **asla otomatik yeniden denenmez**. Tek istisna `claimStorePurchase`: mağaza bekleyen satın almayı (paket ya da Altın) yeniden bildirince aynı kanıt yeniden gönderilir (`COMMAND_CONTRACT` "Mağaza satın alması istisnası").
- Production bağlantısı yalnız eksiksiz canlı profil girilmiş yerel `LocalClientEnvironment.asset` ile açılır (commit edilmez); o ayar yoksa istemci hiçbir yere bağlanmaz. Yerel denemede izinli tek proje `demo-logisticore-local` (Functions emulator, `us-central1`, `127.0.0.1`). Gerçek projeye bağlanma, deploy veya migration kullanıcı onayı olmadan yapılmaz.
- Sözleşme değişikliğinde önce `docs/api-contracts/` güncellenir.

### Backend (TypeScript)
- `backend/` içinde çalış: `npm ci --ignore-scripts --no-fund --no-audit`, sonra `npm run check` (build + typecheck + unit), `npm run test:emulators`, tam kontrol `npm run validate`.
- Strict TS, ayrı linter yok. Tek kök `package-lock.json`; `functions/` altında ikinci lockfile oluşturma. Sürümler exact pin'lidir.
- `.env`, service account, `*.pem`/`*.key`, `*.local.json` asla commit edilmez.

### Testler
- Unity: EditMode testleri `Assets/Game/Tests`, PlayMode testleri `Assets/Game/Tests/PlayMode`. Editörde `LogistiCore/Foundation/Run Edit Mode Tests` menüsü veya Test Runner. `Client*LiveTests` emulator gerektirir ve `ClientLiveTestGuard` ile korunur.
- Komut satırı (editör kapalıyken): `Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults <scratch>/results.xml`.
- Derleme kontrolünün parçası: ajanlar Roslyn derlemesinin yanında `python3 -I tools/check-unity-messages.py` çalıştırır; sıfır bulgu beklenir (bulgu varsa çıkış kodu 1). Betik MonoBehaviour/ScriptableObject sınıflarında Unity mesaj adını (Start, Update, OnApplicationPause…) yanlış imzayla kullanan metodları bulur; Unity bunlar için "Script error (X): Start() can not take parameters." yazar. Aynı tabloyu EditMode testi `UnityMessageSignatureTests` derlenmiş assembly'ler üzerinde yansımayla denetler. Yardımcı metoda mesaj adı verme (ör. `Start(slot)` yerine `BeginRoute(slot)`).

### Git
- Ana dal `main`; iş dalları `feature/...`, `fix/...`, `integration/...`. Commit mesajları Conventional Commits: `feat(unity-map): ...`, `fix(unity): ...`, `feat(backend): ...`, `docs(backend): ...`.
- `mono_crash.*.json`, `Assets/_Recovery/`, `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/` commit edilmez.

## Paketler

`Packages/manifest.json` ana bağımlılıkları:

| Paket | Sürüm | Not |
|---|---|---|
| com.google.firebase.app | 13.17.0 | `file:../GooglePackages/...tgz` |
| com.google.firebase.auth | 13.17.0 | `file:` tgz |
| com.google.firebase.firestore | 13.17.0 | `file:` tgz |
| com.google.firebase.functions | 13.17.0 | `file:` tgz; Runtime asmdef `Firebase.Functions` referanslar |
| com.google.firebase.analytics | 13.17.0 | `file:` tgz (10 Aralık kararı); gönderim `AnalyticsUpload.Enabled` ile kapalı, canlı geçişte açılır |
| com.google.firebase.messaging | 13.17.0 | `file:` tgz (v2.0 plan B1, 21 Aralık); yalnız konu (topic) bildirimi, Firebase kullanılabildiğinde ve ayarlarda `messagingSenderId` varken çalışır |
| com.google.firebase.crashlytics | 13.17.0 | `file:` tgz (27 Aralık, sahibin onayı); toplama `ClientLaunchSwitches.CrashReports` ile kapalı, manifest ve Info.plist varsayılanı da kapalı |
| com.unity.purchasing | 5.3.1 | Unity IAP (27 Aralık, sahibin onayı). Sürüm yükseltilmez; `com.unity.services.analytics` ve `com.unity.services.authentication` kurulmaz (Unity'ye veri yolu açarlar) |
| com.unity.mobile.notifications | 2.4.3 | Yalnız telefonun kendi bildirimi (27 Aralık, sahibin onayı); ayarları `ProjectSettings/NotificationsSettings.asset`: iOS açılışta izin istemez, Android kesin alarm izni yok |
| com.google.external-dependency-manager | 1.2.186 | EDM4U: iOS CocoaPods / Android Gradle bağımlılık çözümü |
| com.unity.render-pipelines.universal | 17.3.0 | URP 2D |
| com.unity.localization | 1.5.13 | Kendi `link.xml`'ini taşır |
| com.unity.inputsystem | 1.20.0 | Active Input Handler = Input System |
| com.unity.test-framework | 1.6.0 | |
| com.unity.ugui | 2.0.0 | UI |
| com.unity.2d.* | animation 13.0.6, aseprite 3.0.2, psdimporter 12.0.2, spriteshape 13.0.0, tilemap(.extras) | |
| com.unity.timeline / visualscripting | 1.8.13 / 1.9.12 | |
| com.unity.ide.rider / visualstudio | 3.0.40 / 2.0.26 | |

- Firebase Analytics 13.17.0 kurulu. v2.0 yalnız `session_start` ve `session_return` gönderir (`FirebaseAnalyticsSink`); gönderim `AnalyticsUpload.Enabled` false kaldıkça kapalıdır ve canlı geçişte kullanıcıyla açılır. `ProjectSettings/GvhProjectSettings.xml` içindeki `com.google.firebaseAnalyticsEnabled` EDM4U'nun editör kullanım istatistiği onayıdır, Analytics paketiyle ilgisi yok; `False` kalır. Firebase Cloud Messaging 13.17.0 kurulu (B1): cihaz `all` ve `lang_<dil>` konularını dinler, belirteç okunmaz ve backend'e gönderilmez; iOS Push ve Background Modes `IosBuildCapabilities` ile eklenir. Crashlytics 13.17.0 kurulu ve kapalı (`CrashReports.cs`); Android build'inin ürettiği `FirebaseCrashlytics.androidlib` gitignore'ludur, iOS sembol adımını `IosCrashSymbols` ekler. Remote Config kurulu değil.
- Google ile giriş eklentisi (googlesamples/siwg-mobile-unity-plugin, Apache 2.0, UPM paketi değil): `Assets/GoogleSignInNative/` ve `Assets/Plugins/Android/GoogleSignInNativeAndroid.androidlib/` (21 Aralık, sahibin onayı). Yalnız yerel kısmı kullanılır (`GoogleNativeTokenSource`); C# örnekleri Assembly-CSharp'ta kalır, ayar penceresi kullanılmaz. İstemci kimlikleri commit'li değil: build öncesi `GoogleSignInLocalConfig` gitignore'lu `LocalGoogleSignIn.json`'u Firebase dosyalarından yazar.
- Reklam eklentisi (Google Mobile Ads 11.5.0, Apache 2.0, UPM paketi değil): `Assets/GoogleMobileAds/`, `Assets/Plugins/iOS/`, `Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib/` ve `googlemobileads-unity.aar` (29 Aralık, sahibin onayı). Sürüm tek başına yükseltilmez: 11.6.0 ve sonrası Firebase'in EDM4U'suyla çakışan başka bir yardımcı paket getirir. AdMob kimlikleri commit'li değil: `AdMobLocalConfig` build'de gitignore'lu `Assets/Game/Backend/Resources/LocalAdMob.json`'u okur, yoksa Google'ın deneme kimlikleri kullanılır (uygulama kimliği boş build açılışta çöker). `AD_ID` ve `ACCESS_ADSERVICES_*` izinleri `AndroidManifest.xml`'de çıkarılı kalır.
- `GoogleService-Info.plist` / `google-services.json` repoda yok; production config commit edilmez. Yerel ortam `LocalClientEnvironment.asset` (gitignored) üzerinden verilir.
- Firebase paket sürümünü yükseltmek, paket eklemek/çıkarmak kullanıcı onayı gerektirir (EDM bağımlılıklarını ve iOS/Android native SDK'ları değiştirir).

## Build notları

Genel: Scripting backend IL2CPP (Android ARM64, iOS IL2CPP). Managed stripping proje varsayılanında; player build ile doğrulanmadan yükseltme. Hedef 60 fps (`MobileFrameRate`: `vSyncCount=0`, `targetFrameRate=60`). Editör FPS'ini cihaz baseline'ı sayma; profil kontrol listesi `ARCHITECTURE.md` içinde.

### iOS
- iOS Build Support kurulu. Bundle id: `com.ethemsincar.logisticore` (Android application id ile aynı; App Store Connect kaydıyla uyuşmalı, onaysız değiştirme), minimum iOS **15.0**. `appleDeveloperTeamID` `BJ24XW4P9M` (sahibin 21 Aralık kararı); `appleEnableAutomaticSigning` kapalı kaldı, imzalama yöntemi Xcode'da seçilir.
- Cihaz test build'i: `LogistiCore.EditorTools.MapDeviceBuild` (`Assets/Game/Editor/MapDeviceBuild.cs`). Yalnız `WorldMapVerticalSlice.unity` sahnesini Development build olarak `Builds/iOS/MapDeviceTest*` altına üretir.
  - Sahnenin SHA-256'sı koddaki `SceneSha` ile eşleşmezse build reddedilir (exit 2). Sahneyi bilerek değiştirdiysen hash'i de güncelle.
  - Çıktı klasörü doluysa build reddedilir (exit 3); yeni bir hedef klasör/metod kullan, eskisini silme.
  - Batch örneği: `Unity -batchmode -quit -projectPath . -executeMethod LogistiCore.EditorTools.MapDeviceBuild.Build -logFile <scratch>/ios-build.log`
- Xcode projesi EDM4U ile CocoaPods kullanır: `.xcworkspace` açılmalı (`pod install` gerekebilir). Firebase native pod'ları buradan gelir.
- Profil: fiziksel cihazda Unity Profiler veya Instruments (Time Profiler, Game Memory).

### Android
- Android Build Support bu editöre **kurulu**: Android Build Support, Android SDK & NDK Tools ve OpenJDK 17 (17 Aralık'ta `unity modules 6000.3.23f1` ile doğrulandı). İlk imzalı AAB'yi sahip 1 Ocak 2027'de aldı (kod 200, Play iç testi); sıradaki sürüm kodu 201. Adımlar ve öğrenilenler `docs/release/ic-test.md` bölüm 5.
- Application id: `com.ethemsincar.logisticore` (Play Store'daki gerçek değer). Kullanıcı onayı olmadan değiştirme. Min SDK 25, target SDK "highest installed", ARM64, IL2CPP.
- İmza, eski oyunun yükleme anahtarıyladır (sonu `039f78`); yeni anahtar oluşturulmaz. Keystore, yolu (`ProjectSettings.asset`) ve şifre asla commit edilmez; şifreyi yalnız sahip, Unity'ye yazar.
- Firebase Android bağımlılıkları EDM4U Android Resolver ile Gradle'a çözülür; build öncesi `Assets > External Dependency Manager > Android Resolver > Resolve` gerekebilir. `google-services.json` gerektiğinde yerel tutulur.

### Player settings
- Orientation yalnız yatay: LandscapeLeft/LandscapeRight auto-rotation, portrait ve portrait upside-down kapalı.
- `ProjectSettings/ProjectSettings.asset` değişikliklerini (cloud project id, organization vb.) kullanıcı onayı olmadan commit etme.

## Açık HOLD'lar (değiştirmeden önce kullanıcıya sor)

`CLIENT_CONTRACTS.md` ve `docs/backend/` kaynaklı: production/deploy/migration BLOCK; emulator dışı bağlantı HOLD; genel backend güvenlik denetimi ve worker güvenilirliği HOLD; `getMyDeliveries` `transportMode` filtresi yok. Legacy `money/cash` ve `level/companyLevel` eşlemesi UNKNOWN — eşleme yapma.

## Devir dosyası (DEVIR.md)

Sahibin kuralı (2 Ocak 2027); yönetici ve her ajan için geçerlidir.

- Herkes kendi çalışma klasörünün kökünde `DEVIR.md` tutar. Repoya girmez: `.git/info/exclude` içindedir, `.gitignore`'a dokunulmaz.
- Başlıklar: Hedef · Şu an neredeyiz (dal, son commit, test durumu) · İlgili dosyalar · Ne değişti · Ne denendi, neden olmadı (her birinin başında **BAŞARISIZ**, yanında kanıtı) · Sıradaki tek adım · Sahipten beklenen karar veya onay.
- Ne zaman yazılır: aynı sorunda iki deneme başarısız olunca, iş bitince ve sahip "devir yaz" deyince. En fazla bir sayfa; eskiyen satırlar silinir.
- Anahtar, şifre, token ve oyuncu bilgisi yazılmaz.
- Sıfırlamadan sonra önce `CLAUDE.md` ve `DEVIR.md` okunur, sonra git durumuna ve dosyaların gerçek hâline bakılır. Dosya ile kod çelişirse kod doğrudur. BAŞARISIZ yazan yol yeni bir kanıt yoksa tekrar denenmez.
- Yönetici, ajanları sıfırlamadan önce `DEVIR.md`'lerinin tam olduğunu kontrol eder. Yöneticinin sohbetini sahip sıfırlar.
