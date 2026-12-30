using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-tesinjak" in Temp/WaterPreview: enters Play mode and walks the player over the banks of the rivers, lakes and the sea of
// every island, straight through the water where it is shallow. Measures how far the shoes are below the drawn ground
// and how deep the body is in the water. Report: tesinjak.txt; photos of the worst spots. Saves nothing.
[InitializeOnLoad]
internal static class PlaySinkTest
{
    const string Key = "PlaySinkTest.On", Words = "PlaySinkTest.Words";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static string Report => Path.Combine(Folder, "tesinjak.txt");
    static float startTime, began, sunk, deep;
    static Vector3 sunkAt, deepAt, dir;
    static string sunkOn;
    static List<(string name, Vector3 at, Vector3 dir)> walks;
    static readonly List<(string text, float sunk, float deep, Vector3 sunkAt, Vector3 deepAt)> results = new();
    static int index = -1;
    static Transform[] feet;
    // "kuda" in the request: the same on horseback, the sea too, starting with a horse that is mounted while it swims.
    static PersonalAnimal horse;
    static float mounting;
    static bool Riding => SessionState.GetString(Words, "").Contains("kuda");

    static PlaySinkTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-tesinjak");
        if (!EditorApplication.isPlaying)
        {
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            SessionState.SetString(Words, File.ReadAllText(request).Trim());
            File.Delete(request); File.WriteAllText(Report, "");
            SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (startTime == 0f) startTime = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - startTime < 9f || player == null) return;
        var transition = SceneTransitionManager.Instance;
        if (transition != null && (transition.IsInsideInterior || transition.IsTransitioning))
        {
            if (!transition.IsTransitioning) transition.FastTravelToWorld(new Vector3(20f, 80f, 860f), Quaternion.identity);
            return;
        }
        if (WildRoads.Plan == null) return;
        if (Riding && !Mounted(player)) return;
        if (walks == null)
        {
            walks = Find();
            File.AppendAllText(Report, walks.Count + " lintasan\n");
            var a = player.GetComponentInChildren<Animator>();
            var neck = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Neck) ?? a.GetBoneTransform(HumanBodyBones.Head) : a != null ? a.GetComponentsInChildren<Transform>().FirstOrDefault(b => b.name.ToLower().Contains("neck")) : null;
            var bodyNow = player.GetComponent<CharacterController>();
            File.AppendAllText(Report, $"leher {(neck != null ? neck.position.y - player.transform.position.y : -1f):0.00} m dari kaki ({neck?.name}), tinggi badan {bodyNow.height * player.transform.lossyScale.y:0.00}, puncak {player.GetComponentsInChildren<SkinnedMeshRenderer>().Max(r => r.bounds.max.y) - player.transform.position.y:0.00}\n");
            feet = a != null && a.isHuman ? new[] { a.GetBoneTransform(HumanBodyBones.LeftToes) ?? a.GetBoneTransform(HumanBodyBones.LeftFoot), a.GetBoneTransform(HumanBodyBones.RightToes) ?? a.GetBoneTransform(HumanBodyBones.RightFoot) } : new Transform[0];
            Time.timeScale = 4f; Next(player);
            return;
        }
        if (index >= walks.Count) { End(player); return; }
        Vector3 at = Riding ? horse.transform.position : player.transform.position;
        float age = Time.time - began;
        if (age > .5f)
        {
            float ground = Drawn(at);
            // The root of the player against the drawn ground.
            if (ground - at.y > sunk) { sunk = ground - at.y; sunkAt = at; sunkOn = Under(at); }
            if (FishingWaterSurface.TrySample(at, out float water, out _) && water - at.y > deep) { deep = water - at.y; deepAt = at; }
        }
        if (age > 6f)
        {
            var w = walks[index];
            results.Add(($"{w.name} {w.at}", sunk, deep, sunkAt, deepAt));
            if (sunk > .06f) File.AppendAllText(Report, $"{w.name}: MASUK TANAH {sunk:0.00} m di {sunkAt} di atas {sunkOn}\n");
            if (deep > (Riding ? .75f : .55f)) File.AppendAllText(Report, $"{w.name}: AIR {deep:0.00} m di {deepAt}\n");
            Next(player);
            return;
        }
        Transform cam = Camera.main.transform;
        Vector3 f = cam.forward, r = cam.right; f.y = r.y = 0f; f.Normalize(); r.Normalize();
        player.SetMobileMovement(new Vector2(Vector3.Dot(dir, r), Vector3.Dot(dir, f)));
    }

    static bool Mounted(PlayerController player)
    {
        if (horse != null && horse.IsMounted && Time.time > mounting + 5f)
        {
            if (walks == null)
            {
                Vector3 now = horse.transform.position;
                bool wet = FishingWaterSurface.TrySample(now, out float w, out _);
                File.AppendAllText(Report, $"naik kuda yang berenang: sekarang di {now}, air {(wet ? w - now.y : 0f):0.00} m\n");
            }
            return true;
        }
        if (horse != null) { if (Time.time > mounting + 9f) { File.AppendAllText(Report, "GAGAL naik kuda\nDONE\n"); SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode(); } return false; }
        horse = Object.FindObjectsByType<PersonalAnimal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(p => p.Species == CompanionSpecies.Horse);
        if (horse == null) return false;
        var so = new SerializedObject(horse);
        so.FindProperty("tamed").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        // Water two to three metres deep, off the shore.
        Vector3 deepSpot = horse.transform.position;
        var random = new System.Random(7);
        foreach (Terrain t in Terrain.activeTerrains)
            for (int i = 0; i < 4000; i++)
            {
                Vector3 p = t.GetPosition() + new Vector3((float)random.NextDouble() * t.terrainData.size.x, 0f, (float)random.NextDouble() * t.terrainData.size.z);
                p.y = Drawn(p);
                if (!FishingWaterSurface.TrySample(p, out float w, out _) || w - p.y < 1.6f || w - p.y > 2.6f) continue;
                p.y = w - .55f; deepSpot = p; break;
            }
        var body = player.GetComponent<CharacterController>();
        horse.transform.position = deepSpot;
        body.enabled = false; player.transform.position = deepSpot + Vector3.right; body.enabled = true;
        File.AppendAllText(Report, $"kuda di air dalam {deepSpot}: naik {horse.TryMount(player)}\n");
        mounting = Time.time;
        return false;
    }

    static string Under(Vector3 at) => Physics.Raycast(at + Vector3.up * .3f, Vector3.down, out RaycastHit h, 2f, ~(1 << 4), QueryTriggerInteraction.Ignore) ? h.collider.name + $" ({h.point.y - at.y:0.00})" : "kosong";

    static void Next(PlayerController player)
    {
        index++;
        if (index >= walks.Count) return;
        var body = player.GetComponent<CharacterController>();
        if (Riding) horse.transform.position = walks[index].at;
        else { body.enabled = false; player.transform.position = walks[index].at + Vector3.up * .08f; body.enabled = true; }
        dir = walks[index].dir; began = Time.time; sunk = deep = 0f;
        player.SetMobileMovement(Vector2.zero);
    }

    static void End(PlayerController player)
    {
        player.SetMobileMovement(Vector2.zero); Time.timeScale = 1f;
        File.AppendAllText(Report, $"terdalam tanah {results.Max(r => r.sunk):0.00}, air {results.Max(r => r.deep):0.00}; masuk tanah {results.Count(r => r.sunk > .06f)}/{results.Count}, air lebih dari .55: {results.Count(r => r.deep > .55f)}\nDONE\n");
        SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
    }

    static float Drawn(Vector3 at)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 q = at - t.GetPosition();
            if (q.x >= 0f && q.z >= 0f && q.x <= t.terrainData.size.x && q.z <= t.terrainData.size.z) return t.SampleHeight(at) + t.GetPosition().y;
        }
        return -99f;
    }

    static List<(string, Vector3, Vector3)> Find()
    {
        var list = new List<(string, Vector3, Vector3)>();
        var random = new System.Random(4);
        int each = int.TryParse(SessionState.GetString(Words, "").Replace("kuda", "").Trim(), out int n) ? n : 10;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 o = t.GetPosition(), size = t.terrainData.size;
            int got = 0;
            for (int i = 0; i < 60000 && got < each; i++)
            {
                var p = new Vector3(o.x + (float)random.NextDouble() * size.x, 0f, o.z + (float)random.NextDouble() * size.z);
                p.y = Drawn(p);
                if (!FishingWaterSurface.TrySample(p, out float w, out FishingWaterType type) || type == FishingWaterType.Ocean && !Riding || w - p.y < .2f) continue;
                Vector3 d = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;
                // Start on dry land four metres back, then through the water.
                Vector3 s = p - d * 4f; s.y = Drawn(s);
                if (FishingWaterSurface.TrySample(s, out float w2, out _) && w2 > s.y - .05f || Mathf.Abs(s.y - w) > 1.6f || Physics.CheckSphere(s + Vector3.up * .9f, .4f, ~(1 << 4), QueryTriggerInteraction.Ignore)) continue;
                list.Add(($"{t.name} {type}", s, d)); got++;
            }
        }
        return list;
    }
}
