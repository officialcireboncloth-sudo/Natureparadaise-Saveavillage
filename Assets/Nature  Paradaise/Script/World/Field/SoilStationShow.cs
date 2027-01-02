using System;
using System.Collections;
using UnityEngine;

/// <summary>The soil station at work: the lid opens, the bag flies out of the farmer's hands and is emptied into the funnel, the gears turn,
/// the jar fills with green and the hand of the dial climbs. Between times the dial shows how the fields are.</summary>
[DisallowMultipleComponent]
public sealed class SoilStationShow : MonoBehaviour
{
    public Transform body, lid, needle, gear, pinion, juice, funnel, chimney, place;
    public GameObject bag;
    public Renderer lamp;
    public ParticleSystem bits;
    public AudioClip open, pour, turn, done;
    static readonly Color Leaf = new(.50f, .78f, .33f), Fresh = new(.72f, .90f, .42f), Gold = new(1f, .84f, .38f), Steam = new(1f, .99f, .95f);
    /// <summary>Colour of the grains of each of the five bags.</summary>
    static readonly Color[] Grain = { new(.76f, .54f, .33f), new(.60f, .66f, .30f), new(.80f, .60f, .90f), new(.52f, .76f, .95f), new(1f, .86f, .42f) };
    public const float Low = -112f, High = 112f;
    public bool Playing { get; private set; }
    AudioSource sound; MaterialPropertyBlock paint; float shown = -1f, nextLook; GameObject held; PlayerController holder; object keeper;

    void Update()
    {
        // Told every frame that it stands, the body comes to rest instead of running on the spot.
        if (Playing && holder != null && keeper != null) holder.MoveForInteraction(keeper, Vector3.zero);
        if (Playing || Time.time < nextLook) return; nextLook = Time.time + 1f;
        float sum = 0f, worst = 1f; int n = 0;
        foreach (var f in FieldArea.ActiveAreas) if (f != null && f.UsesFieldSoil) { float part = f.SoilSnapshot.Percent / 100f; sum += part; if (!f.SoilSnapshot.IsRestoring) worst = Mathf.Min(worst, part); n++; }
        if (n > 0) Dial(sum / n, SoilScannerUI.Tone(worst));
    }

    void Dial(float part, Color light)
    {
        shown = part; if (needle != null) needle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(Low, High, part)); Light(light);
    }
    void Light(Color c)
    {
        if (lamp == null) return; paint ??= new MaterialPropertyBlock(); paint.SetColor("_BaseColor", c); lamp.SetPropertyBlock(paint);
    }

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

        // The lid opens and the bag goes up in a bow.
        float seen = shown; Sound(open, .7f); for (float t = 0f; t < .42f; t += Time.deltaTime) { Lid(Spring(t / .4f)); sack.position = Hands(); Dial(Mathf.Lerp(seen, from, Soft(t / .4f)), SoilScannerUI.Tone(from)); yield return null; } Lid(1f);
        Vector3 start = Hands(), over = funnel.position + Vector3.up * .52f + (farmer.transform.position - transform.position).normalized * .16f; farmer.SetHoldingItemAnimation(false); farmer.PlayPickUpWaistAnimation();
        Vector3 axis = Vector3.Cross(Vector3.up, funnel.position - start).normalized; Quaternion up = Quaternion.Euler(0f, face, 0f), over_ = Quaternion.AngleAxis(128f, axis) * up;
        for (float t = 0f; t < .6f; t += Time.deltaTime) { float k = Soft(t / .6f); sack.SetPositionAndRotation(Vector3.Lerp(start, over, k) + Vector3.up * .5f * Mathf.Sin(k * Mathf.PI), Quaternion.Slerp(up, over_, Soft((k - .45f) / .55f))); yield return null; }

        // Poured out, with a shake now and then.
        Sound(pour, .85f); float next = 0f;
        for (float t = 0f; t < 1.25f; t += Time.deltaTime)
        {
            float shake = Mathf.Sin(t * 26f) * .025f; sack.SetPositionAndRotation(over + Vector3.up * shake, Quaternion.AngleAxis(Mathf.Sin(t * 26f) * 5f, axis) * over_); sack.localScale = new Vector3(1f - t * .22f, 1f, 1f - t * .22f);
            for (; next < t && t < 1.1f; next += .016f) { Vector3 mouth = sack.TransformPoint(0f, .44f, 0f); Throw(mouth + new Vector3(R(), 0f, R()) * .05f, (funnel.position - mouth) * 2.4f + new Vector3(R(), R(), R()) * .22f, Color.Lerp(Grain[level - 1], Fresh, level > 3 && R() > .2f ? .7f : R() > .6f ? .25f : 0f), .085f + .03f * (R() + 1f), .36f); }
            Wobble(t * 20f, .012f); yield return null;
        }
        for (int i = 0; i < 9; i++) Throw(sack.position, new Vector3(R(), .5f + R() * .5f, R()) * 1.3f, Steam, .13f + .05f * R(), .45f); Destroy(held); held = null; farmer.FaceTowardsInteraction(transform.position);

        // The lid falls shut and the machine works.
        for (float t = 0f; t < .24f; t += Time.deltaTime) { float k = t / .24f; Lid(1f - k * k); yield return null; } Lid(0f); Sound(open, .35f); Sound(turn, .9f); next = 0f;
        for (float t = 0f; t < 1.9f; t += Time.deltaTime)
        {
            float k = t / 1.9f, pace = Mathf.Sin(k * Mathf.PI); gear.Rotate(0f, 0f, 420f * pace * Time.deltaTime, Space.Self); pinion.Rotate(0f, 0f, -640f * pace * Time.deltaTime, Space.Self); Juice(Soft(k * 1.1f));
            Dial(Mathf.Lerp(from, to, Soft(k)) + Mathf.Sin(t * 31f) * .012f * pace, Color.Lerp(SoilScannerUI.Tone(from), SoilScannerUI.Tone(to), k)); Wobble(t * 24f, .022f * pace);
            for (; next < t; next += .11f) Throw(chimney.position, new Vector3(R() * .18f, .85f, R() * .18f), Color.Lerp(Steam, Fresh, k * .6f), .19f + .07f * R(), .9f);
            yield return null;
        }
        body.localScale = Vector3.one; Dial(to, Leaf); Sound(done, .8f);
        for (int i = 0; i < 34; i++) { float a = i * 2.4f; Throw(funnel.position + Vector3.up * .25f, new Vector3(Mathf.Cos(a) * (.7f + R() * .4f), 1.9f + R() * .7f, Mathf.Sin(a) * (.7f + R() * .4f)), i % 3 == 0 ? Gold : i % 3 == 1 ? Leaf : Fresh, .07f + .03f * R(), .85f + R() * .2f); }
        for (float t = 0f; t < .95f; t += Time.deltaTime) { float hop = Mathf.Exp(-t * 6f) * Mathf.Sin(t * 22f) * .07f; body.localScale = new Vector3(1f - hop, 1f + hop, 1f - hop); Juice(1f - Soft((t - .3f) / .6f)); yield return null; }
        End(); finished?.Invoke();
    }

    void Lid(float k) { if (lid != null) lid.localRotation = Quaternion.Euler(-108f * k, 0f, 0f); }
    void Juice(float k) { if (juice != null) { juice.gameObject.SetActive(k > .01f); juice.localScale = new Vector3(1f, Mathf.Max(.01f, k), 1f); } }
    void Wobble(float phase, float much) { if (body != null) { float s = Mathf.Sin(phase) * much; body.localScale = new Vector3(1f - s * .6f, 1f + s, 1f - s * .6f); } }

    void End()
    {
        Playing = false; TopDownCameraFollow.Near = 0f; if (held != null) Destroy(held); held = null; if (body != null) body.localScale = Vector3.one; Lid(0f); Juice(0f); nextLook = 0f;
        if (holder != null) holder.SetHoldingItemAnimation(false); holder = null; keeper = null;
    }
    void OnDisable() { if (Playing) End(); }
}
