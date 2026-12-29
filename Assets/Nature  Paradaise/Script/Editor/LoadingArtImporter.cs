using UnityEditor;

/// <summary>Loading screen art (Resources/UI/Loading): UI sprites without mipmaps, sized for phones.</summary>
public sealed class LoadingArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/UI/Loading/")) return;
        var importer = (TextureImporter)assetImporter;
        bool background = assetPath.Contains("loading_latar");
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = !background;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = background ? 2048 : 512;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.filterMode = UnityEngine.FilterMode.Bilinear;
        importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
    }
}
