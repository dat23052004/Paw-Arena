"""Finalize the authored Inventory card and detail layouts in PawArenaCanvas.

The designer-authored PreviewItem_0_Owned_00 card is the single visual source
for every preview card and for the runtime InventoryItemTemplate. Per-card
sprites, labels and owned/locked states are retained while the hierarchy and
layout are cloned from that source.
"""

from __future__ import annotations

import re
import shutil
from dataclasses import dataclass
from pathlib import Path

from migrate_inventory_prefab import Document, build_maps, parse, subtree_ids


PROJECT_ROOT = Path(__file__).resolve().parents[2]
PREFAB = PROJECT_ROOT / "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab"
BACKUP = PROJECT_ROOT / "Artifacts/PawArenaCanvas.before_final_inventory_layout.prefab"
SOURCE_CARD_NAME = "PreviewItem_0_Owned_00"
PREVIEW_PREFIX = "PreviewItem_"
TEMPLATE_NAME = "InventoryItemTemplate"
FIRST_FILE_ID = 8_900_000_000_000_000_000


@dataclass(frozen=True)
class CardPresentation:
    name: str
    parent_transform_id: int
    active: bool
    background_sprite: str
    icon_sprite: str
    item_name: str
    price: str
    price_active: bool
    lock_active: bool
    check_active: bool
    is_template: bool


def is_active(game_object: Document) -> bool:
    return bool(re.search(r"(?m)^  m_IsActive: 1$", game_object.text))


def father_id(transform: Document) -> int:
    match = re.search(r"(?m)^  m_Father: \{fileID: (\d+)\}$", transform.text)
    if match is None:
        raise RuntimeError(f"Transform {transform.file_id} has no father.")
    return int(match.group(1))


def component_with_marker(
    game_object: Document,
    by_id: dict[int, Document],
    marker: str,
) -> Document | None:
    for component_id in game_object.component_ids:
        candidate = by_id[component_id]
        if marker in candidate.text:
            return candidate
    return None


def descendant_with_component(
    root_transform_id: int,
    name_prefix: str,
    component_marker: str | None,
    transforms: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
    by_id: dict[int, Document],
) -> Document | None:
    pending = [root_transform_id]
    while pending:
        transform = transforms[pending.pop(0)]
        game_object = game_objects[game_object_by_transform[transform.file_id]]
        if (game_object.name or "").startswith(name_prefix):
            if component_marker is None or component_with_marker(game_object, by_id, component_marker):
                return game_object
        pending.extend(transform.children)
    return None


def serialized_value(document: Document | None, field: str, fallback: str = "") -> str:
    if document is None:
        return fallback
    match = re.search(rf"(?m)^  {re.escape(field)}: (.*)$", document.text)
    return match.group(1) if match else fallback


def replace_field(document: Document, field: str, value: str) -> None:
    document.text, count = re.subn(
        rf"(?m)^  {re.escape(field)}: .*$",
        f"  {field}: {value}",
        document.text,
        count=1,
    )
    if count != 1:
        raise RuntimeError(f"{field} was not found on document {document.file_id}.")


def append_component(game_object: Document, component_id: int) -> None:
    match = re.search(
        r"(?m)^  m_Component:\r?\n((?:  - component: \{fileID: \d+\}\r?\n)+)",
        game_object.text,
    )
    if match is None:
        raise RuntimeError(f"GameObject {game_object.file_id} has no component list.")
    replacement = match.group(0) + f"  - component: {{fileID: {component_id}}}\n"
    game_object.text = game_object.text[: match.start()] + replacement + game_object.text[match.end() :]


def capture_presentation(
    game_object: Document,
    by_id: dict[int, Document],
    transforms: dict[int, Document],
    transform_by_game_object: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
) -> CardPresentation:
    root = transform_by_game_object[game_object.file_id]
    background = component_with_marker(game_object, by_id, "UnityEngine.UI::UnityEngine.UI.Image")
    icon_object = descendant_with_component(
        root.file_id,
        "ItemIcon_",
        "UnityEngine.UI::UnityEngine.UI.Image",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    name_object = descendant_with_component(
        root.file_id,
        "ItemName_",
        "  m_text:",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    price_object = descendant_with_component(
        root.file_id,
        "ItemPrice_",
        "  m_text:",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    price_root = descendant_with_component(
        root.file_id,
        "ItemPrice_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    lock_object = descendant_with_component(
        root.file_id,
        "ItemLock_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    check_object = descendant_with_component(
        root.file_id,
        "ItemCheck_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    icon = component_with_marker(icon_object, by_id, "UnityEngine.UI::UnityEngine.UI.Image") if icon_object else None
    item_name = component_with_marker(name_object, by_id, "  m_text:") if name_object else None
    price = component_with_marker(price_object, by_id, "  m_text:") if price_object else None
    return CardPresentation(
        name=game_object.name or "",
        parent_transform_id=father_id(root),
        active=is_active(game_object),
        background_sprite=serialized_value(background, "m_Sprite", "{fileID: 0}"),
        icon_sprite=serialized_value(icon, "m_Sprite", "{fileID: 0}"),
        item_name=serialized_value(item_name, "m_text"),
        price=serialized_value(price, "m_text"),
        price_active=is_active(price_root) if price_root else True,
        lock_active=is_active(lock_object) if lock_object else False,
        check_active=is_active(check_object) if check_object else False,
        is_template=game_object.name == TEMPLATE_NAME,
    )


def apply_presentation(
    presentation: CardPresentation,
    root_game_object: Document,
    root_transform: Document,
    by_id: dict[int, Document],
    transforms: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
) -> None:
    root_game_object.set_name(presentation.name)
    root_game_object.set_active(False if presentation.is_template else presentation.active)
    root_transform.set_father(presentation.parent_transform_id)
    replace_field(root_transform, "m_AnchoredPosition", "{x: 0, y: 0}")

    background = component_with_marker(root_game_object, by_id, "UnityEngine.UI::UnityEngine.UI.Image")
    if background is not None:
        replace_field(background, "m_Sprite", presentation.background_sprite)

    icon_object = descendant_with_component(
        root_transform.file_id,
        "ItemIcon_",
        "UnityEngine.UI::UnityEngine.UI.Image",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    name_object = descendant_with_component(
        root_transform.file_id,
        "ItemName_",
        "  m_text:",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    price_object = descendant_with_component(
        root_transform.file_id,
        "ItemPrice_",
        "  m_text:",
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    price_root = descendant_with_component(
        root_transform.file_id,
        "ItemPrice_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    lock_object = descendant_with_component(
        root_transform.file_id,
        "ItemLock_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    check_object = descendant_with_component(
        root_transform.file_id,
        "ItemCheck_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )
    coin_object = descendant_with_component(
        root_transform.file_id,
        "coinIcon_",
        None,
        transforms,
        game_objects,
        game_object_by_transform,
        by_id,
    )

    icon = component_with_marker(icon_object, by_id, "UnityEngine.UI::UnityEngine.UI.Image") if icon_object else None
    item_name = component_with_marker(name_object, by_id, "  m_text:") if name_object else None
    price = component_with_marker(price_object, by_id, "  m_text:") if price_object else None
    if icon is not None:
        replace_field(icon, "m_Sprite", presentation.icon_sprite)
    if item_name is not None:
        replace_field(item_name, "m_text", presentation.item_name)
    if price is not None:
        replace_field(price, "m_text", presentation.price)
    if price_root is not None:
        price_root.set_active(presentation.price_active)
    if lock_object is not None:
        lock_object.set_active(presentation.lock_active)
    if check_object is not None:
        check_object.set_active(presentation.check_active)
    if coin_object is not None:
        numeric_price = bool(re.fullmatch(r"[\d,]+", presentation.price.strip()))
        coin_object.set_active(numeric_price and presentation.price_active)


def clone_card(
    source_documents: list[Document],
    source_root_game_object_id: int,
    presentation: CardPresentation,
    allocate_file_id,
) -> tuple[list[Document], int, int]:
    id_map = {document.file_id: allocate_file_id() for document in source_documents}
    clones: list[Document] = []
    for source in source_documents:
        text = source.text
        for old_id, new_id in id_map.items():
            text = re.sub(rf"(?<!\d){old_id}(?!\d)", str(new_id), text)
        clones.append(Document(source.type_id, id_map[source.file_id], text))

    by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, _ = build_maps(clones)
    root_game_object = game_objects[id_map[source_root_game_object_id]]
    root_transform = transform_by_game_object[root_game_object.file_id]
    apply_presentation(
        presentation,
        root_game_object,
        root_transform,
        by_id,
        transforms,
        game_objects,
        game_object_by_transform,
    )
    return clones, root_game_object.file_id, root_transform.file_id


def copy_grid_layout(
    source: Document,
    target: Document,
) -> None:
    scalar_fields = (
        "m_ChildAlignment",
        "m_StartCorner",
        "m_StartAxis",
        "m_CellSize",
        "m_Spacing",
        "m_Constraint",
        "m_ConstraintCount",
    )
    for field in scalar_fields:
        replace_field(target, field, serialized_value(source, field))

    padding_match = re.search(
        r"(?m)^  m_Padding:\r?\n(?:    m_Left: .*\r?\n    m_Right: .*\r?\n    m_Top: .*\r?\n    m_Bottom: .*)",
        source.text,
    )
    if padding_match is None:
        raise RuntimeError("Source GridLayoutGroup has no padding block.")
    target.text, count = re.subn(
        r"(?m)^  m_Padding:\r?\n(?:    m_Left: .*\r?\n    m_Right: .*\r?\n    m_Top: .*\r?\n    m_Bottom: .*)",
        padding_match.group(0),
        target.text,
        count=1,
    )
    if count != 1:
        raise RuntimeError(f"GridLayoutGroup {target.file_id} has no padding block.")


def configure_detail_layout(
    documents: list[Document],
    allocate_file_id,
) -> list[Document]:
    by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, names = build_maps(documents)
    type_row = names["Inventory_DetailTypeRow"]
    source_row = names["Inventory_DetailSourceRow"]
    description = names["Inventory_Description"]
    type_transform = transform_by_game_object[type_row.file_id]
    source_transform = transform_by_game_object[source_row.file_id]
    description_transform = transform_by_game_object[description.file_id]
    content_transform = transforms[father_id(description_transform)]
    content_object = game_objects[game_object_by_transform[content_transform.file_id]]
    expected_parent = content_transform.file_id
    if any(
        father_id(transform) != expected_parent
        for transform in (type_transform, source_transform, description_transform)
    ):
        raise RuntimeError("Detail rows and description must be direct children of Panel.")

    replace_field(content_transform, "m_AnchorMin", "{x: 0, y: 0.5}")
    replace_field(content_transform, "m_AnchorMax", "{x: 1, y: 0.5}")
    replace_field(content_transform, "m_Pivot", "{x: 0.5, y: 1}")
    replace_field(content_transform, "m_AnchoredPosition", "{x: 0, y: -15}")
    replace_field(content_transform, "m_SizeDelta", "{x: -65, y: 210}")

    layout = component_with_marker(content_object, by_id, "UnityEngine.UI::UnityEngine.UI.VerticalLayoutGroup")
    if layout is None:
        raise RuntimeError("Detail Panel has no VerticalLayoutGroup.")
    replace_field(layout, "m_ChildAlignment", "0")
    replace_field(layout, "m_Spacing", "5")
    replace_field(layout, "m_ChildForceExpandWidth", "1")
    replace_field(layout, "m_ChildForceExpandHeight", "0")
    replace_field(layout, "m_ChildControlWidth", "1")
    replace_field(layout, "m_ChildControlHeight", "1")

    fitter = component_with_marker(content_object, by_id, "UnityEngine.UI::UnityEngine.UI.ContentSizeFitter")
    if fitter is not None:
        replace_field(fitter, "m_HorizontalFit", "0")
        replace_field(fitter, "m_VerticalFit", "0")

    layout_source = component_with_marker(content_object, by_id, "UnityEngine.UI::UnityEngine.UI.LayoutElement")
    if layout_source is None:
        raise RuntimeError("Detail Panel has no LayoutElement source component.")

    new_components: list[Document] = []
    settings = (
        (type_row, 42, 42, 0),
        (source_row, 42, 42, 0),
        (description, 210, 210, 0),
    )
    for game_object, min_height, preferred_height, flexible_height in settings:
        element = component_with_marker(game_object, by_id, "UnityEngine.UI::UnityEngine.UI.LayoutElement")
        if element is None:
            component_id = allocate_file_id()
            text = re.sub(
                rf"(?<!\d){layout_source.file_id}(?!\d)",
                str(component_id),
                layout_source.text,
            )
            text = re.sub(
                rf"(?m)^  m_GameObject: \{{fileID: {content_object.file_id}\}}$",
                f"  m_GameObject: {{fileID: {game_object.file_id}}}",
                text,
                count=1,
            )
            element = Document(layout_source.type_id, component_id, text)
            append_component(game_object, component_id)
            new_components.append(element)
        replace_field(element, "m_MinHeight", str(min_height))
        replace_field(element, "m_PreferredHeight", str(preferred_height))
        replace_field(element, "m_FlexibleHeight", str(flexible_height))

    type_row.set_active(False)
    source_row.set_active(False)

    remaining = [
        child
        for child in content_transform.children
        if child not in (type_transform.file_id, source_transform.file_id, description_transform.file_id)
    ]
    content_transform.set_children(
        [type_transform.file_id, source_transform.file_id, description_transform.file_id] + remaining
    )
    return new_components


def finalize(text: str) -> str:
    prefix, documents = parse(text)
    by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, names = build_maps(documents)
    source_game_object = names.get(SOURCE_CARD_NAME)
    if source_game_object is None:
        raise RuntimeError(f"{SOURCE_CARD_NAME} was not found.")
    source_transform = transform_by_game_object[source_game_object.file_id]
    source_ids = subtree_ids(
        source_transform.file_id,
        transforms,
        game_objects,
        game_object_by_transform,
    )
    source_documents = [document for document in documents if document.file_id in source_ids]

    targets = [
        game_object
        for game_object in game_objects.values()
        if game_object.name == TEMPLATE_NAME
        or ((game_object.name or "").startswith(PREVIEW_PREFIX) and game_object.file_id != source_game_object.file_id)
    ]
    presentations = [
        capture_presentation(
            target,
            by_id,
            transforms,
            transform_by_game_object,
            game_objects,
            game_object_by_transform,
        )
        for target in targets
    ]
    old_template = next(target for target in targets if target.name == TEMPLATE_NAME)

    remove_ids: set[int] = set()
    roots_by_parent: dict[int, list[int]] = {}
    for target in targets:
        root = transform_by_game_object[target.file_id]
        remove_ids.update(subtree_ids(root.file_id, transforms, game_objects, game_object_by_transform))
        roots_by_parent.setdefault(father_id(root), []).append(root.file_id)

    documents = [document for document in documents if document.file_id not in remove_ids]
    used_ids = {document.file_id for document in documents}
    next_file_id = FIRST_FILE_ID

    def allocate_file_id() -> int:
        nonlocal next_file_id
        while next_file_id in used_ids:
            next_file_id -= 1
        result = next_file_id
        used_ids.add(result)
        next_file_id -= 1
        return result

    clones: list[Document] = []
    replacement_roots: dict[int, int] = {}
    new_template_id = 0
    for presentation, target in zip(presentations, targets):
        target_transform = transform_by_game_object[target.file_id]
        card_documents, new_game_object_id, new_transform_id = clone_card(
            source_documents,
            source_game_object.file_id,
            presentation,
            allocate_file_id,
        )
        clones.extend(card_documents)
        replacement_roots[target_transform.file_id] = new_transform_id
        if presentation.is_template:
            new_template_id = new_game_object_id

    _, retained_game_objects, retained_transforms, _, _, _ = build_maps(documents)
    for parent_id, old_roots in roots_by_parent.items():
        parent = retained_transforms[parent_id]
        parent.set_children(
            [replacement_roots.get(child, child) for child in parent.children if child not in old_roots]
            + [replacement_roots[child] for child in old_roots]
        )

    if new_template_id == 0:
        raise RuntimeError("The runtime item template was not cloned.")
    for document in documents:
        if f"_itemTemplate: {{fileID: {old_template.file_id}}}" in document.text:
            document.text = document.text.replace(
                f"_itemTemplate: {{fileID: {old_template.file_id}}}",
                f"_itemTemplate: {{fileID: {new_template_id}}}",
            )

    documents.extend(clones)
    by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, names = build_maps(documents)
    source_parent = transforms[father_id(transform_by_game_object[source_game_object.file_id])]
    source_parent_object = game_objects[game_object_by_transform[source_parent.file_id]]
    source_grid = component_with_marker(
        source_parent_object,
        by_id,
        "UnityEngine.UI::UnityEngine.UI.GridLayoutGroup",
    )
    if source_grid is None:
        raise RuntimeError("The source card parent has no GridLayoutGroup.")
    for game_object in game_objects.values():
        if game_object.name != "Items":
            continue
        grid = component_with_marker(game_object, by_id, "UnityEngine.UI::UnityEngine.UI.GridLayoutGroup")
        if grid is not None:
            copy_grid_layout(source_grid, grid)

    documents.extend(configure_detail_layout(documents, allocate_file_id))
    result = prefix + "".join(document.text for document in documents)
    validate(result)
    return result


def topology_signature(
    root: Document,
    transforms: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
    by_id: dict[int, Document],
) -> tuple[tuple[int, tuple[int, ...]], ...]:
    signature: list[tuple[int, tuple[int, ...]]] = []

    def visit(transform_id: int, depth: int) -> None:
        game_object = game_objects[game_object_by_transform[transform_id]]
        signature.append((depth, tuple(by_id[component].type_id for component in game_object.component_ids)))
        for child in transforms[transform_id].children:
            visit(child, depth + 1)

    visit(root.file_id, 0)
    return tuple(signature)


def validate(text: str) -> None:
    _, documents = parse(text)
    ids = [document.file_id for document in documents]
    if len(ids) != len(set(ids)):
        raise RuntimeError("Final Inventory prefab contains duplicate file IDs.")
    by_id, game_objects, transforms, transform_by_game_object, game_object_by_transform, names = build_maps(documents)
    source = transform_by_game_object[names[SOURCE_CARD_NAME].file_id]
    expected = topology_signature(source, transforms, game_objects, game_object_by_transform, by_id)
    cards = [
        game_object
        for game_object in game_objects.values()
        if game_object.name == TEMPLATE_NAME or (game_object.name or "").startswith(PREVIEW_PREFIX)
    ]
    for card in cards:
        actual = topology_signature(
            transform_by_game_object[card.file_id],
            transforms,
            game_objects,
            game_object_by_transform,
            by_id,
        )
        if actual != expected:
            raise RuntimeError(f"{card.name} does not match {SOURCE_CARD_NAME} topology.")

    description_transform = transform_by_game_object[names["Inventory_Description"].file_id]
    content_transform = transforms[father_id(description_transform)]
    direct_names = [game_objects[game_object_by_transform[child]].name for child in content_transform.children]
    expected_detail = ["Inventory_DetailTypeRow", "Inventory_DetailSourceRow", "Inventory_Description"]
    if direct_names[:3] != expected_detail:
        raise RuntimeError(f"Detail layout order is invalid: {direct_names[:3]}")
    for detail_name in expected_detail:
        if component_with_marker(names[detail_name], by_id, "UnityEngine.UI::UnityEngine.UI.LayoutElement") is None:
            raise RuntimeError(f"{detail_name} has no LayoutElement.")

    rarity_backgrounds = [
        game_object
        for game_object in game_objects.values()
        if game_object.name == "Inventory_RarityBackground"
    ]
    if len(rarity_backgrounds) != 1:
        raise RuntimeError(
            f"Expected one Inventory_RarityBackground but found {len(rarity_backgrounds)}."
        )


def main() -> None:
    source = PREFAB.read_text(encoding="utf-8")
    result = finalize(source)
    if result == source:
        print("PawArenaCanvas Inventory layout is already finalized.")
        return
    BACKUP.parent.mkdir(parents=True, exist_ok=True)
    if not BACKUP.exists():
        shutil.copy2(PREFAB, BACKUP)
    PREFAB.write_text(result, encoding="utf-8", newline="\n")
    print(f"Finalized Inventory prefab: {PREFAB}")
    print(f"Backup: {BACKUP}")


if __name__ == "__main__":
    main()
