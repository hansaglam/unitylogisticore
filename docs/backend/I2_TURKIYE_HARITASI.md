# İ2 — Türkiye haritası (backend ve veri)

12 Aralık 2026, dal `feature/i2-turkiye-haritasi`. Sözleşmeler: [ROAD_NETWORK_CONTRACT](../api-contracts/ROAD_NETWORK_CONTRACT.md), [CONTRACT_CONTRACT](../api-contracts/CONTRACT_CONTRACT.md) "İ2 eki", [DELIVERY_CONTRACT](../api-contracts/DELIVERY_CONTRACT.md) "İ2 eki", [OPERATING_COST_CONTRACT](../api-contracts/OPERATING_COST_CONTRACT.md) "İ2 eki". Üretici: [backend/tools/geo/README.md](../../backend/tools/geo/README.md).

## Özet

- 81 il merkezi (`lc_tr_cities_v1`), 7 kavşak, 152 koridor (`lc_tr_roads_v1`; 23 otoyol, 12 dağ geçidi, 25 tahmini geometri). Ağ bağlıdır; her il Ankara'dan ulaşılabilir.
- Yeni sözleşmeler `lc_dev_contract_v2` ile ağdan üretilir: çıkış/varış ili, en kısa yol, mesafe, sürüş süresi, yakıt/şoför/bakım/otoyol gideri, brüt kazanç, oyun süresi ve XP backend'de hesaplanır ve teklifte pinlenir. Kabulde hepsi yeniden hesaplanır.
- `lc_dev_contract_v1` ve belgeleri değişmedi; eski teklif/sözleşme/teslimatlar aynen çalışır (emülatör testi bunu da sınar).
- Ankara başlangıcı değişmedi: tesis `ankara` kimliğiyle kalır, depo bonusu yeni `tr-06-ankara` çıkışlı işlere uygulanır.

## Dev ekonomisi (aday, İ6 ayarlar)

| Girdi | Değer |
| --- | --- |
| Brüt | `1000 kg × floor(oran × km / 1000)`; bölgesel oran 1500, uzun yol 2000 |
| Yakıt / bakım | 230 / 65 minor per km |
| Otoyol | 60 minor per otoyol km'si |
| Şoför | 10000 minor per sürüş saati |
| Oyun süresi | sürüş dakikası × 600 ms (en az 30 sn, en çok 30 dk) |
| XP | bölgesel 10 + 3/100 km, uzun yol 15 + 4/100 km |

Örnek (seed hesabı, bu şirket/epoch için): Ankara–Amasya 329 km (Kırıkkale, Çorum üzerinden), 284 sürüş dakikası, oyun süresi 2 dk 50 sn, brüt 4930, gider 1443,88, net 3486,12 + depo bonusu %15 522,91 LGC, XP 19. Eski R1 (Ankara–Bursa) net 3100 + 465 bonus, 20 XP idi.

## Mesafe karşılaştırması (üretici raporu)

### Spot kontrolü (görev tanımı)

| Pair | Network km | Reference | Δ |
| --- | --- | --- | --- |
| ankara–istanbul | 478 | 450 (task brief ~450 (KGM il merkezi 453)) | +6.2% |
| istanbul–izmir | 486 | 480 (task brief ~480 (O-5 via Osmangazi Köprüsü)) | +1.2% |
| ankara–erzurum | 865 | 880 (task brief ~880 (KGM 878)) | -1.7% |

### Eski ağdaki KGM il merkezi çiftleri

| Pair | Network km | KGM km | Δ |
| --- | --- | --- | --- |
| izmir–istanbul | 486 | 566 | -14.1% |
| izmir–ankara | 646 | 586 | +10.2% |
| izmir–bursa | 334 | 325 | +2.8% |
| izmir–antalya | 471 | 447 | +5.4% |
| istanbul–ankara | 478 | 453 | +5.5% |
| istanbul–bursa | 152 | 244 | -37.7% |
| istanbul–antalya | 715 | 715 | +0.0% |
| ankara–bursa | 387 | 385 | +0.5% |
| ankara–antalya | 503 | 542 | -7.2% |
| bursa–antalya | 563 | 543 | +3.7% |
| adana–ankara | 489 | 491 | -0.4% |
| adana–antalya | 506 | 550 | -8.0% |
| adana–istanbul | 967 | 951 | +1.7% |
| adana–izmir | 977 | 909 | +7.5% |
| adana–bursa | 876 | 856 | +2.3% |
| adana–diyarbakir | 561 | 537 | +4.5% |
| adana–trabzon | 902 | 832 | +8.4% |
| diyarbakir–ankara | 904 | 898 | +0.7% |
| diyarbakir–istanbul | 1382 | 1349 | +2.4% |
| diyarbakir–izmir | 1538 | 1429 | +7.6% |
| diyarbakir–bursa | 1291 | 1270 | +1.7% |
| diyarbakir–antalya | 1067 | 1087 | -1.8% |
| diyarbakir–trabzon | 559 | 610 | -8.4% |
| trabzon–ankara | 751 | 733 | +2.5% |
| trabzon–istanbul | 1106 | 1057 | +4.6% |
| trabzon–izmir | 1397 | 1328 | +5.2% |
| trabzon–bursa | 1127 | 1065 | +5.8% |
| trabzon–antalya | 1137 | 1224 | -7.1% |

Mean |Δ| 6.0%, max |Δ| 37.7%

### Koridorlar

| Edge | km | great-circle | NE expressway share | source |
| --- | --- | --- | --- | --- |
| e-22-39 | 64 | 55 | 0.36 | natural_earth_10m_roads |
| e-22-34 | 233 | 213 | 0.99 | natural_earth_10m_roads |
| e-22-59 | 136 | 109 | 0.00 | estimated_great_circle |
| e-22-17 | 223 | 170 | 0.00 | natural_earth_10m_roads |
| e-39-59 | 109 | 87 | 0.00 | estimated_great_circle |
| e-59-34 | 148 | 126 | 0.53 | natural_earth_10m_roads |
| e-59-17 | 187 | 132 | 0.00 | natural_earth_10m_roads |
| e-17-10 | 204 | 138 | 0.00 | natural_earth_10m_roads |
| e-17-35 | 286 | 200 | 0.00 | natural_earth_10m_roads |
| e-34-gebze | 60 | 49 | 1.00 | natural_earth_10m_roads |
| e-gebze-41 | 53 | 42 | 0.00 | estimated_great_circle |
| e-gebze-16 | 92 | 73 | 0.00 | estimated_great_circle |
| e-gebze-77 | 26 | 21 | 0.00 | estimated_great_circle |
| e-41-77 | 68 | 57 | 0.99 | natural_earth_10m_roads |
| e-77-16 | 66 | 54 | 1.00 | natural_earth_10m_roads |
| e-41-54 | 51 | 41 | 0.00 | estimated_great_circle |
| e-54-81 | 79 | 63 | 0.00 | estimated_great_circle |
| e-81-14 | 42 | 39 | 0.00 | natural_earth_10m_roads |
| e-14-gerede | 54 | 51 | 0.62 | natural_earth_10m_roads |
| e-gerede-06 | 139 | 112 | 0.91 | natural_earth_10m_roads |
| e-81-67 | 109 | 84 | 0.00 | natural_earth_10m_roads |
| e-gerede-78 | 81 | 56 | 0.00 | natural_earth_10m_roads |
| e-gerede-tosya | 178 | 156 | 0.00 | natural_earth_10m_roads |
| e-tosya-37 | 58 | 47 | 0.00 | natural_earth_10m_roads |
| e-tosya-merzifon | 141 | 121 | 0.00 | natural_earth_10m_roads |
| e-merzifon-05 | 49 | 40 | 0.00 | natural_earth_10m_roads |
| e-merzifon-55 | 107 | 87 | 0.21 | natural_earth_10m_roads |
| e-merzifon-19 | 64 | 58 | 0.00 | natural_earth_10m_roads |
| e-67-74 | 78 | 52 | 0.00 | natural_earth_10m_roads |
| e-74-78 | 81 | 53 | 0.00 | natural_earth_10m_roads |
| e-78-37 | 116 | 101 | 0.00 | natural_earth_10m_roads |
| e-37-18 | 102 | 88 | 0.00 | natural_earth_10m_roads |
| e-37-57 | 180 | 134 | 0.00 | natural_earth_10m_roads |
| e-57-55 | 156 | 129 | 0.10 | natural_earth_10m_roads |
| e-16-10 | 151 | 118 | 0.00 | natural_earth_10m_roads |
| e-10-45 | 139 | 120 | 0.00 | natural_earth_10m_roads |
| e-45-35 | 44 | 33 | 0.08 | natural_earth_10m_roads |
| e-16-11 | 97 | 78 | 0.00 | estimated_great_circle |
| e-11-bozuyuk | 35 | 27 | 0.00 | natural_earth_10m_roads |
| e-bozuyuk-26 | 46 | 44 | 0.00 | natural_earth_10m_roads |
| e-bozuyuk-16 | 100 | 89 | 0.00 | natural_earth_10m_roads |
| e-bozuyuk-43 | 69 | 55 | 0.00 | estimated_great_circle |
| e-11-54 | 108 | 81 | 0.00 | natural_earth_10m_roads |
| e-16-43 | 167 | 114 | 0.00 | natural_earth_10m_roads |
| e-35-09 | 103 | 90 | 0.76 | natural_earth_10m_roads |
| e-09-20 | 136 | 108 | 0.00 | estimated_great_circle |
| e-09-48 | 105 | 84 | 0.00 | estimated_great_circle |
| e-20-48 | 110 | 88 | 0.00 | estimated_great_circle |
| e-20-64 | 152 | 106 | 0.22 | natural_earth_10m_roads |
| e-20-15 | 164 | 106 | 0.20 | natural_earth_10m_roads |
| e-45-64 | 215 | 172 | 0.00 | estimated_great_circle |
| e-64-03 | 118 | 98 | 0.00 | natural_earth_10m_roads |
| e-64-43 | 145 | 93 | 0.00 | natural_earth_10m_roads |
| e-43-26 | 80 | 66 | 0.00 | natural_earth_10m_roads |
| e-43-03 | 103 | 92 | 0.00 | natural_earth_10m_roads |
| e-26-03 | 160 | 116 | 0.00 | natural_earth_10m_roads |
| e-06-sivrihisar | 142 | 125 | 0.13 | natural_earth_10m_roads |
| e-sivrihisar-26 | 99 | 94 | 0.00 | natural_earth_10m_roads |
| e-sivrihisar-03 | 127 | 115 | 0.00 | natural_earth_10m_roads |
| e-03-32 | 150 | 109 | 0.00 | natural_earth_10m_roads |
| e-03-42 | 224 | 194 | 0.03 | natural_earth_10m_roads |
| e-32-15 | 28 | 22 | 0.00 | estimated_great_circle |
| e-15-07 | 115 | 99 | 0.00 | natural_earth_10m_roads |
| e-32-42 | 251 | 171 | 0.07 | natural_earth_10m_roads |
| e-42-07 | 239 | 191 | 0.00 | estimated_great_circle |
| e-07-48 | 263 | 210 | 0.00 | estimated_great_circle |
| e-07-33 | 436 | 349 | 0.27 | natural_earth_10m_roads |
| e-06-42 | 264 | 231 | 0.08 | natural_earth_10m_roads |
| e-06-71 | 76 | 58 | 0.96 | natural_earth_10m_roads |
| e-06-18 | 132 | 99 | 0.00 | natural_earth_10m_roads |
| e-06-68 | 229 | 200 | 0.00 | natural_earth_10m_roads |
| e-42-70 | 112 | 101 | 0.46 | natural_earth_10m_roads |
| e-42-68 | 152 | 147 | 0.04 | natural_earth_10m_roads |
| e-70-33 | 218 | 132 | 0.53 | natural_earth_10m_roads |
| e-68-50 | 75 | 67 | 0.00 | natural_earth_10m_roads |
| e-68-51 | 111 | 73 | 0.00 | natural_earth_10m_roads |
| e-68-pozanti | 161 | 129 | 0.00 | estimated_great_circle |
| e-51-pozanti | 80 | 64 | 0.00 | estimated_great_circle |
| e-pozanti-01 | 99 | 62 | 0.03 | natural_earth_10m_roads |
| e-pozanti-33 | 106 | 73 | 0.39 | natural_earth_10m_roads |
| e-51-50 | 80 | 72 | 0.00 | natural_earth_10m_roads |
| e-51-38 | 132 | 109 | 0.40 | natural_earth_10m_roads |
| e-50-38 | 80 | 68 | 0.36 | natural_earth_10m_roads |
| e-50-40 | 87 | 75 | 0.00 | natural_earth_10m_roads |
| e-71-40 | 112 | 96 | 0.00 | natural_earth_10m_roads |
| e-71-66 | 139 | 110 | 0.00 | natural_earth_10m_roads |
| e-71-19 | 163 | 142 | 0.00 | natural_earth_10m_roads |
| e-18-19 | 159 | 113 | 0.00 | natural_earth_10m_roads |
| e-19-66 | 102 | 79 | 0.00 | natural_earth_10m_roads |
| e-19-05 | 90 | 76 | 0.00 | natural_earth_10m_roads |
| e-05-55 | 127 | 82 | 0.18 | natural_earth_10m_roads |
| e-05-60 | 111 | 73 | 0.00 | natural_earth_10m_roads |
| e-55-60 | 137 | 110 | 0.00 | estimated_great_circle |
| e-55-52 | 159 | 132 | 0.25 | natural_earth_10m_roads |
| e-52-28 | 49 | 45 | 0.00 | natural_earth_10m_roads |
| e-28-61 | 133 | 112 | 0.00 | natural_earth_10m_roads |
| e-61-53 | 76 | 67 | 0.00 | natural_earth_10m_roads |
| e-53-08 | 139 | 110 | 0.00 | natural_earth_10m_roads |
| e-08-75 | 96 | 75 | 0.00 | natural_earth_10m_roads |
| e-75-36 | 85 | 65 | 0.00 | natural_earth_10m_roads |
| e-36-76 | 132 | 111 | 0.00 | natural_earth_10m_roads |
| e-36-25 | 199 | 171 | 0.00 | natural_earth_10m_roads |
| e-76-04 | 142 | 88 | 0.00 | natural_earth_10m_roads |
| e-04-25 | 177 | 152 | 0.00 | natural_earth_10m_roads |
| e-04-65 | 226 | 139 | 0.00 | natural_earth_10m_roads |
| e-61-29 | 90 | 61 | 0.00 | natural_earth_10m_roads |
| e-29-69 | 71 | 67 | 0.00 | natural_earth_10m_roads |
| e-69-25 | 117 | 98 | 0.00 | natural_earth_10m_roads |
| e-29-24 | 134 | 79 | 0.00 | natural_earth_10m_roads |
| e-28-58 | 260 | 173 | 0.05 | natural_earth_10m_roads |
| e-60-58 | 103 | 74 | 0.09 | natural_earth_10m_roads |
| e-66-58 | 220 | 190 | 0.04 | natural_earth_10m_roads |
| e-66-38 | 200 | 134 | 0.08 | natural_earth_10m_roads |
| e-38-58 | 198 | 174 | 0.15 | natural_earth_10m_roads |
| e-38-46 | 265 | 178 | 0.11 | natural_earth_10m_roads |
| e-58-24 | 238 | 210 | 0.05 | natural_earth_10m_roads |
| e-58-44 | 214 | 188 | 0.00 | natural_earth_10m_roads |
| e-24-25 | 192 | 155 | 0.00 | natural_earth_10m_roads |
| e-24-62 | 118 | 71 | 0.00 | natural_earth_10m_roads |
| e-62-23 | 69 | 55 | 0.00 | estimated_great_circle |
| e-23-44 | 107 | 88 | 0.34 | natural_earth_10m_roads |
| e-23-12 | 141 | 112 | 0.07 | natural_earth_10m_roads |
| e-23-21 | 148 | 121 | 0.00 | natural_earth_10m_roads |
| e-12-49 | 110 | 88 | 0.00 | natural_earth_10m_roads |
| e-12-25 | 162 | 134 | 0.00 | natural_earth_10m_roads |
| e-49-13 | 83 | 67 | 0.00 | natural_earth_10m_roads |
| e-13-65 | 153 | 112 | 0.00 | natural_earth_10m_roads |
| e-13-56 | 82 | 53 | 0.00 | natural_earth_10m_roads |
| e-13-72 | 129 | 103 | 0.00 | natural_earth_10m_roads |
| e-65-30 | 182 | 107 | 0.00 | natural_earth_10m_roads |
| e-30-73 | 134 | 113 | 0.00 | natural_earth_10m_roads |
| e-56-72 | 86 | 70 | 0.00 | natural_earth_10m_roads |
| e-56-73 | 87 | 66 | 0.00 | natural_earth_10m_roads |
| e-72-21 | 100 | 80 | 0.00 | estimated_great_circle |
| e-72-47 | 92 | 73 | 0.00 | estimated_great_circle |
| e-21-47 | 90 | 81 | 0.00 | natural_earth_10m_roads |
| e-47-73 | 189 | 153 | 0.00 | natural_earth_10m_roads |
| e-21-63 | 185 | 152 | 0.00 | natural_earth_10m_roads |
| e-47-63 | 194 | 173 | 0.00 | natural_earth_10m_roads |
| e-63-27 | 147 | 126 | 0.31 | natural_earth_10m_roads |
| e-63-02 | 109 | 81 | 0.00 | natural_earth_10m_roads |
| e-02-44 | 83 | 67 | 0.00 | estimated_great_circle |
| e-02-46 | 161 | 119 | 0.00 | natural_earth_10m_roads |
| e-44-46 | 213 | 146 | 0.00 | natural_earth_10m_roads |
| e-27-46 | 89 | 71 | 0.00 | estimated_great_circle |
| e-27-79 | 58 | 46 | 0.00 | natural_earth_10m_roads |
| e-27-80 | 125 | 100 | 0.16 | natural_earth_10m_roads |
| e-27-31 | 198 | 147 | 0.00 | natural_earth_10m_roads |
| e-80-01 | 104 | 83 | 0.00 | estimated_great_circle |
| e-80-31 | 121 | 94 | 0.00 | natural_earth_10m_roads |
| e-80-46 | 120 | 86 | 0.22 | natural_earth_10m_roads |
| e-01-33 | 70 | 66 | 0.55 | natural_earth_10m_roads |

### Tahmini koridorlar

- e-22-59 tr-22-edirne–tr-59-tekirdag 136 km: NE lacks the Havsa–Muratlı road (1.7×)
- e-39-59 tr-39-kirklareli–tr-59-tekirdag 109 km: NE path 2.18× great-circle
- e-gebze-41 tr-j-gebze–tr-41-kocaeli 53 km: NE path 6.65× great-circle
- e-gebze-16 tr-j-gebze–tr-16-bursa 92 km: NE path 3.25× great-circle
- e-gebze-77 tr-j-gebze–tr-77-yalova 26 km: NE path 10.16× great-circle
- e-41-54 tr-41-kocaeli–tr-54-sakarya 51 km: NE path 5.31× great-circle
- e-54-81 tr-54-sakarya–tr-81-duzce 79 km: NE path leaves O-4 (1.7× great-circle)
- e-16-11 tr-16-bursa–tr-11-bilecik 97 km: NE lacks the Yenişehir road (1.55×)
- e-bozuyuk-43 tr-j-bozuyuk–tr-43-kutahya 69 km: NE path 2.23× great-circle
- e-09-20 tr-09-aydin–tr-20-denizli 136 km: NE path 2.78× great-circle
- e-09-48 tr-09-aydin–tr-48-mugla 105 km: NE path 2.87× great-circle
- e-20-48 tr-20-denizli–tr-48-mugla 110 km: NE path 5.15× great-circle
- e-45-64 tr-45-manisa–tr-64-usak 215 km: NE path detours north of D300 (1.4×, KGM Manisa–Uşak ~195 km)
- e-32-15 tr-32-isparta–tr-15-burdur 28 km: NE path 2.32× great-circle
- e-42-07 tr-42-konya–tr-07-antalya 239 km: NE path 1.91× great-circle
- e-07-48 tr-07-antalya–tr-48-mugla 263 km: NE path 3.15× great-circle
- e-68-pozanti tr-68-aksaray–tr-j-pozanti 161 km: NE path 4.14× great-circle
- e-51-pozanti tr-51-nigde–tr-j-pozanti 80 km: NE path 8.01× great-circle
- e-55-60 tr-55-samsun–tr-60-tokat 137 km: NE path 1.99× great-circle
- e-62-23 tr-62-tunceli–tr-23-elazig 69 km: NE path 2.46× great-circle
- e-72-21 tr-72-batman–tr-21-diyarbakir 100 km: NE lacks D370 (1.7×)
- e-72-47 tr-72-batman–tr-47-mardin 92 km: NE path 1.91× great-circle
- e-02-44 tr-02-adiyaman–tr-44-malatya 83 km: NE path 2.54× great-circle
- e-27-46 tr-27-gaziantep–tr-46-kahramanmaras 89 km: NE path 1.90× great-circle
- e-80-01 tr-80-osmaniye–tr-01-adana 104 km: NE path 1.90× great-circle

Notlar: KGM tablosu İstanbul–Bursa ve İstanbul–İzmir için Osmangazi Köprüsü'nü kullanmıyor (ağ köprüyü kullanır, bu yüzden kısa). Ankara–İzmir'deki +%10 Natural Earth'te Manisa–Uşak arasındaki eksik yoldandır. Tahmini koridorlar düz çizgidir; istemci çizimi için ileride OSM geometrisiyle değiştirilebilir (yeni sürüm kimliği gerekir).
