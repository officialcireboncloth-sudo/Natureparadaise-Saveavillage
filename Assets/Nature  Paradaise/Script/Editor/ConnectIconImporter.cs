using UnityEditor;

/// <summary>
/// Nature Connect icons (Resources/UI/ConnectIcons) import as smooth UI sprites: full 256 px source with
/// mipmaps and trilinear filtering, so icons drawn at 20-40 px are filtered down instead of aliasing ("pecah").
/// </summary>
internal sealed class ConnectIconImporter : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/UI/ConnectIcons/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.maxTextureSize = 256;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.filterMode = UnityEngine.FilterMode.Trilinear;
        importer.anisoLevel = 1;
    }
}
