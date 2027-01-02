using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ikon peta yang digambar dengan kode (tanpa file gambar): pin tujuan berbentuk tetes dengan tepi putih dan
/// bayangan, panah navigasi pemain dua warna, dan cincin denyut. Semua anti-aliased lewat supersampling dan
/// dibuat sekali per warna, jadi tajam di minimap maupun peta besar.
/// </summary>
public static class MapIconSprites
{
    const int Samples = 4;
    static readonly Dictionary<(Color32, Color32, bool), Sprite> Pins = new();
    static readonly Dictionary<Color32, Sprite> Arrows = new();
    static Sprite ring;

    // ---------- Pin ----------
    const int PinW = 96, PinH = 132;
    static readonly Vector2 PinCentre = new(48f, 86f);
    const float PinRadius = 31f;
    static readonly Vector2 PinTip = new(48f, 10f);

    /// <summary>Pin tujuan; pivot di ujung bawah, jadi posisi RectTransform = titik yang ditandai.</summary>
    public static Sprite Pin(Color color) => Pin(color, Color.white, true);

    /// <summary>Pin with its own rim colour; without the dot the head is left free for an icon or letter.</summary>
    public static Sprite Pin(Color color, Color rim, bool dot)
    {
        var key = ((Color32)color, (Color32)rim, dot);
        if (Pins.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        var pixels = new Color[PinW * PinH];
        float[] shadow = Coverage(PinW, PinH, p => InPin(p + new Vector2(0f, 3f), PinRadius + 5f, 7f));
        Blur(shadow, PinW, PinH, 3);
        float[] outline = Coverage(PinW, PinH, p => InPin(p, PinRadius + 4.5f, 5.5f));
        float[] fill = Coverage(PinW, PinH, p => InPin(p, PinRadius, 0f));
        float[] dotCover = dot ? Coverage(PinW, PinH, p => (p - PinCentre).sqrMagnitude <= 12.5f * 12.5f) : new float[PinW * PinH];
        Color dark = Color.Lerp(color, Color.black, 0.28f);
        for (int y = 0; y < PinH; y++)
        for (int x = 0; x < PinW; x++)
        {
            int i = y * PinW + x;
            // Soft vertical shading: lighter at the top of the head.
            Color body = Color.Lerp(dark, Color.Lerp(color, Color.white, 0.12f), Mathf.InverseLerp(20f, 112f, y));
            Color c = new(0f, 0f, 0f, shadow[i] * 0.38f);
            c = Over(c, rim, outline[i]);
            c = Over(c, body, fill[i]);
            c = Over(c, Color.white, dotCover[i]);
            pixels[i] = c;
        }
        Sprite sprite = Make("MapPin", pixels, PinW, PinH, new Vector2(0.5f, (PinTip.y - 5.5f) / PinH));
        Pins[key] = sprite;
        return sprite;
    }

    /// <summary>Lebar/tinggi pin sprite, untuk mengatur ukuran RectTransform.</summary>
    public static float PinAspect => PinH / (float)PinW;
    /// <summary>Centre of the round head, as a fraction of the sprite height.</summary>
    public static float PinHeadCentre => PinCentre.y / PinH;
    /// <summary>Head diameter as a fraction of the sprite width.</summary>
    public static float PinHeadWidth => 2f * PinRadius / PinW;

    static bool InPin(Vector2 p, float radius, float tipDrop)
    {
        Vector2 c = PinCentre;
        if ((p - c).sqrMagnitude <= radius * radius) return true;
        Vector2 tip = PinTip - new Vector2(0f, tipDrop);
        Vector2 toCentre = c - tip;
        float length = toCentre.magnitude;
        if (length <= radius) return false;
        float angle = Mathf.Asin(radius / length);
        float reach = Mathf.Sqrt(length * length - radius * radius);
        Vector2 dir = toCentre / length;
        Vector2 a = tip + Rotate(dir, angle) * reach;
        Vector2 b = tip + Rotate(dir, -angle) * reach;
        return InTriangle(p, tip, a, b);
    }

    // ---------- Player arrow ----------
    const int ArrowSize = 112;
    static readonly Vector2[] ArrowShape = { new(0f, 1f), new(0.74f, -0.78f), new(0f, -0.36f), new(-0.74f, -0.78f) };

    /// <summary>Panah navigasi pemain menghadap ke atas; pivot di tengah.</summary>
    public static Sprite PlayerArrow(Color color)
    {
        Color32 key = color;
        if (Arrows.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        float half = ArrowSize * 0.5f;
        Vector2 ToUnit(Vector2 p) => (p - new Vector2(half, half + 4f)) / (half * 0.72f);
        var pixels = new Color[ArrowSize * ArrowSize];
        float[] shadow = Coverage(ArrowSize, ArrowSize, p => InPolygon(ToUnit(p + new Vector2(0f, 4f)) / 1.3f, ArrowShape));
        Blur(shadow, ArrowSize, ArrowSize, 3);
        float[] outline = Coverage(ArrowSize, ArrowSize, p => InPolygon(ToUnit(p) / 1.24f, ArrowShape));
        float[] fill = Coverage(ArrowSize, ArrowSize, p => InPolygon(ToUnit(p), ArrowShape));
        Color light = Color.Lerp(color, Color.white, 0.3f);
        Color dark = Color.Lerp(color, Color.black, 0.18f);
        for (int y = 0; y < ArrowSize; y++)
        for (int x = 0; x < ArrowSize; x++)
        {
            int i = y * ArrowSize + x;
            // Two-tone faces give the flat arrow a slight folded, 3D look.
            Color body = x + 0.5f < half ? light : dark;
            Color c = new(0f, 0f, 0f, shadow[i] * 0.45f);
            c = Over(c, Color.white, outline[i]);
            c = Over(c, body, fill[i]);
            pixels[i] = c;
        }
        Sprite sprite = Make("PlayerArrow", pixels, ArrowSize, ArrowSize, new Vector2(0.5f, 0.5f));
        Arrows[key] = sprite;
        return sprite;
    }

    // ---------- Pulse ring ----------
    public static Sprite Ring()
    {
        if (ring != null) return ring;
        const int size = 96;
        var pixels = new Color[size * size];
        Vector2 centre = new(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = (new Vector2(x + 0.5f, y + 0.5f) - centre).magnitude;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 40f) / 5f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        }
        ring = Make("PulseRing", pixels, size, size, new Vector2(0.5f, 0.5f));
        return ring;
    }

    static Sprite disc;

    /// <summary>A smooth (anti-aliased) white filled circle, tinted by the Image colour.</summary>
    public static Sprite Disc()
    {
        if (disc != null) return disc;
        const int size = 128;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude;
            pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - 1f - d + 0.5f));
        }
        disc = Make("Disc", pixels, size, size, new Vector2(0.5f, 0.5f));
        return disc;
    }

    static Sprite wave;
    static readonly Sprite[] clouds = new Sprite[3];

    /// <summary>A small white wave crest stroke, like the hand-drawn ripples on a painted sea.</summary>
    public static Sprite Wave()
    {
        if (wave != null) return wave;
        const int w = 72, h = 24;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            // A gentle S-curve that fades out at both ends.
            float u = (x + 0.5f) / w;
            float curve = h * 0.5f + Mathf.Sin(u * Mathf.PI * 2f - 0.6f) * 5f;
            float distance = Mathf.Abs(y + 0.5f - curve);
            float thickness = 2.4f * Mathf.Sin(u * Mathf.PI);
            float a = Mathf.Clamp01(thickness + 0.6f - distance);
            pixels[y * w + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        }
        wave = Make("SeaWave", pixels, w, h, new Vector2(0.5f, 0.5f));
        return wave;
    }

    /// <summary>A soft cartoon cloud (three shapes) with a light blue underside and a faint shadow.</summary>
    public static Sprite Cloud(int variant)
    {
        variant = Mathf.Abs(variant) % clouds.Length;
        if (clouds[variant] != null) return clouds[variant];
        const int w = 256, h = 128;
        var random = new System.Random(17 + variant * 31);
        var puffs = new List<Vector3>();
        int count = 5 + variant;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            float radius = Mathf.Lerp(20f, 34f, Mathf.Sin(t * Mathf.PI)) + (float)random.NextDouble() * 8f;
            puffs.Add(new Vector3(Mathf.Lerp(52f, 204f, t) + (float)random.NextDouble() * 8f - 4f,
                46f + Mathf.Sin(t * Mathf.PI) * 14f + (float)random.NextDouble() * 8f, radius));
        }
        bool Inside(Vector2 p, Vector2 shift)
        {
            if (p.y - shift.y < 34f) return false; // flat bottom
            foreach (Vector3 puff in puffs)
                if ((p - shift - (Vector2)puff).sqrMagnitude < puff.z * puff.z) return true;
            return false;
        }
        float[] body = Coverage(w, h, p => Inside(p, Vector2.zero));
        float[] shadow = Coverage(w, h, p => Inside(p, new Vector2(4f, -6f)));
        Blur(shadow, w, h, 6);
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            Color colour = new(0.1f, 0.25f, 0.4f, shadow[i] * 0.22f);
            Color fill = Color.Lerp(new Color(0.82f, 0.9f, 0.97f, 1f), Color.white, Mathf.InverseLerp(34f, 70f, y));
            colour = Over(colour, fill, body[i]);
            pixels[i] = colour;
        }
        clouds[variant] = Make($"Cloud{variant}", pixels, w, h, new Vector2(0.5f, 0.5f));
        return clouds[variant];
    }

    // ---------- helpers ----------
    static float[] Coverage(int w, int h, System.Func<Vector2, bool> inside)
    {
        var result = new float[w * h];
        const float step = 1f / Samples;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int hits = 0;
            for (int sy = 0; sy < Samples; sy++)
            for (int sx = 0; sx < Samples; sx++)
                if (inside(new Vector2(x + (sx + 0.5f) * step, y + (sy + 0.5f) * step))) hits++;
            result[y * w + x] = hits / (float)(Samples * Samples);
        }
        return result;
    }

    static void Blur(float[] values, int w, int h, int radius)
    {
        var temp = new float[values.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0f; int n = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int xx = x + k;
                    if (xx < 0 || xx >= w) continue;
                    sum += values[y * w + xx]; n++;
                }
                temp[y * w + x] = sum / n;
            }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0f; int n = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int yy = y + k;
                    if (yy < 0 || yy >= h) continue;
                    sum += temp[yy * w + x]; n++;
                }
                values[y * w + x] = sum / n;
            }
        }
    }

    static Color Over(Color under, Color top, float coverage)
    {
        float a = coverage * top.a;
        float outA = a + under.a * (1f - a);
        if (outA <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
        Color rgb = (top * a + under * under.a * (1f - a)) / outA;
        rgb.a = outA;
        return rgb;
    }

    static Sprite Make(string name, Color[] pixels, int w, int h, Vector2 pivot)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = name,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels(pixels);
        texture.Apply(true, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), pivot, 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    static Vector2 Rotate(Vector2 v, float radians)
    {
        float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
        return !(negative && positive);
    }

    static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

    static bool InPolygon(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        return inside;
    }
}

/// <summary>Cincin yang membesar dan memudar berulang, di bawah pin tujuan.</summary>
public sealed class MapPulse : MonoBehaviour
{
    public float period = 1.6f;
    public float maxScale = 1.6f;
    UnityEngine.UI.Graphic graphic;
    Color baseColor;

    void Awake()
    {
        graphic = GetComponent<UnityEngine.UI.Graphic>();
        if (graphic != null) baseColor = graphic.color;
    }

    void Update()
    {
        float t = Mathf.Repeat(Time.unscaledTime / period, 1f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.35f, maxScale, 1f - (1f - t) * (1f - t));
        if (graphic != null) graphic.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
    }
}

/// <summary>Lets a map cloud drift slowly back and forth.</summary>
public sealed class MapCloudDrift : MonoBehaviour
{
    Vector2 home;
    float phase, speed;

    void Start()
    {
        home = ((RectTransform)transform).anchoredPosition;
        phase = Random.value * 10f;
        speed = 0.05f + Random.value * 0.05f;
    }

    void Update()
    {
        ((RectTransform)transform).anchoredPosition =
            home + new Vector2(Mathf.Sin(Time.unscaledTime * speed + phase) * 18f, 0f);
    }
}
