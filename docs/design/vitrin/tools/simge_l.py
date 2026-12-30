#!/usr/bin/env python3
"""The app icon (chosen by the owners, 30 December): the painted L road with the truck, cut to the store sizes.

Source: icon/concept-l-road-kaynak.jpg, the 2000x2000 painting made with Gemini (prompt in
docs/design/aksam-seferi/gemini-prompt.md). Writes next to it:
  concept-l-road-1024.png        App Store icon, no alpha, square corners
  concept-l-road-512.png         Google Play / Android legacy icon, 32-bit, square corners
  android-adaptive-l/{background,foreground,monochrome}-432.png   Android layers (108 dp = 432 px)
  android-adaptive-l/preview-masks.png   the layers under the common launcher masks, and the themed icon
Needs Pillow. Then run ``python3 -I tools/copy-app-icons.py`` from the repo root.
"""
import os
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ICON = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "icon")
LAYERS = os.path.join(ICON, "android-adaptive-l")
LAYER, VISIBLE = 432, 288          # 108 dp and the 72 dp a launcher shows
ART = 261                          # the painting's side inside a layer: the whole L stays in the 66 dp circle
LIGHT, EDGE = (130, 225, 216), (82, 188, 192)   # the painting's turquoise, behind the truck and at the edges


def cutout(art):
    """Alpha of the L and the truck: everything the turquoise around them does not reach from the corners."""
    r, g, b = art.split()
    sky = ImageChops.darker(g.point(lambda v: 255 if v > 104 else 0),
                            ImageChops.subtract(g, r).point(lambda v: 255 if v > 44 else 0))
    # the headlight's glow beside the cab is air too, only paler
    glow = (817, 640, 900, 722)
    sky.paste(ImageChops.subtract(g, r).crop(glow).point(lambda v: 255 if v > 6 else 0), glow[:2])
    for corner in ((0, 0), (art.width - 1, 0), (0, art.height - 1), (art.width - 1, art.height - 1)):
        if sky.getpixel(corner) == 255:
            ImageDraw.floodfill(sky, corner, 128)
    solid = sky.point(lambda v: 0 if v == 128 else 255)
    # close pinholes in the outline, then step one pixel in so no turquoise fringe is left
    solid = solid.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(5))
    return solid.filter(ImageFilter.GaussianBlur(.8))


def place(image, mode):
    layer = Image.new(mode, (LAYER, LAYER), 0)
    layer.paste(image.resize((ART, ART), Image.LANCZOS), ((LAYER - ART) // 2,) * 2)
    return layer


def background():
    layer = Image.new("RGB", (LAYER, LAYER))
    pixels = layer.load()
    for y in range(LAYER):
        for x in range(LAYER):
            t = min(1, (((x - 222) ** 2 + (y - 205) ** 2) ** .5) / 216)
            pixels[x, y] = tuple(round(a + (b - a) * t) for a, b in zip(LIGHT, EDGE))
    return layer.convert("RGBA")


def foreground(art, solid):
    shadow = ImageChops.offset(solid, -8, 20).filter(ImageFilter.GaussianBlur(22)).point(lambda v: int(v * .42))
    out = Image.new("RGBA", (LAYER, LAYER), (9, 66, 76, 0))
    out.putalpha(place(shadow, "L"))
    # colour first, alpha after: no dark or light fringe from resizing over transparency
    body = place(art, "RGB").convert("RGBA")
    body.putalpha(place(solid, "L"))
    return Image.alpha_composite(out, body)


def monochrome(art, solid):
    """Themed icon: only the alpha counts; the truck is full, the road lighter, the sides lightest."""
    tone = art.convert("L").point(lambda v: int(255 * min(1, .26 + .80 * v / 225)))
    out = Image.new("RGBA", (LAYER, LAYER), (255, 255, 255, 0))
    out.putalpha(place(ImageChops.multiply(tone, solid), "L"))
    return out


def preview(back, front, mono):
    whole = Image.alpha_composite(back, front)
    edge = (LAYER - VISIBLE) // 2
    sheet = Image.new("RGB", (4 * 340 + 40, 380), (32, 36, 46))

    def show(index, image, radius):
        image = image.crop((edge, edge, LAYER - edge, LAYER - edge)).convert("RGB")
        mask = Image.new("L", (VISIBLE * 4,) * 2, 0)
        ImageDraw.Draw(mask).rounded_rectangle((0, 0, VISIBLE * 4 - 1, VISIBLE * 4 - 1), radius=radius * 4, fill=255)
        sheet.paste(image, (40 + index * 340, 46), mask.resize((VISIBLE,) * 2, Image.LANCZOS))

    show(0, whole, VISIBLE // 2)
    show(1, whole, 84)
    for index, (paper, ink) in enumerate((((214, 227, 255), (24, 62, 120)), ((30, 48, 82), (190, 212, 255)))):
        themed = Image.new("RGB", (LAYER, LAYER), paper)
        themed.paste(ink, (0, 0), mono.getchannel("A"))
        show(2 + index, themed, VISIBLE // 2)
    return sheet


def main():
    source = Image.open(os.path.join(ICON, "concept-l-road-kaynak.jpg")).convert("RGB")
    os.makedirs(LAYERS, exist_ok=True)
    source.resize((1024, 1024), Image.LANCZOS).save(os.path.join(ICON, "concept-l-road-1024.png"), optimize=True)
    source.resize((512, 512), Image.LANCZOS).convert("RGBA").save(os.path.join(ICON, "concept-l-road-512.png"), optimize=True)
    art = source.resize((1000, 1000), Image.LANCZOS)
    solid = cutout(art)
    back, front, mono = background(), foreground(art, solid), monochrome(art, solid)
    for name, image in (("background", back), ("foreground", front), ("monochrome", mono)):
        image.save(os.path.join(LAYERS, name + "-432.png"), optimize=True)
    preview(back, front, mono).save(os.path.join(LAYERS, "preview-masks.png"), optimize=True)


if __name__ == "__main__":
    main()
