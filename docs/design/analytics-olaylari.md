# Analitik olayları (v2.0 temel set)

Durum (9 Aralık): İstemcide paket eklemeden bir analitik cephesi var. Firebase Analytics paketi kurulmadı; kurulumu sahibin onayını bekliyor (EDM/native SDK değişir). Şu an olaylar yalnız istemci içinde kaydedilir:

- Release oyuncu: `NoOpAnalyticsSink` — olay atılır, hiçbir yere gitmez.
- Editör ve development build: `DebugAnalyticsSink` — son 128 olayı bellekte tutar, Play modunda `GameLog.Info` ile `[Analytics]` satırı basar (release'de derlenmez).
- Testler: `AppAnalytics.InstallDebugForTests()` ile kendi bellek sink'ini takar, `AppAnalytics.Restore()` ile söker.

Kod: `Assets/Game/UI/Analytics/` — `IAnalyticsSink`, `AnalyticsEvent`/`AnalyticsParam`, `AnalyticsEvents` (statik durum tutmayan API; testte `new AnalyticsEvents(sink, hafıza, saat)`), `AppAnalytics` (uygulamanın örneği; store'lar gibi her yüklemede sıfırlanır, MonoBehaviour/yönetici nesnesi yok).

## Kurallar

- Olay ve parametre adları snake_case, en çok 40 karakter, `firebase_`/`google_`/`ga_` ile başlamaz.
- Kişisel veri yok: UID, token, e-posta, cihaz kimliği, şirket adı gönderilmez.
- Para float değil: her tutar backend'in gönderdiği **minor unit** tam sayısıdır (15000.00 LGC = 1500000). Bilinmeyen tutar `-1`.
- Parametre türleri yalnız tam sayı (`long`; bayraklar 0/1) veya en çok 100 karakter metin.
- Olaylar yalnız oyuncunun gördüğünü ya da istediğini (intent) bildirir; hiçbir karar vermez. Sink hata atarsa ekran etkilenmez (hata loglanır).
- Olaylar dokunma/ekran açılışı anında üretilir, `Update` içinde değil.

## Olaylar

| Olay | Ne zaman | Parametreler |
| --- | --- | --- |
| `session_start` | Uygulama her açılışta bir kez (ilk sahne yüklendikten sonra) | `first_session` (1 = bu cihazda ilk oturum) |
| `session_return` | `session_start` ile, cihazda önceki oturum varsa | `days_since_last`: son oturumdan bu yana tam gün, UTC+3 gün sınırıyla (0 = aynı gün; saat geri alınırsa 0) |
| `tutorial_step` | İlk oyun rehberinde bir adım görünür olunca | `step` (1'den), `step_count`, `tab` (`world_map`/`facility`/`contracts`/`fleet`/`company`), `replay` (Ayarlar'dan yeniden açıldıysa 1) |
| `tutorial_complete` | Son adımda "Hadi başlayalım" | `step_count`, `replay` |
| `tutorial_skip` | "Geç" ile kapatılınca | `step` (1'den), `step_count`, `replay` |
| `contract_accept_intent` | Sözleşme ayrıntısında Kabul'e basılınca | `cargo_id`, `cold_chain` (0/1), `reward_minor`, `sent` (komut gönderildiyse 1; LIVE_HOLD/oturumsuz/işlem sürerken 0) |
| `delivery_result_view` | Teslimat sonuç kartı açılınca (aynı kart yeniden çizilince tekrar sayılmaz) | `cargo_id`, `cold_chain`, `reward_minor` (brüt), `net_minor` (yoksa -1), `company_score` (Şirket Puanı katkısı; yoksa -1) |
| `build_place_intent` | İnşa modunda geçerli yerde "Yerleştir" | `structure_type` (`extra_ramp`, `cold_room` …), `demo` (0/1) |
| `daily_open` | Şirket'te Günlük ödüller ekranı açılınca | `demo`, `streak_day` (okuma yoksa -1) |
| `level_up_view` | Seviye atlama penceresi görünür olunca | `level`, `unlock_count`, `demo` |
| `reward_view` | Ödül penceresi görünür olunca | `source` (`delivery`/`daily_login`/`daily_quest`/`construction`/`other`), `reward_minor`, `currency` (ISO kodu, ör. `LGC`), `xp` (bilinmiyorsa -1), `demo` |
| `screen_view` | Alt menüde bir sekmeye basılınca | `screen_name` (sekme adı, `tab` ile aynı değerler) |
| `hq_selected` | `selectHeadquarters` başarılı dönünce (Ş9, merkez ekranında Onayla) | `city_id` (katalog id'si, ör. `tr-50-nevsehir`) |
| `city_unlocked` | `unlockCity` başarılı dönünce (Ş10, şehir panelinde Aç) | `city_id`, `ring` (1–4; bilinmiyorsa 0), `price_minor` (backend'in aldığı fiyat, minor unit; bilinmiyorsa -1), `free` (ücretsiz komşuysa 1; Aç ile açılan şehirde 0) |

Ş12 notu (21 Aralık): bu iki olay da diğerleri gibi kaydedilir; `FirebaseAnalyticsSink.SentNames` yalnız `session_start`/`session_return` göndermeye devam eder (10 Aralık kararı). Gönderilip gönderilmeyecekleri canlı geçişte sahiple karar verilir.

Bağlantı noktaları: `AppTutorial` (Open/Next/Skip), `MapJobsView.TryAccept`, `MapContractResultView.Show`, `FacilityBuildPanel.ConfirmPlacement`, `DailyPanel.Open`, `RewardOverlay` (pencere sıradan ekrana gelince), `AppNavigation.ShowTab`, `AppAnalytics` (oturum).

`session_return` için son oturum günü cihazda `PlayerPrefs` içinde tutulur (`logisticore.analytics.last_session_day`); oyun durumu değildir, backend'e gitmez. 1. ve 7. gün geri dönüşü Firebase kendi kohort raporlarıyla da hesaplar; bu olay döngüde nerede bırakıldığını görmek için yardımcıdır.

## Firebase Analytics sink'i sonra nasıl takılır

1. Sahip onayıyla `com.google.firebase.analytics` (13.17.0, diğer Firebase paketleriyle aynı sürüm) `GooglePackages/` + `Packages/manifest.json`'a eklenir; `ProjectSettings/GvhProjectSettings.xml` içindeki Analytics kapatma ayarı açılır; EDM4U çözümü yapılır.
2. `Assets/Game/UI/Analytics/FirebaseAnalyticsSink.cs` yazılır: `IAnalyticsSink.Record` her olayı `FirebaseAnalytics.LogEvent(name, Parameter[])` ile gönderir; tam sayı → `new Parameter(key, long)`, metin → `new Parameter(key, string)`. Float parametre yoktur.
3. Firebase'in ayrılmış adları: `session_start` Firebase tarafından otomatik toplanır ve elle gönderilemez → sink bunu `lc_session_start` olarak gönderir (ya da düşürür). `screen_view` Firebase'in kendi olayıdır; `screen_name` parametresi zaten onun adıyla uyumludur.
4. `AppAnalytics.CreateDefault()` içinde release için `NoOpAnalyticsSink` yerine Firebase sink'i seçilir; yalnız Firebase hazır olduğunda (bağımlılık kontrolü bitince) takılır, öncesindeki olaylar düşer ya da küçük bir kuyrukta bekler.
5. Kimlik: `SetUserId` **çağrılmaz** (UID gönderilmez). Kullanıcı onayı/ATT ve gizlilik metni mağaza gönderiminden önce sahibiyle netleştirilir.
6. Yeni olay eklemek: ad `AnalyticsNames`'e, anahtar `AnalyticsKeys`'e, metot `AnalyticsEvents`'e, satır bu tabloya; `AnalyticsEventsTests` adları ve kişisel veri yasağını denetler.
