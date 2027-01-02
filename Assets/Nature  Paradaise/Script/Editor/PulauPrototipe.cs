using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the prototype of the new main island in a scene of its own: ground, roads, square, stairs, river and sea.
// "request-prototipe" in Temp/WaterPreview does the same and takes photos. The open map is not changed.
[InitializeOnLoad]
internal static partial class PulauPrototipe
{
    const string Root = "Assets/Nature  Paradaise", Home = Root + "/Map/TerrainData/Pulau_Prototipe";
    const string ScenePath = Root + "/Map/Scenes/Testing/Pulau_Prototipe.unity";
    const float Sea = 16.48f, Floor = Sea - 9f, Rise = 40f, Margin = 100f;
    const int HeightSize = 2049, PaintSize = 2048;
    static readonly Vector2 Sheet = new(1448f + Margin * 2f, 1086f + Margin * 2f);
    static readonly Vector3 Origin = new(0f, Floor, 0f);
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static PulauPrototipe() => EditorApplication.update += Look;

    static void Look()
    {
        string request = Path.Combine(Folder, "request-prototipe");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        var log = new StringBuilder();
        // Whatever was changed by hand and not saved yet is kept as a copy.
        Scene now = SceneManager.GetSceneByPath(ScenePath); if (now.isLoaded && now.isDirty) { Directory.CreateDirectory(Home); string copy = Root + "/Map/Scenes/Testing/Pulau_Prototipe_belum_tersimpan.unity"; log.AppendLine("salinan scene: " + EditorSceneManager.SaveScene(now, copy, true)); }
        try { Build(log, true); }
        catch (System.Exception e) { log.AppendLine("GAGAL " + e); }
        File.WriteAllText(Path.Combine(Folder, "prototipe.txt"), log + "DONE\n");
    }

    [MenuItem("Nature Paradise/Map/Buat Pulau Prototipe")]
    static void FromMenu() { var log = new StringBuilder(); Build(log, false); Debug.Log(log); }

    [MenuItem("Nature Paradise/Map/Buat Pulau Prototipe", true)]
    static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

    static void Build(StringBuilder log, bool photos)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Directory.CreateDirectory(Home);
        AssetDatabase.Refresh();
        Unlock(); Borrow(log); BorrowField(log); Rooms(log);
        Measure();
        FindStyle(); MakePaint();
        FindFlights(log);
        MeasureCliffs(log);
        MarkWalls();
        TerrainData data = Ground();
        log.AppendLine($"tanah {clock.ElapsedMilliseconds} ms");

        Scene before = SceneManager.GetActiveScene();
        Scene open = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = open.isLoaded;
        // Rebuilt from nothing every time: whatever is placed by hand belongs under "Tambahan", which is kept.
        Scene scene = wasOpen ? open : File.Exists(ScenePath) ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        Light mapSun = RenderSettings.sun;
        SceneManager.SetActiveScene(scene);
        try
        {
            foreach (GameObject old in scene.GetRootGameObjects()) if (old.name != "Tambahan") Object.DestroyImmediate(old);
            if (scene.GetRootGameObjects().All(g => g.name != "Tambahan")) new GameObject("Tambahan");
            var island = new GameObject("Pulau Utama").transform;
            var land = Terrain.CreateTerrainGameObject(data);
            land.name = "Tanah";
            land.transform.SetParent(island, false);
            land.transform.position = Origin;
            var terrain = land.GetComponent<Terrain>();
            terrain.materialTemplate = Ground2();
            terrain.heightmapPixelError = 5f; terrain.basemapDistance = 400f; terrain.drawInstanced = true;
            terrain.shadowCastingMode = ShadowCastingMode.Off;
            terrain.detailObjectDistance = 50f; terrain.detailObjectDensity = 1f;
            var glow = island.gameObject.AddComponent<MeadowGlow>(); glow.area = new Vector4(Origin.x, Origin.z, Origin.x + data.size.x, Origin.z + data.size.z); glow.tint = cover.leafTint; glow.grassTint = cover.grassTint; glow.ground = terrain; glow.enabled = false; glow.enabled = true;
            StonePaths(island, log); Steps(island); Decks(island); Water(terrain); Light(); RockAreas(island, log); StoneWalls(island, log); Columns(island, log); WoodStairs(island); PondWater(island); ShrinePlace(island); QuayPlace(island); Village(island, log); Life(island, log); Yardfences(island, log); Banks(island, log); Plants(island, log); Greenery(island, log); ClearFall(island); Fence(island, log); Lighter(island, log); Repaint(island, log); Reef(island, log); SeaWall(island, log); Wildlings(island, log); Corners(island, log); Cozy(island, log); Farmstead(island, log); PlayFarm(island, log); SmallWood(island, log); VillageSquare(island, log); QuayLook(island, log); FishVeranda(island); Arena(island, log); HenYard(); Seating(island, log); Palms(log); WoodKinds(island, log); GroveLife(island, log); Night(island, log); HomeLevels(); TreeMood(); new GameObject("Jam").AddComponent<TimeManager>().hour = 8; PutPlayer();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            log.AppendLine($"scene {clock.ElapsedMilliseconds} ms, segitiga hiasan {island.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)}");
            Roam(log); log.AppendLine("masih di atas ladang: " + Strangers(island));
            if (photos) File.WriteAllText(Path.Combine(Folder, "sensus.txt"), Census(island));
            Lock(island, log);
            if (photos) Photos(scene, terrain, mapSun, log);
        }
        finally
        {
            if (before.isLoaded) SceneManager.SetActiveScene(before);
            if (!wasOpen && scene != before) EditorSceneManager.CloseScene(scene, true);
        }
        RoomPhotos(log); log.AppendLine($"selesai {clock.ElapsedMilliseconds} ms, map berubah: {before.isDirty}");
    }

    // ---- Distances, all in pixels of the plan ----

    const int Cell = 2;
    sealed class Field2
    {
        public readonly int w = Mathf.CeilToInt(Sheet.x / Cell) + 1, h = Mathf.CeilToInt(Sheet.y / Cell) + 1;
        public readonly float[] v;
        public Field2(float fill) { v = new float[w * h]; System.Array.Fill(v, fill); }
        public float this[Vector2 p]
        {
            get
            {
                float x = Mathf.Clamp((p.x + Margin) / Cell, 0f, w - 1.001f), y = Mathf.Clamp((p.y + Margin) / Cell, 0f, h - 1.001f);
                int i = (int)x, j = (int)y; x -= i; y -= j;
                int k = j * w + i;
                return Mathf.Lerp(Mathf.Lerp(v[k], v[k + 1], x), Mathf.Lerp(v[k + w], v[k + w + 1], x), y);
            }
        }
        public void Line(List<Vector2> line, float reach)
        {
            for (int s = 0; s + 1 < line.Count; s++)
            {
                Vector2 a = line[s], b = line[s + 1];
                int x0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - reach + Margin) / Cell)), x1 = Mathf.Min(w - 1, (int)((Mathf.Max(a.x, b.x) + reach + Margin) / Cell) + 1);
                int y0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - reach + Margin) / Cell)), y1 = Mathf.Min(h - 1, (int)((Mathf.Max(a.y, b.y) + reach + Margin) / Cell) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int k = y * w + x; v[k] = Mathf.Min(v[k], Away(new Vector2(x * Cell - Margin, y * Cell - Margin), a, b)); }
            }
        }
        /// <summary>Positive inside the outline.</summary>
        public static Field2 Area(List<Vector2> edge, float reach)
        {
            var f = new Field2(reach);
            f.Line(edge.Append(edge[0]).ToList(), reach);
            for (int y = 0; y < f.h; y++)
            {
                float py = y * Cell - Margin;
                var cross = new List<float>();
                for (int i = 0; i < edge.Count; i++)
                {
                    Vector2 a = edge[i], b = edge[(i + 1) % edge.Count];
                    if (a.y > py != b.y > py) cross.Add(a.x + (py - a.y) / (b.y - a.y) * (b.x - a.x));
                }
                cross.Sort();
                for (int x = 0; x < f.w; x++) { float px = x * Cell - Margin; if (cross.Count(c => c < px) % 2 == 0) f.v[y * f.w + x] *= -1f; }
            }
            return f;
        }
    }

    static float Away(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float t = d.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
        return (p - a - d * t).magnitude;
    }

    static float[] plotLevels, stairLows, stairHighs; static float arenaLevel;
    static Field2 paved, stoned, earthen; // roads with stone steps, roads of loose stones in the grass, all the others
    static Field2 coast, sand, harbour, roads, doors, river, field, farm, yard, hall;

    static void Measure()
    {
        closedAt = null; wallLine = null; walled = null;
        coast = Field2.Area(Curve(Coast, true), 200f); var islet = Field2.Area(Curve(Islet, true), 200f); for (int i = 0; i < coast.v.Length; i++) coast.v[i] = Mathf.Max(coast.v[i], islet.v[i]);
        sand = Field2.Area(Curve(Sand, true), 120f); for (int i = 0; i < sand.v.Length; i++) sand.v[i] = Mathf.Max(sand.v[i], Mathf.Min(120f, islet.v[i]));
        harbour = Field2.Area(Curve(Harbour, true), 120f);
        field = Field2.Area(Curve(Field, true), 60f);
        farm = Field2.Area(Farm.ToList(), 60f);
        yard = Field2.Area(Yard.ToList(), 60f);
        hall = Field2.Area(Hall.ToList(), 60f);
        roads = new Field2(90f); foreach (var r in Roads) roads.Line(Curve(r, false), 90f);
        stoned = new Field2(60f); earthen = new Field2(90f);
        for (int i = 0; i < Roads.Length; i++) (StoneRoads.Contains(i) ? stoned : earthen).Line(Curve(Roads[i], false), 60f);
        doors = new Field2(60f); foreach (var r in Doorways) doors.Line(Curve(r, false), 60f);
        plotLevels = Plots.Select(q => Level(q)).ToArray(); arenaLevel = Level(ArenaAt);
        stairHighs = Stairs.Select(s => s.high < 0f ? Level(s.top) : s.high).ToArray();
        paved = new Field2(60f); foreach (int i in PavedRoads) paved.Line(Curve(Roads[i], false), 60f);
        stairLows = Stairs.Select(s => s.low < 0f ? Level(s.foot) : s.low).ToArray();
        river = new Field2(80f); river.Line(Curve(River, false), 80f);
        MeasureEstate(); MeasureSea(); MeasureClosed(); MeasureNorth();
    }

    static float Smooth(float from, float to, float x) { float t = Mathf.Clamp01((x - from) / (to - from)); return t * t * (3f - 2f * t); }

    static float Noise(Vector2 p, float size) => Mathf.PerlinNoise(p.x / size + 31.7f, p.y / size + 77.3f) * 2f - 1f;

    /// <summary>The land without banks, stairs or shore: what the roads climb over.</summary>
    static float Level(Vector2 p)
    {
        float h = 2.7f + .5f * Noise(p, 210f);
        for (int i = 0; i < Hills.Length; i++) h += HillHeights[i] * Mathf.Exp(-((Vector2)Hills[i] - p).sqrMagnitude / (Hills[i].z * Hills[i].z));
        return EastFlat(p, Mathf.Max(1.7f, h));
    }

    /// <summary>Pixels to the nearest road, yard or other place one may enter; below zero on it.</summary>
    static float Closed(Vector2 p)
    {
        if (closedAt == null) return Reach(p);
        float x = Mathf.Clamp((p.x + Margin) * .5f, 0f, ClosedWide - 1.001f), y = Mathf.Clamp((p.y + Margin) * .5f, 0f, ClosedDeep - 1.001f); int i = (int)x, j = (int)y, k = j * ClosedWide + i; x -= i; y -= j;
        return Mathf.Lerp(Mathf.Lerp(closedAt[k], closedAt[k + 1], x), Mathf.Lerp(closedAt[k + ClosedWide], closedAt[k + ClosedWide + 1], x), y);
    }

    const int ClosedWide = 825, ClosedDeep = 644; // one value for every two pixels: this is asked millions of times
    static float[] closedAt;
    static void MeasureClosed()
    {
        var all = new float[ClosedWide * ClosedDeep];
        System.Threading.Tasks.Parallel.For(0, ClosedDeep, y => { for (int x = 0; x < ClosedWide; x++) all[y * ClosedWide + x] = Reach(new Vector2(x * 2f - Margin, y * 2f - Margin)); });
        closedAt = all;
    }

    static float Reach(Vector2 p)
    {
        float d = Mathf.Min(roads[p] - RoadWidth * .5f, doors[p] - 9f);
        foreach (Vector3 plot in Plots) d = Mathf.Min(d, (p - (Vector2)plot).magnitude - plot.z);
        foreach (var t in Trails) for (int i = 0; i + 1 < t.Length; i++) d = Mathf.Min(d, Away(p, t[i], t[i + 1]) - 6f);
        foreach (Rect bed in Beds) d = Mathf.Min(d, Outside(p, bed) - 3f);
        foreach (var s in Stairs) d = Mathf.Min(d, Away(p, s.top, s.foot) - s.width * .5f);
        d = Mathf.Min(d, Mathf.Min(DeckAway(p) + 2f, Away(p, CrossWest, CrossEast) - 7f));
        d = Mathf.Min(d, Mathf.Min(PlacesAway(p), Mathf.Min(MoleAway(p), Promenade(p))));
        d = Mathf.Min(d, FarmAway(p));
        d = Mathf.Min(d, (p - Square).magnitude - SquareRadius - 8f);
        return Mathf.Min(d, -Mathf.Max(yard[p], Mathf.Max(hall[p], Mathf.Max(sand[p], harbour[p]))));
    }

    /// <summary>Metres above the sea.</summary>
    static float High(Vector2 p) => OnMole(p, coast[p] < -70f ? -8.6f : OnQuay(p, OnSeaWall(p, Land(p))));

    static float Land(Vector2 p)
    {
        float inland = coast[p];
        float h = Level(p), sum = 0f, level = 0f, most = 0f;
        for (int i = 0; i < Plots.Length; i++)
        {
            float w = 1f - Smooth(Plots[i].z * .86f, Plots[i].z + 26f, (p - (Vector2)Plots[i]).magnitude);
            sum += w; level += w * plotLevels[i]; most = Mathf.Max(most, w);
        }
        if (sum > 0f) h = Mathf.Lerp(h, level / sum, most);
        h = Mathf.Lerp(h, arenaLevel, 1f - Smooth(ArenaOut + 1f, ArenaOut + 20f, ArenaAway(p)));
        float work = Mathf.Max(field[p], Mathf.Max(farm[p], yard[p]));
        h = Mathf.Lerp(h, 3f, Smooth(-46f, -4f, work));
        h = Mathf.Lerp(h, 5.6f, Smooth(-20f, -4f, hall[p]));
        h = Mathf.Lerp(h, 4.8f, 1f - Smooth(SquareRadius + 10f, SquareRadius + 72f, (p - Square).magnitude));
        h = OnShrine(p, h); h = OnFarm(p, h);
        h = EastFlat(p, h);

        h = OnFlights(p, h);

        float closed = Closed(p);
        h += Bank(p, closed) * Smooth(0f, 26f, inland);

        h = OnLilyDeck(p, OnWater(p, h));
        for (int i = 0; i < Stairs.Length; i++)
        {
            var s = Stairs[i];
            float landing = i < StoneStairs ? 26f : 5f;
            Vector2 way = s.foot - s.top;
            float length = way.magnitude, along = Vector2.Dot(p - s.top, way / length), side = Mathf.Abs(Vector2.Dot(p - s.top, new Vector2(-way.y, way.x) / length));
            if (along < 0f || along > length + landing) continue;
            float slope = Mathf.Lerp(stairHighs[i], stairLows[i], along / length) - (along < length && i < StoneStairs ? .12f : 0f);
            h = Mathf.Lerp(h, slope, (1f - Smooth(s.width * .5f + 1f, s.width * .5f + 9f, side)) * (1f - Smooth(length + 1f, length + landing, along)));
        }
        h = OnRidges(p, OnCliffs(p, h, Closed(p)));
        foreach (Rect bed in Beds) h += .1f * (1f - Smooth(-2f, 1.5f, Outside(p, bed)));

        // Shore: a short steep bank where the rocks will stand, a long flat one on the beaches.
        float beach = Smooth(-40f, 6f, sand[p]);
        float rough = inland + (1f - beach) * 2.5f * Noise(p, 23f);
        if (rough >= 0f) return h * Mathf.Lerp(Smooth(-3f, 17f, rough), Mathf.Pow(Mathf.Clamp01(rough / 85f), .8f), beach);
        return SeaFloor(p, rough, beach);
    }

    static float Outside(Vector2 p, Rect r)
    {
        float x = Mathf.Max(r.xMin - p.x, p.x - r.xMax), y = Mathf.Max(r.yMin - p.y, p.y - r.yMax);
        return x > 0f && y > 0f ? Mathf.Sqrt(x * x + y * y) : Mathf.Max(x, y);
    }

    static Vector2 OnPlan(float u, float v) => new(u * Sheet.x - Margin, (1f - v) * Sheet.y - Margin);
    static Vector3 InWorld(Vector2 p, float high) => new((p.x + Margin) * Metre, Sea + high, (Sheet.y - Margin - p.y) * Metre);

    // ---- Ground ----

    static TerrainData Ground()
    {
        string path = Home + "/Tanah_Pulau_Prototipe.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null) { data = new TerrainData(); AssetDatabase.CreateAsset(data, path); }
        data.heightmapResolution = HeightSize;
        data.size = new Vector3(Sheet.x * Metre, Rise, Sheet.y * Metre);
        data.alphamapResolution = PaintSize;
        data.baseMapResolution = 1024;

        var heights = new float[HeightSize, HeightSize];
        System.Threading.Tasks.Parallel.For(0, HeightSize, z =>
        {
            for (int x = 0; x < HeightSize; x++) heights[z, x] = Mathf.Clamp01((High(OnPlan(x / (HeightSize - 1f), z / (HeightSize - 1f))) + Sea - Floor) / Rise);
        });
        data.SetHeights(0, 0, heights);

        // Four layers and no more: phones then draw the ground in one go.
        data.terrainLayers = Layers();
        var data3 = new Vector2(data.size.x, data.size.z) / (HeightSize - 1f);
        var paint = new float[PaintSize, PaintSize, 4];
        System.Threading.Tasks.Parallel.For(0, PaintSize, z =>
        {
            for (int x = 0; x < PaintSize; x++)
            {
                Vector2 p = OnPlan((x + .5f) / PaintSize, (z + .5f) / PaintSize);
                if (coast[p] < -14f && Outside(p, Quay) > 4f) { paint[z, x, SandLayer] = 1f; continue; }
                float edge = .7f * Noise(p, 5f);
                float road = 1f - Smooth(-5.5f, 4f, Mathf.Min(earthen[p] - RoadWidth * .5f, Mathf.Min(doors[p] - 6f, trodden[p] - 3.6f)) + edge * 2f + .6f + 3.2f * Noise(p, 17f)); // fades out, wider here and narrower there
                road = Mathf.Max(road, .62f * Smooth(.2f, .46f, Noise(p + Vector2.one * 470f, 11f)) * (1f - Smooth(3f, 13f, earthen[p] - RoadWidth * .5f))); // worn spots beside it
                road = Mathf.Max(road, (1f - Smooth(-3f, 4f, stoned[p] - RoadWidth * .5f + edge * 3f)) * Smooth(.12f, .5f, Noise(p + Vector2.one * 900f, 36f))); // worn spots between the stones
                                foreach (var s in Stairs) road = Mathf.Max(road, 1f - Smooth(-.9f, .9f, Away(p, s.top, s.foot) - s.width * .5f));
                road = Mathf.Max(road, 1f - Smooth(-.9f, .9f, (p - Circle).magnitude - CircleReach));
                road = Mathf.Max(road, 1f - Smooth(-.8f, .8f, ArenaAway(p) - ArenaRing - .8f)); // the ring of the arena
                road *= Smooth(RiverHalf + 1f, RiverHalf + 3f, Wet(p));

                float soil = Tilled(p); // level, bare earth from edge to edge
                foreach (Rect bed in Beds) soil = Mathf.Max(soil, 1f - Smooth(-1f, 1f, Outside(p, bed) + edge));
                foreach (var (centre, size, turn) in TurnedBeds) { Vector2 q = Quaternion.Euler(0f, 0f, -turn) * (p - centre); soil = Mathf.Max(soil, 1f - Smooth(-1f, 1f, Mathf.Max(Mathf.Abs(q.x) - size.x * .5f, Mathf.Abs(q.y) - size.y * .5f) + edge)); }

                float shore = Smooth(-7f, 7f, sand[p] + edge * 6f);
                shore = Mathf.Max(shore, 1f - Smooth(3f, 8f, coast[p] + edge * 3f));
                shore = Mathf.Max(shore, 1f - Smooth(RiverHalf - 5f, RiverHalf - .5f, Wet(p) + edge * 2f));

                // Bare earth between the water and the grass.
                float wet = Wet(p) + 1.6f * Noise(p, 17f); road = Mathf.Max(road, Smooth(RiverHalf - 5f, RiverHalf - 2f, wet) * (1f - Smooth(RiverHalf - .2f, RiverHalf + 1.4f, wet + edge * 1.2f))) ;
                road *= Smooth(-6f, -2f, (p - Square).magnitude - SquareRadius); // grass in the joints of the square
                shore = Mathf.Max(shore, (1f - Smooth(0f, 2f, Round(p, Pool, PoolSize) + edge)) * Smooth(1f, 3f, (p - Pool).magnitude - IsleReach + edge));
                // Bare rock where the wall and the ledge of the waterfall are too steep for grass.
                float u = (x + .5f) / PaintSize * (HeightSize - 1f), v = (z + .5f) / PaintSize * (HeightSize - 1f); int i0 = Mathf.Clamp((int)u, 1, HeightSize - 3), j0 = Mathf.Clamp((int)v, 1, HeightSize - 3);
                float across = (heights[j0, i0 + 2] - heights[j0, i0 - 1]) * Rise / (data3.x * 3f), down = (heights[j0 + 2, i0] - heights[j0 - 1, i0]) * Rise / (data3.y * 3f);
                float back = Mathf.Abs(p.x - Pool.x) < 84f && p.y < 146f ? 1f : 0f; // the wall behind the old tree
                float near = Mathf.Max(Mathf.Max(Smooth(.02f, .1f, Wall(p, out _)) * Smooth(10f, 13f, Closed(p)), Mathf.Max(back, 1f - Smooth(-1.5f, 1f, RidgeAway(p)))), 1f - Smooth(34f, 44f, (p - new Vector2(Pond.x, 466f)).magnitude));
                float rock = Smooth(1.1f - .5f * back, 1.6f - .6f * back, Mathf.Sqrt(across * across + down * down) + .25f * edge) * near;
                road = Mathf.Max(road, soil) * (1f - rock); shore *= (1f - road) * (1f - rock);
                paint[z, x, DirtLayer] = road; paint[z, x, SandLayer] = shore; paint[z, x, RockLayer] = rock; paint[z, x, GrassLayer] = Mathf.Max(0f, 1f - road - rock - shore);
            }
        });
        data.SetAlphamaps(0, 0, paint);
        Lawn(data, paint);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
        return data;
    }
}
