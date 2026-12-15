#!/usr/bin/env python3
"""Copies the city banners (AI-painted, docs/design/sehir-simgeleri/banner-ai) into the Unity project (repeatable).

Source: a folder outside the repo (default ../LogistiCore-banner-kaynak next to the repo; --source PATH) with
NN-slug.jpeg (or .jpg/.png) for each city, about 21:9 (the Gemini originals are 2986x1280, about 4 MB each, and stay
out of git). Target: Assets/Game/Map/Resources/CityBanners/NN.jpg, NN being the city's two-digit plate, loaded at
run time as Resources "CityBanners/NN" (MapCityBanners). Each banner is centre-cropped to WIDTHxHEIGHT and saved as
JPEG quality 88 (RGB, no metadata). Each file gets a hand-written .meta: Default texture, no mipmaps, bilinear, clamp,
no alpha, compressed (Normal quality; Unity picks ASTC/ETC2 on mobile), max size 1024. GUIDs are derived from the
target file name, so a rerun keeps every GUID and only replaces changed files. A target whose source is gone is
removed with its .meta.

Every source's NN-slug must name a city of the catalog (Assets/Game/Map/Generated/MapTurkeyCatalog.cs, id
"tr-NN-slug") and be wider than tall; otherwise nothing is written and the script exits 1.

Needs Pillow. Run from the repo root with ``python -I tools/copy-city-banners.py`` (``--check`` only verifies that
every target exists with its .meta and the right size, and exits 1 when not).
"""
import hashlib
import io
import os
import re
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_SOURCE = os.path.join(os.path.dirname(ROOT), "LogistiCore-banner-kaynak")
TARGET = os.path.join(ROOT, "Assets", "Game", "Map", "Resources", "CityBanners")
CATALOG = os.path.join(ROOT, "Assets", "Game", "Map", "Generated", "MapTurkeyCatalog.cs")
WIDTH, HEIGHT = 768, 328
QUALITY = 88
NAME = re.compile(r"^(\d{2})-([a-z0-9-]+)\.(jpe?g|png)$")
TARGET_NAME = re.compile(r"^(\d{2})\.jpg$")

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""

TEXTURE_META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 0
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid(name):
    """A stable GUID for a project path: the same name always gets the same GUID."""
    return hashlib.md5(("LogistiCore/CityBanners/" + name).encode("utf-8")).hexdigest()


def catalog_ids():
    text = open(CATALOG, encoding="utf-8").read()
    return set(re.findall(r'new MapCity\("(tr-\d{2}-[a-z0-9-]+)"', text))


def banner(path):
    """The source centre-cropped to WIDTH:HEIGHT and resized, as JPEG bytes."""
    with Image.open(path) as image:
        image = image.convert("RGB")
        w, h = image.size
        if w * HEIGHT > h * WIDTH:
            cw, ch = round(h * WIDTH / HEIGHT), h
        else:
            cw, ch = w, round(w * HEIGHT / WIDTH)
        left, top = (w - cw) // 2, (h - ch) // 2
        image = image.crop((left, top, left + cw, top + ch)).resize((WIDTH, HEIGHT), Image.LANCZOS)
        out = io.BytesIO()
        image.save(out, "JPEG", quality=QUALITY, optimize=True, progressive=False)
        return out.getvalue()


def sources(folder):
    """plate -> source path; exits 1 on any bad source."""
    if not os.path.isdir(folder):
        print("ERROR no source folder " + folder)
        sys.exit(1)
    ids = catalog_ids()
    found = {}
    errors = []
    for name in sorted(os.listdir(folder)):
        match = NAME.match(name)
        if not match:
            continue
        plate, slug = match.group(1), match.group(2)
        path = os.path.join(folder, name)
        if f"tr-{plate}-{slug}" not in ids:
            errors.append(f"{name}: no catalog city tr-{plate}-{slug}")
        if plate in found:
            errors.append(f"{name}: plate {plate} twice")
        with Image.open(path) as image:
            if image.width <= image.height:
                errors.append(f"{name}: expected a wide banner, got {image.size}")
        found[plate] = path
    if errors:
        for line in errors:
            print("ERROR " + line)
        sys.exit(1)
    return found


def check():
    wrong = []
    if not os.path.exists(TARGET + ".meta"):
        wrong.append(TARGET + ".meta")
    count = 0
    for name in sorted(os.listdir(TARGET)) if os.path.isdir(TARGET) else []:
        if not TARGET_NAME.match(name):
            continue
        count += 1
        path = os.path.join(TARGET, name)
        meta = path + ".meta"
        if not os.path.exists(meta) or open(meta, encoding="utf-8").read() != TEXTURE_META.format(guid=guid(name)):
            wrong.append(meta)
        with Image.open(path) as image:
            if image.size != (WIDTH, HEIGHT):
                wrong.append(path)
    for path in wrong:
        print("DIFFERS " + os.path.relpath(path, ROOT))
    print(f"{count} banners, {len(wrong)} differences")
    sys.exit(1 if wrong else 0)


def write_if_changed(path, data):
    if os.path.exists(path) and open(path, "rb").read() == data:
        return False
    with open(path, "wb") as handle:
        handle.write(data)
    return True


def main():
    args = sys.argv[1:]
    if "--check" in args:
        check()
    folder = DEFAULT_SOURCE
    if "--source" in args:
        folder = args[args.index("--source") + 1]
    found = sources(folder)
    os.makedirs(TARGET, exist_ok=True)
    expected = {TARGET + ".meta": FOLDER_META.format(guid=guid("folder")).encode("utf-8")}
    for plate, path in found.items():
        target = os.path.join(TARGET, plate + ".jpg")
        expected[target] = banner(path)
        expected[target + ".meta"] = TEXTURE_META.format(guid=guid(plate + ".jpg")).encode("utf-8")
    changed = 0
    for path, data in expected.items():
        if write_if_changed(path, data):
            changed += 1
    for name in sorted(os.listdir(TARGET)):
        match = TARGET_NAME.match(name)
        if match and match.group(1) not in found:
            for path in (os.path.join(TARGET, name), os.path.join(TARGET, name + ".meta")):
                if os.path.exists(path):
                    os.remove(path)
                    changed += 1
                    print("removed " + os.path.relpath(path, ROOT))
    total = sum(os.path.getsize(os.path.join(TARGET, p + ".jpg")) for p in found)
    print(f"{len(found)} banners, {changed} files changed, {total / 1048576:.1f} MB")


if __name__ == "__main__":
    main()
