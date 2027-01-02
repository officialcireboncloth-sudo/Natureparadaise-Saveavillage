using UnityEngine;

/// <summary>
/// Sounds of everyday life that no other system makes: being hit, eating and fainting, coins, chests, and the horse under the
/// player. It only watches what happens; clips come from Resources/Audio by name. Needs nothing in the scenes.
/// </summary>
public sealed class LifeSounds : MonoBehaviour
{
    static LifeSounds instance;
    PlayerController player;
    PlayerStatusSystem status;
    PlayerEatingSystem eating;
    PersonalAnimal horse;
    AudioSource hooves, ui;
    AudioClip walk, run;
    Vector3 lastHorse;
    float nextSearch, health, quietUntil, nextCoin, nextNeigh, pace;
    long money;
    bool knowsMoney, chestOpen;

    /// <summary>What the hooves play now, for tests.</summary>
    public static string Hooves => instance == null || instance.hooves.clip == null || !instance.hooves.isPlaying ? "-" : instance.hooves.clip.name;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Life Sounds");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LifeSounds>();
    }

    void Awake()
    {
        hooves = gameObject.AddComponent<AudioSource>();
        hooves.playOnAwake = false; hooves.loop = true; hooves.spatialBlend = 0f; hooves.volume = 0f;
        ui = gameObject.AddComponent<AudioSource>();
        ui.playOnAwake = false; ui.spatialBlend = 0f; ui.ignoreListenerPause = true;
        quietUntil = Time.unscaledTime + 4f;
    }

    void OnDestroy() => Bind(null);

    void Bind(PlayerController found)
    {
        if (eating != null) eating.FoodEaten -= OnEaten;
        if (status != null) status.Fainted -= OnFainted;
        player = found;
        status = found != null ? found.GetComponent<PlayerStatusSystem>() : null;
        eating = found != null ? found.GetComponent<PlayerEatingSystem>() : null;
        if (eating != null) eating.FoodEaten += OnEaten;
        if (status != null) { status.Fainted += OnFainted; health = status.Health; }
    }

    void OnEaten(ItemSO food) => At("Pemain/Makan", .6f);
    void OnFainted() => At("Pemain/Pingsan", .7f);
    void At(string path, float volume) { if (player != null) HuntSounds.Play(path, player.transform.position, volume); }

    void Update()
    {
        float now = Time.unscaledTime;
        if (LoadingScreen.IsVisible) { quietUntil = now + 2.5f; knowsMoney = false; }
        if (player == null && now >= nextSearch) { nextSearch = now + 1f; Bind(FindFirstObjectByType<PlayerController>()); }
        bool quiet = now < quietUntil;

        if (status != null)
        {
            float is_ = status.Health;
            // A blow, not the slow loss by hunger.
            if (!quiet && is_ <= health - 1f && is_ > 0f) At("Pemain/Kena", .7f);
            health = is_;
        }
        if (ScoreManager.Instance != null)
        {
            long has = ScoreManager.Instance.points;
            if (knowsMoney && !quiet && has != money && now >= nextCoin) { nextCoin = now + .12f; Ui("UI/Koin", .6f); }
            money = has; knowsMoney = true;
        }
        if (StorageChestUI.IsOpen != chestOpen)
        {
            chestOpen = StorageChestUI.IsOpen;
            if (!quiet) Ui(chestOpen ? "UI/Peti Buka" : "UI/Peti Tutup", .6f);
        }
        Horse();
    }

    void Ui(string path, float volume) { GameAudio.PlayOneShot(ui, HuntSounds.Recorded(path), GameAudioBus.Main, volume); HuntSounds.Tell(path); }

    void Horse()
    {
        PersonalAnimal now = player != null ? PersonalAnimal.MountOf(player) : null;
        if (now != null && now.Species != CompanionSpecies.Horse) now = null;
        if (now != horse)
        {
            horse = now;
            pace = 0f;
            if (horse != null) { lastHorse = horse.transform.position; HuntSounds.Play("Hewan/Kuda Ringkik", lastHorse, .45f); nextNeigh = Time.time + Random.Range(40f, 80f); }
        }
        float want = 0f;
        if (horse != null && Time.deltaTime > 0f)
        {
            Vector3 step = horse.transform.position - lastHorse;
            lastHorse = horse.transform.position;
            step.y = 0f;
            float speed = step.magnitude / Time.deltaTime;
            if (speed < 30f) pace = Mathf.Lerp(pace, speed, 1f - Mathf.Exp(-9f * Time.deltaTime));
            if (pace > .4f)
            {
                bool fast = pace > (hooves.clip == run && run != null ? 4.2f : 5f);
                if (walk == null) { walk = HuntSounds.Recorded("Hewan/Kuda Jalan"); run = HuntSounds.Recorded("Hewan/Kuda Lari"); }
                AudioClip clip = fast ? run : walk;
                if (hooves.clip != clip) { hooves.clip = clip; hooves.volume *= .4f; }
                if (!hooves.isPlaying && clip != null) hooves.Play();
                hooves.pitch = fast ? Mathf.Clamp(pace / 8f, .85f, 1.15f) : Mathf.Clamp(pace / 2.6f, .8f, 1.35f);
                want = .5f * GameAudio.MainVolume;
            }
            if (Time.time >= nextNeigh) { nextNeigh = Time.time + Random.Range(50f, 100f); HuntSounds.Play("Hewan/Kuda Ringkik", lastHorse, .3f); }
        }
        hooves.volume = Mathf.MoveTowards(hooves.volume, want, 2.5f * Time.unscaledDeltaTime);
        if (hooves.volume <= 0f && hooves.isPlaying) hooves.Stop();
    }
}
