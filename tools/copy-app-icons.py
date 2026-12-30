#!/usr/bin/env python3
"""Copies the app icon (L, chosen 30 December 2026) and the three earlier concepts into the Unity project (repeatable).

Source: docs/design/vitrin/icon/ (docs/design/vitrin/README.md):
  concept-<x>-1024.png                    App Store icon, 1024x1024, no alpha
  concept-<x>-512.png                     Google Play / Android legacy icon, 512x512
  android-adaptive/{background,foreground,monochrome}-432.png
                                          Android adaptive layers, 108 dp = 432 px. They exist only for the
                                          favourite concept (FAVOURITE in docs/design/vitrin/tools/vitrin_gen.py),
                                          so of the three only that concept gets them.
  android-adaptive-l/*-432.png            the same layers of the chosen icon (docs/design/vitrin/tools/simge_l.py)
Target: Assets/Game/AppIcon/<Folder>/ (not under Resources: icons reach the build only through Player Settings)
  ios-marketing-1024.png, android-legacy-512.png and, for L and the favourite,
  android-adaptive-background-432.png, android-adaptive-foreground-432.png, android-adaptive-monochrome-432.png

Each PNG gets a hand-written .meta: Default texture, no mipmaps, uncompressed, no power-of-two rescale (432 stays
432), clamp, max size 1024. GUIDs come from the target path, so a rerun keeps them. A target PNG whose source is
gone is removed with its .meta. Size and alpha are checked first; on any error nothing is written and the script
exits 1. The menu LogistiCore/Release/Apply App Icon/<L|A|B|C> (Assets/Game/Editor/AppIconMenu.cs) sets the icons;
this script never touches ProjectSettings.

Standard library only; run from the repo root with ``python3 -I tools/copy-app-icons.py`` (``--check`` only
verifies that the project copies match the sources and exits 1 when they do not).
"""
import hashlib
import os
import re
import struct
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "docs", "design", "vitrin", "icon")
GENERATOR = os.path.join(ROOT, "docs", "design", "vitrin", "tools", "vitrin_gen.py")
TARGET = os.path.join(ROOT, "Assets", "Game", "AppIcon")

# (menu letter, source concept, project folder); AppIconPlan.Concepts in C# lists the same four.
CONCEPTS = [
    ("L", "concept-l-road", "L-Road"),
    ("A", "concept-a-dock", "A-Dock"),
    ("B", "concept-b-monogram", "B-Monogram"),
    ("C", "concept-c-crate", "C-Crate"),
]
CHOSEN = "concept-l-road"
ADAPTIVE_LAYERS = ["background", "foreground", "monochrome"]
TARGET_NAME = re.compile(r"^(ios-marketing-1024|android-legacy-512|android-adaptive-[a-z]+-432)\.png$")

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
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: {alpha}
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
    textureCompression: 0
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
    return hashlib.md5(("LogistiCore/AppIcon/" + name).encode("utf-8")).hexdigest()


def png_header(data):
    """(width, height, colour type) of a PNG, or None."""
    if data[:8] != b"\x89PNG\r\n\x1a\n" or data[12:16] != b"IHDR":
        return None
    width, height = struct.unpack(">II", data[16:24])
    return width, height, data[25]


def favourite():
    text = open(GENERATOR, encoding="utf-8").read()
    match = re.search(r'^FAVOURITE\s*=\s*"([a-z0-9-]+)"', text, re.MULTILINE)
    return match.group(1) if match else None


def plan():
    """target path -> (source path, bytes, has alpha); exits 1 on any bad source."""
    errors = []
    files = {}
    chosen = favourite()
    if chosen not in [c[1] for c in CONCEPTS]:
        errors.append(f"FAVOURITE {chosen!r} in vitrin_gen.py is not one of the concepts")

    def add(source_name, folder, target_name, size, alpha_allowed):
        path = os.path.join(SOURCE, source_name)
        if not os.path.exists(path):
            errors.append(f"{source_name}: missing")
            return
        data = open(path, "rb").read()
        header = png_header(data)
        if header is None or header[:2] != (size, size):
            errors.append(f"{source_name}: expected a {size}x{size} PNG, got {header}")
            return
        has_alpha = header[2] in (4, 6)
        if has_alpha and not alpha_allowed:
            errors.append(f"{source_name}: has an alpha channel (the App Store icon must not)")
        files[os.path.join(TARGET, folder, target_name)] = (path, data, has_alpha)

    for _, concept, folder in CONCEPTS:
        add(concept + "-1024.png", folder, "ios-marketing-1024.png", 1024, False)
        add(concept + "-512.png", folder, "android-legacy-512.png", 512, True)
        if concept in (CHOSEN, chosen):
            layers = "android-adaptive-l" if concept == CHOSEN else "android-adaptive"
            for layer in ADAPTIVE_LAYERS:
                add(os.path.join(layers, layer + "-432.png"), folder,
                    f"android-adaptive-{layer}-432.png", 432, True)
    if errors:
        for line in errors:
            print("ERROR " + line)
        sys.exit(1)
    return files


def project_name(path):
    return os.path.relpath(path, os.path.join(ROOT, "Assets", "Game", "AppIcon")).replace(os.sep, "/")


def same(path, data):
    """True when the file holds the data; a .meta checked out with Windows line endings counts as the same."""
    if not os.path.exists(path):
        return False
    old = open(path, "rb").read()
    return old == data if isinstance(data, bytes) else old.replace(b"\r\n", b"\n") == data.encode("utf-8")


def write_if_changed(path, data):
    if same(path, data):
        return False
    raw = data if isinstance(data, bytes) else data.encode("utf-8")
    with open(path, "wb") as handle:
        handle.write(raw)
    return True


def main():
    check = "--check" in sys.argv[1:]
    files = plan()
    expected = {TARGET + ".meta": FOLDER_META.format(guid=guid("folder"))}
    for _, _, folder in CONCEPTS:
        expected[os.path.join(TARGET, folder) + ".meta"] = FOLDER_META.format(guid=guid(folder + "/folder"))
    for target, (_, data, has_alpha) in files.items():
        expected[target] = data
        expected[target + ".meta"] = TEXTURE_META.format(guid=guid(project_name(target)), alpha=1 if has_alpha else 0)

    stale = []
    for _, _, folder in CONCEPTS:
        directory = os.path.join(TARGET, folder)
        if os.path.isdir(directory):
            for name in sorted(os.listdir(directory)):
                path = os.path.join(directory, name)
                if TARGET_NAME.match(name) and path not in files:
                    stale += [path, path + ".meta"]

    if check:
        wrong = [p for p, d in expected.items() if not same(p, d)]
        wrong += [p for p in stale if os.path.exists(p)]
        for path in wrong:
            print("DIFFERS " + os.path.relpath(path, ROOT))
        print(f"{len(files)} icon files, {len(wrong)} differences")
        sys.exit(1 if wrong else 0)

    changed = 0
    for _, _, folder in CONCEPTS:
        os.makedirs(os.path.join(TARGET, folder), exist_ok=True)
    for path, data in expected.items():
        if write_if_changed(path, data):
            changed += 1
            print("wrote " + os.path.relpath(path, ROOT))
    for path in stale:
        if os.path.exists(path):
            os.remove(path)
            changed += 1
            print("removed " + os.path.relpath(path, ROOT))
    print(f"{len(files)} icon files (adaptive layers: {CHOSEN}, {favourite()}), {changed} files changed")


if __name__ == "__main__":
    main()
