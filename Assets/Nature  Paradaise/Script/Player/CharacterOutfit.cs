using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>What one figure wears now: a piece in each place, in the chosen colours and build.</summary>
[DefaultExecutionOrder(1300)]
public sealed class CharacterOutfit : MonoBehaviour
{
    public const string Name = "Karakter";
    static readonly int Painting = Shader.PropertyToID("_TextureSample"), Tone = Shader.PropertyToID("_Tone"), Tint = Shader.PropertyToID("_Color"), Recolor = Shader.PropertyToID("_Recolor");

    sealed class Place { public SkinnedMeshRenderer skin; public Material material; public Mesh mesh; public CharacterParts.Part part; public CharacterParts.Shape shape; public long hiding = -1; public string file; }
    readonly Place[] places = new Place[8]; Transform[] bones; CharacterParts parts; string build;
    /// <summary>For screens that stop the clock.</summary>
    [NonSerialized] public bool whilePaused;
    public CharacterParts Parts => parts;
    public SkinnedMeshRenderer Body { get; private set; }
    public SkinnedMeshRenderer this[CharacterSlot slot] => places[(int)slot]?.skin;
    public string Worn(CharacterSlot slot) => places[(int)slot]?.part?.shape;

    public void Begin(CharacterParts from, SkinnedMeshRenderer body)
    {
        parts = from; Body = body; bones = new Transform[parts.bones.Length];
        foreach (var bone in body.bones) { int i = bone == null ? -1 : Array.IndexOf(parts.bones, bone.name); if (i >= 0) bones[i] = bone; }
        int top = Array.IndexOf(parts.bones, "mixamorig:Head"); head = bones[top]; ahead = parts.binds[top].MultiplyVector(Vector3.down).normalized;
        for (int i = 0; i < places.Length; i++)
        {
            var slot = (CharacterSlot)i; bool face = slot is CharacterSlot.Eyes or CharacterSlot.Brows; var go = new GameObject(slot.ToString()) { layer = gameObject.layer }; go.transform.SetParent(transform, false);
            go.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation); go.transform.localScale = body.transform.localScale;
            var skin = go.AddComponent<SkinnedMeshRenderer>(); skin.bones = bones; skin.rootBone = body.rootBone; skin.shadowCastingMode = face ? ShadowCastingMode.Off : ShadowCastingMode.On; skin.enabled = false;
            var m = new Material(parts.template) { name = "Karakter " + slot }; m.SetFloat(Recolor, slot is CharacterSlot.Hair or CharacterSlot.Brows ? 2 : slot == CharacterSlot.Eyes ? 0 : 1); m.SetFloat("_SkinEnabled", slot == CharacterSlot.Body ? 1 : 0);
            if (face) { m.SetFloat("_Cutoff", .42f); m.SetFloat("_CastShadowStrength", .12f); m.SetFloat("_ShadeStrength", .12f); m.renderQueue = slot == CharacterSlot.Brows ? 2002 : 2001; foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormalsOnly" }) m.SetShaderPassEnabled(pass, false); }
            skin.sharedMaterial = m; places[i] = new Place { skin = skin, material = m };
        }
    }

    Animator rig; AnimatorCullingMode culling;
    /// <summary>With its own skin hidden Unity takes the figure for out of sight and would stop moving the bones.</summary>
    public void Drive(Animator animator) { rig = animator; if (rig == null) return; culling = rig.cullingMode; rig.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
    public void Leave() { if (rig != null) rig.cullingMode = culling; rig = null; }

    float stretched = 1;
    /// <summary>How tall the whole figure stands, over its own size.</summary>
    public void Stretch(Transform figure, float scale) { if (figure == null) return; figure.localScale *= scale / stretched; stretched = scale; }

    /// <summary>Puts on what was chosen. Only what changed is made anew.</summary>
    public void Dress(CharacterLook look)
    {
        CharacterParts.Part Pick(CharacterSlot slot, int n) { var all = parts.Options(slot); return all.Length == 0 || n < 0 ? null : all[Mathf.Min(n, all.Length - 1)]; }
        var chosen = new[] { Pick(CharacterSlot.Body, 0), Pick(CharacterSlot.Eyes, look.eyes), Pick(CharacterSlot.Brows, look.brows), Pick(CharacterSlot.Hair, look.hair - 1), Pick(CharacterSlot.Top, look.top), Pick(CharacterSlot.Bottom, look.bottom), Pick(CharacterSlot.Shoes, look.shoes - 1), Pick(CharacterSlot.Bag, look.bag - 1) };
        long on = 0; foreach (var part in chosen) if (part != null && part.bit >= 0) on |= 1L << part.bit;
        string now = $"{look.weight:0.00} {look.muscle:0.00} {look.shoulders:0.00} {look.hips:0.00} {look.chest:0.00} {look.chestLift:0.00} {look.seat:0.00} {look.seatLift:0.00} {look.headShape}"; bool reshaped = now != build; build = now;
        for (int i = 0; i < places.Length; i++)
        {
            var place = places[i]; var part = chosen[i]; var slot = (CharacterSlot)i; place.skin.enabled = part != null; if (part == null) { place.part = null; continue; } string file = parts.ShapeWith(part, chosen[(int)CharacterSlot.Top]);
            if (place.part != part || place.file != file)
            {
                if (place.part == null || place.file != file || place.mesh == null) { place.shape = parts.Points(file); Fresh(place, slot); place.file = file; place.hiding = -1; Mould(place, slot, look); }
                else if (reshaped) Mould(place, slot, look);
                place.part = part; place.material.SetTexture(Painting, parts.Picture(part)); place.material.SetColor(Tone, part.tone);
            }
            else if (reshaped) Mould(place, slot, look);
            long hiding = place.shape.hidden == null ? 0 : on; if (place.hiding != hiding) { place.hiding = hiding; place.mesh.SetTriangles(Seen(place.shape, hiding), 0, false); }
            var color = slot switch { CharacterSlot.Body => look.skinColor, CharacterSlot.Hair => look.hairColor, CharacterSlot.Brows => Color.Lerp(look.hairColor, new Color(.10f, .07f, .06f), .35f), CharacterSlot.Top => look.topColor, CharacterSlot.Bottom => look.bottomColor, CharacterSlot.Shoes => look.shoesColor, CharacterSlot.Bag => look.bagColor, _ => Color.white };
            place.material.SetColor(Tint, color.a < .5f ? part.tone : color);
        }
    }

    void Fresh(Place place, CharacterSlot slot)
    {
        if (place.mesh != null) Destroy(place.mesh); var s = place.shape; var mesh = place.mesh = new Mesh { name = "Karakter " + slot }; mesh.vertices = s.points; mesh.normals = s.normals; mesh.uv = s.uv; mesh.boneWeights = s.weights; mesh.bindposes = parts.binds;
        // Where a point lies at rest: the grain in the shader sticks to the cloth. Hair keeps its place on the head.
        var extra = new System.Collections.Generic.List<Vector4>(s.points.Length); foreach (var p in s.points) extra.Add(new Vector4(0, p.x, p.y, p.z));
        mesh.SetUVs(1, extra);
        place.skin.sharedMesh = mesh; place.skin.localBounds = Body.localBounds;
    }

    int[] Seen(CharacterParts.Shape s, long on)
    {
        int n = s.triangles.Length / 3, k = 0; var list = new int[s.triangles.Length]; int b = parts.mirrored ? 2 : 1, c = 3 - b;
        for (int i = 0; i < n; i++) { if (s.hidden != null && (s.hidden[i] & on) != 0) continue; list[k++] = s.triangles[i * 3]; list[k++] = s.triangles[i * 3 + b]; list[k++] = s.triangles[i * 3 + c]; }
        Array.Resize(ref list, k); return list;
    }

    Transform head; Vector3 ahead; Quaternion bent, own; float lift;
    /// <summary>The game looks down from high above: whoever faces the camera lifts the head a little, so the face shows.</summary>
    void LateUpdate()
    {
        if (whilePaused || head == null) return; var main = Camera.main; if (main == null) return;
        if (head.localRotation == bent) head.localRotation = own; own = head.localRotation;
        var up = transform.up; var to = main.transform.position - head.position; var face = head.TransformDirection(ahead); float steep = Mathf.Asin(Mathf.Clamp(Vector3.Dot(to.normalized, up), -1, 1)) * Mathf.Rad2Deg, now = Mathf.Asin(Mathf.Clamp(Vector3.Dot(face, up), -1, 1)) * Mathf.Rad2Deg;
        float seen = Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(face, up).normalized, Vector3.ProjectOnPlane(to, up).normalized) * 1.4f + .2f), goal = steep < 20 ? 0 : Mathf.Clamp(Mathf.Min(steep * .5f, 20f) - now, 0, 30f) * seen;
        lift = Mathf.Lerp(lift, goal, 1 - Mathf.Exp(-8f * Time.deltaTime)); if (lift > .05f) head.rotation = Quaternion.AngleAxis(-lift, Vector3.Cross(up, face).normalized) * head.rotation; bent = head.localRotation;
    }

    void Mould(Place place, CharacterSlot slot, CharacterLook look)
    {
        bool face = slot is CharacterSlot.Body or CharacterSlot.Eyes or CharacterSlot.Brows; place.mesh.vertices = parts.Build(place.shape, look, face);
        if (slot == CharacterSlot.Body) place.mesh.normals = CharacterFaces.Turned(place.shape, place.mesh.vertices);
    }

    void OnDestroy() { foreach (var place in places) { if (place == null) continue; if (place.mesh != null) Destroy(place.mesh); if (place.material != null) Destroy(place.material); } }
}
