using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-ujipohon" in Temp/WaterPreview: enters Play mode, fells a terrain tree (stump must appear), chops the
// stump, advances a day (a small sapling must sprout), checks the medium/big stages, then fells a beach coconut.
// Writes ujipohon.txt and ujipohon_N_*.png, then leaves Play mode.
[InitializeOnLoad]
internal static class TreePlayTest
{
    const string Key = "TreePlayTest.Start";
    const string StepKey = "TreePlayTest.Step";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static TerrainTreeManager.TreeRecord record;
    static WorldTree coconut;

    static TreePlayTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-ujipohon");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "ujipohon.txt"), "");
                SessionState.SetFloat(Key, 0f);
                SessionState.SetInt(StepKey, 0);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.EraseFloat(Key);
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); return; }
        float t = (float)(EditorApplication.timeSinceStartup - start);
        int step = SessionState.GetInt(StepKey, 0);
        if (step >= 99) return;
        try { Run(step, t); }
        catch (System.Exception e) { Finish("ERROR " + e); }
    }

    static void Run(int step, float t)
    {
        switch (step)
        {
            case 0 when t > 7f:
            {
                Object.FindFirstObjectByType<WeatherSystem>()?.SetDebugWeather(WeatherType.Sunny);
                TimeManager.Instance?.SetClockSameDay(10, 0);
                int palms = WorldTree.Active.Count(w => w != null && w.name == "Kelapa Pantai");
                Log($"kelapa pantai jadi WorldTree: {palms}, WorldTree aktif total {WorldTree.Active.Count}");
                var manager = Object.FindObjectsByType<TerrainTreeManager>(FindObjectsSortMode.None).OrderByDescending(m => m.Records.Count).First();
                record = manager.Records.First(r => r.state == TreeGrowthState.Standing && r.worldPosition.y > 3f);
                Log($"pohon uji {record.id} @ {record.worldPosition}");
                Teleport(record.worldPosition + new Vector3(2.6f, 0f, -2.6f), record.worldPosition);
                Next(step);
                break;
            }
            case 1 when t > 11f:
            {
                var tree = record.activeObject;
                if (tree == null) { Finish("pohon tidak aktif setelah teleport"); return; }
                Log($"aktif: {tree.name} stage growth {tree.Progress.growth}, bisa ditebang {tree.GrownEnoughToChop}");
                Shot("1_pohon");
                ChopAll(tree, "pohon besar");
                Mark(t);
                Next(step);
                break;
            }
            case 2 when t > Marked() + 2.5f:
            {
                var tree = record.activeObject;
                Transform stump = tree != null ? tree.transform.Find("Stump_Runtime") : null;
                Bounds b = default;
                bool has = stump != null && stump.gameObject.activeInHierarchy &&
                           Bounds(stump.GetComponentsInChildren<Renderer>(), out b);
                Log($"kayu dari pohon besar: {tree?.LastWoodDrop}, kayu di tas: {string.Join(", ", Object.FindFirstObjectByType<Inventory>().slots.Where(s => s != null && s.item != null && s.item.countsAs != null).Select(s => s.item.itemName + " x" + s.count))}, kayu tergeletak: {Object.FindObjectsByType<WorldItemPickup>(FindObjectsSortMode.None).Length}");
                Log($"setelah roboh: state {tree?.GrowthState}, tunggul tampil {has}, ukuran {(has ? b.size.ToString("F2") : "-")}, dasar y {(has ? b.min.y - tree.transform.position.y : 0):F2}");
                Shot("2_tunggul");
                Mark(t);
                SessionState.SetInt(StepKey, 20);
                break;
            }
            case 20 when t > Marked() + 1f:
            {
                var tree = record.activeObject;
                if (tree != null) ChopAll(tree, "tunggul besar");
                Log($"tunggul dikampak: state {tree?.GrowthState}, kayu tunggul {tree?.LastWoodDrop}, respawnDay {tree?.RespawnDay}, hari ini {TimeManager.Instance?.day}");
                TimeManager.Instance?.AdvanceToNextDay();
                Mark(t);
                SessionState.SetInt(StepKey, 3);
                break;
            }
            case 3 when t > Marked() + 3f:
            {
                Log($"hari berikut ({TimeManager.Instance?.day}): state {record.state}, growth {record.progress?.growth}, aktif {(record.activeObject != null)}");
                if (record.activeObject != null) Log($"  bisa ditebang saat kecil: {record.activeObject.GrownEnoughToChop}");
                Teleport(record.worldPosition + new Vector3(2.6f, 0f, -2.6f), record.worldPosition);
                Mark(t);
                Next(step);
                break;
            }
            case 4 when t > Marked() + 2f:
                Shot("3_tunas_kecil");
                SetGrowth(30f);
                Mark(t);
                Next(step);
                break;
            case 5 when t > Marked() + 1f:
                Log($"growth 30: bisa ditebang {record.activeObject?.GrownEnoughToChop}");
                Shot("4_sedang");
                ChopAll(record.activeObject, "pohon sedang");
                Mark(t);
                Next(step);
                break;
            case 6 when t > Marked() + 2.5f:
            {
                { var m = record.activeObject; Log($"kayu dari pohon sedang: {m.LastWoodDrop}, state {m.GrowthState}"); ChopAll(m, "tunggul sedang"); Log($"kayu tunggul sedang: {m.LastWoodDrop}, state {m.GrowthState}"); }
                Vector3 here = record.worldPosition;
                coconut = WorldTree.Active.Where(w => w != null && w.name == "Kelapa Pantai")
                    .OrderBy(w => (w.transform.position - here).sqrMagnitude).FirstOrDefault();
                if (coconut == null) { Finish("tidak ada kelapa pantai"); return; }
                Log($"kelapa uji @ {coconut.transform.position}, state {coconut.GrowthState}, bisa ditebang {coconut.GrownEnoughToChop}");
                Teleport(coconut.transform.position + new Vector3(3f, 0f, -3f), coconut.transform.position);
                Mark(t);
                Next(step);
                break;
            }
            case 7 when t > Marked() + 2.5f:
                Shot("6_kelapa");
                for (int i = 0; i < 30 && coconut.GrowthState == TreeGrowthState.Standing && !coconut.IsTransitioning; i++) coconut.Chop(5);
                Mark(t);
                Next(step);
                break;
            case 8 when t > Marked() + 2.5f:
                Log($"kelapa setelah roboh: state {coconut.GrowthState}");
                Shot("7_kelapa_tunggul");
                Mark(t);
                Next(step);
                break;
            case 9 when t > Marked() + 1f:
                Finish("selesai");
                break;
        }
    }

    static void SetGrowth(float growth)
    {
        if (record.progress != null) record.progress.growth = growth;
        if (record.activeObject != null)
        {
            record.activeObject.Progress.growth = growth;
            record.activeObject.RefreshGrowthVisual();
        }
    }

    static void Teleport(Vector3 to, Vector3 look)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (Physics.Raycast(to + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) to = hit.point + Vector3.up * .05f;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = to;
        if (controller != null) controller.enabled = true;
        player.FaceTowardsInteraction(look);
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
    }

    static bool Bounds(Renderer[] renderers, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in renderers) { if (!any) b = r.bounds; else b.Encapsulate(r.bounds); any = true; }
        return any;
    }

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"ujipohon_{name}.png"));
        Log($"{name} @ {Time.time:0.0}");
    }

    static void Finish(string note)
    {
        Log(note + "\nDONE");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Mark(float t) => SessionState.SetFloat(StepKey + ".mark", t);
    static float Marked() => SessionState.GetFloat(StepKey + ".mark", 0f);
    // Logs the hits each axe level would need, then chops with a Lv.1 axe and counts the swings.
    static void ChopAll(WorldTree t, string label)
    {
        Log($"{label}: pukulan kapak Lv.1-5 = {string.Join("/", System.Linq.Enumerable.Range(1, 5).Select(l => t.ChopHitsRemaining(l)))}");
        var phase = t.GrowthState; int n = 0;
        while (n < 30 && t.GrowthState == phase && !t.IsTransitioning && t.Chop(1)) n++;
        Log($"{label}: tumbang dengan kapak Lv.1 dalam {n} pukulan");
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "ujipohon.txt"), line + "\n");
}
