using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

/// <summary>Scene-view editing and the fence builder for <see cref="FenceLayout"/>.</summary>
[CustomEditor(typeof(FenceLayout))]
public sealed class FenceLayoutEditor : Editor
{
    // ---------------------------------------------------------------- presets
    const string KayuRoot = "Assets/Nature  Paradaise/Models/PagarKayu/";
    const string RambatRoot = "Assets/Nature  Paradaise/Models/PagarRambat/";
    const string FarmRoot = "Assets/Nature  Paradaise/Prefabs/FarmReference/Modules/";
    const string ToonRoot = "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Props/Fence Kits/";

    public sealed class Preset
    {
        public string name, segment, shortSegment, post, albedo, material;
        public string[] variants = Array.Empty<string>();
        public float pitch, shortPitch;
        public bool postEveryJoint;
    }

    public static readonly Preset[] Presets =
    {
        new Preset { name = "Kayu", segment = KayuRoot + "PagarKayu_2m.fbx", shortSegment = KayuRoot + "PagarKayu_1m.fbx",
            post = KayuRoot + "TiangAkhir.fbx", albedo = KayuRoot + "PagarKayu_Albedo.png", material = KayuRoot + "PagarKayu.mat" },
        new Preset { name = "Rambat (hijau)", segment = RambatRoot + "PagarRambat_2m.fbx", shortSegment = RambatRoot + "PagarRambat_1m.fbx",
            post = RambatRoot + "TiangRambat.fbx", albedo = RambatRoot + "PagarRambat_Albedo.png", material = RambatRoot + "PagarRambat.mat" },
        new Preset { name = "Kebun (rel)", segment = FarmRoot + "Fence_Rails_2m.prefab", shortSegment = FarmRoot + "Fence_Rails_1m.prefab",
            post = FarmRoot + "Fence_Post.prefab", pitch = 2f, shortPitch = 1f, postEveryJoint = true },
        new Preset { name = "Toon Farm", segment = ToonRoot + "TFP_Fence_01A_Module_2.prefab", pitch = 2.2f,
            variants = new[] { ToonRoot + "TFP_Fence_01A_Module_1.prefab", ToonRoot + "TFP_Fence_01A_Module_3.prefab" },
            post = ToonRoot + "TFP_Fence_01A_Pole.prefab" },
    };
    static readonly string[] PresetNames = { "Kayu", "Rambat (hijau)", "Kebun (rel)", "Toon Farm", "Custom (prefab sendiri)" };

    static GameObject Load(string path) => string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);

    static Material PresetMaterial(Preset p)
    {
        if (string.IsNullOrEmpty(p.material)) return null;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(p.material);
        if (mat != null) return mat;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p.albedo);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (tex == null || shader == null) return null;
        mat = new Material(shader);
        mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Smoothness", .16f);
        AssetDatabase.CreateAsset(mat, p.material);
        return mat;
    }

    public static void ApplyPreset(FenceLayout f, int index)
    {
        f.preset = index;
        if (index < 0 || index >= Presets.Length) return;
        Preset p = Presets[index];
        f.segment = Load(p.segment);
        f.shortSegment = Load(p.shortSegment);
        f.post = Load(p.post);
        f.variants = Array.ConvertAll(p.variants, Load);
        f.pitch = p.pitch; f.shortPitch = p.shortPitch;
        f.postEveryJoint = p.postEveryJoint;
        f.material = PresetMaterial(p);
    }

    // ---------------------------------------------------------------- create
    [MenuItem("Nature Paradise/Pagar Modular")]
    [MenuItem("GameObject/Nature Paradise/Pagar (Fence Layout)", false, 10)]
    [MenuItem("Tools/Nature Paradise/Pagar/Pagar Modular (Fence Layout)")]
    static void Create()
    {
        var go = new GameObject("Pagar");
        var view = SceneView.lastActiveSceneView;
        Vector3 at = view != null ? view.pivot : Vector3.zero;
        if (Ground(null, new Ray(at + Vector3.up * 300f, Vector3.down), out Vector3 g)) at = g;
        go.transform.position = at;
        var f = go.AddComponent<FenceLayout>();
        ApplyPreset(f, 0);
        Undo.RegisterCreatedObjectUndo(go, "Buat pagar");
        Selection.activeGameObject = go;
        Debug.Log("[PAGAR] Pagar baru dibuat. Ctrl+klik di tanah pada Scene view untuk menambah titik.");
    }

    // ---------------------------------------------------------------- inspector
    FenceLayout F => (FenceLayout)target;

    // Scene editing hooks the Scene view directly, so it works even when the Inspector is locked on something else.
    [InitializeOnLoadMethod]
    static void Hook()
    {
        SceneView.duringSceneGui += view => { var f = Selected(); if (f != null) SceneEdit(f); };
        Undo.undoRedoPerformed += () => { var f = Selected(); if (f != null) Rebuild(f); };
    }

    static FenceLayout Selected()
    {
        var go = Selection.activeGameObject;
        return go != null ? go.GetComponentInParent<FenceLayout>() : null;
    }

    public override void OnInspectorGUI()
    {
        var f = F;
        EditorGUILayout.HelpBox(
            "Ctrl + klik di tanah: tambah titik (dekat garis = sisipkan).\n" +
            "Ctrl + Shift + klik pada titik: hapus titik.\n" +
            "Geser bola kuning: pindahkan titik, menempel ke tanah.", MessageType.Info);

        EditorGUI.BeginChangeCheck();
        int preset = EditorGUILayout.Popup("Model", Mathf.Clamp(f.preset, 0, PresetNames.Length - 1), PresetNames);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(f, "Ganti model pagar");
            ApplyPreset(f, preset);
            Rebuild(f);
        }

        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("mode"), new GUIContent("Mode", "Fence: pagar. Objects: sebar pohon/semak di sepanjang garis."));
        if (f.mode == FenceLayout.LayoutMode.Fence)
        {
            using (new EditorGUI.DisabledScope(f.preset < Presets.Length))
            {
                Prop("segment", "Modul panjang"); Prop("shortSegment", "Modul pendek"); Prop("variants", "Variasi modul");
                Prop("post", "Tiang"); Prop("pitch", "Jarak tiang (m)"); Prop("shortPitch", "Jarak modul pendek (m)");
                Prop("postEveryJoint", "Tiang di tiap sambungan"); Prop("material", "Material");
            }
            Prop("slope", "Di tanah miring");
            Prop("closed", "Tutup jadi keliling");
            Prop("colliders", "Pemain tidak bisa tembus");
            Prop("sink", "Turunkan ke tanah (m)");
        }
        else
        {
            Prop("objects", "Objek (acak)"); Prop("spacing", "Jarak (m)"); Prop("sideJitter", "Geser samping acak (m)");
            Prop("scaleRange", "Skala min / max"); Prop("randomYaw", "Putar acak"); Prop("closed", "Tutup jadi keliling");
            Prop("seed", "Seed acak");
        }
        if (EditorGUI.EndChangeCheck())
        {
            serializedObject.ApplyModifiedProperties();
            Rebuild(f);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Titik: {f.points.Count}    Panjang: {Length(f):0.0} m");
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(f.points.Count == 0))
                if (GUILayout.Button("Hapus titik terakhir")) { Undo.RecordObject(f, "Hapus titik"); f.points.RemoveAt(f.points.Count - 1); Rebuild(f); }
            if (GUILayout.Button("Bangun ulang")) Rebuild(f);
        }
        if (f.mode == FenceLayout.LayoutMode.Objects && GUILayout.Button("Acak lagi")) { Undo.RecordObject(f, "Acak"); f.seed++; Rebuild(f); }
        using (new EditorGUI.DisabledScope(f.points.Count == 0))
            if (GUILayout.Button("Hapus semua titik")) { Undo.RecordObject(f, "Hapus titik"); f.points.Clear(); Rebuild(f); }
    }

    void Prop(string name, string label) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name), new GUIContent(label), true);

    static float Length(FenceLayout f)
    {
        float sum = 0f;
        for (int i = 1; i < f.points.Count; i++) sum += Vector3.Distance(f.points[i - 1], f.points[i]);
        if (f.closed && f.points.Count > 2) sum += Vector3.Distance(f.points[^1], f.points[0]);
        return sum;
    }

    // ---------------------------------------------------------------- scene view
    static void SceneEdit(FenceLayout f)
    {
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.control && e.type == EventType.Layout) HandleUtility.AddDefaultControl(id); // Ctrl: click never selects the terrain

        // Lines.
        Handles.color = new Color(1f, .82f, .35f, .9f);
        for (int i = 1; i < f.points.Count; i++) Handles.DrawAAPolyLine(4f, f.WorldPoint(i - 1), f.WorldPoint(i));
        if (f.closed && f.points.Count > 2) { Handles.color = new Color(1f, .82f, .35f, .45f); Handles.DrawAAPolyLine(3f, f.WorldPoint(f.points.Count - 1), f.WorldPoint(0)); }

        // Point handles: drag along the ground.
        for (int i = 0; i < f.points.Count; i++)
        {
            Vector3 wp = f.WorldPoint(i);
            float size = HandleUtility.GetHandleSize(wp) * .11f;
            bool deleting = e.control && e.shift;
            Handles.color = deleting ? new Color(1f, .3f, .25f) : new Color(1f, .82f, .35f);
            if (deleting)
            {
                if (Handles.Button(wp, Quaternion.identity, size, size * 1.3f, Handles.SphereHandleCap))
                {
                    Undo.RecordObject(f, "Hapus titik pagar"); f.points.RemoveAt(i); Rebuild(f); GUIUtility.ExitGUI();
                }
                continue;
            }
            EditorGUI.BeginChangeCheck();
            Handles.FreeMoveHandle(wp, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck() && Ground(f, HandleUtility.GUIPointToWorldRay(e.mousePosition), out Vector3 g))
            {
                Undo.RecordObject(f, "Geser titik pagar");
                f.points[i] = f.transform.InverseTransformPoint(g);
                Rebuild(f);
            }
        }

        // Ctrl + click: append, or insert when the cursor is on a segment.
        if (e.control && !e.shift)
        {
            bool hit = Ground(f, HandleUtility.GUIPointToWorldRay(e.mousePosition), out Vector3 cursor);
            if (hit)
            {
                int insert = NearestSegment(f, cursor, HandleUtility.GetHandleSize(cursor) * .25f);
                Handles.color = new Color(1f, .3f, .25f, .9f);
                Handles.SphereHandleCap(0, cursor, Quaternion.identity, HandleUtility.GetHandleSize(cursor) * .12f, EventType.Repaint);
                if (insert < 0 && f.points.Count > 0)
                {
                    Handles.DrawDottedLine(f.WorldPoint(f.points.Count - 1), cursor, 4f);
                    Handles.Label(cursor + Vector3.up * .5f, $"{Vector3.Distance(f.WorldPoint(f.points.Count - 1), cursor):0.0} m");
                }
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
                {
                    Undo.RecordObject(f, "Tambah titik pagar");
                    Vector3 local = f.transform.InverseTransformPoint(cursor);
                    if (insert >= 0) f.points.Insert(insert, local); else f.points.Add(local);
                    Rebuild(f);
                    e.Use();
                }
            }
            if (e.type == EventType.MouseMove) SceneView.RepaintAll();
        }
    }

    /// <summary>Index to insert at when the cursor lies on an existing segment, else -1.</summary>
    static int NearestSegment(FenceLayout f, Vector3 p, float tolerance)
    {
        int count = f.points.Count, best = -1; float bestD = tolerance;
        int last = f.closed && count > 2 ? count : count - 1;
        for (int i = 0; i < last; i++)
        {
            Vector3 a = f.WorldPoint(i), b = f.WorldPoint((i + 1) % count);
            float d = HandleUtility.DistancePointLine(p, a, b);
            if (d < bestD && Vector3.Distance(p, a) > tolerance && Vector3.Distance(p, b) > tolerance) { bestD = d; best = i + 1; }
        }
        return best;
    }

    static bool Ours(FenceLayout f, Transform t) =>
        t.GetComponentInParent<FenceLayout>() != null || (f != null && t.IsChildOf(f.transform));

    /// <summary>Nearest surface along the ray, skipping fences; falls back to the terrain height.</summary>
    public static bool Ground(FenceLayout f, Ray ray, out Vector3 point)
    {
        bool found = false; RaycastHit best = default;
        foreach (var hit in Physics.RaycastAll(ray, 5000f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ours(f, hit.collider.transform) && (!found || hit.distance < best.distance)) { best = hit; found = true; }
        if (found) { point = best.point; return true; }
        var terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null && new Plane(Vector3.up, terrain.transform.position).Raycast(ray, out float d))
        {
            point = ray.GetPoint(d); point.y = terrain.SampleHeight(point) + terrain.transform.position.y; return true;
        }
        point = default; return false;
    }

    // ---------------------------------------------------------------- builder
    /// <summary>Test hook: re-samples a point onto the ground (defaults to physics + terrain).</summary>
    public static Func<FenceLayout, Vector3, Vector3> GroundOverride;

    static Vector3 Snap(FenceLayout f, Vector3 p) =>
        GroundOverride != null ? GroundOverride(f, p) :
        Ground(f, new Ray(p + Vector3.up * 40f, Vector3.down), out Vector3 g) ? g : p;

    struct Module
    {
        public GameObject prefab;
        public Vector3 axis, start;
        public float length;
        public Bounds bounds;
    }

    static Module Measure(GameObject prefab, float pitch = 0f)
    {
        var m = new Module { prefab = prefab };
        if (prefab == null) return m;
        var temp = UnityEngine.Object.Instantiate(prefab);
        temp.hideFlags = HideFlags.HideAndDontSave;
        temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        temp.transform.localScale = Vector3.one;
        bool any = false; Bounds b = default;
        foreach (var filter in temp.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Bounds mb = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = filter.transform.TransformPoint(c);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        m.bounds = b;
        Transform end = null;
        foreach (var t in temp.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("End")) { end = t; break; }
        Vector3 endFlat = end != null ? new Vector3(end.position.x, 0f, end.position.z) : Vector3.zero;
        if (end != null && endFlat.magnitude > .2f) { m.axis = endFlat.normalized; m.length = endFlat.magnitude; m.start = Vector3.zero; }
        else
        {
            bool alongX = b.size.x >= b.size.z;
            m.axis = alongX ? Vector3.right : Vector3.forward;
            m.length = alongX ? b.size.x : b.size.z;
            m.start = alongX ? new Vector3(b.min.x, 0f, 0f) : new Vector3(0f, 0f, b.min.z);
        }
        if (pitch > 0f) { m.length = pitch; m.start = Vector3.zero; }
        UnityEngine.Object.DestroyImmediate(temp);
        return m;
    }

    static GameObject Spawn(GameObject prefab, Transform parent)
    {
        var obj = PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene) as GameObject;
        if (obj == null) obj = UnityEngine.Object.Instantiate(prefab);
        obj.transform.SetParent(parent, false);
        return obj;
    }

    static void Static(GameObject root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
    }

    public static void Rebuild(FenceLayout f)
    {
        if (f == null) return;
        Transform old = f.transform.Find("Generated");
        if (old != null) DestroyImmediate(old.gameObject);
        var gen = new GameObject("Generated").transform;
        gen.SetParent(f.transform, false);
        var path = new List<Vector3>();
        foreach (var p in f.points) path.Add(f.transform.TransformPoint(p));
        if (f.closed && path.Count > 2) path.Add(path[0]);
        if (path.Count >= 2)
        {
            if (f.mode == FenceLayout.LayoutMode.Fence) BuildFence(f, gen, path);
            else BuildObjects(f, gen, path);
        }
        Static(gen.gameObject);
        if (!EditorApplication.isPlaying && f.gameObject.scene.IsValid() && !EditorSceneManager.IsPreviewScene(f.gameObject.scene))
            EditorSceneManager.MarkSceneDirty(f.gameObject.scene);
    }

    /// <summary>
    /// A parent that maps (forward, up) by the shear [[1,0],[k,1]]: rails follow the slope while
    /// verticals stay vertical. Built as rotate · scale · rotate (2×2 SVD), which Unity renders exactly.
    /// </summary>
    static Transform Holder(Transform parent, Vector3 p0, Vector3 dir, float k, bool shear, Vector3 p1)
    {
        var seg = new GameObject("Bagian").transform;
        seg.SetParent(parent, false);
        seg.position = p0;
        if (!shear || Mathf.Abs(k) < .003f)
        {
            Vector3 d = p1 - p0;
            seg.rotation = Quaternion.LookRotation(shear || d.sqrMagnitude < 1e-4f ? dir : d.normalized, Vector3.up);
            return seg;
        }
        seg.rotation = Quaternion.LookRotation(dir, Vector3.up);
        // SVD of [[a,b],[c,d]] = [[1,0],[k,1]] in (forward, up) coordinates.
        float E = 1f, Fv = 0f, G = k * .5f, H = k * .5f;
        float Q = Mathf.Sqrt(E * E + H * H), R = Mathf.Sqrt(Fv * Fv + G * G);
        float sx = Q + R, sy = Q - R;
        float a1 = Mathf.Atan2(G, Fv), a2 = Mathf.Atan2(H, E);
        float theta2 = (a2 - a1) * .5f, theta1 = (a2 + a1) * .5f;
        // A rotation turning forward toward up is a negative rotation about Unity's +X.
        var r1 = new GameObject("Miring A").transform; r1.SetParent(seg, false); r1.localRotation = Quaternion.Euler(-theta1 * Mathf.Rad2Deg, 0f, 0f);
        var sc = new GameObject("Miring B").transform; sc.SetParent(r1, false); sc.localScale = new Vector3(1f, sy, sx);
        var r2 = new GameObject("Miring C").transform; r2.SetParent(sc, false); r2.localRotation = Quaternion.Euler(-theta2 * Mathf.Rad2Deg, 0f, 0f);
        return r2;
    }

    static void BuildFence(FenceLayout f, Transform gen, List<Vector3> path)
    {
        Module longM = Measure(f.segment, f.pitch);
        if (longM.prefab == null || longM.length < .1f) return;
        Module shortM = Measure(f.shortSegment, f.shortPitch);
        Module postM = Measure(f.post);
        var looks = new List<Module> { longM };
        if (f.variants != null) foreach (var v in f.variants) if (v != null) looks.Add(Measure(v, f.pitch));
        bool shear = f.slope == FenceLayout.SlopeMode.Shear;
        var joints = new List<(Vector3 point, Vector3 dir)>();
        int pieceIndex = 0;

        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = path[i - 1], flat = path[i] - a; flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < .2f) continue;
            List<Module> run = Fill(distance, longM, shortM);
            float total = 0f; foreach (var m in run) total += m.length;
            float stretch = distance / total;
            Vector3 dir = flat / distance;
            float along = 0f;
            foreach (var picked in run)
            {
                Module m = picked.prefab == longM.prefab && looks.Count > 1 ? looks[Hash(f.seed, pieceIndex) % looks.Count] : picked;
                pieceIndex++;
                float span = m.length * stretch;
                Vector3 p0 = Snap(f, a + dir * along), p1 = Snap(f, a + dir * (along + span));
                if (f.postEveryJoint) joints.Add((p0, dir));
                float k = (p1.y - p0.y) / span;
                Transform holder = Holder(gen, p0 - Vector3.up * f.sink, dir, k, shear, p1 - Vector3.up * f.sink);
                Quaternion align = Quaternion.FromToRotation(m.axis, Vector3.forward);
                // 3 % overlap hides hairline gaps where neighbouring pieces meet at an angle.
                Vector3 scale = Vector3.one + new Vector3(Mathf.Abs(m.axis.x), Mathf.Abs(m.axis.y), Mathf.Abs(m.axis.z)) * (stretch * 1.03f - 1f);
                var obj = Spawn(m.prefab, holder);
                obj.name = m.prefab.name;
                obj.transform.localRotation = align;
                obj.transform.localScale = scale;
                obj.transform.localPosition = -(align * Vector3.Scale(scale, m.start));
                Paint(obj, f.material);
                foreach (var c in obj.GetComponentsInChildren<Collider>()) c.enabled = !shear; // sheared colliders misbehave; one clean box below
                if (f.colliders) Blocker(gen, p0, p1, m.bounds, m.axis);
                along += span;
            }
        }
        bool closed = f.closed && f.points.Count > 2;
        if (!closed)
        {
            Vector3 last = path[^1] - path[^2]; last.y = 0f;
            joints.Add((Snap(f, path[^1]), last.sqrMagnitude > 1e-4f ? last.normalized : Vector3.forward));
        }
        if (postM.prefab == null) return;
        foreach (var (point, dir) in joints)
        {
            var post = Spawn(postM.prefab, gen);
            post.name = postM.prefab.name;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            post.transform.rotation = rot;
            post.transform.position = point - rot * new Vector3(postM.bounds.center.x, 0f, postM.bounds.center.z) - Vector3.up * f.sink;
            Paint(post, f.material);
            if (f.colliders && post.GetComponentInChildren<Collider>() == null)
            {
                var box = post.AddComponent<BoxCollider>(); box.center = postM.bounds.center; box.size = postM.bounds.size;
            }
        }
    }

    static void Paint(GameObject obj, Material mat)
    {
        if (mat == null) return;
        foreach (var r in obj.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;
    }

    /// <summary>One upright box per piece along p0→p1, never sheared, so the player is blocked cleanly.</summary>
    static void Blocker(Transform gen, Vector3 p0, Vector3 p1, Bounds bounds, Vector3 axis)
    {
        float height = Mathf.Max(.6f, bounds.max.y), width = Mathf.Max(.25f, Mathf.Abs(axis.x) > .5f ? bounds.size.z : bounds.size.x);
        var box = new GameObject("Penghalang").AddComponent<BoxCollider>();
        box.transform.SetParent(gen, false);
        Vector3 d = p1 - p0;
        box.transform.position = (p0 + p1) * .5f;
        box.transform.rotation = Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward, Vector3.up);
        box.center = new Vector3(0f, height * .5f, 0f);
        box.size = new Vector3(width, height, d.magnitude);
    }

    static int Hash(int seed, int i) => Mathf.Abs((seed * 73856093) ^ (i * 19349663));

    /// <summary>Long modules plus at most one short one, whichever needs the least stretch.</summary>
    static List<Module> Fill(float distance, Module longM, Module shortM)
    {
        var best = new List<Module>();
        float bestError = float.MaxValue;
        int maxLong = Mathf.CeilToInt(distance / longM.length) + 1;
        bool hasShort = shortM.prefab != null && shortM.length > .1f;
        for (int n = 0; n <= maxLong; n++)
            for (int s = 0; s <= (hasShort ? 1 : 0); s++)
            {
                if (n + s == 0) continue;
                float total = n * longM.length + s * shortM.length;
                float error = Mathf.Abs(Mathf.Log(distance / total)) + (n + s) * .002f;
                if (error >= bestError) continue;
                bestError = error; best.Clear();
                for (int k = 0; k < n; k++) best.Add(longM);
                if (s > 0) best.Insert(best.Count / 2, shortM);
            }
        return best;
    }

    static void BuildObjects(FenceLayout f, Transform gen, List<Vector3> path)
    {
        var pool = new List<GameObject>();
        if (f.objects != null) foreach (var o in f.objects) if (o != null) pool.Add(o);
        if (pool.Count == 0) return;
        var rng = new Random(f.seed);
        float spacing = Mathf.Max(.3f, f.spacing), next = spacing * .5f;
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = path[i - 1], flat = path[i] - a; flat.y = 0f;
            float length = flat.magnitude;
            if (length < .05f) continue;
            Vector3 dir = flat / length, side = Vector3.Cross(Vector3.up, dir);
            for (; next <= length; next += spacing)
            {
                float t = next;
                float along = t + ((float)rng.NextDouble() - .5f) * spacing * .35f;
                Vector3 p = a + dir * Mathf.Clamp(along, 0f, length) + side * (((float)rng.NextDouble() * 2f - 1f) * f.sideJitter);
                var obj = Spawn(pool[rng.Next(pool.Count)], gen);
                obj.transform.position = Snap(f, p) - Vector3.up * f.sink;
                obj.transform.rotation = f.randomYaw ? Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) : Quaternion.LookRotation(dir);
                float s = Mathf.Lerp(f.scaleRange.x, f.scaleRange.y, (float)rng.NextDouble());
                obj.transform.localScale = Vector3.Scale(obj.transform.localScale, Vector3.one * s);
            }
            next -= length;
        }
    }
}
