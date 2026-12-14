#!/usr/bin/env python3
"""Copies the İ5 city icons into the Unity project (repeatable).

Source: docs/design/sehir-simgeleri/simgeler/NN-slug@2x.png (256×256, the drawings' 256 px export).
Target: Assets/Game/Map/Resources/CityIcons/NN.png, NN being the city's two-digit plate, loaded at run time as
Resources "CityIcons/NN" (MapCityIcons). Each PNG gets a hand-written .meta: Sprite (2D and UI), single sprite, no
mipmaps, bilinear, clamp, compressed (Normal quality; Unity picks ASTC/ETC2 on mobile), max size 256. The GUID is
derived from the target file name, so a rerun (for example when all 81 icons are drawn) keeps every GUID and only
adds or replaces files. A target PNG whose source is gone is removed with its .meta.

Every source must be 256×256 PNG and its NN-slug must name a city of the catalog
(Assets/Game/Map/Generated/MapTurkeyCatalog.cs, id "tr-NN-slug"); otherwise nothing is written and the script exits 1.

Standard library only; run from the repo root with ``python3 -I tools/copy-city-icons.py`` (``--check`` only
verifies that the project copies match the sources and exits 1 when they do not).
"""
import hashlib
import os
import re
import struct
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "docs", "design", "sehir-simgeleri", "simgeler")
TARGET = os.path.join(ROOT, "Assets", "Game", "Map", "Resources", "CityIcons")
CATALOG = os.path.join(ROOT, "Assets", "Game", "Map", "Generated", "MapTurkeyCatalog.cs")
SIZE = 256
NAME = re.compile(r"^(\d{2})-([a-z0-9-]+)@2x\.png$")
TARGET_NAME = re.compile(r"^(\d{2})\.png$")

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
  maxTextureSize: 256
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
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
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
    maxTextureSize: 256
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
    return hashlib.md5(("LogistiCore/CityIcons/" + name).encode("utf-8")).hexdigest()


def png_size(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR":
        return None
    return struct.unpack(">II", data[16:24])


def catalog_ids():
    text = open(CATALOG, encoding="utf-8").read()
    return set(re.findall(r'new MapCity\("(tr-\d{2}-[a-z0-9-]+)"', text))


def sources():
    """plate -> (source path, bytes); exits 1 on any bad source."""
    ids = catalog_ids()
    found = {}
    errors = []
    for name in sorted(os.listdir(SOURCE)):
        match = NAME.match(name)
        if not match:
            continue
        plate, slug = match.group(1), match.group(2)
        path = os.path.join(SOURCE, name)
        data = open(path, "rb").read()
        size = png_size(data)
        if size != (SIZE, SIZE):
            errors.append(f"{name}: expected a {SIZE}x{SIZE} PNG, got {size}")
        if f"tr-{plate}-{slug}" not in ids:
            errors.append(f"{name}: no catalog city tr-{plate}-{slug}")
        if plate in found:
            errors.append(f"{name}: plate {plate} twice")
        found[plate] = (path, data)
    if errors:
        for line in errors:
            print("ERROR " + line)
        sys.exit(1)
    return found


def write_if_changed(path, data):
    mode = "wb" if isinstance(data, bytes) else "w"
    if os.path.exists(path):
        old = open(path, "rb" if mode == "wb" else "r", encoding=None if mode == "wb" else "utf-8").read()
        if old == data:
            return False
    with open(path, mode, **({} if mode == "wb" else {"encoding": "utf-8", "newline": "\n"})) as handle:
        handle.write(data)
    return True


def main():
    check = "--check" in sys.argv[1:]
    found = sources()
    expected = {}
    expected[TARGET + ".meta"] = FOLDER_META.format(guid=guid("folder"))
    for plate, (_, data) in found.items():
        target = os.path.join(TARGET, plate + ".png")
        expected[target] = data
        expected[target + ".meta"] = TEXTURE_META.format(guid=guid(plate + ".png"))
    stale = []
    if os.path.isdir(TARGET):
        for name in sorted(os.listdir(TARGET)):
            match = TARGET_NAME.match(name)
            if match and match.group(1) not in found:
                stale += [os.path.join(TARGET, name), os.path.join(TARGET, name + ".meta")]

    if check:
        wrong = [p for p, d in expected.items() if not os.path.exists(p)
                 or open(p, "rb").read() != (d if isinstance(d, bytes) else d.encode("utf-8"))]
        wrong += [p for p in stale if os.path.exists(p)]
        for path in wrong:
            print("DIFFERS " + os.path.relpath(path, ROOT))
        print(f"{len(found)} icons, {len(wrong)} differences")
        sys.exit(1 if wrong else 0)

    os.makedirs(TARGET, exist_ok=True)
    changed = 0
    for path, data in expected.items():
        if write_if_changed(path, data):
            changed += 1
            print("wrote " + os.path.relpath(path, ROOT))
    for path in stale:
        if os.path.exists(path):
            os.remove(path)
            changed += 1
            print("removed " + os.path.relpath(path, ROOT))
    print(f"{len(found)} icons ({', '.join(sorted(found))}), {changed} files changed")


if __name__ == "__main__":
    main()
