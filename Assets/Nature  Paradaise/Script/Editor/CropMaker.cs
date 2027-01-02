using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Turns the plants written by Source~/Crops/tanaman.py into meshes and prefabs and gives them to the crops and what is picked.
/// "request-tanam" in Temp/WaterPreview holds the folder with the .tanam files; the answer is tanam.txt.
/// </summary>
static class CropMaker
{
    const string Root = "Assets/Nature  Paradaise/", Meshes = Root + "mesh/Crops/Lukis/", Prefabs = Root + "Prefabs/Crops/Lukis/", Look = Root + "Material/Shared/Plants/NP_Crop.mat";
    static readonly string[] Stages = { "Seed", "Sprout", "Young", "Flowering", "Ready" };
    /// <summary>The fine model from this part of the picture height on: near enough for the usual view of a grown plant on a computer.</summary>
    const float Near = .045f;
    /// <summary>"T_Peach_Sprout" is a fruit tree: its parts live with the other trees.</summary>
    static (string mesh, string prefab) Home(string name) { if (!name.StartsWith("T_")) return (Meshes + name, Prefabs + name); var p = name.Split('_'); foreach (var d in new[] { "mesh/Trees/", "Prefabs/Trees/" }) Directory.CreateDirectory(Root + d + p[1]); return ($"{Root}mesh/Trees/{p[1]}/NP_{p[1]}_{p[2]}", $"{Root}Prefabs/Trees/{p[1]}/NP_{p[1]}_{p[2]}"); }
    static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Temp/WaterPreview");

    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        string ask = Path.Combine(Folder, "request-tanam"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(ask)) return;
        string from = File.ReadAllText(ask).Trim(); File.Delete(ask); string said; try { said = Make(from); } catch (Exception e) { said = "GAGAL " + e; } File.WriteAllText(Path.Combine(Folder, "tanam.txt"), said + "\nDONE\n");
    };

    static string Make(string from)
    {
        Directory.CreateDirectory(Meshes); Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh(); var shader = Shader.Find("Nature Paradise/Crop"); if (shader == null) return "GAGAL shader tidak ada";
        var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray(); if (errors.Length > 0) return "GAGAL shader " + errors[0].message + " baris " + errors[0].line;
        var material = AssetDatabase.LoadAssetAtPath<Material>(Look); if (material == null) AssetDatabase.CreateAsset(material = new Material(shader) { enableInstancing = true }, Look);
        var files = Directory.GetFiles(from, "*.tanam").OrderBy(f => f).ToArray(); int bad = 0; AssetDatabase.StartAssetEditing();
        var made = new Dictionary<string, Mesh[]>(); try { foreach (var file in files) { var m = Read(file); made[Path.GetFileNameWithoutExtension(file)] = m; } } finally { AssetDatabase.StopAssetEditing(); }
        foreach (var (name, lods) in made) Prefab(name, lods, material);
        AssetDatabase.SaveAssets();
        var crops = AssetDatabase.FindAssets("t:CropDataSO", new[] { Root + "Resources/Profiles/Farming" }).Select(g => AssetDatabase.LoadAssetAtPath<CropDataSO>(AssetDatabase.GUIDToAssetPath(g))); int done = 0;
        foreach (var crop in crops)
        {
            string name = crop.name.Split(' ')[0]; var models = Stages.Select(s => AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}_{s}.prefab")).ToArray(); if (models.Any(m => m == null)) { bad++; continue; }
            var old = crop.visualStages; crop.visualStages = Stages.Select((s, i) => new CropVisualStage { stageName = old.Length == 5 ? old[i].stageName : new[] { "Seed", "Sprout", "Young", "Head Forming", "Harvest Ready" }[i], startsOnDay = i, modelPrefab = models[i], scale = Vector3.one }).ToArray(); crop.modelFrontYaw = 180; crop.faceGameplayCamera = true; EditorUtility.SetDirty(crop);
            var picked = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}_Harvest.prefab"); foreach (var item in new[] { crop.produceItem, crop.mutationProduceItem }) if (item != null && picked != null && item.worldPrefab != picked) { item.worldPrefab = picked; EditorUtility.SetDirty(item); }
            done++;
        }
        foreach (string tree in made.Keys.Where(k => k.StartsWith("T_")).Select(k => k.Split('_')[1]).Distinct()) done += Tree(tree) ? 1 : 0;
        AssetDatabase.SaveAssets(); return $"{files.Length} model, {done} tanaman dipasang, {bad} tanpa model";
    }

    static bool Tree(string name)
    {
        var tree = AssetDatabase.LoadAssetAtPath<TreeDefinition>($"{Root}Resources/Trees/{name}.asset"); if (tree == null) return false; GameObject Part(string s) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}Prefabs/Trees/{name}/NP_{name}_{s}.prefab"); var parts = new[] { "Seed", "Sprout", "Young", "FruitForming", "HarvestReady" };
        for (int i = 0; i < parts.Length; i++) tree.stages[i].model = Part(parts[i]); tree.stumpModel = Part("Stump"); EditorUtility.SetDirty(tree);
        foreach (var item in new[] { tree.fruitItem, tree.mutationFruitItem }) if (item != null) { item.worldPrefab = Part("Produce"); EditorUtility.SetDirty(item); }
        var young = AssetDatabase.LoadAssetAtPath<ItemSO>($"{Root}Resources/Items/Farming/Seeds/{name} Seedling.asset"); if (young != null) { young.worldPrefab = Part("Sprout"); EditorUtility.SetDirty(young); } return true;
    }

    static Mesh[] Read(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file)); var all = new Mesh[r.ReadInt32()]; string name = Path.GetFileNameWithoutExtension(file);
        for (int l = 0; l < all.Length; l++)
        {
            int n = r.ReadInt32(), t = r.ReadInt32(); Vector3[] Threes() { var v = new Vector3[n]; for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return v; } Vector2[] Twos() { var v = new Vector2[n]; for (int i = 0; i < n; i++) v[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); return v; }
            var at = Threes(); var normal = Threes(); var colour = new Color32[n]; for (int i = 0; i < n; i++) colour[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); var uv = Twos(); var kind = Twos(); var tris = new int[t * 3]; for (int i = 0; i < tris.Length; i++) tris[i] = r.ReadInt32();
            string path = $"{Home(name).mesh}_{l}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = mesh == null; if (fresh) mesh = new Mesh(); else mesh.Clear(); mesh.name = name + "_" + l; mesh.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = at; mesh.normals = normal; mesh.colors32 = colour; mesh.uv = uv; mesh.uv2 = kind; mesh.triangles = tris; mesh.RecalculateBounds(); mesh.Optimize(); mesh.UploadMeshData(false); if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh); all[l] = mesh;
        }
        return all;
    }

    static void Prefab(string name, Mesh[] lods, Material material)
    {
        string path = Home(name).prefab + ".prefab"; if (File.Exists(path)) { var whole = PrefabUtility.LoadPrefabContents(path); var old = whole.GetComponent<LODGroup>(); var l = old.GetLODs(); l[0].screenRelativeTransitionHeight = Near; old.SetLODs(l); old.RecalculateBounds(); PrefabUtility.SaveAsPrefabAsset(whole, path); PrefabUtility.UnloadPrefabContents(whole); return; } var root = new GameObject(name); var levels = new LOD[lods.Length];
        for (int i = 0; i < lods.Length; i++) { var part = new GameObject(i == 0 ? name : name + "_LOD" + i); part.transform.SetParent(root.transform, false); part.AddComponent<MeshFilter>().sharedMesh = lods[i]; var show = part.AddComponent<MeshRenderer>(); show.sharedMaterial = material; levels[i] = new LOD(i == 0 ? Near : .006f, new Renderer[] { show }); }
        var group = root.AddComponent<LODGroup>(); group.SetLODs(levels); group.RecalculateBounds(); PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root);
    }
}
