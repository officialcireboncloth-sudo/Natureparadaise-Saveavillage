using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Small rounded low-poly stand-ins for fishing junk that has no world prefab (boot, slipper, fish bone),
/// so they never show up as a grey placeholder cube on the line, in the hand or on the catch card.
/// Built about 1 unit long along +Z; callers scale them.
/// </summary>
public static class JunkModels
{
    static MaterialPropertyBlock block;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    public static bool Has(ItemSO item) => item != null && Kind(item) != null;

    static string Kind(ItemSO item)
    {
        string id = item.Id ?? "";
        if (id.Contains("old_boot")) return "boot";
        if (id.Contains("old_slipper")) return "slipper";
        if (id.Contains("fish_bone")) return "bone";
        return null;
    }

    /// <summary>Adds the model under parent. Returns false when the item has no procedural model.</summary>
    public static bool Build(ItemSO item, Transform parent)
    {
        switch (item != null ? Kind(item) : null)
        {
            case "boot": Boot(parent); return true;
            case "slipper": Slipper(parent); return true;
            case "bone": Bone(parent); return true;
            default: return false;
        }
    }

    static void Boot(Transform p)
    {
        Color leather = new(.36f, .23f, .14f), sole = new(.16f, .12f, .10f), rim = new(.50f, .34f, .20f);
        Part(p, "Sole", PrimitiveType.Capsule, new(0f, .06f, .05f), new(90f, 0f, 0f), new(.38f, .52f, .12f), sole);
        Part(p, "Foot", PrimitiveType.Sphere, new(0f, .20f, .14f), Vector3.zero, new(.34f, .26f, .62f), leather);
        Part(p, "Toe Cap", PrimitiveType.Sphere, new(0f, .17f, .38f), Vector3.zero, new(.30f, .20f, .24f), leather * .85f);
        Part(p, "Shaft", PrimitiveType.Cylinder, new(0f, .46f, -.20f), new(-8f, 0f, 0f), new(.32f, .30f, .32f), leather);
        Part(p, "Collar", PrimitiveType.Cylinder, new(0f, .77f, -.25f), new(-8f, 0f, 0f), new(.36f, .03f, .36f), rim);
        Part(p, "Heel", PrimitiveType.Sphere, new(0f, .10f, -.30f), Vector3.zero, new(.30f, .16f, .22f), sole);
        for (int i = 0; i < 3; i++)
            Part(p, "Lace", PrimitiveType.Capsule, new(0f, .34f + i * .07f, .08f - i * .09f), new(0f, 0f, 90f), new(.025f, .10f, .025f), new(.80f, .74f, .62f));
    }

    static void Slipper(Transform p)
    {
        Color rubber = new(.27f, .50f, .74f), strap = new(.93f, .86f, .48f);
        Part(p, "Sole", PrimitiveType.Capsule, new(0f, .04f, 0f), new(90f, 0f, 0f), new(.40f, .52f, .08f), rubber);
        Part(p, "Footbed", PrimitiveType.Capsule, new(0f, .075f, 0f), new(90f, 0f, 0f), new(.33f, .47f, .03f), rubber * 1.15f);
        Part(p, "Strap Left", PrimitiveType.Capsule, new(-.09f, .12f, .14f), new(0f, -35f, 70f), new(.05f, .16f, .05f), strap);
        Part(p, "Strap Right", PrimitiveType.Capsule, new(.09f, .12f, .14f), new(0f, 35f, -70f), new(.05f, .16f, .05f), strap);
        Part(p, "Toe Post", PrimitiveType.Sphere, new(0f, .10f, .30f), Vector3.zero, new(.06f, .06f, .06f), strap);
    }

    static void Bone(Transform p)
    {
        Color bone = new(.92f, .89f, .80f), dark = new(.20f, .18f, .16f);
        Part(p, "Skull", PrimitiveType.Sphere, new(0f, 0f, .36f), Vector3.zero, new(.16f, .20f, .30f), bone);
        Part(p, "Jaw", PrimitiveType.Sphere, new(0f, -.03f, .50f), Vector3.zero, new(.10f, .10f, .12f), bone);
        Part(p, "Eye L", PrimitiveType.Sphere, new(-.06f, .04f, .40f), Vector3.zero, new(.05f, .05f, .05f), dark);
        Part(p, "Eye R", PrimitiveType.Sphere, new(.06f, .04f, .40f), Vector3.zero, new(.05f, .05f, .05f), dark);
        Part(p, "Spine", PrimitiveType.Capsule, new(0f, 0f, -.02f), new(90f, 0f, 0f), new(.035f, .34f, .035f), bone);
        for (int i = 0; i < 5; i++)
        {
            float z = .20f - i * .10f, h = .15f - i * .015f;
            Part(p, "Rib Top", PrimitiveType.Capsule, new(0f, h * .5f, z), new(-20f, 0f, 0f), new(.022f, h * .5f, .022f), bone);
            Part(p, "Rib Bottom", PrimitiveType.Capsule, new(0f, -h * .5f, z), new(20f, 0f, 0f), new(.022f, h * .5f, .022f), bone);
        }
        Part(p, "Tail Top", PrimitiveType.Capsule, new(0f, .07f, -.42f), new(-60f, 0f, 0f), new(.03f, .09f, .03f), bone);
        Part(p, "Tail Bottom", PrimitiveType.Capsule, new(0f, -.07f, -.42f), new(60f, 0f, 0f), new(.03f, .09f, .03f), bone);
    }

    static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 euler, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        var collider = part.GetComponent<Collider>();
        if (collider != null) { collider.enabled = false; if (Application.isPlaying) Object.Destroy(collider); else Object.DestroyImmediate(collider); }
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        var renderer = part.GetComponent<Renderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        color.a = 1f;
        block ??= new MaterialPropertyBlock();
        block.Clear();
        block.SetColor(BaseColorId, color);
        block.SetColor(ColorId, color);
        renderer.SetPropertyBlock(block);
    }
}
