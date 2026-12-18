using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Renders the open map's beach, lake and river from a game-like camera into Temp/WaterPreview,
/// so the water look can be compared with reference pictures without entering Play mode.
/// </summary>
internal static class WaterPreviewCapture
{
    const string MenuPath = "Nature Paradise/Map/Foto Air";
    const int Width = 1280, Height = 720;

    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static string RequestFile => Path.Combine(Folder, "request");
    static double nextPoll;
    static bool refreshed;

    // Creating Temp/WaterPreview/request asks for a refresh and a new set of pictures, even while
    // the editor is in the background (handy when tuning the water from outside Unity).
    [InitializeOnLoadMethod]
    static void WatchRequests() => EditorApplication.update += Poll;

    // Temp/WaterPreview/request-play containing a weather name (Sunny, Rain, ...) and optionally an hour
    // ("Sunny 12") enters Play mode, sets that weather and time, photographs the water with the game's
    // runtime lighting and leaves Play mode again. Short sessions like this do not write the save.
    static string PlayRequestFile => Path.Combine(Folder, "request-play");
    const string PlayStateKey = "WaterPreviewCapture.Play";
    const string PlayStartKey = "WaterPreviewCapture.PlayStart";

    static double nextHere;

    static void PollPlay()
    {
        // While the user plays: "request-sini" finds which objects near the player draw what the game camera
        // shows, by hiding each one in turn (sini.txt, sini.png).
        if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup > nextHere)
        {
            nextHere = EditorApplication.timeSinceStartup + 1.0;
            string here = Path.Combine(Folder, "request-sini");
            if (File.Exists(here)) { File.Delete(here); WhatIsHere(); }
            string dark = Path.Combine(Folder, "request-petagelap");
            if (File.Exists(dark)) { File.Delete(dark); DarkMapPatches(); }
            string animals = Path.Combine(Folder, "request-hewan");
            if (File.Exists(animals)) { File.Delete(animals); AnimalReport(); }
            string shops = Path.Combine(Folder, "request-toko");
            if (File.Exists(shops)) { File.Delete(shops); ShopReport(); }
            string shore = Path.Combine(Folder, "request-pantai");
            if (File.Exists(shore)) { File.Delete(shore); ShoreReport(); }
            string photo = Path.Combine(Folder, "request-petaatas");
            if (File.Exists(photo) && WorldMapUI.IsOpen) { File.Delete(photo); SaveMapPhoto(); }
        }
        string state = SessionState.GetString(PlayStateKey, "");
        if (!EditorApplication.isPlaying)
        {
            if (state == "" && File.Exists(PlayRequestFile) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string request = File.ReadAllText(PlayRequestFile).Trim();
                File.Delete(PlayRequestFile);
                SessionState.SetString(PlayStateKey, request == "" ? "Sunny 12" : request);
                SessionState.SetFloat(PlayStartKey, 0);
                EditorApplication.EnterPlaymode();
            }
            else if (state == "done") SessionState.EraseString(PlayStateKey);
            // Play was stopped before the capture finished (for example by hand): start over cleanly.
            else if (state != "" && SessionState.GetFloat(PlayStartKey, 0) > 0 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.EraseString(PlayStateKey);
                SessionState.EraseString(PlayStateKey + ".set");
                SessionState.EraseString(PlayStateKey + ".shot");
            }
            return;
        }
        if (state == "" || state == "done") return;

        float started = SessionState.GetFloat(PlayStartKey, 0);
        if (started == 0) { SessionState.SetFloat(PlayStartKey, (float)EditorApplication.timeSinceStartup); return; }
        double elapsed = EditorApplication.timeSinceStartup - started;
        string[] parts = state.Split(' ');
        if (elapsed > 6 && SessionState.GetString(PlayStateKey + ".set", "") != state)
        {
            SessionState.SetString(PlayStateKey + ".set", state);
            var weather = Object.FindFirstObjectByType<WeatherSystem>();
            if (weather != null && System.Enum.TryParse(parts[0], true, out WeatherType type)) weather.SetDebugWeather(type);
            if (parts.Length > 1 && int.TryParse(parts[1], out int hour) && TimeManager.Instance != null)
                TimeManager.Instance.SetClockSameDay(hour, 0);
            // Optional third word: "jembatan" (the Pulau A bridge by the river mouth) or "Scene:spawn"
            // to step inside an interior.
            string place = parts.Length > 2 ? parts[2] : "";
            if (place.Contains(":")) SceneTransitionManager.Instance?.EnterInterior(place.Split(':')[0], place.Split(':')[1]);
            else if (place == "jembatan") MovePlayerTo(new Vector3(336f, 0f, 418f));
            else if (place.StartsWith("dekat=")) DevBridgeSpawn.MoveNear(place.Substring(6));
            else if (place == "tetap") { }
            else if (place == "siul-roda")
            {
                var whistle = Object.FindFirstObjectByType<PlayerWhistle>();
                typeof(PlayerWhistle).GetMethod("OpenWheel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(whistle, null);
            }
            else if (place == "siul-kuda")
            {
                var whistle = Object.FindFirstObjectByType<PlayerWhistle>();
                foreach (var a in PersonalAnimal.Active)
                    if (a != null && a.Species == CompanionSpecies.Horse) whistle?.WhistleFor(a);
            }
            else if (place == "peta")Object.FindFirstObjectByType<WorldMapUI>()?.SetOpen(true);
            else if (place == "peta-zoom")
            {
                Object.FindFirstObjectByType<WorldMapUI>()?.SetOpen(true);
                var zoom = Object.FindFirstObjectByType<WorldMapViewportInput>();
                if (zoom != null) for (int i = 0; i < 8; i++) zoom.Zoom(0.25f);
            }
            else if (place.StartsWith("pin"))
            {
                // A destination pin ~35 m away (to the camera's right, or "pin-jauh" far off-screen) with the map closed:
                // shows the mini map, the on-screen pin / edge arrow and the HUD strip.
                var service = WorldMapService.Instance;
                var cam = Camera.main;
                if (service != null && service.Player != null && cam != null)
                {
                    Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
                    Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    Vector3 spot = service.Player.position + (place == "pin-jauh" ? -forward * 120f + right * 60f : right * 14f + forward * 8f);
                    service.SetWaypoint(service.WorldToNormalized(spot), "Uji Pin");
                }
            } // leave the player where the game (or DevBridgeSpawn) put it
            else MovePlayerToBeach();
        }
        string name = "play_" + parts[0].ToLowerInvariant();
        if (elapsed > 13 && SessionState.GetString(PlayStateKey + ".shot", "") != state)
        {
            // Exactly what the Game view shows: game camera, its stack, post-processing and weather.
            SessionState.SetString(PlayStateKey + ".shot", state);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + "_layar.png"));
            Capture(name + "_");
            Camera game = Camera.main;
            if (game != null)
            {
                var report = new System.Text.StringBuilder();
                Shot(game.transform.position, game.transform.rotation, Path.Combine(Folder, name + "_kameragame.png"), report);
                var data = game.GetUniversalAdditionalCameraData();
                report.AppendLine($"game camera {game.name} pos {game.transform.position} rot {game.transform.eulerAngles} fov {game.fieldOfView} post {data.renderPostProcessing} renderer {data.scriptableRenderer?.GetType().Name} stack {data.cameraStack?.Count} volumeMask {data.volumeLayerMask.value} trigger {data.volumeTrigger}");
                // The game camera itself, rendered into a texture (no UI on top).
                var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                RenderTexture keep = game.targetTexture;
                game.targetTexture = rt; game.Render(); game.targetTexture = keep;
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + "_kameragame_asli.png"), tex.EncodeToPNG());
                RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                report.AppendLine($"hdr {game.allowHDR} msaa {game.allowMSAA}");
                report.AppendLine($"fog {RenderSettings.fog} mode {RenderSettings.fogMode} color {RenderSettings.fogColor} density {RenderSettings.fogDensity} start {RenderSettings.fogStartDistance} end {RenderSettings.fogEndDistance}");
                report.AppendLine($"mainLight {Shader.GetGlobalVector("_MainLightColor")} pos {Shader.GetGlobalVector("_MainLightPosition")}");
                Shot(game.transform.position, game.transform.rotation, Path.Combine(Folder, name + "_kameragame_lagi.png"), report);
                report.AppendLine("GAME DATA " + EditorJsonUtility.ToJson(data));
                report.AppendLine("GAME CAMERA " + EditorJsonUtility.ToJson(game));
                foreach (var c in game.GetComponents<Component>()) report.AppendLine("component " + c.GetType().FullName);
                var probe = new GameObject("probe") { hideFlags = HideFlags.HideAndDontSave };
                var probeCam = probe.AddComponent<Camera>(); probeCam.CopyFrom(game);
                var probeData = probeCam.GetUniversalAdditionalCameraData();
                probeData.renderPostProcessing = data.renderPostProcessing; probeData.volumeLayerMask = data.volumeLayerMask; probeData.antialiasing = data.antialiasing;
                report.AppendLine("MY DATA " + EditorJsonUtility.ToJson(probeData));
                report.AppendLine("MY CAMERA " + EditorJsonUtility.ToJson(probeCam));
                Object.DestroyImmediate(probe);
                foreach (var g in Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
                {
                    if (!g.isActiveAndEnabled || g.color.a <= 0.01f || g.canvas == null) continue;
                    Rect r = g.rectTransform.rect; Vector2 scale = g.canvas.transform.lossyScale;
                    if (r.width * g.rectTransform.lossyScale.x >= Screen.width * .8f && r.height * g.rectTransform.lossyScale.y >= Screen.height * .8f)
                        report.AppendLine($"fullscreen ui {g.name} ({g.GetType().Name}) color {g.color} canvas {g.canvas.name}");
                }
                foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                    report.AppendLine($"volume {v.name} global {v.isGlobal} weight {v.weight} priority {v.priority} profile {(v.sharedProfile != null ? v.sharedProfile.name : "-")}");
                File.AppendAllText(Path.Combine(Folder, "report.txt"), report.ToString());
            }
        }
        if (elapsed > 15)
        {
            SessionState.SetString(PlayStateKey, "done");
            SessionState.EraseString(PlayStateKey + ".set");
            SessionState.EraseString(PlayStateKey + ".shot");
            EditorApplication.ExitPlaymode();
        }
    }

    static void Poll()
    {
        PollPlay();
        if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isPlayingOrWillChangePlaymode) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (!File.Exists(RequestFile)) { refreshed = false; return; }
        if (!refreshed)
        {
            refreshed = true;
            AssetDatabase.Refresh();
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(RequestFile);
        refreshed = false;
        string ponds = Path.Combine(Folder, "request-cekungan");
        if (File.Exists(ponds))
        {
            File.Delete(ponds);
            CaptureInlandSea();
            return;
        }
        // "request-info" lists object names: their hierarchy with transforms, meshes and colliders (info.txt).
        string info = Path.Combine(Folder, "request-info");
        if (File.Exists(info))
        {
            string[] names = File.ReadAllLines(info).Where(l => l.Trim() != "").ToArray();
            File.Delete(info);
            var report = new System.Text.StringBuilder();
            void Dump(Transform t, string indent)
            {
                var mf = t.GetComponent<MeshFilter>();
                var mr = t.GetComponent<MeshRenderer>();
                string cols = string.Join(",", t.GetComponents<Collider>().Select(c => c.GetType().Name + (c is BoxCollider bc ? $"[{bc.center} {bc.size}]" : "")));
                report.AppendLine($"{indent}{t.name} lp {t.localPosition} le {t.localEulerAngles} ls {t.localScale} wp {t.position} layer {LayerMask.LayerToName(t.gameObject.layer)} active {t.gameObject.activeSelf}"
                    + (mf != null && mf.sharedMesh != null ? $" mesh {mf.sharedMesh.name} ({AssetDatabase.GetAssetPath(mf.sharedMesh)}) mb {mf.sharedMesh.bounds.center} {mf.sharedMesh.bounds.size}" : "")
                    + (mr != null ? $" mats {string.Join(",", mr.sharedMaterials.Where(m => m != null).Select(m => m.name))}" : "")
                    + (cols != "" ? $" col {cols}" : "")
                    + $" comps {string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name).Where(n => n != "Transform" && n != "MeshFilter" && n != "MeshRenderer"))}");
                foreach (Transform c in t) Dump(c, indent + "  ");
            }
            foreach (string wanted in names)
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == wanted.Trim()))
                Dump(t, "");
            File.WriteAllText(Path.Combine(Folder, "info.txt"), report.ToString());
            return;
        }
        // "request-foto" lists object names (one per line): a photo of each (foto_00.png ...) and foto.txt.
        string photos = Path.Combine(Folder, "request-foto");
        if (File.Exists(photos))
        {
            string[] names = File.ReadAllLines(photos).Where(l => l.Trim() != "").ToArray();
            File.Delete(photos);
            var report = new System.Text.StringBuilder();
            Quaternion look = Quaternion.Euler(40f, 245.72f, 0f);
            int n = 0;
            foreach (string line in names)
            {
            // "Name|samping" photographs the object from the side, low, across its length (z) axis.
            string wanted = line.Split('|')[0];
            bool side = line.Contains("|samping");
            foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == wanted.Trim()).Select(t => t.gameObject))
            {
                if (side) look = Quaternion.Euler(8f, go.transform.eulerAngles.y + 90f, 0f);
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float d = Mathf.Clamp(b.extents.magnitude * 2.2f, 12f, 120f);
                Shot(b.center - look * Vector3.forward * d, look, Path.Combine(Folder, $"foto_{n:00}.png"), report);
                var mats = rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct();
                var prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                report.AppendLine($"foto_{n:00}: {GetPath(go.transform)} bounds {b.center} {b.size} children {go.transform.childCount} renderers {rs.Length} prefab {(prefab != null ? AssetDatabase.GetAssetPath(prefab) : "-")} mats {string.Join(",", mats.Take(8))}");
                n++;
            }
            }
            File.WriteAllText(Path.Combine(Folder, "foto.txt"), report.ToString());
            return;
        }
        if (FishingSetupTools.TryRun(Folder)) return;
        string bridges = Path.Combine(Folder, "request-jembatan");
        if (File.Exists(bridges)) { File.Delete(bridges); BridgeRebuilder.Rebuild(); return; }
        string gptBridge = Path.Combine(Folder, "request-gpt");
        if (File.Exists(gptBridge))
        {
            // Content "Model|Target" (target "auto" = best-fitting free bridge); empty = the default trial.
            string[] args = File.ReadAllText(gptBridge).Trim().Split('|');
            File.Delete(gptBridge);
            if (args.Length == 2) GptBridgeTrial.Apply(args[0].Trim(), args[1].Trim());
            else GptBridgeTrial.ApplyDefault();
            return;
        }
        string decorate = Path.Combine(Folder, "request-hias");
        if (File.Exists(decorate))
        {
            File.Delete(decorate);
            BeachDecorator.Decorate();
            return;
        }
        string mouths = Path.Combine(Folder, "request-muara");
        if (File.Exists(mouths))
        {
            File.Delete(mouths);
            CaptureRiverMouths();
            return;
        }
        string check = Path.Combine(Folder, "request-cek");
        if (File.Exists(check))
        {
            File.Delete(check);
            CaptureWaterObjects();
            return;
        }
        string coasts = Path.Combine(Folder, "request-pantai");
        if (File.Exists(coasts))
        {
            File.Delete(coasts);
            CaptureCoasts();
            return;
        }
        string sand = Path.Combine(Folder, "request-pasirb");
        if (File.Exists(sand)) { File.Delete(sand); FixPulauBSand(); }
        string islands = Path.Combine(Folder, "request-pulau");
        if (File.Exists(islands)) { File.Delete(islands); IslandReport(); return; }
        string contents = Path.Combine(Folder, "request-pulauisi");
        if (File.Exists(contents)) { File.Delete(contents); IslandContents(); return; }
        string closer = Path.Combine(Folder, "request-dekat");
        if (File.Exists(closer)) { File.Delete(closer); BringIslandsCloser(); return; }
        string riverBridges = Path.Combine(Folder, "request-jsungai");
        if (File.Exists(riverBridges)) { File.Delete(riverBridges); RiverBridgeReport(); return; }
        string rebuild = Path.Combine(Folder, "request-jembatanbaru");
        if (File.Exists(rebuild)) { File.Delete(rebuild); RebuildBridges(); return; }
        string tidy = Path.Combine(Folder, "request-rapikan");
        if (File.Exists(tidy)) { File.Delete(tidy); TidyBridges(); return; }
        string urp = Path.Combine(Folder, "request-urpjembatan");
        if (File.Exists(urp))
        {
            string[] urpFolders = File.ReadAllLines(urp).Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToArray();
            File.Delete(urp);
            ConvertBridgeMaterials(urpFolders);
            return;
        }
        string varied = Path.Combine(Folder, "request-variasi");
        if (File.Exists(varied)) { File.Delete(varied); VariedBridges(); return; }
        string restore = Path.Combine(Folder, "request-pulihkan");
        string rimbaCross = Path.Combine(Folder, "request-rimbaantar");
        if (File.Exists(rimbaCross)) { File.Delete(rimbaCross); RimbaCrossings(); return; }
        string ivyCross = Path.Combine(Folder, "request-ivysambung");
        if (File.Exists(ivyCross)) { File.Delete(ivyCross); IvyCrossings(); return; }
        string rendererCheck = Path.Combine(Folder, "request-cek");
        if (File.Exists(rendererCheck)) { string checkPath = File.ReadAllText(rendererCheck); File.Delete(rendererCheck); RendererCheck(checkPath); return; }
        if (File.Exists(restore)) { string restoreNames = File.ReadAllText(restore); File.Delete(restore); RestoreBridges(restoreNames); return; }
        string profile = Path.Combine(Folder, "request-profil");
        if (File.Exists(profile)) { string text = File.ReadAllText(profile); File.Delete(profile); GroundProfile(text); return; }
        // "request-bake" next to the request file rebakes the ocean shore map before the photos.
        string bake = Path.Combine(Folder, "request-bake");
        if (File.Exists(bake))
        {
            File.Delete(bake);
            EditorApplication.ExecuteMenuItem("Nature Paradise/Map/Bake Ocean Shore Map");
        }
        Capture("");
        var list = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m != null && m.shader != null && (m.shader.name.Contains("Water") || m.shader.name.Contains("River") || m.shader.name.Contains("Ocean") || m.name.ToLowerInvariant().Contains("foam") || m.name.ToLowerInvariant().Contains("buih")))
                    list.AppendLine($"{GetPath(r.transform)} | {m.name} | {m.shader.name} | {r.bounds.center} {r.bounds.size}");
        File.WriteAllText(Path.Combine(Folder, "water-renderers.txt"), list.ToString());
    }

    // Photographs many stretches of coast across every island, from the game camera's angle, so the shoreline
    // can be checked everywhere: pantai_00.png, pantai_01.png ... plus pantai.txt with their positions.
    static void CaptureCoasts()
    {
        Scene scene = SceneManager.GetActiveScene();
        MeshRenderer ocean = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).FirstOrDefault(r => r.name == "Water");
        if (ocean == null) return;
        float sea = ocean.transform.position.y;
        var found = new System.Collections.Generic.List<Vector3>();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 o = t.GetPosition(); Vector3 size = t.terrainData.size;
            for (float x = 8; x < size.x - 8; x += 6)
            for (float z = 8; z < size.z - 8; z += 6)
            {
                var p = new Vector3(o.x + x, 0, o.z + z);
                if (Mathf.Abs(t.SampleHeight(p) + o.y - sea) > .2f) continue;
                bool open = false;
                foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    open |= t.SampleHeight(p + d * 12) + o.y < sea - 1.5f;
                if (!open || found.Any(f => (f - p).sqrMagnitude < 110f * 110f)) continue;
                found.Add(new Vector3(p.x, sea, p.z));
            }
        }
        Quaternion rotation = Quaternion.Euler(30f, 245.72f, 0f);
        var report = new System.Text.StringBuilder();
        for (int i = 0; i < found.Count && i < 30; i++)
        {
            Vector3 position = found[i] - rotation * Vector3.forward * 30f;
            Shot(position, rotation, Path.Combine(Folder, $"pantai_{i:00}.png"), report);
        }
        File.WriteAllText(Path.Combine(Folder, "pantai.txt"), $"{found.Count} coasts\n" + string.Join("\n", found) + "\n" + report);
    }

    // One photo per water object except the sea (air_00.png ...), and air.txt saying how much of each mesh
    // lies under the terrain, to find water that shows where it should not.
    static void CaptureWaterObjects()
    {
        var report = new System.Text.StringBuilder();
        Quaternion rotation = Quaternion.Euler(50f, 245.72f, 0f);
        int i = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name == "Water" || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
            string shader = r.sharedMaterial.shader.name;
            if (!shader.Contains("Water") && !shader.Contains("River")) continue;
            var filter = r.GetComponent<MeshFilter>();
            int under = 0, over = 0, total = 0;
            if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable)
            {
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 w = r.transform.TransformPoint(v);
                    Terrain t = Terrain.activeTerrains.FirstOrDefault(x => { Vector3 o = x.GetPosition(), s = x.terrainData.size; return w.x >= o.x && w.z >= o.z && w.x <= o.x + s.x && w.z <= o.z + s.z; });
                    if (t == null) continue;
                    total++;
                    float ground = t.SampleHeight(w) + t.GetPosition().y;
                    if (ground > w.y + 0.05f) under++; else over++;
                }
            }
            Bounds b = r.bounds;
            float distance = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.9f, 25f, 160f);
            string file = $"air_{i:00}.png";
            Shot(b.center - rotation * Vector3.forward * distance, rotation, Path.Combine(Folder, file), report);
            // The same view without this object, to see exactly what it draws.
            r.enabled = false;
            Shot(b.center - rotation * Vector3.forward * distance, rotation, Path.Combine(Folder, $"air_{i:00}_tanpa.png"), report);
            r.enabled = true;
            report.AppendLine($"{file}: {GetPath(r.transform)} | {r.sharedMaterial.name} | {shader} | active {r.gameObject.activeInHierarchy} | bounds {b.center} {b.size} | verts {total} under-terrain {under} above {over}");
            i++;
        }
        File.WriteAllText(Path.Combine(Folder, "air.txt"), report.ToString());
    }

    // For every river: how far its vertices get towards the sea (ocean shore map distance, negative = on land)
    // and a photo of its mouth from the game angle: muara_00.png ..., muara.txt.
    static void CaptureRiverMouths()
    {
        Material sea = AssetDatabase.LoadAssetAtPath<Material>("Assets/Nature  Paradaise/Material/World/Ocean/M_Laut_Map.mat");
        Texture2D shore = new Texture2D(2, 2);
        shore.LoadImage(File.ReadAllBytes("Assets/Nature  Paradaise/Material/World/Ocean/Peta_Kedalaman_Laut.png"));
        Vector4 rect = sea.GetVector("_ShoreMapRect"), range = sea.GetVector("_ShoreMapRange");
        float Distance(Vector3 w)
        {
            Color c = shore.GetPixelBilinear((w.x - rect.x) * rect.z, (w.z - rect.y) * rect.w);
            return c.g * range.y - range.w;
        }
        var report = new System.Text.StringBuilder();
        Quaternion rotation = Quaternion.Euler(45f, 245.72f, 0f);
        int i = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.sharedMaterial == null || r.sharedMaterial.shader == null || !r.sharedMaterial.shader.name.Contains("River")) continue;
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Mesh mesh = filter.sharedMesh;
            report.AppendLine($"muara_{i:00}: {GetPath(r.transform)} mesh {mesh.name} readable {mesh.isReadable} verts {mesh.vertexCount} tris {mesh.triangles.Length / 3} colors {mesh.colors.Length} uv {mesh.uv.Length} pos {r.transform.position} rot {r.transform.eulerAngles} scale {r.transform.lossyScale}");
            Vector3[] verts = mesh.vertices; Color[] colors = mesh.colors; Vector2[] uvs = mesh.uv;
            int best = 0; float bestDistance = float.NegativeInfinity;
            for (int v = 0; v < verts.Length; v++)
            {
                float d = Distance(r.transform.TransformPoint(verts[v]));
                if (d > bestDistance) { bestDistance = d; best = v; }
            }
            Vector3 end = r.transform.TransformPoint(verts[best]);
            report.AppendLine($"  closest to sea: vertex {best} at {end} shore distance {bestDistance:0.00}");
            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 w = r.transform.TransformPoint(verts[v]);
                if ((w - end).sqrMagnitude > 14f * 14f) continue;
                report.AppendLine($"    v{v} {w} d {Distance(w):0.00} col {(colors.Length > v ? colors[v].ToString() : "-")} uv {(uvs.Length > v ? uvs[v].ToString() : "-")}");
            }
            Shot(end - rotation * Vector3.forward * 40f, rotation, Path.Combine(Folder, $"muara_{i:00}.png"), report);
            i++;
        }
        File.WriteAllText(Path.Combine(Folder, "muara.txt"), report.ToString());
        Object.DestroyImmediate(shore);
    }

    // Finds ground below sea level that the open sea cannot reach (inland dips where the sea plane shows
    // through the terrain) and photographs each: cekungan_00.png ..., with cekungan.txt listing them.
    static void CaptureInlandSea()
    {
        Scene scene = SceneManager.GetActiveScene();
        MeshRenderer ocean = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).FirstOrDefault(r => r.name == "Water");
        if (ocean == null) return;
        float sea = ocean.transform.position.y;
        Terrain[] terrains = Terrain.activeTerrains;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var t in terrains) { Vector3 o = t.GetPosition(), sz = t.terrainData.size; min = Vector2.Min(min, new Vector2(o.x, o.z)); max = Vector2.Max(max, new Vector2(o.x + sz.x, o.z + sz.z)); }
        const float step = 1.5f;
        min -= Vector2.one * 6; max += Vector2.one * 6;
        int w = Mathf.CeilToInt((max.x - min.x) / step), h = Mathf.CeilToInt((max.y - min.y) / step);
        var wet = new bool[w * h];
        var height = new float[w * h];
        for (int z = 0; z < h; z++)
        for (int x = 0; x < w; x++)
        {
            var p = new Vector3(min.x + (x + .5f) * step, 0, min.y + (z + .5f) * step);
            float ground = float.NegativeInfinity;
            foreach (var t in terrains)
            {
                Vector3 o = t.GetPosition(), sz = t.terrainData.size;
                if (p.x < o.x || p.z < o.z || p.x > o.x + sz.x || p.z > o.z + sz.z) continue;
                ground = Mathf.Max(ground, t.SampleHeight(p) + o.y);
            }
            height[z * w + x] = ground;
            wet[z * w + x] = ground < sea;   // no terrain at all counts as open sea too
        }
        // Flood the open sea from the border; whatever wet ground it cannot reach is an inland dip.
        var reached = new bool[w * h];
        var queue = new System.Collections.Generic.Queue<int>();
        for (int x = 0; x < w; x++) { Seed(x); Seed((h - 1) * w + x); }
        for (int z = 0; z < h; z++) { Seed(z * w); Seed(z * w + w - 1); }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(); int x = i % w, z = i / w;
            if (x > 0) Seed(i - 1); if (x < w - 1) Seed(i + 1); if (z > 0) Seed(i - w); if (z < h - 1) Seed(i + w);
        }
        void Seed(int i) { if (wet[i] && !reached[i]) { reached[i] = true; queue.Enqueue(i); } }

        var report = new System.Text.StringBuilder();
        var seen = new bool[w * h];
        var groups = new System.Collections.Generic.List<(Vector3 centre, int cells, float deepest)>();
        for (int i = 0; i < w * h; i++)
        {
            if (!wet[i] || reached[i] || seen[i]) continue;
            var stack = new System.Collections.Generic.Stack<int>(); stack.Push(i); seen[i] = true;
            Vector3 sum = Vector3.zero; int count = 0; float deepest = 0;
            while (stack.Count > 0)
            {
                int c = stack.Pop(); int x = c % w, z = c / w;
                sum += new Vector3(min.x + (x + .5f) * step, sea, min.y + (z + .5f) * step); count++;
                deepest = Mathf.Max(deepest, sea - height[c]);
                foreach (int n in new[] { x > 0 ? c - 1 : -1, x < w - 1 ? c + 1 : -1, z > 0 ? c - w : -1, z < h - 1 ? c + w : -1 })
                    if (n >= 0 && wet[n] && !reached[n] && !seen[n]) { seen[n] = true; stack.Push(n); }
            }
            groups.Add((sum / count, count, deepest));
        }
        groups.Sort((a, b) => b.cells.CompareTo(a.cells));
        Quaternion rotation = Quaternion.Euler(50f, 245.72f, 0f);
        report.AppendLine($"sea {sea} inland dips {groups.Count}");
        for (int g = 0; g < groups.Count; g++)
        {
            var d = groups[g];
            report.AppendLine($"cekungan_{g:00}: centre {d.centre} area {d.cells * step * step:0} m2 deepest {d.deepest:0.00} m");
            if (g < 12) Shot(d.centre - rotation * Vector3.forward * 22f, rotation, Path.Combine(Folder, $"cekungan_{g:00}.png"), report);
        }
        File.WriteAllText(Path.Combine(Folder, "cekungan.txt"), report.ToString());
    }

    static Texture2D RenderGame(Camera game, RenderTexture rt)
    {
        RenderTexture keep = game.targetTexture;
        game.targetTexture = rt; game.Render(); game.targetTexture = keep;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        RenderTexture.active = null;
        return tex;
    }

    static void WhatIsHere()
    {
        Camera game = Camera.main;
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (game == null || player == null) return;
        var report = new System.Text.StringBuilder();
        Vector3 at = player.transform.position;
        report.AppendLine($"player {at} camera {game.transform.position} {game.transform.eulerAngles}");
        var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
        Texture2D baseline = RenderGame(game, rt);
        File.WriteAllBytes(Path.Combine(Folder, "sini.png"), baseline.EncodeToPNG());
        Color32[] before = baseline.GetPixels32();
        Plane[] view = GeometryUtility.CalculateFrustumPlanes(game);
        var results = new System.Collections.Generic.List<(string name, int changed)>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (!GeometryUtility.TestPlanesAABB(view, r.bounds)) continue;
            if (r.bounds.size.magnitude > 400f && !(r is MeshRenderer && r.name == "Water")) continue;
            r.enabled = false;
            Texture2D without = RenderGame(game, rt);
            r.enabled = true;
            Color32[] after = without.GetPixels32();
            int changed = 0;
            for (int i = 0; i < before.Length; i++)
                if (Mathf.Abs(before[i].r - after[i].r) + Mathf.Abs(before[i].g - after[i].g) + Mathf.Abs(before[i].b - after[i].b) > 12) changed++;
            Object.DestroyImmediate(without);
            string materials = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name + "<" + (m.shader != null ? m.shader.name : "-") + ">"));
            if (changed > 0) results.Add(($"{GetPath(r.transform)} [{r.GetType().Name}] {materials} bounds {r.bounds.center} {r.bounds.size}", changed));
        }
        foreach (var t in Terrain.activeTerrains)
            report.AppendLine($"terrain {t.name} material {(t.materialTemplate != null ? t.materialTemplate.name + "<" + t.materialTemplate.shader.name + ">" : "-")}");
        foreach (var res in results.OrderByDescending(x => x.changed))
            report.AppendLine($"{res.changed,7} px  {res.name}");
        Object.DestroyImmediate(baseline); rt.Release(); Object.DestroyImmediate(rt);
        File.WriteAllText(Path.Combine(Folder, "sini.txt"), report.ToString());
    }


    // "request-petagelap": which objects make the dark areas in the top-down world map capture. Each large
    // renderer (and each terrain) is hidden in turn; counts how many dark map pixels become light (petagelap.txt).
    static void DarkMapPatches()
    {
        var holder = Object.FindFirstObjectByType<WorldMapCaptureCamera>();
        Camera map = holder != null ? holder.GetComponent<Camera>() : null;
        if (map == null) { File.WriteAllText(Path.Combine(Folder, "petagelap.txt"), "no map camera"); return; }
        var report = new System.Text.StringBuilder();
        report.AppendLine($"map camera {map.transform.position} size {map.orthographicSize} aspect {map.aspect} rot {map.transform.eulerAngles}");
        int w = 512, h = Mathf.Max(64, Mathf.RoundToInt(512 / Mathf.Max(0.1f, map.aspect)));
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        Texture2D baseline = RenderGame(map, rt);
        File.WriteAllBytes(Path.Combine(Folder, "petagelap.png"), baseline.EncodeToPNG());
        Color32[] before = baseline.GetPixels32();
        static int Lum(Color32 c) => (c.r * 3 + c.g * 6 + c.b) / 10;
        int Lighter(Color32[] after)
        {
            int n = 0;
            for (int i = 0; i < before.Length; i++) { Color32 b = before[i]; bool grey = Mathf.Abs(b.r - b.g) < 14 && Mathf.Abs(b.g - b.b) < 14 && Lum(b) > 90; if ((grey || Lum(b) < 45) && Mathf.Abs(Lum(after[i]) - Lum(b)) > 25) n++; }
            return n;
        }
        var results = new System.Collections.Generic.List<(string name, int n)>();
        Plane[] view = GeometryUtility.CalculateFrustumPlanes(map);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (Mathf.Max(r.bounds.size.x, r.bounds.size.z) < 12f || !GeometryUtility.TestPlanesAABB(view, r.bounds)) continue;
            r.enabled = false;
            Texture2D without = RenderGame(map, rt);
            r.enabled = true;
            int n = Lighter(without.GetPixels32());
            Object.DestroyImmediate(without);
            string materials = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name + "<" + (m.shader != null ? m.shader.name : "-") + ">"));
            if (n > 0) results.Add(($"{GetPath(r.transform)} [{r.GetType().Name}] layer {LayerMask.LayerToName(r.gameObject.layer)} {materials} bounds {r.bounds.center} {r.bounds.size}", n));
        }
        foreach (var t in Terrain.activeTerrains)
        {
            t.drawHeightmap = false;
            Texture2D without = RenderGame(map, rt);
            t.drawHeightmap = true;
            int n = Lighter(without.GetPixels32());
            Object.DestroyImmediate(without);
            report.AppendLine($"terrain {GetPath(t.transform)} pos {t.transform.position} size {t.terrainData.size} basemap {t.basemapDistance} mat {(t.materialTemplate != null ? t.materialTemplate.name : "-")} -> {n} px lighter when hidden");
        }
        foreach (var res in results.OrderByDescending(x => x.n).Take(25)) report.AppendLine($"{res.n,7} px  {res.name}");
        Object.DestroyImmediate(baseline); rt.Release(); Object.DestroyImmediate(rt);
        File.WriteAllText(Path.Combine(Folder, "petagelap.txt"), report.ToString());
    }

    // "request-hewan": where every companion animal is and what state it is in (hewan.txt).
    static void AnimalReport()
    {
        var report = new System.Text.StringBuilder();
        var player = Object.FindFirstObjectByType<PlayerController>();
        report.AppendLine($"player {(player != null ? player.transform.position.ToString() : "-")}");
        foreach (var a in Resources.FindObjectsOfTypeAll<PersonalAnimal>())
        {
            if (EditorUtility.IsPersistent(a)) continue;
            var rs = a.GetComponentsInChildren<Renderer>(true);
            foreach (var hit in Physics.RaycastAll(a.transform.position + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                report.AppendLine($"   ground hit {GetPath(hit.collider.transform)} layer {LayerMask.LayerToName(hit.collider.gameObject.layer)} y {hit.point.y:0.00}");
            foreach (var t in Terrain.activeTerrains) { var p = t.GetPosition(); var s = t.terrainData.size; var q = a.transform.position; if (q.x >= p.x && q.x <= p.x + s.x && q.z >= p.z && q.z <= p.z + s.z) report.AppendLine($"   terrain {t.name} height {t.SampleHeight(q) + p.y:0.00}"); }
            report.AppendLine($"{GetPath(a.transform)} scene {a.gameObject.scene.name} active {a.gameObject.activeInHierarchy} enabled {a.enabled} species {a.Species} tamed {a.IsTamed} companion {a.IsActiveCompanion} pos {a.transform.position} scale {a.transform.lossyScale} renderers {rs.Count(r => r.enabled && r.gameObject.activeInHierarchy)}/{rs.Length}");
        }
        File.WriteAllText(Path.Combine(Folder, "hewan.txt"), report.ToString());
    }


    // "request-petaatas": saves the world map photo the map screen shows (peta_dunia_atas.png), the base for
    // a painted version. Same pixels and size as in game, so a repaint lines up with the pins.
    static void SaveMapPhoto()
    {
        var service = WorldMapService.Instance;
        if (service == null) return;
        if (WorldMapCaptureCamera.Request(service) is not RenderTexture source) return;
        var previous = RenderTexture.active;
        RenderTexture.active = source;
        var image = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(Folder, "peta_dunia_atas.png"), image.EncodeToPNG());
        Object.DestroyImmediate(image);
    }

    // "request-pantai": every terrain with its layers, and mesh islands (pantai.txt).
    static void ShoreReport()
    {
        var report = new System.Text.StringBuilder();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            report.AppendLine($"Terrain {GetPath(t.transform)} pos {t.transform.position} size {t.terrainData.size} data {t.terrainData.name} mat {(t.materialTemplate != null ? t.materialTemplate.name + " / " + t.materialTemplate.shader.name : "-")} drawTerrain {t.drawHeightmap}");
            var layers = t.terrainData.terrainLayers;
            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                if (l == null) { report.AppendLine($"   layer {i} null"); continue; }
                report.AppendLine($"   layer {i} {l.name} tex {(l.diffuseTexture != null ? l.diffuseTexture.name : "-")} tint {l.diffuseRemapMax} path {AssetDatabase.GetAssetPath(l)}");
            }
        }
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name.Contains("Angry") || r.name.Contains("Pulau") || (r.sharedMaterial != null && r.sharedMaterial.name.Contains("Pulau")))
                report.AppendLine($"Mesh {GetPath(r.transform)} enabled {r.enabled} mat {(r.sharedMaterial != null ? r.sharedMaterial.name + " / " + r.sharedMaterial.shader.name + " / " + AssetDatabase.GetAssetPath(r.sharedMaterial.shader) : "-")} bounds {r.bounds.center} {r.bounds.size}");
        File.WriteAllText(Path.Combine(Folder, "pantai.txt"), report.ToString());
    }

    // "request-pasirb": Pulau B's beaches used the meadow pack's TL_Sand (a dry-grass texture, orange and
    // treated as grass by the season tint). Swap it for the sand layer Pulau A and C use (pasirb.txt).
    static void FixPulauBSand()
    {
        var report = new System.Text.StringBuilder();
        const string wrongPath = "Assets/Nature  Paradaise/Art/StylizedMeadow/Terrain/Landscape/TL_Sand.terrainlayer";
        const string rightPath = "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Landscape/Layer/TL_Sand.terrainlayer";
        var wrong = AssetDatabase.LoadAssetAtPath<TerrainLayer>(wrongPath);
        var right = AssetDatabase.LoadAssetAtPath<TerrainLayer>(rightPath);
        if (wrong == null || right == null) { report.AppendLine("layer missing"); }
        else
            foreach (string guid in AssetDatabase.FindAssets("t:TerrainData", new[] { "Assets/Nature  Paradaise/Map/TerrainData/Pulau_B" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                if (data == null) continue;
                TerrainLayer[] layers = data.terrainLayers;
                int swapped = 0;
                for (int i = 0; i < layers.Length; i++)
                    if (layers[i] == wrong) { layers[i] = right; swapped++; }
                if (swapped > 0)
                {
                    Undo.RecordObject(data, "Pulau B sand layer");
                    data.terrainLayers = layers;
                    EditorUtility.SetDirty(data);
                }
                report.AppendLine($"{path}: {swapped} layer diganti");
            }
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(Folder, "pasirb.txt"), report.ToString());
    }

    // "request-pulau" (edit mode): islands, gaps between their coasts, bridges and bridge prefabs (pulau.txt,
    // jembatan_aset/*.png).
    static void IslandReport()
    {
        var report = new System.Text.StringBuilder();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        report.AppendLine($"Scene {scene.path} dirty {scene.isDirty}");
        foreach (GameObject root in scene.GetRootGameObjects())
            report.AppendLine($"Root {root.name} active {root.activeSelf} children {root.transform.childCount} pos {root.transform.position}");

        float sea = 16.48f;
        var land = new System.Collections.Generic.List<(string name, System.Collections.Generic.List<Vector2> cells, Rect box)>();
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            var data = t.terrainData; var cells = new System.Collections.Generic.List<Vector2>();
            float minX = 1e9f, minZ = 1e9f, maxX = -1e9f, maxZ = -1e9f;
            for (float x = 0; x <= data.size.x; x += 3f)
            for (float z = 0; z <= data.size.z; z += 3f)
            {
                float h = data.GetInterpolatedHeight(x / data.size.x, z / data.size.z) + t.transform.position.y;
                if (h <= sea + 0.05f) continue;
                Vector2 w = new(t.transform.position.x + x, t.transform.position.z + z);
                minX = Mathf.Min(minX, w.x); maxX = Mathf.Max(maxX, w.x); minZ = Mathf.Min(minZ, w.y); maxZ = Mathf.Max(maxZ, w.y);
                // keep only coast cells (a neighbour is sea) to keep the gap search small
                bool coast = false;
                foreach (var d in new[] { new Vector2(3, 0), new Vector2(-3, 0), new Vector2(0, 3), new Vector2(0, -3) })
                {
                    float nx = x + d.x, nz = z + d.y;
                    if (nx < 0 || nz < 0 || nx > data.size.x || nz > data.size.z) { coast = true; break; }
                    if (data.GetInterpolatedHeight(nx / data.size.x, nz / data.size.z) + t.transform.position.y <= sea + 0.05f) { coast = true; break; }
                }
                if (coast) cells.Add(w);
            }
            land.Add((GetPath(t.transform), cells, Rect.MinMaxRect(minX, minZ, maxX, maxZ)));
            report.AppendLine($"Island {GetPath(t.transform)} terrainPos {t.transform.position} size {data.size} landBox x {minX:0}..{maxX:0} z {minZ:0}..{maxZ:0} coastCells {cells.Count}");
        }
        for (int i = 0; i < land.Count; i++)
        for (int j = i + 1; j < land.Count; j++)
        {
            float best = 1e9f; Vector2 pa = default, pb = default;
            foreach (Vector2 a in land[i].cells) foreach (Vector2 b in land[j].cells)
            { float d = (a - b).sqrMagnitude; if (d < best) { best = d; pa = a; pb = b; } }
            report.AppendLine($"Gap {land[i].name} <-> {land[j].name}: {Mathf.Sqrt(best):0.0} m between {pa} and {pb}");
        }

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains("jembatan") && !n.Contains("bridge")) continue;
            if (t.parent != null && (t.parent.name.ToLowerInvariant().Contains("jembatan") || t.parent.name.ToLowerInvariant().Contains("bridge"))) continue;
            var rs = t.GetComponentsInChildren<Renderer>(true); Bounds b = default; bool has = false;
            foreach (var r in rs) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
            var source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            report.AppendLine($"Bridge {GetPath(t)} active {t.gameObject.activeInHierarchy} pos {t.position} rot {t.eulerAngles} bounds {(has ? b.center + " " + b.size : "-")} prefab {(source != null ? AssetDatabase.GetAssetPath(source) : "-")}");
        }

        string outDir = Path.Combine(Folder, "jembatan_aset");
        Directory.CreateDirectory(outDir);
        string[] prefabs = {
            "Assets/Oode studios", "Assets/BluBlu Games", "Assets/TheGamingPeople", "Assets/MaximeBrunoni/BridgesPack/Prefabs",
            "Assets/Blue Polygon/Rope Bridge 3D/Prefab" };
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", prefabs))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = Path.GetFileNameWithoutExtension(path);
            if (!file.ToLowerInvariant().Contains("bridge")) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var preview = new PreviewRenderUtility();
            try
            {
                GameObject go = (GameObject)Object.Instantiate(prefab);
                preview.AddSingleGO(go);
                var rs = go.GetComponentsInChildren<Renderer>(true); Bounds b = default; bool has = false;
                foreach (var r in rs) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
                report.AppendLine($"Prefab {path} size {(has ? b.size.ToString() : "-")} renderers {rs.Length}");
                if (!has) continue;
                float radius = b.extents.magnitude;
                preview.camera.transform.position = b.center + new Vector3(-0.8f, 0.6f, -1f).normalized * radius * 2.4f;
                preview.camera.transform.LookAt(b.center);
                preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = radius * 10f;
                preview.camera.fieldOfView = 35f;
                preview.lights[0].intensity = 1.2f; preview.lights[0].transform.rotation = Quaternion.Euler(45f, -30f, 0f);
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);
                preview.BeginStaticPreview(new Rect(0, 0, 420, 300));
                preview.camera.backgroundColor = new Color(0.55f, 0.7f, 0.8f);
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.Render(true);
                Texture2D image = preview.EndStaticPreview();
                File.WriteAllBytes(Path.Combine(outDir, file.Replace(' ', '_') + ".png"), image.EncodeToPNG());
            }
            catch (System.Exception e) { report.AppendLine($"Prefab {path} preview failed {e.Message}"); }
            finally { preview.Cleanup(); }
        }
        File.WriteAllText(Path.Combine(Folder, "pulau.txt"), report.ToString());
    }

    // "request-pulauisi" (edit mode): objects outside the Pulau_A / Pulau_C roots that stand on island A or C
    // (pulauisi.txt). These would be left behind if only the island roots moved.
    static void IslandContents()
    {
        var report = new System.Text.StringBuilder();
        Rect a = Rect.MinMaxRect(205f, 14f, 598f, 434f), c = Rect.MinMaxRect(-166f, 751f, 282f, 1348f);
        Rect b = Rect.MinMaxRect(60f, 455f, 399f, 734f);
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        void Walk(Transform t, int depth)
        {
            if (t.name == "Pulau_A" || t.name == "Pulau_C" || t.name == "Jembatan Antarpulau") return;
            Vector3 p = t.position;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0) { Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); if (t.position == Vector3.zero || bb.size.magnitude < 60f) p = bb.center; }
            Vector2 xz = new(p.x, p.z);
            bool inA = a.Contains(xz), inC = c.Contains(xz), inB = b.Contains(xz);
            bool leaf = depth >= 4 || t.childCount == 0;
            // A group that sits wholly on one island is reported once.
            if ((inA || inC) && !inB && (leaf || rs.Length == 0 || true))
            {
                bool whole = true;
                foreach (Transform child in t) { Vector2 q = new(child.position.x, child.position.z); if (!(inA ? a.Contains(q) : c.Contains(q))) { whole = false; break; } }
                if (whole && t.position != Vector3.zero) { report.AppendLine($"{(inA ? "A" : "C")}  {GetPath(t)}  pos {t.position}  children {t.childCount}"); return; }
            }
            foreach (Transform child in t) Walk(child, depth + 1);
        }
        foreach (GameObject root in scene.GetRootGameObjects()) Walk(root.transform, 0);
        File.WriteAllText(Path.Combine(Folder, "pulauisi.txt"), report.ToString());
    }

    // "request-dekat" (edit mode): moves islands A and C toward island B until the narrowest stretch of sea
    // between their coasts is about 15 m. Everything on those islands moves with them (their roots, the
    // beach dressing standing on them, and the player start). One Undo step; the scene is left unsaved.
    static System.Collections.Generic.List<Vector2> CoastCells(Terrain t, float sea)
    {
        var data = t.terrainData; var cells = new System.Collections.Generic.List<Vector2>();
        float H(float x, float z) => data.GetInterpolatedHeight(x / data.size.x, z / data.size.z) + t.transform.position.y;
        for (float x = 0; x <= data.size.x; x += 2f)
        for (float z = 0; z <= data.size.z; z += 2f)
        {
            if (H(x, z) <= sea + 0.05f) continue;
            bool coast = x < 2f || z < 2f || x > data.size.x - 2f || z > data.size.z - 2f ||
                H(x + 2f, z) <= sea + 0.05f || H(x - 2f, z) <= sea + 0.05f || H(x, z + 2f) <= sea + 0.05f || H(x, z - 2f) <= sea + 0.05f;
            if (coast) cells.Add(new Vector2(t.transform.position.x + x, t.transform.position.z + z));
        }
        return cells;
    }

    static float Gap(System.Collections.Generic.List<Vector2> fixedCells, System.Collections.Generic.List<Vector2> moving, Vector2 offset, out Vector2 from, out Vector2 to)
    {
        float best = float.MaxValue; from = to = default;
        foreach (Vector2 m in moving)
        {
            Vector2 p = m + offset;
            foreach (Vector2 f in fixedCells)
            {
                float d = (p - f).sqrMagnitude;
                if (d < best) { best = d; from = f; to = p; }
            }
        }
        return Mathf.Sqrt(best);
    }

    static Vector2 SolveOffset(System.Collections.Generic.List<Vector2> fixedCells, System.Collections.Generic.List<Vector2> moving, float target, System.Text.StringBuilder report, string label)
    {
        Vector2 offset = Vector2.zero;
        for (int i = 0; i < 40; i++)
        {
            float gap = Gap(fixedCells, moving, offset, out Vector2 from, out Vector2 to);
            if (i == 0) report.AppendLine($"{label}: jarak awal {gap:0.0} m");
            if (Mathf.Abs(gap - target) < 0.6f) break;
            Vector2 toward = (from - to).normalized;
            offset += toward * (gap - target) * 0.7f;
        }
        float final = Gap(fixedCells, moving, offset, out _, out _);
        report.AppendLine($"{label}: geser {offset} -> jarak {final:0.0} m");
        return new Vector2(Mathf.Round(offset.x * 10f) / 10f, Mathf.Round(offset.y * 10f) / 10f);
    }

    static void BringIslandsCloser()
    {
        var report = new System.Text.StringBuilder();
        const float sea = 16.48f, target = 15f;
        Terrain ta = null, tb = null, tc = null;
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            if (t.name == "Terrain_A") ta = t; else if (t.name == "Terrain_B") tb = t; else if (t.name == "Terrain_C") tc = t;
        }
        GameObject rootA = GameObject.Find("/Pulau_A"), rootC = GameObject.Find("/Pulau_C");
        if (ta == null || tb == null || tc == null || rootA == null || rootC == null)
        { File.WriteAllText(Path.Combine(Folder, "dekat.txt"), "pulau tidak ketemu"); return; }

        var coastA = CoastCells(ta, sea); var coastB = CoastCells(tb, sea); var coastC = CoastCells(tc, sea);
        Vector2 da = SolveOffset(coastB, coastA, target, report, "A-B");
        Vector2 dc = SolveOffset(coastB, coastC, target, report, "C-B");
        var shiftedA = coastA.ConvertAll(p => p + da);
        report.AppendLine($"A-C setelah geser: {Gap(shiftedA, coastC, dc, out _, out _):0.0} m");

        Rect RectOf(Terrain t) => new(t.transform.position.x, t.transform.position.z, t.terrainData.size.x, t.terrainData.size.z);
        Rect ra = RectOf(ta), rb = RectOf(tb), rc = RectOf(tc);
        var moves = new System.Collections.Generic.List<(Transform t, Vector3 by)>();
        moves.Add((rootA.transform, new Vector3(da.x, 0f, da.y)));
        moves.Add((rootC.transform, new Vector3(dc.x, 0f, dc.y)));
        GameObject dressing = GameObject.Find("/Hiasan Pantai");
        int dressA = 0, dressC = 0;
        if (dressing != null)
            foreach (Transform t in dressing.GetComponentsInChildren<Transform>(true))
            {
                if (t.childCount > 0) continue;
                Vector2 p = new(t.position.x, t.position.z);
                if (rb.Contains(p)) continue;
                if (ra.Contains(p)) { moves.Add((t, new Vector3(da.x, 0f, da.y))); dressA++; }
                else if (rc.Contains(p)) { moves.Add((t, new Vector3(dc.x, 0f, dc.y))); dressC++; }
            }
        foreach (string path in new[] { "/10_PLAYER/Player", "/20_CAMERA_LIGHTING/Main Camera" })
        {
            GameObject go = GameObject.Find(path);
            if (go == null) continue;
            Vector2 p = new(go.transform.position.x, go.transform.position.z);
            if (ra.Contains(p) && !rb.Contains(p)) moves.Add((go.transform, new Vector3(da.x, 0f, da.y)));
            else if (rc.Contains(p) && !rb.Contains(p)) moves.Add((go.transform, new Vector3(dc.x, 0f, dc.y)));
        }
        Undo.RecordObjects(moves.ConvertAll(m => (Object)m.t).ToArray(), "Dekatkan pulau A dan C");
        foreach (var (t, by) in moves) t.position += by;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        report.AppendLine($"Pulau A geser {da}, Pulau C geser {dc}; hiasan pantai ikut A {dressA}, C {dressC}; total {moves.Count} objek");
        File.WriteAllText(Path.Combine(Folder, "dekat.txt"), report.ToString());
    }

    // "request-jsungai" (edit mode): the river bridge groups, child by child (jsungai.txt).
    static void RiverBridgeReport()
    {
        var report = new System.Text.StringBuilder();
        foreach (string path in new[] { "/Pulau_A/Bangunan dan Akses/Jembatan_Sungai_Pulau_A",
                     "/30_WORLD/Environment/Terrain_Map/Pulau_B/Sungai dan Penyeberangan", "/Pulau_C" })
        {
            GameObject root = GameObject.Find(path);
            if (root == null) { report.AppendLine($"{path} tidak ada"); continue; }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                int depth = 0; for (Transform p = t; p != root.transform; p = p.parent) depth++;
                if (depth > 3) continue;
                if (path == "/Pulau_C" && !t.name.ToLowerInvariant().Contains("jembatan") && !t.name.ToLowerInvariant().Contains("sungai") && depth > 1) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true); Bounds b = default; bool has = false;
                foreach (var r in rs) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
                var cols = t.GetComponents<Collider>();
                var mf = t.GetComponent<MeshFilter>();
                report.AppendLine($"{new string(' ', depth * 2)}{(t.gameObject.activeSelf ? "" : "[OFF] ")}{(t.gameObject.activeInHierarchy ? "" : "[hidden] ")}{t.name}  pos {t.position}  rot {t.eulerAngles.y:0}  size {(has ? b.size.ToString() : "-")}  mesh {(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-")}  colliders {cols.Length}  comps {string.Join(",", System.Array.ConvertAll(t.GetComponents<Component>(), c => c.GetType().Name))}");
            }
        }
        File.WriteAllText(Path.Combine(Folder, "jsungai.txt"), report.ToString());
    }

    // "request-jembatan" (edit mode): rebuilds the bridges. River bridges on A and B become one clean arched
    // wooden bridge each (SM_Bridge), sized to the old span; the two sea crossings get the Rimba bridge.
    // Old bridges are switched off, not deleted. One Undo group; scene left unsaved (jembatan.txt).
    const string RimbaPrefab = "Assets/Nature  Paradaise/mesh/World/Bridges/Rimba/Jembatan.prefab";
    const string RiverPrefab = "Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/SM_Bridge.prefab";

    // Terrains overlap (Terrain_B's tile reaches under Pulau A's shore); the highest surface is the real ground.
    static Terrain TerrainAt(Vector3 p)
    {
        Terrain best = null; float bestHeight = float.NegativeInfinity;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 local = p - t.transform.position; Vector3 size = t.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x > size.x || local.z > size.z) continue;
            float h = t.SampleHeight(p) + t.transform.position.y;
            if (h > bestHeight) { bestHeight = h; best = t; }
        }
        return best;
    }

    static float GroundAt(Vector3 p)
    {
        Terrain t = TerrainAt(p);
        return t != null ? t.SampleHeight(p) + t.transform.position.y : float.NaN;
    }

    static Bounds LocalMeshBounds(GameObject go)
    {
        var mf = go.GetComponentInChildren<MeshFilter>();
        Bounds b = mf.sharedMesh.bounds;
        // into the prefab root's space
        Matrix4x4 m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        Bounds r = new(m.MultiplyPoint3x4(b.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            r.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one)));
        return r;
    }

    // Puts a bridge whose long axis is local "axis" (X or Z) so its two ends rest on a and b.
    static GameObject PlaceBridge(GameObject prefab, Transform parent, string name, Vector3 a, Vector3 b, bool alongX,
        float width, float endsAtLocalY, System.Text.StringBuilder report)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Jembatan baru");
        go.name = name;
        Bounds local = LocalMeshBounds(go);
        float meshLength = alongX ? local.size.x : local.size.z;
        float meshWidth = alongX ? local.size.z : local.size.x;
        Vector3 flat = new(b.x - a.x, 0f, b.z - a.z);
        float span = flat.magnitude;
        float lengthScale = span / meshLength;
        float widthScale = width / meshWidth;
        float heightScale = Mathf.Clamp(Mathf.Sqrt(lengthScale), 0.8f, 1.35f);
        go.transform.localScale = alongX ? new Vector3(lengthScale, heightScale, widthScale) : new Vector3(widthScale, heightScale, lengthScale);
        float pitch = Mathf.Atan2(b.y - a.y, span) * Mathf.Rad2Deg;
        Quaternion yaw = alongX ? Quaternion.LookRotation(Vector3.Cross(flat.normalized, Vector3.up)) * Quaternion.identity
                                : Quaternion.LookRotation(flat.normalized);
        // LookRotation(cross) points local Z sideways so local X runs from a to b.
        Quaternion rotation = alongX ? Quaternion.LookRotation(-Vector3.Cross(flat.normalized, Vector3.up), Vector3.up) : yaw;
        Vector3 axisWorld = rotation * (alongX ? Vector3.right : Vector3.forward);
        if (Vector3.Dot(axisWorld, flat) < 0f) rotation = rotation * Quaternion.Euler(0f, 180f, 0f);
        Vector3 tiltAxis = rotation * (alongX ? Vector3.forward : Vector3.right);
        rotation = Quaternion.AngleAxis(alongX ? pitch : -pitch, tiltAxis) * rotation;
        go.transform.rotation = rotation;
        Vector3 mid = (a + b) * 0.5f;
        Vector3 centreOffset = rotation * Vector3.Scale(new Vector3(local.center.x, endsAtLocalY, local.center.z), go.transform.localScale);
        go.transform.position = mid - centreOffset;
        report.AppendLine($"  {name}: bentang {span:0.0} m, lebar {width:0.0} m, skala {go.transform.localScale}, beda tinggi ujung {b.y - a.y:0.00} m");
        return go;
    }

    static void RebuildBridges()
    {
        var report = new System.Text.StringBuilder();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        if (AssetDatabase.LoadAssetAtPath<GameObject>(RimbaPrefab) == null)
            EditorApplication.ExecuteMenuItem("Tools/Rimba/Buat Prefab");
        var rimba = AssetDatabase.LoadAssetAtPath<GameObject>(RimbaPrefab);
        var river = AssetDatabase.LoadAssetAtPath<GameObject>(RiverPrefab);
        report.AppendLine($"Rimba prefab {(rimba != null)}  SM_Bridge {(river != null)}");
        if (rimba == null || river == null) { File.WriteAllText(Path.Combine(Folder, "jembatanbaru.txt"), report.ToString()); return; }
        {
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(rimba);
            report.AppendLine($"Rimba mesh bounds (lokal) {LocalMeshBounds(probe).center} {LocalMeshBounds(probe).size}");
            Object.DestroyImmediate(probe);
        }

        // ---- river bridges ----
        report.AppendLine("Jembatan sungai:");
        var rivers = new System.Collections.Generic.List<Transform>();
        GameObject groupA = GameObject.Find("/Pulau_A/Bangunan dan Akses/Jembatan_Sungai_Pulau_A");
        GameObject groupB = GameObject.Find("/30_WORLD/Environment/Terrain_Map/Pulau_B/Sungai dan Penyeberangan");
        foreach (GameObject g in new[] { groupA, groupB })
        {
            if (g == null) continue;
            for (int i = g.transform.childCount - 1; i >= 0; i--)
            {
                Transform t = g.transform.GetChild(i);
                if (t.name.EndsWith(" (baru)")) Undo.DestroyObjectImmediate(t.gameObject);
                else if (t.name.StartsWith("Jembatan")) rivers.Add(t);
            }
        }
        foreach (Transform old in rivers)
        {
            Transform model = old.Find("Model Jembatan") ?? old;
            var mf = model.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { report.AppendLine($"  {old.name}: tanpa mesh, dilewati"); continue; }
            Bounds mb = mf.sharedMesh.bounds;
            Vector3 size = Vector3.Scale(mb.size, model.lossyScale);
            Vector3 oldAxis = size.x >= size.z ? model.right : model.forward;
            oldAxis.y = 0f; oldAxis.Normalize();
            Vector3 centre = model.TransformPoint(mb.center);
            float bed = GroundAt(centre);
            // Shortest way across the low ground (the river bed) within 40 degrees of the old crossing.
            float Reach(Vector3 dir)
            {
                for (float d = 0.5f; d < 30f; d += 0.5f)
                    if (GroundAt(centre + dir * d) > bed + 0.9f) return d;
                return 30f;
            }
            Vector3 bestAxis = oldAxis; float bestLength = float.MaxValue, bestOffset = 0f;
            for (int deg = -40; deg <= 40; deg += 4)
            {
                Vector3 dir = Quaternion.Euler(0f, deg, 0f) * oldAxis;
                float forward = Reach(dir), back = Reach(-dir);
                if (forward + back < bestLength) { bestLength = forward + back; bestAxis = dir; bestOffset = (forward - back) * 0.5f; }
            }
            Vector3 mid = centre + bestAxis * bestOffset;
            float span = Mathf.Clamp(bestLength + 4f, 9f, 20f);
            Vector3 a = mid - bestAxis * span * 0.5f, b = mid + bestAxis * span * 0.5f;
            a.y = GroundAt(a); b.y = GroundAt(b);
            if (float.IsNaN(a.y) || float.IsNaN(b.y)) { report.AppendLine($"  {old.name}: tanah ujung tidak ketemu"); continue; }
            report.AppendLine($"  {old.name}: sungai {bestLength:0.0} m, putar {Vector3.SignedAngle(oldAxis, bestAxis, Vector3.up):0} deg");
            PlaceBridge(rimba, old.parent, old.name + " (baru)", a, b, true, 4.2f, 0f, report);
            if (old.gameObject.activeSelf) { Undo.RecordObject(old.gameObject, "Matikan jembatan lama"); old.gameObject.SetActive(false); }
        }

        // ---- sea crossings ----
        report.AppendLine("Jembatan antar pulau:");
        GameObject oldCrossings = GameObject.Find("/Jembatan Antarpulau");
        var crossingRoot = GameObject.Find("/Jembatan Antarpulau Rimba");
        if (crossingRoot == null)
        {
            crossingRoot = new GameObject("Jembatan Antarpulau Rimba");
            Undo.RegisterCreatedObjectUndo(crossingRoot, "Jembatan Rimba");
        }

        for (int i = crossingRoot.transform.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(crossingRoot.transform.GetChild(i).gameObject);
        var pairs = new[] {
            ("Jembatan Rimba A-B", new Vector3(318.3f, 0f, 469.8f), new Vector3(321.8f, 0f, 450.0f)),
            ("Jembatan Rimba B-C", new Vector3(211.0f, 0f, 727.0f), new Vector3(213.0f, 0f, 752.5f)) };
        foreach (var (name, fromB, toOther) in pairs)
        {
            Vector3 dir = toOther - fromB; dir.y = 0f; dir.Normalize();
            Terrain tb = TerrainAt(fromB), to = TerrainAt(toOther);
            // walk from each island toward the other to the last ground above the sea, then step 2.5 m inland
            Vector3 Coast(Vector3 start, Vector3 step, Terrain t)
            {
                Vector3 p = start;
                for (int i = 0; i < 200; i++)
                {
                    Vector3 n = p + step * 0.5f;
                    float h = GroundAt(n);
                    if (h < 16.48f + 0.35f) break;
                    p = n;
                }
                return p;
            }
            Vector3 coastB = Coast(fromB - dir * 6f, dir, tb), coastO = Coast(toOther + dir * 6f, -dir, to);
            Vector3 a = coastB - dir * 2.5f, b = coastO + dir * 2.5f;
            a.y = GroundAt(a); b.y = GroundAt(b);
            var go = PlaceBridge(rimba, crossingRoot.transform, name, a, b, true, 4.8f, 0f, report);
        }
        if (oldCrossings != null) { Undo.RecordObject(oldCrossings, "Matikan jembatan antar pulau lama"); oldCrossings.SetActive(false); }

        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "jembatanbaru.txt"), report.ToString());
    }

    // "request-profil" containing "x1 z1 x2 z2": ground height every metre along that line (profil.txt).
    static void GroundProfile(string args)
    {
        var v = System.Array.ConvertAll(args.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries), float.Parse);
        Vector3 a = new(v[0], 0f, v[1]), b = new(v[2], 0f, v[3]);
        var report = new System.Text.StringBuilder();
        float length = Vector3.Distance(a, b);
        for (float d = 0f; d <= length; d += 1f)
        {
            Vector3 p = Vector3.Lerp(a, b, d / length);
            Terrain t = TerrainAt(p);
            report.AppendLine($"{d:0} ({p.x:0.0},{p.z:0.0}) {(t != null ? t.name : "-")} {GroundAt(p):0.00}");
        }
        File.WriteAllText(Path.Combine(Folder, "profil.txt"), report.ToString());
    }

    // "request-rapikan": one "(baru)" bridge per old bridge, old one off (rapikan.txt).
    static void TidyBridges()
    {
        var report = new System.Text.StringBuilder();
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (!go.name.EndsWith(" (baru)") || go.transform.parent == null) continue;
            string key = go.transform.parent.GetInstanceID() + "/" + go.name;
            if (!seen.Add(key)) { report.AppendLine($"hapus duplikat {go.name}"); Undo.DestroyObjectImmediate(go); continue; }
            Transform old = go.transform.parent.Find(go.name.Substring(0, go.name.Length - 6));
            for (int i = 0; i < go.transform.parent.childCount; i++)
            {
                Transform s = go.transform.parent.GetChild(i);
                if (s.name + " (baru)" != go.name || !s.gameObject.activeSelf) continue;
                Undo.RecordObject(s.gameObject, "Matikan jembatan lama"); s.gameObject.SetActive(false);
                report.AppendLine($"matikan lama {s.name}");
            }
            report.AppendLine($"ok {go.name} di {go.transform.position}");
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "rapikan.txt"), report.ToString());
    }

    // "request-urpjembatan": Built-in Standard materials -> URP Lit (urpjembatan.txt). The file may list folders, one per line;
    // empty means the two bridge packs.
    static void ConvertBridgeMaterials(string[] folders = null)
    {
        var report = new System.Text.StringBuilder();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (folders == null || folders.Length == 0)
            folders = new[] { "Assets/TheGamingPeople/Shed Bridge Tools and Fences", "Assets/Blue Polygon/Rope Bridge 3D" };
        foreach (string folder in folders)
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || m.shader.name.StartsWith("Universal Render Pipeline")) continue;
                string was = m.shader.name;
                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                Texture metal = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                Texture occl = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
                bool cutout = m.HasProperty("_Mode") && Mathf.RoundToInt(m.GetFloat("_Mode")) == 1;
                Undo.RecordObject(m, "URP jembatan");
                m.shader = lit;
                m.SetTexture("_BaseMap", main); m.SetColor("_BaseColor", color);
                if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                if (metal != null) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (occl != null) { m.SetTexture("_OcclusionMap", occl); m.EnableKeyword("_OCCLUSIONMAP"); }
                m.SetFloat("_Smoothness", 0.2f);
                if (cutout) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); }
                EditorUtility.SetDirty(m);
                report.AppendLine($"{path}: {was} -> URP Lit, tex {(main != null ? main.name : "-")}");
            }
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(Folder, "urpjembatan.txt"), report.ToString());
    }

    // "request-variasi": varied bridges from the imported packs. Each bridge gets its own unscaled walk surface
    // (boxes that follow the deck, filling plank gaps and the step onto the bank) plus side rails; the model's own
    // colliders are switched off. Inter-island bridges also get a street lamp at each end (lit at night by
    // OutdoorNightLighting). One Undo group, scene not saved (variasi.txt).
    static Bounds AllMeshBounds(GameObject go)
    {
        Bounds r = default; bool has = false;
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one));
                if (!has) { r = new Bounds(p, Vector3.zero); has = true; } else r.Encapsulate(p);
            }
        }
        return r;
    }

    static GameObject PlaceVaried(GameObject prefab, Transform parent, string name, Vector3 a, Vector3 b, float width, float heightScale, float lift,
        System.Text.StringBuilder report)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(go, "Jembatan variasi");
        go.name = name;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        Bounds local = AllMeshBounds(go);
        bool alongX = local.size.x >= local.size.z;
        float meshLength = alongX ? local.size.x : local.size.z, meshWidth = alongX ? local.size.z : local.size.x;
        Vector3 flat = new(b.x - a.x, 0f, b.z - a.z);
        float span = flat.magnitude;
        Vector3 dir = flat / span;
        float ls = span / meshLength, ws = width / meshWidth, hs = Mathf.Clamp((ls + ws) * 0.5f, 0.7f, 1.6f);
        if (heightScale > 0f) hs = heightScale;
        go.transform.localScale = alongX ? new Vector3(ls, hs, ws) : new Vector3(ws, hs, ls);
        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
        if (alongX) rot *= Quaternion.Euler(0f, -90f, 0f);
        go.transform.rotation = rot;
        Vector3 centre = (a + b) * 0.5f;
        Vector3 off = rot * Vector3.Scale(new Vector3(local.center.x, local.min.y, local.center.z), go.transform.localScale);
        go.transform.position = centre - off;

        // switch off the model's own colliders; temporary mesh colliders to read the deck surface
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) { Undo.RecordObject(c, "Collider"); c.enabled = false; }
        var temp = new System.Collections.Generic.List<MeshCollider>();
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc); }
        Physics.SyncTransforms();
        int n = Mathf.Max(4, Mathf.CeilToInt(span / 0.6f));
        var deck = new float[n + 1]; var found = new bool[n + 1];
        float top = centre.y + 40f;
        for (int i = 0; i <= n; i++)
        {
            Vector3 p = a + (b - a) * (i / (float)n); p.y = top;
            float best = float.NegativeInfinity;
            foreach (Vector3 side in new[] { Vector3.zero, Vector3.Cross(dir, Vector3.up) * width * 0.2f, -Vector3.Cross(dir, Vector3.up) * width * 0.2f })
                foreach (RaycastHit hit in Physics.RaycastAll(p + side, Vector3.down, 80f))
                    if (hit.collider is MeshCollider mc && temp.Contains(mc) && hit.point.y > best) best = hit.point.y;
            if (best > float.NegativeInfinity) { deck[i] = best; found[i] = true; }
        }
        foreach (MeshCollider mc in temp) Object.DestroyImmediate(mc);
        // fill holes by interpolation
        for (int i = 0; i <= n; i++)
            if (!found[i])
            {
                int l = i - 1; while (l >= 0 && !found[l]) l--;
                int r = i + 1; while (r <= n && !found[r]) r++;
                deck[i] = l >= 0 && r <= n ? Mathf.Lerp(deck[l], deck[r], (i - l) / (float)(r - l)) : l >= 0 ? deck[l] : r <= n ? deck[r] : centre.y;
            }
        // seat the ends on the banks
        int e0 = Mathf.Min(1, n), e1 = Mathf.Max(n - 1, 0);
        float shift = ((a.y - deck[e0]) + (b.y - deck[e1])) * 0.5f + 0.05f + lift;
        go.transform.position += Vector3.up * shift;
        for (int i = 0; i <= n; i++) deck[i] += shift;

        // walk surface
        var walk = new GameObject(name + " - Lantai");
        Undo.RegisterCreatedObjectUndo(walk, "Lantai jembatan");
        walk.transform.SetParent(parent, true);
        walk.layer = go.layer;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        var pts = new System.Collections.Generic.List<Vector3>();
        Vector3 bankA = a - dir * 1.2f; bankA.y = GroundAt(bankA);
        Vector3 bankB = b + dir * 1.2f; bankB.y = GroundAt(bankB);
        if (!float.IsNaN(bankA.y)) pts.Add(bankA);
        for (int i = 0; i <= n; i++) { Vector3 p = a + (b - a) * (i / (float)n); p.y = deck[i]; pts.Add(p); }
        if (!float.IsNaN(bankB.y)) pts.Add(bankB);
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            Vector3 p0 = pts[i], p1 = pts[i + 1], seg = p1 - p0;
            var s = new GameObject("Segmen " + i);
            s.transform.SetParent(walk.transform, false);
            s.layer = go.layer;
            s.transform.position = (p0 + p1) * 0.5f;
            s.transform.rotation = Quaternion.LookRotation(seg.normalized, Vector3.up);
            var box = s.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.1f, 0f);
            box.size = new Vector3(width * 0.85f, 0.2f, seg.magnitude + 0.05f);
            if (i == 0 || i + 2 == pts.Count) continue; // no rails on the bank steps
            foreach (float sgn in new[] { -1f, 1f })
            {
                var rail = s.AddComponent<BoxCollider>();
                rail.center = new Vector3(sgn * (width * 0.5f), 0.55f, 0f);
                rail.size = new Vector3(0.2f, 1.1f, seg.magnitude + 0.05f);
            }
        }
        float peak = Mathf.Max(deck); float low = Mathf.Min(deck);
        report.AppendLine($"  {name}: {prefab.name}, bentang {span:0.0} m, lebar {width:0.0} m, lantai {low:0.00}..{peak:0.00}, tanah {a.y:0.00}/{b.y:0.00}, lubang diisi {System.Array.FindAll(found, f => !f).Length}");
        return go;
    }

    static void VariedBridges()
    {
        var report = new System.Text.StringBuilder();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        GameObject P(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
        GameObject rope = P("Assets/Blue Polygon/Rope Bridge 3D/Prefab/rope_bridge.prefab");
        GameObject pier = P("Assets/TheGamingPeople/Shed Bridge Tools and Fences/Prefabs/FullBridge.prefab");
        GameObject hanging = P("Assets/MaximeBrunoni/BridgesPack/Prefabs/BridgeHanging.prefab");
        GameObject rock = P("Assets/MaximeBrunoni/BridgesPack/Prefabs/BridgeRock.prefab");
        GameObject plank = P("Assets/Oode studios/Lowpoly nature/Prefabs/Bridges/Bridge.prefab");
        GameObject arch = P("Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/SM_Bridge.prefab");
        GameObject lamp = P("Assets/Nature  Paradaise/Prefabs/World/Lampu Jalan Kayu.prefab");
        var choice = new System.Collections.Generic.Dictionary<string, (GameObject prefab, float width)> {
            { "Jembatan_01_Dermaga_ke_Pasar", (rock, 4.2f) },
            { "Jembatan_02_Pasar_ke_Tambang", (plank, 3.2f) },
            { "Jembatan_03_Akses_Sapi", (arch, 3.4f) },
            { "Jembatan_04_Jalur_Bukit_Timur", (hanging, 3.0f) },
            { "Jembatan_05_Tepian_Timur", (plank, 3.2f) },
            { "Jembatan_06_Pesisir_Selatan", (arch, 3.4f) },
            { "Jembatan Sungai Barat", (rock, 4.2f) },
            { "Jembatan Sungai Utara", (rope, 2.8f) } };

        report.AppendLine("Jembatan sungai:");
        foreach (string path in new[] { "/Pulau_A/Bangunan dan Akses/Jembatan_Sungai_Pulau_A", "/30_WORLD/Environment/Terrain_Map/Pulau_B/Sungai dan Penyeberangan" })
        {
            GameObject g = GameObject.Find(path);
            if (g == null) continue;
            var olds = new System.Collections.Generic.List<Transform>();
            for (int i = g.transform.childCount - 1; i >= 0; i--)
            {
                Transform t = g.transform.GetChild(i);
                if (t.name.EndsWith(" (baru)") || t.name.EndsWith(" (baru) - Lantai")) Undo.DestroyObjectImmediate(t.gameObject);
                else if (choice.ContainsKey(t.name)) olds.Add(t);
            }
            foreach (Transform old in olds)
            {
                Transform model = old.Find("Model Jembatan") ?? old.Find("Dek dan Pagar/Model Jembatan") ?? old;
                var mf = model.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) { report.AppendLine($"  {old.name}: tanpa mesh"); continue; }
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 size = Vector3.Scale(mb.size, model.lossyScale);
                Vector3 oldAxis = size.x >= size.z ? model.right : model.forward; oldAxis.y = 0f; oldAxis.Normalize();
                Vector3 c = model.TransformPoint(mb.center);
                float bed = GroundAt(c);
                float Reach(Vector3 d) { for (float s = 0.5f; s < 30f; s += 0.5f) if (GroundAt(c + d * s) > bed + 0.9f) return s; return 30f; }
                Vector3 axis = oldAxis; float len = float.MaxValue, shiftMid = 0f;
                for (int deg = -40; deg <= 40; deg += 4)
                {
                    Vector3 d = Quaternion.Euler(0f, deg, 0f) * oldAxis;
                    float f = Reach(d), k = Reach(-d);
                    if (f + k < len) { len = f + k; axis = d; shiftMid = (f - k) * 0.5f; }
                }
                Vector3 mid = c + axis * shiftMid;
                float span = Mathf.Clamp(len + 5f, 10f, 20f);
                Vector3 a = mid - axis * span * 0.5f, b = mid + axis * span * 0.5f;
                a.y = GroundAt(a); b.y = GroundAt(b);
                var (prefab, width) = choice[old.name];
                PlaceVaried(prefab, old.parent, old.name + " (baru)", a, b, width, -1f, 0f, report);
                if (old.gameObject.activeSelf) { Undo.RecordObject(old.gameObject, "Matikan"); old.gameObject.SetActive(false); }
            }
        }

        report.AppendLine("Jembatan antar pulau:");
        var root = GameObject.Find("/Jembatan Antarpulau Rimba");
        if (root != null) Undo.DestroyObjectImmediate(root);
        root = new GameObject("Jembatan Antarpulau Baru");
        Undo.RegisterCreatedObjectUndo(root, "Jembatan antar pulau");
        var crossings = new[] {
            ("Jembatan A-B", new Vector3(318.3f, 0f, 469.8f), new Vector3(321.8f, 0f, 450.0f), rope, 3.2f, 0.35f, 0.35f),
            ("Jembatan B-C", new Vector3(211.0f, 0f, 727.0f), new Vector3(213.0f, 0f, 752.5f), pier, 3.6f, -1f, 0f) };
        foreach (var (name, fromB, toOther, prefab, width, hsOverride, lift) in crossings)
        {
            Vector3 dir = toOther - fromB; dir.y = 0f; dir.Normalize();
            Vector3 Coast(Vector3 start, Vector3 step)
            {
                Vector3 p = start;
                for (int i = 0; i < 200; i++) { Vector3 q = p + step * 0.5f; if (GroundAt(q) < 16.48f + 0.35f) break; p = q; }
                return p;
            }
            Vector3 a = Coast(fromB - dir * 6f, dir) - dir * 2.5f, b = Coast(toOther + dir * 6f, -dir) + dir * 2.5f;
            a.y = GroundAt(a); b.y = GroundAt(b);
            PlaceVaried(prefab, root.transform, name, a, b, width, hsOverride, lift, report);
            if (lamp != null)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                foreach (var (end, side, face) in new[] { (a - dir * 1.5f, right, dir), (b + dir * 1.5f, -right, -dir) })
                {
                    Vector3 p = end + side * (width * 0.5f + 0.9f); p.y = GroundAt(p);
                    var l = (GameObject)PrefabUtility.InstantiatePrefab(lamp, root.transform);
                    Undo.RegisterCreatedObjectUndo(l, "Lampu jembatan");
                    l.name = name + " - Lampu";
                    l.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-side, Vector3.up));
                }
            }
        }
        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "variasi.txt"), report.ToString());
    }

    // "request-pulihkan" lists old bridge names: removes their "(baru)" replacement and walk surface and
    // switches the original bridge back on (pulihkan.txt).
    static void RestoreBridges(string names)
    {
        var report = new System.Text.StringBuilder();
        var wanted = new System.Collections.Generic.HashSet<string>(names.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries));
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go == null || go.transform.parent == null) continue;
            string n = go.name;
            string baseName = n.EndsWith(" (baru) - Lantai") ? n.Substring(0, n.Length - 16) : n.EndsWith(" (baru)") ? n.Substring(0, n.Length - 7) : null;
            if (baseName != null && wanted.Contains(baseName)) { report.AppendLine($"hapus {n}"); Undo.DestroyObjectImmediate(go); continue; }
            if (wanted.Contains(n) && !go.activeSelf && go.scene.IsValid())
            { Undo.RecordObject(go, "Pulihkan"); go.SetActive(true); report.AppendLine($"nyalakan {n} di {go.transform.position}"); }
        }
        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "pulihkan.txt"), report.ToString());
    }

    // "request-cek" containing a scene path: every renderer below it (cek.txt).
    static void RendererCheck(string path)
    {
        var report = new System.Text.StringBuilder();
        GameObject root = GameObject.Find(path.Trim());
        if (root == null) report.AppendLine("tidak ada " + path);
        else foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            report.AppendLine($"{r.name} en {r.enabled} act {r.gameObject.activeInHierarchy} layer {r.gameObject.layer} bounds {r.bounds.center} {r.bounds.size} lossy {r.transform.lossyScale} mats {string.Join(",", System.Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name + "/" + m.shader.name : "null"))}");
        File.WriteAllText(Path.Combine(Folder, "cek.txt"), report.ToString());
    }

    // "request-ivysambung": inter-island crossings as chained Ivy bridges, with a street lamp at each end
    // (lit at night by OutdoorNightLighting). The old "Jembatan Antarpulau" is only switched off (ivysambung.txt).
    static void IvyCrossings()
    {
        var report = new System.Text.StringBuilder();
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        GameObject old = GameObject.Find("/Jembatan Antarpulau");
        if (old != null) { Undo.RecordObject(old, "Matikan"); old.SetActive(false); }
        foreach (string n in new[] { "/Jembatan Antarpulau Ivy", "/Jembatan Antarpulau Baru", "/Jembatan Antarpulau Rimba" })
        { GameObject g = GameObject.Find(n); if (g != null) Undo.DestroyObjectImmediate(g); }
        var root = new GameObject("Jembatan Antarpulau Ivy");
        Undo.RegisterCreatedObjectUndo(root, "Jembatan antar pulau");
        GameObject lamp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Nature  Paradaise/Prefabs/World/Lampu Jalan Kayu.prefab");
        var crossings = new[] {
            ("Jembatan A-B", new Vector3(318.3f, 0f, 469.8f), new Vector3(321.8f, 0f, 450.0f)),
            ("Jembatan B-C", new Vector3(211.0f, 0f, 727.0f), new Vector3(213.0f, 0f, 752.5f)) };
        foreach (var (name, fromB, toOther) in crossings)
        {
            Vector3 dir = toOther - fromB; dir.y = 0f; dir.Normalize();
            Vector3 Coast(Vector3 start, Vector3 step)
            {
                Vector3 p = start;
                for (int i = 0; i < 200; i++) { Vector3 q = p + step * 0.5f; if (GroundAt(q) < 16.48f + 0.35f) break; p = q; }
                return p;
            }
            Vector3 a = Coast(fromB - dir * 6f, dir) - dir * 1.5f, b = Coast(toOther + dir * 6f, -dir) + dir * 1.5f;
            a.y = GroundAt(a); b.y = GroundAt(b);
            report.AppendLine($"{name}: {a} -> {b}, bentang {Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z)):0.0} m");
            GptBridgeTrial.PlaceChain("Jembatan_Ivy", a, b, root.transform, name, report);
            if (lamp == null) continue;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            foreach (var (end, side) in new[] { (a - dir * 3f, right), (b + dir * 3f, -right) })
            {
                Vector3 p = end + side * 2.4f; p.y = GroundAt(p);
                var l = (GameObject)PrefabUtility.InstantiatePrefab(lamp, root.transform);
                Undo.RegisterCreatedObjectUndo(l, "Lampu");
                l.name = name + " - Lampu";
                l.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-side, Vector3.up));
            }
        }
        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "ivysambung.txt"), report.ToString());
    }

    // "request-rimbaantar": the two inter-island crossings as one Rimba lantern bridge each; replaces the Ivy
    // chain; the old "Jembatan Antarpulau" stays switched off (rimbaantar.txt).
    static void RimbaCrossings()
    {
        var report = new System.Text.StringBuilder();
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        var rimba = AssetDatabase.LoadAssetAtPath<GameObject>(RimbaPrefab);
        if (rimba == null) { report.AppendLine("prefab Rimba tidak ada"); File.WriteAllText(Path.Combine(Folder, "rimbaantar.txt"), report.ToString()); return; }
        GameObject old = GameObject.Find("/Jembatan Antarpulau");
        if (old != null) { Undo.RecordObject(old, "Matikan"); old.SetActive(false); }
        foreach (string n in new[] { "/Jembatan Antarpulau Ivy", "/Jembatan Antarpulau Baru", "/Jembatan Antarpulau Rimba" })
        { GameObject g = GameObject.Find(n); if (g != null) Undo.DestroyObjectImmediate(g); }
        var root = new GameObject("Jembatan Antarpulau Rimba");
        Undo.RegisterCreatedObjectUndo(root, "Jembatan Rimba");
        var pairs = new[] {
            ("Jembatan Rimba A-B", new Vector3(318.3f, 0f, 469.8f), new Vector3(321.8f, 0f, 450.0f)),
            ("Jembatan Rimba B-C", new Vector3(211.0f, 0f, 727.0f), new Vector3(213.0f, 0f, 752.5f)) };
        foreach (var (name, fromB, toOther) in pairs)
        {
            Vector3 dir = toOther - fromB; dir.y = 0f; dir.Normalize();
            Vector3 Coast(Vector3 start, Vector3 step)
            {
                Vector3 p = start;
                for (int i = 0; i < 200; i++) { Vector3 q = p + step * 0.5f; if (GroundAt(q) < 16.48f + 0.35f) break; p = q; }
                return p;
            }
            Vector3 a = Coast(fromB - dir * 6f, dir) - dir * 2.5f, b = Coast(toOther + dir * 6f, -dir) + dir * 2.5f;
            a.y = GroundAt(a); b.y = GroundAt(b);
            PlaceBridge(rimba, root.transform, name, a, b, true, 4.8f, 0f, report);
        }
        Undo.CollapseUndoOperations(group);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        File.WriteAllText(Path.Combine(Folder, "rimbaantar.txt"), report.ToString());
    }
    // "request-toko": every shop-like thing and map marker in the loaded world (toko.txt).
    static void ShopReport()
    {
        var report = new System.Text.StringBuilder();
        foreach (var s in Object.FindObjectsByType<ShopFront>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            report.AppendLine($"ShopFront {GetPath(s.transform)} active {s.gameObject.activeInHierarchy} catalog {(s.catalog != null ? s.catalog.name + " '" + s.catalog.displayName + "'" : "-")} pos {s.transform.position}");
        foreach (var s in Object.FindObjectsByType<UpgradeShopFront>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            report.AppendLine($"Upgrade {GetPath(s.transform)} kind {s.kind} pos {s.transform.position}");
        foreach (var s in Object.FindObjectsByType<MarketStand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            report.AppendLine($"Market {GetPath(s.transform)} pos {s.transform.position}");
        foreach (var s in Object.FindObjectsByType<ShopWorldLabel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var t = s.GetComponentInChildren<TMPro.TMP_Text>(true);
            report.AppendLine($"Label {GetPath(s.transform)} text '{(t != null ? t.text : "-")}' pos {s.transform.position}");
        }
        foreach (var m in WorldMapMarker.All)
            report.AppendLine($"Marker {(m != null ? GetPath(m.transform) + " '" + m.DisplayName + "' " + m.Category + " visible " + m.IsVisible : "null")}");
        var service = WorldMapService.Instance;
        if (service != null)
            foreach (var m in service.CurrentStaticMarkers)
                report.AppendLine($"Static {m.markerId} '{m.displayName}' {m.category} unlocked {service.IsMarkerUnlocked(m.markerId)} follow {m.sceneObjectName}");
        File.WriteAllText(Path.Combine(Folder, "toko.txt"), report.ToString());
    }
    static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent) + "/" + t.name;

    [MenuItem(MenuPath)]
    static void CaptureMenu() => Capture("");

    static void Capture(string prefix)
    {
        string folder = Folder;
        Directory.CreateDirectory(folder);
        var report = new System.Text.StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).ToArray();
        MeshRenderer ocean = renderers.FirstOrDefault(r => r.name == "Water");
        Terrain[] terrains = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(false)).ToArray();

        if (ocean != null && terrains.Length > 0 && TryFindBeach(terrains, ocean.transform.position.y, Vector3.forward, out Vector3 beach))
        {
            Rings(beach + new Vector3(1.5f, 0, 3f));
            Shot(beach + new Vector3(0, 0, 5f), Path.Combine(folder, prefix + "laut.png"), 24f, report);
        }
        else report.AppendLine("no beach found");

        foreach (MeshRenderer water in renderers.Where(r => r != ocean && r.sharedMaterial != null &&
                     (r.sharedMaterial.name.Contains("Danau") || r.sharedMaterial.name.Contains("Sungai")))
                     .GroupBy(r => r.sharedMaterial.name).Select(g => g.First()))
        {
            Bounds b = water.bounds;
            Shot(new Vector3(b.center.x, b.max.y, b.center.z), Path.Combine(folder, prefix + water.sharedMaterial.name + ".png"), 16f, report);
        }
        File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString());
        Debug.Log("[WaterPreviewCapture] " + folder);
    }

    // Play mode only: puts the player in the shallows of the beach so the game camera looks at the sea.
    static void MovePlayerTo(Vector3 spot)
    {
        Terrain under = Terrain.activeTerrains.FirstOrDefault(t => t.terrainData.bounds.Contains(new Vector3(spot.x - t.GetPosition().x, t.terrainData.bounds.center.y, spot.z - t.GetPosition().z)));
        if (under != null) spot.y = under.SampleHeight(spot) + under.GetPosition().y + .05f;
        var player = Object.FindFirstObjectByType<PlayerController>();
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (player == null) return;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = spot;
        if (controller != null) controller.enabled = true;
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
    }

    static void MovePlayerToBeach()
    {
        Scene scene = SceneManager.GetActiveScene();
        var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).ToArray();
        MeshRenderer ocean = renderers.FirstOrDefault(r => r.name == "Water");
        Terrain[] terrains = Terrain.activeTerrains;
        var player = Object.FindFirstObjectByType<PlayerController>();
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        // Look for a beach whose sea lies ahead of the game camera, like the reference video.
        Vector3 forward = follow != null ? Vector3.ProjectOnPlane(follow.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (ocean == null || player == null || !TryFindBeach(terrains, ocean.transform.position.y, forward, out Vector3 beach))
        {
            File.AppendAllText(Path.Combine(Folder, "report.txt"), $"move failed ocean={ocean != null} player={player != null}\n");
            return;
        }
        Vector3 spot = beach - forward * 1.5f;
        Terrain under = terrains.FirstOrDefault(t => t.terrainData.bounds.Contains(new Vector3(spot.x - t.GetPosition().x, t.terrainData.bounds.center.y, spot.z - t.GetPosition().z)));
        if (under != null) spot.y = under.SampleHeight(spot) + under.GetPosition().y + .05f;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = spot;
        if (controller != null) controller.enabled = true;
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        File.AppendAllText(Path.Combine(Folder, "report.txt"), $"player moved to {spot} (target {(follow != null && follow.Target != null ? follow.Target.name : "-")})\n");
    }

    // A spot at the waterline with land behind it and open water in front (towards -Z, the camera side).
    static bool TryFindBeach(Terrain[] terrains, float sea, Vector3 seaward, out Vector3 beach)
    {
        foreach (Terrain t in terrains)
        {
            Vector3 o = t.GetPosition(); Vector3 size = t.terrainData.size;
            for (float x = 12; x < size.x - 12; x += 4)
            for (float z = 12; z < size.z - 12; z += 4)
            {
                var p = new Vector3(o.x + x, 0, o.z + z);
                float h = t.SampleHeight(p) + o.y;
                Vector3 side = Vector3.Cross(Vector3.up, seaward);
                float front = t.SampleHeight(p + seaward * 9) + o.y;
                float back = t.SampleHeight(p - seaward * 5) + o.y;
                float left = t.SampleHeight(p - side * 6 + seaward) + o.y;
                float right = t.SampleHeight(p + side * 6 + seaward) + o.y;
                // Low land behind, so the game camera behind the player is not blocked by a hill.
                float behind = Mathf.Max(t.SampleHeight(p - seaward * 18), t.SampleHeight(p - seaward * 30)) + o.y;
                if (behind > sea + 3f) continue;
                if (Mathf.Abs(h - sea) < .15f && front < sea - 1.6f && back > sea + .4f &&
                    Mathf.Abs(left - sea) < 1.2f && Mathf.Abs(right - sea) < 1.2f)
                {
                    beach = new Vector3(p.x, sea, p.z);
                    return true;
                }
            }
        }
        beach = default;
        return false;
    }

    static void Rings(Vector3 p)
    {
        float now = Shader.GetGlobalVector("_Time").y;
        var data = new Vector4[8];
        data[0] = new Vector4(p.x, p.z, now - .55f, 1);
        Shader.SetGlobalVectorArray("_NPWaterRipples", data);
    }

    static void Shot(Vector3 target, string file, float distance, System.Text.StringBuilder report)
    {
        Vector3 position = target + Quaternion.Euler(55, 0, 0) * Vector3.back * distance;
        Shot(position, Quaternion.LookRotation(target - position), file, report);
    }

    static void Shot(Vector3 position, Quaternion rotation, string file, System.Text.StringBuilder report)
    {
        var go = new GameObject("WaterPreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        // Same renderer, background and post-processing as the game camera, so colours match Play mode.
        Camera game = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.CompareTag("MainCamera"));
        if (game != null) cam.CopyFrom(game);
        var data = cam.GetUniversalAdditionalCameraData();
        var gameData = game != null ? game.GetUniversalAdditionalCameraData() : null;
        data.renderPostProcessing = gameData == null || gameData.renderPostProcessing;
        if (gameData != null) { data.volumeLayerMask = gameData.volumeLayerMask; data.antialiasing = gameData.antialiasing; }
        if (game == null) cam.fieldOfView = 40;
        cam.nearClipPlane = .3f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 500);
        cam.targetDisplay = 0;
        // Roughly the gameplay camera: high and looking down at about 55 degrees.
        go.transform.SetPositionAndRotation(position, rotation);
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        report.AppendLine($"{Path.GetFileName(file)} camera {position}");
    }
}
