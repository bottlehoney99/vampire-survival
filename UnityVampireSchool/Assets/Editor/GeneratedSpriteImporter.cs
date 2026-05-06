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
        importer.spritePixelsPerUnit = normalizedPath.Contains("school_background") ? 100f : 512f;
    }
}
#endif
