"""Apply only the video-remade control and currency sprites to PawArenaCanvas."""

from __future__ import annotations

import argparse
from pathlib import Path

from apply_lobby_remake import (
    IMAGE_SCRIPT_GUID,
    MAPPINGS,
    deterministic_guid,
    hierarchy,
    parse,
    replace_image,
    texture_meta,
)


TARGETS = {
    "Control_PunchKey",
    "Control_GrabKey",
    "Control_LiftKey",
    "Control_JumpKey",
    "HUD_CandyBG",
    "HUD_CandyIcon",
    "HUD_CoinBG",
    "HUD_CoinIcon",
    "HUD_AddCandy",
    "HUD_AddCoins",
}


def apply(prefab: Path, sprite_root: Path) -> None:
    text = prefab.read_text(encoding="utf-8")
    docs = parse(text)
    game_objects, paths = hierarchy(docs)
    found = {}

    for game_object, (name, components) in game_objects.items():
        if name not in TARGETS or "/HUDRoot/" not in paths[game_object]:
            continue
        for component in components:
            doc = docs.get(component)
            if doc is not None and doc.class_id == 114 and IMAGE_SCRIPT_GUID in doc.body:
                found[name] = doc
                break

    missing = sorted(TARGETS - set(found))
    if missing:
        raise RuntimeError(f"Video-remade Image targets not found: {', '.join(missing)}")

    replacements = []
    for name, doc in found.items():
        relative, image_type, preserve_aspect, border = MAPPINGS[name]
        asset_path = sprite_root / relative
        if not asset_path.exists():
            raise FileNotFoundError(asset_path)

        guid = deterministic_guid(relative)
        max_size = 1024 if max(asset_path.stat().st_size, 0) > 500_000 else 512
        asset_path.with_suffix(asset_path.suffix + ".meta").write_text(
            texture_meta(guid, border, max_size), encoding="utf-8", newline="\n"
        )
        body = replace_image(doc, guid, image_type, preserve_aspect)
        header_end = text.find("\n", doc.start) + 1
        replacements.append((header_end, doc.end, body.lstrip("\n")))

    for start, end, body in sorted(replacements, reverse=True):
        text = text[:start] + body + text[end:]

    prefab.write_text(text, encoding="utf-8", newline="\n")
    print(f"UPDATED_PREFAB={prefab}")
    print(f"UPDATED_VIDEO_REMADE_IMAGES={len(found)}")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    apply(Path(args.prefab), Path(args.sprite_root))
