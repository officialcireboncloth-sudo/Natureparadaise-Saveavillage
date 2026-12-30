using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The look of the "Meadow Environment" pack (Angry Mesh) for Pulau C: makes the light lawn and flower prefabs out of the
// pack's meshes and pictures (mesh/World/Meadow), stands its fences, bushes, mushrooms and logs along the road and in the
// forest, and writes where the lawn grows (Resources/World/Meadow Cover.asset).
internal static partial class WildRoadPlanner
{
    const string Pack = Root + "/Pack/Angry Mesh/Stylized Pack - Meadow Environment/", Kit = Root + "/mesh/World/Meadow/";
    const string Summer = " - Summer/";

    static string KitPath(string name) => Kit + name + ".prefab";
    static string Prop(string name) => Pack + "Prefabs/Props/Props" + Summer + "P_" + name + "_Summer.prefab";

    static readonly Kind Fence = new() { prefabs = new[] { "Fence_03", "Fence_04", "Fence_05", "Fence_02", "Fence_01", "Fence_06", "Fence_07", "Fence_08", "Fence_09" }.Select(Prop).ToArray(), small = false, own = true };
    // Big round shrubs of the pack, half of them in sunny lime and half in deep green.
    static readonly Kind Bush = new() { prefabs = new[] { "Limau 1", "Limau 2", "Limau 3", "Limau 5", "Hijau 1", "Hijau 2", "Hijau 3", "Hijau 5" }.Select(n => KitPath("Semak " + n)).ToArray(), size = 3.1f, vary = .28f, small = false, fades = true };
    static readonly Kind Toadstool = new() { prefabs = new[] { "Red_06", "Red_07", "Brown_05" }.Select(i => Pack + $"Prefabs/Mushrooms/Mushrooms{Summer}P_Mushroom_{i}_Summer.prefab").ToArray(), size = .5f, vary = .3f };
    static readonly Kind Wood = new() { prefabs = new[] { "Log_01", "Log_02", "Stump_01", "Stump_02" }.Select(Prop).ToArray(), size = 1.9f, vary = .15f, small = false, own = true };

    // ---- Lawn and flowers ----

    static MeadowCoverPlan cover;
    static readonly Color GrassTint = new(2.15f, 1.62f, 1.25f), DirtTint = new(1.75f, 1.12f, .62f), LeafTint = new(1.35f, 1.5f, .85f);

    static readonly Kind Vine = new() { prefabs = new[] { KitPath("Rambat Pagar A"), KitPath("Rambat Pagar B") }, small = true };
    static readonly Kind Board = new() { prefabs = new[] { 1, 2, 3, 4 }.Select(i => Prop("Plank_0" + i)).ToArray(), vary = .1f, size = 2.7f };
    static readonly Kind Pebble = new() { prefabs = new[] { 1, 2, 5, 7 }.Select(i => Pack + $"Prefabs/Rocks/RockGroup{Summer}P_RockGroup_0{i}_Summer.prefab").ToArray(), vary = .25f, size = .95f };
    // One kind of flower per patch: white, blue, orange, purple, yellow, pink (numbers as in the picture).
    static readonly Kind[] Bunches = new[] { "Daisy", "Bunga Biru", "Bunga Oranye", "Bunga Ungu", "Bunga Kuning", "Bunga Pink" }.Select(n => new Kind { prefabs = new[] { KitPath(n) }, vary = .15f, flower = true }).ToArray();
    static readonly Kind[] Shrubs = new[] { "Semak Putih", "Semak Biru" }.Select(n => new Kind { prefabs = new[] { KitPath(n) }, vary = .2f, flower = true }).ToArray();
    static readonly List<(Vector2 at, float radius, int species)> drifts = new();

    static void BuildKit()
    {
        Directory.CreateDirectory(Kit);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Kit + "Bunga Meadow.png");
        if (!importer.mipMapsPreserveCoverage || importer.maxTextureSize != 1024)
        {
            importer.mipMapsPreserveCoverage = true; importer.alphaTestReferenceValue = .4f; importer.alphaIsTransparency = true;
            importer.maxTextureSize = 1024; importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
        }
        Color ground = (Average(data.terrainLayers[0].diffuseTexture).linear * GrassTint).gamma; ground.a = 1f; // tints work on linear colour
        log.AppendLine($"warna rata-rata tanah rumput #{ColorUtility.ToHtmlStringRGB(ground)}");
        Color lime = new(.60f, .76f, .28f), fresh = new(.52f, .71f, .25f), deep = new(.30f, .56f, .24f), gold = new(.93f, .66f, .24f), amber = new(.88f, .54f, .18f);
        string pictures = Pack + "Sources/Textures/";
        Material Grass(string name, int picture, Color tip, Color tipB, float height, float sway) => Look(name, pictures + $"Grass/T_Grass_0{picture}_A.tif", ground, tip, tipB, 1f, height, sway);
        Material lawn = Grass("Rumput Halus", 1, fresh, lime, .24f, .045f), tuft = Grass("Rumpun", 1, lime, fresh, .42f, .08f), tall = Grass("Rumput Tinggi", 2, new Color(.42f, .66f, .24f), deep, .6f, .11f), leafy = Grass("Rumput Daun", 3, new Color(.27f, .56f, .30f), deep, .55f, .09f), dry = Grass("Rumput Emas", 1, gold, amber, .34f, .07f);
        Material plant = Look("Tanaman Daun", pictures + "Plants/T_Plants_01_A.tif", new Color(1f, 1f, .8f), new Color(1.5f, 1.35f, .9f), new Color(1.3f, 1.3f, .85f), 0f, .8f, .09f);
        Material bloom = Look("Bunga", Kit + "Bunga Meadow.png", new Color(.75f, .85f, .7f), Color.white, Color.white, 0f, .45f, .07f);

        string Detail(string folder, string name) => Pack + $"Prefabs Terrain Details/{folder}/{folder}{Summer}P_TD_{name}.prefab";
        void Copy(string name, string source, Material material) => Save(name, AssetDatabase.LoadAssetAtPath<GameObject>(source).GetComponentInChildren<MeshFilter>().sharedMesh, material);
        Save("Rumput Karpet", Carpet("Rumput Karpet", 5, 1f), lawn);
        Save("Rumput Karpet HP", Carpet("Rumput Karpet HP", 3, 1.55f), lawn); // fewer, wider cards
        Copy("Rumpun Halus", Detail("Grass", "Grass_01_Summer_01"), tuft);
        Copy("Rumpun Lebar", Detail("Grass", "Grass_01_Summer_02"), tuft);
        Copy("Rumput Tinggi", Detail("Grass", "Grass_02_Summer_01"), tall);
        Copy("Rumput Daun", Detail("Grass", "Grass_03_Summer_01"), leafy);
        Copy("Rumput Emas", Detail("Grass", "Grass_01_Summer_02"), dry);
        Copy("Tanaman Daun A", Detail("Plants", "Plant_01_Summer_02"), plant);
        Copy("Tanaman Daun B", Detail("Plants", "Plant_02_Summer_02"), plant);
        Save("Daisy", Flowers("Daisy", 0, 8, .42f, .3f, .46f, .23f), bloom);
        Save("Bunga Biru", Flowers("Bunga Biru", 1, 8, .42f, .3f, .46f, .23f), bloom);
        Save("Bunga Oranye", Flowers("Bunga Oranye", 2, 7, .42f, .26f, .4f, .21f), bloom);
        Save("Bunga Ungu", Flowers("Bunga Ungu", 3, 7, .4f, .28f, .42f, .23f), bloom);
        Save("Bunga Kuning", Flowers("Bunga Kuning", 4, 7, .42f, .26f, .4f, .21f), bloom);
        Save("Bunga Pink", Flowers("Bunga Pink", 7, 8, .42f, .28f, .42f, .22f), bloom);
        Save("Semak Putih", Flowers("Semak Putih", 0, 34, .46f, .45f, .8f, .1f), bloom);
        Save("Semak Biru", Flowers("Semak Biru", 1, 34, .46f, .45f, .8f, .1f), bloom);
        Save("Rambat Pagar A", Creeper("Rambat Pagar A", 3), bloom);
        Save("Rambat Pagar B", Creeper("Rambat Pagar B", 8), bloom);
        // Shrubs: the pack's, with leaves of their own colour. Fence and boards: the warm wood of its pictures.
        const string trees = Pack + "Sources/Materials/Trees/";
        var leaf = AssetDatabase.LoadAssetAtPath<Material>(trees + "M_BirchTree_Leaf_01_Summer.mat");
        Material Leaves(string name, Color color, Color second)
        {
            string path = Kit + name + ".mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made == null) { made = new Material(leaf); AssetDatabase.CreateAsset(made, path); }
            made.CopyPropertiesFromMaterial(leaf);
            made.SetColor("_BaseAlbedoColor", color); made.SetColor("_SecondColor", second);
            EditorUtility.SetDirty(made);
            return made;
        }
        Material sunny = Leaves("Daun Semak Limau", new Color(.30f, .55f, .14f), new Color(.21f, .46f, .16f)), shady = Leaves("Daun Semak Hijau", new Color(.22f, .45f, .13f), new Color(.13f, .36f, .15f));
        foreach (int i in new[] { 1, 2, 3, 5 })
        foreach (var (name, look) in new[] { ("Limau", sunny), ("Hijau", shady) })
        {
            GameObject bush = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Pack + $"Prefabs/Trees/Trees{Summer}P_BirchBush_0{i}_Summer.prefab"));
            foreach (Renderer r in bush.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => m == leaf ? look : m).ToArray();
            PrefabUtility.SaveAsPrefabAsset(bush, KitPath($"Semak {name} {i}"));
            Object.DestroyImmediate(bush);
        }
        var wood = AssetDatabase.LoadAssetAtPath<Material>(Pack + "Sources/Materials/Props/M_Plank_01_Summer.mat");
        wood.SetFloat("_BaseAlbedoBrightness", 1.7f); wood.SetColor("_BaseAlbedoColor", new Color(.56f, .49f, .42f, .5f));
        EditorUtility.SetDirty(wood);
        AssetDatabase.SaveAssets();
    }

    static Color Average(Texture2D texture)
    {
        // A small mip through the GPU: works for textures that scripts cannot read.
        var small = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(texture, small);
        RenderTexture before = RenderTexture.active; RenderTexture.active = small;
        var read = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
        RenderTexture.active = before; RenderTexture.ReleaseTemporary(small);
        Color[] all = read.GetPixels();
        Object.DestroyImmediate(read);
        return new Color(all.Average(c => c.r), all.Average(c => c.g), all.Average(c => c.b));
    }

    static Material Look(string name, string picture, Color root, Color tip, Color tipB, float gray, float height, float sway)
    {
        string path = Kit + name + ".mat";
        var made = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (made == null) { made = new Material(Shader.Find("Nature Paradise/World/Meadow Cover")); AssetDatabase.CreateAsset(made, path); }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(picture);
        if (texture == null) log.AppendLine("TIDAK ADA " + picture);
        made.shader = Shader.Find("Nature Paradise/World/Meadow Cover");
        made.enableInstancing = true;
        made.SetTexture("_MainTex", texture);
        made.SetColor("_Root", root); made.SetColor("_Tip", tip); made.SetColor("_TipB", tipB);
        made.SetFloat("_Gray", gray); made.SetFloat("_Height", height); made.SetFloat("_Sway", sway); made.SetFloat("_Cutoff", .4f);
        EditorUtility.SetDirty(made);
        return made;
    }

    static void Save(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        PrefabUtility.SaveAsPrefabAsset(go, KitPath(name));
        Object.DestroyImmediate(go);
        log.AppendLine($"{name}: {mesh.triangles.Length / 3} segitiga, ukuran {mesh.bounds.size}");
    }

    /// <summary>One square of lawn: the pack's grass picture on small leaning cards, spread evenly so that squares join into a carpet.</summary>
    static Mesh Carpet(string name, int Side, float wide)
    {
        var dice = new System.Random(5);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
        var points = new List<Vector3>(); var uvs = new List<Vector2>(); var order = new List<int>();
        for (int i = 0; i < Side * Side; i++)
        {
            var foot = new Vector3((i % Side + .5f) / Side - .5f, 0f, (i / Side + .5f) / Side - .5f) * 1.3f + new Vector3(R(-.09f, .09f), -.02f, R(-.09f, .09f));
            Quaternion turn = Quaternion.Euler(0f, i * 67f + R(-20f, 20f), 0f);
            Vector3 half = turn * Vector3.right * R(.17f, .22f) * wide, up = Vector3.up * R(.15f, .21f) + turn * Vector3.forward * R(-.05f, .05f);
            int n = points.Count;
            points.AddRange(new[] { foot - half, foot + half, foot - half + up, foot + half + up });
            bool flip = dice.Next(2) == 0;
            float a = flip ? 1f : 0f;
            uvs.AddRange(new[] { new Vector2(a, .01f), new Vector2(1f - a, .01f), new Vector2(a, .96f), new Vector2(1f - a, .96f) });
            order.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
        }
        return Store(name, points, uvs, order);
    }

    /// <summary>A climber over a fence section: leaves in a mound along the rails, pink blossoms looking out on both sides.</summary>
    static Mesh Creeper(string name, int seed)
    {
        var dice = new System.Random(seed);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
        var points = new List<Vector3>(); var uvs = new List<Vector2>(); var order = new List<int>();
        void Card(Vector3 at, Vector3 normal, float size, int picture)
        {
            Quaternion q = Quaternion.LookRotation(normal, Vector3.up) * Quaternion.Euler(0f, 0f, R(0f, 360f));
            Vector3 x = q * Vector3.right * size * .5f, y = q * Vector3.up * size * .5f;
            float u = picture % 4 * .25f, v = .75f - picture / 4 * .25f;
            int n = points.Count;
            points.AddRange(new[] { at - x - y, at + x - y, at - x + y, at + x + y });
            uvs.AddRange(new[] { new Vector2(u, v), new Vector2(u + .25f, v), new Vector2(u, v + .25f), new Vector2(u + .25f, v + .25f) });
            order.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
        }
        (float x, float top)[] mounds = { (R(-.95f, -.6f), R(.95f, 1.15f)), (R(-.15f, .2f), R(.75f, .95f)), (R(.65f, .95f), R(1f, 1.2f)) };
        (Vector3 at, Vector3 normal) Spot(float outside)
        {
            var m = mounds[dice.Next(mounds.Length)];
            float a = R(0f, Mathf.PI), along = R(-1f, 1f), low = R(0f, 1f);
            float high = Mathf.Lerp(m.top, .12f, low * low);
            Vector3 normal = new Vector3(along * .45f, Mathf.Max(.25f, Mathf.Sin(a)) * Mathf.Lerp(1f, .35f, low), Mathf.Cos(a)).normalized;
            return (new Vector3(m.x + along * .52f, high, 0f) + Vector3.Scale(normal, new Vector3(.12f, .1f, .24f)) * outside, normal);
        }
        for (int i = 0; i < 110; i++) { var s = Spot(1f); Card(s.at, (s.normal + new Vector3(R(-.4f, .4f), R(-.2f, .4f), R(-.4f, .4f))).normalized, R(.36f, .5f), 8 + i % 2); }
        for (int i = 0; i < 28; i++) { var s = Spot(1.45f); Card(s.at, (s.normal + Vector3.up * .5f).normalized, R(.19f, .26f), 7); }
        return Store(name, points, uvs, order);
    }

    /// <summary>A loose bunch: thin bent stems with a leaf at the foot and blossoms that look up to the sky.</summary>
    static Mesh Flowers(string name, int picture, int count, float radius, float low, float high, float head)
    {
        var dice = new System.Random(name.Sum(c => c) * 31 + picture * 131);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
        var points = new List<Vector3>(); var uvs = new List<Vector2>(); var order = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv)
        {
            int i = points.Count;
            points.AddRange(new[] { a, b, c, d });
            uvs.AddRange(new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax) });
            order.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
        }
        Rect Cell(int n) => new(n % 4 * .25f, .75f - n / 4 * .25f, .25f, .25f);
        Rect stem = new(.56f, .55f, .06f, .15f), leaf = new(.297f, .505f, .156f, .24f);
        for (int i = 0; i < count; i++)
        {
            float turn = i * 2.4f + R(-.4f, .4f), far = radius * Mathf.Sqrt((i + .4f) / count);
            var foot = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * far;
            Vector3 lean = new Vector3(foot.x, 0f, foot.z) * .35f + new Vector3(R(-.05f, .05f), 0f, R(-.05f, .05f));
            Vector3 top = foot + lean + Vector3.up * R(low, high);
            Vector3 wide = Quaternion.Euler(0f, R(0f, 180f), 0f) * Vector3.right * .009f;
            Quad(foot - wide, foot + wide, top - wide * .7f, top + wide * .7f, stem);
            Vector3 up = (Vector3.up + lean * 1.2f + new Vector3(R(-.3f, .3f), 0f, R(-.3f, .3f))).normalized;
            Quaternion facing = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, R(0f, 360f), 0f);
            float half = head * R(.8f, 1.15f) * .5f;
            Vector3 x = facing * Vector3.right * half, z = facing * Vector3.forward * half;
            top += up * .01f;
            Quad(top - x - z, top + x - z, top - x + z, top + x + z, Cell(picture));
            if (i % 3 == 2) continue;
            Quaternion spread = Quaternion.Euler(0f, R(0f, 360f), 0f);
            Vector3 outward = spread * new Vector3(0f, .09f, .15f), side = spread * Vector3.right * .034f;
            Quad(foot - side, foot + side, foot + outward - side, foot + outward + side, leaf);
        }
        return Store(name, points, uvs, order);
    }

    static Mesh Store(string name, List<Vector3> points, List<Vector2> uvs, List<int> order)
    {
        string path = Kit + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear(); mesh.name = name;
        mesh.SetVertices(points); mesh.SetUVs(0, uvs); mesh.SetTriangles(order, 0);
        mesh.SetNormals(points.Select(_ => Vector3.up).ToList());
        mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, path);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void Cover()
    {
        const string path = Root + "/Resources/World/Meadow Cover.asset";
        cover = AssetDatabase.LoadAssetAtPath<MeadowCoverPlan>(path);
        if (cover == null) { cover = ScriptableObject.CreateInstance<MeadowCoverPlan>(); AssetDatabase.CreateAsset(cover, path); }
        cover.patterns = new List<float> { 7f, 4.5f, 10f, 12f, 9f, 30f, 6f };
        cover.plants.Clear();
        cover.grassTint = GrassTint; cover.dirtTint = DirtTint; cover.leafTint = LeafTint;
        void Grow(string name, float perSquare, float from, float to, int pattern, float start, float full, int species = 0) =>
            cover.plants.Add(new MeadowCoverPlan.Plant { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath(name)), phone = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath(name + " HP")), perSquare = perSquare, size = new Vector2(from, to), pattern = pattern, share = new Vector2(start, full), species = species });
        Grow("Rumput Karpet", 1.15f, .9f, 1.15f, -1, 0f, 1f);
        Grow("Rumpun Halus", 1.5f, .8f, 1.2f, 1, .5f, .7f);
        Grow("Rumpun Lebar", .8f, .7f, 1f, 0, .56f, .74f);
        Grow("Rumput Tinggi", .5f, .6f, .95f, 1, .6f, .76f);
        Grow("Rumput Emas", 1.6f, .85f, 1.25f, 5, .73f, .79f);
        // Species 7: the wild fringe of tall grass and leaves at the feet of shrubs, trees and fences.
        Grow("Rumpun Lebar", 1.8f, 1.1f, 1.6f, 0, 0f, 1f, 7);
        Grow("Rumput Tinggi", 1.5f, 1.05f, 1.6f, 0, 0f, 1f, 7);
        Grow("Rumput Daun", 1.1f, 1.05f, 1.5f, 0, 0f, 1f, 7);
        Grow("Tanaman Daun A", .22f, .7f, 1f, 0, 0f, 1f, 7);
        Grow("Tanaman Daun B", .22f, .7f, 1f, 0, 0f, 1f, 7);
        for (int i = 0; i < Bunches.Length; i++) Grow(Path.GetFileNameWithoutExtension(Bunches[i].prefabs[0]), 1.5f, .85f, 1.15f, 0, 0f, 1f, i + 1);

        int w = cover.width = data.detailWidth, h = cover.height = data.detailHeight;
        cover.grass = new byte[w * h]; cover.bloom = new byte[w * h]; cover.species = new byte[w * h];
        int[] green = Enumerable.Range(0, data.terrainLayers.Length).Where(i => i != dirt && !new[] { "Sand", "Rock" }.Any(n => data.terrainLayers[i].name.Contains(n))).ToArray();
        List<Bounds> swamps = WetlandDecor.FindSwamps();
        var exclusions = Object.FindObjectsByType<TerrainVegetationExclusion>(FindObjectsSortMode.None);
        var fields = Object.FindObjectsByType<FieldArea>(FindObjectsSortMode.None);
        // The road as it is at play: some of it is repainted (see Shape). A coarse grid finds the strokes near a spot.
        var roads = new Dictionary<Vector2Int, List<(Vector2 at, float half, bool erase)>>();
        foreach (var s in plan.strokes) foreach (Vector2 q in s.points)
        {
            var key = Vector2Int.FloorToInt(q / 8f);
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
            {
                var k = key + new Vector2Int(x, z);
                if (!roads.TryGetValue(k, out var list)) roads[k] = list = new List<(Vector2, float, bool)>();
                list.Add((q, s.halfWidth, s.erase));
            }
        }
        var patchAt = new Dictionary<Vector2Int, List<(Vector2 at, float radius, int species)>>();
        foreach (var d in drifts)
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
            {
                var k = Vector2Int.FloorToInt(d.at / 8f) + new Vector2Int(x, z);
                if (!patchAt.TryGetValue(k, out var list)) patchAt[k] = list = new List<(Vector2, float, int)>();
                list.Add(d);
            }
        int covered = 0;
        for (int z = 0; z < h; z++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + .5f) / w, v = (z + .5f) / h;
            var p = new Vector2(origin.x + u * data.size.x, origin.z + v * data.size.z);
            int px = Mathf.Min((int)(u * data.alphamapWidth), data.alphamapWidth - 1), pz = Mathf.Min((int)(v * data.alphamapHeight), data.alphamapHeight - 1);
            float lush = 0f, bare = splat[pz, px, dirt];
            foreach (int g in green) lush += splat[pz, px, g];
            if (roads.TryGetValue(Vector2Int.FloorToInt(p / 8f), out var near))
                foreach (var s in near)
                {
                    float d = (s.at - p).magnitude;
                    if (d > s.half + .5f) continue;
                    if (s.erase) { lush += bare; bare = 0f; } else { lush = Mathf.Min(lush, Mathf.InverseLerp(s.half - .1f, s.half + .5f, d)); bare = 1f - lush; }
                }
            // Thins out over the edge of the road instead of stopping at a line.
            float amount = Mathf.InverseLerp(.84f, .97f, lush);
            if (amount <= 0f || data.GetSteepness(u, v) > 40f || data.GetInterpolatedHeight(u, v) < 4.65f || Wet(p)) continue;
            Vector3 spot = new(p.x, data.GetInterpolatedHeight(u, v) + origin.y, p.y);
            if (TerrainLayerVegetation.Blocked(spot, exclusions, fields)) continue;
            bool swamp = swamps.Any(b => p.x > b.min.x && p.x < b.max.x && p.y > b.min.z && p.y < b.max.z);
            cover.grass[z * w + x] = (byte)Mathf.RoundToInt(amount * (swamp ? 150f : 255f));
            if (patchAt.TryGetValue(Vector2Int.FloorToInt(p / 8f), out var here)) foreach (var drift in here)
            {
                float d = (drift.at - p).magnitude / (drift.radius * (.8f + .4f * Mathf.PerlinNoise(p.x * .35f + 9f, p.y * .35f + 9f)));
                if (d >= 1f) continue;
                cover.species[z * w + x] = (byte)(drift.species + 1);
                cover.bloom[z * w + x] = (byte)Mathf.RoundToInt(amount * 255f * Mathf.InverseLerp(1f, .6f, d));
                break;
            }
            covered++;
        }
        EditorUtility.SetDirty(cover);
        AssetDatabase.SaveAssetIfDirty(cover);
        log.AppendLine($"padang rumput {covered * data.size.x / w * data.size.z / h:0} m2");
    }

    // ---- Fences, bushes, mushrooms, logs ----

    static void Fences(List<List<Vector2>> roads, List<Vector2> junctions)
    {
        System.Random others = random;
        random = new System.Random(1905); // everything else keeps its place
        int sections = 0, runs = 0, vines = 0;
        Bounds size = SizeOf(plan.models[Fence.first].prefab);
        foreach (var road in roads)
        {
            float next = 10f + Next() * 14f, whole = Length(road);
            int side = random.Next(2) * 2 - 1;
            var line = Walk(road, .5f).Select(s =>
            {
                var out2 = new Vector2(s.along.y, -s.along.x) * side;
                return (s.distance, a: s.at + out2 * (EdgeFrom(s.at, out2) + .75f), b: s.at - out2 * (EdgeFrom(s.at, -out2) + .75f));
            }).ToList();
            bool left = true;
            Vector2 joint = default;
            while (next < whole - 8f)
            {
                int want = 3 + random.Next(4), stood = 0, i = line.FindIndex(l => l.distance >= next);
                if (i < 0) break;
                for (int n = 0; n < want; n++)
                {
                    Vector2 from = n > 0 && stood > 0 ? joint : left ? line[i].a : line[i].b;
                    int j = i + 1;
                    int variant = Next() < .24f ? 5 + random.Next(4) : random.Next(5);
                    GameObject prefab = plan.models[Fence.first + variant].prefab;
                    float length = size.size.x;
                    while (j < line.Count && ((left ? line[j].a : line[j].b) - from).magnitude < length) j++;
                    if (j >= line.Count) break;
                    Vector2 to = from + ((left ? line[j].a : line[j].b) - from).normalized * length, middle = (from + to) * .5f;
                    i = j; joint = to;
                    Vector3 start = Ground(from), end = Ground(to);
                    bool clear = Mathf.Abs(start.y - end.y) < length * .32f && Mathf.Abs(Ground(middle).y - (start.y + end.y) * .5f) < .25f
                        && junctions.All(c => (c - middle).magnitude > 6f) && decks.All(d => (d.end - middle).magnitude > 5f)
                        && new[] { from, middle, to }.All(p => Dirt(p) < .3f && Free(p, .35f, .8f));
                    if (!clear) { if (stood > 0) break; continue; }
                    Quaternion turn = Quaternion.FromToRotation(Vector3.right, (end - start).normalized);
                    turn = Quaternion.LookRotation(Vector3.Cross((end - start).normalized, Vector3.up), Vector3.up);
                    if (Vector3.Dot(turn * Vector3.right, end - start) < 0f) turn *= Quaternion.Euler(0f, 180f, 0f);
                    turn = Quaternion.FromToRotation(turn * Vector3.right, (end - start).normalized) * turn;
                    plan.pieces.Add(new WildRoadPlan.Piece { model = Fence.first + variant, position = (start + end) * .5f - turn * new Vector3(size.center.x, 0f, 0f) + Vector3.down * .04f, rotation = turn, scale = 1f });
                    if (variant < 5 && Mathf.PerlinNoise(middle.x * .06f + 70f, middle.y * .06f + 70f) > .4f && Next() < .8f)
                    {
                        plan.pieces.Add(new WildRoadPlan.Piece { model = Vine.first + random.Next(2), position = (start + end) * .5f + Vector3.down * .04f, rotation = turn, scale = Mathf.Lerp(.92f, 1.05f, Next()) });
                        vines++;
                    }
                    foreach (Vector2 p in new[] { from, middle }) pending.Add((p, .25f));
                    stood++;
                }
                foreach (var p in pending) taken.Add(p);
                pending.Clear();
                if (stood > 0) { runs++; sections += stood; }
                next = Mathf.Max(next + 4f, line[Mathf.Min(i, line.Count - 1)].distance) + 9f + Next() * 16f;
                left = Next() < .5f ? left : !left;
            }
        }
        random = others;
        log.AppendLine($"pagar {sections} bagian dalam {runs} deret, {vines} berbunga, panjang bagian {size.size.x:0.00} tinggi {size.size.y:0.00} tengah {size.center}");
    }
    static readonly List<(Vector2, float)> pending = new();

    /// <summary>Old boards pressed into the road in little rows, now and then with a few round stones at the edge.</summary>
    static void Boards(List<List<Vector2>> roads)
    {
        System.Random others = random;
        random = new System.Random(640);
        int boards = 0, stones = 0;
        foreach (var road in roads)
        {
            float next = 7f + Next() * 9f;
            int left = 0;
            foreach (var (at, along, distance) in Walk(road, .4f))
            {
                if (distance < next) continue;
                if (left == 0) left = 2 + random.Next(3);
                Vector2 side = new(along.y, -along.x);
                Vector2 p = at + side * (Next() - .5f) * .5f;
                if (decks.Any(d => (d.end - p).magnitude < 4f) || Wet(p) || Dirt(p) < .5f) { next = distance + 3f; continue; }
                Put(Board, p, 0f, 0f, false, 0f);
                WildRoadPlan.Piece piece = plan.pieces[^1];
                Bounds b = SizeOf(plan.models[piece.model].prefab);
                Vector3 across = Ground(p + side) - Ground(p - side), ahead = Ground(p + along) - Ground(p - along);
                Quaternion level = Quaternion.LookRotation(ahead.normalized, Vector3.Cross(ahead, across).normalized) * Quaternion.Euler(0f, (Next() - .5f) * 16f, 0f);
                if (b.size.z > b.size.x) level *= Quaternion.Euler(0f, 90f, 0f);
                piece.rotation = level;
                piece.position = Ground(p) - level * (b.center * piece.scale) + level * Vector3.up * (b.extents.y * piece.scale * .45f);
                plan.pieces[^1] = piece;
                boards++; left--;
                if (Next() < .4f)
                {
                    float s = Next() < .5f ? 1f : -1f;
                    Vector2 q = at + side * s * (EdgeFrom(at, side * s) - .1f) + along * (Next() - .5f);
                    if (Free(q, .3f, .6f)) { Put(Pebble, q, Next() * 360f, .35f, true, -.03f); stones++; }
                }
                next = distance + (left > 0 ? 1.3f + Next() * .7f : 13f + Next() * 17f);
            }
        }
        random = others;
        log.AppendLine($"papan jalan {boards}, batu kecil {stones}");
    }

    /// <summary>Patches of one kind of flower: a border along the road, big ones on the open meadow, small ones in the forest.</summary>
    static void Drifts(List<List<Vector2>> roads)
    {
        System.Random others = random;
        random = new System.Random(77031);
        drifts.Clear();
        List<Bounds> swamps = WetlandDecor.FindSwamps();
        int last = -1, bunches = 0, shrubs = 0;
        bool Add(Vector2 p, float radius, float apart)
        {
            if (!OnGrass(p) || Wet(p) || swamps.Any(b => p.x > b.min.x && p.x < b.max.x && p.y > b.min.z && p.y < b.max.z)) return false;
            if (drifts.Any(d => (d.at - p).magnitude < d.radius + radius + apart)) return false;
            int species;
            do species = random.Next(6); while (species == last || drifts.Any(d => d.species == species && (d.at - p).magnitude < 16f));
            last = species;
            drifts.Add((p, radius, species));
            return true;
        }
        foreach (var road in roads)
        {
            float next = 4f;
            int side = 1;
            foreach (var (at, along, distance) in Walk(road, 1f))
            {
                if (distance < next) continue;
                side = -side;
                Vector2 out2 = new Vector2(along.y, -along.x) * side;
                float radius = Mathf.Lerp(1.5f, 2.6f, Next());
                next = distance + (Add(at + out2 * (EdgeFrom(at, out2) + radius * .8f + .3f), radius, .6f) ? Mathf.Lerp(5f, 10f, Next()) : 1.5f);
            }
        }
        for (int n = 0, big = 0; n < 4000 && big < 46; n++)
        {
            Vector2 p = plan.savannaCentre + new Vector2((Next() * 2f - 1f) * plan.savannaSize.x, (Next() * 2f - 1f) * plan.savannaSize.y);
            if (plan.Savanna(p) > .5f && Add(p, Mathf.Lerp(2.4f, 4.4f, Next()), 2f)) big++;
        }
        for (int n = 0, small = 0; n < 9000 && small < 170; n++)
            if (Add(new Vector2(origin.x + Next() * data.size.x, origin.z + Next() * data.size.z), Mathf.Lerp(1.6f, 3f, Next()), 5f)) small++;
        // A few bunches of every patch are objects of their own, for the butterflies; the rest is part of the meadow cover.
        foreach (var d in drifts)
        {
            for (int k = 0; k < 4; k++)
            {
                Vector2 p = d.at + Around() * d.radius * .6f * Mathf.Sqrt(Next());
                if (Dirt(p) > .3f || !Free(p, .2f, .7f)) continue;
                Put(Bunches[d.species], p, Next() * 360f, .2f); bunches++;
            }
            if (d.species > 1 || Next() > .75f) continue;
            for (int k = 0; k < 2; k++)
            {
                Vector2 p = d.at + Around() * d.radius * .95f;
                if (Dirt(p) > .1f || !Free(p, .4f, .9f)) continue;
                Put(Shrubs[d.species], p, Next() * 360f, .4f); shrubs++;
            }
        }
        int patches = drifts.Count;
        foreach (var piece in plan.pieces)
        {
            var p = new Vector2(piece.position.x, piece.position.z);
            if (piece.model >= Bush.first && piece.model < Bush.first + Bush.prefabs.Length) drifts.Add((p, 2.7f, 6));
            else if (piece.model >= Fence.first && piece.model < Fence.first + Fence.prefabs.Length) { Vector2 along = new Vector2((piece.rotation * Vector3.right).x, (piece.rotation * Vector3.right).z) * .7f; drifts.Add((p + along, .95f, 6)); drifts.Add((p - along, .95f, 6)); }
            else if (piece.model >= Wood.first && piece.model < Wood.first + Wood.prefabs.Length) drifts.Add((p, 1.7f, 6));
        }
        foreach (Vector2 tree in trees) drifts.Add((tree, 1.3f, 6));
        random = others;
        log.AppendLine($"petak bunga {patches}, rumpun {bunches}, semak bunga {shrubs}");
    }

    static bool OnGrass(Vector2 p)
    {
        int x = Mathf.Clamp((int)((p.x - origin.x) / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1), z = Mathf.Clamp((int)((p.y - origin.z) / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float other = 0f;
        for (int i = 0; i < data.alphamapLayers; i++) if (i == dirt || data.terrainLayers[i].name.Contains("Sand") || data.terrainLayers[i].name.Contains("Rock")) other += splat[z, x, i];
        return other < .25f && Raw(p) > 7f;
    }

    static void Forest(List<List<Vector2>> roads)
    {
        System.Random others = random;
        random = new System.Random(2231);
        List<Bounds> swamps = WetlandDecor.FindSwamps();
        List<Vector2> way = roads.SelectMany(r => Walk(r, 2f).Select(w => w.at)).ToList();
        int bushes = 0, caps = 0, logs = 0;
        // Round bushes in little groups at the feet of the trees, as an edge to the open meadow.
        for (int n = 0; n < 9000 && bushes < 520; n++)
        {
            Vector2 c = trees[random.Next(trees.Count)];
            if (plan.Savanna(c) > .6f || swamps.Any(b => b.Contains(new Vector3(c.x, b.center.y, c.y)))) continue;
            int group = 2 + random.Next(4);
            Vector2 at = c + Around() * Mathf.Lerp(2.2f, 3.6f, Next());
            for (int k = 0; k < group; k++)
            {
                Vector2 p = at + (k == 0 ? Vector2.zero : Around() * Mathf.Lerp(1.5f, 3.1f, Next()));
                if (!OnGrass(p) || !Free(p, .7f, 1.4f) || Enumerable.Range(0, 8).Any(s => Dirt(p + new Vector2(Mathf.Cos(s * .785f), Mathf.Sin(s * .785f)) * 1.5f) > .2f)) continue;
                Put(Bush, p, Next() * 360f, .7f, false, -.05f); bushes++;
            }
        }
        // Thickets along the road: a row of big shrubs behind the verge, now on one side, now on the other.
        int thickets = 0;
        foreach (var road in roads)
        {
            float next = 8f + Next() * 8f;
            int side = random.Next(2) * 2 - 1, left = 0;
            foreach (var (at, along, distance) in Walk(road, .5f))
            {
                if (distance < next) continue;
                if (left == 0) { left = 4 + random.Next(5); if (Next() < .6f) side = -side; }
                Vector2 out2 = new Vector2(along.y, -along.x) * side;
                Vector2 p = at + out2 * (EdgeFrom(at, out2) + Mathf.Lerp(2.3f, 3.6f, Next()));
                left--;
                next = distance + (left > 0 ? Mathf.Lerp(1.7f, 2.5f, Next()) : Mathf.Lerp(8f, 16f, Next()));
                if (plan.Savanna(p) > .75f || !OnGrass(p) || !Free(p, .8f, 1.3f) || Enumerable.Range(0, 8).Any(s => Dirt(p + new Vector2(Mathf.Cos(s * .785f), Mathf.Sin(s * .785f)) * 1.5f) > .3f)) continue;
                Put(Bush, p, Next() * 360f, .8f, false, -.05f); bushes++; thickets++;
            }
        }
        for (int n = 0; n < 4000 && caps < 150; n++)
        {
            Vector2 p = trees[random.Next(trees.Count)] + Around() * Mathf.Lerp(.95f, 1.8f, Next());
            if (!OnGrass(p) || !Free(p, .25f, .8f)) continue;
            Put(Toadstool, p, Next() * 360f, .25f); caps++;
        }
        for (int n = 0; n < 3000 && logs < 26; n++)
        {
            Vector2 p = way[random.Next(way.Count)] + Around() * Mathf.Lerp(3.5f, 7f, Next());
            if (!OnGrass(p) || !Free(p, 1.3f, 1.8f) || way.Any(w => (w - p).sqrMagnitude < 10f) || plan.pieces.Any(q => q.model >= Wood.first && q.model < Wood.first + 4 && (new Vector2(q.position.x, q.position.z) - p).sqrMagnitude < 500f)) continue;
            Put(Wood, p, Next() * 360f, 1.2f, true); logs++;
        }
        random = others;
        log.AppendLine($"semak {bushes} (di jalan {thickets}), jamur {caps}, kayu {logs}");
    }

    static Vector2 Around() { float a = Next() * Mathf.PI * 2f; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
}
