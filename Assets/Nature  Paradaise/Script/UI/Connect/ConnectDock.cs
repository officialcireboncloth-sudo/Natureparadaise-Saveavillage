using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The small "Nature Connect" dock on the right edge, above the minimap: Profil, Teman, Chat and Pasar.
/// Only present in gameplay scenes while playing online. It shows which panel is open, the account's
/// online state and the unread chat count.
/// </summary>
public sealed class ConnectDock : MonoBehaviour
{
    public enum Page { None, Profil, Teman, Chat, Pasar }

    public static ConnectDock Instance { get; private set; }

    /// <summary>The social panels (Profil, Teman, Chat) register here so the dock can open them.</summary>
    public static Func<Page, bool> OpenSocial;
    public static Func<Page> SocialPage;
    public static Action CloseSocial;

    const string MainMenuScene = "MainMenu";
    const float PollSeconds = 20f;

    [Serializable] sealed class UpdatesDto { public long latestId; public int unread; }

    GameObject dock;
    Image onlineDot;
    GameObject badge;
    TMP_Text badgeText;
    readonly ConnectStyle.ButtonParts[] buttons = new ConnectStyle.ButtonParts[4];
    float nextPoll;
    bool polling;

    public int Unread { get; private set; }

#if UNITY_EDITOR
    static bool forceVisible;

    /// <summary>Editor screenshots only: shows the dock without a signed-in account.</summary>
    public static void EditorPreview()
    {
        forceVisible = true;
        if (Instance == null) new GameObject("Nature Connect Dock (preview)").AddComponent<ConnectDock>();
    }
#else
    const bool forceVisible = false;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
#if UNITY_EDITOR
        forceVisible = false;
#endif
        Instance = null; OpenSocial = null; SocialPage = null; CloseSocial = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name == MainMenuScene || !SaveStorage.IsCloud) return;
        var host = new GameObject("Nature Connect Dock");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<ConnectDock>();
    }

    void Awake()
    {
        Instance = this;
        ConnectSocialUI.Attach(gameObject);
        Build();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static Page Current
    {
        get
        {
            if (MarketplaceUI.IsOpen) return Page.Pasar;
            return SocialPage?.Invoke() ?? Page.None;
        }
    }

    void Update()
    {
        bool online = OnlineSession.IsSignedIn || forceVisible;
        Page page = Current;
        bool otherMenu = page == Page.None && (GameplayInput.BlocksMovement || ShippingBinUI.IsOpen || MailboxUI.Instance != null);
        dock.SetActive(online && !otherMenu);
        if (!dock.activeSelf) return;

        for (int i = 0; i < buttons.Length; i++)
            ConnectStyle.Paint(buttons[i], (int)page == i + 1 ? ConnectStyle.Tone.Soft : ConnectStyle.Tone.Ghost);
        buttons[3].button.interactable = OnlineWallet.Active;
        onlineDot.color = OnlineSession.IsSignedIn ? ConnectStyle.Online : ConnectStyle.Offline;

        if (OnlineSession.IsSignedIn && Time.unscaledTime >= nextPoll && !polling) Poll();
    }

    /// <summary>Asks the server for the unread count; the chat panel calls <see cref="SetUnread"/> while it is open.</summary>
    async void Poll()
    {
        polling = true;
        nextPoll = Time.unscaledTime + PollSeconds;
        var response = await OnlineSession.Send("GET", "/api/chat/updates");
        polling = false;
        if (this == null || !response.Ok) return;
        SetUnread(response.Read<UpdatesDto>().unread);
    }

    public void SetUnread(int count)
    {
        Unread = Mathf.Max(0, count);
        badge.SetActive(Unread > 0);
        badgeText.text = Unread > 9 ? "9+" : Unread.ToString();
    }

    public void PollSoon() => nextPoll = 0;

    void Press(Page page)
    {
        if (Current == page)
        {
            if (page == Page.Pasar) MarketplaceUI.CloseActive();
            else CloseSocial?.Invoke();
            return;
        }
        if (page == Page.Pasar)
        {
            CloseSocial?.Invoke();
            MarketplaceUI.OpenActive();
            return;
        }
        MarketplaceUI.CloseActive();
        if (OpenSocial == null || !OpenSocial(page))
            GameplayInfoPanel.Notify(page switch
            {
                Page.Profil => "Profil pemain segera hadir.",
                Page.Teman => "Menu Teman segera hadir.",
                _ => "Chat segera hadir.",
            });
    }

    // ---------- Building ----------

    void Build()
    {
        var canvas = ConnectStyle.Canvas(transform, "Connect Dock Canvas", 445);
        const float width = 58, button = 46, gap = 8, top = 34;
        float height = top + 4 * button + 3 * gap + 12;

        var rect = GameplayHUDStyle.Rect("Dock", canvas.transform, new Vector2(1, 0), new Vector2(1, 0));
        rect.pivot = new Vector2(1, 0);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(-16, 268);
        dock = rect.gameObject;

        var shadow = ConnectStyle.Stretch("Shadow", rect);
        shadow.offsetMin = new Vector2(-1, -5); shadow.offsetMax = new Vector2(1, -1);
        ConnectStyle.Fill(shadow, new Color(0, 0, 0, .22f), width * .5f);
        ConnectStyle.Box(ConnectStyle.Stretch("Body", rect), ConnectStyle.Paper, ConnectStyle.Line, width * .5f, 1.5f).raycastTarget = true;

        onlineDot = ConnectStyle.Dot(rect, (width - 16) * .5f, 12, 16, ConnectStyle.Online);

        (Page page, string file, MainMenuIcon.Kind kind)[] items =
        {
            (Page.Profil, "dock_profil", MainMenuIcon.Kind.Person),
            (Page.Teman, "dock_teman", MainMenuIcon.Kind.People),
            (Page.Chat, "dock_chat", MainMenuIcon.Kind.Chat),
            (Page.Pasar, "dock_pasar", MainMenuIcon.Kind.Store),
        };
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var parts = ConnectStyle.Button(item.page + " Button", rect, (width - button) * .5f, top + i * (button + gap),
                button, button, null, ConnectStyle.Tone.Ghost, item.file, item.kind, radius: 14, iconSize: 28);
            parts.button.onClick.AddListener(() => Press(item.page));
            buttons[i] = parts;
        }

        var chat = buttons[2].rect;
        var badgeRect = ConnectStyle.Px("Badge", chat, button - 18, 2, 18, 18);
        ConnectStyle.Fill(badgeRect, ConnectStyle.Red, 9);
        badgeText = ConnectStyle.Label("Count", badgeRect, "", 12, 0, 0, 18, 18, Color.white, false, true, TextAlignmentOptions.Center);
        badge = badgeRect.gameObject;
        badge.SetActive(false);
        dock.SetActive(false);
    }
}
