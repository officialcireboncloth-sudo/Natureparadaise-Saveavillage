using System.Collections.Generic;
using UnityEngine;

/// <summary>Clumps of wild grass that give fodder: pull them out by hand or cut them with the sickle. They grow back after some days.</summary>
public sealed class WildFodder : MonoBehaviour
{
    public string id = "pulau";
    public GameObject clump;
    public ItemSO grass;
    public List<Vector3> places = new();

    void Start()
    {
        if (clump == null) return;
        for (int i = 0; i < places.Count; i++)
        {
            var go = new GameObject("Rumput Pakan", typeof(BoxCollider));
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            go.transform.position = places[i];
            GameObject visual = Instantiate(clump, go.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, i * 137.5f, 0f);
            visual.transform.localScale *= 1.2f + i * 37 % 10 * .03f;
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true; box.center = Vector3.up * .35f; box.size = new Vector3(1.1f, .8f, 1.1f);
            go.SetActive(true);
            go.AddComponent<WorldGatherable>().ConfigureRuntimeGrass($"{id}:pakan:{i}", grass, true);
        }
    }
}
