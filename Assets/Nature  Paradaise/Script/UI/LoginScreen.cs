using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Online-only gate shown over the main menu: login or register, then download the cloud saves.
/// The menu underneath stays blocked until <see cref="IsReady"/>. Built entirely in code, so it
/// needs no prefab and keeps a readable fallback without art.
/// </summary>
public sealed class LoginScreen : MonoBehaviour
{
    enum Mode { Login, Register }

    static readonly Color ErrorColor = new(1f, .55f, .5f);
    static readonly Regex UsernamePattern = new("^[A-Za-z0-9_]{3,20}$");

    Action onReady;
    Mode mode = Mode.Login;
    bool busy, remember = true, offlineEditor;

    GameObject backdrop, card, badge;
    TMP_Text heading, status, rememberLabel, switchLabel, badgeText, serverLabel;
    TMP_InputField loginField, emailField, passwordField, confirmField;
    Button primary, switchButton, rememberButton, offlineButton;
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
        if (busy || card == null || !card.activeSelf) return;
        if (Input.GetKeyDown(KeyCode.Tab)) FocusNext(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Submit();
    }

    // ---------- Flow ----------

    [Serializable] sealed class VersionCheckDto { public string minimumVersion, latestVersion, downloadUrl; public bool updateRequired, updateAvailable; }

    /// <summary>Download link when this game version is too old to play online; then the form only offers the update.</summary>
    string updateUrl;

    /// <summary>
    /// Asks the server whether this build may still play. A server that cannot be reached is not treated
    /// as "outdated": the login itself will then report the connection problem.
    /// </summary>
    async System.Threading.Tasks.Task<bool> VersionAllowed()
    {
        SetBusy("Memeriksa versi game…");
        var response = await ApiClient.Send("GET", $"/api/game/version-check?version={UnityEngine.Networking.UnityWebRequest.EscapeURL(Application.version)}&platform=windows");
        if (this == null || !response.Ok) return true;
        var check = response.Read<VersionCheckDto>();
        if (!check.updateRequired) return true;

        updateUrl = string.IsNullOrEmpty(check.downloadUrl) ? OnlineConfig.BaseUrl + "/#/download" : check.downloadUrl;
        ShowForm(Mode.Login, $"Versi game {Application.version} sudah tidak didukung. Unduh versi {check.latestVersion ?? check.minimumVersion} untuk bermain online.", true);
        heading.text = "Perlu Update";
        foreach (var field in new[] { loginField, emailField, passwordField, confirmField }) field.gameObject.SetActive(false);
        rememberButton.gameObject.SetActive(false);
        switchButton.gameObject.SetActive(false);
        primary.GetComponentInChildren<TMP_Text>().text = "Unduh versi terbaru";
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
        passwordField.text = confirmField.text = "";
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

    void ShowForm(Mode value, string message, bool isError)
    {
        busy = false;
        mode = value;
        bool register = mode == Mode.Register;
        SetGateVisible(true);

        heading.text = register ? "Buat Akun Baru" : "Masuk ke Nature Paradise";
        SetPlaceholder(loginField, register ? "Username" : "Username atau email");
        emailField.gameObject.SetActive(register);
        confirmField.gameObject.SetActive(register);
        PlaceRow(loginField, .74f);
        if (register) { PlaceRow(emailField, .64f); PlaceRow(passwordField, .54f); PlaceRow(confirmField, .44f); }
        else PlaceRow(passwordField, .62f);
        primary.GetComponentInChildren<TMP_Text>().text = register ? "Daftar" : "Masuk";
        switchLabel.text = register ? "Sudah punya akun? Masuk" : "Belum punya akun? Daftar";
        rememberLabel.text = remember ? "[x] Ingat saya di perangkat ini" : "[  ] Ingat saya di perangkat ini";
        SetInteractable(true);

        tabOrder.Clear();
        tabOrder.Add(loginField);
        if (register) tabOrder.Add(emailField);
        tabOrder.Add(passwordField);
        if (register) tabOrder.Add(confirmField);

        ShowStatus(message, isError);
        Focus(loginField);
    }

    void SetBusy(string message)
    {
        busy = true;
        SetGateVisible(true);
        SetInteractable(false);
        ShowStatus(message, false);
    }

    /// <summary>The gate (backdrop, card, Editor offline button) and the account badge are never shown together.</summary>
    void SetGateVisible(bool gate)
    {
        backdrop.SetActive(gate);
        card.SetActive(gate);
        if (offlineButton != null) offlineButton.gameObject.SetActive(gate);
        badge.SetActive(!gate);
    }

    void SetInteractable(bool value)
    {
        foreach (var field in new[] { loginField, emailField, passwordField, confirmField }) field.interactable = value;
        foreach (var button in new[] { primary, switchButton, rememberButton, offlineButton })
            if (button != null) button.interactable = value;
    }

    void ShowStatus(string message, bool isError)
    {
        status.text = message ?? "";
        status.color = isError ? ErrorColor : GameplayHUDStyle.Muted;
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

    static void SetPlaceholder(TMP_InputField field, string value) => ((TMP_Text)field.placeholder).text = value;

    // ---------- Construction ----------

    void Build()
    {
        var canvasObject = new GameObject("Login Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        Transform root = canvasObject.transform;

        // The backdrop swallows clicks so the main menu underneath cannot be used before login.
        var backdropRect = GameplayHUDStyle.Rect("Backdrop", root, Vector2.zero, Vector2.one);
        var backdropImage = backdropRect.gameObject.AddComponent<Image>();
        backdropImage.color = new Color(.03f, .07f, .08f, .72f);
        backdrop = backdropRect.gameObject;

        var cardImage = CommerceUIStyle.Panel("Login Card", root, .34f, .13f, .32f, .74f, CommerceUIStyle.Ink);
        cardImage.raycastTarget = true;
        card = cardImage.gameObject;
        Transform c = card.transform;

        heading = CommerceUIStyle.Label("Heading", c, "", 34, .07f, .87f, .86f, .09f, true);
        heading.alignment = TextAlignmentOptions.Center;

        loginField = InputField(c, "Username atau email", false);
        emailField = InputField(c, "Email", false);
        passwordField = InputField(c, "Password", true);
        confirmField = InputField(c, "Ulangi password", true);

        rememberButton = CommerceUIStyle.Button("Remember", c, "", .07f, .37f, .86f, .065f);
        rememberLabel = rememberButton.GetComponentInChildren<TMP_Text>();
        rememberLabel.fontSize = rememberLabel.fontSizeMax = 19;
        rememberLabel.alignment = TextAlignmentOptions.MidlineLeft;
        rememberButton.GetComponent<Image>().color = Color.clear;
        rememberButton.onClick.AddListener(() =>
        {
            remember = !remember;
            rememberLabel.text = remember ? "[x] Ingat saya di perangkat ini" : "[  ] Ingat saya di perangkat ini";
        });

        status = CommerceUIStyle.Label("Status", c, "", 19, .07f, .27f, .86f, .09f);
        status.alignment = TextAlignmentOptions.Center;
        status.textWrappingMode = TextWrappingModes.Normal;

        primary = CommerceUIStyle.Button("Primary", c, "Masuk", .07f, .17f, .86f, .085f, true);
        primary.onClick.AddListener(Submit);

        switchButton = CommerceUIStyle.Button("Switch Mode", c, "", .07f, .09f, .86f, .065f);
        switchLabel = switchButton.GetComponentInChildren<TMP_Text>();
        switchLabel.fontSize = switchLabel.fontSizeMax = 19;
        switchLabel.color = CommerceUIStyle.Gold;
        switchButton.GetComponent<Image>().color = Color.clear;
        switchButton.onClick.AddListener(() => ShowForm(mode == Mode.Login ? Mode.Register : Mode.Login, null, false));

        serverLabel = CommerceUIStyle.Label("Server", c, "Server: " + OnlineConfig.BaseUrl, 15, .07f, .02f, .86f, .05f);
        serverLabel.color = GameplayHUDStyle.Muted;
        serverLabel.alignment = TextAlignmentOptions.Center;

#if UNITY_EDITOR
        // Lets developers test the menu without the server; builds never get this button.
        offlineButton = CommerceUIStyle.Button("Offline Editor", root, "Main offline (khusus Editor)", .02f, .02f, .2f, .06f);
        offlineButton.onClick.AddListener(PlayOfflineInEditor);
#endif

        var badgePanel = CommerceUIStyle.Panel("Account Badge", root, .70f, .925f, .285f, .06f, CommerceUIStyle.Ink);
        badge = badgePanel.gameObject;
        badgeText = CommerceUIStyle.Label("Account", badge.transform, "", 19, .04f, .1f, .64f, .8f);
        badgeText.richText = true;
        var signOut = CommerceUIStyle.Button("Sign Out", badge.transform, "Keluar", .70f, .14f, .27f, .72f);
        signOut.onClick.AddListener(SignOut);
        badge.SetActive(false);

        ShowStatus(null, false);
    }

    /// <summary>Places a field on the card; rows are laid out per mode so login has no empty gaps.</summary>
    static void PlaceRow(TMP_InputField field, float y)
    {
        var rect = (RectTransform)field.transform;
        rect.anchorMin = new Vector2(.07f, y);
        rect.anchorMax = new Vector2(.93f, y + .08f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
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
