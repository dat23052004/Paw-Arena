"""Author the Daily Quest, Event/Pass and Currency lobby HUD groups.

The operation is deterministic and intentionally leaves HUD_NavigationPanel untouched.
"""

from __future__ import annotations

import argparse
import hashlib
import re
from pathlib import Path

from audit_unity_prefab import Doc, field, parse, reference


IMAGE_GUID = "fe87c0e1cc204ed48ad3b37840f39efc"
BUTTON_GUID = "4e29b1a8efbd4b44bb3f3716e73f07ff"
VERTICAL_LAYOUT_GUID = "59f8146938fff824cb5fd77236b75775"
LAYOUT_ELEMENT_GUID = "306cc8c2b49d7114eaa3623786fc2126"
MARKER = "m_Name: QuestList"


def stable_id(key: str) -> int:
    value = int(hashlib.sha256(f"paw-arena-secondary-hud:{key}".encode()).hexdigest()[:15], 16)
    return value or 1


def replace_doc(text: str, doc: Doc, body: str) -> str:
    return text[: doc.start] + f"--- !u!{doc.class_id} &{doc.file_id}" + body + text[doc.end :]


def set_line(body: str, name: str, value: str) -> str:
    updated, count = re.subn(rf"^  {re.escape(name)}: .+$", f"  {name}: {value}", body, count=1, flags=re.MULTILINE)
    if count != 1:
        raise RuntimeError(f"Missing field {name}")
    return updated


def set_children(body: str, children: list[int]) -> str:
    rendered = "  m_Children:" + ("\n" + "\n".join(f"  - {{fileID: {item}}}" for item in children) if children else " []")
    return re.sub(r"^  m_Children:(?: \[\]|\n(?:  - \{fileID: -?\d+\}\n?)*)", rendered + "\n", body, count=1, flags=re.MULTILINE)


def children(body: str) -> list[int]:
    match = re.search(r"^  m_Children:(?: \[\]|\n(?P<items>(?:  - \{fileID: -?\d+\}\n?)*))", body, re.MULTILINE)
    return [int(item) for item in re.findall(r"fileID: (-?\d+)", match.group("items") or "")] if match else []


def add_component(body: str, component: int) -> str:
    return body.replace("  m_Layer:", f"  - component: {{fileID: {component}}}\n  m_Layer:", 1)


def guid_from_meta(path: Path) -> str:
    match = re.search(r"^guid: ([0-9a-f]+)$", path.read_text(encoding="utf-8"), re.MULTILINE)
    if not match:
        raise RuntimeError(f"Missing guid in {path}")
    return match.group(1)


def rect_object(name: str, parent: int, position: tuple[float, float], size: tuple[float, float], children_ids: list[int], extra_components: list[int] | None = None) -> tuple[str, int, int]:
    go = stable_id(f"{name}:go")
    rect = stable_id(f"{name}:rect")
    component_lines = "".join(f"  - component: {{fileID: {item}}}\n" for item in extra_components or [])
    child_lines = "\n" + "\n".join(f"  - {{fileID: {item}}}" for item in children_ids) if children_ids else " []"
    x, y = position
    width, height = size
    block = f"""--- !u!1 &{go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {rect}}}
{component_lines}  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!224 &{rect}
RectTransform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:{child_lines}
  m_Father: {{fileID: {parent}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {{x: 0.5, y: 0.5}}
  m_AnchorMax: {{x: 0.5, y: 0.5}}
  m_AnchoredPosition: {{x: {x}, y: {y}}}
  m_SizeDelta: {{x: {width}, y: {height}}}
  m_Pivot: {{x: 0.5, y: 0.5}}
"""
    return block, go, rect


def image_object(name: str, parent: int, sprite_guid: str, position: tuple[float, float], size: tuple[float, float], preserve: int = 1) -> tuple[str, int]:
    renderer = stable_id(f"{name}:renderer")
    image = stable_id(f"{name}:image")
    block, _, rect = rect_object(name, parent, position, size, [], [renderer, image])
    block += f"""--- !u!222 &{renderer}
CanvasRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {stable_id(f'{name}:go')}}}
  m_CullTransparentMesh: 1
--- !u!114 &{image}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {stable_id(f'{name}:go')}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {IMAGE_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image
  m_Material: {{fileID: 0}}
  m_Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_RaycastTarget: 0
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {{fileID: 21300000, guid: {sprite_guid}, type: 3}}
  m_Type: 0
  m_PreserveAspect: {preserve}
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
"""
    return block, rect


def clone_text(docs: dict[int, Doc], source_go: int, name: str, parent: int, position: tuple[float, float], size: tuple[float, float], value: str, alignment: int, font_size: int = 18) -> tuple[str, int]:
    source_components = [int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", docs[source_go].body)]
    selected = [source_go] + source_components
    mapping = {item: stable_id(f"{name}:{item}") for item in selected}
    chunks: list[str] = []
    rect_id = 0
    for item in selected:
        doc = docs[item]
        body = doc.body
        for old, new in mapping.items():
            body = body.replace(f"{{fileID: {old}}}", f"{{fileID: {new}}}")
        if doc.class_id == 1:
            body = set_line(body, "m_Name", name)
        elif doc.class_id == 224:
            rect_id = mapping[item]
            body = set_line(body, "m_Father", f"{{fileID: {parent}}}")
            body = set_line(body, "m_AnchorMin", "{x: 0.5, y: 0.5}")
            body = set_line(body, "m_AnchorMax", "{x: 0.5, y: 0.5}")
            body = set_line(body, "m_AnchoredPosition", f"{{x: {position[0]}, y: {position[1]}}}")
            body = set_line(body, "m_SizeDelta", f"{{x: {size[0]}, y: {size[1]}}}")
        elif "TextMeshProUGUI" in body:
            body = set_line(body, "m_text", value)
            body = set_line(body, "m_fontSize", str(font_size))
            body = set_line(body, "m_fontSizeBase", str(font_size))
            body = set_line(body, "m_fontSizeMax", str(font_size))
            body = set_line(body, "m_HorizontalAlignment", str(alignment))
        chunks.append(f"--- !u!{doc.class_id} &{mapping[item]}" + body)
    return "".join(chunks), rect_id


def vertical_layout_components(game_object: int) -> tuple[str, int]:
    component = stable_id("QuestList:VerticalLayoutGroup")
    block = f"""--- !u!114 &{component}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {VERTICAL_LAYOUT_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.VerticalLayoutGroup
  m_Padding:
    m_Left: 0
    m_Right: 0
    m_Top: 0
    m_Bottom: 0
  m_ChildAlignment: 1
  m_Spacing: 5
  m_ChildForceExpandWidth: 1
  m_ChildForceExpandHeight: 0
  m_ChildControlWidth: 1
  m_ChildControlHeight: 1
  m_ChildScaleWidth: 0
  m_ChildScaleHeight: 0
  m_ReverseArrangement: 0
"""
    return block, component


def layout_element(game_object: int, key: str, height: float) -> tuple[str, int]:
    component = stable_id(f"{key}:LayoutElement")
    block = f"""--- !u!114 &{component}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {LAYOUT_ELEMENT_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.LayoutElement
  m_IgnoreLayout: 0
  m_MinWidth: -1
  m_MinHeight: {height}
  m_PreferredWidth: -1
  m_PreferredHeight: {height}
  m_FlexibleWidth: -1
  m_FlexibleHeight: 0
  m_LayoutPriority: 1
"""
    return block, component


def button_object(name: str, parent: int, sprite_guid: str, position: tuple[float, float], size: tuple[float, float]) -> tuple[str, int, int]:
    renderer = stable_id(f"{name}:renderer")
    image = stable_id(f"{name}:image")
    button = stable_id(f"{name}:button")
    block, go, rect = rect_object(name, parent, position, size, [], [renderer, image, button])
    block += f"""--- !u!222 &{renderer}
CanvasRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_CullTransparentMesh: 1
--- !u!114 &{image}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {IMAGE_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image
  m_Material: {{fileID: 0}}
  m_Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_RaycastTarget: 1
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {{fileID: 21300000, guid: {sprite_guid}, type: 3}}
  m_Type: 0
  m_PreserveAspect: 1
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
--- !u!114 &{button}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {BUTTON_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Button
  m_Navigation:
    m_Mode: 0
    m_WrapAround: 0
    m_SelectOnUp: {{fileID: 0}}
    m_SelectOnDown: {{fileID: 0}}
    m_SelectOnLeft: {{fileID: 0}}
    m_SelectOnRight: {{fileID: 0}}
  m_Transition: 1
  m_Colors:
    m_NormalColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_HighlightedColor: {{r: 1, g: 1, b: 1, a: 0.9}}
    m_PressedColor: {{r: 0.82, g: 0.82, b: 0.82, a: 1}}
    m_SelectedColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_DisabledColor: {{r: 0.78, g: 0.78, b: 0.78, a: 0.5}}
    m_ColorMultiplier: 1
    m_FadeDuration: 0.1
  m_SpriteState:
    m_HighlightedSprite: {{fileID: 0}}
    m_PressedSprite: {{fileID: 0}}
    m_SelectedSprite: {{fileID: 0}}
    m_DisabledSprite: {{fileID: 0}}
  m_AnimationTriggers:
    m_NormalTrigger: Normal
    m_HighlightedTrigger: Highlighted
    m_PressedTrigger: Pressed
    m_SelectedTrigger: Selected
    m_DisabledTrigger: Disabled
  m_Interactable: 1
  m_TargetGraphic: {{fileID: {image}}}
  m_OnClick:
    m_PersistentCalls:
      m_Calls: []
"""
    return block, rect, button


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    parser.add_argument("--clock-meta", required=True)
    args = parser.parse_args()
    prefab = Path(args.prefab)
    sprite_root = Path(args.sprite_root)
    text = prefab.read_text(encoding="utf-8")
    if MARKER in text:
        print("SECONDARY_LOBBY_PANELS_ALREADY_APPLIED")
        return

    docs = parse(text)
    appended: list[str] = []
    changes: dict[int, str] = {}

    quest_root = 2996921208952475272
    quest_root_go = 4649516494460684390
    quest_panel = 464691733096188104
    rows = [7114000266946279048, 3012212322737432721, 8805143229064952161]
    row_gos = [1116742146078070874, 7229869848692356700, 1532503552615828507]
    objective_rects = [637928315350336874, 2010845533471631961, 2384489025123904096]
    objective_gos = [2086863609217276858, 6083271045789280185, 4933858382098438679]
    timer_rect = 1167443543269983514

    list_layout_block, list_layout = vertical_layout_components(stable_id("QuestList:go"))
    list_block, _, list_rect = rect_object("QuestList", quest_root, (18, 5), (400, 142), rows, [list_layout])
    appended.extend([list_block, list_layout_block])

    root_body = docs[quest_root].body
    root_body = set_line(root_body, "m_AnchoredPosition", "{x: -235, y: -78}")
    root_body = set_line(root_body, "m_SizeDelta", "{x: 465, y: 230}")
    root_children = [item for item in children(root_body) if item not in rows]
    root_body = set_children(root_body, [root_children[0], list_rect] + root_children[1:])
    changes[quest_root] = root_body

    reward_values = ["100", "100", "150"]
    progress_values = ["0/10", "0/3", "0/3"]
    reward_icon_guid = guid_from_meta(sprite_root / "DailyQuests/RewardCoin_Icon.png.meta")
    for index, (row, row_go, objective_rect, objective_go) in enumerate(zip(rows, row_gos, objective_rects, objective_gos)):
        reward_group_name = f"QuestRewardGroup_{index}"
        reward_group_go = stable_id(f"{reward_group_name}:go")
        reward_group_rect = stable_id(f"{reward_group_name}:rect")
        reward_icon_block, reward_icon_rect = image_object(
            f"QuestRewardIcon_{index}", reward_group_rect, reward_icon_guid, (-23, 0), (24, 24))
        reward_text_block, reward_text_rect = clone_text(
            docs, objective_go, f"QuestReward_{index}", reward_group_rect, (14, 0), (48, 34), reward_values[index], 2, 17)
        reward_group_block, _, _ = rect_object(
            reward_group_name, row, (154, 0), (86, 38), [reward_icon_rect, reward_text_rect])
        progress_block, progress_rect = clone_text(
            docs, objective_go, f"QuestProgress_{index}", row, (73, 0), (58, 36), progress_values[index], 2, 16)
        layout_block, layout_id = layout_element(row_go, f"QuestRow_{index}", 44)
        appended.extend([reward_group_block, reward_icon_block, reward_text_block, progress_block, layout_block])

        row_body = set_line(docs[row].body, "m_Father", f"{{fileID: {list_rect}}}")
        row_body = set_line(row_body, "m_AnchoredPosition", "{x: 0, y: 0}")
        row_body = set_line(row_body, "m_SizeDelta", "{x: 400, y: 44}")
        row_body = set_children(row_body, [objective_rect, progress_rect, reward_group_rect])
        changes[row] = row_body
        changes[row_go] = add_component(docs[row_go].body, layout_id)

        objective_body = set_line(docs[objective_rect].body, "m_AnchoredPosition", "{x: -78, y: 0}")
        objective_body = set_line(objective_body, "m_SizeDelta", "{x: 220, y: 36}")
        changes[objective_rect] = objective_body

    clock_guid = guid_from_meta(Path(args.clock_meta))
    clock_block, clock_rect = image_object("QuestClockIcon", quest_root, clock_guid, (-92, -94), (24, 24))
    appended.append(clock_block)
    root_children = children(changes[quest_root])
    changes[quest_root] = set_children(changes[quest_root], root_children + [clock_rect])
    timer_body = set_line(docs[timer_rect].body, "m_AnchoredPosition", "{x: 40, y: 15}")
    timer_body = set_line(timer_body, "m_SizeDelta", "{x: 240, y: 30}")
    changes[timer_rect] = timer_body

    invite_guid = guid_from_meta(sprite_root / "DailyQuests/Invite_Composite.png.meta")
    invite_block, invite_rect, _ = button_object("FriendQuestInviteButton", quest_panel, invite_guid, (425, 94), (112, 52))
    appended.append(invite_block)
    changes[quest_panel] = set_children(docs[quest_panel].body, children(docs[quest_panel].body) + [invite_rect])

    event_panel = 4894904994536957589
    pass_rect = 5580927389682092655
    pass_go = 8776910118382456752
    pass_image = 839582610700571718
    pass_text_go = 1909752250228176509
    pass_button = stable_id("EventBadge:button")
    pass_guid = guid_from_meta(sprite_root / "Pass/Composite.png.meta")
    event_body = set_line(docs[event_panel].body, "m_AnchorMin", "{x: 1, y: 0}")
    event_body = set_line(event_body, "m_AnchorMax", "{x: 1, y: 0}")
    event_body = set_line(event_body, "m_AnchoredPosition", "{x: -140, y: 225}")
    event_body = set_line(event_body, "m_SizeDelta", "{x: 260, y: 430}")
    changes[event_panel] = event_body
    pass_body = set_line(docs[pass_rect].body, "m_AnchoredPosition", "{x: 0, y: 125}")
    pass_body = set_line(pass_body, "m_SizeDelta", "{x: 150, y: 150}")
    changes[pass_rect] = pass_body
    changes[pass_go] = add_component(docs[pass_go].body, pass_button)
    pass_image_body = set_line(docs[pass_image].body, "m_Sprite", f"{{fileID: 21300000, guid: {pass_guid}, type: 3}}")
    pass_image_body = set_line(pass_image_body, "m_Type", "0")
    pass_image_body = set_line(pass_image_body, "m_PreserveAspect", "1")
    changes[pass_image] = pass_image_body
    changes[pass_text_go] = set_line(docs[pass_text_go].body, "m_IsActive", "0")
    appended.append(f"""--- !u!114 &{pass_button}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {pass_go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {BUTTON_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Button
  m_Navigation:
    m_Mode: 0
    m_WrapAround: 0
    m_SelectOnUp: {{fileID: 0}}
    m_SelectOnDown: {{fileID: 0}}
    m_SelectOnLeft: {{fileID: 0}}
    m_SelectOnRight: {{fileID: 0}}
  m_Transition: 1
  m_Colors:
    m_NormalColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_HighlightedColor: {{r: 1, g: 1, b: 1, a: 0.9}}
    m_PressedColor: {{r: 0.82, g: 0.82, b: 0.82, a: 1}}
    m_SelectedColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_DisabledColor: {{r: 0.78, g: 0.78, b: 0.78, a: 0.5}}
    m_ColorMultiplier: 1
    m_FadeDuration: 0.1
  m_SpriteState:
    m_HighlightedSprite: {{fileID: 0}}
    m_PressedSprite: {{fileID: 0}}
    m_SelectedSprite: {{fileID: 0}}
    m_DisabledSprite: {{fileID: 0}}
  m_AnimationTriggers:
    m_NormalTrigger: Normal
    m_HighlightedTrigger: Highlighted
    m_PressedTrigger: Pressed
    m_SelectedTrigger: Selected
    m_DisabledTrigger: Disabled
  m_Interactable: 1
  m_TargetGraphic: {{fileID: {pass_image}}}
  m_OnClick:
    m_PersistentCalls:
      m_Calls: []
""")
    for rect, y in zip(
        [8011993838406355393, 4505929733133803725, 8792076554605710915, 2717412448061959849],
        [22, -38, -98, -158],
    ):
        body = set_line(docs[rect].body, "m_AnchoredPosition", f"{{x: 0, y: {y}}}")
        changes[rect] = set_line(body, "m_SizeDelta", "{x: 235, y: 54}")

    ui_manager = 8041137200662260016
    ui_body = docs[ui_manager].body
    navigation_marker = "  _closeButtons:"
    ui_body = ui_body.replace(
        navigation_marker,
        f"  - _button: {{fileID: {pass_button}}}\n    _screenId: 4\n    _toggleWhenActive: 1\n{navigation_marker}",
        1,
    )
    changes[ui_manager] = ui_body

    currency = 2379679944638498152
    candy = 2637863421925864793
    coin = 7618973483189147337
    currency_body = set_line(docs[currency].body, "m_AnchorMin", "{x: 0, y: 1}")
    currency_body = set_line(currency_body, "m_AnchorMax", "{x: 0, y: 1}")
    currency_body = set_line(currency_body, "m_AnchoredPosition", "{x: 150, y: -105}")
    changes[currency] = set_line(currency_body, "m_SizeDelta", "{x: 232, y: 112}")
    for rect, y in ((candy, 28), (coin, -28)):
        body = set_line(docs[rect].body, "m_AnchoredPosition", f"{{x: 0, y: {y}}}")
        changes[rect] = set_line(body, "m_SizeDelta", "{x: 224, y: 48}")
    for rect in (5988643609155138229, 6062398055714401135):
        body = set_line(docs[rect].body, "m_AnchoredPosition", "{x: -88, y: 0}")
        changes[rect] = set_line(body, "m_SizeDelta", "{x: 42, y: 42}")
    for rect in (3318383790388010086, 7200002210375155231):
        body = set_line(docs[rect].body, "m_AnchoredPosition", "{x: -10, y: 0}")
        changes[rect] = set_line(body, "m_SizeDelta", "{x: 112, y: 38}")
    for rect in (5530892591974348521, 8055756091740723396):
        body = set_line(docs[rect].body, "m_AnchoredPosition", "{x: 88, y: 0}")
        changes[rect] = set_line(body, "m_SizeDelta", "{x: 40, y: 40}")

    for file_id in sorted(changes, key=lambda item: docs[item].start, reverse=True):
        text = replace_doc(text, docs[file_id], changes[file_id])
    text = text.rstrip() + "\n" + "".join(appended)
    prefab.write_text(text, encoding="utf-8", newline="\n")
    print("SECONDARY_LOBBY_PANELS_APPLIED quests=3 pass=button controls=4 currency=2")


if __name__ == "__main__":
    main()
