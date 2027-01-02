using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eight faces out of one head: cheeks, jaw, chin, nose, mouth, eyes and brow move, so eyes, brows and hair go along.
/// The same numbers and sums stand in Source~/Characters/Alat/wajah.py, which makes the pictures; change both.
/// </summary>
public static class CharacterFaces
{
    // wide, long, jaw, chin wide, chin low, chin out, cheek, nose long, nose wide, nose up, mouth wide, lips, eye size, eye tilt, eye gap, brow
    static readonly float[,] Boy =
    {
        { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
        { .065f, -.035f, .07f, .1f, -.3f, -.1f, .9f, -.35f, .12f, .2f, 0, .3f, .13f, 0, .2f, -.2f },
        { -.06f, .065f, -.03f, -.06f, .5f, .1f, -.5f, .45f, -.12f, -.3f, -.03f, -.1f, -.04f, -.02f, -.2f, .3f },
        { .02f, 0, .15f, .22f, .2f, .45f, -.3f, .2f, .12f, 0, .06f, -.1f, -.1f, -.04f, 0, 1f },
        { -.015f, .01f, -.12f, -.16f, .35f, .15f, .5f, -.1f, -.2f, .2f, -.06f, .2f, .12f, .14f, 0, 0 },
        { .03f, -.02f, .02f, .05f, -.1f, -.2f, .6f, -.25f, .3f, 0, .1f, .75f, .06f, -.1f, .4f, -.1f },
        { -.03f, .025f, .06f, .06f, .25f, .3f, -.9f, .75f, 0, -.1f, .02f, -.3f, -.08f, .05f, -.3f, .7f },
        { .05f, -.06f, -.07f, -.1f, -.5f, -.2f, 1.1f, -.6f, -.1f, .4f, -.08f, .5f, .3f, .02f, .4f, -.4f },
    };
    static readonly float[,] Girl =
    {
        { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
        { .065f, -.035f, .049f, .07f, -.3f, -.1f, .765f, -.35f, .12f, .2f, 0, .3f, .13f, 0, .2f, -.1f },
        { -.06f, .065f, -.021f, -.042f, .5f, .1f, -.425f, .45f, -.12f, -.3f, -.03f, -.1f, -.04f, -.02f, -.2f, .15f },
        { .02f, 0, .105f, .154f, .2f, .45f, -.255f, .2f, .12f, 0, .06f, -.1f, -.1f, .03f, 0, .5f },
        { -.015f, .01f, -.084f, -.112f, .35f, .15f, .425f, -.1f, -.2f, .2f, -.06f, .2f, .12f, .14f, 0, 0 },
        { .03f, -.02f, .014f, .035f, -.1f, -.2f, .51f, -.25f, .3f, 0, .1f, .75f, .06f, -.1f, .4f, -.05f },
        { -.03f, .025f, .042f, .042f, .25f, .3f, -.765f, .75f, 0, -.1f, .02f, -.3f, -.08f, .05f, -.3f, .35f },
        { .05f, -.06f, -.049f, -.07f, -.5f, -.2f, .935f, -.6f, -.1f, .4f, -.08f, .5f, .3f, .02f, .4f, -.2f },
    };
    // eye x, eye z, nose z, mouth z, cheek z from the head joint
    static readonly float[] BoyPlaces = { .0258f, .079f, .050f, .0305f, .046f }, GirlPlaces = { .0288f, .0665f, .039f, .0230f, .038f };
    public static int Count => Boy.GetLength(0);

    static float Hill(float x, float wide) => Mathf.Exp(-x * x / (wide * wide));

    /// <summary>How far a point of the head moves. h: from the head joint, as Blender has it (looking along minus y). Fine: nose, mouth and eyes too.</summary>
    public static Vector3 Warp(Vector3 h, bool girl, int face, bool fine)
    {
        if (face <= 0 || face >= Count) return default; var n = girl ? Girl : Boy; var at = girl ? GirlPlaces : BoyPlaces; float V(int i) => n[face, i];
        float ex = at[0], ez = at[1], nz = at[2], mz = at[3], cz = at[4], x = h.x, y = h.y, z = h.z, a = Mathf.Abs(x), s = Mathf.Clamp(x / .008f, -1, 1);
        float f = Mathf.Clamp01((-y - .015f) / .045f); f = f * f * (3 - 2 * f); float keep = Mathf.Clamp01((z + .004f) / .014f);
        float dx = x * V(0) + x * V(2) * Mathf.Clamp01((a - .012f) / .02f) * Hill(z - .018f, .022f) * Mathf.Clamp01((.02f - y) / .05f) * keep + x * V(3) * Hill(z - .008f, .014f) * f;
        float dy = y * V(0) * .35f - .010f * V(5) * Hill(z - .010f, .013f) * Hill(x, .022f) * f, dz = (z - .03f) * V(1) - .009f * V(4) * Mathf.Clamp01((mz - z) / .02f) * f * keep;
        float c = Hill(a - .037f, .015f) * Hill(z - cz, .017f) * f; dx += s * .0052f * V(6) * c; dy -= .0045f * V(6) * c;
        if (!fine) return new(dx, dy, dz);
        float tip = Hill(x, .0125f) * Hill(z - nz, .013f) * f, bridge = Hill(x, .010f) * Hill(z - nz - .016f, .014f) * f; dy -= .0100f * V(7) * tip + .0038f * V(7) * bridge; dz += .0060f * V(9) * tip; dx += x * V(8) * .75f * Hill(x, .017f) * Hill(z - nz + .002f, .010f) * f;
        dx += x * V(10) * Hill(x, .026f) * Hill(z - mz, .009f) * f; dy -= .0030f * V(11) * Hill(x, .014f) * Hill(z - mz, .0075f) * f; dz += (z - mz) * .30f * V(11) * Hill(x, .018f) * Hill(z - mz, .008f) * f;
        float eye = Hill(a - ex, .019f) * Hill(z - ez, .017f) * f; dx += s * ((a - ex) * V(12) * 1.15f + .0036f * V(14)) * eye; dz += ((z - ez) * V(12) * 1.5f + (a - ex) * V(13)) * eye;
        dy -= .0042f * V(15) * Hill(a - .022f, .020f) * Hill(z - ez - .016f, .008f) * f;
        return new(dx, dy, dz);
    }

    /// <summary>The smooth normals turn along with the moved surface; seams stay closed.</summary>
    public static Vector3[] Turned(CharacterParts.Shape shape, Vector3[] now)
    {
        int n = now.Length; var one = new int[n]; var seen = new Dictionary<Vector3Int, int>(n); for (int i = 0; i < n; i++) { var key = Vector3Int.RoundToInt(shape.points[i] * 20000f); if (!seen.TryGetValue(key, out one[i])) seen[key] = one[i] = i; }
        Vector3[] Faces(Vector3[] p) { var sum = new Vector3[n]; var t = shape.triangles; for (int i = 0; i < t.Length; i += 3) { int a = one[t[i]], b = one[t[i + 1]], c = one[t[i + 2]]; var f = Vector3.Cross(p[b] - p[a], p[c] - p[a]) * 1e4f; sum[a] += f; sum[b] += f; sum[c] += f; } for (int i = 0; i < n; i++) sum[i] = sum[i].magnitude > 1e-9f ? sum[i] / sum[i].magnitude : default; return sum; }
        var before = Faces(shape.points); var after = Faces(now); var made = new Vector3[n]; for (int i = 0; i < n; i++) made[i] = (shape.normals[i] + after[one[i]] - before[one[i]]).normalized; return made;
    }
}
