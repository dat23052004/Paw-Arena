"""Validate the lobby's six-item navigation grid and separated HUD groups."""

from __future__ import annotations

import argparse
import re
from pathlib import Path

from apply_lobby_remake import deterministic_guid
from audit_unity_prefab import field, parse, reference


def children(body: str) -> list[int]:
    match = re.search(r"^  m_Children:(?: \[\]|\n(?P<items>(?:  - \{fileID: -?\d+\}\n?)*))", body, re.MULTILINE)
    return [int(item) for item in re.findall(r"fileID: (-?\d+)", match.group("items") or "")] if match else []


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    args = parser.parse_args()
    text = Path(args.prefab).read_text(encoding="utf-8")
    docs = parse(text)

    headers = [int(item) for item in re.findall(r"^--- !u!\d+ &(-?\d+)$", text, re.MULTILINE)]
    assert len(headers) == len(set(headers)), "Duplicate Unity fileID found"

    game_objects: dict[int, tuple[str, list[int]]] = {}
    transform_by_game_object: dict[int, int] = {}
    for doc in docs.values():
        if doc.class_id == 1:
            game_objects[doc.file_id] = (
                field(doc.body, "m_Name") or "",
                [int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", doc.body)],
            )
        elif doc.class_id == 224:
            game_object = reference(doc.body, "m_GameObject")
            if game_object is not None:
                transform_by_game_object[game_object] = doc.file_id

    by_name = {name: game_object for game_object, (name, _) in game_objects.items()}
    required = ["Nav_Shop", "Nav_Inventory", "Nav_Emotes", "Nav_Event", "Nav_Ranked", "Nav_Trading"]
    left_nav = transform_by_game_object[by_name["HUD_LeftNav"]]
    visible_children = children(docs[left_nav].body)
    expected_children = [transform_by_game_object[by_name[name]] for name in required]
    assert visible_children == expected_children, f"Unexpected grid order: {visible_children}"
    component_bodies = [docs[item].body for item in game_objects[by_name["HUD_LeftNav"]][1] if item in docs]
    assert any("GridLayoutGroup" in body and "m_ConstraintCount: 2" in body for body in component_bodies)

    afk = transform_by_game_object[by_name["HUD_AFK"]]
    assert reference(docs[afk].body, "m_Father") != left_nav, "AFK must not be a grid child"
    afk_children = children(docs[afk].body)
    assert [game_objects[reference(docs[item].body, "m_GameObject")][0] for item in afk_children] == ["HUD_AfkLabel", "HUD_AfkToggle"]

    transform_to_game_object = {transform: game_object for game_object, transform in transform_by_game_object.items()}
    variants = {
        "Nav_Shop": "Menu/Remade/ColorVariants/Yellow.png",
        "Nav_Inventory": "Menu/Remade/ColorVariants/Purple.png",
        "Nav_Emotes": "Menu/Remade/ColorVariants/Pink.png",
        "Nav_Event": "Menu/Remade/ColorVariants/Orange.png",
        "Nav_Ranked": "Menu/Remade/ColorVariants/Blue.png",
        "Nav_Trading": "Menu/Remade/ColorVariants/Cyan.png",
    }
    alert_guid = deterministic_guid("Badges/Remade/Alert.png")
    count_guid = deterministic_guid("Badges/Remade/Count_BG.png")
    image_guid = "fe87c0e1cc204ed48ad3b37840f39efc"
    tmp_guid = "f4688fdb7df04437aeb418b961361dc5"

    for nav_name, relative in variants.items():
        nav_go = by_name[nav_name]
        nav_transform = transform_by_game_object[nav_go]
        direct_children = children(docs[nav_transform].body)
        badge_transforms = {}
        for child in direct_children:
            child_go = transform_to_game_object[child]
            child_name = game_objects[child_go][0]
            if child_name in {"Badge_Alert", "Badge_Count"}:
                assert child_name not in badge_transforms, f"Duplicate {child_name} under {nav_name}"
                badge_transforms[child_name] = child
        assert set(badge_transforms) == {"Badge_Alert", "Badge_Count"}, f"Incomplete badges under {nav_name}"

        nav_images = [docs[item].body for item in game_objects[nav_go][1] if item in docs and docs[item].class_id == 114 and image_guid in docs[item].body]
        assert any(f"guid: {deterministic_guid(relative)}" in body for body in nav_images), f"Wrong background for {nav_name}"

        alert_go = transform_to_game_object[badge_transforms["Badge_Alert"]]
        alert_images = [docs[item].body for item in game_objects[alert_go][1] if item in docs and docs[item].class_id == 114 and image_guid in docs[item].body]
        assert len(alert_images) == 1 and f"guid: {alert_guid}" in alert_images[0]

        count_transform = badge_transforms["Badge_Count"]
        count_go = transform_to_game_object[count_transform]
        count_images = [docs[item].body for item in game_objects[count_go][1] if item in docs and docs[item].class_id == 114 and image_guid in docs[item].body]
        assert len(count_images) == 1 and f"guid: {count_guid}" in count_images[0]
        count_children = children(docs[count_transform].body)
        assert len(count_children) == 1, f"Count text missing under {nav_name}"
        count_text_go = transform_to_game_object[count_children[0]]
        assert game_objects[count_text_go][0] == "Badge_CountText"
        tmp_bodies = [docs[item].body for item in game_objects[count_text_go][1] if item in docs and docs[item].class_id == 114 and tmp_guid in docs[item].body]
        assert len(tmp_bodies) == 1 and field(tmp_bodies[0], "m_text") == "0"

        expected_alert = "1" if nav_name == "Nav_Shop" else "0"
        expected_count = "1" if nav_name == "Nav_Event" else "0"
        assert field(docs[alert_go].body, "m_IsActive") == expected_alert
        assert field(docs[count_go].body, "m_IsActive") == expected_count

    for relative in (*variants.values(), "Badges/Remade/Alert.png", "Badges/Remade/Count_BG.png", "Menu/Ranked/Icon.png", "Menu/Trading/Icon.png"):
        meta = Path(args.sprite_root, relative + ".meta").read_text(encoding="utf-8")
        assert f"guid: {deterministic_guid(relative)}" in meta
        assert "spriteMode: 1" in meta and "textureType: 8" in meta and "alphaIsTransparency: 1" in meta

    assert "m_Name: Nav_HorsemanLabel" in text and "m_text: Horseman" in text
    assert "m_text: Ranked" in text and "m_text: Trading" in text
    print("LEFT_NAV_VALIDATION_OK visible=6 grid=2x3 badges=12 countText=6 variants=6 afk=separate")


if __name__ == "__main__":
    main()
