using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The game's own player and camera on the prototype island. There is no SaveManager in this scene, so nothing is saved.
internal static partial class PulauPrototipe
{
    const string PlayerPath = Home + "/Pemain_Uji.prefab", CameraPath = Home + "/Kamera_Uji.prefab";

    /// <summary>The helpers that carry the player home when Play starts leave this scene alone.</summary>
    internal static bool IsOpen => SceneManager.GetActiveScene().path == ScenePath;

    /// <summary>Copies the player and camera out of the map once; the map is only read.</summary>
    static void Borrow(StringBuilder log)
    {
        if (File.Exists(PlayerPath) && File.Exists(CameraPath)) return;
        const string map = Root + "/Map/Scenes/World/Map.unity";
        Scene scene = SceneManager.GetSceneByPath(map);
        bool wasOpen = scene.isLoaded;
        if (!wasOpen) scene = EditorSceneManager.OpenScene(map, OpenSceneMode.Additive);
        try
        {
            var roots = scene.GetRootGameObjects();
            Keep(roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).First().gameObject, PlayerPath);
            Keep(roots.SelectMany(r => r.GetComponentsInChildren<TopDownCameraFollow>(true)).First().gameObject, CameraPath);
            log.AppendLine("pemain dan kamera disalin dari Map");
        }
        finally { if (!wasOpen) EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>The colours, snow and wind of the bought trees come from three settings in the map. Without them the leaves turn mint green.</summary>
    static void TreeMood()
    {
        const string path = Home + "/Suasana_Pohon.prefab"; var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made == null)
        {
            var parts = File.ReadAllText(Root + "/Map/Scenes/World/Map.unity").Replace("\r", "").Split("\n--- "); var go = new GameObject("Suasana Pohon", typeof(MeshRenderer));
            foreach (var type in new[] { typeof(ANGRYMESH.StylizedPack.ASPGlobalSettings), typeof(ANGRYMESH.StylizedPack.ASPGlobalWind), typeof(ANGRYMESH.StylizedPack.ASPGlobalTopLayer) })
            {
                var part = (MonoBehaviour)go.AddComponent(type); string script = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(part))), text = parts.First(t => t.Contains(script));
                Set(part, s =>
                {
                    foreach (string line in text.Split('\n').SkipWhile(l => !l.Contains("m_EditorClassIdentifier")).Skip(1))
                    {
                        int cut = line.IndexOf(':'); if (cut < 0) continue; var q = s.FindProperty(line[..cut].Trim()); string value = line[(cut + 1)..].Trim(); if (q == null) continue;
                        if (q.propertyType == SerializedPropertyType.Float) q.floatValue = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture); else if (q.propertyType == SerializedPropertyType.Boolean) q.boolValue = value == "1"; else if (q.propertyType == SerializedPropertyType.Integer) q.intValue = int.Parse(value);
                        else if (q.propertyType == SerializedPropertyType.ObjectReference && value.Contains("guid: ")) q.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(value.Substring(value.IndexOf("guid: ") + 6, 32)));
                    }
                });
            }
            string id = parts.First(t => t.Contains(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(go.GetComponent<ANGRYMESH.StylizedPack.ASPGlobalWind>()))))).Split("m_GameObject: {fileID: ")[1].Split('}')[0];
            string turn = parts.First(t => t.StartsWith("!u!4 ") && t.Contains("m_GameObject: {fileID: " + id + "}")).Split("m_LocalRotation: {")[1].Split('}')[0]; var n = turn.Split(',').Select(v => float.Parse(v.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)).ToArray(); go.transform.rotation = new Quaternion(n[0], n[1], n[2], n[3]);
            made = PrefabUtility.SaveAsPrefabAsset(go, path); Object.DestroyImmediate(go);
        }
        var here = (GameObject)PrefabUtility.InstantiatePrefab(made);
        foreach (var part in here.GetComponents<MonoBehaviour>()) part.GetType().GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(part, null); // for the photos
    }

    static void Keep(GameObject original, string path)
    {
        GameObject copy = Object.Instantiate(original);
        copy.name = original.name;
        copy.transform.localScale = original.transform.lossyScale;
        PrefabUtility.SaveAsPrefabAsset(copy, path);
        Object.DestroyImmediate(copy);
    }

    static void PutPlayer()
    {
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
        player.transform.SetPositionAndRotation(InWorld(HouseDoor + new Vector2(0f, 17f), FarmHigh + .1f), Quaternion.Euler(0f, 180f, 0f));
        player.SetActive(true);
        var camera = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CameraPath));
        camera.SetActive(true);
        camera.transform.position = player.transform.position + new Vector3(0f, 9f, -13f);
        Set(camera.GetComponent<TopDownCameraFollow>(), s =>
        {
            s.FindProperty("target").objectReferenceValue = player.transform;
            s.FindProperty("yaw").floatValue = 0f; s.FindProperty("outdoorYawOffset").floatValue = 0f; // north up, as on the plan
            s.FindProperty("terrainClipClearance").floatValue = 9f; // far enough back that it does not cut into the crowns of tall trees; nothing looks smaller, and phones keep their shadows
        });
        Set(player.GetComponent<PlayerController>(), s => s.FindProperty("movementCamera").objectReferenceValue = camera.GetComponent<Camera>());
        var sea = GameObject.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).First(r => r.name == "Water" && r.gameObject.scene == player.scene);
        var surface = sea.GetComponent<MeshCollider>();
        if (surface == null) surface = sea.gameObject.AddComponent<MeshCollider>();
        Set(player.GetComponent<PlayerWadingLimit>(), s => { var list = s.FindProperty("waterSurfaces"); list.arraySize = 1; list.GetArrayElementAtIndex(0).objectReferenceValue = surface; });
    }

    static void Set(Object target, System.Action<SerializedObject> change)
    {
        var s = new SerializedObject(target);
        change(s);
        s.ApplyModifiedPropertiesWithoutUndo();
    }
}
