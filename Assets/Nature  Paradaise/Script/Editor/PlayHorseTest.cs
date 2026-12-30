using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-teskuda" in Temp/WaterPreview: enters Play mode, puts a ridden horse on steep hillsides of Pulau C, rides off in
// eight directions from each and then gets off. Report: teskuda.txt (DONE at the end). Nothing is saved.
[InitializeOnLoad]
internal static class PlayHorseTest
{
    const string Key = "PlayHorseTest.On";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static string Report => Path.Combine(Folder, "teskuda.txt");
    static List<(Vector3 at, float slope)> spots;
    static PersonalAnimal horse;
    static int spot, way = -1;
    static float next, started;
    static readonly List<string> moved = new();
    // "kamera" in the request: one long ride over the meadow at normal speed, only to measure the picture.
    const string RideKey = "PlayHorseTest.Ride";
    static readonly List<float> rideNew = new(), rideOld = new(), rideSide = new(), rideTime = new();
    static float rideFrom, rideOldHeight, rideOldSpeed;

    static void Ride(PlayerController player)
    {
        if (rideFrom == 0f)
        {
            rideFrom = Time.time;
            Time.timeScale = 1f;
            horse.transform.position = spots[0].at;
            rideOldHeight = float.NaN;
        }
        Transform cam = Camera.main.transform;
        Vector3 f = cam.forward, r = cam.right; f.y = r.y = 0f;
        // A wide circle keeps the horse on the meadow.
        float t = Time.time - rideFrom;
        Vector3 to = Quaternion.Euler(0f, 60f + t * 40f, 0f) * Vector3.forward;
        player.SetMobileMovement(new Vector2(Vector3.Dot(to, r.normalized), Vector3.Dot(to, f.normalized)));
        float saddle = player.transform.position.y;
        player.SetMobileSprint(true);
        rideOldHeight = float.IsNaN(rideOldHeight) ? saddle : Mathf.SmoothDamp(rideOldHeight, saddle, ref rideOldSpeed, .15f, 60f, Time.deltaTime);
        if (t > 2f) { rideOld.Add(rideOldHeight); rideNew.Add(cam.GetComponent<TopDownCameraFollow>().Focus.y); rideSide.Add(saddle); rideTime.Add(t); }
        if (t < 16f) return;
        Write($"naik turun (mm): kamera lama {Shake(rideOld):0.0}, kamera baru {Shake(rideNew):0.0}, pelana {Shake(rideSide):0.0}; hentakan cepat: lama {Shake(rideOld, .12f):0.0}, baru {Shake(rideNew, .12f):0.0}; {rideNew.Count} frame, jarak {Flat(horse.transform.position - spots[0].at):0.0} m");
        End(player);
    }

    // How far the picture strays from its own path averaged over .6 s.
    static float Shake(List<float> v, float reach = .3f)
    {
        double sum = 0; int n = 0;
        for (int i = 0; i < v.Count; i++)
        {
            int a = i, b = i;
            while (a > 0 && rideTime[i] - rideTime[a] < reach) a--;
            while (b < v.Count - 1 && rideTime[b] - rideTime[i] < reach) b++;
            if (a == 0 || b == v.Count - 1) continue;
            // Against a straight line through the window: a steady climb is no shake.
            double mt = 0, mv = 0, tt = 0, tv = 0; int m = b - a + 1;
            for (int k = a; k <= b; k++) { mt += rideTime[k]; mv += v[k]; }
            mt /= m; mv /= m;
            for (int k = a; k <= b; k++) { tt += (rideTime[k] - mt) * (rideTime[k] - mt); tv += (rideTime[k] - mt) * (v[k] - mv); }
            double mean = mv + (tt > 0 ? tv / tt : 0) * (rideTime[i] - mt); sum += (v[i] - mean) * (v[i] - mean); n++;
        }
        return n == 0 ? 0f : (float)System.Math.Sqrt(sum / n) * 1000f;
    }
    // Steadiness while riding: jerk of the picture (screen-up movement that turns back within a frame or two).
    static float oldHeight, oldSpeed, oldLast, oldStep, shakeOld, lastHeight, lastStep, saddleLast, saddleStep, shakeCamera, shakeSaddle;
    static int shakeFrame, shakeCount;

    static void Steady(PlayerController player)
    {
        if (Time.frameCount == shakeFrame || Camera.main == null || horse == null || !horse.IsMounted || way < 1 || way > 7 || Time.time > next - .3f || Time.time < next - 1.2f) { lastStep = saddleStep = oldStep = float.NaN; oldHeight = float.NaN; oldSpeed = 0f; lastHeight = float.NaN; return; }
        shakeFrame = Time.frameCount;
        Transform cam = Camera.main.transform;
        float height = Vector3.Dot(cam.position, cam.up), saddle = Vector3.Dot(player.transform.position, cam.up);
        // The camera as it was: chasing the saddle itself, .15 s behind.
        oldHeight = float.IsNaN(oldHeight) ? saddle : Mathf.SmoothDamp(oldHeight, saddle, ref oldSpeed, .15f, 60f, Time.deltaTime);
        float dt = Mathf.Max(Time.deltaTime, .001f), step = (height - lastHeight) / dt, seat = (saddle - saddleLast) / dt, old = (oldHeight - oldLast) / dt;
        if (!float.IsNaN(lastStep) && !float.IsNaN(step)) { shakeCamera += Mathf.Abs(step - lastStep); shakeSaddle += Mathf.Abs(seat - saddleStep); shakeOld += float.IsNaN(oldStep) ? 0f : Mathf.Abs(old - oldStep); shakeCount++; }
        lastHeight = height; saddleLast = saddle; lastStep = step; saddleStep = seat; oldLast = oldHeight; oldStep = old;
    }

    // "pohon" in the request: gallops and jumps at trees from eight sides, then tries to ride away again.
    const string TreeKey = "PlayHorseTest.Tree";
    static List<WorldTree> trees;
    static int tree, side, stuckCount, highCount, tries;
    static float runFrom, highest, lastY, perch, perched;
    static string under;
    static Vector3 awayFrom;
    static bool leaving;

    static void Trees(PlayerController player)
    {
        if (trees == null)
        {
            Time.timeScale = 3f;
            trees = WorldTree.Active.Where(t => t != null && t.GrowthState == TreeGrowthState.Standing).OrderBy(t => (t.transform.position - horse.transform.position).sqrMagnitude).Take(7).ToList();
            Write($"{trees.Count} pohon"); side = -1;
            NextRun(player);
            return;
        }
        if (tree >= trees.Count) { Write($"nyangkut {stuckCount}/{tries}, naik ke atas pohon {highCount}/{tries}"); End(player); return; }
        float t = Time.time - runFrom;
        Vector3 at = horse.transform.position, to = trees[tree].transform.position - at;
        to.y = 0f;
        float over = at.y - FishingWaterSurface.GroundHeight(at);
        // On top of a tree means resting up there; the top of a jump passes in a moment.
        perch = over > .8f && Mathf.Abs(at.y - lastY) < .4f * Time.deltaTime ? perch + Time.deltaTime : 0f;
        perched = Mathf.Max(perched, perch);
        if (perch > .2f && under == null)
            under = string.Join(", ", Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.transform.IsChildOf(horse.transform) && !h.transform.IsChildOf(player.transform)).OrderBy(h => h.distance)
                .Select(h => $"{h.collider.name} ({h.collider.GetType().Name}, induk {h.transform.parent?.name}) y {h.point.y - at.y:0.00}")) + $" di {at}";
        lastY = at.y;
        if (!leaving)
        {
            Drive(player, Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward);
            // Jumps at different distances, again and again.
            if (to.magnitude < 1.3f + side % 4 * .7f) PersonalAnimal.DebugJump = true;
            if (t < 2.6f) return;
            leaving = true; runFrom = Time.time; awayFrom = at; highest = over;
            return;
        }
        // Back where it came from; a horse that is free covers metres in this time.
        Drive(player, Quaternion.Euler(0f, side * 45f + 180f, 0f) * Vector3.forward);
        if (t < 1.4f) return;
        float gone = Flat(at - awayFrom);
        tries++;
        if (perched > .2f) highCount++;
        if (gone < 1.5f || perched > .2f)
        {
            if (gone < 1.5f) stuckCount++;
            var box = trees[tree].GetComponent<Collider>().bounds;
            Write($"{trees[tree].name} sisi {side}: pergi {gone:0.0} m, di atas tanah {highest:0.0} m, bertengger {perched:0.00} s, batang {box.size}, di bawahnya {under}");
        }
        NextRun(player);
    }

    static void Drive(PlayerController player, Vector3 to)
    {
        Transform cam = Camera.main.transform;
        Vector3 f = cam.forward, r = cam.right; f.y = r.y = 0f;
        player.SetMobileMovement(new Vector2(Vector3.Dot(to, r.normalized), Vector3.Dot(to, f.normalized)));
        player.SetMobileSprint(true);
    }

    static void NextRun(PlayerController player)
    {
        for (int guard = 0; guard < 80; guard++)
        {
            if (++side >= 8) { side = 0; tree++; }
            if (tree >= trees.Count) return;
            Vector3 way = Quaternion.Euler(0f, side * 45f, 0f) * Vector3.forward, from = trees[tree].transform.position - way * 6f;
            from.y = FishingWaterSurface.GroundHeight(from);
            if (FishingWaterSurface.TrySample(from, out _, out _) || Mathf.Abs(from.y - trees[tree].transform.position.y) > 2f || Physics.CheckSphere(from + Vector3.up * 1.6f, 1f, ~(1 << horse.gameObject.layer | 1 << player.gameObject.layer), QueryTriggerInteraction.Ignore)) continue;
            horse.transform.position = from;
            runFrom = Time.time; leaving = false; perch = perched = 0f; under = null; lastY = from.y;
            return;
        }
    }

    static PlayHorseTest() => EditorApplication.update += Update;

    static void Write(string s) => File.AppendAllText(Report, s + "\n");

    static void Update()
    {
        string request = Path.Combine(Folder, "request-teskuda");
        if (!EditorApplication.isPlaying)
        {
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            SessionState.SetBool(RideKey, File.ReadAllText(request).Contains("kamera"));
            SessionState.SetBool(TreeKey, File.ReadAllText(request).Contains("pohon"));
            File.Delete(request); File.WriteAllText(Report, "");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (started == 0f) started = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - started < 9f || player == null) return;
        var transition = SceneTransitionManager.Instance;
        if (transition != null && (transition.IsInsideInterior || transition.IsTransitioning))
        {
            if (!transition.IsTransitioning) transition.FastTravelToWorld(new Vector3(20f, 80f, 860f), Quaternion.identity);
            return;
        }
        Steady(player);
        if (SessionState.GetBool(RideKey, false) && horse != null && horse.IsMounted && Time.time >= next) { Ride(player); return; }
        if (SessionState.GetBool(TreeKey, false) && horse != null && horse.IsMounted && Time.time >= next) { Trees(player); return; }
        if (Time.time < next) return;
        if (spots == null)
        {
            horse = Object.FindObjectsByType<PersonalAnimal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(p => p.Species == CompanionSpecies.Horse);
            if (horse == null) { Write("tidak ada kuda"); End(player); return; }
            Find();
            if (SessionState.GetBool(RideKey, false) || SessionState.GetBool(TreeKey, false))
            {
                var at = new Vector3(206f, 0f, 905f);
                at.y = FishingWaterSurface.GroundHeight(at);
                spots = new List<(Vector3, float)> { (at, 0f) };
            }
            if (spots.Count == 0) { Write("tidak ada lereng"); End(player); return; }
            // The player's own horse of the test session counts as tamed; this is not saved.
            var so = new SerializedObject(horse);
            so.FindProperty("tamed").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            Time.timeScale = 2f;
            Place(player);
            return;
        }
        if (!horse.IsMounted)
        {
            if (way == -1) { Write(horse.TryMount(player) ? "naik kuda" : "GAGAL naik kuda"); next = Time.time + 4f; way = 0; return; }
            // Off the horse again.
            Write($"lereng {spots[spot].slope:0} derajat di {spots[spot].at}: jarak per arah {string.Join(" ", moved)} | TURUN berhasil, pemain {(player.transform.position - horse.transform.position).magnitude:0.0} m dari kuda");
            if (++spot >= spots.Count) { End(player); return; }
            way = -1;
            Place(player);
            return;
        }
        if (way > 0) moved.Add(Flat(horse.transform.position - spots[spot].at).ToString("0.0"));
        if (way == 8)
        {
            horse.transform.position = spots[spot].at;
            player.SetMobileMovement(Vector2.zero);
            way = 9;
            next = Time.time + 1f;
            return;
        }
        if (way >= 9)
        {
            if (way == 9) horse.Dismount();
            if (++way > 12) { Write($"lereng {spots[spot].slope:0} derajat: jarak {string.Join(" ", moved)} | TIDAK BISA TURUN"); End(player); return; }
            next = Time.time + 3f;
            return;
        }
        horse.transform.position = spots[spot].at;
        float yaw = way * 45f;
        Vector3 to = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, f = Camera.main.transform.forward, r = Camera.main.transform.right;
        f.y = r.y = 0f;
        player.SetMobileMovement(new Vector2(Vector3.Dot(to, r.normalized), Vector3.Dot(to, f.normalized)));
        way++;
        next = Time.time + 1.6f;
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    static void Place(PlayerController player)
    {
        moved.Clear();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        horse.transform.position = spots[spot].at;
        player.transform.position = spots[spot].at + Vector3.up * .1f + Vector3.right;
        body.enabled = true;
        next = Time.time + .5f;
    }

    static void Find()
    {
        spots = new List<(Vector3, float)>();
        Terrain t = Terrain.activeTerrains.First(x => x.name == "Terrain_C");
        var random = new System.Random(4);
        for (int n = 0; n < 60000 && spots.Count < 4; n++)
        {
            float u = (float)random.NextDouble(), v = (float)random.NextDouble(), slope = t.terrainData.GetSteepness(u, v), goal = 38f + spots.Count * 6f;
            if (Mathf.Abs(slope - goal) > 2.5f) continue;
            Vector3 at = t.GetPosition() + new Vector3(u * t.terrainData.size.x, 0f, v * t.terrainData.size.z);
            at.y = t.SampleHeight(at) + t.GetPosition().y;
            if (at.y < 22f || FishingWaterSurface.TrySample(at, out _, out _) || Physics.CheckSphere(at + Vector3.up * 4f, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            spots.Add((at, slope));
        }
    }

    static void End(PlayerController player)
    {
        player.SetMobileMovement(Vector2.zero);
        Time.timeScale = 1f;
        if (shakeCount > 0) Write($"goyang per frame (m/s): titik pelana {shakeSaddle / shakeCount:0.000}, kamera lama {shakeOld / shakeCount:0.000}, kamera baru {shakeCamera / shakeCount:0.000}, {shakeCount} frame");
        Write("DONE");
        SessionState.SetBool(Key, false);
        EditorApplication.ExitPlaymode();
    }
}
