using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum MainMenuTitleMode { Text, Image }

/// <summary>Main menu scene mandiri. Seluruh visual dan audio dapat diganti lewat prefab.</summary>
public sealed class MainMenuController : MonoBehaviour
{
    [HideInInspector] public int layoutVersion;
    [Header("Reference Menu")]
    [SerializeField] GameObject creditsPanel;
    [SerializeField] Button creditsButton;
    [SerializeField] Button creditsBackButton;
    [SerializeField] RectTransform footer;
    [SerializeField] RectTransform tagline;
    [SerializeField] GameObject cornerQuote;
    [SerializeField] Button languageButton;
    [SerializeField] Button graphicsButton;
    [SerializeField] TMP_Text languageValue;
    [SerializeField] TMP_Text graphicsValue;
    [SerializeField] TMP_Text versionValue;
    [Header("Scene")]
    [SerializeField] string gameplayScene = "Map";

    [Header("Editable Background")]
    [SerializeField] Image background;
    [SerializeField] Sprite backgroundSprite;
    [SerializeField] Color backgroundTint = new(0.06f, 0.12f, 0.14f, 1f);

    [Header("Editable Title")]
    [SerializeField] MainMenuTitleMode titleMode = MainMenuTitleMode.Text;
    [SerializeField] TMP_Text titleText;
    [SerializeField] string gameTitle = "NATURE PARADISE";
    [SerializeField] Image titleImage;
    [SerializeField] Sprite titleSprite;

    [Header("Responsive Layout")]
    [SerializeField] bool responsiveLayout = true;
    [SerializeField, Min(0.5f)] float mobileAspectBreakpoint = 1.2f;

    [Header("Panels")]
    [SerializeField] GameObject mainPanel;
    [SerializeField] GameObject playPanel;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] GameObject overwritePanel;
    [SerializeField] Button startButton;
    [SerializeField] Button loadButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button fishCollectionButton;
    // "Muat Game": pick a save slot. The "Lanjutkan" button (loadButton) loads the newest save straight away.
    [SerializeField] Button loadGameButton;
    [SerializeField] Button exitButton;
    [SerializeField] Button newGameButton;
    [SerializeField] Button playLoadButton;
    [SerializeField] Button playBackButton;
    [SerializeField] Button settingsBackButton;
    [SerializeField] Button overwriteConfirmButton;
    [SerializeField] Button overwriteCancelButton;

    [Header("Audio Settings")]
    [SerializeField] Slider masterSlider;
    [SerializeField] Slider ambientSlider;
    [SerializeField] Slider mainSlider;
    [SerializeField] TMP_Text masterValue;
    [SerializeField] TMP_Text ambientValue;
    [SerializeField] TMP_Text mainValue;

    [Header("Main Menu Audio Slots")]
    [SerializeField] AudioSource backgroundAudioSource;
    [SerializeField] AudioClip backgroundMusic;
    [SerializeField, Range(0f, 1f)] float backgroundMusicVolume = 0.75f;
    [SerializeField] AudioSource uiAudioSource;
    [SerializeField] AudioClip buttonHoverSound;
    [SerializeField] AudioClip buttonClickSound;
    [SerializeField, Range(0f, 1f)] float uiSoundVolume = 0.85f;

    bool loading;
    Vector2Int lastLayoutScreen;
    MainMenuNatureLook look;

    void Awake()
    {
        ApplyEditableVisuals();
        // Baked into the prefab by Nature Paradise > UI > Main Menu > Bake Nature Look.
        if (TryGetComponent(out look)) look.Begin();
        if (settingsPanel != null && settingsPanel.TryGetComponent(out MainMenuSettings settings)) settings.Begin();
        ApplyResponsiveLayout();
        BindButtons();
        BindSliders();
        RefreshFooter();
        ShowMain();
        StartBackgroundMusic();
        // Online-only: the login gate covers the menu and refreshes it (Load button) once saves are downloaded.
        LoginScreen.Open(ShowMain);
    }

    void OnEnable() => GameAudio.VolumesChanged += RefreshAudio;
    void OnDisable() => GameAudio.VolumesChanged -= RefreshAudio;

    void Update()
    {
        if (loading) return;
        if (responsiveLayout && (lastLayoutScreen.x != Screen.width || lastLayoutScreen.y != Screen.height))
            ApplyResponsiveLayout();
        if (!SaveSlotMenu.IsOpen && !FishCollectionBook.IsOpen && !GameplayInput.ConsumedThisFrame && Input.GetKeyDown(KeyCode.Escape)) Back();
    }

    void ApplyResponsiveLayout()
    {
        lastLayoutScreen = new Vector2Int(Screen.width, Screen.height);
        if (!responsiveLayout || Screen.height <= 0) return;
        if (look != null) return; // the baked layout is anchored to the safe-area corners

        bool mobile = (float)Screen.width / Screen.height < mobileAspectBreakpoint;
        if (cornerQuote != null) cornerQuote.SetActive(!mobile);
        ApplyTitleLayout(titleText != null ? titleText.rectTransform : null, mobile);
        ApplyTitleLayout(titleImage != null ? titleImage.rectTransform : null, mobile);
        ApplyPanelLayout(mainPanel, mobile);
        ApplyPanelLayout(playPanel, mobile);
        ApplyPanelLayout(settingsPanel, mobile);
        ApplyPanelLayout(overwritePanel, mobile);
        ApplyPanelLayout(creditsPanel, mobile);
        Place(tagline, mobile ? new Vector2(.05f, .715f) : new Vector2(.30f, .615f), mobile ? new Vector2(.95f, .755f) : new Vector2(.70f, .655f));
        Place(footer, mobile ? new Vector2(.05f, .025f) : new Vector2(.34f, .06f), mobile ? new Vector2(.95f, .11f) : new Vector2(.66f, .145f));
        if (titleText != null)
            titleText.alignment = TextAlignmentOptions.Center;
    }

    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        if (rect == null) return;
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void ApplyTitleLayout(RectTransform rect, bool mobile)
    {
        if (rect == null) return;
        rect.anchorMin = mobile ? new Vector2(0.08f, 0.77f) : new Vector2(0.35f, 0.66f);
        rect.anchorMax = mobile ? new Vector2(0.92f, 0.95f) : new Vector2(0.65f, 0.92f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void ApplyPanelLayout(GameObject panel, bool mobile)
    {
        if (panel == null || panel.transform is not RectTransform rect) return;
        rect.anchorMin = mobile ? new Vector2(0.07f, 0.18f) : new Vector2(0.355f, 0.215f);
        rect.anchorMax = mobile ? new Vector2(0.93f, 0.69f) : new Vector2(0.645f, 0.60f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void ApplyEditableVisuals()
    {
        if (background != null)
        {
            background.sprite = backgroundSprite;
            background.color = backgroundSprite != null ? Color.white : backgroundTint;
            background.preserveAspect = false;
            AspectRatioFitter fitter = background.GetComponent<AspectRatioFitter>();
            if (fitter != null)
            {
                fitter.enabled = backgroundSprite != null;
                if (backgroundSprite != null) fitter.aspectRatio = backgroundSprite.rect.width / backgroundSprite.rect.height;
            }
        }
        bool textTitle = titleMode == MainMenuTitleMode.Text;
        if (titleText != null)
        {
            titleText.gameObject.SetActive(textTitle);
            titleText.text = gameTitle;
        }
        if (titleImage != null)
        {
            titleImage.gameObject.SetActive(!textTitle);
            titleImage.sprite = titleSprite;
            titleImage.preserveAspect = true;
            titleImage.color = titleSprite != null ? Color.white : Color.clear;
        }
    }

    void BindButtons()
    {
        foreach (Button button in GetComponentsInChildren<Button>(true))
            button.onClick.AddListener(PlayClickSound);
        startButton?.onClick.AddListener(RequestNewGame);
        loadButton?.onClick.AddListener(ContinueGame);
        loadGameButton?.onClick.AddListener(LoadGame);
        creditsButton?.onClick.AddListener(() => Show(creditsPanel, creditsBackButton));
        creditsBackButton?.onClick.AddListener(ShowMain);
        languageButton?.onClick.AddListener(() => Show(settingsPanel, settingsBackButton));
        graphicsButton?.onClick.AddListener(CycleGraphics);
        settingsButton?.onClick.AddListener(ShowSettings);
        fishCollectionButton?.onClick.AddListener(() => FishCollectionBook.ShowSaved(this));
        exitButton?.onClick.AddListener(ExitDesktop);
        newGameButton?.onClick.AddListener(RequestNewGame);
        if (playLoadButton != loadButton) playLoadButton?.onClick.AddListener(LoadGame);
        playBackButton?.onClick.AddListener(ShowMain);
        settingsBackButton?.onClick.AddListener(ShowMain);
        overwriteConfirmButton?.onClick.AddListener(ConfirmNewGame);
        overwriteCancelButton?.onClick.AddListener(ShowMain);
    }

    void BindSliders()
    {
        ConfigureSlider(masterSlider, GameAudio.MasterVolume, GameAudio.SetMaster);
        ConfigureSlider(ambientSlider, GameAudio.MusicVolume, GameAudio.SetMusic);
        ConfigureSlider(mainSlider, GameAudio.MainVolume, GameAudio.SetMain);
        RefreshVolumeLabels();
    }

    static void ConfigureSlider(Slider slider, float value, UnityEngine.Events.UnityAction<float> action)
    {
        if (slider == null) return;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(action);
    }

    public void ShowMain() => Show(mainPanel, startButton);
    public void ShowPlay() => Show(playPanel, newGameButton);
    // The Settings screen selects its own first tab.
    public void ShowSettings() => Show(settingsPanel, null);

    void CycleGraphics()
    {
        int count = QualitySettings.names.Length;
        if (count == 0) return;
        int level = (QualitySettings.GetQualityLevel() + 1) % count;
        QualitySettings.SetQualityLevel(level, true);
        PlayerPrefs.SetInt("NatureParadise.GraphicsQuality", level);
        PlayerPrefs.Save();
        RefreshFooter();
    }

    void RefreshFooter()
    {
        if (PlayerPrefs.HasKey("NatureParadise.GraphicsQuality") && QualitySettings.names.Length > 0)
            QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt("NatureParadise.GraphicsQuality"), 0, QualitySettings.names.Length - 1), true);
        if (languageValue != null) languageValue.text = "Indonesia";
        if (graphicsValue != null) graphicsValue.text = QualitySettings.names.Length > 0 ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "Default";
        if (versionValue != null) versionValue.text = Application.version;
    }

    void Show(GameObject panel, Selectable selection)
    {
        if (mainPanel != null) mainPanel.SetActive(panel == mainPanel);
        if (playPanel != null) playPanel.SetActive(panel == playPanel);
        if (settingsPanel != null) settingsPanel.SetActive(panel == settingsPanel);
        if (overwritePanel != null) overwritePanel.SetActive(panel == overwritePanel);
        if (creditsPanel != null) creditsPanel.SetActive(panel == creditsPanel);
        if (loadButton != null) loadButton.interactable = SaveManager.SaveExists();
        if (playLoadButton != null) playLoadButton.interactable = SaveManager.SaveExists();
        if (loadGameButton != null) loadGameButton.interactable = SaveManager.SaveExists();
        if (selection != null || panel != settingsPanel) EventSystem.current?.SetSelectedGameObject(selection != null ? selection.gameObject : null);
        if (look != null) look.Refresh();
    }

    void Back()
    {
        if (mainPanel != null && mainPanel.activeSelf) return;
        ShowMain();
    }

    void RequestNewGame()
    {
        if (loading) return;
        SaveSlotMenu.Show(SaveSlotMenuMode.NewGame, slot =>
        {
            if (this == null || loading) return;
            // First the character. Until it is finished the old save stays as it is.
            CharacterCreator.Show(look =>
            {
                if (this == null || loading) return;
                if (SaveStorage.IsCloud) { StartCoroutine(ResetOnlineFarmThenLaunch(slot, look)); return; }
                SaveManager.DeleteSaveFile(slot);
                SaveSlots.Select(slot);
                PlayerLook.Set(look);
                StartCoroutine(Launch(false));
            });
        });
    }

    /// <summary>Online new game: the server wipes the farm and resets the wallet before the world loads.</summary>
    IEnumerator ResetOnlineFarmThenLaunch(int slot, CharacterLook look)
    {
        loading = true;
        LoadingScreen.Show(this);
        var reset = CloudSaveStore.Active.ResetFarm();
        while (!reset.IsCompleted) yield return null;
        LoadingScreen.Hide(this);
        loading = false;
        if (reset.IsFaulted || !reset.Result.Ok)
        {
            ShowNotice(reset.IsFaulted ? "Gagal membuat game baru." : reset.Result.Message);
            yield break;
        }
        SaveManager.DeleteSaveFile(slot);
        SaveSlots.Select(slot);
        PlayerLook.Set(look);
        StartCoroutine(Launch(false));
    }

    TMP_Text notice;

    /// <summary>Short message over the menu (e.g. new-game cooldown); hides itself after a few seconds.</summary>
    void ShowNotice(string message)
    {
        if (notice == null)
        {
            Canvas canvas = GetComponentInChildren<Canvas>();
            if (canvas == null) { Debug.LogWarning(message); return; }
            var rect = GameplayHUDStyle.Rect("Menu Notice", canvas.transform, new Vector2(.25f, .03f), new Vector2(.75f, .11f));
            GameplayHUDStyle.Surface(rect, GameplayHUDStyle.Modal, 10);
            notice = GameplayHUDStyle.Text("Label", rect, "", 22, new Vector2(.04f, .05f), new Vector2(.96f, .95f));
            notice.alignment = TextAlignmentOptions.Center;
            notice.textWrappingMode = TextWrappingModes.Normal;
        }
        notice.text = message;
        notice.transform.parent.gameObject.SetActive(true);
        CancelInvoke(nameof(HideNotice));
        Invoke(nameof(HideNotice), 5f);
    }

    void HideNotice() { if (notice != null) notice.transform.parent.gameObject.SetActive(false); }

    void ConfirmNewGame()
    {
        RequestNewGame();
    }

    /// <summary>"Lanjutkan": the most recently saved slot that can be loaded; the slot list when there is none.</summary>
    void ContinueGame()
    {
        if (loading) return;
        int newest = -1;
        System.DateTime newestAt = System.DateTime.MinValue;
        for (int slot = 1; slot <= SaveSlots.AutoSaveSlot; slot++)
        {
            SaveSlotInfo info;
            try { info = SaveSlots.ReadInfo(slot); }
            catch (System.Exception) { continue; }
            if (info != null && info.canLoad && info.savedAt > newestAt) { newest = slot; newestAt = info.savedAt; }
        }
        if (newest < 0) { LoadGame(); return; }
        StartCoroutine(Launch(true, newest));
    }

    void LoadGame()
    {
        if (loading) return;
        SaveSlotMenu.Show(SaveSlotMenuMode.Load, slot =>
        {
            if (this != null && !loading) StartCoroutine(Launch(true, slot));
        });
    }

    IEnumerator Launch(bool loadSave, int slot = 0)
    {
        if (loading) yield break;
#if !UNITY_EDITOR
        if (!LoginScreen.IsReady) yield break;
#endif
        loading = true;
        LoadingScreen.Show(this);
        try
        {
        Canvas canvas = GetComponentInChildren<Canvas>();
        if (canvas != null) canvas.enabled = false;
        DontDestroyOnLoad(gameObject);
        yield return new WaitForSecondsRealtime(buttonClickSound != null ? Mathf.Min(0.18f, buttonClickSound.length) : 0.05f);
        AsyncOperation operation = SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
        if (operation == null)
        {
            loading = false;
            if (canvas != null) canvas.enabled = true;
            yield break;
        }
        while (!operation.isDone) { LoadingScreen.Report(operation.progress * .65f); yield return null; }
        LoadingScreen.Report(.7f);
        yield return null;
        yield return null;
        if (loadSave)
        {
            LoadingScreen.Report(.8f);
            SaveManager manager = SaveManager.Instance != null ? SaveManager.Instance : FindFirstObjectByType<SaveManager>();
            manager?.LoadFromSlot(slot > 0 ? slot : SaveSlots.ActiveSlot);
            while (manager != null && manager.IsLoading) yield return null;
        }
        yield return null;
        }
        finally
        {
            LoadingScreen.Hide(this);
            loading = false;
        }
        Destroy(gameObject);
    }

    void OnDestroy() => LoadingScreen.Hide(this);

    void ExitDesktop()
    {
        StartCoroutine(ExitAfterClick());
    }

    IEnumerator ExitAfterClick()
    {
        yield return new WaitForSecondsRealtime(buttonClickSound != null ? Mathf.Min(0.18f, buttonClickSound.length) : 0.05f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void StartBackgroundMusic()
    {
        if (backgroundAudioSource == null || backgroundMusic == null) return;
        backgroundAudioSource.clip = backgroundMusic;
        backgroundAudioSource.loop = true;
        backgroundAudioSource.playOnAwake = false;
        RefreshAudio();
        backgroundAudioSource.Play();
    }

    void RefreshAudio()
    {
        if (backgroundAudioSource != null)
            backgroundAudioSource.volume = backgroundMusicVolume * GameAudio.MusicVolume;
        RefreshVolumeLabels();
    }

    void RefreshVolumeLabels()
    {
        if (masterValue != null) masterValue.text = $"{Mathf.RoundToInt(GameAudio.MasterVolume * 100f)}%";
        if (ambientValue != null) ambientValue.text = $"{Mathf.RoundToInt(GameAudio.MusicVolume * 100f)}%";
        if (mainValue != null) mainValue.text = $"{Mathf.RoundToInt(GameAudio.MainVolume * 100f)}%";
    }

    /// <summary>Whether this menu brings its own click; otherwise WorldAudio plays it.</summary>
    internal bool HasOwnClick => buttonClickSound != null;

    public void PlayHoverSound() => GameAudio.PlayOneShot(uiAudioSource, buttonHoverSound, GameAudioBus.Main, uiSoundVolume);
    public void PlayClickSound() => GameAudio.PlayOneShot(uiAudioSource, buttonClickSound, GameAudioBus.Main, uiSoundVolume);
}
