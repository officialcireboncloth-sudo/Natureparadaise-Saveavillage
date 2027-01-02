using TMPro;
using UnityEngine;

/// <summary>The name over another player's head, in the lettering of the HUD. Their health and energy stand under the player's own bars.</summary>
public sealed class CoopPlate
{
    readonly TextMeshProUGUI label;
    float opacity;

    public CoopPlate(string name)
    {
        var go = new GameObject("Nama " + name, typeof(RectTransform));
        go.transform.SetParent(HeadBars.Rect, false);
        label = go.AddComponent<TextMeshProUGUI>();
        HUDManager.HudLettering(label, 16f);
        label.text = name;
        label.alignment = TextAlignmentOptions.Bottom;
        label.color = Color.white;
        label.alpha = 0f;
        label.rectTransform.pivot = new Vector2(.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(400f, 40f);
    }

    /// <summary>at: the place right over the head.</summary>
    public void Show(Camera view, Vector3 at, bool visible, bool silent)
    {
        Vector3 screen = view != null ? view.WorldToScreenPoint(at) : Vector3.back;
        bool front = screen.z > 0f;
        opacity = front ? Mathf.MoveTowards(opacity, !visible ? 0f : silent ? .5f : 1f, Time.unscaledDeltaTime / .15f) : 0f;
        label.alpha = opacity;
        if (!front) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(HeadBars.Rect, screen, null, out Vector2 local);
        label.rectTransform.anchoredPosition = local + new Vector2(0f, 6f);
    }

    public void Drop() { if (label != null) Object.Destroy(label.gameObject); }
}
