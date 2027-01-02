using System.Collections.Generic;
using UnityEngine;

/// <summary>Frogs on the bank of a pond: they breathe, hop a little, and leap into the water when the player comes near.</summary>
public sealed class PondFrogs : MonoBehaviour
{
    public GameObject model;
    public float size = 1f, waterHeight;
    public List<Vector3> homes = new();
    [Tooltip("Tengah kolam tiap katak: ke sana ia melompat.")] public List<Vector3> ponds = new();

    sealed class Frog { public Transform body; public Vector3 home, pond, at, from, to; public float next, leap = -1f, length, height, back; public bool dives; }
    readonly List<Frog> frogs = new();
    Transform player;

    void Start()
    {
        if (model == null) return;
        for (int i = 0; i < homes.Count; i++)
        {
            var body = Instantiate(model, transform).transform;
            body.name = "Katak"; body.localScale *= size * (1f + i % 3 * .12f);
            body.SetPositionAndRotation(homes[i], Quaternion.Euler(0f, i * 97f, 0f));
            frogs.Add(new Frog { body = body, home = homes[i], at = homes[i], pond = ponds[i], next = Time.time + Random.Range(1f, 5f) });
        }
    }

    void Update()
    {
        if (player == null) { var found = FindFirstObjectByType<PlayerController>(); if (found == null) return; player = found.transform; }
        float now = Time.time;
        foreach (var frog in frogs)
        {
            if (frog.back > 0f)
            {
                if (now < frog.back || Near(frog.home) < 4f) continue;
                frog.back = 0f; frog.at = frog.home; frog.body.position = frog.home; frog.body.gameObject.SetActive(true); frog.next = now + 2f;
            }
            if (frog.leap >= 0f) { Fly(frog, now); continue; }
            float near = Near(frog.at);
            if (near > 30f) continue;
            if (near < 2.3f)
            {
                Vector3 to = Vector3.MoveTowards(frog.at, new Vector3(frog.pond.x, frog.at.y, frog.pond.z), 2.2f);
                to.y = waterHeight; Leap(frog, to, now, .55f, .5f); frog.dives = true; continue;
            }
            if (now < frog.next) continue;
            frog.next = now + Random.Range(2.5f, 7f);
            Vector2 step = Random.insideUnitCircle * .55f; Vector3 spot = frog.home + new Vector3(step.x, 0f, step.y);
            if ((spot - frog.at).sqrMagnitude > .03f) Leap(frog, spot, now, .2f, .34f);
        }
    }

    float Near(Vector3 p) { p -= player.position; p.y = 0f; return p.magnitude; }

    static void Leap(Frog frog, Vector3 to, float now, float height, float length)
    {
        frog.from = frog.at; frog.to = to; frog.leap = now; frog.height = height; frog.length = length; frog.dives = false;
        Vector3 d = to - frog.at; d.y = 0f; if (d.sqrMagnitude > .001f) frog.body.rotation = Quaternion.LookRotation(d);
    }

    void Fly(Frog frog, float now)
    {
        float t = Mathf.Clamp01((now - frog.leap) / frog.length);
        frog.body.position = Vector3.Lerp(frog.from, frog.to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * frog.height);
        Vector3 e = frog.body.eulerAngles; frog.body.rotation = Quaternion.Euler(-28f * Mathf.Cos(t * Mathf.PI), e.y, 0f);
        if (t < 1f) return;
        frog.leap = -1f; frog.at = frog.to; frog.body.rotation = Quaternion.Euler(0f, e.y, 0f);
        if (!frog.dives) return;
        WaterRipples.Emit(frog.to, .55f); FarmActionEffects.Burst(FarmEffect.FishCast, frog.to, sound: true);
        frog.body.gameObject.SetActive(false); frog.back = now + Random.Range(7f, 13f);
    }
}
