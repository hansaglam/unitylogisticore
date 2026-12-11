#!/usr/bin/env python3
"""LogistiCore storefront drafts: app icons, splash, store screenshot frames.

Every shape is described once and written both as SVG and as a Pillow PNG, so the
two outputs match. Only Python 3 and Pillow are needed. Text uses Noto Sans Bold
(SIL OFL 1.1); pass --font or set VITRIN_FONT if it is not found automatically.

    python3 docs/design/vitrin/tools/vitrin_gen.py            # regenerate everything
    python3 docs/design/vitrin/tools/vitrin_gen.py compose \
        --frame 01 --lang tr --size 2868x1320 --shot capture.png --out out.png

All artwork is our own (no external images, no clip art, no AI services).
"""

import argparse
import csv
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))

# Game palette (Assets/Game/UI/ShellPalette.cs, Assets/Game/Map/MapHudPalette.cs,
# Assets/Game/Map/MapTransportStyle.cs RoadOrange).
BG = "#070E18"          # ShellPalette.Background (0.027, 0.055, 0.094)
CARD = "#0C1622"        # ShellPalette.Card
RAISED = "#172835"      # ShellPalette.CardRaised
WELL = "#04090F"        # ShellPalette.Well
ACCENT = "#78C2D5"      # MapHudPalette.Accent (0.470, 0.760, 0.835)
ACCENT_LIGHT = "#B4E0EB"
ACCENT_DARK = "#4A93A8"
TEXT = "#E8F2F8"        # MapHudPalette.Text
MUTED = "#9EB9C7"       # MapHudPalette.TextMuted
ORANGE = "#FF8F24"      # MapTransportStyle.RoadOrange (1, 0.56, 0.14)
ORANGE_DARK = "#C9661A"
GREEN = "#66CC85"       # ShellPalette.Positive

FONT_CANDIDATES = [
    os.environ.get("VITRIN_FONT", ""),
    "/Library/Fonts/NotoSans-Bold.ttf",
    os.path.expanduser("~/Library/Fonts/NotoSans-Bold.ttf"),
    "/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf",
    os.path.expanduser(
        "~/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/libreoffice-headless/"
        "libreoffice/LibreOfficeDev.app/Contents/Resources/fonts/truetype/NotoSans-Bold.ttf"),
]
FONT_PATH = None
SVG_FONT = "'Noto Sans', 'Helvetica Neue', Arial, sans-serif"


def rgba(hex_color, alpha=1.0):
    h = hex_color.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), int(round(alpha * 255)))


def font(size):
    return ImageFont.truetype(FONT_PATH, size)


class Canvas:
    """Records shapes; writes SVG and renders a supersampled PNG."""

    def __init__(self, w, h, background=None):
        self.w, self.h = w, h
        self.ops = []
        self.defs = []
        self.scale, self.ox, self.oy = 1.0, 0.0, 0.0
        self.background = background  # None = transparent

    # transform -----------------------------------------------------------
    def push(self, scale, ox, oy):
        saved = (self.scale, self.ox, self.oy)
        self.scale, self.ox, self.oy = scale * self.scale, self.ox + ox * self.scale, self.oy + oy * self.scale
        return saved

    def pop(self, saved):
        self.scale, self.ox, self.oy = saved

    def p(self, x, y):
        return (self.ox + x * self.scale, self.oy + y * self.scale)

    def s(self, v):
        return v * self.scale

    # shapes --------------------------------------------------------------
    def vgradient(self, x, y, w, h, top, bottom, r=0):
        x0, y0 = self.p(x, y)
        self.ops.append(("vgrad", x0, y0, self.s(w), self.s(h), top, bottom, self.s(r)))

    def rect(self, x, y, w, h, fill, r=0, alpha=1.0, stroke=None, stroke_w=0):
        x0, y0 = self.p(x, y)
        self.ops.append(("rect", x0, y0, self.s(w), self.s(h), self.s(r), fill, alpha, stroke, self.s(stroke_w)))

    def circle(self, cx, cy, r, fill, alpha=1.0):
        x, y = self.p(cx, cy)
        self.ops.append(("circle", x, y, self.s(r), fill, alpha))

    def poly(self, pts, fill, alpha=1.0):
        self.ops.append(("poly", [self.p(*q) for q in pts], fill, alpha))

    def line(self, pts, width, color, alpha=1.0):
        """Polyline with round caps and joins."""
        self.ops.append(("line", [self.p(*q) for q in pts], self.s(width), color, alpha))

    def dashed(self, pts, width, color, dash, gap, alpha=1.0):
        """Straight dashed segments along a polyline (round caps)."""
        carry = 0.0
        on = True
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            seg = math.hypot(bx - ax, by - ay)
            ux, uy = (bx - ax) / seg, (by - ay) / seg
            t = 0.0
            while t < seg:
                step = (dash if on else gap) - carry
                end = min(seg, t + step)
                if on:
                    self.line([(ax + ux * t, ay + uy * t), (ax + ux * end, ay + uy * end)], width, color, alpha)
                if end - t < step:
                    carry += end - t
                    break
                carry = 0.0
                t = end
                on = not on

    def arc(self, cx, cy, r, a0, a1, width, color, alpha=1.0):
        """Clockwise arc (y down) from a0 to a1 degrees, round caps."""
        x, y = self.p(cx, cy)
        self.ops.append(("arc", x, y, self.s(r), a0, a1, self.s(width), color, alpha))

    def text(self, x, y, runs, size, anchor="m"):
        """runs: list of (string, colour). anchor: l / m / r (vertically centred)."""
        if isinstance(runs, str):
            runs = [(runs, TEXT)]
        px, py = self.p(x, y)
        self.ops.append(("text", px, py, runs, self.s(size), anchor))

    # svg -----------------------------------------------------------------
    def svg(self):
        out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{self.w}" height="{self.h}" '
               f'viewBox="0 0 {self.w} {self.h}">']
        body = []
        grad_id = 0
        if self.background:
            body.append(f'<rect width="{self.w}" height="{self.h}" fill="{self.background}"/>')
        for op in self.ops:
            kind = op[0]
            if kind == "vgrad":
                _, x, y, w, h, top, bottom, r = op
                gid = f"g{grad_id}"
                grad_id += 1
                self.defs.append(f'<linearGradient id="{gid}" x1="0" y1="0" x2="0" y2="1">'
                                 f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/>'
                                 f'</linearGradient>')
                body.append(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{r:.1f}" fill="url(#{gid})"/>')
            elif kind == "rect":
                _, x, y, w, h, r, fill, a, stroke, sw = op
                fill_attr = f'fill="{fill}"' if fill else 'fill="none"'
                st = f' stroke="{stroke}" stroke-width="{sw:.1f}"' if stroke else ""
                body.append(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{r:.1f}" '
                            f'{fill_attr} fill-opacity="{a:.2f}"{st}/>')
            elif kind == "circle":
                _, x, y, r, fill, a = op
                body.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" fill-opacity="{a:.2f}"/>')
            elif kind == "poly":
                _, pts, fill, a = op
                d = " ".join(f"{x:.1f},{y:.1f}" for x, y in pts)
                body.append(f'<polygon points="{d}" fill="{fill}" fill-opacity="{a:.2f}"/>')
            elif kind == "line":
                _, pts, w, color, a = op
                d = " ".join(f"{x:.1f},{y:.1f}" for x, y in pts)
                body.append(f'<polyline points="{d}" fill="none" stroke="{color}" stroke-opacity="{a:.2f}" '
                            f'stroke-width="{w:.1f}" stroke-linecap="round" stroke-linejoin="round"/>')
            elif kind == "arc":
                _, cx, cy, r, a0, a1, w, color, a = op
                x0, y0 = cx + r * math.cos(math.radians(a0)), cy + r * math.sin(math.radians(a0))
                x1, y1 = cx + r * math.cos(math.radians(a1)), cy + r * math.sin(math.radians(a1))
                large = 1 if (a1 - a0) % 360 > 180 else 0
                body.append(f'<path d="M{x0:.1f},{y0:.1f} A{r:.1f},{r:.1f} 0 {large} 1 {x1:.1f},{y1:.1f}" fill="none" '
                            f'stroke="{color}" stroke-opacity="{a:.2f}" stroke-width="{w:.1f}" stroke-linecap="round"/>')
            elif kind == "text":
                _, x, y, runs, size, anchor = op
                ta = {"l": "start", "m": "middle", "r": "end"}[anchor]
                spans = "".join(f'<tspan fill="{c}">{escape(t)}</tspan>' for t, c in runs)
                body.append(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{SVG_FONT}" font-weight="700" '
                            f'font-size="{size:.1f}" text-anchor="{ta}" dominant-baseline="central">{spans}</text>')
        if self.defs:
            out.append("<defs>" + "".join(self.defs) + "</defs>")
        out.extend(body)
        out.append("</svg>")
        return "\n".join(out) + "\n"

    # png -----------------------------------------------------------------
    def png(self, ss=None):
        if ss is None:
            ss = 4 if max(self.w, self.h) <= 1100 else 2
        W, H = self.w * ss, self.h * ss
        bg = rgba(self.background) if self.background else (0, 0, 0, 0)
        img = Image.new("RGBA", (W, H), bg)
        base = ImageDraw.Draw(img, "RGBA")
        for op in self.ops:
            kind = op[0]
            alpha = {"rect": 7, "circle": 5, "poly": 3, "line": 4, "arc": 8}.get(kind)
            layer = None
            if alpha is not None and op[alpha] < 1.0:
                # Pillow overwrites alpha on RGBA images; draw translucent shapes on their own layer.
                layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
                d = ImageDraw.Draw(layer)
            else:
                d = base
            if kind == "vgrad":
                _, x, y, w, h, top, bottom, r = op
                t, b = rgba(top), rgba(bottom)
                grad = Image.new("RGBA", (max(1, int(w * ss)), max(1, int(h * ss))))
                gd = ImageDraw.Draw(grad)
                gh = grad.size[1]
                for row in range(gh):
                    k = row / max(1, gh - 1)
                    gd.line([(0, row), (grad.size[0], row)], fill=tuple(int(t[i] + (b[i] - t[i]) * k) for i in range(4)))
                mask = Image.new("L", grad.size, 0)
                ImageDraw.Draw(mask).rounded_rectangle([0, 0, grad.size[0] - 1, gh - 1], radius=r * ss, fill=255)
                img.paste(grad, (int(x * ss), int(y * ss)), mask)
            elif kind == "rect":
                _, x, y, w, h, r, fill, a, stroke, sw = op
                box = [x * ss, y * ss, (x + w) * ss, (y + h) * ss]
                d.rounded_rectangle(box, radius=r * ss, fill=rgba(fill, a) if fill else None,
                                    outline=rgba(stroke) if stroke else None,
                                    width=int(round(sw * ss)) if stroke else 0)
            elif kind == "circle":
                _, x, y, r, fill, a = op
                d.ellipse([(x - r) * ss, (y - r) * ss, (x + r) * ss, (y + r) * ss], fill=rgba(fill, a))
            elif kind == "poly":
                _, pts, fill, a = op
                d.polygon([(x * ss, y * ss) for x, y in pts], fill=rgba(fill, a))
            elif kind == "line":
                _, pts, w, color, a = op
                c = rgba(color, a)
                sp = [(x * ss, y * ss) for x, y in pts]
                d.line(sp, fill=c, width=int(round(w * ss)), joint="curve")
                rr = w * ss / 2
                for x, y in (sp[0], sp[-1]):
                    d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=c)
            elif kind == "arc":
                _, cx, cy, r, a0, a1, w, color, a = op
                c = rgba(color, a)
                ro = (r + w / 2) * ss
                d.arc([cx * ss - ro, cy * ss - ro, cx * ss + ro, cy * ss + ro], a0, a1, fill=c, width=int(round(w * ss)))
                rr = w * ss / 2
                for ang in (a0, a1):
                    ex, ey = (cx + r * math.cos(math.radians(ang))) * ss, (cy + r * math.sin(math.radians(ang))) * ss
                    d.ellipse([ex - rr, ey - rr, ex + rr, ey + rr], fill=c)
            elif kind == "text":
                _, x, y, runs, size, anchor = op
                f = font(int(round(size * ss)))
                total = sum(d.textlength(t, font=f) for t, _ in runs)
                cx = x * ss - {"l": 0, "m": total / 2, "r": total}[anchor]
                for t, c in runs:
                    d.text((cx, y * ss), t, font=f, fill=rgba(c), anchor="lm")
                    cx += d.textlength(t, font=f)
            if layer is not None:
                img.alpha_composite(layer)
        if ss != 1:
            img = img.resize((self.w, self.h), Image.LANCZOS)
        return img

    def save(self, base, svg=True, png=True, rgb=False):
        os.makedirs(os.path.dirname(base), exist_ok=True)
        if svg:
            with open(base + ".svg", "w", encoding="utf-8") as fh:
                fh.write(self.svg())
        if png:
            save_png(self.png(), base + ".png", rgb)


def save_png(img, path, rgb=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if rgb:  # App Store: no alpha channel allowed
        flat = Image.new("RGB", img.size, rgba(BG)[:3])
        flat.paste(img, mask=img.split()[3])
        img = flat
    img.save(path, optimize=True)


def escape(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def text_width(t, size):
    return font(int(size)).getlength(t)


# ---------------------------------------------------------------------------
# Marks, drawn in a 1024 × 1024 box. The background square is separate so the
# same mark can sit on the full icon, the adaptive foreground or the splash.
# ---------------------------------------------------------------------------

def icon_background(c):
    c.vgradient(0, 0, 1024, 1024, RAISED, BG)
    c.circle(512, 470, 420, ACCENT, alpha=0.06)


def mark_dock(c):
    """Concept A: warehouse dock with a truck backing in (rear view)."""
    c.rect(150, 742, 724, 40, ACCENT, r=20, alpha=0.35)                      # yard line
    c.poly([(200, 470), (512, 290), (824, 470), (824, 742), (200, 742)], ACCENT)  # building
    c.poly([(200, 470), (512, 290), (824, 470), (824, 512), (512, 332), (200, 512)], ACCENT_LIGHT)  # roof edge
    c.rect(342, 500, 340, 242, WELL, r=14)                                   # dock opening
    c.rect(342, 500, 340, 34, ACCENT_DARK, r=10)                             # rolled-up door
    c.rect(392, 556, 240, 214, ORANGE, r=22)                                 # trailer rear
    c.rect(506, 574, 12, 178, ORANGE_DARK, r=6)                              # rear doors split
    c.rect(412, 726, 200, 18, ORANGE_DARK, r=9)                              # bumper
    c.rect(408, 762, 60, 46, WELL, r=12)                                     # wheels
    c.rect(556, 762, 60, 46, WELL, r=12)
    c.circle(760, 540, 26, GREEN)                                            # dock light


def mark_monogram(c):
    """Concept B: 'LC' monogram, the L drawn as a road leaving the C."""
    c.arc(512, 512, 300, 50, 310, 118, ACCENT)
    c.line([(420, 350), (420, 640), (800, 640)], 118, ORANGE)
    c.dashed([(420, 372), (420, 640), (778, 640)], 16, BG, 44, 38)
    c.circle(800, 640, 30, TEXT)


def mark_crate(c):
    """Concept C: a crate with a route arrow travelling around it."""
    cx, top = 500, 340
    c.poly([(cx, top), (cx + 210, top + 120), (cx, top + 240), (cx - 210, top + 120)], ACCENT_LIGHT)
    c.poly([(cx - 210, top + 120), (cx, top + 240), (cx, top + 480), (cx - 210, top + 360)], ACCENT)
    c.poly([(cx, top + 240), (cx + 210, top + 120), (cx + 210, top + 360), (cx, top + 480)], ACCENT_DARK)
    # tape across the lid and down the front faces
    c.poly([(cx - 125, top + 71), (cx - 85, top + 48), (cx + 125, top + 168), (cx + 85, top + 191)], ACCENT_DARK, alpha=0.75)
    c.poly([(cx + 85, top + 191), (cx + 125, top + 168), (cx + 125, top + 408), (cx + 85, top + 431)], BG, alpha=0.25)
    # route: solid orange like the road routes on the world map
    c.arc(512, 548, 368, 148, 336, 60, ORANGE)
    ex, ey = 512 + 368 * math.cos(math.radians(336)), 548 + 368 * math.sin(math.radians(336))
    tx, ty = -math.sin(math.radians(336)), math.cos(math.radians(336))      # clockwise tangent
    nx, ny = -ty, tx
    tip = (ex + tx * 96, ey + ty * 96)
    c.poly([tip, (ex + nx * 74 - tx * 6, ey + ny * 74 - ty * 6), (ex - nx * 74 - tx * 6, ey - ny * 74 - ty * 6)], ORANGE)
    sx, sy = 512 + 368 * math.cos(math.radians(148)), 548 + 368 * math.sin(math.radians(148))
    c.circle(sx, sy, 58, ORANGE)
    c.circle(sx, sy, 26, BG)


# name, draw function, mark centre, half-size of its square box, radius of its enclosing circle
# (all in the 1024 design units). The box drives icon and lockup placement, the circle the
# Android 66 dp safe zone.
CONCEPTS = [
    ("concept-a-dock", mark_dock, (512, 549), 365, 448),
    ("concept-b-monogram", mark_monogram, (512, 512), 360, 362),
    ("concept-c-crate", mark_crate, (512, 548), 402, 402),
]
FAVOURITE = "concept-a-dock"


def favourite():
    return next(c for c in CONCEPTS if c[0] == FAVOURITE)


def place_mark(c, concept, cx, cy, half, use_circle=False):
    """Draw a concept's mark centred on (cx, cy) with its box (or circle) at the given half-size."""
    _, fn, (mx, my), box, circle = concept
    k = half / (circle if use_circle else box)
    saved = c.push(k, cx - mx * k, cy - my * k)
    fn(c)
    c.pop(saved)


def build_icons():
    out = os.path.join(ROOT, "icon")
    sheet = []
    for concept in CONCEPTS:
        name = concept[0]
        c = Canvas(1024, 1024, background=BG)
        icon_background(c)
        place_mark(c, concept, 512, 512, 380)
        c.save(os.path.join(out, name), png=False)
        img = c.png()
        save_png(img, os.path.join(out, f"{name}-1024.png"), rgb=True)          # App Store, no alpha
        save_png(img.resize((512, 512), Image.LANCZOS), os.path.join(out, f"{name}-512.png"))  # Google Play
        sheet.append(img)
    contact_sheet(sheet, os.path.join(out, "preview-small-sizes.png"))
    build_adaptive(os.path.join(out, "android-adaptive"))


def contact_sheet(images, path):
    """Each concept at 180, 120, 60 and 40 px, squircle- and circle-masked, on light and dark."""
    sizes = [180, 120, 60, 40]
    pad = 24
    row_h = 180 + pad * 2
    w = pad + sum(s + pad for s in sizes) * 2
    sheet = Image.new("RGB", (w, row_h * len(images)), (236, 240, 243))
    ImageDraw.Draw(sheet).rectangle([w // 2, 0, w, sheet.size[1]], fill=rgba(BG)[:3])
    for row, img in enumerate(images):
        x = pad
        for half in range(2):
            for s in sizes:
                small = img.resize((s, s), Image.LANCZOS)
                mask = Image.new("L", (s * 4, s * 4), 0)
                md = ImageDraw.Draw(mask)
                if half == 0:
                    md.rounded_rectangle([0, 0, s * 4 - 1, s * 4 - 1], radius=s * 4 * 0.225, fill=255)
                else:
                    md.ellipse([0, 0, s * 4 - 1, s * 4 - 1], fill=255)
                mask = mask.resize((s, s), Image.LANCZOS)
                sheet.paste(small, (x, row * row_h + pad + (180 - s) // 2), mask)
                x += s + pad
            x = w // 2 + pad
    sheet.save(path, optimize=True)


def build_adaptive(out):
    # 108 dp layers exported at 432 px (xxxhdpi). Safe zone: 66 dp = 264 px circle centred.
    # The mark's visible extent (~776 of 1024) is scaled into ~264 px.
    size = 432
    bg = Canvas(size, size, background=BG)
    saved = bg.push(size / 1024, 0, 0)
    icon_background(bg)
    bg.pop(saved)
    bg.save(os.path.join(out, "background-432"))

    fg = Canvas(size, size)
    place_mark(fg, favourite(), size / 2, size / 2, 132, use_circle=True)
    fg.save(os.path.join(out, "foreground-432"))

    # Monochrome (themed icon, Android 13+): white, with the mark's dark parts (dock opening,
    # wheels) cut out, derived from the foreground's brightness. PNG only.
    fg_png = fg.png()
    lum = fg_png.convert("L").point(lambda v: max(0, min(255, (v - 40) * 255 // 100)))
    alpha = Image.composite(lum, Image.new("L", fg_png.size, 0), fg_png.split()[3])
    mono = Image.new("RGBA", fg_png.size, (255, 255, 255, 0))
    mono.putalpha(ImageChops.multiply(alpha, fg_png.split()[3]))
    save_png(mono, os.path.join(out, "monochrome-432.png"))

    # Preview: layers composed, with the 66 dp safe circle and circle/squircle masks.
    comp = bg.png()
    comp.alpha_composite(fg.png())
    guide = comp.copy()
    gd = ImageDraw.Draw(guide, "RGBA")
    r = 132
    gd.ellipse([216 - r, 216 - r, 216 + r, 216 + r], outline=(255, 80, 80, 255), width=2)
    gd.rectangle([72, 72, 360, 360], outline=(255, 255, 255, 120), width=1)    # 72 dp visible area
    tiles = [guide]
    for shape in ("circle", "squircle"):
        m = Image.new("L", (size, size), 0)
        md = ImageDraw.Draw(m)
        if shape == "circle":
            md.ellipse([72, 72, 360, 360], fill=255)
        else:
            md.rounded_rectangle([72, 72, 360, 360], radius=72, fill=255)
        t = Image.new("RGBA", (size, size), (236, 240, 243, 255))
        t.paste(comp, (0, 0), m)
        tiles.append(t)
    prev = Image.new("RGBA", (size * 3 + 48, size + 32), (236, 240, 243, 255))
    for i, t in enumerate(tiles):
        prev.paste(t, (16 + i * (size + 8), 16))
    prev.convert("RGB").save(os.path.join(out, "preview-masks.png"), optimize=True)


# ---------------------------------------------------------------------------
# Splash / launch screen
# ---------------------------------------------------------------------------

WORDMARK = [("Logisti", TEXT), ("Core", ACCENT)]


def lockup(c, w, h):
    """Mark + wordmark, centred."""
    mark_px = h * 0.34
    word_size = h * 0.11
    gap = h * 0.04
    word_w = text_width("LogistiCore", word_size)
    total = mark_px + gap + word_w
    x0 = (w - total) / 2
    place_mark(c, favourite(), x0 + mark_px / 2, h / 2, mark_px / 2)
    c.text(x0 + mark_px + gap, h / 2, WORDMARK, word_size, anchor="l")


def build_splash():
    out = os.path.join(ROOT, "splash")
    for w, h in ((2868, 1320), (1920, 1080)):
        c = Canvas(w, h, background=BG)
        c.vgradient(0, 0, w, h, CARD, BG)
        lockup(c, w, h)
        c.save(os.path.join(out, f"splash-{w}x{h}"), png=False)
        save_png(c.png(), os.path.join(out, f"splash-{w}x{h}.png"), rgb=True)
    # Logo-only sprites for Unity's Splash Image "Logos" list / iOS launch "Landscape Image".
    m = Canvas(1024, 1024)
    place_mark(m, favourite(), 512, 512, 470)
    m.save(os.path.join(out, "logo-mark-1024"))
    lw, lh = 2048, 640
    l = Canvas(lw, lh)
    lockup(l, lw, lh * 1.0)
    l.save(os.path.join(out, "logo-lockup-2048x640"))


# ---------------------------------------------------------------------------
# Store screenshot frames
# ---------------------------------------------------------------------------

SIZES = [(2868, 1320), (2796, 1290), (2752, 2064), (1920, 1080)]  # iPhone 6.9", 6.7", iPad 13", Play


def load_captions():
    rows = []
    with open(os.path.join(ROOT, "screenshots", "captions.csv"), encoding="utf-8") as fh:
        for row in csv.DictReader(fh):
            rows.append(row)
    return rows


def frame_layout(w, h):
    """Safe margins and the rectangle the device capture goes into."""
    ref = min(h, w * 0.46)                      # 4:3 iPad frames use the phone proportions
    margin = round(ref * 0.06)
    band = round(ref * 0.2)                     # caption band, from the top edge
    shot_h = min(h - band - margin * 1.2,       # slot ends on the bottom safe margin
                 (w - margin * 2) * h / w)      # and never wider than the side margins
    shot_w = shot_h * w / h                     # capture has the frame's own aspect
    sx = (w - shot_w) / 2
    sy = band + margin * 0.2
    return margin, band, (sx, sy, shot_w, shot_h)


def draw_frame(c, w, h, caption, screen_note, number, template):
    margin, band, (sx, sy, sw, sh) = frame_layout(w, h)
    c.vgradient(0, 0, w, h, RAISED, BG)
    c.circle(w * 0.12, h * 0.1, h * 0.5, ACCENT, alpha=0.05)
    # caption
    size = band * 0.36
    mark_px = band * 0.5
    gap = band * 0.14
    max_w = w - margin * 4 - mark_px - gap       # keep a margin's width clear on both sides
    cy = margin + (band - margin) / 2
    if caption:
        while text_width(caption, size) > max_w:
            size *= 0.96
        total = mark_px + gap + text_width(caption, size)
        x0 = (w - total) / 2
        place_mark(c, favourite(), x0 + mark_px / 2, cy, mark_px / 2)
        c.text(x0 + mark_px + gap, cy, caption, size, anchor="l")
    # capture slot
    radius = sh * 0.045
    c.rect(sx - 10, sy - 10, sw + 20, sh + 20, ACCENT, r=radius + 10, alpha=0.35)
    c.rect(sx, sy, sw, sh, WELL, r=radius)
    if template:
        note = f"#{number}  {screen_note}"
        note_size = sh * 0.05
        while text_width(note, note_size) > sw * 0.88:
            note_size *= 0.96
        c.text(w / 2, sy + sh * 0.42, note, note_size, anchor="m")
        c.text(w / 2, sy + sh * 0.55, f"capture {round(sw)} × {round(sh)} px area  ·  frame {w} × {h}", sh * 0.035, anchor="m")
        # safe margin guide
        c.rect(margin, margin, w - margin * 2, h - margin * 2, None, stroke=ORANGE, stroke_w=3)


def build_screenshots():
    rows = load_captions()
    out = os.path.join(ROOT, "screenshots")
    for row in rows:
        n = row["frame"]
        for w, h in SIZES:
            c = Canvas(w, h, background=BG)
            draw_frame(c, w, h, None, row["screen_en"], n, template=True)
            if (w, h) == (2868, 1320):
                c.save(os.path.join(out, "templates", f"frame-{n}-{w}x{h}"), png=False)
            save_png(c.png(ss=1), os.path.join(out, "templates", f"frame-{n}-{w}x{h}.png"), rgb=True)
        for lang in ("tr", "en", "de"):
            c = Canvas(1920, 1080, background=BG)
            draw_frame(c, 1920, 1080, row[f"caption_{lang}"], row["screen_en"], n, template=True)
            c.save(os.path.join(out, "previews", f"frame-{n}-{lang}"), svg=(lang == "en"), png=True, rgb=True)
            # editable SVG with the caption for each language at the largest iPhone size
            s = Canvas(2868, 1320, background=BG)
            draw_frame(s, 2868, 1320, row[f"caption_{lang}"], row["screen_en"], n, template=False)
            s.save(os.path.join(out, "svg", f"frame-{n}-{lang}-2868x1320"), png=False)


def compose(args):
    rows = {r["frame"]: r for r in load_captions()}
    row = rows[args.frame]
    w, h = (int(v) for v in args.size.lower().split("x"))
    c = Canvas(w, h, background=BG)
    draw_frame(c, w, h, row[f"caption_{args.lang}"], row["screen_en"], args.frame, template=False)
    img = c.png(ss=1)
    _, _, (sx, sy, sw, sh) = frame_layout(w, h)
    shot = Image.open(args.shot).convert("RGBA")
    # Scale to cover the slot keeping the aspect ratio, then crop the centre.
    tw, th = round(sw), round(sh)
    k = max(tw / shot.width, th / shot.height)
    shot = shot.resize((max(tw, round(shot.width * k)), max(th, round(shot.height * k))), Image.LANCZOS)
    left, top = (shot.width - tw) // 2, (shot.height - th) // 2
    shot = shot.crop((left, top, left + tw, top + th))
    mask = Image.new("L", (round(sw) * 2, round(sh) * 2), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, mask.size[0] - 1, mask.size[1] - 1], radius=sh * 0.045 * 2, fill=255)
    mask = mask.resize(shot.size, Image.LANCZOS)
    img.paste(shot, (round(sx), round(sy)), mask)
    save_png(img, args.out, rgb=True)
    print(args.out)


def main():
    global FONT_PATH
    ap = argparse.ArgumentParser()
    ap.add_argument("command", nargs="?", default="all", choices=["all", "icons", "splash", "screenshots", "compose"])
    ap.add_argument("--font")
    ap.add_argument("--frame")
    ap.add_argument("--lang", choices=["tr", "en", "de"])
    ap.add_argument("--size", default="2868x1320")
    ap.add_argument("--shot")
    ap.add_argument("--out")
    args = ap.parse_args()
    for cand in [args.font or ""] + FONT_CANDIDATES:
        if cand and os.path.isfile(cand):
            FONT_PATH = cand
            break
    if not FONT_PATH:
        sys.exit("Noto Sans Bold not found: pass --font /path/NotoSans-Bold.ttf (https://fonts.google.com/noto/specimen/Noto+Sans)")
    if args.command == "compose":
        if not (args.frame and args.lang and args.shot and args.out):
            sys.exit("compose needs --frame --lang --shot --out")
        compose(args)
        return
    if args.command in ("all", "icons"):
        build_icons()
    if args.command in ("all", "splash"):
        build_splash()
    if args.command in ("all", "screenshots"):
        build_screenshots()


if __name__ == "__main__":
    main()
