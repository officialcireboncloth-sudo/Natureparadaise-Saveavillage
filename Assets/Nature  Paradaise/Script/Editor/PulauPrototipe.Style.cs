using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Everything the prototype island is made of comes from the wild island (Pulau C): its ground, rock face, stones, wood,
// bridge, lawn and falling water. No pictures of our own, so both islands look alike.
internal static partial class PulauPrototipe
{
    const string Meadow = Root + "/Pack/Angry Mesh/Stylized Pack - Meadow Environment";
    static WildRoadPlan roadPlan;
    static MeadowCoverPlan cover;
    static WildRockPlan wildRocks;
    static HighFallsKit falls;
    static Transform stoneRoot;

    static void FindStyle()
    {
        roadPlan = Resources.LoadAll<WildRoadPlan>("World").First();
        cover = Resources.Load<MeadowCoverPlan>(MeadowCoverPlan.ResourcePath);
        wildRocks = Resources.Load<WildRockPlan>(WildRockPlan.ResourcePath);
        falls = Resources.Load<HighFallsKit>(HighFallsKit.ResourcePath);
    }

    // ---- Ground ----

    const int GrassLayer = 0, DirtLayer = 1, SandLayer = 2, RockLayer = 3; // the ground shader wraps the fourth layer round steep faces

    static TerrainLayer[] Layers()
    {
        var c = AssetDatabase.LoadAssetAtPath<TerrainData>(Root + "/Map/TerrainData/Pulau_C/Terrain_Pulau_C_R10.asset").terrainLayers;
        TerrainLayer Find(string name) => c.First(l => l.name == name);
        return new[]
        {
            Tinted("TL_Rumput_Cerah", Find("Grass Texture"), cover.grassTint), Tinted("TL_Jalan_Tanah", Find("TL_Dirt"), cover.dirtTint), Find("TL_Sand"),
            Tinted("TL_Tebing_Terang", AssetDatabase.LoadAssetAtPath<TerrainLayer>(Root + "/Map/TerrainData/Pulau_C/TL_Batu_Tebing_Pulau_C.terrainlayer"), new Color(2.2f, 2.08f, 1.85f))
        };
    }

    /// <summary>The layer as Pulau C shows it while playing: WildRoads tints it the same way.</summary>
    static TerrainLayer Tinted(string name, TerrainLayer from, Color tint)
    {
        string path = $"{Home}/{name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, path); }
        EditorUtility.CopySerialized(from, layer); layer.name = name;
        layer.diffuseRemapMax = Vector4.Scale(from.diffuseRemapMax, new Vector4(tint.r, tint.g, tint.b, 1f));
        EditorUtility.SetDirty(layer); AssetDatabase.SaveAssetIfDirty(layer);
        return layer;
    }

    /// <summary>The lawn and flowers of Pulau C on everything that is painted as grass.</summary>
    static void Lawn(TerrainData data, float[,,] paint)
    {
        const int size = 1024;
        data.SetDetailResolution(size, 32);
        data.detailPrototypes = cover.plants.Select((plant, i) => new DetailPrototype
        {
            prototype = Painted(plant.prefab), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
            minWidth = plant.size.x, maxWidth = plant.size.y, minHeight = plant.size.x, maxHeight = plant.size.y,
            noiseSeed = 31 + i * 17, noiseSpread = .3f, density = 1f, healthyColor = Color.white, dryColor = Color.white,
            positionJitter = 1f, alignToGround = plant.species > 0 ? .3f : .8f, holeEdgePadding = .1f
        }).Concat(TallPlants.Select((t, i) => new DetailPrototype
        {
            prototype = Painted(Sunny(t.name)), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
            minWidth = t.size * .8f, maxWidth = t.size * 1.25f, minHeight = t.size * .8f, maxHeight = t.size * 1.25f, noiseSeed = 401 + i * 23, noiseSpread = .3f, density = 1f,
            healthyColor = Color.white, dryColor = Color.white, positionJitter = 1f, alignToGround = .2f, holeEdgePadding = .1f
        })).ToArray();
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        int kinds = cover.plants.Count, species = Mathf.Max(1, cover.plants.Max(p => p.species));
        var plants = cover.plants.ToArray(); var golden = plants.Select(q => q.prefab.name.Contains("Emas")).ToArray(); var patterns = cover.patterns.ToArray();
        var counts = Enumerable.Range(0, kinds + TallPlants.Length).Select(_ => new int[size, size]).ToArray();
        float wide = data.size.x / size, deep = data.size.z / size;
        System.Threading.Tasks.Parallel.For(0, size, z =>
        {
            for (int x = 0; x < size; x++)
            {
                float grass = paint[z * PaintSize / size, x * PaintSize / size, GrassLayer];
                Vector2 p = OnPlan((x + .5f) / size, (z + .5f) / size);
                if (grass < .4f || grass < .85f && TerrainLayerVegetation.Random01(x, z, 733) > (grass - .4f) * 1.6f + .12f || DeckAway(p) < 1f || Mathf.Abs(p.x - Pond.x) < 9f && p.y > 436f && p.y < FallLine + 3f || (p - Square).magnitude < SquareRadius + 2f || Round(p, Pool, PoolSize) < 2f || Closed(p) > 90f || Outside(p, Quay) < 1.5f || OnWall(p) || OnPatio(p) || (p - Circle).magnitude < CircleReach + 1f) continue;
                float px = (x + .5f) * wide, pz = (z + .5f) * deep, closed = Closed(p);
                // Flowers in big patches of one kind, beside the roads and not on them.
                for (int k = 0; k < TallPlants.Length; k++)
                {
                    float share = Tall(p, closed, k); if (share <= 0f) continue;
                    float want = TallPlants[k].perSquare * wide * deep * share; int sure = (int)want; counts[kinds + k][z, x] = Mathf.Min(16, sure + (TerrainLayerVegetation.Random01(x, z, 5011 + k * 83) < want - sure ? 1 : 0));
                }
                float bloom = Smooth(.12f, .4f, Noise(p + Vector2.one * 640f, 46f)) * Smooth(3f, 7f, closed); bloom = Mathf.Max(bloom, Drift(p));
                int kind = 1 + Mathf.Clamp((int)(Mathf.PerlinNoise(p.x / 95f + 31f, p.y / 95f + 57f) * 1.6f * species - .3f * species), 0, species - 1);
                for (int k = 0; k < kinds; k++)
                {
                    var plant = plants[k]; if (golden[k]) continue; // straw-coloured tufts look like holes in the lawn
                    if (plant.species > 0 && (plant.species != kind || bloom <= 0f)) continue;
                    float share = plant.species > 0 || plant.pattern < 0 ? 1f : Mathf.InverseLerp(plant.share.x, plant.share.y, Mathf.PerlinNoise(px / patterns[plant.pattern] + 71.3f * plant.pattern + 200f, pz / patterns[plant.pattern] + 37.9f * plant.pattern + 200f));
                    float expected = plant.perSquare * wide * deep * share * (plant.species > 0 ? bloom : grass) * (stoned[p] < RoadWidth * .5f ? .12f : 1f);
                    int whole = (int)expected;
                    counts[k][z, x] = Mathf.Min(16, whole + (TerrainLayerVegetation.Random01(x, z, 811 + k * 97) < expected - whole ? 1 : 0));
                }
            }
        });
        for (int k = 0; k < counts.Length; k++) data.SetDetailLayer(0, 0, k, counts[k]);
    }

    // ---- Materials ----

    /// <summary>The granite of the breakable rocks. The flat one has hardly any moss, for floors and steps.</summary>
    static Material Granite(bool flat)
    {
        Material from = wildRocks.models[0].material;
        if (!flat) return from;
        string path = Home + "/M_Granit_Rata.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(from); m.SetFloat("_MossAmount", .06f); m.SetFloat("_Bump", .3f);
        // Dressed stone is calmer than a split rock.
        Color dark = from.GetColor("_Dark"), light = from.GetColor("_Light"); m.SetColor("_Dark", Color.Lerp(dark, light, .45f)); m.SetColor("_Light", Color.Lerp(light, dark, .12f));
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    static Material Bark() => Paint("M_Kulit_Kayu", AssetDatabase.LoadAssetAtPath<Texture2D>(Meadow + "/Sources/Textures/Trees/T_OakTree_Bark_01_A.tif"), new Color(.74f, .84f, .84f));

    static GameObject Model(string name) => roadPlan.models.Select(m => m.prefab).First(p => p != null && p.name == name);

    static GameObject Stand(Transform parent, GameObject prefab, Vector3 at, float turn, Vector3 scale, bool solid = false)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
        go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
        foreach (var lamp in go.GetComponentsInChildren<Light>()) lamp.enabled = false; // by day
        if (!solid) foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return go;
    }

    /// <summary>One plank of the meadow pack: across is half its length, along half its width.</summary>
    static void Plank(Transform parent, Vector3 at, Vector3 across, float along, int seed)
    {
        GameObject go = Stand(parent, Model($"P_Plank_0{seed % 4 + 1}_Summer"), at, 0f, new Vector3(across.magnitude * 2f / 1.93f, 1.3f, along * 2f / .2f));
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(across.normalized, Vector3.up)) * Quaternion.Euler(0f, seed % 2 * 180f, 0f);
    }

    // ---- Stones ----

    /// <summary>A rock of Pulau C that fills this outline from foot to top.</summary>
    static void Boulder(Vector2 at, List<Vector2> edge, float foot, float top, System.Random random)
    {
        float reach = edge.Average(e => (e - at).magnitude), wide = reach * 2.1f * Metre, tall = top - foot;
        int best = 0; float nearest = 99f;
        for (int i = 0; i < wildRocks.models.Count; i++)
        {
            Vector3 size = wildRocks.models[i].box.size;
            float d = Mathf.Abs(Mathf.Log(size.y * wide / tall)) + (float)random.NextDouble() * .35f + (wide < 1.4f && wildRocks.models[i].mesh.vertexCount > 1500 ? 1f : 0f);
            if (d < nearest) { nearest = d; best = i; }
        }
        var model = wildRocks.models[best];
        wide = Mathf.Max(wide, tall / (model.box.size.y * 1.15f)); // a tall one is broad as well, or it seems to balance
        float high = Mathf.Max(tall / (model.box.size.y * wide), .7f) * wide, base_ = Mathf.Min(top - model.box.size.y * high, Foot(at, reach * 1.15f) - .12f);
        high = Mathf.Min(Mathf.Max(high, (top - base_) / model.box.size.y), wide * 1.9f); base_ = Mathf.Min(base_, top - model.box.size.y * high); // it stands on the lowest ground under it
        Rock(model, InWorld(at, base_), (float)random.NextDouble() * 360f, new Vector3(wide, high, wide));
        rockCount++;
        if (Wet(at) < RiverHalf + 3f && foot < .1f) foam.Add((at, reach * 1.3f * Metre));
    }

    static void Rock(WildRockPlan.Model model, Vector3 foot, float turn, Vector3 scale)
    {
        var go = new GameObject("Batu", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(stoneRoot, false);
        go.transform.rotation = Quaternion.Euler(0f, turn, 0f); go.transform.localScale = scale;
        go.transform.position = foot - go.transform.rotation * Vector3.Scale(new Vector3(model.box.center.x, model.box.min.y, model.box.center.z), scale);
        go.GetComponent<MeshFilter>().sharedMesh = model.mesh; go.GetComponent<MeshRenderer>().sharedMaterial = model.material;
    }

    /// <summary>A flat stone to walk on: a low rock whose top lies just above the walking height.</summary>
    static void FlatStone(Vector2 at, float reach, float top, int seed)
    {
        var low = wildRocks.models.OrderBy(m => m.box.size.y).First(); float wide = reach * 2.5f * Metre;
        Rock(low, InWorld(at, top + .07f - .62f), seed * 67f, new Vector3(wide / low.box.size.x * .8f, .62f / low.box.size.y, wide / low.box.size.z * .9f));
    }

    // ---- The bridge ----

    static void Decks(Transform island)
    {
        foreach (var (at, turn, length) in Bridges)
        {
            Vector2 way = new(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad)), a = at - way * length * .5f, b = at + way * length * .5f;
            Vector3 from = InWorld(a, High(a) - .02f), to = InWorld(b, High(b) - .02f), flat = to - from; flat.y = 0f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(roadPlan.bridgePrefab, island);
            float longer = (to - from).magnitude / 17f;
            go.transform.localScale = new Vector3(longer, .8f, 4.2f / 6f);
            go.transform.SetPositionAndRotation((from + to) * .5f, Quaternion.FromToRotation(flat.normalized, (to - from).normalized) * Quaternion.LookRotation(Vector3.Cross(flat.normalized, Vector3.up)));
            foreach (var lamp in go.GetComponentsInChildren<Light>()) lamp.enabled = false; // by day
            // The same climbing flowers as on the fences of Pulau C.
            for (int i = -1; i <= 1; i++) foreach (int side in new[] { -1, 1 })
                Stand(island, Model(i == 0 ? "Rambat Pagar A" : "Rambat Pagar B"), go.transform.TransformPoint(new Vector3(i * 4.6f, 1.96f * Mathf.Cos(i * .85f), side * 2.9f)) , -turn, Vector3.one * .8f);
        }
    }
}
