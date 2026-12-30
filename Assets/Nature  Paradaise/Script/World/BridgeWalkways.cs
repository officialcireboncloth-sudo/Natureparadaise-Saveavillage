using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes the bridges walkable without a hitch, at scene load; Map.unity and the terrain are not changed.
/// The Rimba bridge has a floor of sixteen tilted boxes, which turn into a saw blade with gaps once the bridge is stretched:
/// one smooth strip with side walls replaces them. A bridge end that hangs short of the land gets a plank landing, and
/// slanted guides before the rail ends lead a player who comes in crooked onto the deck instead of stopping them.
/// </summary>
public static class BridgeWalkways
{
    const float HalfLength = 8.5f, HalfWidth = 2.7f, Rise = 1.96f, Wall = 1.1f;
    static Mesh smooth;
    static Material planks;
    static readonly HashSet<Transform> done = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++) Fix(SceneManager.GetSceneAt(i));
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Fix(scene);

    static void Fix(Scene scene)
    {
        if (!scene.isLoaded) return;
        var rimba = new List<Transform>();
        var ivy = new List<MeshFilter>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Lintasan 0" && t.parent != null) rimba.Add(t.parent);
                else if (t.name == "Collider" && t.TryGetComponent(out MeshCollider c) && c.enabled && t.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && t.parent != null && t.parent.name.StartsWith("Jembatan")) ivy.Add(f);
            }
        if (rimba.Count == 0 && ivy.Count == 0) return;
        // The planks take the wood of the leafy bridges.
        Material wood = planks = ivy.SelectMany(f => f.transform.parent.GetComponentsInChildren<MeshRenderer>()).Where(r => r.enabled).SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && (m.name.StartsWith("Jati") || m.name.StartsWith("M_Jembatan_Kayu")));
        foreach (Transform bridge in rimba)
        {
            Rimba(bridge, wood);
        }
        foreach (MeshFilter f in ivy)
        {
            if (!done.Add(f.transform)) continue;
            // The new model stands on the old one (Pulau B, north river): two bridges in one place. Only the old look goes.
            for (Transform p = f.transform.parent; p != null; p = p.parent)
                if (p.name == "Jembatan GPT")
                    for (Transform old = p.parent; old != null && old.name != "Terrain dan Air"; old = old.parent)
                        if (old.TryGetComponent(out MeshRenderer look) && (old.name.StartsWith("Jembatan") || old.name.StartsWith("Dek"))) look.enabled = false;
            Bounds b = f.sharedMesh.bounds;
            Transform t = f.transform;
            var axes = new[] { t.TransformVector(new Vector3(b.extents.x, 0f, 0f)), t.TransformVector(new Vector3(0f, b.extents.y, 0f)), t.TransformVector(new Vector3(0f, 0f, b.extents.z)) }.OrderByDescending(v => new Vector2(v.x, v.z).magnitude).ToArray();
            Vector3 centre = t.TransformPoint(b.center), along = axes[0];
            float half = new Vector2(axes[1].x, axes[1].z).magnitude;
            var deck = t.GetComponent<MeshCollider>();
            if (Deck(deck, centre - along, along, out Vector3 a) && Deck(deck, centre + along, -along, out Vector3 z)) Ends(t, a, z, half, wood);
        }
    }

    // The walking surface just inside one end.
    static bool Deck(Collider deck, Vector3 end, Vector3 inward, out Vector3 at)
    {
        inward.y = 0f;
        at = end + inward.normalized * .12f;
        bool hit = deck.Raycast(new Ray(new Vector3(at.x, deck.bounds.max.y + 1f, at.z), Vector3.down), out RaycastHit h, 20f);
        if (hit) at = h.point;
        return hit;
    }

    // ---- The Rimba floor ----

    /// <summary>For a Rimba bridge that is put down while playing.</summary>
    public static void Rimba(Transform bridge) => Rimba(bridge, planks);

    static void Rimba(Transform bridge, Material wood)
    {
        if (!Smooth(bridge.gameObject)) return;
        Ends(bridge, bridge.TransformPoint(new Vector3(-HalfLength, 0f, 0f)), bridge.TransformPoint(new Vector3(HalfLength, 0f, 0f)), HalfWidth * bridge.TransformVector(Vector3.forward).magnitude, wood);
    }

    // Swaps the boxes for one smooth strip; false when there are none (any more).
    static bool Smooth(GameObject bridge)
    {
        bool any = false;
        foreach (Transform child in bridge.transform)
            if (child.name.StartsWith("Lintasan "))
                foreach (BoxCollider box in child.GetComponents<BoxCollider>()) if (box.enabled) { box.enabled = false; any = true; }
        if (!any) return false;
        // On the bridge itself, so any stretch bends floor and model alike.
        bridge.AddComponent<MeshCollider>().sharedMesh = smooth != null ? smooth : smooth = Strip();
        return true;
    }

    static Mesh Strip()
    {
        const int Steps = 40;
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i <= Steps; i++)
        {
            float x = Mathf.Lerp(-HalfLength, HalfLength, i / (float)Steps), y = Rise * (1f - x * x / (HalfLength * HalfLength));
            v.Add(new Vector3(x, y + Wall, -HalfWidth)); v.Add(new Vector3(x, y, -HalfWidth));
            v.Add(new Vector3(x, y, HalfWidth)); v.Add(new Vector3(x, y + Wall, HalfWidth));
            if (i == 0) continue;
            int a = (i - 1) * 4, b = i * 4;
            for (int k = 0; k < 3; k++) t.AddRange(new[] { a + k, a + k + 1, b + k, b + k, a + k + 1, b + k + 1 });
        }
        var mesh = new Mesh { name = "Lantai Jembatan Rimba" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;
    }

    // ---- The ends ----

    static void Ends(Transform bridge, Vector3 a, Vector3 b, float half, Material wood)
    {
        var holder = new GameObject("Sambungan Jembatan").transform;
        // Not under the bridge: its stretch would skew everything built here.
        SceneManager.MoveGameObjectToScene(holder.gameObject, bridge.gameObject.scene);
        Vector3 out1 = a - b; out1.y = 0f; out1.Normalize();
        Landing(holder, a, out1, half, wood);
        Landing(holder, b, -out1, half, wood);
    }

    static float Ground(Vector3 at)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 q = at - t.GetPosition();
            if (q.x >= 0f && q.z >= 0f && q.x <= t.terrainData.size.x && q.z <= t.terrainData.size.z) return t.SampleHeight(at) + t.GetPosition().y;
        }
        return float.NegativeInfinity;
    }

    static void Landing(Transform holder, Vector3 end, Vector3 outward, float half, Material wood)
    {
        Vector3 side = Vector3.Cross(Vector3.up, outward);
        float Land(float d) => Mathf.Max(Ground(end + outward * d), Mathf.Max(Ground(end + outward * d + side * (half * .7f)), Ground(end + outward * d - side * (half * .7f))));
        float Low(float d) => Mathf.Min(Ground(end + outward * d), Mathf.Min(Ground(end + outward * d + side * (half * .7f)), Ground(end + outward * d - side * (half * .7f))));
        // The first spot where the land is near deck height and level enough to walk on.
        float reach = -1f;
        for (float d = .3f; d <= 6.5f; d += .1f)
            if (Low(d) > end.y - .15f - .2f * d && Mathf.Abs(Low(d + .6f) - Low(d)) < .42f) { reach = d; break; }
        float gap = 0f;
        if (reach > 0f)
            for (float d = .1f; d < reach; d += .1f) gap = Mathf.Max(gap, Mathf.Lerp(end.y, Land(reach), d / reach) - Low(d));
        if (reach > 0f && gap > .14f)
        {
            Vector3 from = end - outward * .06f + Vector3.up * .015f, to = end + outward * reach;
            to.y = Land(reach) + .03f;
            Planks(holder, from, to, outward, side, half, gap > .55f, wood);
            // A short slope down where the land beside is lower than the last plank.
            Box(holder, to, to + outward * .7f + Vector3.down * .35f, half);
            end = to;
        }
        // Slanted guides: from the inner side of the rail outward.
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 inner = end + side * (s * (half - .16f)), outer = end + outward * .55f + side * (s * (half + .45f));
            Vector3 mid = (inner + outer) * .5f + Vector3.up * .45f, run = outer - inner; run.y = 0f;
            var guide = new GameObject("Pengarah").transform;
            guide.SetPositionAndRotation(mid, Quaternion.LookRotation(run.normalized, Vector3.up));
            guide.SetParent(holder, true);
            Size(guide.gameObject.AddComponent<BoxCollider>(), new Vector3(.06f, 1.3f, run.magnitude));
        }
    }

    // A slab whose top runs from a to b.
    static void Box(Transform holder, Vector3 a, Vector3 b, float half)
    {
        var go = new GameObject("Lantai").transform;
        Quaternion turn = Quaternion.LookRotation((b - a).normalized, Vector3.up);
        go.SetPositionAndRotation((a + b) * .5f - turn * Vector3.up * .1f, turn);
        go.SetParent(holder, true);
        Size(go.gameObject.AddComponent<BoxCollider>(), new Vector3(half * 2f, .2f, (b - a).magnitude + .02f));
    }

    static void Size(BoxCollider box, Vector3 metres)
    {
        Vector3 s = box.transform.lossyScale;
        box.size = new Vector3(metres.x / Mathf.Max(1e-4f, Mathf.Abs(s.x)), metres.y / Mathf.Max(1e-4f, Mathf.Abs(s.y)), metres.z / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
    }

    static void Planks(Transform holder, Vector3 from, Vector3 to, Vector3 outward, Vector3 side, float half, bool rails, Material wood)
    {
        Box(holder, from, to, half);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector3 run = to - from, dir = run.normalized, up = Vector3.Cross(dir, side).normalized;
        if (up.y < 0f) up = -up;
        void Beam(Vector3 centre, Vector3 x, Vector3 y, Vector3 z, Vector3 size)
        {
            Vector3 hx = x * (size.x * .5f), hy = y * (size.y * .5f), hz = z * (size.z * .5f);
            void Face(Vector3 o, Vector3 r, Vector3 u, float w, float h)
            {
                int k = v.Count; Vector3 normal = o.normalized;
                v.Add(centre + o - r - u); v.Add(centre + o + r - u); v.Add(centre + o + r + u); v.Add(centre + o - r + u);
                for (int i = 0; i < 4; i++) n.Add(normal);
                uv.Add(Vector2.zero); uv.Add(new Vector2(w, 0f)); uv.Add(new Vector2(w, h)); uv.Add(new Vector2(0f, h));
                bool front = Vector3.Dot(Vector3.Cross(u, r), o) > 0f;
                t.AddRange(front ? new[] { k, k + 3, k + 1, k + 1, k + 3, k + 2 } : new[] { k, k + 1, k + 3, k + 1, k + 2, k + 3 });
            }
            Face(hy, hx, hz, size.x, size.z); Face(-hy, hx, hz, size.x, size.z);
            Face(hz, hx, hy, size.x, size.y); Face(-hz, hx, hy, size.x, size.y);
            Face(hx, hz, hy, size.z, size.y); Face(-hx, hz, hy, size.z, size.y);
        }
        int count = Mathf.Max(2, Mathf.RoundToInt(run.magnitude / .3f));
        float each = run.magnitude / count;
        for (int i = 0; i < count; i++)
            Beam(from + dir * (each * (i + .5f)) - up * .04f, side, up, dir, new Vector3(half * 2f, .08f, each - .025f));
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 edge = side * (s * (half - .12f));
            Beam((from + to) * .5f + edge - up * .16f, side, up, dir, new Vector3(.16f, .16f, run.magnitude));
            if (!rails) continue;
            int posts = Mathf.Max(1, Mathf.RoundToInt(run.magnitude / 1.6f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 foot = Vector3.Lerp(from + dir * .1f, to - dir * .1f, i / (float)posts) + edge;
                float down = Mathf.Clamp(foot.y - Ground(foot) + .3f, .2f, 6f);
                Beam(foot + Vector3.up * ((.8f - down) * .5f), side, Vector3.up, outward, new Vector3(.14f, .8f + down, .14f));
            }
            foreach (float h in new[] { .38f, .7f }) Beam((from + to) * .5f + edge + Vector3.up * h, side, up, dir, new Vector3(.07f, .1f, run.magnitude));
            var wall = new GameObject("Pagar").transform;
            wall.SetPositionAndRotation((from + to) * .5f + edge + Vector3.up * .5f, Quaternion.LookRotation(dir, Vector3.up));
            wall.SetParent(holder, true);
            Size(wall.gameObject.AddComponent<BoxCollider>(), new Vector3(.14f, 1.2f, run.magnitude));
        }
        if (wood == null) return;
        var go = new GameObject("Papan");
        Vector3 origin = (from + to) * .5f;
        var mesh = new Mesh { name = "Papan Sambungan" };
        mesh.SetVertices(v.Select(p => p - origin).ToList()); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        go.transform.SetParent(holder, false);
        go.transform.position = origin;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = wood;
    }
}
