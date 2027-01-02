using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

// "hanya-menu" holding the word "karakter": dresses the player in every piece, works and walks in them and takes pictures (karakter_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Parts_()
        {
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            const int Side = 380, Across = 7; var pictures = new List<Color[]>(); var film = new RenderTexture(Side, Side, 24) { antiAliasing = 4 }; var eye = new GameObject("Kamera Uji").AddComponent<Camera>(); eye.CopyFrom(Camera.main); eye.enabled = false; eye.targetTexture = film; eye.orthographic = false; eye.fieldOfView = 30; eye.nearClipPlane = .05f; eye.farClipPlane = 400;
            void Snap(float turn, float far = 4f, float high = .9f, float up = .12f)
            {
                var way = Quaternion.AngleAxis(turn, Vector3.up) * Me.FacingDirection; var at = Me.transform.position + Vector3.up * high; eye.transform.position = at + way * far + Vector3.up * far * up; eye.transform.LookAt(at); eye.Render();
                var before = RenderTexture.active; RenderTexture.active = film; var t = new Texture2D(Side, Side, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Side, Side), 0, 0); RenderTexture.active = before; pictures.Add(t.GetPixels()); Object.Destroy(t);
            }
            void Sheet(string name)
            {
                int down = Mathf.CeilToInt(pictures.Count / (float)Across); var sheet = new Texture2D(Side * Across, Side * down, TextureFormat.RGB24, false);
                for (int i = 0; i < pictures.Count; i++) sheet.SetPixels(i % Across * Side, (down - 1 - i / Across) * Side, Side, Side, pictures[i]); sheet.Apply(); File.WriteAllBytes(Path.Combine(Folder, $"karakter_{name}.png"), sheet.EncodeToPNG()); Object.Destroy(sheet); pictures.Clear();
            }
            var open = Me.transform.position + Vector3.back * 6.5f; var body = Me.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "PlayerModel"); Me.GetComponent<InventoryHotbarUI>().SelectSlot(9); float size = Me.CharacterAnimator.transform.localScale.y;
            // How far the limbs travel while something is done: a frozen figure scores nothing.
            var limbs = new[] { "LeftFoot", "RightFoot", "LeftHand", "RightHand" }.Select(n => body.bones.First(b => b != null && b.name == "mixamorig:" + n)).ToArray(); var reach = new Bounds[4]; float Travel() => reach.Max(b => b.size.magnitude);
            IEnumerator Watch(float time) { for (int i = 0; i < 4; i++) reach[i] = new Bounds(Me.transform.InverseTransformPoint(limbs[i].position), Vector3.zero); for (float t = 0; t < time; t += Time.deltaTime) { yield return null; for (int i = 0; i < 4; i++) reach[i].Encapsulate(Me.transform.InverseTransformPoint(limbs[i].position)); } }
            foreach (bool female in new[] { false, true })
            {
                string who = female ? "cewek" : "cowok"; var parts = CharacterParts.Of(female); if (!Check("bahan " + who, parts != null && parts.Options(CharacterSlot.Hair).Length == 10 && parts.Options(CharacterSlot.Top).Length == 15 && parts.Options(CharacterSlot.Bottom).Length == (female ? 15 : 10))) continue;
                var look = new CharacterLook { made = true, female = female }; Stand(open, open + Vector3.back * 3); yield return .5f; { var held = Me.GetComponent<PlayerHeldTools>(); var bar = Me.GetComponent<PlayerToolHotbar>(); string Near() => string.Join(", ", Me.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r is MeshRenderer).Select(r => r.transform.parent.name + "/" + r.name)); string first = Near(); bar.SelectTool(PlayerToolType.None); yield return .4f; Check("tangan kosong", held.ActiveVisual == null, $"kotak 10: {first} | dikosongkan: {Near()}"); } var clock = System.Diagnostics.Stopwatch.StartNew(); PlayerLook.Set(look); Check("sekali pakai " + who, clock.ElapsedMilliseconds < 400, clock.ElapsedMilliseconds + " ms"); var outfit = Me.GetComponentInChildren<CharacterOutfit>(); Check("badan lama tersembunyi", outfit != null && !body.enabled);
                for (int i = 0; i < 15; i++) { look.top = i; look.bag = 1 + i % 2; look.bottom = i % parts.Options(CharacterSlot.Bottom).Length; look.hair = 1 + i % 10; look.eyes = look.brows = i % 5; PlayerLook.Set(look); yield return .12f; Snap(i % 3 == 2 ? 150 : 22); }
                float face = outfit.Body.bones.First(b => b != null && b.name == "mixamorig:Head").position.y - Me.transform.position.y + .1f; for (int i = 0; i < 6; i++) { look.hair = 1 + i; look.eyes = look.brows = i % 5; look.hairColor = Color.HSVToRGB(i * .15f, .6f, .5f); PlayerLook.Set(look); yield return .12f; Snap(18, 1.25f, face, .03f); } look.hairColor = new CharacterLook().hairColor;
                Sheet(who + "_baju");
                // Moving: walking, running, working, sitting builds, and hair that swings.
                look.top = parts.Find(CharacterSlot.Top, female ? "gblussailor" : "kemeja"); look.bottom = parts.Find(CharacterSlot.Bottom, female ? "gplisket" : "jeans"); look.hair = 1 + parts.Find(CharacterSlot.Hair, female ? "rlurus" : "gondrong"); PlayerLook.Set(look); Me.SetMobileMovement(Vector2.down); yield return .5f; for (int i = 0; i < 4; i++) { Snap(i % 2 == 0 ? 70 : 150); yield return .13f; } for (var e = Watch(.8f); e.MoveNext();) yield return e.Current; Check("kaki bergerak saat jalan " + who, Travel() > .25f, $"{Travel():0.00} m, {Me.CurrentMode}"); Stand(open, open + Vector3.back * 3); Me.SetMobileMovement(Vector2.down); Me.SetMobileSprint(true); yield return .4f; for (int i = 0; i < 4; i++) { Snap(i % 2 == 0 ? 80 : 20); yield return .11f; } for (var e = Watch(.7f); e.MoveNext();) yield return e.Current; Check("kaki bergerak saat lari " + who, Travel() > .35f && Me.CurrentMode == PlayerController.MovementMode.Sprint, $"{Travel():0.00} m, {Me.CurrentMode}"); Me.SetMobileSprint(false); Me.SetMobileMovement(Vector2.zero); yield return .5f;
                foreach (var tool in new[] { PlayerToolType.Hoe, PlayerToolType.Axe, PlayerToolType.WateringCan })
                {
                    Stand(open, open + Vector3.back * 3); yield return .3f; if (!Check("alat " + tool, Tool(tool))) continue; yield return .4f; var a = Me.CharacterAnimator; int id = Animator.StringToHash(tool switch { PlayerToolType.Hoe => "Hoeing", PlayerToolType.Axe => "Chopping Tree", _ => "Watering Plant" }); if (a.HasState(0, id)) a.CrossFadeInFixedTime(id, .08f, 0); for (var e = Watch(.45f); e.MoveNext();) yield return e.Current; float swung = Travel(); Snap(50); for (var e = Watch(.5f); e.MoveNext();) yield return e.Current; Snap(50); Check("tangan bergerak: " + tool + " " + who, Mathf.Max(swung, Travel()) > .2f, $"{Mathf.Max(swung, Travel()):0.00} m"); yield return .8f;
                }
                Me.GetComponent<InventoryHotbarUI>().SelectSlot(9); Stand(open, open + Vector3.back * 3); yield return .6f;
                foreach (var (w, h, m, s, p, c, b) in new[] { (1f, 0f, 0f, 0f, 0f, 0f, 0f), (-1f, 0f, 0f, 0f, 0f, 0f, 0f), (0f, 1f, 1f, 1f, 0f, 0f, 0f), (0f, -1f, 0f, 0f, 0f, 0f, 0f), (0f, 0f, 0f, 0f, 1f, 1f, 1f), (.5f, 0f, 0f, -1f, 1f, 1f, 1f), (0f, 0f, 0f, 0f, -1f, -1f, -1f) }) { look.weight = w; look.height = h; look.muscle = m; look.shoulders = s; look.hips = p; look.chest = c; look.seat = b; PlayerLook.Set(look); yield return .15f; Snap(h == 0 && p != 0 ? 80 : 22); }
                Check("tinggi " + who, Mathf.Abs(Me.CharacterAnimator.transform.localScale.y / size - look.Scale) < .01f); look.weight = look.height = look.muscle = look.shoulders = look.hips = look.chest = look.seat = 0;
                // Skin alone, and do the soles stay on the ground?
                look.top = look.bottom = 0; look.shoes = 0; PlayerLook.Set(look); yield return .2f; Snap(22); look.shoes = 1; PlayerLook.Set(look); yield return .8f; var baked = new Mesh(); body.BakeMesh(baked, true); float old = baked.vertices.Min(q => body.transform.TransformPoint(q).y); var shoe = outfit[CharacterSlot.Shoes]; shoe.BakeMesh(baked, true); float low = baked.vertices.Min(q => shoe.transform.TransformPoint(q).y); Check("sol setinggi yang lama " + who, Mathf.Abs(low - old) < .04f, $"{low - old:0.000} m"); Object.Destroy(baked);
                Sheet(who + "_gerak");
            }
            var saved = JsonUtility.FromJson<SaveManager.SaveData>(JsonUtility.ToJson(new SaveManager.SaveData { look = PlayerLook.Current })); Check("tersimpan", saved.look.made && saved.look.female); Check("simpanan lama tanpa karakter", !JsonUtility.FromJson<SaveManager.SaveData>("{\"gold\":5}").look.made);
            PlayerLook.Set(null); yield return .3f; Check("karakter lama kembali", body.enabled && Me.GetComponentInChildren<CharacterOutfit>() == null && Mathf.Abs(Me.CharacterAnimator.transform.localScale.y - size) < .0001f); Object.Destroy(eye.gameObject); film.Release();
        }
    }
}
