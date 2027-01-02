using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Trial: swaps one river bridge in Map for an arched footbridge model made in Blender (folder Bridges/GPT).
// Each model's "Collider" child (an arched walk strip with rail walls) becomes the walkable MeshCollider, so the
// old flat deck collider and the rebuilt "Model Jembatan" are only switched off. Piles are fitted to the terrain:
// a model with a separate "Pancang" object has its long piles cut 0.4 m into the ground; a model without one has
// the bottom ends of its short piles pulled down (or up) to 0.4 m into the ground. Models with materials named
// Kayu / Kayu_Gelap / Ujung_Kayu / Daun get the project's warm bridge materials; others keep their own.
// Target "auto" picks the free Jembatan_0* bridge whose deck length is closest to the model's.
internal static class GptBridgeTrial
{
    private const string MapPath = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    private const string ModelFolder = "Assets/Nature  Paradaise/mesh/World/Bridges/GPT/";
    private const string MaterialFolder = "Assets/Nature  Paradaise/Material/World/";
    private const string TrialName = "Jembatan GPT";
    private const float PileDepth = 0.4f;

    [MenuItem("Nature Paradise/Map/Trial GPT Bridge")]
    public static void ApplyDefault() => Apply("Jembatan_Sungai_12m", "Jembatan_03_Akses_Sapi");

    public static void Apply(string modelName, string target)
    {
        Directory.CreateDirectory("Temp/WaterPreview");
        var report = new System.Text.StringBuilder();
        Scene scene = SceneManager.GetSceneByPath(MapPath);
        if (!scene.isLoaded) { Debug.LogError("Open Map.unity first."); return; }
        bool wasDirty = scene.isDirty;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + modelName + ".fbx");
        if (prefab == null) { Debug.LogError("Bridge model not found: " + modelName); return; }
        Mesh walk = prefab.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Collider").sharedMesh;
        float modelLength = walk.bounds.size.z;

        List<Transform> bridges = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => (t.name.StartsWith("Jembatan_0") || (t.name == "Dek dan Pagar" && t.parent != null && t.parent.name.StartsWith("Jembatan Sungai"))) && t.GetComponent<BoxCollider>() != null).ToList();
        foreach (Transform b in bridges)
        {
            var (w, l) = DeckSize(b);
            string used = b.Find(TrialName) is Transform g ? " [" + g.GetChild(0).name + "]" : "";
            report.AppendLine($"  {b.name}: {w:0.0} x {l:0.0} m{used}");
        }
        Transform bridge = target == "auto"
            ? bridges.Where(b => b.Find(TrialName) == null).OrderBy(b => Mathf.Abs(DeckSize(b).length - modelLength)).FirstOrDefault()
            : bridges.FirstOrDefault(b => b.name == target || (b.parent != null && b.parent.name == target && b.name == "Dek dan Pagar"));
        if (bridge == null) { Debug.LogError("Target bridge not found: " + target); return; }

        var deck = bridge.GetComponents<BoxCollider>().OrderByDescending(b => b.size.x * b.size.z).First();
        Vector3 scale = bridge.lossyScale;
        var (width, length) = DeckSize(bridge);

        foreach (Transform child in bridge.Cast<Transform>().ToArray())
        {
            if (child.name == TrialName) Object.DestroyImmediate(child.gameObject);
            else if (child.name == "Model Jembatan") child.gameObject.SetActive(false);
        }
        foreach (BoxCollider box in bridge.GetComponents<BoxCollider>()) box.enabled = false;

        var holder = new GameObject(TrialName);
        holder.transform.SetParent(bridge, false);
        holder.transform.localPosition = deck.center + Vector3.up * deck.size.y * 0.5f;
        holder.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        holder.layer = bridge.gameObject.layer;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
        // Only a small stretch is allowed, so planks and rails keep their proportions.
        float stretch = Mathf.Clamp((length + 0.3f) / modelLength, 0.9f, 1.15f);
        model.transform.localScale = new Vector3(1f, 1f, stretch);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = bridge.gameObject.layer;

        MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.SelectMany(r => r.sharedMaterials).Any(m => m != null && m.name.StartsWith("Kayu")))
        {
            Material[] materials = BridgeMaterials();
            foreach (MeshRenderer renderer in renderers)
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Pick(materials, m)).ToArray();
        }

        Transform collider = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "Collider");
        collider.GetComponent<MeshRenderer>().enabled = false;
        collider.gameObject.AddComponent<MeshCollider>().sharedMesh = collider.GetComponent<MeshFilter>().sharedMesh;

        int moved = 0;
        var keepClear = new List<float>();
        Transform piles = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Pancang");
        // A separate pile object is replaced by the generated piles below; built-in short piles are kept,
        // stretched down to the ground, and the generated piles leave room around them.
        if (piles != null) piles.gameObject.SetActive(false);
        else
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name != "Collider"))
            {
                keepClear.AddRange(PileStations(filter));
                moved += FitPiles(filter, $"{bridge.name}_{filter.name}", true);
            }
        // Piles match the model: its own darkest timber (Mahoni / Ulin) when it keeps its materials, else the project wood.
        Material[] own = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
        Material pileWood = own.FirstOrDefault(m => m.name.StartsWith("Mahoni")), pileBeam = own.FirstOrDefault(m => m.name.StartsWith("Ulin"));
        Material[] pileMats = pileWood != null && pileBeam != null ? new[] { pileWood, pileBeam } : BridgeMaterials().Take(2).ToArray();
        int added = AddPiles(model, holder.transform, collider.GetComponent<MeshCollider>(), keepClear, $"{bridge.name}_TiangPancang", pileMats);
        report.Insert(0, $"generated piles {added}\n");
        Material deckWood = own.FirstOrDefault(m => m.name.StartsWith("Jati")) ?? BridgeMaterials()[0];
        string ends = AddLandings(model, holder.transform, collider.GetComponent<MeshCollider>(), $"{bridge.name}_Ujung", new[] { deckWood, pileMats[1] });
        report.Insert(0, $"landings {ends}\n");
        GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!wasDirty) EditorSceneManager.SaveScene(scene);
        report.Insert(0, $"{modelName} ({modelLength:0.00} m) -> {bridge.name}: deck {width:0.00} x {length:0.00} m, " +
            $"stretch {stretch:0.00}, pile verts fitted {moved}, saved {!wasDirty}\nall bridges:\n");
        File.WriteAllText("Temp/WaterPreview/gpt.txt", report.ToString());
        Debug.Log(report);
    }


    // Several copies of one model end to end from a to b (ground points at each end), for crossings longer than
    // one model: each copy is stretched equally (at most 12 %), gets its walk collider, piles to the ground or
    // sea bed, and ramps only at the two outer ends.
    public static GameObject PlaceChain(string modelName, Vector3 a, Vector3 b, Transform parent, string name, System.Text.StringBuilder report)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + modelName + ".fbx");
        if (prefab == null) { report.AppendLine("model tidak ada: " + modelName); return null; }
        float modelLength = prefab.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == "Collider").sharedMesh.bounds.size.z;
        Vector3 flat = new(b.x - a.x, 0f, b.z - a.z);
        float span = flat.magnitude; Vector3 dir = flat / span;
        int count = Mathf.Max(1, Mathf.CeilToInt(span / (modelLength * 1.12f)));
        float segment = span / count, stretch = segment / modelLength;
        var root = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(root, "Jembatan sambung");
        root.transform.SetParent(parent, false);
        Material[] materials = BridgeMaterials();
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            var holder = new GameObject($"Bagian {i + 1}");
            holder.transform.SetParent(root.transform, false);
            holder.transform.SetPositionAndRotation(Vector3.Lerp(a, b, t) + Vector3.up * 0.05f, Quaternion.LookRotation(dir, Vector3.up));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            model.transform.localScale = new Vector3(1f, 1f, stretch);
            MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.SelectMany(r => r.sharedMaterials).Any(m => m != null && m.name.StartsWith("Kayu")))
                foreach (MeshRenderer r in renderers) r.sharedMaterials = r.sharedMaterials.Select(m => Pick(materials, m)).ToArray();
            Transform collider = model.GetComponentsInChildren<Transform>(true).First(c => c.name == "Collider");
            collider.GetComponent<MeshRenderer>().enabled = false;
            var walk = collider.gameObject.AddComponent<MeshCollider>();
            walk.sharedMesh = collider.GetComponent<MeshFilter>().sharedMesh;
            string asset = $"{name.Replace(' ', '_')}_{i + 1}";
            var keepClear = new List<float>();
            Transform piles = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(c => c.name == "Pancang");
            if (piles != null) piles.gameObject.SetActive(false);
            else
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name != "Collider"))
                {
                    keepClear.AddRange(PileStations(filter));
                    FitPiles(filter, $"{asset}_{filter.name}", true);
                }
            Material[] own = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
            Material pileWood = own.FirstOrDefault(m => m.name.StartsWith("Mahoni")), pileBeam = own.FirstOrDefault(m => m.name.StartsWith("Ulin"));
            Material[] pileMats = pileWood != null && pileBeam != null ? new[] { pileWood, pileBeam } : materials.Take(2).ToArray();
            int added = AddPiles(model, holder.transform, walk, keepClear, $"{asset}_TiangPancang", pileMats);
            Material deckWood = own.FirstOrDefault(m => m.name.StartsWith("Jati")) ?? materials[0];
            string ends = (i == 0 || i == count - 1)
                ? AddLandings(model, holder.transform, walk, $"{asset}_Ujung", new[] { deckWood, pileMats[1] }, i == 0, i == count - 1) : "-";
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            report.AppendLine($"  {name} bagian {i + 1}/{count}: stretch {stretch:0.00}, tiang {added}, ujung {ends}");
        }
        return root;
    }
    private static (float width, float length) DeckSize(Transform bridge)
    {
        var deck = bridge.GetComponents<BoxCollider>().OrderByDescending(b => b.size.x * b.size.z).First();
        Vector3 s = bridge.lossyScale;
        return (deck.size.x * s.x, deck.size.z * s.z);
    }

    // Separate long piles: every vertex below the ground is lifted to sit PileDepth into it.
    // Short piles in a single model (bottomEnds): the lowest ring of vertices is moved to PileDepth into the
    // ground, so each pile is stretched or shortened to stand on the river bank or bed.
    private static int FitPiles(MeshFilter filter, string assetName, bool bottomEnds)
    {
        Mesh mesh = Object.Instantiate(filter.sharedMesh);
        mesh.name = assetName;
        Vector3[] verts = mesh.vertices;
        float bottom = verts.Min(v => v.y);
        int moved = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            if (bottomEnds && verts[i].y > bottom + 0.15f) continue;
            Vector3 world = filter.transform.TransformPoint(verts[i]);
            if (!GroundAt(world, out float ground)) continue;
            ground -= PileDepth;
            if (!bottomEnds && world.y >= ground) continue;
            world.y = ground;
            verts[i] = filter.transform.InverseTransformPoint(world);
            moved++;
        }
        if (moved == 0) return 0;
        mesh.vertices = verts;
        mesh.RecalculateBounds();
        string path = ModelFolder + assetName + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        filter.sharedMesh = mesh;
        return moved;
    }

    // Positions along the model (local z) of the short piles built into a model: clusters of its lowest vertices.
    private static IEnumerable<float> PileStations(MeshFilter filter)
    {
        Vector3[] verts = filter.sharedMesh.vertices;
        float bottom = verts.Min(v => v.y);
        var zs = verts.Where(v => v.y < bottom + 0.15f).Select(v => filter.transform.localPosition.z + v.z).OrderBy(z => z).ToList();
        var stations = new List<float>();
        foreach (float z in zs)
            if (stations.Count == 0 || z - stations[stations.Count - 1] > 0.8f) stations.Add(z);
        return stations;
    }

    // Long timber piles under both deck edges every ~2.6 m, wherever the deck stands clear of the ground: each
    // runs from just under the deck to 0.8 m into the river bed or bank, pairs are tied by a cross beam, and tall
    // pairs get X bracing. Built in the holder's (world-scaled) space as one mesh: wood piles, dark beams.
    // Closes the gap between each deck end and the bank: a short plank ramp runs from the deck end down at a gentle
    // slope until it meets the ground (and tucks just under it), on two stringers, with a timber sill on the
    // ground at its foot and a thick head beam under the deck end that reaches into the soil, so the bridge
    // reads as resting on the bank. Each ramp gets a sloped BoxCollider so the player walks straight on.
    private static string AddLandings(GameObject model, Transform holder, MeshCollider walk, string assetName, Material[] mats, bool back = true, bool front = true)
    {
        const float Slope = 0.32f, MinRamp = 0.5f, MaxRamp = 4f;
        Physics.SyncTransforms();
        Transform old = holder.Find("Ujung Jembatan");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Bounds wb = walk.sharedMesh.bounds;
        float width = 2f * (wb.extents.x - 0.15f), stretch = model.transform.localScale.z;
        var verts = new List<Vector3>(); var wood = new List<int>(); var dark = new List<int>();
        var root = new GameObject("Ujung Jembatan");
        root.transform.SetParent(holder, false);
        root.layer = holder.gameObject.layer;
        var log = new System.Text.StringBuilder();
        foreach (float dir in new[] { -1f, 1f }.Where(d => d < 0f ? back : front))
        {
            float endZ = (wb.center.z + dir * wb.extents.z) * stretch;
            Vector3 inside = holder.TransformPoint(new Vector3(0f, 0f, endZ - dir * 0.15f));
            if (!walk.Raycast(new Ray(inside + Vector3.up * 6f, Vector3.down), out RaycastHit hit, 12f)) continue;
            float top = holder.InverseTransformPoint(hit.point).y;
            // Walk outward until the sloping ramp line meets the ground under the ramp's centre and edges.
            float length = MaxRamp;
            for (float d = 0.1f; d <= MaxRamp; d += 0.05f)
            {
                float line = top - Slope * d;
                bool reached = true;
                foreach (float x in new[] { -width * 0.45f, 0f, width * 0.45f })
                    if (!GroundAt(holder.TransformPoint(new Vector3(x, 0f, endZ + dir * d)), out float g) ||
                        holder.InverseTransformPoint(new Vector3(0f, g, 0f)).y + 0.02f < line) { reached = false; break; }
                if (reached) { length = d; break; }
            }
            length = Mathf.Clamp(length + 0.25f, MinRamp, MaxRamp);
            float drop = Slope * length;
            Vector3 start = new Vector3(0f, top, endZ - dir * 0.05f), finish = new Vector3(0f, top - drop, endZ + dir * length);

            // Planks across the ramp, following the slope.
            for (float d = 0.12f; d < length; d += 0.34f)
            {
                float y = top - Slope * d - 0.04f, z = endZ + dir * d;
                float w = width * 0.5f + Random.Range(-0.06f, 0.06f);
                Beam(verts, wood, new Vector3(-w, y, z), new Vector3(w, y + Random.Range(-0.01f, 0.01f), z), 0.3f, 0.08f, 0f);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (width * 0.5f - 0.35f);
                Beam(verts, dark, new Vector3(x, top - 0.2f, endZ), new Vector3(x, top - drop - 0.2f, endZ + dir * length), 0.16f, 0.2f, 0f);
            }
            // Sill on the ground at the foot of the ramp, head beam under the deck end down into the bank.
            Beam(verts, dark, new Vector3(-width * 0.55f, top - drop - 0.18f, endZ + dir * (length - 0.1f)),
                new Vector3(width * 0.55f, top - drop - 0.18f, endZ + dir * (length - 0.1f)), 0.3f, 0.26f, 0f);
            Vector3 headTop = new Vector3(0f, top - 0.12f, endZ), headBottom = new Vector3(0f, top - drop - 1.2f, endZ);
            foreach (float side in new[] { -1f, 0f, 1f })
                Beam(verts, dark, headTop + Vector3.right * side * width * 0.5f + Vector3.down * 0.0f,
                    headBottom + Vector3.right * side * width * 0.5f, 0.32f, 0.32f, 0f);
            Beam(verts, dark, new Vector3(-width * 0.6f, top - 0.24f, endZ), new Vector3(width * 0.6f, top - 0.24f, endZ), 0.34f, 0.24f, 0f);

            var ramp = new GameObject(dir < 0 ? "Landai Belakang" : "Landai Depan");
            ramp.transform.SetParent(root.transform, false);
            ramp.layer = root.layer;
            ramp.transform.localPosition = (start + finish) * 0.5f + Vector3.down * 0.05f;
            ramp.transform.localRotation = Quaternion.LookRotation(finish - start, Vector3.up);
            ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.1f, (finish - start).magnitude + 0.1f);
            log.Append($"{(dir < 0 ? "back" : "front")} {length:0.00} m drop {drop:0.00}; ");
        }
        var mesh = new Mesh { name = assetName };
        mesh.SetVertices(verts);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(wood, 0);
        mesh.SetTriangles(dark, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = ModelFolder + assetName + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterials = mats;
        GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return log.ToString();
    }

    private static int AddPiles(GameObject model, Transform holder, MeshCollider walk, List<float> keepClear, string assetName, Material[] pileMats)
    {
        const float Radius = 0.2f, Embed = 0.8f, MinClear = 0.5f;
        Physics.SyncTransforms();
        Bounds wb = walk.sharedMesh.bounds;
        float halfX = wb.extents.x - 0.2f, length = wb.size.z;
        int count = Mathf.Max(2, Mathf.CeilToInt((length - 1.6f) / 2.6f) + 1);
        var wood = new List<int>(); var dark = new List<int>(); var verts = new List<Vector3>();
        int piles = 0;
        for (int i = 0; i < count; i++)
        {
            float z = wb.min.z + 0.8f + (length - 1.6f) * i / (count - 1);
            if (keepClear.Any(k => Mathf.Abs(k - z) < 0.9f)) continue;
            var pair = new List<(Vector3 top, float ground)>();
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 world = model.transform.TransformPoint(new Vector3(side * halfX, 0f, z));
                if (!walk.Raycast(new Ray(world + Vector3.up * 6f, Vector3.down), out RaycastHit hit, 12f)) continue;
                if (!GroundAt(world, out float ground)) continue;
                float under = hit.point.y - 0.32f;
                if (under - ground < MinClear) continue;
                Vector3 top = holder.InverseTransformPoint(new Vector3(world.x, under, world.z));
                float g = holder.InverseTransformPoint(new Vector3(world.x, ground, world.z)).y;
                Prism(verts, wood, new Vector3(top.x, g - Embed, top.z), top, Radius);
                pair.Add((top, g));
                piles++;
            }
            if (pair.Count < 2) continue;
            Vector3 a = pair[0].top, b = pair[1].top;
            Beam(verts, dark, a + Vector3.down * 0.14f, b + Vector3.down * 0.14f, 0.22f, 0.24f, 0.25f);
            float low = Mathf.Max(pair[0].ground, pair[1].ground) + 0.3f;
            float high = Mathf.Min(a.y, b.y) - 0.35f;
            if (high - low > 1.2f)
            {
                float bottom = Mathf.Max(low, high - 2.2f);
                Vector3 off = Vector3.Cross(Vector3.up, (b - a).normalized) * (Radius + 0.05f);
                Beam(verts, dark, new Vector3(a.x, high, a.z) + off, new Vector3(b.x, bottom, b.z) + off, 0.1f, 0.16f, 0f);
                Beam(verts, dark, new Vector3(a.x, bottom, a.z) + off, new Vector3(b.x, high, b.z) + off, 0.1f, 0.16f, 0f);
            }
        }
        Transform old = holder.Find("Tiang Pancang");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        if (piles == 0) return 0;
        var mesh = new Mesh { name = assetName };
        mesh.SetVertices(verts);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(wood, 0);
        mesh.SetTriangles(dark, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = ModelFolder + assetName + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var go = new GameObject("Tiang Pancang");
        go.transform.SetParent(holder, false);
        go.layer = holder.gameObject.layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = pileMats;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return piles;
    }

    // Flat-shaded quad whose front faces away from 'inside'.
    private static void Quad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
    {
        int s = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        Vector3 n = Vector3.Cross(b - a, c - a);
        bool flip = Vector3.Dot(n, (a + c) * 0.5f - inside) < 0f;
        // Unity: triangle (a, b, c) faces along Cross(b - a, c - a), so keep that order when n points outward.
        if (!flip) tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        else tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
    }

    private static void Prism(List<Vector3> verts, List<int> tris, Vector3 bottom, Vector3 top, float r)
    {
        const int Sides = 8;
        Vector3 centre = (bottom + top) * 0.5f;
        for (int i = 0; i < Sides; i++)
        {
            float a0 = (i + 0.5f) * Mathf.PI * 2f / Sides, a1 = (i + 1.5f) * Mathf.PI * 2f / Sides;
            Vector3 o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
            Quad(verts, tris, bottom + o0, bottom + o1, top + o1, top + o0, centre);
        }
    }

    private static void Beam(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, float width, float height, float extend)
    {
        Vector3 dir = (b - a).normalized;
        a -= dir * extend; b += dir * extend;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
        Vector3 up = Vector3.Cross(dir, side).normalized;
        Vector3 w = side * width * 0.5f, h = up * height * 0.5f;
        Vector3[] c =
        {
            a - w - h, a + w - h, a + w + h, a - w + h,
            b - w - h, b + w - h, b + w + h, b - w + h,
        };
        Vector3 centre = (a + b) * 0.5f;
        int[,] faces = { { 0, 1, 2, 3 }, { 5, 4, 7, 6 }, { 1, 5, 6, 2 }, { 4, 0, 3, 7 }, { 3, 2, 6, 7 }, { 4, 5, 1, 0 } };
        for (int f = 0; f < 6; f++)
            Quad(verts, tris, c[faces[f, 0]], c[faces[f, 1]], c[faces[f, 2]], c[faces[f, 3]], centre);
    }

    private static bool GroundAt(Vector3 world, out float height)
    {
        Terrain terrain = Terrain.activeTerrains.Where(t =>
        {
            Vector3 p = t.transform.position, s = t.terrainData.size;
            return world.x >= p.x && world.x <= p.x + s.x && world.z >= p.z && world.z <= p.z + s.z;
        }).OrderByDescending(t => t.SampleHeight(world) + t.transform.position.y).FirstOrDefault();
        height = terrain != null ? terrain.SampleHeight(world) + terrain.transform.position.y : 0f;
        return terrain != null;
    }

    private static Material[] BridgeMaterials()
    {
        string leafPath = MaterialFolder + "M_Jembatan_Daun.mat";
        var leaf = AssetDatabase.LoadAssetAtPath<Material>(leafPath);
        if (leaf == null)
        {
            AssetDatabase.CopyAsset(MaterialFolder + "M_Jembatan_Kayu.mat", leafPath);
            leaf = AssetDatabase.LoadAssetAtPath<Material>(leafPath);
            var green = new Color(0.38f, 0.62f, 0.24f);
            if (leaf.HasProperty("_BaseColor")) leaf.SetColor("_BaseColor", green);
            if (leaf.HasProperty("_Color")) leaf.SetColor("_Color", green);
            EditorUtility.SetDirty(leaf);
        }
        return new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Kayu.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Kayu_Gelap.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Ujung.mat"),
            leaf,
        };
    }

    private static Material Pick(Material[] materials, Material source)
    {
        string name = source != null ? source.name : "";
        if (name.StartsWith("Kayu_Gelap")) return materials[1];
        if (name.StartsWith("Ujung")) return materials[2];
        if (name.StartsWith("Daun")) return materials[3];
        return materials[0];
    }
}
