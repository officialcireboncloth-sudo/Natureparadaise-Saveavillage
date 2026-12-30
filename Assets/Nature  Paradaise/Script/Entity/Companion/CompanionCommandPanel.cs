using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shared PC/touch companion commands, using the existing companion state and riding system.
/// Drawn in the Nature Connect look (cream paper, Noto Sans, no outlines) as a compact card on the left.
/// </summary>
[DisallowMultipleComponent]
public sealed class CompanionCommandPanel : MonoBehaviour
{
    const float W = 400f, Pad = 20f, RowH = 52f, RowGap = 8f;
    static readonly Color Coral = new(.90f, .45f, .36f, 1f);

    static CompanionCommandPanel instance;
    public static bool IsOpen => instance != null && instance.open;
    PersonalAnimal companion;
    PlayerController player;
    CompanionCommandTheme theme;
    bool ownsTheme, open, oldCursor;
    CursorLockMode oldLock;
    GameObject canvasObject, oldSelection;
    RectTransform safe, panel, heartFill, healthFill;
    TMP_Text title, status, affection, health, treatLabel, footer, closeGuide;
    ConnectStyle.ButtonParts treat, release;
    TMP_Text releaseLabel;
    bool releaseAsked;
    Image foodArt;
    ItemSO foodShown;
    Image statusDot;
    Button mountButton;
    readonly List<Button> commands = new();
    readonly List<ConnectStyle.ButtonParts> commandParts = new();
    readonly List<GameObject> indicators = new();
    HUDManager hud;
    GameplayPauseMenu pauseMenu;
    Canvas mapCanvas;
    bool mapWasVisible;
    int openedFrame;

    /// <summary>Opens the selected tame companion; the same panel is used by world mouse, keyboard and touch prompts.</summary>
    public static void Show(PersonalAnimal selected, PlayerController selectedPlayer)
    {
        if (selected == null || !selected.isActiveAndEnabled || !selected.IsTamed || selected.IsMounted || selectedPlayer == null ||
            instance != null || WorldInteractionPrompt.IsSuppressed || GameplayPauseMenu.BlocksGameplayInput || selectedPlayer.IsMovementLocked) return;
        instance = new GameObject("CompanionCommandPanel_Runtime").AddComponent<CompanionCommandPanel>();
        instance.Open(selected, selectedPlayer);
    }

    void Open(PersonalAnimal selected, PlayerController selectedPlayer)
    {
        companion = selected; player = selectedPlayer;
        theme = Resources.Load<CompanionCommandTheme>("UI/CompanionCommandTheme");
        if (theme == null) { theme = ScriptableObject.CreateInstance<CompanionCommandTheme>(); ownsTheme = true; }
        open = true; openedFrame = Time.frameCount;
        oldCursor = Cursor.visible; oldLock = Cursor.lockState;
        oldSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        player.AcquireMovementLock(this); TimeManager.Instance?.AcquirePause(this); WorldInteractionPrompt.AcquireSuppression(this);
        Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        Build(); Refresh(); Fit();
        hud = FindFirstObjectByType<HUDManager>(); hud?.SetModalContextVisible(true);
        pauseMenu = FindFirstObjectByType<GameplayPauseMenu>(); pauseMenu?.SetModalContextVisible(true);
        mapCanvas = FindFirstObjectByType<WorldMapUI>()?.GetComponent<Canvas>();
        if (mapCanvas != null) { mapWasVisible = mapCanvas.enabled; mapCanvas.enabled = false; }
        GameplayInput.ConsumeCurrentFrame();
    }

    void Build()
    {
        canvasObject = ConnectStyle.Canvas(null, "CompanionCommandsCanvas", 470).gameObject;
        if (EventSystem.current == null) new GameObject("EventSystem_Companion", typeof(EventSystem), typeof(StandaloneInputModule));
        var shield = ConnectStyle.Stretch("Input Shield", canvasObject.transform).gameObject.AddComponent<Image>();
        shield.color = new Color(0, 0, 0, .06f); shield.raycastTarget = true;
        safe = ConnectStyle.Stretch("SafeArea", canvasObject.transform); safe.gameObject.AddComponent<SafeAreaFitter>();

        bool horse = companion.Species == CompanionSpecies.Horse;
        bool guard = companion.CanGuard, wild = companion.IsWildPet;
        float rowsTop = guard ? 226f : 170f;
        float rowsEnd = rowsTop + 3 * (RowH + RowGap) + (horse || guard ? RowH + RowGap : 0) + (wild ? RowH + RowGap : 0);
        float height = rowsEnd + 74f;

        panel = GameplayHUDStyle.Rect("Companion Panel", safe, new Vector2(0, .5f), new Vector2(0, .5f));
        panel.pivot = new Vector2(0, .5f);
        panel.sizeDelta = new Vector2(W, height);
        var shadow = ConnectStyle.Stretch("Shadow", panel);
        shadow.offsetMin = new Vector2(-3, -9); shadow.offsetMax = new Vector2(3, -1);
        ConnectStyle.Fill(shadow, new Color(.04f, .07f, .02f, .24f), 26);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", panel), ConnectStyle.Paper, 24).raycastTarget = true;

        // Header: species tile, name, status with a coloured dot, close.
        var tile = ConnectStyle.Px("Species Tile", panel, Pad, Pad, 56, 56);
        ConnectStyle.Fill(tile, ConnectStyle.Sage, 16);
        Sprite speciesArt = horse ? theme.horseIcon : companion.Species == CompanionSpecies.Cat ? theme.catIcon : theme.dogIcon;
        Sprite portrait = wild ? PetIcons.Head(companion.Wild.Kind) : null;
        if (portrait != null)
        {
            var picture = ConnectStyle.Stretch("Portrait", tile, 4).gameObject.AddComponent<Image>();
            picture.sprite = portrait; picture.preserveAspect = true; picture.raycastTarget = false;
        }
        else Icon(tile, speciesArt, horse ? MainMenuIcon.Kind.Horse : companion.Species == CompanionSpecies.Cat ? MainMenuIcon.Kind.Cat : MainMenuIcon.Kind.Dog,
            ConnectStyle.GreenDeep, 10, 10, 36);
        title = ConnectStyle.Label("Name", panel, "", 25, 90, 20, W - 160, 32, ConnectStyle.Ink, true);
        var dotRect = ConnectStyle.Px("Status Dot", panel, 91, 60, 9, 9);
        statusDot = ConnectStyle.Fill(dotRect, ConnectStyle.Online, 4.5f);
        status = ConnectStyle.Label("Status", panel, "", 16, 106, 50, W - 180, 28, ConnectStyle.Muted);
        var close = ConnectStyle.Button("Close", panel, W - 56, 18, 40, 40, null, ConnectStyle.Tone.Ghost, "ic_tutup", MainMenuIcon.Kind.Close, iconSize: 24, radius: 20);
        close.button.onClick.AddListener(Close);
        ConnectStyle.Divider(panel, Pad, 94, W - 2 * Pad, ConnectStyle.LineSoft);

        // Affection: label, value and a slim bar.
        Icon(panel, null, MainMenuIcon.Kind.Heart, Coral, Pad, 110, 20);
        ConnectStyle.Label("Affection Label", panel, "Kedekatan", 17, Pad + 28, 104, 160, 30, ConnectStyle.Ink, true);
        affection = ConnectStyle.Label("Affection Value", panel, "", 15, W - Pad - 160, 104, 160, 30, ConnectStyle.Muted,
            align: TextAlignmentOptions.MidlineRight);
        var track = ConnectStyle.Px("Affection Track", panel, Pad, 142, W - 2 * Pad, 10);
        ConnectStyle.Fill(track, ConnectStyle.Sunk, 5);
        heartFill = GameplayHUDStyle.Rect("Affection Fill", track, Vector2.zero, Vector2.one);
        ConnectStyle.Fill(heartFill, Coral, 5);

        if (guard)
        {
            // The dog's own HP: it protects the player and has to be looked after.
            Icon(panel, PetIcons.Get(PetIcons.Health), MainMenuIcon.Kind.Drop, ConnectStyle.Red, Pad, 166, 20);
            ConnectStyle.Label("Health Label", panel, "Kesehatan", 17, Pad + 28, 160, 190, 30, ConnectStyle.Ink, true);
            health = ConnectStyle.Label("Health Value", panel, "", 15, W - Pad - 160, 160, 160, 30, ConnectStyle.Muted, align: TextAlignmentOptions.MidlineRight);
            var healthTrack = ConnectStyle.Px("Health Track", panel, Pad, 198, W - 2 * Pad, 10);
            ConnectStyle.Fill(healthTrack, ConnectStyle.Sunk, 5);
            healthFill = GameplayHUDStyle.Rect("Health Fill", healthTrack, Vector2.zero, Vector2.one);
            ConnectStyle.Fill(healthFill, ConnectStyle.Green, 5);
            treat = ConnectStyle.Button("Treat", panel, Pad, rowsTop + 3 * (RowH + RowGap), W - 2 * Pad, RowH, null, ConnectStyle.Tone.Primary, radius: 14);
            if (wild) { foodArt = ConnectStyle.ItemArt(treat.rect, null, 12, 8, 36); Sprite bowl = PetIcons.Get(PetIcons.Food); foodArt.sprite = bowl; foodArt.color = bowl != null ? Color.white : Color.clear; }
            else Icon(treat.rect, null, MainMenuIcon.Kind.Heart, Color.white, 16, 12, 28);
            treatLabel = ConnectStyle.Label("Treat Label", treat.rect, "", wild ? 16 : 18, 58, 0, W - 110, RowH, Color.white, true);
            treat.button.onClick.AddListener(Treat);
        }
        if (wild)
        {
            release = ConnectStyle.Button("Release", panel, Pad, rowsTop + 4 * (RowH + RowGap), W - 2 * Pad, RowH, null, ConnectStyle.Tone.Plain, radius: 14);
            Icon(release.rect, PetIcons.Get(PetIcons.Free), MainMenuIcon.Kind.Leaf, ConnectStyle.IconInk, 16, 12, 28);
            releaseLabel = ConnectStyle.Label("Release Label", release.rect, "Lepaskan ke Alam", 18, 58, 0, W - 110, RowH, ConnectStyle.Ink, true);
            release.button.onClick.AddListener(Release);
            Selectable(release.button);
        }

        AddCommand("Follow", "Ikuti Saya", CompanionCommand.Follow, PetIcons.Get(PetIcons.Follow) ?? theme.followIcon, MainMenuIcon.Kind.Footsteps, 0, rowsTop);
        AddCommand("Stay", "Tunggu", CompanionCommand.Stay, PetIcons.Get(PetIcons.Stay) ?? theme.stayIcon, MainMenuIcon.Kind.Hand, 1, rowsTop);
        AddCommand("Home", horse ? "Pulang ke Kandang" : "Pulang ke Rumah", CompanionCommand.GoHome, PetIcons.Get(PetIcons.Home) ?? theme.homeIcon, MainMenuIcon.Kind.Home, 2, rowsTop);
        if (horse)
        {
            var mount = ConnectStyle.Button("Mount", panel, Pad, rowsTop + 3 * (RowH + RowGap), W - 2 * Pad, RowH, null, ConnectStyle.Tone.Primary, radius: 14);
            Icon(mount.rect, theme.mountIcon, MainMenuIcon.Kind.Saddle, Color.white, 16, 12, 28);
            ConnectStyle.Label("Mount Label", mount.rect, "Naik Kuda", 18, 58, 0, W - 140, RowH, Color.white, true);
            mount.button.onClick.AddListener(Mount);
            Selectable(mount.button);
            mountButton = mount.button;
        }

        footer = ConnectStyle.Label("Feedback", panel, "", 14, Pad, rowsEnd + 4, W - 2 * Pad, 24, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        footer.textWrappingMode = TextWrappingModes.Normal;
        var done = ConnectStyle.Button("Close Footer", panel, (W - 150) * .5f, rowsEnd + 30, 150, 34, null, ConnectStyle.Tone.Ghost, radius: 17);
        done.button.onClick.AddListener(Close);
        closeGuide = ConnectStyle.Label("Close Guide", done.rect, "", 15, 0, 0, 150, 34, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        SetNavigation();
    }

    void AddCommand(string name, string caption, CompanionCommand command, Sprite artwork, MainMenuIcon.Kind kind, int index, float top)
    {
        var parts = ConnectStyle.Button(name, panel, Pad, top + index * (RowH + RowGap), W - 2 * Pad, RowH, null, ConnectStyle.Tone.Plain, radius: 14);
        parts.icon = Icon(parts.rect, artwork, kind, ConnectStyle.IconInk, 16, 12, 28);
        parts.label = ConnectStyle.Label(name + " Label", parts.rect, caption, 18, 58, 0, W - 160, RowH, ConnectStyle.Ink, true);
        var dot = ConnectStyle.Px("Active Command", parts.rect, W - 2 * Pad - 30, (RowH - 10) * .5f, 10, 10);
        ConnectStyle.Fill(dot, ConnectStyle.Green, 5);
        parts.button.onClick.AddListener(() => Issue(command));
        Selectable(parts.button);
        commands.Add(parts.button); commandParts.Add(parts); indicators.Add(dot.gameObject);
    }

    /// <summary>Keyboard/gamepad focus shows like hover.</summary>
    static void Selectable(Button button)
    {
        var colors = button.colors; colors.selectedColor = colors.highlightedColor = new Color(.93f, .95f, .88f); button.colors = colors;
    }

    void SetNavigation()
    {
        var rows = new List<Button>(commands); if (mountButton != null) rows.Add(mountButton); if (treat != null) rows.Add(treat.button); if (release != null) rows.Add(release.button);
        for (int i = 0; i < rows.Count; i++)
            rows[i].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = rows[(i + rows.Count - 1) % rows.Count], selectOnDown = rows[(i + 1) % rows.Count] };
    }

    void Issue(CompanionCommand command)
    {
        if (!open || companion == null || !companion.IsTamed) return;
        if (companion.NeedsMedicine) { footer.text = $"{LocalizedName(companion)} masih sekarat. Obati dulu."; return; }
        companion.SetCommand(command, player.transform); Close();
    }

    void Treat()
    {
        if (!open || companion == null || player == null) return;
        var bag = player.GetComponent<Inventory>();
        string message;
        // The tamed ones eat; without food a medicine helps too.
        if (companion.IsWildPet && (WildPet.FoodIn(bag, companion.Wild.Kind, 1, out _) != null || PersonalAnimal.MedicineIn(bag) == null)) companion.Feed(bag, out message);
        else companion.Treat(bag, out message);
        footer.text = message;
    }

    // Asked twice: it does not come back.
    void Release()
    {
        if (!open || companion == null) return;
        if (!releaseAsked) { releaseAsked = true; releaseLabel.text = "Yakin? Tekan sekali lagi"; releaseLabel.color = ConnectStyle.Red; footer.text = $"{LocalizedName(companion)} akan pergi dan tidak kembali."; return; }
        var going = companion;
        Close();
        going.Release();
    }

    void Mount()
    {
        if (!open || companion == null || player == null) return;
        if (companion.TryMount(player)) { Close(); return; }
        footer.text = "Belum bisa naik. Pastikan posisi dekat dan tangan bebas.";
    }

    void Update()
    {
        if (!open) return;
        if (companion == null || !companion.isActiveAndEnabled || !companion.IsTamed || player == null) { Close(); return; }
        if (Time.frameCount == openedFrame || GameplayInput.ConsumedThisFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) { Close(); return; }
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Tab)))
            EventSystem.current.SetSelectedGameObject(commands[0].gameObject);
    }

    void LateUpdate() { if (open) { Refresh(); Fit(); } }

    void Refresh()
    {
        title.text = LocalizedName(companion);
        var command = companion.Command;
        if (healthFill != null)
        {
            float share = companion.GuardHealth / companion.GuardMaxHealth;
            health.text = $"{companion.GuardHealth:0} / {companion.GuardMaxHealth:0}";
            healthFill.anchorMax = new Vector2(share, 1);
            healthFill.GetComponent<Graphic>().color = share < .35f ? Coral : share < .7f ? ConnectStyle.Gold : ConnectStyle.Green;
            var medicine = PersonalAnimal.MedicineIn(player.GetComponent<Inventory>());
            treat.button.interactable = share < 1f;
            ItemSO food = companion.IsWildPet ? WildPet.FoodIn(player.GetComponent<Inventory>(), companion.Wild.Kind, 1, out _) : null;
            if (companion.IsWildPet && (food != null || medicine == null || share >= 1f))
            {
                float gives = 0f;
                if (food != null) WildPet.FoodIn(player.GetComponent<Inventory>(), companion.Wild.Kind, 1, out gives);
                if (food != foodShown && food != null) { foodShown = food; ConnectStyle.SetItemArt(foodArt, food); }
                treat.button.interactable = share < 1f && food != null;
                treatLabel.text = share >= 1f ? "Kenyang dan sehat" : food != null ? $"Beri {food.itemName}  +{gives * 100f:0}%" : $"Butuh {WildPet.Diet(companion.Wild.Kind)}";
            }
            else treatLabel.text = share >= 1f ? "Sehat, tidak perlu obat" : medicine != null ? $"Obati · {medicine.itemName}" : "Obati · Animal Medicine habis";
        }
        status.text = (companion.IsWildPet ? $"Lv.{companion.WildLevel} · " : "") + (companion.NeedsMedicine ? "Sekarat, perlu obat" : command == CompanionCommand.Follow ? "Mengikuti kamu" : command == CompanionCommand.GoHome ? "Pulang" : "Menunggu");
        statusDot.color = companion.NeedsMedicine ? Coral : command == CompanionCommand.Follow ? ConnectStyle.Online : command == CompanionCommand.GoHome ? ConnectStyle.Gold : ConnectStyle.Offline;
        int points = Mathf.Clamp(companion.HeartPoints, 0, 1000);
        affection.text = $"{points} / 1000";
        heartFill.anchorMax = new Vector2(points / 1000f, 1);
        heartFill.gameObject.SetActive(points > 0);
        for (int i = 0; i < commands.Count; i++)
        {
            bool selected = command == (i == 0 ? CompanionCommand.Follow : i == 1 ? CompanionCommand.Stay : CompanionCommand.GoHome);
            var parts = commandParts[i];
            ConnectStyle.Paint(parts, selected ? ConnectStyle.Tone.Soft : ConnectStyle.Tone.Plain);
            parts.icon.color = Painted(parts.icon) ? Color.white : selected ? ConnectStyle.GreenDeep : ConnectStyle.IconInk;
            indicators[i].SetActive(selected);
        }
        closeGuide.text = Application.isMobilePlatform ? "Tutup" : "Esc · Tutup";
    }

    internal static string LocalizedName(PersonalAnimal animal)
    {
        string name = animal.DisplayName;
        if (name == "Horse" || name == "Dog" || name == "Cat" || name == "Companion")
            return animal.Species == CompanionSpecies.Horse ? "Kuda" : animal.Species == CompanionSpecies.Dog ? "Anjing" : animal.Species == CompanionSpecies.Cat ? "Kucing" : "Teman Hewan";
        return name;
    }

    void Fit()
    {
        float fit = Mathf.Min(1, Mathf.Min((safe.rect.width - 48) / W, (safe.rect.height - 48) / panel.sizeDelta.y));
        panel.localScale = Vector3.one * Mathf.Max(.1f, fit);
        panel.anchoredPosition = new Vector2(safe.rect.width < 900 ? 24 : 64, 0);
    }

    /// <summary>Releases only this panel's locks, allowing a successful horse mount to keep its own transition lock.</summary>
    public void Close()
    {
        if (!open) return; open = false; if (instance == this) instance = null;
        if (canvasObject != null) canvasObject.SetActive(false);
        player?.ReleaseMovementLock(this); TimeManager.Instance?.ReleasePause(this); WorldInteractionPrompt.ReleaseSuppression(this);
        Cursor.visible = oldCursor; Cursor.lockState = oldLock;
        hud?.SetModalContextVisible(false); pauseMenu?.SetModalContextVisible(false);
        if (mapCanvas != null) mapCanvas.enabled = mapWasVisible;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(oldSelection);
        GameplayInput.ConsumeCurrentFrame(); Destroy(gameObject);
    }

    void OnDisable() => Close();
    void OnDestroy() { Close(); if (canvasObject != null) Destroy(canvasObject); if (ownsTheme && theme != null) Destroy(theme); if (instance == this) instance = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => instance = null;

    // Painted pictures keep their own colours; only the plain white signs are tinted.
    static bool Painted(Graphic art) => art is Image image && image.sprite != null && image.sprite.texture != null && image.sprite.texture.name.StartsWith("ic_");

    /// <summary>The theme's white artwork tinted to <paramref name="color"/>, or the drawn fallback icon.</summary>
    static Graphic Icon(Transform parent, Sprite sprite, MainMenuIcon.Kind kind, Color color, float x, float y, float size)
    {
        var rect = ConnectStyle.Px(kind + " Icon", parent, x, y, size, size);
        Graphic art;
        if (sprite != null) { var image = rect.gameObject.AddComponent<Image>(); image.sprite = sprite; image.preserveAspect = true; art = image; }
        else { rect.gameObject.AddComponent<CanvasRenderer>(); var vector = rect.gameObject.AddComponent<MainMenuIcon>(); vector.kind = kind; art = vector; }
        art.color = Painted(art) ? Color.white : color; art.raycastTarget = false; return art;
    }
}
