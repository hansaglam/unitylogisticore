# Türkiye harita verisi üreticisi (İ2)

`generate_tr_geo.py` 81 il merkezi kataloğunu ve karayolu koridor ağını üretir. Yalnız Python standart kütüphanesi. Sözleşme: [ROAD_NETWORK_CONTRACT](../../../docs/api-contracts/ROAD_NETWORK_CONTRACT.md). Lisanslar: [docs/assets-lisanslar.md](../../../docs/assets-lisanslar.md).

Çıktılar (commit'lenir): `data/geo/tr-cities.json`, `data/geo/tr-roads.json` (istemci kopyası, çizgili) ve `backend/functions/src/trGeoData.ts` (backend kopyası, çizgisiz). `backend/tests/roadNetwork.unit.test.mjs` iki kopyanın aynı olduğunu sınar.

## İndirme (güvenilmeyen veri: ayrı, boş bir klasöre; hiçbir şey çalıştırılmaz)

```bash
DL=/some/scratch/dl && mkdir -p "$DL" && cd "$DL"
for f in ne_10m_roads ne_10m_populated_places ne_10m_admin_0_countries; do
  curl -sSL -o $f.geojson "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/$f.geojson"
done
cat > centres.overpassql <<'Q'
[out:json][timeout:60];
area["ISO3166-1"="TR"][admin_level=2]->.tr;
node(area.tr)["place"~"^(city|town)$"]["name"~"^(Aksaray|Bayburt|Şırnak|Bartın|Ardahan|Iğdır|Yalova|Osmaniye|Düzce)$"];
out body;
Q
cat > junctions.overpassql <<'Q'
[out:json][timeout:60];
area["ISO3166-1"="TR"][admin_level=2]->.tr;
node(area.tr)["place"~"^(city|town)$"]["name"~"^(Gebze|Pozantı|Sivrihisar|Bozüyük|Gerede|Tosya|Merzifon)$"];
out body;
Q
curl -sS -A "LogistiCore-geo-generator/1.0" --data-urlencode "data@centres.overpassql" https://overpass-api.de/api/interpreter -o osm-centres.json
curl -sS -A "LogistiCore-geo-generator/1.0" --data-urlencode "data@junctions.overpassql" https://overpass-api.de/api/interpreter -o osm-junctions.json
```

## Üretim (repo kökünden; `-I` ile, girdiler argüman olarak)

```bash
python3 -I backend/tools/geo/generate_tr_geo.py --roads "$DL/ne_10m_roads.geojson" \
  --countries "$DL/ne_10m_admin_0_countries.geojson" --places "$DL/ne_10m_populated_places.geojson" \
  --osm-centres "$DL/osm-centres.json" --osm-junctions "$DL/osm-junctions.json" --out-dir . --report "$DL/report.md"
```

12 Aralık 2026 indirmelerinin SHA-256 değerleri (aynı girdi → aynı çıktı):

| Dosya | SHA-256 |
| --- | --- |
| ne_10m_roads.geojson | `66a0c7b438e92fd124822cc5921cfa11042f48c294ade5e0f03f2c6640fd0248` |
| ne_10m_populated_places.geojson | `9b8e3de09048ef00dfc70357dbb9fa324493f214b5e0ae4daf1aa79a8d10116b` |
| ne_10m_admin_0_countries.geojson | `239eec57ac17f100a11e2536cffc56752c318b50ae765b0918ff7aab4ce8f255` |
| osm-centres.json | `b511887439b765f0bd6712a8cc1f96e5f794627fc4c2a7f93d79af107a146405` |
| osm-junctions.json | `c637cbb13f668e0c1e4c784d11c37bdc5d689ecb44eb5538b65e31d9ad3ea614` |

Overpass yanıtı zaman damgası taşır; OSM düğümleri düzenlenirse koordinat değişebilir. Yeni bir çıktı yeni sürüm kimliği ister (`lc_tr_cities_v2`, `lc_tr_roads_v2`): Firestore belgeleri değişmez.

## Yöntem

1. 81 il plaka sırasıyla üreticide yazılıdır (ad, bölge, Natural Earth eşleşmesi, eski kimlik). 72'si Natural Earth'ten, 9'u OSM'den gelir. Nüfus kademesi kaynak sayıya göre: 1 ≥ 1.000.000, 2 ≥ 300.000, 3 ≥ 100.000, 4 diğerleri. OSM `population` etiketi bazı illerde il toplamıdır (Aksaray, Düzce, Batman bu yüzden kademe 2'de); kademe yalnız ad gösterimi içindir.
2. Natural Earth yolları Türkiye içinde grafa çevrilir: komşu ülke içindeki noktalar atılır, kesişen çizgiler düğümlenir, 1,5 km içindeki açık uçlar birleştirilir.
3. Her koridor (üreticideki liste) iki uç arasında Natural Earth grafında en kısa yoldur. Yol büyük dairenin 1,8 katından uzunsa ya da Natural Earth'te doğrudan yol yoksa (`FORCE_ESTIMATE`) koridor tahmindir: büyük daire × 1,25, düz çizgi. 152 koridorun 25'i tahmindir.
4. Sürüş süresi: otoyol 85, devlet yolu 70, dağ geçidi 55 km/sa.
