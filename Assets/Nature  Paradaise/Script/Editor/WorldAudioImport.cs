using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Import settings for the game's sounds: ambience stays compressed in memory, short sounds are ready at once.</summary>
internal sealed class WorldAudioImport : AssetPostprocessor
{
    const string Root = "Assets/Nature  Paradaise/Resources/Audio/";

    void OnPreprocessAudio()
    {
        bool tool = assetPath.StartsWith("Assets/Nature  Paradaise/Audio/SFX/Alat/");
        bool air = assetPath.StartsWith(Root + "Suasana/");
        if (!tool && !air && !assetPath.StartsWith(Root + "Hewan/") && !assetPath.StartsWith(Root + "UI/") && !assetPath.StartsWith(Root + "Langkah/") && !assetPath.StartsWith(Root + "Pemain/")) return;
        var importer = (AudioImporter)assetImporter;
        importer.forceToMono = true;
        importer.loadInBackground = air;
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        s.loadType = air ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = air ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        s.quality = .4f;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
    }
}
