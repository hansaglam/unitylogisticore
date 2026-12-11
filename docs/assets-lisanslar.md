# Varlık lisansları

Oyuna giren her model, doku, ses ve yazı tipi bu tabloya yazılır. Tablo, mağaza gönderimi öncesinde lisans kontrolünün tek kaynağıdır.

Kurallar:

- Yalnız ticari kullanıma izin veren lisanslar kabul edilir. **CC0 tercih edilir.** CC-BY gibi atıf isteyen lisanslarda atıf metni "Not" sütununa yazılır ve oyunun künye ekranına eklenir.
- Ücretli paket kullanılmaz. "Yalnız kişisel kullanım", "ticari olmayan" (NC) veya "türev yasak" (ND) lisanslı varlıklar eklenmez.
- Gerçek markalara benzeyen model, logo ve kaplama kullanılmaz; markalar kurgusaldır.
- Varlık projeye eklenmeden önce satır yazılır: indirme sayfasının URL'si, lisans adı ve indirme tarihi (YYYY-AA-GG) birlikte.

## Şu an kullanılanlar

v2.0 tesis sahnesi Unity'nin yerleşik primitive'lerinden (Cube, Plane, Quad, Cylinder), koddan üretilen mesh'lerden ve 12 Aralık'tan beri ProBuilder ile ürettiğimiz kendi low-poly modellerimizden oluşur. Dışarıdan alınan tek varlık, arayüzün ikon setidir (Google Material Symbols).

| Varlık | Kaynak | URL | Lisans | Tarih | Not |
| --- | --- | --- | --- | --- | --- |
| Tesis yer tutucuları (zemin, depo, rampa, bekleme alanı, tır) | Unity yerleşik primitive'leri | — | Unity Editor'ün parçası; ayrı varlık değil | 2026-12-08 | `FacilitySceneSetup` ile koddan üretilir |
| Tesis ızgara çizgileri | Kendi kodumuz (`FacilityGridView`) | — | Proje kodu | 2026-12-08 | Çalışma anında üretilen mesh |
| Tesis çim dokusu (128×128, döşenebilir) | Kendi kodumuz (`FacilityGroundTextures`) | — | Proje kodu | 2026-12-10 | `FacilitySceneSetup` kurulum menüsü `Assets/Game/Facility/Generated/FacilityGrass.png` olarak üretir; dış varlık yok |
| Tesis konveyör bandı dokusu (16×16, döşenebilir) | Kendi kodumuz (`FacilityGroundTextures.BeltPixels`) | — | Proje kodu | 2026-12-09 | `FacilitySceneSetup` kurulum menüsü `Assets/Game/Facility/Generated/FacilityConveyorBelt.png` olarak üretir; dış varlık yok |
| Tesis efekt parçacık dokusu (64×64 yumuşak beyaz nokta) ve iki parçacık malzemesi (duman/toz, parlama) | Kendi kodumuz (`FacilityEffectsSetup.SoftDotPixels`) | — | Proje kodu | 2026-12-12 | `FacilityEffectsSetup.Build` (Tesis sahnesi kurulumu) `Assets/Game/Facility/Effects/Generated/FacilitySoftDot.png`, `FacilitySmoke.mat`, `FacilityGlow.mat` olarak üretir; URP Particles/Unlit shader'ı, dış varlık yok |
| Tesis renk ayarı profili (Color Adjustments, White Balance, Vignette) | Kendi kodumuz (`FacilityEffectsSetup.ConfigureProfile`) | — | Proje kodu | 2026-12-12 | `Assets/Game/Facility/Effects/Generated/FacilityPostProfile.asset`; URP'nin yerleşik post-processing bileşenleri, dış varlık yok |
| Tesis süsleri (park etmiş tırlar/dorseler, palet yığınları, çalışanlar, ağaç grupları, rampa kapısı ve dock ışığı) | Unity yerleşik primitive'leri (Cube) | — | Unity Editor'ün parçası; ayrı varlık değil | 2026-12-10 | `FacilitySceneSetup` ve `FacilityStructureModels` ile koddan üretilir |
| Tesis low-poly modelleri: depo binası, bina kanadı, rampa sarmal kapı kanadı, tır kabini, dorse, forklift | Kendi modellerimiz (`FacilityModelBlueprints` + `FacilityModelBuilder`, Unity ProBuilder ile üretilir) | — | Proje kodu ve varlığı | 2026-12-12 | **LogistiCore → Facility → Build Low-Poly Models** menüsü `Assets/Game/Facility/Models/<Slot>.prefab` olarak üretir; dış model/doku yok, tesisin ortak malzemeleri kullanılır |
| Tesis low-poly modelleri, ikinci tur: yüklü palet, başka firmaların tenteli dorsesi ve kamyoneti, üç ağaç (yuvarlak, kozalaklı, kavak), güvenlik kulübesi | Kendi modellerimiz (`FacilityModelBlueprints` + `FacilityModelBuilder`, Unity ProBuilder ile üretilir) | — | Proje kodu ve varlığı | 2026-12-13 | Aynı menü (**LogistiCore → Facility → Build Low-Poly Models**) `Assets/Game/Facility/Models/<Slot>.prefab` olarak üretir (`Pallet`, `CurtainTrailer`, `Van`, `TreeRound`, `TreeConifer`, `TreePoplar`, `Booth`); yedekleri `FacilitySceneSetup` primitive'leri. Dış model/doku yok, tesisin ortak malzemeleri kullanılır; markalar kurgusal, logo yok |
| Tesis inşaat bitiş efekti (iskele çökmesi, yükselme, toz halkası, parlama ve kıvılcımlar) | Kendi kodumuz (`FacilityStructureAppear`, `FacilityEffects`) | — | Proje kodu | 2026-12-13 | Mevcut parçacık dokusu ve malzemeleri (`FacilitySoftDot.png`, `FacilitySmoke.mat`, `FacilityGlow.mat`); yeni varlık yok |
| ProBuilder paketi (`com.unity.probuilder` 6.1.2) | Unity Technologies, Unity Registry | https://docs.unity3d.com/Packages/com.unity.probuilder@6.1/manual/index.html | Unity Companion License (Unity paketleri) | 2026-12-12 | Modelleri üreten editör aracı (sahibin 12 Aralık kararı). Unity 6000.3'ün doğruladığı sürüm; `Packages/manifest.json` |
| Arayüz ikonları (alt menü, üst bar, harita, paneller, personel, filo, duyuru, günlük ödüller, Şirket Puanı): 37 ikon | Google Material Symbols, Rounded stil, dolu (fill 1), 24 px kaynak | https://github.com/google/material-design-icons (`symbols/web/<ad>/materialsymbolsrounded/<ad>_fill1_24px.svg`); https://fonts.google.com/icons | Apache License 2.0 (https://www.apache.org/licenses/LICENSE-2.0) | 2026-12-08 (badge, person_add, groups, build, my_location, campaign: 2026-12-10; paid: 2026-12-09, Altın yuvasında toll yerine; redeem, emoji_events: 2026-12-11) | `Assets/Game/UI/Resources/Icons/*.png`. SVG'ler beyaz dolgu ile 96×96 PNG'ye dönüştürüldü, başka değişiklik yok. Apache 2.0 ticari kullanıma izin verir; lisans metni ve bildirim, oyunun açık kaynak lisansları/künye ekranına eklenmeli. Kullanılan adlar `UiIcons` sınıfında. |

## Şablon

Yeni varlık eklerken aşağıdaki satırı kopyalayın:

| Varlık | Kaynak | URL | Lisans | Tarih | Not |
| --- | --- | --- | --- | --- | --- |
| _ör. Çekici modeli A_ | _ör. Kenney / Quaternius / kendi modelimiz_ | _indirme sayfası_ | _ör. CC0 1.0_ | _YYYY-AA-GG_ | _dosya yolu, değişiklikler, gerekiyorsa atıf metni_ |
