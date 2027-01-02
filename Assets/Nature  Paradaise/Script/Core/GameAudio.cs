using System;
using UnityEngine;

public enum GameAudioBus { Main, Ambient }

/// <summary>
/// Volume global modular. Master memengaruhi AudioListener; Ambient berisi ambience/music,
/// sedangkan Main berisi UI, langkah kaki, tool, hit, bell, dan efek gameplay.
/// </summary>
public static class GameAudio
{
    const string MasterKey = "audio.master";
    const string AmbientKey = "audio.ambient";
    const string MainKey = "audio.main";
    const string MusicKey = "audio.songs";
    const string StepKey = "audio.steps";
    const string AwayKey = "NatureParadise.Setting.sound.muteUnfocused";
    static bool away;

    public static event Action VolumesChanged;

    public static float MasterVolume => PlayerPrefs.GetFloat(MasterKey, 1f);
    public static float AmbientVolume => PlayerPrefs.GetFloat(AmbientKey, 0.8f);
    public static float MainVolume => PlayerPrefs.GetFloat(MainKey, 0.9f);
    /// <summary>Songs only. Until it is set by itself it follows the sounds of nature, with which it shared one slider before.</summary>
    public static float MusicVolume => PlayerPrefs.GetFloat(MusicKey, AmbientVolume);
    /// <summary>The player's own steps, on top of the effects volume.</summary>
    public static float StepVolume => PlayerPrefs.GetFloat(StepKey, 1f);
    /// <summary>Silent while another window is in front.</summary>
    public static bool QuietAway
    {
        get => PlayerPrefs.GetInt(AwayKey, 1) == 1;
        set { PlayerPrefs.SetInt(AwayKey, value ? 1 : 0); ApplyAndSave(); }
    }
    public static float Volume(GameAudioBus bus) => bus == GameAudioBus.Ambient ? AmbientVolume : MainVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        away = false;
#if !UNITY_EDITOR
        Application.focusChanged += focused => { away = !focused; ApplyMaster(); };
#endif
        ApplyMaster();
    }

    public static void SetMaster(float value)
    {
        PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value));
        ApplyAndSave();
    }

    public static void SetAmbient(float value)
    {
        PlayerPrefs.SetFloat(AmbientKey, Mathf.Clamp01(value));
        ApplyAndSave();
    }

    public static void SetMusic(float value)
    {
        PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
        ApplyAndSave();
    }

    public static void SetSteps(float value)
    {
        PlayerPrefs.SetFloat(StepKey, Mathf.Clamp01(value));
        ApplyAndSave();
    }

    public static void SetMain(float value)
    {
        PlayerPrefs.SetFloat(MainKey, Mathf.Clamp01(value));
        ApplyAndSave();
    }

    static void ApplyAndSave()
    {
        ApplyMaster();
        PlayerPrefs.Save();
        VolumesChanged?.Invoke();
    }

    static void ApplyMaster() => AudioListener.volume = away && QuietAway ? 0f : MasterVolume;

    public static void PlayOneShot(AudioSource source, AudioClip clip, GameAudioBus bus, float baseVolume = 1f)
    {
        if (source != null && clip != null)
            source.PlayOneShot(clip, Mathf.Clamp01(baseVolume) * Volume(bus));
    }

    public static AudioSource PlayClipAtPoint(AudioClip clip, Vector3 position, GameAudioBus bus, float baseVolume = 1f)
    {
        if (clip == null) return null;
        GameObject temporary = new($"Audio_{bus}_{clip.name}");
        temporary.transform.position = position;
        AudioSource source = temporary.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.volume = Mathf.Clamp01(baseVolume) * Volume(bus);
        source.Play();
        UnityEngine.Object.Destroy(temporary, clip.length + 0.2f);
        return source;
    }
}
