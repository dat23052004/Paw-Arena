"""Build the CatBattle-inspired lobby sprite kit from a labelled reference atlas.

The source atlas already exposes many components independently. Menu backgrounds are
redrawn at target resolution, while low-resolution menu icons can be replaced by
high-resolution transparent redraws supplied through --icon NAME=PATH.
"""

from __future__ import annotations

import argparse
import colorsys
import json
import shutil
import zipfile
from dataclasses import dataclass, asdict
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont


CANVAS = (512, 512)
ATLAS_SIZE = (1536, 1024)


@dataclass
class AssetRecord:
    asset_name: str
    file: str
    canvas_width: int
    canvas_height: int
    layer_type: str
    source_bbox: list[int] | None
    alpha_bbox: list[int] | None
    pivot: list[float]
    sorting_order: int
    image_type: str
    slice_border: list[int] | None
    origin: str
    notes: str = ""


MENU = {
    "Shop": {"color": (255, 191, 0), "text": (16, 246, 109, 304)},
    "Inventory": {"color": (126, 35, 239), "text": (118, 246, 278, 304)},
    "Emote": {"color": (244, 52, 143), "text": (276, 246, 384, 304)},
    "Horseman": {"color": (255, 133, 20), "text": (382, 246, 537, 304)},
    "Ranked": {"color": (24, 105, 238), "text": (538, 246, 655, 304)},
    "Trading": {"color": (14, 198, 224), "text": (653, 246, 768, 304)},
}

EXTRACTS = {
    "TopBar/Roblox/Composite.png": ((811, 244, 912, 329), "composite", "extracted"),
    "TopBar/Menu/Composite.png": ((903, 244, 1003, 329), "composite", "extracted"),
    "TopBar/Chat/Composite.png": ((994, 244, 1095, 329), "composite", "extracted"),
    "TopBar/Audio/Composite.png": ((1086, 244, 1188, 329), "composite", "extracted"),
    "TopBar/Gift/Composite.png": ((1178, 244, 1279, 329), "composite", "extracted"),
    "TopBar/Stats/Composite.png": ((1268, 244, 1369, 329), "composite", "extracted"),
    "TopBar/Settings/Composite.png": ((1359, 244, 1459, 329), "composite", "extracted"),
    "TopBar/Panel/Composite.png": ((1450, 244, 1536, 329), "composite", "extracted"),
    "Currency/Bar_BG.png": ((20, 380, 475, 454), "background", "extracted"),
    "Currency/Stars_Icon.png": ((486, 375, 590, 460), "icon", "extracted"),
    "Currency/PawCoin_Icon.png": ((587, 372, 697, 463), "icon", "extracted"),
    "Currency/Plus_Composite.png": ((746, 372, 861, 461), "composite", "extracted"),
    "DailyQuests/BlueRow_BG.png": ((20, 502, 432, 552), "background", "extracted"),
    "DailyQuests/GoldRow_BG.png": ((20, 551, 432, 597), "background", "extracted"),
    "DailyQuests/PinkRow_BG.png": ((20, 594, 432, 644), "background", "extracted"),
    "DailyQuests/Play10_Text.png": ((458, 500, 755, 548), "text", "extracted"),
    "DailyQuests/Win3_Text.png": ((458, 540, 730, 586), "text", "extracted"),
    "DailyQuests/PlayWithFriend_Text.png": ((458, 581, 755, 648), "text", "extracted"),
    "DailyQuests/Progress_0of10.png": ((802, 500, 891, 558), "text", "extracted"),
    "DailyQuests/Progress_0of3_A.png": ((899, 500, 985, 558), "text", "extracted"),
    "DailyQuests/Progress_0of3_B.png": ((996, 500, 1083, 558), "text", "extracted"),
    "DailyQuests/RewardCoin_Icon.png": ((775, 560, 848, 634), "icon", "extracted"),
    "DailyQuests/Reward100_A.png": ((841, 565, 917, 632), "text", "extracted"),
    "DailyQuests/Reward100_B.png": ((929, 565, 1006, 632), "text", "extracted"),
    "DailyQuests/Reward150.png": ((1013, 565, 1090, 632), "text", "extracted"),
    "DailyQuests/Title.png": ((1155, 498, 1472, 570), "text", "extracted"),
    "DailyQuests/ResetTimer.png": ((1155, 565, 1510, 643), "composite", "extracted"),
    "DailyQuests/Invite_Composite.png": ((901, 373, 1166, 460), "composite", "extracted"),
    "DailyQuests/Invite_Text.png": ((1253, 379, 1399, 454), "text", "extracted"),
    "Pass/Composite.png": ((44, 686, 232, 839), "composite", "extracted"),
    "Pass/Text.png": ((261, 741, 379, 811), "text", "extracted"),
    "Spectate/LeftArrow.png": ((440, 704, 559, 821), "icon", "extracted"),
    "Spectate/Button_Composite.png": ((548, 705, 817, 820), "composite", "extracted"),
    "Spectate/RightArrow.png": ((806, 704, 925, 821), "icon", "extracted"),
    "Spectate/Eye_Icon.png": ((574, 724, 654, 794), "icon", "extracted"),
    "Spectate/Text.png": ((649, 724, 801, 797), "text", "extracted"),
    "Controls/Mouse_Icon.png": ((993, 684, 1069, 763), "icon", "extracted"),
    "Controls/Punch_Text.png": ((1069, 698, 1190, 754), "text", "extracted"),
    "Controls/Hold_Text.png": ((1230, 697, 1323, 754), "text", "extracted"),
    "Controls/Grab_Text.png": ((1394, 697, 1502, 754), "text", "extracted"),
    "Controls/Shift_Key.png": ((990, 758, 1115, 818), "composite", "extracted"),
    "Controls/Lift_Text.png": ((1110, 758, 1210, 819), "text", "extracted"),
    "Controls/Space_Key.png": ((1264, 758, 1389, 818), "composite", "extracted"),
    "Controls/Jump_Text.png": ((1383, 758, 1502, 819), "text", "extracted"),
    "Badges/GreenPlus.png": ((20, 872, 105, 966), "composite", "extracted"),
    "Badges/Alert.png": ((99, 872, 183, 966), "composite", "extracted"),
    "Badges/Counter0.png": ((178, 872, 263, 966), "composite", "extracted"),
    "Decorations/RedCircle.png": ((1142, 866, 1234, 966), "decoration", "extracted"),
    "Decorations/SpeechBubble.png": ((1215, 859, 1387, 975), "decoration", "extracted"),
    "Decorations/GoldPanel.png": ((1382, 849, 1531, 976), "decoration", "extracted"),
    "Progress/Blue_Fill.png": ((303, 875, 625, 907), "fill", "extracted"),
    "Progress/Gold_Fill.png": ((303, 906, 625, 937), "fill", "extracted"),
    "Progress/Pink_Fill.png": ((303, 937, 625, 970), "fill", "extracted"),
}


def alpha_bbox(image: Image.Image) -> tuple[int, int, int, int] | None:
    return image.getchannel("A").getbbox()


def trim(image: Image.Image, padding: int = 2) -> Image.Image:
    bbox = alpha_bbox(image)
    if bbox is None:
        return image
    left = max(0, bbox[0] - padding)
    top = max(0, bbox[1] - padding)
    right = min(image.width, bbox[2] + padding)
    bottom = min(image.height, bbox[3] + padding)
    return image.crop((left, top, right, bottom))


def save_png(image: Image.Image, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    image.convert("RGBA").save(path, "PNG", optimize=True)


def fit(image: Image.Image, size: tuple[int, int], coverage: float = 0.84) -> Image.Image:
    source = trim(image)
    max_width = int(size[0] * coverage)
    max_height = int(size[1] * coverage)
    ratio = min(max_width / source.width, max_height / source.height)
    resized = source.resize(
        (max(1, round(source.width * ratio)), max(1, round(source.height * ratio))),
        Image.Resampling.LANCZOS,
    )
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    pos = ((size[0] - resized.width) // 2, (size[1] - resized.height) // 2)
    canvas.alpha_composite(resized, pos)
    return canvas


def rounded_mask(size: tuple[int, int], box: tuple[int, int, int, int], radius: int) -> Image.Image:
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=radius, fill=255)
    return mask


def make_menu_background(color: tuple[int, int, int]) -> Image.Image:
    scale = 2
    size = (CANVAS[0] * scale, CANVAS[1] * scale)
    box = (70, 58, 954, 942)
    radius = 180
    image = Image.new("RGBA", size, (0, 0, 0, 0))

    shadow = rounded_mask(size, (78, 76, 962, 960), radius)
    blurred = shadow.filter(ImageFilter.GaussianBlur(28))
    shadow_layer = Image.new("RGBA", size, (8, 12, 40, 0))
    shadow_layer.putalpha(blurred.point(lambda value: value * 150 // 255))
    image.alpha_composite(shadow_layer)

    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle(box, radius=radius, fill=(8, 12, 40, 255))
    draw.rounded_rectangle((88, 76, 936, 924), radius=160, fill=(255, 255, 255, 255))
    draw.rounded_rectangle((105, 93, 919, 907), radius=145, fill=(*color, 255))

    inner = rounded_mask(size, (105, 93, 919, 907), 145)
    gradient = Image.new("RGBA", size, (0, 0, 0, 0))
    gradient_pixels = gradient.load()
    for y in range(93, 908):
        t = (y - 93) / 814
        lift = int(45 * (1 - t))
        shade = int(52 * t)
        row = (
            max(0, min(255, color[0] + lift - shade)),
            max(0, min(255, color[1] + lift - shade)),
            max(0, min(255, color[2] + lift - shade)),
            255,
        )
        for x in range(105, 920):
            gradient_pixels[x, y] = row
    gradient.putalpha(inner)
    image.alpha_composite(gradient)

    gloss = Image.new("RGBA", size, (0, 0, 0, 0))
    gloss_draw = ImageDraw.Draw(gloss)
    gloss_draw.rounded_rectangle((132, 120, 892, 475), radius=125, fill=(255, 255, 255, 48))
    gloss_draw.polygon([(180, 125), (385, 125), (735, 875), (530, 875)], fill=(255, 255, 255, 22))
    gloss.putalpha(ImageChops.multiply(gloss.getchannel("A"), inner))
    image.alpha_composite(gloss)

    draw = ImageDraw.Draw(image)
    for x, y in ((150, 150), (825, 150), (150, 825), (825, 825)):
        draw.line((x, y, x + 70, y), fill=(255, 255, 255, 54), width=7)
        draw.line((x, y, x, y + 70), fill=(255, 255, 255, 54), width=7)

    return image.resize(CANVAS, Image.Resampling.LANCZOS)


def make_dark_bar() -> Image.Image:
    image = Image.new("RGBA", (1024, 160), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((12, 22, 1012, 150), radius=62, fill=(6, 10, 28, 230))
    draw.rounded_rectangle((16, 12, 1008, 140), radius=62, fill=(29, 34, 44, 255), outline=(92, 106, 129, 255), width=5)
    draw.rounded_rectangle((31, 25, 993, 127), radius=48, fill=(13, 19, 29, 255), outline=(6, 9, 16, 255), width=5)
    return image


def make_button_bar(color: tuple[int, int, int], size: tuple[int, int]) -> Image.Image:
    image = Image.new("RGBA", size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    w, h = size
    radius = h // 2
    draw.rounded_rectangle((3, 9, w - 3, h - 2), radius=radius, fill=(7, 10, 25, 200))
    draw.rounded_rectangle((2, 2, w - 4, h - 9), radius=radius, fill=(8, 11, 25, 255))
    draw.rounded_rectangle((8, 7, w - 10, h - 15), radius=radius - 5, fill=(*color, 255), outline=(255, 255, 255, 180), width=3)
    draw.rounded_rectangle((14, 11, w - 16, h // 2), radius=max(8, radius - 10), fill=(255, 255, 255, 35))
    return image


def extract_light_icon(composite: Image.Image) -> Image.Image:
    rgba = composite.convert("RGBA")
    out = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
    source = rgba.load()
    target = out.load()
    for y in range(rgba.height):
        for x in range(rgba.width):
            r, g, b, a = source[x, y]
            if a == 0:
                continue
            saturation = max(r, g, b) - min(r, g, b)
            if max(r, g, b) >= 125 and saturation <= 70:
                alpha = min(a, max(0, (max(r, g, b) - 105) * 4))
                target[x, y] = (r, g, b, alpha)
    return trim(out)


def extract_yellow(composite: Image.Image) -> Image.Image:
    rgba = composite.convert("RGBA")
    out = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
    source = rgba.load()
    target = out.load()
    for y in range(rgba.height):
        for x in range(rgba.width):
            r, g, b, a = source[x, y]
            if a == 0:
                continue
            h, s, _ = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if 0.07 <= h <= 0.19 and s >= 0.45 and r >= 120:
                target[x, y] = (r, g, b, a)
    return trim(out)


def composite_menu(bg: Image.Image, icon: Image.Image, text: Image.Image) -> tuple[Image.Image, Image.Image, Image.Image, Image.Image]:
    bg_layer = bg.copy()
    icon_layer = fit(icon, CANVAS, 0.62)
    text_trimmed = trim(text)
    max_width = 430
    ratio = min(max_width / text_trimmed.width, 105 / text_trimmed.height)
    text_scaled = text_trimmed.resize(
        (round(text_trimmed.width * ratio), round(text_trimmed.height * ratio)),
        Image.Resampling.LANCZOS,
    )
    text_layer = Image.new("RGBA", CANVAS, (0, 0, 0, 0))
    text_layer.alpha_composite(text_scaled, ((512 - text_scaled.width) // 2, 382))
    composite = Image.alpha_composite(Image.alpha_composite(bg_layer, icon_layer), text_layer)
    return bg_layer, icon_layer, text_layer, composite


def checkerboard(size: tuple[int, int]) -> Image.Image:
    image = Image.new("RGBA", size, (230, 230, 230, 255))
    draw = ImageDraw.Draw(image)
    tile = 24
    for y in range(0, size[1], tile):
        for x in range(0, size[0], tile):
            if (x // tile + y // tile) % 2:
                draw.rectangle((x, y, x + tile - 1, y + tile - 1), fill=(190, 190, 190, 255))
    return image


def preview_on_checker(image: Image.Image) -> Image.Image:
    base = checkerboard(image.size)
    base.alpha_composite(image)
    return base.convert("RGB")


def add_record(records: list[AssetRecord], root: Path, path: Path, layer: str, origin: str,
               source_bbox: tuple[int, int, int, int] | None = None, sorting: int = 0,
               image_type: str = "Simple", border: list[int] | None = None, notes: str = "") -> None:
    image = Image.open(path).convert("RGBA")
    bbox = alpha_bbox(image)
    records.append(AssetRecord(
        asset_name=path.stem,
        file=path.relative_to(root).as_posix(),
        canvas_width=image.width,
        canvas_height=image.height,
        layer_type=layer,
        source_bbox=list(source_bbox) if source_bbox else None,
        alpha_bbox=list(bbox) if bbox else None,
        pivot=[0.5, 0.5],
        sorting_order=sorting,
        image_type=image_type,
        slice_border=border,
        origin=origin,
        notes=notes,
    ))


def build(args: argparse.Namespace) -> None:
    source = Path(args.source)
    output = Path(args.output)
    atlas = Image.open(source).convert("RGBA")
    if atlas.size != ATLAS_SIZE:
        raise ValueError(f"Expected atlas {ATLAS_SIZE}, received {atlas.size}")

    output.mkdir(parents=True, exist_ok=True)
    records: list[AssetRecord] = []
    icon_paths = dict(item.split("=", 1) for item in args.icon)
    reference_dir = output / "Previews"
    reference_dir.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, reference_dir / "ReferenceAtlas.png")

    menu_previews: list[tuple[str, Image.Image]] = []
    for name, spec in MENU.items():
        folder = output / "Menu" / name
        aligned = folder / "Aligned"
        bg = make_menu_background(spec["color"])
        text = trim(atlas.crop(spec["text"]))
        if name in icon_paths:
            icon = Image.open(icon_paths[name]).convert("RGBA")
            origin = "reconstructed-high-resolution"
            note = "High-resolution redraw from the supplied visual reference."
        else:
            raise ValueError(f"Missing high-resolution --icon for {name}")

        icon_individual = fit(icon, CANVAS, 0.88)
        save_png(bg, folder / "BG.png")
        save_png(icon_individual, folder / "Icon.png")
        save_png(text, folder / "Text.png")
        bg_layer, icon_layer, text_layer, composite = composite_menu(bg, icon, text)
        save_png(bg_layer, aligned / "BG.png")
        save_png(icon_layer, aligned / "Icon.png")
        save_png(text_layer, aligned / "Text.png")
        save_png(composite, folder / "Preview.png")

        for path, layer, layer_origin, order, image_type, border in (
            (folder / "BG.png", "background", "reconstructed", 0, "Sliced", [72, 72, 72, 72]),
            (folder / "Icon.png", "icon", origin, 10, "Simple", None),
            (folder / "Text.png", "text", "extracted", 20, "Simple", None),
            (aligned / "BG.png", "background-aligned", "reconstructed", 0, "Sliced", [72, 72, 72, 72]),
            (aligned / "Icon.png", "icon-aligned", origin, 10, "Simple", None),
            (aligned / "Text.png", "text-aligned", "extracted", 20, "Simple", None),
            (folder / "Preview.png", "preview", "composited", 30, "Simple", None),
        ):
            add_record(records, output, path, layer, layer_origin, spec.get("text") if layer.startswith("text") else None,
                       order, image_type, border, note if "icon" in layer else "")
        menu_previews.append((name, composite))

    for relative, (bbox, layer, origin) in EXTRACTS.items():
        path = output / relative
        image = trim(atlas.crop(bbox))
        save_png(image, path)
        add_record(records, output, path, layer, origin, bbox)

    # Reconstructed scalable elements and decomposed foregrounds.
    top_container = output / "TopBar" / "Container_BG.png"
    save_png(make_dark_bar(), top_container)
    add_record(records, output, top_container, "background", "reconstructed", image_type="Sliced", border=[64, 64, 64, 64])

    for control in ("Roblox", "Menu", "Chat", "Audio", "Gift", "Stats", "Settings", "Panel"):
        composite_path = output / "TopBar" / control / "Composite.png"
        composite = Image.open(composite_path).convert("RGBA")
        bg = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        draw = ImageDraw.Draw(bg)
        draw.ellipse((20, 26, 236, 242), fill=(5, 8, 20, 160))
        draw.ellipse((18, 16, 238, 236), fill=(24, 27, 34, 255), outline=(7, 9, 16, 255), width=8)
        icon = fit(extract_light_icon(composite), (256, 256), 0.52)
        save_png(bg, composite_path.parent / "BG.png")
        save_png(icon, composite_path.parent / "Icon.png")
        add_record(records, output, composite_path.parent / "BG.png", "background", "reconstructed", image_type="Simple")
        add_record(records, output, composite_path.parent / "Icon.png", "icon", "extracted", sorting=10)

    currency_plus = output / "Currency" / "Plus_BG.png"
    save_png(make_button_bar((54, 218, 15), (256, 192)), currency_plus)
    add_record(records, output, currency_plus, "background", "reconstructed", image_type="Sliced", border=[72, 72, 72, 72])
    plus_symbol = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    plus_draw = ImageDraw.Draw(plus_symbol)
    plus_draw.rounded_rectangle((104, 55, 152, 201), radius=18, fill=(14, 82, 9, 255))
    plus_draw.rounded_rectangle((55, 104, 201, 152), radius=18, fill=(14, 82, 9, 255))
    save_png(plus_symbol, output / "Currency" / "Plus_Icon.png")
    add_record(records, output, output / "Currency" / "Plus_Icon.png", "icon", "reconstructed", sorting=10)

    invite_bg = make_button_bar((43, 220, 18), (1024, 256))
    save_png(invite_bg, output / "DailyQuests" / "Invite_BG.png")
    add_record(records, output, output / "DailyQuests" / "Invite_BG.png", "background", "reconstructed",
               image_type="Sliced", border=[112, 112, 112, 112])
    invite_composite = Image.open(output / "DailyQuests" / "Invite_Composite.png").convert("RGBA")
    invite_icon = trim(invite_composite.crop((20, 0, min(125, invite_composite.width), invite_composite.height)))
    save_png(invite_icon, output / "DailyQuests" / "Invite_Icon.png")
    add_record(records, output, output / "DailyQuests" / "Invite_Icon.png", "icon", "extracted", sorting=10)

    pass_composite = Image.open(output / "Pass" / "Composite.png").convert("RGBA")
    pass_icon = extract_yellow(pass_composite)
    save_png(make_menu_background((126, 35, 239)), output / "Pass" / "BG.png")
    save_png(fit(pass_icon, CANVAS, 0.74), output / "Pass" / "Icon.png")
    add_record(records, output, output / "Pass" / "BG.png", "background", "reconstructed",
               image_type="Sliced", border=[72, 72, 72, 72])
    add_record(records, output, output / "Pass" / "Icon.png", "icon", "extracted", sorting=10,
               notes="Yellow star cluster isolated from the reference composite.")

    spectate_bg = make_button_bar((73, 139, 235), (1024, 320))
    save_png(spectate_bg, output / "Spectate" / "Button_BG.png")
    add_record(records, output, output / "Spectate" / "Button_BG.png", "background", "reconstructed",
               image_type="Sliced", border=[140, 140, 140, 140])

    # Build the menu contact sheet and layer comparisons.
    thumb_size = (256, 256)
    sheet = Image.new("RGB", (thumb_size[0] * 3, thumb_size[1] * 2 + 80), (31, 35, 44))
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.load_default()
    for index, (name, preview) in enumerate(menu_previews):
        x = (index % 3) * thumb_size[0]
        y = (index // 3) * (thumb_size[1] + 40)
        tile = preview_on_checker(preview).resize(thumb_size, Image.Resampling.LANCZOS)
        sheet.paste(tile, (x, y))
        draw.text((x + 8, y + thumb_size[1] + 8), name, fill=(255, 255, 255), font=font)
    sheet.save(output / "Previews" / "MenuContactSheet.png", "PNG", optimize=True)

    inventory = output / "Menu" / "Inventory"
    panels = [
        ("Original reference", atlas.crop((118, 246, 278, 304))),
        ("Background", Image.open(inventory / "BG.png").convert("RGBA")),
        ("Icon", Image.open(inventory / "Icon.png").convert("RGBA")),
        ("Text", Image.open(inventory / "Aligned" / "Text.png").convert("RGBA")),
        ("Composite", Image.open(inventory / "Preview.png").convert("RGBA")),
    ]
    comparison = Image.new("RGB", (256 * len(panels), 310), (31, 35, 44))
    comparison_draw = ImageDraw.Draw(comparison)
    for index, (label, panel) in enumerate(panels):
        checker = preview_on_checker(fit(panel, (256, 256), 0.88))
        comparison.paste(checker, (index * 256, 0))
        comparison_draw.text((index * 256 + 8, 272), label, fill=(255, 255, 255), font=font)
    comparison.save(output / "Previews" / "InventoryComparison.png", "PNG", optimize=True)

    metadata_dir = output / "Metadata"
    metadata_dir.mkdir(parents=True, exist_ok=True)
    with (metadata_dir / "assets.json").open("w", encoding="utf-8") as file:
        json.dump([asdict(record) for record in records], file, ensure_ascii=False, indent=2)

    validator_source = Path(__file__).with_name("validate_catbattle_lobby_ui.py")
    shutil.copy2(validator_source, metadata_dir / "validate_assets.py")
    build_report = {
        "reference_size": list(ATLAS_SIZE),
        "metadata_records": len(records),
        "extracted_records": sum("extracted" in record.origin for record in records),
        "reconstructed_records": sum("reconstructed" in record.origin for record in records),
        "composited_records": sum(record.origin == "composited" for record in records),
        "assets_requiring_manual_correction": [],
        "limitations": [
            "Small secondary controls retain the source atlas resolution.",
            "Runtime values and localized labels should use TextMeshPro.",
            "Flattened source composites are retained only as reference files.",
        ],
    }
    with (metadata_dir / "build_report.json").open("w", encoding="utf-8") as file:
        json.dump(build_report, file, ensure_ascii=False, indent=2)

    readme = f"""# CatBattle Lobby UI Sprite Kit

Generated from the supplied 1536x1024 RGBA reference atlas.

## Unity import

- Texture Type: Sprite (2D and UI)
- Sprite Mode: Single
- Alpha Is Transparency: enabled
- Mesh Type: Full Rect for 9-sliced backgrounds, Tight for icons
- Pixels Per Unit: 100 (adjust only if the canvas scale requires it)
- Background files marked `Sliced` use the borders in `Metadata/assets.json`
- Icon and text files must remain `Simple`
- Use TextMeshPro for runtime currency, quest progress, rewards, timers and localized labels. PNG text files are visual references/fallbacks.

## Layering

Menu buttons use BG at order 0, Icon at order 10 and Text at order 20. Files under `Aligned` share a 512x512 canvas and stack without manual positioning.

## Provenance

- Six menu icons: high-resolution reconstructed artwork based on the supplied reference.
- Menu backgrounds and scalable bars: deterministic high-resolution reconstruction.
- Text and remaining UI details: alpha-preserving extraction from the supplied atlas.
- `Composite.png` files retained only as reference where the source combined multiple layers.

## Limitations

The source is a flattened labelled atlas, not layered source art. Small secondary controls are extracted at native source resolution. Their metadata is marked `extracted`; they should not be enlarged beyond the intended lobby HUD scale. Dynamic values should be rendered with TextMeshPro.

Run `Tools/UI/build_catbattle_lobby_ui.py` with the bundled Pillow runtime to rebuild. The portable validator is included at `Metadata/validate_assets.py`.
"""
    (output / "README.md").write_text(readme, encoding="utf-8")

    archive_path = Path(args.archive)
    archive_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive_path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for path in sorted(output.rglob("*")):
            if path.is_file():
                archive.write(path, Path("CatBattle_Lobby_UI") / path.relative_to(output))

    print(f"OUTPUT={output}")
    print(f"ARCHIVE={archive_path}")
    print(f"RECORDS={len(records)}")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", required=True)
    parser.add_argument("--output", required=True)
    parser.add_argument("--archive", required=True)
    parser.add_argument("--icon", action="append", default=[], metavar="NAME=PATH")
    return parser.parse_args()


if __name__ == "__main__":
    build(parse_args())
