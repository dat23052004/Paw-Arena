from __future__ import annotations

import re
from dataclasses import dataclass
from pathlib import Path


PROJECT_ROOT = Path(__file__).resolve().parents[2]
PREFAB_PATH = PROJECT_ROOT / "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab"
SCENE_PATH = PROJECT_ROOT / "Assets/_Project/Scenes/Main.unity"

PREFAB_GUID = "53608923796f5604abd9594fb4596b8d"
BUTTON_GUID = "4e29b1a8efbd4b44bb3f3716e73f07ff"
IMAGE_GUID = "fe87c0e1cc204ed48ad3b37840f39efc"
TAB_NAMES = tuple(f"InvTab_{index}" for index in range(5))
BACKGROUND_NAMES = tuple(f"TabBackground_{index}" for index in range(5))
HIT_AREA_IDS = tuple(9199999999999999800 + index for index in range(5))

DOCUMENT_HEADER = re.compile(r"^--- !u!(?P<class_id>\d+) &(?P<file_id>-?\d+)(?: stripped)?\n", re.MULTILINE)


@dataclass
class UnityDocument:
    class_id: int
    file_id: int
    header: str
    body: str


def parse_documents(text: str) -> tuple[str, list[UnityDocument]]:
    matches = list(DOCUMENT_HEADER.finditer(text))
    if not matches:
        raise RuntimeError("No Unity YAML documents found.")

    prefix = text[: matches[0].start()]
    documents: list[UnityDocument] = []
    for index, match in enumerate(matches):
        body_end = matches[index + 1].start() if index + 1 < len(matches) else len(text)
        documents.append(
            UnityDocument(
                class_id=int(match.group("class_id")),
                file_id=int(match.group("file_id")),
                header=match.group(0),
                body=text[match.end() : body_end],
            )
        )
    return prefix, documents


def serialize_documents(prefix: str, documents: list[UnityDocument]) -> str:
    return prefix + "".join(document.header + document.body for document in documents)


def game_object_name(document: UnityDocument) -> str | None:
    if document.class_id != 1:
        return None
    match = re.search(r"^  m_Name: (.*)$", document.body, re.MULTILINE)
    return match.group(1).strip() if match else None


def component_game_object_id(document: UnityDocument) -> int | None:
    match = re.search(r"^  m_GameObject: \{fileID: (-?\d+)\}$", document.body, re.MULTILINE)
    return int(match.group(1)) if match else None


def script_guid(document: UnityDocument) -> str | None:
    match = re.search(r"^  m_Script: \{fileID: 11500000, guid: ([0-9a-f]+), type: 3\}$", document.body, re.MULTILINE)
    return match.group(1) if match else None


def replace_scalar(body: str, key: str, value: str) -> str:
    updated, count = re.subn(
        rf"^(  {re.escape(key)}:).*$",
        rf"\1 {value}",
        body,
        count=1,
        flags=re.MULTILINE,
    )
    if count != 1:
        raise RuntimeError(f"Expected one '{key}' property, found {count}.")
    return updated


def create_transparent_image_document(file_id: int, game_object_id: int) -> UnityDocument:
    body = f"""MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {game_object_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {IMAGE_GUID}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image
  m_Material: {{fileID: 0}}
  m_Color: {{r: 1, g: 1, b: 1, a: 0}}
  m_RaycastTarget: 1
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {{fileID: 0}}
  m_Type: 0
  m_PreserveAspect: 0
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
"""
    return UnityDocument(114, file_id, f"--- !u!114 &{file_id}\n", body)


def fix_prefab() -> None:
    original = PREFAB_PATH.read_text(encoding="utf-8")
    prefix, documents = parse_documents(original)
    by_id = {document.file_id: document for document in documents}
    if len(by_id) != len(documents):
        raise RuntimeError("Prefab contains duplicate Unity file IDs.")

    game_objects = {
        name: document
        for document in documents
        if (name := game_object_name(document)) is not None
    }

    for index, tab_name in enumerate(TAB_NAMES):
        tab = game_objects.get(tab_name)
        if tab is None:
            raise RuntimeError(f"Missing {tab_name} in PawArenaCanvas prefab.")

        attached = [
            document
            for document in documents
            if component_game_object_id(document) == tab.file_id
        ]
        buttons = [document for document in attached if script_guid(document) == BUTTON_GUID]
        images = [document for document in attached if script_guid(document) == IMAGE_GUID]
        if len(buttons) != 1:
            raise RuntimeError(f"Expected one Button on {tab_name}, found {len(buttons)}.")

        if images:
            if len(images) != 1:
                raise RuntimeError(f"Expected at most one Image on {tab_name}, found {len(images)}.")
            hit_area = images[0]
        else:
            hit_area_id = HIT_AREA_IDS[index]
            if hit_area_id in by_id:
                raise RuntimeError(f"Reserved hit-area file ID {hit_area_id} is already in use.")
            hit_area = create_transparent_image_document(hit_area_id, tab.file_id)
            documents.append(hit_area)
            by_id[hit_area_id] = hit_area
            tab.body, count = re.subn(
                r"^(  m_Layer:)",
                f"  - component: {{fileID: {hit_area_id}}}\n\\1",
                tab.body,
                count=1,
                flags=re.MULTILINE,
            )
            if count != 1:
                raise RuntimeError(f"Could not add Image component to {tab_name}.")

        hit_area.body = replace_scalar(hit_area.body, "m_Enabled", "1")
        hit_area.body = replace_scalar(hit_area.body, "m_Color", "{r: 1, g: 1, b: 1, a: 0}")
        hit_area.body = replace_scalar(hit_area.body, "m_RaycastTarget", "1")
        buttons[0].body = replace_scalar(
            buttons[0].body,
            "m_TargetGraphic",
            f"{{fileID: {hit_area.file_id}}}",
        )

    for index, background_name in enumerate(BACKGROUND_NAMES):
        background = game_objects.get(background_name)
        if background is None:
            raise RuntimeError(f"Missing {background_name} in PawArenaCanvas prefab.")
        background.body = replace_scalar(background.body, "m_IsActive", "1" if index == 0 else "0")

        images = [
            document
            for document in documents
            if component_game_object_id(document) == background.file_id and script_guid(document) == IMAGE_GUID
        ]
        if len(images) != 1:
            raise RuntimeError(f"Expected one Image on {background_name}, found {len(images)}.")
        images[0].body = replace_scalar(images[0].body, "m_Enabled", "1")
        images[0].body = replace_scalar(images[0].body, "m_RaycastTarget", "0")

    root = game_objects.get("PawArenaCanvas")
    if root is None:
        raise RuntimeError("Missing PawArenaCanvas root GameObject.")
    root_rects = [
        document
        for document in documents
        if document.class_id == 224 and component_game_object_id(document) == root.file_id
    ]
    if len(root_rects) != 1:
        raise RuntimeError(f"Expected one root RectTransform, found {len(root_rects)}.")
    root_rects[0].body = replace_scalar(root_rects[0].body, "m_LocalScale", "{x: 1, y: 1, z: 1}")

    updated = serialize_documents(prefix, documents)
    if updated != original:
        PREFAB_PATH.write_text(updated, encoding="utf-8", newline="\n")
        print(f"Updated prefab: {PREFAB_PATH.relative_to(PROJECT_ROOT)}")
    else:
        print("Prefab already synchronized.")


def sync_main_scene() -> None:
    original = SCENE_PATH.read_text(encoding="utf-8")
    prefix, documents = parse_documents(original)
    instances = [
        document
        for document in documents
        if document.class_id == 1001
        and re.search(
            rf"^  m_SourcePrefab: \{{fileID: 100100000, guid: {PREFAB_GUID}, type: 3\}}$",
            document.body,
            re.MULTILINE,
        )
    ]
    if len(instances) != 1:
        raise RuntimeError(f"Expected one PawArenaCanvas instance in Main, found {len(instances)}.")

    instances[0].body = f"""PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: 0}}
    m_Modifications: []
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: {PREFAB_GUID}, type: 3}}
"""

    updated = serialize_documents(prefix, documents)
    if updated != original:
        SCENE_PATH.write_text(updated, encoding="utf-8", newline="\n")
        print(f"Synchronized scene: {SCENE_PATH.relative_to(PROJECT_ROOT)}")
    else:
        print("Main scene already synchronized.")


def validate() -> None:
    prefab_text = PREFAB_PATH.read_text(encoding="utf-8")
    _, prefab_documents = parse_documents(prefab_text)
    game_objects = {
        name: document
        for document in prefab_documents
        if (name := game_object_name(document)) is not None
    }

    for tab_name in TAB_NAMES:
        tab = game_objects[tab_name]
        attached = [
            document
            for document in prefab_documents
            if component_game_object_id(document) == tab.file_id
        ]
        button = next(document for document in attached if script_guid(document) == BUTTON_GUID)
        hit_area = next(document for document in attached if script_guid(document) == IMAGE_GUID)
        expected = f"  m_TargetGraphic: {{fileID: {hit_area.file_id}}}"
        if expected not in button.body or "  m_RaycastTarget: 1" not in hit_area.body:
            raise RuntimeError(f"Invalid hit-area wiring on {tab_name}.")

    scene_text = SCENE_PATH.read_text(encoding="utf-8")
    _, scene_documents = parse_documents(scene_text)
    instances = [
        document
        for document in scene_documents
        if document.class_id == 1001 and PREFAB_GUID in document.body
    ]
    if len(instances) != 1 or "    m_Modifications: []" not in instances[0].body:
        raise RuntimeError("Main scene PawArenaCanvas instance still has overrides.")

    print("Validation passed: 5 clickable tabs and one clean Main-scene prefab instance.")


if __name__ == "__main__":
    fix_prefab()
    sync_main_scene()
    validate()
