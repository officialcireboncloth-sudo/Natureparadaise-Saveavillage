using UnityEngine;

/// <summary>What was just picked comes up out of the plant, shows its best side to the camera and goes to the farmer.</summary>
public sealed class HarvestShow : MonoBehaviour
{
    const float Rise = .34f, Hold = .5f, Away = .28f, High = .95f, Wide = .52f;
    Transform farmer; Vector3 from; float age, full;

    public static void Begin(ItemSO item, Vector3 at, Transform farmer)
    {
        if (item == null || item.worldPrefab == null || farmer == null || !Application.isPlaying) return;
        var show = new GameObject("Hasil Panen").AddComponent<HarvestShow>(); show.transform.position = at; show.from = at; show.farmer = farmer; var model = Instantiate(item.worldPrefab, show.transform);
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false; foreach (var l in model.GetComponentsInChildren<LODGroup>()) l.ForceLOD(0);
        Bounds box = default; bool any = false; foreach (var r in model.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (!any) box = r.bounds; else box.Encapsulate(r.bounds); any = true; }
        if (!any) { Destroy(show.gameObject); return; }
        model.transform.position -= box.center - at; show.full = Wide / Mathf.Max(.05f, box.size.x, box.size.y, box.size.z); show.Update();
    }

    void Update()
    {
        age += Time.deltaTime; if (farmer == null || age > Rise + Hold + Away) { Destroy(gameObject); return; }
        float up = Mathf.Clamp01(age / Rise), go = Mathf.Clamp01((age - Rise - Hold) / Away); float spring = 1 + 1.7f * Mathf.Pow(up - 1, 3) + .7f * Mathf.Pow(up - 1, 2) * 1f; go *= go;
        Vector3 top = from + Vector3.up * (High * spring + Mathf.Sin(age * 5) * .015f); transform.position = Vector3.Lerp(top, farmer.position + Vector3.up * 1f, go); transform.localScale = Vector3.one * (full * Mathf.Max(.02f, Mathf.Min(1, up * 1.15f)) * (1 - go * .85f)); Face(transform, true);
    }

    /// <summary>Turns the front of a plant or fruit (its -Z) to the camera; tilted only for things in the air.</summary>
    public static void Face(Transform thing, bool tilt = false)
    {
        var eye = Camera.main; if (eye == null) return; Vector3 to = eye.orthographic ? -eye.transform.forward : eye.transform.position - thing.position; if (!tilt) to.y = 0; else to.y *= .55f; if (to.sqrMagnitude > .0001f) thing.rotation = Quaternion.LookRotation(-to, Vector3.up);
    }
    /// <summary>Picked fruit and flowers put down somewhere lie with their best side to the camera.</summary>
    public static void FaceIfGrown(ItemSO item, Transform visual) { if (item == null || item.worldPrefab == null) return; var r = item.worldPrefab.GetComponentInChildren<Renderer>(); if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader.name == "Nature Paradise/Crop") Face(visual); }
}
