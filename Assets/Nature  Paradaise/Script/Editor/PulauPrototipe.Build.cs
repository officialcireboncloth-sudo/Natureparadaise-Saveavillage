using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Stone pictures, the square, stairs, plank bridges, sea, light and photos of the prototype island.
internal static partial class PulauPrototipe
{
    static Material Paint(string name, Texture2D picture, Color tint)
    {
        string path = $"{Home}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", picture); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", 0f); m.SetFloat("_Metallic", 0f);
        m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    sealed class Shape
    {
        public readonly List<Vector3> at = new(); public readonly List<Vector2> uv = new(); public readonly List<int> tri = new(); public readonly List<(int, int)> seam = new();
        public readonly List<Color> tone = new(); // for the granite: r = how open the spot is, g = worn edge; empty = by itself
        /// <summary>A triangle that looks away from a point inside.</summary>
        public void Face(int a, int b, int c, Vector3 inside) { if (Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), at[a] - inside) < 0f) (b, c) = (c, b); tri.Add(a); tri.Add(b); tri.Add(c); }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int k = at.Count; at.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud }); tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        /// <summary>A box without a bottom. x, y, z are half its sides.</summary>
        public void Box(Vector3 c, Vector3 x, Vector3 y, Vector3 z, float tile)
        {
            if (Vector3.Dot(Vector3.Cross(x, y), z) < 0f) x = -x; // otherwise its sides would look inwards
            void Side(Vector3 o, Vector3 r, Vector3 u) { float w = r.magnitude * 2f / tile, h = u.magnitude * 2f / tile; Quad(o - r - u, o - r + u, o + r + u, o + r - u, new(0, 0), new(0, h), new(w, h), new(w, 0)); }
            Side(c + y, x, z); Side(c - z, x, y); Side(c + z, -x, y); Side(c - x, -z, y); Side(c + x, z, y);
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            if (Vector3.Cross(b - a, c - a).y < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
            int k = at.Count; at.AddRange(new[] { a, b, c }); uv.AddRange(new[] { ua, ub, uc }); tri.AddRange(new[] { k, k + 1, k + 2 });
        }
        /// <summary>One step; down is half its depth, towards the foot of the stairs.</summary>
        public void Step(Vector3 c, Vector3 across, Vector3 up, Vector3 down, int number)
        {
            // The camera looks 30 degrees down, to the north: this much of the tread is behind the step above.
            float hidden = Mathf.Min(.75f, up.y * 1.73f / down.magnitude * Mathf.Max(0f, down.normalized.z));
            int slabs = Mathf.Max(2, Mathf.RoundToInt(across.magnitude * 2f / 1.5f)); float shift = number % 2 * .5f;
            for (int i = 0; i <= slabs; i++)
            {
                float a = Mathf.Clamp01((i - shift) / slabs) * 2f - 1f, b = Mathf.Clamp01((i + 1f - shift) / slabs) * 2f - 1f; if (b - a < .01f) continue;
                float own = .8f + .2f * Mathf.Repeat(Mathf.Sin((number * 7 + i) * 12.9898f) * 43758.5f, 1f); 
                void Side(Vector3 o, Vector3 way, float r0, float r1, float g0, float g1)
                {
                    int k = at.Count; at.AddRange(new[] { o + across * a, o + way + across * a, o + way + across * b, o + across * b }); uv.AddRange(new Vector2[4]);
                    tone.AddRange(new[] { new Color(r0 * own, g0, 0f), new Color(r1 * own, g1, 0f), new Color(r1 * own, g1, 0f), new Color(r0 * own, g0, 0f) });
                    Face(k, k + 1, k + 2, c - up * 3f - down * 3f); Face(k, k + 2, k + 3, c - up * 3f - down * 3f);
                }
                Vector3 back = c + up - down; float open = Mathf.Lerp(hidden, 1f, .4f);
                if (hidden > .01f) Side(back, down * 2f * hidden, .1f, .1f, 0f, 0f);
                Side(back + down * 2f * hidden, down * 2f * (open - hidden), .1f, .95f, 0f, .1f);
                Side(back + down * 2f * open, down * 2f * (.82f - open), .95f, 1f, .1f, .3f);
                Side(back + down * 1.64f, down * .36f, 1f, 1f, 1f, 1f);
                Side(c + down + up, up * -2f, .75f, .3f, .3f, 0f);
            }
        }
        public GameObject Put(string name, Transform parent, Material material, bool solid)
        {
            string path = $"{Home}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.SetVertices(at); mesh.SetUVs(0, uv);
            mesh.SetColors(tone.Count == at.Count ? tone : Enumerable.Range(0, at.Count).Select(i => new Color(.72f + .28f * Mathf.Repeat(Mathf.Sin(i / 20 * 12.9898f) * 43758.5f, 1f), .22f, 0f)).ToList());
            mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            if (seam.Count > 0) { Vector3[] n = mesh.normals; foreach (var (p, q) in seam) n[p] = n[q] = (n[p] + n[q]).normalized; mesh.normals = n; } mesh.RecalculateTangents(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }

    /// <summary>Light grey stone for everything one walks on: hardly any grain, so large floors stay calm.</summary>
    static Material Paving()
    {
        string path = Home + "/M_Lantai_Batu.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Granite(true)); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(Granite(true)); m.SetFloat("_MossAmount", 0f); m.SetFloat("_Bump", .06f);
        m.SetColor("_Dark", new Color(.70f, .70f, .69f)); m.SetColor("_Light", new Color(.80f, .80f, .785f)); m.SetColor("_Edge", new Color(.86f, .86f, .84f)); m.SetColor("_Lichen", new Color(.79f, .79f, .77f));
        m.SetColor("_Moss", new Color(.64f, .66f, .58f)); m.SetColor("_MossLight", new Color(.72f, .73f, .67f)); // in joints only
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    static void Steps(Transform island)
    {
        Shape s = new(), treads = new();
        for (int i = 0; i < StoneStairs; i++)
        {
            var stair = Stairs[i];
            Vector3 top = InWorld(stair.top, stairHighs[i]), foot = InWorld(stair.foot, stairLows[i]);
            float drop = top.y - foot.y;
            int count = Mathf.Max(3, Mathf.RoundToInt(drop / (foot.z > top.z ? .3f : .2f)));
            Vector3 way = (foot - top) / count, flat = new(way.x, 0f, way.z), across = Vector3.Cross(Vector3.up, flat.normalized) * (stair.width * Metre * .5f);
            for (int k = 0; k < count; k++)
            {
                float y = top.y - drop * (k + .5f) / count + .06f;
                Vector3 c = top + flat * (k + .5f); c.y = y - drop / count * .5f;
                treads.Step(c, across, Vector3.up * (drop / count * .5f), flat * .5f, k);
            }
            foreach (int side in new[] { -1, 1 }) // a low wall on both sides, with a pillar at each end
            {
                Vector3 edge = across * side * 1.06f, slope = (foot - top) * .5f;
                s.Box((top + foot) * .5f + edge + Vector3.up * .02f, across.normalized * .2f, Vector3.up * .5f, slope, 1.6f);
                s.Box((top + foot) * .5f + edge + Vector3.up * .56f, across.normalized * .27f, Vector3.up * .06f, slope, 3.2f);
                foreach (Vector3 end in new[] { top, foot })
                {
                    s.Box(end + edge + Vector3.up * .3f, across.normalized * .36f, Vector3.up * .62f, flat.normalized * .36f, 1.6f);
                    s.Box(end + edge + Vector3.up * .99f, across.normalized * .46f, Vector3.up * .09f, flat.normalized * .46f, 3.2f);
                }
            }
        }
        treads.Put("Anak_Tangga", island, Paving(), false);
        s.Put("Tangga_Batu", island, Paving(), false);
    }


    static void Water(Terrain terrain)
    {
        string path = Home + "/M_Laut_Prototipe.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { AssetDatabase.CopyAsset(Root + "/Material/World/Ocean/M_Laut_Map.mat", path); m = AssetDatabase.LoadAssetAtPath<Material>(path); }
        OceanShoreMapBaker.BakeOne(terrain, Sea, Home + "/Peta_Pantai.png", m, (x, z) =>
        {
            var p = new Vector2(x / Metre - Margin, Sheet.y - Margin - z / Metre);
            return (1f - Smooth(RiverHalf + 4f, RiverHalf + 16f, Wet(p))) * Smooth(-4f, 26f, coast[p]);
        });
        // Clear water: the garden on the bottom is to be seen.
        m.SetFloat("_ClearDepth", 7.5f); m.SetFloat("_ShoreAlpha", .2f); m.SetFloat("_CausticDepth", 2.4f); m.SetFloat("_CausticStrength", .17f); m.SetColor("_ShelfColor", new Color(.08f, .68f, .72f)); m.SetColor("_DeepColor", new Color(.1f, .4f, .56f)); m.SetFloat("_DeepAt", 8.5f); m.SetVector("_Absorption", new Vector4(.4f, .05f, .05f, 0f)); EditorUtility.SetDirty(m);
        var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
        go.name = "Water";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        int layer = LayerMask.NameToLayer("Water");
        if (layer >= 0) go.layer = layer;
        go.transform.position = new Vector3(Sheet.x * Metre * .5f, Sea, Sheet.y * Metre * .5f);
        go.transform.localScale = Vector3.one * 200f;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void Light()
    {
        var sun = new GameObject("Matahari").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, .98f, .94f); sun.intensity = 1f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .72f;
        sun.transform.rotation = Quaternion.Euler(52f, -34f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.6f, .66f, .74f); RenderSettings.ambientEquatorColor = new Color(.42f, .45f, .47f); RenderSettings.ambientGroundColor = new Color(.28f, .26f, .23f);
        RenderSettings.fog = false; RenderSettings.reflectionIntensity = .15f;
    }

    static void Photos(Scene scene, Terrain terrain, Light mapSun, StringBuilder log)
    {
        // How steep the roads are, metre by metre, and how much of the rest can be climbed.
        float Height(Vector2 p) => terrain.SampleHeight(InWorld(p, 0f)) + Origin.y - Sea;
        for (int i = 0; i < Roads.Length; i++)
        {
            List<Vector2> line = Curve(Roads[i], false);
            float steep = 0f, low = 99f, high = -99f, run = 0f; Vector2 where = default, last = line[0]; float before = Height(last);
            foreach (Vector2 p in line)
            {
                float h = Height(p); low = Mathf.Min(low, h); high = Mathf.Max(high, h);
                float d = (p - last).magnitude * Metre;
                if (d < 1.5f) continue;
                run += d;
                if (Mathf.Abs(h - before) / d > steep && Wet(p) > 40f) { steep = Mathf.Abs(h - before) / d; where = p; }
                last = p; before = h;
            }
            log.AppendLine($"jalan {i}: {run:0} m, tinggi {low:0.0} sampai {high:0.0} m, tanjakan terbesar {Mathf.Atan(steep) * Mathf.Rad2Deg:0} derajat di {where.x:0},{where.y:0}");
        }
        float mapLight = mapSun != null && mapSun.gameObject.scene != scene ? mapSun.intensity : 0f;
        if (mapLight > 0f) mapSun.intensity = 0f;
        var hidden = new List<GameObject>();
        var unseen = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.gameObject.scene != scene && !r.forceRenderingOff).ToList();
        foreach (Renderer r in unseen) r.forceRenderingOff = true;
        try
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != scene) foreach (var t in Terrain.activeTerrains) if (t.gameObject.scene != scene && t.drawHeightmap && t.drawTreesAndFoliage) { t.drawHeightmap = t.drawTreesAndFoliage = false; hidden.Add(t.gameObject); }
            Vector3 middle = InWorld(new Vector2(724, 543), 0f);
            Shoot(scene, "prototipe_atas", new Vector3(middle.x, 300f, middle.z), Quaternion.Euler(90f, 0f, 0f), 119f, 2400, 1840);
            // As the player sees it, at the widest zoom.
            foreach (var (name, x, y) in new[] { ("kandang_ayam", 1150, 590), ("asap", 584, 762), ("asap2", 592, 655), ("asap3", 664, 655), ("jalan_pasar", 1124, 440), ("jalan_pasar2", 980, 440), ("jalan_timur", 1072, 600), ("jalan_rumah", 940, 704), ("ternak", 1200, 640), ("toko_bangunan", 899, 590), ("desa_atas", 640, 690), ("desa_atas2", 820, 690), ("desa_bawah", 620, 800), ("desa_arena", 858, 880), ("desa_kebun", 860, 745), ("desa_jalan", 724, 740), ("hutan_kolam", 600, 880), ("hutan_jalan", 540, 880), ("hutan_timur", 680, 898), ("rumah_pemain", 375, 306), ("ladang_batu", 250, 310), ("ladang_tengah", 280, 480), ("ladang_utara", 375, 300), ("ladang_barat", 128, 440), ("ladang_timur", 490, 420), ("ladang_selatan", 372, 652), ("ladang_gerbang", 372, 692), ("ladang_jembatan", 476, 588), ("ladang_kolam", 505, 520), ("ladang_teratai", 160, 600), ("ladang_hutan", 74, 440), ("ladang_sungai", 72, 520), ("ladang_luar", 562, 340), ("laut1", 1120, 965), ("laut2", 1210, 960), ("laut3", 1050, 1010), ("laut4", 1290, 1050), ("ombak", 1408, 850), ("ombak2", 1372, 800), ("ombak3", 1372, 660), ("tepi", 1384, 560), ("tepi2", 1390, 480), ("payung1", 1000, 474), ("payung2", 1100, 612), ("payung3", 1140, 872), ("terjun", 572, 520), ("terjun2", 570, 494), ("terjun3", 570, 462), ("alun4", 724, 330), ("alun5", 640, 480), ("alun1", 724, 430), ("alun2", 676, 372), ("alun3", 780, 452), ("arena", 300, 262), ("arena2", 300, 226), ("arena3", 330, 290), ("c_teras", 600, 1012), ("kelapa", 1118, 850), ("kelapa2", 1300, 838), ("c_jaring", 517, 980), ("c_bulan", 66, 494), ("c_pasir", 78, 560), ("c_piknik", 214, 770), ("c_teh", 853, 540), ("c_selancar", 706, 1032), ("c_baca", 1049, 594), ("c_ayunan", 475, 370), ("c_tunggul", 321, 708), ("c_bibit", 545, 356), ("c_panen", 258, 306), ("c_lukis", 440, 232), ("c_catur", 976, 352), ("c_labu", 1021, 750), ("c_lapak", 867, 938), ("c_pandang", 398, 866), ("c_pohon", 1186, 682), ("c_burung", 1091, 484), ("c_es", 968, 540), ("lampu", (int)villageLamps[2].x, (int)villageLamps[2].y + 8), ("lampu2", (int)villageLamps[1].x, (int)villageLamps[1].y + 8), ("kincir", 204, 742), ("kemah", 306, 780), ("bermain", 962, 566), ("teduh", 1290, 712), ("jemur", 846, 1014), ("halaman", 724, 214), ("dermaga", 948, 985), ("dermaga2", 945, 1022), ("ikan", 1026, 1030), ("ikan2", 1000, 1012), ("pasir", 92, 560), ("pijak", 120, 530), ("tangga1", 555, 190), ("tangga2", 1073, 347), ("tangga3", 274, 444), ("utara", 930, 184), ("timurlaut", 1280, 236), ("barat", 116, 372), ("kolam", 610, 540), ("jembatan", 505, 606), ("hilir", 384, 745), ("pijakan", 442, 690), ("air", 588, 534), ("desa", 230, 520), ("tebing", 520, 184), ("ladang", 724, 565), ("rumah1", 173, 392), ("rumah2", 300, 410), ("rumah3", 446, 440), ("rumah4", 143, 520), ("rumah5", 283, 520), ("rumah6", 219, 645), ("perpus", 1156, 272), ("klinik", 1129, 396), ("ayam", 1290, 398), ("kopi", 1117, 596), ("kafe", 1022, 452), ("ibadah", 945, 296), ("bangunan", 905, 634), ("pancing", 1008, 946), ("lumbung", 1012, 700), ("pantai", 1150, 845), ("rumah7", 1145, 516), ("rumah8", 1302, 536), ("pasar", 690, 330), ("taman", 432, 556), ("kebun", 268, 245), ("gembala", 1215, 680), ("kapal", 975, 1040), ("ladang2", 700, 650), ("pulau", 1305, 995), ("voli", 1265, 860), ("kaca", 502, 306), ("pondok", 1100, 604), ("nelayan", 1220, 852), ("warung", 1070, 880) })
            {
                Vector2 p = new(x, y); Quaternion look = Quaternion.Euler(30f, 0f, 0f);
                Shoot(scene, "kamera_" + name, InWorld(p, High(p) + .7f) - look * Vector3.forward * 30f, look, 8f, 1600, 900);
            }
            View(scene, "prototipe_miring", new Vector2(724, 1420), 120f, new Vector2(724, 590), 0f, 45f);
            View(scene, "prototipe_barat", new Vector2(330, 700), 34f, new Vector2(270, 460), 4f, 50f);
            View(scene, "desa_udara", new Vector2(720, 1180), 80f, new Vector2(720, 770), 0f, 50f); View(scene, "ladang_atas", new Vector2(280, 860), 78f, new Vector2(280, 500), 0f, 50f); View(scene, "ladang_mata", new Vector2(300, 640), 5f, new Vector2(300, 250), 4f, 60f); View(scene, "ladang_mata_barat", new Vector2(330, 480), 5f, new Vector2(90, 470), 2f, 60f); View(scene, "ladang_mata_timur", new Vector2(330, 440), 5f, new Vector2(560, 420), 2f, 60f);
            View(scene, "prototipe_timur", new Vector2(1160, 610), 34f, new Vector2(1170, 330), 5f, 50f);
            View(scene, "prototipe_alun", new Vector2(724, 760), 42f, new Vector2(724, 420), 4f, 45f);
            View(scene, "prototipe_jalan", new Vector2(236, 660), 13f, new Vector2(216, 560), 5f, 50f);
            View(scene, "prototipe_sungai", new Vector2(560, 740), 24f, new Vector2(490, 620), 1f, 50f);
            for (int i = 0; i < Mathf.Min(3, flights.Count); i++) { Vector2 m = flights[i * flights.Count / 3].line[flights[i * flights.Count / 3].line.Count / 2]; View(scene, "prototipe_tangga" + i, m + new Vector2(20f, 75f), High(m) + 11f, m, High(m), 45f); }
        }
        finally
        {
            foreach (var go in hidden) { var t = go.GetComponent<Terrain>(); t.drawHeightmap = t.drawTreesAndFoliage = true; }
            foreach (Renderer r in unseen) if (r != null) r.forceRenderingOff = false;
            if (mapLight > 0f) mapSun.intensity = mapLight;
        }
    }

    static void View(Scene scene, string name, Vector2 from, float high, Vector2 to, float aim, float angle)
    {
        Vector3 eye = InWorld(from, high);
        Shoot(scene, name, eye, Quaternion.LookRotation(InWorld(to, aim) - eye), -angle, 1600, 900);
    }

    /// <summary>size above zero: metres from the middle to the top edge, seen without perspective; below: field of view.</summary>
    static void Shoot(Scene scene, string name, Vector3 eye, Quaternion look, float size, int w, int h)
    {
        var go = new GameObject("Foto") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        camera.scene = scene;
        go.transform.SetPositionAndRotation(eye, look);
        camera.orthographic = size > 0f;
        if (size > 0f) camera.orthographicSize = size; else camera.fieldOfView = -size;
        camera.aspect = w / (float)h; camera.nearClipPlane = .5f; camera.farClipPlane = 900f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.62f, .8f, .9f);
        var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        camera.targetTexture = target;
        camera.Render(); camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(w, h, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, w, h), 0, 0); image.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
        camera.targetTexture = null;
        Object.DestroyImmediate(image); Object.DestroyImmediate(go); target.Release(); Object.DestroyImmediate(target);
    }
}
