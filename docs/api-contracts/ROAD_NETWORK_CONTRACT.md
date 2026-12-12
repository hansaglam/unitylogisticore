# ROAD_NETWORK_CONTRACT — İ2 Türkiye haritası

12 Aralık 2026. Türkiye'nin 81 il merkezi kataloğu ve karayolu koridor ağı. Mesafe, sürüş süresi, yakıt ve kazanç bu ağdan **backend'de** hesaplanır; istemci yalnız çizer ve gösterir. Ağ yalnız Türkiye içidir ve yalnız karayolu (ROAD) içindir (CLAUDE.md ilk aşama kuralı).

## Kaynak ve üretim

- Üretici: `backend/tools/geo/generate_tr_geo.py` (Python standart kütüphanesi). İndirmeler ve komut: `backend/tools/geo/README.md`. Çıktı aynı girdilerle aynıdır (deterministik).
- Şehir koordinatları ve nüfus: Natural Earth 10m populated places (kamu malı; 72 il). Natural Earth'te olmayan 9 il merkezi (Aksaray, Bayburt, Şırnak, Bartın, Ardahan, Iğdır, Yalova, Osmaniye, Düzce) ve 7 kavşak (Gebze, Pozantı, Sivrihisar, Bozüyük, Gerede, Tosya, Merzifon): OpenStreetMap `place` düğümleri (ODbL, © OpenStreetMap katkıcıları).
- Koridor geometrisi ve uzunluğu: Natural Earth 10m roads (kamu malı) üzerinde en kısa yol. Natural Earth'te doğrudan yolu olmayan koridorlar `geometrySource:"estimated_great_circle"` (büyük daire × 1,25, düz çizgi) olarak işaretlidir; nedeni `estimateReason` alanındadır.
- Koridor listesi, otoyol bayrağı (KGM otoyol listesi: O-3, O-4, O-5, O-21, O-31, O-51, O-52, O-53, O-54) ve dağ geçidi bayrağı üreticide elle yazılmış listedir.
- Euro Truck Simulator 2 verisi ya da görseli kullanılmaz. Lisans satırları: [docs/assets-lisanslar.md](../assets-lisanslar.md).

## Kimlikler

- Şehir: `tr-<plaka 2 hane>-<ascii ad>` (ör. `tr-06-ankara`, `tr-34-istanbul`, `tr-46-kahramanmaras`). Kalıcıdır; ad değişse de kimlik değişmez.
- Kavşak: `tr-j-<ad>` (ör. `tr-j-gebze`). Kavşaklar sözleşme çıkışı/varışı olamaz, yalnız yol üstündedir.
- Koridor (kenar): `e-<uç>-<uç>`; uç = il plakası ya da kavşak adı (ör. `e-06-71`, `e-34-gebze`). Yönsüzdür.
- Rota: `rt-<çıkış plakası>-<varış plakası>-shortest` (ör. `rt-06-34-shortest`). İ3 alternatif rotaları aynı kalıpla `-fastest`, `-nomotorway` ekler; yolda rota değiştirmede `<çıkış>` yerine son geçilen düğüm (il plakası ya da kavşak adı) gelir: `rt-gerede-34-fastest`. Ayrıntı: [ROUTE_CHOICE_CONTRACT](ROUTE_CHOICE_CONTRACT.md).
- Eski 8 şehir kimliği (`ankara`, `istanbul`, `izmir`, `bursa`, `antalya`, `adana`, `diyarbakir`, `trabzon`) katalogda `legacyId` olarak durur. Eski sözleşme ve teslimatlar eski kimliklerle okunmaya devam eder; yeni sözleşmeler yalnız yeni kimlikleri kullanır. Tesis kaydı (`facility/state.facilityCityId:"ankara"`) değişmez; depo bonusu ve günlük görevlerin şehir eşleşmesi `legacyId` üzerinden yeni kimliğe çevrilerek yapılır.

## İstemci kopyası (repo kökü `data/geo/`)

`data/geo/tr-cities.json` (`version:"lc_tr_cities_v1"`):

| Alan | Tip | Anlam |
| --- | --- | --- |
| `schemaVersion` | 1 | |
| `attribution` | `{naturalEarth, openStreetMap}` | Künye ekranına girecek atıf metinleri |
| `populationTiers` | `[{tier, minPopulation}]` | 1: ≥ 1.000.000, 2: ≥ 300.000, 3: ≥ 100.000, 4: diğerleri |
| `regions` | `[{id, name:{tr,en,de}}]` | 7 coğrafi bölge: `marmara`, `ege`, `akdeniz`, `ic_anadolu`, `karadeniz`, `dogu_anadolu`, `guneydogu_anadolu` |
| `cities[]` | 81 öğe, plaka sırasıyla | |
| `cities[].id` | string | `tr-06-ankara` |
| `cities[].plate` | string | `"06"` |
| `cities[].name` | `{tr,en,de}` | İl adı. en/de yalnız İstanbul'da farklıdır (`Istanbul`) |
| `cities[].centre` | string | İl merkezi adı (Hatay → Antakya, Kocaeli → İzmit, Sakarya → Adapazarı) |
| `cities[].region` | string | Bölge kimliği |
| `cities[].lat`, `lon` | number | WGS84, 5 ondalık |
| `cities[].populationTier` | 1–4 | Haritada küçük adları gizlemek için |
| `cities[].population` | integer | Kademenin dayandığı kaynak sayı (Natural Earth `POP_MAX` ya da OSM `population`) |
| `cities[].source` | `{coordinates, population, ref}` | Verinin kaynağı (ör. `natural_earth_10m_populated_places`, `openstreetmap_place_node`, `node/26482228`) |
| `cities[].iconDescription` | string | Yer tutucu; İ5'te gerçek simge seçimiyle dolar |
| `cities[].legacyId` | string \| null | Eski 8 şehir kimliği |

`data/geo/tr-roads.json` (`version:"lc_tr_roads_v1"`, `cityCatalogVersion:"lc_tr_cities_v1"`):

| Alan | Tip | Anlam |
| --- | --- | --- |
| `speedsKmh` | `{motorway:85, state_road:70, mountain_pass:55}` | Tır hızları; sürüş süresi bunlarla hesaplanır |
| `polylineFormat` | string | `[lon, lat]` WGS84, Douglas-Peucker 0,01° (~1 km) |
| `junctions[]` | `{id, name, lat, lon, source}` | Kavşak düğümleri |
| `edges[].id`, `a`, `b` | string | Koridor ve uçları (şehir ya da kavşak kimliği) |
| `edges[].lengthKm` | integer | Koridor uzunluğu |
| `edges[].roadClass` | `"motorway"` \| `"state_road"` | Otoyol ya da devlet yolu |
| `edges[].motorway` | bool | `roadClass == "motorway"` |
| `edges[].mountainPass`, `passName` | bool, string \| null | Bilinen dağ geçidi (ör. Kop, Zigana, Bolu Dağı) |
| `edges[].driveMinutes` | integer | `ceil(lengthKm × 60 / hız)`; geçitli koridorda geçit hızı |
| `edges[].geometrySource` | string | `natural_earth_10m_roads` ya da `estimated_great_circle` |
| `edges[].estimateReason` | string \| null | Tahmin edilen koridorun nedeni |
| `edges[].neExpresswayShare`, `greatCircleKm` | number | Bilgi amaçlı (kontrol için) |
| `edges[].polyline` | `[[lon, lat], ...]` | `a` ucundan `b` ucuna çizim çizgisi |

İstemci bu iki dosyayı haritaya bake eder. Bir sözleşmenin rotasını çizmek için yanıttaki `routing.edgeIds` sırasıyla bu `edges[].polyline`'ları birleştirir (gerekirse ters çevirir: rota `nodeIds` sırasını da verir).

## Backend kopyası

- `backend/functions/src/trGeoData.ts` üreticiden gelir (çizgisiz). `backend/functions/src/roadNetworkModel.ts` bundan Firestore belgesini kurar: `v2RoadNetworkCatalog/lc_tr_roads_v1`.
- Belge kısa satırlarla tutulur (Firestore/kanonik JSON düğüm sınırı 2048): `cities: ["tr-06-ankara|06|ic_anadolu|1|3992918|3286245|ankara", ...]`, `junctions: ["tr-j-gebze|4080067|2943177", ...]`, `edges: ["e-06-71|tr-06-ankara|tr-71-kirikkale|76|state_road|0", ...]`, `speedsKmh`.
- Belge değişmez sürümdür; seed içerik farklıysa yazmaz. Sözleşme üretimi belgeyi okur ve kaynak koddaki özetle (sha256) karşılaştırır; fark varsa `FAILED_PRECONDITION`.
- En kısa yol: uzunluğa göre Dijkstra; eşit uzunlukta kimlik sırası belirler (deterministik). Kavşaklar ara düğüm olabilir.

## Spot kontrolü (lc_tr_roads_v1)

| Çift | Ağ km | Referans |
| --- | --- | --- |
| Ankara–İstanbul | 478 | ~450 (KGM 453) |
| İstanbul–İzmir | 486 | ~480 (O-5, Osmangazi Köprüsü) |
| Ankara–Erzurum | 865 | ~880 (KGM 878) |

Eski ağdaki 28 KGM il merkezi çiftiyle ortalama sapma %6,0. Büyük sapmalar: İstanbul–Bursa (152 / KGM 244) ve İstanbul–İzmir (486 / KGM 566) KGM tablosunun Osmangazi Köprüsü'nü kullanmamasından; Ankara–İzmir +%10 Natural Earth'te Manisa–Uşak arasının eksikliğinden. Tam tablo: `docs/backend/I2_TURKIYE_HARITASI.md`.
