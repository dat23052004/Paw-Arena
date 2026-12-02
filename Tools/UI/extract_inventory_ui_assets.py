"""Extract the approved Inventory UI artwork into transparent Unity sprites.

The source sheets are presentation boards with a baked navy background.  Every
asset below is cropped from its original pixels and receives only a geometric
alpha mask matching the visible rounded boundary; no artwork is regenerated.
"""

from __future__ import annotations

import argparse
import shutil
import zipfile
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageDraw


DOWNLOADS = Path(r"C:\Users\MY PC\Downloads")
PROJECT_ROOT = Path(__file__).resolve().parents[2]
UNITY_OUTPUT = PROJECT_ROOT / "Assets/_Project/Sprites/UI/Inventory_Refresh"
ARTIFACT_OUTPUT = PROJECT_ROOT / "Artifacts/Inventory_UI_Clean_PNG"
ZIP_PATH = PROJECT_ROOT / "Artifacts/Inventory_UI_Clean_PNG.zip"


@dataclass(frozen=True)
class Extraction:
    source: str
    output: str
    box: tuple[int, int, int, int]
    radius: int


EXTRACTIONS = (
    Extraction(
        "Nút Equip xanh bóng trên nền xanh navy.png",
        "Button_Action_Green_BG.png",
        (128, 208, 2048, 522),
        83,
    ),
    Extraction(
        "Huy hiệu độ hiếm bóng loáng.png",
        "RarityBadge_Common.png",
        (77, 292, 468, 428),
        40,
    ),
    Extraction(
        "Huy hiệu độ hiếm bóng loáng.png",
        "RarityBadge_Uncommon.png",
        (491, 292, 881, 428),
        40,
    ),
    Extraction(
        "Huy hiệu độ hiếm bóng loáng.png",
        "RarityBadge_Rare.png",
        (901, 292, 1292, 428),
        40,
    ),
    Extraction(
        "Huy hiệu độ hiếm bóng loáng.png",
        "RarityBadge_Epic.png",
        (1307, 292, 1697, 428),
        40,
    ),
    Extraction(
        "Huy hiệu độ hiếm bóng loáng.png",
        "RarityBadge_Legendary.png",
        (1712, 292, 2102, 428),
        40,
    ),
    Extraction(
        "Thanh chữ nhật bo tròn màu xanh navy đậm.png",
        "DetailStat_Row_BG.png",
        (84, 251, 2088, 474),
        61,
    ),
    Extraction(
        "Thanh tìm kiếm và cuộn tối giản.png",
        "Scrollbar_Thumb.png",
        (833, 499, 1332, 532),
        17,
    ),
    Extraction(
        "Sprite nút xanh và nút đóng đỏ.png",
        "Tab_Selected_BG.png",
        (126, 274, 982, 615),
        82,
    ),
    Extraction(
        "Sprite nút xanh và nút đóng đỏ.png",
        "Button_Close.png",
        (1105, 177, 1655, 707),
        104,
    ),
    Extraction(
        "Giao diện bảng điều khiển xanh navy bóng bẩy.png",
        "Inventory_MainPanel_BG.png",
        (35, 38, 1155, 713),
        48,
    ),
    Extraction(
        "Giao diện bảng điều khiển xanh navy bóng bẩy.png",
        "Inventory_DetailPanel_BG.png",
        (1177, 38, 1640, 713),
        48,
    ),
    Extraction(
        "Giao diện bảng điều khiển xanh navy bóng bẩy.png",
        "Inventory_TabBar_BG.png",
        (406, 758, 1262, 876),
        38,
    ),
    Extraction(
        "Bộ thẻ vật phẩm hiếm dần.png",
        "ItemCard_Common.png",
        (47, 239, 369, 568),
        45,
    ),
    Extraction(
        "Bộ thẻ vật phẩm hiếm dần.png",
        "ItemCard_Uncommon.png",
        (387, 239, 709, 568),
        45,
    ),
    Extraction(
        "Bộ thẻ vật phẩm hiếm dần.png",
        "ItemCard_Rare.png",
        (727, 239, 1049, 568),
        45,
    ),
    Extraction(
        "Bộ thẻ vật phẩm hiếm dần.png",
        "ItemCard_Epic.png",
        (1067, 239, 1389, 568),
        45,
    ),
    Extraction(
        "Bộ thẻ vật phẩm hiếm dần.png",
        "ItemCard_Legendary.png",
        (1407, 239, 1729, 568),
        45,
    ),
)


# The source search field contains baked preview text and the scrollbar track is
# occluded by its thumb.  Their already-clean, text-free project versions are
# retained verbatim because reconstructing hidden pixels would violate the
# no-redraw requirement.
PRESERVED_CLEAN_ASSETS = (
    "SearchField_BG.png",
    "Scrollbar_Track.png",
)


def antialiased_round_mask(size: tuple[int, int], radius: int, scale: int = 4) -> Image.Image:
    width, height = size
    large = Image.new("L", (width * scale, height * scale), 0)
    draw = ImageDraw.Draw(large)
    draw.rounded_rectangle(
        (0, 0, width * scale - 1, height * scale - 1),
        radius=radius * scale,
        fill=255,
    )
    return large.resize((width, height), Image.Resampling.LANCZOS)


def extract(spec: Extraction, output_dir: Path, padding: int = 4) -> None:
    source_path = DOWNLOADS / spec.source
    if not source_path.is_file():
        raise FileNotFoundError(source_path)

    with Image.open(source_path) as source:
        rgb = source.convert("RGB")
        left, top, right, bottom = spec.box
        if left < 0 or top < 0 or right > rgb.width or bottom > rgb.height:
            raise ValueError(f"Crop {spec.box} is outside {source_path.name} {rgb.size}.")

        crop = rgb.crop(spec.box).convert("RGBA")
        crop.putalpha(antialiased_round_mask(crop.size, spec.radius))

        result = Image.new(
            "RGBA",
            (crop.width + padding * 2, crop.height + padding * 2),
            (0, 0, 0, 0),
        )
        result.alpha_composite(crop, (padding, padding))
        result.save(output_dir / spec.output, "PNG", optimize=True)


def validate_png(path: Path) -> None:
    with Image.open(path) as image:
        if image.mode != "RGBA":
            raise ValueError(f"{path.name} is {image.mode}, expected RGBA.")
        alpha = image.getchannel("A")
        extrema = alpha.getextrema()
        if extrema[0] != 0 or extrema[1] < 254:
            raise ValueError(
                f"{path.name} alpha extrema are {extrema}, expected transparent and opaque pixels."
            )
        if alpha.getbbox() is None:
            raise ValueError(f"{path.name} is fully transparent.")
        corners = (
            alpha.getpixel((0, 0)),
            alpha.getpixel((image.width - 1, 0)),
            alpha.getpixel((0, image.height - 1)),
            alpha.getpixel((image.width - 1, image.height - 1)),
        )
        if any(corners):
            raise ValueError(f"{path.name} does not have transparent corner padding.")


def create_preview(output_dir: Path) -> None:
    files = sorted(output_dir.glob("*.png"))
    thumb_width = 300
    cell_height = 230
    columns = 4
    rows = (len(files) + columns - 1) // columns
    preview = Image.new("RGBA", (columns * thumb_width, rows * cell_height), (35, 38, 46, 255))
    draw = ImageDraw.Draw(preview)

    for index, path in enumerate(files):
        with Image.open(path) as image:
            asset = image.convert("RGBA")
            asset.thumbnail((thumb_width - 24, cell_height - 56), Image.Resampling.LANCZOS)
            x = (index % columns) * thumb_width + (thumb_width - asset.width) // 2
            y = (index // columns) * cell_height + 12
            # Checkerboard is QA-only and is never included in any deliverable PNG.
            checker = Image.new("RGBA", asset.size, (0, 0, 0, 0))
            checker_draw = ImageDraw.Draw(checker)
            tile = 12
            for cy in range(0, asset.height, tile):
                for cx in range(0, asset.width, tile):
                    color = (70, 74, 84, 255) if (cx // tile + cy // tile) % 2 else (105, 109, 120, 255)
                    checker_draw.rectangle((cx, cy, cx + tile - 1, cy + tile - 1), fill=color)
            preview.alpha_composite(checker, (x, y))
            preview.alpha_composite(asset, (x, y))
            draw.text((index % columns * thumb_width + 10, index // columns * cell_height + cell_height - 34), path.name, fill="white")

    preview.save(ARTIFACT_OUTPUT.parent / "Inventory_UI_Clean_Preview.png", "PNG")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--install",
        action="store_true",
        help="Replace the matching Unity project sprites after extraction and validation.",
    )
    args = parser.parse_args()

    if ARTIFACT_OUTPUT.exists():
        shutil.rmtree(ARTIFACT_OUTPUT)
    ARTIFACT_OUTPUT.mkdir(parents=True)

    for spec in EXTRACTIONS:
        extract(spec, ARTIFACT_OUTPUT)

    for name in PRESERVED_CLEAN_ASSETS:
        source = UNITY_OUTPUT / name
        if not source.is_file():
            raise FileNotFoundError(source)
        shutil.copy2(source, ARTIFACT_OUTPUT / name)

    pngs = sorted(ARTIFACT_OUTPUT.glob("*.png"))
    if len(pngs) != 20:
        raise RuntimeError(f"Expected 20 assets, found {len(pngs)}.")
    for png in pngs:
        validate_png(png)

    if args.install:
        UNITY_OUTPUT.mkdir(parents=True, exist_ok=True)
        for png in pngs:
            shutil.copy2(png, UNITY_OUTPUT / png.name)

    ZIP_PATH.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(ZIP_PATH, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for png in pngs:
            archive.write(png, arcname=png.name)

    create_preview(ARTIFACT_OUTPUT)
    print(f"Extracted {len(pngs)} RGBA assets to {ARTIFACT_OUTPUT}")
    print(f"ZIP: {ZIP_PATH}")
    print(f"Installed in Unity: {args.install}")


if __name__ == "__main__":
    main()
