using UnityEngine;

/// <summary>Keeps the edge of a piece of soil: the shader is told its size for each renderer, which a saved scene does not keep.</summary>
[ExecuteAlways]
public sealed class SoilSkirt : MonoBehaviour
{
    public Vector2 size = new(16f, 15f);
    public float feather = 1.1f, corner = 2.2f;
    [Tooltip("Only for the picture in the editor; in play the field sets its own edge.")] public bool editorOnly;

    void OnEnable() { if (!editorOnly || !Application.isPlaying) Apply(); }
#if UNITY_EDITOR
    void Update() { if (!Application.isPlaying) Apply(); }
#endif
    void Apply() { if (TryGetComponent<Renderer>(out var r)) FieldGroundSurface.ApplyEdges(r, size, feather, corner); }
}
