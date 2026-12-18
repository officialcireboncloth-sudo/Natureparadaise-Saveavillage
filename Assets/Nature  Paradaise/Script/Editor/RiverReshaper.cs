using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-perbaikisungai" in Temp/WaterPreview (optional content: widening factor, default 1.7):
// makes every river (Stylized River shader, UV1 = metres across / downstream) look like a real river:
//  * the channel is widened around its own centre line, with a gentle natural variation in width;
//  * the thin pointed upstream tip is opened up so the river starts in a proper pool (the waterfall goes there);
//  * swamps and river mouths that are already wide are left as they are;
//  * the terrain under the new channel is dug into a rounded bed with sloping banks (only ever lowered, never
//    raised), skipping ground under buildings, paths and other things standing on the ground;
//  * terrain trees and grass that would now stand in the water are removed.
// Before changing anything the mesh and terrain assets are copied to <project>/Backups_Sungai/<time>/ (outside
// Assets, so Unity ignores them); copy them back to undo. The scene file itself is not changed or saved.
// Report: perbaikisungai.txt.
[InitializeOnLoad]
internal static class RiverReshaper
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static RiverReshaper() => EditorApplication.update += Update;

    static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string request = Path.Combine(Folder, "request-perbaikisungai");
        if (!File.Exists(request)) return;
        string content = File.ReadAllText(request).Trim();
        File.Delete(request);
        if (content.StartsWith("pulihkan"))
        {
            // "pulihkan <folder>": put the backed up assets back.
            string from = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backups_Sungai", content.Substring(8).Trim()));
            var log = new StringBuilder();
            foreach (string line in File.ReadAllLines(Path.Combine(from, "asal.txt")))
            {
                int arrow = line.IndexOf(" <- ");
                if (arrow < 0) continue;
                string saved = line.Substring(0, arrow), assetPath = line.Substring(arrow + 4);
                File.Copy(saved, Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)), true);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                log.AppendLine($"dipulihkan {assetPath}");
            }
            foreach (Terrain terrain in Terrain.activeTerrains) if (terrain != null) terrain.Flush();
            log.AppendLine("SELESAI");
            File.WriteAllText(Path.Combine(Folder, "perbaikisungai.txt"), log.ToString());
            return;
        }
        float factor = float.TryParse(content, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : 1.7f;
        var report = new StringBuilder();
        try { Run(Mathf.Clamp(factor, 1f, 3f), report); }
        catch (System.Exception e) { report.AppendLine(e.ToString()); }
        File.WriteAllText(Path.Combine(Folder, "perbaikisungai.txt"), report.ToString());
    }

    sealed class Bin
    {
        public Vector3 centre, across;   // centre line point and world offset per metre of u
        public float uMin, uMax, scale = 1f, surface;
        public bool valid;
        public Vector3 mean;
        public float uMean, rawScale = 1f;
        public int step, fromStart;
        public List<int> verts;
        public Bin prev, next;
    }

    static void Run(float factor, StringBuilder report)
    {
        string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backup = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backups_Sungai", stamp));
        Directory.CreateDirectory(backup);
        report.AppendLine($"faktor {factor:0.00}, cadangan di {backup}");

        var rivers = new List<(MeshRenderer renderer, Mesh mesh, int sub)>();
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh)) ||
                AssetDatabase.GetAssetPath(mesh).StartsWith("Library")) continue;
            var materials = renderer.sharedMaterials;
            for (int s = 0; s < materials.Length && s < mesh.subMeshCount; s++)
                if (materials[s] != null && materials[s].shader != null && materials[s].shader.name.Contains("River"))
                    rivers.Add((renderer, mesh, s));
        }
        var terrains = Terrain.activeTerrains.Where(t => t != null && t.terrainData != null).ToList();

        // Back up first: every river mesh and every terrain the rivers cross.
        var touchedTerrains = new HashSet<Terrain>();
        foreach (var (renderer, mesh, _) in rivers)
        {
            Bounds b = renderer.bounds;
            b.Expand(new Vector3(40f, 0f, 40f));
            foreach (Terrain terrain in terrains)
            {
                Vector3 o = terrain.transform.position, size = terrain.terrainData.size;
                if (b.max.x < o.x || b.min.x > o.x + size.x || b.max.z < o.z || b.min.z > o.z + size.z) continue;
                touchedTerrains.Add(terrain);
            }
            Copy(AssetDatabase.GetAssetPath(mesh), backup);
        }
        foreach (Terrain terrain in touchedTerrains)
        {
            AssetDatabase.SaveAssetIfDirty(terrain.terrainData);
            Copy(AssetDatabase.GetAssetPath(terrain.terrainData), backup);
        }
        Physics.SyncTransforms();

        var allBins = new List<Bin>();
        foreach (var (renderer, mesh, sub) in rivers)
        {
            var bins = Widen(renderer, mesh, sub, factor, report);
            allBins.AddRange(bins.Where(b => b.valid));
        }
        foreach (Terrain terrain in touchedTerrains) Carve(terrain, allBins, report);
        AssetDatabase.SaveAssets();
        report.AppendLine("SELESAI");
    }

    static void Copy(string assetPath, string backup)
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        string target = Path.Combine(backup, assetPath.Replace('/', '_').Replace(' ', '_'));
        if (File.Exists(source)) File.Copy(source, target, true);
        if (File.Exists(source + ".meta")) File.Copy(source + ".meta", target + ".meta", true);
        File.AppendAllText(Path.Combine(backup, "asal.txt"), $"{target} <- {assetPath}\n");
    }

    // ---- Channel ----

    static List<Bin> Widen(MeshRenderer renderer, Mesh mesh, int sub, float factor, StringBuilder report)
    {
        var uv1 = new List<Vector2>();
        mesh.GetUVs(1, uv1);
        Vector3[] local = mesh.vertices;
        if (uv1.Count != local.Length) { report.AppendLine($"{renderer.name}: tanpa UV1, dilewati"); return new List<Bin>(); }
        // Only vertices of the river part; ones shared with another part (a swamp, a lake) stay where they are.
        var riverVerts = new HashSet<int>(mesh.GetTriangles(sub));
        for (int s = 0; s < mesh.subMeshCount; s++)
            if (s != sub) foreach (int i in mesh.GetTriangles(s)) riverVerts.Remove(i);
        Matrix4x4 toWorld = renderer.transform.localToWorldMatrix, toLocal = renderer.transform.worldToLocalMatrix;
        Vector3[] world = local.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
        float minV = riverVerts.Min(i => uv1[i].y), maxV = riverVerts.Max(i => uv1[i].y);
        int count = Mathf.CeilToInt(maxV - minV) + 1;
        var members = new List<int>[count];
        for (int b = 0; b < count; b++) members[b] = new List<int>();
        foreach (int i in riverVerts) members[Mathf.Clamp(Mathf.FloorToInt(uv1[i].y - minV), 0, count - 1)].Add(i);

        // A mesh can hold several strands with the same downstream metres (a branch, a stream out of a lake), so
        // every metre is split into separate pieces by place before the centre line of each piece is fitted.
        var slices = new List<Bin>[count];
        var sliceOf = new Dictionary<int, Bin>();
        for (int b = 0; b < count; b++)
        {
            slices[b] = new List<Bin>();
            foreach (List<int> piece in Pieces(members[b], world, 6f))
            {
                var bin = new Bin { verts = piece, step = b };
                Fit(bin, piece, uv1, world);
                slices[b].Add(bin);
                foreach (int i in piece) sliceOf[i] = bin;
            }
        }
        // Link each piece to the nearest piece one metre further down and up.
        for (int b = 0; b + 1 < count; b++)
            foreach (Bin bin in slices[b])
            {
                Bin next = slices[b + 1].OrderBy(o => Flat(o.mean - bin.mean)).FirstOrDefault();
                if (next == null || Flat(next.mean - bin.mean) > 12f * 12f) continue;
                bin.next = next;
                if (next.prev == null || Flat(next.prev.mean - next.mean) > Flat(bin.mean - next.mean)) next.prev = bin;
            }
        var all = slices.SelectMany(s => s).ToList();
        foreach (Bin bin in all.OrderBy(o => o.step)) bin.fromStart = bin.prev != null ? bin.prev.fromStart + 1 : 0;
        // Pieces whose fit failed borrow the nearest good one along their own strand.
        foreach (Bin bin in all)
        {
            if (bin.valid) continue;
            Bin good = Along(bin, 6).FirstOrDefault(o => o.valid);
            if (good == null) continue;
            bin.across = good.across;
            bin.centre = bin.mean - bin.uMean * bin.across;
            bin.valid = true;
        }
        var fitted = all.Where(o => o.valid).ToList();
        if (fitted.Count < 5) { report.AppendLine($"{renderer.name}: garis tengah tidak terbaca"); return new List<Bin>(); }
        // Smooth the centre line along each strand.
        var smooth = fitted.ToDictionary(o => o, o =>
        {
            var near = Along(o, 2).Where(n => n.valid).Append(o).ToList();
            return (centre: near.Aggregate(Vector3.zero, (s, n) => s + n.centre) / near.Count, across: near.Aggregate(Vector3.zero, (s, n) => s + n.across) / near.Count);
        });
        foreach (var pair in smooth) { pair.Key.centre = pair.Value.centre; pair.Key.across = pair.Value.across; }

        // How much wider each piece gets.
        var widths = fitted.Select(o => o.uMax - o.uMin).OrderBy(w => w).ToList();
        float typical = widths[widths.Count / 2];
        float seed = Mathf.Abs(renderer.name.GetHashCode() % 1000);
        foreach (Bin bin in fitted)
        {
            float width = Mathf.Max(.3f, bin.uMax - bin.uMin);
            float s = factor * (1f + .16f * (Mathf.PerlinNoise(bin.step / 38f, seed + bin.mean.x * .01f) * 2f - 1f));
            if (width > typical * 2.5f) s = 1f;                                           // swamp / mouth: as it is
            if (bin.fromStart < 14) s = Mathf.Max(s, typical * factor * .8f / width);    // open the thin source tip
            bin.rawScale = Mathf.Clamp(s, 1f, 8f);
        }
        foreach (Bin bin in fitted)
        {
            var near = Along(bin, 4).Where(n => n.valid).Append(bin).ToList();
            bin.scale = near.Average(n => n.rawScale);
        }

        // Move the vertices across, keep their height; UV1.x keeps measuring real metres.
        int moved = 0;
        foreach (int i in riverVerts)
        {
            Bin a = sliceOf[i];
            if (!a.valid) continue;
            Bin c = a.next != null && a.next.valid ? a.next : a;
            float t = Mathf.Clamp01(uv1[i].y - minV - a.step);
            float scale = Mathf.Lerp(a.scale, c.scale, t);
            Vector3 centre = Vector3.Lerp(a.centre, c.centre, t);
            Vector3 across = Vector3.Lerp(a.across, c.across, t);
            float u = uv1[i].x;
            // Whatever does not fit the straight cross line is kept, so curves and odd corners stay as they were.
            Vector3 rest = world[i] - (centre + u * across);
            rest.y = 0f;
            Vector3 p = centre + u * scale * across + rest;
            p.y = world[i].y;
            local[i] = toLocal.MultiplyPoint3x4(p);
            uv1[i] = new Vector2(u * scale, uv1[i].y);
            moved++;
        }
        float after = fitted.Select(o => (o.uMax - o.uMin) * o.scale).OrderBy(w => w).ElementAt(fitted.Count / 2);
        Undo.RecordObject(mesh, "Perbaiki sungai");
        mesh.vertices = local;
        mesh.SetUVs(1, uv1);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        foreach (var collider in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (collider.sharedMesh == mesh) { collider.sharedMesh = null; collider.sharedMesh = mesh; }
        var heads = fitted.Where(o => o.prev == null && o.uMax - o.uMin < typical * 2.5f).ToList();
        report.AppendLine($"{renderer.name}: panjang {maxV - minV:0} m, {moved} titik, lebar tipikal {typical:0.0} m -> {after:0.0} m, " +
                          $"{heads.Count} awal alur: " + string.Join(", ", heads.Select(h => $"{h.centre.x:0},{h.centre.z:0} ({(h.uMax - h.uMin) * h.scale:0.0} m)")));
        return fitted;
    }

    static float Flat(Vector3 v) => v.x * v.x + v.z * v.z;

    /// <summary>Pieces up and down the same strand, nearest first.</summary>
    static IEnumerable<Bin> Along(Bin bin, int reach)
    {
        Bin up = bin.prev, down = bin.next;
        for (int k = 0; k < reach; k++)
        {
            if (up != null) { yield return up; up = up.prev; }
            if (down != null) { yield return down; down = down.next; }
        }
    }

    /// <summary>Groups vertices that lie within <paramref name="gap"/> metres of each other.</summary>
    static IEnumerable<List<int>> Pieces(List<int> verts, Vector3[] world, float gap)
    {
        var left = new List<int>(verts);
        while (left.Count > 0)
        {
            var piece = new List<int> { left[^1] };
            left.RemoveAt(left.Count - 1);
            for (int k = 0; k < piece.Count; k++)
                for (int j = left.Count - 1; j >= 0; j--)
                    if (Flat(world[left[j]] - world[piece[k]]) < gap * gap) { piece.Add(left[j]); left.RemoveAt(j); }
            yield return piece;
        }
    }

    /// <summary>Least squares: position = centre + u * across.</summary>
    static void Fit(Bin bin, List<int> piece, List<Vector2> uv1, Vector3[] world)
    {
        bin.mean = Vector3.zero;
        foreach (int i in piece) bin.mean += world[i];
        bin.mean /= piece.Count;
        bin.uMean = piece.Average(i => uv1[i].x);
        bin.uMin = piece.Min(i => uv1[i].x);
        bin.uMax = piece.Max(i => uv1[i].x);
        bin.surface = bin.mean.y;
        bin.centre = bin.mean;
        if (piece.Count < 2) return;
        float suu = 0f;
        Vector3 sup = Vector3.zero;
        foreach (int i in piece) { float du = uv1[i].x - bin.uMean; suu += du * du; sup += du * (world[i] - bin.mean); }
        if (suu < .01f) return;
        bin.across = sup / suu;
        bin.across.y = 0f;
        bin.centre = bin.mean - bin.uMean * bin.across;
        bin.valid = bin.across.sqrMagnitude > .25f && bin.across.sqrMagnitude < 4f;
    }

    // ---- Terrain bed and banks ----

    static void Carve(Terrain terrain, List<Bin> bins, StringBuilder report)
    {
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.transform.position, size = data.size;
        int res = data.heightmapResolution;
        float cellX = size.x / (res - 1), cellZ = size.z / (res - 1);
        // Each heightmap sample belongs to the nearest centre line point; visit only samples near the river.
        float[,] heights = data.GetHeights(0, 0, res, res);
        var nearest = new int[res, res];
        var nearestDist = new float[res, res];
        for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) { nearest[z, x] = -1; nearestDist[z, x] = float.MaxValue; }
        var touched = new List<int>();
        for (int i = 0; i < bins.Count; i++)
        {
            Bin bin = bins[i];
            float reach = Mathf.Max(-bin.uMin, bin.uMax) * bin.scale * bin.across.magnitude;
            reach += 2.5f + reach * .35f + 1f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((bin.centre.x - reach - origin.x) / cellX));
            int x1 = Mathf.Min(res - 1, Mathf.CeilToInt((bin.centre.x + reach - origin.x) / cellX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((bin.centre.z - reach - origin.z) / cellZ));
            int z1 = Mathf.Min(res - 1, Mathf.CeilToInt((bin.centre.z + reach - origin.z) / cellZ));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float wx = origin.x + x * cellX - bin.centre.x, wz = origin.z + z * cellZ - bin.centre.z;
                    float d = wx * wx + wz * wz;
                    if (d > reach * reach || d >= nearestDist[z, x]) continue;
                    if (nearest[z, x] < 0) touched.Add(z * res + x);
                    nearestDist[z, x] = d;
                    nearest[z, x] = i;
                }
        }
        int lowered = 0, kept = 0;
        var waterMask = new bool[res, res];
        foreach (int cell in touched)
        {
            int z = cell / res, x = cell % res;
            {
                float wx = origin.x + x * cellX, wz = origin.z + z * cellZ;
                Bin bin = bins[nearest[z, x]];
                Vector3 toPoint = new(wx - bin.centre.x, 0f, wz - bin.centre.z);
                Vector3 across = bin.across;
                float acrossLen = across.magnitude;
                float side = Vector3.Dot(toPoint, across / acrossLen);
                float half = (side >= 0f ? bin.uMax : -bin.uMin) * bin.scale * acrossLen;
                half = Mathf.Max(half, .6f);
                // Past the very ends of the channel the distance is measured as a round end, not a strip.
                float along = Mathf.Max(0f, (toPoint - side * (across / acrossLen)).magnitude - .7f);
                float d0 = Mathf.Sqrt(side * side + along * along);
                float bank = 2.5f + half * .35f;
                if (d0 > half + bank) continue;
                float ground = origin.y + heights[z, x] * size.y;
                float surface = bin.surface;
                if (ground > surface + 6f) continue;   // high cliff walls above the river: leave the shape alone
                float target;
                if (d0 < half)
                {
                    float depth = Mathf.Clamp(.35f + .12f * half * 2f, .6f, 1.25f);
                    target = surface - depth * Mathf.Pow(Mathf.Max(0f, 1f - (d0 / half) * (d0 / half)), .7f) - .08f;
                    waterMask[z, x] = true;
                }
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, (d0 - half) / bank);
                    target = Mathf.Lerp(surface + .04f, ground, t);
                }
                if (target >= ground - .01f) continue;
                if (Protected(wx, wz, ground)) { kept++; continue; }
                heights[z, x] = Mathf.Clamp01((target - origin.y) / size.y);
                lowered++;
            }
        }
        Undo.RegisterCompleteObjectUndo(data, "Perbaiki sungai");
        data.SetHeights(0, 0, heights);

        // Trees and grass now standing in the water.
        var trees = data.treeInstances;
        var keep = new List<TreeInstance>(trees.Length);
        int removedTrees = 0;
        foreach (TreeInstance tree in trees)
        {
            int hx = Mathf.Clamp(Mathf.RoundToInt(tree.position.x * (res - 1)), 0, res - 1);
            int hz = Mathf.Clamp(Mathf.RoundToInt(tree.position.z * (res - 1)), 0, res - 1);
            if (waterMask[hz, hx]) { removedTrees++; continue; }
            keep.Add(tree);
        }
        if (removedTrees > 0) data.treeInstances = keep.ToArray();
        int detailRes = data.detailResolution, clearedDetail = 0;
        if (detailRes > 0 && data.detailPrototypes.Length > 0)
        {
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                int[,] detail = data.GetDetailLayer(0, 0, detailRes, detailRes, layer);
                bool changed = false;
                for (int z = 0; z < detailRes; z++)
                    for (int x = 0; x < detailRes; x++)
                    {
                        if (detail[z, x] == 0) continue;
                        int hx = Mathf.Clamp(Mathf.RoundToInt(x / (float)(detailRes - 1) * (res - 1)), 0, res - 1);
                        int hz = Mathf.Clamp(Mathf.RoundToInt(z / (float)(detailRes - 1) * (res - 1)), 0, res - 1);
                        if (!waterMask[hz, hx]) continue;
                        detail[z, x] = 0; changed = true; clearedDetail++;
                    }
                if (changed) data.SetDetailLayer(0, 0, layer, detail);
            }
        }
        EditorUtility.SetDirty(data);
        terrain.Flush();
        report.AppendLine($"{terrain.name}: {lowered} titik digali, {kept} dilindungi (bangunan/jalan), {removedTrees} pohon dan {clearedDetail} rumput di air dibuang");
    }

    // Something built stands on this ground (house, path, fence, dock end): do not dig under it.
    static bool Protected(float x, float z, float ground)
    {
        var hits = Physics.RaycastAll(new Vector3(x, ground + 12f, z), Vector3.down, 14f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider is TerrainCollider) continue;
            if (hit.point.y < ground + 2.5f && hit.point.y > ground - 1.5f) return true;
        }
        return false;
    }

    static long Key(int x, int z) => ((long)x << 32) | (uint)z;
}
