# Şehir simgeleri (İ5), ilk parti — taslak

`docs/design/sehir-simgeleri.md` listesindeki (14 Aralık onaylı) simgelerin ilk çizimleri: plaka 01–20 ile 34 İstanbul ve 35 İzmir, toplam 22 simge. Tarz sahibinin onayını bekliyor; onaydan sonra kalan 59 il aynı üreticiyle çizilir ve simgeler oyuna bağlanır. Henüz `Assets/` altında hiçbir şey yok.

## Dosyalar

- `NN-slug.svg`: kaynak çizim, 64×64 birimlik ızgara.
- `NN-slug.png` (128×128) ve `NN-slug@2x.png` (256×256): saydam zeminli dışa aktarım.
- `contact-sheet.html` / `contact-sheet.png`: inceleme sayfası. Her simge 128 px ve `#0C1622` kart zemininde, altında 32 px renkli, 32 px gri tonda ve açık zeminde 32 px gri tonda. Altındaki yazı (plaka ve ad) yalnız inceleme içindir, simgelerde yazı yoktur.
- `make_icons.py`: hepsini üreten betik.

## Yeniden üretmek

```sh
python3 -I make_icons.py            # çıktılar bu klasöre
python3 -I make_icons.py <klasör>   # başka bir klasöre
```

Yalnız Python standart kütüphanesi kullanılır. PNG'ler Mac'te kurulu Google Chrome'un headless modu ile çizilir (`--screenshot`, saydam zemin). Chrome bulunamazsa betik yalnız SVG'leri ve inceleme HTML'ini yazar.

## Tarz (`sehir-simgeleri.md` "Planlanan çizim tarzı")

- Her şekil `make_icons.py` içinde koordinatla elle kuruldu. Fotoğraf izlenmedi; hazır simge paketi, yapay zekâ görseli ya da oyun görseli (Euro Truck Simulator 2 dahil) kullanılmadı.
- Düz, en fazla üç ton: siluet `#78C2D5`, ayrıntı `#172835`, vurgu `#E8F2F8`. Gradyan, gölge, doku, yazı, logo ve tabela yok.
- 64×64 ızgara, kenarlardan 4 birim boşluk. Her simge alttan 8 birimdeki zemin çizgisine oturur; çizim bu kutuya kırpılır.
- İç ayrıntı çizgileri 2 birim, uçları yuvarlak. Dolu şekillere aynı renkte 1 birimlik yuvarlak birleşimli kontur verilir: köşeler hafif yuvarlanır, ama dış kontur görünmez.
- Nemrut başları ve Hattuşa aslanları yalnız genel siluettir: yüz, sakal ya da kabartma çizilmedi.
- Aynı renkteki iki şekil üst üste gelince (Nemrut başları ve tümülüs, Hattuşa aslanları ve duvar) aralarına `#172835` bir ayırma payı konur.

## Denetim

Her simge 256 px'te ve 32 px gri tonda (4× büyütülüp) tek tek incelendi; 32 px'te seçilemeyenler yeniden çizildi (Adıyaman, Amasya, Balıkesir, Bingöl, Burdur, Çorum, Denizli, Bitlis, Bolu, İstanbul). 256 px PNG'lerde içerik 4–60 yatay kutusunda kalır, en alt piksel 56. birimdedir, köşe pikselleri saydamdır.
