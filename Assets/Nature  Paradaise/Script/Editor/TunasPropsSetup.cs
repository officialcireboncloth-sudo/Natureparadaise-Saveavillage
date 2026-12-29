#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Installs the "Tunas" props: the new harvest chest (BinPanen) as the Shipping Bin's look and the
/// Kotak Surat mailbox. Triggers in Temp/WaterPreview: "request-tunascek" logs the FBX parts and renders
/// them; "request-tunas" builds material, prefabs and starter letters and renders a preview.
/// </summary>
[InitializeOnLoad]
public static class TunasPropsSetup
{
    const string Root = "Assets/Nature  Paradaise";
    const string Folder = Root + "/Models/Tunas";
    const string BinFbx = Folder + "/BinPanen.fbx";
    const string MailFbx = Folder + "/KotakSurat.fbx";
    const string Albedo = Folder + "/Tunas_Albedo.png";
    const string MaterialPath = Folder + "/Tunas.mat";
    static string Requests => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static TunasPropsSetup() => EditorApplication.update += Poll;

    static void Poll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string check = Path.Combine(Requests, "request-tunascek");
        if (File.Exists(check))
        {
            File.Delete(check);
            string result;
            try { result = Inspect(); }
            catch (System.Exception e) { result = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Requests, "tunascek.txt"), result);
        }
        string setup = Path.Combine(Requests, "request-tunas");
        if (File.Exists(setup))
        {
            File.Delete(setup);
            string result;
            try { result = Setup(); }
            catch (System.Exception e) { result = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Requests, "tunas.txt"), result);
        }
        string place = Path.Combine(Requests, "request-kotaksurat");
        if (File.Exists(place))
        {
            File.Delete(place);
            string result;
            try { result = PlaceMailbox(); }
            catch (System.Exception e) { result = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Requests, "kotaksurat.txt"), result);
        }
    }

    // ------------------------------------------------------------------ setup (trigger "request-tunas")

    const string BinVisualPath = Root + "/Prefabs/World/ShippingBin/ShippingBinVisual_Tunas.prefab";
    const string BinGameplayPath = Root + "/Prefabs/World/ShippingBin.prefab";
    const string MailboxPath = Root + "/Prefabs/World/KotakSurat.prefab";
    const string LettersFolder = Root + "/Resources/Mail";

    [MenuItem("Nature Paradise/Art/Pasang Peti Panen dan Kotak Surat (Tunas)")]
    static void SetupMenu() => Debug.Log("[TUNAS] " + Setup());

    static string Setup()
    {
        ConfigureImport();
        var log = new List<string>();
        var material = BuildMaterial();
        BuildBinVisual(material);
        log.Add(UpdateShippingBinPrefab());
        BuildMailbox(material);
        log.Add(BuildLetters());
        AssetDatabase.SaveAssets();
        Render(new[] { BinGameplayPath, MailboxPath }, "tunas_jadi");
        log.Add(OpenPreview());
        return string.Join("\n", log);
    }

    static Material BuildMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Tunas" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo);
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_MainTex", albedo);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", .22f);
        material.SetFloat("_Metallic", 0f);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Mesh SubMesh(string fbx, string name) =>
        AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().First(m => m.name == name);

    static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        if (mesh != null)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        return go.transform;
    }

    /// <summary>
    /// The model's front faces -Z; the old bin faced +Z, so the art turns 180 degrees and the bins already
    /// placed in the Map keep facing the same way. The lid hangs on a pivot at the rear hinge.
    /// </summary>
    static void BuildBinVisual(Material material)
    {
        var root = new GameObject("ShippingBinVisual_Tunas");
        try
        {
            var turned = Part("Model", root.transform, null, null, Vector3.zero);
            turned.localRotation = Quaternion.Euler(0, 180, 0);
            Part("Body", turned, SubMesh(BinFbx, "BinPanen"), material, Vector3.zero);
            var hinge = Part("LidPivot", turned, null, null, new Vector3(0f, .69f, .45f));
            // The pivot faces the gameplay front (+Z) again, so ShippingBinPresentation's negative pitch lifts the lid.
            hinge.localRotation = Quaternion.Euler(0, 180, 0);
            Part("Lid", hinge, SubMesh(BinFbx, "Lid"), material, Vector3.zero).localRotation = Quaternion.Euler(0, 180, 0);
            var presentation = root.AddComponent<ShippingBinPresentation>();
            presentation.Configure(hinge);
            var so = new SerializedObject(presentation);
            so.FindProperty("openAngle").floatValue = 72f;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, BinVisualPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static string UpdateShippingBinPrefab()
    {
        var gameplay = PrefabUtility.LoadPrefabContents(BinGameplayPath);
        try
        {
            var bin = gameplay.GetComponent<ShippingBin>();
            string before = EditorJsonUtility.ToJson(bin);
            foreach (var old in gameplay.transform.Cast<Transform>().Where(t => t.name.StartsWith("Visual_")).ToArray())
                Object.DestroyImmediate(old.gameObject);
            var art = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BinVisualPath), gameplay.transform);
            art.name = "Visual_TunasPetiPanen";
            art.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var collider = gameplay.GetComponent<BoxCollider>();
            collider.center = new Vector3(0f, .46f, .03f);
            collider.size = new Vector3(1.62f, .92f, 1.04f);
            bool same = EditorJsonUtility.ToJson(bin) == before;
            PrefabUtility.SaveAsPrefabAsset(gameplay, BinGameplayPath);
            return "ShippingBin.prefab: tampilan Tunas dipasang, data bin " + (same ? "tidak berubah" : "BERUBAH (cek!)");
        }
        finally { PrefabUtility.UnloadPrefabContents(gameplay); }
    }

    static void BuildMailbox(Material material)
    {
        var root = new GameObject("KotakSurat");
        try
        {
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .85f, 0f);
            collider.size = new Vector3(.76f, 1.7f, .86f);
            var turned = Part("Model", root.transform, null, null, Vector3.zero);
            turned.localRotation = Quaternion.Euler(0, 180, 0);
            Part("Body", turned, SubMesh(MailFbx, "KotakSurat"), material, Vector3.zero);
            var door = Part("MailDoor", turned, SubMesh(MailFbx, "MailDoor"), material, new Vector3(0f, 1.07f, -.34f));
            var flag = Part("Flag", turned, SubMesh(MailFbx, "Flag"), material, new Vector3(.34f, 1.24f, -.13f));
            var mailbox = root.AddComponent<Mailbox>();
            mailbox.Configure(door, flag);
            var so = new SerializedObject(mailbox);
            // Door hinges at its bottom edge and falls open towards the front (-Z of the door).
            so.FindProperty("doorOpenEuler").vector3Value = new Vector3(-80f, 0f, 0f);
            // Flag as modelled is raised; lowered it lies back along the side.
            so.FindProperty("flagRaisedEuler").vector3Value = Vector3.zero;
            so.FindProperty("flagLoweredEuler").vector3Value = new Vector3(90f, 0f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, MailboxPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static ItemSO Item(string path) => AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/" + path);

    /// <summary>Starter letters. Existing letter assets are left as the writers edited them.</summary>
    static string BuildLetters()
    {
        if (!AssetDatabase.IsValidFolder(LettersFolder)) AssetDatabase.CreateFolder(Root + "/Resources", "Mail");
        int made = 0;
        void Letter(string file, string id, string sender, string subject, string body, string signOff, MailStationery look,
            int day, int gold, string flagOnRead, params (ItemSO item, int amount)[] items)
        {
            string path = $"{LettersFolder}/{file}.asset";
            if (AssetDatabase.LoadAssetAtPath<MailLetterSO>(path) != null) return;
            var letter = ScriptableObject.CreateInstance<MailLetterSO>();
            letter.letterId = id; letter.sender = sender; letter.subject = subject; letter.body = body; letter.signOff = signOff;
            letter.stationery = look; letter.deliverOnDay = day; letter.goldReward = gold; letter.setFlagOnRead = flagOnRead;
            letter.itemRewards = items.Where(i => i.item != null).Select(i => new QuestItemReward { item = i.item, amount = i.amount }).ToList();
            AssetDatabase.CreateAsset(letter, path);
            made++;
        }

        Letter("01 Selamat Datang", "mail.selamat_datang", "Kepala Desa", "Selamat datang di desa",
            "Selamat datang! Rumah di ujung jalan itu sekarang milikmu, lengkap dengan kebun yang sudah lama menunggu tangan yang rajin.\n\n" +
            "Warga di sini saling membantu. Kalau bingung, mampirlah ke balai desa atau sapa siapa saja yang kamu temui di jalan.\n\n" +
            "Bersama surat ini aku titipkan sedikit benih kubis untuk awal yang baik. Tanam, siram setiap pagi, dan lihat apa yang tumbuh.",
            "Salam hangat,", MailStationery.Desa, 1, 200, "surat.selamat_datang_dibaca", (Item("Farming/Seed.asset"), 10));

        Letter("02 Peti Panen", "mail.peti_panen", "Koperasi Desa", "Cara menjual lewat peti panen",
            "Halo, petani baru!\n\nPeti kayu di depan rumahmu adalah peti panen koperasi. Masukkan hasil kebun, ikan, atau hasil ternak yang ingin dijual. " +
            "Setiap pagi pukul 06.00 petugas kami mengambil isinya dan uangnya langsung masuk ke dompetmu.\n\n" +
            "Selama belum tidur, barang di peti masih bisa diambil kembali. Ini sedikit benih semangka untuk dicoba.",
            "Hormat kami,", MailStationery.Toko, 2, 0, null, (Item("Farming/Seeds/Watermelon Seed.asset"), 5));

        Letter("03 Seminggu di Desa", "mail.seminggu", "Kepala Desa", "Seminggu bersama kami",
            "Sudah seminggu kamu tinggal di sini, dan kebunmu mulai terlihat hidup lagi. Warga mulai membicarakannya di warung.\n\n" +
            "Desa ini masih punya banyak pekerjaan: jembatan, pasar, dan pulau-pulau di seberang yang belum banyak dijelajahi. " +
            "Pelan-pelan saja, satu musim pada satu waktu.\n\nTerimalah sedikit uang ini untuk menambah alat atau benih.",
            "Bangga padamu,", MailStationery.Pribadi, 8, 500, "surat.seminggu_dibaca");

        return $"Surat contoh dibuat: {made} (di Resources/Mail)";
    }

    /// <summary>Opens both screens in Play mode is not possible here; reports what the prefabs hold instead.</summary>
    static string OpenPreview()
    {
        var bin = AssetDatabase.LoadAssetAtPath<GameObject>(BinGameplayPath);
        var mailbox = AssetDatabase.LoadAssetAtPath<GameObject>(MailboxPath);
        var presentation = bin.GetComponentInChildren<ShippingBinPresentation>(true);
        return $"Bin: renderer={bin.GetComponentsInChildren<MeshRenderer>(true).Length} lidPivot={(presentation != null && presentation.LidPivot != null)}\n" +
               $"Kotak Surat: renderer={mailbox.GetComponentsInChildren<MeshRenderer>(true).Length} mailbox={mailbox.GetComponent<Mailbox>() != null}";
    }

    // ------------------------------------------------------------------ placement (trigger "request-kotaksurat")

    /// <summary>Puts the Kotak Surat beside the home shipping bin in the open Map scene, unsaved (the user saves).</summary>
    [MenuItem("Nature Paradise/Art/Taruh Kotak Surat di Depan Rumah")]
    static void PlaceMenu() => Debug.Log("[TUNAS] " + PlaceMailbox());

    static string PlaceMailbox()
    {
        var scene = SceneManager.GetSceneByName("Map");
        bool anyDirty = Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty);
        // Only open the Map when nothing unsaved would be closed.
        if ((!scene.IsValid() || !scene.isLoaded) && !anyDirty)
            scene = EditorSceneManager.OpenScene(Root + "/Map/Scenes/World/Map.unity", OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            var open = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Select(s => $"{s.path} (dirty={s.isDirty})");
            return "Buka scene Map dulu. Scene terbuka: " + string.Join(", ", open);
        }
        var existing = Object.FindObjectsByType<Mailbox>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (existing.Length > 0) return $"Kotak Surat sudah ada di {existing[0].transform.position} ({existing[0].name}); tidak ditambah lagi.";
        var bin = Object.FindObjectsByType<ShippingBin>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderByDescending(b => b.BinId == "player-home-shipping-bin-01").FirstOrDefault();
        if (bin == null) return "Shipping bin rumah tidak ditemukan.";

        var b = bin.transform;
        // Try beside the bin first (left, then right), then a little in front; keep the spot that hits nothing.
        Vector3[] offsets = { -b.right * 2.4f, b.right * 2.4f, -b.right * 2.4f + b.forward * 1.5f, b.right * 2.4f + b.forward * 1.5f, -b.right * 3.4f };
        Vector3 chosen = Vector3.zero; bool found = false; var log = new List<string>();
        foreach (var offset in offsets)
        {
            var spot = b.position + offset;
            spot.y = Ground(spot);
            var hits = Physics.OverlapBox(spot + Vector3.up * .9f, new Vector3(.45f, .8f, .45f), b.rotation)
                .Where(c => !(c is TerrainCollider) && !c.isTrigger).Select(c => c.name).ToArray();
            log.Add($"coba {spot}: {(hits.Length == 0 ? "kosong" : string.Join(", ", hits))}");
            if (hits.Length > 0) continue;
            chosen = spot; found = true; break;
        }
        if (!found) { chosen = b.position + offsets[0]; chosen.y = Ground(chosen); log.Add("Semua posisi tersentuh collider; dipakai sisi kiri."); }

        var mailbox = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MailboxPath), scene);
        Undo.RegisterCreatedObjectUndo(mailbox, "Taruh Kotak Surat");
        mailbox.name = "KotakSurat_PlayerHome";
        mailbox.transform.SetParent(b.parent, true);
        mailbox.transform.SetPositionAndRotation(chosen, b.rotation);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = mailbox;
        log.Add($"Kotak Surat ditaruh di {chosen} (induk: {(b.parent != null ? b.parent.name : "root")}), bin di {b.position}");

        var go = new GameObject("Foto") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.farClipPlane = 1500f;
            Vector3 mid = (chosen + b.position) * .5f + Vector3.up * .8f;
            Aim(cam, mid + b.forward * 6.5f + Vector3.up * 2.6f + b.right * 1.5f, mid);
            Capture(cam, Path.Combine(Requests, "kotaksurat_dekat.png"));
            Aim(cam, mid + b.forward * 18f + Vector3.up * 12f, mid);
            Capture(cam, Path.Combine(Requests, "kotaksurat_jauh.png"));
        }
        finally { Object.DestroyImmediate(go); }
        return string.Join("\n", log);
    }

    static float Ground(Vector3 spot)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            Vector3 o = t.transform.position, s = t.terrainData.size;
            if (spot.x >= o.x && spot.x <= o.x + s.x && spot.z >= o.z && spot.z <= o.z + s.z) return t.SampleHeight(spot) + o.y;
        }
        return spot.y;
    }

    static void ConfigureImport()
    {
        var texture = (TextureImporter)AssetImporter.GetAtPath(Albedo);
        if (texture != null && (texture.maxTextureSize != 1024 || !texture.sRGBTexture))
        {
            texture.maxTextureSize = 1024;
            texture.sRGBTexture = true;
            texture.SaveAndReimport();
        }
        foreach (var path in new[] { BinFbx, MailFbx })
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(path);
            if (model == null) continue;
            bool changed = model.materialImportMode != ModelImporterMaterialImportMode.None || model.importAnimation
                || !model.bakeAxisConversion || model.importCameras || model.importLights;
            if (!changed) continue;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importAnimation = false;
            model.bakeAxisConversion = true;
            model.importCameras = model.importLights = false;
            model.SaveAndReimport();
        }
    }

    static string Inspect()
    {
        ConfigureImport();
        var log = new List<string>();
        foreach (var path in new[] { BinFbx, MailFbx })
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            log.Add($"== {path} root rot={model.transform.localEulerAngles} scale={model.transform.localScale}");
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                var mf = t.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? $" mesh={mf.sharedMesh.name} tris={mf.sharedMesh.triangles.Length / 3} localBounds={mf.sharedMesh.bounds}" : "";
                var r = t.GetComponent<Renderer>();
                string world = r != null ? $" worldBounds={r.bounds}" : "";
                log.Add($"  {NodePath(t)} pos={t.localPosition} rot={t.localEulerAngles} scale={t.localScale}{mesh}{world}");
            }
        }
        Render(new[] { BinFbx, MailFbx }, "tunas_raw");
        return string.Join("\n", log);
    }

    static string NodePath(Transform t) => t.parent == null ? t.name : NodePath(t.parent) + "/" + t.name;

    /// <summary>Renders the given assets side by side from the front (-Z camera looking +Z) and from the side.</summary>
    static void Render(string[] assets, string name)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var made = new List<Object>();
        try
        {
            GameObject Add(GameObject go) { SceneManager.MoveGameObjectToScene(go, scene); made.Add(go); return go; }
            var ground = Add(GameObject.CreatePrimitive(PrimitiveType.Plane));
            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.58f, .62f, .44f) };
            made.Add(groundMat);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            var light = Add(new GameObject("Sun")).AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.4f; light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var cam = Add(new GameObject("Cam")).AddComponent<Camera>();
            cam.scene = scene; cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.6f, .64f, .48f);
            float x = -1.2f;
            foreach (var asset in assets)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(asset);
                var go = Add((GameObject)Object.Instantiate(prefab));
                go.transform.position = new Vector3(x, 0, 0);
                x += 2.4f;
            }
            // Gameplay front is +Z: look from there, then from the side, then with the lid and door open.
            Aim(cam, new Vector3(1.2f, 1.9f, 5.0f), new Vector3(0, .7f, 0));
            Capture(cam, System.IO.Path.Combine(Requests, name + "_depan.png"));
            Aim(cam, new Vector3(5.2f, 1.6f, 1.5f), new Vector3(0, .7f, 0));
            Capture(cam, System.IO.Path.Combine(Requests, name + "_samping.png"));
            foreach (var o in made.OfType<GameObject>())
            {
                var p = o.GetComponentInChildren<ShippingBinPresentation>(true);
                if (p != null && p.LidPivot != null) p.LidPivot.localRotation *= Quaternion.Euler(-72f, 0, 0);
                var door = o.transform.Find("Model/MailDoor");
                if (door != null) door.localRotation *= Quaternion.Euler(-80f, 0, 0);
                var flag = o.transform.Find("Model/Flag");
                if (flag != null) flag.localRotation *= Quaternion.Euler(90f, 0, 0);
            }
            Aim(cam, new Vector3(2.6f, 2.4f, 4.2f), new Vector3(0, .8f, 0));
            Capture(cam, System.IO.Path.Combine(Requests, name + "_terbuka.png"));
        }
        finally
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            EditorSceneManager.ClosePreviewScene(scene);
        }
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
#endif
