using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-tesjalankaki" in Temp/WaterPreview: enters Play mode and really walks the player (through the mobile input)
// over the bridges, up the summit trail, up short banks and into deep water, and stands still on a slope.
// Optional lines in the request pick tests by name: jembatan, puncak, tebing, diam, air. Report: tesjalankaki.txt (DONE at the end).
[InitializeOnLoad]
internal static class PlayWalkTest
{
    const string Key = "PlayWalkTest.On", Pick = "PlayWalkTest.Pick";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static string Report => Path.Combine(Folder, "tesjalankaki.txt");

    sealed class Test { public string name; public List<Vector3> route; public float seconds; public bool still; }

    static List<Test> tests;
    static int index = -1, point;
    static float began, lastProgress, best, deepest, travelledUp, startTime;
    static Vector3 placedAt;
    static int shots;
    static readonly List<string> stuck = new();

    static PlayWalkTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-tesjalankaki");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
            {
                SessionState.SetString(Pick, File.ReadAllText(request));
                File.Delete(request);
                File.WriteAllText(Report, "");
                SessionState.SetBool(Key, true);
                EditorApplication.EnterPlaymode();
            }
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        var player = Object.FindFirstObjectByType<PlayerController>();
        float since = Time.realtimeSinceStartup;
        if (startTime == 0f) startTime = since;
        if (since - startTime < 9f || player == null) return;
        var transition = SceneTransitionManager.Instance;
        if (transition != null && transition.IsInsideInterior)
        {
            if (!transition.IsTransitioning) transition.FastTravelToWorld(new Vector3(20f, 80f, 860f), Quaternion.identity);
            return;
        }
        if (transition != null && transition.IsTransitioning) return;
        if (WildRoads.Plan == null) { if (since - startTime > 25f) End(player, "tidak ada rencana jalan"); return; }
        if (tests == null) { tests = Build(); Time.timeScale = 4f; Next(player); return; }
        if (index >= tests.Count) { End(player, "DONE"); return; }
        Step(player);
    }

    static void End(PlayerController player, string text)
    {
        player.SetMobileMovement(Vector2.zero);
        Time.timeScale = 1f;
        File.AppendAllText(Report, text + "\n");
        SessionState.SetBool(Key, false);
        EditorApplication.ExitPlaymode();
    }

    static float wounds;

    static void Next(PlayerController player)
    {
        index++;
        if (index >= tests.Count) return;
        Test t = tests[index];
        point = 1; deepest = wounds = 0f; stuck.Clear();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.position = t.route[0] + Vector3.up * .08f;
        controller.enabled = true;
        placedAt = t.route[0];
        began = lastProgress = Time.time; best = float.MaxValue;
        player.SetMobileMovement(Vector2.zero);
    }

    static void Step(PlayerController player)
    {
        Test t = tests[index];
        if (t.name == "goyang" && shots < 2 && Time.time - began > 1.4f + shots * .1f)
        {
            // The same moment twice: plants as they are, then with the touch switched off.
            var target = RenderTexture.GetTemporary(900, 600, 24);
            Camera eye = Camera.main;
            var go = new GameObject("Foto Goyang");
            var close = go.AddComponent<Camera>();
            close.CopyFrom(eye);
            close.orthographic = true; close.orthographicSize = 1.7f; close.targetTexture = target;
            go.transform.SetPositionAndRotation(player.transform.position + Vector3.up * .6f - eye.transform.forward * 20f, eye.transform.rotation);
            foreach (bool on in new[] { true, false })
            {
                Vector4[] keep = Shader.GetGlobalVectorArray("_NP_Touch");
                if (!on) Shader.SetGlobalVectorArray("_NP_Touch", new Vector4[7]);
                close.Render();
                if (!on) Shader.SetGlobalVectorArray("_NP_Touch", keep);
                RenderTexture.active = target;
                var image = new Texture2D(900, 600, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 900, 600), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, on ? "goyang_kena.png" : "goyang_mati.png"), image.EncodeToPNG());
                Object.Destroy(image);
            }
            RenderTexture.active = null;
            Object.Destroy(go);
            shots = 2;
        }
        // Wolves must not end the walk: every wound is healed and counted.
        var status = player.GetComponentInParent<PlayerStatusSystem>();
        if (status != null && status.Health < status.MaxHealth) { wounds += status.MaxHealth - status.Health; status.Heal(status.MaxHealth); }
        Vector3 at = player.transform.position;
        float age = Time.time - began;
        if (FishingWaterSurface.TrySample(at, out float water, out _)) deepest = Mathf.Max(deepest, water - at.y);
        if (age < .6f) { placedAt = at; return; }
        if (t.still)
        {
            if (age < t.seconds) return;
            Vector3 drift = at - placedAt;
            Write($"{t.name}: geser {new Vector2(drift.x, drift.z).magnitude:0.000} m, turun {-drift.y:0.000} m");
            Next(player);
            return;
        }
        Vector3 to = t.route[point] - at;
        to.y = 0f;
        if (to.magnitude < best - .1f) { best = to.magnitude; lastProgress = Time.time; }
        bool reached = to.magnitude < .45f;
        if (reached) { point++; best = float.MaxValue; lastProgress = Time.time; }
        else if (Time.time - lastProgress > 3f)
        {
            Write($"{t.name}: BERHENTI di {at} menuju titik {point}/{t.route.Count - 1} {t.route[point]} (sisa {to.magnitude:0.0} m) terhalang {Blocker(at, to)}, kedalaman terbesar {deepest:0.00}");
            Next(player);
            return;
        }
        if (point >= t.route.Count || age > t.seconds)
        {
            Write($"{t.name}: {(point >= t.route.Count ? "SAMPAI" : "WAKTU HABIS")} {age:0} s, tinggi {t.route[0].y:0.0} -> {at.y:0.0}, kedalaman terbesar {deepest:0.00}, luka digigit {wounds:0}");
            Next(player);
            return;
        }
        // Undo the camera turn so the stick points along the route.
        Transform cam = Camera.main.transform;
        Vector3 f = cam.forward, r = cam.right; f.y = r.y = 0f; f.Normalize(); r.Normalize();
        to.Normalize();
        player.SetMobileMovement(new Vector2(Vector3.Dot(to, r), Vector3.Dot(to, f)));
    }

    static string Blocker(Vector3 at, Vector3 to) => string.Join(", ", Physics.OverlapCapsule(at + Vector3.up * .3f + to.normalized * .35f, at + Vector3.up * 1.2f + to.normalized * .35f, .3f, ~(1 << 4), QueryTriggerInteraction.Ignore)
        .Where(c => c.GetComponentInParent<PlayerController>() == null).Select(c => c.transform.root.name + "/" + c.name + " [" + c.GetType().Name + "]").Distinct());

    static void Write(string line) => File.AppendAllText(Report, line + "\n");

    static Vector3 Ground(Vector2 p)
    {
        bool hit = Physics.Raycast(new Vector3(p.x, 300f, p.y), Vector3.down, out RaycastHit h, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        return new Vector3(p.x, hit ? h.point.y : 0f, p.y);
    }

    static bool Bare(Vector2 p, out Vector3 at)
    {
        bool hit = Physics.SphereCast(new Vector3(p.x, 300f, p.y), .35f, Vector3.down, out RaycastHit h, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        Physics.Raycast(new Vector3(p.x, 300f, p.y), Vector3.down, out RaycastHit g, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        at = g.point;
        return hit && h.collider is TerrainCollider && g.collider is TerrainCollider;
    }

    static List<Test> Build()
    {
        WildRoadPlan plan = WildRoads.Plan;
        string pick = SessionState.GetString(Pick, "").Trim();
        bool Wanted(string name) => pick.Length == 0 || pick.Contains(name);
        var list = new List<Test>();
        if (Wanted("jembatan"))
            for (int i = 0; i < plan.bridges.Count; i++)
            {
                WildRoadPlan.Bridge b = plan.bridges[i];
                Vector3 along = b.rotation * Vector3.right;
                var a = new Vector2(b.position.x, b.position.z);
                var d = new Vector2(along.x, along.z).normalized;
                float half = 9f * b.scale.x + 3.5f;
                list.Add(new Test { name = $"jembatan {i + 1}", seconds = 40f, route = new List<Vector3> { Ground(a - d * half), Ground(a), Ground(a + d * half) } });
                list.Add(new Test { name = $"jembatan {i + 1} balik", seconds = 40f, route = new List<Vector3> { Ground(a + d * half), Ground(a), Ground(a - d * half) } });
            }
        if (Wanted("curug"))
        {
            // From the foot of the hill path over the rope bridge to the summit trail, and back down.
            var way = Enumerable.Range(0, 13).Select(i => HighFalls.Footpath[96 - i * 8]).Select(p => new Vector2(p.x, p.z)).Append(new Vector2(20f, 12f)).Concat(new[] { new Vector2(0f, 12f), new Vector2(-17.5f, 12f), new Vector2(-23f, 12f), new Vector2(-30f, 10f) })
                .Select(p => { Vector3 w = HighFalls.World(p.x, 0f, p.y); return Ground(new Vector2(w.x, w.z)); }).ToList();
            way.Add(Ground(new Vector2(9f, 861f)));
            list.Add(new Test { name = "air terjun naik", seconds = 90f, route = way });
            list.Add(new Test { name = "air terjun turun", seconds = 90f, route = Enumerable.Reverse(way).ToList() });
        }
        if (Wanted("cabang"))
            {
                // From the coast road up the side way to the bridge, and from the junction down to the bench.
                List<Vector3> Way(params Vector2[] local) => local.Select(p => { Vector3 w = HighFalls.World(p.x, 0f, p.y); return Ground(new Vector2(w.x, w.z)); }).ToList();
                Vector2 On(int i) => new(HighFalls.Footpath[i].x, HighFalls.Footpath[i].z);
                list.Add(new Test { name = "cabang pantai", seconds = 45f, route = Way(new(63f, 23f), new(56f, 27f), new(51f, 30f), new(45f, 31.6f), On(54), On(46), On(38), On(30), On(22), On(12), On(0), new(20f, 12f)) });
                list.Add(new Test { name = "jalan ke bangku", seconds = 30f, route = Way(On(54), On(64), On(74), On(84), On(94), new(17f, 27f), new(12f, 27.2f)) });
            }
        if (Wanted("kubangan"))
        {
            // Into the plunge pool: the shallow edge must be reached and left again; the middle is too deep to stand in.
            Vector3 P(float x, float z) { Vector3 w = HighFalls.World(x, 0f, z); return Ground(new Vector2(w.x, w.z)); }
            list.Add(new Test { name = "kolam tepi dan keluar", seconds = 14f, route = new List<Vector3> { P(10f, 21f), P(8f, 15.5f), P(10f, 21f) } });
            list.Add(new Test { name = "kolam ke tengah (harus berhenti sebatas leher)", seconds = 12f, route = new List<Vector3> { P(10f, 21f), P(4f, 9f) } });
        }
        if (Wanted("puncak") && plan.trail.Count > 2)
        {
            var up = plan.trail.Where((_, i) => i % 3 == 0).Select(v => new Vector3(v.x, v.y, v.z)).ToList();
            if (pick.Contains("puncak-atas")) up = up.Skip(up.Count - 8).ToList();
            list.Add(new Test { name = "puncak", seconds = 120f, route = up });
        }
        if (Wanted("goyang"))
        {
            // Through a wide patch of the meadow grass.
            var patch = plan.pieces.First(q => plan.models[q.model].prefab != null && plan.models[q.model].prefab.name == "TFP_Grass_Patch_06A" && (new Vector2(q.position.x, q.position.z) - plan.savannaCentre).magnitude < 50f).position;
            list.Insert(0, new Test { name = "goyang", seconds = 10f, route = new List<Vector3> { Ground(new Vector2(patch.x - 3f, patch.z)), Ground(new Vector2(patch.x + 6f, patch.z)) } });
        }
        var random = new System.Random(5);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        if (Wanted("tebing"))
        {
            // Short banks: steep, but with level ground below and above.
            int found = 0;
            for (int n = 0; n < 300000 && found < 6; n++)
            {
                var p = new Vector2(Next(-60f, 260f), Next(760f, 1230f));
                float yaw = Next(0f, 6.283f);
                var d = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
                float rise = Sample(p + d * .8f) - Sample(p - d * .8f);
                if (rise < .8f || rise > 1.3f) continue;
                if (Mathf.Abs(Sample(p - d * 3f) - Sample(p - d * .9f)) > .9f || Mathf.Abs(Sample(p + d * 3f) - Sample(p + d * .9f)) > .9f) continue;
                if (Enumerable.Range(-4, 9).Any(k => !Bare(p + d * (k * .75f), out _) || FishingWaterSurface.TrySample(Ground(p + d * (k * .75f)), out float w, out _) && w > Ground(p + d * (k * .75f)).y)) continue;
                found++;
                list.Add(new Test { name = $"tebing {rise:0.00} m di {p}", seconds = 14f, route = new List<Vector3> { Ground(p - d * 3f), Ground(p + d * 3f) } });
            }
            Write($"tebing pendek ditemukan {found}");
        }
        if (Wanted("diam"))
        {
            int found = 0;
            for (int n = 0; n < 60000 && found < 4; n++)
            {
                var p = new Vector2(Next(-60f, 260f), Next(760f, 1230f));
                float slope = Mathf.Atan(Mathf.Max(Mathf.Abs(Sample(p + Vector2.right * .5f) - Sample(p - Vector2.right * .5f)), Mathf.Abs(Sample(p + Vector2.up * .5f) - Sample(p - Vector2.up * .5f)))) * Mathf.Rad2Deg;
                if (slope < 34f + found * 7f || slope > 41f + found * 7f || !Bare(p, out Vector3 at)) continue;
                found++;
                list.Add(new Test { name = $"diam di lereng {slope:0} derajat", still = true, seconds = 4f, route = new List<Vector3> { at } });
            }
        }
        if (Wanted("air"))
        {
            int found = 0;
            for (int n = 0; n < 200000 && found < 5; n++)
            {
                var p = new Vector2(Next(-60f, 260f), Next(760f, 1230f));
                if (!Bare(p, out Vector3 deep) || !FishingWaterSurface.TrySample(deep, out float w, out FishingWaterType type) || w - deep.y < 1.1f) continue;
                float yaw = Next(0f, 6.283f);
                var d = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
                Vector2 shore = p + d * Next(3f, 14f);
                if (!Bare(shore, out Vector3 dry) || FishingWaterSurface.TrySample(dry, out float w2, out _) && w2 > dry.y - .1f || dry.y - w > 2.5f) continue;
                if (list.Any(t => (t.route[0] - dry).sqrMagnitude < 900f)) continue;
                found++;
                list.Add(new Test { name = $"air {type} dalam {w - deep.y:0.0} m", seconds = 9f, route = new List<Vector3> { dry, deep } });
                list.Add(new Test { name = $"tercebur {type}", still = true, seconds = 3f, route = new List<Vector3> { deep } });
            }
        }
        Write($"{list.Count} tes");
        return list;
    }

    static float Sample(Vector2 p)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 q = new Vector3(p.x, 0f, p.y) - t.GetPosition();
            if (q.x >= 0f && q.z >= 0f && q.x <= t.terrainData.size.x && q.z <= t.terrainData.size.z) return t.SampleHeight(new Vector3(p.x, 0f, p.y)) + t.GetPosition().y;
        }
        return -999f;
    }
}
