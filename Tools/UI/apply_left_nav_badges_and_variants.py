"""Apply shared LeftNav color variants and a complete badge structure to every button."""

from __future__ import annotations

import argparse
import hashlib
import re
from pathlib import Path

from apply_lobby_remake import IMAGE_SCRIPT_GUID, deterministic_guid, hierarchy, parse, texture_meta
from audit_unity_prefab import Doc, field, reference


TMP_SCRIPT_GUID = "f4688fdb7df04437aeb418b961361dc5"
NAV_VARIANTS = {
    "Nav_Shop": "Menu/Remade/ColorVariants/Yellow.png",
    "Nav_Inventory": "Menu/Remade/ColorVariants/Purple.png",
    "Nav_Emotes": "Menu/Remade/ColorVariants/Pink.png",
    "Nav_Event": "Menu/Remade/ColorVariants/Orange.png",
    "Nav_Ranked": "Menu/Remade/ColorVariants/Blue.png",
    "Nav_Trading": "Menu/Remade/ColorVariants/Cyan.png",
}
ALERT_ASSET = "Badges/Remade/Alert.png"
COUNT_ASSET = "Badges/Remade/Count_BG.png"
DEFAULT_ALERT = {"Nav_Shop"}
DEFAULT_COUNT = {"Nav_Event"}


def stable_id(key: str) -> int:
    value = int(hashlib.sha256(f"paw-arena-left-nav-badges-v2:{key}".encode()).hexdigest()[:15], 16)
    return value or 1


def set_line(body: str, key: str, value: str) -> str:
    updated, count = re.subn(rf"^  {re.escape(key)}: .*?$", f"  {key}: {value}", body, count=1, flags=re.MULTILINE)
    if count != 1:
        raise RuntimeError(f"Expected one {key} field")
    return updated


def child_ids(body: str) -> list[int]:
    match = re.search(r"^  m_Children:(?: \[\]|\n(?P<items>(?:  - \{fileID: -?\d+\}\n?)*))", body, re.MULTILINE)
    return [int(value) for value in re.findall(r"fileID: (-?\d+)", match.group("items") or "")] if match else []


def set_children(body: str, children: list[int]) -> str:
    rendered = "  m_Children:" + ("\n" + "\n".join(f"  - {{fileID: {item}}}" for item in children) if children else " []")
    return re.sub(r"^  m_Children:(?: \[\]|\n(?:  - \{fileID: -?\d+\}\n?)*)", rendered + "\n", body, count=1, flags=re.MULTILINE)


def clone_count_text(docs: dict[int, Doc], source_go: int, nav_name: str, parent: int) -> tuple[str, int]:
    source_components = [int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", docs[source_go].body)]
    selected = [source_go] + source_components
    mapping = {item: stable_id(f"{nav_name}:CountText:{item}") for item in selected}
    chunks = []
    rect_id = 0

    for item in selected:
        doc = docs[item]
        body = doc.body
        for old, new in mapping.items():
            body = body.replace(f"{{fileID: {old}}}", f"{{fileID: {new}}}")
        if doc.class_id == 1:
            body = set_line(body, "m_Name", "Badge_CountText")
            body = set_line(body, "m_IsActive", "1")
        elif doc.class_id == 224:
            rect_id = mapping[item]
            body = set_line(body, "m_Father", f"{{fileID: {parent}}}")
            body = set_line(body, "m_AnchorMin", "{x: 0.5, y: 0.5}")
            body = set_line(body, "m_AnchorMax", "{x: 0.5, y: 0.5}")
            body = set_line(body, "m_AnchoredPosition", "{x: 0, y: 0}")
            body = set_line(body, "m_SizeDelta", "{x: 30, y: 30}")
            body = set_children(body, [])
        elif doc.class_id == 114 and TMP_SCRIPT_GUID in body:
            body = set_line(body, "m_text", "0")
            body = set_line(body, "m_fontSize", "22")
            body = set_line(body, "m_fontSizeBase", "22")
            body = set_line(body, "m_fontSizeMin", "12")
            body = set_line(body, "m_fontSizeMax", "22")
            body = set_line(body, "m_fontStyle", "1")
            body = set_line(body, "m_HorizontalAlignment", "2")
            body = set_line(body, "m_VerticalAlignment", "512")
            body = set_line(body, "m_RaycastTarget", "0")
        chunks.append(f"--- !u!{doc.class_id} &{mapping[item]}" + body)

    return "".join(chunks), rect_id


def badge_block(nav_name: str, kind: str, parent: int, sprite_guid: str, active: bool, child: int | None) -> tuple[str, int]:
    go = stable_id(f"{nav_name}:{kind}:go")
    rect = stable_id(f"{nav_name}:{kind}:rect")
    renderer = stable_id(f"{nav_name}:{kind}:renderer")
    image = stable_id(f"{nav_name}:{kind}:image")
    children = f"\n  - {{fileID: {child}}}" if child is not None else " []"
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
  m_Name: Badge_{kind}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: {1 if active else 0}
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
  m_Children:{children}
  m_Father: {{fileID: {parent}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {{x: 1, y: 1}}
  m_AnchorMax: {{x: 1, y: 1}}
  m_AnchoredPosition: {{x: -4, y: 4}}
  m_SizeDelta: {{x: 36, y: 36}}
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


def apply(prefab: Path, sprite_root: Path) -> None:
    assets = list(NAV_VARIANTS.values()) + [ALERT_ASSET, COUNT_ASSET]
    for relative in assets:
        asset = sprite_root / relative
        if not asset.exists():
            raise FileNotFoundError(asset)
        asset.with_suffix(asset.suffix + ".meta").write_text(
            texture_meta(deterministic_guid(relative), (0, 0, 0, 0), 512), encoding="utf-8", newline="\n"
        )

    text = prefab.read_text(encoding="utf-8")
    docs = parse(text)
    game_objects, paths = hierarchy(docs)
    name_to_go = {name: go for go, (name, _) in game_objects.items() if name in NAV_VARIANTS}
    missing = sorted(set(NAV_VARIANTS) - set(name_to_go))
    if missing:
        raise RuntimeError(f"LeftNav buttons not found: {', '.join(missing)}")

    source_text_go = next(go for go, (name, _) in game_objects.items() if name == "Nav_ShopLabel")
    transform_to_go = {}
    for doc in docs.values():
        if doc.class_id == 224:
            go = reference(doc.body, "m_GameObject")
            if go is not None:
                transform_to_go[doc.file_id] = go

    replacements: list[tuple[int, int, str]] = []
    remove_docs: set[int] = set()
    appended: list[str] = []

    def collect_subtree(transform_id: int) -> None:
        for child in child_ids(docs[transform_id].body):
            collect_subtree(child)
        go = transform_to_go[transform_id]
        remove_docs.add(transform_id)
        remove_docs.add(go)
        remove_docs.update(int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", docs[go].body))

    for nav_name, relative in NAV_VARIANTS.items():
        nav_go = name_to_go[nav_name]
        components = [int(item) for item in re.findall(r"component: \{fileID: (-?\d+)\}", docs[nav_go].body)]
        nav_rect = next(item for item in components if docs[item].class_id == 224)
        nav_image = next(item for item in components if docs[item].class_id == 114 and IMAGE_SCRIPT_GUID in docs[item].body)

        kept_children = []
        for child in child_ids(docs[nav_rect].body):
            child_go = transform_to_go[child]
            child_name = field(docs[child_go].body, "m_Name")
            if child_name in {"Badge_Alert", "Badge_Count"}:
                collect_subtree(child)
            else:
                kept_children.append(child)

        alert_rect = stable_id(f"{nav_name}:Alert:rect")
        count_rect = stable_id(f"{nav_name}:Count:rect")
        nav_body = set_children(docs[nav_rect].body, kept_children + [alert_rect, count_rect])
        replacements.append((docs[nav_rect].start, docs[nav_rect].end, f"--- !u!224 &{nav_rect}" + nav_body))

        image_body = re.sub(
            r"^  m_Sprite: .+$",
            f"  m_Sprite: {{fileID: 21300000, guid: {deterministic_guid(relative)}, type: 3}}",
            docs[nav_image].body,
            count=1,
            flags=re.MULTILINE,
        )
        replacements.append((docs[nav_image].start, docs[nav_image].end, f"--- !u!114 &{nav_image}" + image_body))

        count_text, count_text_rect = clone_count_text(docs, source_text_go, nav_name, count_rect)
        alert_block, _ = badge_block(
            nav_name, "Alert", nav_rect, deterministic_guid(ALERT_ASSET), nav_name in DEFAULT_ALERT, None
        )
        count_block, _ = badge_block(
            nav_name, "Count", nav_rect, deterministic_guid(COUNT_ASSET), nav_name in DEFAULT_COUNT, count_text_rect
        )
        appended.extend([alert_block, count_block, count_text])

    for doc_id in remove_docs:
        doc = docs[doc_id]
        replacements.append((doc.start, doc.end, ""))

    for start, end, value in sorted(replacements, reverse=True):
        text = text[:start] + value + text[end:]

    text = text.rstrip() + "\n" + "".join(appended)
    prefab.write_text(text, encoding="utf-8", newline="\n")
    print("LEFT_NAV_BADGES_VARIANTS_APPLIED buttons=6 alert=6 count=6 countText=6 variants=6")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    apply(Path(args.prefab), Path(args.sprite_root))
