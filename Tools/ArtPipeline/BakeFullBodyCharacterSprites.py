#!/usr/bin/env python3
from __future__ import annotations

import shutil
import uuid
from pathlib import Path

from PIL import Image


SOURCE_ROOT = Path("Assets/_TideEcho/Art/Characters")
TARGET_ROOT = Path("Assets/_TideEcho/Art/CharacterFullBody")
DIRECTIONS = ("down", "left", "right", "up")
CANVAS_SIZE = (192, 224)
UPPER_OFFSET_PX = (3, -72)


PNG_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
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
  maxTextureSize: 2048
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
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 128
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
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
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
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
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  spritePackingTag: 
  pSDRemoveMatte: 0
  pSDShowRemoveMatteOption: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def stable_guid(path: Path) -> str:
    return uuid.uuid5(uuid.NAMESPACE_URL, path.as_posix()).hex


def ensure_meta(path: Path, folder: bool) -> None:
    meta = path.with_name(path.name + ".meta")
    if meta.exists():
        return

    template = FOLDER_META_TEMPLATE if folder else PNG_META_TEMPLATE
    meta.write_text(template.format(guid=stable_guid(path)), encoding="utf-8")


def ensure_dir(path: Path) -> None:
    path.mkdir(parents=True, exist_ok=True)
    current = path
    while current != Path(".") and current.as_posix().startswith("Assets"):
        ensure_meta(current, folder=True)
        current = current.parent


def action_dirs(character: Path, layer: str) -> list[Path]:
    root = character / layer
    if not root.is_dir():
        return []
    return sorted([p for p in root.iterdir() if p.is_dir()])


def frame_paths(character: Path, layer: str, action: str, direction: str) -> list[Path]:
    folder = character / layer / action / direction
    if not folder.is_dir():
        return []
    return sorted(folder.glob("*.png"))


def pick_default_lower(character: Path) -> str | None:
    for action in ("idle", "float_idle", "walk", "drift_move", "run", "phase_dash"):
        if (character / "lower" / action).is_dir():
            return action
    lower_actions = action_dirs(character, "lower")
    return lower_actions[0].name if lower_actions else None


def pick_default_upper(character: Path) -> str | None:
    for action in ("neutral", "interact", "reach_interact"):
        if (character / "upper" / action).is_dir():
            return action
    upper_actions = action_dirs(character, "upper")
    return upper_actions[0].name if upper_actions else None


def load_frame(paths: list[Path], index: int) -> Image.Image | None:
    if not paths:
        return None
    return Image.open(paths[index % len(paths)]).convert("RGBA")


def alpha_paste(canvas: Image.Image, sprite: Image.Image, xy: tuple[int, int]) -> None:
    canvas.alpha_composite(sprite, dest=xy)


def compose(lower: Image.Image | None, upper: Image.Image | None) -> Image.Image:
    canvas = Image.new("RGBA", CANVAS_SIZE, (0, 0, 0, 0))
    center_x = CANVAS_SIZE[0] // 2
    center_y = CANVAS_SIZE[1] // 2

    if lower is not None:
        lower_xy = (center_x - lower.width // 2, center_y - lower.height // 2)
        alpha_paste(canvas, lower, lower_xy)

    if upper is not None:
        upper_xy = (
            center_x - upper.width // 2 + UPPER_OFFSET_PX[0],
            center_y - upper.height // 2 + UPPER_OFFSET_PX[1],
        )
        alpha_paste(canvas, upper, upper_xy)

    return canvas


def write_frame(character_id: str, action: str, direction: str, index: int, image: Image.Image) -> Path:
    folder = TARGET_ROOT / character_id / action / direction
    ensure_dir(folder)
    out = folder / f"{character_id}_full_{action}_{direction}_{index + 1:02d}.png"
    image.save(out)
    ensure_meta(out, folder=False)
    return out


def bake_action(
    character: Path,
    action: str,
    direction: str,
    lower_action: str | None,
    upper_action: str | None,
) -> int:
    lower_paths = frame_paths(character, "lower", lower_action, direction) if lower_action else []
    upper_paths = frame_paths(character, "upper", upper_action, direction) if upper_action else []
    frame_count = max(len(lower_paths), len(upper_paths))
    if frame_count == 0:
        return 0

    for i in range(frame_count):
        image = compose(load_frame(lower_paths, i), load_frame(upper_paths, i))
        write_frame(character.name, action, direction, i, image)
    return frame_count


def copy_action_alias(character_id: str, source_action: str, target_action: str) -> int:
    source = TARGET_ROOT / character_id / source_action
    if not source.is_dir() or source_action == target_action:
        return 0

    copied = 0
    for src in source.glob("*/*.png"):
        rel = src.relative_to(source)
        dst = TARGET_ROOT / character_id / target_action / rel.parent / src.name.replace(
            f"_full_{source_action}_", f"_full_{target_action}_"
        )
        ensure_dir(dst.parent)
        shutil.copyfile(src, dst)
        ensure_meta(dst, folder=False)
        copied += 1
    return copied


def bake_character(character: Path) -> tuple[int, list[str]]:
    default_lower = pick_default_lower(character)
    default_upper = pick_default_upper(character)
    actions: list[str] = []
    written = 0

    for action_dir in action_dirs(character, "lower"):
        action = action_dir.name
        actions.append(action)
        for direction in DIRECTIONS:
            written += bake_action(character, action, direction, action, default_upper)

    for action_dir in action_dirs(character, "upper"):
        action = action_dir.name
        actions.append(action)
        for direction in DIRECTIONS:
            written += bake_action(character, action, direction, default_lower, action)

    if character.name == "echo_ruri":
        written += copy_action_alias(character.name, "float_idle", "idle")
        written += copy_action_alias(character.name, "drift_move", "walk")
        written += copy_action_alias(character.name, "phase_dash", "run")
        written += copy_action_alias(character.name, "reach_interact", "interact")

    return written, sorted(set(actions))


def main() -> None:
    ensure_dir(TARGET_ROOT)
    total = 0
    for character in sorted(SOURCE_ROOT.iterdir()):
        if not character.is_dir() or character.name == "Portraits":
            continue
        written, actions = bake_character(character)
        total += written
        print(f"{character.name}: {written} frames, actions: {', '.join(actions)}")

    print(f"Total baked frames: {total}")
    print(f"Output root: {TARGET_ROOT}")


if __name__ == "__main__":
    main()
