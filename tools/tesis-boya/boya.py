"""Tesis'in boya levhasını çizer: FacilityPaint.png; yanına zeminin iki dokusunu ve lastik izini yazar.

Tırın, forkliftin, paletin, kolinin ve yeleğin yüzleri sahibin kendi resimlerinden alınır; duvar, çatı ve zemin burada boyanır.
Çalıştırma (repo kökünden):  python -I tools/tesis-boya/boya.py
Hücrelerin yeri Assets/Game/Editor/FacilityPaint.cs ile aynıdır; biri değişirse öteki de değişir.
"""
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageStat

SIDE = 2048
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
PICTURES = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'docs/design/aksam-seferi/gemini')
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, 'Assets/Game/Facility/Models/FacilityPaint.png')

# Ad: (sol, üst, genişlik, yükseklik), piksel, sol üst köşeden. FacilityPaint.cs'teki tabloyla aynı.
CELLS = {
    'wall': (8, 8, 1750, 584),
    'livery': (8, 600, 1152, 274),
    'trailer': (8, 882, 1152, 274),
    'trailer-roof': (8, 1164, 1152, 240),
    'cab-side': (1176, 600, 317, 322),
    'cab-front': (1501, 600, 250, 322),
    'cab-top': (1759, 600, 250, 317),
    'cab-back': (1176, 930, 250, 322),
    'trailer-rear': (1434, 930, 240, 274),
    'trailer-front': (1682, 930, 240, 274),
    'wheel': (1434, 1212, 128, 128),
    'dock-front': (8, 1412, 384, 116),
    'dock-top': (400, 1412, 288, 288),
    'canopy': (696, 1412, 364, 120),
    'door': (1068, 1412, 256, 256),
    # Jantlar yan yana: tekerleğin bütün yüzleri kendi karesinin içindedir, bir sonraki kareye geçen tekerlek başka jant takar.
    'rim-1': (1476, 1412, 128, 128),
    'rim-2': (1612, 1412, 128, 128),
    'small-wheel': (1748, 1412, 128, 128),
    'vest': (1884, 1412, 128, 128),
    'carton': (1340, 1548, 144, 144),
    'carton-top': (1492, 1548, 144, 144),
    'load': (1644, 1548, 228, 144),
    'load-top': (1880, 1548, 144, 144),
    'skylight': (1176, 1260, 250, 40),
    'wood': (1176, 1308, 250, 40),
    'unit': (1576, 1268, 128, 128),
    'lift-front': (1712, 1268, 128, 128),
    'steel-box': (8, 1536, 384, 164),
    'roof': (8, 1716, 1100, 324),
    'curtain': (1116, 1716, 924, 200),
    'van-side': (1116, 1924, 300, 116),
    'van-front': (1424, 1924, 110, 116),
    'lift-side': (1542, 1924, 196, 116),
    'cold': (1746, 1924, 294, 116),
}
SWATCHES = {
    'steel': (128, 138, 152), 'dark': (34, 38, 46), 'rubber': (30, 32, 38), 'tail': (190, 40, 34),
    'white': (255, 255, 255), 'rail': (176, 182, 190), 'tread': (38, 40, 46),
    'navy': (43, 54, 82), 'cap': (200, 46, 40), 'skin': (222, 170, 132), 'yellow': (236, 170, 46),
}
random.seed(7)


# ----- Aletler -----

def noise(w, h, cell_x, cell_y, contrast=1.0):
    """Yumuşak, lekeli gri: 0..255, ortası 128."""
    small = Image.new('L', (max(2, int(w / cell_x) + 2), max(2, int(h / cell_y) + 2)))
    small.putdata([int(128 + (random.random() - 0.5) * 255 * contrast) for _ in range(small.width * small.height)])
    return small.resize((w, h), Image.BICUBIC)


def shade(im, mask, amount):
    """Gri maskeyle aydınlat/karart: 128 = aynı; amount = en çok ne kadar (0..1)."""
    lut = [max(0, min(255, int(128 + (v - 128) * amount))) for v in range(256)]
    m = Image.merge('RGB', [mask.point(lut)] * 3)
    return ImageChops.multiply(im, m).point([min(255, int(v * 255 / 128)) for v in range(256)] * 3)


def perspective(src, quad, size):
    """Resimdeki dörtgeni (sol üst, sağ üst, sağ alt, sol alt) düz dikdörtgene açar."""
    w, h = size
    rows = []
    for (x, y), (u, v) in zip([(0, 0), (w, 0), (w, h), (0, h)], quad):
        rows.append([x, y, 1, 0, 0, 0, -u * x, -u * y, u])
        rows.append([0, 0, 0, x, y, 1, -v * x, -v * y, v])
    for i in range(8):
        p = max(range(i, 8), key=lambda r: abs(rows[r][i]))
        rows[i], rows[p] = rows[p], rows[i]
        rows[i] = [a / rows[i][i] for a in rows[i]]
        for r in range(8):
            if r != i and rows[r][i]:
                f = rows[r][i]
                rows[r] = [a - f * b for a, b in zip(rows[r], rows[i])]
    return src.transform(size, Image.PERSPECTIVE, [r[8] for r in rows], Image.BICUBIC)


def grid(src, size, to_px, rows):
    """Izgara bükme: rows = [(hedefY, [((hedefX), (kaynakX, kaynakY)), ...]), ...] yukarıdan aşağı."""
    out = Image.new('RGB', size)
    put = out.load()
    done = Image.new('L', size)
    mark = done.load()
    s = src.load()

    def sample(x, y):
        x = max(0.0, min(src.width - 1.001, x))
        y = max(0.0, min(src.height - 1.001, y))
        i, j = int(x), int(y)
        fx, fy = x - i, y - j
        a, b, c, d = s[i, j], s[i + 1, j], s[i, j + 1], s[i + 1, j + 1]
        return tuple(int((a[k] * (1 - fx) + b[k] * fx) * (1 - fy) + (c[k] * (1 - fx) + d[k] * fx) * fy + 0.5) for k in range(3))

    def triangle(t, q):
        (x0, y0), (x1, y1), (x2, y2) = t
        det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(det) < 1e-6:
            return
        for py in range(max(0, int(min(y0, y1, y2)) - 1), min(size[1], int(max(y0, y1, y2)) + 2)):
            for px in range(max(0, int(min(x0, x1, x2)) - 1), min(size[0], int(max(x0, x1, x2)) + 2)):
                cx, cy = px + 0.5, py + 0.5
                a = ((cx - x0) * (y2 - y0) - (x2 - x0) * (cy - y0)) / det
                b = ((x1 - x0) * (cy - y0) - (cx - x0) * (y1 - y0)) / det
                if a < -0.02 or b < -0.02 or a + b > 1.02:
                    continue
                put[px, py] = sample(q[0][0] + a * (q[1][0] - q[0][0]) + b * (q[2][0] - q[0][0]), q[0][1] + a * (q[1][1] - q[0][1]) + b * (q[2][1] - q[0][1]))
                mark[px, py] = 255

    for (ya, ra), (yb, rb) in zip(rows, rows[1:]):
        for i in range(len(ra) - 1):
            ta, tb, tc, td = to_px(ra[i][0], ya), to_px(ra[i + 1][0], ya), to_px(rb[i + 1][0], yb), to_px(rb[i][0], yb)
            qa, qb, qc, qd = ra[i][1], ra[i + 1][1], rb[i + 1][1], rb[i][1]
            triangle((ta, tb, tc), (qa, qb, qc))
            triangle((ta, tc, td), (qa, qc, qd))
    return out, done


def spread(im, done):
    """Boş kalan yerleri komşu renklerle doldurur (kenarda iz kalmasın)."""
    base = Image.new('RGB', im.size, tuple(int(v) for v in ImageStat.Stat(im, done).mean))
    for radius in (24, 12, 6, 3, 1):
        soft = Image.composite(im, base, done).filter(ImageFilter.GaussianBlur(radius))
        cover = done.filter(ImageFilter.GaussianBlur(radius)).point(lambda v: min(255, v * 6))
        base = Image.composite(soft, base, cover)
    return Image.composite(im, base, done)


def level(im, points, white):
    """Resimdeki akşam ışığını düzler: verilen boş noktaların rengi her yerde 'white' olur. points: 2x2 köşe (sol üst, sağ üst, sol alt, sağ alt) kutuları."""
    tones = []
    for box in points:
        part = im.crop(box).resize((1, 1), Image.BOX)
        tones.append(part.getpixel((0, 0)))
    w, h = im.size
    out = []
    for band, channel in enumerate(im.split()):
        light = Image.new('F', (2, 2))
        light.putdata([float(t[band]) for t in tones])
        light = light.transform((w, h), Image.AFFINE, (1.0 / w, 0, 0.5, 0, 1.0 / h, 0.5), Image.BILINEAR)
        src, div = list(channel.getdata()), list(light.getdata())
        last = next((v for v in div if v > 1), 128.0)
        data = []
        for v, d in zip(src, div):
            last = d if d > 1 else last
            data.append(int(min(255, v / last * white[band])))
        flat = Image.new('L', (w, h))
        flat.putdata(data)
        out.append(flat)
    return Image.merge('RGB', out)


def dirt(im, seed, strength=0.10, streaks=14):
    """Alttan yukarı toz, yukarıdan aşağı akıntı izi."""
    random.seed(seed)
    w, h = im.size
    im = shade(im, noise(w, h, 90, 60), strength)
    im = shade(im, noise(w, h, 14, 120), strength * 0.7)
    veil = Image.new('L', (w, h))
    d = ImageDraw.Draw(veil)
    for _ in range(streaks):
        x = random.randrange(w)
        top = random.choice((0, 0, int(h * random.random() * 0.5)))
        d.rectangle((x, top, x + random.choice((1, 2, 3, 5)), top + int(h * (0.15 + random.random() * 0.5))), fill=random.randrange(40, 110))
    veil = veil.filter(ImageFilter.GaussianBlur(1.6))
    return Image.composite(Image.new('RGB', (w, h), (118, 108, 98)), im, veil.point(lambda v: int(v * 0.55)))


# ----- Tır -----

def near(gx, gy):
    """Yakın çekim ızgarasındaki nokta -> Mağaza resmi."""
    return 760 + gx / 2.0, 260 + gy / 2.0


def neutral(im, gain, floor=0):
    """Kırmızı boyayı griye çevirir: rengi oyunda malzeme verir (bizimki kırmızı, misafirinki yeşil ya da mavi)."""
    red = im.split()[0].point([max(floor, min(255, int(255 * (v * gain / 255) ** 0.72))) for v in range(256)])
    return Image.merge('RGB', [red] * 3)


def unred(im):
    """Renksiz parçanın kenarında kalan kırmızı boyayı koyu çerçeveye çevirir: misafirin tırı kırmızı değildir."""
    r, g, b = im.split()
    red = ImageChops.subtract(r, ImageChops.lighter(g, b)).point(lambda v: 255 if v > 46 else 0).filter(ImageFilter.MaxFilter(3))
    return Image.composite(Image.new('RGB', im.size, (30, 33, 41)), im, red)


def cab_front(shop):
    w, h = CELLS['cab-front'][2:]
    px = lambda x, y: ((x + 1.3) * w / 2.6, (3.75 - y) * h / 3.35)
    half = [
        (3.75, [(0.0, (500, 176)), (0.78, (600, 165)), (1.12, (690, 156)), (1.25, (720, 160)), (1.3, (730, 165))]),
        (3.3, [(0.0, (416, 300)), (0.78, (610, 288)), (1.12, (735, 284)), (1.25, (765, 282)), (1.3, (775, 284))]),
        (3.28, [(0.0, (402, 330)), (0.78, (612, 300)), (1.12, (752, 296)), (1.25, (766, 290)), (1.3, (778, 292))]),
        (2.3, [(0.0, (388, 692)), (0.78, (600, 686)), (1.12, (726, 664)), (1.25, (738, 672)), (1.3, (742, 672))]),
        (2.2, [(0.0, (384, 706)), (0.78, (600, 704)), (1.12, (722, 690)), (1.25, (738, 690)), (1.3, (744, 690))]),
        (1.96, [(0.0, (376, 806)), (0.78, (603, 806)), (1.12, (716, 800)), (1.25, (740, 798)), (1.3, (746, 798))]),
        (1.0, [(0.0, (372, 1124)), (0.78, (548, 1094)), (1.12, (716, 1150)), (1.25, (760, 1150)), (1.3, (766, 1150))]),
        (0.9, [(0.0, (372, 1142)), (0.78, (556, 1150)), (1.12, (716, 1170)), (1.25, (760, 1164)), (1.3, (766, 1164))]),
        (0.4, [(0.0, (372, 1296)), (0.78, (580, 1316)), (1.12, (716, 1326)), (1.25, (762, 1322)), (1.3, (768, 1322))]),
    ]
    rows = [(y, [(x, near(*p)) for x, p in row]) for y, row in half]
    im, done = grid(shop, (w, h), px, rows)
    im.paste(im.crop((w // 2, 0, w, h)).transpose(Image.FLIP_LEFT_RIGHT), (0, 0))
    grey = neutral(im, 1.62)
    # Renksiz boyanan parçalar: ızgara (üstünde camgöbeği çizgi), cam ve güneşlik, far yuvası.
    keep = Image.new('L', (w, h))
    d = ImageDraw.Draw(keep)
    for x0, y0, x1, y1 in ((-0.8, 1.975, 0.8, 0.98), (-1.14, 3.29, 1.14, 2.29)):
        d.rectangle((*px(x0, y0), *px(x1, y1)), fill=255)
    bright = unred(ImageEnhance.Brightness(im).enhance(1.25))
    out = Image.composite(bright, grey, keep)
    d = ImageDraw.Draw(out)
    a, b = px(-0.78, 1.95), px(0.78, 1.91)
    d.rectangle((a[0], a[1], b[0], b[1]), fill=(96, 226, 238))
    return out


def cab_side(shop):
    w, h = CELLS['cab-side'][2:]
    px = lambda z, y: ((z + 1.25) * w / 3.3, (3.75 - y) * h / 3.35)
    source = [
        (3.75, [(-0.9, (830, 150)), (-0.5, (900, 120)), (-0.1, (960, 100)), (0.4, (1030, 84)), (1.15, (1112, 74))]),
        (3.3, [(-0.72, (800, 226)), (-0.5, (850, 210)), (-0.1, (920, 206)), (0.4, (1010, 204)), (1.15, (1136, 196))]),
        (3.06, [(-0.82, (776, 392)), (-0.6, (800, 372)), (-0.06, (948, 398)), (0.4, (1060, 404)), (1.15, (1152, 410))]),
        (2.38, [(-1.1, (768, 672)), (-0.85, (800, 664)), (0.0, (946, 634)), (0.4, (1060, 614)), (1.15, (1164, 590))]),
        (2.2, [(-1.14, (758, 742)), (-0.9, (795, 730)), (0.0, (950, 700)), (0.4, (1060, 684)), (1.15, (1164, 668))]),
        (1.3, [(-1.14, (760, 926)), (-0.98, (800, 916)), (-0.4, (968, 884)), (0.2, (1080, 872)), (1.15, (1166, 866))]),
        (0.9, [(-1.14, (772, 1090)), (-0.98, (880, 1076)), (-0.4, (968, 1004)), (0.16, (1086, 1030)), (1.15, (1168, 992))]),
    ]
    rows = [(y, [(z, near(*p)) for z, p in row]) for y, row in source]
    im, done = grid(shop, (w, h), px, rows)
    # Tekerleğin arkasındaki basamak ile yakıt deposu.
    for rows in (
        [(0.9, [(0.12, near(776, 1134)), (1.15, near(876, 1122))]), (0.4, [(0.12, near(776, 1308)), (1.15, near(872, 1306))])],
        [(1.04, [(1.15, near(1098, 1052)), (2.05, near(1384, 1040))]), (0.46, [(1.15, near(1100, 1262)), (2.05, near(1384, 1218))])],
    ):
        part, mark = grid(shop, (w, h), px, rows)
        im.paste(part, (0, 0), mark)
        done = ImageChops.lighter(done, mark)
    im = spread(im, done)
    grey = neutral(im, 1.36)
    keep = Image.new('L', (w, h))
    d = ImageDraw.Draw(keep)
    d.polygon([px(-1.12, 2.37), px(-0.84, 3.08), px(-0.03, 3.08), px(0.02, 2.37)], fill=255)
    d.rectangle((*px(1.17, 1.06), *px(2.05, 0.4)), fill=255)
    return Image.composite(unred(ImageEnhance.Brightness(im).enhance(1.25)), grey, keep)


def cab_top(shop):
    """Kabinin üstü resimlerde görünmez: rüzgârlığın rengiyle, çizgileriyle boyanır. u = x, v = z (ön altta)."""
    w, h = CELLS['cab-top'][2:]
    im = Image.new('RGB', (w, h), (222, 222, 222))
    im = shade(im, noise(w, h, 60, 90), 0.10)
    d = ImageDraw.Draw(im)
    for x in (0.22, 0.5, 0.78):
        d.line((w * x, 0, w * x, h), fill=(168, 168, 168), width=2)
        d.line((w * x + 2, 0, w * x + 2, h), fill=(244, 244, 244), width=1)
    d.rectangle((2, 2, w - 3, h - 3), outline=(150, 150, 150), width=2)
    return dirt(im.filter(ImageFilter.GaussianBlur(0.6)), 21, 0.08, 6)


def cab_back(shop):
    w, h = CELLS['cab-back'][2:]
    im = shade(Image.new('RGB', (w, h), (176, 176, 176)), noise(w, h, 50, 90), 0.14)
    d = ImageDraw.Draw(im)
    d.rectangle((3, 3, w - 4, h - 4), outline=(104, 104, 104), width=3)
    for y in (0.3, 0.55):
        d.line((0, h * y, w, h * y), fill=(120, 120, 120), width=2)
    return dirt(im, 22, 0.1, 8)


def calm(im):
    """Beyaz sacın üstünde kalan akşam rengini söndürür; şeritler renkli kalır."""
    grey = im.convert('L')
    cool = Image.merge('RGB', [grey.point(lambda v: int(v * 0.985)), grey.point(lambda v: int(v * 0.995)), grey.point(lambda v: min(255, int(v * 1.01)))])
    pale = im.convert('HSV').split()[1].filter(ImageFilter.GaussianBlur(1)).point(lambda v: 185 if v < 62 else max(0, 185 - (v - 62) * 8))
    return Image.composite(cool, im, pale)


def trailer_side(fleet):
    size = CELLS['livery'][2:]
    im = perspective(fleet, [(1358, 326), (1889, 492), (1889, 738), (1358, 742)], size)
    w, h = size
    im = level(im, [(60, 30, 230, 90), (760, 24, 900, 50), (20, 150, 120, 200), (960, 190, 1120, 226)], (214, 217, 222))
    return calm(im)


def trailer_plain(livery):
    """Şeritsiz dorse (misafirler): şeridin değmediği sol üst köşe, aynalanarak üç kez."""
    w, h = livery.size
    part = w // 3
    half = livery.crop((4, 0, 4 + int(w * 0.32), int(h * 0.56))).resize((part, int(h * 0.56)))
    top = Image.new('RGB', (w, half.height))
    for i in range(3):
        top.paste(half if i % 2 == 0 else half.transpose(Image.FLIP_LEFT_RIGHT), (i * part, 0))
    im = Image.new('RGB', (w, h))
    low = top.crop((0, int(h * 0.12), w, half.height)).transpose(Image.FLIP_TOP_BOTTOM).resize((w, h - half.height))
    im.paste(low, (0, half.height))
    im.paste(top, (0, 0))
    rail = livery.crop((8, int(h * 0.94), 8 + w // 6, h))
    for i in range(6):
        part = rail if i % 2 == 0 else rail.transpose(Image.FLIP_LEFT_RIGHT)
        im.paste(part, (i * (w // 6), h - rail.height))
    return im


def trailer_roof():
    w, h = CELLS['trailer-roof'][2:]
    im = shade(Image.new('RGB', (w, h), (222, 224, 228)), noise(w, h, 160, 60), 0.035)
    d = ImageDraw.Draw(im)
    for i in range(1, 12):
        x = w * i / 12
        d.line((x, 0, x, h), fill=(176, 180, 188), width=2)
        d.line((x + 2, 0, x + 2, h), fill=(244, 245, 247), width=2)
    for y in (4, h - 5):
        d.line((0, y, w, y), fill=(150, 156, 166), width=5)
    im = im.filter(ImageFilter.GaussianBlur(0.7))
    # Yağmurun bıraktığı toz: ortada birikir, kenarlara akar.
    random.seed(31)
    veil = Image.new('L', (w, h))
    d = ImageDraw.Draw(veil)
    for _ in range(60):
        x, y = random.randrange(w), random.randrange(h)
        d.ellipse((x - random.randrange(10, 60), y - random.randrange(3, 14), x + random.randrange(10, 60), y + random.randrange(3, 14)), fill=random.randrange(20, 60))
    veil = veil.filter(ImageFilter.GaussianBlur(9))
    return Image.composite(Image.new('RGB', (w, h), (150, 146, 142)), im, veil.point(lambda v: int(v * 0.5)))


def trailer_front(fleet):
    im = perspective(fleet, [(1062, 358), (1308, 320), (1308, 748), (1062, 742)], CELLS['trailer-front'][2:])
    return level(im.crop((14, 0, *im.size)).resize(im.size), [(20, 20, 100, 80), (150, 20, 220, 80), (16, 150, 60, 210), (180, 120, 225, 190)], (214, 217, 222))


def trailer_rear():
    """Arka kapılar: iki kanat, menteşeler, kilit çubukları, kırmızı-beyaz şerit."""
    w, h = CELLS['trailer-rear'][2:]
    im = shade(Image.new('RGB', (w, h), (222, 224, 228)), noise(w, h, 60, 90), 0.10)
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w - 1, h - 1), outline=(120, 128, 140), width=13)
    d.line((w / 2, 12, w / 2, h - 12), fill=(70, 76, 88), width=3)
    for x in (0.264, 0.40, 0.60, 0.736):
        d.line((w * x, 14, w * x, h - 14), fill=(132, 140, 152), width=4)
        d.line((w * x + 3, 14, w * x + 3, h - 14), fill=(90, 96, 108), width=1)
        for y in (0.12, 0.62, 0.9):
            d.rectangle((w * x - 4, h * y - 3, w * x + 5, h * y + 3), fill=(92, 99, 112))
    for x in (0.07, 0.93):
        for y in (0.16, 0.38, 0.62, 0.86):
            d.rectangle((w * x - 7, h * y - 3, w * x + 7, h * y + 3), fill=(96, 103, 116))
    for i in range(12):
        x = 14 + i * (w - 28) / 12
        d.rectangle((x, h - 26, x + (w - 28) / 12, h - 19), fill=(196, 44, 38) if i % 2 == 0 else (236, 236, 236))
    return dirt(im.filter(ImageFilter.GaussianBlur(0.5)), 41, 0.10, 12)


def tyre(w, h):
    """Lastiğin yanağı."""
    im = Image.new('RGB', (w, h), (36, 37, 43))
    d = ImageDraw.Draw(im)
    for r, tone in ((0.49, (30, 31, 36)), (0.45, (48, 50, 56)), (0.41, (38, 39, 45)), (0.36, (24, 25, 30))):
        d.ellipse((w * (0.5 - r), h * (0.5 - r), w * (0.5 + r), h * (0.5 + r)), fill=tone)
    return im


def set_in(im, hub, share):
    """Jantı lastiğin ortasına oturtur."""
    w, h = im.size
    hub = hub.resize((int(w * share), int(h * share)), Image.LANCZOS)
    mask = Image.new('L', hub.size)
    ImageDraw.Draw(mask).ellipse((1, 1, hub.width - 2, hub.height - 2), fill=255)
    im.paste(hub, ((w - hub.width) // 2, (h - hub.height) // 2), mask.filter(ImageFilter.GaussianBlur(0.8)))
    return im


def wheel(shop):
    """Ön tekerleğin yüzü: lastik yanağı ve jant, dairesi düzeltilmiş."""
    w, h = CELLS['wheel'][2:]
    hub = shop.crop((int(near(915, 0)[0]), int(near(0, 1120)[1]), int(near(1030, 0)[0]) + 1, int(near(0, 1332)[1]) + 1))
    return set_in(tyre(w, h), ImageEnhance.Brightness(hub).enhance(1.25), 0.66)


def spokes(count, face, hole, ring):
    """Özelleştirme için ikinci ve üçüncü jant: düz renk, kollu."""
    import math
    n = 512
    im = Image.new('RGB', (n, n), ring)
    d = ImageDraw.Draw(im)
    d.ellipse((34, 34, n - 34, n - 34), fill=hole)
    for i in range(count):
        a = 2 * math.pi * i / count
        for k in range(-1, 2, 2):
            x, y = math.cos(a + k * 0.16), math.sin(a + k * 0.16)
            d.line((n / 2, n / 2, n / 2 + x * 216, n / 2 + y * 216), fill=face, width=30)
    d.ellipse((n / 2 - 92, n / 2 - 92, n / 2 + 92, n / 2 + 92), fill=face)
    d.ellipse((n / 2 - 46, n / 2 - 46, n / 2 + 46, n / 2 + 46), fill=hole)
    for i in range(10):
        a = 2 * math.pi * (i + 0.5) / 10
        x, y = n / 2 + math.cos(a) * 70, n / 2 + math.sin(a) * 70
        d.ellipse((x - 11, y - 11, x + 11, y + 11), fill=ring)
    light = Image.new('L', (2, 2))
    light.putdata([190, 150, 130, 84])
    return shade(im, light.resize((n, n), Image.BICUBIC), 0.55)


def small_wheel(lift):
    """Forkliftin tekerleği kendi resminden; kamyonetinki de aynıdır."""
    return set_in(tyre(*CELLS['small-wheel'][2:]), ImageEnhance.Brightness(lift.crop((1107 - 160, 1185 - 160, 1107 + 160, 1185 + 160))).enhance(1.25), 1.0)


# ----- Forklift, yük, çalışan -----

def lift_side(lift):
    """Forkliftin yan yüzü: z −0,28 (ön, sağda) … 1,30 (arka, solda); y 0,25 … 1,15. u arkadan öne."""
    w, h = CELLS['lift-side'][2:]
    px = lambda z, y: ((1.3 - z) * w / 1.58, (1.15 - y) * h / 0.9)
    zs = [(1.3, 186), (0.95, 378), (0.5, 690), (-0.12, 1107), (-0.28, 1180)]
    rows = [(y, [(z, (x, v)) for z, x in zs]) for y, v in ((1.15, 818), (0.95, 905), (0.6, 1060), (0.25, 1248))]
    im, done = grid(lift, (w, h), px, rows)
    # Gece lacivertinin göründüğü boşluklar sarıya döner; siyah parçalar kalır.
    r, g, b = im.split()
    night = ImageChops.subtract(b, r).point(lambda v: 255 if v > 9 else 0).filter(ImageFilter.MaxFilter(3))
    return ImageEnhance.Brightness(Image.composite(Image.new('RGB', (w, h), (48, 51, 58)), im, night)).enhance(1.12)


def lift_front():
    """Forkliftin önü ve arkası: sarı sac, hava ızgarası, iki uyarı çizgisi."""
    w, h = CELLS['lift-front'][2:]
    im = shade(Image.new('RGB', (w, h), (234, 168, 44)), noise(w, h, 40, 50), 0.10)
    d = ImageDraw.Draw(im)
    d.rectangle((2, 2, w - 3, h - 3), outline=(150, 100, 30), width=3)
    for i in range(6):
        d.rectangle((w * 0.28, h * (0.34 + i * 0.07), w * 0.72, h * (0.37 + i * 0.07)), fill=(54, 52, 50))
    for i in range(8):
        d.polygon([(w * i / 8, h), (w * (i + 0.5) / 8, h), (w * (i + 1) / 8, h * 0.9), (w * (i + 0.5) / 8, h * 0.9)], fill=(48, 46, 46))
    return dirt(im.filter(ImageFilter.GaussianBlur(0.6)), 71, 0.08, 6)


def warm(im, gain=1.16):
    return ImageEnhance.Brightness(im).enhance(gain)


def carton(goods):
    return warm(goods.crop((156, 208, 462, 460)).resize(CELLS['carton'][2:], Image.LANCZOS))


def carton_top(goods):
    return warm(perspective(goods, [(196, 150), (424, 150), (460, 199), (156, 199)], CELLS['carton-top'][2:]), 1.08)


def load(goods):
    return warm(goods.crop((762, 192, 1372, 380)).resize(CELLS['load'][2:], Image.LANCZOS))


def load_top(goods):
    """Yükün üstü: altı kolinin kapağı, bantları ve yandan gelen turkuaz kayış."""
    w, h = CELLS['load-top'][2:]
    one = carton_top(goods)
    im = Image.new('RGB', (w, h), (96, 66, 42))
    random.seed(81)
    for x0, x1 in ((0.0, 0.28), (0.285, 0.525), (0.53, 0.76), (0.765, 1.0)):
        for y0, y1 in ((0.0, 0.47), (0.48, 1.0)):
            box = (int(x0 * w) + 1, int(y0 * h) + 1, int(x1 * w) - 1, int(y1 * h) - 1)
            part = one if (x0 > 0.5) == (y0 > 0.2) else one.transpose(Image.ROTATE_90)
            im.paste(ImageEnhance.Brightness(part).enhance(random.uniform(0.9, 1.08)).resize((box[2] - box[0], box[3] - box[1]), Image.LANCZOS), box[:2])
    d = ImageDraw.Draw(im)
    d.rectangle((w * 0.715, 0, w * 0.765, h), fill=(64, 176, 178))
    d.line((w * 0.715, 0, w * 0.715, h), fill=(34, 104, 110), width=1)
    return im


def wood(goods):
    return warm(goods.crop((752, 388, 1186, 404)).resize(CELLS['wood'][2:], Image.LANCZOS))


def vest(worker):
    """Çalışanın yeleği, personel resminden."""
    return warm(worker.crop((622, 402, 886, 800)).resize(CELLS['vest'][2:], Image.LANCZOS), 1.2)


# ----- Başka şirketlerin araçları (rengi malzeme verir) -----

def curtain():
    """Perdeli dorsenin yanı: branda kıvrımları, kayışlar, tokalar; altta ray."""
    w, h = CELLS['curtain'][2:]
    im = Image.new('RGB', (w, h), (222, 222, 222))
    fold = Image.new('L', (w, 1))
    import math
    fold.putdata([int(128 + 46 * math.sin(x / 9.5) + 26 * math.sin(x / 23.0 + 1)) for x in range(w)])
    im = shade(im, fold.resize((w, h)), 0.22)
    d = ImageDraw.Draw(im)
    for i in range(14):
        x = w * (i + 0.5) / 14
        d.rectangle((x - 3, 8, x + 3, h - 14), fill=(150, 150, 150))
        d.line((x + 4, 8, x + 4, h - 14), fill=(112, 112, 112), width=1)
        d.rectangle((x - 5, h - 34, x + 5, h - 22), fill=(74, 74, 76))
    d.rectangle((0, 0, w, 8), fill=(120, 120, 122))
    d.rectangle((0, h - 12, w, h), fill=(104, 104, 106))
    return dirt(im.filter(ImageFilter.GaussianBlur(0.5)), 91, 0.05, 18)


def steel_box():
    """Konteynerin yan sacı: dikey oluklar, üst ve alt kiriş, köşe parçaları."""
    w, h = CELLS['steel-box'][2:]
    im = Image.new('RGB', (w, h), (204, 204, 204))
    d = ImageDraw.Draw(im)
    step = w / 26.0
    for i in range(27):
        x = i * step
        d.rectangle((x, 0, x + step * 0.38, h), fill=(158, 158, 158))
        d.rectangle((x + step * 0.46, 0, x + step * 0.62, h), fill=(236, 236, 236))
    im = im.filter(ImageFilter.GaussianBlur(0.9))
    d = ImageDraw.Draw(im)
    for box in ((0, 0, w, 11), (0, h - 13, w, h), (0, 0, 10, h), (w - 10, 0, w, h)):
        d.rectangle(box, fill=(178, 178, 178))
    for x in (0, w - 16):
        for y in (0, h - 14):
            d.rectangle((x, y, x + 16, y + 14), fill=(110, 110, 112))
    im = dirt(im, 92, 0.12, 20)
    rust = Image.new('L', (w, h))
    d = ImageDraw.Draw(rust)
    for _ in range(16):
        x, y = random.randrange(w), random.choice((11, 11, h - 30))
        d.rectangle((x, y, x + random.choice((1, 2, 3)), y + random.randrange(6, 40)), fill=random.randrange(70, 150))
    return Image.composite(Image.new('RGB', (w, h), (136, 84, 60)), im, rust.filter(ImageFilter.GaussianBlur(1.4)).point(lambda v: int(v * 0.6)))


def van_side():
    """Kamyonetin yanı: z −2,8 (ön, solda) … 2,86; y 0,32 … 2,5. Kapı çizgileri, sürgü rayı, çamurluklar, cam."""
    w, h = CELLS['van-side'][2:]
    px = lambda z, y: ((z + 2.8) * w / 5.66, (2.5 - y) * h / 2.18)
    im = shade(Image.new('RGB', (w, h), (232, 232, 232)), noise(w, h, 80, 40), 0.08)
    d = ImageDraw.Draw(im)
    for z in (-0.72, 0.62, 2.62):
        d.line((*px(z, 2.34), *px(z, 0.62)), fill=(150, 150, 150), width=2)
    d.line((*px(0.62, 1.46), *px(2.62, 1.46)), fill=(120, 120, 120), width=3)
    d.line((*px(-2.7, 1.12), *px(2.8, 1.12)), fill=(196, 196, 196), width=2)
    d.rectangle((*px(-0.6, 1.24), *px(-0.42, 1.18)), fill=(60, 60, 62))
    d.rectangle((*px(0.68, 1.24), *px(0.86, 1.18)), fill=(60, 60, 62))
    d.rectangle((*px(-2.8, 0.58), *px(2.86, 0.32)), fill=(74, 76, 80))
    for z in (-1.85, 1.9):
        a, b = px(z - 0.52, 0.94), px(z + 0.52, -0.1)
        d.ellipse((*a, *b), fill=(36, 37, 42))
    d.polygon([px(-1.78, 1.44), px(-1.42, 2.2), px(-0.84, 2.2), px(-0.84, 1.44)], fill=(38, 48, 62))
    d.line((*px(-1.62, 1.52), *px(-1.2, 2.14)), fill=(92, 112, 134), width=3)
    return dirt(im.filter(ImageFilter.GaussianBlur(0.6)), 93, 0.07, 10)


def van_front():
    """Kamyonetin önü ve arkası: ızgara, farların yuvası, tampon."""
    w, h = CELLS['van-front'][2:]
    im = shade(Image.new('RGB', (w, h), (228, 228, 228)), noise(w, h, 50, 40), 0.08)
    d = ImageDraw.Draw(im)
    d.rectangle((w * 0.24, h * 0.56, w * 0.76, h * 0.68), fill=(44, 46, 52))
    for i in range(3):
        d.line((w * 0.25, h * (0.585 + i * 0.035), w * 0.75, h * (0.585 + i * 0.035)), fill=(96, 98, 104), width=1)
    d.rectangle((0, h * 0.86, w, h), fill=(74, 76, 80))
    d.line((w * 0.5, 0, w * 0.5, h * 0.5), fill=(170, 170, 170), width=2)
    return dirt(im.filter(ImageFilter.GaussianBlur(0.6)), 94, 0.06, 5)


def cold():
    """Soğuk odanın yalıtımlı paneli: geniş beyaz levhalar, ince derzler."""
    w, h = CELLS['cold'][2:]
    im = shade(Image.new('RGB', (w, h), (232, 238, 244)), noise(w, h, 90, 60), 0.06)
    d = ImageDraw.Draw(im)
    for i in range(1, 7):
        x = w * i / 7
        d.line((x, 0, x, h), fill=(166, 178, 192), width=2)
        d.line((x + 2, 0, x + 2, h), fill=(250, 252, 254), width=1)
    d.rectangle((0, 0, w, 4), fill=(150, 164, 180))
    d.rectangle((0, h - 6, w, h), fill=(132, 144, 158))
    return dirt(im.filter(ImageFilter.GaussianBlur(0.5)), 95, 0.05, 8)


# ----- Duvar ve rampa -----

WALL_METERS = (24.3, 8.1)


def wall():
    """Sac panelli depo duvarı: 3 m'lik panel sıraları, ek yerleri, yağmur izleri, altta çamur."""
    w, h = CELLS['wall'][2:]
    scale = w / WALL_METERS[0]
    random.seed(11)
    im = Image.new('RGB', (w, h), (214, 212, 205))
    im = shade(im, noise(w, h, 300, 190), 0.05)
    im = shade(im, noise(w, h, 80, 50), 0.03)
    im = shade(im, noise(w, h, 9, 150), 0.035)
    d = ImageDraw.Draw(im)
    columns = [(0.15 + i * 3.0) * scale for i in range(-1, 10)]
    rows = [h - 2.75 * scale, h - 5.35 * scale]
    # Her panel kendi tonunda.
    tone = Image.new('L', (w, h), 128)
    t = ImageDraw.Draw(tone)
    edges = [0] + rows[::-1] + [h]
    for a, b in zip(columns, columns[1:]):
        for c, e in zip(edges, edges[1:]):
            t.rectangle((a, c, b, e), fill=128 + random.randrange(-26, 27))
    im = shade(im, tone, 0.22)
    # İnce oluk çizgileri.
    d = ImageDraw.Draw(im, 'RGBA')
    step = 0.3037 * scale
    for i in range(int(w / step) + 1):
        d.line((i * step, 0, i * step, h), fill=(96, 98, 108, 34), width=2)
        d.line((i * step + 2, 0, i * step + 2, h), fill=(255, 255, 255, 30), width=1)
    for x in columns[1:-1]:
        d.line((x, 0, x, h), fill=(92, 96, 108, 190), width=3)
        d.line((x + 3, 0, x + 3, h), fill=(248, 247, 242, 120), width=2)
    for y in rows:
        d.line((0, y, w, y), fill=(92, 96, 108, 190), width=3)
        d.line((0, y + 3, w, y + 3), fill=(248, 247, 242, 120), width=2)
        for x in columns:
            for k in (-0.35, 0.35):
                d.ellipse((x + k * scale - 2, y + 8, x + k * scale + 2, y + 12), fill=(110, 112, 122, 170))
    im = im.filter(ImageFilter.GaussianBlur(0.6))
    # Yağmur izleri: saçağın ve yatay ek yerlerinin altından akar.
    veil = Image.new('L', (w, h))
    v = ImageDraw.Draw(veil)
    for _ in range(170):
        x = random.randrange(w)
        top = random.choice([0, 0, rows[1], rows[0]])
        long = random.random() ** 2 * 1.9 * scale + 0.25 * scale
        wide = random.choice((1, 1, 2, 3, 4, 7))
        power = random.randrange(60, 150)
        for k in range(8):
            v.rectangle((x, top + long * k / 8, x + wide, top + long * (k + 1) / 8), fill=int(power * (1 - k / 8)))
    veil = veil.filter(ImageFilter.GaussianBlur(1.8))
    im = Image.composite(Image.new('RGB', (w, h), (112, 108, 106)), im, veil.point(lambda q: int(q * 0.62)))
    rust = Image.new('L', (w, h))
    v = ImageDraw.Draw(rust)
    for _ in range(26):
        x, top = random.choice(columns[1:-1]) + random.choice((-0.35, 0.35, 0.0)) * scale, random.choice(rows) + 10
        long = (0.2 + random.random() * 0.7) * scale
        for k in range(6):
            v.rectangle((x - 1, top + long * k / 6, x + 1, top + long * (k + 1) / 6), fill=int(150 * (1 - k / 6)))
    im = Image.composite(Image.new('RGB', (w, h), (150, 92, 62)), im, rust.filter(ImageFilter.GaussianBlur(1.2)).point(lambda q: int(q * 0.7)))
    # Yerden sıçrayan çamur.
    low = Image.new('L', (1, h))
    low.putdata([int(max(0, (y - (h - 1.5 * scale)) / (1.5 * scale)) ** 1.6 * 150) for y in range(h)])
    mud = ImageChops.multiply(low.resize((w, h)), noise(w, h, 40, 60).point(lambda q: min(255, q + 70)))
    return Image.composite(Image.new('RGB', (w, h), (104, 98, 92)), im, mud)


def concrete(size, seed, base=(168, 174, 182)):
    random.seed(seed)
    w, h = size
    im = Image.new('RGB', size, base)
    im = shade(im, noise(w, h, 80, 80), 0.07)
    im = shade(im, noise(w, h, 20, 20), 0.035)
    return shade(im, noise(w, h, 4, 4), 0.03)


def dock_front():
    """Rampanın alnı: koyu yükleme köprüsü, lastik tamponlar, pas ve darbe izleri."""
    w, h = CELLS['dock-front'][2:]
    im = concrete((w, h), 51)
    d = ImageDraw.Draw(im, 'RGBA')
    d.rectangle((w * 0.16, 0, w * 0.84, h * 0.62), fill=(52, 57, 67, 255))
    d.rectangle((w * 0.18, h * 0.05, w * 0.82, h * 0.50), fill=(70, 76, 88, 255))
    for i in range(14):
        x = w * (0.19 + i * 0.045)
        d.ellipse((x, h * 0.09, x + 3, h * 0.09 + 3), fill=(120, 127, 140, 255))
    for x in (0.28, 0.66):
        d.rectangle((w * x, h * 0.48, w * (x + 0.06), h * 0.58), fill=(38, 42, 50, 255))
    im = im.filter(ImageFilter.GaussianBlur(0.5))
    veil = Image.new('L', (w, h))
    v = ImageDraw.Draw(veil)
    random.seed(52)
    for _ in range(26):
        x = random.choice((random.uniform(0.02, 0.16), random.uniform(0.84, 0.98), random.uniform(0.2, 0.8))) * w
        top = h * 0.62 if 0.18 * w < x < 0.82 * w else h * 0.1
        long = random.uniform(0.15, 0.6) * h
        for k in range(6):
            v.rectangle((x, top + long * k / 6, x + random.choice((1, 2, 4)), top + long * (k + 1) / 6), fill=int(random.randrange(90, 190) * (1 - k / 6)))
    return Image.composite(Image.new('RGB', (w, h), (138, 88, 62)), im, veil.filter(ImageFilter.GaussianBlur(1.3)).point(lambda q: int(q * 0.75)))


def dock_top():
    """Rampanın üstü: beton, forkliftin lastik izleri, çizik demir ağız."""
    w, h = CELLS['dock-top'][2:]
    im = concrete((w, h), 53, (160, 166, 174))
    veil = Image.new('L', (w, h))
    v = ImageDraw.Draw(veil)
    random.seed(54)
    for _ in range(9):
        x = w * (0.5 + random.choice((-1, 1)) * random.uniform(0.10, 0.17))
        bend = random.uniform(-0.1, 0.1) * w
        v.line([(x + bend * (k / 8) ** 2, h * k / 8) for k in range(9)], fill=random.randrange(70, 150), width=random.choice((6, 8, 10)))
    im = Image.composite(Image.new('RGB', (w, h), (74, 78, 86)), im, veil.filter(ImageFilter.GaussianBlur(2.2)).point(lambda q: int(q * 0.6)))
    return dirt(im, 55, 0.06, 0)


SLATE = (82, 101, 126)


def ribs(w, h, step, tone, deep, high):
    """Kenetli sac: boydan boya kaburgalar."""
    im = Image.new('RGB', (w, h), tone)
    d = ImageDraw.Draw(im)
    for i in range(int(w / step) + 2):
        x = i * step
        d.rectangle((x, 0, x + max(1.5, step * 0.10), h), fill=tuple(int(v * deep) for v in tone))
        d.rectangle((x + step * 0.13, 0, x + step * 0.13 + max(1, step * 0.07), h), fill=tuple(min(255, int(v * high)) for v in tone))
    return im


def canopy():
    """Rampa saçağı: çatının sacından. u = boyunca, v = derinlik."""
    w, h = CELLS['canopy'][2:]
    im = shade(ribs(w, h, w / 14.0, SLATE, 0.72, 1.34).filter(ImageFilter.GaussianBlur(0.8)), noise(w, h, 60, 40), 0.16)
    return dirt(im, 61, 0.10, 10)


ROOF_METERS = (24.6, 8.4)


def roof():
    """Çatının bir yüzü: kenetli sac, levha tonları, mahyadan saçağa akan izler. u = boyunca, v = saçak (altta) -> mahya (üstte)."""
    w, h = CELLS['roof'][2:]
    random.seed(63)
    scale = w / ROOF_METERS[0]
    im = ribs(w, h, 0.6 * scale, SLATE, 0.74, 1.30).filter(ImageFilter.GaussianBlur(0.7))
    tone = Image.new('L', (w, h), 128)
    d = ImageDraw.Draw(tone)
    x = 0.0
    while x < w:
        wide = random.choice((1, 2, 2, 3)) * 0.6 * scale
        cut = random.choice((0.38, 0.5, 0.62)) * h
        for a, b in ((0, cut), (cut, h)):
            d.rectangle((x, a, x + wide, b), fill=128 + random.randrange(-34, 35))
        x += wide
    im = shade(im, tone, 0.30)
    im = shade(im, noise(w, h, 170, 90), 0.20)
    im = shade(im, noise(w, h, 12, 90), 0.10)
    d = ImageDraw.Draw(im, 'RGBA')
    for y in (0.36, 0.70):
        d.line((0, h * y, w, h * y), fill=(40, 52, 70, 130), width=2)
        d.line((0, h * y + 2, w, h * y + 2), fill=(176, 196, 222, 70), width=1)
    veil = Image.new('L', (w, h))
    v = ImageDraw.Draw(veil)
    for _ in range(120):
        x, top = random.randrange(w), random.choice((0, 0, 0.36 * h, 0.70 * h))
        long = random.uniform(0.1, 0.55) * h
        for k in range(8):
            v.rectangle((x, top + long * k / 8, x + random.choice((1, 2, 3, 6)), top + long * (k + 1) / 8), fill=int(random.randrange(60, 140) * (1 - k / 8)))
    im = Image.composite(Image.new('RGB', (w, h), (44, 50, 62)), im, veil.filter(ImageFilter.GaussianBlur(1.8)).point(lambda q: int(q * 0.55)))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, 9), fill=(112, 132, 158))
    d.line((0, 10, w, 10), fill=(46, 58, 76), width=2)
    d.rectangle((0, h - 7, w, h), fill=(58, 72, 92))
    return im


def skylight():
    """Çatı penceresi: camları gökyüzünü alır, birkaçında içerinin ışığı."""
    w, h = CELLS['skylight'][2:]
    im = Image.new('RGB', (w, h), (30, 40, 56))
    d = ImageDraw.Draw(im)
    random.seed(64)
    for i in range(16):
        x = w * i / 16
        tone = (206, 168, 112) if i in (3, 4, 9, 13) else random.choice(((74, 104, 136), (86, 118, 150), (64, 92, 124)))
        d.rectangle((x + 2, 4, x + w / 16 - 2, h - 5), fill=tone)
        d.line((x + 4, h - 8, x + w / 16 - 5, 7), fill=tuple(min(255, v + 34) for v in tone), width=2)
    return im.filter(ImageFilter.GaussianBlur(0.6))


def unit():
    """Çatıdaki havalandırma: sac kutu, yuvarlak ızgara."""
    w, h = CELLS['unit'][2:]
    im = shade(Image.new('RGB', (w, h), (150, 160, 172)), noise(w, h, 40, 40), 0.12)
    d = ImageDraw.Draw(im)
    d.rectangle((3, 3, w - 4, h - 4), outline=(92, 102, 116), width=4)
    for r, tone in ((0.36, (58, 66, 78)), (0.31, (88, 98, 112)), (0.25, (54, 62, 74)), (0.18, (88, 98, 112)), (0.11, (54, 62, 74)), (0.05, (120, 130, 144))):
        d.ellipse((w * (0.5 - r), h * (0.5 - r), w * (0.5 + r), h * (0.5 + r)), fill=tone)
    return dirt(im.filter(ImageFilter.GaussianBlur(0.6)), 65, 0.08, 6)


def door():
    """Sarmal kapı: yatay lameller, altta sürtünme izi. Renk malzemeden gelir."""
    w, h = CELLS['door'][2:]
    im = Image.new('RGB', (w, h), (222, 222, 222))
    d = ImageDraw.Draw(im)
    step = h / 16.0
    for i in range(17):
        y = i * step
        d.rectangle((0, y, w, y + step * 0.16), fill=(146, 146, 146))
        d.rectangle((0, y + step * 0.2, w, y + step * 0.36), fill=(250, 250, 250))
    im = shade(im.filter(ImageFilter.GaussianBlur(0.8)), noise(w, h, 70, 50), 0.12)
    return dirt(im, 62, 0.10, 12)


# ----- Zemin: kendi dosyalarında, yan yana dizilir -----

GROUND = 512


def around(cell_x, cell_y, contrast=1.0, side=GROUND):
    """Kenarları birbirini tutan leke: yan yana dizilince ek yeri görünmez."""
    nx, ny = max(2, side // cell_x), max(2, side // cell_y)
    small = Image.new('L', (nx, ny))
    small.putdata([int(128 + (random.random() - 0.5) * 255 * contrast) for _ in range(nx * ny)])
    wide = Image.new('L', (nx * 3, ny * 3))
    for i in range(3):
        for j in range(3):
            wide.paste(small, (i * nx, j * ny))
    return wide.resize((side * 3, side * 3), Image.BICUBIC).crop((side, side, side * 2, side * 2))


def wrapped(draw, side=GROUND):
    """Çizilen her şey dokuz kez, bir kare arayla çizilir; ortadaki kare alınır."""
    big = Image.new('L', (side * 3, side * 3))
    d = ImageDraw.Draw(big)
    for i in range(3):
        for j in range(3):
            state = random.getstate()
            draw(d, i * side, j * side)
            if (i, j) != (2, 2):
                random.setstate(state)
    return big


def crack(d, x, y, steps, spread, width, tone):
    import math
    a = random.uniform(0, 2 * math.pi)
    for _ in range(steps):
        a += random.uniform(-spread, spread)
        nx, ny = x + math.cos(a) * random.uniform(5, 13), y + math.sin(a) * random.uniform(5, 13)
        d.line((x, y, nx, ny), fill=tone, width=width)
        x, y = nx, ny


def ground(seed, grain, blots, strokes, cracks, patches):
    """Gri zemin dokusu; rengi malzeme verir. Ortalaması beyaza yakındır."""
    random.seed(seed)
    side = GROUND
    im = Image.new('RGB', (side, side), (226, 226, 226))
    im = shade(im, around(150, 130), blots)
    im = shade(im, around(52, 44), blots * 0.65)
    im = shade(im, around(6, 90), strokes)
    im = shade(im, around(3, 3), grain)

    def stains(d, ox, oy):
        for _ in range(9):
            x, y, r = ox + random.randrange(side), oy + random.randrange(side), random.randrange(7, 26)
            d.ellipse((x - r, y - r * 0.7, x + r, y + r * 0.7), fill=random.randrange(40, 120))

    def lines(d, ox, oy):
        for _ in range(cracks):
            crack(d, ox + random.randrange(side), oy + random.randrange(side), random.randrange(8, 20), 0.5, 1, random.randrange(90, 170))

    def mends(d, ox, oy):
        for _ in range(patches):
            x, y = ox + random.randrange(side), oy + random.randrange(side)
            d.rectangle((x, y, x + random.randrange(50, 120), y + random.randrange(36, 80)), fill=random.randrange(70, 130))

    dark = Image.new('RGB', (side, side), (128, 128, 130))
    for draw, blur, power in ((stains, 7, 0.55), (mends, 1.2, 0.5), (lines, 0.6, 0.9)):
        veil = wrapped(draw).filter(ImageFilter.GaussianBlur(blur)).crop((side, side, side * 2, side * 2))
        im = Image.composite(dark, im, veil.point(lambda q: int(q * power)))
    return im


def tyre_mark():
    """Lastik izi: u = iki tekerleğin genişliği boyunca, v = yol boyunca (yan yana dizilir). Koyuluk saydamlıktadır."""
    w, h = 64, 128
    random.seed(102)
    mask = Image.new('L', (w, h))
    d = ImageDraw.Draw(mask)
    for x0, x1, tone in ((8, 28, 150), (36, 56, 150)):
        d.rectangle((x0, 0, x1, h), fill=tone)
        for x in range(x0 + 4, x1 - 2, 6):
            d.line((x, 0, x, h), fill=84, width=2)
    mask = mask.filter(ImageFilter.GaussianBlur(1.6))
    soft = around(16, 32, side=128).crop((0, 0, w, h))
    mask = ImageChops.multiply(mask, soft.point(lambda v: min(255, int(v * 0.9 + 90))))
    for x in range(w):
        for y in (0, h - 1):
            mask.putpixel((x, y), (mask.getpixel((x, 0)) + mask.getpixel((x, h - 1))) // 2)
    im = Image.new('RGBA', (w, h), (18, 20, 26, 0))
    im.putalpha(mask)
    return im


def place(sheet, name, im):
    """Hücreyi koyar; kenarını dışarı 7 piksel uzatır ki uzaktan komşusunun rengi karışmasın."""
    x, y, w, h = CELLS[name]
    assert im.size == (w, h), (name, im.size)
    for r in range(7, 0, -1):
        sheet.paste(im.resize((w + 2 * r, h + 2 * r)), (x - r, y - r))
    sheet.paste(im.crop((0, 0, w, 1)).resize((w, 7)), (x, y - 7))
    sheet.paste(im.crop((0, h - 1, w, h)).resize((w, 7)), (x, y + h))
    sheet.paste(im.crop((0, 0, 1, h)).resize((7, h)), (x - 7, y))
    sheet.paste(im.crop((w - 1, 0, w, h)).resize((7, h)), (x + w, y))
    sheet.paste(im, (x, y))


def main():
    shop = Image.open(os.path.join(PICTURES, 'magaza-tir-sofor-1.jpg')).convert('RGB')
    fleet = Image.open(os.path.join(PICTURES, 'filo-dorse-1.jpg')).convert('RGB')
    lift = Image.open(os.path.join(PICTURES, 'raf-forklift-1.jpg')).convert('RGB')
    goods = Image.open(os.path.join(PICTURES, 'dorse-yuk-1.jpg')).convert('RGB')
    worker = Image.open(os.path.join(PICTURES, 'personel-isci-1.jpg')).convert('RGB')
    sheet = Image.new('RGB', (SIDE, SIDE), (128, 128, 128))
    side = trailer_side(fleet)
    place(sheet, 'wall', wall())
    place(sheet, 'livery', side)
    place(sheet, 'trailer', trailer_plain(side))
    place(sheet, 'trailer-roof', trailer_roof())
    place(sheet, 'cab-side', cab_side(shop))
    place(sheet, 'cab-front', cab_front(shop))
    place(sheet, 'cab-top', cab_top(shop))
    place(sheet, 'cab-back', cab_back(shop))
    place(sheet, 'trailer-rear', trailer_rear())
    place(sheet, 'trailer-front', trailer_front(fleet))
    place(sheet, 'wheel', wheel(shop))
    place(sheet, 'dock-front', dock_front())
    place(sheet, 'dock-top', dock_top())
    place(sheet, 'canopy', canopy())
    place(sheet, 'door', door())
    place(sheet, 'rim-1', set_in(tyre(128, 128), spokes(6, (214, 220, 230), (44, 48, 58), (168, 176, 190)), 0.70))
    place(sheet, 'rim-2', set_in(tyre(128, 128), spokes(8, (74, 80, 94), (22, 24, 30), (58, 64, 76)), 0.70))
    place(sheet, 'small-wheel', small_wheel(lift))
    place(sheet, 'vest', vest(worker))
    place(sheet, 'carton', carton(goods))
    place(sheet, 'carton-top', carton_top(goods))
    place(sheet, 'load', load(goods))
    place(sheet, 'load-top', load_top(goods))
    place(sheet, 'wood', wood(goods))
    place(sheet, 'lift-side', lift_side(lift))
    place(sheet, 'lift-front', lift_front())
    place(sheet, 'roof', roof())
    place(sheet, 'skylight', skylight())
    place(sheet, 'unit', unit())
    place(sheet, 'curtain', curtain())
    place(sheet, 'steel-box', steel_box())
    place(sheet, 'van-side', van_side())
    place(sheet, 'van-front', van_front())
    place(sheet, 'cold', cold())
    d = ImageDraw.Draw(sheet)
    for i, tone in enumerate(SWATCHES.values()):
        d.rectangle((1576 + i * 40, 1212, 1576 + i * 40 + 39, 1251), fill=tone)
    sheet.save(OUT, optimize=True)
    print(OUT, os.path.getsize(OUT) // 1024, 'KB')
    # Beton fırça izli ve az çatlaklı, asfalt daha taneli ve yamalıdır.
    for name, im in (('FacilityConcrete.png', ground(96, 0.06, 0.09, 0.05, 5, 0)), ('FacilityAsphalt.png', ground(97, 0.10, 0.11, 0.02, 9, 3)), ('FacilityTyreMark.png', tyre_mark())):
        path = os.path.join(os.path.dirname(OUT), name)
        im.save(path, optimize=True)
        mean = [round(v / 255, 3) for v in ImageStat.Stat(im).mean]
        print(path, os.path.getsize(path) // 1024, 'KB', mean)


if __name__ == '__main__':
    main()
