using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// The one interaction prompt: a small key and a word beside the ring of the thing, without a card.
/// Everything that can be used shares it; what it says is taken apart by <see cref="PromptWords"/>.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class WorldInteractionPrompt : MonoBehaviour
{



    static WorldInteractionPrompt instance;
    static readonly HashSet<Object> SuppressionOwners = new();



    RectTransform panelRect;
    MainMenuRoundedImage panelBackground;
    Camera worldCamera;
    void OnEnable() => WorldInteractionVisuals.EnsureExists();

    int requestFrame = -1;
    float nearestDistance = float.PositiveInfinity;
    Vector3 requestedWorldPosition;
    string requestedText;
    bool requestedCleanStyle;
    bool requestedPointerHold;
    Object requestedOwner;
    Object displayedOwner;
    Transform requestedAnchor, displayedAnchor;
    int displayedFrame = -1;
    System.Action requestedAction, displayedAction;
    Object heldOwner;
    bool pointerActionPerformed;
    /// <summary>Touch hold follows the same displayed interaction owner across its successive slot anchors.</summary>
    public static bool IsHeldFor(Object owner)=>IsDisplayedFor(owner)&&instance.heldOwner==owner;
    internal static void SetPointerHeld(bool held)
    {
        if(instance==null)return;
        if(held)instance.pointerActionPerformed=false;
        instance.heldOwner=held?instance.displayedOwner:null;
    }
    /// <summary>A continuous touch action must not execute again when Button sends its release click.</summary>
    public static void MarkHeldActionPerformed(Object owner)
    {
        if(IsHeldFor(owner))instance.pointerActionPerformed=true;
    }

    /// <summary>
    /// Input in Update belongs to the prompt presented by the preceding LateUpdate,
    /// not whichever nearby component happens to run first this frame.
    /// Callers must also check their current range/availability before consuming input.
    /// </summary>
    public static bool IsDisplayedFor(Object owner)
    {
        if (owner == null || IsSuppressed || instance == null ||
            instance.displayedOwner != owner || instance.displayedFrame < Time.frameCount - 1 ||
            instance.panelRect == null || !instance.panelRect.gameObject.activeInHierarchy)
            return false;
        return !(owner is Behaviour behaviour) || behaviour.isActiveAndEnabled;
    }

    public static bool IsDisplayedFor(Object owner, Transform anchor)
        => IsDisplayedFor(owner) && anchor != null && instance.displayedAnchor == anchor;

    public static bool HasDisplayedPrompt => instance != null && IsDisplayedFor(instance.displayedOwner);

    /// <summary>Visual cues read the same published owner/anchor used by E/F and touch input.</summary>
    public static bool TryGetDisplayedTarget(out Object owner, out Transform anchor, out Vector3 worldPosition)
    {
        owner = null; anchor = null; worldPosition = Vector3.zero;
        if (!HasDisplayedPrompt) return false;
        owner = instance.displayedOwner; anchor = instance.displayedAnchor;
        worldPosition = instance.displayedWorldPosition;
        return anchor == null || anchor.gameObject.activeInHierarchy;
    }
    Vector3 displayedWorldPosition;

    /// <summary>Returns the exact anchor the player was shown, so an action cannot silently switch targets.</summary>
    public static bool TryGetDisplayedAnchor(Object owner,out Transform anchor)
    {anchor=IsDisplayedFor(owner)?instance.displayedAnchor:null;return anchor!=null;}

    /// <summary>Tools may act without a world prompt, but cannot take input from another visible interaction.</summary>
    public static bool AllowsAction(Object owner)
    {
        if (owner == null || IsSuppressed || !CoopSession.Allows(owner)) return false;
        if (!HasDisplayedPrompt || IsDisplayedFor(owner)) return true;
        // Farming, seeds, eating and held-item hints share one player action context.
        // A world object (door/NPC/animal/etc.) never grants that access to the player.
        return owner is Component action && instance.displayedOwner is Component prompt &&
            action.gameObject == prompt.gameObject && action.GetComponent<PlayerController>() != null;
    }

    /// <summary>
    /// Minta prompt tampil pada frame ini. Jika beberapa object meminta bersamaan,
    /// object terdekat yang dipilih.
    /// </summary>
    public static void Request(Object owner, Transform anchor, string text, float distance, float height = 1.2f,
        System.Action action = null, bool holdToAct = false)
    {
        if (anchor == null || IsSuppressed)
            return;

        RequestInternal(owner, anchor.position + Vector3.up * height, text, distance, false, anchor, action, holdToAct);
    }

    /// <summary>Prompt ringkas tanpa panel gelap, cocok untuk aksi yang terus tersedia pada player.</summary>
    public static void RequestClean(Object owner, Transform anchor, string text, float distance, float height = 1.2f)
    {
        if (anchor == null || IsSuppressed)
            return;

        RequestInternal(owner,anchor.position+Vector3.up*height,text,distance,true,anchor);
    }

    public static void Request(Object owner, Vector3 worldPosition, string text, float distance, Transform targetAnchor = null)
    {
        RequestInternal(owner,worldPosition,text,distance,false,targetAnchor);
    }

    static void RequestInternal(Object owner, Vector3 worldPosition, string text, float distance, bool cleanStyle,
        Transform anchor = null, System.Action action = null, bool holdToAct = false)
    {
        if (owner == null || string.IsNullOrWhiteSpace(text) || IsSuppressed || !CoopSession.Allows(owner))
            return;

        EnsureExists();
        if (instance == null)
            return;

        int frame = Time.frameCount;
        if (instance.requestFrame != frame)
        {
            instance.requestFrame = frame;
            instance.nearestDistance = float.PositiveInfinity;
            instance.requestedOwner = null;
        }

        // Preserve the visible target across near-equal distances, independent of Update order.
        bool tied = Mathf.Abs(distance - instance.nearestDistance) <= .02f;
        if (tied && instance.requestedOwner != null)
        {
            if (instance.requestedOwner == instance.displayedOwner) return;
            if (owner != instance.displayedOwner && owner.GetInstanceID() > instance.requestedOwner.GetInstanceID()) return;
        }
        else if (distance > instance.nearestDistance)
            return;

        instance.nearestDistance = distance;
        instance.requestedWorldPosition = worldPosition;
        instance.requestedText = text;
        instance.requestedCleanStyle = cleanStyle;
        instance.requestedOwner = owner;
        instance.requestedAnchor = anchor;
        instance.requestedAction = action;
        instance.requestedPointerHold = holdToAct;
    }

    /// <summary>Touch/click executes the same visible target; its callback rechecks live range.</summary>
    public static bool InvokeDisplayedAction()
    {
        if(instance!=null&&instance.pointerActionPerformed)
        {instance.pointerActionPerformed=false;return false;}
        if(instance==null||!HasDisplayedPrompt||instance.displayedAction==null||
           GameplayPauseMenu.BlocksGameplayInput||GameplayInput.ConsumedThisFrame)return false;
        var action=instance.displayedAction;
        action();GameplayInput.ConsumeCurrentFrame();return true;
    }

    /// <summary>True ketika minimal satu modal UI sedang menahan world prompt.</summary>
    public static bool IsSuppressed
    {
        get
        {
            // Membersihkan owner yang hancur saat scene berganti meskipun OnDisable tidak sempat
            // melepas lock, sehingga prompt tidak dapat terkunci permanen.
            if (SuppressionOwners.Count > 0)
                SuppressionOwners.RemoveWhere(IsMissingOwner);
            return SuppressionOwners.Count > 0;
        }
    }

    static bool IsMissingOwner(Object owner) => owner == null;
    public static bool IsSuppressedExcept(Object owner)
    {
        SuppressionOwners.RemoveWhere(IsMissingOwner);
        foreach(var candidate in SuppressionOwners) if(candidate!=owner) return true;
        return false;
    }

    /// <summary>
    /// Menyembunyikan world prompt selama modal milik owner terbuka. Set multi-owner
    /// mencegah satu modal menampilkan prompt ketika modal lain masih aktif.
    /// </summary>
    public static void AcquireSuppression(Object owner)
    {
        if (owner == null)
            return;

        SuppressionOwners.Add(owner);
        if (instance != null) instance.displayedOwner = null;
        if (instance != null && instance.panelRect != null)
            instance.Hide();
    }

    /// <summary>Melepas suppression milik owner tanpa memengaruhi modal lain.</summary>
    public static void ReleaseSuppression(Object owner)
    {
        if (owner != null)
            SuppressionOwners.Remove(owner);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureExists()
    {
        if (instance != null)
            return;

        instance = FindFirstObjectByType<WorldInteractionPrompt>();
        if (instance != null)
            return;

        GameObject root = new("WorldInteractionPrompt_Runtime", typeof(RectTransform));
        instance = root.AddComponent<WorldInteractionPrompt>();
        DontDestroyOnLoad(root);
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        BuildUI();
    }

    void LateUpdate()
    {
        displayedOwner = null;
        displayedAction = null;
        displayedFrame = -1;
        if (panelRect == null)
            return;

        if (IsSuppressed || GameplayPauseMenu.IsOpen || requestFrame != Time.frameCount)
        {
            Hide();
            return;
        }

        if (worldCamera == null || !worldCamera.isActiveAndEnabled)
            worldCamera = Camera.main;

        if (worldCamera == null)
        {
            Hide();
            return;
        }

        Vector3 viewport = worldCamera.WorldToViewportPoint(requestedWorldPosition);
        if(viewport.z<=0 || viewport.x<0 || viewport.x>1 || viewport.y<0 || viewport.y>1)
        {
            Hide();
            return;
        }
        Write(requestedText);
        panelRect.gameObject.SetActive(true);
        panelBackground.raycastTarget = requestedAction != null || requestedPointerHold;
        if (panelBackground.raycastTarget) EnsureEventSystem();
        displayedOwner = requestedOwner;
        displayedAnchor = requestedAnchor;
        displayedWorldPosition = requestedWorldPosition;
        displayedFrame = Time.frameCount;
        displayedAction=requestedAction;
        Place();
        if(heldOwner!=null&&heldOwner!=displayedOwner)
        {heldOwner=null;pointerActionPerformed=true;}
    }

    // ---------- The card beside the thing ----------

    const int MostRows = 6;
    const float CapHeight = 28f, RowStep = 35f, WidestInfo = 320f;
    sealed class Line { public RectTransform root, cap; public TMP_Text before, key, after; }
    readonly Line[] lines = new Line[MostRows];
    RectTransform sheet;
    TMP_Text titleText, infoText;
    RectTransform starRow;
    const float StarSize = 24f;
    Material shaded;
    CanvasGroup group;
    string shownText;
    Object shownOwner;
    Vector2 cardSize;
    float opacity, firstRow;
    static bool Touch => PhoneView.Active || Application.isMobilePlatform;

    void BuildUI()
    {
        var canvas = ConnectStyle.Canvas(transform, "Petunjuk Aset", 205);
        sheet = (RectTransform)canvas.transform;
        var holder = ConnectStyle.Stretch("Holder", sheet);
        group = holder.gameObject.AddComponent<CanvasGroup>();
        panelRect = Middle("Interaction", holder, 200f, 60f);
        // Nothing to see, but a finger can press it.
        panelBackground = ConnectStyle.Fill(panelRect, Color.clear, 0f);
        var button = panelRect.gameObject.AddComponent<Button>(); button.targetGraphic = panelBackground; button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => InvokeDisplayedAction());
        panelRect.gameObject.AddComponent<WorldPromptHoldInput>();
        titleText = Word("Title", panelRect); titleText.fontSize = 18;
        infoText = Word("Info", panelRect); infoText.fontSize = 15; infoText.alignment = TextAlignmentOptions.TopLeft; infoText.textWrappingMode = TextWrappingModes.Normal;
        starRow = ConnectStyle.Px("Stars", panelRect, 0, 0, StarSize * 5 + 8f, StarSize);
        for (int i = 0; i < MostRows; i++)
        {
            var line = lines[i] = new Line { root = ConnectStyle.Px("Line", panelRect, 0, 0, 300, CapHeight) };
            line.before = Word("Before", line.root);
            line.cap = ConnectStyle.Px("Key", line.root, 0, 0, CapHeight, CapHeight);
            var under = ConnectStyle.Stretch("Shade", line.cap); under.offsetMin = new Vector2(-1f, -2.5f); under.offsetMax = new Vector2(1f, -1f);
            ConnectStyle.Fill(under, new Color(.05f, .04f, .04f, .35f), 8f);
            ConnectStyle.Fill(ConnectStyle.Stretch("Edge", line.cap), GameLook.Faint, 7f);
            var face = ConnectStyle.Stretch("Face", line.cap); face.offsetMin = new Vector2(0, 2.5f);
            ConnectStyle.Fill(face, GameLook.Bright, 7f);
            line.key = Word("Letter", face); line.key.fontSharedMaterial = line.key.font.material; line.key.fontSize = 16; line.key.color = GameLook.Brown; line.key.alignment = TextAlignmentOptions.Center;
            line.after = Word("After", line.root);
        }
        panelRect.gameObject.SetActive(false); EnsureEventSystem();
    }

    static RectTransform Middle(string name, Transform parent, float w, float h)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        rect.sizeDelta = new Vector2(w, h); return rect;
    }

    TMP_Text Word(string name, Transform parent)
    {
        var text = ConnectStyle.Label(name, parent, "", 19, 0, 0, 200, CapHeight, GameLook.Bright);
        text.enableAutoSizing = false; text.overflowMode = TextOverflowModes.Overflow; text.fontSharedMaterial = Shaded(text.font); return text;
    }

    // Without a card behind them the letters carry their own soft shadow. Both switches stay on: this is the pair that
    // TextMesh Pro's own "Drop Shadow" material keeps in a build.
    Material Shaded(TMP_FontAsset font)
    {
        if (shaded != null) return shaded;
        shaded = new Material(font.material) { name = "Petunjuk bayangan", hideFlags = HideFlags.HideAndDontSave };
        shaded.EnableKeyword("OUTLINE_ON"); shaded.EnableKeyword("UNDERLAY_ON"); shaded.SetFloat("_OutlineWidth", 0f);
        shaded.SetColor("_UnderlayColor", new Color(.05f, .04f, .04f, .85f)); shaded.SetFloat("_UnderlayOffsetX", .15f); shaded.SetFloat("_UnderlayOffsetY", -.35f);
        shaded.SetFloat("_UnderlayDilate", .35f); shaded.SetFloat("_UnderlaySoftness", .4f);
        return shaded;
    }

    void OnDestroy() { if (shaded != null) Destroy(shaded); }

    void Hide()
    {
        if (panelRect.gameObject.activeSelf) panelRect.gameObject.SetActive(false);
        opacity = 0f; shownOwner = null;
    }

    static float Put(TMP_Text text, string value, float x, float y)
    {
        bool used = value.Length > 0; text.gameObject.SetActive(used); if (!used) return 0f;
        text.text = value; float wide = text.GetPreferredValues(value).x;
        text.rectTransform.sizeDelta = new Vector2(wide + 2f, CapHeight); text.rectTransform.anchoredPosition = new Vector2(x, -y); return wide;
    }

    void Write(string text)
    {
        if (shownText == text) return;
        shownText = text;
        var said = PromptWords.Read(text); int rows = Mathf.Min(said.actions.Count, MostRows);
        // A bare name says what the player already sees; only a title with more to tell stays.
        string title = rows > 0 && said.stars < 0 && said.title.IndexOf(' ') < 0 ? "" : said.title;
        float y = 0f, wide = Put(titleText, title, 0f, 0f);
        firstRow = CapHeight * .5f;
        if (title.Length > 0) y += CapHeight;
        starRow.gameObject.SetActive(said.stars >= 0);
        if (said.stars >= 0)
        {
            MenuStage.Rate(starRow, said.stars, StarSize, GameLook.Gold); starRow.anchoredPosition = new Vector2(0f, -y);
            y += StarSize + 8f; wide = Mathf.Max(wide, starRow.sizeDelta.x);
        }
        bool touch = Touch;
        for (int i = 0; i < MostRows; i++)
        {
            var line = lines[i]; line.root.gameObject.SetActive(i < rows);
            if (i >= rows) continue;
            var (verb, key, action) = said.actions[i];
            float x = Put(line.before, verb != "Tekan" ? verb : touch ? "Ketuk" : "", 0f, 0f); if (x > 0f) x += 8f;
            line.cap.gameObject.SetActive(!touch);
            if (!touch)
            {
                line.key.text = key; float w = Mathf.Max(CapHeight, line.key.GetPreferredValues(key).x + 16f);
                line.cap.sizeDelta = new Vector2(w, CapHeight); line.cap.anchoredPosition = new Vector2(x, 0f);
                line.key.rectTransform.sizeDelta = new Vector2(w, CapHeight - 2.5f); x += w + 9f;
            }
            x += Put(line.after, touch ? "untuk " + PromptWords.Small(action) : PromptWords.Large(action), x, 0f);
            line.root.anchoredPosition = new Vector2(0f, -y); wide = Mathf.Max(wide, x); y += RowStep;
        }
        if (rows > 0) y -= RowStep - CapHeight;
        infoText.gameObject.SetActive(said.info.Length > 0);
        if (said.info.Length > 0)
        {
            float most = Mathf.Max(WidestInfo, wide); y += 3f;
            infoText.text = said.info; var size = infoText.GetPreferredValues(said.info, most, 0f);
            infoText.rectTransform.sizeDelta = new Vector2(Mathf.Min(size.x + 2f, most), size.y + 2f); infoText.rectTransform.anchoredPosition = new Vector2(0f, -y);
            wide = Mathf.Max(wide, infoText.rectTransform.sizeDelta.x); y += size.y;
        }
        cardSize = new Vector2(wide + 2f, y); panelRect.sizeDelta = cardSize;
        // The finger gets more room than the letters take.
        float more = touch ? Mathf.Max(0f, 76f - y) * .5f : 0f; panelBackground.raycastPadding = new Vector4(touch ? -24f : 0f, -more, touch ? -24f : 0f, -more);
    }

    // Just above the right edge of the ring; on its left where the screen ends.
    void Place()
    {
        bool own = nearestDistance <= 0f;
        Vector3 point = WorldInteractionVisuals.MarkedPoint(requestedAnchor) ?? (requestedAnchor != null ? requestedAnchor.position : requestedWorldPosition);
        // About the player the words stand off a little, not to cover them.
        if (own) point = requestedAnchor != null ? Vector3.Lerp(requestedAnchor.position, requestedWorldPosition, .62f) : requestedWorldPosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet, worldCamera.WorldToScreenPoint(point), null, out Vector2 at);
        Vector2 half = sheet.rect.size * .5f;
        float away = (own ? 62f : 50f) + (starRow.gameObject.activeSelf ? 22f : 0f), rise = own ? 0f : 24f, side = at.x + away + cardSize.x > half.x - 24f ? -1f : 1f;
        // The first row sits at this height; more rows go down from it.
        float left = at.x + (side > 0f ? away : -away - cardSize.x), top = at.y + rise + firstRow;
        left = Mathf.Clamp(left, -half.x + 24f, half.x - cardSize.x - 24f); top = Mathf.Clamp(top, -half.y + cardSize.y + 130f, half.y - 40f);
        panelRect.anchoredPosition = new Vector2(left + cardSize.x * .5f, top - cardSize.y * .5f);
        opacity = shownOwner == displayedOwner ? Mathf.MoveTowards(opacity, 1f, Time.unscaledDeltaTime / .12f) : .25f;
        shownOwner = displayedOwner; group.alpha = opacity;
    }

    void EnsureEventSystem()
    {
        if(EventSystem.current!=null)return;
        var events=new GameObject("World Interaction EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
        events.transform.SetParent(transform,false);
    }
}

sealed class WorldPromptHoldInput : MonoBehaviour,IPointerDownHandler,IPointerUpHandler
{
    public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)WorldInteractionPrompt.SetPointerHeld(true);}
    public void OnPointerUp(PointerEventData e)=>WorldInteractionPrompt.SetPointerHeld(false);
    void OnDisable()=>WorldInteractionPrompt.SetPointerHeld(false);
}
