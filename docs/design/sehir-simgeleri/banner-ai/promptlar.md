# Şehir banner'ları — ChatGPT prompt listesi

**Araç: Gemini (15 Aralık kararı).** 81 banner'ın hepsi aynı araçla üretilir; ChatGPT'de yapılan ilk Ankara, İzmir ve İstanbul Gemini ile yeniden üretilir (prompt'ları aşağıda "Örnek şehirler"de). Bu banner'lar için `sehir-simgeleri.md`'deki "yapay zekâ görseli kullanılmaz" kuralına sahibin kararıyla istisna yapıldı; küçük harita simgeleri kendi çizimimiz olarak kalır.

## Nasıl kullanılır

1. Gemini'de her görsel için **Gemini ile üretilmiş Ankara banner'ını ekle** (stil referansı: `../LogistiCore-banner-kaynak/06-ankara.jpeg`), sonra şehrin kutusundaki metni yapıştır.
2. Beğendiğin sonucu repo dışındaki `../LogistiCore-banner-kaynak/` klasörüne plaka ve adla kaydet: `01-adana.jpeg`, `02-adiyaman.jpeg` … (küçük harf, Türkçe karakter yok; orijinaller büyük olduğu için git'e girmez). Sonra repo kökünden `python -I tools/copy-city-banners.py` oyuna küçültülmüş kopyaları yazar.
3. Her görselde kontrol et:
   - Yazı, rakam, logo, tabela yok.
   - Simge yapı sağ üçte birde; sol üçte bir koyu ve sakin (panel yazısı oraya gelmez ama sade kalmalı).
   - Coğrafya mantıklı (köprü iki yakayı bağlar, deniz olmayan şehirde deniz yok vb.). Gerekirse "Keep the whole image exactly the same, only fix …" ile düzelttir.
   - Gerçek bir fotoğrafa birebir benzemiyor; insan yüzleri yakın planda yok.
   - Gemini'nin köşe işareti (✦) varsa not et; kırpma sırasında kesilir.
4. 5–10 görsel bitince haber ver; kırpma, sıkıştırma ve oyuna ekleme otomatik yapılır.

## Bölge atmosferleri

Renk paleti ve fırça stili her yerde aynı; yalnız atmosfer bölgeye göre değişir:

| Bölge | Atmosfer |
| --- | --- |
| Marmara | Altın saat, turuncu-pembe-mor gökyüzü, su yansımaları |
| Ege | Ege gün batımı, zeytin ağaçları, yumuşak sıcak ışık |
| Akdeniz | Akdeniz gün batımı, palmiyeler, suda altın yansımalar |
| İç Anadolu | Gün batımında altın bozkır, geniş gökyüzü |
| Karadeniz | Sisli yeşil yamaçlar, vadilerde alçak sis, bulutların arasından pembe-mor ışık |
| Doğu Anadolu | Soğuk mavi-mor kış akşamı, karlı dağlarda son pembe ışık, sıcak pencere ışıkları |
| Güneydoğu | Kehribar akşam, bal rengi taş, kuru altın ovalar |

Not: Simgesi ürün olan illerde (dondurma, kayısı, zeytin, fıstık, üzüm, gül, lale) banner'da ürün bir manzaranın parçası olarak görünür. Karaman'da simge ferman tomarıdır; banner'da kale ve eski şehir kullanılır.

---

## Örnek şehirler (Gemini ile yeniden)

### 06 Ankara
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Ankara, Turkey: the Atakule tower with its round glass observation dome on a slender shaft on the right third, on a green hill with pine trees and red-roofed houses, the wide city spreading below with glowing windows and high-rise towers, the Anıtkabir mausoleum glowing softly on a distant hill, a curving road with car light trails in the foreground, rolling hills on the horizon. Golden steppe at sunset, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 34 İstanbul
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. İstanbul, Turkey: the Galata Tower with its conical stone roof on the right third, rising above old Galata houses with red roofs and glowing windows, the Golden Horn below with ferries and seagulls, one continuous Galata Bridge with car light trails crossing the whole water from the near shore to the far shore, the historic peninsula skyline with mosque domes and minarets as soft silhouettes across the water. Golden hour dusk, warm orange-pink-purple sky with the sun setting low behind the domes. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 35 İzmir
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. İzmir, Turkey: the historic Konak Clock Tower with its ornate arches and fountains on the right third, a square with tall palm trees and flower beds around it, the seaside Kordon promenade with glowing street lamps curving along the shore, the Gulf of İzmir with a ferry and its glowing wake, hillside city lights and Kadifekale castle across the bay. Aegean sunset over the sea, warm orange-pink-purple sky, golden reflections on the water. Left third darker and calm. No text, no logos, no signs, no numbers, no clock numerals.
```

## Marmara (10)

### 10 Balıkesir
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Balıkesir, Turkey, a close view of the city center: the old stone Balıkesir Clock Tower in the main square on the right third, the Zağnos Pasha Mosque with its dome and minaret beside it, a lively square with trees, street lamps and low city buildings with glowing windows, a street with car light trails. Golden hour dusk, warm orange-pink-purple sky. No clock numerals. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 11 Bilecik
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bilecik, Turkey: the Şeyh Edebali Tomb, a small Ottoman stone tomb with a lead dome on a green hillside on the right third, old wooden houses of the town on the slopes below, the Karasu valley with a winding road with car light trails. Golden hour dusk, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 16 Bursa
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bursa, Turkey: the Grand Mosque (Ulu Cami) with its grid of twenty small domes and two minarets on the right third, old Ottoman houses and green parks around it, snowy Mount Uludağ rising behind the city, a boulevard with car light trails. Golden hour dusk, warm orange-pink-purple sky, last pink light on the snowy peak. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 17 Çanakkale
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Çanakkale, Turkey: the Çanakkale Martyrs' Memorial, a tall four-legged stone monument on a green hill above the Dardanelles on the right third, the strait below with a cargo ship and a ferry with glowing wakes, the far shore with town lights. Golden hour dusk, warm orange-pink-purple sky reflected in the strait. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 22 Edirne
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Edirne, Turkey: the Selimiye Mosque with its single huge dome and four slender minarets on the right third, glowing warmly above the old town, the Meriç River with a long Ottoman stone bridge with lamps in the foreground. Golden hour dusk, warm orange-pink-purple sky reflected in the river. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 39 Kırklareli
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kırklareli, Turkey, a close view of the city center: the Ottoman Hızırbey Mosque with its stone dome and minaret and the old domed stone bazaar beside it on the right third, old stone and wooden Thracian houses with tiled roofs, a city square with plane trees and lamps, green Istranca hills behind. Golden hour dusk, warm orange-pink-purple sky, warm window lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 41 Kocaeli
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kocaeli, Turkey: the Osman Gazi suspension bridge crossing the Gulf of İzmit, its two tall towers on the right third and the deck reaching all the way to the far shore, streams of car light trails on the deck, ships in the gulf, green hills and city lights on both shores. Golden hour dusk, warm orange-pink-purple sky reflected in the water. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 54 Sakarya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Sakarya, Turkey: the long ancient Justinian Bridge with many stone arches on the right third, standing in green meadows with a small stream, Lake Sapanca and wooded hills in the background, a road with car light trails in the distance. Golden hour dusk, warm orange-pink-purple sky reflected in the lake. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 59 Tekirdağ
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Tekirdağ, Turkey: rolling vineyards with ripe grape clusters on the right third, a small stone farmhouse among the vines, the Sea of Marmara below with a coastal town and its lights, a coastal road with car light trails. Golden hour dusk, warm orange-pink-purple sky reflected in the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 77 Yalova
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Yalova, Turkey: a small white two-storey wooden seaside mansion beside a huge old plane tree on the right third, in a green garden by the sea, the Sea of Marmara with a ferry and its glowing wake, wooded hills behind. Golden hour dusk, warm orange-pink-purple sky reflected in the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## Ege (7)

### 03 Afyonkarahisar
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Afyonkarahisar, Turkey: a steep lone volcanic rock rising from the middle of the city with castle walls on its peak on the right third, old houses with red roofs at its foot, a road with car light trails. Aegean golden hour, warm orange-pink sky, soft warm light on the rock. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 09 Aydın
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Aydın, Turkey, a close view of the city center: a palm-lined boulevard and city square with an Ottoman mosque with a dome and slender minaret on the right third, on the hill directly behind the city the three tall ancient stone arches of Tralleis, fig and olive trees in the foreground. Aegean golden hour, warm orange-pink sky, soft warm light on the stone, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 20 Denizli
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Denizli, Turkey: the white travertine terraces of Pamukkale on the right third, stepped white pools full of water reflecting the sky, a few ancient columns of Hierapolis on the hilltop, the plain and town lights below. Aegean golden hour, warm orange-pink sky mirrored in the pools. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 43 Kütahya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kütahya, Turkey, a close view of the city center: a giant decorative blue and white tile vase monument in the main square on the right third, old Ottoman houses with wooden bay windows on the streets around it, Kütahya Castle walls on the hill above the city, a street with car light trails. Aegean golden hour, warm orange-pink sky, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 45 Manisa
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Manisa, Turkey: the two-storey marble colonnaded façade of the Sardis Gymnasium on the right third, among olive trees and vineyards, Mount Spil rising behind, a road with car light trails in the plain. Aegean golden hour, warm orange-pink sky, soft warm light on the marble. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 48 Muğla
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Muğla, Turkey: a row of white Bodrum windmills on a hilltop on the right third, below them white cube houses with blue details, a bay full of sailing boats and the castle on the shore, bougainvillea flowers. Aegean sunset over the sea, warm orange-pink sky, golden reflections on the water. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 64 Uşak
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Uşak, Turkey, a close view of the city center: an old town street of restored two-storey Ottoman houses with wooden bay windows on the right third, colorful hand-knotted carpets with invented geometric patterns hanging from the balconies, an old mosque minaret behind, cobblestone street with lamps. Aegean golden hour, warm orange-pink sky, warm light on the carpets. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## Akdeniz (8)

### 01 Adana
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Adana, Turkey: the Sabancı Central Mosque with six minarets and a large dome on the right third, beside the Seyhan River, the old stone Taşköprü bridge with glowing lamps crossing the whole river, palm trees on the riverbank. Warm Mediterranean sunset, orange-pink sky, golden reflections on the river. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 07 Antalya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Antalya, Turkey: the fluted brick Yivli Minaret rising above the old town Kaleiçi on the right third, the old harbor below with wooden boats, high cliffs along the coast and the Taurus mountains across the bay, palm trees. Warm Mediterranean sunset, orange-pink sky, golden reflections on the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 15 Burdur
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Burdur, Turkey: Lake Salda with its brilliant white shore and turquoise water on the right third, pine forests on the hills around it, a quiet shoreline. Warm Mediterranean sunset, orange-pink sky, the turquoise water turning gold. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 31 Hatay
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Hatay, Turkey: the Church of St. Peter, a stone façade carved into a rocky cliff on the right third, with a small courtyard and olive trees, the city of Antakya and the Asi River below, mountains behind. Warm Mediterranean sunset, orange-pink sky, warm light on the rock. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 32 Isparta
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Isparta, Turkey: endless fields of pink Damask roses in full bloom on the right third, a small rose distillery with a copper still, Lake Eğirdir and mountains in the distance. Warm Mediterranean sunset, orange-pink sky, roses glowing in the warm light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 33 Mersin
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Mersin, Turkey: Kızkalesi, the Maiden's Castle standing on a small island in the sea on the right third, its stone walls glowing, a sandy beach and a second castle on the shore, gentle waves. Warm Mediterranean sunset, orange-pink sky, golden reflections on the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 46 Kahramanmaraş
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kahramanmaraş, Turkey: the old stone Kahramanmaraş Castle on its hill above the city on the right third, in the foreground a traditional ice cream vendor's copper cart with a long paddle and a cone of thick white ice cream, city lights and mountains behind. Warm Mediterranean sunset, orange-pink sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 80 Osmaniye
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Osmaniye, Turkey, a close view of the city: the black basalt Toprakkale castle on a rocky hill at the edge of the city on the right third, city streets and houses with glowing windows below it, a small street stall with piles of roasted peanuts in the foreground, a highway with truck light trails, the wooded Amanos mountains behind. Warm Mediterranean sunset, orange-pink sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## İç Anadolu (12)

### 18 Çankırı
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Çankırı, Turkey: the entrance of the salt cave, a tunnel of angular white salt columns glowing with warm lamps on the right third, outside the golden hills and the snowy Ilgaz mountains in the distance. Golden steppe at sunset, wheat-gold hills under a wide orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 26 Eskişehir
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Eskişehir, Turkey: the Porsuk River through the city with a gondola and small boats on the right third, colorful old Odunpazarı wooden houses, footbridges with lamps, a tram line with light trails. Golden steppe at sunset, warm orange-pink-purple sky reflected in the river. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 38 Kayseri
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kayseri, Turkey: Mount Erciyes, a single huge snow-capped volcanic cone on the right third, the city lights spreading below it, a highway with car light trails heading toward the mountain. Golden steppe at sunset, wheat-gold plain, last pink light on the snowy peak. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 40 Kırşehir
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kırşehir, Turkey: the Cacabey Madrasa, a Seljuk stone building with a dome and an open oculus used as an observatory on the right third, the first stars appearing above it, old town houses around. Golden steppe at sunset, wheat-gold hills under a wide orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 42 Konya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Konya, Turkey: the Mevlana Museum with its fluted turquoise-green conical dome on the right third, the surrounding small domes and a garden with roses, the wide city and its lights behind, a tram with light trails. Golden steppe at sunset, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 50 Nevşehir
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Nevşehir, Turkey: the fairy chimneys of Cappadocia, tall cone-shaped rock pillars with tiny glowing cave windows on the right third, several colorful hot air balloons floating in the sky, a winding valley road. Golden steppe at sunset, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 51 Niğde
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Niğde, Turkey, a close view of the city center: the castle hill with its old stone clock tower on the right third, below it the Seljuk Alaaddin Mosque with a stone dome and the octagonal Hüdavend Hatun tomb with a pointed roof, old stone houses, the jagged snowy Aladağlar mountains far behind. Golden steppe at sunset, warm orange-pink-purple sky, warm light on the stone. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 58 Sivas
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Sivas, Turkey, a close view of the city center: the Seljuk Double Minaret Madrasa with its tall carved stone portal and two brick minarets on the right third, the city square with lamps and trees around it, and in the foreground a large proud Kangal shepherd dog sitting calmly, fawn-colored coat with a black mask and curled tail, city lights behind. Golden steppe at sunset, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 66 Yozgat
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Yozgat, Turkey, a close view of the city center: the tall Ottoman stone clock tower on the right third, beside it the Çapanoğlu Mosque with its dome and slender minaret, the town square with old stone buildings and lamps, pine forest hills of Çamlık behind the city. Golden steppe at sunset, warm orange-pink-purple sky, warm light on the stone. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 68 Aksaray
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Aksaray, Turkey, a close view of the city center: the leaning red brick Eğri Minaret (Crooked Minaret) on the right third, old stone houses and a small square around it, the city lights spreading out, the snowy volcanic cone of Mount Hasan rising behind the city, a street with car light trails. Golden steppe at sunset, warm orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 70 Karaman
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Karaman, Turkey: the old Karaman Castle with round towers on a low hill above the old town on the right third, traditional stone houses and a small mosque below, a road with car light trails, the Karadağ volcanic mountain in the distance. Golden steppe at sunset, wheat-gold hills under a wide orange-pink-purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 71 Kırıkkale
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kırıkkale, Turkey, a close view of the city center: a large central mosque with a big dome and tall minarets and a wide city square with fountains and lamps on the right third, tree-lined boulevard and modern buildings, the Kızılırmak river and an old stone bridge small in the distance, steppe hills behind. Golden steppe at sunset, warm orange-pink-purple sky, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## Karadeniz (18)

### 05 Amasya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Amasya, Turkey: the rock-cut tombs of the Pontic kings, large doorway shapes carved into the steep cliff on the right third, glowing with warm floodlights, below them the row of old wooden Ottoman houses along the Yeşilırmak river with their reflections. Misty Black Sea dusk, green slopes, soft pink-purple light through clouds. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 08 Artvin
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Artvin, Turkey: the huge curved concrete wall of the Deriner Dam between steep green mountains on the right third, a turquoise reservoir above it, a winding mountain road with car light trails. Misty Black Sea dusk, lush green slopes, low fog in the valley, soft pink-purple light through clouds. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 14 Bolu
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bolu, Turkey, a close view of the city center: the historic Bolu Grand Mosque with its dome and minaret on the right third, traditional two-storey Ottoman wooden houses with tiled roofs and glowing windows along a cobblestone street, a few cozy shops, dense green pine-forested mountains surrounding the city, light snow on the roofs. Misty dusk, soft pink-purple light through clouds. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 19 Çorum
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Çorum, Turkey: the ancient Lion Gate of Hattusa, an arched stone gateway in massive Hittite walls with two simple stone lion shapes on the right third, rolling green and golden hills around it. Misty dusk, soft pink-purple light through clouds, warm light on the stone. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 28 Giresun
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Giresun, Turkey: Giresun Island, a small green wooded island in the Black Sea on the right third, the coastal city on green hills behind with hazelnut orchards, a coastal road with car light trails. Misty Black Sea dusk, soft pink-purple light through clouds reflected in the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 29 Gümüşhane
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Gümüşhane, Turkey, a close view of the city center: the town stretched along the Harşit river in a narrow valley between steep green mountains, a mosque and stone buildings on the right third, small bridges over the river, in the foreground a market stall with stacks of dried fruit pestil sheets and köme. Misty Black Sea dusk, low fog on the mountain slopes, soft pink-purple light through clouds, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 37 Kastamonu
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kastamonu, Turkey, a close view of the city center: the old stone clock tower on a hilltop and the castle walls on a rocky hill on the right third, below them the Nasrullah Mosque with its dome and the old town of white Ottoman wooden-frame houses with red tiled roofs, a stone fountain in the square. Misty Black Sea dusk, soft pink-purple light through clouds, warm window lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 52 Ordu
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Ordu, Turkey: the Boztepe cable car, small cabins on a cable climbing a green hill on the right third, the city and its long coastline below, the Black Sea with a boat. Misty Black Sea dusk, soft pink-purple light through clouds reflected in the sea, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 53 Rize
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Rize, Turkey: steep green hillsides covered with neat rows of tea bushes on the right third, a small wooden tea house, the Black Sea and the coastal town below, a winding road with car light trails. Misty Black Sea dusk, low fog in the valleys, soft pink-purple light through clouds. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 55 Samsun
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Samsun, Turkey: an early 1900s steamship, the Bandırma Ferry, moored by the seaside promenade on the right third, with one funnel and glowing portholes, the city lights along the coast, a coastal road with car light trails. Misty Black Sea dusk, soft pink-purple light through clouds reflected in the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 57 Sinop
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Sinop, Turkey: the İnceburun Lighthouse on a rocky cape on the right third, its beam glowing, waves crashing on the rocks, the peninsula and the town's lights in the distance. Misty Black Sea dusk, soft pink-purple light through clouds reflected in the sea. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 60 Tokat
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Tokat, Turkey: the glowing entrance of the Ballıca Cave in a green mountainside on the right third, warm light showing stalactites and stalagmites inside, a path with small lamps leading to it, the valley below. Misty dusk, soft pink-purple light through clouds, green slopes. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 61 Trabzon
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Trabzon, Turkey: the Sümela Monastery clinging to a sheer rock cliff high above a forested valley on the right third, its windows glowing warmly, a waterfall and dense green forest below. Misty Black Sea dusk, fog rising from the valley, soft pink-purple light through clouds. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 67 Zonguldak
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Zonguldak, Turkey: a tall steel coal mine headframe with its big wheel on a green hill on the right third, the harbor and the city below on steep slopes, the Black Sea with a cargo ship. Misty Black Sea dusk, soft pink-purple light through clouds, warm industrial lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 69 Bayburt
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bayburt, Turkey: the long Bayburt Castle wall stretching along a ridge above the town on the right third, the Çoruh River and poplar trees below, bare high hills around. Cool dusk, soft pink-purple light through clouds, warm town lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 74 Bartın
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bartın, Turkey, a close view of the city center: the Bartın River flowing through the town on the right third, traditional white Ottoman wooden mansions with dark beams and red tile roofs along the riverbank, a small wooden boat on the river, a stone bridge with lamps crossing the whole river, green hills around the town. Misty Black Sea dusk, soft pink-purple light through clouds reflected in the river. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 78 Karabük
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Karabük, Turkey: the old town of Safranbolu, white-washed Ottoman houses with dark wooden beams and red tile roofs on the right third, a narrow cobblestone street with lamps, a small mosque dome among the roofs, green hills. Misty dusk, soft pink-purple light through clouds, warm glowing windows. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 81 Düzce
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Düzce, Turkey, the coastal town of Akçakoca on the Black Sea: the ruined stone walls of the old Genoese castle on a green cliff above the sea on the right third, below it a small harbor with colorful wooden fishing boats and a stone breakwater with a small lighthouse, white houses with red tiled roofs climbing the hill, dense hazelnut orchards on the green slopes down to the shore, waves on a pebble beach. Misty Black Sea dusk, soft pink-purple light through clouds reflected on the sea, warm harbor lights. No mosque in the foreground. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## Doğu Anadolu (14)

### 04 Ağrı
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Ağrı, Turkey: the İshak Pasha Palace on a rocky slope on the right third, its dome, minaret and fortified walls glowing warmly, the plain below and snowy mountains behind. Cold blue-violet winter dusk, snow catching the last pink light, warm glowing windows. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 12 Bingöl
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bingöl, Turkey, a close view of the city center: a large central mosque with two slender minarets and a city square with lamps on the right third, modern low buildings around it, a honey stall with jars of golden honey and wooden beehives in the foreground, green highland mountains with snowy peaks behind the city. Cool blue-violet dusk, warm city lights, last pink light on the peaks. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 13 Bitlis
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Bitlis, Turkey, a close view of the city center: the old stone city in a deep narrow valley, the massive Bitlis Castle on a high rock on the right third, dark cut-stone houses climbing both slopes, the Bitlis stream running through the center under small stone arch bridges, an old stone mosque minaret. Cold blue-violet dusk, warm window lights, last pink light on the castle walls. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 23 Elazığ
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Elazığ, Turkey: Harput Castle with crenellated walls on a hilltop on the right third, old stone houses of Harput around it, the Keban Dam lake shining in the valley below. Cool blue-violet dusk, last pink light on the walls, warm glowing windows. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 24 Erzincan
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Erzincan, Turkey: the Kemaliye Stone Road, a narrow road with tunnels carved into a vertical canyon wall on the right third, a car with headlights driving through, the Euphrates river deep below. Cold blue-violet dusk, snow on the high peaks catching pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 25 Erzurum
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Erzurum, Turkey: the Double Minaret Madrasa with its tall stone portal and twin fluted minarets on the right third, snow on the ground, the snowy Palandöken mountains behind with ski slope lights. Cold blue-violet winter dusk, snow catching the last pink light, warm glowing windows. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 30 Hakkari
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Hakkari, Turkey: the sharp jagged glaciated peaks of the Cilo mountains on the right third, a deep valley with the Zap river and a winding road with car light trails, a small village with warm lights. Cold blue-violet winter dusk, glaciers catching the last pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 36 Kars
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kars, Turkey: the ruins of Ani, a large ruined stone cathedral façade with a broken dome on the right third, old city walls on a snowy plateau above a river gorge. Cold blue-violet winter dusk, snow catching the last pink light, a few warm lanterns. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 44 Malatya
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Malatya, Turkey: apricot orchards with trees full of ripe orange apricots on the right third, wooden crates of apricots drying in the sun, the city lights and mountains behind. Warm dusk, orange-pink sky, golden light on the orchards. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 49 Muş
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Muş, Turkey: a wide spring meadow covered with wild red Muş tulips on the right third, the Muş plain stretching away, snowy mountains on the horizon. Cool spring dusk, snow on the peaks catching pink light, tulips glowing in the last light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 62 Tunceli
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Tunceli, Turkey: the Munzur Valley, a clear turquoise river flowing between steep rocky mountains on the right third, poplar trees and a small stone bridge over the river. Cool blue-violet dusk, snow on the high peaks catching the last pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 65 Van
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Van, Turkey: the Akdamar Church, a small stone church with a conical dome on a rocky island in Lake Van on the right third, almond trees around it, a boat approaching, snowy mountains across the lake. Cold blue-violet dusk, snow catching the last pink light, the lake reflecting the sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 75 Ardahan
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Ardahan, Turkey, a close view of the city: the large stone Ardahan Castle with round towers beside the Kura River on the right third, the snowy town with houses and glowing windows around it, a bridge with lamps over the river, gentle snowy hills behind. Cold blue-violet winter dusk, snow catching the last pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 76 Iğdır
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Iğdır, Turkey: Mount Ağrı (Ararat), the great snowy volcano with the smaller Little Ararat peak beside it on the right third, rising above the flat green Iğdır plain with poplar rows and farm lights, a road with car light trails. Cold blue-violet dusk, the snow cap catching the last pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

## Güneydoğu Anadolu (9)

### 02 Adıyaman
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Adıyaman, Turkey: the summit of Mount Nemrut with the giant ancient stone heads sitting on the terrace on the right third, simple weathered shapes, the stone tumulus behind, endless mountain ranges fading into the distance. Warm amber dusk, honey-colored stone glowing, purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 21 Diyarbakır
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Diyarbakır, Turkey: the massive dark basalt city walls with round towers on the right third, the Tigris river valley and the ten-arched stone bridge below, gardens along the river. Warm amber dusk, the dark stone glowing warm, purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 27 Gaziantep
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Gaziantep, Turkey: Gaziantep Castle with round stone towers on a mound in the city on the right third, old stone houses and a covered bazaar around it, pistachio trees in the foreground. Warm amber dusk, honey-colored stone glowing, purple sky, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 47 Mardin
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Mardin, Turkey: the old city of honey-colored stone houses stepping down the hillside on the right third, arched windows glowing, a slender minaret among them, the vast Mesopotamian plain stretching to the horizon below. Warm amber dusk, purple sky, golden plain. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 56 Siirt
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Siirt, Turkey: the thick brick minaret of the old Grand Mosque decorated with turquoise tiles on the right third, flat-roofed houses around it, the Botan valley and dry hills behind. Warm amber dusk, purple sky, warm city lights. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 63 Şanlıurfa
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Şanlıurfa, Turkey: the ancient T-shaped stone pillars of Göbeklitepe standing in a circle on a hilltop on the right third, simple shapes without reliefs, a light protective roof above, the golden Harran plain below. Warm amber dusk, honey-colored stone glowing, purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 72 Batman
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Batman, Turkey: the cylindrical Zeynel Bey Tomb with a turquoise-tiled drum and a small dome on the right third, standing by a calm reservoir lake, the cliffs of old Hasankeyf behind. Warm amber dusk, honey-colored stone, purple sky reflected in the water. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 73 Şırnak
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Şırnak, Turkey, a close view of the city: houses with glowing windows climbing steep mountain slopes on the right third, a mosque with a slender minaret among them, winding streets with car light trails, the high rugged Cudi and Gabar mountains with snow on their peaks around the city. Warm amber dusk, purple sky, snow catching the last pink light. Left third darker and calm. No text, no logos, no signs, no numbers.
```

### 79 Kilis
```
Same painting style, brushwork and colors as the attached image. Wide 21:9 banner, stylized semi-realistic digital painting, mobile game art. Kilis, Turkey: endless silver-green olive groves on gentle hills on the right third, an old stone olive press house, baskets of olives, the town lights in the distance. Warm amber dusk, golden light through the olive trees, purple sky. Left third darker and calm. No text, no logos, no signs, no numbers.
```
