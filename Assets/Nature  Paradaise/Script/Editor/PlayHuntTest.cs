using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;

// "request-tesburu" in Temp/WaterPreview, one word per line: "senjata" (bow from above at a deer, all three weapons in third
// person at a boar, photos), "serigala" (packs of level 1 and 5 against a player who stands, runs and shoots back; damage and
// states are logged). Writes tesburu.txt and buru_*.png, leaves Play mode when done. The save is not written, and the
// camera setting is put back.
[InitializeOnLoad]
internal static class PlayHuntTest
{
    const string Key = "PlayHuntTest.Start", What = "PlayHuntTest.What";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static IEnumerator script;
    static float waitUntil;
    static int cameraBefore, errors;

    static PlayHuntTest() => EditorApplication.update += Update;

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "tesburu.txt"), line + "\n");
    static void Photo(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"buru_{name}.png"));

    static void Update()
    {
        string request = Path.Combine(Folder, "request-tesburu");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && SessionState.GetFloat(Key, -1f) < 0f)
            {
                SessionState.SetString(What, File.ReadAllText(request));
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "tesburu.txt"), "");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 1f && !EditorApplication.isPlayingOrWillChangePlaymode) SessionState.EraseFloat(Key);
            return;
        }
        if (SessionState.GetFloat(Key, -1f) != 1f) return;
        if (script == null)
        {
            script = Run(SessionState.GetString(What, ""));
            waitUntil = 0f;
            errors = 0;
            Application.logMessageReceived += Watch;
        }
        if (Time.unscaledTime < waitUntil) return;
        try
        {
            if (script.MoveNext()) { waitUntil = Time.unscaledTime + (script.Current is float f ? f : 0f); return; }
        }
        catch (System.Exception e) { Log("GAGAL " + e); }
        Application.logMessageReceived -= Watch;
        HuntingWeapons.DebugHold = HuntingWeapons.DebugFree = false;
        HuntingWeapons.DebugTarget = null;
        HuntingWeapons.DebugPointer = null;
        SessionState.SetBool(PhoneView.TestKey, false);
        Time.captureDeltaTime = 0f;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Look;
        GameplayUISettings.Current.cameraView = cameraBefore;
        Log($"exception {errors}\nDONE");
        script = null;
        SessionState.SetFloat(Key, 2f);
        EditorApplication.ExitPlaymode();
    }

    static void Watch(string message, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error) return;
        if (errors++ < 4) Log("ERROR " + message + " " + stack.Split('\n')[0]);
    }

    static bool SwampBank(out Vector3 bank, out Vector3 water)
    {
        bank = water = default;
        var areas = WetlandDecor.SwampAreas();
        if (areas.Count == 0) return false;
        Bounds swamp = areas[0];
        swamp.Expand(new Vector3(-24f, 0f, -24f));
        return WildlifePlayTest.FindBank(swamp, out bank, out water);
    }

    static Vector3 Ground(float x, float z) => new(x, FishingWaterSurface.GroundHeight(new Vector3(x, 0f, z)), z);

    static PlayerController player;
    static PlayerStatusSystem status;
    static TopDownCameraFollow follow;

    static void Put(Vector3 at, float yaw)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.SetPositionAndRotation(at + Vector3.up * .05f, Quaternion.Euler(0f, yaw, 0f));
        body.enabled = true;
        follow.SetTarget(follow.Target, true);
    }

    [System.Serializable] sealed class SaveDataProbe { public System.Collections.Generic.List<PersonalAnimalSaveData> list; }

    static Quarry Nearest(string name)
    {
        Quarry best = null; float least = float.MaxValue;
        foreach (Quarry q in Quarry.All)
        {
            if (q.Dead || !q.Name.Contains(name)) continue;
            float d = (q.Centre - player.transform.position).sqrMagnitude;
            if (d < least) { least = d; best = q; }
        }
        return best;
    }

    static Vector3 aside;
    // Draws, follows the animal while drawing, lets go. photo: taken at full draw.
    static IEnumerator Shot(string name, float seconds, string photo = null, bool look = false)
    {
        HuntingWeapons.DebugHold = true;
        float end = Time.time + seconds;
        bool taken = false;
        while (Time.time < end)
        {
            Quarry q = Nearest(name);
            if (q != null)
            {
                float reach = Vector3.Distance(q.Centre, player.transform.position);
                // Only what a player can do: put the cursor or the middle of the screen a little ahead of the animal.
                Vector3 spot = q.Centre + q.Velocity * reach / 28f + aside;
                Transform eye = Camera.main.transform;
                HuntingWeapons.DebugPointer = (Vector2)Camera.main.WorldToScreenPoint(spot);
                Vector3 to = spot - eye.position;
                if (look) follow.DebugLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
            }
            if (photo != null && !taken && Time.time > end - .12f) { taken = true; Photo(photo); }
            yield return 0f;
        }
        HuntingWeapons.DebugHold = false;
        yield return .5f;
    }

    static Vector3 PalmSpot()
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.GetComponent<WorldTree>() != null && t.name.StartsWith("Kelapa Pantai")) return Ground(t.position.x + 1f, t.position.z);
        return Ground(212f, 958f);
    }

    static Vector3 WetlandSpot()
    {
        Terrain t = System.Array.Find(Terrain.activeTerrains, x => x.name == "Terrain_C");
        var random = new System.Random(3);
        for (int i = 0; i < 60000; i++)
        {
            Vector3 p = t.GetPosition() + new Vector3((float)random.NextDouble() * t.terrainData.size.x, 0f, (float)random.NextDouble() * t.terrainData.size.z);
            p = Ground(p.x, p.z);
            if (WetlandDecor.InSwamp(p)) return p;
        }
        return Ground(212f, 958f);
    }

    static int slips, looks;
    // What the player's own camera draws: is the bow or slingshot in the left hand in every single picture?
    static void Look(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera != Camera.main || player == null || HuntingWeapons.Raised < .99f) return;
        GameObject held = player.GetComponent<PlayerHeldTools>().ActiveVisual;
        if (held == null || held.transform.Find("Nock") == null) return;
        looks++;
        foreach (Transform bone in player.GetComponentsInChildren<Transform>())
            if (bone.name.EndsWith("LeftHand") && Vector3.Distance(bone.position, held.transform.position) > .22f) slips++;
    }

    // Pictures of one movement next to each other: from the right side above, from behind the shoulder below.
    static IEnumerator Film(string name, float seconds, System.Action<float> act, System.Func<Transform> subject)
    {
        const int Columns = 10, Width = 190, Height = 250;
        var eye = new GameObject("Film").AddComponent<Camera>();
        eye.enabled = false;
        eye.fieldOfView = 30f;
        eye.nearClipPlane = .5f;
        var target = new RenderTexture(Width, Height, 24);
        eye.targetTexture = target;
        var sheet = new Texture2D(Width * Columns, Height * 2, TextureFormat.RGB24, false);
        float start = Time.time;
        int frame = -1;
        for (int i = 0; i < Columns;)
        {
            if (Time.frameCount == frame) { yield return 0f; continue; }
            frame = Time.frameCount;
            float t = Time.time - start;
            act?.Invoke(t);
            if (t >= seconds * i / (Columns - 1))
            {
                Transform body = subject();
                if (body == null) break;
                Vector3 middle = body.position + Vector3.up * .8f;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 from = side == 0 ? new Vector3(3.9f, .35f, .5f) : new Vector3(-2.2f, .9f, 3.2f);
                    eye.nearClipPlane = side == 0 ? 2.9f : .5f;
                    eye.transform.position = middle + from;
                    eye.transform.LookAt(middle);
                    eye.Render();
                    RenderTexture.active = target;
                    sheet.ReadPixels(new Rect(0, 0, Width, Height), i * Width, side == 0 ? Height : 0);
                    RenderTexture.active = null;
                }
                i++;
            }
            yield return 0f;
        }
        HuntingWeapons.DebugHold = false;
        sheet.Apply();
        Log($"{name}: pose lepas {slips} dari {looks} gambar kamera utama");
        slips = looks = 0;
        File.WriteAllBytes(Path.Combine(Folder, $"gerak_{name}.png"), sheet.EncodeToPNG());
        Object.Destroy(sheet);
        Object.Destroy(eye.gameObject);
        target.Release();
    }

    static IEnumerator Run(string what)
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Look;
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Look;
        slips = looks = 0;
        cameraBefore = GameplayUISettings.Current.cameraView;
        GameplayUISettings.Current.cameraView = 0;
        yield return 7f;
        Vector3 field = Ground(212f, 958f);
        var transition = SceneTransitionManager.Instance;
        for (int i = 0; i < 20 && transition != null && transition.IsInsideInterior; i++)
        {
            if (!transition.IsTransitioning) transition.FastTravelToWorld(Ground(212f, 958f) + Vector3.up * .1f, Quaternion.identity);
            yield return .5f;
        }
        yield return 3f;
        player = Object.FindFirstObjectByType<PlayerController>();
        status = player.GetComponent<PlayerStatusSystem>();
        follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        var hotbar = player.GetComponent<PlayerToolHotbar>();
        Object.FindFirstObjectByType<WeatherSystem>()?.SetDebugWeather(WeatherType.Sunny);
        TimeManager.Instance?.SetClockSameDay(10, 0);
        if (WorldMapUI.IsOpen) Object.FindFirstObjectByType<WorldMapUI>()?.SetOpen(false);
        field = Ground(212f, 958f);
        // An open, dry place near there.
        for (int i = 0; i < 40; i++)
        {
            Vector3 q = Ground(212f + (i % 7 - 3) * 9f, 958f + (i / 7 - 3) * 9f);
            bool open = !FishingWaterSurface.TrySample(q, out _, out _);
            open = open && Physics.OverlapSphere(q + Vector3.up * 1.6f, 1.4f, ~0, QueryTriggerInteraction.Ignore).Length == 0;
            for (int k = 0; k < 10 && open; k++)
            {
                Vector3 e = q + Quaternion.Euler(0f, k * 36f, 0f) * Vector3.forward * 9f;
                float g = FishingWaterSurface.GroundHeight(e);
                open = Mathf.Abs(g - q.y) < 1.6f && !FishingWaterSurface.TrySample(e, out _, out _) && !Physics.Linecast(q + Vector3.up, new Vector3(e.x, g + 1f, e.z), ~0, QueryTriggerInteraction.Ignore);
            }
            if (!open) continue;
            field = q;
            break;
        }
        WolfPack.DebugCalm = true;
        HuntingWeapons.DebugFree = true;
        Put(field, 0f);
        Log($"tempat {field}");
        yield return 1f;
        Object.FindFirstObjectByType<InventoryHotbarUI>()?.ClearSelection();

        if (what.Contains("gerak"))
        {
            // On the bare road, so the legs show.
            field = Ground(219.4f, 931f);
            Put(field, 0f);
            AmbientWildlife.DebugCalm = true;
            Time.captureDeltaTime = 1f / 40f;
            foreach (PlayerToolType kind in new[] { PlayerToolType.Bow, PlayerToolType.Slingshot, PlayerToolType.Spear })
            {
                hotbar.SelectTool(kind);
                HuntingWeapons.DebugTarget = field + new Vector3(0f, 1f, 14f);
                yield return .4f;
                var film = Film(kind.ToString(), 1.9f, t => HuntingWeapons.DebugHold = t is > .1f and < 1.15f, () => player.transform);
                while (film.MoveNext()) yield return film.Current;
            }
            for (int i = 0; i < 200 && HuntingWeapons.SpearAway; i++)
            {
                hotbar.SelectTool(PlayerToolType.Spear);
                Put(field + new Vector3(0f, 0f, Mathf.Min(i * .4f, 26f)), 0f);
                yield return .02f;
            }
            Put(field, 0f);
            yield return .3f;
            var stab = Film("Tusuk", .75f, t => HuntingWeapons.DebugHold = t is > .02f and < .1f, () => player.transform);
            while (stab.MoveNext()) yield return stab.Current;
            WolfPack.DebugCalm = false;
            WolfPack.DebugSpawn(field + new Vector3(0f, 0f, 6f), 1, 3);
            for (int i = 0; i < 400 && !WolfPack.DebugReport().Contains("Crouch"); i++) yield return .02f;
            var leap = Film("Serigala", 1.9f, null, () => WolfPack.DebugNearest());
            while (leap.MoveNext()) yield return leap.Current;
            WolfPack.DebugCalm = true;
            Put(field, 0f);
            status.Heal(300f);
            HostileWildlife.DebugSpawn(true, field + new Vector3(0f, 0f, 8f), 180f);
            yield return .1f;
            Quarry boar = Nearest("Babi");
            var charge = Film("Babi", 4.2f, null, () => boar?.Root);
            while (charge.MoveNext()) yield return charge.Current;
            AmbientWildlife.DebugCalm = false;
            AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(0f, 0f, 5f), 90f);
            yield return .05f;
            Quarry stag = Nearest("Rusa");
            var flight = Film("Rusa", 2.2f, null, () => stag?.Root);
            while (flight.MoveNext()) yield return flight.Current;
            Time.captureDeltaTime = 0f;
        }

        if (what.Contains("pohon"))
        {
            // Behind one tree of every kind near here, on the beach too: is the player visible, and how does the crown look?
            AmbientWildlife.DebugCalm = true;
            foreach (var manager in Object.FindObjectsByType<TerrainTreeManager>(FindObjectsSortMode.None))
                foreach (var tree in manager.GetComponent<Terrain>().terrainData.treePrototypes)
                    if (tree.prefab != null && !tree.prefab.name.Contains("Grass") && !manager.Handles(tree.prefab)) Log($"tidak ditangani: {manager.name} {tree.prefab.name} tinggi {tree.prefab.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.y:0.0}, {System.Array.FindAll(manager.GetComponent<Terrain>().terrainData.treeInstances, i => manager.GetComponent<Terrain>().terrainData.treePrototypes[i.prototypeIndex].prefab == tree.prefab).Length} buah");
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int part = 0; part < 3; part++)
            {
                Vector3 spot = part == 0 ? field : part == 1 ? PalmSpot() : Vector3.zero;
                if (part == 2)
                {
                    // The mangroves of the swamp stand only around the player.
                    Vector3 swamp = WildRoads.Plan != null ? WetlandSpot() : field;
                    Put(swamp, 0f);
                    yield return 2.5f;
                    float least = float.MaxValue;
                    foreach (var m in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    {
                        if (!(m.name.Contains("Bakau") || m.transform.parent != null && m.transform.parent.name.Contains("Bakau")) || m.bounds.size.y < 2.5f) continue;
                        float d = (m.bounds.center - swamp).sqrMagnitude;
                        if (d < least) { least = d; spot = Ground(m.bounds.center.x + 1f, m.bounds.center.z); }
                    }
                    Log($"bakau terdekat {Mathf.Sqrt(least):0.0} m");
                    if (least == float.MaxValue) break;
                    seen.Remove("Kelapa");
                }
                Put(spot, 0f);
                yield return 2f;
                Transform view = Camera.main.transform;
                var near = new System.Collections.Generic.List<Component>(WorldTree.Active);
                foreach (var body in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) if (body.GetComponentInParent<WorldTree>() == null) near.Add(body);
                foreach (var body in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if ((body.name.Contains("Bakau") || body.transform.parent != null && body.transform.parent.name.Contains("Bakau")) || body.sharedMaterial != null && body.sharedMaterial.name.EndsWith("Pohon")) near.Add(body.name.Contains("Pohon") || body.transform.parent == null || !body.transform.parent.name.Contains("Bakau") ? body.transform : body.transform.parent);
                foreach (Component tree in near)
                {
                    if (tree == null || seen.Count >= (part == 0 ? 5 : 9) || part == 2 && !tree.name.Contains("Bakau") || Vector3.Distance(tree.transform.position, spot) > 14f) continue;
                    var meshes = tree.GetComponentsInChildren<MeshRenderer>();
                    if (meshes.Length == 0) continue;
                    // One of every look: the kinds of forest trees share one definition.
                    string kind = tree.name.StartsWith("Kelapa") ? "Kelapa" : tree.name.Contains("Bakau") ? "Bakau" : meshes[0].GetComponent<MeshFilter>().sharedMesh.name;
                    if (seen.Contains(kind)) continue;
                    Bounds b = meshes[0].bounds;
                    foreach (var m in meshes) b.Encapsulate(m.bounds);
                    if (b.size.y < 2.5f || !System.Array.Exists(meshes, m => m.sharedMaterial != null && (m.sharedMaterial.HasProperty("_NP_Veil") || m.transform.root == tree.transform.root && tree.name.Contains("Bakau")))) continue;
                    seen.Add(kind);
                    Vector3 back = view.forward * ((b.center.y + b.extents.y * .3f - tree.transform.position.y) / -view.forward.y);
                    Vector3 at = b.center + Vector3.up * (b.extents.y * .3f) + back;
                    Put(Ground(at.x, at.z), 0f);
                    yield return 1f;
                    string mats = "";
                    foreach (var m in meshes) foreach (var s in m.sharedMaterials) if (s != null && !mats.Contains(s.shader.name)) mats += s.shader.name + (s.HasProperty("_NP_Veil") ? " ok; " : " TANPA; ");
                    Log($"{kind}: tinggi {b.size.y:0.0}, tembus {TreeVeil.Count}, pemain di layar {(Vector2)Camera.main.WorldToScreenPoint(player.transform.position)}, {mats}");
                    if (kind == "Bakau")
                        foreach (var m in tree.transform.parent.GetComponentsInChildren<MeshRenderer>())
                            if (m.transform.IsChildOf(tree.transform) || tree.transform.IsChildOf(m.transform.parent))
                                foreach (var s in m.sharedMaterials) if (s != null) Log($"   {m.name} {s.name} {s.shader.name} antre {s.renderQueue} alfa {(s.HasProperty("_NP_Veil") ? s.GetFloat("_NP_Veil") : s.HasProperty("_BaseColor") ? s.GetColor("_BaseColor").a : -1f):0.00}");
                    Photo("pohon_" + seen.Count);
                    yield return .3f;
                }
            }
        }

        if (what.Contains("mental"))
        {
            // Blows in vain: too weak, wrong tool. The tool must reach the forehead, birds must come and go, nothing may break.
            AmbientWildlife.DebugCalm = true;
            var tool = player.GetComponent<PlayerGatheringTool>();
            var hands = player.GetComponent<PlayerHeldTools>();
            status.SetToolLevel(PlayerToolType.Hammer, 1);
            WorldGatherable Rock(GatherableRockSize size) { foreach (WorldGatherable g in WorldGatherable.Active) if (g.Sized && g.RockSize == size && g.IsAvailable) return g; return null; }
            WorldGatherable large = Rock(GatherableRockSize.Large), small = Rock(GatherableRockSize.Small);
            WorldTree tree = null;
            float nearest = float.MaxValue;
            foreach (WorldTree candidate in WorldTree.Active)
            {
                float far = (candidate.transform.position - small.transform.position).magnitude;
                if (candidate.IsAvailable && candidate.GrownEnoughToChop && far < nearest) { nearest = far; tree = candidate; }
            }
            foreach (var (name, kind, thing) in new (string, PlayerToolType, Component)[] { ("palu_batu", PlayerToolType.Hammer, large), ("palu_pohon", PlayerToolType.Hammer, tree), ("kapak_batu", PlayerToolType.Axe, small) })
            {
                Vector3 at = thing is WorldGatherable g ? g.GetInteractionPoint(thing.transform.position + new Vector3(0f, .5f, -6f)) : thing.GetComponent<Collider>().ClosestPoint(thing.transform.position + new Vector3(0f, .6f, -6f));
                Put(Ground(at.x, at.z - .6f), 0f);
                hotbar.SelectTool(kind);
                yield return .5f;
                int Left() => thing is WorldGatherable r ? r.Durability : ((WorldTree)thing).Durability;
                int before = Left();
                float stamina = status.Stamina, start = Time.time;
                tool.SendMessage(kind == PlayerToolType.Hammer ? "UseHammer" : "UseAxe");
                for (float t = 0f; t < 3f && !tool.IsDizzy; t += .02f) yield return .02f;
                bool began = tool.IsDizzy;
                float from = Time.time, strike = kind == PlayerToolType.Hammer ? .68f : .42f;
                foreach (var (shot, when) in new[] { ("a", strike + .1f), ("b", strike + PlayerHeldTools.ReboundFlight + .03f), ("c", strike + 1.3f), ("d", strike + 2f) })
                {
                    while (Time.time < from + when) yield return .001f;
                    Photo($"mental_{name}_{shot}");
                }
                bool birds = DizzyBirds.Visible, locked = player.GetComponent<PlayerController>().IsMovementLocked;
                for (float t = 0f; t < 4f && tool.IsDizzy; t += .05f) yield return .05f;
                Log($"{name}: mental {began}, jarak ke dahi {hands.ReboundGap:0.00} m, burung {birds}, terkunci {locked}, lama {Time.time - from:0.0} s, selesai {!tool.IsDizzy}, burung hilang {!DizzyBirds.Visible}, bebas {!player.GetComponent<PlayerController>().IsMovementLocked}, sisa {before}->{Left()}, stamina {stamina:0.##}->{status.Stamina:0.##}");
                yield return .3f;
            }
            // Cut short in the middle: everything must be let go.
            Put(Ground(tree.transform.position.x, tree.GetComponent<Collider>().ClosestPoint(tree.transform.position + new Vector3(0f, .6f, -6f)).z - .6f), 0f);
            hotbar.SelectTool(PlayerToolType.Hammer);
            yield return .4f;
            tool.SendMessage("UseHammer");
            yield return 1.6f;
            bool was = DizzyBirds.Visible;
            tool.CancelAction();
            Log($"dibatalkan di tengah: burung {was}->{DizzyBirds.Visible}, bebas {!player.GetComponent<PlayerController>().IsMovementLocked}");
        }

        if (what.Contains("batu"))
        {
            // Every rock size with every hammer level that can break it: blows, stamina, stones; too weak; save and load.
            AmbientWildlife.DebugCalm = true;
            var bag = player.GetComponent<Inventory>();
            var stone = Resources.Load<ItemSO>("Items/Materials/Stone");
            var tool = player.GetComponent<PlayerGatheringTool>();
            int levelBefore = status.GetToolLevel(PlayerToolType.Hammer);
            hotbar.SelectTool(PlayerToolType.Hammer);
            var used = new System.Collections.Generic.HashSet<WorldGatherable>();
            int all = 0;
            foreach (WorldGatherable g in WorldGatherable.Active) if (g.Sized) all++;
            Log($"batu di pulau {all}");
            WorldGatherable broken = null;
            foreach (var (size, level) in new[] { (GatherableRockSize.Medium, 1), (GatherableRockSize.Large, 4), (GatherableRockSize.Small, 1), (GatherableRockSize.Small, 5), (GatherableRockSize.Medium, 3), (GatherableRockSize.Medium, 5), (GatherableRockSize.Large, 5) })
            {
                WorldGatherable rock = null;
                foreach (WorldGatherable g in WorldGatherable.Active) if (g.Sized && g.RockSize == size && g.IsAvailable && !used.Contains(g)) { rock = g; break; }
                used.Add(rock);
                status.SetToolLevel(PlayerToolType.Hammer, level);
                status.RestoreStamina(500f);
                Vector3 near = rock.GetInteractionPoint(rock.transform.position + new Vector3(0f, .5f, -6f));
                Put(Ground(near.x, near.z - .7f), 0f);
                yield return .4f;
                float stamina = status.Stamina;
                int stones = bag.GetCount(stone), blows = 0;
                bool allowed = level >= rock.MinimumHammerLevel;
                for (int i = 0; i < (allowed ? 12 : 1) && rock.IsAvailable; i++)
                {
                    int left = rock.Durability;
                    hotbar.SelectTool(PlayerToolType.Hammer);
                    tool.SendMessage("UseHammer");
                    for (float t = 0f; t < 2.6f && rock.Durability == left; t += .1f) yield return .1f;
                    if (rock.Durability != left) blows++;
                    if (i == 0 && allowed && level == 5) Photo("palu_" + size);
                    yield return .45f;
                }
                Log($"{ToolProgression.RockName(size)} palu Lv.{level}: pecah {!rock.IsAvailable}, pukulan {blows}, stamina -{stamina - status.Stamina:0.##}, batu +{bag.GetCount(stone) - stones}");
                if (!rock.IsAvailable) broken = rock;
            }
            var saved = WorldGatherable.CaptureAll();
            WorldGatherable.RestoreAll(saved);
            Log($"setelah simpan dan muat: tetap pecah {!broken.IsAvailable}, id {broken.Id}");
            // The blacksmith: Lv.1 to 5 with everything in the bag.
            SmithToolOffer offer = Resources.Load<BlacksmithCatalog>("Shops/Blacksmith Upgrades").tools.Find(t => t.item.equippedTool == PlayerToolType.Hammer);
            for (int level = 1; level < 5; level++)
            {
                BuildingLevelDefinition next = offer.Next(level);
                string cost = next == null ? "TIDAK ADA" : next.goldCost + " G";
                if (next != null) foreach (var part in BuildingCostUtility.Aggregate(next)) cost += $", {part.Value} {part.Key.itemName}";
                Log($"palu Lv.{level + 1}: {cost} | {ToolProgression.Describe(PlayerToolType.Hammer, level + 1)}");
            }
            status.SetToolLevel(PlayerToolType.Hammer, levelBefore);
        }

        if (what.Contains("tombak"))
        {
            // Real items: how many fit, one gone with every throw, picked up again, and the phone button.
            HuntingWeapons.DebugFree = false;
            var bag = player.GetComponent<Inventory>();
            ItemSO spear = HuntingItems.Load().spear;
            bag.Remove(spear, bag.GetCount(spear));
            bool first = bag.CanAdd(spear, 30), over = bag.CanAdd(spear, 31), added = bag.Add(spear, 2);
            Log($"tombak: muat 30 {first}, muat 31 {over}, tambah 2 {added}, jumlah {bag.GetCount(spear)}, harga {spear.buyPrice}");
            var bar = Object.FindFirstObjectByType<InventoryHotbarUI>();
            // Held from its real place in the hotbar, as a player does.
            int slot = -1;
            for (int i = 0; i < bag.HotbarSlotCount && slot < 0; i++) if (bag.GetSlot(i)?.item == spear) slot = i;
            if (slot < 0)
                for (int i = bag.HotbarSlotCount; i < bag.slots.Count && slot < 0; i++) if (bag.GetSlot(i)?.item == spear) { bag.SwapSlots(i, 7); slot = 7; }
            bar.SelectSlot(slot);
            yield return .2f;
            HuntingWeapons.DebugTarget = field + new Vector3(0f, .3f, 7f);
            for (int i = 0; i < 3; i++)
            {
                yield return .4f;
                HuntingWeapons.DebugHold = true;
                yield return .9f;
                if (i == 0) Photo("bidik_tombak");
                yield return .1f;
                HuntingWeapons.DebugHold = false;
                yield return 1.2f;
                Log($"lempar {i + 1}: sisa {bag.GetCount(spear)} | {HuntingWeapons.DebugReport}");
            }
            foreach (Transform thrown in GameObject.Find("Senjata Berburu").transform)
                if (thrown.name == "Tembakan Spear" && thrown.gameObject.activeSelf) { Log($"tergeletak di {thrown.position - field}"); Put(Ground(thrown.position.x, thrown.position.z), 0f); yield return .8f; }
            Log($"dipungut: {bag.GetCount(spear)} | {HuntingWeapons.DebugReport}");
            bool rest = bag.Add(spear, 28), full = bag.Add(spear, 1);
            Log($"tambah 28 {rest}, lalu 1 lagi {full}, jumlah {bag.GetCount(spear)}");
            Put(field, 0f);
            HuntingWeapons.DebugTarget = null;
            HuntingWeapons.DebugFree = true;
        }

        if (what.Contains("gaya"))
        {
            // How it looks: aiming at an animal and at the ground, half and full, the hit, the last hit; and what it costs.
            AmbientWildlife.DebugCalm = true;
            GameplayUISettings.Current.cameraView = 0;
            foreach (PlayerToolType kind in new[] { PlayerToolType.Bow, PlayerToolType.Slingshot, PlayerToolType.Spear })
            {
                Put(field, 0f);
                // The slingshot from behind the shoulder.
                GameplayUISettings.Current.cameraView = kind == PlayerToolType.Slingshot ? 1 : 0;
                hotbar.SelectTool(kind);
                HuntingWeapons.DebugFree = false;
                AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, kind == PlayerToolType.Slingshot ? field + new Vector3(0f, 0f, 7f) : field + new Vector3(3f, 0f, 4f), 60f);
                yield return .5f;
                Quarry q = Nearest("Rusa");
                // The bow shows the last hit, the others a hit that leaves some life.
                if (kind == PlayerToolType.Bow) typeof(Quarry).GetProperty("Health").SetValue(q, 5f);
                HuntingWeapons.DebugPointer = (Vector2)Camera.main.WorldToScreenPoint(field + new Vector3(-6f, .3f, 1f));
                status.RestoreStamina(500f);
                float before = status.Stamina, draw = kind == PlayerToolType.Spear ? 1.45f : kind == PlayerToolType.Bow ? 1f : .7f;
                HuntingWeapons.DebugHold = true; yield return draw * .6f; Photo($"gaya_{kind}_tanah");
                yield return draw * .4f + .15f;
                HuntingWeapons.DebugHold = false; yield return .24f; Photo($"gaya_{kind}_lepas"); yield return 1.1f;
                float full = before - status.Stamina;
                Log($"alat setelah menembak: {hotbar.SelectedTool}");
                hotbar.SelectTool(kind); yield return .4f;
                before = status.Stamina;
                HuntingWeapons.DebugHold = true; yield return .06f; HuntingWeapons.DebugHold = false; yield return 1.2f;
                Log($"{kind}: energi penuh {full:0.00}, ketuk {before - status.Stamina:0.00}");
                for (int shot = 0; shot < 4 && q != null && !q.Dead; shot++)
                {
                    hotbar.SelectTool(kind);
                    yield return .4f;
                    float health = q.Health, end = Time.time + draw + .1f;
                    bool taken = false;
                    HuntingWeapons.DebugHold = true;
                    while (Time.time < end + .6f && q.Health >= health)
                    {
                        HuntingWeapons.DebugPointer = (Vector2)Camera.main.WorldToScreenPoint(q.Centre);
                        HuntingWeapons.DebugHold = Time.time < end;
                        if (shot == 0 && !taken && Time.time > end - .06f) { taken = true; Photo($"gaya_{kind}_kunci"); }
                        yield return 0f;
                    }
                    if (shot == 0 || q.Dead) { yield return .03f; Photo($"gaya_{kind}_{(q.Dead ? "tumbang" : "kena")}"); Log($"{kind} kena: HP {q.Health}/{q.MaxHealth}, kilau {HuntEffects.Alive}"); }
                    yield return .13f;
                    if (shot == 0 || q.Dead) Photo($"gaya_{kind}_{(q.Dead ? "tumbang" : "kena")}2");
                    yield return .5f;
                    // The next one brings it down.
                    if (shot == 0 && !q.Dead && q.Health > 1f) q.Hit(q.Health - 1f, player.transform.position, q.Centre, false);
                    if (shot == 0) yield return .4f;
                }
                if (q != null && !q.Dead) q.Hit(9999f, player.transform.position, q.Centre, false);
                yield return .3f;
            }
            GameplayUISettings.Current.cameraView = 0;
            HuntingWeapons.DebugFree = true;
            HuntingWeapons.DebugPointer = null;
            foreach (string kind in new[] { "Bow", "Sling", "Throw", "Stab", "Hit", "HitStone", "HitSpear", "StickWood", "StoneClack", "Thud" }) for (int i = 1; i <= 3; i++) if (Resources.Load<AudioClip>($"Audio/Berburu/{kind} {i}") == null) Log($"suara {kind} {i} TIDAK ADA");
        }

        if (what.Contains("tas"))
        {
            // The hunting kit: there from the start, given once only, and again to an old save without it.
            var bag = player.GetComponent<Inventory>();
            HuntingItems kit = HuntingItems.Load();
            ItemSO bow = Resources.Load<ItemSO>("Items/Tools/Bow Tool"), sling = Resources.Load<ItemSO>("Items/Tools/Slingshot Tool");
            string Bag() => $"busur {bag.GetCount(bow)}, ketapel {bag.GetCount(sling)}, tombak {bag.GetCount(kit.spear)}, anak panah {bag.GetCount(kit.arrow)}, batu {bag.GetCount(kit.stone)}, diberi {bag.HasHuntingKit}, slot terpakai {bag.UsedSlots}/{bag.Capacity}";
            Log("awal: " + Bag());
            bag.Remove(kit.arrow, 25); bag.RestoreHuntingKit(true);
            Log("save yang sudah dapat, panah dipakai 25: " + Bag());
            bag.Remove(bow, 1); bag.RestoreHuntingKit(false);
            Log("save lama tanpa busur: " + Bag());
        }

        if (what.Contains("darah"))
        {
            // How many real shots each animal of level 1 takes, and the spear held too long.
            AmbientWildlife.DebugCalm = true;
            foreach (PlayerToolType kind in new[] { PlayerToolType.Bow, PlayerToolType.Slingshot, PlayerToolType.Spear })
                foreach (string name in new[] { "Rusa", "Babi", "Buaya" })
                {
                    Put(field, 0f);
                    hotbar.SelectTool(kind);
                    // One measured blow, then the count that follows from it: a wounded animal runs or attacks.
                    if (name == "Rusa") AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(0f, 0f, 5f), 90f);
                    else HostileWildlife.DebugSpawn(name == "Babi", field + new Vector3(0f, 0f, 5f), 90f, 1);
                    yield return .3f;
                    Quarry q = Nearest(name);
                    if (q == null) { Log(name + " tidak muncul"); continue; }
                    int blows = 0;
                    string each = "";
                    for (int i = 0; i < 6 && !q.Dead; i++)
                    {
                        float health = q.Health, end = Time.time + (kind == PlayerToolType.Spear ? 1.6f : kind == PlayerToolType.Bow ? 1f : .65f);
                        HuntingWeapons.DebugHold = true;
                        while (Time.time < end + .4f)
                        {
                            HuntingWeapons.DebugTarget = q.Centre + q.Velocity * .3f;
                            HuntingWeapons.DebugHold = Time.time < end;
                            if ((q.Centre - player.transform.position).magnitude > 9f) Put(Ground(q.Centre.x, q.Centre.z - 5f), 0f);
                            status.Heal(300f);
                            yield return 0f;
                        }
                        yield return .55f;
                        if (q.Health < health) { blows++; each += $" {health - q.Health:0}"; }
                    }
                    Log($"{kind} ke {q.Name} Lv.{q.Level} HP {q.MaxHealth}: kena {blows}x ({each.Trim()}), mati {q.Dead}");
                    if (!q.Dead) q.Hit(9999f, player.transform.position, q.Centre, false);
                    yield return .2f;
                }
            HuntingWeapons.DebugTarget = null;
        }

        if (what.Contains("klik"))
        {
            AmbientWildlife.DebugCalm = true;
            foreach (PlayerToolType kind in new[] { PlayerToolType.Bow, PlayerToolType.Slingshot, PlayerToolType.Spear })
                foreach (float hold in new[] { .08f, 1.25f })
                {
                    Put(field, 0f);
                    hotbar.SelectTool(kind);
                    AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(0f, 0f, kind == PlayerToolType.Spear && hold < .5f ? 1.3f : 6f), 90f);
                    yield return .4f;
                    Quarry q = Nearest("Rusa");
                    if (q == null) { Log("rusa tidak muncul"); continue; }
                    float health = q.Health;
                    HuntingWeapons.DebugHold = true;
                    float end = Time.time + hold;
                    bool photo = false;
                    while (Time.time < end + .45f)
                    {
                        HuntingWeapons.DebugPointer = (Vector2)Camera.main.WorldToScreenPoint(q.Centre);
                        HuntingWeapons.DebugHold = Time.time < end;
                        if (!photo && hold > 1f && Time.time > end - .15f) { photo = true; Photo($"bidik_{kind}"); }
                        yield return 0f;
                    }
                    yield return .8f;
                    Log($"{kind} {(hold < .5f ? "klik sekali" : "tahan penuh")}: luka {health - q.Health:0}");
                    if (!q.Dead) q.Hit(9999f, player.transform.position, q.Centre, false);
                    yield return .3f;
                }
            HuntingWeapons.DebugPointer = null;
            // The same as on a phone: the button, no cursor; a tap finds the animal in front.
            SessionState.SetBool(PhoneView.TestKey, true);
            hotbar.SelectTool(PlayerToolType.Bow);
            Put(field, 0f);
            AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(1.5f, 0f, 6f), 90f);
            yield return .5f;
            Quarry deer = Nearest("Rusa");
            float before = deer != null ? deer.Health : 0f;
            HuntingWeapons.DebugHold = true; yield return .08f; HuntingWeapons.DebugHold = false;
            yield return 1.2f;
            Log($"HP ketuk: luka {(deer != null ? before - deer.Health : -1f):0}");
            if (deer != null && !deer.Dead) deer.Hit(9999f, player.transform.position, deer.Centre, false);
            AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(1.5f, 0f, 6f), 90f);
            yield return .4f;
            deer = Nearest("Rusa");
            before = deer != null ? deer.Health : 0f;
            HuntingWeapons.DebugHold = true; yield return .7f; Photo("hp_tahan"); yield return .5f; HuntingWeapons.DebugHold = false;
            yield return .8f;
            Log($"HP tahan: luka {(deer != null ? before - deer.Health : -1f):0}");
            SessionState.SetBool(PhoneView.TestKey, false);
            if (deer != null && !deer.Dead) deer.Hit(9999f, player.transform.position, deer.Centre, false);
        }

        if (what.Contains("level"))
        {
            var random = new System.Random(5);
            string counts = "";
            var amount = new int[Quarry.MaxLevel + 1];
            for (int i = 0; i < 2000; i++) amount[Quarry.LevelAt(field, (float)random.NextDouble())]++;
            for (int i = 1; i <= Quarry.MaxLevel; i++) counts += $"{i}:{amount[i] / 20f:0.0}% ";
            Log("sebaran siang: " + counts);
        }

        if (what.Contains("buaya"))
        {
            if (!SwampBank(out Vector3 bank, out Vector3 water)) Log("tepi rawa tidak ada");
            else
            {
                hotbar.SelectTool(PlayerToolType.None);
                Vector3 dir = water - bank;
                dir.y = 0f;
                dir.Normalize();
                float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
                foreach (int level in new[] { 1, 15 })
                {
                    status.Heal(300f);
                    Put(bank, yaw);
                    yield return 2.5f;
                    Log($"buaya dibuat {HostileWildlife.DebugSpawn(false, bank + dir * 3.8f, yaw + 180f, level)} di rawa {WetlandDecor.InSwamp(bank)}");
                    yield return .1f;
                    Quarry croc = Nearest("Buaya");
                    if (croc == null) continue;
                    float health = status.Health, start = Time.time, last = Time.time, ran = 0f;
                    Vector3 from = croc.Root.position;
                    float farthest = 0f;
                    bool photo = false;
                    while (Time.time - start < 9f)
                    {
                        // Stands still first, then walks away from the water.
                        if (Time.time - start > 2f) { ran = Mathf.Min(9f, ran + 1.2f * (Time.time - last)); Vector3 p = bank - dir * ran; Put(Ground(p.x, p.z), yaw); }
                        last = Time.time;
                        farthest = Mathf.Max(farthest, Vector3.Distance(from, croc.Root.position));
                        if (!photo && status.Health < health) { photo = true; Photo("buaya_" + level); }
                        if (status.Health < 30f) { health += 100f - status.Health; status.Heal(300f); }
                        yield return 0f;
                    }
                    Log($"{croc.Name} Lv.{croc.Level} HP {croc.MaxHealth}: pemain kena {health - status.Health:0} HP, menjauh {farthest:0.0} m");
                    croc.Hit(9999f, player.transform.position, croc.Centre, false);
                    yield return .3f;
                }
            }
        }

        if (what.Contains("kejar"))
        {
            // The player runs off in a straight line at sprinting speed: who keeps up, and for how long?
            hotbar.SelectTool(PlayerToolType.None);
            Vector3 way = Vector3.forward;
            float dry = 0f;
            for (int k = 0; k < 36; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 10f, 0f) * Vector3.forward;
                float far = 0f, before = field.y;
                while (far < 90f)
                {
                    Vector3 p = field + dir * (far + 1f);
                    p.y = FishingWaterSurface.GroundHeight(p);
                    if (float.IsNegativeInfinity(p.y) || Mathf.Abs(p.y - before) > .7f || FishingWaterSurface.TrySample(p, out _, out _)) break;
                    before = p.y;
                    far++;
                }
                if (far > dry) { dry = far; way = dir; }
            }
            Log($"arah lari {way}, kering {dry} m");
            foreach (int level in new[] { 1, 8, 15 })
            {
                status.Heal(300f);
                Put(field, 0f);
                yield return .3f;
                HostileWildlife.DebugSpawn(true, field + new Vector3(0f, 0f, -6f), 0f, level);
                yield return .2f;
                Quarry boar = Nearest("Babi");
                if (boar == null) { Log("babi tidak muncul"); continue; }
                Vector3 from = boar.Root.position;
                float start = Time.time, health = status.Health, lost = -1f, last = Time.time, farthest = 0f;
                float ran = 0f;
                while (ran < dry && Time.time - start < 26f)
                {
                    ran += 3.4f * (Time.time - last);
                    last = Time.time;
                    Vector3 spot = field + way * ran;
                    Put(Ground(spot.x, spot.z), Quaternion.LookRotation(way).eulerAngles.y);
                    if (!boar.Roused && Time.time - start > lost + 3f && lost > 0f) break;
                    farthest = Mathf.Max(farthest, Vector3.Distance(from, boar.Root.position));
                    if (boar.Roused) lost = Time.time - start;
                    if (status.Health < 40f) { health += 100f - status.Health; status.Heal(300f); }
                    yield return 0f;
                }
                Log($"babi Lv.{boar.Level} {boar.Name} HP {boar.MaxHealth}: memburu sampai detik {lost:0.0}, menjauh {farthest:0} m dari tempatnya, pemain kena {health - status.Health:0} HP");
                boar.Hit(9999f, player.transform.position, boar.Centre, false);
                yield return .2f;
            }
        }

        if (what.Contains("anjing"))
        {
            PersonalAnimal dog = null;
            foreach (PersonalAnimal pet in PersonalAnimal.Active) if (pet.Species == CompanionSpecies.Dog) dog = pet;
            if (dog == null) Log("anjing tidak ada");
            else
            {
                Vector3 home = dog.transform.position;
                Log($"awal {dog.GuardReport} di {home}");
                foreach (bool help in new[] { false, true })
                {
                    status.Heal(300f);
                    Put(field, 0f);
                    if (help)
                    {
                        player.GetComponent<PlayerWhistle>().WhistleFor(dog);
                        for (int i = 0; i < 24 && Vector3.Distance(dog.transform.position, player.transform.position) > 5f; i++) yield return .5f;
                        Log($"dipanggil: jarak {Vector3.Distance(dog.transform.position, player.transform.position):0.0} m {dog.GuardReport}");
                    }
                    WolfPack.DebugCalm = true;
                    WolfPack.DebugSpawn(field + new Vector3(0f, 0f, 8f), 2, 5);
                    yield return .2f;
                    WolfPack.DebugCalm = false;
                    float health = status.Health, start = Time.time;
                    int lured = 0, looked = 0, photos = 0;
                    while (Time.time - start < 14f)
                    {
                        foreach (Quarry q in Quarry.All) if (q.Roused && !q.Dead) { looked++; if (q.Lured) lured++; }
                        if (help && lured > 0 && photos < 3 && Time.time - start > 3f + photos * 2.2f) Photo("anjing_" + ++photos);
                        if (status.Health < 30f) { health += 100f - status.Health; status.Heal(300f); }
                        yield return 0f;
                    }
                    Log($"serigala 14 detik, anjing {(help ? "ikut" : "tidak")}: pemain kehilangan {health - status.Health:0} HP, teralihkan {100f * lured / Mathf.Max(1, looked):0}% | {dog.GuardReport} | {WolfPack.DebugReport()}");
                    if (help) break;
                    foreach (Quarry q in new System.Collections.Generic.List<Quarry>(Quarry.All)) if (q.Name.Contains("Serigala")) q.Hit(9999f, player.transform.position, q.Centre, false);
                    yield return .5f;
                }
                // Hurt badly: home at once, deaf to the whistle, on its feet again after the medicine.
                dog.TakeBite(500f, dog.transform.position + dog.transform.forward);
                yield return .8f;
                Photo("anjing_sekarat");
                foreach (Quarry q in new System.Collections.Generic.List<Quarry>(Quarry.All)) if (q.Name.Contains("Serigala")) q.Hit(9999f, player.transform.position, q.Centre, false);
                WolfPack.DebugCalm = true;
                yield return 5f;
                Log($"sekarat: {dog.GuardReport}, jarak ke pemain {Vector3.Distance(dog.transform.position, player.transform.position):0} m");
                Log($"siulan dijawab: {player.GetComponent<PlayerWhistle>().WhistleFor(dog)}");
                var data = dog.Capture();
                dog.Restore(data);
                Log($"setelah simpan dan muat: {dog.GuardReport}");
                var bag = player.GetComponent<Inventory>();
                ItemSO medicine = AnimalCareCatalog.Load().Medicine(AnimalMedicineLevel.Basic);
                bag.Remove(medicine, bag.GetCount(medicine));
                status.Heal(300f);
                Vector3 side = dog.transform.position + new Vector3(1.1f, 0f, 0f);
                Put(side, -90f);
                yield return 1f;
                Photo("anjing_rumah");
                yield return .3f;
                CompanionCommandPanel.Show(dog, player);
                yield return .5f;
                Photo("panel_sekarat");
                yield return .4f;
                Object.FindFirstObjectByType<CompanionCommandPanel>()?.Close();
                Log($"tanpa obat: {dog.Treat(bag, out string none)} \"{none}\"");
                bag.Add(medicine, 1);
                Log($"dengan obat: {dog.Treat(bag, out string cured)} \"{cured}\" {dog.GuardReport}, sisa obat {bag.GetCount(medicine)}");
                yield return .4f;
                Log($"siulan dijawab: {player.GetComponent<PlayerWhistle>().WhistleFor(dog)} {dog.GuardReport}");
            }
        }

        if (what.Contains("jinak") || what.Contains("kawan"))
        {
            // Weak animals are nursed or ended; the nursed ones follow, fight, eat, go home, die and are saved.
            AmbientWildlife.DebugCalm = WolfPack.DebugCalm = true;
            var bag = player.GetComponent<Inventory>();
            var whistle = player.GetComponent<PlayerWhistle>();
            ItemSO meat = HuntingItems.Load().meat, cabbage = Resources.Load<ItemSO>("Items/Animal/Cabbage");
            var before = PersonalAnimal.CaptureAll();
            bag.Add(meat, 10); bag.Add(cabbage, 5);
            string Pets() { string s = ""; foreach (PersonalAnimal a in PersonalAnimal.Active) if (a.IsWildPet) s += $"[{a.KindLabel} {a.GuardReport} {Vector3.Distance(a.transform.position, player.transform.position):0} m] "; return s.Length > 0 ? s : "kosong"; }
            PersonalAnimal Pet(string name) { foreach (PersonalAnimal a in PersonalAnimal.Active) if (a.IsWildPet && a.DisplayName.Contains(name)) return a; return null; }
            IEnumerator Weaken(string name)
            {
                Quarry q = Nearest(name);
                if (q == null) { Log(name + " tidak ada"); yield break; }
                q.Hit(Mathf.Ceil(q.Health - q.MaxHealth * .3f), player.transform.position, q.Centre, false);
                yield return 1.6f;
                Log($"{name} Lv.{q.Level}: HP {q.Health:0}/{q.MaxHealth:0} lemah {q.Weak}, kartu {MercyPrompt.Visible}");
            }
            if (what.Contains("jinak"))
            {
                AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(1.6f, 0f, 1.2f), 200f);
                yield return .05f;
                var part = Weaken("Rusa"); while (part.MoveNext()) yield return part.Current;
                Log("rusa hanya buruan: " + Pets());
                WolfPack.DebugSpawn(field + new Vector3(-1.8f, 0f, 1.2f), 1, 6);
                yield return .05f;
                part = Weaken("Serigala"); while (part.MoveNext()) yield return part.Current;
                Photo("jinak_serigala"); yield return .4f;
                MercyPrompt.DebugNurse = true; yield return 1.1f; MercyPrompt.DebugNurse = false; yield return .5f;
                HostileWildlife.DebugSpawn(true, field + new Vector3(1.8f, 0f, -1.4f), 90f, 11);
                yield return .1f;
                part = Weaken("Babi"); while (part.MoveNext()) yield return part.Current;
                Photo("jinak_babi"); yield return .4f;
                MercyPrompt.DebugNurse = true; yield return 1.1f; MercyPrompt.DebugNurse = false; yield return .5f;
                WolfPack.DebugSpawn(field + new Vector3(0f, 0f, 2f), 1, 3);
                yield return .05f;
                part = Weaken("Serigala"); while (part.MoveNext()) yield return part.Current;
                MercyPrompt.DebugNurse = true; yield return 1.1f; MercyPrompt.DebugNurse = false; yield return .5f;
                Log("tiga dirawat: " + Pets() + $" daging {bag.GetCount(meat)} kubis {bag.GetCount(cabbage)}");
                HostileWildlife.DebugSpawn(true, player.transform.position + new Vector3(0f, 0f, 1.8f), 100f, 4);
                yield return .05f;
                part = Weaken("Babi"); while (part.MoveNext()) yield return part.Current;
                MercyPrompt.DebugNurse = true; yield return 1.1f; MercyPrompt.DebugNurse = false; yield return .3f;
                Photo("jinak_penuh"); yield return .4f;
                Log($"yang keempat: jumlah {PersonalAnimal.WildCount}");
                Quarry fourth = Nearest("Babi");
                MercyPrompt.DebugEnd = true; yield return .7f; MercyPrompt.DebugEnd = false;
                Log($"dihabisi: tumbang {(fourth != null ? fourth.Dead.ToString() : "-")}");
                // They keep up with the player.
                Put(field + new Vector3(0f, 0f, 9f), 0f); yield return 2.6f; Photo("jinak_ikut"); yield return .3f;
                Log("setelah pemain pindah 9 m: " + Pets());
                const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(PlayerWhistle).GetField("byTouch", Any).SetValue(whistle, true);
                typeof(PlayerWhistle).GetField("pressedAt", Any).SetValue(whistle, -1f);
                typeof(PlayerWhistle).GetMethod("OpenWheel", Any).Invoke(whistle, null);
                yield return .5f; Photo("jinak_panggil"); yield return .4f;
                typeof(PlayerWhistle).GetMethod("CloseWheel", Any).Invoke(whistle, null);
                typeof(PlayerWhistle).GetField("byTouch", Any).SetValue(whistle, false);
                CompanionCommandPanel.Show(Pet("Serigala"), player);
                yield return .5f; Photo("jinak_panel"); yield return .4f;
                Object.FindFirstObjectByType<CompanionCommandPanel>()?.Close();
                yield return .2f;
            }
            if (what.Contains("kawan"))
            {
                PersonalAnimal.RestoreAll(before);
                WolfPack.DebugSpawn(field + new Vector3(-1.8f, 0f, 1.2f), 1, 8);
                HostileWildlife.DebugSpawn(true, field + new Vector3(2f, 0f, 1.4f), 90f, 8);
                yield return .1f;
                var part = Weaken("Serigala"); while (part.MoveNext()) yield return part.Current;
                PersonalAnimal.Nurse(Nearest("Serigala"), player, out string one);
                part = Weaken("Babi"); while (part.MoveNext()) yield return part.Current;
                PersonalAnimal.Nurse(Nearest("Babi"), player, out string two);
                Log(one + " | " + two);
                PersonalAnimal wolf = Pet("Serigala"), boar = Pet("Babi");
                int meals = 0; while (wolf.Feed(bag, out string ate)) { meals++; Log($"makan ke-{meals}: {ate}"); }
                boar.Feed(bag, out string fed); Log("babi: " + fed);
                WolfPack.DebugSpawn(field + new Vector3(0f, 0f, 9f), 2, 5);
                yield return .2f;
                WolfPack.DebugCalm = false;
                float start = Time.time; int lured = 0, looked = 0, shots = 0;
                while (Time.time - start < 11f)
                {
                    foreach (Quarry q in Quarry.All) if (q.Roused && !q.Dead) { looked++; if (q.Lured) lured++; }
                    if (shots < 3 && Time.time - start > 3f + shots * 2.4f) Photo("kawan_" + ++shots);
                    if (status.Health < 30f) status.Heal(300f);
                    yield return 0f;
                }
                WolfPack.DebugCalm = true;
                Log($"bertarung 11 detik: teralihkan {100f * lured / Mathf.Max(1, looked):0}% | {Pets()} | {WolfPack.DebugReport()}");
                foreach (Quarry q in new System.Collections.Generic.List<Quarry>(Quarry.All)) if (!q.Dead) q.Hit(9999f, player.transform.position, q.Centre, false);
                if (wolf == null || boar == null || !wolf.enabled || !boar.enabled) Log("ada yang gugur dalam tes");
                else
                {
                    // Saved and loaded as text, the way a save file does it.
                    var data = JsonUtility.FromJson<SaveDataProbe>(JsonUtility.ToJson(new SaveDataProbe { list = PersonalAnimal.CaptureAll() }));
                    PersonalAnimal.RestoreAll(data.list);
                    yield return .3f;
                    Log("setelah simpan dan muat: " + Pets());
                    wolf = Pet("Serigala"); boar = Pet("Babi");
                    whistle.SendHome(wolf);
                    yield return 6.5f;
                    Log($"disuruh pulang: {Pets()}");
                    wolf.Call(player.transform); yield return 4.5f;
                    Log($"dipanggil lagi: {Pets()}");
                    boar.TakeBite(boar.GuardMaxHealth, boar.transform.position + Vector3.forward);
                    yield return .1f;
                    Log($"babi masih hidup {boar.enabled}");
                    boar.TakeBite(9999f, boar.transform.position + Vector3.forward);
                    yield return 1f; Photo("kawan_gugur"); yield return .4f;
                    Log($"setelah gugur: {Pets()} tersimpan {PersonalAnimal.CaptureAll().FindAll(d => d.wildKind != WildKind.None).Count}");
                    if (wolf != null) wolf.Release();
                    yield return .3f;
                    Log($"setelah dilepas: {Pets()}");
                }
            }
            PersonalAnimal.RestoreAll(before);
        }

        if (what.Contains("sunyi"))
        {
            // No music in the haunted swamp, and it comes back outside.
            TimeManager.Instance.SetClockSameDay(10);
            yield return 5f;
            Log($"luar: zona {SpookyMood.Zone:0.00} {GameMusic.Report}");
            foreach (Bounds swamp in WetlandDecor.SwampAreas())
            {
                Put(Ground(swamp.center.x, swamp.center.z), 0f);
                yield return 7f;
                Log($"rawa {swamp.center:0}: zona {SpookyMood.Zone:0.00} {GameMusic.Report} | {WorldAudio.Report}");
                break;
            }
            Put(field, 0f);
            yield return 9f;
            Log($"keluar: zona {SpookyMood.Zone:0.00} {GameMusic.Report}");
        }
        if (what.Contains("seimbang"))
        {
            // Tools have to stand out from the music.
            var heard = new float[1024];
            float Loud() { AudioListener.GetOutputData(heard, 0); float sum = 0f; foreach (float v in heard) sum += v * v; return Mathf.Sqrt(sum / heard.Length); }
            TimeManager.Instance.SetClockSameDay(10);
            yield return 6f;
            float music = 0f, till = Time.unscaledTime + 4f;
            while (Time.unscaledTime < till) { music = Mathf.Max(music, Loud()); yield return 0f; }
            // Every source that plays, and how loud it is by itself.
            var all = new System.Collections.Generic.List<AudioSource>();
            foreach (AudioSource s in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (s.isPlaying) all.Add(s);
            foreach (AudioSource s in all)
            {
                float own = 0f; till = Time.unscaledTime + .6f;
                while (Time.unscaledTime < till && s != null) { s.GetOutputData(heard, 0); float sum = 0f; foreach (float v in heard) sum += v * v; own = Mathf.Max(own, Mathf.Sqrt(sum / heard.Length)); yield return 0f; }
                if (s != null) Log($"  bunyi {s.name} / {(s.clip != null ? s.clip.name : "-")}: {own:0.000} (volume {s.volume:0.00}, 3D {s.spatialBlend:0.0})");
            }
            Log($"musik saja: {music:0.000} ({GameMusic.Report})");
            foreach (FarmEffect tool in new[] { FarmEffect.Axe, FarmEffect.Hammer, FarmEffect.Hoe, FarmEffect.Sickle, FarmEffect.Water, FarmEffect.Plant, FarmEffect.TreeFall })
            {
                float peak = 0f;
                FarmActionEffects.PlaySound(tool, player.transform.position + player.transform.forward);
                till = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < till) { peak = Mathf.Max(peak, Loud()); yield return 0f; }
                Log($"{tool}: {peak:0.000} = {peak / Mathf.Max(.0001f, music):0.0}x musik");
            }
        }
        if (what.Contains("musik"))
        {
            // Music: by day, faded into its own start, silence for a track that is not there, and the main menu.
            var heard = new float[1024];
            float Loud() { AudioListener.GetOutputData(heard, 0); float sum = 0f; foreach (float v in heard) sum += v * v; return Mathf.Sqrt(sum / heard.Length); }
            IEnumerator Listen(string name, float seconds)
            {
                float start = Time.unscaledTime, next = 0f, peak = 0f;
                while (Time.unscaledTime - start < seconds)
                {
                    peak = Mathf.Max(peak, Loud());
                    if (Time.unscaledTime - start >= next) { Log($"{name} {next:0} s: {GameMusic.Report} keras {peak:0.000}"); next += 3f; peak = 0f; }
                    yield return 0f;
                }
            }
            TimeManager.Instance.SetClockSameDay(10);
            var ear = Listen("siang", 28f); while (ear.MoveNext()) yield return ear.Current;
            TimeManager.Instance.SetClockSameDay(20);
            ear = Listen("malam", 7f); while (ear.MoveNext()) yield return ear.Current;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            ear = Listen("menu", 13f); while (ear.MoveNext()) yield return ear.Current;
        }
        if (what.Contains("menu"))
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var menu = Object.FindFirstObjectByType<GameplayPauseMenu>();
            menu.GetType().GetMethod("Toggle", Any)?.Invoke(menu, null);
            menu.GetType().GetMethod("ShowPage", Any)?.Invoke(menu, new object[] { 4 });
            yield return .6f;
            Photo("pengaturan");
            yield return .4f;
            menu.Close();
            yield return .5f;
            foreach (var front in Object.FindObjectsByType<UpgradeShopFront>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                front.Open();
                yield return .8f;
                UnityEngine.UI.Button tab = null;
                foreach (var button in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                    foreach (var label in button.GetComponentsInChildren<TMPro.TMP_Text>())
                        if (label.text.Contains("Berburu")) tab = button;
                Log($"toko {front.name}: tab Berburu {(tab != null ? "ada" : "tidak ada")}");
                if (tab != null) { tab.onClick.Invoke(); yield return .8f; Photo("toko"); yield return .4f; }
                front.Close();
                yield return .3f;
            }
        }

        if (what.Contains("lempar"))
        {
            // Spear and slingshot with nothing but the cursor or the middle of the screen, and arrows at a running deer.
            AmbientWildlife.DebugCalm = true;
            foreach (int look in new[] { 0, 1 })
                foreach (PlayerToolType kind in new[] { PlayerToolType.Spear, PlayerToolType.Slingshot })
                {
                    GameplayUISettings.Current.cameraView = look;
                    for (int i = 0; i < 60 && HuntingWeapons.SpearAway; i++) { Put(field + new Vector3(0f, 0f, i * .4f), 0f); yield return .05f; }
                    Put(field, 0f);
                    hotbar.SelectTool(kind);
                    AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(0f, 0f, 7f), 90f);
                    yield return .3f;
                    Quarry q = Nearest("Rusa");
                    if (q == null) { Log("rusa tidak muncul"); continue; }
                    float health = q.Health;
                    var shot = Shot("Rusa", .95f, $"lempar_{look}_{kind}", look == 1);
                    while (shot.MoveNext()) yield return shot.Current;
                    yield return .6f;
                    Log($"kamera {look} {kind}: HP {health} -> {q.Health}");
                    if (!q.Dead) q.Hit(999f, player.transform.position, q.Centre, false);
                }
            GameplayUISettings.Current.cameraView = 0;
        }

        if (what.Contains("senjata"))
        {
            AmbientWildlife.DebugCalm = true;
            hotbar.SelectTool(PlayerToolType.Bow);
            yield return .4f;
            Photo("bawa_busur");
            AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(4f, 0f, 7f), 90f);
            yield return .3f;
            for (int i = 0; i < 3 && Nearest("Rusa") != null; i++)
            {
                var shot = Shot("Rusa", 1f, i == 0 ? "atas_busur" : null);
                while (shot.MoveNext()) yield return shot.Current;
                Quarry q = Nearest("Rusa");
                Log($"busur ke rusa {i + 1}: {(q != null ? $"HP {q.Health}/{q.MaxHealth}" : "tumbang")} | {HuntingWeapons.DebugReport}");
                if (i == 0) Photo("atas_kena");
            }
            // Beside the animal must miss, from above and in third person: nothing aims for the player.
            foreach (int look in new[] { 0, 1 })
            {
                GameplayUISettings.Current.cameraView = look;
                for (int side = -1; side <= 1; side++)
                {
                    Put(field, 0f);
                    AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(0f, 0f, 6f + side * .5f), 90f);
                    yield return .3f;
                    Quarry q = Nearest("Rusa");
                    if (q == null) continue;
                    float health = q.Health;
                    aside = new Vector3(0f, 0f, 0f) + Vector3.right * (side * 2.2f);
                    var shot = Shot("Rusa", .95f, $"manual_{look}_{side}", look == 1);
                    while (shot.MoveNext()) yield return shot.Current;
                    Log($"kamera {look}, bidik {aside.x:0.0} m dari badan: HP {health} -> {q.Health}");
                    aside = Vector3.zero;
                    q.Hit(999f, player.transform.position, q.Centre, false);
                }
            }
            GameplayUISettings.Current.cameraView = 0;
            var bag = player.GetComponent<Inventory>();
            HuntingItems items = HuntingItems.Load();
            int before = bag.GetCount(items.meat);
            Put(Ground(field.x + 4f, field.z + 7f), 0f);
            yield return 1.6f;
            Log($"daging {before} -> {bag.GetCount(items.meat)}, kulit {bag.GetCount(items.hide)}");
            Put(field, 0f);

            GameplayUISettings.Current.cameraView = 1;
            // A tap stabs.
            hotbar.SelectTool(PlayerToolType.Spear);
            AmbientWildlife.DebugSpawn(AmbientWildlife.Species.Deer, field + new Vector3(.4f, 0f, 1.6f), 90f);
            yield return .5f;
            hotbar.SelectTool(PlayerToolType.Spear);
            Quarry deer = Nearest("Rusa");
            HuntingWeapons.DebugTarget = null;
            follow.DebugLook(12f, 20f);
            yield return .3f;
            HuntingWeapons.DebugHold = true;
            yield return .08f;
            HuntingWeapons.DebugHold = false;
            yield return .12f;
            Photo("tp_tusuk");
            yield return .3f;
            Log($"tusuk rusa: {(deer != null ? $"HP {deer.Health}/{deer.MaxHealth}" : "-")}");
            Put(field, 0f);
            HostileWildlife.DebugSpawn(true, field + new Vector3(-2f, 0f, 8f), 200f);
            yield return .3f;
            string[] names = { "tp_busur", "tp_tombak", "tp_ketapel" };
            PlayerToolType[] tools = { PlayerToolType.Bow, PlayerToolType.Spear, PlayerToolType.Slingshot };
            for (int i = 0; i < 3; i++)
            {
                hotbar.SelectTool(tools[i]);
                yield return .4f;
                if (i == 1) Photo("tp_bawa_tombak");
                if (Nearest("Babi") == null) HostileWildlife.DebugSpawn(true, field + new Vector3(-2f, 0f, 8f), 200f);
                hotbar.SelectTool(tools[i]);
                var shot = Shot("Babi", i == 1 ? 1f : .95f, names[i], true);
                while (shot.MoveNext()) yield return shot.Current;
                Quarry q = Nearest("Babi");
                Log($"{names[i]}: babi {(q != null ? $"Lv.{q.Level} HP {q.Health}/{q.MaxHealth}" : "tumbang")} | {HuntingWeapons.DebugReport} | HP pemain {status.Health:0} | {HostileWildlife.DebugReport()}");
                status.Heal(200f);
                Put(field, 0f);
            }
        }

        if (what.Contains("serigala"))
        {
            TimeManager.Instance?.SetClockSameDay(20, 0);
            AmbientWildlife.DebugCalm = false;
            hotbar.SelectTool(PlayerToolType.Bow);
            foreach (int level in new[] { 1, 15 })
            {
                GameplayUISettings.Current.cameraView = level == 1 ? 0 : 1;
                Put(field, 0f);
                status.Heal(300f);
                WolfPack.DebugCalm = true;
                bool raised = WolfPack.DebugSpawn(field + new Vector3(0f, 0f, 9f), 3, level);
                yield return .3f;
                WolfPack.DebugCalm = false;
                float health = status.Health, start = Time.time;
                // First without any answer, then shooting back.
                for (int i = 0; i < 12; i++)
                {
                    if (level == 15) { Quarry q = Nearest("Serigala"); if (q != null) { Vector3 to = q.Centre - player.transform.position; follow.DebugLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 12f); } }
                    if (i == 3 || i == 7) Photo($"serigala_{level}_{i}");
                    if (i % 3 == 2) Log($"Lv.{level} {Time.time - start:0.0}s HP pemain {status.Health:0} | {WolfPack.DebugReport()}");
                    yield return .7f;
                }
                Log($"Lv.{level}: diam 8 detik kehilangan {health - status.Health:0} HP (muncul {raised})");
                status.Heal(300f);
                health = status.Health; start = Time.time;
                int shots = 0;
                while (Nearest("Serigala") != null && Time.time - start < 14f && !status.IsFainted)
                {
                    shots++;
                    var shot = Shot("Serigala", .75f, shots == 2 ? $"serigala_{level}_panah" : null, level == 15);
                    while (shot.MoveNext()) yield return shot.Current;
                }
                Log($"Lv.{level}: melawan {Time.time - start:0.0}s, {shots} panah, kehilangan {health - status.Health:0} HP | {WolfPack.DebugReport()}");
                Put(field + new Vector3(0f, 0f, 0f), 0f);
            }
        }
    }
}
