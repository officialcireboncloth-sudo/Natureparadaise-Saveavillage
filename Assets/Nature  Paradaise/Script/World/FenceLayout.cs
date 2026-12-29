using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editable fence or object line. The points stay on this component: move, add or delete them in the
/// Scene view and the fence under "Generated" is rebuilt (editor only; nothing runs in the game).
/// Ctrl+click adds a point, Ctrl+Shift+click on a point deletes it, drag a point to move it.
/// </summary>
[SelectionBase, DisallowMultipleComponent]
public sealed class FenceLayout : MonoBehaviour
{
    public enum LayoutMode { Fence, Objects }
    public enum SlopeMode { Shear, Tilt }

    public LayoutMode mode = LayoutMode.Fence;
    [Tooltip("Model preset; Custom keeps whatever prefabs you assign.")]
    public int preset;

    [Header("Fence")]
    public GameObject segment;
    public GameObject shortSegment;
    public GameObject[] variants = new GameObject[0];
    public GameObject post;
    [Tooltip("Post-to-post spacing in metres; 0 = measured from the model.")]
    public float pitch, shortPitch;
    [Tooltip("Bare rails: a post between every module. Off: modules carry their own post, only the end is capped.")]
    public bool postEveryJoint;
    public Material material;
    [Tooltip("Shear keeps posts vertical on slopes; Tilt leans the whole piece.")]
    public SlopeMode slope = SlopeMode.Shear;
    public bool closed;
    public bool colliders = true;
    [Range(0f, .4f)] public float sink = .03f;

    [Header("Objects")]
    public GameObject[] objects = new GameObject[0];
    [Min(.3f)] public float spacing = 3f;
    [Range(0f, 3f)] public float sideJitter = .6f;
    public Vector2 scaleRange = new Vector2(.85f, 1.2f);
    public bool randomYaw = true;
    public int seed = 1;

    [HideInInspector] public List<Vector3> points = new List<Vector3>();

    public Vector3 WorldPoint(int i) => transform.TransformPoint(points[i]);
}
