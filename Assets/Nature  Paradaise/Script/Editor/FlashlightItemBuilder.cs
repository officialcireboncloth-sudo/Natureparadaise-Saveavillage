using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-senter" in Temp/WaterPreview: builds the flashlight item: mesh, materials, prefab, drawn icon, ItemSO, the
// hand entry in the tool visual catalog and its place in the electronics shop. Safe to run again: updates in place.
[InitializeOnLoad]
internal static class FlashlightItemBuilder
{
    const string Root = "Assets/Nature  Paradaise", Folder = Root + "/Prefabs/Player/Tools/Flashlight";
    const string Icon = Root + "/Textures/UI/Icons/Tools/icon_tool_flashlight.png";
    const string ItemPath = Root + "/Resources/Items/Tools/Flashlight Tool.asset";
    static string Requests => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static FlashlightItemBuilder() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Requests, "request-senter");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        string result;
        try { Build(); result = "OK"; }
        catch (System.Exception e) { result = e.ToString(); }
        File.WriteAllText(Path.Combine(Requests, "senter.txt"), result);
    }

    static void Build()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        GameObject prefab = BuildPrefab();
        Sprite icon = BuildIcon();

        var item = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemPath);
        if (item == null) { item = ScriptableObject.CreateInstance<ItemSO>(); AssetDatabase.CreateAsset(item, ItemPath); }
        item.itemId = "item.flashlight_tool";
        item.itemName = "Senter";
        item.icon = icon;
        item.buyPrice = 500;
        item.category = ItemCategory.Tool;
        item.isNotSellable = true;
        item.maxStack = 1;
        item.equippedTool = PlayerToolType.Flashlight;
        item.worldPrefab = prefab;
        Save(item);

        var hands = Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath);
        var entry = hands.entries.Find(e => e.id == "Flashlight");
        if (entry == null) hands.entries.Add(entry = new PlayerToolVisualCatalog.Entry { id = "Flashlight" });
        entry.tool = PlayerToolType.Flashlight;
        entry.prefab = prefab;
        entry.handPosition = Vector3.zero;
        entry.scale = 1f;
        entry.workGrip = false;
        entry.twoHandsDuringAction = false;
        Save(hands);

        var shop = Resources.Load<ShopCatalogSO>("Shops/Electronics Counter Catalog");
        var data = new SerializedObject(shop);
        SerializedProperty tab = data.FindProperty("tabs").GetArrayElementAtIndex(0), items = tab.FindPropertyRelative("items");
        tab.FindPropertyRelative("title").stringValue = "Alat Elektronik";
        if (!Enumerable.Range(0, items.arraySize).Any(i => items.GetArrayElementAtIndex(i).objectReferenceValue == item))
        {
            items.arraySize++;
            items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = item;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        Save(shop);
    }

    static void Save(Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }

    // ---- Model: +Z is forward, the pivot sits in the grip ----

    static GameObject BuildPrefab()
    {
        Material grip = Paint("Grip", new Color(.5f, .27f, .13f), .2f), metal = Paint("Metal", new Color(.5f, .54f, .56f), .55f),
            glass = Paint("Lens", new Color(1f, .93f, .75f), .7f);
        glass.EnableKeyword("_EMISSION");
        glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        glass.SetColor("_EmissionColor", Color.black);
        Save(glass);
        var root = new GameObject("Flashlight");
        try
        {
            // z, radius pairs along the axis.
            Part(root, "Grip", grip, new Vector2(-.085f, .023f), new Vector2(-.08f, .026f), new Vector2(.055f, .026f), new Vector2(.06f, .023f));
            Part(root, "Cap", metal, new Vector2(-.11f, 0f), new Vector2(-.11f, .02f), new Vector2(-.104f, .027f), new Vector2(-.084f, .028f), new Vector2(-.082f, .02f));
            Part(root, "Head", metal, new Vector2(.052f, .02f), new Vector2(.054f, .029f), new Vector2(.075f, .03f), new Vector2(.115f, .05f),
                new Vector2(.15f, .052f), new Vector2(.154f, .049f), new Vector2(.154f, .043f), new Vector2(.142f, .04f));
            Part(root, "Lens", glass, new Vector2(.143f, .043f), new Vector2(.15f, .03f), new Vector2(.153f, 0f));
            return PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Flashlight.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Material Paint(string name, Color color, float smoothness)
    {
        string path = $"{Folder}/Flashlight {name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        Save(material);
        return material;
    }

    static void Part(GameObject root, string name, Material material, params Vector2[] profile)
    {
        const int Around = 14;
        var points = new List<Vector3>();
        var triangles = new List<int>();
        // Every band has its own vertices, so edges along the axis stay crisp while the barrel stays round.
        var normals = new List<Vector3>();
        for (int band = 0; band + 1 < profile.Length; band++)
        {
            Vector2 a = profile[band], b = profile[band + 1], along = (b - a).normalized;
            int first = points.Count;
            for (int i = 0; i <= Around; i++)
            {
                float angle = i * Mathf.PI * 2f / Around;
                var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 normal = (radial * along.x - Vector3.forward * along.y).normalized;
                points.Add(radial * a.y + Vector3.forward * a.x); normals.Add(normal);
                points.Add(radial * b.y + Vector3.forward * b.x); normals.Add(normal);
            }
            for (int i = 0; i < Around; i++)
            {
                int p = first + i * 2;
                triangles.AddRange(new[] { p, p + 2, p + 1, p + 1, p + 2, p + 3 });
            }
        }
        // Wind the faces the way their normals point.
        for (int i = 0; i < triangles.Count; i += 3)
        {
            Vector3 a = points[triangles[i]], face = Vector3.Cross(points[triangles[i + 1]] - a, points[triangles[i + 2]] - a);
            if (Vector3.Dot(face, normals[triangles[i]]) < 0f) (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        }
        string path = $"{Folder}/Flashlight {name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        Save(mesh);
        var part = new GameObject(name);
        part.transform.SetParent(root.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // ---- Icon: same look as the other tool icons (diagonal, soft shading, thin dark brown edge) ----

    static Sprite BuildIcon()
    {
        const int Size = 256, Fine = 3;
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            Vector4 sum = Vector4.zero;
            for (int j = 0; j < Fine; j++)
            for (int i = 0; i < Fine; i++)
            {
                Color c = IconColor(new Vector2(x + (i + .5f) / Fine, y + (j + .5f) / Fine));
                sum += new Vector4(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
            }
            pixels[y * Size + x] = sum.w > 0f ? new Color(sum.x / sum.w, sum.y / sum.w, sum.z / sum.w, sum.w / (Fine * Fine)) : Color.clear;
        }
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        File.WriteAllBytes(Icon, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(Icon);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Icon);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = true;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(Icon);
    }

    static Color IconColor(Vector2 pixel)
    {
        // u runs from the end cap (-) to the lens (+), v across; the light comes from the upper left.
        Vector2 p = pixel - new Vector2(122f, 122f);
        float u = (p.x + p.y) * .70711f, v = (p.y - p.x) * .70711f;
        float grip = Box(u + 34f, v, 58f, 19f, 5f), cap = Box(u + 91f, v, 12f, 21f, 7f), collar = Box(u - 27f, v, 7f, 23f, 4f);
        float cone = Taper(u, v, 32f, 66f, 23f, 38f), rim = Box(u - 75f, v, 12f, 40f, 5f);
        float lens = Mathf.Sqrt(Mathf.Pow((u - 87f) / 12f, 2f) + Mathf.Pow(v / 35f, 2f)) * 12f - 12f;
        float body = Mathf.Min(grip, cap, collar, cone, rim, lens);
        if (body > 4f) return Color.clear;
        var edge = new Color(.2f, .13f, .09f, 1f);
        if (body > 0f) return edge;
        float Shade(float half) => Mathf.Lerp(.68f, 1.2f, Mathf.InverseLerp(-half, half, v)) - .32f * Mathf.Pow(Mathf.Clamp01(v / half), 5f);
        float grain = Mathf.PerlinNoise(u * .045f + 9f, v * .32f + 9f) * .14f - .07f;
        if (lens < 0f)
        {
            float r = 1f + lens / 12f;
            return lens > -1.6f ? Color.Lerp(edge, new Color(.95f, .75f, .35f), .35f)
                : Tone(Color.Lerp(new Color(1f, .98f, .84f), new Color(1f, .8f, .36f), r * r), 1f);
        }
        var metal = new Color(.6f, .62f, .63f);
        // Dark seams where one part meets the next.
        if (rim < 0f) return rim > -2f ? Tone(edge, 1.3f) : Tone(metal, Shade(40f) + grain);
        if (collar < 0f) return collar > -2f ? Tone(edge, 1.3f) : Tone(metal, Shade(23f) * .92f + grain);
        if (cone < 0f) return Tone(metal, Shade(Mathf.Lerp(23f, 38f, Mathf.InverseLerp(32f, 66f, u))) * .88f + grain);
        if (cap < 0f) return cap > -2f ? Tone(edge, 1.3f) : Tone(metal, Shade(21f) * .9f + grain);
        // Switch on the grip.
        float button = Box(u + 8f, v - 4f, 11f, 5.5f, 4f);
        if (button < 0f) return button > -1.8f ? edge : Tone(new Color(.86f, .3f, .2f), 1.05f);
        bool ring = u < -48f && Mathf.Repeat(u, 11f) < 2.6f;
        return Tone(new Color(.72f, .46f, .24f), (Shade(19f) + grain * 1.6f) * (ring ? .68f : 1f));
    }

    static Color Tone(Color c, float k) => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);

    static float Box(float x, float y, float halfX, float halfY, float round)
    {
        float dx = Mathf.Abs(x) - halfX + round, dy = Mathf.Abs(y) - halfY + round;
        return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - round;
    }

    static float Taper(float u, float v, float from, float to, float halfFrom, float halfTo) =>
        Mathf.Max(from - u, u - to, Mathf.Abs(v) - Mathf.LerpUnclamped(halfFrom, halfTo, (u - from) / (to - from)));
}
