using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>On a screen that fills the view: takes the bars, the tools and the small map away while it is there, so nothing shines through the glass.</summary>
public sealed class HudCover : MonoBehaviour
{
    readonly List<Canvas> covered = new();
    string[] keep = Array.Empty<string>();

    /// <summary><paramref name="keep"/>: names of canvases that stay. They only count when <paramref name="screen"/> is not open yet.</summary>
    public static void Put(GameObject screen, params string[] keep)
    {
        if (screen != null && screen.GetComponent<HudCover>() == null) screen.AddComponent<HudCover>().keep = keep;
    }

    void OnEnable()
    {
        covered.Clear();
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace || canvas.transform.IsChildOf(transform)) continue;
            // The play layers lie between 100 and 299; notices (300) stay readable.
            bool play = canvas.sortingOrder is >= 100 and < 300 || canvas.name == "Connect Dock Canvas" || canvas.GetComponent<WorldMapUI>() != null && !WorldMapUI.IsOpen;
            if (!play || Array.IndexOf(keep, canvas.name) >= 0) continue;
            canvas.enabled = false; covered.Add(canvas);
        }
    }

    void OnDisable() { foreach (var canvas in covered) if (canvas != null) canvas.enabled = true; covered.Clear(); }
}
