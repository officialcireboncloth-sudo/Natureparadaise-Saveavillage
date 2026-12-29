using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "request-cekladang" in Temp/WaterPreview: read-only survey of the farm area in the open scene.
/// Writes cekladang.txt (objects, bounds, field grids, terrain heights) and ladang_atas.png (top-down view).
/// </summary>
[InitializeOnLoad]
static class FarmAreaProbe
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static FarmAreaProbe() => EditorApplication.update += Poll;

    static void Poll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string request = Path.Combine(Folder, "request-cekladang");
        if (!File.Exists(request)) return;
        File.Delete(request);
        var log = new StringBuilder();
        try { Survey(log); }
        catch (System.Exception e) { log.AppendLine("ERROR " + e); }
        log.AppendLine("DONE");
        File.WriteAllText(Path.Combine(Folder, "cekladang.txt"), log.ToString());
    }

    static bool TryBounds(GameObject go, out Bounds b)
    {
        b = default; bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    static string V(Vector3 v) => $"({v.x:0.0},{v.y:0.0},{v.z:0.0})";

    static void Survey(StringBuilder log)
    {
        var scene = SceneManager.GetActiveScene();
        log.AppendLine($"Scene: {scene.name} dirty={scene.isDirty}");
        GameObject farming = null;
        var roots = scene.GetRootGameObjects();
        foreach (var r in roots)
        {
            TryBounds(r, out Bounds rb);
            log.AppendLine($"ROOT {r.name} active={r.activeSelf} pos={V(r.transform.position)} bounds={V(rb.center)} size={V(rb.size)}");
            if (r.name == "Farming") farming = r;
        }
        Bounds focus = default; bool hasFocus = false;
        void Grow(Bounds b) { if (!hasFocus) { focus = b; hasFocus = true; } else focus.Encapsulate(b); }

        foreach (var fl in Object.FindObjectsByType<FenceLayout>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var sb = new StringBuilder($"LAYOUT {Full(fl.transform)} closed={fl.closed} mode={fl.mode} preset={fl.preset} points:");
            for (int i = 0; i < fl.points.Count; i++) sb.Append(" " + V(fl.WorldPoint(i)));
            log.AppendLine(sb.ToString());
        }
        foreach (var field in Object.FindObjectsByType<FieldArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var t = field.transform;
            log.AppendLine($"FIELD {Full(t)} id={field.FieldId} active={field.gameObject.activeInHierarchy} pos={V(t.position)} rotY={t.eulerAngles.y:0.0} cols={field.Columns} rows={field.Rows} cell={field.CellSize:0.00}");
            Vector3 a = field.GridToWorld(0, 0), b = field.GridToWorld(field.Columns - 1, field.Rows - 1);
            log.AppendLine($"   grid corners {V(a)} .. {V(b)}");
            if (field.gameObject.activeInHierarchy) { Grow(new Bounds(a, Vector3.one)); Grow(new Bounds(b, Vector3.one)); }
        }
        if (farming != null)
            foreach (Transform c in farming.GetComponentsInChildren<Transform>(true))
                if (c.parent == farming.transform || c.parent != null && c.parent.parent == farming.transform)
                {
                    bool has = TryBounds(c.gameObject, out Bounds cb);
                    log.AppendLine($"FARM {Full(c)} active={c.gameObject.activeInHierarchy} pos={V(c.position)}" + (has ? $" bounds={V(cb.center)} size={V(cb.size)}" : ""));
                }
        foreach (var name in new[] { "PlayerHomeSpawn", "HouseExterior_Lv1_Approved", "HouseEntranceDoor_Editable", "BarnPortals_Editable", "Animals", "Pembuat Pupuk", "WaterWell_Editable" })
        {
            var go = GameObject.Find(name);
            if (go == null) { log.AppendLine($"FIND {name}: none (or inactive)"); continue; }
            bool has = TryBounds(go, out Bounds gb);
            log.AppendLine($"FIND {Full(go.transform)} pos={V(go.transform.position)}" + (has ? $" bounds={V(gb.center)} size={V(gb.size)}" : ""));
            if (has && name.StartsWith("House")) Grow(gb);
        }
        Terrain terrain = null;
        foreach (var tr in Terrain.activeTerrains) { var p = tr.transform.position; var s = tr.terrainData.size; if (focus.center.x >= p.x && focus.center.x <= p.x + s.x && focus.center.z >= p.z && focus.center.z <= p.z + s.z) terrain = tr; }
        foreach (var tr in Terrain.activeTerrains)
            log.AppendLine($"TERRAIN {tr.name} pos={V(tr.transform.position)} size={V(tr.terrainData.size)}");
        if (!hasFocus) { log.AppendLine("No focus area found."); return; }
        {
            var probe = focus; probe.Expand(new Vector3(40f, 40f, 40f));
            var seen = new HashSet<Transform>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                string n = r.name.ToLowerInvariant();
                if (!(n.Contains("fence") || n.Contains("pagar")) || !probe.Contains(r.bounds.center)) continue;
                Transform owner = r.transform; while (owner.parent != null && (owner.parent.name.ToLowerInvariant().Contains("fence") || owner.parent.name.ToLowerInvariant().Contains("pagar"))) owner = owner.parent;
                if (!seen.Add(owner)) continue;
                TryBounds(owner.gameObject, out Bounds fb);
                log.AppendLine($"FENCE {Full(owner)} pos={V(owner.position)} rotY={owner.eulerAngles.y:0.0} bounds={V(fb.center)} size={V(fb.size)}");
            }
        }
        focus.Expand(new Vector3(40f, 0f, 40f));
        log.AppendLine($"FOCUS {V(focus.center)} size={V(focus.size)}");
        if (terrain != null)
        {
            log.AppendLine("HEIGHTS (5 m grid, rows = z from min to max):");
            for (float z = focus.min.z; z <= focus.max.z; z += 5f)
            {
                var row = new StringBuilder($"z={z:0}: ");
                for (float x = focus.min.x; x <= focus.max.x; x += 5f)
                    row.Append($"{terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y:0.0} ");
                log.AppendLine(row.ToString());
            }
        }
        Shoot(focus, "ladang_atas", 90f);
        Shoot(focus, "ladang_miring", 50f);
    }

    static void Shoot(Bounds focus, string name, float pitch)
    {
        var go = new GameObject("Probe Camera") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.enabled = false; cam.fieldOfView = 40f; cam.farClipPlane = 2000f;
            float extent = Mathf.Max(focus.size.x, focus.size.z) * .5f;
            float distance = extent / Mathf.Tan(20f * Mathf.Deg2Rad) * 1.05f;
            Quaternion rot = Quaternion.Euler(pitch, pitch >= 89f ? 0f : 200f, 0f);
            go.transform.rotation = rot;
            go.transform.position = focus.center - rot * Vector3.forward * distance;
            var rt = new RenderTexture(1600, 1000, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
        }
        finally { Object.DestroyImmediate(go); }
    }

    static string Full(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }
}
