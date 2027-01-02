using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The counter where the house is made larger (Lv.1 to 5) and where furniture is sold, on two separate pages.</summary>
[DisallowMultipleComponent]
public sealed class HouseShop : MonoBehaviour
{
    public static HouseShop Active { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() => Active = null;

    static readonly string[] Titles = { "Rumah Awal", "Perluasan Teras", "Dua Lantai", "Balkon Depan", "Rumah Dua Lantai Luas" };
    static readonly string[] About = { "Rumah kayu satu lantai dengan teras depan.", "Teras lebih luas dan tempat kayu bakar di kiri.", "Lantai kedua penuh dengan dua jendela.", "Balkon di lantai dua dan teras lebih luas.", "Sayap samping baru dan balkon lebih lebar." };

    [Tooltip("One picture of the house per level.")] public List<Texture2D> pictures = new();
    [SerializeField, Min(.5f)] float reach = 2.6f;

    GameObject screen; RawImage picture; TMP_Text title, about, needs, money, notice; Button order, housePage, roomPage; readonly List<Button> rows = new();
    PlayerController player; Inventory bag; bool rooms, cursor; CursorLockMode locked; int chosen, opened; string said = "";

    public bool IsOpen => Active == this;
    public bool ShowsFurniture => rooms;
    PlayerHouseController House => PlayerHouseController.Instance;

    void Update()
    {
        if (IsOpen)
        {
            if (Time.frameCount == opened) return; if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) Choose(chosen - 1); if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) Choose(chosen + 1); if (Input.GetKeyDown(KeyCode.Tab)) Page(!rooms); if (Input.GetKeyDown(KeyCode.Return) && order.interactable) Order(); return;
        }
        if (Active != null || ShopFront.IsAnyOpen || MarketStand.IsAnyOpen || GameplayPauseMenu.BlocksGameplayInput) return;
        if (player == null) player = FindFirstObjectByType<PlayerController>(); if (player == null || player.IsMovementLocked) return; float far = Vector3.Distance(player.transform.position, transform.position); if (far > reach) return;
        WorldInteractionPrompt.Request(this, transform, "E: belanja di Toko Bangunan", far, 1.6f, Open); if (PlayerInteractionTarget.PressPrompt(this, transform, KeyCode.E)) Open();
    }

    public void Open()
    {
        if (!Application.isPlaying || Active != null || GameplayPauseMenu.BlocksGameplayInput) return; player = FindFirstObjectByType<PlayerController>(); bag = player != null ? player.GetComponent<Inventory>() : null; if (screen == null) Build();
        Active = this; opened = Time.frameCount; player?.AcquireMovementLock(this); TimeManager.Instance?.AcquirePause(this); WorldInteractionPrompt.AcquireSuppression(this); cursor = Cursor.visible; locked = Cursor.lockState; Cursor.visible = true; Cursor.lockState = CursorLockMode.None; screen.SetActive(true); Page(false); GameplayInput.ConsumeCurrentFrame();
    }
    public void Close()
    {
        if (screen != null) screen.SetActive(false); if (Active != this) return; Active = null; player?.ReleaseMovementLock(this); TimeManager.Instance?.ReleasePause(this); WorldInteractionPrompt.ReleaseSuppression(this); Cursor.visible = cursor; Cursor.lockState = locked; GameplayInput.ConsumeCurrentFrame();
    }
    void OnDisable() => Close();
    void OnDestroy() { if (screen != null) Destroy(screen); }

    public void Page(bool furniture) { rooms = furniture; said = ""; chosen = rooms || House == null ? 0 : Mathf.Min(House.CurrentLevel, 4); Refresh(); }
    public void Choose(int row) { int n = rooms ? HouseFurnishing.All.Count : 5; chosen = (row + n) % n; said = ""; Refresh(); }
    public bool Order()
    {
        bool done; string reason;
        if (rooms) { var set = HouseFurnishing.All[chosen]; done = HouseFurnishing.TryBuy(set.id, out reason); said = done ? set.name + " sudah ditaruh di rumah." : reason; }
        else if (House == null || chosen != House.CurrentLevel) { done = false; said = "Level ini belum bisa dipesan"; }
        else { done = House.TryStartNextUpgrade(out reason); said = done ? "" : reason; if (done) { Close(); return true; } }
        Refresh(); GameplayInput.ConsumeCurrentFrame(); return done;
    }

    void Build()
    {
        screen = new GameObject("Toko_Rumah_UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); var canvas = screen.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 660; var scale = screen.GetComponent<CanvasScaler>(); scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scale.referenceResolution = new Vector2(1920, 1080); scale.matchWidthOrHeight = .5f;
        var dim = CommerceUIStyle.Panel("Latar", screen.transform, 0, 0, 1, 1, new Color(.025f, .045f, .05f, .72f)); GameplayHUDStyle.FullScreenBackground(dim); dim.raycastTarget = true; var safe = CommerceUIStyle.Rect("SafeArea", screen.transform, 0, 0, 1, 1); safe.gameObject.AddComponent<SafeAreaFitter>(); var p = CommerceUIStyle.Panel("Toko", safe, .14f, .1f, .72f, .8f, CommerceUIStyle.Ink).transform;
        CommerceUIStyle.Label("Judul", p, "TOKO BANGUNAN", 32, .035f, .9f, .4f, .065f, true); money = CommerceUIStyle.Label("Uang", p, "", 26, .5f, .9f, .28f, .065f, true); money.color = CommerceUIStyle.Gold; money.alignment = TextAlignmentOptions.Right; CommerceUIStyle.Button("Tutup", p, "Tutup", .82f, .905f, .145f, .06f).onClick.AddListener(Close);
        housePage = CommerceUIStyle.Button("Halaman Rumah", p, "Rumah", .035f, .815f, .175f, .065f); housePage.onClick.AddListener(() => Page(false)); roomPage = CommerceUIStyle.Button("Halaman Interior", p, "Isi Rumah", .22f, .815f, .175f, .065f); roomPage.onClick.AddListener(() => Page(true));
        for (int i = 0; i < 7; i++) { int n = i; var b = CommerceUIStyle.Button("Baris " + i, p, "", .035f, .705f - i * .102f, .36f, .092f); b.onClick.AddListener(() => Choose(n)); var t = b.GetComponentInChildren<TMP_Text>(); t.alignment = TextAlignmentOptions.Left; t.richText = true; t.fontSize = 24; t.margin = new Vector4(18, 0, 12, 0); rows.Add(b); }
        CommerceUIStyle.Panel("Rincian", p, .42f, .045f, .545f, .835f, CommerceUIStyle.Surface); picture = CommerceUIStyle.Rect("Gambar", p, .44f, .45f, .505f, .405f).gameObject.AddComponent<RawImage>(); picture.raycastTarget = false;
        title = CommerceUIStyle.Label("Nama", p, "", 30, .445f, .375f, .5f, .06f, true); about = CommerceUIStyle.Label("Tentang", p, "", 25, .445f, .3f, .5f, .07f); needs = CommerceUIStyle.Label("Biaya", p, "", 24, .445f, .135f, .3f, .165f); needs.alignment = TextAlignmentOptions.TopLeft; needs.richText = true; notice = CommerceUIStyle.Label("Pesan", p, "", 23, .445f, .065f, .29f, .06f);
        order = CommerceUIStyle.Button("Pesan Sekarang", p, "", .745f, .07f, .2f, .085f, true); order.onClick.AddListener(() => Order());
    }

    void Refresh()
    {
        if (screen == null) return; int gold = ScoreManager.Instance != null ? ScoreManager.Instance.points : 0, level = House != null ? House.CurrentLevel : 1; money.text = $"{gold:N0} G"; CommerceUIStyle.Selection(housePage, !rooms); CommerceUIStyle.Selection(roomPage, rooms); string stop;
        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < (rooms ? HouseFurnishing.All.Count : 5); rows[i].gameObject.SetActive(used); if (!used) continue; CommerceUIStyle.Selection(rows[i], i == chosen); string state;
            if (rooms) { var s = HouseFurnishing.All[i]; state = House != null && House.Owns(s.id) ? "<color=#A8D4AC>Sudah dimiliki</color>" : !ProgressionRequirementSettings.MeetsHouseLevel(level, s.houseLevel) ? $"<color=#E7A6A0>Rumah level {s.houseLevel}</color>" : $"<color=#EFC061>{s.price:N0} G</color>"; Row(i, s.name, state); }
            else { state = i + 1 < level ? "<color=#A8D4AC>Selesai</color>" : i + 1 == level ? "<color=#A8D4AC>Rumahmu sekarang</color>" : i == level ? House != null && House.IsUnderConstruction ? "<color=#EFC061>Sedang dikerjakan</color>" : "<color=#EFC061>Bisa dipesan</color>" : "Terkunci"; Row(i, $"Lv.{i + 1}  {Titles[i]}", state); }
        }
        var photo = !rooms && chosen < pictures.Count ? pictures[chosen] : null; picture.gameObject.SetActive(photo != null); picture.texture = photo; picture.uvRect = new Rect(0f, .02f, 1f, .96f);
        Place(title, photo != null ? .375f : .78f, .06f); Place(about, photo != null ? .3f : .66f, photo != null ? .07f : .11f); Place(needs, photo != null ? .135f : .42f, photo != null ? .165f : .22f);
        if (rooms)
        {
            var s = HouseFurnishing.All[chosen]; stop = HouseFurnishing.Obstacle(s); title.text = s.name; about.text = s.about; needs.text = $"<color=#EFC061>Harga   {s.price:N0} G</color>\nButuh rumah level {s.houseLevel}\nDibeli sekali, tetap ada setelah rumah naik level."; Word("Beli");
        }
        else
        {
            var next = House != null && House.Definition != null ? House.Definition.GetLevel(chosen + 1) : null; title.text = $"Level {chosen + 1}: {Titles[chosen]}"; about.text = About[chosen] + (chosen >= level ? " Isi rumah dijual terpisah." : ""); Word("Bangun"); stop = chosen + 1 <= level ? "Sudah dibangun" : chosen > level ? $"Bangun level {chosen} dulu" : House == null ? "Rumah belum tersedia" : null; var text = new System.Text.StringBuilder();
            if (next != null && chosen >= level) { foreach (var cost in BuildingCostUtility.Aggregate(next)) { int own = bag != null ? bag.GetCount(cost.Key) : 0; text.Append(own >= cost.Value ? "<color=#A8D4AC>" : "<color=#E7A6A0>").Append($"{cost.Key.itemName}   {own}/{cost.Value}</color>\n"); } text.Append($"<color=#EFC061>Biaya   {next.goldCost:N0} G</color>\nWaktu   {next.constructionDays} hari"); if (next.requiredVillageLevel > 0) text.Append($"\nDesa level {next.requiredVillageLevel}"); }
            needs.text = text.ToString(); if (stop == null) { if (House.IsUnderConstruction) stop = "Rumah sedang dikerjakan"; else if (!BuildingCostUtility.CanAfford(next, bag, out string why)) stop = why; }
        }
        order.interactable = stop == null; notice.text = said != "" ? said : stop ?? "Siap dipesan"; notice.color = stop == null || rooms && said.EndsWith("rumah.") ? new Color(.65f, .82f, .68f) : new Color(.91f, .65f, .61f);
        void Row(int i, string name, string state) => rows[i].GetComponentInChildren<TMP_Text>().text = $"<b>{name}</b>\n<size=80%>{state}</size>"; void Word(string word) => order.GetComponentInChildren<TMP_Text>().text = word; void Place(TMP_Text t, float y, float h) { var r = (RectTransform)t.transform; r.anchorMin = new Vector2(r.anchorMin.x, y); r.anchorMax = new Vector2(r.anchorMax.x, y + h); }
    }
}
