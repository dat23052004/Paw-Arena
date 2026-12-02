"""Build the six-item lobby navigation grid directly in PawArenaCanvas.prefab.

The script is intentionally deterministic and idempotent. It keeps the existing
Shop/Inventory/Emote/Event button objects, creates visual-only Ranked/Trading
buttons from the Shop presentation, separates AFK from the grid, and adds
independent badge Image objects.
"""

from __future__ import annotations

import argparse
import hashlib
import re
from pathlib import Path

from apply_lobby_remake import deterministic_guid, texture_meta
from audit_unity_prefab import Doc, field, parse, reference


GRID_SCRIPT_GUID = "8a8695521f0d02e499659fee002a26c2"
IMAGE_SCRIPT_GUID = "fe87c0e1cc204ed48ad3b37840f39efc"


def stable_id(key: str) -> int:
    value = int(hashlib.sha256(f"paw-arena-left-nav:{key}".encode()).hexdigest()[:15], 16)
    return value or 1


def replace_doc(text: str, doc: Doc, body: str) -> str:
    header = f"--- !u!{doc.class_id} &{doc.file_id}"
    return text[: doc.start] + header + body + text[doc.end :]


def add_component_to_game_object(body: str, component_id: int) -> str:
    marker = "  m_Layer:"
    return body.replace(marker, f"  - component: {{fileID: {component_id}}}\n{marker}", 1)


def set_transform_children(body: str, children: list[int]) -> str:
    rendered = "  m_Children:" + ("\n" + "\n".join(f"  - {{fileID: {item}}}" for item in children) if children else " []")
    return re.sub(r"^  m_Children:(?: \[\]|\n(?:  - \{fileID: -?\d+\}\n?)*)", rendered + "\n", body, count=1, flags=re.MULTILINE)


def set_father(body: str, father: int) -> str:
    return re.sub(r"^  m_Father: \{fileID: -?\d+\}$", f"  m_Father: {{fileID: {father}}}", body, count=1, flags=re.MULTILINE)


def set_anchored_position(body: str, x: float, y: float) -> str:
    return re.sub(r"^  m_AnchoredPosition: .+$", f"  m_AnchoredPosition: {{x: {x}, y: {y}}}", body, count=1, flags=re.MULTILINE)


def transform_named(docs: dict[int, Doc], object_name: str) -> int:
    for game_object in docs.values():
        if game_object.class_id != 1 or field(game_object.body, "m_Name") != object_name:
            continue
        for component_id in re.findall(r"component: \{fileID: (-?\d+)\}", game_object.body):
            component = docs[int(component_id)]
            if component.class_id == 224:
                return component.file_id
    raise KeyError(object_name)


def child_ids(body: str) -> list[int]:
    match = re.search(r"^  m_Children:(?: \[\]|\n(?P<items>(?:  - \{fileID: -?\d+\}\n?)*))", body, re.MULTILINE)
    return [int(value) for value in re.findall(r"fileID: (-?\d+)", match.group("items") or "")] if match else []


def clone_subtree(text: str, docs: dict[int, Doc], root_transform: int, variant: str, bg_guid: str, icon_guid: str) -> tuple[str, int]:
    transforms: list[int] = []

    def visit(transform_id: int) -> None:
        transforms.append(transform_id)
        for child in child_ids(docs[transform_id].body):
            visit(child)

    visit(root_transform)
    game_objects = [reference(docs[item].body, "m_GameObject") for item in transforms]
    selected: set[int] = set(transforms)
    for game_object in game_objects:
        if game_object is None:
            continue
        selected.add(game_object)
        selected.update(int(value) for value in re.findall(r"component: \{fileID: (-?\d+)\}", docs[game_object].body))

    mapping = {old: stable_id(f"{variant}:{old}") for old in selected}
    chunks: list[str] = []
    for old in sorted(selected, key=lambda item: docs[item].start):
        doc = docs[old]
        body = doc.body
        for source, target in mapping.items():
            body = body.replace(f"{{fileID: {source}}}", f"{{fileID: {target}}}")
        body = body.replace("Nav_Shop", f"Nav_{variant}")
        body = re.sub(r"^  m_text: Shop$", f"  m_text: {variant}", body, flags=re.MULTILINE)
        if doc.class_id == 114 and IMAGE_SCRIPT_GUID in body:
            old_game_object = reference(doc.body, "m_GameObject")
            old_name = field(docs[old_game_object].body, "m_Name") if old_game_object else ""
            if old_name == "Nav_Shop":
                body = re.sub(r"^  m_Sprite: .+$", f"  m_Sprite: {{fileID: 21300000, guid: {bg_guid}, type: 3}}", body, flags=re.MULTILINE)
            elif old_name == "Nav_ShopIcon":
                body = re.sub(r"^  m_Sprite: .+$", f"  m_Sprite: {{fileID: 21300000, guid: {icon_guid}, type: 3}}", body, flags=re.MULTILINE)
        body = "\n".join(line.rstrip() for line in body.splitlines()) + "\n"
        header = f"--- !u!{doc.class_id} &{mapping[old]}"
        chunks.append(header + body)

    return text.rstrip() + "\n" + "".join(chunks), mapping[root_transform]


def image_object(name: str, parent: int, sprite_guid: str, position: tuple[float, float], size: float) -> tuple[str, int]:
    go = stable_id(f"{name}:go")
    rect = stable_id(f"{name}:rect")
    renderer = stable_id(f"{name}:renderer")
    image = stable_id(f"{name}:image")
    x, y = position
    block = f"""--- !u!1 &{go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {rect}}}
  - component: {{fileID: {renderer}}}
  - component: {{fileID: {image}}}
  m_Layer: 0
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
  m_Children: []
  m_Father: {{fileID: {parent}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {{x: 1, y: 1}}
  m_AnchorMax: {{x: 1, y: 1}}
  m_AnchoredPosition: {{x: {x}, y: {y}}}
  m_SizeDelta: {{x: {size}, y: {size}}}
  m_Pivot: {{x: 0.5, y: 0.5}}
--- !u!222 &{renderer}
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
  m_Script: {{fileID: 11500000, guid: {IMAGE_SCRIPT_GUID}, type: 3}}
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
  m_PreserveAspect: 1
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
"""
    return block, rect


def afk_group(parent: int, label: int, toggle: int) -> tuple[str, int]:
    go = stable_id("HUD_AFK:go")
    rect = stable_id("HUD_AFK:rect")
    block = f"""--- !u!1 &{go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {rect}}}
  m_Layer: 0
  m_Name: HUD_AFK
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
  m_Children:
  - {{fileID: {label}}}
  - {{fileID: {toggle}}}
  m_Father: {{fileID: {parent}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {{x: 0, y: 1}}
  m_AnchorMax: {{x: 0, y: 1}}
  m_AnchoredPosition: {{x: 138, y: -797}}
  m_SizeDelta: {{x: 226, y: 56}}
  m_Pivot: {{x: 0.5, y: 0.5}}
"""
    return block, rect


def grid_component(game_object: int) -> tuple[str, int]:
    component = stable_id("HUD_LeftNav:GridLayoutGroup")
    block = f"""--- !u!114 &{component}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GRID_SCRIPT_GUID}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.GridLayoutGroup
  m_Padding:
    m_Left: 0
    m_Right: 0
    m_Top: 0
    m_Bottom: 0
  m_ChildAlignment: 1
  m_StartCorner: 0
  m_StartAxis: 0
  m_CellSize: {{x: 120, y: 120}}
  m_Spacing: {{x: 10, y: 6}}
  m_Constraint: 1
  m_ConstraintCount: 2
"""
    return block, component


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefab")
    parser.add_argument("sprite_root")
    args = parser.parse_args()
    prefab = Path(args.prefab)
    sprite_root = Path(args.sprite_root)
    text = prefab.read_text(encoding="utf-8")
    if "m_Name: Nav_Ranked" in text:
        print("LEFT_NAV_GRID_ALREADY_APPLIED")
        return

    assets = {
        "ranked_bg": "Menu/Ranked/BG.png",
        "ranked_icon": "Menu/Ranked/Icon.png",
        "trading_bg": "Menu/Trading/BG.png",
        "trading_icon": "Menu/Trading/Icon.png",
        "alert": "Badges/Alert.png",
        "counter": "Badges/Counter0.png",
    }
    for relative in assets.values():
        asset = sprite_root / relative
        guid = deterministic_guid(relative)
        asset.with_suffix(asset.suffix + ".meta").write_text(texture_meta(guid, (0, 0, 0, 0), 2048), encoding="utf-8", newline="\n")

    docs = parse(text)
    shop = 8139447083212828794
    left_nav = 2940457134836144652
    left_nav_go = 8412997844613744405
    nav_panel = 3115673427688614686
    event = 2044714582446751139
    event_panel = 4894904994536957589
    rewards = 1918431877227655165
    utility_panel = 6160977180565720421
    afk_label = 4300711127527528124
    afk_toggle = 6584760984523916484

    text, ranked = clone_subtree(text, docs, shop, "Ranked", deterministic_guid(assets["ranked_bg"]), deterministic_guid(assets["ranked_icon"]))
    docs = parse(text)
    text, trading = clone_subtree(text, docs, shop, "Trading", deterministic_guid(assets["trading_bg"]), deterministic_guid(assets["trading_icon"]))
    docs = parse(text)

    afk_block, afk_rect = afk_group(nav_panel, afk_label, afk_toggle)
    grid_block, grid_id = grid_component(left_nav_go)
    alert_block, alert_rect = image_object("Badge_Alert", shop, deterministic_guid(assets["alert"]), (0, 0), 38)
    counter_block, counter_rect = image_object("Badge_Count", event, deterministic_guid(assets["counter"]), (0, 0), 38)

    changes: dict[int, str] = {}
    left_body = docs[left_nav].body
    left_body = set_transform_children(left_body, [shop, 6249002076204151536, 3874714536591600109, event, ranked, trading])
    left_body = re.sub(r"^  m_SizeDelta: .+$", "  m_SizeDelta: {x: 250, y: 372}", left_body, flags=re.MULTILINE)
    left_body = re.sub(r"^  m_AnchoredPosition: .+$", "  m_AnchoredPosition: {x: 141, y: -566}", left_body, flags=re.MULTILINE)
    changes[left_nav] = left_body
    changes[left_nav_go] = add_component_to_game_object(docs[left_nav_go].body, grid_id)

    nav_children = child_ids(docs[nav_panel].body)
    changes[nav_panel] = set_transform_children(docs[nav_panel].body, nav_children + [afk_rect])
    changes[afk_label] = set_anchored_position(set_father(docs[afk_label].body, afk_rect), -72, 0)
    changes[afk_toggle] = set_anchored_position(set_father(docs[afk_toggle].body, afk_rect), 37, 0)
    changes[event] = set_transform_children(set_father(docs[event].body, left_nav), child_ids(docs[event].body) + [counter_rect])
    event_label_go = reference(docs[4675692369269684909].body, "m_GameObject")
    if event_label_go is not None:
        changes[event_label_go] = re.sub(r"^  m_Name: EventLabel$", "  m_Name: Nav_HorsemanLabel", docs[event_label_go].body, flags=re.MULTILINE)
        for component_id in re.findall(r"component: \{fileID: (-?\d+)\}", docs[event_label_go].body):
            component = docs[int(component_id)]
            if "TextMeshProUGUI" in component.body:
                changes[int(component_id)] = re.sub(r"^  m_text: Event$", "  m_text: Horseman", component.body, flags=re.MULTILINE)
    changes[event_panel] = set_transform_children(docs[event_panel].body, [item for item in child_ids(docs[event_panel].body) if item != event])
    changes[shop] = set_transform_children(docs[shop].body, child_ids(docs[shop].body) + [alert_rect])
    changes[rewards] = set_father(docs[rewards].body, utility_panel)
    changes[utility_panel] = set_transform_children(docs[utility_panel].body, child_ids(docs[utility_panel].body) + [rewards])
    for icon_name in (
        "Nav_ShopIcon",
        "Nav_InventoryIcon",
        "Nav_EmotesIcon",
        "Nav_EventIcon",
        "Nav_RankedIcon",
        "Nav_TradingIcon",
    ):
        icon_transform = transform_named(docs, icon_name)
        changes[icon_transform] = re.sub(
            r"^  m_SizeDelta: .+$",
            "  m_SizeDelta: {x: 88, y: 88}",
            docs[icon_transform].body,
            flags=re.MULTILINE,
        )

    for file_id in sorted(changes, key=lambda item: docs[item].start, reverse=True):
        text = replace_doc(text, docs[file_id], changes[file_id])
    text = text.rstrip() + "\n" + afk_block + grid_block + alert_block + counter_block
    prefab.write_text(text, encoding="utf-8", newline="\n")
    print("LEFT_NAV_GRID_APPLIED visible=6 columns=2 rows=3 badges=2 afk=separate")


if __name__ == "__main__":
    main()
