using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Fishing actions share the gameplay HUD. The strike cue follows the bobber.</summary>
[DisallowMultipleComponent]
public sealed class FishingOverlayUI : MonoBehaviour
{
    const float ReelPanelHeight = 310f;

    static readonly Color ActionColor = GameplayHUDStyle.HudInk;
    static readonly Color Danger = new(.82f, .30f, .24f, 1f);
    static readonly Color Warning = new(.84f, .56f, .12f, 1f);
    static readonly Color Calm = new(.38f, .62f, .24f, 1f);
    static readonly Color PaperInk = GameplayHUDStyle.HudInk;
    static readonly Color PaperMuted = GameplayHUDStyle.HudInkSoft;

    [SerializeField] FishingUITheme imageSlots;
    FishingSystem fishing;
    Camera worldCamera;
    RectTransform safe, biteCard, reelPanel, collectionButton;
    RectTransform biteTimer, progressFill, ringFrame, alertMark, catchLabel;
    Image tensionRing, ringBack, fishIcon;
    TMP_Text catchName, catchRarity, catchNote, catchLocation, keepLabel, releaseLabel, statPrice, statSize, statQuality;
    RawImage catchPicture;
    Image rarityStripe;
    readonly CatchPreview preview = new();
    RectTransform catchButtons;
    Sprite trackArtwork, zoneArtwork, progressArtwork, tensionArtwork, bobberArtwork, fishArtwork, strikeArtwork;
    TMP_Text reelTitle, reelInstruction, progressText;
    FishingHoldButton reelHold;
    GameObject canvasObject;
    // Fight: the arrow beside the fish shows which way to pull (and is the button to hold on a phone),
    // the fish's strength and the line out.
    RectTransform counterArrow, staminaFill;
    Graphic counterFace;
    FishingHoldButton counterHold;
    TMP_Text lineText;

    public bool ReelHeld => isActiveAndEnabled && fishing != null && fishing.State == FishingState.Minigame &&
        reelHold != null && reelHold.Held;
    public bool CounterHeld => isActiveAndEnabled && fishing != null && fishing.FishRunning &&
        counterHold != null && counterHold.Held;

    public void Bind(FishingSystem owner) => fishing = owner;

    void LateUpdate()
    {
        if (fishing == null) return;
        if (canvasObject == null) Build();

        bool showHud = !GameplayPauseMenu.IsOpen && !WorldInteractionPrompt.IsSuppressed;
        canvasObject.SetActive(showHud);
        if (!showHud) return;

        FishingState state = fishing.State;
        bool bite = state == FishingState.Bite;
        bool minigame = state == FishingState.Minigame;
        biteCard.gameObject.SetActive(bite);
        reelPanel.gameObject.SetActive(minigame);
        collectionButton.gameObject.SetActive(state == FishingState.Idle && FishCollectionService.Collection.Count > 0);

        if (bite) RefreshBite();
        if (minigame) RefreshReel();
        RefreshCounterArrow();
        RefreshAlert(bite);
        RefreshCatchLabel(state);
        RefreshDock(state);
    }

    void RefreshBite()
    {
        float remaining = fishing.HookTimeRemaining;
        biteTimer.anchorMax = new Vector2(remaining, 1f);

        PlaceNearBobber(biteCard, 400f, 108f);
        biteCard.localScale = Vector3.one;
    }

    void PlaceNearBobber(RectTransform card, float preferredWidth, float height)
    {
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        Rect bounds = safe.rect;
        float headerClearance = Mathf.Min(198f, bounds.height * .18f);
        Vector2 position = new(0f, bounds.height * .13f);
        if (worldCamera != null)
        {
            Vector3 screen = worldCamera.WorldToScreenPoint(fishing.BiteWorldPoint);
            if (screen.z > 0 && Screen.safeArea.Contains(screen) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screen, null, out var local))
            {
                // Use the same side of the bobber for the bite and the taller reel card.
                const float bobberClearance = 28f;
                bool useBelow = local.y + ReelPanelHeight + bobberClearance > bounds.yMax - headerClearance &&
                    local.y - ReelPanelHeight - bobberClearance >= bounds.yMin + 84f;
                position = local + (useBelow ? Vector2.down : Vector2.up) * (height * .5f + bobberClearance);
            }
        }

        float width = Mathf.Min(preferredWidth, bounds.width - 24f);
        card.sizeDelta = new Vector2(width, height);
        position.x = Mathf.Clamp(position.x, bounds.xMin + width * .5f + 12f, bounds.xMax - width * .5f - 12f);
        position.y = Mathf.Clamp(position.y, bounds.yMin + height * .5f + 84f,
            bounds.yMax - height * .5f - headerClearance);
        card.anchoredPosition = position;
    }

    void RefreshReel()
    {
        PlaceBesidePlayer(reelPanel, 300f, ReelPanelHeight);
        progressFill.anchorMax = new(fishing.CatchProgress, 1f);
        progressText.text = $"Tarikan  {Mathf.RoundToInt(fishing.CatchProgress * 100f)}%";

        float tension = fishing.LineStress;
        bool running = fishing.FishRunning, jumping = fishing.FishJumping, countering = fishing.Countering;
        bool thrashing = jumping || (running && !countering);
        bool warning = fishing.StruggleWarning;
        if (staminaFill != null)
        {
            staminaFill.anchorMax = new(Mathf.Max(0.02f, fishing.FishStamina), 1f);
            staminaFill.GetComponent<Graphic>().color = fishing.FishTired ? Calm : Color.Lerp(Calm, Danger, fishing.FishStamina);
        }
        if (lineText != null) lineText.text = $"Tali {fishing.LineMeters:0.0} m";
        tensionRing.fillAmount = Mathf.Max(0.02f, tension);
        tensionRing.color = tension >= .7f ? Danger : tension >= .4f ? Warning : Calm;
        // The ring flashes red while the fish thrashes and pulses yellow just before.
        float pulse = 1f + (thrashing ? Mathf.Abs(Mathf.Sin(Time.time * 14f)) * .14f : warning ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * .07f : 0f);
        ringFrame.localScale = Vector3.one * pulse;
        ringBack.color = thrashing ? new Color(Danger.r, Danger.g, Danger.b, .55f) : warning ? new Color(Warning.r, Warning.g, Warning.b, .45f) : new Color(PaperInk.r, PaperInk.g, PaperInk.b, .14f);
        if (fishIcon != null) fishIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, thrashing ? Mathf.Sin(Time.time * 30f) * 22f : Mathf.Sin(Time.time * 4f) * 6f);

        string hold = Application.isMobilePlatform ? "Tahan layar" :
            fishing.CanReelWithMouse ? $"Tahan klik kiri / {fishing.ReelKey}" : $"Tahan {fishing.ReelKey}";
        if (!fishing.ReelStarted)
        {
            reelTitle.text = fishing.NeedsHookRelease ? "Lepas tombol dulu" : "Ikan terkait!";
            reelTitle.color = ActionColor;
            reelInstruction.text = $"{hold} untuk menarik";
        }
        else if (jumping)
        {
            reelTitle.text = "Ikan melompat!";
            reelTitle.color = Danger;
            reelInstruction.text = fishing.IsReeling ? "LEPAS gulungan! Senar bisa putus" : "Biarkan sampai ikan masuk air";
        }
        else if (running && countering)
        {
            reelTitle.text = "Tahan! Ikan melemah";
            reelTitle.color = Calm;
            reelInstruction.text = fishing.IsReeling ? "Gulung pelan-pelan saja" : "Terus tahan sampai ikan berhenti";
        }
        else if (running)
        {
            reelTitle.text = $"Ikan lari! Tarik {CounterHint()}";
            reelTitle.color = Danger;
            reelInstruction.text = fishing.IsReeling ? "LEPAS gulungan, lawan arah larinya" : "Ikan menjauh · ikuti tanda panah";
        }
        else if (warning)
        {
            reelTitle.text = "Awas, ikan mau lari";
            reelTitle.color = Warning;
            reelInstruction.text = "Siap-siap lawan arahnya";
        }
        else if (fishing.FishTired)
        {
            reelTitle.text = "Ikan lelah · gulung cepat!";
            reelTitle.color = Calm;
            reelInstruction.text = hold;
        }
        else
        {
            reelTitle.text = fishing.IsReeling ? "Gulung terus!" : hold;
            reelTitle.color = fishing.IsReeling ? GameplayHUDStyle.Accent : ActionColor;
            reelInstruction.text = "Ikan diam · gulung sekarang";
        }
    }

    // Which way to pull, in words: the side of the screen the arrow points to.
    string CounterHint()
    {
        if (Application.isMobilePlatform) return "ke arah panah";
        if (!CounterScreenDirection(out Vector2 dir)) return "berlawanan";
        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y)) return dir.x < 0f ? "ke kiri (A)" : "ke kanan (D)";
        return dir.y > 0f ? "ke atas (W)" : "ke bawah (S)";
    }

    bool CounterScreenDirection(out Vector2 direction)
    {
        direction = default;
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        Vector3 pull = fishing.CounterDirection;
        if (worldCamera == null || pull.sqrMagnitude < 0.01f) return false;
        Vector3 from = worldCamera.WorldToScreenPoint(fishing.BiteWorldPoint);
        Vector3 to = worldCamera.WorldToScreenPoint(fishing.BiteWorldPoint + pull);
        direction = (Vector2)(to - from);
        if (direction.sqrMagnitude < 1f) return false;
        direction.Normalize();
        return true;
    }

    // The arrow beside the running fish, pointing the way to pull. Green while the player holds against the run.
    void RefreshCounterArrow()
    {
        if (counterArrow == null) return;
        bool show = fishing.FishRunning && CounterScreenDirection(out Vector2 dir) && ToLocal(fishing.BiteWorldPoint, out Vector2 local);
        if (counterArrow.gameObject.activeSelf != show) counterArrow.gameObject.SetActive(show);
        if (!show) return;
        CounterScreenDirection(out dir);
        ToLocal(fishing.BiteWorldPoint, out local);
        Rect bounds = safe.rect;
        Vector2 at = local + dir * 175f;
        at.x = Mathf.Clamp(at.x, bounds.xMin + 70f, bounds.xMax - 70f);
        at.y = Mathf.Clamp(at.y, bounds.yMin + 150f, bounds.yMax - 200f);
        counterArrow.anchoredPosition = at;
        counterArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        bool holding = fishing.Countering;
        float pulse = holding ? 1f : 1f + Mathf.Abs(Mathf.Sin(Time.time * 9f)) * .12f;
        counterArrow.localScale = Vector3.one * pulse;
        if (counterFace != null) counterFace.color = holding ? new Color(.80f, .93f, .70f, 1f) : new Color(1f, .87f, .62f, 1f);
    }

    // "!!" over the player's head when a fish bites.
    void RefreshAlert(bool show)
    {
        Vector2 local = default;
        alertMark.gameObject.SetActive(show && ToLocal(fishing.HeadPoint, out local));
        if (!alertMark.gameObject.activeSelf) return;
        alertMark.anchoredPosition = local + Vector2.up * 30f;
        float age = 1f - fishing.HookTimeRemaining;
        alertMark.localScale = Vector3.one * (1f + Mathf.Max(0f, .45f - age * 3f) + Mathf.Abs(Mathf.Sin(Time.time * 10f)) * .06f);
    }

    // Catch card beside the player (right side): the catch itself (live 3D preview), its value and details,
    // and Keep / Release.
    void RefreshCatchLabel(FishingState state)
    {
        bool show = (state == FishingState.Catching || state == FishingState.Result) && fishing.ResultItem != null;
        catchLabel.gameObject.SetActive(show);
        if (!show) { preview.Hide(); return; }
        ItemSO item = fishing.ResultItem;
        bool junk = fishing.ResultIsJunk;
        catchButtons.gameObject.SetActive(fishing.AwaitingCatchDecision);
        preview.Show(item, !junk);
        catchPicture.texture = preview.Texture;

        Color tone = junk ? PaperMuted : RarityColor(fishing.ResultRarity);
        catchName.text = item.itemName;
        catchName.color = junk ? PaperInk : tone;
        catchRarity.text = junk ? "ZONK · SAMPAH" : $"{RarityLabel(fishing.ResultRarity).ToUpperInvariant()} · IKAN";
        catchRarity.color = tone;
        rarityStripe.color = tone;

        int price = fishing.ResultPrice;
        statPrice.text = item.isNotSellable ? "<size=80%>Tidak dijual</size>" : $"<b>{price:N0}</b> G";
        statSize.text = junk ? "—" : $"<b>{fishing.ResultSize:0.0}</b> cm";
        statQuality.text = junk ? "—" : fishing.ResultQuality > 0 ? $"<b>{fishing.ResultQuality}</b> / 4" : "<b>Biasa</b>";
        string description = fishing.ResultDescription;
        if (string.IsNullOrWhiteSpace(description))
            description = junk ? "Tersangkut di kail. Masih bisa dijual murah atau dibuang." : "Tangkapan segar, bisa dijual atau dimasak.";
        catchNote.text = description;
        catchLocation.text = $"Lokasi  <b>{fishing.CatchLocation}</b>";
        keepLabel.text = Application.isMobilePlatform ? "Simpan ke Tas" : $"Simpan ke Tas  [{fishing.ReelKey}]";
        releaseLabel.text = junk ? "Buang" : "Lepas";
        // Compact: about 70% of the layout size, like a normal item tooltip.
        const float CardScale = 0.7f;
        PlaceBesidePlayer(catchLabel, 470f, 330f, CardScale);
        float target = CardScale;
        catchLabel.localScale = Vector3.one * Mathf.MoveTowards(catchLabel.localScale.x < .4f ? target * .88f : catchLabel.localScale.x, target, Time.deltaTime * 2f);
    }

    /// <summary>
    /// Places a card to the right of the player on screen (left when there is no room), so neither the player nor
    /// the water in front is covered.
    /// </summary>
    void PlaceBesidePlayer(RectTransform card, float preferredWidth, float height, float scale = 1f)
    {
        Rect bounds = safe.rect;
        float width = Mathf.Min(preferredWidth, bounds.width * .46f);
        card.sizeDelta = new Vector2(width, height);
        // Positioning uses the size on screen (the card may be drawn scaled).
        width *= scale;
        height *= scale;
        Vector2 player = new(0f, 0f);
        ToLocal(fishing.BodyPoint, out player);
        const float gap = 110f;
        float x = player.x + gap + width * .5f;
        if (x + width * .5f > bounds.xMax - 12f) x = player.x - gap - width * .5f;
        float headerClearance = Mathf.Min(198f, bounds.height * .18f);
        x = Mathf.Clamp(x, bounds.xMin + width * .5f + 12f, bounds.xMax - width * .5f - 12f);
        float y = Mathf.Clamp(player.y + 10f, bounds.yMin + height * .5f + 96f, bounds.yMax - height * .5f - headerClearance);
        Vector2 target = new(x, y);
        // Ease, so the card does not jitter with the camera.
        card.anchoredPosition = card.gameObject.activeSelf && card.anchoredPosition != Vector2.zero
            ? Vector2.Lerp(card.anchoredPosition, target, Mathf.Clamp01(Time.unscaledDeltaTime * 12f)) : target;
    }

    static Color RarityColor(FishRarity rarity) => rarity switch
    {
        FishRarity.Uncommon => new Color32(46, 125, 72, 255),
        FishRarity.Rare => new Color32(40, 96, 170, 255),
        FishRarity.Legendary => new Color32(176, 112, 10, 255),
        _ => PaperInk
    };

    static string RarityLabel(FishRarity rarity) => rarity switch
    {
        FishRarity.Uncommon => "Uncommon",
        FishRarity.Rare => "Rare",
        FishRarity.Legendary => "LEGENDARY",
        _ => "Common"
    };

    bool ToLocal(Vector3 world, out Vector2 local)
    {
        local = default;
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        if (worldCamera == null) return false;
        Vector3 screen = worldCamera.WorldToScreenPoint(world);
        return screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screen, null, out local);
    }

    void RefreshDock(FishingState state)
    {
        string instruction = state switch
        {
            FishingState.Casting => "Kail sedang dilempar",
            FishingState.WaitingForBite => $"Menunggu sambaran · {(fishing.ActiveCastBait != null ? fishing.ActiveCastBait.itemName : "Tanpa umpan")}",
            FishingState.Catching => "<color=#C4E295>Mengangkat tangkapan</color>",
            FishingState.Result => CatchSummary(),
            _ => null
        };
        if (instruction != null) GameplayInfoPanel.RequestHint(this, instruction, 70);
    }

    string CatchSummary()
    {
        string size = fishing.ResultItem?.category == ItemCategory.Fish ? $" · {fishing.ResultSize:0.0} cm" : "";
        return $"<color=#C4E295>{fishing.ResultItem?.itemName}</color>{size}\n{fishing.CatchLocation}";
    }

    void OnDisable()
    {
        if (canvasObject != null) canvasObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvasObject != null) Destroy(canvasObject);
    }

    void Build()
    {
        if (imageSlots == null) imageSlots = GameLook.Theme(Resources.Load<FishingUITheme>("UI/FishingUITheme"));
        trackArtwork = imageSlots?.track ?? Resources.Load<Sprite>("UI/GameplaySkin/Track");
        zoneArtwork = imageSlots?.zoneFill ?? Resources.Load<Sprite>("UI/GameplaySkin/Fill_Sage");
        progressArtwork = imageSlots?.progressFill ?? Resources.Load<Sprite>("UI/GameplaySkin/Fill_Sage");
        tensionArtwork = imageSlots?.tensionFill ?? Resources.Load<Sprite>("UI/GameplaySkin/Fill_Gold");
        bobberArtwork = imageSlots?.reelIndicator ?? Resources.Load<Sprite>("UI/GameplaySkin/Bobber");
        fishArtwork = imageSlots?.fishSilhouette ?? Resources.Load<Sprite>("UI/GameplaySkin/Fish");
        strikeArtwork = imageSlots?.strikeBadge ?? Resources.Load<Sprite>("UI/GameplaySkin/Strike");
        canvasObject = new GameObject("Fishing HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        safe = GameplayHUDStyle.Rect("Safe Area", canvasObject.transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();

        BuildReel();
        BuildBite();
        BuildAlert();
        BuildCatchLabel();
        BuildCollectionButton();
    }

    void BuildBite()
    {
        biteCard = GameplayHUDStyle.Rect("Bite Alert", safe, Vector2.one * .5f, Vector2.one * .5f);
        var surface = GameplayHUDStyle.Surface(biteCard, Color.white,
            artwork: imageSlots?.bitePanel ?? GameplayHUDStyle.PaperArtwork);
        surface.raycastTarget = true;
        var press = biteCard.gameObject.AddComponent<FishingHoldButton>();
        press.Pressed += () => fishing.TryHook();

        var symbol = GameplayHUDStyle.Rect("Strike Symbol", biteCard, new(.06f, .31f), new(.15f, .71f));
        Artwork(symbol, strikeArtwork);

        Label("Strike", biteCard, "Ikan menyambar!", 27, new(.20f, .49f), new(.94f, .83f), PaperInk).fontStyle = FontStyles.Bold;
        if (Application.isMobilePlatform)
            Label("Touch Hook", biteCard, "Ketuk untuk kait", 21, new(.20f, .23f), new(.94f, .48f), PaperMuted);
        else
        {
            var key = GameplayHUDStyle.Rect("Hook Key", biteCard, new(.20f, .23f), new(.30f, .48f));
            GameplayHUDStyle.Surface(key, Color.white, 5f, imageSlots?.button ?? GameplayHUDStyle.ButtonArtwork);
            Label("Key", key, fishing.ReelKey.ToString(), 20, Vector2.zero, Vector2.one,
                GameplayHUDStyle.TextColor, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            Label("Hook Action", biteCard, "Kait sekarang", 21, new(.33f, .23f), new(.94f, .48f), PaperMuted);
        }
        biteTimer = Bar(biteCard, "Waktu mengait", new(.075f, .085f), new(.925f, .155f), tensionArtwork);
    }

    void BuildReel()
    {
        reelPanel = GameplayHUDStyle.Rect("Reel Panel", safe, Vector2.one * .5f, Vector2.one * .5f);
        // Same cream card as the rest of the HUD (the old dark panel artwork made the ink text unreadable).
        Graphic panel = GameplayHUDStyle.HudCard(reelPanel, 20f);
        panel.raycastTarget = Application.isMobilePlatform;
        reelHold = reelPanel.gameObject.AddComponent<FishingHoldButton>();

        reelTitle = Label("Reel Action", reelPanel, "", 25, new(.04f, .86f), new(.96f, .97f), ActionColor, TextAlignmentOptions.Center);
        reelTitle.fontStyle = FontStyles.Bold;
        reelTitle.enableAutoSizing = true;
        reelTitle.fontSizeMin = 17;
        reelTitle.fontSizeMax = 25;

        // Tension ring around the fish: fills and turns red as the line gets tight.
        ringFrame = GameplayHUDStyle.Rect("Tension Ring", reelPanel, new(.5f, .585f), new(.5f, .585f));
        ringFrame.sizeDelta = new Vector2(132f, 132f);
        Sprite ring = RingSprite();
        ringBack = RingImage("Ring Back", ringFrame, ring);
        tensionRing = RingImage("Ring Tension", ringFrame, ring);
        tensionRing.type = Image.Type.Filled;
        tensionRing.fillMethod = Image.FillMethod.Radial360;
        tensionRing.fillOrigin = (int)Image.Origin360.Top;
        tensionRing.fillClockwise = true;
        var icon = GameplayHUDStyle.Rect("Fish", ringFrame, new(.24f, .24f), new(.76f, .76f));
        fishIcon = Artwork(icon, fishArtwork);
        if (fishIcon != null) fishIcon.color = new Color(.36f, .52f, .62f, 1f);   // slate blue fish on the cream card

        // The fish's strength (fight it down) and the line out to it.
        Label("Stamina Label", reelPanel, "Tenaga ikan", 16, new(.08f, .3f), new(.55f, .36f), PaperMuted);
        lineText = Label("Line Out", reelPanel, "", 16, new(.5f, .3f), new(.92f, .36f), PaperMuted, TextAlignmentOptions.Right);
        staminaFill = Bar(reelPanel, "Fish Stamina", new(.08f, .265f), new(.92f, .295f), progressArtwork);

        progressText = Label("Catch Progress", reelPanel, "", 18, new(.08f, .16f), new(.92f, .23f), PaperInk, TextAlignmentOptions.Center);
        progressFill = Bar(reelPanel, "Progress", new(.08f, .115f), new(.92f, .15f), progressArtwork);
        reelInstruction = Label("Reel Instruction", reelPanel, "", 17, new(.04f, .015f), new(.96f, .1f),
            PaperInk, TextAlignmentOptions.Center);
        reelInstruction.fontSizeMin = 14;
        BuildCounterArrow();
    }

    void BuildCounterArrow()
    {
        counterArrow = GameplayHUDStyle.Rect("Counter Arrow", safe, Vector2.one * .5f, Vector2.one * .5f);
        counterArrow.sizeDelta = new Vector2(112f, 112f);
        counterFace = GameplayHUDStyle.HudCard(counterArrow, 56f);
        counterFace.raycastTarget = true;
        counterHold = counterArrow.gameObject.AddComponent<FishingHoldButton>();
        // Chevron pointing along +x; the whole button is turned to the pull direction.
        GameplayHUDStyle.Icon(counterArrow, MainMenuIcon.Kind.Chevron, GameplayHUDStyle.HudInk, new(.2f, .2f), new(.8f, .8f));
        counterArrow.gameObject.SetActive(false);
    }

    void BuildAlert()
    {
        alertMark = GameplayHUDStyle.Rect("Bite Alert Mark", safe, Vector2.one * .5f, Vector2.one * .5f);
        alertMark.sizeDelta = new Vector2(84f, 74f);
        var surface = GameplayHUDStyle.Surface(alertMark, Color.white, 18f, imageSlots?.button ?? GameplayHUDStyle.ButtonArtwork);
        surface.raycastTarget = false;
        var mark = Label("Mark", alertMark, "!!", 46, Vector2.zero, Vector2.one, Danger, TextAlignmentOptions.Center);
        mark.fontStyle = FontStyles.Bold;
        alertMark.gameObject.SetActive(false);
    }

    void BuildCatchLabel()
    {
        catchLabel = GameplayHUDStyle.Rect("Catch Card", safe, Vector2.one * .5f, Vector2.one * .5f);
        catchLabel.sizeDelta = new Vector2(470f, 330f);
        var surface = imageSlots != null && imageSlots.bitePanel != null
            ? GameplayHUDStyle.Surface(catchLabel, Color.white, artwork: imageSlots.bitePanel)
            : GameplayHUDStyle.HudCard(catchLabel, 20f);
        surface.raycastTarget = true;

        // Header: rarity stripe, type, name.
        var stripe = GameplayHUDStyle.Rect("Rarity Stripe", catchLabel, new(.04f, .905f), new(.13f, .925f));
        rarityStripe = stripe.gameObject.AddComponent<Image>();
        rarityStripe.raycastTarget = false;
        catchRarity = Label("Rarity", catchLabel, "", 14, new(.15f, .87f), new(.96f, .96f), PaperMuted);
        catchRarity.fontStyle = FontStyles.Bold;
        catchRarity.characterSpacing = 5f;
        catchName = Label("Name", catchLabel, "", 28, new(.04f, .74f), new(.96f, .88f), PaperInk);
        catchName.fontStyle = FontStyles.Bold;
        catchName.enableAutoSizing = true;
        catchName.fontSizeMin = 18;
        catchName.fontSizeMax = 28;

        // Live 3D preview of the catch on a soft backdrop.
        var frame = GameplayHUDStyle.Rect("Preview", catchLabel, new(.04f, .37f), new(.44f, .72f));
        GameplayHUDStyle.Surface(frame, new Color(.80f, .87f, .84f, 1f), 10f).raycastTarget = false;
        var picture = GameplayHUDStyle.Rect("Picture", frame, Vector2.zero, Vector2.one);
        catchPicture = picture.gameObject.AddComponent<RawImage>();
        catchPicture.raycastTarget = false;

        // Stats.
        statPrice = StatRow("Harga jual", .62f);
        statSize = StatRow("Ukuran", .51f);
        statQuality = StatRow("Mutu", .40f);

        catchNote = Label("Note", catchLabel, "", 15, new(.04f, .225f), new(.96f, .355f), PaperMuted, TextAlignmentOptions.TopLeft);
        catchNote.textWrappingMode = TextWrappingModes.Normal;
        catchNote.overflowMode = TextOverflowModes.Ellipsis;
        catchLocation = Label("Location", catchLabel, "", 14, new(.04f, .17f), new(.96f, .225f), PaperMuted);
        catchLocation.richText = true;

        catchButtons = GameplayHUDStyle.Rect("Buttons", catchLabel, new(.04f, .035f), new(.96f, .155f));
        keepLabel = CardButton("Keep", catchButtons, new(0f, 0f), new(.66f, 1f), GameplayHUDStyle.Accent, () => fishing.KeepCatch());
        releaseLabel = CardButton("Release", catchButtons, new(.69f, 0f), new(1f, 1f), new Color(.72f, .76f, .73f, 1f), () => fishing.ReleaseCatch());
        catchLabel.gameObject.SetActive(false);
    }

    TMP_Text StatRow(string title, float y)
    {
        var row = GameplayHUDStyle.Rect(title, catchLabel, new(.48f, y), new(.96f, y + .095f));
        GameplayHUDStyle.Surface(row, new Color(.95f, .89f, .78f, 1f), 7f).raycastTarget = false;
        Label("Title", row, title, 15, new(.06f, 0f), new(.55f, 1f), PaperMuted);
        var value = Label("Value", row, "", 18, new(.45f, 0f), new(.95f, 1f), PaperInk, TextAlignmentOptions.MidlineRight);
        value.richText = true;
        return value;
    }

    TMP_Text CardButton(string name, RectTransform parent, Vector2 min, Vector2 max, Color tint, Action onClick)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, min, max);
        var surface = GameplayHUDStyle.Surface(rect, tint, 8f, imageSlots?.button ?? GameplayHUDStyle.ButtonArtwork);
        surface.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.onClick.AddListener(() => onClick());
        GameplayHUDStyle.ButtonStates(button);
        var text = Label("Label", rect, "", 19, Vector2.zero, Vector2.one, GameplayHUDStyle.TextColor, TextAlignmentOptions.Center);
        text.fontStyle = FontStyles.Bold;
        return text;
    }

    static Image RingImage(string name, RectTransform parent, Sprite sprite)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, Vector2.zero, Vector2.one);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    static Sprite ringSprite;
    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Fishing Tension Ring" };
        var pixels = new Color32[size * size];
        float outer = size * .5f - 1f, inner = outer - 15f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size * .5f, size * .5f));
            float a = Mathf.Clamp01(outer - d + .5f) * Mathf.Clamp01(d - inner + .5f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        ringSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        return ringSprite;
    }

    void BuildCollectionButton()
    {
        collectionButton = GameplayHUDStyle.Rect("Fish Collection", safe, Vector2.zero, Vector2.zero);
        collectionButton.pivot = Vector2.zero;
        collectionButton.anchoredPosition = new Vector2(22f, 24f);
        collectionButton.sizeDelta = new Vector2(194f, 44f);
        var surface = GameplayHUDStyle.Surface(collectionButton, Color.white,
            artwork: imageSlots?.button ?? GameplayHUDStyle.ButtonArtwork);
        surface.raycastTarget = true;
        var button = collectionButton.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.onClick.AddListener(() => FishCollectionBook.ToggleCurrent(GetComponent<PlayerController>()));
        var icon = GameplayHUDStyle.Rect("Fish", collectionButton, new(.07f, .18f), new(.25f, .82f));
        Artwork(icon, fishArtwork);
        Label("Collection", collectionButton, Application.isMobilePlatform ? "Koleksi Ikan" : "Koleksi Ikan [O]",
            18, new(.29f, .08f), new(.94f, .92f), GameplayHUDStyle.TextColor);
        GameplayHUDStyle.ButtonStates(button);
    }

    static TMP_Text Label(string name, Transform parent, string value, float size, Vector2 min, Vector2 max,
        Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var text = GameplayHUDStyle.Text(name, parent, value, size, min, max);
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    static Image Artwork(RectTransform rect, Sprite sprite)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        return image;
    }

    RectTransform Bar(Transform parent, string name, Vector2 min, Vector2 max, Sprite artwork)
    {
        var frame = GameplayHUDStyle.Rect(name, parent, min, max);
        var background = GameplayHUDStyle.Surface(frame, Color.white, 4f, trackArtwork);
        background.pixelsPerUnitMultiplier = 6f;
        var track = GameplayHUDStyle.Rect("Interior", frame, Vector2.zero, Vector2.one);
        track.offsetMin = new Vector2(3f, 2f);
        track.offsetMax = new Vector2(-3f, -2f);
        var fill = GameplayHUDStyle.Rect("Fill", track, Vector2.zero, Vector2.one);
        var image = GameplayHUDStyle.Surface(fill, Color.white, 4f, artwork);
        image.pixelsPerUnitMultiplier = 6f;
        return fill;
    }
}

public sealed class FishingHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    int? heldPointer;
    public bool Held => heldPointer.HasValue;
    public event Action Pressed;

    public void OnPointerDown(PointerEventData data)
    {
        if (Held || data.button != PointerEventData.InputButton.Left) return;
        heldPointer = data.pointerId;
        Pressed?.Invoke();
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (heldPointer == data.pointerId && data.button == PointerEventData.InputButton.Left)
            heldPointer = null;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) heldPointer = null;
    }

    void OnDisable() => heldPointer = null;
}

/// <summary>
/// Live 3D picture of the catch for the catch card: the real model (fish or junk) turning slowly in front of its own
/// small camera, far below the world.
/// </summary>
public sealed class CatchPreview
{
    GameObject root, model;
    Camera camera;
    Light light;
    ItemSO shown;
    public RenderTexture Texture { get; private set; }

    public void Show(ItemSO item, bool fish)
    {
        if (item == null) { Hide(); return; }
        if (root == null)
        {
            root = new GameObject("Catch Preview");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.transform.position = new Vector3(0f, -3000f, 0f);
            Texture = new RenderTexture(384, 256, 16, RenderTextureFormat.ARGB32) { name = "Catch Preview", antiAliasing = 2 };
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.35f, -2f), Quaternion.Euler(10f, 0f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = 0.36f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.targetTexture = Texture;
            camera.cullingMask = ~0;
            light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.range = 6f;
            light.intensity = 2.2f;
            light.transform.localPosition = new Vector3(-0.8f, 1.2f, -1.6f);
        }
        root.SetActive(true);
        if (shown != item)
        {
            if (model != null) UnityEngine.Object.Destroy(model);
            shown = item;
            // Body across the picture (the visual runs along +Z, the camera looks along +Z: turn it side-on).
            model = FishVisual.Create(item, root.transform, fish ? 1.05f : 1f, fish);
            model.transform.localPosition = Vector3.zero;
            FitCamera(fish);
        }
        if (model != null)
            model.transform.localRotation = Quaternion.Euler(0f, 90f + Mathf.Sin(Time.unscaledTime * 0.9f) * 28f, 0f);
    }

    // Frames the item so it fills the picture: fish are already 1.05 m long; other items (a thin bottle, a sock) are
    // measured side-on and the camera zooms to them.
    void FitCamera(bool fish)
    {
        camera.transform.localPosition = new Vector3(0f, 0.35f, -2f);
        camera.orthographicSize = 0.36f;
        if (fish || model == null) return;
        model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        bool found = false;
        var bounds = new Bounds();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found) return;
        float aspect = Texture != null ? (float)Texture.width / Texture.height : 1.5f;
        float wide = Mathf.Max(bounds.size.x, bounds.size.z);
        camera.orthographicSize = Mathf.Max(0.08f, Mathf.Max(bounds.size.y * 0.5f, wide * 0.5f / aspect) * 1.25f);
        // Keep the camera's tilt; aim it at the item's centre.
        Vector3 centre = root.transform.InverseTransformPoint(bounds.center);
        camera.transform.localPosition = centre - camera.transform.localRotation * Vector3.forward * 2f;
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        if (model != null) UnityEngine.Object.Destroy(model);
        model = null;
        shown = null;
    }
}
