using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

// What makes the island lived in: yards round the houses, the market, the harbour, the beach and its islet, pastures, animals and people.
internal static partial class PulauPrototipe
{
    const string Exterior = Farmpack + "Props/Exterior Props/TFP_", Structures = Farmpack + "Buildings/Farm Structures/TFP_", Fruit = Root + "/Prefabs/Trees/";
    static Transform life; static System.Random luck;
    static float L() => (float)luck.NextDouble();

    /// <summary>Is there room here, off the roads, the beds, the stairs and the buildings?</summary>
    static bool Spot(Vector2 p, float room) => !Walkway(p, room) && fences.All(f => (f - p).sqrMagnitude > (room + 3f) * (room + 3f)) && Beds.All(b => Outside(p, b) > room + 1f) && built.All(b => Outside(p, b) > room) && Stairs.All(s => Away(p, s.top, s.foot) > s.width * .5f + room + 3f) && flights.All(f => f.Nearest(p, out float at) > 14f + room || at < f.from - 4f || at > f.to + 4f) && Wall(p, out _) < .2f && RidgeAway(p) > room && Wet(p) > RiverHalf + room + 2f && coast[p] > 8f;

    static GameObject Thing(string path, Vector2 p, float turn, float size = 1f, bool solid = false, float lift = -.02f) => ThingAt(path, InWorld(p, High(p) + lift), turn, size, solid);
    static GameObject ThingAt(string path, Vector3 at, float turn, float size = 1f, bool solid = false)
    {
        var go = Stand(life, At(path), at, turn, Vector3.one * size, solid); Bare(go);
        if (solid && go.GetComponentsInChildren<Collider>().Length == 0) { Bounds b = Box(go); var box = go.AddComponent<BoxCollider>(); box.center = go.transform.InverseTransformPoint(b.center); Vector3 s = go.transform.InverseTransformVector(b.size); box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); }
        return go;
    }
    static readonly Dictionary<Vector2Int, List<(GameObject, Vector3, float, float)>> flowers = new();
    static void Flower(string name, Vector2 p, float size = 1f, float lift = -.03f) { var cell = new Vector2Int((int)(p.x / 110f), (int)(p.y / 110f)); if (!flowers.TryGetValue(cell, out var l)) flowers[cell] = l = new(); l.Add((Meadowy(name), InWorld(p, High(p) + lift), L() * 360f, size * (.85f + .3f * L()))); }

    static void Life(Transform island, StringBuilder log)
    {
        life = new GameObject("Kehidupan").transform; life.SetParent(island, false); luck = new System.Random(2027); flowers.Clear(); crowns.Clear(); pinks.Clear(); beads.Clear(); stands.Clear();
        Yards(); OwnAt("Papan_Pengumuman", InWorld(Round2(287f, 111f), SquareFloor), 0f, 1.05f, true); Harbour2(); Beach(); Farmland(); Parkland(); Waterside(); Slopes(); Landings(); Folk(log); foreach (var (cell, l) in flowers) Bunch(life, $"Bunga_{cell.x}_{cell.y}", l, false);
        foreach (var r in life.GetComponentsInChildren<MeshRenderer>()) if (r.bounds.size.magnitude < 1.1f) r.shadowCastingMode = ShadowCastingMode.Off; // small things cast no shadow: lighter on phones
        int objects = life.GetComponentsInChildren<Renderer>().Length; log.AppendLine($"kehidupan {objects} gambar");
    }

    // ---- Round the houses ----

    static readonly Vector2[] Homes = P(592,668, 664,668, 784,668, 852,668, 584,776, 660,776, 946,668, 1018,668);

    static void Yards()
    {
        string[] pots = { "07A", "08A", "07B", "08B", "09A" }; string[] blooms = { "Bunga Pink", "Daisy", "Bunga Ungu", "Bunga Kuning", "Bunga Oranye", "Bunga Biru" };
        Mesh washing = Washing("Jemuran");
        string Pot(int i) => Farmpack + AssetDatabase.FindAssets("TFP_Flower_Pot_" + pots[i % pots.Length] + " t:prefab").Select(AssetDatabase.GUIDToAssetPath).First().Substring(Farmpack.Length);
        void Fronted(Vector2 door, float half, int seed) // flowers against the wall and pots at the door
        {
            foreach (int s in new[] { -1, 1 })
            {
                for (float x = 6f; x < half; x += 2.7f) { Vector2 p = door + new Vector2(s * x, -2.2f + L() * 1.2f); if (built.All(b => Outside(p, b) > -6f)) Flower(blooms[(seed + (int)(x / 6f)) % blooms.Length], p, 1.05f); }
                Vector2 q = door + new Vector2(s * 5.4f, 1f); if (Closed(q) < 0f && seed > 100) Own("Pot_Tanaman", q, L() * 360f, .85f); else if (Closed(q) < 0f) Thing(Pot(seed + (s > 0 ? 1 : 0)), q, L() * 360f, 1.05f, false, 0f);
                Leafy(door + new Vector2(s * (half + 3f), -5f), seed); Leafy(door + new Vector2(s * (half + 3.5f), -17f), seed + 1);
            }
        }
        for (int i = 0; i < Homes.Length; i++)
        {
            Vector2 door = Homes[i]; if (Mine(door)) continue; Fronted(door, 15f, i); int side = i % 2 == 0 ? 1 : -1;
            // A low fence towards the road with a gap for the path, white flowers at its foot.
            foreach (int s in new[] { -1, 1 })
            {
                Vector2 a = door + new Vector2(s * 7.5f, 11f), b = door + new Vector2(s * 19f, 10f), c = door + new Vector2(s * 25f, 1f);
                foreach (var (p, q) in new[] { (a, b), (b, c) }) { Vector2 m = (p + q) * .5f; if (!Spot(p, .5f) || !Spot(q, 1f) || !Spot(m, 1f) || Closed(m) > 0f) continue; Between(life, Model(i % 3 == 1 ? "P_Fence_04_Summer" : "P_Fence_01_Summer"), InWorld(p, High(p)), InWorld(q, High(q)), 1f); for (int k = 0; k < 4; k++) { Vector2 f = Vector2.Lerp(p, q, k / 3f) + new Vector2(0f, -1.5f); if (Spot(f, 1f)) Flower(k % 2 == 0 ? "Daisy" : blooms[i % blooms.Length], f); } }
            }
            Vector2 lamp = door + new Vector2(side * 6.6f, 11f); if (Spot(lamp, .3f)) Own("Lampu_Taman", lamp, 0f, .9f);
            Vector2 box = door + new Vector2(-side * 6.4f, 13f); if (Spot(box, .4f)) Thing(Exterior + (i % 2 == 0 ? "MailBox_01A" : "MailBox_01B") + ".prefab", box, 180f, 1.05f, false);
            // Every home has something going on beside it.
            Vector2 left = door + new Vector2(-side * 23f, -14f), right = door + new Vector2(side * 24f, -16f);
            if (Spot(left, 2f))
                switch (i % 4)
                {
                    case 0: Set(life, washing, InWorld(left, High(left)), 90f + side * 12f); break;
                    case 1: Thing(Exterior + "Wood_Stack_01A.prefab", left + new Vector2(0f, -5f), 8f, 1f, true); Thing(Exterior + "Chopping_Log_01A.prefab", left + new Vector2(2f, 5f), 40f, 1.2f); Thing(Exterior + "Wood_Stack_03A.prefab", left + new Vector2(-5f, 4f), 60f); break;
                    case 2: Thing(Structures + "Well_01A.prefab", left, 8f, 1f, true); Thing(Exterior + "Empty_Pots_02A.prefab", left + new Vector2(6f, 3f), 0f); break;
                    default: Thing(Structures + "Dog_House_01A.prefab", left, 180f - side * 24f, 1.1f, true); break;
                }
            if (Spot(right, 2f))
                switch (i % 4)
                {
                    case 0: Thing(Exterior + "Wood_Barrel_Open_04A.prefab", right + new Vector2(-side * 5f, -3f), 0f, 1f, true); Thing(Exterior + "Wooden_Crate_01A.prefab", right + new Vector2(-side * 5f, 4f), 20f); break;
                    case 1: Set(life, washing, InWorld(right, High(right)), 90f - side * 10f); break;
                    case 2: Thing(Exterior + "Wood_Stack_01A.prefab", right + new Vector2(0f, -5f), 95f, 1f, true); Thing(Exterior + "Wood_Barrel_01A.prefab", right + new Vector2(0f, 5f), 0f, 1f, true); break;
                    default: Thing(Exterior + "Grill_01A.prefab", right, 90f, .9f, true); Thing(Exterior + "Wooden_Stool_01A.prefab", right + new Vector2(-4f, 7f), 0f, .8f); break;
                }
            foreach (int s in new[] { -1, 1 }) Bananas(door + new Vector2(s * 25f, -31f), s == side ? 3 : 2);
            Vector3 here = InWorld(door, 0f); Transform mouth = houses.Where(h => h != null).SelectMany(h => h.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Mulut Asap" && Mathf.Abs(t.position.x - here.x) < 4f && t.position.z > here.z - 1f && t.position.z < here.z + 8f);
            if (mouth != null) Smoke(mouth.position); else if (i is not (2 or 5 or 6)) Smoke(new Vector3(InWorld(door, 0f).x + (built.Count > 0 && (i == 1 || i == 3 || i == 7) ? 1.5f : 1.9f), Sea + High(door + Vector2.down * 18f) + (i == 1 || i == 3 || i == 7 ? 5.75f : 5.6f), InWorld(door + new Vector2(0f, -19f), 0f).z));
        }
        // Shops: flowers, pots, benches.
        foreach (var (x, y, half) in new[] { (1156f, 272f, 24f), (1196f, 404f, 26f), (1268f, 404f, 16f), (1124f, 404f, 24f), (1006f, 404f, 30f), (945f, 295f, 28f) }) Fronted(new Vector2(x, y), half - 3f, (int)x);
        foreach (var (x, y) in new[] { (1184f, 236f), (1097f, 360f), (1151f, 360f), (1169f, 360f), (1223f, 360f), (1241f, 364f), (1295f, 364f), (972f, 366f), (1038f, 366f), (912f, 244f), (980f, 240f), (1128f, 232f) }) Bananas(new Vector2(x, y), 3);
        // A terrace before the coffee shop and the café.
        Mesh teal = ParasolTable("Meja_Payung_Hijau", Hue.Teal), red = ParasolTable("Meja_Payung_Merah", Hue.Red);
        foreach (var (x, y, m) in new[] { (984f, 458f, red), (1004f, 458f, red), (1024f, 458f, red), (1112f, 458f, teal), (1132f, 458f, teal) }) { var p = new Vector2(x, y); if (!Spot(p, 5f)) continue; SetParasol(life, m, InWorld(p, High(p)), L() * 90f, true); }
    }
    static GameObject Own(string name, Vector2 p, float turn, float size = 1f, bool solid = false, float lift = 0f) => Thing(Made(name), p, turn, size, solid, lift);
    static GameObject OwnAt(string name, Vector3 at, float turn, float size = 1f, bool solid = false) => ThingAt(Made(name), at, turn, size, solid);

    static void Leafy(Vector2 p, int seed) { if (!Spot(p, 2.4f)) return; string[] b = { "Semak Hijau 2", "Semak Limau 3", "Semak Putih", "Semak Hijau 5", "Semak Limau 1", "Semak Biru", "Semak Hijau 3" }; Flower(b[seed % b.Length], p, .72f, -.05f); }

    static void Bananas(Vector2 p, int count)
    {
        for (int k = 0; k < count; k++)
        {
            float a = k * 2.3f + L(); Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k == 0 ? 0f : 4.5f + L() * 2f); if (!Spot(q, 3f)) continue;
            if (k == 0) Thing(Fruit + "Banana/NP_Banana_FruitForming.prefab", q, L() * 360f, 1.25f + .2f * L()); else Thing(Fruit + "Banana/NP_Banana_Young.prefab", q, L() * 360f, 1.45f + .5f * L());
        }
        for (int k = 0; k < 4; k++) { Vector2 q = p + new Vector2(L() - .5f, L() - .3f) * 11f; if (Spot(q, 1.5f)) { if (k == 0) Own("Daun_Lebar", q, L() * 360f, .8f + .3f * L(), false, -.05f); else Flower(k % 2 == 0 ? "Tanaman Daun A" : "Tanaman Daun B", q, 1.3f); } }
    }

    // ---- The square ----

    static Vector2 Round2(float degrees, float r) => Square + new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;
    static float Towards(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, -(to.y - from.y)) * Mathf.Rad2Deg; // the turn that makes +z look there

    static void Thing2(string path, Vector3 at, float turn, float size) => ThingAt(path, at, turn, size);

    /// <summary>A round plank floor under a pointed roof of straw.</summary>
    static Mesh Gazebo(string name)
    {
        var t = new Toy(); const float wide = 2.6f; t.Turned(Vector3.zero, Hue.DarkWood, 16, wide + .1f, -.4f, wide + .1f, .16f, wide, .2f); for (int k = 0; k < 13; k++) { float x = Mathf.Lerp(-wide, wide, (k + .5f) / 13f); t.Box(new Vector3(x, .2f, 0f), new Vector3(.37f, .06f, 2f * Mathf.Sqrt(Mathf.Max(.1f, wide * wide - x * x))), k % 2 == 0 ? Hue.Wood : Hue.PaleWood); }
        for (int k = 0; k < 8; k++)
        {
            float a = (k + .5f) * Mathf.PI / 4f, b = a + Mathf.PI / 4f; Vector3 p = new(Mathf.Cos(a) * 2.35f, .2f, Mathf.Sin(a) * 2.35f), q = new(Mathf.Cos(b) * 2.35f, .2f, Mathf.Sin(b) * 2.35f); t.Rod(p, p + Vector3.up * 2.3f, .09f, .075f, Hue.DarkWood); t.Rod(p + Vector3.up * 2.2f, q + Vector3.up * 2.2f, .06f, .06f, Hue.DarkWood, 5);
            if (k == 5) continue; t.Rod(p + Vector3.up * .75f, q + Vector3.up * .75f, .045f, .045f, Hue.Wood, 5); for (int i = 1; i < 5; i++) { Vector3 m = Vector3.Lerp(p, q, i / 5f); t.Rod(m, m + Vector3.up * .75f, .025f, .025f, Hue.Wood, 4); }
        }
        for (int layer = 0; layer < 4; layer++) { float r = 3.35f - layer * .82f, y = 2.15f + layer * .55f; t.Turned(Vector3.zero, layer % 2 == 0 ? Hue.Bamboo : Hue.Yellow, 16, r - .25f, y - .02f, r, y, r - 1f, y + .74f); }
        t.Turned(new Vector3(0f, 4.3f, 0f), Hue.DarkWood, 8, .3f, 0f, .16f, .2f, .1f, .4f, .001f, .6f); return t.Done(name);
    }

    // ---- The harbour ----

    static void Deck(string name, Vector2 a, Vector2 b, float half, float highA, float highB, bool rail)
    {
        var posts = new Toy(); var root = new GameObject(name).transform; root.SetParent(life, false); Vector3 p = InWorld(a, highA), q = InWorld(b, highB), way = (q - p).normalized, side = Vector3.Cross(Vector3.up, way).normalized; float length = (q - p).magnitude, wide = half * Metre; int planks = Mathf.RoundToInt(length / .25f);
        for (int i = 0; i < planks; i++) Plank(root, Vector3.Lerp(p, q, (i + .5f) / planks) + Vector3.up * (.012f * (i % 3) - .05f), side * (wide + .04f * (i * 7 % 3)), .117f, i);
        int n = Mathf.Max(2, Mathf.RoundToInt(length / 2.3f));
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 off = side * s * (wide - .12f); posts.Rod(p + off + Vector3.down * .2f, q + off + Vector3.down * .2f, .1f, .1f, Hue.DarkWood, 6); Vector3 before = default;
            for (int i = 0; i <= n; i++) { Vector3 m = Vector3.Lerp(p, q, i / (float)n) + side * s * (wide + .04f); posts.Rod(m + Vector3.down * 3.6f, m + Vector3.up * (rail ? .95f : .32f), .12f, .105f, Hue.DarkWood); posts.Turned(m + Vector3.up * (rail ? .95f : .32f), Hue.PaleWood, 7, .13f, 0f, .13f, .06f, .001f, .1f); if (rail && i > 0) foreach (float h in new[] { .8f, .42f }) { Vector3 u = before + Vector3.up * h, v = m + Vector3.up * h, mid = (u + v) * .5f + Vector3.down * .1f; posts.Rod(u, mid, .028f, .028f, Hue.Rope, 5); posts.Rod(mid, v, .028f, .028f, Hue.Rope, 5); } before = m; }
        }
        Set(life, posts.Done(name.Replace(' ', '_')), Vector3.zero, 0f);
        var floor = new GameObject(name + " (lantai tidak terlihat)"); floor.transform.SetParent(life, false); floor.transform.SetPositionAndRotation((p + q) * .5f - Vector3.up * .1f, Quaternion.LookRotation(way)); floor.AddComponent<BoxCollider>().size = new Vector3(wide * 2f, .2f, length + .5f);
    }

    static void Harbour2()
    {
        var (a, b, half, high) = Decking[1]; Deck("Kepala Dermaga", a, b, half, high, high, false);
        Vector3 Deckside(float x, float y) => InWorld(new Vector2(x, y), high + .02f);
        foreach (var (n, x, y, t) in new[] { ("Rope_01A", 952f, 1058f, 30f), ("Rope_01A", 986f, 1059f, 90f), ("Wooden_Crate_01A", 996f, 1045f, 15f) }) ThingAt(Exterior + n + ".prefab", Deckside(x, y), t, 1f, n.StartsWith("Wood"));
        StreetLamp(life, "Lampu_Laut", Deckside(931f, 1060f), 0f);
        OwnAt("Muatan_Dermaga", Deckside(936f, 1047f), 0f, 1f, true); OwnAt("Muatan_Dermaga", Deckside(1000f, 1045f), 70f, .9f, true); Own("Muatan_Dermaga", new Vector2(1032f, 930f), -20f, .9f, true);
        void Boat(string name, float x, float y, float turn, float up, float tilt, bool ashore) { var p = new Vector2(x, y); var go = OwnAt(name, InWorld(p, ashore ? High(p) + up : up), turn, 1f, ashore); go.transform.rotation = Quaternion.Euler(tilt, turn, tilt * .7f); }
        Mesh red = Rowboat("Perahu_Merah", Hue.White, Hue.Red), blue = Rowboat("Perahu_Biru", Hue.Sky, Hue.Blue), sail = Jukung("Jukung_Layar", Hue.White, Hue.Blue, Hue.Orange, true);
        void Afloat(Mesh m, float x, float y, float turn, float up, float tilt) { var go = Set(life, m, InWorld(new Vector2(x, y), up), turn); go.transform.rotation = Quaternion.Euler(tilt, turn, tilt * .7f); }
        Boat("Perahu_Dayung", 942f, 1034f, 6f, -.22f, 1f, false); Afloat(red, 990f, 1034f, 84f, .22f, -1.5f); Afloat(sail, 972f, 1080f, 68f, .3f, 1.5f); Afloat(blue, 1084f, 1050f, 12f, .22f, 1f); Afloat(sail, 1130f, 1010f, 118f, .3f, -1f); Boat("Perahu_Jukung", 914f, 1064f, 70f, -.12f, 1f, false);
        void Ashore(Mesh m, float x, float y, float turn, float roll, float lift) { var p = new Vector2(x, y); var go = Set(life, m, InWorld(p, High(p) + lift), turn, 1f, true); go.transform.rotation = Quaternion.Euler(-3f, turn, roll); }
        Boat("Perahu_Dayung", 1056f, 912f, 110f, -.06f, 2f, true); Boat("Perahu_Jukung", 1194f, 880f, 70f, -.04f, 0f, true); Ashore(red, 1080f, 906f, 188f, -8f, .4f); Boat("Perahu_Jukung", 1316f, 1016f, 140f, -.04f, 0f, true); Own("Patung_Penyu", new Vector2(1282f, 1020f), 20f, 1f, true);
        // Life buoys on the sea wall and the lamp posts, benches along the quay, pots.
        Mesh buoy = Buoy("Pelampung"); foreach (float x in new[] { 911f, 942f }) Set(life, buoy, InWorld(new Vector2(x, 1013.1f), QuayHigh - .15f), 0f);
        foreach (float x in new[] { 911f, 942f }) OwnAt("Bangku_Dermaga", InWorld(new Vector2(x, 1005f), QuayHigh + .02f), 0f, .9f, true);
        Set(life, Gull("Camar"), InWorld(new Vector2(959.4f, 1056f), QuayHigh + .8f), 150f); Set(life, Gull("Camar"), InWorld(new Vector2(934f, 1046f), QuayHigh + .53f), 210f); Set(life, Gull("Camar"), InWorld(new Vector2(984f, 1011.4f), QuayHigh + .57f), 100f); foreach (var (x, y, t) in new[] { (1120f, 894f, 20f), (1128f, 898f, 60f), (1300f, 1012f, 300f), (1198f, 884f, 140f) }) { var p = new Vector2(x, y); Set(life, Gull("Camar"), InWorld(p, High(p)), t); }
        // The fishing shop stands in the water at the end of the pier: FishVeranda.
        Boat("Perahu_Dayung", 1010f, 936f, 74f, -.06f, 2f, true);
        Deck("Jembatan Pulau Kecil", Decking[0].a, Decking[0].b, Decking[0].half, Mathf.Max(Decking[0].high, High(Decking[0].a) + .04f), Mathf.Max(Decking[0].high, High(Decking[0].b) + .04f), true);
    }

    static Mesh Gull(string name)
    {
        var t = new Toy(); t.Rod(new Vector3(0f, .2f, -.16f), new Vector3(0f, .23f, .02f), .05f, .1f, Hue.White, 8); t.Rod(new Vector3(0f, .23f, .02f), new Vector3(0f, .28f, .16f), .1f, .05f, Hue.White, 8); t.Turned(new Vector3(0f, .28f, .15f), Hue.White, 8, .045f, 0f, .06f, .05f, .055f, .1f, .001f, .14f); t.Rod(new Vector3(0f, .345f, .2f), new Vector3(0f, .33f, .31f), .02f, .008f, Hue.Orange, 5);
        foreach (int s in new[] { -1, 1 }) { t.Box(new Vector3(s * .085f, .235f, -.09f), new Vector3(.03f, .1f, .34f), Hue.Grey, Quaternion.Euler(-8f, s * 6f, 0f)); t.Rod(new Vector3(s * .035f, 0f, 0f), new Vector3(s * .035f, .17f, 0f), .01f, .01f, Hue.Orange, 4); t.Box(new Vector3(s * .035f, .008f, .03f), new Vector3(.05f, .012f, .08f), Hue.Orange); t.Box(new Vector3(s * .048f, .355f, .175f), new Vector3(.012f, .018f, .018f), Hue.Iron); }
        t.Box(new Vector3(0f, .2f, -.25f), new Vector3(.06f, .025f, .14f), Hue.Iron); return t.Done(name);
    }

    // ---- The beach ----

    static readonly List<(GameObject at, bool fruit)> palms = new();
    static void Palm(float x, float y, float size, bool fruit = false)
    {
        var p = new Vector2(x, y); if (coast[p] < 4f || Walkway(p, 2f) || built.Any(b => Outside(p, b) < 3f)) return; var go = new GameObject("Kelapa"); go.transform.SetParent(life, false); go.transform.SetPositionAndRotation(InWorld(p, High(p) - .06f), Quaternion.Euler(0f, L() * 360f, 0f)); go.transform.localScale = Vector3.one * size; palms.Add((go, fruit)); // its shape comes at the end, see Palms
        var c = go.AddComponent<CapsuleCollider>(); c.radius = .22f; c.height = 4f; c.center = Vector3.up * 1.6f; for (int k = 0; k < 3; k++) { Vector2 q = p + new Vector2(L() - .5f, L() - .5f) * 9f; if (!Walkway(q, 1f)) Flower(k == 0 ? "Rumput Daun" : k == 1 ? "Tanaman Daun A" : "Rumput Emas", q, .9f); }
    }

    static void Beach()
    {
        palms.Clear();
        foreach (var (x, y, s) in new[] { (1036f, 862f, 1.05f), (1046f, 872f, .85f), (1074f, 852f, 1.1f), (1112f, 836f, .95f), (1121f, 843f, 1.12f), (1160f, 834f, 1f), (1196f, 826f, 1.1f), (1206f, 832f, .82f), (1246f, 822f, 1f), (1296f, 822f, 1.08f), (1310f, 834f, .85f), (1312f, 858f, 1.1f), (990f, 884f, 1f), (1050f, 940f, .95f), (1276f, 986f, 1.1f), (1286f, 978f, .85f), (1322f, 976f, 1.12f), (1336f, 990f, .95f), (1332f, 1014f, 1.05f), (1272f, 1012f, .9f) }) Palm(x, y, s, (int)x % 3 == 0);
        Mesh blue = null, red = null, shade = BeachShade("Payung_Pantai_Merah", Hue.Red), other = BeachShade("Payung_Pantai_Biru", Hue.Blue), torch = Torch("Obor_Pantai");
        foreach (var (x, y, m, u) in new[] { (1106f, 872f, blue, other), (1140f, 866f, red, shade), (1174f, 862f, blue, other), (1304f, 984f, red, shade) })
        {
            var p = new Vector2(x, y); SetParasol(life, u, InWorld(p, High(p)), L() * 90f, false); foreach (int s in new[] { -1, 1 }) { var q = p + new Vector2(s * 5.4f, 2f); Own("Kursi_Pantai", q, s * 6f, .95f, true); }
        }
        foreach (var (x, y) in new[] { (1090f, 868f), (1123f, 860f), (1157f, 856f), (1192f, 852f), (1228f, 878f), (1254f, 882f), (1276f, 992f), (1050f, 912f) }) { var p = new Vector2(x, y); Set(life, torch, InWorld(p, High(p)), 0f); }
        Vector2 net = new(1272f, 852f); Set(life, Volley("Voli_Pantai"), InWorld(net, High(net)), 4f);
        var lines = new Toy(); Vector2[] court = { net + new Vector2(-21f, -13f), net + new Vector2(21f, -13f), net + new Vector2(21f, 13f), net + new Vector2(-21f, 13f) }; for (int i = 0; i < 4; i++) for (int k = 0; k < 14; k++) { Vector2 u = Vector2.Lerp(court[i], court[(i + 1) % 4], k / 14f), v = Vector2.Lerp(court[i], court[(i + 1) % 4], (k + 1) / 14f); lines.Rod(InWorld(u, High(u) + .03f), InWorld(v, High(v) + .03f), .045f, .045f, Hue.Red, 4); } Set(life, lines.Done("Garis_Voli"), Vector3.zero, 0f); foreach (int s in new[] { -1, 1 }) { var stop = new GameObject("Tiang Voli"); stop.transform.SetParent(life, false); stop.transform.position = InWorld(net + new Vector2(0f, s * 11f), High(net) + 1f); var c = stop.AddComponent<CapsuleCollider>(); c.radius = .12f; c.height = 2.4f; }
        Set(life, Picnic("Tikar_Piknik"), InWorld(new Vector2(1298f, 878f), High(new Vector2(1298f, 878f)) + .03f), 14f); Set(life, Picnic("Tikar_Piknik"), InWorld(new Vector2(1306f, 1004f), High(new Vector2(1306f, 1004f)) + .03f), -20f);
        // A fire with logs to sit on.
        Vector2 fire = new(1042f, 890f); Set(life, Campfire("Api_Unggun"), InWorld(fire, High(fire)), 0f); foreach (float a in new[] { 20f, 100f, 200f, 290f }) { Vector2 q = fire + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 9f; if (!Walkway(q, 2f)) Set(life, SeatLog("Batang_Duduk"), InWorld(q, High(q)), 90f + a, 1f, true); }
        // Shells, starfish and stones along the water; bigger rocks in the shallows.
        Mesh star = Starfish("Bintang_Laut", Hue.Orange), pink = Starfish("Bintang_Laut_Pink", Hue.Pink), shell = Shell("Kerang"); int shown = 0;
        for (int i = 0; i < 900 && shown < 46; i++) { var p = new Vector2(1000f + L() * 350f, 830f + L() * 200f); float c = coast[p]; if (sand[p] < 6f || c < 5f || c > 26f || DeckingAway(p) < 4f || built.Any(b => Outside(p, b) < 6f)) continue; Set(life, shown % 5 == 0 ? star : shown % 5 == 3 ? pink : shell, InWorld(p, High(p) + .015f), L() * 360f, .8f + L() * .5f); shown++; }
        foreach (var (x, y, s) in new[] { (1098f, 948f, 1.9f), (1104f, 955f, 1.2f), (1090f, 957f, 1f), (1204f, 912f, 1.6f), (1212f, 916f, 1f), (1336f, 880f, 2.2f), (1345f, 870f, 1.5f), (1330f, 892f, 1.3f), (1242f, 1012f, 1.7f), (1248f, 1022f, 1.2f), (1362f, 992f, 1.9f), (1366f, 1004f, 1.2f), (886f, 1024f, 1.9f), (878f, 1032f, 1.2f), (1034f, 994f, 1.7f), (1044f, 990f, 1.1f) }) { var p = new Vector2(x, y); var m = wildRocks.models[(int)(x + y) % wildRocks.models.Count]; if (m.mesh.vertexCount > 3000) m = wildRocks.models[0]; stoneRoot2(); Rock(m, InWorld(p, Mathf.Min(High(p), -.05f) - .25f), L() * 360f, Vector3.one * s / Mathf.Max(m.box.size.x, m.box.size.z) * 1.5f); }
    }
    static void stoneRoot2() { if (stoneRoot == null) { stoneRoot = new GameObject("Batu Pantai").transform; stoneRoot.SetParent(life, false); } }

    static Mesh Torch(string name) { var t = new Toy(); t.Rod(Vector3.zero, new Vector3(.03f, 1.6f, 0f), .045f, .04f, Hue.Bamboo, 6); t.Turned(new Vector3(.03f, 1.55f, 0f), Hue.DarkWood, 8, .05f, 0f, .12f, .2f, .13f, .26f); t.Turned(new Vector3(.03f, 1.78f, 0f), Hue.Orange, 7, .1f, 0f, .12f, .08f, .05f, .26f, .001f, .38f); t.Turned(new Vector3(.03f, 1.8f, 0f), Hue.Yellow, 6, .123f, 0f, .125f, .05f, .03f, .16f, .001f, .2f); for (int k = 0; k < 3; k++) t.Turned(new Vector3(.01f * k, .5f + k * .35f, 0f), Hue.DarkWood, 6, .046f, 0f, .054f, .02f, .046f, .04f); return t.Done(name); }
    static Mesh Campfire(string name)
    {
        var t = new Toy(); for (int k = 0; k < 9; k++) { float a = k * Mathf.PI * 2f / 9f; t.Turned(new Vector3(Mathf.Cos(a) * .55f, -.03f, Mathf.Sin(a) * .55f), Hue.Grey, 6, .16f, 0f, .17f, .08f, .11f, .17f, .001f, .19f); }
        for (int k = 0; k < 5; k++) { float a = k * Mathf.PI * .4f; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); t.Rod(d * .42f, d * -.05f + Vector3.up * .5f, .06f, .045f, Hue.DarkWood, 6); }
        t.Turned(Vector3.up * .08f, Hue.Orange, 7, .2f, 0f, .24f, .12f, .12f, .42f, .001f, .7f); t.Turned(new Vector3(.02f, .1f, -.05f), Hue.Yellow, 6, .2f, 0f, .22f, .08f, .08f, .3f, .001f, .45f); return t.Done(name);
    }
    static Mesh SeatLog(string name) { var t = new Toy(); t.Rod(new Vector3(-.75f, .19f, 0f), new Vector3(.75f, .19f, 0f), .2f, .19f, Hue.Wood, 9); t.Rod(new Vector3(-.6f, .19f, 0f), new Vector3(-.76f, .19f, 0f), .16f, .16f, Hue.Cream, 9); t.Rod(new Vector3(.6f, .19f, 0f), new Vector3(.76f, .19f, 0f), .15f, .15f, Hue.Cream, 9); return t.Done(name); }
    static Mesh Starfish(string name, int hue) { var t = new Toy(); int c = t.Dot(Vector3.up * .06f, hue); int[] ring = Enumerable.Range(0, 10).Select(k => { float a = k * Mathf.PI / 5f, r = k % 2 == 0 ? .2f : .075f; return t.Dot(new Vector3(Mathf.Cos(a) * r, k % 2 == 0 ? .01f : .02f, Mathf.Sin(a) * r), hue); }).ToArray(); for (int k = 0; k < 10; k++) t.Face(c, ring[k], ring[(k + 1) % 10], Vector3.up); return t.Done(name); }
    static Mesh Shell(string name) { var t = new Toy(); int hinge = t.Dot(new Vector3(0f, .015f, -.07f), Hue.Pink); int[] ring = Enumerable.Range(0, 7).Select(k => { float a = Mathf.Lerp(.25f, Mathf.PI - .25f, k / 6f); return t.Dot(new Vector3(Mathf.Cos(a) * .1f, .01f, Mathf.Sin(a) * .1f - .03f), Hue.Cream); }).ToArray(); int top = t.Dot(new Vector3(0f, .055f, .015f), Hue.White); for (int k = 0; k < 6; k++) t.Face(top, ring[k], ring[k + 1], Vector3.up); t.Face(top, ring[0], hinge, Vector3.up); t.Face(top, ring[6], hinge, Vector3.up); return t.Done(name); }
    static Mesh Volley(string name)
    {
        var t = new Toy(); foreach (int s in new[] { -1, 1 }) { t.Rod(new Vector3(0f, 0f, s * 2.2f), new Vector3(0f, 2.05f, s * 2.2f), .06f, .05f, Hue.White); t.Turned(new Vector3(0f, 0f, s * 2.2f), Hue.Red, 8, .11f, .1f, .11f, .7f); }
        for (int i = 0; i <= 4; i++) t.Rod(new Vector3(0f, 1.2f + i * .2f, -2.2f), new Vector3(0f, 1.2f + i * .2f, 2.2f), i is 0 or 4 ? .03f : .012f, i is 0 or 4 ? .03f : .012f, Hue.White, 4); for (int i = 1; i < 18; i++) { float z = Mathf.Lerp(-2.2f, 2.2f, i / 18f); t.Rod(new Vector3(0f, 1.2f, z), new Vector3(0f, 2f, z), .01f, .01f, Hue.White, 3); }
        t.Turned(new Vector3(1.6f, .02f, -.7f), Hue.White, 9, .02f, 0f, .12f, .04f, .16f, .15f, .12f, .26f, .02f, .3f); t.Turned(new Vector3(1.6f, .02f, -.7f), Hue.Blue, 9, .164f, .12f, .166f, .15f, .164f, .18f); return t.Done(name);
    }
    static Mesh Picnic(string name)
    {
        var t = new Toy(); const int n = 6; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) t.Box(new Vector3((i - 2.5f) * .34f, 0f, (j - 2.5f) * .34f), new Vector3(.34f, .02f, .34f), (i + j) % 2 == 0 ? Hue.White : i % 2 == 0 ? Hue.Pink : Hue.Red);
        t.Turned(new Vector3(-.5f, .01f, .5f), Hue.Rope, 8, .22f, 0f, .27f, .24f, .24f, .24f, .001f, .26f); t.Rod(new Vector3(-.72f, .24f, .5f), new Vector3(-.5f, .5f, .5f), .02f, .02f, Hue.Rope, 5); t.Rod(new Vector3(-.5f, .5f, .5f), new Vector3(-.28f, .24f, .5f), .02f, .02f, Hue.Rope, 5);
        t.Turned(new Vector3(.25f, .01f, .1f), Hue.White, 9, .1f, 0f, .17f, .03f, .001f, .025f); t.Turned(new Vector3(.25f, .03f, .1f), Hue.Red, 7, .05f, 0f, .08f, .05f, .05f, .1f, .001f, .11f); t.Turned(new Vector3(.5f, .01f, .55f), Hue.Green, 8, .05f, 0f, .055f, .2f, .02f, .28f, .02f, .36f, .001f, .37f); t.Turned(new Vector3(-.1f, .01f, -.45f), Hue.Yellow, 7, .09f, 0f, .1f, .06f, .001f, .1f); return t.Done(name);
    }

    // ---- Fields, orchard, pasture ----

    static void Farmland()
    {
        GameObject[] kinds = { FruitTree("Apel", Hue.Red), FruitTree("Jeruk", Hue.Orange), FruitTree("Lemon", Hue.Yellow) };
        for (int row = 0; row < 2; row++) for (int k = 0; k < 6; k++)
        {
            Vector2 p = new(768f + k * 27f + (row % 2) * 8f, 731f + row * 22f); if (!Spot(p, 5f)) continue; float grown = .5f + .06f * L(); var go = Stand(life, kinds[(row + k / 3) % 3], InWorld(p, High(p) - .02f), L() * 360f, Vector3.one * grown); crowns.Add(InWorld(p, High(p))); var c = go.AddComponent<CapsuleCollider>(); float real = go.transform.lossyScale.y; c.radius = .25f / real; c.height = 3f / real; c.center = Vector3.up * 1.2f / real;
            for (int f = 0; f < 3; f++) Flower(f == 0 ? "Rumput Daun" : f == 1 ? "Daisy" : "Bunga Kuning", p + new Vector2(L() - .5f, L() - .5f) * 8f, .9f);
        }
        foreach (var (n, x, y, t) in new[] { ("Wooden_Crate_01A", 940f, 772f, 12f), ("Wooden_Crate_01A", 946f, 774f, 50f), ("Wood_Barrel_01A", 934f, 769f, 0f) }) if (!Mine(new(x, y))) Thing(Exterior + n + ".prefab", new Vector2(x, y), t);
        // The greenhouse on the turned bed.
        string kit = AssetDatabase.FindAssets("TFP_Greenhouse_End_01A t:prefab").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(); if (kit != null && !Mine(new(502f, 302f))) { string dir = kit.Substring(0, kit.LastIndexOf('/') + 1); GlassHouse(dir, new Vector2(502f, 302f), 33f); }
        if (!Mine(new(498f, 248f))) Garden(life, 40, new Rect(478, 236, 40, 24), 5, 0);
        // The pasture in the south-east.
        Panels(life, new List<Vector2> { new(1240f, 646f), new(1276f, 645f), new(1312f, 654f) }, false); Panels(life, new List<Vector2> { new(1322f, 684f), new(1306f, 726f), new(1262f, 742f) }, false); Panels(life, new List<Vector2> { new(1206f, 744f), new(1150f, 734f), new(1116f, 706f) }, false); Panels(life, new List<Vector2> { new(1112f, 676f), new(1132f, 652f), new(1172f, 646f), new(1216f, 646f) }, false); // gates on all sides
        foreach (var (n, x, y, t, s) in new[] { ("Trough_05A", 1160f, 662f, 80f, 1.1f), ("Trough_08A", 1272f, 662f, 95f, 1.1f) }) Thing(Exterior + n + ".prefab", new Vector2(x, y), t, s, true);
        string hay = Farmpack + "Vegetation/Hay/TFP_"; foreach (var (n, x, y, t) in new[] { ("Round_Hay_Bale_01A", 1132f, 690f, 20f), ("Round_Hay_Bale_01A", 1142f, 698f, 80f), ("Hay_Stack_01A", 1300f, 700f, 0f), ("Hay_Clump_01A", 1166f, 658f, 0f), ("Hay_Clump_02A", 1262f, 656f, 70f), ("Round_Hay_Bale_02A", 1213f, 604f, 10f), ("Hay_Stack_01A", 1276f, 592f, 30f), ("Hay_Clump_01A", 1220f, 606f, 0f), ("Hay_Clump_03A", 1131f, 582f, 40f), ("Hay_Clump_02A", 1160f, 598f, 110f), ("Hay_Clump_02A", 1254f, 606f, 40f), ("Hay_Clump_03A", 1264f, 602f, 90f) }) Thing(hay + n + ".prefab", new Vector2(x, y), t, 1.1f, n.Contains("Bale"));
        var pump = Thing(Structures + "Wind_Pump_01A.prefab", new Vector2(1240f, 664f), 160f, .62f); { var c = new GameObject("Batas Kincir"); c.transform.SetParent(life, false); c.transform.position = InWorld(new Vector2(1240f, 664f), High(new Vector2(1240f, 664f)) + 1f); c.AddComponent<BoxCollider>().size = new Vector3(2f, 3f, 2f); }
        // The hens' yard before the coop, the scarecrow and tools on the farm.
        // (The hens' yard follows later: HenYard.)
    }

    static void GlassHouse(string dir, Vector2 at, float turn)
    {
        var root = new GameObject("Rumah Kaca").transform; root.SetParent(life, false); float x = 0f; string[] parts = { "TFP_Greenhouse_End_01A", "TFP_Greenhouse_Middle_01A", "TFP_Greenhouse_Middle_01A", "TFP_Greenhouse_Entrance_01A" };
        foreach (string n in parts) { string path = dir + n + ".prefab"; if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue; var go = Stand(root, At(path), Vector3.zero, 0f, Vector3.one, false); Bare(go); Bounds b = Box(go); go.transform.position = new Vector3(x - b.min.x, 0f, -b.center.z); x += b.size.x - .02f; }
        foreach (Transform c in root) c.position -= Vector3.right * x * .5f; root.SetPositionAndRotation(InWorld(at, High(at) + .02f), Quaternion.Euler(0f, turn, 0f)); var box = root.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(x, 3f, 4f); box.center = Vector3.up * 1.5f; built.Add(new Rect(at.x - 24f, at.y - 18f, 48f, 36f));
    }

    static void Parkland()
    {
        Vector2 g = new(650f, 868f); bool park = !Mine(g); if (park) { Set(life, Gazebo("Gazebo"), InWorld(g, High(g) + .1f), 0f); var stop = new GameObject("Lantai Gazebo (tidak terlihat)"); stop.transform.SetParent(life, false); stop.transform.position = InWorld(g, High(g) - .17f); stop.AddComponent<BoxCollider>().size = new Vector3(4.6f, 1f, 4.6f);
        for (int k = 0; k < 14; k++) { float a = k * Mathf.PI / 7f; if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 270f)) < 24f || Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 24f) continue; Flower(k % 3 == 0 ? "Semak Putih" : k % 3 == 1 ? "Bunga Pink" : "Bunga Biru", g + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 16.5f, k % 3 == 0 ? .6f : 1.1f); } }
        Own("Gerobak_Hasil_Panen", new Vector2(1196f, 598f), 40f, 1f, true); if (park) foreach (float s in new[] { -13f, 13f }) Own("Lampu_Taman", g + new Vector2(s, 20f), 0f); foreach (float s in new[] { -9f, 9f }) Own("Lampu_Taman", new Vector2(Circle.x + s, Circle.y - CircleReach - 3f), 0f);
        return; Mesh sun = ParasolTable("Meja_Payung_Kuning", Hue.Yellow); foreach (var (x, y) in new[] { (398f, 566f), (466f, 566f) }) { var p = new Vector2(x, y); if (Spot(p, 5f)) SetParasol(life, sun, InWorld(p, High(p)), 20f, true); }
        Set(life, Picnic("Tikar_Piknik"), InWorld(new Vector2(410f, 582f), High(new Vector2(410f, 582f)) + .04f), 24f); Bananas(new Vector2(384f, 532f), 3); Bananas(new Vector2(470f, 528f), 3); Thing(Exterior + "Bench_01A.prefab", new Vector2(450f, 584f), 270f, 1f, true);
    }

    // ---- Along the water ----

    static void Waterside()
    {
        const string wet = Root + "/mesh/World/WaterPlants/"; string[] bank = { "EkorKucing", "IrisKuning", "Papirus", "Pontederia", "DaunPanah", "Gelagah" }, afloat = { "Seroja", "PoppyAir", "Kiambang", "Seroja", "EcengGondok" }; int shown = 0;
        void Grow(string n, Vector2 p, float up, float size) { var go = ThingAt(wet + "Rawa15/" + n + ".prefab", InWorld(p, up), L() * 360f, size); foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; shown++; }
        for (int i = 0; i < 60; i++) { float a = L() * Mathf.PI * 2f; Vector2 way = new(Mathf.Cos(a), Mathf.Sin(a)); if (way.y < -.35f) continue; float r = L() * .85f; Vector2 p = Pond + new Vector2(way.x * PondSize.x, way.y * PondSize.y) * r; if (PondOut(p) > -5f || (p - Pond).magnitude < 9f || shown > 15) continue; Grow(afloat[i % afloat.Length], p, .02f, .95f + .3f * L()); }
        int edge = 0; for (int i = 0; i < 1600 && edge < 46; i++) { Vector2 p = new(270f + L() * 340f, 480f + L() * 380f); float w = Wet(p) - RiverHalf; if (w < -1.6f || w > 1.4f || Closed(p) < 3f || DeckAway(p) < 5f || Bridges.Any(b => (b.at - p).magnitude < 34f) || Away(p, CrossWest, CrossEast) < 13f || (p - new Vector2(Pond.x, FallLine)).magnitude < 18f || Noise(p, 26f) < -.1f) continue; Grow(bank[Mathf.Abs(Mathf.RoundToInt(Noise(p, 40f) * 5f + L())) % bank.Length], p, High(p), 1f + .35f * L()); edge++; }
        for (int i = 0; i < 8; i++) { float a = i * .8f; Vector2 p = Pool + new Vector2(Mathf.Cos(a) * 36f, Mathf.Sin(a) * 23f); if (p.y > Pool.y + 12f && Mathf.Abs(p.x - Pool.x) < 16f) continue; Grow(afloat[i % 2], p, PoolHigh + .02f, .85f); }
    }

    /// <summary>Bushes on the bare slopes beside the pond.</summary>
    static void Slopes()
    {
        string[] kinds = { "Semak Hijau 1", "Semak Hijau 2", "Semak Limau 1", "Semak Putih" }; var taken = new List<Vector2>();
        for (int i = 0; i < 1500 && taken.Count < 24; i++)
        {
            Vector2 p = new(500f + L() * 150f, 430f + L() * 130f), fall = new(High(p + Vector2.right * 2f) - High(p - Vector2.right * 2f), High(p + Vector2.up * 2f) - High(p - Vector2.up * 2f)); if (fall.magnitude / (4f * Metre) < .7f || Closed(p) < 5f || DeckAway(p) < 5f || PondOut(p) < 6f || Mathf.Abs(p.x - Pond.x) < 14f || (p - Square).magnitude < SquareRadius + 5f || taken.Any(q => (q - p).magnitude < 7.5f)) continue;
            taken.Add(p); Flower(kinds[taken.Count % kinds.Length], p, .95f, -.12f);
        }
    }

    /// <summary>A stone landing at the head of the wide stairs.</summary>
    static void Landings()
    {
        var s = new Shape(); for (int i = 0; i < StoneStairs; i++) { var stair = Stairs[i]; Vector2 way = (stair.top - stair.foot).normalized; float deep = i == 3 ? 5f : 8f, high = stairHighs[i] + .035f; Vector3 c = InWorld(stair.top + way * (deep * .5f - .5f), high - .2f), along = InWorld(way, 0f) - InWorld(Vector2.zero, 0f); along.y = 0f; along.Normalize(); s.Box(c, Vector3.Cross(Vector3.up, along) * (stair.width * Metre * .5f), Vector3.up * .2f, along * (deep * Metre * .5f), 1f); }
        { var stair = Stairs[0]; Vector2 way = (stair.foot - stair.top).normalized; s.Box(InWorld(stair.foot + way * 3.5f, stairLows[0] - .165f), Vector3.right * (stair.width * Metre * .5f), Vector3.up * .2f, Vector3.forward * (4f * Metre), 1f); }
        s.Put("Bordes_Tangga", life, Paving(), false);
    }

    // ---- Animals and people ----

    static AnimatorController Moves(string name, params (string state, Motion clip)[] states)
    {
        string path = $"{Home}/{name}.controller"; var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path); if (c != null && c.layers[0].stateMachine.states.Length == states.Length) return c; if (c != null) AssetDatabase.DeleteAsset(path);
        c = AnimatorController.CreateAnimatorControllerAtPath(path); var m = c.layers[0].stateMachine; foreach (var (state, clip) in states) { var s = m.AddState(state); s.motion = clip; } AssetDatabase.SaveAssetIfDirty(c); return c;
    }
    static Motion Clip(string animal, string name) { var c = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Root}/Pack/Toon Series/Toon Farm Pack/Animations/Animal Animations/{animal}/{name}.controller"); if (c == null) throw new System.IO.FileNotFoundException(name); return c.layers[0].stateMachine.states[0].state.motion; }

    static void Alive(GameObject go, RuntimeAnimatorController moves, float reach, float speed, string[] rests, float level = -999f)
    {
        var a = go.GetComponentInChildren<Animator>(); if (a == null) a = go.AddComponent<Animator>(); a.runtimeAnimatorController = moves; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullCompletely; var y = go.AddComponent<YardLife>(); y.reach = reach; y.speed = speed; y.rests = rests; y.level = level;
        // In the editor's photos nobody plays the clip: put it in the first pose.
        if (moves is AnimatorController c) { var clip = c.layers[0].stateMachine.states[0].state.motion as AnimationClip; if (clip != null) { Vector3 at = go.transform.position; Quaternion turn = go.transform.rotation; clip.SampleAnimation(a.gameObject, clip.length * .3f); go.transform.SetPositionAndRotation(at, turn); } }
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; }
    }

    static void Folk(StringBuilder log)
    {
        string animals = Farmpack + "Animals/"; int herd = 0;
        AnimatorController hen = Moves("Gerak_Ayam", ("Diam", Clip("Chicken", "TFP_Chicken_Idle_01_Regular")), ("Makan", Clip("Chicken", "TFP_Chicken_Eat_Regular")), ("Jalan", Clip("Chicken", "TFP_Chicken_Walk_Regular"))), cock = Moves("Gerak_Jago", ("Diam", Clip("Rooster", "TFP_Rooster_01_Idle_01_Regular")), ("Makan", Clip("Rooster", "TFP_Rooster_01_Eat_Regular")), ("Jalan", Clip("Rooster", "TFP_Rooster_01_Walk_Regular"))),
            chick = Moves("Gerak_Anak_Ayam", ("Diam", Clip("Chick", "TFP_Chick_Idle_01_Regular")), ("Makan", Clip("Chick", "TFP_Chick_Eat_Regular")), ("Jalan", Clip("Chick", "TFP_Chick_Walk_Regular"))), duck = Moves("Gerak_Bebek", ("Diam", Clip("Duck", "TFP_Duck_01_SwimIdle_01_Regular")), ("Makan", Clip("Duck", "TFP_Duck_01_SwimIdle_02_Regular")), ("Jalan", Clip("Duck", "TFP_Duck_01_Swim_Regular"))),
            goose = Moves("Gerak_Angsa", ("Diam", Clip("Goose", "TFP_Goose_01_Idle_01_Regular")), ("Makan", Clip("Goose", "TFP_Goose_01_Eating_Regular")), ("Jalan", Clip("Goose", "TFP_Goose_01_Walk_Regular"))), goat = Moves("Gerak_Kambing", ("Diam", Clip("Goat", "TFP_Goat_01_Idle_01_Regular")), ("Makan", Clip("Goat", "TFP_Goat_01_Eating_01_Regular")), ("Jalan", Clip("Goat", "TFP_Goat_01_Walk_Regular"))),
            sheep = Moves("Gerak_Domba", ("Diam", Clip("Sheep", "TFP_Sheep_01_Idle_01_Regular")), ("Makan", Clip("Sheep", "TFP_Sheep_01_Eating_01_Regular")), ("Jalan", Clip("Sheep", "TFP_Sheep_01_Walk_Regular"))), dog = Moves("Gerak_Anjing", ("Diam", Clip("Dog", "TFP_Dog_01_SitIdle_01_Regular")), ("Makan", Clip("Dog", "TFP_Dog_01_Idle_01_Regular")), ("Jalan", Clip("Dog", "TFP_Dog_01_Walk_Regular")));
        string Find(string n) => AssetDatabase.FindAssets(n + " t:prefab", new[] { animals.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("/" + n + ".prefab"));
        void Beast(string n, AnimatorController m, Vector2 p, float reach, float speed, float level = -999f, float size = 1f) { var go = level > -100f ? ThingAt(Find(n), InWorld(p, level - Sea), L() * 360f, size) : Thing(Find(n), p, L() * 360f, size, false, 0f); Alive(go, m, reach, speed, new[] { "Diam", "Makan" }, level); herd++; }
        foreach (var (n, x, y) in new[] { ("TFP_Chicken_01A", 1137f, 588f), ("TFP_Chicken_01B", 1146f, 594f), ("TFP_Chicken_01A", 1155f, 587f) }) { string real = AssetDatabase.FindAssets("TFP_Chicken_ t:prefab", new[] { animals.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Select(p => p.Substring(p.LastIndexOf('/') + 1).Replace(".prefab", "")).OrderBy(q => q == n ? 0 : 1).First(); Beast(real, hen, new Vector2(x, y), 1.6f, .55f); }
        string first(string stem) => AssetDatabase.FindAssets(stem + " t:prefab", new[] { animals.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Select(p => p.Substring(p.LastIndexOf('/') + 1).Replace(".prefab", "")).Where(q => q.StartsWith(stem)).OrderBy(q => q).ElementAt(0);
        Beast(first("TFP_Rooster_"), cock, new Vector2(1139f, 595f), 1.1f, .5f); for (int i = 0; i < 4; i++) Beast(first("TFP_Chick_"), chick, new Vector2(1145f + i * 3f, 586f + i % 2 * 4f), 1.1f, .4f);
        foreach (int h in new[] { 0, 4, 5 }) for (int i = 0; i < 2 && !Mine(Homes[h]); i++) { Vector2 p = Homes[h] + new Vector2(h % 2 == 0 ? -13f - i * 4f : 13f + i * 4f, 5f); if (Spot(p, 2f)) Beast(first("TFP_Chicken_"), hen, p, .8f, .5f); }
        for (int i = 0; i < 4; i++) Beast(i % 2 == 0 ? "TFP_Duck_01A" : "TFP_Duck_01C", duck, Pond + new Vector2(-10f + i * 7f, 6f + i % 2 * 6f), 1.7f, .45f, Sea - .02f);
        for (int i = 0; i < 3; i++) Beast(i == 1 ? "TFP_Goose_01A" : "TFP_Duck_01A", i == 1 ? goose : duck, new Vector2(132f + i * 13f, 620f + i % 2 * 9f), 1.6f, .4f, Sea - .02f);
        foreach (var (x, y) in new[] { (500f, 500f), (420f, 700f) }) Beast("TFP_Goose_01A", goose, new Vector2(x, y), .9f, .5f);
        string[] flock = { "TFP_Sheep_01A", "TFP_Sheep_01B", "TFP_Lamb_01A", "TFP_Ram_01A", "TFP_Goat_01A", "TFP_Goat_01B", "TFP_Kid_01A", "TFP_Goat_01C" }; float[] fx = { 1150f, 1166f, 1172f, 1196f, 1268f, 1284f, 1276f, 1296f }, fy = { 672f, 690f, 680f, 660f, 684f, 672f, 696f, 660f }; for (int i = 0; i < flock.Length; i++) { bool small = flock[i].Contains("Lamb") || flock[i].Contains("Kid"); if (small) continue; Beast(flock[i], i < 4 ? sheep : goat, new Vector2(fx[i], fy[i]), 3f, .6f); }
        for (int h = 3; h < Homes.Length; h += 4) { if (Mine(Homes[h])) continue; int side = h % 2 == 0 ? 1 : -1; Vector2 p = Homes[h] + new Vector2(-side * 20f, -5f); if (Spot(p, 1.5f)) Beast(first("TFP_Dog_"), dog, p, .7f, .7f); }

        // The people borrow the player's own way of standing and walking.
        // (The clips inside Player.fbx fit only the player; these two fit every human rig.)
        AnimationClip Human(string file) => AssetDatabase.LoadAllAssetsAtPath(Root + "/mesh/Dummy/PlayerDummy/" + file + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__")); AnimationClip idle = Human("Breathing Idle"), walk = Human("Walking");
        if (idle == null || walk == null) { log.AppendLine("GAGAL orang: tidak ada gerak diam atau jalan"); return; }
        AnimatorController calm = Moves("Gerak_Orang", ("Diam", idle), ("Jalan", walk)); int people = 0;
        void Person(string n, Vector2 p, float turn, float reach, float level, AnimatorController m = null, params string[] rests)
        {
            var go = level > -100f ? ThingAt(Farmpack + "Characters/TFP_" + n + ".prefab", InWorld(p, level), turn, Grown) : Thing(Farmpack + "Characters/TFP_" + n + ".prefab", p, turn, Grown, false, 0f); Alive(go, m != null ? m : calm, reach, 1.15f, rests.Length > 0 ? rests : new[] { "Diam" }, level > -100f ? Sea + level : -999f); if (reach < .1f) { var c = go.AddComponent<CapsuleCollider>(); c.radius = .28f; c.height = 1.7f; c.center = Vector3.up * .85f; } people++;
        }
        Vector2 Behind(float a) => Round2(a, 110f); Person("Female_Gardener_01B", Round2(203f, 106f), 160f, 0f, 4.85f); Person("Male_Worker_01A", Round2(256f, 108f), 180f, 0f, 4.85f); Person("Female_Gardener_02A", Round2(332f, 106f), 190f, 0f, 4.85f);
        Person("Male_Cowboy_01A", Round2(300f, 70f), 10f, 0f, 4.85f); Person("Female_Gardener_03A", Round2(90f, 70f), 40f, 4f, 4.85f); Person("Male_Worker_02B", Round2(180f, 68f), 80f, 4f, 4.85f);
        Person("Male_Worker_03A", new Vector2(985f, 1052f), 180f, 0f, QuayHigh + .02f); Person("Female_Gardener_02C", new Vector2(1036f, 452f), 340f, 1.6f, -999f); Person("Male_Worker_01C", new Vector2(1146f, 452f), 20f, 0f, -999f); Person("Female_Gardener_01C", new Vector2(700f, 700f), 90f, 2.5f, -999f); Person("Male_Cowboy_01B", new Vector2(1212f, 664f), 200f, 3f, -999f); Person("Female_Gardener_03C", new Vector2(1150f, 878f), 170f, 3f, -999f); Person("Male_Beekeeper_01A", new Vector2(926f, 756f), 200f, 1.5f, -999f);

        log.AppendLine($"hewan {herd}, warga {people}");
    }

    // ---- Smoke from the chimneys ----

    static Material smoke;
    static void Smoke(Vector3 at)
    {
        if (smoke == null)
        {
            string dot = Home + "/Asap.asset"; var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(dot); if (picture == null) { picture = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Asap", wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; picture.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - Smooth(.45f, .98f, r))); } picture.Apply(true); AssetDatabase.CreateAsset(picture, dot); }
            string path = Home + "/M_Asap.mat"; smoke = AssetDatabase.LoadAssetAtPath<Material>(path); if (smoke == null) { smoke = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(smoke, path); }
            smoke.SetTexture("_BaseMap", picture); smoke.SetFloat("_Surface", 1f); smoke.SetFloat("_Blend", 0f); smoke.SetFloat("_SrcBlend", 5f); smoke.SetFloat("_DstBlend", 10f); smoke.SetFloat("_ZWrite", 0f); smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); smoke.SetOverrideTag("RenderType", "Transparent"); smoke.renderQueue = 3000; EditorUtility.SetDirty(smoke); AssetDatabase.SaveAssetIfDirty(smoke);
        }
        var go = new GameObject("Asap Cerobong"); go.transform.SetParent(life, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f)); var p = go.AddComponent<ParticleSystem>(); var main = p.main; main.startLifetime = 4.5f; main.startSpeed = .55f; main.startSize = new ParticleSystem.MinMaxCurve(.25f, .45f); main.startColor = new Color(1f, 1f, 1f, .55f); main.maxParticles = 14; main.prewarm = true; main.cullingMode = ParticleSystemCullingMode.Pause; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = p.emission; e.rateOverTime = 2.4f; var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 6f; s.radius = .08f; var size = p.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(1f, 2.6f))); var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(.22f); v.y = new ParticleSystem.MinMaxCurve(0f); v.z = new ParticleSystem.MinMaxCurve(0f);
        var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.8f, .15f), new GradientAlphaKey(0f, 1f) }); c.color = g; go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
    }
}
