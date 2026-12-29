using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Brings the baked "Nature Paradise" main menu to life: plays the looping bay video over the still frame,
/// moves the sage pill to the hovered entry, fills the save card, drifts the petals and fades the menu in.
/// The objects themselves live in MainMenu.prefab (Nature Paradise > UI > Main Menu > Bake Nature Look).
/// </summary>
[DisallowMultipleComponent]
public sealed class MainMenuNatureLook : MonoBehaviour
{
    [Header("Baked objects")]
    [SerializeField] RawImage video;
    [SerializeField] VideoClip videoClip;
    [SerializeField] RectTransform logo;
    [SerializeField] RectTransform card;
    [SerializeField] Button cardButton;
    [SerializeField] TMP_Text cardName;
    [SerializeField] TMP_Text cardDetail;
    [SerializeField] TMP_Text studio;
    [SerializeField] RectTransform petalLayer;
    [SerializeField] GameObject mainPanel;
    // The Settings screen has its own big title in the logo's place.
    [SerializeField] GameObject settingsPanel;
    [SerializeField] Button startButton;
    [SerializeField] Button loadButton;
    [SerializeField] Material shadowMaterial;
    [SerializeField] Material plainMaterial;

    [Header("Colors")]
    [SerializeField] Color ink = new(.17f, .21f, .16f, 1f);
    [SerializeField] Color textLight = new(1f, .99f, .95f, 1f);
    [SerializeField] Color pill = new(.85f, .91f, .77f, .97f);
    [SerializeField] Color pillPressed = new(.75f, .84f, .66f, 1f);

    sealed class Item
    {
        public Button button;
        public RawImage pill;
        public RectTransform rect, label;
        public TMP_Text text, arrow;
        public CanvasGroup group;
        public float active;
        public bool shadowed;
    }

    sealed class Petal
    {
        public RectTransform rect;
        public float x, y, fall, drift, phase, freq, spin, angle;
    }

    readonly List<Item> items = new();
    readonly List<Petal> petals = new();
    Canvas canvas;
    CanvasGroup logoGroup, cardGroup;
    VideoPlayer player;
    RenderTexture target;
    float introStart, videoAlpha;
    bool keyboardMode, started;
    Vector3 lastMouse;

    /// <summary>Called by MainMenuController.Awake before the first panel is shown.</summary>
    public void Begin()
    {
        if (started) return;
        started = true;
        canvas = GetComponent<Canvas>();
        introStart = Time.unscaledTime;
        if (logo != null) logoGroup = Group(logo.gameObject);
        if (card != null) cardGroup = Group(card.gameObject);
        if (cardButton != null)
            cardButton.onClick.AddListener(() =>
            {
                if (loadButton != null && loadButton.interactable) loadButton.onClick.Invoke();
            });
        if (studio != null && !string.IsNullOrEmpty(Application.version))
            studio.text = $"Never Nightmare Studio   <size=70%><alpha=#B0>v{Application.version}</size>";
        CollectItems();
        CollectPetals();
        StartVideo();
    }

    void CollectItems()
    {
        if (mainPanel == null) return;
        foreach (Transform child in mainPanel.transform)
        {
            if (!child.TryGetComponent(out Button button)) continue;
            var item = new Item
            {
                button = button,
                rect = (RectTransform)child,
                pill = child.Find("Pill")?.GetComponent<RawImage>(),
                text = child.Find("Label")?.GetComponent<TMP_Text>(),
                arrow = child.Find("Arrow")?.GetComponent<TMP_Text>(),
                group = Group(child.gameObject),
            };
            if (button.targetGraphic != null) button.targetGraphic.canvasRenderer.SetColor(Color.white);
            if (item.text != null) { item.label = item.text.rectTransform; item.shadowed = item.text.fontSharedMaterial == shadowMaterial; }
            items.Add(item);
        }
    }

    void CollectPetals()
    {
        if (petalLayer == null) return;
        int keep = Application.isMobilePlatform ? 7 : petalLayer.childCount;
        for (int i = 0; i < petalLayer.childCount; i++)
        {
            var rect = (RectTransform)petalLayer.GetChild(i);
            rect.gameObject.SetActive(i < keep);
            if (i >= keep) continue;
            var petal = new Petal { rect = rect };
            Respawn(petal, Random.Range(0f, 1f));
            petals.Add(petal);
        }
    }

    void StartVideo()
    {
        if (video == null || videoClip == null) return;
        bool small = Application.isMobilePlatform;
        target = new RenderTexture(small ? 1280 : 1920, small ? 720 : 1080, 0, RenderTextureFormat.ARGB32) { name = "Menu Bay Video" };
        target.Create();
        video.texture = target;
        video.color = new Color(1f, 1f, 1f, 0f);
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.clip = videoClip;
        player.isLooping = true;
        player.skipOnDrop = true;
        player.waitForFirstFrame = true;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        player.errorReceived += (_, message) =>
        {
            Debug.LogWarning("Main menu video: " + message);
            if (video != null) video.enabled = false;
        };
        player.Play();
    }

    /// <summary>Called whenever the menu switches panels; fills the save card from the newest readable save.</summary>
    public void Refresh()
    {
        if (logo != null) logo.gameObject.SetActive(settingsPanel == null || !settingsPanel.activeSelf);
        if (card == null) return;
        card.gameObject.SetActive(mainPanel != null && mainPanel.activeSelf);

        SaveSlotInfo latest = null;
        for (int slot = 1; slot <= SaveSlots.AutoSaveSlot; slot++)
        {
            SaveSlotInfo info;
            try { info = SaveSlots.ReadInfo(slot); }
            catch (System.Exception) { continue; }
            if (info != null && info.canLoad && (latest == null || info.savedAt > latest.savedAt)) latest = info;
        }
        string account = OnlineSession.Account != null ? OnlineSession.Account.username : null;
        if (cardName != null) cardName.text = string.IsNullOrWhiteSpace(account) ? "Petani" : account;
        if (cardDetail != null)
        {
            if (latest != null)
            {
                GameScheduleData.Date(latest.day, out _, out int season, out int date);
                cardDetail.text = $"Hari {date} \u00b7 {GameScheduleData.SeasonName(season)}";
            }
            else cardDetail.text = "Petualangan baru menanti";
        }
        if (cardButton != null) cardButton.interactable = latest != null;
    }

    void Update()
    {
        if (!started) return;
        if (canvas != null && !canvas.enabled)
        {
            if (player != null && player.isPlaying) player.Pause();
            return;
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        float intro = Time.unscaledTime - introStart;

        if (player != null && player.isPlaying && player.frame > 0 && videoAlpha < 1f)
        {
            videoAlpha = Mathf.MoveTowards(videoAlpha, 1f, dt * 2.5f);
            video.color = new Color(1f, 1f, 1f, videoAlpha);
        }
        if (logoGroup != null)
        {
            float k = Ease(intro / .8f);
            logoGroup.alpha = k;
            logo.localScale = Vector3.one * Mathf.Lerp(.94f, 1f, k);
        }
        if (cardGroup != null) cardGroup.alpha = Ease((intro - .55f) / .6f);
        if (card != null && cardButton != null)
        {
            bool hover = cardButton.interactable && Hovering(card);
            float scale = Mathf.MoveTowards(card.localScale.x, hover ? 1.03f : 1f, dt * .6f);
            card.localScale = new Vector3(scale, scale, 1f);
        }
        UpdateItems(dt, intro);
        UpdatePetals(dt);
    }

    void UpdateItems(float dt, float intro)
    {
        if (items.Count == 0) return;
        Vector3 mouse = Input.mousePosition;
        if ((mouse - lastMouse).sqrMagnitude > 4f) keyboardMode = false;
        lastMouse = mouse;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.Tab)) keyboardMode = true;

        Item focus = null;
        foreach (Item item in items)
            if (item.button.interactable && Hovering(item.rect)) { focus = item; break; }
        if (focus == null && keyboardMode)
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            focus = items.Find(i => i.button.gameObject == selected && i.button.interactable);
        }
        focus ??= items.Find(i => i.button == loadButton && i.button.interactable) ?? items.Find(i => i.button == startButton);

        bool pressed = Input.GetMouseButton(0);
        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            item.active = Mathf.MoveTowards(item.active, item == focus ? 1f : 0f, dt * 7f);
            float k = item.active * item.active * (3f - 2f * item.active);
            if (item.pill != null)
            {
                Color color = pressed && item == focus && Hovering(item.rect) ? pillPressed : pill;
                color.a *= k;
                item.pill.color = color;
            }
            if (item.text != null)
            {
                Color color = Color.Lerp(textLight, ink, k);
                if (!item.button.interactable) color.a = .5f;
                item.text.color = color;
                bool shadow = k < .5f;
                if (shadow != item.shadowed)
                {
                    item.shadowed = shadow;
                    Material material = shadow ? shadowMaterial : plainMaterial;
                    if (material != null) item.text.fontSharedMaterial = material;
                }
            }
            if (item.arrow != null) item.arrow.alpha = k;
            float enter = Ease((intro - .25f - i * .07f) / .45f);
            if (item.group != null) item.group.alpha = enter;
            if (item.label != null)
            {
                float x = 30f + 6f * k - 26f * (1f - enter);
                item.label.offsetMin = new Vector2(x, 0f);
                item.label.offsetMax = new Vector2(x - 94f, 0f);
            }
        }
    }

    void UpdatePetals(float dt)
    {
        if (petals.Count == 0) return;
        Vector2 size = petalLayer.rect.size;
        foreach (Petal petal in petals)
        {
            petal.y -= petal.fall * dt;
            petal.angle += petal.spin * dt;
            petal.phase += petal.freq * dt;
            if (petal.y < -60f) Respawn(petal, 0f);
            petal.rect.anchoredPosition = new Vector2(petal.x + Mathf.Sin(petal.phase) * petal.drift - size.x * .5f, petal.y - size.y * .5f);
            petal.rect.localEulerAngles = new Vector3(0f, 0f, petal.angle);
        }
    }

    void Respawn(Petal petal, float height01)
    {
        Vector2 size = petalLayer.rect.size;
        if (size.x < 1f) size = new Vector2(1920f, 1080f);
        petal.x = Random.Range(size.x * .38f, size.x * 1.02f);
        petal.y = height01 > 0f ? size.y * height01 : size.y + Random.Range(30f, 220f);
        petal.fall = Random.Range(42f, 86f);
        petal.drift = Random.Range(24f, 64f);
        petal.freq = Random.Range(.5f, 1.1f);
        petal.phase = Random.Range(0f, 6.28f);
        petal.spin = Random.Range(-70f, 70f);
        petal.angle = Random.Range(0f, 360f);
    }

    void OnDestroy()
    {
        if (target != null) { target.Release(); Destroy(target); }
    }

    bool Hovering(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy || Input.touchCount > 0 || !Input.mousePresent) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, null);
    }

    static CanvasGroup Group(GameObject target) =>
        target.TryGetComponent(out CanvasGroup group) ? group : target.AddComponent<CanvasGroup>();

    static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
