using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// "hanya-menu" holding the word "rapi": the eight faces near by and from the game camera, hair while running, a bundle in the hands,
// both hands at the sickle, the axe on a stump and on a log, a fish let go in the pond (rapi_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Neat_()
        {
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            const int Side = 300; int across = 8; var pictures = new List<Color[]>(); var film = new RenderTexture(Side, Side, 24) { antiAliasing = 4 }; var eye = new GameObject("Kamera Uji").AddComponent<Camera>(); eye.CopyFrom(Camera.main); eye.enabled = false; eye.targetTexture = film; eye.orthographic = false; eye.nearClipPlane = .02f; eye.farClipPlane = 400;
            void Render_() { eye.Render(); var before = RenderTexture.active; RenderTexture.active = film; var t = new Texture2D(Side, Side, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Side, Side), 0, 0); RenderTexture.active = before; pictures.Add(t.GetPixels()); Object.Destroy(t); }
            void Take(Vector3 at, float turn, float far, float up) { var way = Quaternion.AngleAxis(turn, Vector3.up) * Me.transform.forward; eye.fieldOfView = 30; eye.transform.position = at + (way + Vector3.up * up).normalized * far; eye.transform.LookAt(at); Render_(); }
            // As the game camera sees it: the same place, only a small part of the picture.
            void Game(Vector3 at, float wide) { var main = Camera.main; eye.transform.position = main.transform.position; eye.transform.LookAt(at); eye.fieldOfView = 2 * Mathf.Atan(wide * .5f / Vector3.Distance(main.transform.position, at)) * Mathf.Rad2Deg; Render_(); }
            void Sheet(string name)
            {
                int down = Mathf.CeilToInt(pictures.Count / (float)across); var sheet = new Texture2D(Side * across, Side * down, TextureFormat.RGB24, false);
                for (int i = 0; i < pictures.Count; i++) sheet.SetPixels(i % across * Side, (down - 1 - i / across) * Side, Side, Side, pictures[i]); sheet.Apply(); File.WriteAllBytes(Path.Combine(Folder, $"rapi_{name}.png"), sheet.EncodeToPNG()); Object.Destroy(sheet); pictures.Clear();
            }
            void Dress(bool girl, int face, string hair) { var parts = CharacterParts.Of(girl); var look = new CharacterLook { made = true, female = girl, headShape = face, eyes = face % 5, brows = face % 5 }; look.top = parts.Find(CharacterSlot.Top, girl ? "gkausgaris" : "ckaus"); look.bottom = parts.Find(CharacterSlot.Bottom, girl ? "gpendekjeans" : "jeans"); look.hair = 1 + parts.Find(CharacterSlot.Hair, hair); PlayerLook.Set(look); }
            Vector3 open = Me.transform.position + Vector3.back * 6.5f; var bar = Me.GetComponent<PlayerToolHotbar>(); var gather = Me.GetComponent<PlayerGatheringTool>(); var status = Me.GetComponent<PlayerStatusSystem>();
            Transform Bone(string n) => Me.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "PlayerModel").bones.First(b => b != null && b.name == "mixamorig:" + n);
            var boys = new[] { "racak", "belah", "ponisamping", "wolf", "cepak", "undercut", "rrapi", "ikal" }; var girls = new[] { "rpanjang", "rlurus", "r8", "r11", "r7", "rtinggi", "r9", "kepangdua" };
            Vector3 Face() => Bone("Head").position + Vector3.up * .11f;

            foreach (bool girl in new[] { false, true })
            {
                for (int i = 0; i < 8; i++) { Dress(girl, i, (girl ? girls : boys)[i]); Stand(open, open + Vector3.back * 3); yield return .12f; Take(Face(), 18, 1.05f, .12f); }
                for (int i = 0; i < 8; i++) { Dress(girl, i, (girl ? girls : boys)[i]); Stand(open, open + Vector3.back * 3); yield return .7f; Game(Me.transform.position + Vector3.up * .95f, 2.3f); }
                Sheet(girl ? "wajah_cewek" : "wajah_cowok");
            }
            Check("wajah terpotret", true);

            // Hair while running.
            foreach (string hair in new[] { "rpanjang", "r11", "rtinggi", "kepangdua" }) { Dress(true, 0, hair); Stand(open, open + Vector3.back * 3); yield return .2f; Me.SetMobileMovement(Vector2.down); yield return .5f; Take(Me.transform.position + Vector3.up * 1.2f, 70, 2.3f, .15f); yield return .15f; Take(Me.transform.position + Vector3.up * 1.2f, 150, 2.3f, .15f); Me.SetMobileMovement(Vector2.zero); yield return .2f; }
            Sheet("lari");

            // What was picked lies in the hands.
            Dress(false, 0, "racak"); var items = AssetDatabase.FindAssets("t:ItemSO").Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).ToList(); var clear = typeof(PlayerGatheringTool).GetMethod("ClearCarry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (string name in new[] { "Grass", "Dry Grass", "Wood", "Tilapia", "Stone" })
            {
                var item = items.FirstOrDefault(i => i.name == name); if (!Check("barang " + name, item != null)) continue; Stand(open, open + Vector3.back * 3); yield return .2f; gather.TryCarry(item, 1); yield return .5f; var thing = Me.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("Carried_"));
                Take(Me.transform.position + Vector3.up * .95f, 40, 2.9f, .15f); Take(Me.transform.position + Vector3.up * .95f, 90, 2.9f, .15f);
                if (Check("   ada di tangan", thing != null)) { var box = thing.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }); float off = new[] { "RightHand", "LeftHand" }.Select(h => Vector3.Distance(box.ClosestPoint(Bone(h).position), Bone(h).position)).Min(); Check("   tangan menyentuh", off < .13f, $"{off:0.000} m"); }
                if (name == "Tilapia") clear.Invoke(gather, null); else { typeof(PlayerGatheringTool).GetMethod("DropCarriedItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gather, null); yield return .3f; Take(Me.transform.position + Me.transform.forward * .6f + Vector3.up * .4f, 60, 3.2f, .5f); foreach (var l in WorldItemPickup.ActivePickups.Where(l => l.name.StartsWith("Pickup_")).ToArray()) Object.Destroy(l.gameObject); } yield return .2f;
            }
            Sheet("bawa");

            // Work: pictures through the stroke.
            IEnumerator Strip(float every, int n, float turn) { float t0 = Time.time; for (int i = 0; i < n; i++) { while (Time.time - t0 < every * i) yield return 0f; Take(Me.transform.position + Vector3.up * .75f + Me.transform.forward * .3f, turn, 3.7f, .2f); } }
            bool Near(Vector3 p, float far, PlayerToolType tool) { status.RestoreStamina(999f); if (!Check(tool + " di tas", Tool(tool))) return false; Stand(South(p, far), p); ToolPointer.DebugPoint = p; return true; }
            var weed = WorldGatherable.Active.Where(w => w != null && w.CanSickle).OrderBy(w => (w.transform.position - (open + Vector3.back * 9)).sqrMagnitude).FirstOrDefault();
            if (Check("rumput ada", weed != null) && Near(weed.transform.position, .9f, PlayerToolType.Sickle)) { yield return .6f; Use(); for (var e = Strip(.075f, 8, 50); e.MoveNext();) yield return e.Current; yield return 1f; }
            var held = Me.GetComponent<PlayerHeldTools>(); var stands = WorldTree.Active.Where(t => t != null && t.GrowthState == TreeGrowthState.Standing && t.GrownEnoughToChop && t.MinimumAxeLevel <= 1).OrderBy(t => t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds.size.y).DefaultIfEmpty(0).Max()).ToList();
            foreach (var tree in new[] { stands.FirstOrDefault(), stands.LastOrDefault() }) if (Check("pohon ada", tree != null))
            {
                Vector3 p = tree.transform.position; 
                for (int i = 0; i < 40 && !tree.IsStump; i++) { tree.Chop(1); yield return .08f; } yield return 1.6f;
                if (Check("jadi tunggul", tree.IsStump)) if (Near(p, Mathf.Max(1f, tree.GetComponent<Collider>().bounds.extents.z + .6f), PlayerToolType.Axe)) { yield return .6f; Use(); float near = 9; for (var e = Strip(.08f, 8, 75); e.MoveNext();) { near = Mathf.Min(near, Vector3.Distance(held.WorkPoint(PlayerToolType.Axe), gather.AxeHitPoint(tree))); yield return e.Current; } Check("   kapak kena tunggul", near < .15f, $"{near:0.00} m"); yield return 1f; }
            }
            var log = WorldGatherable.Active.Where(w => w != null && w.CanAxe).OrderBy(w => (w.transform.position - open).sqrMagnitude).FirstOrDefault();
            if (Check("kayu di bawah ada", log != null)) foreach (float turn in new[] { 75f, 20f }) if (log != null && log.CanAxe && Near(log.transform.position, .9f, PlayerToolType.Axe)) { yield return .6f; Use(); for (var e = Strip(.08f, 8, turn); e.MoveNext();) yield return e.Current; yield return 1f; }
            ToolPointer.DebugPoint = null; Sheet("kerja");

            // A fish in the pond.
            Vector3? pond = null; float best = 1e9f; for (float x = -80; x <= 80; x += 1.5f) for (float z = -80; z <= 80; z += 1.5f) { var p = open + new Vector3(x, 0, z); if (p.x * p.x < 0 || !FishingWaterSurface.TrySample(p, out float top, out var kind) || kind == FishingWaterType.Ocean || kind == FishingWaterType.River || top - FishingWaterSurface.GroundHeight(p) < .35f) continue; float d = (p - open).sqrMagnitude; if (d < best) { best = d; pond = new Vector3(p.x, top, p.z); } }
            var tilapia = items.FirstOrDefault(i => i.name == "Tilapia");
            if (Check("kolam ada", pond != null, pond?.ToString()))
            {
                var at = pond.Value; var put = new[] { PlacedWorldItem.Spawn(tilapia, 1, at + Vector3.up * .5f, Quaternion.identity, true, 0, 34f).GetComponentInChildren<WorldItemPickup>(), WorldGatherable.SpawnLoosePickup(items.FirstOrDefault(i => i.category == ItemCategory.Fish && i.name != "Tilapia"), 1, at + new Vector3(.5f, .1f, .3f), 0, 30f) };
                yield return 1.5f; var was = put.Select(p => p.VisualAnchor.position).ToArray(); var far = new float[2]; bool wet = true; Say("   arah muka " + Bone("Head").forward); float t0 = Time.time; int shots = 0; across = 8;
                while (Time.time - t0 < 9f) { for (int i = 0; i < 2; i++) { var now = put[i].VisualAnchor.position; far[i] += Vector3.Distance(now, was[i]); was[i] = now; wet &= FishingWaterSurface.TrySample(now, out float top, out _) && top > FishingWaterSurface.GroundHeight(now) && now.y <= top + .02f; } if (Time.time - t0 > shots * 1.1f) { shots++; eye.fieldOfView = 40; eye.transform.position = at + new Vector3(0, 5.5f, -4.2f); eye.transform.LookAt(at); Render_(); } yield return 0f; }
                for (int i = 0; i < 2; i++) { Check($"ikan {i + 1} berenang", put[i].GetComponent<SwimmingCatch>() is { Swims: true } && far[i] > 2f, $"{far[i]:0.0} m"); Check("   masih bisa diambil", put[i].IsPickupAvailable); } Check("tetap di air", wet); Check("simpan di tempat dilepas", (put[0].GetComponent<SwimmingCatch>().Home - at).magnitude < 1.5f);
                Sheet("ikan"); Object.Destroy(put[0].VisualAnchor.gameObject); Object.Destroy(put[1].gameObject);
            }
            PlayerLook.Set(null); Object.Destroy(eye.gameObject); film.Release();
            Say($"berhasil {good}, gagal {bad}");
        }
    }
}
