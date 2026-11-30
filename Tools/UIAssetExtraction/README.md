# Game UI sheet extraction

This tool deterministically crops and masks the six approved source sheets. It does not redraw, regenerate, recolor, or synthesize hidden pixels.

Run from the Unity project root:

```powershell
& 'C:\Users\MY PC\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' `
  Tools/UIAssetExtraction/extract_ui_sheets.py `
  --manifest Tools/UIAssetExtraction/game_ui_manifest.json `
  --output Assets/_Project/Sprites/UI/Extracted/GameUI `
  --existing-root Assets `
  --report Artifacts/UIAssetExtraction/game_ui_report.json `
  --markdown-report Artifacts/UIAssetExtraction/UI_ASSET_REPORT.md `
  --contact-dir Artifacts/UIAssetExtraction/ContactSheets
```

Outputs:

- Individual 32-bit RGBA PNG files under `Assets/_Project/Sprites/UI/Extracted/GameUI`.
- JSON and Markdown extraction reports under `Artifacts/UIAssetExtraction`.
- Contact sheets on checkerboard, white, gray, black, and blue backgrounds.

Unity import settings are applied by `Assets/_Project/Editor/UI/ExtractedUiSpriteImporter.cs`. The importer is intentionally scoped to the extracted Game UI folder and does not modify existing textures.

Source limitations and intentionally skipped duplicates are recorded in the manifest and generated report.
