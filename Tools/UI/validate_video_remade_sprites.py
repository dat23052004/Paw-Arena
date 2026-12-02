"""Validate the independently remade lobby control and currency sprites."""

from __future__ import annotations

import argparse
from pathlib import Path

from apply_lobby_remake import MAPPINGS, deterministic_guid
from apply_video_remade_sprites import TARGETS


BROKEN_GUIDS = {
    "ac93762602bd06e05d13ed4a85091f5e",  # sheet-derived mouse
    "0c0f0b0e625f98f6812f78f6b5fdaa86",  # sheet-derived Shift
    "e8f4d7ff3dbba7b3519805a75748b3f7",  # sheet-derived Space
    "a8386036c34c9831197b58f03d2c14cb",  # pointed currency bar
    "de03b35d7413d307621048169bf6a730",  # composite plus background
}


def validate(prefab: Path, sprite_root: Path) -> None:
    prefab_text = prefab.read_text(encoding="utf-8")
    unique_assets = {MAPPINGS[name][0] for name in TARGETS}

    for relative in sorted(unique_assets):
        asset = sprite_root / relative
        meta = asset.with_suffix(asset.suffix + ".meta")
        assert asset.exists(), f"Missing remade asset: {asset}"
        assert meta.exists(), f"Missing remade meta: {meta}"

        meta_text = meta.read_text(encoding="utf-8")
        guid = deterministic_guid(relative)
        assert f"guid: {guid}" in meta_text, f"Unexpected GUID: {meta}"
        assert "  textureType: 8" in meta_text, f"Not imported as Sprite: {meta}"
        assert "  spriteMode: 1" in meta_text, f"Not Single sprite: {meta}"
        assert "  alphaIsTransparency: 1" in meta_text, f"Alpha transparency disabled: {meta}"
        if relative == "Currency/Remade/Bar_BG.png":
            assert "  spriteBorder: {x: 32, y: 20, z: 32, w: 20}" in meta_text, "Currency bar 9-slice is not square-cornered"
        assert f"guid: {guid}" in prefab_text, f"Prefab does not use: {relative}"

    for guid in BROKEN_GUIDS:
        assert f"guid: {guid}" not in prefab_text, f"Prefab still references broken sprite GUID: {guid}"

    assert "m_Name: Control_PunchKeyText" in prefab_text and "m_text: LMB" in prefab_text
    assert "m_Name: Control_GrabKeyText" in prefab_text and "m_text: RMB" in prefab_text
    assert "m_Name: Control_LiftKeyText" in prefab_text and "m_text: Shift" in prefab_text
    assert "m_Name: Control_JumpKeyText" in prefab_text and "m_text: Space" in prefab_text

    print(f"VIDEO_REMADE_SPRITES_OK assets={len(unique_assets)} targets={len(TARGETS)}")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    validate(Path(args.prefab), Path(args.sprite_root))
