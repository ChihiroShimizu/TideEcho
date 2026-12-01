#!/usr/bin/env python3
from __future__ import annotations

import math
import hashlib
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


ROOT = Path(__file__).resolve().parents[2] / "Assets" / "_TideEcho"
OUT_ROOT = ROOT / "Art" / "CharacterFullBody"
SIZE = (96, 128)
SCALE = 1
DIRECTIONS = ("down", "left", "right", "up")


CHARACTERS = {
    "sumito_kaibara": {
        "skin": "#f2c7ad",
        "hair": "#202229",
        "hair_hi": "#3d414b",
        "eye": "#54779e",
        "shirt": "#f2f4f6",
        "shirt_shadow": "#c9d0da",
        "inner": "#1f2733",
        "pants": "#263246",
        "shoe": "#1c1c22",
        "accent": "#6a4b33",
        "build": "slim",
        "hair_style": "messy_short",
        "outfit": "open_shirt",
        "prop": "camera_strap",
    },
    "ruri_nanase": {
        "skin": "#f3c6b4",
        "hair": "#7a5244",
        "hair_hi": "#a06e5d",
        "eye": "#7b5d6f",
        "shirt": "#f3e8dc",
        "shirt_shadow": "#dfc8b7",
        "inner": "#f7efe5",
        "pants": "#775d5b",
        "shoe": "#5b4547",
        "accent": "#b58d78",
        "build": "petite",
        "hair_style": "soft_bob",
        "outfit": "summer_dress",
        "prop": "none",
    },
    "echo_ruri": {
        "skin": "#eef7ff",
        "hair": "#c9e4ff",
        "hair_hi": "#ffffff",
        "eye": "#85b9ee",
        "shirt": "#eaf6ff",
        "shirt_shadow": "#acd7ff",
        "inner": "#d8edff",
        "pants": "#c7ddff",
        "shoe": "#b8d4f8",
        "accent": "#72c9ff",
        "build": "petite",
        "hair_style": "airy_bob",
        "outfit": "echo_dress",
        "prop": "echo_aura",
    },
    "wataru_nanase": {
        "skin": "#b77b57",
        "hair": "#232229",
        "hair_hi": "#4a4142",
        "eye": "#50413f",
        "shirt": "#f2e2cb",
        "shirt_shadow": "#c49a78",
        "inner": "#2e3648",
        "pants": "#263044",
        "shoe": "#1f1f25",
        "accent": "#4b637d",
        "build": "broad",
        "hair_style": "wavy_medium",
        "outfit": "linen_jacket",
        "prop": "necklace",
    },
    "renji_kuga": {
        "skin": "#e8c0a8",
        "hair": "#17191f",
        "hair_hi": "#343944",
        "eye": "#39495d",
        "shirt": "#17243a",
        "shirt_shadow": "#0f1827",
        "inner": "#edf0ef",
        "pants": "#1b2435",
        "shoe": "#101218",
        "accent": "#c5a15a",
        "build": "tall",
        "hair_style": "neat_short",
        "outfit": "uniform",
        "prop": "badge",
    },
    "nagi_shiraishi": {
        "skin": "#efd0ba",
        "hair": "#181a20",
        "hair_hi": "#383d47",
        "eye": "#4b5964",
        "shirt": "#dfe6ee",
        "shirt_shadow": "#aeb9c8",
        "inner": "#20263a",
        "pants": "#2e3543",
        "shoe": "#17191e",
        "accent": "#9aa7b7",
        "build": "slim",
        "hair_style": "side_swept",
        "outfit": "clinic_coat",
        "prop": "medical_pouch",
    },
    "masago_mido": {
        "skin": "#a96b4b",
        "hair": "#151920",
        "hair_hi": "#3c2d31",
        "eye": "#604842",
        "shirt": "#1f2533",
        "shirt_shadow": "#141923",
        "inner": "#e9d4bd",
        "pants": "#252838",
        "shoe": "#15161d",
        "accent": "#c09160",
        "build": "tall",
        "hair_style": "long_wavy",
        "outfit": "dark_cardigan",
        "prop": "ritual_beads",
    },
}


SPECS = {
    "sumito_kaibara": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "flashlight", "camera_aim", "camera_shot_flash", "melee_attack", "relic_cast", "hurt"),
        "aliases": (),
    },
    "ruri_nanase": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "camera_aim", "camera_shot", "camera_flash", "hurt"),
        "aliases": (),
    },
    "echo_ruri": {
        "lower": ("float_idle", "drift_move", "phase_dash"),
        "upper": ("neutral", "reach_interact", "echo_attack", "hurt_distort", "dissolve"),
        "aliases": ("idle", "walk", "run", "interact"),
    },
    "wataru_nanase": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "attack", "echo_assist", "hurt"),
        "aliases": (),
    },
    "renji_kuga": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "attack", "guard", "signal_command"),
        "aliases": (),
    },
    "nagi_shiraishi": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "examine", "heal_aid", "hurt"),
        "aliases": (),
    },
    "masago_mido": {
        "lower": ("idle", "walk", "run"),
        "upper": ("neutral", "interact", "gesture", "ritual_bell", "hurt"),
        "aliases": (),
    },
}


ACTION_POSE_ALIASES = {
    "neutral": "idle",
    "interact": "interact",
    "reach_interact": "interact",
    "flashlight": "flashlight",
    "camera_aim": "camera_aim",
    "camera_shot": "camera_shot",
    "camera_flash": "camera_shot",
    "camera_shot_flash": "camera_shot",
    "melee_attack": "attack",
    "attack": "attack",
    "echo_attack": "echo_attack",
    "echo_assist": "echo_assist",
    "relic_cast": "cast",
    "guard": "guard",
    "signal_command": "signal",
    "examine": "examine",
    "heal_aid": "heal",
    "gesture": "gesture",
    "ritual_bell": "ritual",
    "hurt": "hurt",
    "hurt_distort": "hurt",
    "dissolve": "dissolve",
    "idle": "idle",
    "walk": "walk",
    "run": "run",
    "float_idle": "float_idle",
    "drift_move": "drift_move",
    "phase_dash": "phase_dash",
}


def hex_to_rgba(value: str, alpha: int = 255) -> tuple[int, int, int, int]:
    value = value.lstrip("#")
    return tuple(int(value[i : i + 2], 16) for i in (0, 2, 4)) + (alpha,)


def darker(color: str, amount: int = 34) -> tuple[int, int, int, int]:
    r, g, b, a = hex_to_rgba(color)
    return max(0, r - amount), max(0, g - amount), max(0, b - amount), a


def direction_sign(direction: str) -> int:
    if direction == "left":
        return -1
    if direction == "right":
        return 1
    return 0


def draw_poly(draw: ImageDraw.ImageDraw, points, fill, outline=None, width=1):
    draw.polygon([(round(x), round(y)) for x, y in points], fill=fill, outline=outline)
    if outline and width > 1:
        draw.line([(round(x), round(y)) for x, y in points + [points[0]]], fill=outline, width=width, joint="curve")


def action_motion(action: str, frame: int) -> tuple[float, float, float]:
    pose = ACTION_POSE_ALIASES.get(action, action)
    phase = frame / 4.0 * math.tau
    if pose in {"walk", "drift_move"}:
        return math.sin(phase), math.sin(phase + math.pi), abs(math.sin(phase)) * -1.2
    if pose in {"run", "phase_dash"}:
        return math.sin(phase) * 1.55, math.sin(phase + math.pi) * 1.55, abs(math.sin(phase)) * -2.2
    if pose in {"float_idle", "idle"}:
        return math.sin(phase) * 0.25, math.sin(phase + math.pi) * 0.25, math.sin(phase) * -1.0
    return math.sin(phase) * 0.35, math.sin(phase + math.pi) * 0.35, math.sin(phase) * -0.6


def build_pose(action: str, direction: str, frame: int, echo: bool):
    pose = ACTION_POSE_ALIASES.get(action, action)
    stride_l, stride_r, bob = action_motion(action, frame)
    face = direction_sign(direction)

    arm_l = -5 + stride_r * 2
    arm_r = 5 + stride_l * 2
    if direction == "up":
        arm_l -= 1
        arm_r += 1

    if pose in {"interact", "gesture", "signal", "heal"}:
        arm_r = -10 if face < 0 else 11
    elif pose in {"camera_aim", "camera_shot", "flashlight", "examine"}:
        arm_l, arm_r = -8, 8
    elif pose in {"attack", "melee_attack", "echo_attack"}:
        arm_l = -11 if frame < 2 else -5
        arm_r = 13 if frame < 2 else 6
    elif pose == "guard":
        arm_l, arm_r = -8, 8
    elif pose in {"cast", "ritual", "echo_assist"}:
        arm_l = -12 + math.sin(frame) * 2
        arm_r = 12 - math.sin(frame) * 2
    elif pose == "hurt":
        arm_l, arm_r = -3, 4
        bob += 2
    elif pose == "dissolve":
        bob -= frame * 1.5

    leg_l = stride_l
    leg_r = stride_r
    if echo:
        leg_l = math.sin(frame + 0.2) * 0.5
        leg_r = math.sin(frame + 2.4) * 0.5
    return pose, bob, face, arm_l, arm_r, leg_l, leg_r


def draw_hair(draw, cfg, cx, cy, direction):
    hair = hex_to_rgba(cfg["hair"])
    hi = hex_to_rgba(cfg["hair_hi"])
    style = cfg["hair_style"]
    if style in {"long_wavy", "wavy_medium"}:
        draw.ellipse([cx - 16, cy - 20, cx + 16, cy + 18], fill=hair)
        if style == "long_wavy":
            draw.ellipse([cx - 19, cy - 3, cx - 4, cy + 33], fill=hair)
            draw.ellipse([cx + 4, cy - 4, cx + 19, cy + 33], fill=hair)
    elif style == "airy_bob":
        draw.ellipse([cx - 18, cy - 20, cx + 18, cy + 14], fill=hair)
        for ox in (-18, -12, 12, 18):
            draw.ellipse([cx + ox - 4, cy - 10, cx + ox + 4, cy + 18], fill=hair)
    elif style == "soft_bob":
        draw.ellipse([cx - 16, cy - 18, cx + 16, cy + 17], fill=hair)
        draw.rounded_rectangle([cx - 14, cy - 4, cx + 14, cy + 20], radius=5, fill=hair)
    else:
        draw.ellipse([cx - 16, cy - 19, cx + 16, cy + 13], fill=hair)
    for i, ox in enumerate((-10, -4, 2, 8)):
        draw.line([cx + ox, cy - 17, cx + ox - 4, cy + 6 + (i % 2) * 3], fill=hi, width=2)
    if direction != "up":
        draw.pieslice([cx - 15, cy - 15, cx + 17, cy + 21], 190, 348, fill=hair)


def draw_body(draw, cfg, cx, cy, action, direction, frame):
    echo = cfg["prop"] == "echo_aura"
    pose, bob, face, arm_l, arm_r, leg_l, leg_r = build_pose(action, direction, frame, echo)
    cy += bob
    tall = cfg["build"] in {"tall", "broad"}
    petite = cfg["build"] == "petite"
    torso_h = 37 if tall else 34
    torso_w = 19 if cfg["build"] == "broad" else (15 if petite else 17)
    head_r = 12 if petite else 13
    outline = (35, 38, 45, 210)

    if echo:
        aura = Image.new("RGBA", (SIZE[0] * SCALE, SIZE[1] * SCALE), (0, 0, 0, 0))
        ad = ImageDraw.Draw(aura)
        acx, acy = cx, cy + 42
        ad.ellipse([acx - 26, acy - 48, acx + 26, acy + 34], outline=hex_to_rgba(cfg["accent"], 80), width=2)
        return aura, (cx, cy, torso_w, torso_h, head_r, pose, face, arm_l, arm_r, leg_l, leg_r, outline)

    return None, (cx, cy, torso_w, torso_h, head_r, pose, face, arm_l, arm_r, leg_l, leg_r, outline)


def paint_figure(layer: Image.Image, cfg, pose_data, action: str, direction: str, frame: int):
    draw = ImageDraw.Draw(layer)
    cx, cy, torso_w, torso_h, head_r, pose, face, arm_l, arm_r, leg_l, leg_r, outline = pose_data
    echo = cfg["prop"] == "echo_aura"
    alpha = 185 if echo or pose == "dissolve" else 255
    if pose == "dissolve":
        alpha = max(70, 180 - frame * 28)

    skin = hex_to_rgba(cfg["skin"], alpha)
    shirt = hex_to_rgba(cfg["shirt"], alpha)
    shirt_shadow = hex_to_rgba(cfg["shirt_shadow"], alpha)
    inner = hex_to_rgba(cfg["inner"], alpha)
    pants = hex_to_rgba(cfg["pants"], alpha)
    shoe = hex_to_rgba(cfg["shoe"], alpha)
    accent = hex_to_rgba(cfg["accent"], alpha)

    head_y = cy + 22
    side_view = direction in {"left", "right"}
    body_side_squash = 0.72 if side_view else 1.0
    neck_y = cy + 35
    waist_y = cy + 66
    foot_y = cy + 101

    # Legs first, then upper body.
    for side, stride in ((-1, leg_l), (1, leg_r)):
        hip_x = cx + side * 5
        knee_x = hip_x + stride * 3
        ankle_x = hip_x - stride * 2 + side * 2
        draw.line([hip_x, waist_y, knee_x, cy + 83, ankle_x, foot_y], fill=pants, width=7, joint="curve")
        draw.line([ankle_x - side * 2, foot_y, ankle_x + side * 7, foot_y + 2], fill=shoe, width=5)

    shoulder_w = torso_w * body_side_squash
    torso = [
        (cx - shoulder_w, neck_y),
        (cx + shoulder_w, neck_y),
        (cx + shoulder_w - 4, waist_y),
        (cx - shoulder_w + 4, waist_y),
    ]
    draw_poly(draw, torso, shirt, outline, 1)
    if cfg["outfit"] in {"open_shirt", "linen_jacket", "dark_cardigan", "clinic_coat"}:
        draw_poly(draw, [(cx - 7, neck_y + 4), (cx + 7, neck_y + 4), (cx + 5, waist_y), (cx - 5, waist_y)], inner)
        draw.line([cx - shoulder_w + 4, neck_y + 3, cx - 5, waist_y], fill=shirt_shadow, width=2)
        draw.line([cx + shoulder_w - 4, neck_y + 3, cx + 5, waist_y], fill=shirt_shadow, width=2)
    elif cfg["outfit"] == "uniform":
        draw_poly(draw, [(cx - 5, neck_y + 3), (cx + 5, neck_y + 3), (cx + 3, waist_y), (cx - 3, waist_y)], inner)
        draw.rectangle([cx - 2, neck_y + 8, cx + 2, waist_y - 2], fill=accent)
    elif cfg["outfit"] in {"summer_dress", "echo_dress"}:
        draw_poly(draw, [(cx - torso_w, neck_y), (cx + torso_w, neck_y), (cx + torso_w + 4, waist_y + 11), (cx - torso_w - 4, waist_y + 11)], shirt, outline, 1)
        draw.line([cx - 11, neck_y + 9, cx + 11, neck_y + 9], fill=shirt_shadow, width=2)

    if cfg["prop"] == "camera_strap":
        draw.line([cx + 13, neck_y, cx - 7, waist_y], fill=accent, width=5)
        draw.line([cx + 13, neck_y, cx - 7, waist_y], fill=darker(cfg["accent"]), width=1)
    elif cfg["prop"] == "badge":
        draw.ellipse([cx + 9, neck_y + 9, cx + 14, neck_y + 14], fill=accent)
    elif cfg["prop"] == "medical_pouch":
        draw.rounded_rectangle([cx + 10, waist_y - 4, cx + 18, waist_y + 6], radius=2, fill=accent)
    elif cfg["prop"] == "ritual_beads":
        for i in range(5):
            draw.ellipse([cx - 7 + i * 3, neck_y + 7 + abs(2 - i), cx - 4 + i * 3, neck_y + 10 + abs(2 - i)], fill=accent)
    elif cfg["prop"] == "necklace":
        draw.arc([cx - 7, neck_y + 1, cx + 7, neck_y + 14], 20, 160, fill=accent, width=1)

    arm_targets = [(-1, arm_l), (1, arm_r)]
    for side, lift in arm_targets:
        shoulder_x = cx + side * (shoulder_w - 2)
        elbow_x = shoulder_x + side * 5
        hand_x = shoulder_x + side * 8
        hand_y = cy + 63 - abs(lift) * 1.7
        if pose in {"camera_aim", "camera_shot", "flashlight", "examine", "guard"}:
            hand_x = cx + side * 8
            hand_y = cy + 49
        elif pose in {"cast", "ritual", "echo_attack", "echo_assist"}:
            hand_y = cy + 39 - frame
            hand_x = cx + side * 20
        elif pose in {"attack"}:
            hand_x = cx + side * (18 + frame * 2)
            hand_y = cy + 43 + frame * 3
        elif pose in {"interact", "gesture", "signal", "heal"} and side == 1:
            hand_x = cx + (18 if face >= 0 else -18)
            hand_y = cy + 43
        draw.line([shoulder_x, neck_y + 6, elbow_x, cy + 50, hand_x, hand_y], fill=shirt_shadow, width=6, joint="curve")
        draw.ellipse([hand_x - 3, hand_y - 3, hand_x + 3, hand_y + 3], fill=skin)

    if pose in {"camera_aim", "camera_shot"}:
        draw.rounded_rectangle([cx - 9, cy + 44, cx + 9, cy + 53], radius=2, fill=(35, 38, 44, alpha), outline=accent)
        if "flash" in action:
            draw.ellipse([cx + 10, cy + 37, cx + 31, cy + 58], outline=(255, 247, 170, 180), width=3)
    elif pose == "flashlight":
        draw.rectangle([cx + 7, cy + 47, cx + 23, cy + 51], fill=(45, 48, 54, alpha))
        draw.polygon([(cx + 22, cy + 44), (cx + 42, cy + 36), (cx + 42, cy + 60), (cx + 22, cy + 53)], fill=(255, 245, 155, 70))
    elif pose in {"cast", "ritual", "echo_attack", "echo_assist", "heal"}:
        col = hex_to_rgba(cfg["accent"], 150)
        draw.arc([cx - 22, cy + 31, cx + 22, cy + 75], frame * 35, frame * 35 + 230, fill=col, width=2)
    elif pose == "guard":
        draw.rounded_rectangle([cx - 16, cy + 42, cx + 16, cy + 67], radius=4, outline=accent, width=3)

    draw.rectangle([cx - 5, neck_y - 4, cx + 5, neck_y + 5], fill=skin)
    if side_view:
        nose = 4 * face
        draw.ellipse([cx - head_r + face * 2, head_y - head_r, cx + head_r + face * 2, head_y + head_r], fill=skin, outline=outline)
        draw.polygon([(cx + face * 10, head_y - 1), (cx + face * 17, head_y + 2), (cx + face * 10, head_y + 5)], fill=skin, outline=outline)
        cx_face = cx + nose
    else:
        draw.ellipse([cx - head_r, head_y - head_r, cx + head_r, head_y + head_r], fill=skin, outline=outline)
        cx_face = cx
    draw_hair(draw, cfg, cx, head_y - 2, direction)
    if direction != "up":
        eye = hex_to_rgba(cfg["eye"], alpha)
        if side_view:
            draw.ellipse([cx_face + face * 3 - 2, head_y - 2, cx_face + face * 3 + 2, head_y + 2], fill=eye)
        else:
            draw.ellipse([cx - 6, head_y - 1, cx - 3, head_y + 2], fill=eye)
            draw.ellipse([cx + 4, head_y - 1, cx + 7, head_y + 2], fill=eye)
        if pose == "hurt":
            draw.line([cx - 6, head_y + 7, cx + 5, head_y + 5], fill=darker(cfg["skin"], 65), width=1)
        else:
            draw.line([cx - 4, head_y + 7, cx + 4, head_y + 7], fill=darker(cfg["skin"], 55), width=1)

    if pose == "dissolve":
        for i in range(7):
            x = cx - 18 + i * 6 + frame * 2
            y = cy + 30 + i * 7
            draw.rectangle([x, y, x + 3, y + 3], fill=(190, 225, 255, 120))


def render_frame(character_id: str, action: str, direction: str, frame: int) -> Image.Image:
    cfg = CHARACTERS[character_id]
    layer = Image.new("RGBA", (SIZE[0] * SCALE, SIZE[1] * SCALE), (0, 0, 0, 0))
    aura, pose_data = draw_body(ImageDraw.Draw(layer), cfg, SIZE[0] * SCALE / 2, 9 * SCALE, action, direction, frame)
    if aura:
        layer.alpha_composite(aura)
    paint_figure(layer, cfg, pose_data, action, direction, frame)
    if cfg["prop"] == "echo_aura":
        layer = layer.filter(ImageFilter.GaussianBlur(0.15))
    return layer.resize(SIZE, Image.Resampling.LANCZOS)


def unity_guid(asset_path: Path) -> str:
    rel = asset_path.as_posix()
    marker = "Assets/"
    if marker in rel:
        rel = rel[rel.index(marker) :]
    return hashlib.md5(("TideEchoFullBodySprite:" + rel).encode("utf-8")).hexdigest()


def write_sprite_meta(path: Path) -> None:
    guid = unity_guid(path)
    path.with_suffix(path.suffix + ".meta").write_text(
        f"""fileFormatVersion: 2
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
  spritePixelsToUnits: 100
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
  - serializedVersion: 3
    buildTarget: Standalone
    maxTextureSize: 2048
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
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
  nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
""",
        encoding="utf-8",
    )


def write_folder_meta(folder: Path) -> None:
    meta = Path(str(folder) + ".meta")
    if meta.exists():
        return
    guid = unity_guid(folder)
    meta.write_text(
        f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
""",
        encoding="utf-8",
    )


def all_actions(character_id: str) -> list[str]:
    spec = SPECS[character_id]
    return sorted(set(spec["lower"] + spec["upper"] + spec["aliases"]))


def main() -> None:
    total = 0
    write_folder_meta(OUT_ROOT)
    for character_id in CHARACTERS:
        write_folder_meta(OUT_ROOT / character_id)
        for action in all_actions(character_id):
            write_folder_meta(OUT_ROOT / character_id / action)
            for direction in DIRECTIONS:
                folder = OUT_ROOT / character_id / action / direction
                folder.mkdir(parents=True, exist_ok=True)
                write_folder_meta(folder)
                for frame in range(4):
                    path = folder / f"{character_id}_full_{action}_{direction}_{frame + 1:02d}.png"
                    render_frame(character_id, action, direction, frame).save(path)
                    write_sprite_meta(path)
                    total += 1
    print(f"Generated {total} full-body character animation frames under {OUT_ROOT}")


if __name__ == "__main__":
    main()
