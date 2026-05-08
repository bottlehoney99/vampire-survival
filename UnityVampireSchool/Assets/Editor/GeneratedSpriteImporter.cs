#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public sealed class GeneratedSpriteImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string normalizedPath = assetPath.Replace("\\", "/");
        if (!normalizedPath.Contains("/Assets/Resources/Sprites/") && !normalizedPath.StartsWith("Assets/Resources/Sprites/"))
            return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        bool isBoardBackground = normalizedPath.Contains("school_background") || normalizedPath.Contains("battle_board");
        importer.spritePixelsPerUnit = isBoardBackground ? 100f : 512f;
    }
}
#endif
