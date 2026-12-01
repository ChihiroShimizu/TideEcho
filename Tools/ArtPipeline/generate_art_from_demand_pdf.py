#!/usr/bin/env python3
import json
import math
import re
import uuid
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageOps


ROOT = Path(__file__).resolve().parents[2]
ART_ROOT = ROOT / "Assets/_TideEcho/Art"
PDF = ART_ROOT / "tide_echo_art_demand.pdf"
EXTRACTED = ART_ROOT / "GeneratedConcepts/tide_echo_art_demand_pages"
MANIFEST = ART_ROOT / "character_composite_regeneration_manifest.json"


CHARACTER_SLICES = {
    "sumito_kaibara": (0, 35, 235, 895),
    "ruri_nanase": (215, 70, 425, 895),
    "echo_ruri": (425, 110, 595, 895),
    "wataru_nanase": (575, 35, 815, 895),
    "nagi_shiraishi": (795, 95, 995, 895),
    "renji_kuga": (1000, 25, 1210, 895),
    "masago_mido": (1215, 55, 1448, 895),
}

BACKGROUND_CROPS = {
    "bg_01_rainy_pier_sunset": (65, 55, 705, 335),
    "bg_02_camera_photo_studio_exterior": (745, 55, 1380, 335),
    "bg_03_time_loop_lobby": (65, 365, 705, 640),
    "bg_04_coast_breakwater_night": (745, 365, 1380, 640),
    "bg_05_underground_corridor": (65, 675, 705, 950),
    "bg_06_shrine_festival_square_night": (745, 675, 1380, 950),
}

PROP_CROPS = {
    "cracked_shell_charm": (80, 160, 245, 390),
    "vintage_film_camera": (310, 145, 530, 390),
    "blurry_photo_west_coast": (585, 145, 805, 390),
    "clock_voice_recorder": (875, 145, 1050, 390),
    "patrol_badge": (1120, 145, 1325, 390),
    "old_lighthouse_key": (80, 625, 240, 855),
    "hairpin": (330, 625, 500, 855),
    "festival_lantern": (570, 615, 760, 860),
    "newspaper_clipping": (845, 625, 1045, 860),
    "tide_note_journal": (1110, 610, 1330, 865),
}

VFX_CROPS = {
    "vfx_01_time_rift_ring": (60, 95, 470, 330),
    "vfx_02_time_loop_symbol": (520, 80, 910, 330),
    "vfx_03_camera_flash_burst": (990, 80, 1340, 330),
    "vfx_04_echo_silhouette_dissolve": (75, 405, 420, 690),
    "vfx_05_reminiscence_fog_cloud": (520, 405, 885, 690),
    "vfx_06_interaction_sparkle_marker": (1010, 405, 1330, 690),
    "vfx_07_echo_investigation_focus": (65, 760, 430, 1025),
    "vfx_08_memory_shards": (510, 760, 870, 1025),
    "vfx_09_anchor_pool_resonance": (910, 760, 1165, 1025),
    "vfx_10_blue_pillar_light": (1170, 760, 1390, 1025),
}


def main():
    pages = extract_dct_pages()
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    characters = make_character_sources(pages[0])
    write_reference_assets(pages)
    write_character_assets(manifest, characters)
    write_generation_report(manifest)
    print("Generated Tide Echo art demand assets.")


def extract_dct_pages():
    EXTRACTED.mkdir(parents=True, exist_ok=True)
    pdf = PDF.read_bytes()
    pages = []
    for index, match in enumerate(re.finditer(rb"<<(.*?)>>\s*stream\r?\n", pdf, re.S), start=1):
        header = match.group(1)
        if b"/Subtype/Image" not in header or b"/DCTDecode" not in header:
            continue
        start = match.end()
        end = pdf.find(b"endstream", start)
        data = pdf[start:end].strip(b"\r\n")
        out = EXTRACTED / f"page_{len(pages) + 1:02d}.jpg"
        out.write_bytes(data)
        pages.append(Image.open(out).convert("RGB"))
        write_texture_meta(out, ppu=100, max_size=2048)
    return pages


def make_character_sources(page):
    sources = {}
    for character_id, rect in CHARACTER_SLICES.items():
        crop = page.crop(rect)
        bbox = foreground_bbox(crop, threshold=30)
        if bbox:
            crop = crop.crop(expand_box(bbox, crop.size, 10))
        rgba = remove_light_background(crop)
        sources[character_id] = fit_to_canvas(rgba, 128, 128, max_height=112, bottom=121)
    return sources


def write_reference_assets(pages):
    write_page_asset(pages[0], ART_ROOT / "CharacterFullBody/_demand_character_lineup.png")
    write_page_asset(pages[2], ART_ROOT / "Maps/00_demand_island_world_map.png")
    crop_set(pages[3], BACKGROUND_CROPS, ART_ROOT / "Maps/DemandBackgrounds", 100)
    crop_set(pages[4], PROP_CROPS, ART_ROOT / "Props/DemandItems", 128)
    crop_set(pages[5], VFX_CROPS, ART_ROOT / "VFX/DemandTideEcho", 128)
    write_page_asset(pages[6], ART_ROOT / "GeneratedConcepts/demand_sumito_ruri_animation_reference.png")


def write_page_asset(image, path):
    ensure_dir(path.parent)
    image.save(path)
    write_texture_meta(path, ppu=100, max_size=2048)


def crop_set(page, crops, folder, ppu):
    ensure_dir(folder)
    for name, rect in crops.items():
        crop = page.crop(rect)
        path = folder / f"{name}.png"
        crop.save(path)
        write_texture_meta(path, ppu=ppu, max_size=2048)


def write_character_assets(manifest, character_sources):
    for character in manifest["characters"]:
        cid = character["character_id"]
        base = character_sources[cid]
        all_actions = sorted(set(character["lower_actions"] + character["upper_actions"] + full_body_aliases(cid)))

        for action in all_actions:
            for direction in manifest["sprite_contract"]["directions"]:
                for frame in range(1, 5):
                    composed = compose_frame(base, action, direction, frame, cid)
                    composed = add_action_overlay(composed, action, direction, frame)
                    save_sprite(
                        composed,
                        ART_ROOT / "CharacterFullBody" / cid / action / direction /
                        f"{cid}_full_{action}_{direction}_{frame:02d}.png",
                    )


def full_body_aliases(character_id):
    if character_id == "echo_ruri":
        return ["idle", "walk", "run", "interact"]
    return []


def compose_frame(base, action, direction, frame, character_id):
    image = base.copy()
    if direction == "left":
        image = ImageOps.mirror(image)
    elif direction == "up":
        image = ImageEnhance.Brightness(image).enhance(0.72)
        image = ImageEnhance.Contrast(image).enhance(0.92)

    stride = {"idle": [0, 1, 0, -1], "float_idle": [0, -2, 0, 2]}.get(action)
    if stride is None:
        stride = [-2, 1, 2, -1] if frame in (1, 2, 3, 4) else [0, 0, 0, 0]
    dx = 0
    dy = stride[frame - 1] if isinstance(stride, list) else 0
    if any(token in action for token in ("walk", "run", "drift", "dash")):
        dx = [-2, 0, 2, 0][frame - 1]
        if direction in ("left", "right"):
            dx *= 2
    if "run" in action or "dash" in action:
        dx *= 2
        dy -= 1
    if "hurt" in action:
        dx += [-2, 2, -1, 1][frame - 1]
        image = ImageEnhance.Color(image).enhance(0.65)
    if "dissolve" in action:
        image.putalpha(image.getchannel("A").point(lambda a: int(a * (0.95 - frame * 0.14))))
    if character_id == "echo_ruri":
        image = tint(image, (100, 205, 255), 0.23)
    return offset_canvas(image, dx, dy)


def make_layer(image, layer):
    out = Image.new("RGBA", image.size, (0, 0, 0, 0))
    alpha = image.getchannel("A")
    mask = Image.new("L", image.size, 0)
    draw = ImageDraw.Draw(mask)
    bbox = alpha.getbbox() or (0, 0, image.width, image.height)
    left, top, right, bottom = bbox
    height = bottom - top
    waist = int(top + height * 0.52)
    overlap = 8
    if layer == "lower":
        draw.rectangle((left, max(top, waist - overlap), right, bottom), fill=255)
    else:
        draw.rectangle((left, top, right, min(bottom, waist + overlap)), fill=255)
    out.alpha_composite(image)
    out.putalpha(ImageChops.multiply(alpha, mask))
    return out


def add_action_overlay(image, action, direction, frame):
    out = image.copy()
    draw = ImageDraw.Draw(out, "RGBA")
    facing = -1 if direction == "left" else 1
    side = 58 + facing * 20
    hand_y = 58 + [0, -1, 1, 0][frame - 1]
    if "flashlight" in action:
        draw.line((side, hand_y, side + facing * 22, hand_y + 8), fill=(70, 70, 80, 255), width=4)
        draw.polygon(
            [(side + facing * 20, hand_y + 8), (side + facing * 56, hand_y - 8), (side + facing * 56, hand_y + 24)],
            fill=(255, 225, 120, 72),
        )
    elif "camera" in action:
        draw.rounded_rectangle((side - 8, hand_y - 8, side + 8, hand_y + 7), radius=2, fill=(42, 48, 54, 255))
        draw.ellipse((side - 4, hand_y - 5, side + 5, hand_y + 4), fill=(120, 170, 210, 255))
        if "flash" in action or "shot" in action:
            radius = 8 + frame * 2
            draw.ellipse((side - radius, hand_y - radius, side + radius, hand_y + radius), outline=(180, 230, 255, 170), width=2)
    elif "melee" in action or action == "attack":
        draw.line((side - facing * 2, hand_y + 4, side + facing * 28, hand_y - 24), fill=(95, 95, 100, 255), width=4)
    elif "relic" in action or "echo" in action or "ritual" in action:
        pulse = 16 + frame * 2
        draw.ellipse((64 - pulse, 54 - pulse, 64 + pulse, 54 + pulse), outline=(80, 210, 255, 150), width=2)
        draw.arc((64 - pulse // 2, 54 - pulse // 2, 64 + pulse // 2, 54 + pulse // 2), 20, 320, fill=(180, 245, 255, 190), width=2)
    elif action in ("interact", "reach_interact", "examine", "heal_aid", "gesture", "signal_command", "guard"):
        draw.ellipse((side - 4, hand_y - 4, side + 4, hand_y + 4), fill=(255, 245, 215, 220))
        draw.line((side, hand_y, side + facing * (10 + frame), hand_y - 6), fill=(255, 245, 215, 210), width=3)
    return out


def save_sprite(image, path):
    ensure_dir(path.parent)
    image.save(path)
    write_texture_meta(path, ppu=128, max_size=128)


def foreground_bbox(image, threshold=24):
    rgb = image.convert("RGB")
    bg = rgb.getpixel((0, 0))
    diff = ImageChops.difference(rgb, Image.new("RGB", rgb.size, bg)).convert("L")
    mask = diff.point(lambda p: 255 if p > threshold else 0)
    return mask.getbbox()


def expand_box(box, size, margin):
    left, top, right, bottom = box
    width, height = size
    return max(0, left - margin), max(0, top - margin), min(width, right + margin), min(height, bottom + margin)


def remove_light_background(image):
    rgb = image.convert("RGB")
    bg = average_corners(rgb)
    pixels = rgb.load()
    alpha = Image.new("L", rgb.size, 0)
    ap = alpha.load()
    for y in range(rgb.height):
        for x in range(rgb.width):
            r, g, b = pixels[x, y]
            dist = math.sqrt((r - bg[0]) ** 2 + (g - bg[1]) ** 2 + (b - bg[2]) ** 2)
            a = max(0, min(255, int((dist - 16) * 5.0)))
            if max(r, g, b) < 245 and dist > 10:
                a = max(a, 180)
            ap[x, y] = a
    alpha = alpha.filter(ImageFilter.GaussianBlur(0.35))
    rgba = rgb.convert("RGBA")
    rgba.putalpha(alpha)
    return rgba


def average_corners(image):
    samples = []
    for x, y in ((0, 0), (image.width - 1, 0), (0, image.height - 1), (image.width - 1, image.height - 1)):
        samples.append(image.getpixel((x, y)))
    return tuple(sum(c[i] for c in samples) // len(samples) for i in range(3))


def fit_to_canvas(image, width, height, max_height, bottom):
    bbox = image.getchannel("A").getbbox()
    if bbox:
        image = image.crop(expand_box(bbox, image.size, 2))
    scale = min((width - 16) / image.width, max_height / image.height)
    resized = image.resize((max(1, int(image.width * scale)), max(1, int(image.height * scale))), Image.Resampling.LANCZOS)
    out = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    x = (width - resized.width) // 2
    y = bottom - resized.height
    out.alpha_composite(resized, (x, y))
    return out


def offset_canvas(image, dx, dy):
    out = Image.new("RGBA", image.size, (0, 0, 0, 0))
    out.alpha_composite(image, (int(dx), int(dy)))
    return out


def tint(image, color, amount):
    overlay = Image.new("RGBA", image.size, color + (0,))
    overlay.putalpha(image.getchannel("A").point(lambda a: int(a * amount)))
    return Image.alpha_composite(image, overlay)


def ensure_dir(path):
    path.mkdir(parents=True, exist_ok=True)
    current = path
    while current != ROOT.parent and current.exists():
        meta = current.with_name(current.name + ".meta")
        if not meta.exists() and str(current).startswith(str(ROOT / "Assets")):
            meta.write_text(folder_meta(current), encoding="utf-8")
        if current == ROOT:
            break
        current = current.parent


def guid_for(path):
    rel = str(path.relative_to(ROOT)) if path.is_absolute() else str(path)
    return uuid.uuid5(uuid.NAMESPACE_URL, "tide-echo:" + rel).hex


def folder_meta(path):
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid_for(path)}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def write_texture_meta(path, ppu, max_size):
    meta = path.with_name(path.name + ".meta")
    if meta.exists():
        text = meta.read_text(encoding="utf-8")
        text = re.sub(r"spritePixelsToUnits: \d+", f"spritePixelsToUnits: {ppu}", text)
        meta.write_text(text, encoding="utf-8")
        return
    meta.write_text(texture_meta(path, ppu, max_size), encoding="utf-8")


def texture_meta(path, ppu, max_size):
    guid = guid_for(path)
    sprite_id = guid[:16] + "0800000000000000"
    return f"""fileFormatVersion: 2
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
  maxTextureSize: {max_size}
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
  spritePixelsToUnits: {ppu}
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
    maxTextureSize: {max_size}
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
    spriteID: {sprite_id}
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
"""


def write_generation_report(manifest):
    report = ART_ROOT / "GeneratedConcepts/tide_echo_art_demand_generation_report.json"
    character_count = len(manifest["characters"])
    full = 0
    for character in manifest["characters"]:
        full += len(set(character["lower_actions"] + character["upper_actions"] + full_body_aliases(character["character_id"]))) * 4 * 4
    report.write_text(
        json.dumps(
            {
                "source_pdf": str(PDF.relative_to(ROOT)),
                "character_count": character_count,
                "layered_sprite_frames": 0,
                "full_body_sprite_frames": full,
                "page_reference_assets": 1,
                "background_assets": len(BACKGROUND_CROPS),
                "prop_assets": len(PROP_CROPS),
                "vfx_assets": len(VFX_CROPS),
                "sprite_contract": manifest["sprite_contract"],
            },
            ensure_ascii=False,
            indent=2,
        )
        + "\n",
        encoding="utf-8",
    )
    write_texture_meta(EXTRACTED / "page_01.jpg", ppu=100, max_size=2048)


if __name__ == "__main__":
    main()
