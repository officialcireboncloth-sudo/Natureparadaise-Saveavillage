using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

// Baked from Pulau A road centerlines, terrain, entrance corridors and prop footprints.
[InitializeOnLoad]
internal static class PulauARoadside
{
    const string Title = "Detail Jalan Pulau A";
    const string Receipt = "Library/RoadsideA01.status";
    const string Data = "Assets/Nature  Paradaise/Script/Editor/RoadsideA.json";

#pragma warning disable CS0649
    [Serializable] class Plan { public Item[] items; }
    [Serializable] class Item
    {
        public string group, key, guid;
        public float x, y, z, yaw;
        public float[] size;
    }
#pragma warning restore CS0649

    static PulauARoadside()
    {
        EditorApplication.delayCall += Pending;
        EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += Pending;
    }
    static void Pending()
    {
        if (File.Exists("Library/RoadsideA01.pending") && !File.Exists(Receipt))
            Install();
        if (File.Exists("Library/RoadFenceA02.pending") && !File.Exists(FenceReceipt))
            Repair();
    }

    [MenuItem("Nature Paradise/Pulau A/Pasang Detail Jalan")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity") return;
        var island = scene.GetRootGameObjects().Single(o => o.name == "Pulau_A").transform;
        if (island.Find(Title)) return;
        bool dirty = scene.isDirty;
        GameObject root = null;
        bool placed = false;
        try
        {
            var terrain = island.GetComponentsInChildren<Terrain>().Single(t => t.name == "Terrain_A");
            var items = JsonUtility.FromJson<Plan>(File.ReadAllText(Data)).items;
            var models = items.Select(e => e.guid).Distinct().ToDictionary(g => g,
                g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)));
            if (models.Values.Any(o => !o)) throw new InvalidDataException("Roadside prefab missing");
            root = new GameObject(Title);
            root.transform.SetParent(island, false);
            foreach (var street in items.GroupBy(e => e.group))
            {
                var group = new GameObject(street.Key).transform;
                group.SetParent(root.transform, false);
                foreach (var e in street)
                {
                    var p = new Vector3(e.x,e.y,e.z);
                    float delta = p.y - terrain.SampleHeight(p) - terrain.transform.position.y;
                    if (Mathf.Abs(delta) > .17f) throw new InvalidDataException("Terrain changed at " + p);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(models[e.guid],group);
                    go.transform.SetPositionAndRotation(p,Quaternion.Euler(0,e.yaw,0));
                    go.transform.localScale = new Vector3(e.size[0],e.size[1],e.size[2]);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
            }
            if (root.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.sharedMaterials.Any(m => !m)))
                throw new InvalidDataException("Roadside material missing");
            Undo.RegisterCreatedObjectUndo(root,Title);
            EditorSceneManager.MarkSceneDirty(scene);
            placed = true;
            string report = items.Length + " props on " + root.transform.childCount + " roads";
            if (!dirty && EditorSceneManager.SaveScene(scene)) report += " saved";
            else report += " in scene, save Map";
            File.WriteAllText(Receipt, report);
            Debug.Log(Title+" / "+report);
            Repair();
        }
        catch(Exception ex)
        {
            if (!placed && root) UnityEngine.Object.DestroyImmediate(root);
            File.WriteAllText(Receipt, ex.ToString());
            Debug.LogException(ex);
        }
    }
    const string FenceReceipt = "Library/RoadFenceA02.status";
    const string Farm = "Assets/Nature  Paradaise/Prefabs/FarmReference/Modules/";

    [MenuItem("Nature Paradise/Pulau A/Rapikan Pagar Jalan")]
    static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity") return;
        var island = scene.GetRootGameObjects().Single(o => o.name == "Pulau_A").transform;
        var streets = island.Find(Title);
        if (!streets) return;
        var old = streets.Cast<Transform>().SelectMany(s => s.Cast<Transform>())
            .Where(t => t.name.StartsWith("TFP_Fence_01A_Module_") &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject).EndsWith("/"+t.name+".prefab")).ToArray();
        if (old.Length == 0) return;
        var terrain = island.GetComponentsInChildren<Terrain>().Single(t => t.name == "Terrain_A");
        bool dirty = scene.isDirty;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Rapikan pagar jalan Pulau A");
        try
        {
            var posts = new System.Collections.Generic.List<Vector3>();
            var post = AssetDatabase.LoadAssetAtPath<GameObject>(Farm+"Fence_Post.prefab");
            var rail = AssetDatabase.LoadAssetAtPath<GameObject>(Farm+"Fence_Rails_2m.prefab");
            if (!post || !rail) throw new InvalidDataException("Missing fence prefabs");
            Vector3 Ground(Vector3 p)
            {
                p.y = terrain.SampleHeight(p)+terrain.transform.position.y;
                return p;
            }
            void Spawn(GameObject model, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model,parent);
                Undo.RegisterCreatedObjectUndo(go,"Pagar jalan");
                go.transform.SetPositionAndRotation(pos,rot);
                go.transform.localScale = scale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                var renderer = go.GetComponentInChildren<MeshRenderer>();
                if (!renderer || !renderer.sharedMaterial) throw new InvalidDataException(model.name);
                var expected = model==rail ? go.transform.TransformPoint(new Vector3(1,.62f,0)) : pos+Vector3.up*.60f;
                if (Vector3.Distance(renderer.bounds.center,expected)>.15f)
                    throw new InvalidDataException(model.name+" center "+renderer.bounds.center+" expected "+expected);
            }
            foreach (var t in old)
            {
                var a=Ground(t.position);
                var b=Ground(t.TransformPoint(0,0,2));
                var span=Vector3.ProjectOnPlane(b-a,Vector3.up);
                float length=span.magnitude;
                if (length<1.6f || length>2.4f || Mathf.Abs(a.y-b.y)>.18f)
                    throw new InvalidDataException("Check fence at "+a);
                var rot=Quaternion.LookRotation(Vector3.Cross(span,Vector3.up));
                foreach (var p in new[]{a,b})
                {
                    if (posts.Any(z => (p-z).sqrMagnitude<.0025f)) continue;
                    Spawn(post,t.parent,p-Vector3.up*.07f,rot,Vector3.one);
                    posts.Add(p);
                }
                // Boards extend from local X 0.12 to 1.88. Seat both ends 6 cm inside the posts.
                float sx=(length-.12f)/1.76f;
                var origin=(a+b)*.5f-span.normalized*sx-Vector3.up*.07f;
                Spawn(rail,t.parent,origin,rot,new Vector3(sx,1,1));
            }
            foreach (var t in old) Undo.DestroyObjectImmediate(t.gameObject);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            string report=old.Length+" spans, "+posts.Count+" posts";
            if (!dirty && EditorSceneManager.SaveScene(scene)) report+=" saved";
            else report+=" in scene";
            File.WriteAllText(FenceReceipt,report);
            Debug.Log(report);
        }
        catch(Exception ex)
        {
            Undo.RevertAllDownToGroup(group);
            File.WriteAllText(FenceReceipt,ex.ToString());
            Debug.LogException(ex);
        }
    }

}
