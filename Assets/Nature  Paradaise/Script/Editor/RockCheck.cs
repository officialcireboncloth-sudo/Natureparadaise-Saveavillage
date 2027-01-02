using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// "request-cekbatu" in Temp/WaterPreview: lists every rock WorldGatherable in the open scenes and what would stay
/// visible after it breaks: renderers it does not own (sibling/parent meshes, duplicate decoration rocks) that
/// overlap it. Writes Temp/WaterPreview/cekbatu.txt. Read-only, works in edit and play mode.
/// </summary>
[InitializeOnLoad]
static class RockCheck
{
    static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static RockCheck() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekbatu");
        if (!File.Exists(request)) return;
        File.Delete(request);
        var report = new StringBuilder();
        FieldInfo kindField = typeof(WorldGatherable).GetField("kind", BindingFlags.Instance | BindingFlags.NonPublic);
        FieldInfo rootField = typeof(WorldGatherable).GetField("visualRoot", BindingFlags.Instance | BindingFlags.NonPublic);
        var all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int rocks = 0, leftovers = 0, empty = 0;
        foreach (var g in Object.FindObjectsByType<WorldGatherable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (kindField == null || kindField.GetValue(g).ToString() != "Rock") continue;
            rocks++;
            Transform visual = rootField?.GetValue(g) as Transform;
            if (visual == null) visual = g.transform;
            var own = visual.GetComponentsInChildren<Renderer>(true);
            Bounds area = new(g.transform.position, Vector3.one * 0.6f);
            foreach (var r in own) area.Encapsulate(r.bounds);
            if (g.TryGetComponent(out Collider c)) area.Encapsulate(c.bounds);
            var hits = new StringBuilder();
            foreach (var r in all)
            {
                if (!r.enabled || r.transform.IsChildOf(visual) || r is ParticleSystemRenderer) continue;
                if (r.bounds.size.magnitude > area.size.magnitude * 4f) continue; // terrain, water, big props
                Bounds b = r.bounds;
                if (!b.Intersects(area)) continue;
                Vector3 overlap = Vector3.Min(b.max, area.max) - Vector3.Max(b.min, area.min);
                float share = overlap.x * overlap.z / Mathf.Max(0.01f, area.size.x * area.size.z);
                if (share < 0.35f) continue;
                hits.Append($" | {NameOf(r.transform)} ({share:P0})");
            }
            if (own.Length == 0) empty++;
            if (hits.Length > 0 || own.Length == 0)
            {
                leftovers++;
                report.AppendLine($"{NameOf(g.transform)} @ {g.transform.position:F1} renderer sendiri {own.Length}{hits}");
            }
        }
        report.Insert(0, $"batu {rocks}, tanpa renderer sendiri {empty}, ada mesh lain menumpuk {leftovers}\n");

        // Around the player (play mode): the nearest rocks, their state, and rock-looking meshes that are not breakable.
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            Vector3 p = player.transform.position;
            report.AppendLine($"\npemain @ {p:F1}");
            FieldInfo depletedField = typeof(WorldGatherable).GetField("depleted", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo durabilityField = typeof(WorldGatherable).GetField("currentDurability", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var g in Object.FindObjectsByType<WorldGatherable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(g.transform.position, p);
                if (d > 6f) continue;
                int shown = 0, total = 0;
                foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { total++; if (r.enabled && r.gameObject.activeInHierarchy) shown++; }
                report.AppendLine($"  gatherable {NameOf(g.transform)} jarak {d:0.0} kind {kindField?.GetValue(g)} habis {depletedField?.GetValue(g)} durabilitas {durabilityField?.GetValue(g)} renderer tampil {shown}/{total}");
            }
            foreach (var r in all)
            {
                if (!r.enabled || r.GetComponentInParent<WorldGatherable>() != null) continue;
                float d = Vector3.Distance(r.bounds.center, p);
                if (d > 4f || r.bounds.size.magnitude > 8f) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("rock") || n.Contains("stone") || n.Contains("batu") || n.Contains("boulder"))
                    report.AppendLine($"  mesh batu bukan-gatherable {NameOf(r.transform)} jarak {d:0.0}");
            }
        }
        File.WriteAllText(Path.Combine(Folder, "cekbatu.txt"), report.ToString());
    }

    static string NameOf(Transform t) => t.parent == null ? t.name : NameOf(t.parent) + "/" + t.name;
}
