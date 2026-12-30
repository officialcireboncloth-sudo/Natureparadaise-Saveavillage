using UnityEditor;
using UnityEngine;

/// <summary>
/// Music put into Resources/Audio/Musik stays small in memory and loads in the background. Done after the import on
/// purpose: an audio preprocessor would make Unity import every sound of the project again.
/// </summary>
sealed class MusicImport : AssetPostprocessor
{
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
        {
            if (!path.Contains("/Resources/Audio/Musik/") || AssetImporter.GetAtPath(path) is not AudioImporter importer || importer.loadInBackground) continue;
            importer.loadInBackground = true;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = .5f;
            s.preloadAudioData = false;
            importer.defaultSampleSettings = s;
            importer.SaveAndReimport();
        }
    }
}
