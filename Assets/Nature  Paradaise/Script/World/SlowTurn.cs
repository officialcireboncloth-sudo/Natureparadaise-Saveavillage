using UnityEngine;

/// <summary>Turns slowly for ever: the sails of a windmill, a weather vane.</summary>
public sealed class SlowTurn : MonoBehaviour
{
    public Vector3 axis = Vector3.forward; public float degrees = 14f; public Renderer seen;
    void Update() { if (seen == null || seen.isVisible) transform.Rotate(axis, degrees * Time.deltaTime, Space.Self); }
}
