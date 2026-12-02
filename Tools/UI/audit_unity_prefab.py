"""Read-only Unity text-prefab hierarchy auditor used when the Editor is already open."""

from __future__ import annotations

import argparse
import re
from dataclasses import dataclass
from pathlib import Path


DOCUMENT = re.compile(r"^--- !u!(?P<class_id>\d+) &(?P<file_id>-?\d+)\s*$", re.MULTILINE)


@dataclass
class Doc:
    class_id: int
    file_id: int
    body: str
    start: int
    end: int


def field(body: str, name: str) -> str | None:
    match = re.search(rf"^  {re.escape(name)}: (.+)$", body, re.MULTILINE)
    return match.group(1).strip() if match else None


def reference(body: str, name: str) -> int | None:
    value = field(body, name)
    if value is None:
        return None
    match = re.search(r"fileID: (-?\d+)", value)
    return int(match.group(1)) if match else None


def parse(text: str) -> dict[int, Doc]:
    matches = list(DOCUMENT.finditer(text))
    docs: dict[int, Doc] = {}
    for index, match in enumerate(matches):
        start = match.start()
        end = matches[index + 1].start() if index + 1 < len(matches) else len(text)
        file_id = int(match.group("file_id"))
        docs[file_id] = Doc(int(match.group("class_id")), file_id, text[match.end():end], start, end)
    return docs


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefab")
    parser.add_argument("--match", default=r"^(HUD|Nav_|Quest|Control_|Friend)")
    args = parser.parse_args()

    text = Path(args.prefab).read_text(encoding="utf-8")
    docs = parse(text)
    game_objects: dict[int, tuple[str, list[int]]] = {}
    component_to_game_object: dict[int, int] = {}
    transform_to_game_object: dict[int, int] = {}
    parent_transform: dict[int, int] = {}

    for doc in docs.values():
        if doc.class_id != 1:
            continue
        name = field(doc.body, "m_Name") or "<unnamed>"
        components = [int(value) for value in re.findall(r"component: \{fileID: (-?\d+)\}", doc.body)]
        game_objects[doc.file_id] = (name, components)
        for component in components:
            component_to_game_object[component] = doc.file_id

    for doc in docs.values():
        if doc.class_id not in (4, 224):
            continue
        game_object = reference(doc.body, "m_GameObject")
        father = reference(doc.body, "m_Father") or 0
        if game_object is not None:
            transform_to_game_object[doc.file_id] = game_object
            parent_transform[doc.file_id] = father

    game_object_to_transform = {game_object: transform for transform, game_object in transform_to_game_object.items()}

    def path_for(game_object: int) -> str:
        names: list[str] = []
        current_game_object = game_object
        visited: set[int] = set()
        while current_game_object and current_game_object not in visited:
            visited.add(current_game_object)
            names.append(game_objects.get(current_game_object, (str(current_game_object), []))[0])
            transform = game_object_to_transform.get(current_game_object)
            father = parent_transform.get(transform or 0, 0)
            current_game_object = transform_to_game_object.get(father, 0)
        return "/".join(reversed(names))

    pattern = re.compile(args.match, re.IGNORECASE)
    for game_object, (name, components) in sorted(game_objects.items(), key=lambda item: path_for(item[0])):
        if not pattern.search(name):
            continue
        print(f"PATH={path_for(game_object)} GO={game_object}")
        for component in components:
            doc = docs.get(component)
            if doc is None:
                continue
            script = field(doc.body, "m_Script") or ""
            sprite = field(doc.body, "m_Sprite") or ""
            color = field(doc.body, "m_Color") or ""
            print(f"  COMPONENT={component} CLASS={doc.class_id} SCRIPT={script} SPRITE={sprite} COLOR={color}")


if __name__ == "__main__":
    main()
