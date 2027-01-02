using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// While playing, the season puts its own pictures on the island's ground and takes them off again at the end. If the editor is
/// closed by force in between, the ground file is left without them (a grey check). This puts the island's own pictures back.
/// </summary>
[InitializeOnLoad]
internal static class PulauTanahGuard
{
    const string Home = "Assets/Nature  Paradaise/Map/TerrainData/Pulau_Prototipe";

    static PulauTanahGuard()
    {
        EditorApplication.delayCall += Mend;
        EditorSceneManager.sceneOpened += (scene, mode) => Mend();
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode) Mend(); };
    }

    static void Mend()
    {
        if (Application.isPlaying) return;
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(Home + "/Tanah_Pulau_Prototipe.asset");
        if (data == null) return;
        // The order the island is painted in: PulauPrototipe.Layers().
        var layers = data.terrainLayers; string told = "";
        for (int i = 0; i < layers.Length && i < 4; i++)
        {
            if (layers[i] != null && EditorUtility.IsPersistent(layers[i])) continue;
            var own = i == 2 ? Sand() : AssetDatabase.LoadAssetAtPath<TerrainLayer>($"{Home}/{(i == 0 ? "TL_Rumput_Cerah" : i == 1 ? "TL_Jalan_Tanah" : "TL_Tebing_Terang")}.terrainlayer");
            if (own == null) continue;
            layers[i] = own; told += " " + own.name;
        }
        if (told.Length == 0) return;
        data.terrainLayers = layers; EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
        Debug.Log("[TANAH] Gambar tanah pulau dipasang lagi:" + told);
    }

    static TerrainLayer Sand()
    {
        var wild = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/Nature  Paradaise/Map/TerrainData/Pulau_C/Terrain_Pulau_C_R10.asset");
        return wild == null ? null : System.Array.Find(wild.terrainLayers, l => l != null && l.name == "TL_Sand");
    }
}
