using UnityEngine;

/// <summary>Trees placed by hand that turn see-through while they hide the player: it only tells TreeVeil about them.</summary>
public sealed class VeiledTrees : MonoBehaviour
{
    public Transform[] trees = { };
    void Start() { foreach (Transform t in trees) if (t != null) TreeVeil.Add(t); }
}
