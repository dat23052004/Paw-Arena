"""Add editor-visible sample cards to the canonical Inventory prefab hierarchy.

The cards are cloned from InventoryItemTemplate so designers can tune each
GridLayoutGroup in Prefab Mode. Runtime code hides every PreviewItem_* card
before the inventory is rendered from live data.
"""

from __future__ import annotations

import re
import shutil
from dataclasses import dataclass
from pathlib import Path

from migrate_inventory_prefab import (
    Document,
    build_maps,
    parse,
    subtree_ids,
)


PROJECT_ROOT = Path(__file__).resolve().parents[2]
PREFAB = PROJECT_ROOT / "Assets/_Project/Prefabs/UI/PawArenaUI/PawArenaCanvas.prefab"
BACKUP = PROJECT_ROOT / "Artifacts/PawArenaCanvas.before_inventory_preview_items.prefab"
PREVIEW_PREFIX = "PreviewItem_"
FIRST_PREVIEW_FILE_ID = 9_100_000_000_000_000_000


@dataclass(frozen=True)
class Sample:
    asset: str
    acquisition: str = ""
    rarity: int | None = None


SAMPLES: tuple[tuple[tuple[Sample, ...], tuple[Sample, ...]], ...] = (
    (
        (
            Sample("CatSkins/Skin_Ginger.asset"),
            Sample("CatSkins/Skin_Pumpkin.asset"),
            Sample("CatSkins/Skin_Black_Widow.asset"),
        ),
        (
            Sample("CatSkins/Skin_Grey.asset", "250"),
            Sample("CatSkins/Skin_White.asset", "750"),
            Sample("CatSkins/Skin_Calico.asset", "2,000"),
            Sample("CatSkins/Skin_Tuxedo.asset", "Pack"),
            Sample("CatSkins/Skin_Snow_Leopard.asset", "Eggs"),
            Sample("CatSkins/Skin_Geode.asset", "12,000"),
        ),
    ),
    (
        (
            Sample("Abilities/Ability_Dash.asset"),
            Sample("Abilities/Ability_Nine_Lives.asset"),
        ),
        (
            Sample("Abilities/Ability_Pounce.asset", "750"),
            Sample("Abilities/Ability_Anchor.asset", "2,000"),
            Sample("Abilities/Ability_Stomp.asset", "2,000"),
            Sample("Abilities/Ability_Fury.asset", "5,000"),
            Sample("Abilities/Ability_Fury.asset", "Pack", 2),
            Sample("Abilities/Ability_Nine_Lives.asset", "Eggs", 1),
        ),
    ),
    (
        (
            Sample("CatGear/Gear_Hachimaki.asset"),
            Sample("CatGear/Gear_Topknot.asset"),
        ),
        (
            Sample("CatGear/Gear_Black_Mawashi.asset", "750"),
            Sample("CatGear/Gear_Indigo_Mawashi.asset", "2,000"),
            Sample("CatGear/Gear_Crimson_Mawashi.asset", "2,000"),
            Sample("CatGear/Gear_Gyoji_Fan.asset", "5,000"),
            Sample("CatGear/Gear_Kesho_Mawashi.asset", "Pack"),
            Sample("CatGear/Gear_Yokozuna_Rope.asset", "Eggs"),
        ),
    ),
    (
        (
            Sample("Effects/Effect_Confetti.asset"),
            Sample("Effects/Effect_Dizzy_Stars.asset"),
            Sample("Effects/Effect_Sparks.asset"),
        ),
        (
            Sample("Effects/Effect_Paw_Prints.asset", "200"),
            Sample("Effects/Effect_Fish_Bones.asset", "300"),
            Sample("Effects/Effect_Fireworks.asset", "2,000"),
            Sample("Effects/Effect_Dust_Puffs.asset", "Pack"),
            Sample("Effects/Effect_Poof.asset", "Eggs"),
        ),
    ),
    (
        (
            Sample("Emotes/Emote_Wave.asset"),
            Sample("Emotes/Emote_Stretch.asset"),
        ),
        (
            Sample("Emotes/Emote_Lick_Paw.asset", "750"),
            Sample("Emotes/Emote_Nap_Attack.asset", "2,000"),
            Sample("Emotes/Emote_Tea_Ceremony.asset", "2,000"),
            Sample("Emotes/Emote_Beam_Me_Up.asset", "Pack"),
            Sample("Emotes/Emote_Nine_Lives.asset", "Eggs"),
        ),
    ),
)


RARITY_CARDS = (
    "ItemCard_Common.png",
    "ItemCard_Uncommon.png",
    "ItemCard_Rare.png",
    "ItemCard_Epic.png",
    "ItemCard_Legendary.png",
)


def direct_child(
    parent_transform: Document,
    name: str,
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
    transform_by_game_object: dict[int, Document],
) -> Document:
    for child_transform_id in parent_transform.children:
        child_game_object = game_objects[game_object_by_transform[child_transform_id]]
        if child_game_object.name == name:
            return transform_by_game_object[child_game_object.file_id]
    raise RuntimeError(f"{name} was not found directly under transform {parent_transform.file_id}.")


def set_children(document: Document, children: list[int]) -> None:
    replacement = "  m_Children:\n" + "".join(
        f"  - {{fileID: {child}}}\n" for child in children
    )
    document.text, count = re.subn(
        r"(?m)^  m_Children: \[\]\r?$|^  m_Children:\r?\n(?:  - \{fileID: \d+\}\r?\n)*",
        replacement,
        document.text,
        count=1,
    )
    if count != 1:
        raise RuntimeError(f"Transform {document.file_id} has no m_Children section.")


def inventory_items_transform(
    page_index: int,
    section_name: str,
    game_objects: dict[int, Document],
    transform_by_game_object: dict[int, Document],
    game_object_by_transform: dict[int, int],
    names: dict[str, Document],
) -> Document:
    page = names[f"InvPage_{page_index}"]
    node = transform_by_game_object[page.file_id]
    for child_name in ("InventoryScroll", "Viewport", "Content", section_name, "Items"):
        node = direct_child(
            node,
            child_name,
            game_objects,
            game_object_by_transform,
            transform_by_game_object,
        )
    return node


def asset_info(relative_path: str) -> tuple[str, int, str]:
    path = PROJECT_ROOT / "Assets/_Project/ScriptableObjects/Inventory" / relative_path
    text = path.read_text(encoding="utf-8")
    display_name = required_value(text, "_displayName")
    rarity = int(required_value(text, "_rarity"))
    sprite = object_reference(text, "_icon")
    if sprite.startswith("{fileID: 0}"):
        item_id = required_value(text, "_itemId")
        icon_folder = PROJECT_ROOT / "Assets/Plugins/PawArenaUI/Sprites/Icons"
        authored_icon = (
            icon_folder / f"{item_id}.png"
        )
        if not authored_icon.exists() and relative_path.startswith("CatSkins/"):
            authored_icon = icon_folder / "icon_avatar.png"
        elif not authored_icon.exists() and relative_path.startswith("CatGear/"):
            authored_icon = icon_folder / "icon_headband.png"
        elif not authored_icon.exists() and "nine_lives" in item_id:
            authored_icon = icon_folder / "icon_ninelives.png"
        if authored_icon.exists():
            sprite = (
                f"{{fileID: 21300000, guid: {meta_guid(authored_icon)}, type: 3}}"
            )
    return display_name, rarity, sprite


def required_value(text: str, field: str) -> str:
    match = re.search(rf"(?m)^  {re.escape(field)}: (.*)$", text)
    if not match:
        raise RuntimeError(f"{field} was not found in an inventory definition.")
    return match.group(1)


def object_reference(text: str, field: str) -> str:
    match = re.search(rf"(?m)^  {re.escape(field)}: (\{{.*\}})$", text)
    return match.group(1) if match else "{fileID: 0}"


def meta_guid(path: Path) -> str:
    text = Path(str(path) + ".meta").read_text(encoding="utf-8")
    match = re.search(r"(?m)^guid: ([0-9a-f]+)$", text)
    if not match:
        raise RuntimeError(f"Unity GUID was not found for {path}.")
    return match.group(1)


def set_text(document: Document, value: str) -> None:
    document.text, count = re.subn(
        r"(?m)^  m_text:.*$",
        f"  m_text: {value}",
        document.text,
        count=1,
    )
    if count != 1:
        raise RuntimeError(f"TMP text field was not found in component {document.file_id}.")


def set_sprite(document: Document, sprite_reference: str) -> None:
    document.text, count = re.subn(
        r"(?m)^  m_Sprite: \{.*\}$",
        f"  m_Sprite: {sprite_reference}",
        document.text,
        count=1,
    )
    if count != 1:
        raise RuntimeError(f"Image sprite field was not found in component {document.file_id}.")


def component(
    game_object: Document,
    by_id: dict[int, Document],
    marker: str,
) -> Document:
    for component_id in game_object.component_ids:
        candidate = by_id[component_id]
        if marker in candidate.text:
            return candidate
    raise RuntimeError(f"{marker} component was not found on {game_object.name}.")


def descendant_game_object(
    root_transform: Document,
    prefix: str,
    transforms: dict[int, Document],
    game_objects: dict[int, Document],
    game_object_by_transform: dict[int, int],
) -> Document:
    pending = list(root_transform.children)
    while pending:
        transform = transforms[pending.pop()]
        game_object = game_objects[game_object_by_transform[transform.file_id]]
        if (game_object.name or "").startswith(prefix):
            return game_object
        pending.extend(transform.children)
    raise RuntimeError(f"Template descendant with prefix {prefix} was not found.")


def clone_sample(
    template_documents: list[Document],
    template_root_game_object_id: int,
    target_parent_transform_id: int,
    sample: Sample,
    page_index: int,
    section_name: str,
    item_index: int,
    equipped: bool,
    allocate_file_id,
) -> tuple[list[Document], int]:
    id_map = {document.file_id: allocate_file_id() for document in template_documents}
    cloned_documents: list[Document] = []
    for source in template_documents:
        text = source.text
        for old_id, new_id in id_map.items():
            text = re.sub(rf"(?<!\d){old_id}(?!\d)", str(new_id), text)
        cloned_documents.append(Document(source.type_id, id_map[source.file_id], text))

    (
        by_id,
        game_objects,
        transforms,
        transform_by_game_object,
        game_object_by_transform,
        _,
    ) = build_maps(cloned_documents)
    root_game_object = game_objects[id_map[template_root_game_object_id]]
    root_transform = transform_by_game_object[root_game_object.file_id]
    root_game_object.set_name(
        f"{PREVIEW_PREFIX}{page_index}_{section_name}_{item_index:02d}"
    )
    root_game_object.set_active(True)
    root_transform.set_father(target_parent_transform_id)
    root_transform.text = re.sub(
        r"(?m)^  m_AnchoredPosition: \{.*\}$",
        "  m_AnchoredPosition: {x: 0, y: 0}",
        root_transform.text,
        count=1,
    )

    display_name, asset_rarity, icon_reference = asset_info(sample.asset)
    rarity = asset_rarity if sample.rarity is None else sample.rarity
    rarity_path = (
        PROJECT_ROOT
        / "Assets/_Project/Sprites/UI/Inventory_Refresh"
        / RARITY_CARDS[max(0, min(rarity, len(RARITY_CARDS) - 1))]
    )
    rarity_reference = (
        f"{{fileID: 21300000, guid: {meta_guid(rarity_path)}, type: 3}}"
    )
    set_sprite(
        component(
            root_game_object,
            by_id,
            "m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image",
        ),
        rarity_reference,
    )

    name_object = descendant_game_object(
        root_transform, "ItemName_", transforms, game_objects, game_object_by_transform
    )
    price_object = descendant_game_object(
        root_transform, "ItemPrice_", transforms, game_objects, game_object_by_transform
    )
    icon_object = descendant_game_object(
        root_transform, "ItemIcon_", transforms, game_objects, game_object_by_transform
    )
    lock_object = descendant_game_object(
        root_transform, "ItemLock_", transforms, game_objects, game_object_by_transform
    )
    check_object = descendant_game_object(
        root_transform, "ItemCheck_", transforms, game_objects, game_object_by_transform
    )

    set_text(component(name_object, by_id, "  m_text:"), display_name)
    set_text(component(price_object, by_id, "  m_text:"), sample.acquisition)
    if not icon_reference.startswith("{fileID: 0}"):
        set_sprite(
            component(
                icon_object,
                by_id,
                "m_EditorClassIdentifier: UnityEngine.UI::UnityEngine.UI.Image",
            ),
            icon_reference,
        )

    is_owned = section_name == "Owned"
    price_object.set_active(not is_owned)
    lock_object.set_active(not is_owned)
    check_object.set_active(is_owned and equipped)
    return cloned_documents, root_transform.file_id


def add_preview_items(text: str) -> str:
    prefix, documents = parse(text)
    (
        _,
        game_objects,
        transforms,
        transform_by_game_object,
        game_object_by_transform,
        names,
    ) = build_maps(documents)

    remove_ids: set[int] = set()
    for game_object in game_objects.values():
        if (game_object.name or "").startswith(PREVIEW_PREFIX):
            root = transform_by_game_object[game_object.file_id]
            remove_ids.update(
                subtree_ids(root.file_id, transforms, game_objects, game_object_by_transform)
            )
    if remove_ids:
        for transform in transforms.values():
            retained = [child for child in transform.children if child not in remove_ids]
            if retained != transform.children:
                set_children(transform, retained)
        documents = [document for document in documents if document.file_id not in remove_ids]

    (
        _,
        game_objects,
        transforms,
        transform_by_game_object,
        game_object_by_transform,
        names,
    ) = build_maps(documents)
    template_game_object = names["InventoryItemTemplate"]
    template_transform = transform_by_game_object[template_game_object.file_id]
    template_ids = subtree_ids(
        template_transform.file_id,
        transforms,
        game_objects,
        game_object_by_transform,
    )
    template_documents = [document for document in documents if document.file_id in template_ids]

    used_ids = {document.file_id for document in documents}
    next_file_id = FIRST_PREVIEW_FILE_ID

    def allocate_file_id() -> int:
        nonlocal next_file_id
        while next_file_id in used_ids:
            next_file_id -= 1
        result = next_file_id
        used_ids.add(result)
        next_file_id -= 1
        return result

    new_documents: list[Document] = []
    for page_index, (owned_samples, unowned_samples) in enumerate(SAMPLES):
        for section_name, samples in (
            ("Owned", owned_samples),
            ("Unowned", unowned_samples),
        ):
            parent_transform = inventory_items_transform(
                page_index,
                section_name + "Group",
                game_objects,
                transform_by_game_object,
                game_object_by_transform,
                names,
            )
            preview_roots: list[int] = []
            for item_index, sample in enumerate(samples):
                clones, root_transform_id = clone_sample(
                    template_documents,
                    template_game_object.file_id,
                    parent_transform.file_id,
                    sample,
                    page_index,
                    section_name,
                    item_index,
                    equipped=item_index == 0,
                    allocate_file_id=allocate_file_id,
                )
                new_documents.extend(clones)
                preview_roots.append(root_transform_id)
            set_children(parent_transform, parent_transform.children + preview_roots)

    result = prefix + "".join(document.text for document in documents + new_documents)
    validate(result)
    return result


def validate(text: str) -> None:
    _, documents = parse(text)
    ids = [document.file_id for document in documents]
    if len(ids) != len(set(ids)):
        raise RuntimeError("Preview migration produced duplicate Unity file IDs.")

    _, game_objects, _, transform_by_game_object, game_object_by_transform, names = build_maps(documents)
    expected_count = sum(
        len(owned) + len(unowned) for owned, unowned in SAMPLES
    )
    previews = [
        game_object
        for game_object in game_objects.values()
        if (game_object.name or "").startswith(PREVIEW_PREFIX)
    ]
    if len(previews) != expected_count:
        raise RuntimeError(
            f"Expected {expected_count} preview items but found {len(previews)}."
        )

    for page_index, (owned_samples, unowned_samples) in enumerate(SAMPLES):
        for section_name, samples in (
            ("Owned", owned_samples),
            ("Unowned", unowned_samples),
        ):
            parent = inventory_items_transform(
                page_index,
                section_name + "Group",
                game_objects,
                transform_by_game_object,
                game_object_by_transform,
                names,
            )
            child_names = [
                game_objects[game_object_by_transform[child]].name
                for child in parent.children
            ]
            actual = [name for name in child_names if name.startswith(PREVIEW_PREFIX)]
            if len(actual) != len(samples):
                raise RuntimeError(
                    f"InvPage_{page_index}/{section_name} expected {len(samples)} "
                    f"preview items but found {len(actual)}."
                )


def main() -> None:
    source = PREFAB.read_text(encoding="utf-8")
    result = add_preview_items(source)
    if result == source:
        print("Inventory preview items are already current.")
        return

    BACKUP.parent.mkdir(parents=True, exist_ok=True)
    if not BACKUP.exists():
        shutil.copy2(PREFAB, BACKUP)
    PREFAB.write_text(result, encoding="utf-8", newline="\n")
    print(f"Added Inventory preview items: {PREFAB}")
    print(f"Backup: {BACKUP}")


if __name__ == "__main__":
    main()
