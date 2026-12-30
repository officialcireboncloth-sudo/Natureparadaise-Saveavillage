using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HP over a head, drawn on the screen so that leaves and grass never hide it: the name, and under it a slim bar that
/// starts in a small disc with the level, coloured by how dangerous that is. What was just lost stays pale for a moment. A
/// fine notch shows where a wild animal grows weak and can be nursed; then the bar glows amber. Red for wild animals
/// (<see cref="Quarry"/>), green for the dog and the tamed ones that fight for the player.
/// </summary>
public sealed class HeadBar
{
    const float Width = 92f, KingWidth = 126f, Height = 6f, Rim = 3f, Disc = 19f;
    static readonly Color Dark = new(.09f, .07f, .06f, .72f), Enemy = new(.92f, .29f, .24f), Friend = new(.42f, .82f, .46f), Weak = new(1f, .6f, .22f), Lost = new(1f, .93f, .8f), Faint = new(1f, .74f, .28f), Ink = new(.15f, .1f, .07f);
    static readonly Color[] Dangers = { new(.66f, .86f, .52f), new(1f, .84f, .36f), new(1f, .66f, .32f), new(.98f, .46f, .38f), new(.84f, .58f, .96f) };
    static Color Danger(int level) => Dangers[level < 4 ? 0 : level < 7 ? 1 : level < 10 ? 2 : level < 13 ? 3 : 4];

    readonly bool friend;
    RectTransform root, fill, ghost;
    CanvasGroup group;
    Image fillFace, back, disc, discBack, notch;
    TextMeshProUGUI nameText, levelText;
    float width, share = 1f, trail = 1f, hitAt = -10f, seen = -10f, opacity, emptyAt = -10f;
    int shownLevel = -1;
    string shownName;
    bool wanted, weak;

    public HeadBar(bool friend) => this.friend = friend;

    public void Hide() => wanted = false;

    /// <summary>It is over: runs empty where it is, and goes.</summary>
    public void Empty()
    {
        if (root == null || opacity <= 0f || share <= 0f) return;
        wanted = false;
        share = 0f;
        hitAt = emptyAt = Time.unscaledTime;
    }

    /// <summary>at: the place right over the head. notchAt: share of HP where it grows weak (0: no notch). faint: it is weak now.</summary>
    public void Show(Camera view, Vector3 at, float health, float most, int level, string name, float notchAt = 0f, bool faint = false)
    {
        Vector3 screen = view.WorldToScreenPoint(at);
        if (screen.z <= 0f) { wanted = false; return; }
        if (root == null) Build();
        bool fresh = opacity <= 0f && !wanted;
        wanted = true;
        seen = Time.unscaledTime;
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        float now = Mathf.Clamp01(health / Mathf.Max(1f, most));
        if (fresh) { share = trail = now; opacity = 0f; }
        else if (now < share - .001f) hitAt = Time.unscaledTime;
        else if (now > trail) trail = now;
        share = now;
        weak = faint;
        if (shownLevel != level || shownName != name)
        {
            shownLevel = level; shownName = name;
            nameText.text = name;
            width = level >= 13 ? KingWidth : Width;
            bool told = level > 0;
            if (disc.gameObject.activeSelf != told) { disc.gameObject.SetActive(told); discBack.gameObject.SetActive(told); levelText.gameObject.SetActive(told); }
            if (told)
            {
                disc.color = Danger(level);
                levelText.SetText("{0}", level);
                disc.rectTransform.anchoredPosition = discBack.rectTransform.anchoredPosition = levelText.rectTransform.anchoredPosition = new Vector2(-width * .5f - 3f, 0f);
            }
            notch.gameObject.SetActive(notchAt > 0f);
            notch.rectTransform.anchoredPosition = new Vector2(width * (notchAt - .5f), 0f);
            back.rectTransform.sizeDelta = new Vector2(width + Rim, Height + Rim);
        }
        // Closer animals a little bigger in third person.
        float size = view.orthographic ? 1f : Mathf.Clamp(11f / Mathf.Max(1f, screen.z), .72f, 1.12f);
        if (!TopDownCameraFollow.ThirdPersonActive) size = 1f;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(HeadBars.Rect, screen, null, out Vector2 local);
        root.anchoredPosition = local + new Vector2(0f, 8f);
        root.localScale = Vector3.one * size;
    }

    /// <summary>Every frame, also after Hide: fades, drains. False when nothing is left to show.</summary>
    public bool Tick(float dt)
    {
        if (root == null) return false;
        if (wanted && Time.unscaledTime - seen > .25f) wanted = false;
        bool stay = wanted || Time.unscaledTime - emptyAt < .75f;
        opacity = Mathf.MoveTowards(opacity, stay ? 1f : 0f, dt / (stay ? .12f : .3f));
        group.alpha = opacity;
        if (opacity <= 0f && !wanted) { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); return Time.unscaledTime - seen < 40f; }
        if (Time.unscaledTime - hitAt > .3f) trail = Mathf.MoveTowards(trail, share, dt * Mathf.Max(.35f, (trail - share) * 4f));
        Length(fill, share);
        Length(ghost, trail);
        fillFace.color = weak ? Color.Lerp(Faint, Color.white, .3f + .3f * Mathf.Sin(Time.unscaledTime * 6f)) : !friend ? Enemy : share < .3f ? Weak : Friend;
        return true;
    }

    public void Drop() { if (root != null) Object.Destroy(root.gameObject); root = null; opacity = 0f; shownLevel = -1; shownName = null; }

    void Length(RectTransform bar, float part)
    {
        bool any = part > .001f;
        if (bar.gameObject.activeSelf != any) bar.gameObject.SetActive(any);
        bar.sizeDelta = new Vector2(Mathf.Max(Height, width * part), Height);
        bar.anchoredPosition = new Vector2(-width * .5f, 0f);
    }

    void Build()
    {
        root = Piece("HP", HeadBars.Rect, Vector2.zero);
        HeadBars.Add(this);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        back = Face("Dasar", Dark, Height + Rim);
        ghost = Face("Hilang", Lost, Height).rectTransform;
        fillFace = Face("Isi", Enemy, Height);
        fill = fillFace.rectTransform;
        ghost.pivot = fill.pivot = new Vector2(0f, .5f);
        notch = Piece("Batas Lemah", root, new Vector2(1.6f, Height)).gameObject.AddComponent<Image>();
        notch.color = new Color(1f, .97f, .88f, .8f); notch.raycastTarget = false;
        discBack = Round("Tepi Level", Dark, Disc + Rim);
        disc = Round("Level", Enemy, Disc);
        levelText = Piece("Angka", root, new Vector2(40f, 24f)).gameObject.AddComponent<TextMeshProUGUI>();
        levelText.font = ConnectStyle.Sans;
        levelText.fontSize = 13f; levelText.fontStyle = FontStyles.Bold; levelText.color = Ink;
        levelText.alignment = TextAlignmentOptions.Center; levelText.raycastTarget = false; levelText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText = Piece("Nama", root, new Vector2(300f, 24f)).gameObject.AddComponent<TextMeshProUGUI>();
        Outline(nameText);
        nameText.fontSize = 15f; nameText.fontStyle = FontStyles.Bold;
        nameText.color = new Color(1f, .99f, .96f); nameText.alignment = TextAlignmentOptions.Bottom; nameText.raycastTarget = false;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.rectTransform.pivot = new Vector2(.5f, 0f);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, Height * .5f + 2f);
        width = Width;
        opacity = 0f;
    }

    static Material outline;
    /// <summary>White text with a dark edge, readable on grass and sand, in the font the text has (Noto Sans).</summary>
    public static void Outline(TMP_Text text)
    {
        text.font = ConnectStyle.Sans;
        if (outline == null)
        {
            outline = new Material(text.fontSharedMaterial) { name = "Teks Berburu" };
            outline.SetFloat("_FaceDilate", .08f);
            outline.SetFloat("_OutlineWidth", .15f);
            outline.SetColor("_OutlineColor", new Color(.12f, .085f, .07f, .92f));
            outline.EnableKeyword("OUTLINE_ON");
        }
        text.fontSharedMaterial = outline;
    }

    Image Face(string name, Color colour, float height)
    {
        var image = Piece(name, root, new Vector2(Width, height)).gameObject.AddComponent<Image>();
        image.sprite = HuntArt.Pill; image.type = Image.Type.Sliced; image.color = colour; image.raycastTarget = false;
        image.pixelsPerUnitMultiplier = 64f / height;
        return image;
    }

    Image Round(string name, Color colour, float size)
    {
        Image image = Face(name, colour, size);
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return image;
    }

    static RectTransform Piece(string name, Transform parent, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }
}

/// <summary>The sheet all head bars are drawn on, under the rest of the display.</summary>
[DefaultExecutionOrder(1400)]
public sealed class HeadBars : MonoBehaviour
{
    static HeadBars instance;
    static readonly List<HeadBar> bars = new();

    public static RectTransform Rect
    {
        get
        {
            if (instance != null) return (RectTransform)instance.transform;
            var go = new GameObject("Bar Darah", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            bars.Clear();
            instance = go.AddComponent<HeadBars>();
            return (RectTransform)go.transform;
        }
    }

    public static void Add(HeadBar bar) { if (!bars.Contains(bar)) bars.Add(bar); }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = bars.Count - 1; i >= 0; i--)
        {
            if (bars[i].Tick(dt)) continue;
            bars[i].Drop();
            bars.RemoveAt(i);
        }
    }
}
