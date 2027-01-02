using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

// "hanya-menu" holding the word "alat": every tool carried and at work, on the old body and on both new ones (alat_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Tools_()
        {
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            const int Side = 300, Across = 6; var pictures = new List<Color[]>(); var film = new RenderTexture(Side, Side, 24) { antiAliasing = 4 }; var eye = new GameObject("Kamera Uji").AddComponent<Camera>(); eye.CopyFrom(Camera.main); eye.enabled = false; eye.targetTexture = film; eye.orthographic = false; eye.fieldOfView = 30; eye.nearClipPlane = .02f; eye.farClipPlane = 400;
            void Take(Vector3 at, float turn, float far, float up)
            {
                var way = Quaternion.AngleAxis(turn, Vector3.up) * Me.transform.forward; eye.transform.position = at + (way + Vector3.up * up).normalized * far; eye.transform.LookAt(at); eye.Render();
                var before = RenderTexture.active; RenderTexture.active = film; var t = new Texture2D(Side, Side, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Side, Side), 0, 0); RenderTexture.active = before; pictures.Add(t.GetPixels()); Object.Destroy(t);
            }
            void Sheet(string name)
            {
                int down = Mathf.CeilToInt(pictures.Count / (float)Across); var sheet = new Texture2D(Side * Across, Side * down, TextureFormat.RGB24, false);
                for (int i = 0; i < pictures.Count; i++) sheet.SetPixels(i % Across * Side, (down - 1 - i / Across) * Side, Side, Side, pictures[i]); sheet.Apply(); File.WriteAllBytes(Path.Combine(Folder, $"alat_{name}.png"), sheet.EncodeToPNG()); Object.Destroy(sheet); pictures.Clear();
            }
            var open = Me.transform.position + Vector3.back * 6.5f; var body = Me.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "PlayerModel"); var bar = Me.GetComponent<PlayerToolHotbar>(); var held = Me.GetComponent<PlayerHeldTools>(); var rig = Me.CharacterAnimator; Transform Bone(string n) => body.bones.First(b => b != null && b.name == "mixamorig:" + n); Transform right = Bone("RightHand"), left = Bone("LeftHand"), rk = Bone("RightHandMiddle1"), lk = Bone("LeftHandMiddle1");
            var sets = new (string name, (PlayerToolType tool, string state, float a, float b)[] tools)[]
            {
                ("kerja", new[] { (PlayerToolType.Hoe, "Hoeing", .25f, .5f), (PlayerToolType.Axe, "Chopping Tree", .25f, .5f), (PlayerToolType.Hammer, "Hammering Rock", .25f, .5f), (PlayerToolType.Sickle, "Sickle", .3f, .55f), (PlayerToolType.WateringCan, "Watering Plant", .3f, .5f), (PlayerToolType.Pitchfork, "Scoop Manure", .25f, .5f) }),
                ("lain", new[] { (PlayerToolType.Shears, "", 0f, 0f), (PlayerToolType.Milker, "", 0f, 0f), (PlayerToolType.Flashlight, "", 0f, 0f), (PlayerToolType.Bow, "", 0f, 0f), (PlayerToolType.Slingshot, "", 0f, 0f), (PlayerToolType.Spear, "", 0f, 0f) })
            };
            foreach (string who in new[] { "lama", "cowok", "cewek" })
            {
                if (who == "lama") PlayerLook.Set(null); else { var parts = CharacterParts.Of(who == "cewek"); var look = new CharacterLook { made = true, female = who == "cewek" }; look.top = parts.Find(CharacterSlot.Top, who == "cewek" ? "gkausgaris" : "ckaus"); look.bottom = parts.Find(CharacterSlot.Bottom, who == "cewek" ? "gpendekjeans" : "jeans"); look.hair = 1 + parts.Find(CharacterSlot.Hair, who == "cewek" ? "r12" : "rrapi"); PlayerLook.Set(look); }
                foreach (var (name, tools) in sets)
                {
                    foreach (var (tool, state, a, b) in tools)
                    {
                        Stand(open, open + Vector3.back * 3); rig.speed = 1; rig.Play("Locomotion", 0, 0); bar.SelectTool(tool); yield return .35f; var mid = Me.transform.position + Vector3.up * .85f; Vector3 Palm(Transform h, Transform k) => Vector3.Lerp(h.position, k.position, .75f);
                        { var g = held.RightGrasp; var h = g?.Held; Say($"   {who} {tool} dibawa: gagang {(h?.found == true ? $"jari-jari {h.Value.radius:0.000} arah {h.Value.along} tengah {h.Value.middle}" : "TIDAK KETEMU")}, putar tangan {g?.Turned:0}, renggang {g?.Gap:0.000}"); var shape = held.ActiveVisual; if (who == "cowok" && shape != null && tool is PlayerToolType.Axe or PlayerToolType.Hammer) { var en = held.Catalog.Find(tool); var d = new Vector3(.05f, -.5f, .85f).normalized; var hand0 = Quaternion.Inverse(Me.transform.rotation) * shape.transform.rotation * Quaternion.Inverse(Quaternion.Euler(en.carryHandEuler)); Say($"   SUDUT {tool} {(Quaternion.Inverse(hand0) * Quaternion.LookRotation(d, Vector3.ProjectOnPlane(Vector3.down, d))).eulerAngles:0.00}"); } }
                        Take(mid, 40, 3.9f, .12f); Take(Palm(right, rk), 60, .95f, .3f); int id = Animator.StringToHash(state);
                        if (state != "" && rig.HasState(0, id))
                        {
                            foreach (float at in new[] { a, b }) { rig.speed = 0; rig.Play(id, 0, at); yield return .08f; Take(mid, 50, 3.9f, .12f); Take((Palm(right, rk) + Palm(left, lk)) * .5f, 50, 1.25f, .25f); }
                            // Is the handle where the two palms are?
                            var model = held.ActiveVisual; if (model != null) { var entry = held.Catalog.Find(tool); float l = entry.twoHandsDuringAction ? Vector3.Distance(Palm(left, lk), model.transform.TransformPoint(entry.secondHandGrip)) : 0; Say($"   {who} {tool} dipakai: kanan putar {held.RightGrasp.Turned:0} renggang {held.RightGrasp.Gap:0.000}, kiri putar {held.LeftGrasp.Turned:0} renggang {held.LeftGrasp.Gap:0.000} jari-jari {held.LeftGrasp.Held.radius:0.000}"); }
                            rig.speed = 1; rig.Play("Locomotion", 0, 0); yield return .1f;
                        }
                        else { Take(mid, -40, 3.9f, .12f); Take(Palm(right, rk), -30, .95f, .3f); Take(Palm(left, lk), 20, .95f, .2f); Take(mid, 160, 3.9f, .2f); }
                    }
                    Sheet(who + "_" + name);
                }
                {
                    rig.speed = 1; rig.Play("Locomotion", 0, 0);
                    foreach (var tool in new[] { PlayerToolType.Bow, PlayerToolType.Slingshot, PlayerToolType.Spear })
                    {
                        Stand(open, open + Vector3.back * 3); bar.SelectTool(tool); yield return .3f; HuntingWeapons.DebugTarget = Me.transform.position + Me.transform.forward * 9 + Vector3.up; HuntingWeapons.DebugHold = true; HuntingWeapons.DebugFree = true; yield return 1.3f;
                        var mid = Me.transform.position + Vector3.up * .95f; Take(mid, 60, 3.9f, .12f); Take(Vector3.Lerp(right.position, rk.position, .75f), 80, .95f, .2f); Take(Vector3.Lerp(left.position, lk.position, .75f), 60, .95f, .2f); Say("   " + who + " " + HuntingWeapons.DebugReport); HuntingWeapons.DebugHold = false; yield return .6f; HuntingWeapons.DebugTarget = null; HuntingWeapons.DebugFree = false;
                    }
                    foreach (var tool in new[] { PlayerToolType.Hoe, PlayerToolType.Axe, PlayerToolType.WateringCan, PlayerToolType.Hammer, PlayerToolType.Sickle, PlayerToolType.Pitchfork, PlayerToolType.Milker, PlayerToolType.FishingRod })
                    {
                        Stand(open, open + Vector3.back * 3); bar.SelectTool(tool); Me.SetMobileMovement(Vector2.down); yield return .45f; Take(Me.transform.position + Vector3.up * .85f, 60, 3.9f, .12f); yield return .25f; Take(Me.transform.position + Vector3.up * .85f, -40, 3.9f, .12f); Me.SetMobileMovement(Vector2.zero); yield return .15f;
                    }
                    Sheet(who + "_bidik");
                }
            }
            Check("semua alat terpotret", true); rig.speed = 1; PlayerLook.Set(null); Object.Destroy(eye.gameObject); film.Release();
        }
    }
}
