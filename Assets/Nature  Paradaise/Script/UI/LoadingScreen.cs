using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One persistent cover shared by scene launch, save restoration and interior transitions.
/// It shows the painted Nature Paradise scene with a thin progress bar near the bottom; a puppy chasing a ball
/// runs along the bar's leading edge. Callers may report real progress with <see cref="Report"/>; without it the
/// bar creeps forward on its own, and when the last owner hides the cover the bar runs to the end before fading out.
/// </summary>
public sealed class LoadingScreen : MonoBehaviour
{
    public static LoadingScreen Instance { get; private set; }
    public static bool IsVisible => Instance != null && Instance.owners.Count > 0;

    // Layout taken from the 1920x1080 reference: the bar runs across ~79% of the width, 88.7% down the screen.
    const float RefHeight = 1080f, BarMargin = .102f, BarCenterY = 958.5f, BarHeight = 18f;
    // Puppy frames: an 8-frame in-place run loop (400x288, head-aligned) drawn at 58%; its left edge trails the bar edge by DogBack.
    const float DogWidth = 232f, DogHeight = 167f, DogBack = 100f, DogFps = 12f;
    // The ball rolls and hops just ahead of the puppy's nose.
    const float BallSize = 40f, BallAhead = -4f, BallHop = 9f, BallHopsPerSecond = 2.4f, BallSpinDegPerSecond = -420f;
    const float BarSmoothing = .35f, BarMaxSpeed = .3f;
    const float FinishSeconds = .45f, FadeSeconds = .3f;
    static readonly Color Track = new(.95f, .90f, .79f, 1f);
    static readonly Color FillColor = new(.59f, .75f, .43f, 1f);

    readonly HashSet<object> owners = new();
    PlayerController player;
    TimeManager clock;
    CanvasGroup group;
    RectTransform barRect, fillRect, dogRect, ballRect;
    Image dogImage;
    Sprite[] dogFrames;
    float openedAt, reported, shown, velocity, finishStart = -1f;

    /// <summary>Covers the viewport immediately. Multiple loading stages can hold independent ownership.</summary>
    public static void Show(object owner)
    {
        if (owner == null) return;
        if (Instance == null) new GameObject("LoadingScreen_Runtime", typeof(RectTransform)).AddComponent<LoadingScreen>();
        var screen = Instance;
        bool opening = screen.owners.Count == 0;
        screen.owners.Add(owner);
        screen.gameObject.SetActive(true);
        if (opening && screen.finishStart < 0f) { screen.openedAt = Time.unscaledTime; screen.reported = 0f; screen.shown = 0f; screen.velocity = 0f; }
        screen.finishStart = -1f;
        screen.group.alpha = 1f;
        screen.BindContext();
        screen.Draw();
        GameplayInput.ConsumeCurrentFrame();
    }

    /// <summary>Reveals gameplay only when every loading stage has finished; the bar completes, then the cover fades.</summary>
    public static void Hide(object owner)
    {
        if (Instance == null || owner == null || !Instance.owners.Remove(owner) || Instance.owners.Count > 0) return;
        Instance.ReleaseContext();
        Instance.finishStart = Time.unscaledTime;
        GameplayInput.ConsumeCurrentFrame();
    }

    /// <summary>Real progress from 0 to 1 (only ever moves the bar forward).</summary>
    public static void Report(float progress)
    {
        if (Instance != null && Instance.owners.Count > 0) Instance.reported = Mathf.Max(Instance.reported, Mathf.Clamp01(progress));
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; DontDestroyOnLoad(gameObject);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, RefHeight); scaler.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        var black = GameplayHUDStyle.Rect("Opaque Base", transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
        black.color = new Color(.05f, .09f, .06f, 1f); black.raycastTarget = true;

        // The painting covers the screen, pinned to the top so the title stays visible; wide phones lose only foliage.
        var art = Resources.Load<Sprite>("UI/Loading/loading_latar");
        if (art != null)
        {
            var rect = GameplayHUDStyle.Rect("Background", transform, new Vector2(.5f, 1f), new Vector2(.5f, 1f));
            rect.pivot = new Vector2(.5f, 1f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = art; image.raycastTarget = false;
            var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.rect.width / art.rect.height;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        }

        // Bar: positioned against the screen so it stays visible whatever the aspect ratio.
        barRect = GameplayHUDStyle.Rect("Progress Track", transform, new Vector2(BarMargin, 1f), new Vector2(1f - BarMargin, 1f));
        barRect.pivot = new Vector2(.5f, .5f);
        barRect.sizeDelta = new Vector2(0, BarHeight);
        barRect.anchoredPosition = new Vector2(0, -BarCenterY * BottomScale());
        var shadow = GameplayHUDStyle.Rect("Shadow", barRect, Vector2.zero, Vector2.one);
        shadow.offsetMin = new Vector2(-2, -4); shadow.offsetMax = new Vector2(2, 1);
        Rounded(shadow, new Color(0, 0, 0, .22f));
        Rounded(barRect, Track);
        fillRect = GameplayHUDStyle.Rect("Fill", barRect, Vector2.zero, new Vector2(0, 1));
        fillRect.pivot = new Vector2(0, .5f);
        Rounded(fillRect, FillColor);

        var frames = new List<Sprite>();
        for (int i = 0; ; i++)
        {
            var frame = Resources.Load<Sprite>("UI/Loading/loading_anjing_" + i);
            if (frame == null) break;
            frames.Add(frame);
        }
        dogFrames = frames.ToArray();
        if (dogFrames.Length > 0)
        {
            dogRect = GameplayHUDStyle.Rect("Puppy", barRect, new Vector2(0, .5f), new Vector2(0, .5f));
            dogRect.pivot = Vector2.zero;
            dogRect.sizeDelta = new Vector2(DogWidth, DogHeight);
            dogImage = dogRect.gameObject.AddComponent<Image>();
            dogImage.raycastTarget = false; dogImage.preserveAspect = true;
            dogImage.sprite = dogFrames[0];
        }

        var ball = Resources.Load<Sprite>("UI/Loading/loading_bola");
        if (ball != null)
        {
            ballRect = GameplayHUDStyle.Rect("Ball", barRect, new Vector2(0, .5f), new Vector2(0, .5f));
            ballRect.pivot = new Vector2(.5f, .5f);
            ballRect.sizeDelta = new Vector2(BallSize, BallSize);
            var ballImage = ballRect.gameObject.AddComponent<Image>();
            ballImage.sprite = ball; ballImage.raycastTarget = false; ballImage.preserveAspect = true;
        }

        SceneManager.sceneLoaded += SceneLoaded;
        gameObject.SetActive(false);
    }

    /// <summary>On screens wider than 16:9 the bar moves up a little so it never sits on the very edge.</summary>
    static float BottomScale()
    {
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        return aspect > 16f / 9f + .01f ? .965f : 1f;
    }

    static void Rounded(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<MainMenuRoundedImage>();
        image.color = color; image.radius = BarHeight * .5f; image.borderWidth = 0; image.raycastTarget = false;
    }

    void SceneLoaded(Scene scene, LoadSceneMode mode) { if (owners.Count > 0) BindContext(); }
    void BindContext()
    {
        var nextClock = TimeManager.Instance;
        var nextPlayer = SaveManager.Instance != null && SaveManager.Instance.playerInv != null
            ? SaveManager.Instance.playerInv.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
        if (clock != nextClock) { clock?.ReleasePause(this); clock = nextClock; }
        if (player != nextPlayer) { player?.ReleaseMovementLock(this); player = nextPlayer; }
        clock?.AcquirePause(this); player?.AcquireMovementLock(this);
        WorldInteractionPrompt.AcquireSuppression(this);
    }
    void ReleaseContext()
    {
        clock?.ReleasePause(this); player?.ReleaseMovementLock(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        clock = null; player = null;
    }

    void Update()
    {
        if (finishStart >= 0f)
        {
            float t = Time.unscaledTime - finishStart;
            shown = Mathf.Lerp(shown, 1f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f));
            if (t > FinishSeconds) shown = 1f;
            group.alpha = 1f - Mathf.Clamp01((t - FinishSeconds) / FadeSeconds);
            if (t >= FinishSeconds + FadeSeconds)
            {
                finishStart = -1f; group.alpha = 1f;
                gameObject.SetActive(false);
                return;
            }
        }
        else
        {
            // Without reports the bar still moves: it eases towards 85% and waits there for the real finish.
            float creep = .85f * (1f - Mathf.Exp(-(Time.unscaledTime - openedAt) / 2.2f));
            float target = Mathf.Min(.97f, Mathf.Max(reported, creep));
            // Eased and speed-capped so a jump in reported progress never makes the puppy dash.
            shown = Mathf.SmoothDamp(shown, target, ref velocity, BarSmoothing, BarMaxSpeed, Time.unscaledDeltaTime);
        }
        Draw();
    }

    void Draw()
    {
        if (barRect == null) return;
        barRect.anchoredPosition = new Vector2(0, -BarCenterY * BottomScale());
        float width = barRect.rect.width;
        float fill = Mathf.Max(BarHeight, width * shown);
        fillRect.sizeDelta = new Vector2(fill, 0);
        fillRect.gameObject.SetActive(shown > .002f);
        float time = Time.unscaledTime - openedAt, ground = BarHeight * .5f - 9f;
        float dogLeft = width * shown - DogBack;
        if (dogRect != null)
        {
            dogRect.anchoredPosition = new Vector2(dogLeft, ground);
            dogImage.sprite = dogFrames[Mathf.FloorToInt(time * DogFps) % dogFrames.Length];
        }
        if (ballRect != null)
        {
            // Small hops (|sin|) with a gentle forward/back sway so the puppy seems to chase it.
            float hop = Mathf.Abs(Mathf.Sin(time * Mathf.PI * BallHopsPerSecond)) * BallHop;
            float sway = Mathf.Sin(time * 1.7f) * 5f;
            ballRect.anchoredPosition = new Vector2(dogLeft + DogWidth + BallAhead + sway, ground + BallSize * .5f + hop);
            ballRect.localEulerAngles = new Vector3(0, 0, time * BallSpinDegPerSecond);
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        ReleaseContext();
        if (Instance == this) Instance = null;
    }
}
