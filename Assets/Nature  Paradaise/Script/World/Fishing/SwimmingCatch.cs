using UnityEngine;

/// <summary>
/// A fish that was put or dropped into water swims about there, near where it was let go, until it is taken out again.
/// On land it does nothing. Sits on the pickup of the fish and moves the whole thing, so the prompt goes along.
/// </summary>
[DisallowMultipleComponent]
public sealed class SwimmingCatch : MonoBehaviour
{
    const float Roam = 3.2f;
    WorldItemPickup pickup; ItemSO item; Transform root, body; Vector3 home; float surface, depth, length, heading, turn, nextTurn, dartUntil, pace, nextLook, beat, tried; bool swims;
    /// <summary>Where it was let go: this is what is saved and shared, so a swimming fish does not count as moved.</summary>
    public Vector3 Home => swims ? home : root != null ? root.position : transform.position;
    public bool Swims => swims;

    public static void Begin(WorldItemPickup pickup, ItemSO item)
    {
        if (pickup == null || item == null || item.category != ItemCategory.Fish || pickup.GetComponent<SwimmingCatch>() != null) return;
        var fish = pickup.gameObject.AddComponent<SwimmingCatch>(); fish.pickup = pickup; fish.item = item;
    }

    static bool Deep(Vector3 p, float need, out float top) { if (!FishingWaterSurface.TrySample(p, out top, out _)) return false; float ground = FishingWaterSurface.GroundHeight(p); return float.IsNegativeInfinity(ground) || top - ground > need; }

    void Update()
    {
        if (!swims) { LookForWater(); return; }
        float dt = Time.deltaTime; if (dt <= 0f || root == null) return; float now = Time.time;
        if (now >= nextTurn)
        {
            nextTurn = now + Random.Range(1f, 3.2f); turn = Random.Range(-80f, 80f); Vector3 back = home - root.position; back.y = 0f;
            if (back.magnitude > Roam) turn = Mathf.DeltaAngle(heading, Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg);
            if (Random.value < .22f) { dartUntil = now + Random.Range(.35f, .7f); WaterRipples.Emit(new Vector3(root.position.x, surface, root.position.z), .3f + length * .2f); }
        }
        pace = Mathf.MoveTowards(pace, (now < dartUntil ? 1.5f : .5f) * Mathf.Lerp(.8f, 1.2f, Mathf.PerlinNoise(now * .3f, heading * .01f)), dt * 2.2f);
        float step = Mathf.Clamp(turn, -110f * dt, 110f * dt); heading += step; turn -= step;
        Vector3 ahead = Quaternion.Euler(0f, heading, 0f) * Vector3.forward, next = root.position + ahead * (pace * dt);
        // Turns round before the bank; the nose never goes onto land.
        if (!Deep(next + ahead * (length * .55f + .25f), depth + .1f, out _)) { Vector3 back = home - root.position; turn = Mathf.DeltaAngle(heading, Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg + Random.Range(-25f, 25f)); nextTurn = now + 1.2f; if (!Deep(next, depth, out _)) next = root.position + (back.sqrMagnitude > .01f ? new Vector3(back.x, 0f, back.z).normalized * (pace * dt) : Vector3.zero); else next = root.position + ahead * (pace * .35f * dt); }
        beat += dt * (5f + pace * 7f); next.y = surface - depth + Mathf.Sin(now * 1.1f) * .02f; root.SetPositionAndRotation(next, Quaternion.Euler(0f, heading, 0f));
        // The whole body bends into the turn and sways with the tail.
        body.localRotation = Quaternion.Euler(0f, Mathf.Sin(beat) * (7f + pace * 3f), Mathf.Clamp(-turn * .12f, -10f, 10f)); body.localPosition = new Vector3(Mathf.Sin(beat + 1f) * length * .03f, body.localPosition.y, 0f);
    }

    void LookForWater()
    {
        if (Time.time < nextLook) return; nextLook = Time.time + .1f; root = pickup.VisualAnchor; var at = root.position;
        bool water = Deep(at, .16f, out surface);
        // Dropped straight from the hands it does not fall by itself; over open water it goes in.
        if (water && at.y > surface + .08f) water = root == pickup.transform && !Physics.Raycast(at, Vector3.down, at.y - surface, ~(1 << 4), QueryTriggerInteraction.Ignore);
        if (!water) { tried += .1f; if (tried > 12f) { enabled = false; } return; }
        swims = true; home = at; float cm = pickup.FishSizeCm > 0f ? pickup.FishSizeCm : 35f; length = FishVisual.DisplayLength(cm * 1.5f, .55f, 1.4f); heading = root.eulerAngles.y + Random.Range(-40f, 40f); depth = .05f;
        if (root.TryGetComponent(out Rigidbody weight)) weight.isKinematic = true; foreach (var solid in root.GetComponentsInChildren<Collider>()) if (!solid.isTrigger) solid.enabled = false;
        foreach (var old in root.GetComponentsInChildren<Renderer>()) old.enabled = false;
        root.rotation = Quaternion.Euler(0f, heading, 0f); var holder = new GameObject("Ikan Berenang").transform; holder.SetParent(root, false); HeldItemVisuals.NormalizeAnchor(holder);
        // Just under the surface, tinted by the water, its own swimming animation running.
        var fish = FishVisual.Create(item, holder, length, true); FishVisual.Submerge(fish, .6f); body = fish.transform; body.localPosition = Vector3.up * ((depth + .035f) / Mathf.Max(.01f, root.lossyScale.y) * root.lossyScale.y);
        pickup.ShownBy(fish.GetComponentInChildren<Renderer>()); FarmActionEffects.Burst(FarmEffect.FishCast, new Vector3(at.x, surface, at.z), sound: false); WaterRipples.Emit(new Vector3(at.x, surface, at.z), .6f);
    }
}
