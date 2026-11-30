# CatBattle Lobby UI Sprite Kit

Generated from the supplied 1536x1024 RGBA reference atlas.

## Unity import

- Texture Type: Sprite (2D and UI)
- Sprite Mode: Single
- Alpha Is Transparency: enabled
- Mesh Type: Full Rect for 9-sliced backgrounds, Tight for icons
- Pixels Per Unit: 100 (adjust only if the canvas scale requires it)
- Background files marked `Sliced` use the borders in `Metadata/assets.json`
- Icon and text files must remain `Simple`
- Use TextMeshPro for runtime currency, quest progress, rewards, timers and localized labels. PNG text files are visual references/fallbacks.

## Layering

Menu buttons use BG at order 0, Icon at order 10 and Text at order 20. Files under `Aligned` share a 512x512 canvas and stack without manual positioning.

## Provenance

- Six menu icons: high-resolution reconstructed artwork based on the supplied reference.
- Menu backgrounds and scalable bars: deterministic high-resolution reconstruction.
- Text and remaining UI details: alpha-preserving extraction from the supplied atlas.
- `Composite.png` files retained only as reference where the source combined multiple layers.

## Limitations

The source is a flattened labelled atlas, not layered source art. Small secondary controls are extracted at native source resolution. Their metadata is marked `extracted`; they should not be enlarged beyond the intended lobby HUD scale. Dynamic values should be rendered with TextMeshPro.

Run `Tools/UI/build_catbattle_lobby_ui.py` with the bundled Pillow runtime to rebuild. The portable validator is included at `Metadata/validate_assets.py`.
