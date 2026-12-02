"""Compact the existing lobby currency rows without moving their screen anchor."""

from __future__ import annotations

import argparse
import re
from pathlib import Path

from apply_lobby_remake import hierarchy, parse
from audit_unity_prefab import Doc


TMP_SCRIPT_GUID = "f4688fdb7df04437aeb418b961361dc5"
TEXT_COLORS = {
    "HUD_CandyText": ("{r: 1, g: 0.67058825, b: 0.40784314, a: 1}", 4285049855),
    "HUD_CoinText": ("{r: 1, g: 0.827451, b: 0.25882354, a: 1}", 4282569727),
}


LAYOUT = {
    "HUD_CurrencyPanel": (None, "{x: 232, y: 112}"),
    "HUD_CandyBG": ("{x: 0, y: 28}", "{x: 224, y: 48}"),
    "HUD_CoinBG": ("{x: 0, y: -28}", "{x: 224, y: 48}"),
    "HUD_CandyIcon": ("{x: -88, y: 0}", "{x: 42, y: 42}"),
    "HUD_CoinIcon": ("{x: -88, y: 0}", "{x: 42, y: 42}"),
    "HUD_CandyText": ("{x: -10, y: 0}", "{x: 112, y: 38}"),
    "HUD_CoinText": ("{x: -10, y: 0}", "{x: 112, y: 38}"),
    "HUD_AddCandy": ("{x: 88, y: 0}", "{x: 40, y: 40}"),
    "HUD_AddCoins": ("{x: 88, y: 0}", "{x: 40, y: 40}"),
}


def set_line(body: str, key: str, value: str) -> str:
    updated, count = re.subn(rf"^  {re.escape(key)}: .*?$", f"  {key}: {value}", body, count=1, flags=re.MULTILINE)
    if count != 1:
        raise RuntimeError(f"Expected one {key} field")
    return updated


def replace_doc(text: str, doc: Doc, body: str) -> str:
    header_end = text.find("\n", doc.start) + 1
    return text[:header_end] + body.lstrip("\n") + text[doc.end:]


def apply(prefab: Path) -> None:
    text = prefab.read_text(encoding="utf-8")
    docs = parse(text)
    game_objects, paths = hierarchy(docs)
    targets = {}

    for game_object, (name, components) in game_objects.items():
        if name not in LAYOUT or "/HUDRoot/HUD_CurrencyPanel" not in paths[game_object]:
            continue
        rect = next((docs[item] for item in components if item in docs and docs[item].class_id == 224), None)
        if rect is not None:
            targets[name] = rect

    missing = sorted(set(LAYOUT) - set(targets))
    if missing:
        raise RuntimeError(f"Currency RectTransform targets not found: {', '.join(missing)}")

    replacements = []
    for name, doc in targets.items():
        position, size = LAYOUT[name]
        body = doc.body
        if position is not None:
            body = set_line(body, "m_AnchoredPosition", position)
        body = set_line(body, "m_SizeDelta", size)
        header_end = text.find("\n", doc.start) + 1
        replacements.append((header_end, doc.end, body.lstrip("\n")))

    for game_object, (name, components) in game_objects.items():
        if name not in TEXT_COLORS:
            continue
        tmp = next(
            (
                docs[item]
                for item in components
                if item in docs and docs[item].class_id == 114 and TMP_SCRIPT_GUID in docs[item].body
            ),
            None,
        )
        if tmp is None:
            raise RuntimeError(f"Currency TMP target not found: {name}")
        color, color32 = TEXT_COLORS[name]
        body = set_line(tmp.body, "m_fontColor", color)
        body, count = re.subn(
            r"(^  m_fontColor32:\n    serializedVersion: 2\n    rgba: )\d+$",
            rf"\g<1>{color32}",
            body,
            count=1,
            flags=re.MULTILINE,
        )
        if count != 1:
            raise RuntimeError(f"Currency TMP Color32 field not found: {name}")
        header_end = text.find("\n", tmp.start) + 1
        replacements.append((header_end, tmp.end, body.lstrip("\n")))

    for start, end, body in sorted(replacements, reverse=True):
        text = text[:start] + body + text[end:]

    prefab.write_text(text, encoding="utf-8", newline="\n")
    print(f"CURRENCY_COMPACT_LAYOUT_APPLIED targets={len(targets)} text=original-gold")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    apply(Path(args.prefab))
