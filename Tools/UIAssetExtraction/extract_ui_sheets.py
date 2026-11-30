#!/usr/bin/env python3
"""Deterministically extract Unity UI sprites from flattened sprite sheets.

The tool never redraws source artwork. Every output pixel comes from the source
sheet; masks only decide which source pixels remain visible.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
from collections import deque
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image, ImageDraw, ImageFont

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")


@dataclass(frozen=True)
class AssetSpec:
    name: str
    rect: tuple[int, int, int, int]
    mask: str
    padding: int = 3
    tolerance: float = 42.0
    step_tolerance: float = 22.0
    min_alpha: int = 2
    trim: bool = True
    canvas: tuple[int, int] | None = None


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--existing-root", type=Path)
    parser.add_argument("--report", type=Path, required=True)
    parser.add_argument("--markdown-report", type=Path)
    parser.add_argument("--contact-dir", type=Path, required=True)
    parser.add_argument("--analyze-only", action="store_true")
    return parser.parse_args()


def load_manifest(path: Path) -> dict[str, Any]:
    with path.open("r", encoding="utf-8") as stream:
        return json.load(stream)


def alpha_summary(image: Image.Image) -> dict[str, int | str]:
    bands = image.getbands()
    if "A" not in bands:
        return {"mode": image.mode, "alpha": "missing"}
    histogram = image.getchannel("A").histogram()
    return {
        "mode": image.mode,
        "alpha_0": histogram[0],
        "alpha_1_31": sum(histogram[1:32]),
        "alpha_32_223": sum(histogram[32:224]),
        "alpha_224_254": sum(histogram[224:255]),
        "alpha_255": histogram[255],
    }


def edge_palette(rgb: np.ndarray, sample_stride: int = 3) -> np.ndarray:
    top = rgb[0, ::sample_stride]
    bottom = rgb[-1, ::sample_stride]
    left = rgb[::sample_stride, 0]
    right = rgb[::sample_stride, -1]
    palette = np.concatenate((top, bottom, left, right), axis=0)
    return palette.astype(np.int16)


def min_palette_distance(pixel: np.ndarray, palette: np.ndarray) -> float:
    delta = palette.astype(np.int32) - pixel.astype(np.int32)
    distances = np.sqrt(np.sum(delta * delta, axis=1, dtype=np.int64))
    return float(np.min(distances))


def edge_flood_mask(
    rgb: np.ndarray,
    tolerance: float,
    step_tolerance: float,
) -> np.ndarray:
    """Remove only background connected to the crop boundary.

    The local-step constraint lets smooth gradients remain traversable while a
    dark outline stops the flood from entering the actual UI asset.
    """
    height, width, _ = rgb.shape
    palette = edge_palette(rgb)
    background = np.zeros((height, width), dtype=np.bool_)
    queued = np.zeros((height, width), dtype=np.bool_)
    queue: deque[tuple[int, int]] = deque()

    for x in range(width):
        queue.append((0, x))
        queue.append((height - 1, x))
        queued[0, x] = True
        queued[height - 1, x] = True
    for y in range(height):
        queue.append((y, 0))
        queue.append((y, width - 1))
        queued[y, 0] = True
        queued[y, width - 1] = True

    while queue:
        y, x = queue.popleft()
        pixel = rgb[y, x]
        if min_palette_distance(pixel, palette) > tolerance:
            continue
        background[y, x] = True
        for next_y, next_x in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
            if next_y < 0 or next_y >= height or next_x < 0 or next_x >= width:
                continue
            if queued[next_y, next_x]:
                continue
            neighbor = rgb[next_y, next_x].astype(np.int32)
            delta = neighbor - pixel.astype(np.int32)
            step_distance = float(np.sqrt(np.sum(delta * delta, dtype=np.int64)))
            if step_distance <= step_tolerance:
                queued[next_y, next_x] = True
                queue.append((next_y, next_x))

    return np.where(background, 0, 255).astype(np.uint8)


def white_checker_mask(rgb: np.ndarray) -> np.ndarray:
    """Remove baked white/light-gray checkerboard without touching dark assets."""
    minimum = np.min(rgb, axis=2)
    maximum = np.max(rgb, axis=2)
    chroma = maximum - minimum
    background = (minimum >= 160) & (chroma <= 25)
    return np.where(background, 0, 255).astype(np.uint8)


def largest_component(mask: np.ndarray) -> np.ndarray:
    """Keep the largest 8-connected region in a small extraction crop."""
    height, width = mask.shape
    visited = np.zeros((height, width), dtype=np.bool_)
    largest: list[tuple[int, int]] = []
    for start_y in range(height):
        for start_x in range(width):
            if not mask[start_y, start_x] or visited[start_y, start_x]:
                continue
            queue: deque[tuple[int, int]] = deque([(start_y, start_x)])
            visited[start_y, start_x] = True
            component: list[tuple[int, int]] = []
            while queue:
                y, x = queue.popleft()
                component.append((y, x))
                for next_y in range(max(0, y - 1), min(height, y + 2)):
                    for next_x in range(max(0, x - 1), min(width, x + 2)):
                        if visited[next_y, next_x] or not mask[next_y, next_x]:
                            continue
                        visited[next_y, next_x] = True
                        queue.append((next_y, next_x))
            if len(component) > len(largest):
                largest = component
    result = np.zeros((height, width), dtype=np.uint8)
    for y, x in largest:
        result[y, x] = 255
    return result


def neutral_component_mask(rgb: np.ndarray) -> np.ndarray:
    """Isolate a white/black icon from a saturated colored button background."""
    source = rgb.astype(np.int16)
    minimum = np.min(source, axis=2)
    maximum = np.max(source, axis=2)
    chroma = maximum - minimum
    candidate = (chroma <= 95) & ((maximum >= 125) | (maximum <= 105))
    return largest_component(candidate)


def apply_mask(crop: Image.Image, spec: AssetSpec) -> Image.Image:
    rgba = crop.convert("RGBA")
    source = np.array(rgba)
    if spec.mask == "alpha":
        alpha = source[:, :, 3]
        alpha = np.where(alpha >= spec.min_alpha, alpha, 0).astype(np.uint8)
    elif spec.mask == "alpha_component":
        source_alpha = source[:, :, 3]
        thresholded = source_alpha >= spec.min_alpha
        component = largest_component(thresholded) > 0
        alpha = np.where(component, source_alpha, 0).astype(np.uint8)
    elif spec.mask == "edge":
        alpha = edge_flood_mask(
            source[:, :, :3],
            tolerance=spec.tolerance,
            step_tolerance=spec.step_tolerance,
        )
    elif spec.mask == "white_checker":
        alpha = white_checker_mask(source[:, :, :3])
    elif spec.mask == "neutral_component":
        alpha = neutral_component_mask(source[:, :, :3])
    elif spec.mask == "opaque":
        alpha = np.full(source.shape[:2], 255, dtype=np.uint8)
    else:
        raise ValueError(f"Unsupported mask mode: {spec.mask}")
    source[:, :, 3] = alpha
    return Image.fromarray(source, mode="RGBA")


def trim_with_padding(image: Image.Image, padding: int) -> Image.Image:
    bbox = image.getchannel("A").getbbox()
    if bbox is None:
        raise ValueError("Mask produced a fully transparent asset")
    left = max(0, bbox[0] - padding)
    top = max(0, bbox[1] - padding)
    right = min(image.width, bbox[2] + padding)
    bottom = min(image.height, bbox[3] + padding)
    return image.crop((left, top, right, bottom))


def raw_rgba_hash(image: Image.Image) -> str:
    rgba = image.convert("RGBA")
    digest = hashlib.sha256()
    digest.update(f"{rgba.width}x{rgba.height}".encode("ascii"))
    digest.update(rgba.tobytes())
    return digest.hexdigest()


def index_existing(root: Path | None, exclude_root: Path | None = None) -> dict[str, list[str]]:
    if root is None or not root.exists():
        return {}
    result: dict[str, list[str]] = {}
    excluded = exclude_root.resolve() if exclude_root is not None else None
    for path in root.rglob("*.png"):
        if excluded is not None and (path.resolve() == excluded or excluded in path.resolve().parents):
            continue
        try:
            image = Image.open(path).convert("RGBA")
            result.setdefault(raw_rgba_hash(image), []).append(path.as_posix())
        except (OSError, ValueError):
            continue
    return result


def parse_spec(data: dict[str, Any]) -> AssetSpec:
    canvas_data = data.get("canvas")
    return AssetSpec(
        name=data["name"],
        rect=tuple(data["rect"]),
        mask=data.get("mask", "alpha"),
        padding=int(data.get("padding", 3)),
        tolerance=float(data.get("tolerance", 42.0)),
        step_tolerance=float(data.get("step_tolerance", 22.0)),
        min_alpha=int(data.get("min_alpha", 2)),
        trim=bool(data.get("trim", True)),
        canvas=tuple(canvas_data) if canvas_data is not None else None,
    )


def normalize_canvas(image: Image.Image, canvas: tuple[int, int] | None) -> Image.Image:
    if canvas is None:
        return image
    width, height = canvas
    if image.width > width or image.height > height:
        raise ValueError(
            f"Asset {image.size} cannot fit requested transparent canvas {canvas}"
        )
    result = Image.new("RGBA", canvas, (0, 0, 0, 0))
    result.alpha_composite(image, ((width - image.width) // 2, (height - image.height) // 2))
    return result


def write_markdown_report(report: dict[str, Any], output: Path) -> None:
    lines = [
        "# Game UI Asset Extraction Report",
        "",
        f"Extracted assets: **{len(report['assets'])}**",
        "",
        "All exported files are 32-bit RGBA PNGs. RGB pixels come directly from the supplied source sheets; the tool only crops and builds alpha masks.",
        "",
        "## Extracted assets",
        "",
        "| Asset | Size | Alpha | Duplicate | Output |",
        "|---|---:|---|---|---|",
    ]
    for asset in report["assets"]:
        duplicate = ", ".join(asset["exact_existing_matches"]) or "None"
        lines.append(
            f"| {asset['name']} | {asset['width']}×{asset['height']} | "
            f"{asset['alpha_min']}–{asset['alpha_max']} | {duplicate} | {asset['path']} |"
        )
    lines.extend(["", "## Manual review / source limitations", ""])
    for item in report["manual_review"]:
        lines.append(f"- **{item['item']}** — {item['reason']} ({item['source']})")
    lines.extend([
        "",
        "## QA outputs",
        "",
        "The contact sheets render every asset on checkerboard, white, gray, black, and blue backgrounds.",
        "",
    ])
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text("\n".join(lines), encoding="utf-8")


def make_checkerboard(size: tuple[int, int], cell: int = 12) -> Image.Image:
    width, height = size
    board = Image.new("RGBA", size, (218, 218, 218, 255))
    draw = ImageDraw.Draw(board)
    for y in range(0, height, cell):
        for x in range(0, width, cell):
            if ((x // cell) + (y // cell)) % 2 == 0:
                draw.rectangle((x, y, x + cell - 1, y + cell - 1), fill=(245, 245, 245, 255))
    return board


def create_contact_sheet(
    assets: list[tuple[str, Image.Image]],
    output: Path,
    background: tuple[int, int, int, int] | None,
) -> None:
    cell_width = 320
    cell_height = 230
    columns = 4
    rows = (len(assets) + columns - 1) // columns
    size = (columns * cell_width, rows * cell_height)
    sheet = make_checkerboard(size) if background is None else Image.new("RGBA", size, background)
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.load_default()
    for index, (name, image) in enumerate(assets):
        column = index % columns
        row = index // columns
        x = column * cell_width
        y = row * cell_height
        preview = image.copy()
        preview.thumbnail((cell_width - 28, cell_height - 48), Image.Resampling.LANCZOS)
        px = x + (cell_width - preview.width) // 2
        py = y + 8 + (cell_height - 48 - preview.height) // 2
        sheet.alpha_composite(preview, (px, py))
        draw.text((x + 8, y + cell_height - 30), name, fill=(255, 255, 255, 255), font=font, stroke_width=2, stroke_fill=(0, 0, 0, 255))
    output.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGBA").save(output)


def main() -> None:
    args = parse_args()
    manifest = load_manifest(args.manifest)
    source_report: list[dict[str, Any]] = []
    for sheet in manifest["sheets"]:
        source = Path(sheet["source"])
        image = Image.open(source)
        source_report.append({
            "source": source.as_posix(),
            "size": [image.width, image.height],
            **alpha_summary(image),
        })
    if args.analyze_only:
        print(json.dumps(source_report, indent=2, ensure_ascii=False))
        return

    args.output.mkdir(parents=True, exist_ok=True)
    existing = index_existing(args.existing_root, args.output)
    extracted: list[tuple[str, Image.Image]] = []
    asset_report: list[dict[str, Any]] = []
    for sheet in manifest["sheets"]:
        source = Path(sheet["source"])
        image = Image.open(source).convert("RGBA")
        for asset_data in sheet["assets"]:
            spec = parse_spec(asset_data)
            crop = image.crop(spec.rect)
            masked = apply_mask(crop, spec)
            asset = trim_with_padding(masked, spec.padding) if spec.trim else masked
            asset = normalize_canvas(asset, spec.canvas)
            output = args.output / f"{spec.name}.png"
            asset.save(output, format="PNG", optimize=False)
            alpha = asset.getchannel("A")
            alpha_extrema = alpha.getextrema()
            alpha_array = np.array(alpha)
            edge_nontransparent = int(
                np.count_nonzero(alpha_array[0, :])
                + np.count_nonzero(alpha_array[-1, :])
                + np.count_nonzero(alpha_array[1:-1, 0])
                + np.count_nonzero(alpha_array[1:-1, -1])
            )
            digest = raw_rgba_hash(asset)
            duplicates = existing.get(digest, [])
            extracted.append((spec.name, asset))
            asset_report.append({
                "name": spec.name,
                "path": output.as_posix(),
                "width": asset.width,
                "height": asset.height,
                "mode": asset.mode,
                "alpha_min": alpha_extrema[0],
                "alpha_max": alpha_extrema[1],
                "transparent_pixels": alpha.histogram()[0],
                "edge_nontransparent_pixels": edge_nontransparent,
                "mask": spec.mask,
                "source_rect": list(spec.rect),
                "exact_existing_matches": duplicates,
            })

    args.contact_dir.mkdir(parents=True, exist_ok=True)
    create_contact_sheet(extracted, args.contact_dir / "UI_Assets_Checker.png", None)
    create_contact_sheet(extracted, args.contact_dir / "UI_Assets_White.png", (255, 255, 255, 255))
    create_contact_sheet(extracted, args.contact_dir / "UI_Assets_Gray.png", (112, 112, 112, 255))
    create_contact_sheet(extracted, args.contact_dir / "UI_Assets_Black.png", (0, 0, 0, 255))
    create_contact_sheet(extracted, args.contact_dir / "UI_Assets_Blue.png", (18, 75, 170, 255))

    args.report.parent.mkdir(parents=True, exist_ok=True)
    report = {"sources": source_report, "assets": asset_report, "manual_review": manifest.get("manual_review", [])}
    args.report.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    if args.markdown_report is not None:
        write_markdown_report(report, args.markdown_report)
    print(f"Extracted {len(asset_report)} assets to {args.output}")


if __name__ == "__main__":
    main()
