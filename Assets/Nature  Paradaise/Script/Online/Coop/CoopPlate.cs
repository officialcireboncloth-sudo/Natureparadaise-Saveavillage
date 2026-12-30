using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Over another player's head: the portrait, the name (that is their ID, the one friends look for), health and energy.
/// Health grows amber and red as it runs low and what was just lost stays pale for a moment; energy is the slim line
/// under it. The owner of the farm has a golden name.
/// </summary>
public sealed class CoopPlate
{
    const float Width = 104f, HealthHeight = 7f, EnergyHeight = 4f, Rim = 2.5f, Face = 34f, Gap = 7f;
    static readonly Color Dark = new(.09f, .075f, .065f, .7f), Good = new(.45f, .84f, .47f), Low = new(1f, .72f, .28f), Bad = new(.94f, .32f, .27f),
        Energy = new(1f, .83f, .36f), Lost = new(1f, .95f, .85f, .9f), Owner = new(1f, .89f, .58f), Plain = new(1f, .99f, .96f);

    readonly RectTransform root, health, lost, energy;
    readonly CanvasGroup group;
    readonly Image healthFace;
    readonly GameObject bars;
    float shownHealth = 1f, shownEnergy = 1f, trail = 1f, dropAt = -10f, opacity;

    public CoopPlate(string name, int avatar, bool owner)
    {
        root = Piece("Papan " + name, HeadBars.Rect, new Vector2(Face + Gap + Width, 40f));
        root.pivot = new Vector2(.5f, 0f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        group.alpha = 0f;
        float left = -(Face + Gap + Width) * .5f;

        Image ring = Picture("Tepi Foto", root, new Vector2(Face + 4f, Face + 4f), HuntArt.Disc, Dark);
        ring.rectTransform.anchoredPosition = new Vector2(left + Face * .5f, 0f);
        RectTransform portrait = Piece("Foto", root, new Vector2(Face, Face));
        portrait.anchoredPosition = ring.rectTransform.anchoredPosition;
        ConnectStyle.Avatar(portrait, avatar, name, 0f, 0f, Face);
        foreach (Graphic part in portrait.GetComponentsInChildren<Graphic>()) part.raycastTarget = false;

        float start = left + Face + Gap;
        var text = Piece("Nama", root, new Vector2(220f, 30f)).gameObject.AddComponent<TextMeshProUGUI>();
        HeadBar.Outline(text);
        text.text = name;
        text.fontSize = 17f;
        text.fontStyle = FontStyles.Bold;
        text.color = owner ? Owner : Plain;
        text.alignment = TextAlignmentOptions.BottomLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.rectTransform.pivot = new Vector2(0f, 0f);
        text.rectTransform.anchoredPosition = new Vector2(start, 0f);

        bars = Piece("Bar", root, Vector2.zero).gameObject;
        Bar("Dasar Darah", start, -4f, HealthHeight + Rim, Dark, Rim);
        lost = Bar("Hilang", start, -4f, HealthHeight, Lost, 0f).rectTransform;
        healthFace = Bar("Darah", start, -4f, HealthHeight, Good, 0f);
        health = healthFace.rectTransform;
        Bar("Dasar Energi", start, -13f, EnergyHeight + Rim, Dark, Rim);
        energy = Bar("Energi", start, -13f, EnergyHeight, Energy, 0f).rectTransform;
    }

    /// <summary>at: the place right over the head. healthShare below 0: their game does not tell.</summary>
    public void Show(Camera view, Vector3 at, bool visible, float healthShare, float energyShare, bool silent)
    {
        Vector3 screen = view != null ? view.WorldToScreenPoint(at) : Vector3.back;
        visible &= screen.z > 0f;
        float dt = Time.unscaledDeltaTime;
        opacity = Mathf.MoveTowards(opacity, !visible ? 0f : silent ? .5f : 1f, dt / .15f);
        group.alpha = opacity;
        if (screen.z <= 0f) { group.alpha = opacity = 0f; return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(HeadBars.Rect, screen, null, out Vector2 local);
        root.anchoredPosition = local + new Vector2(0f, 20f);
        root.localScale = Vector3.one * (view.orthographic || !TopDownCameraFollow.ThirdPersonActive ? 1f : Mathf.Clamp(11f / Mathf.Max(1f, screen.z), .7f, 1.1f));

        bool told = healthShare >= 0f;
        if (bars.activeSelf != told) bars.SetActive(told);
        if (!told) return;
        if (healthShare < shownHealth - .02f) dropAt = Time.unscaledTime;
        shownHealth = Mathf.MoveTowards(shownHealth, healthShare, dt * 2.5f);
        shownEnergy = Mathf.MoveTowards(shownEnergy, energyShare, dt * 1.5f);
        if (trail < shownHealth) trail = shownHealth;
        else if (Time.unscaledTime - dropAt > .5f) trail = Mathf.MoveTowards(trail, shownHealth, dt * .7f);
        Length(health, shownHealth, HealthHeight);
        Length(lost, trail, HealthHeight);
        Length(energy, shownEnergy, EnergyHeight);
        healthFace.color = shownHealth > .5f ? Color.Lerp(Low, Good, (shownHealth - .5f) / .15f) : Color.Lerp(Bad, Low, (shownHealth - .2f) / .2f);
    }

    public void Drop() { if (root != null) Object.Destroy(root.gameObject); }

    static void Length(RectTransform bar, float share, float height)
    {
        bool any = share > .004f;
        if (bar.gameObject.activeSelf != any) bar.gameObject.SetActive(any);
        bar.sizeDelta = new Vector2(Mathf.Max(height, Width * share), height);
    }

    Image Bar(string name, float x, float y, float height, Color colour, float rim)
    {
        Image image = Picture(name, bars.transform, new Vector2(Width + rim, height), HuntArt.Pill, colour);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 64f / height;
        image.rectTransform.pivot = new Vector2(0f, .5f);
        image.rectTransform.anchoredPosition = new Vector2(x - rim * .5f, y);
        return image;
    }

    static Image Picture(string name, Transform parent, Vector2 size, Sprite sprite, Color colour)
    {
        var image = Piece(name, parent, size).gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = colour; image.raycastTarget = false;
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
