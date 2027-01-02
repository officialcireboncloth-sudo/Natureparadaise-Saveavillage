using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Nature Connect panels beside the dock: Profil (account level, stats, achievements, edit, sign out),
/// Teman (followed players, follow requests, search and add) and Chat (private and group conversations).
/// Everything comes from the same server endpoints as the web portal, so the player never has to leave the game.
/// One panel is open at a time; while open, gameplay keys and movement are blocked (typing would move the player).
/// </summary>
public sealed class ConnectSocialUI : MonoBehaviour
{
    public static bool IsOpen => instance != null && instance.page != ConnectDock.Page.None;
    static ConnectSocialUI instance;

    const float PollSeconds = 4f;

    // ---------- Server DTOs ----------
    [Serializable] sealed class PlayerBrief { public string id, username, role; public int avatar; }
    [Serializable] sealed class FriendDto { public PlayerBrief player; public bool online, followedByMe, followsMe; public string where, lastSeenUtc; }
    [Serializable] sealed class FriendsDto { public FriendDto[] following, followers; }
    [Serializable] sealed class DoorDto { public PlayerBrief owner; public bool online, free, friend; }
    [Serializable] sealed class DoorsDto { public DoorDto[] doors; }
    [Serializable] sealed class SearchDto { public PlayerBrief[] players; }
    [Serializable] sealed class ConversationDto { public PlayerBrief @with; public string lastMessage, lastMessageAtUtc; public bool lastMine; public int unread; }
    [Serializable] sealed class ConversationList { public ConversationDto[] items; }
    [Serializable] sealed class MessageDto { public long id; public bool mine, read, isHidden; public string body, createdAtUtc; }
    [Serializable] sealed class ThreadDto { public PlayerBrief @with; public MessageDto[] messages; public bool hasOlder, canSend, blockedByMe; public string sendBlockedReason; }
    [Serializable] sealed class GroupSummaryDto { public string id, name, icon, lastMessage, lastSender, lastMessageAtUtc; public int memberCount, unread; public bool lastMine; }
    [Serializable] sealed class GroupList { public GroupSummaryDto[] items; }
    [Serializable] sealed class GroupMemberDto { public PlayerBrief player; public bool isOwner, online; }
    [Serializable] sealed class GroupMessageDto { public long id; public PlayerBrief sender; public bool mine, isHidden, fromBlocked; public string kind, body, createdAtUtc; }
    [Serializable] sealed class GroupThreadDto { public string id, name, icon, sendBlockedReason; public bool isOwner, hasOlder, canSend; public GroupMemberDto[] members; public GroupMessageDto[] messages; }
    [Serializable] sealed class UpdatesDto { public long latestId, groupLatestId; public int unread; }
    [Serializable] sealed class NamedCount { public string key; public int count; }
    [Serializable] sealed class GameSummaryDto { public int day, villageLevel, fishingLevel, houseLevel, backpackLevel, fishSpecies, questsCompleted, questsActive; public long gold; public NamedCount[] animals; }
    [Serializable] sealed class ProfileDto
    {
        public PlayerBrief player; public string bio, joinedAtUtc, messageBlockedReason;
        public bool isMe, isPrivate, canMessage, blockedByMe, followedByMe, online;
        public GameSummaryDto game; public int statusCount, forumPosts, followers, following;
    }
    [Serializable] sealed class SettingsDto { public string bio, visibility; public int avatar; public bool showGold, showInventory, showAnimals, showProgress, allowMessages; }
    [Serializable] sealed class FollowBody { public bool follow; }
    [Serializable] sealed class MessageBody { public string body; }

    // ---------- State ----------
    ConnectDock.Page page;
    Canvas canvas;
    RectTransform panel, layer;
    readonly List<GameObject> transientLayers = new();
    Inventory inventory;
    bool preview;

    // Profil
    string profileUser;
    ProfileDto profile;
    bool editing;
    SettingsDto settings;
    int editAvatar;

    // Teman
    FriendsDto friends;
    DoorDto[] doors = Array.Empty<DoorDto>();
    bool requestsTab;
    PlayerBrief[] searchResults;
    string friendQuery = "";

    // Chat
    bool groupTab;
    ConversationDto[] conversations = Array.Empty<ConversationDto>();
    GroupSummaryDto[] groups = Array.Empty<GroupSummaryDto>();
    string threadUser, threadGroup;
    ThreadDto thread;
    GroupThreadDto groupThread;
    long seenLatest = -1, seenGroupLatest = -1;
    float nextPoll;
    bool polling;
    string draft = "";

    // ---------- Install ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install() => instance = null;

    /// <summary>Added next to the dock (same host, same scenes).</summary>
    public static void Attach(GameObject host)
    {
        if (host.GetComponent<ConnectSocialUI>() == null) host.AddComponent<ConnectSocialUI>();
    }

    void Awake()
    {
        instance = this;
        canvas = ConnectStyle.Canvas(transform, "Connect Social Canvas", 442);
        ConnectDock.OpenSocial = p => { Open(p); return true; };
        ConnectDock.SocialPage = () => page;
        ConnectDock.CloseSocial = Close;
        CoopSession.Changed += CoopChanged;
    }

    void OnDestroy()
    {
        CoopSession.Changed -= CoopChanged;
        if (instance == this) instance = null;
        ReleaseWorld();
    }

    // ---------- Open / close ----------

    void Open(ConnectDock.Page value, string user = null)
    {
        if (page == ConnectDock.Page.None)
        {
            inventory = FindFirstObjectByType<Inventory>();
            inventory?.GetComponent<PlayerController>()?.AcquireMovementLock(this);
        }
        page = value;
        editing = false;
        if (value == ConnectDock.Page.Profil) { profileUser = user ?? OnlineSession.Account?.username; if (!preview) profile = null; }
        if (value == ConnectDock.Page.Teman) { searchResults = null; friendQuery = ""; }
        if (value == ConnectDock.Page.Chat && user != null) { groupTab = false; threadUser = user; threadGroup = null; if (!preview) thread = null; }
        Rebuild();
        Load();
    }

    void Close()
    {
        if (page == ConnectDock.Page.None) return;
        page = ConnectDock.Page.None;
        threadUser = threadGroup = null;
        if (panel != null) Destroy(panel.gameObject);
        panel = null;
        ClearTransient();
        ReleaseWorld();
    }

    void ReleaseWorld()
    {
        if (inventory != null) inventory.GetComponent<PlayerController>()?.ReleaseMovementLock(this);
    }

    void Update()
    {
        if (page == ConnectDock.Page.None) return;
        if (Input.GetKeyDown(KeyCode.Escape) && !AnyInputFocused())
        {
            if (transientLayers.Count > 0) ClearTransient();
            else if (page == ConnectDock.Page.Chat && (threadUser != null || threadGroup != null)) { threadUser = threadGroup = null; Rebuild(); Load(); }
            else Close();
            GameplayInput.ConsumeCurrentFrame();
        }
        if (page == ConnectDock.Page.Chat && !preview && !polling && Time.unscaledTime >= nextPoll) PollChat();
    }

    bool AnyInputFocused() => panel != null && panel.GetComponentsInChildren<TMP_InputField>().Any(f => f.isFocused);

    // ---------- Loading ----------

    async void Load()
    {
        if (preview) { Rebuild(); return; }
        var requested = page;
        switch (page)
        {
            case ConnectDock.Page.Profil:
            {
                var r = await OnlineSession.Send("GET", "/api/players/" + Uri.EscapeDataString(profileUser ?? ""));
                if (!Still(requested)) return;
                if (r.Ok) profile = JsonUtility.FromJson<ProfileDto>(NullNumbers(r.body));
                else Toast(r.Message);
                break;
            }
            case ConnectDock.Page.Teman:
            {
                var r = await OnlineSession.Send("GET", "/api/players/me/friends");
                if (!Still(requested)) return;
                if (r.Ok) friends = JsonUtility.FromJson<FriendsDto>(r.body);
                else Toast(r.Message);
                var open = await OnlineSession.Send("GET", "/api/coop/doors");
                if (!Still(requested)) return;
                doors = open.Ok ? JsonUtility.FromJson<DoorsDto>(open.body).doors ?? Array.Empty<DoorDto>() : Array.Empty<DoorDto>();
                break;
            }
            case ConnectDock.Page.Chat:
                await LoadChat();
                if (!Still(requested)) return;
                break;
        }
        Rebuild();
    }

    bool Still(ConnectDock.Page requested) => this != null && page == requested;

    async Task LoadChat()
    {
        if (threadUser != null)
        {
            var r = await OnlineSession.Send("GET", "/api/chat/with/" + Uri.EscapeDataString(threadUser));
            if (r.Ok && threadUser != null)
            {
                thread = JsonUtility.FromJson<ThreadDto>(r.body);
                if (thread.messages.Any(m => !m.mine && !m.read)) _ = OnlineSession.Send("POST", $"/api/chat/with/{Uri.EscapeDataString(threadUser)}/read");
            }
            else if (!r.Ok) Toast(r.Message);
        }
        else if (threadGroup != null)
        {
            var r = await OnlineSession.Send("GET", "/api/chat/groups/" + threadGroup);
            if (r.Ok && threadGroup != null)
            {
                groupThread = JsonUtility.FromJson<GroupThreadDto>(r.body);
                _ = OnlineSession.Send("POST", $"/api/chat/groups/{threadGroup}/read");
            }
            else if (!r.Ok) Toast(r.Message);
        }
        else if (groupTab)
        {
            var r = await OnlineSession.Send("GET", "/api/chat/groups");
            if (r.Ok) groups = JsonUtility.FromJson<GroupList>(Wrap(r.body)).items ?? Array.Empty<GroupSummaryDto>();
        }
        else
        {
            var r = await OnlineSession.Send("GET", "/api/chat/conversations");
            if (r.Ok) conversations = JsonUtility.FromJson<ConversationList>(Wrap(r.body)).items ?? Array.Empty<ConversationDto>();
        }
    }

    /// <summary>Cheap check every few seconds; reloads the open chat view only when something new arrived.</summary>
    async void PollChat()
    {
        polling = true;
        nextPoll = Time.unscaledTime + PollSeconds;
        var r = await OnlineSession.Send("GET", "/api/chat/updates");
        polling = false;
        if (this == null || !r.Ok || page != ConnectDock.Page.Chat) return;
        var u = r.Read<UpdatesDto>();
        ConnectDock.Instance?.SetUnread(u.unread);
        bool changed = (seenLatest >= 0 && u.latestId != seenLatest) || (seenGroupLatest >= 0 && u.groupLatestId != seenGroupLatest);
        seenLatest = u.latestId; seenGroupLatest = u.groupLatestId;
        if (!changed) return;
        await LoadChat();
        if (this != null && page == ConnectDock.Page.Chat) Rebuild();
    }

    static string Wrap(string array) => "{\"items\":" + array + "}";
    static string NullNumbers(string json) =>
        Regex.Replace(json, "\"(day|villageLevel|fishingLevel|houseLevel|backpackLevel|gold|fishSpecies|questsCompleted|questsActive)\":null", "\"$1\":0");

    // ---------- Frame ----------

    void Rebuild()
    {
        if (panel != null) Destroy(panel.gameObject);
        ClearTransient();
        if (page == ConnectDock.Page.None) return;
        switch (page)
        {
            case ConnectDock.Page.Profil: BuildProfile(); break;
            case ConnectDock.Page.Teman: BuildFriends(); break;
            default: BuildChat(); break;
        }
    }

    RectTransform Frame(float w, float h, float top, string icon, MainMenuIcon.Kind kind, string title, bool leaves = false)
    {
        panel = ConnectStyle.Panel(title + " Panel", canvas.transform, w, h, 82, top);
        ConnectStyle.Icon(panel, icon, kind, ConnectStyle.IconInk, 22, 22, 44);
        var t = ConnectStyle.Label("Title", panel, title, 32, 80, 10, w - 200, 44, ConnectStyle.Ink, true);
        t.enableAutoSizing = false;
        ConnectStyle.Icon(panel, "daun_kecil", MainMenuIcon.Kind.Leaf, ConnectStyle.Green, 82, 56, 16);
        ConnectStyle.Label("Subtitle", panel, "Nature Connect", 18, 104, 50, 240, 28, ConnectStyle.Muted);
        if (leaves)
        {
            var leaf = ConnectStyle.Icon(panel, "hiasan_daun", MainMenuIcon.Kind.Leaf, new Color(.62f, .80f, .48f, .75f), w - 140, 12, 70);
            leaf.rectTransform.localScale = new Vector3(-1, 1, 1);
            leaf.rectTransform.anchoredPosition += new Vector2(70, 0);
        }
        var close = ConnectStyle.Button("Close", panel, w - 60, 20, 44, 44, null, ConnectStyle.Tone.Ghost, "ic_tutup", MainMenuIcon.Kind.Close, iconSize: 30, radius: 22);
        close.button.onClick.AddListener(Close);
        return panel;
    }

    /// <summary>Two-option segmented control (Teman | Permintaan, Pribadi | Grup).</summary>
    void Segmented(Transform parent, float x, float y, float w, string a, string b, string iconA, string iconB, bool second, Action<bool> pick)
    {
        var box = ConnectStyle.Px("Segmented", parent, x, y, w, 48);
        ConnectStyle.Box(box, ConnectStyle.Card, ConnectStyle.Line, 14);
        float half = (w - 8) * .5f;
        for (int i = 0; i < 2; i++)
        {
            bool on = (i == 1) == second;
            bool captured = i == 1;
            var parts = ConnectStyle.Button(i == 0 ? a : b, box, 4 + i * half, 4, half, 40, i == 0 ? a : b, on ? ConnectStyle.Tone.Tab : ConnectStyle.Tone.Ghost,
                i == 0 ? iconA : iconB, MainMenuIcon.Kind.Person, 19, 11, 22, false);
            if (parts.label != null) parts.label.fontStyle = FontStyles.Bold;
            parts.button.onClick.AddListener(() => { if (captured != second) pick(captured); });
        }
    }

    // ---------- Profil ----------

    void BuildProfile()
    {
        const float w = 480, h = 650;
        bool me = profile == null || profile.isMe;
        var p = Frame(w, h, 214, "head_profil", MainMenuIcon.Kind.Sprout, me ? "Profil Pemain" : "Profil");
        if (me)
        {
            var logout = ConnectStyle.Button("Logout", p, w - 110, 20, 44, 44, null, ConnectStyle.Tone.Ghost, "ic_keluar", MainMenuIcon.Kind.Exit, iconSize: 26, radius: 22);
            logout.button.onClick.AddListener(ConfirmSignOut);
        }
        ConnectStyle.Divider(p, 22, 92, w - 44, ConnectStyle.LineSoft);
        if (profile == null) { Loading(p, 120, w); return; }

        int avatar = editing ? editAvatar : profile.player.avatar;
        AvatarBox(p, avatar, profile.player.username, 22, 108, 150);
        ConnectStyle.Dot(p, 190, 122, 16, profile.online || me ? ConnectStyle.Online : ConnectStyle.Offline);
        var name = ConnectStyle.Label("Name", p, profile.player.username, 32, 212, 106, w - 234, 46, ConnectStyle.Ink, true);
        name.enableAutoSizing = true;
        var g = profile.game;
        int level = g != null ? Mathf.Max(1, g.villageLevel) : 1;
        var pill = ConnectStyle.Px("Level", p, 190, 158, 160, 42);
        ConnectStyle.Box(pill, ConnectStyle.Green, ConnectStyle.GreenDeep, 21);
        ConnectStyle.Icon(pill, "daun_kecil", MainMenuIcon.Kind.Leaf, new Color(.983f, .867f, .813f), 18, 11, 20);
        ConnectStyle.Label("Value", pill, $"Level {level}", 22, 46, 0, 108, 42, Color.white, true);
        ConnectStyle.Icon(p, "ic_rumah", MainMenuIcon.Kind.Home, ConnectStyle.Green, 190, 218, 24);
        string home = g != null && g.houseLevel > 0 ? $"Rumah Lv.{g.houseLevel}" : "Rumah pertama";
        if (!string.IsNullOrEmpty(profile.joinedAtUtc))
            home += $"  ·  sejak {OnlineSession.ParseUtc(profile.joinedAtUtc, DateTime.UtcNow).ToLocalTime():MMM yyyy}";
        ConnectStyle.Label("Home", p, home, 19, 222, 212, w - 244, 36, ConnectStyle.Ink);
        ConnectStyle.Divider(p, 22, 274, w - 44, ConnectStyle.LineSoft);

        if (editing) { BuildProfileEditor(p, w, h); return; }

        if (!string.IsNullOrWhiteSpace(profile.bio))
        {
            var bio = ConnectStyle.Label("Bio", p, profile.bio, 17, 190, 246, w - 212, 26, ConnectStyle.Muted);
            bio.fontStyle = FontStyles.Italic;
            ((RectTransform)p.Find("Home")).anchoredPosition += new Vector2(0, 8);
        }

        (string icon, MainMenuIcon.Kind kind, string label, string value)[] stats =
        {
            ("ic_kalender", MainMenuIcon.Kind.Sun, "Hari Bermain", g != null ? g.day.ToString() : "–"),
            ("kat_ikan", MainMenuIcon.Kind.Fish, "Koleksi Ikan", g != null ? g.fishSpecies.ToString() : "–"),
            ("dock_teman", MainMenuIcon.Kind.People, "Teman", profile.following.ToString()),
        };
        float col = (w - 44) / 3f;
        for (int i = 0; i < stats.Length; i++)
        {
            float x = 22 + i * col;
            ConnectStyle.Icon(p, stats[i].icon, stats[i].kind, ConnectStyle.Green, x + (col - 28) * .5f, 288, 28);
            ConnectStyle.Label("Stat", p, stats[i].label, 17, x, 318, col, 26, ConnectStyle.Ink, align: TextAlignmentOptions.Center);
            ConnectStyle.Label("Value", p, stats[i].value, 32, x, 344, col, 42, ConnectStyle.Ink, true, false, TextAlignmentOptions.Center);
            if (i > 0) { var d = ConnectStyle.Px("Sep", p, x, 296, 1.5f, 80); var img = d.gameObject.AddComponent<Image>(); img.color = ConnectStyle.LineSoft; img.raycastTarget = false; }
        }
        ConnectStyle.Divider(p, 22, 398, w - 44, ConnectStyle.LineSoft);

        ConnectStyle.Icon(p, "ic_trofi", MainMenuIcon.Kind.Star, ConnectStyle.IconInk, 22, 414, 28);
        ConnectStyle.Label("Achievements", p, "Pencapaian", 24, 60, 410, 300, 36, ConnectStyle.Ink, true);
        int animals = g?.animals?.Sum(a => a.count) ?? 0;
        (string label, string icon, MainMenuIcon.Kind kind, bool earned, Color ring)[] badges =
        {
            ("Petani Pemula", "kat_bibit", MainMenuIcon.Kind.Sprout, g != null && (g.day >= 3 || g.questsCompleted > 0), new Color(.55f, .70f, .33f)),
            ("Pemancing Handal", "kat_ikan", MainMenuIcon.Kind.Fish, g != null && g.fishSpecies >= 10, new Color(.36f, .58f, .74f)),
            (animals >= 3 ? "Peternak Desa" : "Kolektor Alam", animals >= 3 ? "kat_ternak" : "kat_panen", MainMenuIcon.Kind.Bag,
                g != null && (animals >= 3 || g.fishSpecies >= 20), new Color(.84f, .52f, .26f)),
        };
        for (int i = 0; i < badges.Length; i++)
        {
            float x = 22 + i * col + (col - 84) * .5f;
            var b = badges[i];
            string file = "badge_" + b.label.ToLowerInvariant().Replace(' ', '_');
            var painted = ConnectStyle.Sprite(file);
            var badge = ConnectStyle.Px("Badge", p, x, 452, 84, 84);
            if (painted != null)
            {
                var img = ConnectStyle.Stretch("Art", badge).gameObject.AddComponent<Image>();
                img.sprite = painted; img.preserveAspect = true; img.raycastTarget = false;
                img.color = b.earned ? Color.white : new Color(.55f, .55f, .55f, .6f);
            }
            else
            {
                Color ring = b.earned ? b.ring : ConnectStyle.Offline;
                // Flat soft disc in the badge colour, no rings or outline.
                ConnectStyle.Fill(badge, b.earned ? Color.Lerp(ring, Color.white, .74f) : ConnectStyle.Sunk, 42);
                ConnectStyle.Icon(badge, b.icon, b.kind, b.earned ? ring * .8f + Color.black * .2f : ConnectStyle.Offline, 20, 20, 44);
            }
            var label = ConnectStyle.Label("Badge Label", p, b.label, 16, 22 + i * col, 540, col, 26, b.earned ? ConnectStyle.Ink : ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        }

        if (me)
        {
            var edit = ConnectStyle.Button("Edit", p, 60, h - 72, w - 120, 52, "Edit Profil", ConnectStyle.Tone.Primary, "ic_edit", MainMenuIcon.Kind.Settings, 22, 16, 24);
            edit.button.onClick.AddListener(BeginEdit);
        }
        else
        {
            var follow = ConnectStyle.Button("Follow", p, 22, h - 72, (w - 56) * .5f, 52, profile.followedByMe ? "Berhenti ikuti" : "Ikuti",
                profile.followedByMe ? ConnectStyle.Tone.Plain : ConnectStyle.Tone.Soft, "ic_tambah_teman", MainMenuIcon.Kind.People, 20, 16, 24);
            follow.button.onClick.AddListener(() => Follow(profile.player.username, !profile.followedByMe));
            var chat = ConnectStyle.Button("Chat", p, 34 + (w - 56) * .5f, h - 72, (w - 56) * .5f, 52, "Chat", ConnectStyle.Tone.Primary, "dock_chat", MainMenuIcon.Kind.Chat, 20, 16, 24);
            chat.button.interactable = profile.canMessage;
            chat.button.onClick.AddListener(() => Open(ConnectDock.Page.Chat, profile.player.username));
        }
    }

    async void BeginEdit()
    {
        if (preview) { settings = new SettingsDto { bio = profile.bio, avatar = profile.player.avatar }; }
        else
        {
            var r = await OnlineSession.Send("GET", "/api/players/me/settings");
            if (this == null) return;
            if (!r.Ok) { Toast(r.Message); return; }
            settings = JsonUtility.FromJson<SettingsDto>(r.body);
        }
        editing = true;
        editAvatar = settings.avatar;
        Rebuild();
    }

    void BuildProfileEditor(RectTransform p, float w, float h)
    {
        ConnectStyle.Label("Avatar Label", p, "Avatar", 22, 22, 292, 200, 40, ConnectStyle.Ink, true);
        var prev = ConnectStyle.Button("Prev", p, w - 22 - 210, 292, 44, 40, null, ConnectStyle.Tone.Plain, "ic_kembali", MainMenuIcon.Kind.ChevronLeft, iconSize: 22);
        ConnectStyle.Label("Avatar No", p, $"{editAvatar + 1} / 12", 20, w - 22 - 160, 292, 112, 40, ConnectStyle.Ink, true, false, TextAlignmentOptions.Center);
        var next = ConnectStyle.Button("Next", p, w - 22 - 44, 292, 44, 40, null, ConnectStyle.Tone.Plain, "ic_lanjut", MainMenuIcon.Kind.ChevronRight, iconSize: 22);
        prev.button.onClick.AddListener(() => { editAvatar = (editAvatar + 11) % 12; Rebuild(); });
        next.button.onClick.AddListener(() => { editAvatar = (editAvatar + 1) % 12; Rebuild(); });

        ConnectStyle.Label("Bio Label", p, "Bio", 22, 22, 348, 200, 40, ConnectStyle.Ink, true);
        var bio = ConnectStyle.Input("Bio", p, 22, 392, w - 44, 50, "Ceritakan kebunmu…", "ic_edit", MainMenuIcon.Kind.Settings);
        bio.characterLimit = 160;
        bio.text = settings.bio ?? "";
        ConnectStyle.Label("Hint", p, "Pengaturan privasi lainnya ada di Portal.", 16, 22, 450, w - 44, 30, ConnectStyle.Muted);

        var cancel = ConnectStyle.Button("Cancel", p, 22, h - 72, 150, 52, "Batal", ConnectStyle.Tone.Plain, radius: 16);
        cancel.button.onClick.AddListener(() => { editing = false; Rebuild(); });
        var save = ConnectStyle.Button("Save", p, 186, h - 72, w - 208, 52, "Simpan", ConnectStyle.Tone.Primary, radius: 16);
        save.button.onClick.AddListener(() => SaveProfile(bio.text));
    }

    async void SaveProfile(string bio)
    {
        settings.bio = bio.Trim();
        settings.avatar = editAvatar;
        if (!preview)
        {
            var r = await OnlineSession.Send("PUT", "/api/players/me/settings", settings);
            if (this == null) return;
            if (!r.Ok) { Toast(r.Message); return; }
        }
        profile.bio = settings.bio;
        profile.player.avatar = editAvatar;
        editing = false;
        Toast("Profil disimpan.");
        Rebuild();
    }

    void ConfirmSignOut()
    {
        var card = Modal(420, 250);
        ConnectStyle.Label("Q", card, "Keluar dari akun?", 26, 26, 22, 368, 40, ConnectStyle.Ink, true);
        var text = ConnectStyle.Label("T", card, "Kebun disimpan dulu ke server, lalu kamu kembali ke menu utama.", 18, 26, 70, 368, 70, ConnectStyle.Muted);
        text.textWrappingMode = TextWrappingModes.Normal;
        var cancel = ConnectStyle.Button("Cancel", card, 26, 170, 170, 52, "Batal", ConnectStyle.Tone.Plain, radius: 16);
        cancel.button.onClick.AddListener(ClearTransient);
        var ok = ConnectStyle.Button("Ok", card, 210, 170, 184, 52, "Keluar", ConnectStyle.Tone.Primary, "ic_keluar", MainMenuIcon.Kind.Exit, 21, 16, 22);
        ok.button.onClick.AddListener(SignOut);
    }

    async void SignOut()
    {
        if (preview) { ClearTransient(); return; }
        ClearTransient();
        Toast("Menyimpan kebun…");
        SaveManager.Instance?.SaveGame();
        if (CloudSaveStore.Active != null && !await CloudSaveStore.Active.Flush())
        {
            if (this != null) Toast("Kebun belum tersimpan. Coba lagi sebentar lagi.");
            return;
        }
        await OnlineSession.SignOut();
        if (Application.CanStreamedLevelBeLoaded("MainMenu")) SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
    }

    // ---------- Teman ----------

    void CoopChanged() { if (page == ConnectDock.Page.Teman && transientLayers.Count == 0 && !AnyInputFocused()) Rebuild(); }

    async void VisitFarm(string username)
    {
        if (preview) return;
        Close();
        string problem = await CoopSession.Visit(username);
        if (problem != null) GameplayInfoPanel.Notify(problem, 5f);
    }

    void BuildFriends()
    {
        const float w = 495, h = 600;
        var p = Frame(w, h, 248, "head_teman", MainMenuIcon.Kind.People, "Teman", true);

        var search = ConnectStyle.Input("Search", p, 22, 94, w - 44 - 206, 48, "Cari nama player", "ic_cari", MainMenuIcon.Kind.Search, 19);
        search.text = friendQuery;
        search.onSubmit.AddListener(q => Search(q));
        var add = ConnectStyle.Button("Add", p, w - 22 - 196, 94, 196, 48, "Tambah Teman", ConnectStyle.Tone.Tab, "ic_tambah_teman", MainMenuIcon.Kind.People, 17, 14, 22, false);
        add.label.fontStyle = FontStyles.Bold;
        add.button.onClick.AddListener(() => Search(search.text));

        if (searchResults != null)
        {
            ConnectStyle.Label("Results", p, $"Hasil untuk “{friendQuery}”", 20, 22, 154, w - 150, 40, ConnectStyle.Ink, true);
            var back = ConnectStyle.Button("Clear", p, w - 22 - 110, 156, 110, 36, "Kembali", ConnectStyle.Tone.Plain, fontSize: 17, radius: 12);
            back.button.onClick.AddListener(() => { searchResults = null; friendQuery = ""; Rebuild(); });
            var list = ConnectStyle.Scroll("List", p, 22, 204, w - 36, h - 222, out _);
            var following = new HashSet<string>(friends?.following?.Select(f => f.player.username) ?? Enumerable.Empty<string>());
            float y = 0;
            foreach (var player in searchResults)
            {
                bool me = player.username == OnlineSession.Account?.username;
                var row = Row(list, y, w - 52, player.avatar, player.username, me ? "Ini kamu" : following.Contains(player.username) ? "Sudah berteman" : "Pemain", false, null);
                if (!me && !following.Contains(player.username))
                {
                    var captured = player.username;
                    var follow = ConnectStyle.Button("Follow", row, w - 52 - 112, 18, 100, 40, "Ikuti", ConnectStyle.Tone.Primary, fontSize: 18, radius: 12);
                    follow.button.onClick.AddListener(() => Follow(captured, true));
                }
                y += 84;
            }
            if (searchResults.Length == 0) Empty(list, "Tidak ada pemain dengan nama itu.", w - 52);
            Fit(list, y);
            return;
        }

        var following2 = friends?.following ?? Array.Empty<FriendDto>();
        var requests = friends?.followers?.Where(f => !f.followedByMe).ToArray() ?? Array.Empty<FriendDto>();
        Segmented(p, 22, 156, w - 44, $"Teman ({following2.Length})", $"Permintaan ({requests.Length})", null, null, requestsTab, v => { requestsTab = v; Rebuild(); });
        if (friends == null) { Loading(p, 230, w); return; }

        var content = ConnectStyle.Scroll("List", p, 22, 218, w - 36, h - 236, out _);
        float top = 0;
        bool canVisit = !CoopSession.IsGuest && !CoopSession.Working && CoopSession.WaitingFor == null;
        void VisitButton(RectTransform row, string owner, float right) =>
            ConnectStyle.Button("Visit", row, w - 52 - right, 18, 106, 40, "Kunjungi", ConnectStyle.Tone.Primary, fontSize: 17, radius: 12).button.onClick.AddListener(() => VisitFarm(owner));
        if (!requestsTab)
            foreach (var guest in CoopSession.IsHost ? CoopSession.Peers : Array.Empty<CoopSession.Peer>())
            {
                var here = guest;
                var row = Row(content, top, w - 52, guest.avatar, guest.name, "Sedang di kebunmu", false, ConnectStyle.Online);
                ConnectStyle.Button("Send Home", row, w - 52 - 144, 18, 132, 40, "Minta pulang", ConnectStyle.Tone.Plain, fontSize: 16, radius: 12).button.onClick.AddListener(() => CoopSession.SendHome(here));
                top += 84;
            }
        var rows = (requestsTab ? requests : following2.Where(f => !CoopSession.IsHost || !CoopSession.Peers.Any(g => g.name == f.player.username))).OrderByDescending(f => f.online).ThenBy(f => f.player.username).ToArray();
        foreach (var f in rows)
        {
            var captured = f;
            bool visit = !requestsTab && canVisit && doors.Any(d => d.owner.username == f.player.username);
            string status = f.online ? (string.IsNullOrEmpty(f.where) ? "Online" : "Online · " + f.where) : LastSeen(f.lastSeenUtc);
            var row = Row(content, top, w - 52, f.player.avatar, f.player.username, status, true, f.online ? ConnectStyle.Online : ConnectStyle.Offline);
            row.GetComponent<Button>().onClick.AddListener(() => Open(ConnectDock.Page.Profil, captured.player.username));
            if (requestsTab)
            {
                var accept = ConnectStyle.Button("Accept", row, w - 52 - 112, 18, 100, 40, "Terima", ConnectStyle.Tone.Primary, fontSize: 18, radius: 12);
                accept.button.onClick.AddListener(() => Follow(captured.player.username, true));
            }
            else
            {
                if (visit) VisitButton(row, captured.player.username, 166);
                else
                {
                var chat = ConnectStyle.Button("Chat", row, w - 52 - 104, 16, 44, 44, null, ConnectStyle.Tone.Ghost, "dock_chat", MainMenuIcon.Kind.Chat, iconSize: 28, radius: 22);
                chat.button.onClick.AddListener(() => Open(ConnectDock.Page.Chat, captured.player.username));
                }
                var more = ConnectStyle.Button("More", row, w - 52 - 56, 16, 44, 44, null, ConnectStyle.Tone.Ghost, "ic_titik_tiga", MainMenuIcon.Kind.Info, iconSize: 26, radius: 22);
                var rowRect = row;
                more.button.onClick.AddListener(() => FriendMenu(captured, rowRect));
            }
            top += 84;
        }
        // Members of my groups who are not friends: their farm is open to me too.
        if (!requestsTab)
            foreach (var mate in doors.Where(d => d.free && !following2.Any(f => f.player.username == d.owner.username)))
            {
                var row = Row(content, top, w - 52, mate.owner.avatar, mate.owner.username, mate.online ? "Satu grup · Online" : "Satu grup", false, mate.online ? ConnectStyle.Online : ConnectStyle.Offline);
                if (canVisit) VisitButton(row, mate.owner.username, 118);
                top += 84;
            }
        if (rows.Length == 0 && top == 0)
            Empty(content, requestsTab ? "Belum ada permintaan pertemanan." : "Belum ada teman. Cari nama pemain lalu tekan Tambah Teman.", w - 52);
        Fit(content, top);
    }

    RectTransform Row(RectTransform parent, float y, float w, int avatar, string name, string status, bool clickable, Color? dot)
    {
        var parts = ConnectStyle.Button("Row " + name, parent, 0, y, w, 76, null, ConnectStyle.Tone.Plain, radius: 16);
        parts.outer.color = ConnectStyle.LineSoft;
        if (!clickable) parts.button.transition = Selectable.Transition.None;
        ConnectStyle.Avatar(parts.rect, avatar, name, 12, 10, 56);
        ConnectStyle.Label("Name", parts.rect, name, 22, 82, 8, w - 200, 32, ConnectStyle.Ink, true);
        float sx = 82;
        if (dot.HasValue)
        {
            var d = ConnectStyle.Px("Status Dot", parts.rect, 84, 46, 12, 12);
            ConnectStyle.Fill(d, dot.Value, 6);
            sx = 102;
        }
        ConnectStyle.Label("Status", parts.rect, status, 17, sx, 38, w - sx - 120, 28, ConnectStyle.Muted);
        return parts.rect;
    }

    static string LastSeen(string utc)
    {
        if (string.IsNullOrEmpty(utc)) return "Offline";
        var span = DateTime.UtcNow - OnlineSession.ParseUtc(utc, DateTime.UtcNow);
        if (span.TotalMinutes < 60) return $"Offline · {Mathf.Max(1, (int)span.TotalMinutes)} menit lalu";
        if (span.TotalHours < 24) return $"Offline · {(int)span.TotalHours} jam lalu";
        return $"Offline · {(int)span.TotalDays} hari lalu";
    }

    void FriendMenu(FriendDto f, RectTransform row)
    {
        var (layerRect, box) = Popover(row, 210, 3);
        string user = f.player.username;
        MenuItem(box, 0, "Lihat profil", "ic_penjual", () => { ClearTransient(); Open(ConnectDock.Page.Profil, user); });
        MenuItem(box, 1, "Kirim pesan", "dock_chat", () => { ClearTransient(); Open(ConnectDock.Page.Chat, user); });
        MenuItem(box, 2, "Hapus teman", "ic_tutup", () => { ClearTransient(); Follow(user, false); }, ConnectStyle.Red);
    }

    async void Search(string query)
    {
        friendQuery = (query ?? "").Trim();
        if (friendQuery.Length < 2) { Toast("Ketik minimal 2 huruf nama pemain."); return; }
        if (preview) { searchResults = new[] { new PlayerBrief { username = "Lunaria", avatar = 3 }, new PlayerBrief { username = "Lukas", avatar = 6 } }; Rebuild(); return; }
        var r = await OnlineSession.Send("GET", "/api/players?q=" + Uri.EscapeDataString(friendQuery));
        if (this == null || page != ConnectDock.Page.Teman) return;
        if (!r.Ok) { Toast(r.Message); return; }
        searchResults = JsonUtility.FromJson<SearchDto>(r.body).players ?? Array.Empty<PlayerBrief>();
        Rebuild();
    }

    async void Follow(string username, bool follow)
    {
        if (preview) { Toast(follow ? $"Mengikuti {username}" : $"Berhenti mengikuti {username}"); return; }
        var r = await OnlineSession.Send("PUT", $"/api/players/{Uri.EscapeDataString(username)}/follow", new FollowBody { follow = follow });
        if (this == null) return;
        Toast(r.Ok ? (follow ? $"Sekarang berteman dengan {username}." : $"{username} dihapus dari teman.") : r.Message);
        if (r.Ok) { searchResults = null; Load(); }
    }

    // ---------- Chat ----------

    void BuildChat()
    {
        const float w = 507, h = 620;
        var p = Frame(w, h, 216, "head_chat", MainMenuIcon.Kind.Chat, "Chat");
        bool inThread = threadUser != null || threadGroup != null;
        Segmented(p, 22, 92, w - 44, "Pribadi", "Grup", "ic_penjual", "dock_teman", groupTab, v =>
        {
            groupTab = v; threadUser = threadGroup = null; thread = null; groupThread = null;
            Rebuild(); Load();
        });
        ConnectStyle.Divider(p, 0, 152, w, ConnectStyle.LineSoft);
        if (inThread) BuildThread(p, w, h);
        else BuildConversations(p, w, h);
    }

    void BuildConversations(RectTransform p, float w, float h)
    {
        var content = ConnectStyle.Scroll("List", p, 18, 164, w - 30, h - 182, out _);
        float y = 0;
        if (!groupTab)
        {
            foreach (var c in conversations.OrderByDescending(c => c.lastMessageAtUtc))
            {
                var captured = c.@with.username;
                var row = ChatRow(content, y, w - 46, c.@with.avatar, c.@with.username, (c.lastMine ? "Kamu: " : "") + c.lastMessage, c.lastMessageAtUtc, c.unread);
                row.onClick.AddListener(() => { threadUser = captured; thread = null; Rebuild(); Load(); });
                y += 84;
            }
            if (conversations.Length == 0) Empty(content, "Belum ada percakapan. Mulai chat dari menu Teman.", w - 46);
        }
        else
        {
            foreach (var g in groups.OrderByDescending(g => g.lastMessageAtUtc))
            {
                var captured = g.id;
                string last = string.IsNullOrEmpty(g.lastMessage) ? $"{g.memberCount} anggota" : (g.lastMine ? "Kamu: " : g.lastSender + ": ") + g.lastMessage;
                var row = ChatRow(content, y, w - 46, Mathf.Abs((g.name ?? "").GetHashCode()) % 12, g.name, last, g.lastMessageAtUtc, g.unread);
                row.onClick.AddListener(() => { threadGroup = captured; groupThread = null; Rebuild(); Load(); });
                y += 84;
            }
            if (groups.Length == 0) Empty(content, "Belum ikut grup. Grup dibuat dari Portal, lalu muncul di sini.", w - 46);
        }
        Fit(content, y);
    }

    Button ChatRow(RectTransform parent, float y, float w, int avatar, string name, string last, string atUtc, int unread)
    {
        var parts = ConnectStyle.Button("Chat " + name, parent, 0, y, w, 76, null, ConnectStyle.Tone.Plain, radius: 16);
        parts.outer.color = ConnectStyle.LineSoft;
        ConnectStyle.Avatar(parts.rect, avatar, name, 12, 10, 56);
        ConnectStyle.Label("Name", parts.rect, name, 21, 82, 8, w - 180, 32, ConnectStyle.Ink, true);
        ConnectStyle.Label("Last", parts.rect, last ?? "", 17, 82, 38, w - 140, 28, unread > 0 ? ConnectStyle.Ink : ConnectStyle.Muted, false, unread > 0);
        ConnectStyle.Label("Time", parts.rect, When(atUtc), 15, w - 92, 10, 80, 26, ConnectStyle.Muted, align: TextAlignmentOptions.MidlineRight);
        if (unread > 0)
        {
            var badge = ConnectStyle.Px("Unread", parts.rect, w - 44, 40, 28, 24);
            ConnectStyle.Fill(badge, ConnectStyle.Green, 12);
            ConnectStyle.Label("N", badge, unread > 9 ? "9+" : unread.ToString(), 14, 0, 0, 28, 24, Color.white, false, true, TextAlignmentOptions.Center);
        }
        return parts.button;
    }

    void BuildThread(RectTransform p, float w, float h)
    {
        bool group = threadGroup != null;
        var back = ConnectStyle.Button("Back", p, 12, 166, 40, 52, null, ConnectStyle.Tone.Ghost, "ic_kembali", MainMenuIcon.Kind.ChevronLeft, iconSize: 26, radius: 12);
        back.button.onClick.AddListener(() => { threadUser = threadGroup = null; Rebuild(); Load(); });

        string name; int avatar; string status; Color dot;
        if (group)
        {
            name = groupThread?.name ?? "Grup";
            avatar = Mathf.Abs(name.GetHashCode()) % 12;
            int online = groupThread?.members?.Count(m => m.online) ?? 0;
            status = groupThread != null ? $"{groupThread.members.Length} anggota · {online} online" : "Memuat…";
            dot = online > 0 ? ConnectStyle.Online : ConnectStyle.Offline;
        }
        else
        {
            name = threadUser;
            avatar = thread?.@with?.avatar ?? 0;
            bool online = friends?.following?.Any(f => f.player.username == threadUser && f.online) ?? false;
            status = online ? "Online" : "Pemain";
            dot = online ? ConnectStyle.Online : ConnectStyle.Offline;
        }
        ConnectStyle.Avatar(p, avatar, name, 58, 164, 54);
        ConnectStyle.Label("Name", p, name, 23, 124, 160, w - 210, 32, ConnectStyle.Ink, true);
        var d = ConnectStyle.Px("Dot", p, 126, 198, 12, 12);
        ConnectStyle.Fill(d, dot, 6);
        ConnectStyle.Label("Status", p, status, 16, 144, 190, w - 230, 26, ConnectStyle.Muted);
        if (!group)
        {
            var more = ConnectStyle.Button("More", p, w - 62, 168, 44, 48, null, ConnectStyle.Tone.Ghost, "ic_titik_tiga_v", MainMenuIcon.Kind.Info, iconSize: 26, radius: 12);
            var anchor = more.rect;
            more.button.onClick.AddListener(() =>
            {
                var (_, box) = Popover(anchor, 210, 2);
                MenuItem(box, 0, "Lihat profil", "ic_penjual", () => { ClearTransient(); Open(ConnectDock.Page.Profil, threadUser); });
                bool blocked = thread != null && thread.blockedByMe;
                MenuItem(box, 1, blocked ? "Buka blokir" : "Blokir", "ic_tutup", () => { ClearTransient(); Block(threadUser, !blocked); }, ConnectStyle.Red);
            });
        }
        ConnectStyle.Divider(p, 0, 228, w, ConnectStyle.LineSoft);

        var content = ConnectStyle.Scroll("Messages", p, 14, 236, w - 24, h - 236 - 86, out var scroll);
        float width = w - 24 - 16;
        float y = 8;
        if (group && groupThread != null)
            foreach (var m in groupThread.messages.OrderBy(m => m.id))
                y = Bubble(content, y, width, m.mine, m.isHidden ? "Pesan disembunyikan moderator." : m.fromBlocked ? "Pesan dari pemain yang kamu blokir." : m.body,
                    m.createdAtUtc, false, m.sender?.avatar ?? 0, m.sender?.username, true);
        else if (!group && thread != null)
            foreach (var m in thread.messages.OrderBy(m => m.id))
                y = Bubble(content, y, width, m.mine, m.isHidden ? "Pesan disembunyikan moderator." : m.body, m.createdAtUtc, m.read, thread.@with.avatar, thread.@with.username, false);
        bool loaded = group ? groupThread != null : thread != null;
        if (!loaded) Loading(content, 40, width);
        else if (y <= 8) Empty(content, "Belum ada pesan. Sapa dulu!", width);
        Fit(content, y + 8);
        scroll.verticalNormalizedPosition = 0;

        bool canSend = loaded && (group ? groupThread.canSend : thread.canSend);
        string blockedReason = !loaded ? null : group ? groupThread.sendBlockedReason : thread.sendBlockedReason;
        var input = ConnectStyle.Input("Message", p, 18, h - 74, w - 36 - 70, 56, canSend || !loaded ? "Tulis pesan…" : (blockedReason ?? "Tidak bisa mengirim pesan."), fontSize: 20);
        input.characterLimit = 500;
        input.text = draft;
        input.interactable = canSend;
        input.onValueChanged.AddListener(v => draft = v);
        ((RectTransform)input.textViewport).offsetMax = new Vector2(-56, -4);
        var emoji = ConnectStyle.Button("Quick", input.transform, w - 36 - 70 - 52, 8, 40, 40, null, ConnectStyle.Tone.Ghost, "ic_emoji", MainMenuIcon.Kind.Sun, iconSize: 28, radius: 20);
        emoji.button.interactable = canSend;
        emoji.button.onClick.AddListener(() => QuickPhrases(input));
        var send = ConnectStyle.Button("Send", p, w - 18 - 60, h - 74, 60, 56, null, ConnectStyle.Tone.Tab, "ic_kirim", MainMenuIcon.Kind.Send, iconSize: 28, radius: 16);
        send.icon.color = ConnectStyle.GreenDeep;
        send.button.interactable = canSend;
        send.button.onClick.AddListener(() => Send(input));
        input.onSubmit.AddListener(_ => Send(input));
    }

    /// <summary>One message bubble; returns the y below it.</summary>
    float Bubble(RectTransform content, float y, float width, bool mine, string body, string atUtc, bool read, int avatar, string sender, bool group)
    {
        const float maxText = 290, padX = 16, padY = 10;
        var measure = ConnectStyle.Label("Text", content, body, 19, 0, 0, maxText, 10, ConnectStyle.Ink);
        measure.enableAutoSizing = false;
        measure.textWrappingMode = TextWrappingModes.Normal;
        measure.overflowMode = TextOverflowModes.Overflow;
        Vector2 size = measure.GetPreferredValues(body, maxText, 0);
        float textW = Mathf.Min(maxText, Mathf.Ceil(size.x) + 2), textH = Mathf.Ceil(size.y);
        string time = When(atUtc, true);
        float timeW = mine ? 74 : 0;
        float bw = textW + padX * 2 + timeW, bh = Mathf.Max(46, textH + padY * 2);

        if (!mine && group && !string.IsNullOrEmpty(sender))
        {
            ConnectStyle.Label("Sender", content, sender, 15, 52, y, 260, 22, ConnectStyle.Green, false, true);
            y += 22;
        }
        float x = mine ? width - bw : 52;
        if (!mine) ConnectStyle.Avatar(content, avatar, sender ?? "?", 0, y + bh - 42, 42);
        var bubble = ConnectStyle.Px("Bubble", content, x, y, bw, bh);
        bubble.SetSiblingIndex(measure.transform.GetSiblingIndex());
        if (mine) ConnectStyle.Box(bubble, new Color(.74f, .87f, .64f, 1f), new Color(.62f, .78f, .52f, 1f), 18);
        else ConnectStyle.Box(bubble, ConnectStyle.Card, ConnectStyle.Line, 18);

        var rect = measure.rectTransform;
        rect.SetParent(bubble, false);
        rect.anchoredPosition = new Vector2(padX, -padY);
        rect.sizeDelta = new Vector2(textW, textH);
        if (mine)
        {
            ConnectStyle.Label("Time", bubble, time, 14, bw - timeW - 2, bh - 30, 46, 24, ConnectStyle.GreenDeep, align: TextAlignmentOptions.MidlineRight);
            ConnectStyle.Icon(bubble, "ic_terbaca", MainMenuIcon.Kind.Chevron, read ? new Color(.20f, .48f, .72f) : ConnectStyle.GreenDeep, bw - 25, bh - 26, 16);
        }
        else ConnectStyle.Label("Time", content, time, 14, x + bw + 8, y + bh - 26, 60, 22, ConnectStyle.Muted);
        return y + bh + 10;
    }

    void QuickPhrases(TMP_InputField input)
    {
        string[] phrases = { "Halo! 👋", "Terima kasih!", "Ayo main bareng!", "Mampir ke kebunku ya", "Sampai nanti!", "Siap, otw" };
        var (_, box) = Popover((RectTransform)input.transform, 260, phrases.Length, true);
        for (int i = 0; i < phrases.Length; i++)
        {
            string text = phrases[i].Replace(" 👋", "");
            MenuItem(box, i, text, null, () =>
            {
                ClearTransient();
                input.text = string.IsNullOrEmpty(input.text) ? text : input.text + " " + text;
                input.ActivateInputField();
            });
        }
    }

    async void Send(TMP_InputField input)
    {
        string body = input.text.Trim();
        if (body.Length == 0) return;
        if (preview)
        {
            var list = thread.messages.ToList();
            list.Add(new MessageDto { id = list.Count + 100, mine = true, body = body, createdAtUtc = DateTime.UtcNow.ToString("o") });
            thread.messages = list.ToArray();
            draft = "";
            Rebuild();
            return;
        }
        string path = threadGroup != null ? $"/api/chat/groups/{threadGroup}/messages" : $"/api/chat/with/{Uri.EscapeDataString(threadUser)}";
        input.interactable = false;
        var r = await OnlineSession.Send("POST", path, new MessageBody { body = body });
        if (this == null) return;
        if (!r.Ok) { input.interactable = true; Toast(r.Message); return; }
        draft = "";
        await LoadChat();
        if (this != null && page == ConnectDock.Page.Chat) { Rebuild(); FocusMessage(); }
    }

    void FocusMessage()
    {
        var field = panel?.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == "Message");
        if (field != null && field.interactable) field.ActivateInputField();
    }

    async void Block(string username, bool block)
    {
        if (preview) return;
        var r = await OnlineSession.Send("PUT", $"/api/chat/blocks/{Uri.EscapeDataString(username)}", new BlockBody { blocked = block });
        if (this == null) return;
        Toast(r.Ok ? (block ? $"{username} diblokir." : $"Blokir {username} dibuka.") : r.Message);
        if (r.Ok) { await LoadChat(); if (this != null) Rebuild(); }
    }
    [Serializable] sealed class BlockBody { public bool blocked; }

    static string When(string utc, bool timeOnly = false)
    {
        if (string.IsNullOrEmpty(utc)) return "";
        var local = OnlineSession.ParseUtc(utc, DateTime.UtcNow).ToLocalTime();
        if (timeOnly || local.Date == DateTime.Now.Date) return local.ToString("HH:mm");
        if (local.Date == DateTime.Now.Date.AddDays(-1)) return "Kemarin";
        return local.ToString("dd/MM");
    }

    // ---------- Shared bits ----------

    static void Fit(RectTransform content, float height) =>
        content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(((RectTransform)content.parent).rect.height, height));

    static void Loading(RectTransform parent, float y, float w) =>
        ConnectStyle.Label("Loading", parent, "Memuat…", 19, 0, y, w, 40, ConnectStyle.Muted, align: TextAlignmentOptions.Center);

    static void Empty(RectTransform parent, string text, float w)
    {
        var label = ConnectStyle.Label("Empty", parent, text, 19, 20, 30, w - 40, 80, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        label.textWrappingMode = TextWrappingModes.Normal;
    }

    /// <summary>Rounded-square portrait for the profile card.</summary>
    static void AvatarBox(Transform parent, int avatar, string name, float x, float y, float size)
    {
        var rect = ConnectStyle.Px("Portrait", parent, x, y, size, size);
        var sprite = ConnectStyle.Sprite($"avatar_{Mathf.Clamp(avatar, 0, 99):00}");
        ConnectStyle.Box(rect, ConnectStyle.Sage, ConnectStyle.Line, 20, 2);
        if (sprite != null)
        {
            var mask = ConnectStyle.Stretch("Mask", rect, 3);
            ConnectStyle.Fill(mask, Color.white, 17);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var image = ConnectStyle.Stretch("Art", mask).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return;
        }
        ConnectStyle.Avatar(rect, avatar, name, size * .16f, size * .16f, size * .68f);
    }

    /// <summary>A dimming layer over the panel with a centred card.</summary>
    RectTransform Modal(float w, float h)
    {
        ClearTransient();
        var size = panel.sizeDelta;
        var shade = ConnectStyle.Px("Modal", panel, 0, 0, size.x, size.y);
        ConnectStyle.Fill(shade, new Color(.078f, .069f, .064f, .78f), 26).raycastTarget = true;
        transientLayers.Add(shade.gameObject);
        var card = ConnectStyle.Px("Card", shade, (size.x - w) * .5f, (size.y - h) * .5f, w, h);
        ConnectStyle.Box(card, ConnectStyle.Card, ConnectStyle.Line, 22, 2).raycastTarget = true;
        return card;
    }

    /// <summary>A small menu under (or above) an anchor; a clear catcher closes it.</summary>
    (RectTransform layer, RectTransform box) Popover(RectTransform anchor, float w, int items, bool above = false)
    {
        ClearTransient();
        var size = panel.sizeDelta;
        var catcherRect = ConnectStyle.Px("Popover", panel, 0, 0, size.x, size.y);
        var catcherImage = catcherRect.gameObject.AddComponent<Image>();
        catcherImage.color = new Color(1, 1, 1, 0);
        var catcher = catcherRect.gameObject.AddComponent<Button>();
        catcher.targetGraphic = catcherImage;
        catcher.onClick.AddListener(ClearTransient);
        transientLayers.Add(catcherRect.gameObject);

        Vector3[] corners = new Vector3[4];
        anchor.GetWorldCorners(corners);
        Vector2 bottomRight = catcherRect.InverseTransformPoint(corners[3]);
        Vector2 topRight = catcherRect.InverseTransformPoint(corners[2]);
        float h = items * 46 + 12;
        float x = Mathf.Clamp(bottomRight.x - w, 12, size.x - w - 12);
        float y = above ? -topRight.y - h - 6 : -bottomRight.y + 6;
        y = Mathf.Clamp(y, 12, size.y - h - 12);
        var box = ConnectStyle.Px("Menu", catcherRect, x, y, w, h);
        var shadow = ConnectStyle.Stretch("Shadow", box);
        shadow.offsetMin = new Vector2(-2, -6); shadow.offsetMax = new Vector2(2, 0);
        ConnectStyle.Fill(shadow, new Color(0, 0, 0, .16f), 16);
        ConnectStyle.Box(ConnectStyle.Stretch("Body", box), ConnectStyle.Card, ConnectStyle.Line, 14).raycastTarget = true;
        return (catcherRect, box);
    }

    static void MenuItem(RectTransform box, int index, string text, string icon, Action pick, Color? color = null)
    {
        var row = ConnectStyle.Button(text, box, 6, 6 + index * 46, box.sizeDelta.x - 12, 44, null, ConnectStyle.Tone.Ghost, radius: 10);
        float left = 14;
        if (icon != null)
        {
            ConnectStyle.Icon(row.rect, icon, MainMenuIcon.Kind.Info, color ?? ConnectStyle.IconInk, 12, 11, 22);
            left = 44;
        }
        ConnectStyle.Label("Label", row.rect, text, 19, left, 0, box.sizeDelta.x - left - 24, 44, color ?? ConnectStyle.Ink, true);
        row.button.onClick.AddListener(() => pick());
    }

    void ClearTransient()
    {
        foreach (var go in transientLayers) if (go != null) Destroy(go);
        transientLayers.Clear();
    }

    void Toast(string message)
    {
        if (string.IsNullOrEmpty(message) || panel == null) { if (!string.IsNullOrEmpty(message)) GameplayInfoPanel.Notify(message); return; }
        var size = panel.sizeDelta;
        var old = panel.Find("Toast");
        if (old != null) Destroy(old.gameObject);
        var toast = ConnectStyle.Px("Toast", panel, 24, size.y + 10, size.x - 48, 46);
        ConnectStyle.Fill(toast, new Color(.262f, .231f, .217f, .94f), 23);
        ConnectStyle.Label("Text", toast, message, 17, 16, 0, size.x - 80, 46, Color.white, true, false, TextAlignmentOptions.Center);
        Destroy(toast.gameObject, 3.5f);
    }

#if UNITY_EDITOR
    /// <summary>Editor screenshots only: opens a panel on sample data without calling the server.</summary>
    public static void EditorPreview(ConnectDock.Page value, bool alternate)
    {
        if (instance == null) return;
        var s = instance;
        s.preview = true;
        string now = DateTime.UtcNow.ToString("o"), earlier = DateTime.UtcNow.AddMinutes(-3).ToString("o");
        PlayerBrief P(string n, int a) => new() { username = n, avatar = a };
        s.friends = new FriendsDto
        {
            following = new[]
            {
                new FriendDto { player = P("Luna", 3), online = true, followedByMe = true, where = "Pulau B" },
                new FriendDto { player = P("Oliver", 6), online = true, followedByMe = true },
                new FriendDto { player = P("Mika", 1), online = false, followedByMe = true, lastSeenUtc = DateTime.UtcNow.AddHours(-2).ToString("o") },
                new FriendDto { player = P("Rowan", 8), online = false, followedByMe = true, lastSeenUtc = DateTime.UtcNow.AddDays(-1).ToString("o") },
            },
            followers = new[] { new FriendDto { player = P("Sena", 4), followsMe = true }, new FriendDto { player = P("Hadi", 9), followsMe = true } },
        };
        s.profile = new ProfileDto
        {
            player = P(OnlineSession.Account?.username ?? "Jems", 0), isMe = true, online = true, following = 12, joinedAtUtc = DateTime.UtcNow.AddMonths(-2).ToString("o"),
            bio = "Petani pemula di tepi danau.",
            game = new GameSummaryDto { day = 28, villageLevel = 12, houseLevel = 2, fishSpecies = 14, questsCompleted = 6, animals = new[] { new NamedCount { key = "cow", count = 2 } } },
        };
        s.conversations = new[]
        {
            new ConversationDto { @with = P("Luna", 3), lastMessage = "Mau main ke farm aku?", lastMessageAtUtc = earlier, unread = 2 },
            new ConversationDto { @with = P("Oliver", 6), lastMessage = "Makasih ikannya!", lastMine = true, lastMessageAtUtc = DateTime.UtcNow.AddDays(-1).ToString("o") },
        };
        s.thread = new ThreadDto
        {
            @with = P("Luna", 3), canSend = true,
            messages = new[]
            {
                new MessageDto { id = 1, body = "Halo Jems!", createdAtUtc = earlier },
                new MessageDto { id = 2, body = "Mau main ke farm aku? Semangkanya baru panen, banyak banget.", createdAtUtc = earlier },
                new MessageDto { id = 3, mine = true, read = true, body = "Boleh, nanti aku mampir.", createdAtUtc = now },
            },
        };
        s.requestsTab = false;
        s.searchResults = null;
        s.Open(value, value == ConnectDock.Page.Chat && alternate ? "Luna" : null);
        if (value == ConnectDock.Page.Teman && alternate) { s.requestsTab = true; s.Rebuild(); }
        if (value == ConnectDock.Page.Profil && alternate) s.BeginEdit();
    }
#endif
}
