#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Gives every thing that can be carried or put down a model of its real size (Prefabs/Items/Carried). Menu: Tools/Nature Paradise/Carried Item Models,
/// or the file "request-model" in Temp/WaterPreview. Running it again makes the same models anew; models set by hand on other items are left alone.
/// </summary>
[InitializeOnLoad]
public static class HeldItemModels
{
    const string Root = "Assets/Nature  Paradaise/", Target = Root + "Prefabs/Items/Carried/", Farm = "Pack/Toon Series/Toon Farm Pack/Prefabs/Props/", Food = Farm + "Food & Beverages/", Sacks = Farm + "Farming Props/";
    static readonly Dictionary<string, Material> paints = new();

    static HeldItemModels() => EditorApplication.update += () =>
    {
        const string request = "Temp/WaterPreview/request-model";
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request); var said = new List<string>();
        try { Build(said); } catch (Exception e) { said.Add("GAGAL " + e); }
        File.WriteAllLines("Temp/WaterPreview/model.txt", said.Append("DONE"));
    };

    [MenuItem("Tools/Nature Paradise/Carried Item Models")]
    static void FromMenu() { var said = new List<string>(); Build(said); Debug.Log("[MODEL] " + string.Join("\n", said)); }

    static void Build(List<string> said)
    {
        Directory.CreateDirectory(Target); AssetDatabase.Refresh(); paints.Clear();
        var items = AssetDatabase.FindAssets("t:ItemSO", new[] { Root.TrimEnd('/') }).Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).Distinct().ToList();
        void Give(GameObject prefab, params string[] names)
        {
            foreach (string name in names)
            {
                var found = items.Where(i => string.Equals(i.name, name, StringComparison.OrdinalIgnoreCase)).ToList(); if (found.Count == 0) said.Add("tidak ada barang " + name);
                foreach (var item in found) { item.worldPrefab = prefab; item.worldScale = Vector3.one; EditorUtility.SetDirty(item); said.Add($"{item.name} = {prefab.name}"); }
            }
        }

        Give(Logs("Wood", new(.50f, .33f, .20f), new(.87f, .68f, .44f)), "Wood");
        Give(Logs("Wood Oak", new(.38f, .25f, .16f), new(.80f, .58f, .36f)), "Wood Oak");
        Give(Logs("Wood Fir", new(.45f, .24f, .17f), new(.90f, .66f, .42f)), "Wood Fir");
        Give(Logs("Wood Birch", new(.90f, .87f, .80f), new(.93f, .79f, .56f)), "Wood Birch");
        Give(Logs("Wood Coconut", new(.60f, .52f, .42f), new(.84f, .70f, .50f)), "Wood Coconut");
        Give(Bamboo(), "Bamboo"); Give(Grass("Grass", new(.42f, .68f, .22f), new(.60f, .80f, .32f)), "Grass"); Give(Stones(), "Stone");
        Give(Fluff("Wool", new(.95f, .93f, .88f)), "Wool"); Give(Fluff("Alpaca Fiber", new(.85f, .71f, .54f)), "Alpaca Fiber");

        Give(From("Animal Feed", Sacks + "TFP_Cereal_Sack_01B", .36f), "Animal Feed"); Give(From("Poultry Feed", Sacks + "TFP_Potato_Sack_01A", .34f), "Poultry Feed");
        Give(From("Fish Feed", Sacks + "TFP_Industrial_Seed_Bag_02A", .38f), "Fish Feed"); Give(From("Feed Concentrate", Sacks + "TFP_Cereal_Sack_01A", .34f), "Feed Concentrate");
        Give(From("Sack Pale", Sacks + "TFP_Industrial_Seed_Bag_01A", .36f), "Urea"); Give(From("Sack Orange", Sacks + "TFP_Industrial_Seed_Bag_03A", .36f), "Phosphate");
        Give(From("Sack Tied", Sacks + "TFP_Potato_Sack_02A", .33f), "Calcium"); Give(From("Sack Folded", Sacks + "TFP_Cereal_Sack_02B", .34f), "Potassium");
        Give(From("Milk", Food + "TFP_Milk_Bottle_01A", .27f), "Milk"); Give(From("Goat Milk", Food + "TFP_Milk_Bottle_02A", .27f), "Goat Milk");
        Give(From("Medicine", Food + "TFP_Bottle_08A", .24f), "Animal Medicine"); Give(From("Medicine Strong", Food + "TFP_Bottle_03A", .25f), "Animal Medicine Strong"); Give(From("Medicine Premium", Food + "TFP_Bottle_07A", .25f), "Animal Medicine Premium");
        Give(From("Animal Treat", Farm + "Produce/TFP_Carrot_01A", .21f), "Animal Treat");
        Give(From("Hen Egg", Food + "TFP_Raw_Egg_01A", .12f), "Egg"); Give(From("Duck Egg", Food + "TFP_Raw_Egg_01B", .13f), "Duck Egg"); Give(From("Goose Egg", Food + "TFP_Raw_Egg_01A", .16f), "Goose Egg"); Give(From("Ostrich Egg", Food + "TFP_Raw_Egg_01A", .22f), "Ostrich Egg");
        Give(From("Jar White", Food + "TFP_Jar_01A", .18f), "Pellet Bait", "Organic Crop Booster", "Crop Booster 20"); Give(From("Jar Blue", Food + "TFP_Jar_01B", .18f), "Worm Bait", "Premium Crop Booster", "Divine Crop Booster"); Give(From("Jar Gold", Food + "TFP_Honey_Jar_01A", .18f), "Shrimp Bait", "Deluxe Crop Booster");
        Give(From("Stamina Berry", "Prefabs/Crops/G01/NP_Raspberry_Harvest", .2f), "Stamina Berry");

        Give(AssetDatabase.LoadAssetAtPath<GameObject>(Target + "Jar White.prefab"), "Basic Bait", "Wood Ash"); Give(AssetDatabase.LoadAssetAtPath<GameObject>(Target + "Jar Blue.prefab"), "Quality Bait", "Premium Bait"); Give(AssetDatabase.LoadAssetAtPath<GameObject>(Target + "Jar Gold.prefab"), "Deluxe Bait", "Blessing Dewi Sri");
        Give(AssetDatabase.LoadAssetAtPath<GameObject>(Target + "Sack Folded.prefab"), "Leaf Compost"); Give(From("Compost", Sacks + "TFP_Potato_Sack_01B", .34f), "Compost"); Give(From("Soybean", Sacks + "TFP_Cereal_Sack_02A", .34f), "Soybean");
        Give(From("Livestock Manure", Sacks + "TFP_Manure_01A", .3f), "Livestock Manure"); Give(From("Poultry Manure", Sacks + "TFP_Manure_02A", .24f), "Poultry Manure");
        Give(From("Corn", Farm + "Produce/TFP_Ear_Corn_01A", .27f), "Corn"); Give(From("Bread", Food + "TFP_Bread_01A", .28f), "Bread"); Give(Grass("Dry Grass", new(.80f, .66f, .34f), new(.90f, .79f, .48f)), "Dry Grass"); Give(Fluff("Mountain Moss", new(.36f, .52f, .22f)), "Mountain Moss");
        Give(From("Sacred Flower", "Prefabs/Crops/G14/NP_Moonflower_Harvest", .26f), "Sacred Flower"); Give(Dish("Vegetable Soup", new(.86f, .48f, .18f), false), "Vegetable Soup"); Give(Dish("Fish Soup", new(.90f, .80f, .55f), false), "Fish Soup"); Give(Dish("Omelette", new(.96f, .78f, .28f), true), "Omelette");
        Give(Dish("Fried Egg", default, true), "Fried Egg"); Give(Drink(), "Fruit Milk");

        var pouch = From("Seed Pouch", Sacks + "TFP_Potato_Sack_02A", .17f); int seeds = 0;
        foreach (var item in items.Where(i => i.IsSeed && i.treeDefinition == null && (i.worldPrefab == null || i.worldPrefab == pouch))) { item.worldPrefab = pouch; item.worldScale = Vector3.one; EditorUtility.SetDirty(item); seeds++; }
        said.Add(seeds + " benih = " + pouch.name);

        // Two fish and some special fruits had none: they take the nearest relative.
        void Like(string name, string other)
        {
            var item = items.FirstOrDefault(i => i.name == name); var model = items.FirstOrDefault(i => i.name == other); if (item == null || model == null || model.worldPrefab == null) { said.Add($"tidak bisa: {name} seperti {other}"); return; }
            if (item.worldPrefab != null && item.worldPrefab != model.worldPrefab) return;
            item.worldPrefab = model.worldPrefab; item.worldScale = model.worldScale; EditorUtility.SetDirty(item); said.Add($"{name} seperti {other}");
        }
        foreach (string tree in new[] { "Oak Seedling", "Pine Seedling", "Wild Small Seedling", "Coconut Seedling" }) Like(tree, "Apple Seedling");
        Like("Tuna", "Mackerel"); Like("Marlin", "Galestrike Marlin");
        foreach (var item in items.Where(i => i.worldPrefab == null && i.name.EndsWith(" Mutation")).ToList()) Like(item.name, item.name.Replace(" Mutation", ""));
        // Fruit in its true proportions: an apple is not bigger than a watermelon.
        foreach (var (name, size) in new[] { ("Apple Fruit", .13f), ("Orange Fruit", .13f), ("Pear Fruit", .15f), ("Mango Fruit", .16f), ("Avocado Fruit", .15f), ("Guava Fruit", .13f), ("Cherry Fruit", .14f), ("Rambutan Fruit", .15f), ("Banana Fruit", .25f), ("Coconut Fruit", .22f), ("Durian Fruit", .32f), ("OilPalm Fruit", .30f), ("Watermelon", .34f), ("Melon", .28f), ("Cabbage", .27f), ("Cauliflower", .27f), ("Broccoli", .22f) })
            foreach (var item in items.Where(i => i.worldPrefab != null && (i.name == name || i.name == name + " Mutation")))
            {
                var made = (GameObject)PrefabUtility.InstantiatePrefab(item.worldPrefab); var box = Box(made).size / made.transform.localScale.x; Object.DestroyImmediate(made);
                float scale = size / Mathf.Max(box.x, box.y, box.z); said.Add($"{item.name}: skala {item.worldScale.x:0.00} = {scale:0.00}"); item.worldScale = Vector3.one * scale; EditorUtility.SetDirty(item);
            }
        AssetDatabase.SaveAssets();
        foreach (var item in items.Where(i => i.worldPrefab == null && !JunkModels.Has(i) && i.HasHeldWorldAction)) said.Add("MASIH TANPA MODEL: " + item.name);
    }

    // ---------- Models ----------

    static Material Paint(string name, Color color)
    {
        if (paints.TryGetValue(name, out var have)) return have;
        string path = Target + "Mat " + name + ".mat"; var made = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (made == null) { made = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(made, path); }
        made.SetColor("_BaseColor", color); made.SetFloat("_Smoothness", .05f); EditorUtility.SetDirty(made); return paints[name] = made;
    }

    /// <summary>A model from a pack, at the wanted size, standing on its own foot.</summary>
    static GameObject From(string name, string path, float size)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path + ".prefab"); if (source == null) throw new Exception("tidak ada " + path);
        var root = new GameObject(name); Put(root.transform, source, Vector3.zero, Vector3.zero, size); return Save(root, name);
    }

    static void Put(Transform root, GameObject source, Vector3 at, Vector3 turn, float size)
    {
        var made = (GameObject)PrefabUtility.InstantiatePrefab(source); made.transform.SetParent(root, false); made.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(turn));
        foreach (var part in made.GetComponentsInChildren<Collider>(true)) part.enabled = false;
        var box = Box(made); made.transform.localScale *= size / Mathf.Max(box.size.x, box.size.y, box.size.z); box = Box(made);
        made.transform.position += at - new Vector3(box.center.x, box.min.y, box.center.z);
    }

    static Bounds Box(GameObject thing) { var all = thing.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(); var box = all[0].bounds; foreach (var r in all) box.Encapsulate(r.bounds); return box; }

    static GameObject Save(GameObject root, string name) { var saved = PrefabUtility.SaveAsPrefabAsset(root, Target + name + ".prefab"); Object.DestroyImmediate(root); return saved; }

    /// <summary>Flat-sided shapes collected into one mesh, one part for each colour.</summary>
    sealed class Shape
    {
        readonly List<Vector3> points = new(); readonly List<List<int>> parts = new();
        public Shape(int colours) { for (int i = 0; i < colours; i++) parts.Add(new()); }
        public void Face(int part, params Vector3[] corners) { int first = points.Count; points.AddRange(corners); for (int i = 2; i < corners.Length; i++) parts[part].AddRange(new[] { first, first + i - 1, first + i }); }
        /// <summary>A round stick from a to b; ends may have a colour of their own.</summary>
        public void Stick(Vector3 a, Vector3 b, float ra, float rb, int sides, int part, int end, float turn = 0)
        {
            var way = (b - a).normalized; var side = Vector3.Cross(way, Mathf.Abs(way.y) > .9f ? Vector3.right : Vector3.up).normalized; var up = Vector3.Cross(side, way);
            Vector3 On(Vector3 c, float r, int i) { float t = (i / (float)sides + turn) * Mathf.PI * 2; return c + (side * Mathf.Cos(t) + up * Mathf.Sin(t)) * r; }
            for (int i = 0; i < sides; i++)
            {
                Out(part, (a + b) * .5f, On(a, ra, i), On(a, ra, i + 1), On(b, rb, i + 1), On(b, rb, i));
                Out(end, (a + b) * .5f, a, On(a, ra, i), On(a, ra, i + 1)); Out(end, (a + b) * .5f, b, On(b, rb, i), On(b, rb, i + 1));
            }
        }
        /// <summary>A face that looks away from the middle, whatever the order of its corners.</summary>
        public void Out(int part, Vector3 middle, params Vector3[] c)
        {
            var n = Vector3.Cross(c[1] - c[0], c[2] - c[0]); var centre = c.Aggregate(Vector3.zero, (s, p) => s + p) / c.Length; if (Vector3.Dot(n, centre - middle) < 0) Array.Reverse(c); Face(part, c);
        }
        public GameObject Finish(string name, params Material[] paint)
        {
            float low = points.Min(p => p.y); var mesh = new Mesh { name = name, subMeshCount = parts.Count }; mesh.SetVertices(points.Select(p => p - Vector3.up * low).ToList());
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = Target + "Mesh " + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old != null) { EditorUtility.CopySerialized(mesh, old); mesh = old; } else AssetDatabase.CreateAsset(mesh, path);
            var root = new GameObject(name); root.AddComponent<MeshFilter>().sharedMesh = mesh; root.AddComponent<MeshRenderer>().sharedMaterials = paint; return Save(root, name);
        }
    }

    static Material Rope => Paint("Rope", new(.84f, .70f, .45f));

    static void Tie(Shape shape, int part, float x, float ry, float rz, float cy, float thick)
    {
        const int Steps = 12; Vector3 At(int i) { float t = i * Mathf.PI * 2 / Steps; return new(x, cy + Mathf.Sin(t) * ry, Mathf.Cos(t) * rz); }
        for (int i = 0; i < Steps; i++) shape.Stick(At(i), At(i + 1), thick, thick, 5, part, part);
    }

    static GameObject Logs(string name, Color bark, Color cut)
    {
        var s = new Shape(3); const float r = .062f; var where = new[] { (0f, -r * 1.02f, .20f), (0f, r * 1.02f, .215f), (r * 1.76f, 0f, .205f) }; int n = 0;
        foreach (var (y, z, half) in where) { float off = (n - 1) * .012f; s.Stick(new(-half + off, y, z), new(half + off, y, z), r, r * .94f, 9, 0, 1, n++ * .13f); }
        // A cut-off twig, so that it reads as wood from above.
        s.Stick(new(.06f, r * 1.76f, 0), new(.10f, r * 1.76f + .095f, .035f), .02f, .016f, 6, 0, 1);
        Tie(s, 2, -.10f, .118f, .135f, .05f, .009f); Tie(s, 2, .115f, .118f, .135f, .05f, .009f);
        return s.Finish(name, Paint(name + " Bark", bark), Paint(name + " Cut", cut), Rope);
    }

    static GameObject Bamboo()
    {
        var s = new Shape(3); var spots = new[] { (-.035f, -.036f), (-.035f, .036f), (.03f, -.07f), (.03f, 0f), (.03f, .07f) }; int n = 0;
        foreach (var (y, z) in spots)
        {
            float half = .24f - n % 3 * .015f; const float r = .033f; n++;
            for (int k = 0; k < 4; k++) { float a = Mathf.Lerp(-half, half, k / 4f), b = Mathf.Lerp(-half, half, (k + 1) / 4f); s.Stick(new(a, y, z), new(b, y, z), r, r, 8, 0, 1); if (k > 0) s.Stick(new(a - .006f, y, z), new(a + .006f, y, z), r * 1.14f, r * 1.14f, 8, 1, 1); }
        }
        Tie(s, 2, -.09f, .078f, .112f, 0, .009f); Tie(s, 2, .09f, .078f, .112f, 0, .009f);
        return s.Finish("Bamboo", Paint("Bamboo", new(.47f, .66f, .28f)), Paint("Bamboo Ring", new(.78f, .80f, .50f)), Rope);
    }

    /// <summary>A sheaf of fresh grass, tied in the middle.</summary>
    static GameObject Grass(string name, Color one, Color two)
    {
        var s = new Shape(3); var dice = new System.Random(7); float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        for (int i = 0; i < 90; i++)
        {
            float turn = Roll(0, Mathf.PI * 2), r = Mathf.Sqrt(Roll(0, 1)) * .05f; var mid = new Vector3(0, Mathf.Sin(turn) * r, Mathf.Cos(turn) * r); int part = i % 3 == 0 ? 1 : 0;
            void Blade(float way, float length, float spread)
            {
                var knee = mid + new Vector3(way * length * .55f, mid.y * spread * .5f, mid.z * spread * .5f); var tip = mid + new Vector3(way * length, mid.y * spread - length * .12f, mid.z * spread); float w = .011f;
                var side = new Vector3(0, Mathf.Cos(turn), -Mathf.Sin(turn)) * w; var deep = new Vector3(0, Mathf.Sin(turn), Mathf.Cos(turn)) * w * .5f;
                s.Out(part, mid - deep * 9, mid - side, mid + side, knee + side, knee - side); s.Out(part, mid + deep * 9, mid - side - deep, mid + side - deep, knee + side - deep, knee - side - deep);
                s.Out(part, knee - deep * 9, knee - side, knee + side, tip); s.Out(part, knee + deep * 9, knee - side - deep, knee + side - deep, tip - deep);
            }
            Blade(1, Roll(.19f, .27f), Roll(1.6f, 2.5f)); Blade(-1, Roll(.11f, .15f), Roll(1.1f, 1.7f));
        }
        Tie(s, 2, 0, .057f, .057f, 0, .011f); Tie(s, 2, .02f, .057f, .057f, 0, .011f);
        return s.Finish(name, Paint(name, one), Paint(name + " Light", two), Rope);
    }

    static GameObject Stones()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Map/TerrainData/Pulau_A/Rock_Pulau_A_Detail.prefab"); var root = new GameObject("Stone"); var t = root.transform;
        Put(t, source, new(-.085f, 0, .02f), new(0, 20, 0), .19f); Put(t, source, new(.09f, 0, .045f), new(0, 150, 0), .18f); Put(t, source, new(.02f, 0, -.085f), new(0, 265, 0), .17f); Put(t, source, new(.005f, .085f, .01f), new(6, 80, 4), .17f);
        var paint = Paint("Stone", new(.66f, .67f, .68f)); foreach (var r in root.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => paint).ToArray();
        return Save(root, "Stone");
    }

    const string Table = Farm + "Furniture & Interior Props/";
    static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(Root + path + ".prefab");

    /// <summary>Soup in a bowl, or an egg dish on a plate.</summary>
    static GameObject Dish(string name, Color food, bool plate)
    {
        var root = new GameObject(name); Put(root.transform, Load(Table + (plate ? "TFP_Kitchen_Plate_01A" : "TFP_Kitchen_Bowl_01A")), Vector3.zero, Vector3.zero, plate ? .27f : .22f); var box = Box(root);
        if (name == "Fried Egg") Put(root.transform, Load(Food + "TFP_Egg_01A"), new(0, box.size.y * .55f, 0), Vector3.zero, .19f);
        else
        {
            var part = new GameObject("Food"); part.transform.SetParent(root.transform, false); part.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(plate ? "New-Sphere.fbx" : "New-Cylinder.fbx"); part.AddComponent<MeshRenderer>().sharedMaterial = Paint(name, food);
            part.transform.localPosition = new(0, box.size.y * (plate ? .8f : .78f), 0); part.transform.localScale = plate ? new(.19f, .05f, .11f) : new(box.size.x * .8f, .004f, box.size.z * .8f);
        }
        return Save(root, name);
    }

    static GameObject Drink()
    {
        var root = new GameObject("Fruit Milk"); Put(root.transform, Load(Food + "TFP_Milk_Bottle_01A"), Vector3.zero, Vector3.zero, .26f); var paint = Paint("Fruit Milk", new(.96f, .62f, .68f));
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => paint).ToArray(); return Save(root, "Fruit Milk");
    }

    static GameObject Fluff(string name, Color color)
    {
        var root = new GameObject(name); var ball = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx"); var paint = Paint(name, color); var dice = new System.Random(3); float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        for (int i = 0; i < 14; i++)
        {
            var part = new GameObject("Puff"); part.transform.SetParent(root.transform, false); part.AddComponent<MeshFilter>().sharedMesh = ball; part.AddComponent<MeshRenderer>().sharedMaterial = paint;
            float t = i * 2.4f, up = i / 13f; float r = .105f * Mathf.Sin(Mathf.Acos(1 - 1.7f * up)); part.transform.localPosition = new(Mathf.Cos(t) * r * 1.25f, .055f + up * .13f, Mathf.Sin(t) * r); part.transform.localScale = Vector3.one * Roll(.11f, .15f);
        }
        return Save(root, name);
    }
}
#endif
