using TMPro;
using UnityEngine;

/// <summary>A word over a head that rises and fades, such as the bark of the dog.</summary>
public sealed class HeadWord : MonoBehaviour
{
    const float Seconds = 1f;
    static HeadWord instance;
    TextMeshProUGUI text;
    float born;
    Vector3 from;
    Camera view;

    public static void Show(Vector3 at, string word)
    {
        if (instance == null)
        {
            instance = HeadBars.Rect.gameObject.AddComponent<HeadWord>();
            TextMeshProUGUI made = instance.text = new GameObject("Kata", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            made.transform.SetParent(HeadBars.Rect, false);
            HeadBar.Outline(made);
            made.fontSize = 24f;
            made.alignment = TextAlignmentOptions.Center;
            made.textWrappingMode = TextWrappingModes.NoWrap;
            made.raycastTarget = false;
            made.rectTransform.sizeDelta = new Vector2(300f, 50f);
        }
        instance.text.text = word;
        instance.from = at;
        instance.born = Time.time;
        instance.enabled = true;
    }

    void LateUpdate()
    {
        if (view == null) view = Camera.main;
        float t = (Time.time - born) / Seconds;
        Vector3 screen = view != null ? view.WorldToScreenPoint(from) : Vector3.back;
        text.enabled = t < 1f && screen.z > 0f;
        if (t >= 1f) { enabled = false; return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(HeadBars.Rect, screen, null, out Vector2 at);
        text.rectTransform.anchoredPosition = at + Vector2.up * (28f + 26f * t);
        text.alpha = 1f - Mathf.InverseLerp(.6f, 1f, t);
    }
}

/// <summary>The small sounds of hunting, worked out in code at first use (no files): string, throw, thud, bite.</summary>
public static class HuntSounds
{
    public enum Kind { Bow, Sling, Throw, Thud, Hit, Draw, Collect, Clang, Bonk, Chirp, Growl, Stab, DrawSling, Ready, HitStone, HitSpear, Crit, Down, StickWood, StoneClack }
    const int Rate = 22050;
    static readonly AudioClip[] clips = new AudioClip[20];
    // Takes made by Source~/SuaraBerburu/buat.mjs: "Resources/Audio/Berburu/Bow 1", ... Null when there are none.
    static readonly AudioClip[][] takes = new AudioClip[20][];
    static readonly int[] lastTake = new int[20];
    static AudioSource drawing;
    static AudioSource[] voices;
    static int voice;

    public static void Play(Kind kind, Vector3 at, float volume, float pitch = 1f)
    {
        Play(Clip(kind), at, volume, pitch);
    }

    /// <summary>One of the takes, never the same twice in a row; what has none is worked out in code.</summary>
    static AudioClip Clip(Kind kind)
    {
        int k = (int)kind;
        if (takes[k] == null)
        {
            var found = new System.Collections.Generic.List<AudioClip>();
            var only = Resources.Load<AudioClip>("Audio/Berburu/" + kind);
            if (only != null) found.Add(only);
            for (int i = 1; i <= 3; i++) { var clip = Resources.Load<AudioClip>($"Audio/Berburu/{kind} {i}"); if (clip != null) found.Add(clip); }
            takes[k] = found.ToArray();
        }
        if (takes[k].Length == 0) return clips[k] != null ? clips[k] : clips[k] = Make(kind);
        int take = Random.Range(0, takes[k].Length);
        if (take == lastTake[k]) take = (take + 1) % takes[k].Length;
        lastTake[k] = take;
        return takes[k][take];
    }

    /// <summary>The string under strain; ends at once when it is let go.</summary>
    public static void StartDraw(Kind kind, float volume)
    {
        Voices();
        drawing.Stop();
        drawing.clip = Clip(kind);
        drawing.pitch = Random.Range(.95f, 1.05f);
        drawing.volume = volume * GameAudio.MainVolume;
        drawing.Play();
    }
    public static void StopDraw() { if (drawing != null && drawing.isPlaying) drawing.Stop(); }

    static void Voices()
    {
        if (voices != null && voices[0] != null) return;
        var holder = new GameObject("Suara Berburu");
        Object.DontDestroyOnLoad(holder);
        voices = new AudioSource[8];
        for (int i = 0; i < voices.Length; i++) { voices[i] = holder.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
        drawing = holder.AddComponent<AudioSource>();
        drawing.playOnAwake = false;
    }

    /// <summary>A recorded sound from Resources/Audio, such as "Suasana/Serigala".</summary>
    public static void Play(string path, Vector3 at, float volume, float pitch = 1f)
    {
        var clip = Recorded(path);
        if (clip == null) return;
        Heard?.Invoke(path);
        Play(clip, at, volume, pitch);
    }

    /// <summary>Each recorded sound that is played, for tests.</summary>
    public static event System.Action<string> Heard;
    public static void Tell(string path) => Heard?.Invoke(path);
    static readonly System.Collections.Generic.Dictionary<string, AudioClip[]> recorded = new();
    static readonly System.Collections.Generic.Dictionary<string, int> recordedLast = new();

    /// <summary>The recording of that name, or one of its takes "name 1", "name 2", "name 3", "name 4": never the same twice in a row. Null when there is none.</summary>
    public static AudioClip Recorded(string path)
    {
        if (!recorded.TryGetValue(path, out AudioClip[] all))
        {
            var found = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 4; i++) { var take = Resources.Load<AudioClip>($"Audio/{path} {i}"); if (take != null) found.Add(take); }
            if (found.Count == 0) { var only = Resources.Load<AudioClip>("Audio/" + path); if (only != null) found.Add(only); }
            recorded[path] = all = found.ToArray();
        }
        if (all.Length == 0) return null;
        int k = Random.Range(0, all.Length);
        if (all.Length > 1 && recordedLast.TryGetValue(path, out int last) && last == k) k = (k + 1) % all.Length;
        recordedLast[path] = k;
        return all[k];
    }

    static void Play(AudioClip clip, Vector3 at, float volume, float pitch)
    {
        Voices();
        // Loudness by the distance to the player, not to the camera, which hangs far away in the view from above.
        Camera view = Camera.main;
        Vector3 ear = PlantTouch.Legs, to = at - ear;
        AudioSource s = voices[voice];
        voice = (voice + 1) % voices.Length;
        s.Stop();
        s.clip = clip;
        s.pitch = pitch * Random.Range(.95f, 1.05f);
        s.panStereo = view != null ? Mathf.Clamp(Vector3.Dot(to, view.transform.right) / 14f, -.8f, .8f) : 0f;
        s.volume = volume * GameAudio.MainVolume * Mathf.Clamp01(1.1f - to.magnitude / 38f);
        s.Play();
    }

    static AudioClip Make(Kind kind)
    {
        float seconds = kind switch { Kind.Bow => .4f, Kind.Sling => .22f, Kind.Throw => .32f, Kind.Thud => .16f, Kind.Hit => .2f, Kind.Draw => .5f, Kind.Collect => .3f, Kind.Clang => .5f, Kind.Bonk => .3f, Kind.Chirp => .16f, _ => .9f };
        var data = new float[(int)(Rate * seconds)];
        var random = new System.Random(11 + (int)kind);
        float low = 0f, slow = 0f, phase = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate, k = t / seconds, noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * .22f;
            slow += (noise - slow) * .05f;
            float Tone(float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
            data[i] = kind switch
            {
                // A string: a low pluck with overtones that die sooner, and the air of the arrow after it.
                Kind.Bow => (Tone(118f) + .5f * Tone(239f) * Mathf.Exp(-9f * t)) * Mathf.Exp(-13f * t) * .5f + low * Mathf.Exp(-60f * t) + low * .35f * Mathf.Sin(Mathf.PI * k),
                Kind.Sling => Tone(190f + 160f * k) * Mathf.Exp(-26f * t) * .45f + low * Mathf.Exp(-40f * t) * .9f,
                Kind.Throw => low * .9f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Sqrt(k)), 2f),
                Kind.Thud => Tone(95f - 40f * k) * Mathf.Exp(-28f * t) * .8f + low * Mathf.Exp(-70f * t) * .7f,
                Kind.Hit => Tone(140f - 70f * k) * Mathf.Exp(-22f * t) * .7f + low * Mathf.Exp(-34f * t) * .8f,
                Kind.Draw => slow * 1.4f * Mathf.Sin(Mathf.PI * k) * (.5f + .5f * Mathf.Sin(t * 2f * Mathf.PI * (26f + 30f * k))),
                Kind.Collect => (Tone(660f) * Mathf.Exp(-14f * t) + (t > .09f ? Tone(990f) * Mathf.Exp(-14f * (t - .09f)) : 0f)) * .28f,
                // Iron on stone; a hollow knock on the head; two quick notes of a small bird.
                Kind.Clang => (Tone(640f) + .7f * Tone(1510f) + .5f * Tone(2370f) * Mathf.Exp(-6f * t)) * Mathf.Exp(-11f * t) * .4f + noise * Mathf.Exp(-90f * t) * .8f,
                Kind.Bonk => (Glide(ref phase, 560f - 260f * Mathf.Sqrt(k)) + .35f * Tone(1130f) * Mathf.Exp(-40f * t)) * Mathf.Exp(-15f * t) + low * Mathf.Exp(-80f * t) * .6f,
                Kind.Chirp => Glide(ref phase, k < .5f ? 3000f + 2600f * k : 4300f - 1500f * k) * Mathf.Pow(Mathf.Sin(2f * Mathf.PI * k), 2f) * .5f,
                _ => Growl(ref phase, t, k, low)
            };
        }
        float peak = .001f;
        foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
        for (int i = 0; i < data.Length; i++) data[i] *= .8f / peak * Mathf.Clamp01((data.Length - i) / 300f) * Mathf.Clamp01(i / 40f);
        var clip = AudioClip.Create("Berburu " + kind, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Glide(ref float phase, float hz)
    {
        phase += hz / Rate;
        return Mathf.Sin(2f * Mathf.PI * phase);
    }

    // A rough buzz whose pitch wanders, breathing in and out.
    static float Growl(ref float phase, float t, float k, float noise)
    {
        phase += (62f + 10f * Mathf.Sin(t * 13f)) / Rate;
        float saw = 2f * (phase - Mathf.Floor(phase + .5f));
        return (saw * .6f + noise * .5f) * (.6f + .4f * Mathf.Sin(t * 2f * Mathf.PI * 27f)) * Mathf.Sin(Mathf.PI * k);
    }
}
