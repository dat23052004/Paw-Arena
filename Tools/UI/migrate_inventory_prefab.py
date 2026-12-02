"""Migrate PawArenaCanvas Inventory to one authored list tree and one template.

This is an offline Unity-YAML migration used when the project is already open
and a second batch-mode editor cannot acquire the project lock.  It preserves
all file IDs for retained objects and validates the hierarchy before writing.
"""

from __future__ import annotations

import re
import shutil
from dataclasses import dataclass
from pathlib import Path


PROJECT_ROOT = Path(__file__).resolve().parents[2]
PREFAB = PROJECT_ROOT / "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab"
BACKUP = PROJECT_ROOT / "Artifacts/PawArenaCanvas.before_inventory_migration.prefab"

DOC_HEADER = re.compile(r"(?m)^--- !u!(\d+) &(\d+)\r?$")


@dataclass
class Document:
    type_id: int
    file_id: int
    text: str

    @property
    def name(self) -> str | None:
        if self.type_id != 1:
            return None
        match = re.search(r"(?m)^  m_Name: (.*)$", self.text)
        return match.group(1) if match else None

    @property
    def game_object_id(self) -> int | None:
        if self.type_id not in (4, 224):
            return None
        match = re.search(r"(?m)^  m_GameObject: \{fileID: (\d+)\}$", self.text)
        return int(match.group(1)) if match else None

    @property
    def component_ids(self) -> list[int]:
        if self.type_id != 1:
            return []
        return [int(value) for value in re.findall(r"(?m)^  - component: \{fileID: (\d+)\}$", self.text)]

    @property
    def children(self) -> list[int]:
        if self.type_id not in (4, 224):
            return []
        section = re.search(
            r"(?m)^  m_Children:\r?\n((?:  - \{fileID: \d+\}\r?\n)*)",
            self.text,
        )
        return [int(value) for value in re.findall(r"fileID: (\d+)", section.group(1))] if section else []

    def set_children(self, children: list[int]) -> None:
        replacement = "  m_Children:\n" + "".join(f"  - {{fileID: {child}}}\n" for child in children)
        self.text, count = re.subn(
            r"(?m)^  m_Children:\r?\n(?:  - \{fileID: \d+\}\r?\n)*",
            replacement,
            self.text,
            count=1,
        )
        if count != 1:
            raise RuntimeError(f"Transform {self.file_id} has no m_Children section.")

    def set_father(self, father_id: int) -> None:
        self.text, count = re.subn(
            r"(?m)^  m_Father: \{fileID: \d+\}$",
            f"  m_Father: {{fileID: {father_id}}}",
            self.text,
            count=1,
        )
        if count != 1:
            raise RuntimeError(f"Transform {self.file_id} has no m_Father field.")

    def set_name(self, name: str) -> None:
        self.text, count = re.subn(
            r"(?m)^  m_Name: .*$",
            f"  m_Name: {name}",
            self.text,
            count=1,
        )
        if count != 1:
            raise RuntimeError(f"GameObject {self.file_id} has no m_Name field.")

    def set_active(self, active: bool) -> None:
        self.text, count = re.subn(
            r"(?m)^  m_IsActive: [01]$",
            f"  m_IsActive: {1 if active else 0}",
            self.text,
            count=1,
        )
        if count != 1:
            raise RuntimeError(f"GameObject {self.file_id} has no m_IsActive field.")


def parse(text: str) -> tuple[str, list[Document]]:
    matches = list(DOC_HEADER.finditer(text))
    if not matches:
        raise RuntimeError("Prefab contains no Unity YAML documents.")
    prefix = text[: matches[0].start()]
    documents: list[Document] = []
    for index, match in enumerate(matches):
        end = matches[index + 1].start() if index + 1 < len(matches) else len(text)
        documents.append(Document(int(match.group(1)), int(match.group(2)), text[match.start() : end]))
    return prefix, documents


def build_maps(documents: list[Document]):
    by_id = {document.file_id: document for document in documents}
    game_objects = {document.file_id: document for document in documents if document.type_id == 1}
    transforms = {
        document.file_id: document
        for document in documents
        if document.type_id in (4, 224) and document.game_object_id is not None
    }
    transform_by_game_object = {document.game_object_id: document for document in transforms.values()}
    game_object_by_transform = {document.file_id: document.game_object_id for document in transforms.values()}
    names = {document.name: document for document in game_objects.values() if document.name}
    return by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, names


def subtree_ids(
    root_transform_id: int,
    transforms: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
) -> set[int]:
    pending = [root_transform_id]
    transform_ids: set[int] = set()
    while pending:
        transform_id = pending.pop()
        if transform_id in transform_ids:
            continue
        transform_ids.add(transform_id)
        pending.extend(transforms[transform_id].children)

    remove_ids = set(transform_ids)
    for transform_id in transform_ids:
        game_object_id = game_object_by_transform[transform_id]
        remove_ids.add(game_object_id)
        remove_ids.update(game_objects[game_object_id].component_ids)
    return remove_ids


def migrate(text: str) -> str:
    prefix, documents = parse(text)
    (
        by_id,
        game_objects,
        transforms,
        transform_by_game_object,
        game_object_by_transform,
        names,
    ) = build_maps(documents)

    inventory_list = names.get("InventoryList")
    if inventory_list is None:
        raise RuntimeError("InventoryList was not found.")
    inventory_list_transform = transform_by_game_object[inventory_list.file_id]

    serialized_view = next((document for document in documents if "  _itemTemplates:" in document.text), None)
    if serialized_view is None:
        serialized_view = next((document for document in documents if "  _itemTemplate:" in document.text), None)
    if serialized_view is None:
        raise RuntimeError("InventoryView serialized data was not found.")

    template_reference = re.search(
        r"(?m)^  _itemTemplates:\r?\n  - \{fileID: (\d+)\}$",
        serialized_view.text,
    )
    if template_reference:
        template_game_object_id = int(template_reference.group(1))
    else:
        existing_reference = re.search(
            r"(?m)^  _itemTemplate: \{fileID: (\d+)\}$",
            serialized_view.text,
        )
        if not existing_reference:
            raise RuntimeError("InventoryView has no item template reference.")
        template_game_object_id = int(existing_reference.group(1))

    template_game_object = game_objects.get(template_game_object_id)
    if template_game_object is None:
        raise RuntimeError(f"Template GameObject {template_game_object_id} was not found.")
    template_transform = transform_by_game_object[template_game_object_id]

    remove_document_ids: set[int] = set()
    for page_index in range(5):
        page = names.get(f"InvPage_{page_index}")
        if page is None:
            raise RuntimeError(f"InvPage_{page_index} was not found.")
        page_transform = transform_by_game_object[page.file_id]

        retained_children: list[int] = []
        scroll_count = 0
        for child_transform_id in page_transform.children:
            child_game_object_id = game_object_by_transform[child_transform_id]
            child = game_objects[child_game_object_id]
            child_name = child.name or ""
            is_template = child_game_object_id == template_game_object_id
            is_legacy = (
                child_name.startswith(f"Item_{page_index}_")
                or child_name == f"OwnedLabel_{page_index}"
                or child_name == f"UnownedLabel_{page_index}"
            )
            if child_name == "InventoryScroll":
                scroll_count += 1
                retained_children.append(child_transform_id)
            elif is_template:
                continue
            elif is_legacy:
                remove_document_ids.update(
                    subtree_ids(child_transform_id, transforms, game_objects, game_object_by_transform)
                )
            else:
                retained_children.append(child_transform_id)

        if scroll_count != 1:
            raise RuntimeError(f"InvPage_{page_index} has {scroll_count} InventoryScroll objects.")
        page_transform.set_children(retained_children)

    # Move the one retained card template out of all pages and disable it.
    template_game_object.set_name("InventoryItemTemplate")
    template_game_object.set_active(False)
    template_transform.set_father(inventory_list_transform.file_id)
    if template_transform.file_id not in inventory_list_transform.children:
        inventory_list_transform.set_children(inventory_list_transform.children + [template_transform.file_id])

    # Replace the five legacy template references with the one canonical source.
    if "  _itemTemplates:" in serialized_view.text:
        serialized_view.text, count = re.subn(
            r"(?m)^  _itemTemplates:\r?\n(?:  - \{fileID: \d+\}\r?\n)+",
            f"  _itemTemplate: {{fileID: {template_game_object_id}}}\n",
            serialized_view.text,
            count=1,
        )
        if count != 1:
            raise RuntimeError("Could not replace _itemTemplates.")
    else:
        serialized_view.text = re.sub(
            r"(?m)^  _itemTemplate: \{fileID: \d+\}$",
            f"  _itemTemplate: {{fileID: {template_game_object_id}}}",
            serialized_view.text,
            count=1,
        )
    serialized_view.text = re.sub(
        r"(?m)^  _scrollbar(?:Track|Thumb)Sprite: .*\r?\n",
        "",
        serialized_view.text,
    )

    documents = [document for document in documents if document.file_id not in remove_document_ids]
    result = prefix + "".join(document.text for document in documents)
    validate(result, template_game_object_id)
    return result


def validate(text: str, expected_template_id: int) -> None:
    _, documents = parse(text)
    _, game_objects, _, transform_by_game_object, game_object_by_transform, names = build_maps(documents)

    template = names.get("InventoryItemTemplate")
    if template is None or template.file_id != expected_template_id:
        raise RuntimeError("Canonical InventoryItemTemplate validation failed.")
    if not re.search(r"(?m)^  m_IsActive: 0$", template.text):
        raise RuntimeError("InventoryItemTemplate must be inactive.")

    inventory_list = names.get("InventoryList")
    list_transform = transform_by_game_object[inventory_list.file_id]
    direct_names = [game_objects[game_object_by_transform[item]].name for item in list_transform.children]
    if direct_names.count("InventoryItemTemplate") != 1:
        raise RuntimeError("InventoryList must contain exactly one InventoryItemTemplate.")

    for page_index in range(5):
        page = names[f"InvPage_{page_index}"]
        page_transform = transform_by_game_object[page.file_id]
        child_names = [game_objects[game_object_by_transform[item]].name for item in page_transform.children]
        if child_names.count("InventoryScroll") != 1:
            raise RuntimeError(f"InvPage_{page_index} does not have exactly one InventoryScroll.")
        forbidden = [
            name
            for name in child_names
            if name.startswith(f"Item_{page_index}_")
            or name in (f"OwnedLabel_{page_index}", f"UnownedLabel_{page_index}")
        ]
        if forbidden:
            raise RuntimeError(f"InvPage_{page_index} still contains legacy children: {forbidden}")

    if f"  _itemTemplate: {{fileID: {expected_template_id}}}" not in text:
        raise RuntimeError("InventoryView._itemTemplate is not wired to the canonical template.")
    if "  _itemTemplates:" in text:
        raise RuntimeError("Legacy _itemTemplates array is still serialized.")


def main() -> None:
    source = PREFAB.read_text(encoding="utf-8")
    migrated = migrate(source)
    if migrated == source:
        print("PawArenaCanvas Inventory hierarchy is already canonical.")
        return

    BACKUP.parent.mkdir(parents=True, exist_ok=True)
    if not BACKUP.exists():
        shutil.copy2(PREFAB, BACKUP)
    PREFAB.write_text(migrated, encoding="utf-8", newline="\n")
    print(f"Migrated: {PREFAB}")
    print(f"Backup: {BACKUP}")


if __name__ == "__main__":
    main()
