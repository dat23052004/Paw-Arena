"""Apply the generated lobby sprites to the existing PawArenaCanvas prefab.

This intentionally changes Image presentation only. Buttons, TMP labels, runtime view
components, UnityEvents and serialized service references remain untouched.
"""

from __future__ import annotations

import argparse
import hashlib
import re
from pathlib import Path

from audit_unity_prefab import Doc, field, parse, reference


IMAGE_SCRIPT_GUID = "fe87c0e1cc204ed48ad3b37840f39efc"

# object name: (asset relative to sprite root, Image type, preserve aspect, 9-slice border)
MAPPINGS = {
    "Nav_Shop": ("Menu/Remade/ColorVariants/Yellow.png", 0, 0, (0, 0, 0, 0)),
    "Nav_ShopIcon": ("Menu/Shop/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Inventory": ("Menu/Remade/ColorVariants/Purple.png", 0, 0, (0, 0, 0, 0)),
    "Nav_InventoryIcon": ("Menu/Inventory/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Emotes": ("Menu/Remade/ColorVariants/Pink.png", 0, 0, (0, 0, 0, 0)),
    "Nav_EmotesIcon": ("Menu/Emote/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Event": ("Menu/Remade/ColorVariants/Orange.png", 0, 0, (0, 0, 0, 0)),
    "Nav_EventIcon": ("Menu/Horseman/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Ranked": ("Menu/Remade/ColorVariants/Blue.png", 0, 0, (0, 0, 0, 0)),
    "Nav_Trading": ("Menu/Remade/ColorVariants/Cyan.png", 0, 0, (0, 0, 0, 0)),
    "Nav_Rewards": ("TopBar/Gift/BG.png", 0, 0, (0, 0, 0, 0)),
    "Nav_RewardsIcon": ("TopBar/Gift/RewardGift_Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Stats": ("TopBar/Stats/BG.png", 0, 0, (0, 0, 0, 0)),
    "Nav_StatsIcon": ("TopBar/Stats/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Settings": ("TopBar/Settings/BG.png", 0, 0, (0, 0, 0, 0)),
    "Nav_SettingsIcon": ("TopBar/Settings/Icon.png", 0, 1, (0, 0, 0, 0)),
    "Nav_Notifications": ("TopBar/Chat/BG.png", 0, 0, (0, 0, 0, 0)),
    "Nav_NotificationsIcon": ("TopBar/Chat/Icon.png", 0, 1, (0, 0, 0, 0)),
    "HUD_CandyBG": ("Currency/Remade/Bar_BG.png", 1, 0, (32, 20, 32, 20)),
    "HUD_CandyIcon": ("Currency/Remade/Stars_Icon.png", 0, 1, (0, 0, 0, 0)),
    "HUD_CoinBG": ("Currency/Remade/Bar_BG.png", 1, 0, (32, 20, 32, 20)),
    "HUD_CoinIcon": ("Currency/Remade/PawCoin_Icon.png", 0, 1, (0, 0, 0, 0)),
    "HUD_AddCandy": ("Currency/Remade/Plus_Button.png", 0, 1, (0, 0, 0, 0)),
    "HUD_AddCoins": ("Currency/Remade/Plus_Button.png", 0, 1, (0, 0, 0, 0)),
    "QuestRow_0": ("DailyQuests/BlueRow_BG.png", 1, 0, (28, 18, 28, 18)),
    "QuestRow_1": ("DailyQuests/GoldRow_BG.png", 1, 0, (28, 18, 28, 18)),
    "QuestRow_2": ("DailyQuests/PinkRow_BG.png", 1, 0, (28, 18, 28, 18)),
    "Control_PunchKey": ("Controls/Remade/Mouse_Button_BG.png", 0, 1, (0, 0, 0, 0)),
    "Control_GrabKey": ("Controls/Remade/Mouse_Right_Button_BG.png", 0, 1, (0, 0, 0, 0)),
    "Control_LiftKey": ("Controls/Remade/Keyboard_Key_BG.png", 0, 1, (0, 0, 0, 0)),
    "Control_JumpKey": ("Controls/Remade/Keyboard_Key_BG.png", 0, 1, (0, 0, 0, 0)),
}

TRANSPARENT_IMAGES = {"HUD_LeftNav", "HUD_Quests"}


def deterministic_guid(relative_path: str) -> str:
    return hashlib.md5(f"paw-arena-catbattle-lobby:{relative_path.lower()}".encode("utf-8")).hexdigest()


def texture_meta(guid: str, border: tuple[int, int, int, int], max_size: int) -> str:
    sprite_id = hashlib.md5(f"{guid}:sprite".encode("utf-8")).hexdigest()
    left, bottom, right, top = border
    return f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def hierarchy(docs: dict[int, Doc]) -> tuple[dict[int, tuple[str, list[int]]], dict[int, str]]:
    game_objects: dict[int, tuple[str, list[int]]] = {}
    transform_to_game_object: dict[int, int] = {}
    parent_transform: dict[int, int] = {}
    for doc in docs.values():
        if doc.class_id == 1:
            name = field(doc.body, "m_Name") or "<unnamed>"
            components = [int(value) for value in re.findall(r"component: \{fileID: (-?\d+)\}", doc.body)]
            game_objects[doc.file_id] = (name, components)
        elif doc.class_id in (4, 224):
            game_object = reference(doc.body, "m_GameObject")
            if game_object is not None:
                transform_to_game_object[doc.file_id] = game_object
                parent_transform[doc.file_id] = reference(doc.body, "m_Father") or 0
    game_object_to_transform = {game_object: transform for transform, game_object in transform_to_game_object.items()}

    def resolve_path(game_object: int) -> str:
        parts: list[str] = []
        current = game_object
        visited: set[int] = set()
        while current and current not in visited:
            visited.add(current)
            parts.append(game_objects.get(current, (str(current), []))[0])
            transform = game_object_to_transform.get(current, 0)
            current = transform_to_game_object.get(parent_transform.get(transform, 0), 0)
        return "/".join(reversed(parts))

    return game_objects, {game_object: resolve_path(game_object) for game_object in game_objects}


def replace_image(doc: Doc, guid: str, image_type: int, preserve_aspect: int, transparent: bool = False) -> str:
    body = doc.body
    if transparent:
        body = re.sub(r"^  m_Color: \{[^\n]+\}$", "  m_Color: {r: 1, g: 1, b: 1, a: 0}", body, count=1, flags=re.MULTILINE)
        return body
    body = re.sub(
        r"^  m_Sprite: \{[^\n]+\}$",
        f"  m_Sprite: {{fileID: 21300000, guid: {guid}, type: 3}}",
        body,
        count=1,
        flags=re.MULTILINE,
    )
    body = re.sub(r"^  m_Color: \{[^\n]+\}$", "  m_Color: {r: 1, g: 1, b: 1, a: 1}", body, count=1, flags=re.MULTILINE)
    body = re.sub(r"^  m_Type: \d+$", f"  m_Type: {image_type}", body, count=1, flags=re.MULTILINE)
    body = re.sub(r"^  m_PreserveAspect: \d+$", f"  m_PreserveAspect: {preserve_aspect}", body, count=1, flags=re.MULTILINE)
    return body


def apply(prefab: Path, sprite_root: Path) -> None:
    text = prefab.read_text(encoding="utf-8")
    docs = parse(text)
    game_objects, paths = hierarchy(docs)
    targets: dict[str, tuple[int, Doc]] = {}
    for game_object, (name, components) in game_objects.items():
        if "/HUDRoot/" not in paths[game_object]:
            continue
        for component in components:
            doc = docs.get(component)
            if doc is None or doc.class_id != 114 or IMAGE_SCRIPT_GUID not in doc.body:
                continue
            if name in MAPPINGS or name in TRANSPARENT_IMAGES:
                targets[name] = (component, doc)

    missing = sorted((set(MAPPINGS) | TRANSPARENT_IMAGES) - set(targets))
    if missing:
        raise RuntimeError(f"Lobby Image targets not found: {', '.join(missing)}")

    replacements: list[tuple[int, int, str]] = []
    for name, (_, doc) in targets.items():
        if name in TRANSPARENT_IMAGES:
            body = replace_image(doc, "", 0, 0, transparent=True)
        else:
            relative, image_type, preserve_aspect, border = MAPPINGS[name]
            asset_path = sprite_root / relative
            if not asset_path.exists():
                raise FileNotFoundError(asset_path)
            guid = deterministic_guid(relative)
            max_size = 1024 if max(asset_path.stat().st_size, 0) > 500_000 else 512
            asset_path.with_suffix(asset_path.suffix + ".meta").write_text(
                texture_meta(guid, border, max_size), encoding="utf-8", newline="\n"
            )
            body = replace_image(doc, guid, image_type, preserve_aspect)
        header_end = text.find("\n", doc.start) + 1
        replacements.append((header_end, doc.end, body.lstrip("\n")))

    for start, end, body in sorted(replacements, reverse=True):
        text = text[:start] + body + text[end:]
    text = re.sub(r"(--- !u!114 &-?\d+\n)\n(MonoBehaviour:)", r"\1\2", text)
    prefab.write_text(text, encoding="utf-8", newline="\n")
    print(f"UPDATED_PREFAB={prefab}")
    print(f"UPDATED_IMAGES={len(targets)}")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefab", required=True)
    parser.add_argument("--sprite-root", required=True)
    return parser.parse_args()


if __name__ == "__main__":
    args = parse_args()
    apply(Path(args.prefab), Path(args.sprite_root))
