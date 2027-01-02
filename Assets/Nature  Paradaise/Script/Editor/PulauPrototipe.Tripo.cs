using System.Linq;
using UnityEditor;
using UnityEngine;

// Models made with Tripo (mesh/World/Tripo): one mesh, one picture each. Here they get their size, their material and a ready prefab.
internal static partial class PulauPrototipe
{
    const string TripoHome = Root + "/mesh/World/Tripo/";

    // Name, length of the longest side in metres, turn that makes the front look south, picture size, brightness.
    static readonly (string name, float size, float turn, int picture, float light)[] TripoModels =
    {
        ("Rumah_Jerami", 7.4f, -90f, 1024, .97f), ("Rumah_Joglo", 8f, -90f, 1024, .84f), ("Rumah_Nelayan", 7.6f, -90f, 1024, 1.12f), ("Rumah_Atap_Hijau", 7.6f, -90f, 1024, 1.2f), ("Warung_Kayu", 4.6f, -90f, 1024, .88f),
        ("Perahu_Dayung", 3.6f, 0f, 512, 1.12f), ("Perahu_Jukung", 5f, 0f, 512, 1.12f), ("Muatan_Dermaga", 1.9f, -90f, 512, 1.1f), ("Bangku_Dermaga", 3.2f, -90f, 512, 1.1f), ("Kursi_Pantai", 2.1f, 180f, 512, 1.1f), ("Meja_Payung", 2.9f, 0f, 512, 1.1f),
        ("Papan_Pengumuman", 2.6f, -90f, 512, 1.15f), ("Gerobak_Hasil_Panen", 2.5f, 0f, 512, 1.15f), ("Lampu_Taman", 1.35f, 0f, 512, 1.15f), ("Patung_Penyu", 2.1f, -90f, 512, 1.15f), ("Pot_Tanaman", 1.3f, 0f, 512, 1.12f), ("Daun_Lebar", 1.7f, 0f, 512, 1.2f),
    };

    [MenuItem("Tools/Pulau Prototipe/Siapkan Model Tripo")]
    static void PrepareTripo()
    {
        foreach (var m in TripoModels)
        {
            string file = TripoHome + m.name + ".fbx", picture = TripoHome + m.name + "_basecolor.jpg", made = TripoHome + m.name + ".prefab", paint = TripoHome + "M_" + m.name + ".mat";
            var i = (ModelImporter)AssetImporter.GetAtPath(file); if (i.materialImportMode != ModelImporterMaterialImportMode.None || !i.isReadable) { i.materialImportMode = ModelImporterMaterialImportMode.None; i.animationType = ModelImporterAnimationType.None; i.importAnimation = false; i.importCameras = i.importLights = false; i.isReadable = true; i.SaveAndReimport(); }
            var t = (TextureImporter)AssetImporter.GetAtPath(picture); if (t.maxTextureSize != m.picture) { t.maxTextureSize = m.picture; t.mipmapEnabled = true; t.SaveAndReimport(); }
            var material = AssetDatabase.LoadAssetAtPath<Material>(paint); if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, paint); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture)); material.SetColor("_BaseColor", new Color(m.light, m.light, m.light)); material.SetFloat("_Smoothness", .06f); material.SetFloat("_SpecularHighlights", 0f); material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); material.SetFloat("_EnvironmentReflections", 0f); material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); material.enableInstancing = true; EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
            var root = new GameObject(m.name); var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file), root.transform); body.name = "Model"; body.transform.rotation = Quaternion.Euler(0f, m.turn, 0f) * body.transform.rotation;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            Bounds b = Box(root); body.transform.localScale *= m.size / Mathf.Max(b.size.x, b.size.y, b.size.z); b = Box(root); body.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            // It disappears when it is only a few pixels high.
            var lod = root.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.012f, root.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root, made); Object.DestroyImmediate(root);
        }
    }

    static string Made(string name) => TripoHome + name + ".prefab";
}
