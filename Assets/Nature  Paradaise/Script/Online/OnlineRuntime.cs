using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Persistent helper for the online session: shows the upload status, returns to the main menu when
/// the server ends the session, and holds the quit until pending saves reach the server.
/// </summary>
public sealed class OnlineRuntime : MonoBehaviour
{
    const string MainMenuScene = "MainMenu";
    const float QuitFlushSeconds = 8f;
    /// <summary>Market sales and web purchases change the wallet on the server; poll for them.</summary>
    const float WalletPollSeconds = 30f;
    float nextWalletPoll;

    static OnlineRuntime instance;
    GameObject banner;
    TMP_Text bannerText;
    bool quitApproved;

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("Online Runtime");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OnlineRuntime>();
    }

    void Awake()
    {
        BuildBanner();
        OnlineSession.SessionEnded += HandleSessionEnded;
        CloudSaveStore.StateChanged += HandleUploadState;
        Application.wantsToQuit += HoldQuitForUploads;
    }

    void OnDestroy()
    {
        OnlineSession.SessionEnded -= HandleSessionEnded;
        CloudSaveStore.StateChanged -= HandleUploadState;
        Application.wantsToQuit -= HoldQuitForUploads;
        if (instance == this) instance = null;
    }

    async void Update()
    {
        // Admin changes in the panel (prices, names, icons, shop rules) reach a running game within a minute.
        if (OnlineSession.IsSignedIn) _ = OnlineCatalog.RefreshIfChanged();
        if (Time.realtimeSinceStartup < nextWalletPoll || !OnlineWallet.Active) return;
        nextWalletPoll = Time.realtimeSinceStartup + WalletPollSeconds;
        if (!OnlineWallet.HasPending) await OnlineWallet.Refresh();
    }

    void HandleSessionEnded(string message)
    {
        HandleUploadState(CloudSaveStore.UploadState.Idle);
        if (SceneManager.GetActiveScene().name != MainMenuScene)
            SceneManager.LoadSceneAsync(MainMenuScene, LoadSceneMode.Single);
        // In the main menu the login screen listens to SessionEnded itself.
    }

    void HandleUploadState(CloudSaveStore.UploadState state)
    {
        if (banner == null) return;
        banner.SetActive(state != CloudSaveStore.UploadState.Idle);
        bannerText.text = state == CloudSaveStore.UploadState.Retrying
            ? "Koneksi terputus — mencoba menyimpan lagi…"
            : "Menyimpan ke server…";
        bannerText.color = state == CloudSaveStore.UploadState.Retrying ? new Color(1f, .78f, .45f) : GameplayHUDStyle.TextColor;
    }

    bool HoldQuitForUploads()
    {
        if (quitApproved) return true;
        var store = CloudSaveStore.Active;
        if ((store == null || !store.HasPendingUploads) && !OnlineWallet.HasPending) return true;
        StartCoroutine(QuitAfterFlush(store));
        return false;
    }

    IEnumerator QuitAfterFlush(CloudSaveStore store)
    {
        HandleUploadState(CloudSaveStore.UploadState.Uploading);
        float deadline = Time.realtimeSinceStartup + QuitFlushSeconds;
        while ((store != null && store.HasPendingUploads || OnlineWallet.HasPending) && Time.realtimeSinceStartup < deadline) yield return null;
        if (store != null && store.HasPendingUploads || OnlineWallet.HasPending) Debug.LogWarning("[ONLINE] Keluar sebelum semua save terkirim ke server.");
        quitApproved = true;
        Application.Quit();
    }

    void BuildBanner()
    {
        var canvasObject = new GameObject("Online Status Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var rect = GameplayHUDStyle.Rect("Upload Banner", canvasObject.transform, new Vector2(.36f, .945f), new Vector2(.64f, .99f));
        GameplayHUDStyle.Surface(rect, GameplayHUDStyle.Modal, 10);
        bannerText = GameplayHUDStyle.Text("Label", rect, "", 20, new Vector2(.04f, .05f), new Vector2(.96f, .95f));
        bannerText.alignment = TextAlignmentOptions.Center;
        banner = rect.gameObject;
        banner.SetActive(false);
    }
}
