using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The music: one track for the main menu, one per season for day (06-18) and night, and one each for the wild island
/// and being hunted. The haunted swamp has none on purpose: only wind, twigs and animals are heard there. Tracks are found by name in Resources/Audio/Musik ("music_spring_day"); one that is not
/// there yet leaves the season's track playing, or silence. Changes fade over, and a track fades into its own start,
/// so the files need no exact loop. Follows the Ambient slider. Needs nothing in the scenes.
/// </summary>
public sealed class GameMusic : MonoBehaviour
{
    const float Level = .26f, Fade = 3f, Overlap = 1.5f, DangerStays = 9f;

    static GameMusic instance;
    readonly AudioSource[] sources = new AudioSource[2];
    readonly float[] gain = new float[2];
    // Null for a track that is not there. The sound itself is only loaded while it plays.
    readonly Dictionary<string, AudioClip> tracks = new();
    MainMenuController menu;
    Transform player;
    AudioClip clip;
    string wanted = "", playing = "";
    int now;
    bool leaving, haunted;
    float nextLook, dangerUntil;

    /// <summary>What plays right now, for tests.</summary>
    public static string Report
    {
        get
        {
            if (instance == null) return "-";
            AudioSource s = instance.sources[instance.now];
            return $"mau '{instance.wanted}' putar '{instance.playing}' {(s.isPlaying ? $"detik {s.time:0.0} volume {s.volume:0.00}" : "diam")}";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Game Music");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameMusic>();
        for (int i = 0; i < 2; i++)
        {
            AudioSource s = instance.sources[i] = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.priority = 0; s.ignoreListenerPause = true; s.volume = 0f;
        }
    }

    void Update()
    {
        if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + .5f; wanted = Choose(); }
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (wanted != playing) leaving = true;
        else if (leaving) leaving = false; // came back before it was gone
        if (leaving && gain[0] <= 0f && gain[1] <= 0f) Change();

        AudioSource a = sources[now], b = sources[1 - now];
        if (clip != null && !leaving)
        {
            if (!a.isPlaying && clip.loadState == AudioDataLoadState.Loaded) { a.clip = clip; a.time = 0f; a.Play(); }
            // Into its own beginning before it ends.
            float overlap = Mathf.Min(Overlap, clip.length * .2f);
            if (a.isPlaying && !b.isPlaying && clip.length - a.time < overlap)
            {
                now = 1 - now;
                b.clip = clip; b.time = 0f; b.Play();
                gain[now] = 0f;
            }
        }
        for (int i = 0; i < 2; i++)
        {
            bool on = !leaving && i == now && sources[i].isPlaying;
            gain[i] = Mathf.MoveTowards(gain[i], on ? 1f : 0f, dt / (leaving ? Fade * .5f : sources[1 - i].isPlaying ? Overlap : Fade));
            sources[i].volume = Mathf.Sin(gain[i] * Mathf.PI * .5f) * Level * GameAudio.AmbientVolume;
            if (gain[i] <= 0f && !on && sources[i].isPlaying) sources[i].Stop();
        }
    }

    // The old one has faded away: let its sound go and fetch the next in the background.
    void Change()
    {
        if (clip != null)
        {
            foreach (AudioSource s in sources) { s.Stop(); s.clip = null; }
            clip.UnloadAudioData();
        }
        tracks.TryGetValue(wanted, out clip);
        playing = wanted;
        leaving = false;
        if (clip != null) clip.LoadAudioData();
    }

    string Choose()
    {
        if (menu == null) menu = FindFirstObjectByType<MainMenuController>();
        if (menu != null) return Have("music_main_menu");
        if (player == null) { var c = FindFirstObjectByType<PlayerController>(); player = c != null ? c.transform : null; }
        if (player == null) return playing; // between two scenes
        // Silence on the way in already, and until one is well out again.
        haunted = SpookyMood.Zone > (haunted ? .15f : .35f);
        if (haunted) { dangerUntil = 0f; return ""; }
        foreach (Quarry q in Quarry.All)
            if (q.Roused && !q.Dead && q.Root != null && (q.Root.position - player.position).sqrMagnitude < 30f * 30f && (q.Kind != WildKind.None)) { dangerUntil = Time.unscaledTime + DangerStays; break; }
        string track = "";
        if (Time.unscaledTime < dangerUntil) track = Have("music_danger");
        if (track.Length == 0 && WildRoads.OnIsland(player.position)) track = Have("music_wild_island");
        if (track.Length > 0) return track;
        float hour = TimeManager.Instance != null ? TimeManager.Instance.CurrentTimeHours : 10f;
        string season = SeasonVisualController.CurrentSeason switch { CropSeason.Summer => "summer", CropSeason.Autumn => "autumn", CropSeason.Winter => "winter", _ => "spring" };
        return Have($"music_{season}_{(hour >= 6f && hour < 18f ? "day" : "night")}");
    }

    string Have(string track)
    {
        if (!tracks.TryGetValue(track, out AudioClip found)) tracks[track] = found = Resources.Load<AudioClip>("Audio/Musik/" + track);
        return found != null ? track : "";
    }
}
