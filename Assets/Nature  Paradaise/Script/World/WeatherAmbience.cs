using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Small outdoor life between the weather systems: drifting pollen on clear days and fireflies on clear nights
/// (not in winter). One particle batch around the player, emitted from script, with a hard cap that stays tiny on
/// phones. Follows the "Efek Hujan" setting: off hides it, light halves it. Added by <see cref="WeatherSystem"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeatherAmbience : MonoBehaviour
{
    enum Kind { None, Pollen, Fireflies }

    ParticleSystem motes;
    Transform player;
    Kind kind;
    float debt, playerSearchAt;
    readonly System.Random random = new(7741);

    public int MoteCount => motes != null ? motes.particleCount : 0;

    void Start()
    {
        var material = Resources.Load<Material>("Effects/AmbientMote");
        if (material == null) { enabled = false; return; }
        var child = new GameObject("Ambient Motes");
        child.transform.SetParent(transform, false);
        motes = child.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = motes.main;
        main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Application.isMobilePlatform ? 18 : 36;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = motes.emission; emission.enabled = false;
        var shape = motes.shape; shape.enabled = false;
        // Fade in, a soft pulse in the middle (a firefly's blink), fade out.
        var color = motes.colorOverLifetime; color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(.35f, .45f),
                new GradientAlphaKey(1, .66f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        // Gentle wandering; with so few particles the noise module costs next to nothing.
        var noise = motes.noise; noise.enabled = true; noise.strength = .35f; noise.frequency = .4f; noise.scrollSpeed = .2f;
        noise.quality = ParticleSystemNoiseQuality.Low; noise.damping = true;
        var renderer = motes.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material; renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.maxParticleSize = .05f;
        motes.Play();
    }

    void Update()
    {
        if (motes == null) return;
        var next = Decide(out float rate);
        if (next != kind) { motes.Clear(); debt = 0; kind = next; }
        if (kind == Kind.None) return;
        if (player == null && Time.unscaledTime >= playerSearchAt)
        {
            playerSearchAt = Time.unscaledTime + 2f;
            var controller = FindFirstObjectByType<PlayerController>();
            player = controller != null ? controller.transform : null;
        }
        if (player == null) return;

        debt = Mathf.Min(debt + rate * Time.deltaTime, 3);
        while (debt >= 1)
        {
            debt -= 1;
            Emit(player.position);
        }
    }

    Kind Decide(out float rate)
    {
        rate = 0;
        var weather = WeatherSystem.Instance;
        var clock = TimeManager.Instance;
        int quality = Mathf.Clamp(GameplayUISettings.Current.rainEffects, 0, 2);
        if (weather == null || clock == null || quality == 0 || !WeatherSystem.IsPlayerOutdoors()) return Kind.None;
        var w = weather.CurrentWeather;
        bool clear = w is WeatherType.Sunny or WeatherType.PartlyCloudy or WeatherType.Heatwave or WeatherType.Cloudy;
        if (!clear || weather.CurrentSeason == CropSeason.Winter) return Kind.None;
        float hour = clock.CurrentTimeHours, scale = quality == 1 ? .5f : 1f;
        if (hour >= 19.5f || hour < 4.5f)
        {
            if (w == WeatherType.Cloudy) return Kind.None;
            // In the haunted swamp and forest only a few pale wisps are left.
            rate = Mathf.Lerp(3.2f, 1.1f, SpookyMood.Zone) * scale; return Kind.Fireflies;
        }
        if (hour >= 7f && hour < 17.5f)
        {
            rate = (w == WeatherType.Cloudy ? 1.2f : w == WeatherType.Heatwave ? 3.5f : 2.4f) * scale;
            return Kind.Pollen;
        }
        return Kind.None;
    }

    void Emit(Vector3 around)
    {
        float angle = Range(0, Mathf.PI * 2), radius = Mathf.Sqrt(Range(.04f, 1)) * 9f;
        bool firefly = kind == Kind.Fireflies;
        Vector3 position = around + new Vector3(Mathf.Cos(angle) * radius, firefly ? Range(.3f, 1.6f) : Range(.5f, 2.6f), Mathf.Sin(angle) * radius);
        Color tint = firefly ? Color.Lerp(new Color(.82f, 1f, .45f, .95f), new Color(.5f, .95f, .9f, .8f), SpookyMood.Zone) : new Color(1f, .97f, .84f, .55f);
        motes.Emit(new ParticleSystem.EmitParams
        {
            position = position,
            velocity = firefly ? new Vector3(Range(-.15f, .15f), Range(-.05f, .12f), Range(-.15f, .15f))
                               : new Vector3(Range(.05f, .3f), Range(-.04f, .08f), Range(-.1f, .2f)),
            startLifetime = firefly ? Range(3.5f, 5.5f) : Range(5f, 8f),
            startSize = firefly ? Range(.11f, .16f) : Range(.045f, .075f),
            startColor = tint,
        }, 1);
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
}
