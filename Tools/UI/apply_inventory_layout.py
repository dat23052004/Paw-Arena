"""Apply the Roblox-style Inventory composition to PawArenaCanvas.prefab."""

from __future__ import annotations

import argparse
import re
from pathlib import Path

from audit_unity_prefab import Doc, field, parse, reference


IMAGE_SCRIPT_GUID = "fe87c0e1cc204ed48ad3b37840f39efc"
TMP_SCRIPT_GUID = "f4688fdb7df04437aeb418b961361dc5"
WINDOW_PANEL_GUID = "21d2102c944164d4db57147ae1090dc7"
CONTENT_RENDERER_ID = 909991234567890001
CONTENT_IMAGE_ID = 909991234567890002


RECT_LAYOUT = {
    "InventoryContentPanel": {
        "m_AnchorMin": "{x: 0.5, y: 0.5}",
        "m_AnchorMax": "{x: 0.5, y: 0.5}",
        "m_AnchoredPosition": "{x: 0, y: -42}",
        "m_SizeDelta": "{x: 1500, y: 730}",
    },
    "Title_Inventory": {
        "m_AnchoredPosition": "{x: 175, y: 42}",
        "m_SizeDelta": "{x: 350, y: 60}",
    },
    "InventoryTabBar": {
        "m_AnchoredPosition": "{x: 205, y: 400}",
        "m_SizeDelta": "{x: 900, y: 78}",
    },
    "Close_Inventory": {
        "m_AnchoredPosition": "{x: -18, y: -92}",
        "m_SizeDelta": "{x: 96, y: 96}",
    },
    "InventoryList": {
        "m_AnchoredPosition": "{x: -265, y: 0}",
        "m_SizeDelta": "{x: 960, y: 660}",
    },
    "InventoryDetail": {
        "m_AnchoredPosition": "{x: 504, y: 0}",
        "m_SizeDelta": "{x: 475, y: 660}",
    },
    "InventorySearchPanel": {
        "m_AnchoredPosition": "{x: -450, y: -450}",
        "m_SizeDelta": "{x: 600, y: 64}",
    },
    "Inventory_Icon": {
        "m_AnchoredPosition": "{x: 0, y: -126}",
        "m_SizeDelta": "{x: 210, y: 210}",
    },
    "Inventory_Name": {
        "m_AnchoredPosition": "{x: 0, y: -247}",
        "m_SizeDelta": "{x: 410, y: 58}",
    },
    "Inventory_Rarity": {
        "m_AnchoredPosition": "{x: 0, y: -292}",
        "m_SizeDelta": "{x: 210, y: 34}",
    },
    "Inventory_Description": {
        "m_AnchorMin": "{x: 0.5, y: 0.5}",
        "m_AnchorMax": "{x: 0.5, y: 0.5}",
        "m_AnchoredPosition": "{x: 0, y: -88}",
        "m_SizeDelta": "{x: 405, y: 220}",
    },
    "Btn_Equip": {
        "m_AnchoredPosition": "{x: 0, y: 50}",
        "m_SizeDelta": "{x: 405, y: 72}",
    },
}


def set_field(body: str, name: str, value: str) -> str:
    pattern = re.compile(rf"^  {re.escape(name)}: .*?(?:\n    .*?)*$", re.MULTILINE)
    updated, count = pattern.subn(lambda _: f"  {name}: {value}", body, count=1)
    if count != 1:
        raise RuntimeError(f"Could not set {name}")
    return updated


def components(body: str) -> list[int]:
    return [int(value) for value in re.findall(r"component: \{fileID: (-?\d+)\}", body)]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    args = parser.parse_args()

    prefab = Path(args.prefab)
    text = prefab.read_text(encoding="utf-8")
    docs = parse(text)
    game_objects: dict[str, Doc] = {}
    for doc in docs.values():
        if doc.class_id == 1:
            game_objects[field(doc.body, "m_Name") or ""] = doc

    replacements: dict[int, str] = {}
    for object_name, values in RECT_LAYOUT.items():
        game_object = game_objects[object_name]
        transform = next(docs[value] for value in components(game_object.body) if docs[value].class_id == 224)
        body = transform.body
        for field_name, field_value in values.items():
            body = set_field(body, field_name, field_value)
        replacements[transform.file_id] = body

    for object_name in ("Window_Inventory", "InventoryList"):
        game_object = game_objects[object_name]
        image = next(
            docs[value]
            for value in components(game_object.body)
            if docs[value].class_id == 114 and IMAGE_SCRIPT_GUID in docs[value].body
        )
        replacements[image.file_id] = set_field(image.body, "m_Color", "{r: 1, g: 1, b: 1, a: 0}")

    preview_text = {
        "Inventory_Description": (
            '"<line-height=145%><mark=#071A3DFF><b>  Type</b><pos=68%>Fur  </mark><br>'
            '<mark=#071A3DFF><b>  Source</b><pos=68%>Owned  </mark></line-height><br><br>'
            '<color=#DCEBFFFF>Changes your cat coat and appearance. Cosmetic only.</color>"'
        ),
        "Inventory_Rarity": '"<mark=#9539E4FF>  Epic  </mark>"',
        "InventorySearchPlaceholder": "Search for an item...",
        "InventorySearchLabel": "Search for an item...",
    }
    for object_name, value in preview_text.items():
        game_object = game_objects[object_name]
        text_component = next(
            docs[component]
            for component in components(game_object.body)
            if docs[component].class_id == 114 and TMP_SCRIPT_GUID in docs[component].body
        )
        body = set_field(text_component.body, "m_text", value)
        if object_name == "Inventory_Description":
            body = set_field(body, "m_fontSize", "20")
            body = set_field(body, "m_fontSizeBase", "20")
            body = set_field(body, "m_fontSizeMax", "22")
            body = set_field(body, "m_HorizontalAlignment", "1")
            body = set_field(body, "m_VerticalAlignment", "256")
        replacements[text_component.file_id] = body

    content_object = game_objects["InventoryContentPanel"]
    content_body = content_object.body
    if CONTENT_RENDERER_ID not in components(content_body):
        component_line = f"  - component: {{fileID: {CONTENT_RENDERER_ID}}}\n  - component: {{fileID: {CONTENT_IMAGE_ID}}}"
        content_body = content_body.replace(
            "  - component: {fileID: 3403497416076088888}",
            "  - component: {fileID: 3403497416076088888}\n" + component_line,
            1,
        )
        replacements[content_object.file_id] = content_body

    for file_id in sorted(replacements, key=lambda value: docs[value].start, reverse=True):
        doc = docs[file_id]
        marker = f"--- !u!{doc.class_id} &{doc.file_id}"
        text = text[:doc.start] + marker + replacements[file_id] + text[doc.end:]

    if f"&{CONTENT_RENDERER_ID}" not in text:
        text = text.rstrip() + f"""
--- !u!222 &{CONTENT_RENDERER_ID}
CanvasRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 2407103042455109680}}
  m_CullTransparentMesh: 1
--- !u!114 &{CONTENT_IMAGE_ID}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 2407103042455109680}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {IMAGE_SCRIPT_GUID}, type: 3}}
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
  m_Sprite: {{fileID: 21300000, guid: {WINDOW_PANEL_GUID}, type: 3}}
  m_Type: 1
  m_PreserveAspect: 0
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
"""

    prefab.write_text(text, encoding="utf-8", newline="\n")
    print(f"UPDATED_INVENTORY_LAYOUT={prefab}")


if __name__ == "__main__":
    main()
