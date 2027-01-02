using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Bakes Resources/World/RopeBridgeProfile.asset from the Blue Polygon rope bridge mesh when it is missing.</summary>
[InitializeOnLoad]
static class RopeBridgeProfileBaker
{
    const string MeshPath = "Assets/Blue Polygon/Rope Bridge 3D/Mesh/rope_bridge.fbx";
    const string AssetPath = "Assets/Nature  Paradaise/Resources/World/RopeBridgeProfile.asset";

    static RopeBridgeProfileBaker() => EditorApplication.delayCall += () => { if (!File.Exists(AssetPath)) Bake(); };

    [MenuItem("Nature Paradise/Bridges/Bake Rope Bridge Profile")]
    static void Bake()
    {
        Mesh mesh = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(MeshPath))
            if (o is Mesh m && (mesh == null || m.vertexCount > mesh.vertexCount)) mesh = m;
        if (mesh == null) { Debug.LogWarning("[RopeBridge] Mesh jembatan gantung tidak ditemukan: " + MeshPath); return; }
        RopeBridgeProfile profile = RopeBridgeProfile.Compute(mesh.vertices, mesh.bounds);
        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
        AssetDatabase.DeleteAsset(AssetPath);
        AssetDatabase.CreateAsset(profile, AssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[RopeBridge] Profil dibuat: panjang {profile.end - profile.start:0.00} (sumbu {profile.lengthAxis}), " +
                  $"lebar {profile.halfWidth * 2f:0.00}, tinggi lantai {profile.deckHeights[0]:0.00} → {profile.deckHeights[RopeBridgeProfile.Segments / 2]:0.00}");
    }
}
