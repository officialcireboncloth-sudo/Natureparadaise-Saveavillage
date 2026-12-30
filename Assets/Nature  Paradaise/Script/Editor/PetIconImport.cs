using UnityEditor;
using UnityEngine;

/// <summary>
/// Pictures put into Resources/UI/IkonHewan get clean edges and stay sharp when small, without setting anything by hand.
/// Done after the import on purpose: a texture preprocessor would make Unity import every texture of the project again.
/// </summary>
sealed class PetIconImport : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
        {
            if (!path.Contains("/UI/IkonHewan/") || AssetImporter.GetAtPath(path) is not TextureImporter importer || importer.alphaIsTransparency) continue;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 512;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }
}
