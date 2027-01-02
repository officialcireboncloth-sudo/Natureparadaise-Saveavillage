using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Siulan player untuk memanggil hewan pendamping (anjing, kuda, dan hewan liar yang sudah dijinakkan).
/// Tekan V sebentar: memanggil hewan terakhir yang dipilih. Tahan V: muncul roda pilihan; arahkan mouse
/// atau tekan angka 1-9, lalu lepas V untuk bersiul memanggil hewan itu (atau "Semua"). Memilih hewan liar yang sedang
/// ikut menyuruhnya pulang; baris terakhir memulangkan semua yang ikut. Di HP tombol tapak di kanan membuka daftar ini.
/// Hanya PersonalAnimal yang sudah jinak yang dapat merespons.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController))]
public sealed class PlayerWhistle : MonoBehaviour
{
    [SerializeField] KeyCode whistleKey = KeyCode.V;
    [SerializeField, Min(0.1f)] float cooldown = 1f;
    [SerializeField, Min(0.1f), Tooltip("Lama menahan tombol siul sebelum roda pilihan hewan muncul.")]
    float holdForWheel = 0.28f;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip whistleClip;
    [SerializeField] Animator animator;
    [SerializeField] string whistleTrigger = "Whistle";
    float nextWhistleTime;
    bool hasTrigger;
    static AudioClip fallbackWhistle;

    // Hewan yang dipanggil dengan siulan pendek; diingat lewat companion ID agar tetap benar setelah load.
    string chosenId;
    float pressedAt = -1f;
    bool wheelOpen;
    readonly List<PersonalAnimal> options = new();
    int selected;
    Vector2 mouseAtOpen;

    // Selama roda terbuka, tombol gameplay lain (hotbar 1-9, gerak) ditahan agar angka hanya memilih hewan.
    public static bool IsWheelOpen { get; private set; }
    GameObject wheelRoot;
    RectTransform card, rowLayer;
    float lockedDrag;
    TMP_Text wheelTitle;
    readonly List<(RectTransform root, MainMenuRoundedImage back, MainMenuRoundedImage keyBack, TMP_Text key, Image picture, TMP_Text name, TMP_Text detail, RectTransform health, RectTransform healthFill)> rows = new();
    Canvas wheelCanvas;
    CompanionCommandTheme theme;

    void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;
        }
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == whistleTrigger)
                    { hasTrigger = true; break; }
    }

    void OnDisable() { byTouch = false; CloseWheel(); }

    void Update()
    {
        if (PhoneView.Active) { TouchButton(); if (byTouch) return; }
        if (WorldInteractionPrompt.IsSuppressed && !wheelOpen) { pressedAt = -1f; return; }
        if (GameplayInput.GetKeyDown(whistleKey)) pressedAt = Time.unscaledTime;
        if (pressedAt < 0f) return;

        bool held = Input.GetKey(whistleKey);
        if (held && !wheelOpen && Time.unscaledTime - pressedAt >= holdForWheel) OpenWheel();
        if (wheelOpen)
        {
            UpdateWheelSelection();
            int number = PressedNumber();
            if (number >= 0 && number < SlotCount) { selected = number; Release(); return; }
        }
        if (!held) Release();
    }

    // ---- Phone: a paw button on the right opens and closes the list ----

    bool byTouch;
    GameObject touchRoot;
    float nextTouchCheck;

    void TouchButton()
    {
        if (Time.unscaledTime < nextTouchCheck) return;
        nextTouchCheck = Time.unscaledTime + .3f;
        bool any = false;
        foreach (PersonalAnimal animal in Callable()) { any = true; break; }
        bool show = any && (byTouch || !GameplayInput.BlocksMovement && !WorldInteractionPrompt.IsSuppressed);
        if (touchRoot == null)
        {
            if (!show) return;
            Canvas canvas = ConnectStyle.Canvas(null, "Tombol Panggil Hewan", 474);
            touchRoot = canvas.gameObject;
            RectTransform safe = ConnectStyle.Stretch("Safe", canvas.transform);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform face = NewRect("Panggil", safe);
            face.anchorMin = face.anchorMax = new Vector2(1f, .5f);
            face.pivot = new Vector2(1f, .5f);
            face.sizeDelta = new Vector2(92f, 92f);
            face.anchoredPosition = new Vector2(-34f, 262f);
            MainMenuRoundedImage back = GameplayHUDStyle.Surface(face, CardColor, 46f);
            back.raycastTarget = true;
            RectTransform paw = NewRect("Tapak", face);
            Stretch(paw);
            paw.offsetMin = new Vector2(19f, 19f); paw.offsetMax = new Vector2(-19f, -19f);
            Image picture = paw.gameObject.AddComponent<Image>();
            picture.sprite = Painted(PetIcons.CallAll) ?? Portrait("icon_paw_all"); picture.preserveAspect = true; picture.raycastTarget = false;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.onClick.AddListener(() => { if (byTouch) { byTouch = false; CloseWheel(); } else if (!GameplayInput.BlocksMovement) { byTouch = true; OpenWheel(); } });
        }
        if (touchRoot.activeSelf != show) touchRoot.SetActive(show);
    }

    void OnDestroy() { if (touchRoot != null) Destroy(touchRoot); if (wheelRoot != null) Destroy(wheelRoot); }

    void Release()
    {
        bool fromWheel = wheelOpen;
        int choice = selected;
        bool canWhistle = Time.unscaledTime >= nextWhistleTime;
        pressedAt = -1f;
        CloseWheel();
        if (!canWhistle) return;
        if (!fromWheel) { Whistle(); return; }
        if (options.Count == 0) { Whistle(); return; }
        Pick(choice);
    }

    void Pick(int choice)
    {
        if (SlotToAnimal(choice, out PersonalAnimal animal)) { if (WouldSendHome(animal)) SendHome(animal); else WhistleFor(animal); }
        else if (choice == options.Count && options.Count > 1) WhistleForAll();
        else SendAllHome();
    }

    bool WouldSendHome(PersonalAnimal animal) => animal.IsWildPet && animal.Command == CompanionCommand.Follow && Vector3.Distance(animal.transform.position, transform.position) < 30f;

    public void SendHome(PersonalAnimal animal)
    {
        PlayWhistle();
        animal.SetCommand(CompanionCommand.GoHome);
        SaveLoadFeedback.Instance?.ShowMessage($"{CompanionCommandPanel.LocalizedName(animal)} pulang ke rumah.");
    }

    /// <summary>Everyone that follows goes home, except the horse.</summary>
    public void SendAllHome()
    {
        PlayWhistle();
        int count = 0;
        foreach (PersonalAnimal animal in new List<PersonalAnimal>(Callable()))
            if (Follows(animal)) { animal.SetCommand(CompanionCommand.GoHome); count++; }
        SaveLoadFeedback.Instance?.ShowMessage(count > 0 ? $"{count} hewan pulang ke rumah." : "Tidak ada hewan yang sedang ikut.");
    }

    static bool Follows(PersonalAnimal animal) => animal.Command == CompanionCommand.Follow && animal.Species != CompanionSpecies.Horse && !animal.NeedsMedicine;

    /// <summary>Siulan pendek: memanggil hewan pilihan terakhir, atau hewan aktif/terdekat.</summary>
    public bool Whistle()
    {
        PersonalAnimal target = FindTarget();
        if (target == null)
        {
            PlayWhistle();
            SaveLoadFeedback.Instance?.ShowMessage("Belum ada hewan pendamping yang bisa dipanggil.");
            return false;
        }
        return WhistleFor(target);
    }

    public bool WhistleFor(PersonalAnimal target)
    {
        if (target == null || !target.IsTamed) return false;
        PlayWhistle();
        chosenId = target.CompanionId;
        if (target.NeedsMedicine)
        {
            SaveLoadFeedback.Instance?.ShowMessage($"{CompanionCommandPanel.LocalizedName(target)} masih sekarat di rumah. Obati dulu dengan Animal Medicine.");
            return false;
        }
        target.Call(transform);
        SaveLoadFeedback.Instance?.ShowMessage($"Bersiul memanggil {target.DisplayName}...");
        return true;
    }

    public void WhistleForAll()
    {
        PlayWhistle();
        int count = 0;
        PersonalAnimal keepActive = FindTarget();
        foreach (PersonalAnimal animal in Callable())
        {
            if (animal.NeedsMedicine) continue;
            animal.Call(transform);
            count++;
        }
        // Call() menandai hewan terakhir sebagai pendamping aktif; kembalikan ke pilihan player.
        keepActive?.SetActiveCompanion();
        SaveLoadFeedback.Instance?.ShowMessage(count > 0 ? $"Bersiul memanggil semua hewan ({count})..." :
            "Belum ada hewan pendamping yang bisa dipanggil.");
    }

    void PlayWhistle()
    {
        nextWhistleTime = Time.unscaledTime + cooldown;
        if (hasTrigger) animator.SetTrigger(whistleTrigger);
        GameAudio.PlayOneShot(audioSource, whistleClip != null ? whistleClip : HuntSounds.Recorded("Pemain/Siulan") is { } recorded ? recorded : GetFallbackWhistle(), GameAudioBus.Main);
    }

    IEnumerable<PersonalAnimal> Callable()
    {
        foreach (PersonalAnimal animal in PersonalAnimal.Active)
            if (animal != null && animal.IsTamed && !animal.IsMounted && animal.isActiveAndEnabled)
                yield return animal;
    }

    PersonalAnimal FindTarget()
    {
        PersonalAnimal nearest = null, active = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (PersonalAnimal animal in Callable())
        {
            if (!string.IsNullOrEmpty(chosenId) && animal.CompanionId == chosenId) return animal;
            if (animal.IsActiveCompanion && active == null) active = animal;
            float distance = Vector3.SqrMagnitude(animal.transform.position - transform.position);
            if (distance < nearestDistance) { nearestDistance = distance; nearest = animal; }
        }
        return active != null ? active : nearest;
    }

    // ---------- Kartu pilihan hewan (kecil, di sisi kanan layar) ----------

    const float CardWidth = 292f;
    const float RowHeight = 62f;
    const float RowGap = 2f;
    const float CardPad = 12f;
    static readonly Color CardColor = ConnectStyle.Paper, RowColor = new(1f, 1f, 1f, 0f), PickColor = GameLook.Bright;
    static readonly Color LightText = ConnectStyle.Ink, MutedText = ConnectStyle.Muted, DarkText = GameLook.Brown;

    bool SlotToAnimal(int slot, out PersonalAnimal animal)
    {
        animal = slot >= 0 && slot < options.Count ? options[slot] : null;
        return animal != null;
    }

    // One row per animal, "all" when there are several, "home" when somebody follows.
    int SlotCount => (options.Count > 1 ? options.Count + 1 : options.Count) + (AnyFollows() ? 1 : 0);
    bool AnyFollows() { foreach (PersonalAnimal animal in options) if (animal != null && Follows(animal)) return true; return false; }

    void OpenWheel()
    {
        options.Clear();
        options.AddRange(Callable());
        options.Sort((a, b) => Vector3.SqrMagnitude(a.transform.position - transform.position)
            .CompareTo(Vector3.SqrMagnitude(b.transform.position - transform.position)));
        wheelOpen = true;
        IsWheelOpen = true;
        PersonalAnimal current = FindTarget();
        selected = current != null ? Mathf.Max(0, options.IndexOf(current)) : 0;
        mouseAtOpen = Input.mousePosition;
        lockedDrag = 0f;
        BuildWheel();
        wheelRoot.SetActive(true);
        RefreshSlots();
    }

    void CloseWheel()
    {
        wheelOpen = false;
        IsWheelOpen = false;
        if (wheelRoot != null) wheelRoot.SetActive(false);
    }

    void UpdateWheelSelection()
    {
        int count = SlotCount;
        if (count <= 1 || card == null) return;
        int pick = selected;
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            // Camera-locked cursor: sliding the mouse up or down steps through the list.
            lockedDrag += Input.GetAxisRaw("Mouse Y");
            if (lockedDrag > 3f) { pick = Mathf.Max(0, pick - 1); lockedDrag = 0f; }
            else if (lockedDrag < -3f) { pick = Mathf.Min(count - 1, pick + 1); lockedDrag = 0f; }
        }
        else if (((Vector2)Input.mousePosition - mouseAtOpen).sqrMagnitude > 400f)
        {
            // Free cursor: the row under the mouse.
            for (int i = 0; i < count && i < rows.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].root, Input.mousePosition, null))
                    { pick = i; break; }
        }
        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f) pick = (pick + (scroll < 0f ? 1 : -1) + count) % count;
        if (pick != selected) { selected = pick; RefreshSlots(); }
    }

    static int PressedNumber()
    {
        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i;
        return -1;
    }

    void BuildWheel()
    {
        if (wheelRoot != null) return;
        theme = Resources.Load<CompanionCommandTheme>("UI/CompanionCommandTheme");
        wheelRoot = new GameObject("Whistle Picker", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        wheelCanvas = wheelRoot.GetComponent<Canvas>();
        wheelCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        wheelCanvas.sortingOrder = 475;
        CanvasScaler scaler = wheelRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // A small card on the right side, above the mini map and clear of the hotbar.
        card = NewRect("Card", wheelRoot.transform);
        card.anchorMin = card.anchorMax = new Vector2(1f, 0.5f);
        card.pivot = new Vector2(1f, 0.5f);
        card.anchoredPosition = new Vector2(-36f, 40f);
        MainMenuRoundedImage surface = GameplayHUDStyle.HudCard(card, 26f, CardColor);
        surface.raycastTarget = false;

        RectTransform header = NewRect("Header", card);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 46f);
        header.anchoredPosition = Vector2.zero;
        RectTransform whistle = NewRect("Whistle", header);
        whistle.anchorMin = whistle.anchorMax = new Vector2(0f, 0.5f);
        whistle.pivot = new Vector2(0f, 0.5f);
        whistle.sizeDelta = new Vector2(24f, 24f);
        whistle.anchoredPosition = new Vector2(CardPad + 2f, -2f);
        Image whistleImage = whistle.gameObject.AddComponent<Image>();
        whistleImage.sprite = Painted(PetIcons.Whistle) ?? Portrait("icon_whistle");
        whistleImage.preserveAspect = true;
        whistleImage.raycastTarget = false;
        whistleImage.enabled = whistleImage.sprite != null;
        TMP_Text title = Text(header, "<b>Panggil hewan</b>", 17, TextAlignmentOptions.Left);
        PlaceLeft(title.rectTransform, CardPad + 34f, -2f, 170f, 28f);
        wheelTitle = Text(header, "lepas <b>V</b>", 13, TextAlignmentOptions.Right);
        RectTransform hint = wheelTitle.rectTransform;
        hint.anchorMin = hint.anchorMax = new Vector2(1f, 0.5f);
        hint.pivot = new Vector2(1f, 0.5f);
        hint.sizeDelta = new Vector2(90f, 24f);
        hint.anchoredPosition = new Vector2(-CardPad - 2f, -2f);
        wheelTitle.color = MutedText;

        rowLayer = NewRect("Rows", card);
        rowLayer.anchorMin = new Vector2(0f, 1f);
        rowLayer.anchorMax = new Vector2(1f, 1f);
        rowLayer.pivot = new Vector2(0.5f, 1f);
        rowLayer.anchoredPosition = new Vector2(0f, -46f);
        rowLayer.sizeDelta = new Vector2(0f, 0f);

        TMP_Text footer = Text(card, PhoneView.Active ? "Ketuk salah satu" : "1\u20139, scroll, atau mouse untuk memilih", 12, TextAlignmentOptions.Center);
        RectTransform footerRect = footer.rectTransform;
        footerRect.anchorMin = new Vector2(0f, 0f);
        footerRect.anchorMax = new Vector2(1f, 0f);
        footerRect.pivot = new Vector2(0.5f, 0f);
        footerRect.sizeDelta = new Vector2(-2f * CardPad, 22f);
        footerRect.anchoredPosition = new Vector2(0f, 9f);
        footer.color = MutedText;
        wheelRoot.SetActive(false);
    }

    void RefreshSlots()
    {
        int count = SlotCount;
        while (rows.Count < count)
        {
            RectTransform root = NewRect("Row", rowLayer);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(-2f * CardPad, RowHeight);
            MainMenuRoundedImage back = GameplayHUDStyle.Surface(root, RowColor, 18f);
            back.raycastTarget = false;

            RectTransform keyRect = NewRect("Key", root);
            keyRect.anchorMin = keyRect.anchorMax = new Vector2(0f, 0.5f);
            keyRect.pivot = new Vector2(0f, 0.5f);
            keyRect.sizeDelta = new Vector2(22f, 22f);
            keyRect.anchoredPosition = new Vector2(10f, 0f);
            MainMenuRoundedImage keyBack = GameplayHUDStyle.Surface(keyRect, Color.clear, 6f);
            keyBack.raycastTarget = false;
            TMP_Text key = Text(keyRect, "", 13, TextAlignmentOptions.Center);
            Stretch(key.rectTransform);
            key.fontStyle = FontStyles.Bold;

            RectTransform avatarRect = NewRect("Avatar", root);
            avatarRect.anchorMin = avatarRect.anchorMax = new Vector2(0f, 0.5f);
            avatarRect.pivot = new Vector2(0f, 0.5f);
            avatarRect.sizeDelta = new Vector2(50f, 50f);
            avatarRect.anchoredPosition = new Vector2(36f, 0f);
            Image disc = avatarRect.gameObject.AddComponent<Image>();
            disc.sprite = MapIconSprites.Disc();
            disc.color = ConnectStyle.Sage;
            disc.raycastTarget = false;
            RectTransform pictureRect = NewRect("Picture", avatarRect);
            Stretch(pictureRect);
            pictureRect.offsetMin = new Vector2(4f, 4f);
            pictureRect.offsetMax = new Vector2(-4f, -4f);
            Image picture = pictureRect.gameObject.AddComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;

            TMP_Text name = Text(root, "", 17, TextAlignmentOptions.BottomLeft);
            PlaceLeft(name.rectTransform, 100f, 9f, 170f, 24f);
            name.fontStyle = FontStyles.Bold;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text detail = Text(root, "", 13, TextAlignmentOptions.TopLeft);
            PlaceLeft(detail.rectTransform, 100f, -11f, 170f, 20f);
            detail.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform health = NewRect("Health", root);
            PlaceLeft(health, 100f, -20f, 150f, 5f);
            GameplayHUDStyle.Surface(health, new Color(.50f, .43f, .38f, .40f), 2.5f).raycastTarget = false;
            RectTransform healthFill = NewRect("Fill", health);
            healthFill.anchorMin = Vector2.zero; healthFill.anchorMax = Vector2.one;
            healthFill.offsetMin = healthFill.offsetMax = Vector2.zero;
            GameplayHUDStyle.Surface(healthFill, Color.white, 2.5f).raycastTarget = false;
            // Under a finger a row is a button.
            back.raycastTarget = true;
            int index = rows.Count;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = back; button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { if (!wheelOpen || !byTouch) return; byTouch = false; CloseWheel(); Pick(index); });
            rows.Add((root, back, keyBack, key, picture, name, detail, health, healthFill));
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool visible = i < count;
            row.root.gameObject.SetActive(visible);
            if (!visible) continue;
            row.root.anchoredPosition = new Vector2(0f, -i * (RowHeight + RowGap));
            bool picked = i == selected;
            row.back.color = picked ? PickColor : RowColor;
            row.back.borderColor = Color.clear;
            row.back.borderWidth = 0f;
            row.back.SetVerticesDirty();
            row.keyBack.color = Color.clear;
            row.key.text = (i + 1).ToString();
            row.key.color = picked ? GameLook.Action : MutedText;

            string title, detail;
            float health = -1f;
            Sprite art;
            if (SlotToAnimal(i, out PersonalAnimal animal))
            {
                title = CompanionCommandPanel.LocalizedName(animal) + (animal.IsWildPet ? $" <size=78%>Lv.{animal.WildLevel}</size>" : "");
                bool home = WouldSendHome(animal);
                detail = animal.NeedsMedicine ? "Sekarat · perlu obat" : home ? i == selected ? "Suruh pulang" : "Ikut bersamamu" :
                    (animal.Command == CompanionCommand.Follow ? "Ikut" : animal.Command == CompanionCommand.GoHome ? "Pulang" : "Menunggu") + $" · {Vector3.Distance(animal.transform.position, transform.position):0} m";
                if (animal.CanGuard) health = animal.GuardHealth / animal.GuardMaxHealth;
                art = animal.IsWildPet ? PetIcons.Head(animal.Wild.Kind) ?? SpeciesIcon(animal.Species) : SpeciesIcon(animal.Species);
                if (animal.IsWildPet && art != null) paintedSprites.Add(art);
            }
            else if (i > options.Count || options.Count < 2)
            {
                title = "Suruh pulang";
                detail = "semua yang ikut";
                art = Painted(PetIcons.Home) ?? (theme != null ? theme.homeIcon : null);
            }
            else
            {
                title = "Panggil semua";
                detail = $"{options.Count} hewan sekaligus";
                art = Painted(PetIcons.CallAll) ?? Portrait("icon_paw_all") ?? (theme != null ? theme.followIcon : null);
            }
            row.picture.sprite = art;
            row.picture.enabled = art != null;
            row.picture.color = art != null && paintedSprites.Contains(art) ? Color.white : GameLook.Cream;
            row.name.text = title;
            row.health.gameObject.SetActive(health >= 0f);
            if (health >= 0f)
            {
                row.healthFill.anchorMax = new Vector2(Mathf.Clamp01(health), 1f);
                row.healthFill.GetComponent<Graphic>().color = health < .3f ? new Color(.88f, .36f, .28f) : health < .6f ? new Color(.90f, .64f, .22f) : new Color(.40f, .66f, .32f);
            }
            // With a bar the two lines sit a little higher.
            row.name.rectTransform.anchoredPosition = new Vector2(100f, health >= 0f ? 14f : 9f);
            row.detail.rectTransform.anchoredPosition = new Vector2(100f, health >= 0f ? -5f : -11f);
            row.name.color = picked ? DarkText : LightText;
            row.detail.text = detail;
            row.detail.color = picked ? GameLook.BrownSoft : MutedText;
        }

        float listHeight = Mathf.Max(1, count) * (RowHeight + RowGap) - RowGap;
        card.sizeDelta = new Vector2(CardWidth, 46f + listHeight + 38f);
        if (options.Count == 0) wheelTitle.text = "belum ada hewan";
        else wheelTitle.text = byTouch ? "" : "lepas <b>V</b>";
    }

    static void PlaceLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    static readonly Dictionary<string, Sprite> portraits = new();
    static readonly HashSet<Sprite> paintedSprites = new();

    // Painted portraits in Resources/UI/WhistlePortraits (made with GPT); null when a picture is missing.
    static Sprite Portrait(string file)
    {
        if (!portraits.TryGetValue(file, out Sprite sprite))
        {
            Texture2D texture = Resources.Load<Texture2D>("UI/WhistlePortraits/" + file);
            sprite = texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            if (sprite != null) paintedSprites.Add(sprite);
            portraits[file] = sprite;
        }
        return sprite;
    }

    static Sprite Painted(string file)
    {
        Sprite sprite = PetIcons.Get(file);
        if (sprite != null) paintedSprites.Add(sprite);
        return sprite;
    }

    Sprite SpeciesIcon(CompanionSpecies species)
    {
        Sprite painted = species switch
        {
            CompanionSpecies.Dog => Portrait("portrait_dog"),
            CompanionSpecies.Horse => Portrait("portrait_horse"),
            CompanionSpecies.Cat => Portrait("portrait_cat"),
            _ => Portrait("portrait_wild")
        };
        if (painted != null) return painted;
        if (theme == null) return null;
        return species switch
        {
            CompanionSpecies.Dog => theme.dogIcon,
            CompanionSpecies.Horse => theme.horseIcon,
            CompanionSpecies.Cat => theme.catIcon,
            _ => null
        };
    }

    static string SpeciesGlyph(PersonalAnimal animal) => animal.Species switch
    {
        CompanionSpecies.Dog => "A",
        CompanionSpecies.Cat => "K",
        CompanionSpecies.Horse => "H",
        _ => string.IsNullOrWhiteSpace(animal.DisplayName) ? "?" : animal.DisplayName.Trim().Substring(0, 1).ToUpperInvariant()
    };

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static TMP_Text Text(RectTransform parent, string value, float size, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect("Text", parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = ConnectStyle.Sans;
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.color = LightText;
        return text;
    }

    // Nada pendek bawaan membuat fitur langsung terdengar saat belum ada AudioClip produksi.
    // Mengisi Whistle Clip di Inspector otomatis menggantikan nada ini.
    static AudioClip GetFallbackWhistle()
    {
        if (fallbackWhistle != null) return fallbackWhistle;
        const int sampleRate = 44100;
        const float duration = 0.55f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float normalized = t / duration;
            float frequency = Mathf.Lerp(1450f, 1950f, Mathf.SmoothStep(0f, 1f, normalized));
            float fade = Mathf.Sin(Mathf.PI * normalized);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * fade * 0.28f;
        }
        fallbackWhistle = AudioClip.Create("Whistle_Default", sampleCount, 1, sampleRate, false);
        fallbackWhistle.SetData(samples, 0);
        return fallbackWhistle;
    }
}
