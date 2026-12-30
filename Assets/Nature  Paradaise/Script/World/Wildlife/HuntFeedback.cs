using TMPro;
using UnityEngine;

/// <summary>Short damage numbers that float up from a hit. A handful, reused.</summary>
public sealed class HitNumbers : MonoBehaviour
{
    const int Count = 6;
    const float Seconds = .9f;
    static HitNumbers instance;
    readonly TextMeshPro[] texts = new TextMeshPro[Count];
    readonly float[] born = new float[Count];
    readonly Vector3[] from = new Vector3[Count];
    int next;
    Camera view;

    public static void Show(Vector3 at, string text, bool strong)
    {
        if (instance == null)
        {
            var go = new GameObject("Angka Serangan");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitNumbers>();
        }
        instance.Put(at, text, strong);
    }

    void Put(Vector3 at, string value, bool strong)
    {
        TextMeshPro text = texts[next];
        if (text == null)
        {
            text = texts[next] = new GameObject("Angka").AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.outlineWidth = .24f;
            text.outlineColor = new Color32(52, 30, 22, 255);
            text.sortingOrder = 60;
            text.rectTransform.sizeDelta = new Vector2(3f, .6f);
        }
        text.text = value;
        text.fontSize = strong ? 3.4f : 2.7f;
        text.color = strong ? new Color(1f, .82f, .3f) : Color.white;
        text.gameObject.SetActive(true);
        from[next] = at;
        born[next] = Time.time;
        next = (next + 1) % Count;
        enabled = true;
    }

    void LateUpdate()
    {
        if (view == null) view = Camera.main;
        if (view == null) return;
        bool any = false;
        for (int i = 0; i < Count; i++)
        {
            if (texts[i] == null || !texts[i].gameObject.activeSelf) continue;
            float t = (Time.time - born[i]) / Seconds;
            if (t >= 1f) { texts[i].gameObject.SetActive(false); continue; }
            any = true;
            Vector3 at = from[i] + Vector3.up * (.7f * (1f - (1f - t) * (1f - t)));
            float size = view.orthographic ? view.orthographicSize / 5f : Mathf.Clamp(Vector3.Distance(view.transform.position, at) / 8f, .35f, 2.4f);
            texts[i].transform.SetPositionAndRotation(at, view.transform.rotation);
            texts[i].transform.localScale = Vector3.one * (size * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(t / .15f)));
            texts[i].alpha = 1f - Mathf.InverseLerp(.6f, 1f, t);
        }
        if (!any) enabled = false;
    }
}

/// <summary>The small sounds of hunting, worked out in code at first use (no files): string, throw, thud, bite.</summary>
public static class HuntSounds
{
    public enum Kind { Bow, Sling, Throw, Thud, Hit, Draw, Collect, Clang, Bonk, Chirp, Growl }
    const int Rate = 22050;
    static readonly AudioClip[] clips = new AudioClip[11];
    static AudioSource[] voices;
    static int voice;

    public static void Play(Kind kind, Vector3 at, float volume, float pitch = 1f)
    {
        if (clips[(int)kind] == null) clips[(int)kind] = Make(kind);
        Play(clips[(int)kind], at, volume, pitch);
    }

    /// <summary>A recorded sound from Resources/Audio, such as "Suasana/Serigala".</summary>
    public static void Play(string path, Vector3 at, float volume, float pitch = 1f)
    {
        var clip = Resources.Load<AudioClip>("Audio/" + path);
        if (clip != null) Play(clip, at, volume, pitch);
    }

    static void Play(AudioClip clip, Vector3 at, float volume, float pitch)
    {
        if (voices == null || voices[0] == null)
        {
            var holder = new GameObject("Suara Berburu");
            Object.DontDestroyOnLoad(holder);
            voices = new AudioSource[5];
            for (int i = 0; i < voices.Length; i++) { voices[i] = holder.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
        }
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
