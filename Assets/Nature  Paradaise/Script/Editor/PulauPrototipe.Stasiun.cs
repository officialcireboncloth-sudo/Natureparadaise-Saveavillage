using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The soil station beside the yard: a cabinet with a dial, gears, a jar and a funnel that takes the fertilizer for one batch of the fields.
// "request-stasiun" in Temp/WaterPreview makes it and puts it in the scene of the island (stasiun.txt); "hanya-menu" with "stasiun" tries it out.
internal static partial class PulauPrototipe
{
    static readonly Vector2 SoilSpot = new(437, 331);
    const string StationPath = Root + "/Prefabs/World/StasiunTanah.prefab";

    /// <summary>Eight batches: two in every row, and one small one beside the lily pond.</summary>
    static int SoilBatch(int row, int k) => row == 3 ? k == 1 ? 8 : 7 : row * 2 + (k < 2 ? 1 : 2);

    sealed partial class Craft
    {
        static Vector3 OnDial(float part, float r, float z) { float a = Mathf.Lerp(SoilStationShow.Low, SoilStationShow.High, part) * Mathf.Deg2Rad; return V(-Mathf.Sin(a) * r, .78f + Mathf.Cos(a) * r, z); }
        void Coin(Vector3 c, float r, float z, int tone, float shade = .3f, int n = 28) => Face(Vector3.forward, tone, Enumerable.Range(0, n).Select(i => { float a = i * Mathf.PI * 2f / n; return (c + V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z), shade); }).ToArray());
        void Rim(Vector3 c, float r, float wide, float deep, int tone, int n = 28) { for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n, b = (i + 1.06f) * Mathf.PI * 2f / n; Vector3 p = c + V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), q = c + V(Mathf.Cos(b) * r, Mathf.Sin(b) * r, 0f); Beam(p, q, wide, deep, Vector3.forward, tone, .28f); } }

        public void StationBody()
        {
            // A foot of stones, four posts and painted boards between them.
            Box(V(0f, .07f, 0f), V(.68f, 0f, 0f), V(0f, .09f, 0f), V(0f, 0f, .46f), Tone.Stone, .4f); Box(V(0f, .18f, 0f), V(.6f, 0f, 0f), V(0f, .04f, 0f), V(0f, 0f, .4f), Tone.Stone2, .3f);
            for (int i = 0; i < 9; i++) Ball(V(-.64f + i * .16f, .05f, .46f), .07f + .02f * R(), i % 2 == 0 ? Tone.Stone2 : Tone.Stone, 7);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (int f in new[] { -1, 1 }) Beam(V(s * .52f, .2f, f * .32f), V(s * .52f, 1.2f, f * .32f), .11f, .11f, Vector3.forward * f, Tone.Timber, .3f);
                for (int k = 0; k < 6; k++) Box(V(s * .51f, .29f + k * .155f, 0f), V(.025f, 0f, 0f), V(0f, .072f, 0f), V(0f, 0f, .28f), Tone.Plank, .24f + .12f * R());
            }
            for (int k = 0; k < 6; k++) { Box(V(0f, .29f + k * .155f, .3f), V(.47f, 0f, 0f), V(0f, .074f, 0f), V(0f, 0f, .025f), Tone.RoofTeal, .22f + .1f * R()); Box(V(0f, .29f + k * .155f, -.3f), V(.47f, 0f, 0f), V(0f, .072f, 0f), V(0f, 0f, .025f), Tone.Plank, .3f); }
            foreach (int f in new[] { -1, 1 }) { Beam(V(-.6f, 1.2f, f * .33f), V(.6f, 1.2f, f * .33f), .1f, .12f, Vector3.forward * f, Tone.Timber, .24f); Beam(V(-.56f, .24f, f * .33f), V(.56f, .24f, f * .33f), .08f, .1f, Vector3.forward * f, Tone.Timber, .34f); }
            Box(V(0f, 1.26f, 0f), V(.62f, 0f, 0f), V(0f, .03f, 0f), V(0f, 0f, .42f), Tone.Plank, .22f);
            // The dial.
            Vector3 c = V(0f, .78f, 0f); Coin(c, .29f, .345f, Tone.Timber, .3f); Coin(c, .265f, .36f, Tone.Chalk, .2f); Rim(c + Vector3.forward * .36f, .275f, .05f, .05f, Tone.Brass);
            foreach (var (a, b, tone) in new[] { (0f, .05f, Tone.RoofRed), (.06f, .36f, Tone.CoralOrange), (.37f, .61f, Tone.Yellow), (.62f, 1f, Tone.Leaf2) }) { int n = Mathf.Max(1, Mathf.RoundToInt((b - a) * 16f)); for (int i = 0; i < n; i++) { float u = Mathf.Lerp(a, b, i / (float)n), w = Mathf.Lerp(a, b, (i + 1f) / n); Face(Vector3.forward, tone, (OnDial(u, .165f, .366f), .3f), (OnDial(w, .165f, .366f), .3f), (OnDial(w, .235f, .366f), .22f), (OnDial(u, .235f, .366f), .22f)); } }
            // A leaf under the middle of the dial.
            Face(Vector3.forward, Tone.Leaf, (V(0f, .58f, .367f), .4f), (V(-.05f, .625f, .367f), .3f), (V(-.02f, .67f, .367f), .2f), (V(.035f, .655f, .367f), .2f), (V(.04f, .61f, .367f), .3f));
            // Funnel of brass over the boards, with the dark inside.
            Round(V(0f, 1.27f, 0f), Tone.Brass, 22, .2f, 0f, .2f, .07f, .24f, .09f, .41f, .3f, .44f, .3f, .44f, .35f, .4f, .35f, .36f, .28f); Disc(V(0f, 1.56f, 0f), .375f, .375f, 0f, Tone.Coffee, 22); Round(V(0f, 1.27f, 0f), Tone.Timber, 18, .27f, 0f, .27f, .05f, .2f, .06f);
            // A pipe that goes down into the fields, and a small chimney.
            Vector3[] pipe = { V(.3f, .34f, .3f), V(.3f, .34f, .5f), V(.3f, .31f, .58f), V(.3f, .22f, .62f), V(.3f, -.1f, .63f) }; Tube(pipe, new[] { .065f, .065f, .065f, .065f, .065f }, 12, Tone.Brass, .25f, .4f); Rim(V(.3f, .34f, .34f), .07f, .03f, .04f, Tone.Timber, 12);
            for (int i = 0; i < 6; i++) { float a = i * 1.05f; Ball(V(.3f + Mathf.Cos(a) * .12f, .02f, .63f + Mathf.Sin(a) * .11f), .055f, Tone.Coffee, 6); }
            Tube(new[] { V(-.4f, 1.27f, -.28f), V(-.4f, 1.62f, -.28f), V(-.4f, 1.72f, -.28f) }, new[] { .07f, .07f, .1f }, 12, Tone.Brass, .35f, .2f);
            // Holder of the jar on the side.
            foreach (float y in new[] { .3f, 1.06f }) { Box(V(-.63f, y, .08f), V(.1f, 0f, 0f), V(0f, .025f, 0f), V(0f, 0f, .1f), Tone.Timber, .3f); Round(V(-.7f, y - .02f, .08f), Tone.Brass, 16, .001f, 0f, .125f, 0f, .135f, .02f, .135f, .06f, .125f, .08f, .001f, .08f); }
        }
        public void StationJar() { Round(Vector3.zero, Tone.White, 16, .11f, 0f, .11f, .7f); }
        public void StationJuice() { Round(Vector3.zero, Tone.Leaf2, 14, .09f, 0f, .09f, .98f, .07f, 1f, .001f, 1f); }
        public void StationLid()
        {
            // The hinge is the origin; the lid lies towards the front.
            Round(V(0f, .0f, .43f), Tone.RoofTeal, 22, .46f, 0f, .46f, .03f, .4f, .07f, .2f, .13f, .001f, .15f); Round(V(0f, 0f, .43f), Tone.Brass, 22, .47f, -.01f, .475f, .005f, .475f, .03f, .455f, .035f); Disc(V(0f, -.005f, .43f), .45f, .45f, 0f, Tone.Timber, 22);
            Ball(V(0f, .17f, .43f), .05f, Tone.Brass, 10, 1f);
            foreach (int s in new[] { -1, 1 }) { Vector3 root = V(0f, .2f, .43f), tip = root + V(s * .2f, .16f, .02f), low = root + V(s * .13f, .03f, .06f), top = root + V(s * .07f, .16f, -.03f); foreach (Vector3 n in new[] { V(0f, .5f, 1f), V(0f, -.5f, -1f) }) { Face(n, Tone.Leaf2, (root, .4f), (low, .2f), (tip, .15f), (top, .2f)); } }
        }
        public void StationNeedle() { Beam(V(0f, -.05f, 0f), V(0f, .17f, 0f), .028f, .012f, Vector3.forward, Tone.Dark, .2f); Coin(Vector3.zero, .038f, .012f, Tone.Brass, .2f, 14); }
        public void StationGear(float r, int teeth, int tone)
        {
            Rim(Vector3.zero, r * .8f, r * .34f, .05f, tone, 18); for (int i = 0; i < teeth; i++) { Quaternion q = Quaternion.Euler(0f, 0f, i * 360f / teeth); Box(q * V(0f, r, 0f), q * V(r * .13f, 0f, 0f), q * V(0f, r * .16f, 0f), V(0f, 0f, .025f), tone, .25f); }
            for (int i = 0; i < 3; i++) { Vector3 way = Quaternion.Euler(0f, 0f, i * 60f) * Vector3.up * r * .75f; Beam(-way, way, r * .17f, .035f, Vector3.forward, tone, .3f); } Coin(Vector3.zero, r * .25f, .035f, Tone.Brass, .2f, 12);
        }
        public void StationLamp() { Ball(Vector3.zero, .065f, Tone.White, 12, 1f); }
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

    static GameObject StationPrefab()
    {
        HomePaint(); var root = new GameObject("StasiunTanah"); var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .8f, 0f); box.size = new Vector3(1.3f, 1.6f, .9f); root.AddComponent<SoilScannerMachine>(); var show = root.AddComponent<SoilStationShow>();
        var body = new GameObject("Rupa").transform; body.SetParent(root.transform, false); int seed = 300; GameObject Piece(string name, System.Action<Craft> make, Vector3 at, Transform under = null) { var c = new Craft(seed++); make(c); var go = Part(under != null ? under : body, name, c, "Stasiun_" + name.Replace(' ', '_')); go.transform.localPosition = at; return go; }
        Piece("Badan", c => c.StationBody(), Vector3.zero); show.body = body; show.lid = Piece("Tutup", c => c.StationLid(), new Vector3(0f, 1.63f, -.43f)).transform; show.needle = Piece("Jarum", c => c.StationNeedle(), new Vector3(0f, .78f, .375f)).transform;
        show.gear = Piece("Roda Besar", c => c.StationGear(.115f, 10, Tone.Brass), new Vector3(-.3f, .38f, .36f)).transform; show.pinion = Piece("Roda Kecil", c => c.StationGear(.075f, 7, Tone.Timber), new Vector3(-.12f, .345f, .36f)).transform;
        show.juice = Piece("Sari", c => c.StationJuice(), new Vector3(-.7f, .34f, .08f)).transform; show.juice.GetComponent<Renderer>().sharedMaterial = Plain("M_Sari_Stasiun", new Color(.52f, .85f, .28f), false); var jar = Piece("Kaca", c => c.StationJar(), new Vector3(-.7f, .34f, .08f)); jar.GetComponent<Renderer>().sharedMaterial = Plain("M_Kaca_Stasiun", new Color(.85f, .96f, .97f, .26f), true); jar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rod = new GameObject("Ruang Sari").transform; rod.SetParent(body, false); rod.localPosition = new Vector3(-.7f, .34f, .08f); rod.localScale = new Vector3(1f, .7f, 1f); show.juice.SetParent(rod, false); show.juice.localPosition = Vector3.zero; show.juice.gameObject.SetActive(false);
        show.lamp = Piece("Lampu", c => c.StationLamp(), new Vector3(.4f, 1.36f, .26f)).GetComponent<Renderer>(); show.lamp.sharedMaterial = Plain("M_Lampu_Stasiun", Color.white, false);
        Transform Spot(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(root.transform, false); t.localPosition = at; return t; }
        show.funnel = Spot("Corong", new Vector3(0f, 1.6f, 0f)); show.chimney = Spot("Cerobong", new Vector3(-.4f, 2.0f, -.28f)); show.place = Spot("Tempat Berdiri", new Vector3(1.12f, 0f, .2f));
        var sack = new GameObject("Karung Pupuk"); sack.transform.SetParent(root.transform, false); Piece("Lencana", c => c.SackBadge(), Vector3.zero, sack.transform); int[] bands = { Tone.Brown, Tone.Leaf2, Tone.Purple, Tone.Blue, Tone.Mustard }; for (int i = 0; i < 5; i++) { int tone = bands[i]; Piece("Pita " + (i + 1), c => c.Sack(tone), Vector3.zero, sack.transform); } sack.SetActive(false); show.bag = sack;

        // Little lumps for grains, steam and sparkles.
        var dust = new GameObject("Butiran"); dust.transform.SetParent(root.transform, false); var bits = dust.AddComponent<ParticleSystem>(); var main = bits.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 240; main.gravityModifier = .35f; main.startSpeed = 0f; main.startRotation3D = true; var flow = bits.emission; flow.enabled = false; var form = bits.shape; form.enabled = false;
        var small = bits.sizeOverLifetime; small.enabled = true; small.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .55f), new Keyframe(.25f, 1f), new Keyframe(.65f, .85f), new Keyframe(1f, 0f)));
        var lump = new Craft(399); lump.Ball(Vector3.zero, .5f, Tone.White, 8, 1f); var look = dust.GetComponent<ParticleSystemRenderer>(); look.renderMode = ParticleSystemRenderMode.Mesh; look.mesh = lump.Keep("Stasiun_Butir"); string mat = Home + "/M_Butir_Stasiun.mat"; var soft = AssetDatabase.LoadAssetAtPath<Material>(mat); if (soft == null) { soft = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(soft, mat); } look.sharedMaterial = soft; look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; show.bits = bits;
        AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/SFX/Alat/{file}.wav"); show.open = Clip("Stasiun Buka"); show.pour = Clip("Pupuk"); show.turn = Clip("Stasiun Putar"); show.done = Clip("Stasiun Selesai");
        var made = PrefabUtility.SaveAsPrefabAsset(root, StationPath); Object.DestroyImmediate(root); return made;
    }

    static void SoilStation(Transform parent, StringBuilder log)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(StationPrefab(), parent); go.name = "Stasiun Tanah"; go.transform.SetPositionAndRotation(InWorld(SoilSpot, High(SoilSpot)), Quaternion.Euler(0f, 180f, 0f)); log.AppendLine($"stasiun tanah di {go.transform.position}");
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
            var go = (GameObject)PrefabUtility.InstantiatePrefab(StationPrefab(), farm); go.name = "Stasiun Tanah"; Vector3 p = InWorld(SoilSpot, 0f); var land = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>()).First(); p.y = land.SampleHeight(p) + land.transform.position.y; go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 180f, 0f)); log.AppendLine($"stasiun di {p}");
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
        }
    }
}
