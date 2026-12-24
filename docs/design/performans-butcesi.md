# Performans bütçesi (Tesis + dünya haritası)

9 Aralık, 9. gün. Hedef: eski cihazlarda da 60 fps (16,67 ms). Buradaki sayılar **bütçedir, ölçüm değildir**. Cihazda ölçülene kadar böyle kalır. Genel kurallar ve editör profili için `ARCHITECTURE.md` "Performance" ve "Profiling checklist" bölümlerine bakın; bu belge onları Tesis ve harita için somutlaştırır.

## Bütçeler

| Kalem | Bütçe | Bugünkü durum | Nasıl korunuyor |
|---|---|---|---|
| Kare süresi | 16,67 ms; ısınmaya karşı %20 pay: CPU ana iş parçacığı ≤ 10 ms, GPU ≤ 12 ms | Ölçülmedi | Cihaz profili (aşağıda) |
| Her kare GC | **0 B** (sahne yüklendikten sonra) | Tesis animasyon, kamyon döngüsü, rampa kapısı, bariyer, inşa modu: 0 B | `Is.Not.AllocatingGCMemory` testleri |
| Tesis sahnesindeki renderer | ≤ 600 | 463 (9 Aralık sahne dosyası) | `FacilityPerformanceTests` |
| Gölge düşüren renderer | ≤ 300 | 235 | Aynı test |
| Sahne üçgeni | ≤ 20 000 (gölge geçişiyle görünen ≤ 50 000) | Yaklaşık 7 000 (çoğu küp, 9 Aralık); 13 Aralık süs modelleriyle süs kısmı 9 068 (tahmin); 24 Aralık çevre, tel çit, konteyner ve dorselerle sahne dosyası 19 160 idi, görünmeyen yüzler çıkınca (`FacilityUnseenFaces`) beş gelişim aşamasıyla 9 600. **Asıl sınır en kalabalık an için geçerlidir:** 5 rampa, soğuk oda, 8 tır (2'si ziyaretçi), 5 yüklü forklift, 8 çalışan, 2 araba, kapıda 3 tır ve beş aşama birlikte 19 559 | Aynı test ve `TheBusiestMoment_WithEveryTruckMomentAndGrowthStage_StaysInsideTheTriangleBudget`; süs tahmini `FacilityModelBlueprintTests.SceneryModels_StayInsideTheTriangleBudget` |
| Collider | 0 (fizik kullanılmıyor, dokunuşlar düzlem raycast'i) | 0 (zemindeki gereksiz MeshCollider kaldırıldı) | Aynı test |
| Batches (Frame Debugger) | ≤ 150 (ana + gölge geçişi) | Ölçülmedi | Cihazda okunur |
| SetPass calls | ≤ 40 | Ölçülmedi; yaklaşık 40 malzeme var, hepsi asset ve SRP Batcher uyumlu (URP Simple Lit/Unlit) | Malzeme instance'ı yok: test sahnedeki her malzemenin asset olduğunu kontrol eder |
| Doku | Üretilen dokular ≤ 128 px, sıkıştırılmış, mipmap açık, okunamaz | Çim 128 px sıkıştırılmış, bant dokusu küçük | `FacilitySceneSetup.EnsureTexture` |

Notlar:
- Duran sahne (çit, yol, işaretler, süs ağaçlar, park etmiş tırlar, palet yığınları) `BatchingStatic` işaretlidir; hareket edenler (kamyonlar, forklift, çalışanlar, bariyer kolları) değildir. Zemin işaretleri ve ince parçalar gölge düşürmez.
- Oyun sırasında kamyon havuzu bir kez kopyalanır (`FacilityTruckLoopDriver`), inşa edilen rampa ve soğuk oda modelleri yalnız yeni bir okuma geldiğinde kurulur. Kare başına nesne oluşturulmaz.
- Şeffaf geçişler az: inşa hayaleti, bölge ve kapalı alan katmanları yalnız inşa modunda görünür (overdraw yalnız orada).

## Tesis efektleri (12 Aralık)

Egzoz dumanı, toz ve rampa ışığı parlaması (`Assets/Game/Facility/Effects`, `FacilityEffects`). Hepsi yalnız istemcide, görseldir.

| Kalem | Değer | Not |
|---|---|---|
| Parçacık sistemi | 3 (duman, toz, parlama) | Her biri tek draw call; bütün araçlar aynı sistemi paylaşır, parçacıklar koddan `Emit` ile basılır |
| Parçacık sınırı (Yüksek) | Duman 160, toz 96, parlama 8 | Orta'da yarısı; Düşük'te sistemler kapalı |
| Malzeme | 2 asset (duman/toz ortak, parlama additive), 1 doku 64 px | Malzeme instance'ı yok |
| Ekran dışı | Kamera görüş alanı dışındaki araç parçacık basmaz | Viewport testi, ayırma yok |
| Her kare GC | 0 B | Araçlar saniyede bir yeniden kullanılan listelere taranır; `FacilityEffectsTests.Tick_DoesNotAllocate` |
| Renk ayarı (post-processing) | Yalnız Tesis kamerası, Orta ve Yüksek'te | Tesis'in kendi Universal renderer'ı; bloom yok. Haritanın 2D renderer'ı ve pipeline asset'i değişmedi |
| Gölge | Yalnız ana nesneler (bina, rampalar, tırlar, park etmiş tırlar, forklift) | Kurulum diğer süslerin gölgesini kapatır; Orta sert gölge, Düşük gölgesiz |

### İnşaat bitince belirme efekti (13 Aralık)

Tamamlanması alınan (claim) rampa/kanat veya soğuk odada: iskele yere çöker (0,35 sn), bina yerden hafif taşarak yükselir (0,1–0,75 sn, yaklaşık %6 taşma), kenarlarından toz halkası çıkar, tepede parlama ve kıvılcımlar görünür (`FacilityStructureAppear`, `FacilityEffects`). Yalnız inşaat alanından binaya geçişte oynar; sahne açılışında zaten bitmiş bir yapıda veya yeni bir okumada oynamaz.

| Kalem | Değer | Not |
|---|---|---|
| Aynı anda oynayan | En fazla 4 yapı | Sabit dizi; dolunca en ilerideki hemen biter |
| Toz | 28 parçacık (Orta 14) | Mevcut toz sistemi, ek draw call yok |
| Parlama ve kıvılcım | En fazla 2 parlama × (1 + 6 kıvılcım), Orta'da 3 kıvılcım | Mevcut parlama (dock ışığı) sistemi; tavan 8 → 22 parçacık |
| Ölçek | Yalnız yapının kendi model/iskele dönüşümleri | Kök, rampa kapısının eşleştiği rampa ve trafik değişmez |
| Her kare GC | 0 B | `FacilityAppearEffectTests.Tick_WhilePlaying_DoesNotAllocate`, `FacilityEffectsTests.AppearFlash_…` |
| Düşük kalite | Efekt yok, anında geçiş | Oynarken Düşük'e geçilirse 0,5 sn içinde bitmiş hâle gelir |

Ayarlar → Efekt kalitesi (Düşük/Orta/Yüksek) cihazda yerel tercih olarak saklanır. Seçilmediyse cihazdan seçilir: 2,5 GB'tan az bellek veya OpenGL ES 3.0 altı GPU Düşük, 5,5 GB ve 6 çekirdek üstü Yüksek, gerisi Orta (`FacilityEffectsLevels.DefaultFor`).

## Tesis sesi (14 Aralık)

Tır motoru (rölantide alçak, hızlandıkça tiz ve yüksek), geri manevrada geri vites uyarısı, tır durunca bir kez havalı fren, forklift giderken motor sesi, palet bırakılınca palet sesi, rampa kapısı sonuna gelince metal tıkırtı ve depo ortam sesi (`Assets/Game/Facility/Audio`, `FacilityAudio`). Hepsi yalnız istemcidedir; araçların hızı ve durumu görünümlerden okunur, hiçbir şey değiştirilmez. Sesler `Assets/Game/Audio` içindeki dosyalardır, kurulum (`FacilityAudioSetup`) sahneye seri hâlinde bağlar; çalışırken `Resources.Load` yok.

| Kalem | Değer | Not |
|---|---|---|
| Döngü sesi (motor, geri vites, forklift) | En fazla 6 ses aynı anda (Orta 5, Düşük 3) | En önemlileri çalar: geri vites uyarısı motordan, motor forkliftten önce gelir. Çalan bir döngü, başka biri yükseldi diye baştan başlamaz |
| Tek seferlik ses (fren, palet, kapı) | En fazla 4 (Orta 3, Düşük 2) | Fren paletin, palet kapının sesini kesebilir; eşit önemdeki yeni ses düşer |
| Ortam sesi | 1 ses (streaming) | Düşük'te kapalı |
| AudioSource | 11 (6 + 4 + 1), bir kez kurulur | Havuz; kare başına yeni ses kaynağı yok |
| Konum | 2D ses (spatial blend 0), ekrandaki yere göre ses düzeyi ve sağ-sol | Kamera 80 m geride olduğu için gerçek 3D sönüm her şeyi susturur. Ekran ortası tam, kenarlara doğru azalır, ekran dışında susar; uzaklaştırınca biraz kısılır |
| Fren | Her duruşta bir kez | Araç önce 0,9 m/sn üstünde gitmeli, sonra 0,35 sn boyunca durmalı; ileri ve geri arasında sıfırdan geçmek duruş sayılmaz |
| Susma | Tesis etkin sahne değilken, uygulama duraklatılınca, efekt sesi 0 iken | Bu sırada olan duruş sonradan fren çaldırmaz |
| Efekt sesi | Ayarlar → Efekt sesi (`AudioPreferences.SfxVolume`) | `FacilityAudio` kendi `AudioPreferences` örneğini izler: değişiklik olayında hemen, başka örneğin (Ayarlar paneli) yazdığını 0,5 sn içinde okur; 0'da her ses durur |
| Müzikle denge | Ortam sesi müziğin altında | Varsayılan müzik Tesis'te 0,45 (0,75 × 0,6); ortam sesi 0,20–0,26, rölantideki motor 0,27, tam gazda motor 0,45 (ekran ortasında, en yakın zoom'da). Tek seferlik sesler 0,38–0,6 |
| Her kare GC | 0 B | Araçlar saniyede bir yeniden kullanılan listelere taranır; `FacilityAudioTests.Tick_DoesNotAllocate` |
| Düşük kalite | Daha az ses, ortam sesi yok | Ses açık kalır; yalnız kullanıcı efekt sesini kapatınca susar |

## GPU kolları (önce ölçün, sonra değiştirin)

URP asset'i haritayla ortaktır (`Assets/Settings/UniversalRP.asset`): HDR açık, MSAA kapalı, render scale 1, ana ışık gölge haritası 2048, tek kaskad, yumuşak gölge (orta), gölge mesafesi 140 (ortografik kamera 80 m geride olduğu için gerekli). Cihazda GPU süresi 12 ms'yi aşarsa sırayla şunlar denenir: gölge haritası 1024, yumuşak gölgeyi kapat (sert gölge), HDR kapat, render scale 0,85. Her değişiklikten sonra aynı sahne aynı cihazda yeniden ölçülür. Bu ayarlar bugün değiştirilmedi.

## Cihaz profil kontrol listesi (sahip için)

1. **Build:** `LogistiCore → Facility → Setup and Recreate Facility Scene` çalıştırın. Ardından Development Build alın (Autoconnect Profiler açık, Script Debugging ve Deep Profile kapalı). iOS için `MapDeviceBuild` yolu `CLAUDE.md`'de anlatılıyor. Frame Timing Stats'ı yalnız bu oturum için açın (`ARCHITECTURE.md` madde 3).
2. **Cihaz:** Elinizdeki en eski desteklenen telefon (ör. A12 iPhone veya 2019 orta segment Android). Şarjdan çıkarın, parlaklık sabit, 2 dakika ısınsın. Editör FPS'i sayılmaz.
3. **Unity Profiler (USB ile bağlanın):**
   - Senaryolar: (a) dünya haritası boşta, (b) harita kaydırma/yakınlaştırma, (c) Tesis açık, 4 rampa dolu, (d) inşa modu açık, hayalet sürükleniyor.
   - Her senaryoda 300 kare kaydedin. İlk yükleme karelerini atlayın.
   - Okunacaklar: **CPU Main Thread** (medyan ve en kötü %5), **GPU** (Frame Timing), **GC Allocated In Frame** (0 B olmalı), **PlayerLoop** altında en pahalı 5 betik, **Rendering** modülünde Batches, SetPass Calls, Triangles, Shadow Casters, **Memory** modülünde toplam ve doku belleği.
   - CPU ve GPU'dan hangisi kare süresine yakınsa darboğaz odur; diğerini iyileştirmek kareyi hızlandırmaz.
4. **Frame Debugger** (Window → Analysis → Frame Debugger, cihaz seçili): (c) ve (d) senaryolarında bir kare yakalayın. Okunacaklar: toplam draw call; `MainLightShadow` geçişindeki çağrı sayısı; `DrawOpaqueObjects` içinde "SRP Batch" gruplarının sayısı; bir grubun neden bölündüğü ("Why this draw call can't be batched"); şeffaf geçişte kaç çağrı olduğu.
5. **Isınma testi:** Tesis açıkken 15 dakika bırakın. Başta ve sonda kare süresini not edin. Fark %20'yi aşarsa GPU kollarına bakılır.
6. **Kayıt:** Senaryo, cihaz, build türü, medyan ve %95 kare süresi, CPU ms, GPU ms, Batches, SetPass, Triangles ve GC değerlerini bu belgenin altına tarihli bir satır olarak ekleyin. Bütçeyi aşan kalem varsa ilgili ajana iş olarak verin.

## 9. gün denetim özeti

Tesis (sim): kare başına çalışan kodun hepsi zaten tahsissiz ve değişiklik kontrollüydü. Bu gün yapılanlar:
- İnşa modu artık yapıların tamamlanma durumunu her karede değil, yalnız yeni bir tesis okuması gelince kontrol ediyor.
- Hiçbir rampaya denk gelmeyen rampa kapısı, rampaları her kare taramak yerine saniyede bir arıyor.
- Zemindeki kullanılmayan MeshCollider kaldırıldı (sahneyi yeniden kurmak gerekir).

Dünya haritası ve UI (UI ajanının alanı, değiştirilmedi): asıl maliyet, ülke ve su etiket katmanlarıdır. Bunlar kamera hareket etmese de her karede tüm düzeni baştan hesaplıyor. Kameraya erişirken de `GetRootGameObjects` ile her karede yeni bir dizi ayırıyorlar. Ayrıntılar 9. gün sim raporunda.

## Sekme geçişi ve bellek (17 Aralık)

Harita, Tesis ve Şirket'in arkasında yüklü kalır (gizli ve duraklatılmış). Tesis ve Şirket haritanın yanına yüklenir, çıkarken boşaltılır. Geçişin kendisinde çöp toplama ya da varlık taraması çalışmaz. `Resources.UnloadUnusedAssets` yalnız iki yerde çalışır:

- **Haritaya dönüşten sonra, bir kez:** harita ekrana geldikten ve bırakılan ekran boşaltıldıktan sonraki bir karede (`AppNavigation.CleanUpBehindMap`; haritanın alt menüsü her karede sorar). Dokunulan karede, bir ekran yüklenirken ve Tesis ya da Şirket açıkken çalışmaz. Tarama başlamadan yeni bir ekran istenirse geçiş onu beklemez; tarama haritaya bir sonraki dönüşe kalır.
- **Cihaz düşük bellek bildirince** (`Application.lowMemory`).

Windows test derlemesi, 844×390, 12 tur gidiş-dönüş (telefon ölçümü değildir):

| Ölçüm | Eski kod (her geçişte tarama) | Harita yüklü, tarama yok | Harita yüklü, dönüşte tarama (bugünkü) |
|---|---|---|---|
| Haritada toplam bellek, 12 tur boyunca | 106,8 → 107,3 MB | 111,6 → 117,9 MB | 107,5 → 107,9 MB |
| Tesis açıkken toplam bellek (1. → 11. tur) | 92,7 MB | 113,5 → 119,1 MB | 112,7 → 113,0 MB |
| Bellekteki mesh sayısı (haritada, 12 tur) | ölçülmedi | 57 → 345 | 25 → 25 |
| Harita → Tesis, ilk kare | 74 ms | 88 ms | 106 ms |
| Tesis → Harita, ilk kare | 116 ms | 39 ms | 41 ms |
| Harita → Şirket, ilk kare | 61 ms | 73 ms | 72 ms |
| Şirket → Harita, ilk kare | 118 ms | 39 ms | 40 ms |
| Dönüşten sonraki 40 karede en uzun kare | ölçülmedi | ölçülmedi | 18–19 ms (olağan kare 16,7 ms) |

Testler: `MapStaysLoadedPlayModeTests` (20 Tesis turunda mesh ve bellek artmıyor, tarama yolda ve ekran açıkken çalışmıyor), `TabSwitchFeedbackTests`.

### Tesis işi: sahneye gömülü mesh'leri ayrı dosyalara taşı (yapılmadı)

- **Sorun:** `Facility.unity` 40 mesh'i sahne dosyasının içinde tutuyor (ProBuilder `pb_Mesh-*`, `ParkedVehicles_*`, `Trees_*`, `PalletStacks_*`). Unity sahneyi boşaltırken sahneye gömülü nesneleri bellekten atmaz ve sahne her yüklenişte bunların yeni kopyasını oluşturur. Tarama olmadan her Tesis ziyareti oyuncuda 32 mesh, yaklaşık 1,7 MB bırakıyordu (Editor'da 46 mesh, yaklaşık 4,3 MB).
- **Bugünkü çözümün bedeli:** dönüşteki tarama Tesis'in kendi malzeme ve seslerini de bellekten atar, Tesis'e her girişte yeniden yüklenirler. Harita → Tesis ilk karesi bu yüzden bir kare uzadı (88 → 106 ms). `Application.backgroundLoadingPriority` yükseltmek bunu değiştirmedi (denendi, 105 ms).
- **Yapılacak:** Tesis sahnesini kuran araç (`LogistiCore → Facility → Setup and Recreate Facility Scene`) bu mesh'leri `.asset` dosyası olarak kaydetsin (`.meta` ile commit edilir), sahne onlara referans versin. Proje varlığı olan mesh bir kez yüklenir, sonraki ziyaretler aynı kopyayı kullanır; ziyaret başına artış kalmaz.
- **Sonrası:** artış sıfırlanırsa dönüşteki tarama kaldırılır, düşük bellek taraması kalır. Beklenen kazanç: Harita → Tesis ilk karesi 88 ms'ye döner. Beklenen bedel: Tesis'in varlıkları haritadayken de bellekte kalır, yaklaşık 2–4 MB (taramasız ilk ölçüm 111,6 MB, taramalı 107,5 MB; farkın 1,6 MB'ı bir ziyaretin bıraktığı mesh'lerdi).
- **Ölçülecek risk:** oyuncu derlemesinde statik birleştirmenin (static batching) ürettiği birleşik mesh'ler de sahneye gömülür ve dosyaya taşınamaz. Taşımadan sonra 12 turda mesh sayısı hâlâ artıyorsa dönüşteki tarama kalır.
- **Kabul ölçütü:** tarama kapalıyken 20 Tesis turunda mesh sayısı ve toplam bellek sabit; Windows test derlemesinde Harita → Tesis ilk karesi 90 ms altında.
