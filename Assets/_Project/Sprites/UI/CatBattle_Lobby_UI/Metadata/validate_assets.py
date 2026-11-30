"""Validate the generated CatBattle lobby sprite kit."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

from PIL import Image, ImageChops


def validate(root: Path) -> list[str]:
    errors: list[str] = []
    pngs = sorted(root.rglob("*.png"))
    if not pngs:
        return ["No PNG files found."]

    for path in pngs:
        try:
            image = Image.open(path)
            image.load()
        except Exception as exc:  # noqa: BLE001 - report every corrupt asset.
            errors.append(f"Unreadable PNG {path}: {exc}")
            continue

        if image.mode != "RGBA" and "Previews" not in path.parts:
            errors.append(f"Not RGBA: {path} ({image.mode})")
            continue
        if image.mode == "RGBA":
            alpha = image.getchannel("A")
            extrema = alpha.getextrema()
            if extrema[0] == 255:
                errors.append(f"No transparent pixels: {path}")
            if extrema[1] == 0 or alpha.getbbox() is None:
                errors.append(f"Empty asset: {path}")
            if "Previews" not in path.parts and image.width >= 64 and image.height >= 64:
                # A baked checkerboard commonly alternates two opaque grey colors on a fixed grid.
                samples = []
                for y in range(8, min(image.height, 128), 16):
                    for x in range(8, min(image.width, 128), 16):
                        samples.append(image.getpixel((x, y)))
                opaque_greys = [pixel for pixel in samples if pixel[3] == 255 and max(pixel[:3]) - min(pixel[:3]) <= 4]
                if len(opaque_greys) >= max(8, len(samples) * 3 // 4):
                    grey_values = {pixel[0] for pixel in opaque_greys}
                    if 2 <= len(grey_values) <= 4:
                        errors.append(f"Possible baked checkerboard: {path}")

    for folder in sorted((root / "Menu").iterdir()):
        if not folder.is_dir():
            continue
        required = [folder / "BG.png", folder / "Icon.png", folder / "Text.png", folder / "Preview.png"]
        required += [folder / "Aligned" / name for name in ("BG.png", "Icon.png", "Text.png")]
        for path in required:
            if not path.exists():
                errors.append(f"Missing menu layer: {path}")
        aligned = [Image.open(folder / "Aligned" / name).convert("RGBA") for name in ("BG.png", "Icon.png", "Text.png")]
        if len({image.size for image in aligned}) != 1:
            errors.append(f"Aligned dimensions differ: {folder}")
        if aligned and aligned[0].size != (512, 512):
            errors.append(f"Aligned canvas is not 512x512: {folder}")
        for name in ("BG.png", "Icon.png"):
            image = Image.open(folder / name)
            if image.size != (512, 512):
                errors.append(f"Menu {name} is not 512x512: {folder}")
        expected = Image.alpha_composite(Image.alpha_composite(aligned[0], aligned[1]), aligned[2])
        actual = Image.open(folder / "Preview.png").convert("RGBA")
        if ImageChops.difference(expected, actual).getbbox() is not None:
            errors.append(f"Preview composition mismatch: {folder}")

    metadata_path = root / "Metadata" / "assets.json"
    if not metadata_path.exists():
        errors.append("Missing Metadata/assets.json")
    else:
        records = json.loads(metadata_path.read_text(encoding="utf-8"))
        for record in records:
            path = root / record["file"]
            if not path.exists():
                errors.append(f"Metadata points to missing file: {record['file']}")

    return errors


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("root")
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    problems = validate(Path(args.root))
    if problems:
        print("VALIDATION_FAILED")
        for problem in problems:
            print(f"- {problem}")
        raise SystemExit(1)
    png_count = len(list(Path(args.root).rglob("*.png")))
    print(f"VALIDATION_OK PNG_COUNT={png_count}")
