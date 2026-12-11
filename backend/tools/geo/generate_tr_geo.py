#!/usr/bin/env python3
"""Generates the Türkiye city catalog and road corridor graph (İ2).

Python 3 standard library only. Downloaded files are untrusted DATA: they are only parsed as JSON, never executed.
Run with `python3 -I` from outside the download folder and pass every input path as an argument:

  python3 -I backend/tools/geo/generate_tr_geo.py \
    --roads <dl>/ne_10m_roads.geojson \
    --countries <dl>/ne_10m_admin_0_countries.geojson \
    --places <dl>/ne_10m_populated_places.geojson \
    --osm-centres <dl>/osm-centres.json --osm-junctions <dl>/osm-junctions.json \
    --out-dir . [--report <scratch>/report.md]

Downloads (see backend/tools/geo/README.md):
  Natural Earth 10m roads / admin 0 countries / populated places (public domain), GeoJSON from
  https://github.com/nvkelso/natural-earth-vector (master/geojson).
  OpenStreetMap place nodes (ODbL, (c) OpenStreetMap contributors) through the Overpass API, queries in README.

Writes: data/geo/tr-cities.json, data/geo/tr-roads.json (client copies, with corridor polylines) and
backend/functions/src/trGeoData.ts (backend copy, no polylines). Output is deterministic for the same inputs.
"""
import argparse
import heapq
import json
import math
import os
import sys

CITY_VERSION = "lc_tr_cities_v1"
ROAD_VERSION = "lc_tr_roads_v1"

REGIONS = [
    ("marmara", "Marmara", "Marmara", "Marmararegion"),
    ("ege", "Ege", "Aegean", "Ägäisregion"),
    ("akdeniz", "Akdeniz", "Mediterranean", "Mittelmeerregion"),
    ("ic_anadolu", "İç Anadolu", "Central Anatolia", "Zentralanatolien"),
    ("karadeniz", "Karadeniz", "Black Sea", "Schwarzmeerregion"),
    ("dogu_anadolu", "Doğu Anadolu", "Eastern Anatolia", "Ostanatolien"),
    ("guneydogu_anadolu", "Güneydoğu Anadolu", "Southeastern Anatolia", "Südostanatolien"),
]

# plate, slug, Turkish name, centre (when it differs), region, Natural Earth (NAME, ADM1NAME) or None (OSM), legacy id
PROVINCES = [
    (1, "adana", "Adana", None, "akdeniz", ("Adana", "Adana"), "adana"),
    (2, "adiyaman", "Adıyaman", None, "guneydogu_anadolu", ("Adıyaman", "Adiyaman"), None),
    (3, "afyonkarahisar", "Afyonkarahisar", None, "ege", ("Afyon", "Afyon"), None),
    (4, "agri", "Ağrı", None, "dogu_anadolu", ("Ağrı", "Agri"), None),
    (5, "amasya", "Amasya", None, "karadeniz", ("Amasya", "Amasya"), None),
    (6, "ankara", "Ankara", None, "ic_anadolu", ("Ankara", "Ankara"), "ankara"),
    (7, "antalya", "Antalya", None, "akdeniz", ("Antalya", "Antalya"), "antalya"),
    (8, "artvin", "Artvin", None, "karadeniz", ("Artvin", "Artvin"), None),
    (9, "aydin", "Aydın", None, "ege", ("Aydın", "Aydin"), None),
    (10, "balikesir", "Balıkesir", None, "marmara", ("Balıkesir", "Balikesir"), None),
    (11, "bilecik", "Bilecik", None, "marmara", ("Bilecik", "Bilecik"), None),
    (12, "bingol", "Bingöl", None, "dogu_anadolu", ("Bingöl", "Bingöl"), None),
    (13, "bitlis", "Bitlis", None, "dogu_anadolu", ("Bitlis", "Bitlis"), None),
    (14, "bolu", "Bolu", None, "karadeniz", ("Bolu", "Bolu"), None),
    (15, "burdur", "Burdur", None, "akdeniz", ("Burdur", "Burdur"), None),
    (16, "bursa", "Bursa", None, "marmara", ("Bursa", "Bursa"), "bursa"),
    (17, "canakkale", "Çanakkale", None, "marmara", ("Çanakkale", "Çanakkale"), None),
    (18, "cankiri", "Çankırı", None, "ic_anadolu", ("Çankırı", "Çankiri"), None),
    (19, "corum", "Çorum", None, "karadeniz", ("Corum", "Çorum"), None),
    (20, "denizli", "Denizli", None, "ege", ("Denizli", "Denizli"), None),
    (21, "diyarbakir", "Diyarbakır", None, "guneydogu_anadolu", ("Diyarbakır", "Diyarbakir"), "diyarbakir"),
    (22, "edirne", "Edirne", None, "marmara", ("Edirne", "Edirne"), None),
    (23, "elazig", "Elazığ", None, "dogu_anadolu", ("Elâzığ", "Elazig"), None),
    (24, "erzincan", "Erzincan", None, "dogu_anadolu", ("Erzincan", "Erzincan"), None),
    (25, "erzurum", "Erzurum", None, "dogu_anadolu", ("Erzurum", "Erzurum"), None),
    (26, "eskisehir", "Eskişehir", None, "ic_anadolu", ("Eskişehir", "Eskisehir"), None),
    (27, "gaziantep", "Gaziantep", None, "guneydogu_anadolu", ("Gaziantep", "Gaziantep"), None),
    (28, "giresun", "Giresun", None, "karadeniz", ("Giresun", "Giresun"), None),
    (29, "gumushane", "Gümüşhane", None, "karadeniz", ("Gümüşhane", "Gümüshane"), None),
    (30, "hakkari", "Hakkâri", None, "dogu_anadolu", ("Hakkâri", "Hakkari"), None),
    (31, "hatay", "Hatay", "Antakya", "akdeniz", ("Antakya", "Hatay"), None),
    (32, "isparta", "Isparta", None, "akdeniz", ("Isparta", "Isparta"), None),
    (33, "mersin", "Mersin", None, "akdeniz", ("Icel", "Mersin"), None),
    (34, "istanbul", "İstanbul", None, "marmara", ("Istanbul", "Istanbul"), "istanbul"),
    (35, "izmir", "İzmir", None, "ege", ("İzmir", "Izmir"), "izmir"),
    (36, "kars", "Kars", None, "dogu_anadolu", ("Kars", "Kars"), None),
    (37, "kastamonu", "Kastamonu", None, "karadeniz", ("Kastamonu", "Kastamonu"), None),
    (38, "kayseri", "Kayseri", None, "ic_anadolu", ("Kayseri", "Kayseri"), None),
    (39, "kirklareli", "Kırklareli", None, "marmara", ("Kırklareli", "Kirklareli"), None),
    (40, "kirsehir", "Kırşehir", None, "ic_anadolu", ("Kırşehir", "Kirsehir"), None),
    (41, "kocaeli", "Kocaeli", "İzmit", "marmara", ("İzmit", "Kocaeli"), None),
    (42, "konya", "Konya", None, "ic_anadolu", ("Konya", "Konya"), None),
    (43, "kutahya", "Kütahya", None, "ege", ("Kütahya", "Kütahya"), None),
    (44, "malatya", "Malatya", None, "dogu_anadolu", ("Malatya", "Malatya"), None),
    (45, "manisa", "Manisa", None, "ege", ("Manisa", "Manisa"), None),
    (46, "kahramanmaras", "Kahramanmaraş", None, "akdeniz", ("Kahramanmaraş", "K. Maras"), None),
    (47, "mardin", "Mardin", None, "guneydogu_anadolu", ("Mardin", "Mardin"), None),
    (48, "mugla", "Muğla", None, "ege", ("Muğla", "Mugla"), None),
    (49, "mus", "Muş", None, "dogu_anadolu", ("Muş", "Mus"), None),
    (50, "nevsehir", "Nevşehir", None, "ic_anadolu", ("Nevşehir", "Nevsehir"), None),
    (51, "nigde", "Niğde", None, "ic_anadolu", ("Niğde", "Nigde"), None),
    (52, "ordu", "Ordu", None, "karadeniz", ("Ordu", "Ordu"), None),
    (53, "rize", "Rize", None, "karadeniz", ("Rize", "Rize"), None),
    (54, "sakarya", "Sakarya", "Adapazarı", "marmara", ("Adapazarı", "Sakarya"), None),
    (55, "samsun", "Samsun", None, "karadeniz", ("Samsun", "Samsun"), None),
    (56, "siirt", "Siirt", None, "guneydogu_anadolu", ("Siirt", "Siirt"), None),
    (57, "sinop", "Sinop", None, "karadeniz", ("Sinop", "Sinop"), None),
    (58, "sivas", "Sivas", None, "ic_anadolu", ("Sivas", "Sivas"), None),
    (59, "tekirdag", "Tekirdağ", None, "marmara", ("Tekirdağ", "Tekirdag"), None),
    (60, "tokat", "Tokat", None, "karadeniz", ("Tokat", "Tokat"), None),
    (61, "trabzon", "Trabzon", None, "karadeniz", ("Trabzon", "Trabzon"), "trabzon"),
    (62, "tunceli", "Tunceli", None, "dogu_anadolu", ("Tunceli", "Tunceli"), None),
    (63, "sanliurfa", "Şanlıurfa", None, "guneydogu_anadolu", ("Şanlıurfa", "Sanliurfa"), None),
    (64, "usak", "Uşak", None, "ege", ("Uşak", "Usak"), None),
    (65, "van", "Van", None, "dogu_anadolu", ("Van", "Van"), None),
    (66, "yozgat", "Yozgat", None, "ic_anadolu", ("Yozgat", "Yozgat"), None),
    (67, "zonguldak", "Zonguldak", None, "karadeniz", ("Zonguldak", "Zinguldak"), None),
    (68, "aksaray", "Aksaray", None, "ic_anadolu", None, None),
    (69, "bayburt", "Bayburt", None, "karadeniz", None, None),
    (70, "karaman", "Karaman", None, "ic_anadolu", ("Karaman", "Karaman"), None),
    (71, "kirikkale", "Kırıkkale", None, "ic_anadolu", ("Kırıkkale", "Kinkkale"), None),
    (72, "batman", "Batman", None, "guneydogu_anadolu", ("Batman", "Batman"), None),
    (73, "sirnak", "Şırnak", None, "guneydogu_anadolu", None, None),
    (74, "bartin", "Bartın", None, "karadeniz", None, None),
    (75, "ardahan", "Ardahan", None, "dogu_anadolu", None, None),
    (76, "igdir", "Iğdır", None, "dogu_anadolu", None, None),
    (77, "yalova", "Yalova", None, "marmara", None, None),
    (78, "karabuk", "Karabük", None, "karadeniz", ("Karabük", "Zinguldak"), None),
    (79, "kilis", "Kilis", None, "guneydogu_anadolu", ("Kilis", "Gaziantep"), None),
    (80, "osmaniye", "Osmaniye", None, "akdeniz", None, None),
    (81, "duzce", "Düzce", None, "karadeniz", None, None),
]
# English/German exonyms where they differ from the Turkish name (everything else keeps the Turkish spelling).
EXONYMS = {"istanbul": ("Istanbul", "Istanbul")}

# Junction nodes (OSM place nodes): where corridors meet away from a province centre.
JUNCTIONS = [("gebze", "Gebze"), ("pozanti", "Pozantı"), ("sivrihisar", "Sivrihisar"), ("bozuyuk", "Bozüyük"),
             ("gerede", "Gerede"), ("tosya", "Tosya"), ("merzifon", "Merzifon")]

# Population tier thresholds on the source population figure (Natural Earth POP_MAX, OSM population for OSM centres).
TIERS = [(1, 1000000), (2, 300000), (3, 100000), (4, 0)]

# Corridors: (a, b, motorway, mountain pass name or None). Ids are slugs or "j:<junction>".
# motorway = the corridor runs mostly on an otoyol (KGM motorway list, curated: O-3, O-4, O-5, O-21, O-31, O-51,
# O-52, O-53, O-54); everything else is a state road (devlet yolu). Mountain passes are the well-known ones.
CORRIDORS = [
    ("edirne", "kirklareli", False, None), ("edirne", "istanbul", True, None), ("edirne", "tekirdag", False, None),
    ("edirne", "canakkale", False, None), ("kirklareli", "tekirdag", False, None), ("tekirdag", "istanbul", False, None),
    ("tekirdag", "canakkale", False, None), ("canakkale", "balikesir", False, None), ("canakkale", "izmir", False, None),
    ("istanbul", "j:gebze", True, None), ("j:gebze", "kocaeli", True, None), ("j:gebze", "bursa", True, None),
    ("j:gebze", "yalova", True, None), ("kocaeli", "yalova", False, None), ("yalova", "bursa", False, None),
    ("kocaeli", "sakarya", True, None), ("sakarya", "duzce", True, None), ("duzce", "bolu", True, "Bolu Dağı"),
    ("bolu", "j:gerede", True, None), ("j:gerede", "ankara", True, None), ("duzce", "zonguldak", False, None),
    ("j:gerede", "karabuk", False, None), ("j:gerede", "j:tosya", False, None), ("j:tosya", "kastamonu", False, None),
    ("j:tosya", "j:merzifon", False, None), ("j:merzifon", "amasya", False, None), ("j:merzifon", "samsun", False, None),
    ("j:merzifon", "corum", False, None),
    ("zonguldak", "bartin", False, None), ("bartin", "karabuk", False, None), ("karabuk", "kastamonu", False, None),
    ("kastamonu", "cankiri", False, "Ilgaz"), ("kastamonu", "sinop", False, None), ("sinop", "samsun", False, None),
    ("bursa", "balikesir", True, None), ("balikesir", "manisa", True, None), ("manisa", "izmir", True, None),
    ("bursa", "bilecik", False, None), ("bilecik", "j:bozuyuk", False, None), ("j:bozuyuk", "eskisehir", False, None),
    ("j:bozuyuk", "bursa", False, None), ("j:bozuyuk", "kutahya", False, None), ("bilecik", "sakarya", False, None),
    ("bursa", "kutahya", False, None), ("izmir", "aydin", True, None), ("aydin", "denizli", False, None),
    ("aydin", "mugla", False, None), ("denizli", "mugla", False, None), ("denizli", "usak", False, None),
    ("denizli", "burdur", False, None), ("manisa", "usak", False, None), ("usak", "afyonkarahisar", False, None),
    ("usak", "kutahya", False, None), ("kutahya", "eskisehir", False, None), ("kutahya", "afyonkarahisar", False, None),
    ("eskisehir", "afyonkarahisar", False, None), ("ankara", "j:sivrihisar", False, None),
    ("j:sivrihisar", "eskisehir", False, None), ("j:sivrihisar", "afyonkarahisar", False, None),
    ("afyonkarahisar", "isparta", False, None), ("afyonkarahisar", "konya", False, None), ("isparta", "burdur", False, None),
    ("burdur", "antalya", False, None), ("isparta", "konya", False, None), ("konya", "antalya", False, "Alacabel"),
    ("antalya", "mugla", False, None), ("antalya", "mersin", False, None), ("ankara", "konya", False, None),
    ("ankara", "kirikkale", False, None), ("ankara", "cankiri", False, None), ("ankara", "aksaray", True, None),
    ("konya", "karaman", False, None), ("konya", "aksaray", False, None), ("karaman", "mersin", False, "Sertavul"),
    ("aksaray", "nevsehir", False, None), ("aksaray", "nigde", False, None), ("aksaray", "j:pozanti", True, None),
    ("nigde", "j:pozanti", True, None), ("j:pozanti", "adana", True, "Gülek"), ("j:pozanti", "mersin", True, None),
    ("nigde", "nevsehir", False, None), ("nigde", "kayseri", False, None), ("nevsehir", "kayseri", False, None),
    ("nevsehir", "kirsehir", False, None), ("kirikkale", "kirsehir", False, None), ("kirikkale", "yozgat", False, None),
    ("kirikkale", "corum", False, None), ("cankiri", "corum", False, None), ("corum", "yozgat", False, None),
    ("corum", "amasya", False, None), ("amasya", "samsun", False, None),
    ("amasya", "tokat", False, None), ("samsun", "tokat", False, None), ("samsun", "ordu", False, None),
    ("ordu", "giresun", False, None), ("giresun", "trabzon", False, None), ("trabzon", "rize", False, None),
    ("rize", "artvin", False, None), ("artvin", "ardahan", False, "Cam (Sahara)"), ("ardahan", "kars", False, None),
    ("kars", "igdir", False, None), ("kars", "erzurum", False, None), ("igdir", "agri", False, None),
    ("agri", "erzurum", False, "Tahir"), ("agri", "van", False, None), ("trabzon", "gumushane", False, "Zigana"),
    ("gumushane", "bayburt", False, None), ("bayburt", "erzurum", False, "Kop"),
    ("gumushane", "erzincan", False, "Sakaltutan"), ("giresun", "sivas", False, "Eğribel"),
    ("tokat", "sivas", False, None), ("yozgat", "sivas", False, None), ("yozgat", "kayseri", False, None),
    ("kayseri", "sivas", False, None), ("kayseri", "kahramanmaras", False, None), ("sivas", "erzincan", False, None),
    ("sivas", "malatya", False, None), ("erzincan", "erzurum", False, None), ("erzincan", "tunceli", False, None),
    ("tunceli", "elazig", False, None), ("elazig", "malatya", False, None), ("elazig", "bingol", False, None),
    ("elazig", "diyarbakir", False, None), ("bingol", "mus", False, None), ("bingol", "erzurum", False, None),
    ("mus", "bitlis", False, None), ("bitlis", "van", False, None), ("bitlis", "siirt", False, None),
    ("bitlis", "batman", False, None), ("van", "hakkari", False, "Güzeldere"), ("hakkari", "sirnak", False, None),
    ("siirt", "batman", False, None), ("siirt", "sirnak", False, None), ("batman", "diyarbakir", False, None),
    ("batman", "mardin", False, None), ("diyarbakir", "mardin", False, None), ("mardin", "sirnak", False, None),
    ("diyarbakir", "sanliurfa", False, None), ("mardin", "sanliurfa", False, None),
    ("sanliurfa", "gaziantep", True, None), ("sanliurfa", "adiyaman", False, None), ("adiyaman", "malatya", False, None),
    ("adiyaman", "kahramanmaras", False, None), ("malatya", "kahramanmaras", False, None),
    ("gaziantep", "kahramanmaras", False, None), ("gaziantep", "kilis", False, None), ("gaziantep", "osmaniye", True, None),
    ("gaziantep", "hatay", False, None), ("osmaniye", "adana", True, None), ("osmaniye", "hatay", False, None),
    ("osmaniye", "kahramanmaras", False, None), ("adana", "mersin", True, None),
]

# Neighbouring countries: road vertices inside them are dropped so no corridor can leave Türkiye.
NEIGHBOURS = {"GRC", "BGR", "GEO", "ARM", "AZE", "IRN", "IRQ", "SYR", "CYP", "CYN"}
SNAP_KM = 1.5          # dangling NE line ends within this distance join the nearest vertex
CONNECT_MAX_KM = 25.0  # a centre further than this from any NE vertex is not snapped
DETOUR_LIMIT = 1.8     # NE path longer than this × great-circle falls back to an estimated corridor
ESTIMATE_FACTOR = 1.25  # estimated corridor length = great-circle × this
# Corridors where the NE 10m path is a clear detour (the direct road is missing at this scale): estimated instead.
FORCE_ESTIMATE = {
    ("sakarya", "duzce"): "NE path leaves O-4 (1.7× great-circle)",
    ("edirne", "tekirdag"): "NE lacks the Havsa–Muratlı road (1.7×)",
    ("batman", "diyarbakir"): "NE lacks D370 (1.7×)",
    ("bursa", "bilecik"): "NE lacks the Yenişehir road (1.55×)",
    ("manisa", "usak"): "NE path detours north of D300 (1.4×, KGM Manisa–Uşak ~195 km)",
}
SIMPLIFY_DEG = 0.01    # Douglas-Peucker tolerance for the client polyline (~1 km)
SPOT_CHECKS = [  # (a, b, reference km, reference)
    ("ankara", "istanbul", 450, "task brief ~450 (KGM il merkezi 453)"),
    ("istanbul", "izmir", 480, "task brief ~480 (O-5 via Osmangazi Köprüsü)"),
    ("ankara", "erzurum", 880, "task brief ~880 (KGM 878)"),
]
# KGM il merkezleri arası mesafe (2026-03-03 workbook) already in backend devRouteNetworkV2.ts.
KGM_PAIRS = [
    ("izmir", "istanbul", 566), ("izmir", "ankara", 586), ("izmir", "bursa", 325), ("izmir", "antalya", 447),
    ("istanbul", "ankara", 453), ("istanbul", "bursa", 244), ("istanbul", "antalya", 715), ("ankara", "bursa", 385),
    ("ankara", "antalya", 542), ("bursa", "antalya", 543), ("adana", "ankara", 491), ("adana", "antalya", 550),
    ("adana", "istanbul", 951), ("adana", "izmir", 909), ("adana", "bursa", 856), ("adana", "diyarbakir", 537),
    ("adana", "trabzon", 832), ("diyarbakir", "ankara", 898), ("diyarbakir", "istanbul", 1349),
    ("diyarbakir", "izmir", 1429), ("diyarbakir", "bursa", 1270), ("diyarbakir", "antalya", 1087),
    ("diyarbakir", "trabzon", 610), ("trabzon", "ankara", 733), ("trabzon", "istanbul", 1057),
    ("trabzon", "izmir", 1328), ("trabzon", "bursa", 1065), ("trabzon", "antalya", 1224),
]
SPEEDS_KMH = {"motorway": 85, "state_road": 70, "mountain_pass": 55}


def haversine(a, b):
    lon1, lat1, lon2, lat2 = map(math.radians, (a[0], a[1], b[0], b[1]))
    h = math.sin((lat2 - lat1) / 2) ** 2 + math.cos(lat1) * math.cos(lat2) * math.sin((lon2 - lon1) / 2) ** 2
    return 6371.0088 * 2 * math.asin(math.sqrt(h))


def rings(geometry):
    polys = geometry["coordinates"] if geometry["type"] == "MultiPolygon" else [geometry["coordinates"]]
    return [poly[0] for poly in polys]


def inside(rings_, x, y):
    for ring in rings_:
        hit = False
        j = len(ring) - 1
        for i in range(len(ring)):
            xi, yi = ring[i]
            xj, yj = ring[j]
            if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
                hit = not hit
            j = i
        if hit:
            return True
    return False


def bbox(rings_):
    xs = [p[0] for r in rings_ for p in r]
    ys = [p[1] for r in rings_ for p in r]
    return min(xs), min(ys), max(xs), max(ys)


def city_id(plate, slug):
    return "tr-%02d-%s" % (plate, slug)


def load(path):
    with open(path, "r", encoding="utf-8") as handle:
        return json.load(handle)


def osm_nodes(path):
    out = {}
    for element in load(path)["elements"]:
        if element.get("type") != "node":
            continue
        tags = element.get("tags", {})
        name = tags.get("name")
        if name in out:
            raise SystemExit("duplicate OSM node for %s" % name)
        population = tags.get("population")
        out[name] = {"lat": float(element["lat"]), "lon": float(element["lon"]), "osmId": int(element["id"]),
                     "population": int(population) if population and population.isdigit() else None}
    return out


def build_cities(places, osm):
    by_key = {}
    for feature in places["features"]:
        p = feature["properties"]
        if p.get("ADM0NAME") == "Turkey" or p.get("ADM0_A3") == "TUR":
            by_key[(p["NAME"], p["ADM1NAME"])] = p
    cities = []
    for plate, slug, name_tr, centre, region, ne_key, legacy in PROVINCES:
        if ne_key:
            p = by_key.get(ne_key)
            if p is None:
                raise SystemExit("Natural Earth place missing: %s" % (ne_key,))
            lat, lon, population = float(p["LATITUDE"]), float(p["LONGITUDE"]), int(p["POP_MAX"])
            source = {"coordinates": "natural_earth_10m_populated_places", "population": "natural_earth_pop_max",
                      "ref": "%s/%s" % ne_key}
        else:
            node = osm.get(name_tr)
            if node is None or node["population"] is None:
                raise SystemExit("OSM centre missing: %s" % name_tr)
            lat, lon, population = node["lat"], node["lon"], node["population"]
            source = {"coordinates": "openstreetmap_place_node", "population": "openstreetmap_population_tag",
                      "ref": "node/%d" % node["osmId"]}
        tier = next(t for t, floor in TIERS if population >= floor)
        en, de = EXONYMS.get(slug, (name_tr, name_tr))
        cities.append({
            "id": city_id(plate, slug), "plate": "%02d" % plate, "name": {"tr": name_tr, "en": en, "de": de},
            "centre": centre or name_tr, "region": region, "lat": round(lat, 5), "lon": round(lon, 5),
            "populationTier": tier, "population": population, "source": source,
            "iconDescription": "Placeholder: landmark of %s (chosen in İ5)" % name_tr,
            "legacyId": legacy,
        })
    if len({c["id"] for c in cities}) != 81 or len({c["plate"] for c in cities}) != 81:
        raise SystemExit("expected 81 unique provinces")
    return cities


class RoadGraph:
    def __init__(self):
        self.coords = []
        self.index = {}
        self.adj = {}

    def node(self, c):
        key = (round(c[0], 5), round(c[1], 5))
        found = self.index.get(key)
        if found is None:
            found = len(self.coords)
            self.index[key] = found
            self.coords.append(key)
            self.adj[found] = {}
        return found

    def link(self, a, b, express):
        if a == b:
            return
        km = haversine(self.coords[a], self.coords[b])
        old = self.adj[a].get(b)
        if old is None or km < old[0]:
            self.adj[a][b] = (km, express)
            self.adj[b][a] = (km, express)


def build_graph(roads, countries):
    tur = None
    excluded = []
    for feature in countries["features"]:
        code = feature["properties"].get("ADM0_A3")
        if code == "TUR":
            tur = rings(feature["geometry"])
        elif code in NEIGHBOURS:
            r = rings(feature["geometry"])
            excluded.append((bbox(r), r))
    if tur is None:
        raise SystemExit("Türkiye polygon missing")
    minx, miny, maxx, maxy = bbox(tur)

    def foreign(c):
        for (x0, y0, x1, y1), r in excluded:
            if x0 <= c[0] <= x1 and y0 <= c[1] <= y1 and inside(r, c[0], c[1]):
                return True
        return False

    graph = RoadGraph()
    ends = []
    lines = 0
    for feature in roads["features"]:
        props = feature["properties"]
        if props.get("type") == "Track":
            continue
        geometry = feature["geometry"]
        parts = [geometry["coordinates"]] if geometry["type"] == "LineString" else geometry["coordinates"]
        express = props.get("expressway") == 1
        for part in parts:
            if not any(minx - 0.2 <= c[0] <= maxx + 0.2 and miny - 0.2 <= c[1] <= maxy + 0.2 for c in part):
                continue
            if not any(inside(tur, c[0], c[1]) for c in part):
                continue
            lines += 1
            previous = None
            for c in part:
                if foreign(c):
                    previous = None
                    continue
                current = graph.node(c)
                if previous is not None:
                    graph.link(previous, current, express)
                previous = current
            ends.append(graph.node(part[0]))
            ends.append(graph.node(part[-1]))
    crossings = node_crossings(graph)
    # Join dangling ends (degree 1) to the nearest other vertex within SNAP_KM (NE lines are not always noded).
    grid = {}
    for i, (x, y) in enumerate(graph.coords):
        grid.setdefault((int(x * 20), int(y * 20)), []).append(i)
    joined = 0
    for end in sorted(set(ends)):
        if len(graph.adj[end]) != 1:
            continue
        x, y = graph.coords[end]
        best = None
        for gx in range(int(x * 20) - 1, int(x * 20) + 2):
            for gy in range(int(y * 20) - 1, int(y * 20) + 2):
                for other in grid.get((gx, gy), []):
                    if other == end or other in graph.adj[end]:
                        continue
                    km = haversine(graph.coords[end], graph.coords[other])
                    if km <= SNAP_KM and (best is None or km < best[0]):
                        best = (km, other)
        if best:
            graph.link(end, best[1], False)
            joined += 1
    return graph, lines, joined + crossings


def node_crossings(graph):
    """NE lines often cross without a shared vertex: add a node at every proper crossing, linked to the 4 ends."""
    segments = sorted({(min(u, v), max(u, v)) for u in graph.adj for v in graph.adj[u]})
    grid = {}
    for index, (u, v) in enumerate(segments):
        (x1, y1), (x2, y2) = graph.coords[u], graph.coords[v]
        for gx in range(int(min(x1, x2) * 10), int(max(x1, x2) * 10) + 1):
            for gy in range(int(min(y1, y2) * 10), int(max(y1, y2) * 10) + 1):
                grid.setdefault((gx, gy), []).append(index)
    seen = set()
    added = 0
    for cell in sorted(grid):
        members = grid[cell]
        for i in range(len(members)):
            for j in range(i + 1, len(members)):
                pair = (members[i], members[j])
                if pair in seen:
                    continue
                seen.add(pair)
                (a, b), (c, d) = segments[pair[0]], segments[pair[1]]
                if len({a, b, c, d}) < 4:
                    continue
                (ax, ay), (bx, by) = graph.coords[a], graph.coords[b]
                (cx, cy), (dx, dy) = graph.coords[c], graph.coords[d]
                den = (bx - ax) * (dy - cy) - (by - ay) * (dx - cx)
                if den == 0:
                    continue
                t = ((cx - ax) * (dy - cy) - (cy - ay) * (dx - cx)) / den
                u = ((cx - ax) * (by - ay) - (cy - ay) * (bx - ax)) / den
                if 0 < t < 1 and 0 < u < 1:
                    x = graph.node((ax + t * (bx - ax), ay + t * (by - ay)))
                    express_ab = graph.adj[a][b][1]
                    express_cd = graph.adj[c][d][1]
                    graph.link(a, x, express_ab)
                    graph.link(x, b, express_ab)
                    graph.link(c, x, express_cd)
                    graph.link(x, d, express_cd)
                    added += 1
    return added


def dijkstra(adj, source, target):
    dist = {source: 0.0}
    prev = {}
    heap = [(0.0, source)]
    while heap:
        d, u = heapq.heappop(heap)
        if u == target:
            break
        if d > dist.get(u, math.inf):
            continue
        for v, (w, _) in sorted(adj[u].items()):
            nd = d + w
            if nd < dist.get(v, math.inf):
                dist[v] = nd
                prev[v] = u
                heapq.heappush(heap, (nd, v))
    if target not in dist:
        return None
    path = [target]
    while path[-1] != source:
        path.append(prev[path[-1]])
    return list(reversed(path)), dist[target]


def simplify(points, tolerance):
    if len(points) < 3:
        return points
    keep = [False] * len(points)
    keep[0] = keep[-1] = True
    stack = [(0, len(points) - 1)]
    while stack:
        first, last = stack.pop()
        ax, ay = points[first]
        bx, by = points[last]
        best, index = 0.0, None
        for i in range(first + 1, last):
            px, py = points[i]
            dx, dy = bx - ax, by - ay
            if dx == 0 and dy == 0:
                distance = math.hypot(px - ax, py - ay)
            else:
                t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)))
                distance = math.hypot(px - (ax + t * dx), py - (ay + t * dy))
            if distance > best:
                best, index = distance, i
        if index is not None and best > tolerance:
            keep[index] = True
            stack.append((first, index))
            stack.append((index, last))
    return [p for p, k in zip(points, keep) if k]


def nearest_vertex(graph, lonlat):
    best = None
    for i, c in enumerate(graph.coords):
        if abs(c[0] - lonlat[0]) > 0.5 or abs(c[1] - lonlat[1]) > 0.5:
            continue
        if not graph.adj[i]:
            continue
        km = haversine(c, lonlat)
        if best is None or km < best[0]:
            best = (km, i)
    return best


def build_corridors(graph, nodes):
    snapped = {}
    for node_id, node in nodes.items():
        hit = nearest_vertex(graph, (node["lon"], node["lat"]))
        snapped[node_id] = hit if hit and hit[0] <= CONNECT_MAX_KM else None
    edges = []
    for a_key, b_key, motorway, pass_name in CORRIDORS:
        a, b = nodes[a_key], nodes[b_key]
        a_ll, b_ll = (a["lon"], a["lat"]), (b["lon"], b["lat"])
        great = haversine(a_ll, b_ll)
        result = None
        reason = FORCE_ESTIMATE.get((a_key, b_key))
        if reason is None and snapped[a_key] and snapped[b_key]:
            found = dijkstra(graph.adj, snapped[a_key][1], snapped[b_key][1])
            if found:
                path, km = found
                total = km + snapped[a_key][0] + snapped[b_key][0]
                if total > great * DETOUR_LIMIT:
                    reason = "NE path %.2f× great-circle" % (total / great)
                else:
                    points = [a_ll] + [graph.coords[i] for i in path] + [b_ll]
                    express = sum(graph.adj[u][v][0] for u, v in zip(path, path[1:]) if graph.adj[u][v][1])
                    result = ("natural_earth_10m_roads", total, points, express / km if km else 0.0)
        if result is None:
            reason = reason or "no NE path"
            result = ("estimated_great_circle", great * ESTIMATE_FACTOR, [a_ll, b_ll], 0.0)
        source, km, points, express_share = result
        line = [[round(x, 4), round(y, 4)] for x, y in simplify(points, SIMPLIFY_DEG)]
        road_class = "motorway" if motorway else "state_road"
        edges.append({
            "id": "e-%s-%s" % (a["short"], b["short"]), "a": a["id"], "b": b["id"], "lengthKm": max(1, int(round(km))),
            "roadClass": road_class, "motorway": motorway, "mountainPass": pass_name is not None, "passName": pass_name,
            "geometrySource": source, "estimateReason": reason if source != "natural_earth_10m_roads" else None,
            "neExpresswayShare": round(express_share, 2), "greatCircleKm": round(great, 1),
            "polyline": line,
        })
    return edges


def edge_minutes(edge):
    speed = SPEEDS_KMH["mountain_pass"] if edge["mountainPass"] else SPEEDS_KMH[edge["roadClass"]]
    return int(math.ceil(edge["lengthKm"] * 60 / speed))


def shortest(edges, source, target):
    adj = {}
    for e in edges:
        adj.setdefault(e["a"], {})[e["b"]] = (e["lengthKm"], None)
        adj.setdefault(e["b"], {})[e["a"]] = (e["lengthKm"], None)
    found = dijkstra(adj, source, target)
    return None if found is None else (found[1], found[0])


def ts_string(value):
    return json.dumps(value, ensure_ascii=False)


def write_ts(path, cities, junctions, edges):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    lines = [
        "// GENERATED by backend/tools/geo/generate_tr_geo.py — do not edit by hand. Sources: docs/assets-lisanslar.md.",
        "// Natural Earth (public domain) and OpenStreetMap (ODbL, (c) OpenStreetMap contributors).",
        "/* eslint-disable */",
        "export const TR_CITY_CATALOG_VERSION = %s;" % ts_string(CITY_VERSION),
        "export const TR_ROAD_NETWORK_VERSION = %s;" % ts_string(ROAD_VERSION),
        "/** [id, plate, region, populationTier, latE5, lonE5, legacyId] */",
        "export const TR_CITY_ROWS: ReadonlyArray<readonly [string, string, string, number, number, number, string | null]> = [",
    ]
    for c in cities:
        lines.append("  [%s, %s, %s, %d, %d, %d, %s]," % (ts_string(c["id"]), ts_string(c["plate"]), ts_string(c["region"]),
                     c["populationTier"], int(round(c["lat"] * 1e5)), int(round(c["lon"] * 1e5)),
                     "null" if c["legacyId"] is None else ts_string(c["legacyId"])))
    lines.append("];")
    lines.append("/** [id, latE5, lonE5] */")
    lines.append("export const TR_JUNCTION_ROWS: ReadonlyArray<readonly [string, number, number]> = [")
    for j in junctions:
        lines.append("  [%s, %d, %d]," % (ts_string(j["id"]), int(round(j["lat"] * 1e5)), int(round(j["lon"] * 1e5))))
    lines.append("];")
    lines.append("/** [id, a, b, lengthKm, roadClass, mountainPass] */")
    lines.append("export const TR_ROAD_ROWS: ReadonlyArray<readonly [string, string, string, number, \"motorway\" | \"state_road\", boolean]> = [")
    for e in edges:
        lines.append("  [%s, %s, %s, %d, %s, %s]," % (ts_string(e["id"]), ts_string(e["a"]), ts_string(e["b"]), e["lengthKm"],
                     ts_string(e["roadClass"]), "true" if e["mountainPass"] else "false"))
    lines.append("];")
    lines.append("export const TR_SPEEDS_KMH = { motorway: %d, state_road: %d, mountain_pass: %d } as const;" % (
        SPEEDS_KMH["motorway"], SPEEDS_KMH["state_road"], SPEEDS_KMH["mountain_pass"]))
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(lines) + "\n")


def write_json(path, value):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        json.dump(value, handle, ensure_ascii=False, indent=1)
        handle.write("\n")


def main():
    parser = argparse.ArgumentParser()
    for name in ("--roads", "--countries", "--places", "--osm-centres", "--osm-junctions", "--out-dir"):
        parser.add_argument(name, required=True)
    parser.add_argument("--report")
    args = parser.parse_args()
    osm = osm_nodes(args.osm_centres)
    osm_junctions = osm_nodes(args.osm_junctions)
    cities = build_cities(load(args.places), osm)
    junctions = []
    for slug, name in JUNCTIONS:
        node = osm_junctions.get(name)
        if node is None:
            raise SystemExit("OSM junction missing: %s" % name)
        junctions.append({"id": "tr-j-%s" % slug, "name": name, "lat": round(node["lat"], 5), "lon": round(node["lon"], 5),
                          "source": {"coordinates": "openstreetmap_place_node", "ref": "node/%d" % node["osmId"]}})
    nodes = {}
    for c in cities:
        nodes[c["id"][6:]] = {"id": c["id"], "short": c["plate"], "lat": c["lat"], "lon": c["lon"]}
    for j in junctions:
        nodes["j:" + j["id"][5:]] = {"id": j["id"], "short": j["id"][5:], "lat": j["lat"], "lon": j["lon"]}
    graph, lines, joined = build_graph(load(args.roads), load(args.countries))
    edges = build_corridors(graph, nodes)
    if len({e["id"] for e in edges}) != len(edges):
        raise SystemExit("duplicate corridor")
    # Connectivity: every city reaches Ankara.
    ankara = city_id(6, "ankara")
    unreachable = [c["id"] for c in cities if c["id"] != ankara and shortest(edges, ankara, c["id"]) is None]
    if unreachable:
        raise SystemExit("disconnected: %s" % unreachable)
    for c in cities:
        c["degree"] = sum(1 for e in edges if c["id"] in (e["a"], e["b"]))
    for e in edges:
        e["driveMinutes"] = edge_minutes(e)

    attribution = {
        "naturalEarth": "Made with Natural Earth. Free vector and raster map data @ naturalearthdata.com (public domain).",
        "openStreetMap": "© OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright).",
    }
    city_doc = {
        "schemaVersion": 1, "version": CITY_VERSION, "generator": "backend/tools/geo/generate_tr_geo.py",
        "attribution": attribution,
        "populationTiers": [{"tier": t, "minPopulation": floor} for t, floor in TIERS],
        "regions": [{"id": r[0], "name": {"tr": r[1], "en": r[2], "de": r[3]}} for r in REGIONS],
        "cities": [{k: v for k, v in c.items() if k != "degree"} for c in cities],
    }
    road_doc = {
        "schemaVersion": 1, "version": ROAD_VERSION, "cityCatalogVersion": CITY_VERSION,
        "generator": "backend/tools/geo/generate_tr_geo.py", "attribution": attribution,
        "speedsKmh": SPEEDS_KMH, "polylineFormat": "[lon, lat] WGS84, Douglas-Peucker %.2f°" % SIMPLIFY_DEG,
        "junctions": junctions, "edges": edges,
    }
    write_json(os.path.join(args.out_dir, "data/geo/tr-cities.json"), city_doc)
    write_json(os.path.join(args.out_dir, "data/geo/tr-roads.json"), road_doc)
    write_ts(os.path.join(args.out_dir, "backend/functions/src/trGeoData.ts"), cities, junctions, edges)

    out = ["# İ2 generator report", "", "NE road lines in Türkiye: %d, dangling ends joined: %d" % (lines, joined),
           "Corridors: %d (%d estimated)" % (len(edges), sum(e["geometrySource"] != "natural_earth_10m_roads" for e in edges)), ""]
    out.append("## Estimated corridors")
    for e in edges:
        if e["geometrySource"] != "natural_earth_10m_roads":
            out.append("- %s %s–%s %d km: %s" % (e["id"], e["a"], e["b"], e["lengthKm"], e["estimateReason"]))
    out += ["", "## Spot checks", "", "| Pair | Network km | Reference | Δ |", "| --- | --- | --- | --- |"]
    slug_id = {c["id"][6:]: c["id"] for c in cities}
    for a, b, ref, note in SPOT_CHECKS:
        km, _ = shortest(edges, slug_id[a], slug_id[b])
        out.append("| %s–%s | %d | %d (%s) | %+.1f%% |" % (a, b, km, ref, note, (km - ref) * 100.0 / ref))
    out += ["", "## KGM il merkezi pairs", "", "| Pair | Network km | KGM km | Δ |", "| --- | --- | --- | --- |"]
    deltas = []
    for a, b, ref in KGM_PAIRS:
        km, _ = shortest(edges, slug_id[a], slug_id[b])
        deltas.append(abs(km - ref) * 100.0 / ref)
        out.append("| %s–%s | %d | %d | %+.1f%% |" % (a, b, km, ref, (km - ref) * 100.0 / ref))
    out.append("")
    out.append("Mean |Δ| %.1f%%, max |Δ| %.1f%%" % (sum(deltas) / len(deltas), max(deltas)))
    out += ["", "## Corridor detail", "", "| Edge | km | great-circle | NE expressway share | source |", "| --- | --- | --- | --- | --- |"]
    for e in edges:
        out.append("| %s | %d | %.0f | %.2f | %s |" % (e["id"], e["lengthKm"], e["greatCircleKm"], e["neExpresswayShare"], e["geometrySource"]))
    text = "\n".join(out) + "\n"
    if args.report:
        with open(args.report, "w", encoding="utf-8") as handle:
            handle.write(text)
    sys.stdout.write("\n".join(out[:40]) + "\n")


if __name__ == "__main__":
    main()
