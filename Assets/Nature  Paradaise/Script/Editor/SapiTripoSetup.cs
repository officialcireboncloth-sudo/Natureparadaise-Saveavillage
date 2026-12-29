using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Turns the Tripo cow (Models/Ternak/Sapi/Sapi_Tripo.fbx, no bones) into the adult dairy cow visual:
/// one mesh baked lying along X, feet on y = 0 and the same length as the old adult cow, a URP material, and the
/// prefab "Cow Adult Sapi" whose <see cref="RiggedFarmAnimal"/> rigs and animates it from the animal's routine.
/// Menu: Nature Paradise/Hewan/Pasang Sapi Tripo. Trigger "request-sapi" also
/// photographs walking, grazing and idle cows in a preview scene.
/// </summary>
[InitializeOnLoad]
static class SapiTripoSetup
{
    const string Folder = "Assets/Nature  Paradaise/Models/Ternak/Sapi";
    const string Fbx = Folder + "/Sapi_Tripo.fbx";
    const string Texture = Folder + "/Sapi_Tripo_basecolor.jpg";
    const string RealTexture = Folder + "/Sapi_Tripo_basecolor_realistis.png";
    const string MeshPath = Folder + "/Sapi_Tripo_Mesh.asset";
    const string MaterialPath = Folder + "/Sapi_Tripo.mat";
    const string OldAdult = "Assets/Nature  Paradaise/Prefabs/Animals/Visuals/Cow Adult.prefab";
    const string PrefabPath = "Assets/Nature  Paradaise/Prefabs/Animals/Visuals/Cow Adult Sapi.prefab";
    const string Profile = "Assets/Nature  Paradaise/Resources/Profiles/Animals/Cow Growth Profile.asset";
    const string CowPrefab = "Assets/Nature  Paradaise/Prefabs/Animals/Cow.prefab";

    [MenuItem("Nature Paradise/Hewan/Pasang Sapi Tripo")]
    static void Menu() => Debug.Log("[SAPI] " + Setup());

    static string Setup()
    {
        var log = new List<string>();
        var texImporter = (TextureImporter)AssetImporter.GetAtPath(Texture);
        if (texImporter != null && texImporter.maxTextureSize != 1024)
        {
            texImporter.maxTextureSize = 1024;
            texImporter.SaveAndReimport();
        }
        var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        if (importer == null) return "FBX tidak ditemukan: " + Fbx;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = false;
        importer.importCameras = importer.importLights = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.isReadable = true;
        importer.SaveAndReimport();

        // One mesh in the FBX root's space.
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = filter.sharedMesh;
            if (m == null) continue;
            // Includes the root's own rotation: the importer puts the file's axis conversion there.
            Matrix4x4 toRoot = filter.transform.localToWorldMatrix;
            log.Add($"Node {filter.name}: rot {filter.transform.eulerAngles}, root rot {root.transform.eulerAngles}");
            int start = vertices.Count;
            Vector3[] v = m.vertices, n = m.normals; Vector2[] uv = m.uv;
            for (int i = 0; i < v.Length; i++)
            {
                vertices.Add(toRoot.MultiplyPoint3x4(v[i]));
                normals.Add(n.Length == v.Length ? toRoot.MultiplyVector(n[i]).normalized : Vector3.up);
                uvs.Add(uv.Length == v.Length ? uv[i] : Vector2.zero);
            }
            for (int s = 0; s < m.subMeshCount; s++) foreach (int t in m.GetTriangles(s)) tris.Add(start + t);
            log.Add($"Mesh {m.name}: {v.Length} vertex, {m.triangles.Length / 3} segitiga");
        }
        if (vertices.Count == 0) return "FBX tidak berisi mesh.";

        Bounds b = new Bounds(vertices[0], Vector3.zero);
        foreach (var p in vertices) b.Encapsulate(p);
        log.Add($"Ukuran asli: {b.size}");
        // Body along X: the main axis of the footprint (the model may stand at any angle) is turned onto X.
        double cxx = 0, czz = 0, cxz = 0;
        foreach (var p in vertices) { double x = p.x - b.center.x, z = p.z - b.center.z; cxx += x * x; czz += z * z; cxz += x * z; }
        float axis = 0.5f * Mathf.Atan2((float)(2 * cxz), (float)(cxx - czz)) * Mathf.Rad2Deg;
        Quaternion turn = Quaternion.Euler(0f, axis, 0f);
        log.Add($"Badan menyerong {axis:0.0} derajat, diluruskan");
        for (int i = 0; i < vertices.Count; i++) { vertices[i] = turn * (vertices[i] - b.center); normals[i] = turn * normals[i]; }
        b = new Bounds(vertices[0], Vector3.zero);
        foreach (var p in vertices) b.Encapsulate(p);

        // Same length as the old adult cow, so the stage scales in the growth profile stay right.
        float targetLength = OldLength(log);
        float k = targetLength / Mathf.Max(.001f, b.size.x);
        Vector3 shift = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        for (int i = 0; i < vertices.Count; i++) vertices[i] = (vertices[i] + shift) * k;

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "Sapi_Tripo";
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        if (fresh) AssetDatabase.CreateAsset(mesh, MeshPath); else EditorUtility.SetDirty(mesh);
        log.Add($"Mesh jadi: {mesh.bounds.size} (skala {k:0.000}), kepala di {(ProceduralRig.HeadSignOf(mesh) > 0 ? "+X" : "-X")}");

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.SetTexture("_BaseMap", RealisticTexture(log));
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", .12f);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);

        var prefabRoot = new GameObject("Cow Adult Sapi");
        var model = new GameObject("Sapi_Tripo");
        model.transform.SetParent(prefabRoot.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterial = material;
        var animator = prefabRoot.AddComponent<RiggedFarmAnimal>();
        // The baked cow has its head at +X (checked in the preview); the detail guess picks the udder end.
        var so0 = new SerializedObject(animator);
        so0.FindProperty("head").enumValueIndex = (int)RiggedFarmAnimal.HeadEnd.PlusX;
        so0.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
        Object.DestroyImmediate(prefabRoot);
        log.Add("Prefab: " + PrefabPath);

        // The dairy cow's young adult and adult stages use the new model.
        var profile = AssetDatabase.LoadAssetAtPath<AnimalGrowthProfileSO>(Profile);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (profile != null)
        {
            var so = new SerializedObject(profile);
            var slots = so.FindProperty("stageSlots");
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i);
                int stage = slot.FindPropertyRelative("stage").intValue;
                if (stage < 6) continue;
                slot.FindPropertyRelative("modelPrefab").objectReferenceValue = prefab;
                log.Add($"Profil sapi perah: tahap {stage} -> Cow Adult Sapi");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        SwapCowPrefab(prefab, log);
        AssetDatabase.SaveAssets();
        return string.Join("\n", log);
    }

    /// <summary>The bought cow (Cow.prefab) shows stage objects built into the prefab; its young-adult and adult ones become the new cow.</summary>
    static void SwapCowPrefab(GameObject sapi, List<string> log)
    {
        var contents = PrefabUtility.LoadPrefabContents(CowPrefab);
        try
        {
            var growth = contents.GetComponent<AnimalGrowthSystem>();
            var so = new SerializedObject(growth);
            var list = so.FindProperty("sceneStageVisuals");
            bool changed = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                int stage = entry.FindPropertyRelative("stage").intValue;
                var visualProp = entry.FindPropertyRelative("visual");
                var old = visualProp.objectReferenceValue as GameObject;
                if (stage < 6 || old == null) continue;
                if (old.GetComponentInChildren<RiggedFarmAnimal>(true) != null) { log.Add($"Cow.prefab tahap {stage}: sudah sapi baru"); continue; }
                Transform o = old.transform;
                var fresh = (GameObject)PrefabUtility.InstantiatePrefab(sapi, o.parent);
                fresh.name = "Cow Adult Sapi (tahap " + stage + ")";
                fresh.transform.SetLocalPositionAndRotation(o.localPosition, Quaternion.identity);
                fresh.transform.localScale = o.localScale;
                fresh.transform.SetSiblingIndex(o.GetSiblingIndex());
                fresh.SetActive(old.activeSelf);
                log.Add($"Cow.prefab tahap {stage}: {old.name} (pos {o.localPosition}, rot {o.localEulerAngles}, skala {o.localScale}) -> sapi baru");
                visualProp.objectReferenceValue = fresh;
                Object.DestroyImmediate(old);
                changed = true;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            if (changed) PrefabUtility.SaveAsPrefabAsset(contents, CowPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    /// <summary>
    /// The Tripo texture paints a Holstein in beige and chocolate. This copy turns the coat into real black and white
    /// (warm hues lose their colour, with a stronger contrast) and keeps the pink of the nose, ears and udder, a little
    /// calmer. The original stays as it is.
    /// </summary>
    static Texture2D RealisticTexture(List<string> log)
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        src.LoadImage(File.ReadAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", Texture))));
        Color32[] px = src.GetPixels32();
        int coat = 0, pink = 0;
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float hue = h * 360f;
            float lum = .2126f * c.r + .7152f * c.g + .0722f * c.b;
            // Only light, clearly pink skin; the dark mauve-brown patches must become black.
            bool isPink = (hue < 26f || hue > 330f) && s > .26f && lum > .4f;
            if (isPink)
            {
                // Nose, inner ears, udder: same pink, a touch less saturated.
                px[i] = (Color32)Color.HSVToRGB(h, s * .8f, Mathf.Min(1f, v * 1.02f));
                pink++;
                continue;
            }
            // Coat: contrast curve on brightness, then near-neutral white or black with a hint of the old colour.
            float t = Mathf.Clamp01((lum - .2f) / .62f);
            t = t * t * (3f - 2f * t);
            float l = Mathf.Lerp(.055f, .93f, t);
            Color neutral = Color.Lerp(new Color(l * 1.02f, l, l * .98f), new Color(l * .98f, l * .99f, l * 1.01f), t);
            px[i] = (Color32)Color.Lerp(neutral, c, .08f);
            coat++;
        }
        var outTex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        outTex.SetPixels32(px); outTex.Apply();
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RealTexture));
        File.WriteAllBytes(full, outTex.EncodeToPNG());
        Object.DestroyImmediate(src); Object.DestroyImmediate(outTex);
        AssetDatabase.ImportAsset(RealTexture);
        var imp = (TextureImporter)AssetImporter.GetAtPath(RealTexture);
        if (imp != null && imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; imp.SaveAndReimport(); }
        log.Add($"Tekstur realistis: {coat} piksel bulu jadi hitam-putih, {pink} piksel merah muda dipertahankan");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(RealTexture);
    }

    static float OldLength(List<string> log)
    {
        var old = AssetDatabase.LoadAssetAtPath<GameObject>(OldAdult);
        if (old == null) return 2f;
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(old);
        try
        {
            bool any = false; Bounds b = default;
            foreach (var r in copy.GetComponentsInChildren<Renderer>())
            { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            float length = any ? Mathf.Max(b.size.x, b.size.z) : 2f;
            log.Add($"Sapi lama: {b.size}");
            return length;
        }
        finally { Object.DestroyImmediate(copy); }
    }

    // ------------------------------------------------------------------ preview test (trigger "request-sapi")
    static string Requests => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static SapiTripoSetup() => EditorApplication.update += Poll;

    static void Poll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string place = Path.Combine(Requests, "request-sapiladang");
        if (File.Exists(place))
        {
            File.Delete(place);
            string placed;
            try { placed = PlaceTestCow(); }
            catch (System.Exception e) { placed = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Requests, "sapiladang.txt"), placed + "\nDONE\n");
        }
        string request = Path.Combine(Requests, "request-sapi");
        if (!File.Exists(request)) return;
        File.Delete(request);
        string result;
        try { result = Setup() + "\n" + PreviewTest(); }
        catch (System.Exception e) { result = "ERROR " + e; }
        File.WriteAllText(Path.Combine(Requests, "ceksapi.txt"), result + "\nDONE\n");
    }

    /// <summary>Three cows in a preview scene (walking, grazing, idle) next to the old cow, posed and photographed.</summary>
    static string PreviewTest()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var made = new List<Object>();
        try
        {
            GameObject Add(GameObject go) { SceneManager.MoveGameObjectToScene(go, scene); made.Add(go); return go; }
            var ground = Add(GameObject.CreatePrimitive(PrimitiveType.Plane));
            ground.transform.localScale = Vector3.one * 4f;
            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.45f, .62f, .3f) };
            made.Add(groundMat);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            var light = Add(new GameObject("Sun")).AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.3f; light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var cam = Add(new GameObject("Cam")).AddComponent<Camera>();
            cam.scene = scene; cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .78f, .92f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            RiggedFarmAnimal Cow(Vector3 at, float yaw, string activity)
            {
                var go = Add(Object.Instantiate(prefab, at, Quaternion.Euler(0f, yaw, 0f)));
                go.transform.localScale = Vector3.one * .9f;
                var r = go.GetComponent<RiggedFarmAnimal>();
                r.Init();
                r.previewActivity = activity;
                return r;
            }
            var walker = Cow(new Vector3(3.5f, 0f, -2f), 0f, "Berkeliaran");
            var grazer = Cow(new Vector3(-3f, 0f, 3f), 60f, "Makan rumput");
            var idler = Cow(new Vector3(3f, 0f, 3f), -120f, "Beristirahat");
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(OldAdult);
            if (old != null) Add(Object.Instantiate(old, new Vector3(7f, 0f, -1f), Quaternion.Euler(0f, -90f, 0f))).transform.localScale = Vector3.one * .9f;

            // The real bought cow prefab, showing its adult stage.
            var full = Add(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CowPrefab), new Vector3(-1f, 0f, -7f), Quaternion.Euler(0f, 70f, 0f)));
            RiggedFarmAnimal fullCow = null;
            foreach (var r in full.GetComponentsInChildren<RiggedFarmAnimal>(true))
            {
                bool adult = r.transform.parent != null && r.name.Contains("tahap 7");
                r.gameObject.SetActive(adult);
                if (adult) { r.Init(); r.previewActivity = "Beristirahat"; fullCow = r; }
            }
            var log = new List<string> { $"rigged={walker.IsRigged} skinned={walker.GetComponentInChildren<SkinnedMeshRenderer>() != null}" };
            log.Add($"Cow.prefab: sapi baru tahap 7 = {(fullCow != null ? fullCow.IsRigged.ToString() : "tidak ada")}");
            var sk = walker.GetComponentInChildren<SkinnedMeshRenderer>();
            if (sk != null) log.Add($"skin mesh={sk.sharedMesh?.name} verts={sk.sharedMesh?.vertexCount} bones={sk.bones.Length} enabled={sk.enabled} mat={sk.sharedMaterial?.name} bounds={sk.bounds} rot={sk.transform.localEulerAngles} scene={sk.gameObject.scene.name}");
            var statue = Add(new GameObject("Patung"));
            statue.transform.position = new Vector3(-6f, 0f, -2f);
            statue.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            statue.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            statue.transform.localScale = Vector3.one * .9f;
            float t = 0f, dt = 1f / 30f;
            float[] shots = { 2f, 2.3f, 2.6f, 3.2f, 4f, 4.5f };
            int shot = 0;
            while (shot < shots.Length)
            {
                t += dt;
                float a = t * .35f;
                walker.transform.position = new Vector3(Mathf.Cos(a) * 3.5f, 0f, -2f + Mathf.Sin(a) * 3.5f);
                walker.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                walker.Step(dt, t); grazer.Step(dt, t); idler.Step(dt, t); fullCow?.Step(dt, t);
                if (t < shots[shot]) continue;
                Vector3 w = walker.transform.position;
                switch (shot)
                {
                    case 0: Aim(cam, new Vector3(0f, 7f, -15f), new Vector3(0f, .6f, 0f)); break;
                    case 1: case 2: Aim(cam, w + walker.transform.right * 4.5f + Vector3.up * 1.2f, w + Vector3.up * .7f); break;
                    case 3: Aim(cam, grazer.transform.position + grazer.transform.right * 4f + Vector3.up * 1.4f, grazer.transform.position + Vector3.up * .6f); break;
                    case 4: Aim(cam, idler.transform.position + idler.transform.forward * 4f + Vector3.up * 1.6f, idler.transform.position + Vector3.up * .9f); break;
                    case 5: Aim(cam, full.transform.position + full.transform.forward * 3f + full.transform.right * 3f + Vector3.up * 1.6f, full.transform.position + Vector3.up * .7f); break;
                }
                Capture(cam, Path.Combine(Requests, $"sapi_{shot + 1}.png"));
                shot++;
            }
            return string.Join("\n", log);
        }
        finally
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    /// <summary>Puts the "Sapi Uji" marker (spawns a test cow in Play mode) in the farm, in the open Map scene, unsaved.</summary>
    [MenuItem("Nature Paradise/Hewan/Taruh Sapi Uji di Ladang")]
    static void PlaceMenu() => Debug.Log("[SAPI] " + PlaceTestCow());

    static string PlaceTestCow()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Map") return "Buka scene Map dulu.";
        var old = GameObject.Find("Sapi Uji");
        if (old != null) Undo.DestroyObjectImmediate(old);
        Vector3 spot = new Vector3(338f, 0f, 612f);
        foreach (var t in Terrain.activeTerrains)
        {
            Vector3 o = t.transform.position, s = t.terrainData.size;
            if (spot.x >= o.x && spot.x <= o.x + s.x && spot.z >= o.z && spot.z <= o.z + s.z) spot.y = t.SampleHeight(spot) + o.y;
        }
        var marker = new GameObject("Sapi Uji");
        Undo.RegisterCreatedObjectUndo(marker, "Taruh Sapi Uji");
        var farming = GameObject.Find("30_WORLD/Farming");
        if (farming != null) marker.transform.SetParent(farming.transform, true);
        marker.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, -110f, 0f));
        marker.AddComponent<SapiUjiLadang>();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = marker;

        var log = new List<string> { $"Sapi Uji di {spot} (Farming)" };
        float nearest = float.MaxValue; Vector3 grassAt = default; int grass = 0;
        foreach (var g in Object.FindObjectsByType<WorldGatherable>(FindObjectsSortMode.None))
        {
            if (g.Kind != GatherableKind.Grass) continue;
            grass++;
            float d = Vector3.Distance(g.transform.position, spot);
            if (d < nearest) { nearest = d; grassAt = g.transform.position; }
        }
        log.Add(grass > 0 ? $"Rumput liar terdekat: {nearest:0.0} m di {grassAt} (dari {grass})" : "Tidak ada objek rumput liar; hewan memakai rumput terrain.");
        int barns = 0;
        foreach (var h in Object.FindObjectsByType<AnimalHome>(FindObjectsSortMode.None)) barns++;
        log.Add($"AnimalHome di scene: {barns}");

        // Photo: the new cow model standing on the spot, removed again.
        var look = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
        look.transform.SetPositionAndRotation(spot, marker.transform.rotation);
        look.transform.localScale = Vector3.one * .9f;
        var go = new GameObject("Foto") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.farClipPlane = 1500f;
            Aim(cam, spot + new Vector3(-9f, 6f, -9f), spot + Vector3.up * .8f);
            Capture(cam, Path.Combine(Requests, "sapi_ladang_dekat.png"));
            Aim(cam, spot + new Vector3(-30f, 28f, -30f), spot);
            Capture(cam, Path.Combine(Requests, "sapi_ladang_jauh.png"));
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(look); }
        return string.Join("\n", log);
    }

    static void Aim(Camera cam, Vector3 from, Vector3 at)
    {
        cam.transform.position = from;
        cam.transform.LookAt(at);
        cam.fieldOfView = 40f;
    }

    static void Capture(Camera cam, string file)
    {
        var rt = new RenderTexture(1280, 800, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }
}
