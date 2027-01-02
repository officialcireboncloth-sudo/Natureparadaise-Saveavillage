using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tells <see cref="MorningLife"/> where trees and flowers stand in a scene that <see cref="WildRoads"/> does not look after:
/// leaves fall from the crowns the whole day, butterflies visit the flowers until dusk.
/// </summary>
public sealed class Grove : MonoBehaviour
{
    public Rect area;
    public List<Vector3> trees = new(), blossoms = new(), flowers = new();

    static Grove active;
    void OnEnable() => active = this;
    void OnDisable() { if (active == this) active = null; }

    public static Grove At(Vector3 p) => active != null && active.area.Contains(new Vector2(p.x, p.z)) ? active : null;

    public bool TryPerch(Vector3 near, float reach, System.Random random, out Vector3 perch)
    {
        perch = near;
        for (int i = 0; i < 60 && flowers.Count > 0; i++)
        {
            Vector3 f = flowers[random.Next(flowers.Count)];
            if ((f - near).sqrMagnitude < reach * reach) { perch = f; return true; }
        }
        return false;
    }
}
