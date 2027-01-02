using System.IO;
using UnityEditor;
using UnityEngine;

// "request-cekkaki" in Temp/WaterPreview: enters Play mode, lets the player stand still and walk, and writes
// cekkaki.txt with how far the feet (bones and soles) are from the ground under them. Leaves Play mode.
[InitializeOnLoad]
internal static class PlayerGroundCheck
{
    const string Key = "PlayerGroundCheck.Start";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static PlayerGroundCheck() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekkaki");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekkaki.txt"), "");
                SessionState.SetFloat(Key, 0f);
                SessionState.SetInt(Key + ".step", 0);
                SessionState.SetBool(Key + ".notif", false);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.EraseFloat(Key);
            return;
        }
        // Already in Play (the user is playing): measure in place and stay in Play.
        if (File.Exists(request) && SessionState.GetFloat(Key, -1f) != 0f)
        {
            File.Delete(request);
            File.WriteAllText(Path.Combine(Folder, "cekkaki.txt"), "");
            Measure("saat main");
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "cekkaki.png"));
            Log("DONE");
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); return; }
        float t = (float)(EditorApplication.timeSinceStartup - start);
        int step = SessionState.GetInt(Key + ".step", 0);
        if (step == 0 && t > 7.4f && !SessionState.GetBool(Key + ".notif", false))
        {
            // Shows the item-gained result (e.g. wood icon ×1) so the screenshot captures its look.
            SessionState.SetBool(Key + ".notif", true);
            var inv = Object.FindFirstObjectByType<Inventory>();
            var items = Resources.FindObjectsOfTypeAll<ItemSO>();
            // Every wood kind goes into the bag (so tas.png shows their icons); two of them also raise a pickup notice.
            var woods = System.Array.FindAll(items, i => i.countsAs != null);
            System.Array.Sort(woods, (a, b) => string.CompareOrdinal(a.itemName, b.itemName));
            if (inv != null)
                foreach (var w in woods) inv.Add(w, 5);
            if (inv != null && woods.Length > 1) { GameplayInfoPanel.NotifyItem(inv, woods[0], 1); GameplayInfoPanel.NotifyItem(inv, woods[woods.Length - 1], 3); }
        }
        if (step == 0 && t > 8f) { Measure("diam"); ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "cekkaki.png")); SessionState.SetInt(Key + ".step", 1); }
        else if (step == 1 && t > 9f)
        {
            Measure("diam 2");
            var blobRenderer = GameObject.Find("Player Contact Shadow")?.GetComponent<Renderer>();
            if (blobRenderer != null) { Log($"  shader {blobRenderer.sharedMaterial.shader.name}, visible {blobRenderer.isVisible}"); blobRenderer.enabled = false; }
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "cekkaki_tanpa.png"));
            var bag = Object.FindFirstObjectByType<InventoryUI>();
            bag?.ToggleInventory();
            SessionState.SetInt(Key + ".step", 2);
        }
        else if (step == 2 && t > 10f)
        {
            var bag = Object.FindFirstObjectByType<InventoryUI>();
            bag?.SetHoveredSlot(9, true);
            SessionState.SetInt(Key + ".step", 3);
        }
        else if (step == 3 && t > 10.6f) { ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "tas.png")); SessionState.SetInt(Key + ".step", 4); }
        else if (step == 4 && t > 11.5f)
        {
            Log("DONE");
            SessionState.SetFloat(Key, 1f);
            SessionState.SetInt(Key + ".step", 99);
            EditorApplication.ExitPlaymode();
        }
    }

    static void Measure(string label)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) { Log("tidak ada player"); return; }
        var cc = player.GetComponent<CharacterController>();
        Vector3 p = player.transform.position;
        float ground = Ground(p);
        Log($"[{label}] root y {p.y:F3}, tanah {ground:F3}, root-tanah {p.y - ground:F3}");
        if (cc != null)
        {
            float bottom = player.transform.TransformPoint(cc.center).y - cc.height * .5f * player.transform.lossyScale.y;
            Log($"  capsule bawah {bottom:F3} (selisih {bottom - ground:F3}), skin {cc.skinWidth}, grounded {cc.isGrounded}, scale {player.transform.lossyScale.y:F3}");
        }
        foreach (var r in player.GetComponentsInChildren<Renderer>())
            if (r is SkinnedMeshRenderer && r.enabled)
                Log($"  mesh {r.name}: bawah {r.bounds.min.y:F3} (selisih {r.bounds.min.y - ground:F3})");
        var grounding = player.GetComponent<PlayerFootGrounding>();
        Log($"  grounding aktif {(grounding != null && grounding.enabled)}");
        var blob = GameObject.Find("Player Contact Shadow");
        Log($"  bayangan kontak {(blob != null ? blob.activeInHierarchy + " @ " + blob.transform.position.ToString("F2") : "tidak ada")}");
        var animator = player.GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            Log($"  animator {animator.name} local {animator.transform.localPosition:F3} scale {animator.transform.lossyScale.y:F3} applyRoot {animator.applyRootMotion}");
            foreach (var bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                Transform b = animator.GetBoneTransform(bone);
                if (b != null) Log($"  {bone}: y {b.position.y:F3} (selisih {b.position.y - Ground(b.position):F3})");
            }
            Log($"  sole L {animator.leftFeetBottomHeight:F3}, R {animator.rightFeetBottomHeight:F3}, humanScale {animator.humanScale:F3}");
        }
    }

    static float Ground(Vector3 at)
    {
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(at + Vector3.up * 2f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<PlayerController>() == null && hit.point.y > best) best = hit.point.y;
        return best;
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekkaki.txt"), line + "\n");
}
