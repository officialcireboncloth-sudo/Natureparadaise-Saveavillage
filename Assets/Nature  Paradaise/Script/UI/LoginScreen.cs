using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Online-only gate shown over the main menu: sign in with Google or with username and password (or register),
/// then download the cloud saves. The menu underneath stays blocked until <see cref="IsReady"/>.
/// Built in code in the Nature Connect look (cream paper, no outlines, Noto Sans), so it needs no prefab.
/// </summary>
public sealed class LoginScreen : MonoBehaviour
{
    enum Mode { Login, Register }

    const float CardWidth = 600f, Pad = 50f, FieldHeight = 58f, FieldGap = 14f;
    static readonly Regex UsernamePattern = new("^[A-Za-z0-9_]{3,20}$");

    Action onReady;
    Mode mode = Mode.Login;
    bool busy, remember = true, offlineEditor, googleWaiting, googleCancel;
    /// <summary>Download link when this game version is too old to play online; then the card only offers the update.</summary>
    string updateUrl, updateMessage;

    RectTransform canvasRect, cardRect, content;
    GameObject backdrop, card, badge;
    TMP_Text badgeText, status;
    TMP_InputField loginField, emailField, passwordField, confirmField;
    ConnectStyle.ButtonParts primary, google, switchLink;
    Button rememberButton, offlineButton;
    MainMenuRoundedImage rememberBox;
    GameObject rememberCheck;
    readonly List<TMP_InputField> tabOrder = new();

    public static bool IsReady => OnlineSession.IsSignedIn && CloudSaveStore.Active != null;

    /// <summary>Adds the gate to the current scene. <paramref name="ready"/> runs once the player may enter the menu.</summary>
    public static LoginScreen Open(Action ready)
    {
        var screen = new GameObject("Login Screen").AddComponent<LoginScreen>();
        screen.onReady = ready;
        return screen;
    }

    void Awake()
    {
        Build();
        OnlineSession.SessionEnded += HandleSessionEnded;
    }

    void OnDestroy() => OnlineSession.SessionEnded -= HandleSessionEnded;

    async void Start()
    {
        if (IsReady) { Enter(); return; }
        ShowForm(Mode.Login, null, false);
        if (!await VersionAllowed() || this == null) return;

        string ended = OnlineSession.PendingSignOutMessage;
        OnlineSession.PendingSignOutMessage = null;
        if (!string.IsNullOrEmpty(ended)) { ShowForm(Mode.Login, ended, true); return; }

        if (!OnlineSession.HasRememberedLogin) { ShowForm(Mode.Login, null, false); return; }

        SetBusy("Menghubungkan ke server…");
        var resumed = await OnlineSession.ResumeRemembered();
        if (this == null) return;
        if (!resumed.Ok) { ShowForm(Mode.Login, resumed.Message, true); return; }
        await DownloadSavesThenEnter();
    }

    void Update()
    {
        if (busy || card == null || !card.activeSelf || tabOrder.Count == 0) return;
        if (Input.GetKeyDown(KeyCode.Tab)) FocusNext(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Submit();
    }

    // ---------- Flow ----------

    [Serializable] sealed class VersionCheckDto { public string minimumVersion, latestVersion, downloadUrl; public bool updateRequired, updateAvailable; }

    /// <summary>
    /// Asks the server whether this build may still play. A server that cannot be reached is not treated
    /// as "outdated": the login itself will then report the connection problem.
    /// </summary>
    async Task<bool> VersionAllowed()
    {
        SetBusy("Memeriksa versi game…");
        var response = await ApiClient.Send("GET", $"/api/game/version-check?version={UnityEngine.Networking.UnityWebRequest.EscapeURL(Application.version)}&platform=windows");
        if (this == null || !response.Ok) return true;
        var check = response.Read<VersionCheckDto>();
        if (!check.updateRequired) return true;

        updateUrl = string.IsNullOrEmpty(check.downloadUrl) ? OnlineConfig.BaseUrl + "/#/download" : check.downloadUrl;
        updateMessage = $"Versi game {Application.version} sudah tidak didukung. Unduh versi {check.latestVersion ?? check.minimumVersion} untuk bermain online.";
        ShowForm(Mode.Login, updateMessage, true);
        return false;
    }

    async void Submit()
    {
        if (updateUrl != null) { Application.OpenURL(updateUrl); return; }
        if (busy) return;
        string login = loginField.text.Trim(), password = passwordField.text;
        ApiResponse response;

        if (mode == Mode.Login)
        {
            if (login.Length == 0 || password.Length == 0) { ShowStatus("Isi username/email dan password.", true); return; }
            SetBusy("Masuk…");
            response = await OnlineSession.Login(login, password, remember);
        }
        else
        {
            string email = emailField.text.Trim();
            string problem = ValidateRegistration(login, email, password, confirmField.text);
            if (problem != null) { ShowStatus(problem, true); return; }
            SetBusy("Membuat akun…");
            response = await OnlineSession.Register(login, email, password, remember);
        }

        if (this == null) return;
        if (!response.Ok) { ShowForm(mode, response.Message, true); return; }
        passwordField.text = "";
        if (confirmField != null) confirmField.text = "";
        await DownloadSavesThenEnter();
    }

    /// <summary>Opens Google's sign-in page in the browser and waits for it; "Batal" stops the wait.</summary>
    async void SignInWithGoogle()
    {
        if (busy || updateUrl != null) return;
        googleWaiting = true; googleCancel = false;
        SetBusy("Selesaikan login di browser yang terbuka…");
        SetLink("Batal", true);

        var response = await OnlineSession.GoogleSignIn(remember, () => googleCancel || this == null);
        googleWaiting = false;
        if (this == null) return;
        if (!response.Ok)
        {
            if (googleCancel) ShowForm(mode, "Login Google dibatalkan.", false);
            else if (response.ErrorCode == "google_disabled") ShowForm(mode, "Login dengan Google belum diaktifkan di server. Pakai username dan password dulu.", true);
            else ShowForm(mode, response.Message, true);
            return;
        }
        await DownloadSavesThenEnter();
    }

    async Task DownloadSavesThenEnter()
    {
        SetBusy("Mengunduh data save…");
        var downloaded = await CloudSaveStore.Download();
        if (this == null) return;
        if (!downloaded.Ok)
        {
            ShowForm(Mode.Login, "Gagal mengunduh save: " + downloaded.Message, true);
            return;
        }
        SetBusy("Mengambil dompet dan harga pasar…");
        var wallet = await OnlineWallet.Refresh();
        var catalog = wallet.Ok ? await OnlineCatalog.Download() : wallet;
        if (this == null) return;
        if (!catalog.Ok)
        {
            ShowForm(Mode.Login, "Gagal mengambil data ekonomi: " + catalog.Message, true);
            return;
        }
        Enter();
    }

    void Enter()
    {
        busy = false;
        OnlineRuntime.Ensure();
        SetGateVisible(false);
        badgeText.text = offlineEditor ? "Mode offline (Editor) · save lokal"
            : $"Masuk sebagai <b>{OnlineSession.Account?.username}</b> · {OnlineWallet.DisplayBalance:N0} G";
        onReady?.Invoke();
    }

    async void SignOut()
    {
        if (busy) return;
        if (offlineEditor) { offlineEditor = false; ShowForm(Mode.Login, null, false); return; }
        if (CloudSaveStore.Active != null && CloudSaveStore.Active.HasPendingUploads)
        {
            badgeText.text = "Tunggu, save masih dikirim…";
            return;
        }
        SetBusy("Keluar…");
        await OnlineSession.SignOut();
        if (this != null) ShowForm(Mode.Login, "Kamu sudah keluar.", false);
    }

    void HandleSessionEnded(string message)
    {
        if (this != null) ShowForm(Mode.Login, message, true);
    }

    void PlayOfflineInEditor()
    {
        offlineEditor = true;
        Enter();
    }

    void LinkClicked()
    {
        if (googleWaiting) { googleCancel = true; ShowStatus("Membatalkan…", false); return; }
        if (busy) return;
        ShowForm(mode == Mode.Login ? Mode.Register : Mode.Login, null, false);
    }

    static string ValidateRegistration(string username, string email, string password, string confirm)
    {
        if (!UsernamePattern.IsMatch(username)) return "Username 3-20 karakter: huruf, angka, atau garis bawah (_).";
        int at = email.IndexOf('@');
        if (at < 1 || at == email.Length - 1 || email.IndexOf('.', at) < 0) return "Format email tidak valid.";
        if (password.Length < 8 || password.Length > 128) return "Password 8-128 karakter.";
        bool letter = false, digit = false;
        foreach (char c in password) { letter |= char.IsLetter(c); digit |= char.IsDigit(c); }
        if (!letter || !digit) return "Password harus berisi huruf dan angka.";
        if (password != confirm) return "Konfirmasi password tidak sama.";
        return null;
    }

    // ---------- View state ----------

    /// <summary>Rebuilds the card for <paramref name="value"/> (or the update notice), keeping the typed username.</summary>
    void ShowForm(Mode value, string message, bool isError)
    {
        busy = false;
        mode = value;
        SetGateVisible(true);
        string keepLogin = loginField != null ? loginField.text : "";
        BuildCard();
        if (loginField != null) loginField.text = keepLogin;
        SetInteractable(true);
        ShowStatus(message, isError);
        if (loginField != null) Focus(loginField);
    }

    void SetBusy(string message)
    {
        busy = true;
        SetGateVisible(true);
        if (content == null) BuildCard();
        SetInteractable(false);
        ShowStatus(message, false);
    }

    /// <summary>The gate (backdrop, card, Editor offline button) and the account badge are never shown together.</summary>
    void SetGateVisible(bool gate)
    {
        backdrop.SetActive(gate);
        card.SetActive(gate);
        if (offlineButton != null) offlineButton.transform.parent.gameObject.SetActive(gate);
        badge.SetActive(!gate);
    }

    void SetInteractable(bool value)
    {
        foreach (var field in new[] { loginField, emailField, passwordField, confirmField })
            if (field != null) field.interactable = value;
        foreach (var parts in new[] { primary, google, switchLink })
            if (parts != null) parts.button.interactable = value;
        if (rememberButton != null) rememberButton.interactable = value;
        if (offlineButton != null) offlineButton.interactable = value;
        if (value) SetLink(LinkText(), true);
    }

    string LinkText() => updateUrl != null ? "" : mode == Mode.Register ? "Sudah punya akun? <b>Masuk</b>" : "Belum punya akun? <b>Daftar</b>";

    void SetLink(string text, bool interactable)
    {
        if (switchLink == null) return;
        switchLink.label.text = text;
        switchLink.button.interactable = interactable;
        switchLink.rect.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    void ShowStatus(string message, bool isError)
    {
        if (status == null) return;
        status.text = message ?? "";
        status.color = isError ? ConnectStyle.Red : ConnectStyle.Muted;
    }

    void FocusNext(int direction)
    {
        int index = tabOrder.FindIndex(f => f.isFocused);
        Focus(tabOrder[(index + direction + tabOrder.Count) % tabOrder.Count]);
    }

    static void Focus(TMP_InputField field)
    {
        EventSystem.current?.SetSelectedGameObject(field.gameObject);
        field.ActivateInputField();
    }

    void ToggleRemember()
    {
        remember = !remember;
        PaintRemember();
    }

    void PaintRemember()
    {
        if (rememberBox == null) return;
        rememberBox.color = remember ? ConnectStyle.Green : ConnectStyle.Line;
        rememberCheck.SetActive(remember);
    }

#if UNITY_EDITOR
    /// <summary>Capture test only: 0 login, 1 register with an error, 2 waiting for Google in the browser.</summary>
    public void EditorPreview(int page)
    {
        updateUrl = null;
        googleWaiting = false;
        if (page == 1) { ShowForm(Mode.Register, "Format email tidak valid.", true); return; }
        ShowForm(Mode.Login, null, false);
        if (page == 2) { googleWaiting = true; SetBusy("Selesaikan login di browser yang terbuka…"); SetLink("Batal", true); }
    }

#endif
    // ---------- Construction ----------

    void Build()
    {
        var canvas = ConnectStyle.Canvas(transform, "Login Canvas", 500);
        canvasRect = (RectTransform)canvas.transform;
        if (EventSystem.current == null) new GameObject("EventSystem_Login", typeof(EventSystem), typeof(StandaloneInputModule));

        // The backdrop swallows clicks so the main menu underneath cannot be used before login.
        var dim = ConnectStyle.Stretch("Backdrop", canvasRect);
        ConnectStyle.Fill(dim, new Color(.05f, .08f, .04f, .72f), 0).raycastTarget = true;
        backdrop = dim.gameObject;

        cardRect = GameplayHUDStyle.Rect("Login Card", canvasRect, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        cardRect.pivot = new Vector2(.5f, .5f);
        var shadow = ConnectStyle.Stretch("Shadow", cardRect);
        shadow.offsetMin = new Vector2(-4, -14); shadow.offsetMax = new Vector2(4, -2);
        ConnectStyle.Fill(shadow, new Color(.03f, .06f, .02f, .30f), 36);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", cardRect), ConnectStyle.Paper, 32).raycastTarget = true;
        card = cardRect.gameObject;

#if UNITY_EDITOR
        // Lets developers test the menu without the server; builds never get this button.
        var corner = GameplayHUDStyle.Rect("Offline Editor", canvasRect, Vector2.zero, Vector2.zero);
        corner.pivot = Vector2.zero; corner.sizeDelta = new Vector2(360, 50); corner.anchoredPosition = new Vector2(24, 24);
        var offline = ConnectStyle.Button("Offline", corner, 0, 0, 360, 50, "Main offline (khusus Editor)", ConnectStyle.Tone.Plain, fontSize: 18, radius: 25, serif: false);
        offlineButton = offline.button;
        offlineButton.onClick.AddListener(PlayOfflineInEditor);
#endif

        // Account pill, top right, once signed in.
        var pill = GameplayHUDStyle.Rect("Account Badge", canvasRect, new Vector2(1, 1), new Vector2(1, 1));
        pill.pivot = new Vector2(1, 1); pill.sizeDelta = new Vector2(540, 60); pill.anchoredPosition = new Vector2(-24, -20);
        var pillShadow = ConnectStyle.Stretch("Shadow", pill);
        pillShadow.offsetMin = new Vector2(-2, -6); pillShadow.offsetMax = new Vector2(2, -1);
        ConnectStyle.Fill(pillShadow, new Color(.03f, .06f, .02f, .25f), 30);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", pill), ConnectStyle.Paper, 30).raycastTarget = true;
        ConnectStyle.Icon(pill, "dock_profil", MainMenuIcon.Kind.Person, ConnectStyle.GreenDeep, 20, 17, 26);
        badgeText = ConnectStyle.Label("Account", pill, "", 18, 56, 0, 330, 60, ConnectStyle.Ink);
        var signOut = ConnectStyle.Button("Sign Out", pill, 540 - 134, 10, 120, 40, "Keluar", ConnectStyle.Tone.Soft, fontSize: 18, radius: 20);
        signOut.button.onClick.AddListener(SignOut);
        badge = pill.gameObject;
        badge.SetActive(false);
    }

    /// <summary>Lays out the card for the current mode; every control is rebuilt so no row leaves a gap.</summary>
    void BuildCard()
    {
        if (content != null) Destroy(content.gameObject);
        content = ConnectStyle.Stretch("Content", cardRect);
        loginField = emailField = passwordField = confirmField = null;
        primary = google = switchLink = null;
        rememberButton = null; rememberBox = null; rememberCheck = null;
        tabOrder.Clear();

        bool register = mode == Mode.Register, update = updateUrl != null;
        float w = CardWidth - Pad * 2, y = 34;

        // Brand line: leaf + "Nature Paradise".
        var brand = ConnectStyle.Label("Brand", content, "Nature Paradise", 17, 0, y, 10, 26, ConnectStyle.GreenDeep, true);
        brand.enableAutoSizing = false;
        float brandWidth = brand.GetPreferredValues("Nature Paradise").x + 8;
        float brandX = (CardWidth - brandWidth - 26) * .5f;
        ConnectStyle.Icon(content, "daun_kecil", MainMenuIcon.Kind.Leaf, ConnectStyle.Green, brandX, y + 3, 20);
        brand.rectTransform.sizeDelta = new Vector2(brandWidth, brand.rectTransform.sizeDelta.y);
        brand.rectTransform.anchoredPosition = new Vector2(brandX + 26, brand.rectTransform.anchoredPosition.y);
        y += 32;

        string title = update ? "Perlu Update" : register ? "Buat Akun" : "Selamat Datang";
        string subtitle = update ? "Versi baru sudah tersedia." : register ? "Satu akun untuk game dan portal Nature Connect."
            : "Masuk untuk bermain dan menyimpan progres di cloud.";
        ConnectStyle.Label("Title", content, title, 38, Pad, y, w, 54, ConnectStyle.Ink, true, false, TextAlignmentOptions.Center);
        y += 56;
        ConnectStyle.Label("Subtitle", content, subtitle, 18, Pad, y, w, 28, ConnectStyle.Muted, false, false, TextAlignmentOptions.Center);
        y += 50;

        if (update)
        {
            status = Status(y, 88);
            y += 100;
            primary = ConnectStyle.Button("Primary", content, Pad, y, w, 60, "Unduh versi terbaru", ConnectStyle.Tone.Primary, fontSize: 22, radius: 18);
            primary.button.onClick.AddListener(Submit);
            y += 80;
            Finish(y);
            return;
        }

        google = ConnectStyle.Button("Google", content, Pad, y, w, 62, register ? "Daftar dengan Google" : "Masuk dengan Google",
            ConnectStyle.Tone.Plain, "logo_google", MainMenuIcon.Kind.Globe, 21, 18, 28);
        google.fill.color = Color.white;
        if (google.icon != null) google.icon.color = Color.white; // the logo keeps its own colours
        google.button.onClick.AddListener(SignInWithGoogle);
        y += 80;

        // "atau" divider.
        var or = ConnectStyle.Label("Or", content, "atau", 16, 0, y, CardWidth, 24, ConnectStyle.Muted, false, false, TextAlignmentOptions.Center);
        or.enableAutoSizing = false;
        float orHalf = or.GetPreferredValues("atau").x * .5f + 14;
        ConnectStyle.Divider(content, Pad, y + 12, CardWidth * .5f - orHalf - Pad, ConnectStyle.LineSoft);
        ConnectStyle.Divider(content, CardWidth * .5f + orHalf, y + 12, CardWidth * .5f - orHalf - Pad, ConnectStyle.LineSoft);
        y += 40;

        loginField = Field(ref y, register ? "Username" : "Username atau email", false, 254);
        if (register) emailField = Field(ref y, "Email", false, 254);
        passwordField = Field(ref y, "Password", true, 128);
        if (register) confirmField = Field(ref y, "Ulangi password", true, 128);
        y += 2;

        // "Ingat saya" with a drawn check box.
        var row = ConnectStyle.Button("Remember", content, Pad - 6, y, 330, 34, null, ConnectStyle.Tone.Ghost);
        rememberButton = row.button;
        rememberButton.onClick.AddListener(ToggleRemember);
        var box = ConnectStyle.Px("Box", row.rect, 6, 4, 26, 26);
        rememberBox = ConnectStyle.Fill(box, ConnectStyle.Green, 7);
        rememberCheck = new GameObject("Check", typeof(RectTransform));
        rememberCheck.transform.SetParent(box, false);
        var checkRect = (RectTransform)rememberCheck.transform;
        checkRect.anchorMin = Vector2.zero; checkRect.anchorMax = Vector2.one;
        checkRect.offsetMin = checkRect.offsetMax = Vector2.zero;
        Stroke(rememberCheck.transform, new Vector2(6, 13.5f), new Vector2(11, 18.5f), 3.2f);
        Stroke(rememberCheck.transform, new Vector2(11, 18.5f), new Vector2(20, 8.5f), 3.2f);
        ConnectStyle.Label("Remember Label", row.rect, "Ingat saya di perangkat ini", 17, 44, 0, 280, 34, ConnectStyle.Ink);
        PaintRemember();
        y += 44;

        status = Status(y, 44);
        y += 52;

        primary = ConnectStyle.Button("Primary", content, Pad, y, w, 60, register ? "Daftar" : "Masuk", ConnectStyle.Tone.Primary, fontSize: 22, radius: 18);
        primary.button.onClick.AddListener(Submit);
        y += 74;
        Finish(y);
    }

    /// <summary>Switch link, server line and the card height.</summary>
    void Finish(float y)
    {
        switchLink = ConnectStyle.Button("Switch Mode", content, Pad, y, CardWidth - Pad * 2, 32, LinkText(), ConnectStyle.Tone.Ghost, fontSize: 17, serif: false);
        switchLink.label.color = ConnectStyle.GreenDeep;
        switchLink.button.onClick.AddListener(LinkClicked);
        SetLink(LinkText(), true);
        y += 40;
        if (Debug.isDebugBuild)
        {
            // Test builds only: the address of the server to play on, e.g. the computer on the same Wi-Fi.
            var server = ConnectStyle.Input("Server Field", content, Pad, y, CardWidth - Pad * 2, 34, "Alamat server", fontSize: 14);
            server.SetTextWithoutNotify(OnlineConfig.BaseUrl);
            server.onEndEdit.AddListener(typed => { OnlineConfig.Use(typed); server.SetTextWithoutNotify(OnlineConfig.BaseUrl); });
            y += 34 + 22;
        }
        else
        {
            ConnectStyle.Label("Server", content, "Server: " + OnlineConfig.BaseUrl, 13, Pad, y, CardWidth - Pad * 2, 22, ConnectStyle.Muted,
                false, false, TextAlignmentOptions.Center);
            y += 22 + 28;
        }
        cardRect.sizeDelta = new Vector2(CardWidth, y);
    }

    TMP_Text Status(float y, float h)
    {
        var text = ConnectStyle.Label("Status", content, "", 16, Pad, y, CardWidth - Pad * 2, h, ConnectStyle.Muted, false, false, TextAlignmentOptions.Center);
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    TMP_InputField Field(ref float y, string placeholder, bool password, int limit)
    {
        var field = ConnectStyle.Input(placeholder + " Field", content, Pad, y, CardWidth - Pad * 2, FieldHeight, placeholder, fontSize: 19);
        // A soft sunk fill reads as a field on the paper card without any outline.
        var fill = field.GetComponent<MainMenuRoundedImage>();
        if (fill != null) fill.color = ConnectStyle.Card;
        field.characterLimit = limit;
        if (password) field.contentType = TMP_InputField.ContentType.Password;
        field.ForceLabelUpdate();
        tabOrder.Add(field);
        y += FieldHeight + FieldGap;
        return field;
    }

    /// <summary>A rounded white bar from <paramref name="a"/> to <paramref name="b"/> (pixels from the box's top-left).</summary>
    static void Stroke(Transform parent, Vector2 a, Vector2 b, float thickness)
    {
        var rect = GameplayHUDStyle.Rect("Stroke", parent, new Vector2(0, 1), new Vector2(0, 1));
        rect.pivot = new Vector2(.5f, .5f);
        Vector2 d = b - a;
        rect.sizeDelta = new Vector2(d.magnitude + thickness * .6f, thickness);
        rect.anchoredPosition = new Vector2((a.x + b.x) * .5f, -(a.y + b.y) * .5f);
        rect.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        ConnectStyle.Fill(rect, Color.white, thickness * .5f);
    }

    /// <summary>Styled text field; also used by the Pasar Online menu.</summary>
    internal static TMP_InputField InputField(Transform parent, string placeholderText, bool password)
    {
        var background = CommerceUIStyle.Panel(placeholderText + " Field", parent, .07f, .5f, .86f, .08f, CommerceUIStyle.Card);
        background.raycastTarget = true;
        var rect = background.rectTransform;

        var viewport = GameplayHUDStyle.Rect("Viewport", rect, new Vector2(.04f, .05f), new Vector2(.96f, .95f));
        viewport.gameObject.AddComponent<RectMask2D>();

        var text = GameplayHUDStyle.Text("Text", viewport, "", 22, Vector2.zero, Vector2.one);
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = true;

        var placeholder = GameplayHUDStyle.Text("Placeholder", viewport, placeholderText, 22, Vector2.zero, Vector2.one);
        placeholder.enableAutoSizing = false;
        placeholder.fontStyle = FontStyles.Italic;
        placeholder.color = GameplayHUDStyle.Muted;

        var input = rect.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = viewport;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.targetGraphic = background;
        input.fontAsset = text.font;
        input.pointSize = 22;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = password ? 128 : 254;
        if (password) input.contentType = TMP_InputField.ContentType.Password;
        input.ForceLabelUpdate();
        return input;
    }
}
