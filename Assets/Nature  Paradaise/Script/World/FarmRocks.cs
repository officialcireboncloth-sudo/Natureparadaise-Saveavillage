using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Breakable rocks at fixed places, in the look of the wild island's rocks. They are made when the game starts.</summary>
public sealed class FarmRocks : MonoBehaviour
{
    [Serializable] public struct Spot { public Vector3 at; public float width, turn; }
    public string id = "pulau-ladang-batu";
    public List<Spot> rocks = new();
    [Tooltip("Bahan batu; kosong = bahan batu asli.")] public Material rockLook;

    void Start()
    {
        var plan = Resources.Load<WildRockPlan>(WildRockPlan.ResourcePath);
        if (plan == null || plan.models.Count == 0) return;
        for (int i = 0; i < rocks.Count; i++)
        {
            var spot = rocks[i]; var model = plan.models[i * 7 % plan.models.Count];
            if (model.mesh == null) continue;
            var go = new GameObject("Batu Ladang " + (i + 1)); go.SetActive(false); go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(spot.at, Quaternion.Euler(0f, spot.turn, 0f));
            var look = new GameObject("Rupa", typeof(MeshFilter), typeof(MeshRenderer)).transform; look.SetParent(go.transform, false);
            look.localScale = Vector3.one * spot.width;
            look.localPosition = -Vector3.Scale(new Vector3(model.box.center.x, model.box.min.y, model.box.center.z), look.localScale);
            look.GetComponent<MeshFilter>().sharedMesh = model.mesh; look.GetComponent<MeshRenderer>().sharedMaterial = rockLook != null ? rockLook : model.material;
            Vector3 size = model.box.size * spot.width;
            var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(size.x * .86f, size.y, size.z * .86f); box.center = Vector3.up * size.y * .5f;
            WorldGatherable.CreateRock(go, id + ":" + i, spot.width < 1f ? GatherableRockSize.Small : spot.width < 1.35f ? GatherableRockSize.Medium : GatherableRockSize.Large, look, size.y + .35f);
            go.SetActive(true);
        }
    }
}
