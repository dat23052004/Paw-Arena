"""Validate that PawArenaCanvas references every intended lobby remake sprite."""

from __future__ import annotations

import argparse
from pathlib import Path

from apply_lobby_remake import IMAGE_SCRIPT_GUID, MAPPINGS, TRANSPARENT_IMAGES, deterministic_guid, hierarchy
from audit_unity_prefab import parse


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    args = parser.parse_args()

    prefab = Path(args.prefab)
    sprite_root = Path(args.sprite_root)
    docs = parse(prefab.read_text(encoding="utf-8"))
    game_objects, paths = hierarchy(docs)
    failures: list[str] = []
    verified = 0

    for game_object, (name, components) in game_objects.items():
        if "/HUDRoot/" not in paths[game_object] or name not in MAPPINGS:
            continue
        image_doc = next(
            (docs[component] for component in components
             if component in docs and docs[component].class_id == 114 and IMAGE_SCRIPT_GUID in docs[component].body),
            None,
        )
        if image_doc is None:
            failures.append(f"Missing Image component: {paths[game_object]}")
            continue
        relative, _, _, _ = MAPPINGS[name]
        guid = deterministic_guid(relative)
        if guid not in image_doc.body:
            failures.append(f"Wrong sprite GUID: {paths[game_object]}")
            continue
        meta_path = (sprite_root / relative).with_suffix(Path(relative).suffix + ".meta")
        if not meta_path.exists() or f"guid: {guid}" not in meta_path.read_text(encoding="utf-8"):
            failures.append(f"Missing or mismatched meta: {meta_path}")
            continue
        verified += 1

    if verified != len(MAPPINGS):
        failures.append(f"Expected {len(MAPPINGS)} mapped Images, verified {verified}")

    for game_object, (name, components) in game_objects.items():
        if "/HUDRoot/" not in paths[game_object] or name not in TRANSPARENT_IMAGES:
            continue
        image_doc = next(
            (docs[component] for component in components
             if component in docs and docs[component].class_id == 114 and IMAGE_SCRIPT_GUID in docs[component].body),
            None,
        )
        if image_doc is None or "m_Color: {r: 1, g: 1, b: 1, a: 0}" not in image_doc.body:
            failures.append(f"Image was not made transparent: {paths[game_object]}")

    if failures:
        print("INTEGRATION_VALIDATION_FAILED")
        for failure in failures:
            print(f"- {failure}")
        raise SystemExit(1)

    print(f"INTEGRATION_VALIDATION_OK MAPPED_IMAGES={verified} TRANSPARENT_CONTAINERS={len(TRANSPARENT_IMAGES)}")


if __name__ == "__main__":
    main()
