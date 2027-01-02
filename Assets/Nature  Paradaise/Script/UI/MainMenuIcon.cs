using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Small vector icons; independent of sprite slots and font glyph availability.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MainMenuIcon : MaskableGraphic
{
    public enum Kind { Play, Sprout, Settings, People, Exit, Chevron, Globe, Monitor, Info, Heart, Energy, Sun, Coin, Drop,
        Horse, Dog, Cat, Footsteps, Hand, Home, Saddle, Close, Leaf, Book, Fish, FishingHook, Bag, Trash,
        Person, Chat, Store, Search, Tag, Box, Mail, Grid, Sparkle, Send, Cart, Fire, ChevronDown, Refresh, Plus, Minus, Star, ChevronLeft, ChevronRight }
    public Kind kind;

    // Each shape is drawn once into a picture with soft edges: bare triangles have jagged ones.
    const int Dots = 192, Fine = 4; const float Reach = 1.14f;
    static readonly Dictionary<Kind, Texture2D> pictures = new();
    static readonly List<Vector2> corners = new();
    public override Texture mainTexture => Picture(kind);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        canvasRenderer.SetTexture(mainTexture);
        Rect r = rectTransform.rect; float half = Mathf.Min(r.width, r.height) * .5f * Reach; Vector2 c = r.center;
        vh.AddVert(c + new Vector2(-half, -half), color, new Vector2(0, 0)); vh.AddVert(c + new Vector2(-half, half), color, new Vector2(0, 1));
        vh.AddVert(c + new Vector2(half, half), color, new Vector2(1, 1)); vh.AddVert(c + new Vector2(half, -half), color, new Vector2(1, 0));
        vh.AddTriangle(0, 1, 2); vh.AddTriangle(0, 2, 3);
    }

    static Texture2D Picture(Kind kind)
    {
        if (pictures.TryGetValue(kind, out var made) && made != null) return made;
        corners.Clear(); Draw(kind);
        // Sixteen samples in every dot.
        var hits = new ushort[Dots * Dots]; const int Wide = Dots * Fine;
        for (int i = 0; i + 2 < corners.Count; i += 3)
        {
            Vector2 a = Spot(corners[i]), b = Spot(corners[i + 1]), c = Spot(corners[i + 2]);
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Mathf.Abs(area) < .0001f) continue;
            if (area < 0) (b, c) = (c, b);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(Wide - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(Wide - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    if ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x) < 0 || (c.x - b.x) * (py - b.y) - (c.y - b.y) * (px - b.x) < 0 || (a.x - c.x) * (py - c.y) - (a.y - c.y) * (px - c.x) < 0) continue;
                    hits[y / Fine * Dots + x / Fine] |= (ushort)(1 << (y % Fine * Fine + x % Fine));
                }
        }
        var dots = new Color32[hits.Length];
        for (int i = 0; i < hits.Length; i++) { int n = 0; for (int bits = hits[i]; bits != 0; bits &= bits - 1) n++; dots[i] = new Color32(255, 255, 255, (byte)(n * 255 / 16)); }
        var picture = new Texture2D(Dots, Dots, TextureFormat.RGBA32, true) { name = "Icon " + kind, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        picture.SetPixels32(dots); picture.Apply(true, true);
        return pictures[kind] = picture;
    }
    static Vector2 Spot(Vector2 p) => (p / Reach + new Vector2(.5f, .5f)) * (Dots * Fine);

    static void Draw(Kind kind)
    {
        switch (kind)
        {
            case Kind.Book:
                Line(new(-.43f, -.27f), new(-.43f, .29f), .052f);
                Line(new(.43f, -.27f), new(.43f, .29f), .052f);
                Line(new(-.43f, .29f), new(-.22f, .33f), .052f);
                Line(new(-.22f, .33f), new(0, .19f), .052f);
                Line(new(0, .19f), new(.22f, .33f), .052f);
                Line(new(.22f, .33f), new(.43f, .29f), .052f);
                Line(new(-.43f, -.27f), new(-.20f, -.24f), .052f);
                Line(new(-.20f, -.24f), new(0, -.36f), .052f);
                Line(new(0, -.36f), new(.20f, -.24f), .052f);
                Line(new(.20f, -.24f), new(.43f, -.27f), .052f);
                Line(new(0, .19f), new(0, -.36f), .052f);
                break;
            case Kind.FishingHook:
                Ring(new(-.12f, .33f), .095f, .046f);
                Line(new(-.12f, .23f), new(-.12f, -.16f), .063f);
                for (int i = 0; i < 16; i++)
                {
                    float start = Mathf.PI * (1f + i / 16f);
                    float end = Mathf.PI * (1f + (i + 1) / 16f);
                    Vector2 center = new(.075f, -.16f);
                    Line(center + new Vector2(Mathf.Cos(start), Mathf.Sin(start)) * .195f,
                        center + new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * .195f, .063f);
                }
                Line(new(.27f, -.16f), new(.27f, .02f), .063f);
                Triangle(new(.27f, .04f), new(.16f, -.11f), new(.27f, -.095f));
                break;
            case Kind.Fish:
                Triangle(new(-.44f, .23f), new(-.44f, -.23f), new(-.19f, 0));
                Triangle(new(-.28f, 0), new(.04f, .22f), new(.43f, 0));
                Triangle(new(-.28f, 0), new(.04f, -.22f), new(.43f, 0));
                Triangle(new(-.10f, .13f), new(.0f, .29f), new(.15f, .13f));
                break;
            case Kind.Leaf:
                Leaf(new(-.32f,-.30f),new(.42f,.40f));
                Line(new(-.39f,-.38f),new(.27f,.25f),.025f);break;
            case Kind.Horse:
                Line(new(-.26f,.08f),new(.10f,.08f),.27f);
                Line(new(.10f,.08f),new(.21f,.32f),.17f);
                Line(new(.21f,.32f),new(.38f,.22f),.14f);
                Triangle(new(.16f,.35f),new(.20f,.48f),new(.25f,.34f));
                Line(new(-.28f,.04f),new(-.32f,-.37f),.065f);Line(new(-.15f,.02f),new(-.10f,-.37f),.06f);
                Line(new(.04f,.02f),new(.02f,-.37f),.065f);Line(new(.13f,.04f),new(.23f,-.33f),.06f);
                Line(new(-.37f,.15f),new(-.44f,-.20f),.05f);break;
            case Kind.Dog:
            case Kind.Cat:
                Line(new(-.23f,.02f),new(.12f,.02f),.24f);Disc(new(.20f,.21f),.14f);
                Triangle(new(.10f,.28f),new(.18f,.44f),new(.25f,.28f));
                if(kind==Kind.Dog)Line(new(.25f,.18f),new(.38f,.16f),.12f);
                else Triangle(new(.24f,.30f),new(.33f,.43f),new(.32f,.20f));
                Line(new(-.24f,-.02f),new(-.26f,-.34f),.07f);Line(new(.10f,-.02f),new(.13f,-.34f),.07f);
                Line(new(-.33f,.04f),new(-.43f,.28f),.06f);break;
            case Kind.Footsteps:
                Line(new(-.19f,-.30f),new(-.26f,-.04f),.15f);Disc(new(-.27f,.12f),.10f);
                Line(new(.17f,-.04f),new(.23f,.22f),.15f);Disc(new(.25f,.38f),.10f);break;
            case Kind.Hand:
                Disc(new(0,-.12f),.23f);Line(new(-.10f,-.26f),new(.10f,-.40f),.20f);
                for(int i=0;i<4;i++){float x=-.18f+i*.115f;float top=i==0?.23f:i==3?.28f:.38f;Line(new(x,-.06f),new(x,top),.085f);Disc(new(x,top),.0425f);}
                Line(new(-.15f,-.16f),new(-.36f,.05f),.10f);Disc(new(-.36f,.05f),.05f);break;
            case Kind.Bag:
                Line(new(-.30f,-.10f),new(.30f,-.10f),.56f);Disc(new(-.24f,-.32f),.08f);Disc(new(.24f,-.32f),.08f);
                Dome(new(0,.16f),.30f);Ring(new(0,.38f),.11f,.05f);break;
            case Kind.Trash:
                Line(new(-.36f,.28f),new(.36f,.28f),.08f);Line(new(-.11f,.37f),new(.11f,.37f),.07f);
                Triangle(new(-.29f,.20f),new(.29f,.20f),new(-.22f,-.40f));Triangle(new(.29f,.20f),new(.22f,-.40f),new(-.22f,-.40f));break;
            case Kind.Home:
                Triangle(new(-.44f,.12f),new(0,.46f),new(.44f,.12f));
                Line(new(-.30f,.14f),new(-.30f,-.36f),.07f);Line(new(.30f,.14f),new(.30f,-.36f),.07f);
                Line(new(-.30f,-.36f),new(.30f,-.36f),.07f);Line(new(-.15f,-.34f),new(-.15f,.03f),.045f);Line(new(.15f,-.34f),new(.15f,.03f),.045f);
                Line(new(-.15f,.03f),new(.15f,.03f),.045f);Line(new(-.13f,-.31f),new(.13f,0),.035f);Line(new(.13f,-.31f),new(-.13f,0),.035f);break;
            case Kind.Saddle:
                Line(new(-.34f,.18f),new(.32f,.18f),.16f);Disc(new(-.32f,.24f),.12f);Disc(new(.32f,.24f),.12f);
                Triangle(new(-.24f,.14f),new(.24f,.14f),new(-.12f,-.28f));Triangle(new(.24f,.14f),new(.12f,-.28f),new(-.12f,-.28f));
                Line(new(.25f,.11f),new(.28f,-.30f),.045f);Ring(new(.28f,-.30f),.09f,.035f);break;
            case Kind.Close:
                Line(new(-.29f,-.29f),new(.29f,.29f),.065f);Line(new(-.29f,.29f),new(.29f,-.29f),.065f);break;
            case Kind.Heart:
                Disc(new(-.18f, .15f), .23f); Disc(new(.18f, .15f), .23f);
                Triangle(new(-.39f, .05f), new(.39f, .05f), new(0, -.43f)); break;
            case Kind.Energy:
                Disc(new(.10f, .32f), .10f);
                Line(new(.02f, .12f), new(-.10f, -.09f), .09f);
                Line(new(.02f, .12f), new(.26f, .0f), .065f);
                Line(new(.02f, .12f), new(-.24f, .04f), .065f);
                Line(new(-.10f, -.09f), new(.14f, -.22f), .07f);
                Line(new(.14f, -.22f), new(.03f, -.42f), .07f);
                Line(new(-.10f, -.09f), new(-.33f, -.38f), .07f); break;
            case Kind.Sun:
                Disc(Vector2.zero, .22f);
                for(int i=0;i<8;i++) { float a=i*Mathf.PI/4; Vector2 d=new(Mathf.Cos(a),Mathf.Sin(a)); Line(d*.30f,d*.44f,.035f); } break;
            case Kind.Person:
                Ring(new(0, .2f), .17f, .07f); Arc(new(0, -.42f), .34f, .07f, 0f, 180f); break;
            case Kind.Chat:
                Ring(new(0, .04f), .38f, .065f); Line(new(-.22f, -.24f), new(-.34f, -.44f), .07f); Line(new(-.34f, -.44f), new(-.02f, -.32f), .07f);
                Disc(new(-.16f, .04f), .055f); Disc(new(0, .04f), .055f); Disc(new(.16f, .04f), .055f); break;
            case Kind.Store:
                Line(new(-.42f, .30f), new(.42f, .30f), .07f); Line(new(-.38f, .42f), new(.38f, .42f), .06f);
                Line(new(-.42f, .30f), new(-.38f, .42f), .06f); Line(new(.42f, .30f), new(.38f, .42f), .06f);
                for (int i = 0; i < 4; i++) Arc(new(-.315f + i * .21f, .30f), .105f, .06f, 180f, 360f);
                Line(new(-.34f, .16f), new(-.34f, -.40f), .07f); Line(new(.34f, .16f), new(.34f, -.40f), .07f); Line(new(-.38f, -.40f), new(.38f, -.40f), .07f);
                Line(new(-.12f, -.40f), new(-.12f, -.08f), .06f); Line(new(.12f, -.40f), new(.12f, -.08f), .06f); Line(new(-.12f, -.08f), new(.12f, -.08f), .06f); break;
            case Kind.Search:
                Ring(new(-.08f, .08f), .26f, .07f); Line(new(.11f, -.11f), new(.38f, -.38f), .09f); break;
            case Kind.Tag:
                Line(new(-.38f, .38f), new(.02f, .38f), .065f); Line(new(-.38f, .38f), new(-.38f, -.02f), .065f);
                Line(new(.02f, .38f), new(.40f, 0f), .065f); Line(new(-.38f, -.02f), new(0f, -.40f), .065f); Line(new(0f, -.40f), new(.40f, 0f), .065f);
                Ring(new(-.18f, .18f), .07f, .05f); break;
            case Kind.Box:
                Line(new(-.38f, .18f), new(.38f, .18f), .065f); Line(new(-.38f, .18f), new(-.38f, -.38f), .065f); Line(new(.38f, .18f), new(.38f, -.38f), .065f);
                Line(new(-.38f, -.38f), new(.38f, -.38f), .065f); Line(new(-.38f, .18f), new(-.26f, .38f), .065f); Line(new(.38f, .18f), new(.26f, .38f), .065f);
                Line(new(-.26f, .38f), new(.26f, .38f), .065f); Line(new(-.12f, 0f), new(.12f, 0f), .065f); break;
            case Kind.Mail:
                Line(new(-.42f, .28f), new(.42f, .28f), .065f); Line(new(-.42f, -.28f), new(.42f, -.28f), .065f);
                Line(new(-.42f, .28f), new(-.42f, -.28f), .065f); Line(new(.42f, .28f), new(.42f, -.28f), .065f);
                Line(new(-.40f, .26f), new(0f, -.04f), .06f); Line(new(.40f, .26f), new(0f, -.04f), .06f); break;
            case Kind.Grid:
                for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++)
                {
                    Vector2 c = new(-.2f + x * .4f, -.2f + y * .4f);
                    Line(c + new Vector2(-.14f, -.14f), c + new Vector2(.14f, -.14f), .06f); Line(c + new Vector2(-.14f, .14f), c + new Vector2(.14f, .14f), .06f);
                    Line(c + new Vector2(-.14f, -.14f), c + new Vector2(-.14f, .14f), .06f); Line(c + new Vector2(.14f, -.14f), c + new Vector2(.14f, .14f), .06f);
                }
                break;
            case Kind.Sparkle:
                Triangle(new(0, .44f), new(.1f, .04f), new(-.1f, .04f)); Triangle(new(0, -.44f), new(-.1f, -.04f), new(.1f, -.04f));
                Triangle(new(.44f, 0), new(.04f, -.1f), new(.04f, .1f)); Triangle(new(-.44f, 0), new(-.04f, .1f), new(-.04f, -.1f));
                Disc(Vector2.zero, .12f); Disc(new(.3f, .3f), .06f); break;
            case Kind.Send:
                Line(new(-.40f, .02f), new(.40f, .36f), .065f); Line(new(.40f, .36f), new(.10f, -.40f), .065f);
                Line(new(-.40f, .02f), new(-.04f, -.06f), .065f); Line(new(-.04f, -.06f), new(.10f, -.40f), .065f); Line(new(-.04f, -.06f), new(.40f, .36f), .05f); break;
            case Kind.Cart:
                Line(new(-.44f, .32f), new(-.30f, .32f), .06f); Line(new(-.30f, .32f), new(-.20f, -.14f), .06f);
                Line(new(-.24f, .16f), new(.40f, .16f), .06f); Line(new(.40f, .16f), new(.32f, -.14f), .06f); Line(new(-.20f, -.14f), new(.32f, -.14f), .06f);
                Disc(new(-.14f, -.32f), .07f); Disc(new(.26f, -.32f), .07f); break;
            case Kind.Fire:
                Disc(new(0, -.16f), .26f); Triangle(new(-.25f, -.08f), new(.25f, -.08f), new(.04f, .44f)); Triangle(new(-.25f, -.08f), new(-.06f, .06f), new(-.22f, .22f)); break;
            case Kind.ChevronDown: Line(new(-.28f, .13f), new(0, -.15f), .1f); Line(new(0, -.15f), new(.28f, .13f), .1f); Disc(new(0, -.15f), .05f); break;
            case Kind.Refresh:
                Arc(Vector2.zero, .32f, .07f, 40f, 330f); Triangle(new(.16f, .26f), new(.40f, .40f), new(.38f, .10f)); break;
            case Kind.Plus: Line(new(-.32f, 0), new(.32f, 0), .12f); Line(new(0, -.32f), new(0, .32f), .12f); break;
            case Kind.ChevronLeft: Line(new(.12f, .30f), new(-.16f, 0), .11f); Line(new(-.16f, 0), new(.12f, -.30f), .11f); Disc(new(-.16f, 0), .055f); break;
            case Kind.ChevronRight: Line(new(-.12f, .30f), new(.16f, 0), .11f); Line(new(.16f, 0), new(-.12f, -.30f), .11f); Disc(new(.16f, 0), .055f); break;
            case Kind.Minus: Line(new(-.32f, 0), new(.32f, 0), .12f); break;
            case Kind.Star:
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.PI / 2 + i * Mathf.PI * 2 / 5, l = a - Mathf.PI / 5, r = a + Mathf.PI / 5;
                    Triangle(Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .44f, new Vector2(Mathf.Cos(l), Mathf.Sin(l)) * .19f);
                    Triangle(Vector2.zero, new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * .19f, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .44f);
                }
                break;
            case Kind.Coin: Disc(Vector2.zero,.40f); break;
            case Kind.Drop:
                Disc(new(0,-.15f),.25f); Triangle(new(-.24f,-.05f),new(.24f,-.05f),new(0,.43f)); break;
            case Kind.Play: Triangle(new(-.28f, -.42f), new(-.28f, .42f), new(.43f, 0)); break;
            case Kind.Chevron: Line(new(-.15f, -.28f), new(.14f, 0), .065f); Line(new(.14f, 0), new(-.15f, .28f), .065f); break;
            case Kind.Sprout:
                Line(new(0, -.43f), new(0, .15f), .06f);
                Leaf(new(0, -.03f), new(-.43f, .36f));
                Leaf(new(0, .04f), new(.43f, .4f)); break;
            case Kind.Settings:
                Ring(Vector2.zero, .29f, .13f);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; Vector2 d = new(Mathf.Cos(a), Mathf.Sin(a)); Line(d * .25f, d * .43f, .12f); } break;
            case Kind.People:
                Disc(new(-.19f, .23f), .14f); Disc(new(.22f, .21f), .12f);
                Dome(new(-.19f, -.35f), .23f); Dome(new(.23f, -.35f), .20f); break;
            case Kind.Exit:
                Line(new(-.32f, -.4f), new(-.32f, .4f), .05f); Line(new(-.32f, .4f), new(.12f, .4f), .05f);
                Line(new(-.32f, -.4f), new(.12f, -.4f), .05f); Line(new(.12f, -.4f), new(.12f, .4f), .05f);
                Line(new(-.1f, 0), new(.43f, 0), .07f); Line(new(.25f, .17f), new(.43f, 0), .07f); Line(new(.25f, -.17f), new(.43f, 0), .07f); break;
            case Kind.Globe:
                Ring(Vector2.zero, .4f, .035f); Line(new(-.38f, 0), new(.38f, 0), .035f);
                Line(new(0, -.38f), new(0, .38f), .035f);
                for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12f, b = (i + 1) * Mathf.PI / 12f; Line(new(Mathf.Cos(a) * .19f, Mathf.Sin(a) * .4f), new(Mathf.Cos(b) * .19f, Mathf.Sin(b) * .4f), .025f); } break;
            case Kind.Monitor:
                Line(new(-.42f, -.2f), new(.42f, -.2f), .05f); Line(new(-.42f, .34f), new(.42f, .34f), .05f);
                Line(new(-.42f, -.2f), new(-.42f, .34f), .05f); Line(new(.42f, -.2f), new(.42f, .34f), .05f);
                Line(new(0, -.2f), new(0, -.4f), .05f); Line(new(-.2f, -.4f), new(.2f, -.4f), .05f); break;
            case Kind.Info: Ring(Vector2.zero, .4f, .04f); Disc(new(0, .2f), .04f); Line(new(0, -.22f), new(0, .06f), .06f); break;
        }
    }
    static void Triangle(Vector2 a, Vector2 b, Vector2 c) { corners.Add(a); corners.Add(b); corners.Add(c); }
    static void Line(Vector2 a, Vector2 b, float width)
    {
        Vector2 d = (b - a).normalized; Vector2 side = new Vector2(-d.y, d.x) * width * .5f;
        Triangle(a - side, a + side, b + side); Triangle(a - side, b + side, b - side);
    }
    static void Disc(Vector2 c, float r)
    {
        for (int i = 0; i < 32; i++) { float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16; Triangle(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r); }
    }
    static void Arc(Vector2 c, float r, float width, float fromDeg, float toDeg)
    {
        int steps = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 11.25f));
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.Lerp(fromDeg, toDeg, i / (float)steps) * Mathf.Deg2Rad, b = Mathf.Lerp(fromDeg, toDeg, (i + 1) / (float)steps) * Mathf.Deg2Rad;
            Line(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, width);
        }
    }
    static void Ring(Vector2 c, float r, float width)
    {
        for (int i = 0; i < 32; i++) { float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16; Line(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, width); }
    }
    static void Dome(Vector2 c, float r)
    {
        for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16; Triangle(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r); }
    }
    static void Leaf(Vector2 root, Vector2 tip)
    {
        Vector2 axis = tip - root, side = new Vector2(-axis.y, axis.x) * .38f;
        Vector2 center = (root + tip) * .5f;
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f, b = (i + 1) / 12f;
            Vector2 p = Vector2.Lerp(root, tip, a), q = Vector2.Lerp(root, tip, b);
            Triangle(center, p + side * Mathf.Sin(a * Mathf.PI), q + side * Mathf.Sin(b * Mathf.PI));
            Triangle(center, q - side * Mathf.Sin(b * Mathf.PI), p - side * Mathf.Sin(a * Mathf.PI));
        }
    }
}
