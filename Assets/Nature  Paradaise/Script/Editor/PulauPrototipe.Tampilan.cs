using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

// "hanya-menu" holding the word "tampilan": opens every screen of the game once and takes a picture of each (lihat_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Looks_()
        {
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            bool map = SaveManager.Instance != null; var bag = Me.GetComponent<Inventory>(); int taken = 0;
            void Photo(string name) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder, (map ? "lihat_peta_" : "lihat_") + name + ".png")); taken++; }
            T One<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            object Do(object on, Type type, string name, params object[] with)
            {
                var m = type.GetMethods(Any).FirstOrDefault(x => x.Name == name && x.GetParameters().Length == with.Length && x.GetParameters().Select((p, i) => with[i] == null || p.ParameterType.IsInstanceOfType(with[i])).All(k => k));
                if (m == null) throw new Exception($"tidak ada {type.Name}.{name}"); return m.Invoke(on, with);
            }
            bool Try(string name, Action act) { try { act(); return true; } catch (Exception e) { Check(name, false, (e.InnerException ?? e).Message.Split('\n')[0]); return false; } }

            // The cards beside things, with the sentence each kind of thing asks for.
            Check("huruf bulat", GameLook.Font != null && GameLook.Font.name.StartsWith("Fredoka"));
            var said = PromptWords.Read("Tekan E untuk tidur"); Check("kalimat lama terbaca", said.actions.Count == 1 && said.actions[0].key == "E" && said.actions[0].action == "tidur");
            var spot = new GameObject("Contoh aset").transform; spot.position = Me.transform.position + Me.transform.forward * 1.6f; spot.gameObject.AddComponent<BoxCollider>().enabled = false;
            var asks = new[] { ("cabut", "E: cabut"), ("duduk", "E: duduk"), ("hewan", "Sapi\nG: sikat | E lalu WASD: dorong | F: beri makan | I: lihat keadaan"), ("peti", "E: menjual hasil panen — 3 barang, 1.250 G"), ("kunci", "Kulkas terkunci\nButuh Rumah Lv.2") };
            yield return 1f;
            foreach (var (name, text) in asks)
            {
                bool on = true; IEnumerator Ask() { while (on) { WorldInteractionPrompt.Request(spot, spot, text, .01f, 1f); yield return null; } }
                Me.GetComponent<PlayerController>().StartCoroutine(Ask());
                float until = Time.unscaledTime + .8f; bool shot = false, seen = false;
                while (Time.unscaledTime < until) { seen |= WorldInteractionPrompt.IsDisplayedFor(spot); if (!shot && Time.unscaledTime > until - .35f) { Photo("petunjuk_" + name); shot = true; } yield return 0f; }
                on = false; Check("petunjuk " + name, seen); yield return .1f;
            }
            Object.Destroy(spot.gameObject);

            // Something in the bag.
            var items = Resources.LoadAll<ItemSO>("").Concat(AssetDatabase.FindAssets("t:ItemSO").Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g)))).Where(i => i != null && i.icon != null && i.CanSellAtMarket).Distinct().Take(14).ToArray();
            for (int i = 0; i < items.Length; i++) bag.TrySetSlot(bag.HotbarSlotCount + i, items[i], 1 + i % 5);
            yield return .3f; Photo("hud"); yield return .4f;

            IEnumerator Show(string name, Action open, Func<bool> isOpen, Action close, Action more = null)
            {
                if (!Try("buka " + name, open)) yield break;
                yield return .7f; if (more != null) { Try("   isi " + name, more); yield return .3f; }
                bool ok = isOpen(); Photo(name); yield return .35f; Check("tampilan " + name, ok);
                Try("   tutup " + name, close); yield return .35f;
            }
            Component Built(string type) => Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name == type);
            void Shut(string type) { var c = Built(type); if (c == null) return; var how = c.GetType().GetMethods(Any).FirstOrDefault(m => m.Name is "Close" or "Dispose" && m.GetParameters().Length == 0); if (how == null) throw new Exception("tidak bisa ditutup"); how.Invoke(c, null); }
            T Some<T>() where T : Component { var found = One<T>(); if (found != null) return found; try { return new GameObject("Contoh " + typeof(T).Name).AddComponent<T>(); } catch { return null; } }
            IEnumerator Panel(string name, string type, Object on, Type opener, string method, object[] with, Action more = null) =>
                on == null ? Missing(name) : Show(name, () => Do(null, opener, method, with), () => Built(type) != null, () => Shut(type), more);
            IEnumerator Missing(string name) { Say("   tidak ada di peta ini: " + name); yield break; }

            var inv = One<InventoryUI>();
            if (inv != null) { for (var e = Show("tas", () => inv.ToggleInventory(), () => inv.IsOpen, () => inv.ToggleInventory(), () =>
            {
                // Drag, drop, divide: what the bag could do before.
                int a = bag.HotbarSlotCount + 1, b = Enumerable.Range(bag.HotbarSlotCount, bag.Capacity - bag.HotbarSlotCount).Last(i => bag.GetSlot(i)?.item == null); var thing = bag.GetSlot(a).item; int had = bag.GetSlot(a).count;
                var at = new PointerEventData(EventSystem.current) { position = new Vector2(300, 300) };
                inv.BeginSlotDrag(a, at); inv.UpdateSlotDrag(at); inv.DropOnSlot(b); inv.EndSlotDrag(); Check("   seret di tas", bag.GetSlot(b)?.item == thing && bag.GetSlot(b).count == had && bag.GetSlot(a)?.item == null);
                inv.BeginSlotDrag(b, at); inv.DropOnSlot(a); inv.EndSlotDrag(); Do(inv, typeof(InventoryUI), "OnSlotClicked", a); int before = bag.UsedSlots; Do(inv, typeof(InventoryUI), "SplitSelected"); Check("   bagi dua", had < 2 || bag.UsedSlots == before + 1, had + " buah");
                inv.SetHoveredSlot(bag.HotbarSlotCount + 3, true);
            }); e.MoveNext();) yield return e.Current;
              for (var e = Show("tas_ikan", () => { inv.ToggleInventory(); typeof(InventoryUI).GetField("filter", Any).SetValue(inv, 3); Do(inv, typeof(InventoryUI), "Refresh"); }, () => inv.IsOpen, () => { typeof(InventoryUI).GetField("filter", Any).SetValue(inv, 0); Do(inv, typeof(InventoryUI), "Refresh"); inv.ToggleInventory(); }); e.MoveNext();) yield return e.Current;
              for (var e = Show("tas_buang", () => { inv.ToggleInventory(); Do(inv, typeof(InventoryUI), "OnSlotClicked", bag.HotbarSlotCount + 2); Do(inv, typeof(InventoryUI), "RequestDiscard"); }, () => inv.IsOpen, () => inv.ToggleInventory()); e.MoveNext();) yield return e.Current; }
            // Puts one thing in and takes it out again.
            void InOut(string name)
            {
                var ui = StorageChestUI.Instance; int Have() => Enumerable.Range(0, bag.Capacity).Sum(i => bag.GetSlot(i)?.item != null ? bag.GetSlot(i).count : 0);
                int all = Have(), at = (int)typeof(StorageChestUI).GetField("bagIndex", Any).GetValue(ui); var what = bag.GetSlot(at)?.item; bool side = (bool)typeof(StorageChestUI).GetField("storageSelected", Any).GetValue(ui);
                if (side || what == null) { Say("   " + name + ": tidak ada yang bisa dipindah"); return; }
                ui.Transfer(false); int then = Have(); Check("   simpan " + name, then == all - 1, what.itemName);
                int inside = Enumerable.Range(0, 400).FirstOrDefault(i => (Do(ui, typeof(StorageChestUI), "Stored", i) as ItemStack)?.item == what); ui.Select(true, inside); ui.Transfer(true); Check("   ambil " + name, Have() == all);
                ui.Select(false, at); ui.Transfer(false); ui.ChangeQuantity(1);
            }
            {
                var hand = Me.GetComponent<HeldItemPlacementSystem>(); var bar = Me.GetComponent<InventoryHotbarUI>(); int sum() => bag.slots.Sum(s => s?.count ?? 0);
                int from = Enumerable.Range(bag.HotbarSlotCount, bag.Capacity - bag.HotbarSlotCount).First(i => bag.GetSlot(i)?.item != null && bag.GetSlot(i).item.canDropToWorld && bag.GetSlot(i).item.equippedTool == PlayerToolType.None && bag.GetSlot(i).count > 1);
                int was0 = bar.SelectedIndex; bag.SwapSlots(5, from); Do(bar, typeof(InventoryHotbarUI), "SelectSlot", 5); yield return .8f; Photo("pegang"); yield return .4f;
                var held = bag.GetSlot(5); var thing = held?.item; int all = sum(), many = bag.GetCount(thing); Do(hand, typeof(HeldItemPlacementSystem), "StoreSelected");
                Check("simpan ke tas", bag.GetSlot(5)?.item == null && sum() == all && bag.GetCount(thing) == many, thing?.itemName);
                int back = Enumerable.Range(bag.HotbarSlotCount, bag.Capacity - bag.HotbarSlotCount).First(i => bag.GetSlot(i)?.item == thing); bag.SwapSlots(5, back);
                for (int i = bag.HotbarSlotCount; i < bag.Capacity; i++) if (bag.GetSlot(i)?.item == null) bag.TrySetSlot(i, thing, 1, 1); int full = bag.GetSlot(5).count; Do(hand, typeof(HeldItemPlacementSystem), "StoreSelected"); Check("tas penuh: tetap di tangan", bag.GetSlot(5)?.count == full);
                for (int i = bag.HotbarSlotCount; i < bag.Capacity; i++) if (bag.GetSlot(i)?.item == thing && bag.GetSlot(i).qualityStars == 1) bag.RemoveFromSlot(i, 1); bag.SwapSlots(5, from); Do(bar, typeof(InventoryHotbarUI), "SelectSlot", was0); yield return .3f;
            }
            var bin = One<ShippingBin>(); int sell = Enumerable.Range(0, bag.Capacity).FirstOrDefault(i => bag.GetSlot(i)?.item != null && bag.GetSlot(i).item.CanSellAtMarket);
            for (var e = Panel("petijual", "ShippingBinUI", bin, typeof(ShippingBinUI), "Show", new object[] { bin, bag }, () => { var ui = ShippingBinUI.Instance; Do(ui, typeof(ShippingBinUI), "Select", sell); int had = bag.slots.Sum(s => s?.count ?? 0), lay = bin.Listings.Count; Do(ui, typeof(ShippingBinUI), "Move", false); Check("   jual lewat peti", bin.Listings.Count == lay + 1 && bag.slots.Sum(s => s?.count ?? 0) == had - 1); Do(ui, typeof(ShippingBinUI), "PickLine", 0); Do(ui, typeof(ShippingBinUI), "Move", false); Check("   ambil lagi dari peti", bin.Listings.Count == lay && bag.slots.Sum(s => s?.count ?? 0) == had); Do(ui, typeof(ShippingBinUI), "Select", sell); Do(ui, typeof(ShippingBinUI), "Move", false); var egg = Enumerable.Range(0, bag.Capacity).FirstOrDefault(i => bag.GetSlot(i)?.item != null && bag.GetSlot(i).item.CanSellAtMarket && bag.GetSlot(i).count > 3); Do(ui, typeof(ShippingBinUI), "Select", egg); Do(ui, typeof(ShippingBinUI), "ChangeQuantity", 2); }); e.MoveNext();) yield return e.Current;
            var whistle = Me.GetComponent<PlayerWhistle>(); var pet = Object.FindObjectsByType<PersonalAnimal>(FindObjectsSortMode.None).OrderByDescending(p => p.IsTamed).FirstOrDefault();
            if (whistle != null) { for (var e = Show("panggil", () => { typeof(PlayerWhistle).GetField("byTouch", Any).SetValue(whistle, true); Do(whistle, typeof(PlayerWhistle), "OpenWheel"); }, () => PlayerWhistle.IsWheelOpen, () => { typeof(PlayerWhistle).GetField("byTouch", Any).SetValue(whistle, false); Do(whistle, typeof(PlayerWhistle), "CloseWheel"); }); e.MoveNext();) yield return e.Current; }
            for (var e = Panel("perintah", "CompanionCommandPanel", pet, typeof(CompanionCommandPanel), "Show", new object[] { pet, Me.GetComponent<PlayerController>() }); e.MoveNext();) yield return e.Current;
            var stove = Some<KitchenSet>(); var house = PlayerHouseController.Instance; var rank = typeof(PlayerHouseController).GetField("currentLevel", Any); object was = house != null && rank != null ? rank.GetValue(house) : null; if (was != null) rank.SetValue(house, 3);
            for (var e = Panel("dapur", "KitchenUI", stove, typeof(KitchenUI), "Show", new object[] { stove }, () => KitchenUI.Instance.SelectRecipe(3)); e.MoveNext();) yield return e.Current;
            var chest = Some<HouseStorageChest>(); if (chest != null && chest.PlayerInventory == null) typeof(HouseStorageChest).GetField("inventory", Any)?.SetValue(chest, bag); for (var e = Panel("petisimpan", "StorageChestUI", chest, typeof(StorageChestUI), "Show", new object[] { chest }, () => InOut("peti")); e.MoveNext();) yield return e.Current;
            var rack = Some<ToolStorageChest>(); for (var e = Panel("rakalat", "StorageChestUI", rack, typeof(StorageChestUI), "Show", new object[] { rack }, () => InOut("rak")); e.MoveNext();) yield return e.Current;
            { var dish = Resources.LoadAll<ItemSO>("").Concat(AssetDatabase.FindAssets("t:ItemSO").Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g)))).FirstOrDefault(i => i != null && i.icon != null && i.CanStoreInRefrigerator); int free = Enumerable.Range(0, bag.Capacity).First(i => bag.GetSlot(i)?.item == null); if (dish != null) bag.TrySetSlot(free, dish, 4); }
            var fridge = Some<Refrigerator>(); for (var e = Panel("kulkas", "StorageChestUI", fridge, typeof(StorageChestUI), "Show", new object[] { fridge }, () => InOut("kulkas")); e.MoveNext();) yield return e.Current;
            if (was != null) rank.SetValue(house, was);
            var mail = One<Mailbox>(); for (var e = Panel("surat", "MailboxUI", mail, typeof(MailboxUI), "Show", new object[] { mail, bag }); e.MoveNext();) yield return e.Current;
            var tv = Some<WeatherForecastTV>(); for (var e = Panel("cuaca", "WeatherForecastTVUI", tv, typeof(WeatherForecastTVUI), "Show", new object[] { tv }); e.MoveNext();) yield return e.Current;
            var bell = Some<AnimalBellStation>(); for (var e = Panel("lonceng", "AnimalBellUI", bell, typeof(AnimalBellUI), "Show", new object[] { bell }); e.MoveNext();) yield return e.Current;
            var pond = Some<FishPond>(); for (var e = Panel("kolam", "FishPondUI", pond, typeof(FishPondUI), "Show", new object[] { pond }); e.MoveNext();) yield return e.Current;
            var maker = One<FeedMaker>(); for (var e = Panel("pakan", "FeedMakerUI", maker, typeof(FeedMakerUI), "Show", new object[] { maker, bag }); e.MoveNext();) yield return e.Current;
            var manure = Some<FertilizerProcessor>(); for (var e = Panel("pupuk", "FertilizerMakerUI", manure, typeof(FertilizerMakerUI), "Show", new object[] { manure, bag }); e.MoveNext();) yield return e.Current;
            var life = Me.GetComponent<PlayerLifeCycle>(); for (var e = Panel("tidur", "BedRestMenu", life, typeof(BedRestMenu), "Show", new object[] { life, null, null }); e.MoveNext();) yield return e.Current;
            var shop = Object.FindObjectsByType<ShopFront>(FindObjectsSortMode.None).FirstOrDefault(s => s.isActiveAndEnabled);
            // The island has no shop: one from the store shelf of the project.
            GameObject borrowed = null; if (shop == null) { var made = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("01_Crops_Shop t:prefab").First())); borrowed = Object.Instantiate(made, Me.transform.position + Vector3.right * 400f, Quaternion.identity); shop = borrowed.GetComponentsInChildren<ShopFront>(true).FirstOrDefault(s => s.catalog != null); yield return .3f; }
            for (var e = shop == null ? Missing("toko") : Show("toko", () => shop.Open(), () => shop.IsOpen, () => shop.Close(), () => { shop.SelectProduct(2); shop.SetQuantity(3); Check("   jumlah toko", shop.Quantity >= 1 && shop.SelectedIndex == Mathf.Min(2, shop.Products.Count - 1), shop.Products.Count + " barang"); }); e.MoveNext();) yield return e.Current;
            if (shop != null) { for (var e = Show("toko_lain", () => { shop.Open(); shop.SelectTab(1); }, () => shop.IsOpen, () => shop.Close()); e.MoveNext();) yield return e.Current; }
            if (borrowed != null) Object.Destroy(borrowed);
            var stand = Some<MarketStand>(); for (var e = stand == null ? Missing("lapak") : Show("lapak", () => (stand.GetComponent<MarketStandUI>() ?? stand.gameObject.AddComponent<MarketStandUI>()).Show(stand), () => Built("MarketStandUI") != null, () => stand.GetComponent<MarketStandUI>().Hide()); e.MoveNext();) yield return e.Current;
            foreach (var (pic, prefab) in new[] { ("pandaibesi", "04_Blacksmith_Shop"), ("tokokayu", "05_Lumber_Store") })
            {
                var made = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets(prefab + " t:prefab").First())), Me.transform.position + Vector3.right * 420f, Quaternion.identity); yield return .3f;
                var front = made.GetComponentInChildren<UpgradeShopFront>(true); for (var e = Show(pic, () => front.Open(), () => UpgradeShopFront.Active == front, () => front.Close()); e.MoveNext();) yield return e.Current; Object.Destroy(made);
            }
            var quests = One<QuestJournalUI>(); for (var e = quests == null ? Missing("misi") : Show("misi", () => quests.SetOpen(true), () => true, () => quests.SetOpen(false)); e.MoveNext();) yield return e.Current;
            var world = One<WorldMapUI>(); for (var e = world == null ? Missing("peta") : Show("peta", () => world.SetOpen(true), () => WorldMapUI.IsOpen, () => world.SetOpen(false)); e.MoveNext();) yield return e.Current;
            var me = Me.GetComponent<PlayerController>(); for (var e = Show("bukuikan", () => FishCollectionBook.ToggleCurrent(me), () => FishCollectionBook.IsOpen, () => FishCollectionBook.ToggleCurrent(me)); e.MoveNext();) yield return e.Current;
            var market = One<MarketplaceUI>(); GameObject sheet() => (GameObject)typeof(MarketplaceUI).GetField("overlay", Any).GetValue(market);
            for (var e = market == null ? Missing("pasar") : Show("pasar", () => { sheet().SetActive(true); Do(market, typeof(MarketplaceUI), "ShowTab", typeof(MarketplaceUI).GetField("tab", Any).GetValue(market)); }, () => sheet().activeInHierarchy, () => sheet().SetActive(false)); e.MoveNext();) yield return e.Current;
            for (var e = Show("simpanan", () => SaveSlotMenu.Show(SaveSlotMenuMode.Save, _ => { }), () => SaveSlotMenu.IsOpen, () => SaveSlotMenu.Instance?.Close()); e.MoveNext();) yield return e.Current;
            for (var e = Show("muat", () => SaveSlotMenu.Show(SaveSlotMenuMode.Load, _ => { }), () => SaveSlotMenu.IsOpen, () => SaveSlotMenu.Instance?.Close()); e.MoveNext();) yield return e.Current;
            foreach (var modal in Object.FindObjectsByType<DataDrivenModal>(FindObjectsSortMode.None).GroupBy(m => m.GetType()).Select(g => g.First()).ToArray())
            { var m = modal; for (var e = Show(m.GetType().Name.ToLower(), () => m.Open(), () => m.IsOpen, () => m.Close()); e.MoveNext();) yield return e.Current; }
            Check("gambar diambil", taken > 10, taken + " gambar");
        }
    }
}
