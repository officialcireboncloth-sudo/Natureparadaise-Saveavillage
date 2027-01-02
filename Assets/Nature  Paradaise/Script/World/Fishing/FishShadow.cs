using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A dark fish silhouette lying on the water surface: how fish under the water read from the top-down camera.
/// One shared mesh, texture and material; the body runs along +Z (head at +Z) and the shape is <c>length</c> long.
/// </summary>
public static class FishShadow
{
    static Mesh mesh;
    static Material material;
    static Texture2D texture;

    public static GameObject Create(Transform parent, float length)
    {
        var go = new GameObject("Fish Shadow");
        if (parent != null) go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = SharedMesh();
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = SharedMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // A bit larger than the fish: a shadow seen through the water spreads, and must read from the game camera.
        go.transform.localScale = new Vector3(length * 1.35f, 1f, length * 1.35f);
        return go;
    }

    // Unit quad in XZ: length 1 along Z, width 0.42 along X, centred.
    static Mesh SharedMesh()
    {
        if (mesh != null) return mesh;
        const float w = 0.25f;
        mesh = new Mesh { name = "Fish Shadow Quad", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[] { new Vector3(-w, 0f, -0.5f), new Vector3(w, 0f, -0.5f), new Vector3(-w, 0f, 0.5f), new Vector3(w, 0f, 0.5f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(0.5f, 0.2f, 1.1f));
        return mesh;
    }

    static Material SharedMaterial()
    {
        if (material != null) return material;
        Shader shader = Resources.Load<Shader>("Shaders/SubmergedFish");
        if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
        material = new Material(shader) { name = "Fish Shadow", hideFlags = HideFlags.DontSave };
        material.SetTexture("_BaseMap", SharedTexture());
        material.SetTexture("_MainTex", SharedTexture());
        material.SetColor("_BaseColor", new Color(0.01f, 0.06f, 0.08f, 1f));
        material.SetColor("_Color", new Color(0.03f, 0.12f, 0.15f, 0.6f));
        material.SetFloat("_Tint", 0f);
        material.SetFloat("_Alpha", 0.8f);
        material.SetFloat("_Unlit", 1f);
        return material;
    }

    // Soft silhouette: rounded body toward the head (v = 1), forked tail at v = 0. u runs across the body.
    static Texture2D SharedTexture()
    {
        if (texture != null) return texture;
        const int W = 48, H = 128;
        texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Fish Shadow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var pixels = new Color32[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float v = (y + 0.5f) / H, u = (x + 0.5f) / W, across = Mathf.Abs(u - 0.5f) * 2f; // 0 centre .. 1 edge
            float alpha = 0f;
            // Body: from v .2 to .98, widest at .62.
            float b = (v - 0.6f) / 0.38f;
            if (Mathf.Abs(b) < 1f)
            {
                float half = Mathf.Sqrt(1f - b * b) * (b < 0f ? Mathf.Lerp(1f, 0.55f, -b) : 1f) * 0.92f;
                alpha = Mathf.Max(alpha, Mathf.Clamp01((half - across) / 0.12f));
            }
            // Tail fork below the body.
            if (v < 0.27f)
            {
                float t = (0.27f - v) / 0.27f;
                float outer = 0.18f + t * 0.75f, notch = t > 0.45f ? (t - 0.45f) * 0.9f : 0f;
                float inTail = Mathf.Clamp01((outer - across) / 0.1f) * Mathf.Clamp01((across - notch) / 0.08f);
                alpha = Mathf.Max(alpha, inTail * Mathf.Clamp01((v - 0.01f) / 0.04f));
            }
            // Darker spine, softer rim.
            alpha *= Mathf.Lerp(1f, 0.75f, across);
            pixels[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
