using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Everything one hears besides tools, steps and weather: birds or the night forest, streams, the sea and the mountain wind around the player, the calls of
/// animals nearby, and the clicks and chimes of the interface. Clips come from Resources/Audio by name; the volumes
/// follow the Ambient and Main sliders of <see cref="GameAudio"/>. Needs nothing in the scenes.
/// </summary>
public sealed class WorldAudio : MonoBehaviour
{
    const float Overlap = 1.8f, CallReach = 20f;

    /// <summary>A loop without a seam: two sources take turns, each fading in over the end of the other.</summary>
    sealed class Loop
    {
        public AudioClip clip;
        public float volume, target, speed = .5f;
        readonly AudioSource[] sources = new AudioSource[2];
        int now;

        public Loop(Transform parent, string name, AudioClip clip)
        {
            this.clip = clip;
            for (int i = 0; i < 2; i++) sources[i] = Source(parent, name + " " + (i + 1));
        }

        public void Tick(float dt)
        {
            volume = Mathf.MoveTowards(volume, target, speed * dt);
            if (volume <= .001f || clip == null)
            {
                foreach (AudioSource s in sources) if (s.isPlaying) s.Stop();
                return;
            }
            AudioSource a = sources[now], b = sources[1 - now];
            if (!a.isPlaying) { a.clip = clip; a.time = 0f; a.Play(); }
            float left = clip.length - a.time, overlap = Mathf.Min(Overlap, clip.length * .3f);
            float fadeIn = b.isPlaying ? Mathf.Clamp01(a.time / overlap) : 1f;
            a.volume = volume * fadeIn * GameAudio.AmbientVolume;
            if (b.isPlaying) b.volume = volume * Mathf.Clamp01((clip.length - b.time) / overlap) * GameAudio.AmbientVolume;
            if (left > overlap || b.isPlaying) return;
            now = 1 - now;
            sources[now].clip = clip; sources[now].time = 0f; sources[now].volume = 0f; sources[now].Play();
        }
    }

    static WorldAudio instance;
    readonly Dictionary<string, AudioClip> clips = new();
    readonly List<(string kind, Transform body)> callers = new();
    Transform player;
    MainMenuController menu;
    AudioSource[] voices;
    AudioSource ui;
    Loop birds, morning, night, stream, sea, mountain, swamp;
    Loop drizzle, rainfall, downpour, gale, blizzard;
    int voice;
    AudioClip twig;
    float nextSearch, nextSense, nextCall;
    bool mapOpen;
    GameObject pressed, hovered;
    Vector3 lastPointer;
    float nextHover;
    QuestService quests;
    VillageProgressionService village;
    float chimeFrom;
    static readonly List<RaycastResult> hits = new();

    /// <summary>What plays right now, for tests.</summary>
    public static string Report => instance == null ? "-" :
        $"burung {instance.birds.volume:0.00}, pagi {instance.morning.volume:0.00}, malam {instance.night.volume:0.00}, sungai {instance.stream.volume:0.00}, laut {instance.sea.volume:0.00}, gunung {instance.mountain.volume:0.00}, rawa {instance.swamp.volume:0.00}, gerimis {instance.drizzle.volume:0.00}, hujan {instance.rainfall.volume:0.00}, deras {instance.downpour.volume:0.00}, angin {instance.gale.volume:0.00}, salju {instance.blizzard.volume:0.00}, panggilan {instance.lastCall}";
    string lastCall = "-";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("World Audio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WorldAudio>();
    }

    static AudioSource Source(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f; // volume and side are worked out from the player, not from the far away camera
        return s;
    }

    AudioClip Clip(string path)
    {
        if (!clips.TryGetValue(path, out AudioClip clip)) clips[path] = clip = Resources.Load<AudioClip>("Audio/" + path);
        return clip;
    }

    void Awake()
    {
        ui = Source(transform, "UI");
        ui.ignoreListenerPause = true;
        voices = new AudioSource[4];
        for (int i = 0; i < voices.Length; i++) voices[i] = Source(transform, "Hewan " + (i + 1));
        birds = new Loop(transform, "Burung", Clip("Suasana/Burung"));
        morning = new Loop(transform, "Pagi", Clip("Suasana/Pagi Hutan"));
        night = new Loop(transform, "Malam", Clip("Suasana/Malam Hutan"));
        stream = new Loop(transform, "Sungai", Clip("Suasana/Sungai"));
        mountain = new Loop(transform, "Gunung", Clip("Suasana/Gunung"));
        AudioClip surf = Clip("Suasana/Ombak");
        sea = new Loop(transform, "Laut", surf != null ? surf : Waves());
        drizzle = new Loop(transform, "Gerimis", Clip("Suasana/Gerimis"));
        rainfall = new Loop(transform, "Hujan", Clip("Suasana/Hujan"));
        downpour = new Loop(transform, "Hujan Deras", Clip("Suasana/Hujan Deras"));
        gale = new Loop(transform, "Angin", Clip("Suasana/Angin"));
        blizzard = new Loop(transform, "Angin Salju", Clip("Suasana/Angin Salju"));
        swamp = new Loop(transform, "Rawa", Hollow());
        twig = Crack();
        nextCall = 6f;
        chimeFrom = Time.unscaledTime + 8f;
    }

    void OnDestroy()
    {
        if (quests != null) { quests.QuestChanged -= OnQuest; quests.QuestCompleted -= OnQuestDone; }
        if (village != null) village.LevelChanged -= OnLevel;
    }

    void Update()
    {
        if (Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1.5f;
            if (player == null) { var c = FindFirstObjectByType<PlayerController>(); player = c != null ? c.transform : null; }
            if (menu == null) menu = FindFirstObjectByType<MainMenuController>();
            Listen();
        }
        if (Time.unscaledTime >= nextSense) { nextSense = Time.unscaledTime + .6f; Sense(); }
        float dt = Time.unscaledDeltaTime;
        birds.Tick(dt); morning.Tick(dt); night.Tick(dt); stream.Tick(dt); sea.Tick(dt); mountain.Tick(dt); swamp.Tick(dt);
        drizzle.Tick(dt); rainfall.Tick(dt); downpour.Tick(dt); gale.Tick(dt); blizzard.Tick(dt);
        Clicks();
        if (Time.time >= nextCall) Call();
    }

    // ---- Around the player ----

    static float Hour => TimeManager.Instance != null ? TimeManager.Instance.CurrentTimeHours : 10f;
    static bool Night(float hour) => hour >= 19f || hour < 5f;

    void Sense()
    {
        bool outdoors = player != null && WeatherSystem.IsPlayerOutdoors();
        float hour = Hour, rain = WeatherImpactFlow.HasCurrent ? WeatherImpactFlow.Current.PrecipitationIntensity : 0f;
        bool dark = Night(hour);
        float dry = 1f - Mathf.Clamp01(rain * 1.6f);
        birds.target = outdoors && !dark ? .11f * dry * (hour < 10f ? 1f : .6f) : 0f;
        morning.target = outdoors && !dark ? .07f * dry : 0f;
        night.target = outdoors && dark ? .17f * Mathf.Lerp(.4f, 1f, dry) * (1f + SpookyMood.Darkness * .5f) : 0f;
        float river = 0f, ocean = 0f;
        if (outdoors)
        {
            Vector3 at = player.position;
            for (int i = 0; i < 25; i++)
            {
                float reach = i == 0 ? 0f : i <= 8 ? 4f : i <= 16 ? 9f : 16f;
                Vector3 p = at + Quaternion.Euler(0f, i * 45f + (i > 8 ? 22f : 0f), 0f) * Vector3.forward * reach;
                if (!FishingWaterSurface.TrySample(p, out _, out FishingWaterType type)) continue;
                float near = 1f - reach / 21f;
                if (type == FishingWaterType.Ocean) ocean = Mathf.Max(ocean, near);
                else if (type == FishingWaterType.River) river = Mathf.Max(river, near);
            }
        }
        stream.target = river * .2f;
        sea.target = ocean * .3f;
        mountain.target = outdoors ? .2f * Mathf.InverseLerp(48f, 90f, player.position.y) : 0f;
        swamp.target = outdoors ? .3f * SpookyMood.Darkness : 0f;

        // Rain, wind and snow; behind walls they are faint.
        float walls = player == null ? 0f : outdoors ? 1f : .3f;
        WeatherType sky = WeatherImpactFlow.HasCurrent ? WeatherImpactFlow.Current.Weather : WeatherType.Sunny;
        float wind = WeatherImpactFlow.HasCurrent ? WeatherImpactFlow.Current.WindIntensity : 0f;
        bool snowing = sky is WeatherType.Snow or WeatherType.Blizzard, pours = sky is WeatherType.HeavyRain or WeatherType.WindRainStorm or WeatherType.Cyclone or WeatherType.Thunderstorm;
        float wet = snowing || rain <= .01f ? 0f : walls * Mathf.Lerp(.6f, 1f, rain);
        drizzle.target = sky == WeatherType.Drizzle ? .5f * wet : 0f;
        downpour.target = pours ? .55f * wet : 0f;
        rainfall.target = !pours && sky != WeatherType.Drizzle ? .5f * wet : 0f;
        gale.target = snowing ? 0f : .5f * walls * Mathf.InverseLerp(.35f, 1f, wind);
        blizzard.target = snowing ? walls * (sky == WeatherType.Blizzard ? .55f : .22f) : 0f;

        callers.Clear();
        if (!outdoors) return;
        foreach (var herd in SavannaHerds.Near) if (herd.kind != "Kuda") Add(herd.kind, herd.body); // horses stay silent
        foreach (AnimalGrowthSystem a in AnimalGrowthSystem.ActiveAnimals)
        {
            if (a == null || !a.gameObject.activeInHierarchy) continue;
            bool young = a.GrowthStage is not (AnimalGrowthStage.Adult or AnimalGrowthStage.Adolescent);
            if (a.GrowthStage is AnimalGrowthStage.Egg or AnimalGrowthStage.Pregnancy) continue;
            Add(a.Type switch
            {
                AnimalType.Chicken => young ? "Ayam Anak" : "Ayam",
                AnimalType.Duck => young ? "Ayam Anak" : "Bebek",
                AnimalType.Goat => "Kambing",
                AnimalType.Sheep => young ? "Domba Anak" : "Domba",
                AnimalType.Cow => young ? "Sapi Anak" : "Sapi",
                _ => "Babi",
            }, a.transform);
        }
    }

    void Add(string kind, Transform body)
    {
        if (body != null && (body.position - player.position).sqrMagnitude < CallReach * CallReach) callers.Add((kind, body));
    }

    void Call()
    {
        nextCall = Time.time + Random.Range(5f, 12f);
        if (player == null || !WeatherSystem.IsPlayerOutdoors()) return;
        float hour = Hour;
        if (Night(hour))
        {
            // Animals sleep; an owl now and then, and on the wild island something howls far off.
            float fright = SpookyMood.Darkness;
            nextCall = Time.time + Random.Range(18f, 40f) * Mathf.Lerp(1f, .45f, fright);
            bool wolf = WildRoads.OnIsland(player.position) && Random.value < .4f;
            Speak(Clip(wolf ? "Suasana/Serigala" : "Suasana/Burung Hantu"), wolf ? .2f : .24f, Random.Range(-.7f, .7f), Mathf.Lerp(1f, .84f, fright));
            lastCall = wolf ? "Serigala" : "Burung Hantu";
            return;
        }
        if (Random.value < .3f)
            foreach (PersonalAnimal pet in FindObjectsByType<PersonalAnimal>(FindObjectsSortMode.None))
                if (pet.Species is CompanionSpecies.Dog or CompanionSpecies.Cat) Add(pet.Species == CompanionSpecies.Dog ? "Anjing" : "Kucing", pet.transform);
        callers.RemoveAll(c => c.body == null);
        if (callers.Count == 0) return;
        var (kind, body) = callers[Random.Range(0, callers.Count)];
        AudioClip clip = kind switch
        {
            "Ayam" => hour < 7.5f && Random.value < .5f ? Clip("Hewan/Jago") : Clip("Hewan/Ayam " + Random.Range(1, 4)),
            "Bebek" or "Kambing" or "Domba" or "Babi" => Clip($"Hewan/{kind} {Random.Range(1, 3)}"),
            "Banteng" => Clip("Hewan/Sapi"),
            "Anjing" or "Kucing" => HuntSounds.Recorded("Hewan/" + kind),
            _ => Clip("Hewan/" + kind),
        };
        Vector3 to = body.position - player.position;
        Camera view = Camera.main;
        float side = view != null ? Vector3.Dot(to, view.transform.right) / CallReach : 0f;
        lastCall = kind;
        Speak(clip, .5f * Mathf.Pow(1f - Mathf.Clamp01(to.magnitude / (CallReach + 4f)), 1.3f), Mathf.Clamp(side, -.8f, .8f), kind == "Banteng" ? .82f : 1f);
    }

    void Speak(AudioClip clip, float volume, float side, float pitch = 1f)
    {
        if (clip == null) return;
        AudioSource s = voices[voice];
        voice = (voice + 1) % voices.Length;
        s.Stop();
        s.clip = clip; s.panStereo = side; s.pitch = pitch * Random.Range(.93f, 1.07f);
        s.volume = volume * GameAudio.MainVolume;
        s.Play();
    }

    /// <summary>A twig snaps in the dark over there.</summary>
    public static void Twig(Vector3 at)
    {
        if (instance == null || instance.player == null) return;
        Vector3 to = at - instance.player.position;
        Camera view = Camera.main;
        AudioClip snap = HuntSounds.Recorded("Suasana/Ranting");
        instance.Speak(snap != null ? snap : instance.twig, .3f, view != null ? Mathf.Clamp(Vector3.Dot(to, view.transform.right) / 10f, -.85f, .85f) : 0f);
    }

    /// <summary>Wind in hollow trunks: noise through three low resonances that swell and sink on their own.</summary>
    static AudioClip Hollow()
    {
        const int Rate = 22050, Seconds = 24;
        var data = new float[Rate * Seconds];
        var random = new System.Random(23);
        float[] pitch = { 92f, 138f, 219f }, share = { 1f, .7f, .28f }, turn = { 2f, 3f, 5f };
        float peak = .001f;
        for (int n = 0; n < pitch.Length; n++)
        {
            float r = .9985f, w = 2f * Mathf.PI * pitch[n] / Rate, c = 2f * r * Mathf.Cos(w), y1 = 0f, y2 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float y = c * y1 - r * r * y2 + ((float)random.NextDouble() * 2f - 1f) * (1f - r);
                y2 = y1; y1 = y;
                float swell = .5f - .5f * Mathf.Cos(2f * Mathf.PI * (turn[n] * i / data.Length + n * .31f));
                data[i] += y * share[n] * (.12f + .88f * swell * swell);
            }
        }
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++) data[i] *= .7f / peak;
        AudioClip clip = AudioClip.Create("Angin Rawa", data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Crack()
    {
        const int Rate = 22050;
        var data = new float[Rate / 3];
        var random = new System.Random(31);
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate, white = (float)random.NextDouble() * 2f - 1f;
            low += (white - low) * .35f;
            float second = t > .07f ? Mathf.Exp(-(t - .07f) * 60f) * .6f : 0f;
            data[i] = low * (Mathf.Exp(-t * 95f) + second + Mathf.Exp(-t * 16f) * .07f);
        }
        AudioClip clip = AudioClip.Create("Ranting", data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>Slow surf: noise that swells and draws back.</summary>
    static AudioClip Waves()
    {
        const int Rate = 22050, Seconds = 16;
        var data = new float[Rate * Seconds];
        var random = new System.Random(11);
        float low = 0f, mid = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate, white = (float)random.NextDouble() * 2f - 1f;
            low += (white - low) * .045f;
            mid += (white - mid) * .22f;
            // Two waves of different length; the hiss comes with the break and lingers.
            float a = Mathf.Pow(Mathf.Repeat(t / 5.33f, 1f), 1.6f), b = Mathf.Repeat(t / 8f + .4f, 1f);
            float swell = a < .8f ? a / .8f : (1f - a) / .2f, second = b < .35f ? b / .35f : (1f - b) / .65f;
            data[i] = low * (.35f + swell * .8f) + (mid - low) * (second * second * .32f + swell * .06f);
        }
        AudioClip clip = AudioClip.Create("Ombak", data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---- Interface ----

    static void Ui(string name, float volume)
    {
        if (instance != null) GameAudio.PlayOneShot(instance.ui, instance.Clip("UI/" + name), GameAudioBus.Main, volume);
    }

    // One place for every button in the game, also the ones built from code.
    void Clicks()
    {
        bool map = WorldMapUI.IsOpen;
        if (map != mapOpen) { mapOpen = map; Ui("Halaman", .5f); }
        // A very soft tick when the pointer comes upon a button.
        if (!Application.isMobilePlatform && Time.unscaledTime >= nextHover && Input.mousePosition != lastPointer)
        {
            nextHover = Time.unscaledTime + .05f;
            lastPointer = Input.mousePosition;
            GameObject over = Under(lastPointer);
            if (over != hovered) { hovered = over; if (over != null && !Input.GetMouseButton(0)) Ui("Sorot", .45f); }
        }
        if (Input.GetMouseButtonDown(0)) pressed = Under(Input.mousePosition);
        if (!Input.GetMouseButtonUp(0) || pressed == null) return;
        GameObject was = pressed;
        pressed = null;
        if (Under(Input.mousePosition) != was) return;
        if (menu != null && menu.HasOwnClick) return;
        bool button = was.TryGetComponent<Button>(out _);
        Ui(button ? "Klik" : "Pilih", button ? .45f : .4f);
    }

    static GameObject Under(Vector3 screen)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return null;
        hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = screen }, hits);
        if (hits.Count == 0) return null;
        var control = hits[0].gameObject.GetComponentInParent<Selectable>();
        return control != null && control.IsInteractable() && control is not Scrollbar && control is not Slider ? control.gameObject : null;
    }

    void Listen()
    {
        if (quests == null && QuestService.Instance != null)
        {
            quests = QuestService.Instance;
            quests.QuestChanged += OnQuest; quests.QuestCompleted += OnQuestDone;
        }
        if (village == null && VillageProgressionService.Instance != null)
        {
            village = VillageProgressionService.Instance;
            village.LevelChanged += OnLevel;
        }
        if (LoadingScreen.IsVisible) chimeFrom = Time.unscaledTime + 3f; // a loaded save is not news
    }

    void OnQuest(QuestDefinitionSO quest, QuestStatus status)
    {
        if (Time.unscaledTime < chimeFrom) return;
        if (status == QuestStatus.Active) Ui("Misi Baru", .45f);
        else if (status == QuestStatus.ReadyToTurnIn) Ui("Berhasil", .45f);
    }

    void OnQuestDone(QuestDefinitionSO quest) { if (Time.unscaledTime >= chimeFrom) Ui("Selesai", .55f); }
    void OnLevel(int level) { if (Time.unscaledTime >= chimeFrom) Ui("Naik Tingkat", .55f); }
}
