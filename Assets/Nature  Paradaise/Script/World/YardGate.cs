using UnityEngine;

/// <summary>A small gate that swings open for the player and falls shut again, so that the hens stay in.</summary>
public sealed class YardGate : MonoBehaviour
{
    public Transform leaf;
    public Collider stop;
    public float range = 1.9f, openAngle = 96f;
    PlayerController player;
    float open, side = 1f, nextSearch;

    void Update()
    {
        if (leaf == null) return;
        if (player == null)
        {
            if (Time.time < nextSearch) return;
            nextSearch = Time.time + 1f;
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
        }
        Vector3 away = player.transform.position - transform.position; away.y = 0f;
        bool near = away.sqrMagnitude < range * range;
        if (near && open <= 0f) side = Vector3.Dot(away, transform.forward) < 0f ? 1f : -1f; // away from whoever comes
        float goal = near ? 1f : 0f;
        if (open == goal) return;
        open = Mathf.MoveTowards(open, goal, Time.deltaTime * 2.6f);
        if (stop != null) stop.enabled = open < .15f;
        leaf.localRotation = Quaternion.Euler(0f, -side * openAngle * Mathf.SmoothStep(0f, 1f, open), 0f);
    }
}
