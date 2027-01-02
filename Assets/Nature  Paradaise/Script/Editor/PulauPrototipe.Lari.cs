using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// "request-lari" in Temp/WaterPreview: runs over the farm for some seconds and measures, frame by frame, how steady the picture is.
// Writes lari.txt (what it means) and lari.csv (every frame).
internal static partial class PulauPrototipe
{
    [InitializeOnLoad]
    static class RunTest
    {
        const string Key = "PulauPrototipe.Lari"; static double begun; static int leg = -1; static double legEnd;
        static readonly List<(int leg, float dt, Vector3 me, Vector3 body, Vector3 eye, float turn, float size)> frames = new();
        static readonly (Vector2 from, Vector2 way, string name)[] Legs = { (new(200, 338), Vector2.right, "jalan utara ladang, ke timur"), (new(445, 380), Vector2.down, "jalan timur ladang, ke selatan"), (new(420, 420), new(-.7f, -.7f), "menyeberang tanah ladang"), (new(372, 700), Vector2.left, "jalan di luar pagar") };
        static Transform hips; static int offs;
        static RunTest() => EditorApplication.update += Tick;

        static void Tick()
        {
            string request = Path.Combine(Folder, "request-lari");
            if (!EditorApplication.isPlaying)
            {
                if (!SessionState.GetBool(Key, false) && SessionState.GetBool(Key + ".First", false) && !EditorApplication.isPlayingOrWillChangePlaymode) { EditorSceneManager.playModeStartScene = null; SessionState.SetBool(Key + ".First", false); }
                leg = -1; begun = 0; if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                File.Delete(request); File.Delete(Path.Combine(Folder, "lari.txt")); EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath); SessionState.SetBool(Key, true); SessionState.SetBool(Key + ".First", true); EditorApplication.EnterPlaymode(); return;
            }
            if (!SessionState.GetBool(Key, false)) return; double now = EditorApplication.timeSinceStartup; if (begun == 0) begun = now; if (now < begun + 9) return;
            var me = UnityEngine.Object.FindFirstObjectByType<PlayerController>(); if (me == null) return;
            if (leg < 0) { frames.Clear(); RenderPipelineManager.beginCameraRendering += Seen; var a = me.GetComponentInChildren<Animator>(); hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null; TimeManager.Instance?.SetClockSameDay(10); }
            if (now > legEnd)
            {
                leg++; if (leg >= Legs.Length) { Done(me); return; }
                legEnd = now + 4.5; var body = me.GetComponent<CharacterController>(); body.enabled = false; { Vector3 to = InWorld(Legs[leg].from, FarmHigh); if (Physics.Raycast(to + Vector3.up * 3f, Vector3.down, out var ground, 9f, ~(1 << 4), QueryTriggerInteraction.Ignore)) to = ground.point; me.transform.position = to + Vector3.up * .1f; } body.enabled = true; UnityEngine.Object.FindFirstObjectByType<TopDownCameraFollow>().SetTarget(me.transform); me.GetComponent<PlayerStatusSystem>()?.RestoreStamina(999f);
            }
            var capsule = me.GetComponent<CharacterController>(); if (!capsule.enabled) { capsule.enabled = true; offs++; }
            me.SetMobileMovement(Legs[leg].way); me.SetMobileSprint(true);
        }

        static void Seen(ScriptableRenderContext _, Camera c)
        {
            if (leg < 0 || leg >= Legs.Length || c != Camera.main) return; var me = UnityEngine.Object.FindFirstObjectByType<PlayerController>(); if (me == null) return;
            frames.Add((leg, Time.deltaTime, me.transform.position, hips != null ? hips.position : me.transform.position, c.transform.position, c.transform.eulerAngles.x, c.orthographicSize));
        }

        static void Done(PlayerController me)
        {
            RenderPipelineManager.beginCameraRendering -= Seen; me.SetMobileMovement(Vector2.zero); me.SetMobileSprint(false); var lines = new List<string>(); var view = Camera.main.transform;
            for (int i = 0; i < Legs.Length; i++)
            {
                var f = frames.Where(x => x.leg == i).Skip(25).ToList(); if (f.Count < 30) { lines.Add($"GAGAL {Legs[i].name}: {f.Count} gambar"); continue; }
                // On the screen: x to the right, y up, in metres. A steady camera keeps the player at one place and glides at an even speed.
                Vector2 On(Vector3 v) => new(Vector3.Dot(v, view.right), Vector3.Dot(v, view.up)); var place = f.Select(x => On(x.body - x.eye)).ToList(); var speed = Enumerable.Range(1, f.Count - 1).Select(k => On(f[k].eye - f[k - 1].eye) / Mathf.Max(.0001f, f[k].dt)).ToList(); var own = Enumerable.Range(1, f.Count - 1).Select(k => On(f[k].me - f[k - 1].me) / Mathf.Max(.0001f, f[k].dt)).ToList();
                float Spread(IEnumerable<float> l) { var a = l.ToArray(); float m = a.Average(); return Mathf.Sqrt(a.Average(q => (q - m) * (q - m))); } float Jerk(List<Vector2> l) => Enumerable.Range(1, l.Count - 1).Average(k => (l[k] - l[k - 1]).magnitude); int Turns(List<Vector2> l) { int n = 0; for (int k = 2; k < l.Count; k++) if ((l[k].y - l[k - 1].y) * (l[k - 1].y - l[k - 2].y) < 0f && Mathf.Abs(l[k].y - l[k - 1].y) > .15f) n++; return n; }
                lines.Add($"{Legs[i].name}: {f.Count} gambar, {1f / f.Average(x => x.dt):0} per detik (terlama {f.Max(x => x.dt) * 1000f:0} ms); kamera {speed.Average(v => v.magnitude):0.00} m/s, sentakan {Jerk(speed):0.000}, bolak-balik tegak {Turns(speed)}; pemain {own.Average(v => v.magnitude):0.00} m/s, sentakan {Jerk(own):0.000}, bolak-balik {Turns(own)}; geser di layar mendatar {Spread(place.Select(p => p.x)):0.000} tegak {Spread(place.Select(p => p.y)):0.000} m; tinggi tanah {f.Min(x => x.me.y):0.00}-{f.Max(x => x.me.y):0.00}; ukuran {f.Min(x => x.size):0.00}-{f.Max(x => x.size):0.00}; sudut {f.Min(x => x.turn):0.0}-{f.Max(x => x.turn):0.0}");
            }
            File.WriteAllLines(Path.Combine(Folder, "lari.csv"), frames.Select(x => FormattableString.Invariant($"{x.leg},{x.dt:0.0000},{x.me.x:0.0000},{x.me.y:0.0000},{x.me.z:0.0000},{x.body.y:0.0000},{x.eye.x:0.0000},{x.eye.y:0.0000},{x.eye.z:0.0000}"))); lines.Add($"   badan dimatikan {offs} kali; aktif {me.gameObject.activeInHierarchy}, induk {me.transform.parent}, menunggang {me.IsRiding}, kecepatan {me.PlanarVelocity}, banyak {UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length}"); lines.Add($"   terkunci {me.IsMovementLocked}, jalan {me.enabled}, menu {GameplayPauseMenu.BlocksGameplayInput}, waktu {Time.timeScale}, badan {me.GetComponent<CharacterController>().enabled}, kunci: {string.Join(", ", ((System.Collections.IEnumerable)typeof(PlayerController).GetField("movementLocks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(me)).Cast<object>())}"); lines.Add("DONE"); File.WriteAllLines(Path.Combine(Folder, "lari.txt"), lines); leg = -1; SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
        }
    }
}
