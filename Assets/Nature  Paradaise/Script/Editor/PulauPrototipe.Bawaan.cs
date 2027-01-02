using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// "hanya-menu" holding the word "bawaan": carries one thing after another and takes a picture of each (bawaan.png), and measures how fast tools answer.
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Carry_()
        {
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            var bag = Me.GetComponent<Inventory>(); var bar = Me.GetComponent<InventoryHotbarUI>(); var hand = Me.GetComponent<HeldItemPlacementSystem>(); var tools = Me.GetComponent<PlayerToolHotbar>();
            var items = AssetDatabase.FindAssets("t:ItemSO").Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).ToList();
            const int Side = 300, Across = 7; var pictures = new List<Color[]>(); var film = new RenderTexture(Side, Side, 24); var eye = new GameObject("Kamera Uji").AddComponent<Camera>(); eye.CopyFrom(Camera.main); eye.enabled = false; eye.targetTexture = film; eye.orthographic = false; eye.fieldOfView = 26;
            void Snap(float turn, float far = 3.1f, float high = .95f)
            {
                var way = Quaternion.AngleAxis(turn, Vector3.up) * Me.FacingDirection; var at = Me.transform.position + Vector3.up * high; eye.transform.position = at + way * far + Vector3.up * far * .28f; eye.transform.LookAt(at); eye.Render();
                var before = RenderTexture.active; RenderTexture.active = film; var t = new Texture2D(Side, Side, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, Side, Side), 0, 0); RenderTexture.active = before; pictures.Add(t.GetPixels()); Object.Destroy(t);
            }
            object Call(object on, string name, params object[] with) => on.GetType().GetMethod(name, Any).Invoke(on, with);
            bool Busy(object on) => (bool)on.GetType().GetField("actionBusy", Any).GetValue(on);

            void Swap(ItemSO item, int count) { var old = bag.GetSlot(5); if (old?.item != null) bag.RemoveFromSlot(5, old.count); bag.TrySetSlot(5, item, count); }

            // Open ground, away from the house.
            var start = Me.transform.position; var kept = bag.GetSlot(5); var open = start + Vector3.back * 6.5f; Stand(open, open + Vector3.back * 3); yield return .5f;
            foreach (string name in new[] { "Wood", "Wood Birch", "Bamboo", "Grass", "Stone", "Fish Feed", "Animal Feed", "Wool", "Milk", "Egg", "Melon Seed", "Apple Fruit", "Tilapia", "Watermelon", "Bread", "Vegetable Soup", "Fried Egg", "Livestock Manure", "Corn", "Dry Grass", "Duck Egg" })
            {
                var item = items.FirstOrDefault(i => i.name == name); if (item == null) { Check("barang " + name, false); continue; }
                Swap(item, 3); bar.SelectSlot(5); yield return .55f; Check("dipegang " + name, hand.HeldItem == item && item.worldPrefab != null); Snap(28);
            }
            Swap(items.First(i => i.name == "Wood"), 3); yield return .5f; Snap(90); Snap(180);
            Me.SetMobileMovement(Vector2.down); yield return .6f; Snap(40); yield return .17f; Snap(60); Me.SetMobileMovement(Vector2.zero); yield return .4f;
            Stand(open, open + Vector3.back * 3); yield return .4f; Call(hand, "PlaceSelected", false); yield return .4f; Snap(50); yield return 1.2f;
            var lying = Object.FindObjectsByType<PlacedWorldItem>(FindObjectsSortMode.None).OrderBy(p => (p.transform.position - Me.transform.position).sqrMagnitude).FirstOrDefault(); Snap(50, 4.2f, .5f);
            if (Check("diletakkan", lying != null && (lying.transform.position - Me.transform.position).magnitude < 3)) { float low = lying.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y); Check("rebah di tanah", Mathf.Abs(low - lying.transform.position.y) < .03f, $"{low - lying.transform.position.y:0.000}"); Object.Destroy(lying.gameObject); }

            // Back in the bag, also when the bag is full.
            int many = bag.GetCount(items.First(i => i.name == "Wood")); Call(hand, "StoreSelected"); Check("simpan ke tas", bag.GetSlot(5)?.item == null && bag.GetCount(items.First(i => i.name == "Wood")) == many, many + " kayu");

            // How long from the click to the end of the work?
            if (Tool(PlayerToolType.Sickle))
            {
                var weed = WorldGatherable.Active.Where(w => w != null && w.CanSickle).OrderBy(w => (w.transform.position - Me.transform.position).sqrMagnitude).FirstOrDefault(); if (weed != null) { var p = weed.transform.position; Stand(p + Vector3.forward * .9f, p); }
                yield return .6f; var gather = Me.GetComponent<PlayerGatheringTool>(); ToolPointer.DebugPoint = weed != null ? weed.transform.position : Me.transform.position + Me.transform.forward; var clicked = typeof(PlayerToolHotbar).GetField("clickedAt", Any);
                float t0 = Time.time; Use(); while (!Busy(gather) && Time.time - t0 < 2) yield return 0f; float began = Time.time - t0; yield return .3f; clicked.SetValue(tools, Time.unscaledTime); int swings = 1; bool was = true; float end = 0;
                while (Time.time - t0 < 2.5f) { bool now = Busy(gather); if (was && !now && end == 0) end = Time.time - t0; if (!was && now) swings++; was = now; yield return 0f; }
                Check("sabit cepat", began < .1f && end > 0 && end < .8f, $"mulai {began:0.00} d, selesai {end:0.00} d"); Check("klik saat mengayun tidak hilang", swings == 2, swings + " ayunan"); ToolPointer.DebugPoint = null;
            }
            {
                Stand(open, open + Vector3.back * 3); yield return .4f; var goal = Me.transform.position + Vector3.back * 3; bool there = false; float t0 = Time.time; PlayerToolApproach.For(Me).Begin(Me, () => goal, .7f, () => there = true, () => true);
                bool shot = false; while (!there && Time.time - t0 < 4) { if (!shot && Time.time - t0 > .35f) { shot = true; Snap(60); } yield return 0f; } Check("lari ke sasaran 3 m", there && Time.time - t0 < 1.2f, $"{Time.time - t0:0.00} d");
            }
            Check("gerak tubuh kembali normal", Mathf.Approximately(Me.CharacterAnimator.speed, 1f), Me.CharacterAnimator.speed.ToString("0.00"));
            if (kept?.item != null) Swap(kept.item, kept.count);

            int down = Mathf.CeilToInt(pictures.Count / (float)Across); var sheet = new Texture2D(Side * Across, Side * down, TextureFormat.RGB24, false);
            for (int i = 0; i < pictures.Count; i++) sheet.SetPixels(i % Across * Side, (down - 1 - i / Across) * Side, Side, Side, pictures[i]);
            sheet.Apply(); File.WriteAllBytes(Path.Combine(Folder, "bawaan.png"), sheet.EncodeToPNG()); Object.Destroy(sheet); Object.Destroy(eye.gameObject); film.Release();
            Say($"berhasil {good}, gagal {bad}");
        }
    }
}
