using System;
using System.Collections;
using UnityEngine;

/// <summary>The soil station at work: the bag is emptied into the tray, the drill comes down and works it into the soil, the orange lamp blinks and the number on the
/// screen climbs; then the green one lights up and a seedling shows. Between times the screen tells how the fields are.</summary>
[DisallowMultipleComponent]
public sealed class SoilStationShow : MonoBehaviour
{
    public Transform body, drill, sprout, heap, funnel, place;
    public TMPro.TMP_Text number;
    public Renderer[] bars;
    public Renderer orange, green, orangeGlow, greenGlow;
    public GameObject bag;
    public ParticleSystem bits;
    public AudioClip open, pour, turn, done;
    static readonly Color Leaf = new(.50f, .78f, .33f), Fresh = new(.72f, .90f, .42f), Gold = new(1f, .84f, .38f), Steam = new(1f, .99f, .95f);
    /// <summary>Colour of the grains of each of the five bags.</summary>
    static readonly Color[] Grain = { new(.76f, .54f, .33f), new(.60f, .66f, .30f), new(.80f, .60f, .90f), new(.52f, .76f, .95f), new(1f, .86f, .42f) };
    static readonly Color Amber = new(1f, .74f, .22f), Off = new(.33f, .36f, .38f), Earth = new(.42f, .26f, .15f);
    public bool Playing { get; private set; }
    AudioSource sound; MaterialPropertyBlock paint; float shown = -1f, nextLook, grown, drillHome = float.NaN; int told = -1; bool sick, resting; GameObject held; PlayerController holder; object keeper;

    void Update()
    {
        // Told every frame that it stands, the body comes to rest instead of running on the spot.
        if (Playing && holder != null && keeper != null) holder.MoveForInteraction(keeper, Vector3.zero);
        // At rest the drill hangs over the tray and the lamps breathe; a seedling stands there as long as a batch is resting.
        if (!Playing) { float t = Time.time, beat = .5f + .5f * Mathf.Sin(t * 2.4f); Drill(.012f + .012f * Mathf.Sin(t * 1.3f)); Lamp(orange, orangeGlow, sick ? .75f + .25f * beat : .34f, Color.white, new Color(1f, .66f, .15f)); Lamp(green, greenGlow, .86f + .14f * beat, Leaf * 1.25f, new Color(.45f, 1f, .35f)); Sprout(Mathf.MoveTowards(grown, resting ? 1f : 0f, Time.deltaTime * 1.5f)); }
        if (Playing || Time.time < nextLook) return; nextLook = Time.time + 1f;
        float sum = 0f; int n = 0; sick = resting = false;
        foreach (var f in FieldArea.ActiveAreas) if (f != null && f.UsesFieldSoil) { var s = f.SoilSnapshot; sum += s.Percent / 100f; if (s.IsRestoring) resting = true; else if (s.Condition == FieldSoilCondition.Poor || s.IsDead) sick = true; n++; }
        if (n > 0) Dial(sum / n);
    }

    /// <summary>What the screen says: the number and five bars.</summary>
    void Dial(float part)
    {
        shown = part; int percent = Mathf.RoundToInt(part * 100f); if (number != null && percent != told) { told = percent; number.text = percent + "%"; }
        Color on = part >= .62f ? Leaf : part > .005f ? Amber : SoilScannerUI.Dead; if (bars != null) for (int i = 0; i < bars.Length; i++) Tint(bars[i], Color.Lerp(Off, on, Mathf.Clamp01(part * bars.Length - i + .25f)));
    }
    void Tint(Renderer r, Color c) { if (r == null) return; paint ??= new MaterialPropertyBlock(); paint.SetColor("_BaseColor", c); r.SetPropertyBlock(paint); }
    void Lamp(Renderer lamp, Renderer glow, float power, Color tone, Color halo) { Color c = tone * power; c.a = 1f; Tint(lamp, c); halo.a = Mathf.Clamp01((power - .4f) * 1.25f); Tint(glow, halo); }
    /// <summary>Above (+) or below its place.</summary>
    void Drill(float up) { if (drill == null) return; if (float.IsNaN(drillHome)) drillHome = drill.localPosition.y; Vector3 p = drill.localPosition; p.y = drillHome + up; drill.localPosition = p; }
    void Sprout(float k) { grown = k; if (sprout == null) return; sprout.gameObject.SetActive(k > .01f); sprout.localScale = new Vector3(k, Mathf.Max(.01f, k), k); sprout.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.9f) * 3f, 0f, Mathf.Cos(Time.time * 1.5f) * 3f); }
    void Heap(float k) { if (heap == null) return; heap.gameObject.SetActive(k > .02f); heap.localScale = new Vector3(.25f + k * .1f, .09f * k, .22f + k * .08f); }

    void Sound(AudioClip clip, float volume)
    {
        if (clip == null) return; if (sound == null) { sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = .6f; sound.minDistance = 6f; sound.maxDistance = 30f; }
        GameAudio.PlayOneShot(sound, clip, GameAudioBus.Main, volume);
    }

    void Throw(Vector3 at, Vector3 speed, Color c, float size, float life)
    {
        if (bits == null) return; bits.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startColor = c, startSize = size, startLifetime = life, rotation3D = UnityEngine.Random.insideUnitSphere * 180f, applyShapeToPosition = false }, 1);
    }

    static float Soft(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    static float Spring(float t) { t = Mathf.Clamp01(t) - 1f; return 1f + 2.4f * t * t * t + 1.4f * t * t; }

    /// <summary>The farmer walks to the side, gives the bag and looks on. <paramref name="owner"/> holds the movement lock.</summary>
    public IEnumerator Feed(PlayerController farmer, object owner, int level, float from, float to, Action finished)
    {
        Playing = true; holder = farmer; level = Mathf.Clamp(level, 1, 5); TopDownCameraFollow.Near = 2.6f; var random = new System.Random(level);
        float R() => (float)random.NextDouble() * 2f - 1f;
        // To the side, so that one sees both the farmer and the machine.
        for (float t = 0f; t < 1.6f && place != null; t += Time.deltaTime)
        {
            Vector3 way = place.position - farmer.transform.position; way.y = 0f; if (way.magnitude < .07f) break;
            farmer.FaceTowardsInteraction(place.position); farmer.MoveForInteraction(owner, Vector3.ClampMagnitude(way, 2.3f * Time.deltaTime)); yield return null;
        }
        keeper = owner; farmer.FaceTowardsInteraction(transform.position); farmer.SetHoldingItemAnimation(true);

        held = Instantiate(bag, transform); held.SetActive(true); var sack = held.transform; for (int i = 1; i <= 5; i++) { var band = sack.Find("Pita " + i); if (band != null) band.gameObject.SetActive(i == level); }
        Vector3 Hands() => farmer.transform.position + Vector3.up * .74f + farmer.transform.forward * .33f;
        float face = Quaternion.LookRotation(-transform.right * Mathf.Sign(transform.InverseTransformPoint(farmer.transform.position).x)).eulerAngles.y;
        for (float t = 0f; t < .55f; t += Time.deltaTime) { sack.SetPositionAndRotation(Hands() + Vector3.up * .02f * Mathf.Sin(t * 9f), Quaternion.Euler(0f, face, 0f)); sack.localScale = Vector3.one * Mathf.Max(.02f, Spring(t / .32f)); yield return null; }

        // The drill makes room and the bag goes up in a bow.
        float seen = shown; Sound(open, .6f); for (float t = 0f; t < .42f; t += Time.deltaTime) { Drill(.095f * Soft(t / .4f)); sack.position = Hands(); Dial(Mathf.Lerp(seen, from, Soft(t / .4f))); Lamp(green, greenGlow, .3f, Leaf * 1.25f, Color.green); Sprout(Mathf.Max(0f, grown - Time.deltaTime * 4f)); yield return null; } Sprout(0f);
        Vector3 side = farmer.transform.position - transform.position; side.y = 0f; side.Normalize(); Vector3 start = Hands(), over = funnel.position + Vector3.up * .62f + side * .27f - Vector3.forward * .05f; farmer.SetHoldingItemAnimation(false); farmer.PlayPickUpWaistAnimation();
        Vector3 axis = Vector3.Cross(Vector3.up, -side).normalized; Quaternion up = Quaternion.Euler(0f, face, 0f), over_ = Quaternion.AngleAxis(122f, axis) * up;
        for (float t = 0f; t < .6f; t += Time.deltaTime) { float k = Soft(t / .6f); sack.SetPositionAndRotation(Vector3.Lerp(start, over, k) + Vector3.up * .34f * Mathf.Sin(k * Mathf.PI), Quaternion.Slerp(up, over_, Soft((k - .45f) / .55f))); yield return null; }

        // Poured out onto the soil, with a shake now and then.
        Sound(pour, .85f); float next = 0f; Tint(heap != null ? heap.GetComponent<Renderer>() : null, Grain[level - 1]);
        for (float t = 0f; t < 1.25f; t += Time.deltaTime)
        {
            float shake = Mathf.Sin(t * 26f) * .025f; sack.SetPositionAndRotation(over + Vector3.up * shake, Quaternion.AngleAxis(Mathf.Sin(t * 26f) * 5f, axis) * over_); sack.localScale = new Vector3(1f - t * .22f, 1f, 1f - t * .22f);
            for (; next < t && t < 1.1f; next += .016f) { Vector3 mouth = sack.TransformPoint(0f, .44f, 0f); Throw(mouth + new Vector3(R(), 0f, R()) * .04f, (funnel.position - mouth) * 2.6f + new Vector3(R(), R(), R()) * .2f, Color.Lerp(Grain[level - 1], Fresh, level > 3 && R() > .2f ? .7f : R() > .6f ? .25f : 0f), .07f + .025f * (R() + 1f), .34f); }
            Heap(Soft((t - .15f) / .95f)); yield return null;
        }
        for (int i = 0; i < 9; i++) Throw(sack.position, new Vector3(R(), .5f + R() * .5f, R()) * 1.3f, Steam, .13f + .05f * R(), .45f); Destroy(held); held = null; farmer.FaceTowardsInteraction(transform.position);

        // The drill comes down three times and works it in; the orange lamp blinks and the number climbs.
        Sound(turn, 1f); next = 0f; Vector3 tip = funnel.position; if (drill != null) { tip.x = drill.position.x; tip.z = drill.position.z; }
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            float k = t / 2.4f, down = .5f - .5f * Mathf.Cos(k * Mathf.PI * 6f); Drill(Mathf.Lerp(.095f, -.03f, down) + Mathf.Sin(t * 90f) * .004f * down); if (drill != null) drill.Rotate(0f, 1100f * Time.deltaTime, 0f, Space.World); Heap(1f - Soft(k * 1.15f));
            Dial(Mathf.Lerp(from, to, Soft(k))); Lamp(orange, orangeGlow, Mathf.Repeat(t * 3.2f, 1f) < .55f ? 1.1f : .32f, Color.white, new Color(1f, .66f, .15f)); Wobble(t * 46f, .004f * down);
            for (; next < t; next += .03f) if (down > .55f) { float a = R() * Mathf.PI; Throw(tip + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .05f, new Vector3(Mathf.Cos(a) * .55f, 1.0f + .35f * R(), Mathf.Sin(a) * .55f), R() > .25f ? Color.Lerp(Grain[level - 1], Fresh, k) : Earth, .05f + .02f * R(), .42f); }
            yield return null;
        }
        body.localScale = Vector3.one; Heap(0f); Dial(to); Sound(done, .8f); Lamp(orange, orangeGlow, .34f, Color.white, Color.clear);
        for (int i = 0; i < 30; i++) { float a = i * 2.4f; Throw(funnel.position + Vector3.up * .2f, new Vector3(Mathf.Cos(a) * (.6f + R() * .35f), 1.7f + R() * .6f, Mathf.Sin(a) * (.6f + R() * .35f)), i % 3 == 0 ? Gold : i % 3 == 1 ? Leaf : Fresh, .06f + .025f * R(), .8f + R() * .2f); }
        for (float t = 0f; t < 1.25f; t += Time.deltaTime) { float hop = Mathf.Exp(-t * 6f) * Mathf.Sin(t * 22f) * .02f; body.localScale = new Vector3(1f - hop, 1f + hop, 1f - hop); Drill(Mathf.Lerp(.095f, .012f, Soft((t - .3f) / .7f))); Sprout(Spring(t / .5f)); Lamp(green, greenGlow, .95f + .35f * Mathf.Sin(t * 14f) * Mathf.Exp(-t * 1.5f), Leaf * 1.3f, new Color(.45f, 1f, .35f)); yield return null; }
        resting = true;
        End(); finished?.Invoke();
    }

    void Wobble(float phase, float much) { if (body != null) { float s = Mathf.Sin(phase) * much; body.localScale = new Vector3(1f - s * .6f, 1f + s, 1f - s * .6f); } }

    void End()
    {
        Playing = false; TopDownCameraFollow.Near = 0f; if (held != null) Destroy(held); held = null; if (body != null) body.localScale = Vector3.one; Heap(0f); nextLook = 0f;
        if (holder != null) holder.SetHoldingItemAnimation(false); holder = null; keeper = null;
    }
    void OnDisable() { if (Playing) End(); }
}
