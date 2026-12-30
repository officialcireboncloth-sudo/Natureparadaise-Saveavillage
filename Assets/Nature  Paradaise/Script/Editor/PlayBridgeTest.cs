using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-tesjembatan" in Temp/WaterPreview: enters Play mode and goes over every bridge of the map. "periksa": feels along the
// deck in five lanes for steps, gaps and things in the way. "jalan" / "kuda" (+ optional part of a bridge name): really walks
// or rides over them, both ways, and times it against the open road. Report: tesjembatan.txt (DONE at the end). Saves nothing.
[InitializeOnLoad]
internal static class PlayBridgeTest
{
    const string Key = "PlayBridgeTest.On", Words = "PlayBridgeTest.Words";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static string Report => Path.Combine(Folder, "tesjembatan.txt");

    sealed class Span { public string name; public Vector3 centre, along; public float half, width; }
    sealed class Ride { public string name; public Vector3 from, to; }

    static float startTime, began, lastProgress, best, slowest, slowSince, wait;
    static Vector3 slowAt, before;
    static List<Ride> rides;
    static int index = -1;
    static bool horseback;
    static PersonalAnimal horse;

    static PlayBridgeTest() => EditorApplication.update += Update;
    static void Write(string s) => File.AppendAllText(Report, s + "\n");

    static void Update()
    {
        string request = Path.Combine(Folder, "request-tesjembatan");
        if (!EditorApplication.isPlaying)
        {
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            SessionState.SetString(Words, File.ReadAllText(request).Trim());
            File.Delete(request); File.WriteAllText(Report, "");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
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
        if (rides == null)
        {
            string words = SessionState.GetString(Words, "");
            List<Span> spans = Spans();
            string[] p = words.Split(new[] { ' ' }, 2);
            if (p.Length > 1) spans = spans.Where(s => p[1].Split('|').Any(q => s.name.Contains(q))).ToList();
            if (p[0] == "periksa" || p[0].Length == 0)
            {
                try { foreach (Span s in spans) Feel(s); } catch (System.Exception e) { Write(e.ToString()); }
                End(player);
                return;
            }
            horseback = p[0] == "kuda";
            rides = new List<Ride>();
            foreach (Span s in spans)
                foreach (float lane in horseback ? new[] { 0f } : new[] { 0f, .35f, -.35f })
                {
                    Vector3 side = Vector3.Cross(Vector3.up, s.along) * (lane * s.width);
                    float reach = s.half + 3f;
                    Vector3 a = Floor(s.centre - s.along * reach + side, s.centre.y), b = Floor(s.centre + s.along * reach + side, s.centre.y);
                    rides.Add(new Ride { name = $"{s.name} lajur {lane:0.00}", from = a, to = b });
                    rides.Add(new Ride { name = $"{s.name} lajur {lane:0.00} balik", from = b, to = a });
                }
            Time.timeScale = 4f;
            Next(player);
            return;
        }
        if (index >= rides.Count) { End(player); return; }
        Step(player);
    }

    static void End(PlayerController player)
    {
        player.SetMobileMovement(Vector2.zero);
        Time.timeScale = 1f;
        Write("DONE");
        SessionState.SetBool(Key, false);
        EditorApplication.ExitPlaymode();
    }

    // ---- The bridges ----

    static List<Span> Spans()
    {
        var found = new List<Span>();
        bool Named(Transform t) => t.name.StartsWith("Jembatan") || t.name.StartsWith("rope_bridge");
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(Named).OrderBy(t => t.name))
        {
            if (t.GetComponentsInChildren<Transform>().Any(c => c != t && Named(c) && c.GetComponentInChildren<MeshRenderer>() != null)) continue;
            var meshes = t.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).ToArray();
            if (meshes.Length == 0) continue;
            // The long horizontal direction of the whole thing, tried every five degrees.
            var points = meshes.SelectMany(m => Corners(m.sharedMesh.bounds).Select(m.transform.TransformPoint)).ToArray();
            float bestLength = -1f; Vector3 along = Vector3.right; Vector2 span = default, across = default;
            for (int d = 0; d < 180; d += 1)
            {
                Vector3 a = Quaternion.Euler(0f, d, 0f) * Vector3.right, w = Vector3.Cross(Vector3.up, a);
                float lo = points.Min(q => Vector3.Dot(q, a)), hi = points.Max(q => Vector3.Dot(q, a)), wl = points.Min(q => Vector3.Dot(q, w)), wh = points.Max(q => Vector3.Dot(q, w));
                float score = hi - lo - (wh - wl);
                if (score <= bestLength) continue;
                bestLength = score; along = a; span = new Vector2(lo, hi); across = new Vector2(wl, wh);
            }
            Vector3 centre = along * ((span.x + span.y) * .5f) + Vector3.Cross(Vector3.up, along) * ((across.x + across.y) * .5f);
            centre.y = points.Max(q => q.y);
            // The deck itself knows its direction better than the outline (piles and landings stick out).
            MeshFilter walk = meshes.FirstOrDefault(m => m.name == "Collider");
            bool rimba = t.Find("Lintasan 0") != null;
            if (walk != null || rimba)
            {
                Transform own = rimba ? t : walk.transform;
                Bounds b = rimba ? new Bounds(new Vector3(0f, 1f, 0f), new Vector3(17f, 2f, 5.4f)) : walk.sharedMesh.bounds;
                Vector3 sx = own.TransformVector(new Vector3(b.size.x, 0f, 0f)), sy = own.TransformVector(new Vector3(0f, b.size.y, 0f)), sz = own.TransformVector(new Vector3(0f, 0f, b.size.z));
                var axes = new[] { sx, sy, sz }.OrderByDescending(v => new Vector2(v.x, v.z).magnitude).ToArray();
                along = new Vector3(axes[0].x, 0f, axes[0].z).normalized;
                centre = own.TransformPoint(b.center); centre.y = points.Max(q => q.y);
                span = new Vector2(0f, new Vector2(axes[0].x, axes[0].z).magnitude); across = new Vector2(0f, new Vector2(axes[1].x, axes[1].z).magnitude);
            }
            string parent = t.parent != null ? t.parent.name + "/" : "";
            found.Add(new Span { name = $"{parent}{t.name} ({centre.x:0},{centre.z:0})", centre = centre, along = along, half = (span.y - span.x) * .5f, width = across.y - across.x });
        }
        return found;
    }

    static IEnumerable<Vector3> Corners(Bounds b)
    {
        for (int i = 0; i < 8; i++) yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
    }

    static bool Solid(Collider c) => c is not CharacterController && c.GetComponentInParent<PlayerController>() == null && c.GetComponentInParent<PersonalAnimal>() == null;

    static Vector3 Floor(Vector3 at, float top)
    {
        var hits = Physics.RaycastAll(new Vector3(at.x, top + 6f, at.z), Vector3.down, 60f, ~(1 << 4), QueryTriggerInteraction.Ignore).Where(h => Solid(h.collider)).OrderBy(h => h.distance).ToArray();
        at.y = hits.Length > 0 ? hits[0].point.y : top;
        return at;
    }

    static float Ground(Vector3 at)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 q = at - t.GetPosition();
            if (q.x >= 0f && q.z >= 0f && q.x <= t.terrainData.size.x && q.z <= t.terrainData.size.z) return t.SampleHeight(at) + t.GetPosition().y;
        }
        return -99f;
    }

    static void Feel(Span s)
    {
        var text = new StringBuilder();
        text.AppendLine($"== {s.name} pusat {s.centre} arah {s.along} panjang {s.half * 2f:0.0} lebar {s.width:0.0}");
        foreach (float lane in new[] { 0f, .2f, -.2f, .35f, -.35f })
        {
            Vector3 side = Vector3.Cross(Vector3.up, s.along) * (lane * s.width);
            float reach = s.half + 3f;
            float y = Floor(s.centre - s.along * reach + side, s.centre.y).y, first = y;
            var notes = new List<string>();
            float skip = -99f;
            for (float d = -reach; d <= reach; d += .1f)
            {
                Vector3 p = s.centre + s.along * d + side;
                // What the feet find next: up to a high step above, or down.
                bool any = false; RaycastHit floor = default; float near = 99f;
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, y + 1.1f, p.z), Vector3.down, 6f, ~(1 << 4), QueryTriggerInteraction.Ignore))
                    if (Solid(h.collider) && h.distance < near) { near = h.distance; floor = h; any = true; }
                if (!any) { if (d > skip) { notes.Add($"{d:0.0} m: TIDAK ADA LANTAI"); skip = d + 1f; } continue; }
                float rise = floor.point.y - y, slope = Vector3.Angle(floor.normal, Vector3.up);
                if ((Mathf.Abs(rise) > .2f || slope > 48f) && d > skip) { notes.Add($"{d:0.0} m: naik {rise:0.00}, miring {slope:0} [{floor.collider.name} {floor.collider.GetType().Name}]"); skip = d + .5f; }
                y = floor.point.y;
                Vector3 foot = new Vector3(p.x, y, p.z);
                var wall = Physics.OverlapCapsule(foot + Vector3.up * .5f, foot + Vector3.up * 1.26f, .23f, ~(1 << 4), QueryTriggerInteraction.Ignore).FirstOrDefault(c => Solid(c) && c is not TerrainCollider);
                if (wall != null && d > skip) { notes.Add($"{d:0.0} m: TERHALANG {wall.transform.parent?.name}/{wall.name} [{wall.GetType().Name}]"); skip = d + 1f; }
            }
            text.AppendLine($"  lajur {lane * s.width:0.0} m: {first:0.0} -> {y:0.0} | {(notes.Count == 0 ? "mulus" : string.Join("; ", notes.Take(5)))}");
        }
        // How each end meets the land: deck height inside, bare ground outside.
        foreach (int end in new[] { -1, 1 })
        {
            Vector3 P(float d) => s.centre + s.along * (end * (s.half + d));
            text.Append($"  ujung {end}: lantai {string.Join(" ", new[] { -2f, -1f, -.5f, -.1f }.Select(d => Floor(P(d), s.centre.y).y.ToString("0.0")))} | tanah {string.Join(" ", new[] { -1f, 0f, .5f, 1f, 2f, 3f, 4f, 6f, 8f, 10f }.Select(d => Ground(P(d)).ToString("0.0")))}\n");
        }
        Write(text.ToString().TrimEnd());
    }

    // ---- Really going over ----

    static void Next(PlayerController player)
    {
        index++;
        if (index >= rides.Count) return;
        // Always by day: many crossings in a row last into the night, when the player grows tired and falls asleep.
        TimeManager.Instance?.SetClockSameDay(10, 0);
        Ride r = rides[index];
        player.SetMobileMovement(Vector2.zero);
        if (horseback)
        {
            horse ??= Object.FindObjectsByType<PersonalAnimal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(p => p.Species == CompanionSpecies.Horse);
            if (horse == null) { Write("tidak ada kuda"); index = rides.Count; return; }
            horse.transform.position = r.from;
            if (!horse.IsMounted)
            {
                var so = new SerializedObject(horse); so.FindProperty("tamed").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
                Put(player, r.from + Vector3.up * .1f);
                if (!horse.TryMount(player)) Write("GAGAL naik kuda");
                wait = Time.time + 5f;
            }
            else wait = Time.time + .5f;
        }
        else { Put(player, r.from + Vector3.up * .08f); wait = Time.time + .5f; }
        began = 0f;
    }

    static void Put(PlayerController player, Vector3 at)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false; player.transform.position = at; body.enabled = true;
    }

    static void Step(PlayerController player)
    {
        if (Time.time < wait) return;
        Ride r = rides[index];
        Vector3 at = horseback ? horse.transform.position : player.transform.position;
        if (began == 0f) { began = lastProgress = slowSince = Time.time; best = float.MaxValue; slowest = 99f; before = at; }
        Vector3 to = r.to - at; to.y = 0f;
        if (to.magnitude < best - .1f) { best = to.magnitude; lastProgress = Time.time; }
        // The slowest half second on the way.
        if (Time.time - slowSince > .5f)
        {
            float speed = new Vector2(at.x - before.x, at.z - before.z).magnitude / (Time.time - slowSince);
            if (Time.time - began > 1.6f && speed < slowest) { slowest = speed; slowAt = at; }
            before = at; slowSince = Time.time;
        }
        float length = new Vector2(r.to.x - r.from.x, r.to.z - r.from.z).magnitude;
        bool there = to.magnitude < .8f, stuck = Time.time - lastProgress > 2.5f;
        if (there || stuck)
        {
            float d = Vector3.Dot(slowAt - (r.from + r.to) * .5f, (r.to - r.from).normalized);
            Write($"{r.name}: {(there ? "SAMPAI" : $"MACET di {at} (sisa {to.magnitude:0.0} m) {Around(at, to)}")} {Time.time - began:0.0} s, {length / (Time.time - began):0.0} m/s, paling lambat {slowest:0.0} m/s di {d:0.0} m dari tengah");
            Next(player);
            return;
        }
        Transform cam = Camera.main.transform;
        Vector3 f = cam.forward, q = cam.right; f.y = q.y = 0f; f.Normalize(); q.Normalize();
        to.Normalize();
        player.SetMobileMovement(new Vector2(Vector3.Dot(to, q), Vector3.Dot(to, f)));
    }

    static string Around(Vector3 at, Vector3 to) => "terhalang " + string.Join(", ", Physics.OverlapCapsule(at + Vector3.up * .35f + to.normalized * .45f, at + Vector3.up * 1.2f + to.normalized * .45f, .35f, ~(1 << 4), QueryTriggerInteraction.Ignore)
        .Where(Solid).Select(c => c.transform.parent?.name + "/" + c.name + " [" + c.GetType().Name + "]").Distinct().Take(4));
}
