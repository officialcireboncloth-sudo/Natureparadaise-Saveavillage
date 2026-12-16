using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Fishing actions share the gameplay HUD. The strike cue follows the bobber.</summary>
[DisallowMultipleComponent]
public sealed class FishingOverlayUI : MonoBehaviour
{
    const float ReelPanelHeight = 218f;

    static readonly Color ActionColor = new(.95f, .94f, .89f, 1f);
    static readonly Color Danger = new(.93f, .48f, .40f, 1f);
    static readonly Color PaperInk = new Color32(39, 65, 57, 255);
    static readonly Color PaperMuted = new Color32(86, 102, 92, 255);

    [SerializeField] FishingUITheme imageSlots;
    FishingSystem fishing;
    Camera worldCamera;
    RectTransform safe, biteCard, reelPanel, collectionButton;
    RectTransform biteTimer, fishZone, reelCursor, progressFill, stressFill;
    Image cursorColor;
    Image stressColor;
    Sprite trackArtwork, zoneArtwork, progressArtwork, tensionArtwork, bobberArtwork, fishArtwork, strikeArtwork;
    TMP_Text reelTitle, reelInstruction, progressText, stressText;
    FishingHoldButton reelHold;
    GameObject canvasObject;

    public bool ReelHeld => isActiveAndEnabled && fishing != null && fishing.State == FishingState.Minigame &&
        reelHold != null && reelHold.Held;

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
        PlaceNearBobber(reelPanel, 544f, ReelPanelHeight);
        progressFill.anchorMax = new(fishing.CatchProgress, 1f);
        stressFill.anchorMax = new(fishing.LineStress, 1f);
        bool strained = fishing.LineStress >= .65f;
        stressColor.color = strained ? new Color(1f, .48f, .30f) : Color.white;
        stressText.color = strained ? Danger : GameplayHUDStyle.Muted;
        progressText.text = $"Tarikan  {Mathf.RoundToInt(fishing.CatchProgress * 100f)}%";
        stressText.text = $"Tegang  {Mathf.RoundToInt(fishing.LineStress * 100f)}%";

        fishZone.anchorMin = new(fishing.ReelZoneMin, 0f);
        fishZone.anchorMax = new(fishing.ReelZoneMax, 1f);
        reelCursor.anchorMin = reelCursor.anchorMax = new(fishing.ReelPosition, .5f);
        cursorColor.color = Color.white;

        string hold = Application.isMobilePlatform ? "Tahan panel" :
            fishing.CanReelWithMouse ? $"Tahan klik kiri atau {fishing.ReelKey}" : $"Tahan {fishing.ReelKey}";
        if (!fishing.ReelStarted)
        {
            reelTitle.text = fishing.NeedsHookRelease ? "Lepas tombol dulu" : "Tarik ikan";
            reelTitle.color = ActionColor;
            reelInstruction.text = $"{hold} untuk masuk ke hijau";
        }
        else if (strained)
        {
            reelTitle.text = "Lepas sekarang";
            reelTitle.color = Danger;
            reelInstruction.text = "Senar terlalu tegang";
        }
        else if (fishing.ReelInZone)
        {
            reelTitle.text = "Jaga di zona hijau";
            reelTitle.color = GameplayHUDStyle.Accent;
            reelInstruction.text = "Tahan ke kanan · Lepas ke kiri";
        }
        else if (fishing.ReelPosition < fishing.ReelZoneMin)
        {
            reelTitle.text = hold;
            reelTitle.color = ActionColor;
            reelInstruction.text = "Masukkan indikator ke zona hijau";
        }
        else
        {
            reelTitle.text = "Lepas sebentar";
            reelTitle.color = ActionColor;
            reelInstruction.text = "Geser indikator kembali ke zona hijau";
        }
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
        if (imageSlots == null) imageSlots = Resources.Load<FishingUITheme>("UI/FishingUITheme");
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
        var panel = GameplayHUDStyle.Surface(reelPanel, Color.white,
            artwork: imageSlots?.panel ?? GameplayHUDStyle.PanelArtwork);
        panel.raycastTarget = Application.isMobilePlatform;
        reelHold = reelPanel.gameObject.AddComponent<FishingHoldButton>();

        reelTitle = Label("Reel Action", reelPanel, "", 27, new(.06f, .76f), new(.94f, .93f), ActionColor, TextAlignmentOptions.Center);
        reelTitle.fontStyle = FontStyles.Bold;
        reelInstruction = Label("Reel Instruction", reelPanel, "", 21, new(.04f, .62f), new(.96f, .76f),
            GameplayHUDStyle.TextColor, TextAlignmentOptions.Center);
        reelInstruction.fontSizeMin = 19;

        var trackFrame = GameplayHUDStyle.Rect("Fish Track", reelPanel, new(.065f, .37f), new(.935f, .57f));
        GameplayHUDStyle.Surface(trackFrame, Color.white, 8f, trackArtwork);
        var track = GameplayHUDStyle.Rect("Track Interior", trackFrame, Vector2.zero, Vector2.one);
        track.offsetMin = new Vector2(6f, 5f);
        track.offsetMax = new Vector2(-6f, -5f);
        fishZone = GameplayHUDStyle.Rect("Fish Target Zone", track, new(.35f, 0f), new(.65f, 1f));
        GameplayHUDStyle.Surface(fishZone, Color.white, 5f, zoneArtwork);
        if (fishArtwork != null)
        {
            var icon = GameplayHUDStyle.Rect("Fish", fishZone, new(.12f, .12f), new(.88f, .88f)).gameObject.AddComponent<Image>();
            icon.sprite = fishArtwork;
            icon.color = Color.white;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }
        reelCursor = GameplayHUDStyle.Rect("Reel Position", track, Vector2.one * .5f, Vector2.one * .5f);
        reelCursor.sizeDelta = new Vector2(14f, 54f);
        cursorColor = Artwork(reelCursor, bobberArtwork);

        progressText = Label("Catch Progress", reelPanel, "", 19, new(.065f, .14f), new(.47f, .30f), GameplayHUDStyle.TextColor);
        progressFill = Bar(reelPanel, "Progress", new(.065f, .105f), new(.47f, .15f), progressArtwork);
        stressText = Label("Line Tension", reelPanel, "", 19, new(.53f, .14f), new(.935f, .30f), GameplayHUDStyle.Muted);
        stressFill = Bar(reelPanel, "Tension", new(.53f, .105f), new(.935f, .15f), tensionArtwork);
        stressColor = stressFill.GetComponent<Image>();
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
