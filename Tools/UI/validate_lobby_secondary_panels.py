"""Validate the authored Daily Quest, Event/Pass and Currency HUD groups."""

from __future__ import annotations

import argparse
import re
from pathlib import Path

from audit_unity_prefab import field, parse, reference


def children(body: str) -> list[int]:
    match = re.search(r"^  m_Children:(?: \[\]|\n(?P<items>(?:  - \{fileID: -?\d+\}\n?)*))", body, re.MULTILINE)
    return [int(item) for item in re.findall(r"fileID: (-?\d+)", match.group("items") or "")] if match else []


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    args = parser.parse_args()
    text = Path(args.prefab).read_text(encoding="utf-8")
    docs = parse(text)

    headers = [int(item) for item in re.findall(r"^--- !u!\d+ &(-?\d+)$", text, re.MULTILINE)]
    assert len(headers) == len(set(headers)), "Duplicate Unity fileID found"

    game_objects: dict[int, tuple[str, list[int]]] = {}
    transform_by_go: dict[int, int] = {}
    for doc in docs.values():
        if doc.class_id == 1:
            game_objects[doc.file_id] = (
                field(doc.body, "m_Name") or "",
                [int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", doc.body)],
            )
        elif doc.class_id == 224:
            game_object = reference(doc.body, "m_GameObject")
            if game_object is not None:
                transform_by_go[game_object] = doc.file_id

    by_name: dict[str, list[int]] = {}
    for game_object, (name, _) in game_objects.items():
        by_name.setdefault(name, []).append(game_object)

    def one(name: str) -> int:
        matches = by_name.get(name, [])
        assert len(matches) == 1, f"Expected one {name}, found {len(matches)}"
        return matches[0]

    def transform(name: str) -> int:
        return transform_by_go[one(name)]

    def component_bodies(name: str) -> list[str]:
        return [docs[item].body for item in game_objects[one(name)][1] if item in docs]

    quest_list = transform("QuestList")
    quest_rows = children(docs[quest_list].body)
    assert len(quest_rows) == 3, "QuestList must display at most three authored rows"
    assert any("VerticalLayoutGroup" in body and "m_Spacing: 5" in body for body in component_bodies("QuestList"))

    for index, row in enumerate(quest_rows):
        assert game_objects[reference(docs[row].body, "m_GameObject")][0] == f"QuestRow_{index}"
        row_child_names = [game_objects[reference(docs[item].body, "m_GameObject")][0] for item in children(docs[row].body)]
        assert row_child_names == [f"QuestText_{index}", f"QuestProgress_{index}", f"QuestRewardGroup_{index}"]
        reward_children = children(docs[transform(f"QuestRewardGroup_{index}")].body)
        reward_names = [game_objects[reference(docs[item].body, "m_GameObject")][0] for item in reward_children]
        assert reward_names == [f"QuestRewardIcon_{index}", f"QuestReward_{index}"]
        assert any("LayoutElement" in body and "m_PreferredHeight: 44" in body for body in component_bodies(f"QuestRow_{index}"))

    assert reference(docs[transform("QuestClockIcon")].body, "m_Father") == transform("HUD_Quests")
    assert any("UnityEngine.UI.Button" in body for body in component_bodies("FriendQuestInviteButton"))

    pass_button_components = component_bodies("EventBadge")
    assert any("UnityEngine.UI.Button" in body for body in pass_button_components)
    assert any("UnityEngine.UI.Image" in body and "m_PreserveAspect: 1" in body for body in pass_button_components)
    pass_button_id = next(
        item for item in game_objects[one("EventBadge")][1]
        if item in docs and "UnityEngine.UI.Button" in docs[item].body
    )
    assert re.search(
        rf"  - _button: \{{fileID: {pass_button_id}\}}\n    _screenId: 4\n    _toggleWhenActive: 1",
        text,
    ), "Pass button is not routed to Event screen"

    event_panel = transform("HUD_EventPanel")
    assert field(docs[event_panel].body, "m_AnchorMin") == "{x: 1, y: 0}"
    for name, y in (("Control_Punch", 22), ("Control_Grab", -38), ("Control_Lift", -98), ("Control_Jump", -158)):
        control = transform(name)
        assert field(docs[control].body, "m_AnchoredPosition") == f"{{x: 0, y: {y}}}"

    currency = transform("HUD_CurrencyPanel")
    assert field(docs[currency].body, "m_AnchorMin") == "{x: 0, y: 1}"
    assert field(docs[currency].body, "m_AnchorMax") == "{x: 0, y: 1}"
    currency_children = [game_objects[reference(docs[item].body, "m_GameObject")][0] for item in children(docs[currency].body)]
    assert currency_children == ["HUD_CandyBG", "HUD_CoinBG"]
    assert field(docs[currency].body, "m_SizeDelta") == "{x: 232, y: 112}"
    for name, position in (("HUD_CandyBG", "{x: 0, y: 28}"), ("HUD_CoinBG", "{x: 0, y: -28}")):
        row = transform(name)
        assert field(docs[row].body, "m_AnchoredPosition") == position
        assert field(docs[row].body, "m_SizeDelta") == "{x: 224, y: 48}"
    for name in ("HUD_AddCandy", "HUD_AddCoins"):
        button = transform(name)
        assert field(docs[button].body, "m_AnchoredPosition") == "{x: 88, y: 0}"
        assert field(docs[button].body, "m_SizeDelta") == "{x: 40, y: 40}"
    expected_currency_colors = {
        "HUD_CandyText": ("{r: 1, g: 0.67058825, b: 0.40784314, a: 1}", "    rgba: 4285049855"),
        "HUD_CoinText": ("{r: 1, g: 0.827451, b: 0.25882354, a: 1}", "    rgba: 4282569727"),
    }
    for name, (color, color32) in expected_currency_colors.items():
        game_object = next(item for item, (object_name, _) in game_objects.items() if object_name == name)
        tmp = next(
            docs[item]
            for item in game_objects[game_object][1]
            if item in docs and docs[item].class_id == 114 and "f4688fdb7df04437aeb418b961361dc5" in docs[item].body
        )
        assert field(tmp.body, "m_fontColor") == color
        assert color32 in tmp.body

    print("SECONDARY_LOBBY_VALIDATION_OK quests=vertical-3 fields=objective-progress-reward pass=routed controls=4 currency=compact-bright-bg")


if __name__ == "__main__":
    main()
