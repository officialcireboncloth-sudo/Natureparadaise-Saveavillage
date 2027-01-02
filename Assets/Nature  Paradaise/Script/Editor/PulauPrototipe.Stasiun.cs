using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The soil station beside the yard: a blue machine with a slanting screen, two jars behind a window, and an arm with a drill over a tray of soil that takes the fertilizer for one batch of the fields.
// "request-stasiun" in Temp/WaterPreview makes it and puts it in the scene of the island (stasiun.txt); "hanya-menu" with "stasiun" tries it out.
internal static partial class PulauPrototipe
{
    static readonly Vector2 SoilSpot = new(437, 331);
    const string StationPath = Root + "/Prefabs/World/StasiunTanah.prefab";

    /// <summary>Eight batches: two in every row, and one small one beside the lily pond.</summary>
    static int SoilBatch(int row, int k) => row == 3 ? k == 1 ? 8 : 7 : row * 2 + (k < 2 ? 1 : 2);

    sealed partial class Craft
    {
        /// <summary>A full little sack, tied at the top; its foot is the origin.</summary>
        public void Sack(int tone) { Round(Vector3.zero, tone, 16, .001f, 0f, .12f, 0f, .165f, .04f, .18f, .12f, .172f, .22f, .13f, .3f, .06f, .345f, .05f, .36f, .085f, .41f, .1f, .44f, .06f, .43f, .001f, .42f); Round(V(0f, .335f, 0f), Tone.Rope, 14, .055f, 0f, .075f, .01f, .075f, .03f, .055f, .04f); }
        /// <summary>A cream badge with a leaf on all four sides.</summary>
        public void SackBadge() { for (int k = 0; k < 4; k++) { Quaternion q = Quaternion.Euler(0f, k * 90f, 0f); Vector3 p = q * V(0f, .15f, .186f), x = q * Vector3.right; Face(q * Vector3.forward, Tone.Cream, Enumerable.Range(0, 14).Select(i => { float a = i * Mathf.PI / 7f; return (p + x * Mathf.Cos(a) * .075f + Vector3.up * Mathf.Sin(a) * .075f, .25f); }).ToArray()); p += q * V(0f, 0f, .006f); Face(q * Vector3.forward, Tone.Leaf, (p - Vector3.up * .05f, .35f), (p - x * .035f, .25f), (p + Vector3.up * .05f, .15f), (p + x * .035f, .25f)); } }
    }

    static Material Plain(string name, Color tint, bool glass)
    {
        string path = $"{Home}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); } m.SetColor("_BaseColor", tint);
        if (glass) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; }
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    /// <summary>How big the station stands on the island, against the size it was modelled in.</summary>
    const float StationSize = 1.13f, StationLow = .9f;
    /// <summary>Turned a little, so that one sees its side as well.</summary>
    static readonly Quaternion StationTurn = Quaternion.Euler(0f, 200f, 0f);
    /// <summary>A place in the model (Blender: z up, the front at -y) as a place in the prefab.</summary>
    static Vector3 Modelled(float x, float y, float z) => new(-x, z, -y);

    static Material Painted(string name, Texture2D picture, bool sheer)
    {
        var m = Paint(name, picture, new Color(1.2f, 1.18f, 1.14f)); m.SetFloat("_Smoothness", sheer ? .15f : .34f); if (!sheer) { m.SetFloat("_SpecularHighlights", 1f); m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); } else Sheer(m); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }
    static void Sheer(Material m) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; }

    static Mesh KeepMesh(string name, Vector3[] p, Vector3[] n, Vector2[] uv, int[] tri)
    {
        string path = $"{Home}/{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } m.Clear(); m.name = name; m.vertices = p; m.normals = n; m.uv = uv; m.triangles = tri; m.RecalculateTangents(); m.RecalculateBounds(); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }
    /// <summary>A flat piece of the sheet of stickers (in its pixels, 1024 wide), one wide and one high, seen from +z.</summary>
    static Mesh Sticker(string name, float x, float y, float w, float h)
    {
        float a = x / 1024f, b = (x + w) / 1024f, c = 1f - (y + h) / 1024f, d = 1f - y / 1024f; return KeepMesh("Stasiun_Stiker_" + name, new[] { new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f), new Vector3(-.5f, -.5f) }, Enumerable.Repeat(Vector3.forward, 4).ToArray(), new[] { new Vector2(a, c), new Vector2(a, d), new Vector2(b, d), new Vector2(b, c) }, new[] { 0, 1, 2, 0, 2, 3 });
    }
    /// <summary>The same, bent around a jar of that radius.</summary>
    static Mesh Label(string name, float x, float y, float w, float h, float radius, float high)
    {
        const int n = 12; var p = new List<Vector3>(); var q = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); for (int i = 0; i <= n; i++) { float u = i / (float)n, a = Mathf.Lerp(65f, -65f, u) * Mathf.Deg2Rad; Vector3 o = new(Mathf.Sin(a), 0f, Mathf.Cos(a)); for (int k = 0; k < 2; k++) { p.Add(o * radius + Vector3.up * (k - .5f) * high); q.Add(o); uv.Add(new Vector2((x + w * u) / 1024f, 1f - (y + h * (1 - k)) / 1024f)); } if (i < n) { int s = i * 2; tri.AddRange(new[] { s, s + 1, s + 3, s, s + 3, s + 2 }); } } return KeepMesh("Stasiun_Stiker_" + name, p.ToArray(), q.ToArray(), uv.ToArray(), tri.ToArray());
    }
    static Texture2D Skin(string file, int size) { string path = $"{Home}/{file}"; AssetDatabase.ImportAsset(path); var i = (TextureImporter)AssetImporter.GetAtPath(path); i.alphaIsTransparency = true; i.mipmapEnabled = true; i.anisoLevel = 4; i.maxTextureSize = size; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path); }

    static GameObject StationPrefab()
    {
        HomePaint(); const float K = StationSize; var root = new GameObject("StasiunTanah"); var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(-.2f, .63f, 0f) * K; box.size = new Vector3(1f, 1.26f, .74f) * K; var low = root.AddComponent<BoxCollider>(); low.center = new Vector3(.42f, .12f, .05f) * K; low.size = new Vector3(.54f, .3f, .56f) * K; root.AddComponent<SoilScannerMachine>(); var show = root.AddComponent<SoilStationShow>();
        string model = Home + "/Stasiun_Mesin.fbx"; AssetDatabase.ImportAsset(model); var import = (ModelImporter)AssetImporter.GetAtPath(model); import.materialImportMode = ModelImporterMaterialImportMode.None; import.importAnimation = false; import.importCameras = import.importLights = false; import.importNormals = ModelImporterNormals.Import; import.SaveAndReimport();
        Texture2D skin = Skin("Stasiun_Mesin_Warna.png", 2048), stickers = Skin("Stasiun_Mesin_Stiker.png", 1024); Material paint = Painted("M_Stasiun_Mesin", skin, false), sheer = Painted("M_Stasiun_Stiker", stickers, true), lit = Plain("M_Stasiun_Nyala", Color.white, false), glow = Plain("M_Stasiun_Pendar", Color.white, true); lit.SetTexture("_BaseMap", stickers); glow.SetTexture("_BaseMap", stickers); lit.SetFloat("_AlphaClip", 1f); lit.SetFloat("_Cutoff", .5f); lit.EnableKeyword("_ALPHATEST_ON"); glow.renderQueue = 3010; foreach (var m in new[] { lit, glow }) { EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); }
        var size = new GameObject("Ukuran").transform; size.SetParent(root.transform, false); size.localScale = new Vector3(K, K * StationLow, K); var body = new GameObject("Rupa").transform; body.SetParent(size, false); show.body = body; int seed = 300;
        GameObject Piece(string name, System.Action<Craft> make, Vector3 at, Transform under) { var c = new Craft(seed++); make(c); var go = Part(under, name, c, "Stasiun_" + name.Replace(' ', '_')); go.transform.localPosition = at; return go; }
        var shape = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model), body); shape.name = "Mesin"; foreach (var r in shape.GetComponentsInChildren<Renderer>()) r.sharedMaterial = paint; Transform In(string name) => shape.GetComponentsInChildren<Transform>().First(t => t.name == name); show.drill = In("Bor"); show.sprout = In("Tunas"); show.sprout.gameObject.SetActive(false);

        // Stickers, screen and lamps. The screen lies back by this much.
        float lean = Mathf.Atan2(.205f, .35f); Vector3 n = new(0f, Mathf.Sin(lean), Mathf.Cos(lean)), up = new(0f, Mathf.Cos(lean), -Mathf.Sin(lean)); Quaternion slant = Quaternion.LookRotation(n, up); Vector3 glass = Modelled(.085f, -.185f, 1.215f) + n * .0775f;
        Renderer Stick(string name, Mesh mesh, Vector3 at, Quaternion turn, Vector2 wide, Material look) { var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(body, false); go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = new Vector3(wide.x, wide.y, 1f); go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = look; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = look == sheer; return r; }
        Vector3 OnGlass(float px, float py, float off) => glass - Vector3.right * (px / 640f - .5f) * .41f + up * (.5f - py / 400f) * .256f + n * off;
        Stick("Layar", Sticker("Layar", 0, 0, 640, 400), glass, slant, new Vector2(.41f, .256f), lit); Stick("Plat Nama", Sticker("Plat", 0, 420, 1000, 410), Modelled(.185f, -.2745f, .775f), Quaternion.identity, new Vector2(.58f, .238f), sheer);
        Stick("Label Daun", Label("Daun", 660, 0, 340, 180, .0755f, .094f), Modelled(.12f, -.17f, .3775f), Quaternion.identity, Vector2.one, sheer); Stick("Label Butir", Label("Butir", 660, 200, 340, 180, .0755f, .094f), Modelled(.31f, -.17f, .3775f), Quaternion.identity, Vector2.one, sheer);
        var white = Sticker("Putih", 570, 870, 100, 100); show.bars = Enumerable.Range(0, 5).Select(i => { float high = 52f + i * 17f; return Stick("Batang " + (i + 1), white, OnGlass(372f + i * 50f, 344f - high * .5f, .002f), slant, new Vector2(36f / 640f * .41f, high / 400f * .256f), lit); }).ToArray();
        var words = new GameObject("Angka", typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>(); words.transform.SetParent(body, false); words.transform.localPosition = OnGlass(470f, 138f, .004f); words.transform.localRotation = Quaternion.LookRotation(-n, up); words.rectTransform.sizeDelta = new Vector2(.155f, .08f); words.font = GameLook.Font; words.fontSize = .92f; words.enableAutoSizing = true; words.fontSizeMin = .4f; words.fontSizeMax = .92f; words.fontStyle = TMPro.FontStyles.Bold; words.alignment = TMPro.TextAlignmentOptions.Center; words.textWrappingMode = TMPro.TextWrappingModes.NoWrap; words.color = Color.white; words.text = "25%"; words.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; show.number = words;
        Vector3 warm = Modelled(.452f, -.1230778f, 1.2681404f), ready = Modelled(.452f, -.2143865f, 1.1201621f); show.orange = Stick("Lampu Oranye", Sticker("Oranye", 0, 850, 190, 150), warm - n * .0005f, slant, new Vector2(.082f, .064f), lit); show.green = Stick("Lampu Hijau", Sticker("Hijau", 210, 850, 150, 150), ready + n * .002f, slant, new Vector2(.086f, .086f), lit); var halo = Sticker("Pendar", 380, 850, 160, 160); show.orangeGlow = Stick("Pendar Oranye", halo, warm + n * .012f, slant, new Vector2(.24f, .2f), glow); show.greenGlow = Stick("Pendar Hijau", halo, ready + n * .014f, slant, new Vector2(.22f, .22f), glow);

        // After dark the screen and the lamps shine on the ground before it. The lamp scheduler of the island switches it.
        var shine = new GameObject("Cahaya").AddComponent<Light>(); shine.transform.SetParent(size, false); shine.transform.localPosition = Modelled(.12f, -.8f, 1.1f); shine.type = LightType.Point; shine.color = new Color(.86f, 1f, .70f); shine.intensity = 1.15f; shine.range = 4.6f; shine.shadows = LightShadows.None; shine.enabled = false;

        Transform Spot(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(size, false); t.localPosition = at; return t; }
        show.funnel = Spot("Baki", Modelled(-.42f, -.09f, .17f)); show.place = Spot("Tempat Berdiri", new Vector3(1.0f, 0f, .66f));
        show.heap = Piece("Tumpukan", c => c.Ball(Vector3.zero, .5f, Tone.White, 14, 1f), Modelled(-.41f, -.07f, .165f), size).transform; show.heap.gameObject.SetActive(false);
        var sack = new GameObject("Karung Pupuk"); sack.transform.SetParent(root.transform, false); Piece("Lencana", c => c.SackBadge(), Vector3.zero, sack.transform); int[] bands = { Tone.Brown, Tone.Leaf2, Tone.Purple, Tone.Blue, Tone.Mustard }; for (int i = 0; i < 5; i++) { int tone = bands[i]; Piece("Pita " + (i + 1), c => c.Sack(tone), Vector3.zero, sack.transform); } sack.SetActive(false); show.bag = sack;

        // Little lumps for grains, steam and sparkles.
        var dust = new GameObject("Butiran"); dust.transform.SetParent(root.transform, false); var bits = dust.AddComponent<ParticleSystem>(); var main = bits.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 240; main.gravityModifier = .35f; main.startSpeed = 0f; main.startRotation3D = true; var flow = bits.emission; flow.enabled = false; var form = bits.shape; form.enabled = false;
        var small = bits.sizeOverLifetime; small.enabled = true; small.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .55f), new Keyframe(.25f, 1f), new Keyframe(.65f, .85f), new Keyframe(1f, 0f)));
        var lump = new Craft(399); lump.Ball(Vector3.zero, .5f, Tone.White, 8, 1f); var look = dust.GetComponent<ParticleSystemRenderer>(); look.renderMode = ParticleSystemRenderMode.Mesh; look.mesh = lump.Keep("Stasiun_Butir"); string mat = Home + "/M_Butir_Stasiun.mat"; var soft = AssetDatabase.LoadAssetAtPath<Material>(mat); if (soft == null) { soft = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(soft, mat); } look.sharedMaterial = soft; look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; show.bits = bits;
        AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/SFX/Alat/{file}.wav"); show.open = Clip("Stasiun Pintu"); show.pour = Clip("Pupuk"); show.turn = Clip("Stasiun Mesin"); show.done = Clip("Stasiun Denting");
        var made = PrefabUtility.SaveAsPrefabAsset(root, StationPath); Object.DestroyImmediate(root); return made;
    }

    static void SoilStation(Transform parent, StringBuilder log)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(StationPrefab(), parent); go.name = "Stasiun Tanah"; go.transform.SetPositionAndRotation(InWorld(SoilSpot, High(SoilSpot)), StationTurn); log.AppendLine($"stasiun tanah di {go.transform.position}");
    }

    /// <summary>What each of the five soil fertilizers does.</summary>
    static void SoilFertilizers(StringBuilder log)
    {
        var work = new (int days, int percent)[] { (14, 30), (14, 50), (14, 75), (20, 100), (7, 100) };
        foreach (var item in Resources.LoadAll<ItemSO>("Items/Farming").Where(i => i.IsFertilizer))
        {
            var (days, percent) = work[(int)item.fertilizerLevel - 1]; Set(item, s => { s.FindProperty("soilRestorationDays").intValue = days; s.FindProperty("soilRestorePercent").intValue = percent; var text = s.FindProperty("inventoryDescription"); if (text != null) text.stringValue = $"Pupuk tanah untuk Stasiun Tanah. Satu cukup untuk satu batch: {(percent < 100 ? $"+{percent}%" : "sampai 100%")} dalam {days} hari."; });
            EditorUtility.SetDirty(item); AssetDatabase.SaveAssetIfDirty(item); log.AppendLine($"{item.itemName}: {days} hari, {percent}%");
        }
        var rules = AssetDatabase.LoadAssetAtPath<FieldSoilRulesSO>(Root + "/Resources/Profiles/Farming/Field Soil Rules.asset"); Set(rules, s => { s.FindProperty("mediumStartsAt").intValue = 30; s.FindProperty("lossPerSeasonPercent").intValue = 25; }); EditorUtility.SetDirty(rules); AssetDatabase.SaveAssetIfDirty(rules);
    }

    [InitializeOnLoadMethod]
    static void StationWatch() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-stasiun"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return; File.Delete(request); var log = new StringBuilder();
        try
        {
            SoilFertilizers(log); Scene scene = SceneManager.GetSceneByPath(ScenePath); bool mine = !scene.isLoaded, unsaved = scene.isLoaded && scene.isDirty; if (mine) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var farm = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Betani"); foreach (var old in farm.Cast<Transform>().Where(t => t.name == "Stasiun Tanah").ToArray()) Object.DestroyImmediate(old.gameObject);
            var fields = farm.GetComponentsInChildren<FieldArea>(true).OrderBy(f => f.FieldNumber).ToArray(); int number = 0; for (int row = 0; row < 4; row++) for (int k = 0; k < 4; k++) { if (row == 3 && k == 0) continue; var f = fields[number++]; int batch = SoilBatch(row, k); Set(f, s => s.FindProperty("soilBatch").intValue = batch); EditorUtility.SetDirty(f); log.AppendLine($"{f.name} batch {batch}"); }
            // The ground is asked for its height, without measuring the island anew.
            var go = (GameObject)PrefabUtility.InstantiatePrefab(StationPrefab(), farm); go.name = "Stasiun Tanah"; Vector3 p = InWorld(SoilSpot, 0f); var land = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>()).First(); p.y = land.SampleHeight(p) + land.transform.position.y; go.transform.SetPositionAndRotation(p, StationTurn); log.AppendLine($"stasiun di {p}");
            foreach (var near in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>()).Where(r => !r.transform.IsChildOf(go.transform) && r.bounds.size.x < 12f && new Vector2(r.bounds.center.x - p.x, r.bounds.center.z - p.z).magnitude < 1.6f)) log.AppendLine($"   dekat: {near.name} {near.bounds.center - p}");
            EditorSceneManager.MarkSceneDirty(scene); if (unsaved) log.AppendLine("scene punya perubahan lain, belum disimpan"); else EditorSceneManager.SaveScene(scene); if (mine) EditorSceneManager.CloseScene(scene, true);
        }
        catch (System.Exception e) { log.AppendLine("GAGAL " + e); }
        File.WriteAllText(Path.Combine(Folder, "stasiun.txt"), log + "DONE\n");
    };

    static partial class FullDay
    {
        static IEnumerator Station_()
        {
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f; void Photo(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "stasiun_" + name + ".png"));
            // The sums, over one whole year.
            var year = new FieldSoilState { lastProcessedDay = 1 }; var got = new List<int>(); for (int d = 2; d <= 121; d++) { year.AdvanceToDay(d, true, FieldSoilRulesSO.DailyLoss(d - 1, 25)); if (d is 32 or 60 or 91 or 121) got.Add(Mathf.RoundToInt(year.fertility * 100f / 80f)); } Check("tiap musim kurang 25%", string.Join(",", got) == "75,50,25,0", string.Join(",", got));
            foreach (var (days, percent, from, want) in new[] { (14, 30, 20, 55), (14, 50, 20, 75), (14, 75, 20, 100), (20, 100, 0, 100), (7, 100, 0, 100), (14, 30, 60, 100) }) { var s = new FieldSoilState { fertility = from, lastProcessedDay = 1 }; s.BeginRestoration(days, "x", 1, percent); s.AdvanceToDay(days, false, 0f); bool still = s.IsRestoring; s.AdvanceToDay(days + 1, false, 0f); Check($"pupuk {percent}% {days} hari", still && !s.IsRestoring && Mathf.RoundToInt(s.fertility * 1.25f) == want, $"{from * 1.25f}% jadi {s.fertility * 1.25f}%"); }

            var heads = new List<FieldArea>(); var parts = new Dictionary<int, List<FieldArea>>(); SoilScannerService.GetBatches(heads, parts); Check("8 batch", heads.Count == 8, string.Join(", ", heads.Select(h => $"{h.BatchNumber}:{parts[h.BatchNumber].Sum(f => f.Rows * f.Columns)}")));
            var machine = Object.FindFirstObjectByType<SoilScannerMachine>(); if (!Check("mesin ada", machine != null)) yield break; var bag = Me.GetComponent<Inventory>(); var bags = Resources.LoadAll<ItemSO>("Items/Farming").Where(i => i.IsFertilizer).OrderBy(i => (int)i.fertilizerLevel).ToArray();
            int[] percents = { 75, 50, 25, 100, 0, 60, 30, 90 }; for (int i = 0; i < 8; i++) Check($"batch {i + 1} diatur", heads[i].DebugSetFieldFertility(percents[i] * 80 / 100) && parts[i + 1].All(f => f.SoilSnapshot.Percent == percents[i] * 80 / 100 * 100 / 80 || Mathf.Abs(f.SoilSnapshot.Percent - percents[i]) < 2)); foreach (var b in bags) if (b.fertilizerLevel != FertilizerLevel.Quality) bag.Add(b, 3);
            Check("batch 5 tanah mati", heads[4].SoilSnapshot.IsDead);
            // The best care there is, on four kinds of soil.
            foreach (var (soil, most) in new[] { (80, 5), (60, 5), (40, 4), (20, 3), (0, 1) }) { var care = new CropQualityCare(); for (int d = 1; d <= 10; d++) { if (!care.FertilizerActive) care.ApplyFertilizer(5, 14); care.RecordDay(true, soil, 10, d); care.FinishDay(); } Check($"rawat penuh di tanah {soil * 100 / 80}%", care.Stars == most, $"bintang {care.Stars}"); }

            Vector3 front = machine.transform.position + Vector3.back * 1.25f; Stand(front, machine.transform.position); yield return 1.4f; Check("ajakan mesin tampil", WorldInteractionPrompt.TryGetDisplayedTarget(out var target, out _, out _) && target == (Object)machine); Photo("1_mesin"); yield return .4f;
            Check("layar terbuka", machine.Open(bag)); yield return 1.2f; var ui = SoilScannerUI.Instance; Check("batch paling parah dipilih dulu", ui.SelectedBatch == 5, ui.SelectedBatch.ToString()); Photo("2_peta"); yield return .4f;
            ui.SelectBatch(3); yield return .9f; Photo("3_batch3"); yield return .4f; int had = bag.GetCount(ui.SelectedTerra); Check("saran pupuk untuk 25%", ui.SelectedTerra != null && ui.SelectedTerra.fertilizerLevel == FertilizerLevel.Premium, ui.SelectedTerra?.itemName); ui.SelectTerra(bags[1]); yield return .7f; Photo("4_belum_punya"); yield return .4f; Check("tanpa pupuk ditolak", !ui.TryUseSelected()); ui.SelectTerra(bags[2]); yield return .2f;
            Check("pupuk masuk", ui.TryUseSelected()); Check("satu pupuk habis", bag.GetCount(bags[2]) == had - 1); Check("seluruh batch dipulihkan", parts[3].All(f => f.IsSoilLocked)); float began = Time.time; int n = 0; float next = .45f; while (ui.IsFeeding && Time.time - began < 15f) { if (Time.time - began > next) { Photo("5_animasi_" + n++.ToString("00")); next += .45f; } yield return .03f; }
            Check("animasi selesai", !ui.IsFeeding, $"{Time.time - began:0.0} detik"); Check("layar kembali, waktu berhenti", SoilScannerUI.Instance == ui && Time.timeScale == 0f); yield return 1f; Photo("6_dipulihkan"); yield return .4f; ui.SelectBatch(4); yield return .9f; Photo("7_penuh"); yield return .4f; Check("tanah penuh ditolak", !ui.TryUseSelected()); ui.Close(); yield return .6f; Check("rumput kembali", Terrain.activeTerrains.All(t => t.drawTreesAndFoliage)); Check("kamera sehat", Camera.main.orthographicSize is > 2f and < 20f && !float.IsNaN(Camera.main.transform.position.x), Camera.main.orthographicSize.ToString("0.00")); Check("pemain bebas lagi", !Me.IsMovementLocked && Time.timeScale > 0f);

            // Days go by: the batch rests, a planted one wears out, an empty one keeps.
            var crop = Resources.LoadAll<CropDataSO>("").Concat(AssetDatabase.FindAssets("t:CropDataSO").Select(g => AssetDatabase.LoadAssetAtPath<CropDataSO>(AssetDatabase.GUIDToAssetPath(g)))).First(); bool sown = false; var second = parts[1][1]; for (int z = 0; z < second.Rows && !sown; z++) for (int x = 0; x < second.Columns && !sown; x++) sown = second.TryHoe(x, z) && second.TryPlant(x, z, crop); Check("contoh tanaman di batch 1", sown);
            Check("batch bertanaman tidak bisa dipulihkan", !parts[1][0].CanBeginSoilRestoration(out var why), why); bool dead = false; var five = parts[5][0]; for (int z = 0; z < five.Rows && !dead; z++) for (int x = 0; x < five.Columns && !dead; x++) if (five.TryHoe(x, z)) { dead = true; Check("tanah mati tetap bisa ditanami", five.CanPlant(x, z, crop) && five.TryPlant(x, z, crop)); }
            int day = TimeManager.Instance.day, one = heads[0].SoilSnapshot.Fertility, two = heads[1].SoilSnapshot.Fertility; for (int d = 1; d <= 14; d++) foreach (var f in FieldArea.ActiveAreas.ToArray()) f.AdvanceFieldSoilToDay(day + d);
            Check("batch 3 pulih jadi 100%", parts[3].All(f => !f.IsSoilLocked && f.SoilSnapshot.Percent == 100), heads[2].SoilSnapshot.Percent + "%"); Check("batch 1 dipakai, turun bersama", parts[1].All(f => f.SoilSnapshot.Fertility < one && f.SoilSnapshot.Fertility == parts[1][0].SoilSnapshot.Fertility), $"{one} jadi {heads[0].SoilSnapshot.Fertility}"); Check("batch 2 kosong, tetap", heads[1].SoilSnapshot.Fertility == two);
            // At night it shines.
            var lamp = machine.GetComponentInChildren<Light>(true); Check("siang cahaya mati", lamp != null && !lamp.enabled); TimeManager.Instance.SetClockSameDay(21); Stand(machine.transform.position + new Vector3(-1.9f, 0f, -1f), machine.transform.position); yield return 3.5f; Check("malam cahaya menyala", lamp.enabled && lamp.intensity > .5f, lamp.intensity.ToString("0.00")); TopDownCameraFollow.Near = 2.6f; yield return 2f; Photo("8_malam"); yield return .5f; TopDownCameraFollow.Near = 0f;
        }
    }
}
