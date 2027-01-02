using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The beach palms in Map are plain NP_Coconut_Mature decorations. On scene load each one is swapped for the
/// interactive wild coconut (WorldTree) at the same spot, so it can be chopped, leaves a stump and regrows,
/// without editing the scene file. IDs come from the position, so saves find the same palm again.
/// </summary>
public static class BeachCoconutTrees
{
    const string DecorationName = "NP_Coconut_Mature";
    const string InteractivePrefab = "Prefabs/Trees/NP_WildCoconut_Interactive";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++) Convert(SceneManager.GetSceneAt(i));
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Convert(scene);

    static void Convert(Scene scene)
    {
        if (!scene.isLoaded) return;
        WorldTree prefab = Resources.Load<WorldTree>(InteractivePrefab);
        if (prefab == null) return;
        int converted = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform palm in root.GetComponentsInChildren<Transform>(true))
            {
                if (palm == null || !palm.name.StartsWith(DecorationName)) continue;
                // Stage models of real WorldTrees are named the same; leave those alone.
                if (palm.GetComponentInParent<WorldTree>(true) != null) continue;
                Vector3 p = palm.position;
                WorldTree tree = Object.Instantiate(prefab, palm.parent);
                tree.name = "Kelapa Pantai";
                tree.transform.SetLocalPositionAndRotation(palm.localPosition, palm.localRotation);
                tree.transform.localScale = palm.localScale;
                tree.SetSceneId(string.Format(CultureInfo.InvariantCulture, "beach-coconut/{0:F1}/{1:F1}", p.x, p.z));
                tree.gameObject.SetActive(palm.gameObject.activeSelf);
                palm.name = "Kelapa Pantai (dekorasi lama)";
                palm.gameObject.SetActive(false);
                Object.Destroy(palm.gameObject);
                converted++;
            }
        if (converted > 0) Debug.Log($"[BeachCoconutTrees] {converted} kelapa pantai sekarang bisa ditebang.");
    }
}
