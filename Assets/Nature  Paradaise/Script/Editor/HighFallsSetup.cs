using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Collects the So Stylized cliffs and falling water for <see cref="HighFalls"/> into Resources/World/High Falls.</summary>
internal static class HighFallsSetup
{
    const string Pack = "Assets/Nature  Paradaise/Pack/SoStylized/Environment/", Target = "Assets/Nature  Paradaise/Resources/World/High Falls.asset";

    [InitializeOnLoadMethod]
    static void Once() => EditorApplication.delayCall += () =>
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode && AssetDatabase.LoadAssetAtPath<HighFallsKit>(Target)?.mountainRock == null) Fill();
    };

    [MenuItem("Nature Paradise/World/Rebuild High Falls Kit")]
    static void Fill()
    {
        Mesh Load(string path)
        {
            // Stretched colliders are cooked while playing, which needs the vertices.
            if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
        }
        var kit = AssetDatabase.LoadAssetAtPath<HighFallsKit>(Target);
        bool fresh = kit == null;
        if (fresh) kit = ScriptableObject.CreateInstance<HighFallsKit>();
        kit.cliffs = new[] { 1, 2 }.Select(i => Load($"{Pack}Rocks/Classic/Meshes/SM_CliffClassic{i}.fbx")).ToArray();
        kit.cliffMaterial = AssetDatabase.LoadAssetAtPath<Material>(Pack + "Rocks/Materials/Classic/MV_RockClassic_Cliff.mat");
        kit.rocks = new[] { "B01", "B02", "B07", "C02", "C04" }.Select(i => Load($"{Pack}Rocks/Spire/Meshes/SM_RockSpire_RockClump{i}.fbx")).ToArray();
        kit.rockMaterial = AssetDatabase.LoadAssetAtPath<Material>(Pack + "Rocks/Materials/Spire/MV_RockSpire_Rocks.mat");
        kit.mountainRock = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Nature  Paradaise/Map/TerrainData/Pulau_C/T_Tebing_Berlapis_Pulau_C.png");
        kit.poolMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Nature  Paradaise/Map/TerrainData/Pulau_C/M_Danau_Pulau_C.mat");
        GameObject[] Plants(params string[] names) => names.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Nature  Paradaise/mesh/World/WaterPlants/{n}.prefab")).Where(p => p != null).ToArray();
        kit.shorePlants = Plants("Rawa15/EkorKuda", "Rawa15/DaunPanah", "Rawa15/IrisKuning", "Rawa15/Pontederia", "Rawa15/TalasAir", "Rawa15/PakisRawa");
        kit.floatingPlants = Plants("TerataiMobile", "Rawa15/Seroja", "Rawa15/Kiambang", "Rawa15/Salvinia");
        kit.fall = Load(Pack + "Water/Meshes/SM_Waterfall5.fbx");
        kit.fallMaterial = AssetDatabase.LoadAssetAtPath<Material>(Pack + "Water/Materials/M_Waterfall.mat");
        if (kit.cliffs.Any(m => m == null) || kit.fall == null) { Debug.LogError("[HighFalls] model belum ada"); return; }
        float high = kit.fall.bounds.max.y;
        kit.fallLip = kit.fall.vertices.Where(v => v.y > high - .3f).Average(v => v.z);
        if (fresh) AssetDatabase.CreateAsset(kit, Target); else EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssetIfDirty(kit);
        Debug.Log($"[HighFalls] tebing {string.Join(", ", kit.cliffs.Select(m => m.bounds))} tirai {kit.fall.bounds} bibir {kit.fallLip:0.00}");
    }
}
