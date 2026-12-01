#!/usr/bin/env python3
from __future__ import annotations

import shutil
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable

from PIL import Image


ROOT = Path(__file__).resolve().parents[2] / "Assets" / "_TideEcho"
SOURCE_ROOT = ROOT / "Art" / "fullbodyanim"
OUT_ROOT = ROOT / "Art" / "CharacterFullBody"
DIRECTIONS = ("down", "left", "right", "up")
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
    filterMode: 0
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


@dataclass(frozen=True)
class Rect:
    x0: int
    y0: int
    x1: int
    y1: int


@dataclass(frozen=True)
class SpriteBox:
    x0: int
    y0: int
    x1: int
    y1: int
    area: int

    @property
    def cx(self) -> float:
        return (self.x0 + self.x1) * 0.5

    @property
    def cy(self) -> float:
        return (self.y0 + self.y1) * 0.5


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
    assets_root = ROOT.parent
    while current != assets_root.parent:
        try:
            current.relative_to(assets_root)
        except ValueError:
            break
        ensure_meta(current, folder=True)
        current = current.parent


def color_diff(a: tuple[int, int, int], b: tuple[int, int, int]) -> int:
    return abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2])


def background_color(image: Image.Image) -> tuple[int, int, int]:
    rgb = image.convert("RGB")
    return rgb.getpixel((0, 0))


def component_boxes(image: Image.Image, threshold: int = 45) -> list[SpriteBox]:
    rgb = image.convert("RGB")
    width, height = rgb.size
    pixels = rgb.load()
    bg = background_color(rgb)
    mask = bytearray(width * height)
    for y in range(height):
        row = y * width
        for x in range(width):
            if color_diff(pixels[x, y], bg) > threshold:
                mask[row + x] = 1

    seen = bytearray(width * height)
    boxes: list[SpriteBox] = []
    for y in range(height):
        for x in range(width):
            index = y * width + x
            if seen[index] or not mask[index]:
                continue

            stack = [index]
            seen[index] = 1
            min_x = max_x = x
            min_y = max_y = y
            area = 0
            while stack:
                i = stack.pop()
                cy, cx = divmod(i, width)
                area += 1
                min_x = min(min_x, cx)
                max_x = max(max_x, cx)
                min_y = min(min_y, cy)
                max_y = max(max_y, cy)

                for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                    if nx < 0 or nx >= width or ny < 0 or ny >= height:
                        continue
                    ni = ny * width + nx
                    if not seen[ni] and mask[ni]:
                        seen[ni] = 1
                        stack.append(ni)

            box = SpriteBox(min_x, min_y, max_x + 1, max_y + 1, area)
            if box.area >= 850 and box.x1 - box.x0 >= 20 and box.y1 - box.y0 >= 45:
                boxes.append(box)

    return sorted(boxes, key=lambda b: (b.cy, b.cx))


def boxes_in(boxes: Iterable[SpriteBox], rect: Rect) -> list[SpriteBox]:
    result = [
        box
        for box in boxes
        if rect.x0 <= box.cx <= rect.x1 and rect.y0 <= box.cy <= rect.y1
    ]
    return sorted(result, key=lambda b: b.cx)


def remove_background(
    image: Image.Image,
    threshold: int = 34,
    bg: tuple[int, int, int] | None = None,
    canvas_size: tuple[int, int] = (128, 128),
) -> Image.Image:
    rgba = image.convert("RGBA")
    rgb = rgba.convert("RGB")
    width, height = rgba.size
    if bg is None:
        bg = background_color(rgb)
    pixels = rgba.load()

    for y in range(height):
        for x in range(width):
            r, g, b, a = pixels[x, y]
            if a == 0 or color_diff((r, g, b), bg) <= threshold:
                pixels[x, y] = (r, g, b, 0)

    bbox = rgba.getbbox()
    if bbox is None:
        return Image.new("RGBA", canvas_size, (0, 0, 0, 0))

    trimmed = rgba.crop(bbox)
    canvas = Image.new("RGBA", canvas_size, (0, 0, 0, 0))
    max_width = max(1, canvas_size[0] - 16)
    max_height = max(1, canvas_size[1] - 8)
    scale = min(max_width / trimmed.width, max_height / trimmed.height, 1.0)
    if scale < 1.0:
        trimmed = trimmed.resize((round(trimmed.width * scale), round(trimmed.height * scale)), Image.Resampling.LANCZOS)
    x = (canvas.width - trimmed.width) // 2
    y = canvas.height - trimmed.height - 4
    canvas.alpha_composite(trimmed, (x, y))
    return canvas


def grid_frames(source: Image.Image, rect: Rect, count: int, bg: tuple[int, int, int] | None = None) -> list[Image.Image]:
    frames: list[Image.Image] = []
    for i in range(count):
        x0 = round(rect.x0 + (rect.x1 - rect.x0) * i / count)
        x1 = round(rect.x0 + (rect.x1 - rect.x0) * (i + 1) / count)
        crop = source.crop((x0, rect.y0, x1, rect.y1))
        frames.append(remove_background(crop, bg=bg))
    return frames


def slot_crop(
    source: Image.Image,
    rect: Rect,
    box: SpriteBox,
    all_boxes: list[SpriteBox],
    canvas_size: tuple[int, int] = (128, 128),
) -> Image.Image:
    row_boxes = boxes_in(all_boxes, rect)
    centers = [b.cx for b in row_boxes]
    index = row_boxes.index(box)
    left = max(rect.x0, box.x0 - 6) if index == 0 else int((centers[index - 1] + centers[index]) * 0.5)
    right = min(rect.x1, box.x1 + 18) if index == len(row_boxes) - 1 else int((centers[index] + centers[index + 1]) * 0.5)
    crop = source.crop((max(rect.x0, left - 2), rect.y0, min(rect.x1, right + 8), rect.y1))
    return remove_background(crop, canvas_size=canvas_size)


def normalize_frames(frames: list[Image.Image]) -> list[Image.Image]:
    return frames


def write_frames(character_id: str, action: str, direction: str, frames: list[Image.Image]) -> int:
    folder = OUT_ROOT / character_id / action / direction
    ensure_dir(folder)
    for old in folder.glob("*.png"):
        old.unlink()
        meta = old.with_name(old.name + ".meta")
        if meta.exists():
            meta.unlink()
    count = 0
    for i, frame in enumerate(normalize_frames(frames), start=1):
        out = folder / f"{character_id}_full_{action}_{direction}_{i:02d}.png"
        frame.save(out)
        ensure_meta(out, folder=False)
        count += 1
    return count


def copy_action(character_id: str, source_action: str, target_action: str) -> None:
    for direction in DIRECTIONS:
        source = OUT_ROOT / character_id / source_action / direction
        if not source.is_dir():
            continue
        frames = [Image.open(p).convert("RGBA") for p in sorted(source.glob("*.png"))]
        write_frames(character_id, target_action, direction, frames)


def copy_flipped_direction(character_id: str, action: str, source_direction: str, target_direction: str) -> None:
    source = OUT_ROOT / character_id / action / source_direction
    if not source.is_dir():
        return
    frames = [
        Image.open(p).convert("RGBA").transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        for p in sorted(source.glob("*.png"))
    ]
    write_frames(character_id, action, target_direction, frames)


def extract_row(source: Image.Image, boxes: list[SpriteBox], rect: Rect, expected: int | None = None) -> list[Image.Image]:
    row = boxes_in(boxes, rect)
    if expected is not None:
        row = row[:expected]
    return [slot_crop(source, rect, box, boxes) for box in row]


def cluster_rows(boxes: list[SpriteBox], max_gap: int = 45) -> list[list[SpriteBox]]:
    rows: list[list[SpriteBox]] = []
    for box in sorted(boxes, key=lambda b: (b.cy, b.cx)):
        for row in rows:
            center = sum(b.cy for b in row) / len(row)
            if abs(center - box.cy) <= max_gap:
                row.append(box)
                break
        else:
            rows.append([box])
    rows = [sorted(row, key=lambda b: b.cx) for row in rows]
    rows.sort(key=lambda row: sum(b.cy for b in row) / len(row))
    return rows


def row_rect(row: list[SpriteBox], source: Image.Image, x0: int, x1: int) -> Rect:
    return Rect(
        x0,
        max(0, int(min(b.y0 for b in row) - 14)),
        x1,
        min(source.height, int(max(b.y1 for b in row) + 14)),
    )


def extract_clustered_row(
    source: Image.Image,
    boxes: list[SpriteBox],
    row: list[SpriteBox],
    rect: Rect,
    expected: int,
    canvas_size: tuple[int, int] = (128, 128),
) -> list[Image.Image]:
    if len(row) <= expected:
        selected = row
    else:
        selected = row[:expected]

    frames: list[Image.Image] = []
    all_boxes = boxes_in(boxes, rect)
    for i, box in enumerate(selected):
        if i == len(selected) - 1 and len(all_boxes) > len(selected):
            merged_rect = Rect(rect.x0, rect.y0, rect.x1, rect.y1)
            frames.append(slot_crop(source, merged_rect, box, selected, canvas_size=canvas_size))
        else:
            frames.append(slot_crop(source, rect, box, all_boxes, canvas_size=canvas_size))
    return frames


def slice_band_sheet(source_name: str, character_id: str, layout: list[tuple[str, list[tuple[str, Rect, int | None]]]]) -> int:
    source = Image.open(SOURCE_ROOT / source_name).convert("RGBA")
    boxes = component_boxes(source)
    total = 0
    for action, rows in layout:
        for direction, rect, expected in rows:
            total += write_frames(character_id, action, direction, extract_row(source, boxes, rect, expected))
    return total


def slice_sumito() -> int:
    source = Image.open(SOURCE_ROOT / "sumito.png").convert("RGBA")
    boxes = component_boxes(source)
    actions = [
        ("idle", Rect(70, 35, 1110, 175), (4, 4, 4, 4)),
        ("walk", Rect(70, 185, 1110, 310), (6, 6, 4, 6)),
        ("run", Rect(70, 320, 1110, 445), (6, 6, 4, 6)),
        ("interact", Rect(70, 455, 1110, 575), (4, 4, 4, 4)),
        ("flashlight", Rect(70, 590, 1110, 710), (6, 6, 4, 6)),
        ("melee_attack", Rect(70, 725, 1110, 845), (6, 6, 4, 6)),
        ("relic_cast", Rect(70, 860, 1110, 985), (6, 6, 4, 6)),
        ("hurt", Rect(70, 995, 1110, 1115), (3, 3, 4, 3)),
        ("camera_aim", Rect(70, 1120, 1110, 1240), (4, 4, 4, 4)),
    ]
    bands = {
        "down": (95, 360),
        "right": (390, 625),
        "up": (650, 880),
        "left": (905, 1110),
    }
    total = 0
    for action, yrect, counts in actions:
        for direction, expected in zip(("down", "right", "up", "left"), counts):
            x0, x1 = bands[direction]
            total += write_frames("sumito_kaibara", action, direction, extract_row(source, boxes, Rect(x0, yrect.y0, x1, yrect.y1), expected))
    copy_action("sumito_kaibara", "idle", "neutral")
    copy_action("sumito_kaibara", "camera_aim", "camera_shot_flash")
    return total


def slice_ruri() -> int:
    source = Image.open(SOURCE_ROOT / "ruri.png").convert("RGBA")
    boxes = component_boxes(source)
    actions = [
        ("idle", Rect(80, 70, 1085, 210)),
        ("walk", Rect(80, 225, 1085, 375)),
        ("run", Rect(80, 390, 1085, 535)),
        ("interact", Rect(80, 545, 1085, 695)),
        ("camera_aim", Rect(80, 705, 1085, 855)),
        ("camera_shot", Rect(80, 865, 1085, 1015)),
        ("camera_flash", Rect(80, 1025, 1085, 1175)),
        ("hurt", Rect(80, 1185, 1085, 1345)),
    ]
    bands = {
        "down": (90, 385),
        "left": (385, 610),
        "right": (610, 850),
        "up": (840, 1110),
    }
    total = 0
    for action, yrect in actions:
        for direction in DIRECTIONS:
            x0, x1 = bands[direction]
            rect = Rect(x0, yrect.y0, x1, yrect.y1)
            row = boxes_in(boxes, rect)
            if not row:
                continue
            tight_rect = row_rect(row, source, x0, x1)
            total += write_frames(
                "ruri_nanase",
                action,
                direction,
                extract_clustered_row(source, boxes, row, tight_rect, len(row), canvas_size=(160, 160)),
            )
    copy_action("ruri_nanase", "idle", "neutral")
    return total


def slice_echo_ruri() -> int:
    block_w = [(75, 540), (585, 1080)]
    block_h = [(65, 335), (340, 630), (610, 930), (920, 1265)]
    actions = [
        ("float_idle", 0, 0, 4),
        ("drift_move", 0, 1, 5),
        ("appear", 1, 0, 4),
        ("dissolve", 1, 1, 4),
        ("echo_attack", 2, 0, 4),
        ("phase_dash", 2, 1, 4),
        ("reach_interact", 3, 0, 4),
        ("hurt_distort", 3, 1, 4),
    ]
    total = 0
    source = Image.open(SOURCE_ROOT / "ruri_echo.png").convert("RGBA")
    boxes = component_boxes(source)
    for action, br, bc, frame_count in actions:
        x0, x1 = block_w[bc]
        y0, y1 = block_h[br]
        block_boxes = boxes_in(boxes, Rect(x0, y0, x1, y1))
        rows = [row for row in cluster_rows(block_boxes) if len(row) >= 2]
        if not rows:
            continue

        row_by_direction: dict[str, list[SpriteBox]] = {"down": rows[0]}
        if len(rows) >= 2:
            row_by_direction["left"] = rows[1]
        if len(rows) >= 3:
            row_by_direction["up"] = rows[-1]

        for direction in ("down", "left", "up"):
            row = row_by_direction.get(direction)
            if not row:
                continue
            rect = row_rect(row, source, x0, x1)
            total += write_frames(
                "echo_ruri",
                action,
                direction,
                extract_clustered_row(source, boxes, row, rect, frame_count),
            )
        copy_flipped_direction("echo_ruri", action, "left", "right")
    copy_action("echo_ruri", "float_idle", "idle")
    copy_action("echo_ruri", "drift_move", "walk")
    copy_action("echo_ruri", "phase_dash", "run")
    copy_action("echo_ruri", "reach_interact", "interact")
    copy_action("echo_ruri", "float_idle", "neutral")
    return total


def slice_wataru() -> int:
    source = Image.open(SOURCE_ROOT / "wataru.png").convert("RGBA")
    boxes = component_boxes(source)
    columns = [(90, 365), (430, 725), (785, 1085)]
    groups = [
        (40, 400, ["idle", "walk", "run"]),
        (430, 845, ["interact", "attack", "echo_assist"]),
        (880, 1295, ["hurt", "weak_unstable", None]),
    ]
    order = ("down", "left", "up", "right")
    total = 0
    for y0, y1, names in groups:
        step = (y1 - y0) // 4
        for (x0, x1), action in zip(columns, names):
            if action is None:
                continue
            for i, direction in enumerate(order):
                total += write_frames("wataru_nanase", action, direction, extract_row(source, boxes, Rect(x0, y0 + i * step, x1, y0 + (i + 1) * step), None))
    copy_action("wataru_nanase", "idle", "neutral")
    return total


def slice_simple_rows(source_name: str, character_id: str, actions: list[str]) -> int:
    source = Image.open(SOURCE_ROOT / source_name).convert("RGBA")
    boxes = component_boxes(source)
    rows: list[list[SpriteBox]] = []
    for box in boxes:
        for row in rows:
            if abs(sum(b.cy for b in row) / len(row) - box.cy) < 35:
                row.append(box)
                break
        else:
            rows.append([box])
    rows = [sorted(row, key=lambda b: b.cx) for row in rows if len(row) >= 3]
    rows.sort(key=lambda row: sum(b.cy for b in row) / len(row))

    total = 0
    direction_cycle = ("down", "up", "left", "right")
    cursor = 0
    for action in actions:
        for direction in direction_cycle:
            if cursor >= len(rows):
                continue
            row = rows[cursor]
            cursor += 1
            y0 = max(0, int(min(b.y0 for b in row) - 12))
            y1 = min(source.height, int(max(b.y1 for b in row) + 12))
            x0 = max(0, int(min(b.x0 for b in row) - 12))
            x1 = min(source.width, int(max(b.x1 for b in row) + 12))
            total += write_frames(character_id, action, direction, extract_row(source, boxes, Rect(x0, y0, x1, y1), None))
    return total


def slice_paired_direction_rows(source_name: str, character_id: str, actions: list[str]) -> int:
    source = Image.open(SOURCE_ROOT / source_name).convert("RGBA")
    boxes = component_boxes(source)
    rows = [row for row in cluster_rows(boxes) if len(row) >= 4]

    total = 0
    cursor = 0
    for action in actions:
        if cursor >= len(rows):
            break

        first = rows[cursor]
        second = rows[cursor + 1] if cursor + 1 < len(rows) else []
        cursor += 2

        for row, left_direction, right_direction in (
            (first, "down", "up"),
            (second, "left", "right"),
        ):
            if not row:
                continue
            midpoint = (min(b.cx for b in row) + max(b.cx for b in row)) * 0.5
            left_boxes = [b for b in row if b.cx <= midpoint]
            right_boxes = [b for b in row if b.cx > midpoint]

            for direction, direction_boxes in ((left_direction, left_boxes), (right_direction, right_boxes)):
                if not direction_boxes:
                    continue
                rect = row_rect(direction_boxes, source, max(0, int(min(b.x0 for b in direction_boxes) - 8)), min(source.width, int(max(b.x1 for b in direction_boxes) + 8)))
                total += write_frames(
                    character_id,
                    action,
                    direction,
                    extract_clustered_row(source, boxes, direction_boxes, rect, len(direction_boxes)),
                )
    return total


def fill_missing_from_idle(character_id: str, actions: Iterable[str]) -> None:
    for action in actions:
        for direction in DIRECTIONS:
            folder = OUT_ROOT / character_id / action / direction
            if folder.is_dir() and len(list(folder.glob("*.png"))) > 0:
                continue
            fallback_action = "idle" if (OUT_ROOT / character_id / "idle" / direction).is_dir() else "neutral"
            source = OUT_ROOT / character_id / fallback_action / direction
            frames = [Image.open(p).convert("RGBA") for p in sorted(source.glob("*.png"))] if source.is_dir() else []
            write_frames(character_id, action, direction, frames)


def main() -> None:
    ensure_dir(OUT_ROOT)
    totals = {
        "sumito_kaibara": slice_sumito(),
        "ruri_nanase": slice_ruri(),
        "echo_ruri": slice_echo_ruri(),
        "wataru_nanase": slice_wataru(),
        "masago_mido": slice_paired_direction_rows("masago.png", "masago_mido", ["idle", "walk", "interact", "gesture", "ritual_bell", "hurt"]),
        "renji_kuga": slice_simple_rows("renji.png", "renji_kuga", ["idle", "walk", "run", "interact", "attack", "guard", "signal_command"]),
        "nagi_shiraishi": slice_simple_rows("nagi.png", "nagi_shiraishi", ["idle", "walk", "run", "interact", "examine", "heal_aid", "hurt"]),
    }

    fill_missing_from_idle("sumito_kaibara", ["idle", "walk", "run", "neutral", "interact", "flashlight", "camera_aim", "camera_shot_flash", "melee_attack", "relic_cast", "hurt"])
    fill_missing_from_idle("ruri_nanase", ["idle", "walk", "run", "neutral", "interact", "camera_aim", "camera_shot", "camera_flash", "hurt"])
    fill_missing_from_idle("echo_ruri", ["float_idle", "drift_move", "phase_dash", "neutral", "reach_interact", "echo_attack", "hurt_distort", "dissolve", "idle", "walk", "run", "interact"])
    fill_missing_from_idle("wataru_nanase", ["idle", "walk", "run", "neutral", "interact", "attack", "echo_assist", "hurt"])
    fill_missing_from_idle("renji_kuga", ["idle", "walk", "run", "neutral", "interact", "attack", "guard", "signal_command"])
    fill_missing_from_idle("nagi_shiraishi", ["idle", "walk", "run", "neutral", "interact", "examine", "heal_aid", "hurt"])
    fill_missing_from_idle("masago_mido", ["idle", "walk", "run", "neutral", "interact", "gesture", "ritual_bell", "hurt"])

    # The old generated layer folders are not used by CompositeCharacterAnimator, but keep them untouched.
    for character_id, count in totals.items():
        print(f"{character_id}: extracted {count} source frames, kept exact detected frame counts")


if __name__ == "__main__":
    main()
