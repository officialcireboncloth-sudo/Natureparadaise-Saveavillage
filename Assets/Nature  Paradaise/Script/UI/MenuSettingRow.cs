using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One line of the main-menu Settings screen (built by Nature Paradise > UI > Main Menu > Bake Settings): a switch, a
/// "value >" choice, a slider or a key cap. Display settings (quality, screen mode, resolution, FPS, VSync) work now;
/// the rest are remembered in PlayerPrefs ("NatureParadise.Setting.&lt;key&gt;") for the game to use later. The volume
/// sliders ("audio.*") belong to <see cref="MainMenuController"/>, which already saves them.
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuSettingRow : MonoBehaviour
{
    public enum Kind { Toggle, Choice, Slider, Key }

    public const string Prefix = "NatureParadise.Setting.";
    static readonly string[] ModeNames = { "Layar Penuh", "Tanpa Bingkai", "Jendela" };
    static readonly FullScreenMode[] Modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
    static readonly string[] FpsNames = { "30 FPS", "60 FPS", "120 FPS", "Tanpa Batas" };
    static readonly int[] FpsValues = { 30, 60, 120, -1 };

    [SerializeField] string key;
    [SerializeField] Kind kind;
    [SerializeField] string[] options;
    [SerializeField] float defaultValue;
    [SerializeField] Button button;
    [SerializeField] RectTransform knob;
    [SerializeField] Graphic track;
    [SerializeField] TMP_Text value;
    [SerializeField] Slider slider;
    [SerializeField] Color onColor = new(.80f, .87f, .64f, 1f);
    [SerializeField] Color offColor = new(.36f, .46f, .60f, .85f);

    bool on, begun;
    int choice;
    float knobTravel;
    readonly List<Vector2Int> resolutions = new();

    public string Key => key;

    /// <summary>Editor bake only.</summary>
    public void Configure(string settingKey, Kind settingKind, string[] choices, float fallback, Button target,
        RectTransform switchKnob, Graphic switchTrack, TMP_Text label, Slider bar)
    {
        key = settingKey; kind = settingKind; options = choices; defaultValue = fallback;
        button = target; knob = switchKnob; track = switchTrack; value = label; slider = bar;
    }

    public void Begin()
    {
        if (begun) return;
        begun = true;
        if (knob != null && knob.parent is RectTransform holder) knobTravel = Mathf.Max(0f, (holder.rect.width - knob.rect.width) * .5f - 3f);
        Load();
        if (button != null) button.onClick.AddListener(Next);
        if (slider != null && !IsAudio)
            slider.onValueChanged.AddListener(v =>
            {
                if (key == Nature) GameAudio.SetAmbient(v); else PlayerPrefs.SetFloat(Prefix + key, v);
                ShowSlider();
            });
        Show(true);
    }

    const string Nature = "sound.ambience";
    bool IsAudio => key.StartsWith("audio.");

    /// <summary>Reads the current value again (the screen opens, or the defaults were restored).</summary>
    public void Load()
    {
        switch (key)
        {
            case "display.quality":
                options = QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Default" };
                choice = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, options.Length - 1);
                break;
            case "display.mode":
                options = ModeNames;
                choice = System.Array.IndexOf(Modes, Screen.fullScreenMode);
                if (choice < 0) choice = 1;
                break;
            case "display.resolution":
                LoadResolutions();
                break;
            case "display.fps":
                options = FpsNames;
                choice = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, (int)defaultValue), 0, FpsNames.Length - 1);
                break;
            case "display.vsync":
                on = QualitySettings.vSyncCount > 0;
                break;
            default:
                if (kind == Kind.Toggle) on = PlayerPrefs.GetInt(Prefix + key, defaultValue > .5f ? 1 : 0) == 1;
                else if (kind == Kind.Choice) choice = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, (int)defaultValue), 0, Mathf.Max(0, Length - 1));
                else if (kind == Kind.Slider && slider != null && !IsAudio) slider.SetValueWithoutNotify(key == Nature ? GameAudio.AmbientVolume : PlayerPrefs.GetFloat(Prefix + key, defaultValue));
                break;
        }
        Show(true);
    }

    int Length => options != null ? options.Length : 0;

    void LoadResolutions()
    {
        resolutions.Clear();
        foreach (Resolution r in Screen.resolutions)
        {
            var size = new Vector2Int(r.width, r.height);
            if (!resolutions.Contains(size)) resolutions.Add(size);
        }
        var current = new Vector2Int(Screen.width, Screen.height);
        if (!resolutions.Contains(current)) resolutions.Add(current);
        resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        options = new string[resolutions.Count];
        for (int i = 0; i < resolutions.Count; i++) options[i] = $"{resolutions[i].x} \u00d7 {resolutions[i].y}";
        choice = resolutions.IndexOf(current);
    }

    void Next()
    {
        if (kind == Kind.Toggle) on = !on;
        else if (kind == Kind.Choice && Length > 0) choice = (choice + 1) % Length;
        else return;
        Store();
        Show(false);
    }

    /// <summary>Back to the value the game starts with.</summary>
    public void Restore()
    {
        if (kind == Kind.Slider && slider != null) { slider.value = defaultValue; return; }
        if (kind == Kind.Toggle) on = defaultValue > .5f;
        else if (kind == Kind.Choice)
        {
            if (key == "display.quality" || key == "display.resolution") return;
            choice = (int)defaultValue;
        }
        else return;
        Store();
        Show(false);
    }

    // Saves the value and puts it to work where the game already supports it.
    void Store()
    {
        switch (key)
        {
            case "display.quality":
                QualitySettings.SetQualityLevel(choice, true);
                PlayerPrefs.SetInt("NatureParadise.GraphicsQuality", choice);
                break;
            case "display.mode":
                Screen.fullScreenMode = Modes[choice];
                break;
            case "display.resolution":
                if (choice >= 0 && choice < resolutions.Count) Screen.SetResolution(resolutions[choice].x, resolutions[choice].y, Screen.fullScreenMode);
                break;
            case "display.fps":
                PlayerPrefs.SetInt(Prefix + key, choice);
                ApplySaved();
                break;
            case "display.vsync":
                PlayerPrefs.SetInt(Prefix + key, on ? 1 : 0);
                ApplySaved();
                break;
            default:
                if (kind == Kind.Toggle) PlayerPrefs.SetInt(Prefix + key, on ? 1 : 0);
                else PlayerPrefs.SetInt(Prefix + key, choice);
                break;
        }
    }

    /// <summary>Frame rate and VSync are not kept by Unity between runs; the menu applies them on start.</summary>
    public static void ApplySaved()
    {
        if (PlayerPrefs.HasKey(Prefix + "display.vsync")) QualitySettings.vSyncCount = PlayerPrefs.GetInt(Prefix + "display.vsync") == 1 ? 1 : 0;
        if (PlayerPrefs.HasKey(Prefix + "display.fps"))
            Application.targetFrameRate = FpsValues[Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "display.fps"), 0, FpsValues.Length - 1)];
    }

    void Show(bool instant)
    {
        if (kind == Kind.Choice && value != null) value.text = Length > 0 && choice >= 0 && choice < Length ? options[choice] : "-";
        if (kind == Kind.Slider) ShowSlider();
        if (kind == Kind.Toggle && instant) Animate(1f);
    }

    void ShowSlider()
    {
        if (value != null && slider != null && !IsAudio) value.text = $"{Mathf.RoundToInt(slider.normalizedValue * 100f)}%";
    }

    void Update()
    {
        if (kind == Kind.Toggle) Animate(Mathf.Clamp01(Time.unscaledDeltaTime * 14f));
    }

    void Animate(float step)
    {
        if (knob != null)
        {
            Vector2 p = knob.anchoredPosition;
            p.x = Mathf.Lerp(p.x, on ? knobTravel : -knobTravel, step);
            knob.anchoredPosition = p;
        }
        if (track != null) track.color = Color.Lerp(track.color, on ? onColor : offColor, step);
    }
}
