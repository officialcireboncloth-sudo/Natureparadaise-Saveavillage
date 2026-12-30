using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What visiting shows on screen: someone at the door with Tolak and Izinkan, waiting for someone's yes, how many guests
/// are here, and for guests giving what they hold and going home.
/// </summary>
public sealed class CoopHud : MonoBehaviour
{
    Canvas canvas, doorCanvas;
    RectTransform strip, door;
    bool stale = true, sure;
    float sureUntil;

    void OnEnable() => CoopSession.Changed += Stale;
    void OnDisable() => CoopSession.Changed -= Stale;
    void Stale() => stale = true;

    void Update()
    {
        if (sure && Time.unscaledTime > sureUntil) { sure = false; stale = true; }
        if (stale) { stale = false; Build(); BuildDoor(); }
        // Out of the way of shops, letters and other open windows, like the rest of the HUD.
        if (strip != null) canvas.enabled = !WorldInteractionPrompt.IsSuppressed && !GameplayPauseMenu.BlocksGameplayInput;
    }

    void Build()
    {
        if (strip != null) Destroy(strip.gameObject);
        strip = null;
        bool guest = CoopSession.IsGuest;
        string waiting = CoopSession.WaitingFor;
        int others = CoopSession.Peers.Count;
        if (CoopSession.Working || waiting == null && !guest && others == 0) return;
        if (canvas == null) canvas = ConnectStyle.Canvas(transform, "Kebun Bersama Canvas", 440);
        string text = waiting != null ? $"Menunggu izin {waiting}…" : guest ? "Kebun " + CoopSession.HostName : $"{others} tamu di kebunmu";
        const float h = 46;
        strip = new GameObject("Strip", typeof(RectTransform)).GetComponent<RectTransform>();
        strip.SetParent(canvas.transform, false);
        strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(.5f, 1f);
        strip.anchoredPosition = new Vector2(0f, -14f);
        var label = ConnectStyle.Label("Text", strip, text, 19, 48, 0, 600, h, ConnectStyle.Ink, true);
        label.enableAutoSizing = false;
        float words = Mathf.Min(420f, label.GetPreferredValues(text).x + 4f), x = 48 + words + 18;
        label.rectTransform.sizeDelta = new Vector2(words, h);
        float give = x, home = x + 158;
        float w = waiting != null ? x + 96 : guest ? home + (sure ? 156 : 104) + 6 : x;
        strip.sizeDelta = new Vector2(w, h);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", strip), ConnectStyle.Paper, h * .5f).transform.SetAsFirstSibling();
        ConnectStyle.Icon(strip, "ic_rumah", MainMenuIcon.Kind.Home, ConnectStyle.GreenDeep, 16, 11, 24);
        if (waiting != null)
        {
            ConnectStyle.Button("Cancel", strip, x, 5, 90, 36, "Batal", ConnectStyle.Tone.Plain, fontSize: 17, radius: 18).button.onClick.AddListener(CoopSession.StopWaiting);
            return;
        }
        if (!guest) return;

        var gift = ConnectStyle.Button("Gift", strip, give, 5, 150, 36, "Beri hadiah", ConnectStyle.Tone.Soft, fontSize: 17, radius: 18);
        gift.button.onClick.AddListener(() =>
        {
            string problem = CoopSession.GiveHeldItem();
            if (problem != null) GameplayInfoPanel.Notify(problem, 4f);
        });
        var leave = ConnectStyle.Button("Home", strip, home, 5, sure ? 156 : 104, 36, sure ? "Yakin pulang?" : "Pulang", sure ? ConnectStyle.Tone.Primary : ConnectStyle.Tone.Plain, fontSize: 17, radius: 18);
        leave.button.onClick.AddListener(() =>
        {
            if (sure) { CoopSession.GoHome(); return; }
            sure = true; sureUntil = Time.unscaledTime + 4f; stale = true;
        });
    }

    /// <summary>Someone at the door. Above other windows, because that player is waiting.</summary>
    void BuildDoor()
    {
        if (door != null) Destroy(door.gameObject);
        door = null;
        if (!CoopSession.IsHost || CoopSession.Knocks.Count == 0) return;
        if (doorCanvas == null) doorCanvas = ConnectStyle.Canvas(transform, "Tamu di Pintu Canvas", 900);
        var asking = CoopSession.Knocks[0];
        const float w = 440, h = 74;
        door = new GameObject("Door", typeof(RectTransform)).GetComponent<RectTransform>();
        door.SetParent(doorCanvas.transform, false);
        door.anchorMin = door.anchorMax = door.pivot = new Vector2(.5f, 1f);
        door.anchoredPosition = new Vector2(0f, -70f);
        door.sizeDelta = new Vector2(w, h);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", door), ConnectStyle.Paper, 20).transform.SetAsFirstSibling();
        ConnectStyle.Avatar(door, asking.avatar, asking.name, 14, 14, 46);
        ConnectStyle.Label("Name", door, asking.name, 20, 72, 10, 172, 28, ConnectStyle.Ink, true);
        ConnectStyle.Label("Wants", door, "Ingin berkunjung", 16, 72, 37, 172, 26, ConnectStyle.Muted);
        ConnectStyle.Button("No", door, w - 192, 17, 78, 40, "Tolak", ConnectStyle.Tone.Plain, fontSize: 17, radius: 14).button.onClick.AddListener(() => CoopSession.Answer(asking, false));
        ConnectStyle.Button("Yes", door, w - 108, 17, 94, 40, "Izinkan", ConnectStyle.Tone.Primary, fontSize: 17, radius: 14).button.onClick.AddListener(() => CoopSession.Answer(asking, true));
    }
}
