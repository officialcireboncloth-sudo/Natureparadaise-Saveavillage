using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One line of the pause menu. The pointer, the arrow keys and a gamepad all light the same line, and it stays lit until
/// another one is chosen. Left and right change its value when it has one. Everything tinted on it fades from dark to light.
/// </summary>
public sealed class PauseMenuRow : Button, IPointerMoveHandler
{
    static PauseMenuRow lit;
    public Action<bool> Lit;
    public Action<int> Side;
    /// <summary>Decides itself where the direction keys lead (the wheel).</summary>
    public Action<MoveDirection> Turn;
    /// <summary>How much larger it gets while it is chosen.</summary>
    public float Grow;
    /// <summary>Lists change what is shown beside them: those wait for a click instead of following the pointer.</summary>
    public bool HoverSelects = true;

    readonly Dictionary<Graphic, (Color off, Color on)> tints = new();
    bool isLit;
    float glow;

    public void Tint(Graphic graphic, Color off, Color on)
    {
        tints[graphic] = (off, on);
        graphic.color = Color.Lerp(off, on, glow);
    }

    void Update()
    {
        float goal = isLit ? 1f : 0f;
        if (Mathf.Approximately(glow, goal)) return;
        glow = Mathf.MoveTowards(glow, goal, Time.unscaledDeltaTime * (isLit ? 12f : 6f));
        if (Grow > 0f) { var rect = (RectTransform)transform; if (rect.pivot.x != .5f) { rect.anchoredPosition += new Vector2(rect.sizeDelta.x * .5f, -rect.sizeDelta.y * .5f); rect.pivot = new Vector2(.5f, .5f); } rect.localScale = Vector3.one * (1f + Grow * glow); }
        foreach (var tint in tints) if (tint.Key != null) tint.Key.color = Color.Lerp(tint.Value.off, tint.Value.on, glow);
    }

    // Only a pointer that moves chooses: one lying still under a page that just opened must not take the choice away.
    public void OnPointerMove(PointerEventData data)
    {
        if (HoverSelects && IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject) Select();
    }
    public override void OnSelect(BaseEventData data)
    {
        base.OnSelect(data);
        if (lit != null && lit != this) { lit.isLit = false; lit.Lit?.Invoke(false); }
        lit = this; isLit = true;
        Lit?.Invoke(true);
    }
    public override void OnMove(AxisEventData data)
    {
        if (Turn != null) Turn(data.moveDir);
        else if (Side != null && data.moveDir == MoveDirection.Left) Side(-1);
        else if (Side != null && data.moveDir == MoveDirection.Right) Side(1);
        else base.OnMove(data);
    }
    protected override void OnDestroy() { if (lit == this) lit = null; base.OnDestroy(); }
}

/// <summary>A square tab that tells when the pointer is on it, to show its name.</summary>
public sealed class PauseMenuTab : Button
{
    public Action<bool> Hover;
    public override void OnPointerEnter(PointerEventData data) { base.OnPointerEnter(data); Hover?.Invoke(true); }
    public override void OnPointerExit(PointerEventData data) { base.OnPointerExit(data); Hover?.Invoke(false); }
}
