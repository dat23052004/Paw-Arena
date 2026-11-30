using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.UI
{
    /// <summary>
    /// Applies production-safe sprite import settings only to the deterministically
    /// extracted Game UI folder. Existing project textures are intentionally ignored.
    /// </summary>
    internal sealed class ExtractedUiSpriteImporter : AssetPostprocessor
    {
        private const string ExtractedFolder =
            "Assets/_Project/Sprites/UI/Extracted/GameUI/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ExtractedFolder, System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spritePivot = new Vector2(0.5f, 0.5f);
            importer.spriteBorder = GetSpriteBorder(
                Path.GetFileNameWithoutExtension(assetPath));
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.isReadable = false;
            importer.sRGBTexture = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        private static Vector4 GetSpriteBorder(string spriteName)
        {
            if (spriteName.StartsWith("UI_Button_", StringComparison.Ordinal))
            {
                return new Vector4(32f, 32f, 32f, 32f);
            }

            if (spriteName.StartsWith("UI_Card_", StringComparison.Ordinal))
            {
                return new Vector4(34f, 34f, 34f, 34f);
            }

            if (spriteName.StartsWith("UI_Pill_", StringComparison.Ordinal))
            {
                return new Vector4(48f, 48f, 48f, 48f);
            }

            if (spriteName.StartsWith("UI_Badge_", StringComparison.Ordinal))
            {
                return new Vector4(46f, 46f, 46f, 46f);
            }

            if (spriteName.StartsWith("Shop_Banner_", StringComparison.Ordinal))
            {
                return new Vector4(36f, 36f, 36f, 36f);
            }

            if (spriteName.StartsWith("Shop_Bundle_", StringComparison.Ordinal) &&
                spriteName.EndsWith("_BG", StringComparison.Ordinal))
            {
                return new Vector4(36f, 36f, 36f, 36f);
            }

            if (spriteName.StartsWith("Shop_Milestone_", StringComparison.Ordinal))
            {
                return new Vector4(34f, 34f, 34f, 34f);
            }

            switch (spriteName)
            {
                case "Shop_Code_Input_BG":
                    return new Vector4(30f, 30f, 30f, 30f);
                case "Shop_Coin_Reward_BG":
                    return new Vector4(34f, 34f, 34f, 34f);
                case "Shop_Community_Ticket_BG":
                case "Shop_DailyBoost_BG":
                case "Shop_Group_Reward_BG":
                case "Shop_LikeGoal_BG":
                    return new Vector4(34f, 34f, 34f, 34f);
                case "Shop_Progress_Fill_BG":
                case "Shop_Progress_Track_BG":
                    return new Vector4(60f, 60f, 60f, 60f);
                default:
                    return Vector4.zero;
            }
        }
    }
}
