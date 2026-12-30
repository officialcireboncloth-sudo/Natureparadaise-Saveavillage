using UnityEngine;

/// <summary>The shapes of the hunting display, painted in code at high resolution: smooth edges at any size, no files.</summary>
public static class HuntArt
{
    static Sprite pill, dot, petal, disc, hoop;

    /// <summary>paint gets a point in units from the middle and returns white shade (x) and opacity (y).</summary>
    static Texture2D Paint(int width, int height, float unit, System.Func<Vector2, Vector2> paint, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = wrap, anisoLevel = 4 };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Vector2 v = paint(new Vector2(x + .5f - width * .5f, y + .5f - height * .5f) / unit);
                byte shade = (byte)(Mathf.Clamp01(v.x) * 255f);
                pixels[y * width + x] = new Color32(shade, shade, shade, (byte)(Mathf.Clamp01(v.y) * 255f));
            }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    static Sprite Sprite(Texture2D t, float border = 0f) =>
        UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);

    // Soft edge one pixel wide; distance in units, unit = pixels to a unit.
    static float Edge(float distance, float unit) => Mathf.Clamp01(.5f - distance * unit);
    static float Box(Vector2 p, Vector2 half, float round)
    {
        Vector2 d = new(Mathf.Abs(p.x) - half.x + round, Mathf.Abs(p.y) - half.y + round);
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
    }
    public static Sprite Pill => pill != null ? pill : pill = Sprite(Paint(96, 64, 1f, p => new Vector2(1f, Edge(Box(p, new Vector2(48f, 32f), 32f), 1f))), 31f);
    /// <summary>White with a soft dark halo, so that it shows on grass, sand and snow.</summary>
    static Vector2 Halo(float distance, float unit, float reach)
    {
        float white = Edge(distance, unit), dark = .42f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(0f, distance) / reach), 2f), alpha = Mathf.Max(white, dark);
        return new Vector2(alpha > 0f ? white / alpha : 0f, alpha);
    }
    public static Sprite Dot => dot != null ? dot : dot = Sprite(Paint(64, 64, 64f, p => Halo(p.magnitude - .27f, 64f, .2f)));
    /// <summary>One petal of the sight: round and full on the outside, running to a point towards the middle (down).</summary>
    public static Sprite Petal => petal != null ? petal : petal = Sprite(Paint(64, 96, 64f, p =>
    {
        // A round end at the top and a point at the bottom, joined by straight sides.
        Vector2 q = new(Mathf.Abs(p.x), p.y);
        const float Top = .3f, Round = .155f, Point = -.52f;
        float sin = Round / (Top - Point), cos = Mathf.Sqrt(1f - sin * sin);
        float side = q.x * cos - (q.y - Point) * sin, head = (q - new Vector2(0f, Top)).magnitude - Round;
        float d = q.y > Top - Round * sin ? head : Mathf.Max(side, Point - q.y);
        return Halo(d, 64f, .15f);
    }));

    /// <summary>A full circle, and the ring that runs round a button while it is held.</summary>
    public static Sprite Disc => disc != null ? disc : disc = Sprite(Paint(192, 192, 192f, p => new Vector2(1f, Edge(p.magnitude - .495f, 192f))));
    public static Sprite Hoop => hoop != null ? hoop : hoop = Sprite(Paint(256, 256, 256f, p => new Vector2(1f, Edge(Mathf.Abs(p.magnitude - .462f) - .034f, 256f))));

    static Texture2D flight, sparks, ribbon;
    /// <summary>The line of the shot, across V: a plain stripe with a soft dark edge.</summary>
    public static Texture2D Flight => flight != null ? flight : flight = Paint(4, 64, 64f, p => Halo(Mathf.Abs(p.y) - .2f, 64f, .28f));
    /// <summary>Across a trail: solid in the middle, soft to the sides.</summary>
    public static Texture2D Ribbon => ribbon != null ? ribbon : ribbon = Paint(4, 32, 32f, p => new Vector2(1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(p.y) * 2f), 1.4f)));
    /// <summary>Six shapes, four columns by two rows: soft dot, streak, drop | ring, four-pointed star, splash.</summary>
    public static Texture2D Sparks => sparks != null ? sparks : sparks = Paint(1024, 512, 256f, p =>
    {
        Vector2 q = new(Mathf.Repeat(p.x, 1f) - .5f, Mathf.Repeat(p.y, 1f) - .5f);
        float r = q.magnitude * 2f, a;
        if (p.x >= 0f)
        {
            if (p.x >= 1f) return new Vector2(1f, 0f);
            float turn = Mathf.Atan2(q.y, q.x), d;
            // A drop, or a splash with arms of different lengths and a few drops thrown off.
            if (p.y < 0f) d = q.magnitude - .3f;
            else
            {
                d = q.magnitude - .2f - .07f * Mathf.Pow(Mathf.Abs(Mathf.Sin(turn * 3.5f + .4f)), 3f) - .06f * Mathf.Pow(Mathf.Abs(Mathf.Sin(turn * 2f + 1.3f)), 5f) - .015f * Mathf.Sin(turn * 9f);
                for (int i = 0; i < 6; i++) d = Mathf.Min(d, (q - new Vector2(Mathf.Cos(i * 1.13f), Mathf.Sin(i * 1.13f)) * (.35f + .04f * (i % 3))).magnitude - .022f - .011f * (i % 2));
            }
            return new Vector2(Mathf.Lerp(1f, .86f, Mathf.InverseLerp(-.1f, .05f, q.y * -1f)), Edge(d, 110f));
        }
        p.x += 1f;
        if (p.y < 0f && p.x < 0f) a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f) + Edge(q.magnitude - .11f, 60f) * .6f;
        else if (p.y < 0f)
        {
            // Pointed at both ends, its body towards the front.
            float k = Mathf.InverseLerp(-.48f, .48f, q.x), wide = .085f * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 1.8f));
            a = wide > 0f ? Edge(Mathf.Abs(q.y) - wide, 90f) : 0f;
        }
        else if (p.x < 0f) a = Mathf.Clamp01(1f - Mathf.Abs(r - .84f) / .1f) + .22f * Mathf.Clamp01(1f - Mathf.Abs(r - .7f) / .3f);
        else a = Mathf.Clamp01((.62f - Mathf.Sqrt(Mathf.Abs(q.x)) - Mathf.Sqrt(Mathf.Abs(q.y))) * 9f) + .5f * Mathf.Pow(Mathf.Clamp01(1f - r * 1.6f), 2f);
        return new Vector2(1f, a);
    });

    static Shader shader;
    public static Material Material(Texture texture, float glow, bool always, int queue = 3400)
    {
        if (shader == null) shader = Resources.Load<Shader>("Wildlife/HuntEffect");
        var material = new Material(shader) { mainTexture = texture, renderQueue = queue };
        material.SetFloat("_Glow", glow);
        material.SetFloat("_ZTest", (float)(always ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
        return material;
    }
}
