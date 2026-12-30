using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// "request-berburu" in Temp/WaterPreview: builds everything hunting needs: models of the bow, spear, slingshot and arrow,
// loot (meat, hide, fang), their items and icons (photographed from the models), the hand entries, a hunting tab at the
// blacksmith's, the grey wolf material and the list Resources/Wildlife/Hunting Items. Safe to run again: updates in place.
[InitializeOnLoad]
internal static class HuntingItemBuilder
{
    const string Root = "Assets/Nature  Paradaise", Folder = Root + "/Prefabs/Player/Tools/Berburu";
    const string Icons = Root + "/Textures/UI/Icons/Tools", Dog = Root + "/Pack/Toon Series/Toon Farm Pack";
    static string Requests => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static HuntingItemBuilder() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Requests, "request-berburu");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        string result;
        try { Build(); result = "DONE"; }
        catch (System.Exception e) { result = e + "\nDONE"; }
        File.WriteAllText(Path.Combine(Requests, "berburu.txt"), result);
    }

    static Material wood, dark, leather, metal, stone, feather, cream, meat, bone, cord, hide;

    static void Build()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        wood = Paint("Kayu", new Color(.62f, .38f, .19f)); dark = Paint("Kayu Tua", new Color(.36f, .21f, .12f));
        leather = Paint("Kulit", new Color(.55f, .26f, .16f)); metal = Paint("Besi", new Color(.68f, .73f, .76f), .5f);
        stone = Paint("Batu", new Color(.56f, .57f, .58f)); feather = Paint("Bulu", new Color(.86f, .3f, .24f));
        cream = Paint("Krem", new Color(.96f, .9f, .78f)); meat = Paint("Daging", new Color(.82f, .33f, .29f), .35f);
        bone = Paint("Tulang", new Color(.95f, .91f, .8f), .35f); hide = Paint("Kulit Hewan", new Color(.7f, .48f, .3f));
        cord = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Berburu Tali.mat");
        if (cord == null) AssetDatabase.CreateAsset(cord = new Material(Shader.Find("Universal Render Pipeline/Unlit")), Folder + "/Berburu Tali.mat");
        cord.SetColor("_BaseColor", new Color(.93f, .88f, .76f));
        Save(cord);

        GameObject arrow = Prefab("Anak Panah", ArrowParts), bow = Prefab("Busur", BowParts), spear = Prefab("Tombak", SpearParts), sling = Prefab("Ketapel", SlingParts);
        GameObject steak = Prefab("Daging Buruan", MeatParts), skin = Prefab("Kulit Hewan", HideParts), tooth = Prefab("Taring", FangParts);

        ItemSO bowItem = Item("Tools/Bow Tool", "item.bow_tool", "Busur", bow, ItemCategory.Tool, 1200, 0, PlayerToolType.Bow, "Tahan untuk menarik tali, lepas untuk memanah. Makin lama ditarik, makin jauh dan kuat. Memakai Anak Panah.", new Vector3(8f, -62f, 40f));
        ItemSO spearItem = Item("Tools/Spear Tool", "item.spear_tool", "Tombak", spear, ItemCategory.Tool, 60, 0, PlayerToolType.Spear, "Ketuk untuk menusuk, tahan lalu lepas untuk melempar. Satu tombak habis tiap lemparan, tapi bisa dipungut lagi. Tas memuat paling banyak 30.", new Vector3(-45f, 90f, 0f));
        ItemSO slingItem = Item("Tools/Slingshot Tool", "item.slingshot_tool", "Ketapel", sling, ItemCategory.Tool, 300, 0, PlayerToolType.Slingshot, "Senjata ringan untuk hewan kecil. Memakai Batu sebagai peluru.", new Vector3(10f, -25f, 12f));
        ItemSO arrowItem = Item("Materials/Arrow", "item.arrow", "Anak Panah", arrow, ItemCategory.Material, 8, 2, PlayerToolType.None, "Peluru busur. Yang meleset menancap di tanah dan bisa dipungut lagi.", new Vector3(-45f, 90f, 0f));
        ItemSO meatItem = Item("Food/Wild Meat", "item.wild_meat", "Daging Buruan", steak, ItemCategory.Food, 0, 90, PlayerToolType.None, "Daging segar hasil berburu di Pulau C.", new Vector3(24f, -150f, 0f));
        meatItem.foodPreparation = FoodPreparation.Raw; meatItem.refrigeratorCategory = RefrigeratorCategory.Ingredient; meatItem.isAnimalProduct = true; meatItem.canDropToWorld = true; Save(meatItem);
        ItemSO hideItem = Item("Materials/Animal Hide", "item.animal_hide", "Kulit Hewan", skin, ItemCategory.Material, 0, 130, PlayerToolType.None, "Kulit hasil berburu. Bernilai jual bagus.", new Vector3(62f, 0f, 0f));
        ItemSO fangItem = Item("Materials/Fang", "item.fang", "Taring", tooth, ItemCategory.Material, 0, 180, PlayerToolType.None, "Taring binatang buas Lv.3 ke atas.", new Vector3(0f, -90f, 0f));

        var hands = Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath);
        Hand(hands, "Bow", PlayerToolType.Bow, bow); Hand(hands, "Spear", PlayerToolType.Spear, spear); Hand(hands, "Slingshot", PlayerToolType.Slingshot, sling);
        Save(hands);

        var shop = new SerializedObject(Resources.Load<ShopCatalogSO>("Shops/Blacksmith Materials"));
        SerializedProperty tabs = shop.FindProperty("tabs");
        int at = Enumerable.Range(0, tabs.arraySize).Where(i => tabs.GetArrayElementAtIndex(i).FindPropertyRelative("title").stringValue == "Berburu").DefaultIfEmpty(-1).First();
        if (at < 0) { at = tabs.arraySize++; }
        SerializedProperty tab = tabs.GetArrayElementAtIndex(at), list = tab.FindPropertyRelative("items");
        tab.FindPropertyRelative("title").stringValue = "Berburu";
        tab.FindPropertyRelative("sellInventory").boolValue = false;
        ItemSO[] sold = { bowItem, spearItem, slingItem, arrowItem };
        list.arraySize = sold.Length;
        for (int i = 0; i < sold.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sold[i];
        shop.ApplyModifiedPropertiesWithoutUndo();
        Save(shop.targetObject);

        const string ListPath = Root + "/Resources/Wildlife/Hunting Items.asset";
        var items = AssetDatabase.LoadAssetAtPath<HuntingItems>(ListPath);
        if (items == null) AssetDatabase.CreateAsset(items = ScriptableObject.CreateInstance<HuntingItems>(), ListPath);
        items.meat = meatItem; items.hide = hideItem; items.fang = fangItem; items.arrow = arrowItem;
        items.spear = spearItem;
        items.dogBark = Controller("Bark_Regular"); items.dogLie = Controller("Lie_Regular");
        items.stone = AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/Materials/Stone.asset");
        items.wolf = AssetDatabase.LoadAssetAtPath<GameObject>(Dog + "/Prefabs/Animals/Dogs/TFP_Dog_01A.prefab");
        items.wolfIdle = Clip("Idle_01_Regular"); items.wolfWalk = Clip("Walk_Regular"); items.wolfTrot = Clip("Trot_Regular");
        items.wolfRun = Clip("Galop_Regular"); items.wolfBark = Clip("Bark_Regular");
        items.wolfMaterial = WolfMaterial(items.wolf);
        Save(items);
        ItemCatalog.Invalidate();
    }

    static AnimatorController Controller(string name) => AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Dog}/Animations/Animal Animations/Dog/TFP_Dog_01_{name}.controller");

    static AnimationClip Clip(string name)
    {
        var controller = Controller(name);
        return controller != null ? controller.animationClips.FirstOrDefault() : null;
    }

    // The farm pack shares one palette texture: the few colours the dog uses are read out and turned to wolf grey in a small copy.
    static Material WolfMaterial(GameObject dog)
    {
        var skin = dog.GetComponentInChildren<SkinnedMeshRenderer>();
        Material source = skin.sharedMaterial;
        string slot = source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap") != null ? "_BaseMap" : source.HasProperty("_MainTex") && source.GetTexture("_MainTex") != null ? "_MainTex" :
            source.GetTexturePropertyNames().First(n => source.GetTexture(n) != null);
        Texture original = source.GetTexture(slot);
        int w = Mathf.Min(1024, original.width), h = Mathf.Min(1024, original.height);
        var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(original, target);
        var before = RenderTexture.active;
        RenderTexture.active = target;
        var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);
        Color[] pixels = copy.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color.RGBToHSV(pixels[i], out float hue, out float saturation, out float value);
            // Tongue and nose keep their colour; fur becomes cool grey.
            if (saturation > .35f && (hue < .02f || hue > .93f) && value > .5f) continue;
            float grey = Mathf.Lerp(.16f, .72f, pixels[i].grayscale);
            pixels[i] = new Color(grey * .93f, grey * .97f, grey * 1.05f, pixels[i].a);
        }
        copy.SetPixels(pixels);
        string picture = Folder + "/Serigala.png";
        File.WriteAllBytes(picture, copy.EncodeToPNG());
        Object.DestroyImmediate(copy);
        AssetDatabase.ImportAsset(picture);
        string path = Folder + "/Serigala.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(source), path);
        else { material.shader = source.shader; material.CopyPropertiesFromMaterial(source); }
        material.SetTexture(slot, AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
        Save(material);
        return material;
    }

    static void Hand(PlayerToolVisualCatalog hands, string id, PlayerToolType tool, GameObject prefab)
    {
        var entry = hands.entries.Find(e => e.id == id);
        if (entry == null) hands.entries.Add(entry = new PlayerToolVisualCatalog.Entry { id = id });
        entry.tool = tool; entry.prefab = prefab; entry.handPosition = Vector3.zero; entry.scale = 1f;
        entry.workGrip = entry.twoHandsDuringAction = entry.twoHandsWhileCarrying = false;
    }

    static ItemSO Item(string file, string id, string name, GameObject prefab, ItemCategory category, int buy, int sell, PlayerToolType tool, string about, Vector3 pose)
    {
        string path = $"{Root}/Resources/Items/{file}.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemSO>(path);
        if (item == null) AssetDatabase.CreateAsset(item = ScriptableObject.CreateInstance<ItemSO>(), path);
        item.itemId = id; item.itemName = name; item.category = category; item.buyPrice = buy; item.sellPrice = sell;
        item.isNotSellable = sell == 0; item.maxStack = tool == PlayerToolType.None ? 99 : tool == PlayerToolType.Spear ? ItemSO.SpearLimit : 1; item.equippedTool = tool;
        item.worldPrefab = prefab; item.worldScale = Vector3.one; item.inventoryDescription = about;
        item.canDropToWorld = tool == PlayerToolType.None;
        item.icon = Icon(prefab, Icons + "/icon_hunt_" + Path.GetFileName(file).ToLowerInvariant().Replace(' ', '_') + ".png", pose);
        Save(item);
        return item;
    }

    static void Save(Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }

    static Material Paint(string name, Color colour, float smoothness = .15f)
    {
        string path = $"{Folder}/Berburu {name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
        material.SetColor("_BaseColor", colour);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        Save(material);
        return material;
    }

    // ---- Models ----

    sealed class Shape
    {
        public readonly List<Vector3> points = new(), normals = new();
        public readonly List<int> triangles = new();
    }
    static readonly Dictionary<Material, Shape> shapes = new();
    static Shape Of(Material m) { if (!shapes.TryGetValue(m, out Shape s)) shapes[m] = s = new Shape(); return s; }

    /// <summary>A round bar along a line of points; every point has its own radius. Flat ends are closed.</summary>
    static void Bar(Material m, int around, float squash, params Vector4[] line)
    {
        Shape s = Of(m);
        int first = s.points.Count, rings = line.Length;
        Vector3 side = Vector3.zero;
        for (int r = 0; r < rings; r++)
        {
            Vector3 along = ((Vector3)line[Mathf.Min(rings - 1, r + 1)] - (Vector3)line[Mathf.Max(0, r - 1)]).normalized;
            if (side == Vector3.zero) side = Vector3.Cross(along, Mathf.Abs(along.x) < .8f ? Vector3.right : Vector3.up).normalized;
            side = Vector3.ProjectOnPlane(side, along).normalized;
            Vector3 other = Vector3.Cross(along, side);
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                Vector3 n = side * Mathf.Cos(a) + other * (Mathf.Sin(a) * squash);
                s.points.Add((Vector3)line[r] + n * line[r].w);
                s.normals.Add((side * Mathf.Cos(a) * squash + other * Mathf.Sin(a)).normalized);
            }
        }
        for (int r = 0; r + 1 < rings; r++)
            for (int i = 0; i < around; i++)
            {
                int a = first + r * around + i, b = first + r * around + (i + 1) % around;
                s.triangles.AddRange(new[] { a, b, a + around, b, b + around, a + around });
            }
        foreach (int end in new[] { 0, rings - 1 })
        {
            Vector3 out_ = ((Vector3)line[end] - (Vector3)line[end == 0 ? 1 : rings - 2]).normalized;
            int c = s.points.Count;
            s.points.Add(line[end]); s.normals.Add(out_);
            for (int i = 0; i < around; i++) { s.points.Add(s.points[first + end * around + i]); s.normals.Add(out_); }
            for (int i = 0; i < around; i++) s.triangles.AddRange(end == 0 ? new[] { c, c + 1 + (i + 1) % around, c + 1 + i } : new[] { c, c + 1 + i, c + 1 + (i + 1) % around });
        }
    }

    /// <summary>A thin plate with flat faces: outline in order, pushed out both ways along the normal.</summary>
    static void Plate(Material m, Vector3 normal, float thickness, params Vector3[] outline)
    {
        Shape s = Of(m);
        Vector3 centre = outline.Aggregate(Vector3.zero, (a, b) => a + b) / outline.Length;
        foreach (float way in new[] { 1f, -1f })
        {
            // Sharp towards the rim: thick in the middle only.
            Vector3 top = centre + normal * (thickness * way);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % outline.Length], n = Vector3.Cross(b - a, top - a).normalized;
                if (Vector3.Dot(n, normal * way) < 0f) { n = -n; (a, b) = (b, a); }
                int c = s.points.Count;
                s.points.AddRange(new[] { a, b, top }); s.normals.AddRange(new[] { n, n, n });
                s.triangles.AddRange(new[] { c, c + 1, c + 2 });
            }
        }
    }

    static Vector4 P(float x, float y, float z, float radius) => new(x, y, z, radius);

    static GameObject Prefab(string name, System.Action<GameObject> parts)
    {
        var root = new GameObject(name);
        try
        {
            shapes.Clear();
            parts(root);
            Finish(root, name);
            return PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{name}.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    // All colours of one object in a single mesh with submeshes.
    static void Finish(GameObject on, string name)
    {
        if (shapes.Count == 0) return;
        string path = $"{Folder}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        var points = new List<Vector3>(); var normals = new List<Vector3>();
        foreach (Shape s in shapes.Values) { points.AddRange(s.points); normals.AddRange(s.normals); }
        mesh.SetVertices(points); mesh.SetNormals(normals);
        mesh.subMeshCount = shapes.Count;
        int part = 0, from = 0;
        foreach (Shape s in shapes.Values)
        {
            // Wind every face the way its normals point.
            for (int i = 0; i < s.triangles.Count; i += 3)
            {
                Vector3 a = s.points[s.triangles[i]], face = Vector3.Cross(s.points[s.triangles[i + 1]] - a, s.points[s.triangles[i + 2]] - a);
                Vector3 n = s.normals[s.triangles[i]] + s.normals[s.triangles[i + 1]] + s.normals[s.triangles[i + 2]];
                if (Vector3.Dot(face, n) < 0f) (s.triangles[i + 1], s.triangles[i + 2]) = (s.triangles[i + 2], s.triangles[i + 1]);
            }
            mesh.SetTriangles(s.triangles.Select(i => i + from).ToList(), part++);
            from += s.points.Count;
        }
        mesh.RecalculateBounds();
        Save(mesh);
        on.AddComponent<MeshFilter>().sharedMesh = mesh;
        on.AddComponent<MeshRenderer>().sharedMaterials = shapes.Keys.ToArray();
        shapes.Clear();
    }

    static void ArrowShape()
    {
        Bar(wood, 6, 1f, P(0, 0, -.3f, .008f), P(0, 0, .25f, .008f));
        Bar(metal, 4, .55f, P(0, 0, .235f, .012f), P(0, 0, .25f, .026f), P(0, 0, .33f, .001f));
        for (int i = 0; i < 3; i++)
        {
            Vector3 o = Quaternion.Euler(0f, 0f, 90f + i * 120f) * Vector3.right, n = Vector3.Cross(o, Vector3.forward);
            Plate(i == 0 ? cream : feather, n, .003f, o * .006f + Vector3.forward * -.17f, o * .034f + Vector3.forward * -.215f, o * .036f + Vector3.forward * -.285f, o * .006f + Vector3.forward * -.275f);
        }
    }
    static void ArrowParts(GameObject root) => ArrowShape();

    static void Points(GameObject root, Vector3 a, Vector3 b, Vector3 middle, float width)
    {
        Transform Empty(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(root.transform, false); t.localPosition = at; return t; }
        Empty("TipA", a); Empty("TipB", b); Empty("Nock", middle);
        var line = Empty("String", Vector3.zero).gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = cord;
        line.useWorldSpace = false;
        line.positionCount = 3;
        line.SetPositions(new[] { a, middle, b });
        line.widthMultiplier = width;
        line.numCornerVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void BowParts(GameObject root)
    {
        // Recurve: the grip in the middle, limbs sweeping back and the tips forward again.
        for (int side = -1; side <= 1; side += 2)
        {
            var limb = new List<Vector4>();
            for (int i = 0; i <= 12; i++)
            {
                float k = i / 12f, y = .07f + .42f * k, z = .012f - .16f * Mathf.Pow(k, 1.7f) + .09f * Mathf.Pow(Mathf.Clamp01((k - .72f) / .28f), 2f);
                limb.Add(P(0f, y * side, z, Mathf.Lerp(.021f, .010f, k)));
            }
            Bar(wood, 8, .72f, limb.ToArray());
            Bar(leather, 8, 1f, P(0, .075f * side, .012f, .026f), P(0, .1f * side, .010f, .025f));
            Bar(dark, 8, 1f, P(0, .455f * side, -.115f, .015f), P(0, .495f * side, -.062f, .009f));
        }
        Bar(leather, 8, 1f, P(0, -.075f, .012f, .023f), P(0, 0, .018f, .027f), P(0, .075f, .012f, .023f));
        Finish(root, "Busur");
        Points(root, new Vector3(0f, .478f, -.092f), new Vector3(0f, -.478f, -.092f), new Vector3(0f, 0f, -.1f), .009f);
        var load = new GameObject("Load");
        load.transform.SetParent(root.transform, false);
        ArrowShape();
        Finish(load, "Panah Busur");
        load.SetActive(false);
    }

    static void SpearParts(GameObject root)
    {
        Bar(wood, 8, 1f, P(0, 0, -.68f, .012f), P(0, 0, -.66f, .017f), P(0, 0, .5f, .016f), P(0, 0, .53f, .013f));
        Bar(leather, 8, 1f, P(0, 0, -.1f, .021f), P(0, 0, .1f, .021f));
        Bar(leather, 8, 1f, P(0, 0, .43f, .021f), P(0, 0, .53f, .019f));
        Plate(metal, Vector3.right, .013f, new Vector3(0, .012f, .5f), new Vector3(0, .05f, .58f), new Vector3(0, .034f, .68f), new Vector3(0, 0, .8f), new Vector3(0, -.034f, .68f), new Vector3(0, -.05f, .58f), new Vector3(0, -.012f, .5f));
        for (int i = 0; i < 2; i++)
        {
            Vector3 o = i == 0 ? new Vector3(.02f, -.02f, 0) : new Vector3(-.012f, -.028f, 0);
            Plate(i == 0 ? feather : cream, Vector3.Cross(o, Vector3.forward).normalized, .004f, o + Vector3.forward * .46f, o * 3f + Vector3.forward * .43f, o * 4.2f + Vector3.forward * .33f, o * 2f + Vector3.forward * .37f);
        }
    }

    static void SlingParts(GameObject root)
    {
        Bar(wood, 8, 1f, P(0, -.12f, 0, .016f), P(0, -.1f, 0, .02f), P(0, .02f, 0, .018f), P(0, .05f, 0, .019f));
        Bar(leather, 8, 1f, P(0, -.075f, 0, .0245f), P(0, .01f, 0, .0225f));
        for (int side = -1; side <= 1; side += 2)
        {
            Bar(wood, 8, 1f, P(0, .035f, 0, .017f), P(.03f * side, .062f, 0, .017f), P(.06f * side, .1f, 0, .015f), P(.066f * side, .16f, 0, .013f), P(.066f * side, .175f, 0, .010f));
            Bar(feather, 8, 1f, P(.066f * side, .138f, 0, .0175f), P(.066f * side, .158f, 0, .0165f));
        }
        Finish(root, "Ketapel");
        Points(root, new Vector3(.066f, .148f, -.01f), new Vector3(-.066f, .148f, -.01f), new Vector3(0f, .135f, -.06f), .011f);
        var load = new GameObject("Load");
        load.transform.SetParent(root.transform, false);
        Bar(stone, 7, 1f, P(0, 0, -.022f, .008f), P(0, 0, -.012f, .02f), P(0, 0, .008f, .022f), P(0, 0, .022f, .009f));
        Finish(load, "Peluru Ketapel");
        load.SetActive(false);
    }

    static void MeatParts(GameObject root)
    {
        // A leg of meat: round at one end, the bone sticking out of the other.
        Bar(meat, 14, .82f, P(-.13f, .08f, 0, .03f), P(-.11f, .08f, 0, .068f), P(-.05f, .08f, 0, .092f), P(.02f, .08f, 0, .08f), P(.075f, .08f, 0, .045f), P(.1f, .08f, 0, .026f));
        Bar(cream, 14, .82f, P(-.137f, .08f, 0, .02f), P(-.127f, .08f, 0, .045f), P(-.12f, .08f, 0, .052f));
        Bar(bone, 8, 1f, P(.08f, .08f, 0, .015f), P(.17f, .08f, 0, .013f), P(.18f, .08f, 0, .018f));
        foreach (float z in new[] { -.013f, .013f }) Bar(bone, 8, 1f, P(.17f, .08f, z, .008f), P(.18f, .08f, z, .017f), P(.198f, .08f, z, .016f), P(.206f, .08f, z, .006f));
    }

    static void HideParts(GameObject root)
    {
        // A stretched hide seen from above, with a paler inside patch.
        var rim = new List<Vector3>();
        Vector2[] half = { new(0, .17f), new(.04f, .165f), new(.06f, .12f), new(.13f, .15f), new(.155f, .115f), new(.1f, .05f), new(.09f, -.03f), new(.15f, -.08f), new(.13f, -.125f), new(.06f, -.1f), new(.03f, -.13f), new(.012f, -.2f) };
        foreach (Vector2 p in half) rim.Add(new Vector3(p.x, .01f, p.y));
        for (int i = half.Length - 1; i > 0; i--) rim.Add(new Vector3(-half[i].x, .01f, half[i].y));
        Plate(hide, Vector3.up, .02f, rim.ToArray());
        Plate(cream, Vector3.up, .014f, rim.Select(p => new Vector3(p.x * .5f, .026f, p.z * .55f)).ToArray());
    }

    static void FangParts(GameObject root)
    {
        var line = new List<Vector4>();
        for (int i = 0; i <= 10; i++) { float k = i / 10f, a = Mathf.Lerp(10f, 88f, k) * Mathf.Deg2Rad; line.Add(P(0f, .15f * Mathf.Cos(a) + .01f, .15f * Mathf.Sin(a) - .07f, Mathf.Lerp(.034f, .003f, Mathf.Pow(k, 1.2f)))); }
        Bar(bone, 10, .85f, line.ToArray());
        Bar(leather, 10, .95f, P(0, .163f, -.062f, .03f), P(0, .158f, -.028f, .037f));
    }

    // ---- Icon: the model itself, photographed on nothing, with the same thin brown edge as the other tool icons ----

    static Sprite Icon(GameObject prefab, string path, Vector3 pose)
    {
        const int Size = 256, Fine = 4;
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var target = RenderTexture.GetTemporary(Size * Fine, Size * Fine, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var before = RenderTexture.active;
        try
        {
            var model = Object.Instantiate(prefab);
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(model, scene);
            model.transform.rotation = Quaternion.Euler(pose);
            Bounds bounds = default; bool any = false;
            foreach (var r in model.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 p in r.sharedMesh.vertices)
                {
                    Vector3 w = r.transform.TransformPoint(p);
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; } else bounds.Encapsulate(w);
                }
            var holder = new GameObject("Kamera");
            UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(holder, scene);
            var camera = holder.AddComponent<Camera>();
            camera.scene = scene;
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.13f;
            camera.transform.position = bounds.center - Vector3.forward * 5f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 12f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.targetTexture = target;
            void Lamp(Vector3 turn, float power, Color colour)
            {
                var go = new GameObject("Lampu");
                UnityEditor.SceneManagement.EditorSceneManager.MoveGameObjectToScene(go, scene);
                go.transform.rotation = Quaternion.Euler(turn);
                var light = go.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = power; light.color = colour;
            }
            Lamp(new Vector3(42f, 38f, 0f), 1.5f, new Color(1f, .96f, .88f));
            Lamp(new Vector3(-20f, -40f, 0f), .55f, new Color(.8f, .88f, 1f));
            camera.Render();
            RenderTexture.active = target;
            var large = new Texture2D(Size * Fine, Size * Fine, TextureFormat.RGBA32, false);
            large.ReadPixels(new Rect(0, 0, Size * Fine, Size * Fine), 0, 0);
            Color[] from = large.GetPixels();
            Object.DestroyImmediate(large);
            // An edge three icon pixels wide around the shape, then made four times smaller.
            int n = Size * Fine, reach = 3 * Fine;
            var solid = from.Select(c => c.a > .5f).ToArray();
            var far = Distance(solid, n);
            var edge = new Color(.24f, .15f, .1f);
            var small = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector4 sum = Vector4.zero;
                    for (int j = 0; j < Fine; j++)
                        for (int i = 0; i < Fine; i++)
                        {
                            int at = (y * Fine + j) * n + x * Fine + i;
                            if (solid[at]) sum += new Vector4(from[at].r, from[at].g, from[at].b, 1f);
                            else if (far[at] <= reach) sum += new Vector4(edge.r, edge.g, edge.b, 1f);
                        }
                    small[y * Size + x] = sum.w > 0f ? new Color(sum.x / sum.w, sum.y / sum.w, sum.z / sum.w, sum.w / (Fine * Fine)) : Color.clear;
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels(small);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = true;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Two sweeps give a good enough distance to the shape.
    static float[] Distance(bool[] solid, int n)
    {
        var d = solid.Select(s => s ? 0f : 9999f).ToArray();
        void Try(int at, int x, int y, int dx, int dy, float step)
        {
            if (x + dx < 0 || x + dx >= n || y + dy < 0 || y + dy >= n) return;
            d[at] = Mathf.Min(d[at], d[(y + dy) * n + x + dx] + step);
        }
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int at = y * n + x; Try(at, x, y, -1, 0, 1f); Try(at, x, y, 0, -1, 1f); Try(at, x, y, -1, -1, 1.414f); Try(at, x, y, 1, -1, 1.414f); }
        for (int y = n - 1; y >= 0; y--) for (int x = n - 1; x >= 0; x--) { int at = y * n + x; Try(at, x, y, 1, 0, 1f); Try(at, x, y, 0, 1, 1f); Try(at, x, y, 1, 1, 1.414f); Try(at, x, y, -1, 1, 1.414f); }
        return d;
    }
}
