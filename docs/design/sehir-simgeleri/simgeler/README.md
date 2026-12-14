# Şehir simgeleri (İ5) — 81 il

`docs/design/sehir-simgeleri.md` listesindeki (14 Aralık onaylı, aynı gün ilk parti incelemesiyle güncellenen) simgelerin çizimleri: 81 ilin hepsi. İlk partinin (01–20, 34, 35) tarzı 14 Aralık'ta onaylandı; kalan 59 il aynı üreticiyle, aynı ızgara, palet ve dışa aktarımla çizildi. Oyuna bağlıdır: `python3 -I tools/copy-city-icons.py` 256 px PNG'leri `Assets/Game/Map/Resources/CityIcons/NN.png` olarak kopyalar; simge değişince betik yeniden çalıştırılır (`--check` farkı gösterir).

## Dosyalar

- `NN-slug.svg`: kaynak çizim, 64×64 birimlik ızgara.
- `NN-slug.png` (128×128) ve `NN-slug@2x.png` (256×256): saydam zeminli dışa aktarım.
- `contact-sheet.png`: genel bakış, 81 simge yan yana (64 px renkli ve 32 px gri tonda); aynı türden simgeleri karşılaştırmak için.
- `contact-sheet-1.png` (01–30), `contact-sheet-2.png` (31–60), `contact-sheet-3.png` (61–81): ayrıntı sayfaları. Her simge 128 px ve `#0C1622` kart zemininde, altında 32 px renkli, 32 px gri tonda ve açık zeminde 32 px gri tonda.
- `contact-sheet.html`: 81 simgenin ayrıntı biçimindeki tek sayfası (tarayıcıda açılır).
- Altlardaki yazılar (plaka, ad) yalnız inceleme içindir; simgelerde yazı yoktur.
- `make_icons.py`: hepsini üreten betik.

## Yeniden üretmek

```sh
python3 -I make_icons.py            # çıktılar bu klasöre
python3 -I make_icons.py <klasör>   # başka bir klasöre
```

Yalnız Python standart kütüphanesi kullanılır. PNG'ler Mac'te kurulu Google Chrome'un headless modu ile çizilir (`--screenshot`, saydam zemin). Chrome bulunamazsa betik yalnız SVG'leri ve inceleme HTML'ini yazar. 81 simgenin dışa aktarımı yaklaşık bir dakika sürer.

## Tarz (`sehir-simgeleri.md` "Planlanan çizim tarzı")

- Her şekil `make_icons.py` içinde koordinatla elle kuruldu. Fotoğraf izlenmedi; hazır simge paketi, yapay zekâ görseli ya da oyun görseli (Euro Truck Simulator 2 dahil) kullanılmadı.
- Düz, en fazla üç ton: siluet `#78C2D5`, ayrıntı `#172835`, vurgu `#E8F2F8`. Gradyan, gölge, doku, yazı, logo ve tabela yok. Karaman'ın ferman tomarı boştur; Uşak halısının motifi kendi tasarımımızdır.
- 64×64 ızgara, kenarlardan 4 birim boşluk. Her simge alttan 8 birimdeki zemin çizgisine oturur; çizim bu kutuya kırpılır.
- İç ayrıntı çizgileri 2 birim, uçları yuvarlak. Dolu şekillere aynı renkte 1 birimlik yuvarlak birleşimli kontur verilir: köşeler hafif yuvarlanır, ama dış kontur görünmez.
- Antik yapılar yalnız genel siluettir: Nemrut'ta tek taş baş profilden, yalnız dış çizgisiyle (göz, sakal, kabartma yok); Hattuşa'da kapı ve önünde genel bir aslan silueti (kabartma yok); Göbeklitepe dikilitaşları düz taş.
- Aynı renkteki iki şekil üst üste gelince (Nemrut başı ve tümülüs, Çorum aslanı ve sur, ağaçlar ve dağ) aralarına `#172835` bir ayırma payı konur (`halo`, `_pine(..., D, pay)`).

## Denetim

- Her simge 256 px'te ve 32 px gri tonda (32 px'e küçültülüp gri tona çevrilip 4× büyütülerek) tek tek incelendi; seçilemeyenler yeniden çizildi.
- İkinci tur (14 Aralık incelemesi): Adıyaman, Amasya, Burdur (Sagalassos), Çankırı (Ilgaz Dağı), Çorum, Denizli yeniden çizildi. Denizli'nin yuvarlak basamaklı traverten havuzları iki tasarımla denendi, 32 px'te "katlı pasta" ya da "pul deseni" gibi okundu; sahibinin talimatı gereği Denizli horozu çizildi.
- Yeni 59 ilde 32 px denetiminden sonra yeniden çizilenler: Diyarbakır, Gaziantep, Giresun, Kastamonu, Kırklareli, Kahramanmaraş, Rize, Şanlıurfa, Kırıkkale, Bartın, Ardahan, Yalova, Kilis, Osmaniye, Düzce.
- Aynı türden simgeler `sehir-simgeleri.md` "Aynı türden simgeler ve ayrımları" tablosuna göre ayrıldı; genel bakış sayfası bunun için.
- 256 px PNG'lerde içerik 4–60 kutusunda kalır, köşe pikselleri saydamdır.
