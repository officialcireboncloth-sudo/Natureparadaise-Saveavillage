using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Rebuilds every bridge and beach dock in Map as chunky, warm timber in the cozy-farm style: wide cross planks
// with clear gaps and slightly varied tones, thick round log posts with light cut tops, sturdy rails (bridges
// only), round piles down to the water or ground on stone footings, and stone abutments where bridges meet
// the banks. Every walkable deck collider is kept exactly as it is, so the player walks at the same height;
// the new model is built on top of it, and the old planks, poles and meshes are only hidden.
internal static class BridgeRebuilder
{
    private const string MenuPath = "Nature Paradise/Map/Rebuild Bridges and Docks";
    private const string MapPath = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    private const string MeshFolder = "Assets/Nature  Paradaise/mesh/World/Bridges/Rebuilt";
    private const string MaterialFolder = "Assets/Nature  Paradaise/Material/World/";
    private const string ModelName = "Model Jembatan";
    private static readonly string[] OtherBridges = { "Jembatan A-B", "Jembatan B-C", "Jembatan Sungai Barat", "Jembatan Sungai Utara" };

    private const int Wood = 0, Dark = 1, EndGrain = 2, Stone = 3;

    [MenuItem(MenuPath)]
    public static void Rebuild()
    {
        Scene scene = SceneManager.GetSceneByPath(MapPath);
        if (!scene.isLoaded) { Debug.LogError("Open Map.unity first."); return; }
        bool wasDirty = scene.isDirty;
        Material[] materials =
        {
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Kayu.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Kayu_Gelap.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "M_Jembatan_Ujung.mat"),
            FindMaterial("TokoPancing_Stone"),
        };
        if (materials.Any(m => m == null)) { Debug.LogError("Bridge materials not found."); return; }
        Directory.CreateDirectory(MeshFolder);

        Transform[] all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        foreach (Transform old in all.Where(t => t != null && t.name == ModelName).ToArray())
            Object.DestroyImmediate(old.gameObject);
        all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();

        var decks = new List<(BoxCollider deck, bool bridge, string name)>();
        foreach (Transform bridge in all.Where(t => t.name.StartsWith("Jembatan_0") && t.GetComponent<BoxCollider>() != null))
        {
            foreach (Transform child in bridge)
                if (child.name.StartsWith("Papan") || child.name.StartsWith("Pancang")) child.gameObject.SetActive(false);
            decks.Add((bridge.GetComponent<BoxCollider>(), true, bridge.name));
        }
        foreach (Transform bridge in all.Where(t => OtherBridges.Contains(t.name)))
        {
            foreach (MeshRenderer r in bridge.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            foreach (BoxCollider box in bridge.GetComponentsInChildren<BoxCollider>(true))
                if (box.size.y < 0.4f && box.size.x > 2f && box.size.z > 2f)
                    decks.Add((box, true, bridge.name + " " + box.name));
        }
        // Docks: built from pier modules, each with its own deck collider.
        foreach (Transform dock in all.Where(t => t.name.StartsWith("Dermaga") || t.name.StartsWith("Akses Dermaga")))
            foreach (BoxCollider box in dock.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh == null || !f.sharedMesh.name.StartsWith("TFP_Wooden_Pier"))) continue;
                foreach (MeshRenderer r in box.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
                decks.Add((box, false, dock.name + " " + box.name));
            }
        foreach (Transform dock in all.Where(t => t.name.StartsWith("Dermaga") || t.name.StartsWith("Akses Dermaga")))
            foreach (MeshFilter pole in dock.GetComponentsInChildren<MeshFilter>(true))
                if (pole.sharedMesh != null && pole.sharedMesh.name == "TFP_Fence_01A_Pole" && pole.TryGetComponent(out MeshRenderer r)) r.enabled = false;

        var report = new System.Text.StringBuilder();
        foreach (var (deck, bridge, name) in decks)
        {
            Transform space = deck.transform;
            Vector3 scale = space.lossyScale;
            float width = deck.size.x * scale.x, length = deck.size.z * scale.z;
            // The model sits at the deck's top centre, unscaled, so logs stay round on stretched modules.
            var model = new GameObject(ModelName);
            model.transform.SetParent(space, false);
            model.transform.localPosition = deck.center + Vector3.up * deck.size.y * 0.5f;
            model.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            model.layer = space.gameObject.layer;

            var builder = new Builder();
            Build(builder, model.transform, width, length, bridge, name);
            Mesh mesh = builder.ToMesh(name);
            string path = $"{MeshFolder}/{Safe(name)}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = materials;
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            if (bridge && space.GetComponents<BoxCollider>().All(c => c.size.x > 1f))
                foreach (float side in new[] { -1f, 1f })
                {
                    // Railings stop the player walking off the sides (bridges without rail colliders only).
                    var rail = model.AddComponent<BoxCollider>();
                    rail.center = new Vector3(side * (width * 0.5f - 0.1f), 0.6f, 0f);
                    rail.size = new Vector3(0.25f, 1.2f, length - 0.8f);
                }
            report.AppendLine($"{name}: {width:0.0} x {length:0.0} m, {mesh.vertexCount} verts");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!wasDirty) EditorSceneManager.SaveScene(scene);
        report.AppendLine($"saved {!wasDirty}");
        File.WriteAllText("Temp/WaterPreview/jembatan.txt", report.ToString());
        Debug.Log("Bridges and docks rebuilt.\n" + report);
    }

    private static string Safe(string name) => string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

    // Built around the model's origin: deck top at y = 0, length along z, width along x.
    private static void Build(Builder b, Transform space, float width, float length, bool bridge, string name)
    {
        var random = new System.Random(name.GetHashCode());
        float half = width * 0.5f, halfLength = length * 0.5f;
        float R() => (float)random.NextDouble();
        float Ground(float x, float z)
        {
            Vector3 world = space.TransformPoint(new Vector3(x, 0f, z));
            Terrain terrain = Terrain.activeTerrains.FirstOrDefault(t =>
            {
                Vector3 o = t.GetPosition(), s = t.terrainData.size;
                return world.x >= o.x && world.z >= o.z && world.x <= o.x + s.x && world.z <= o.z + s.z;
            });
            float y = terrain != null ? terrain.SampleHeight(world) + terrain.GetPosition().y : world.y - 4f;
            y = Mathf.Max(y, world.y - 6f); // over deep sea the piles stop a few metres down
            return space.InverseTransformPoint(new Vector3(world.x, y, world.z)).y * space.lossyScale.y;
        }

        // Deck: wide cross planks with clear gaps, each a little different in length, height and tone.
        const float plank = 0.34f, gap = 0.05f;
        int planks = Mathf.Max(2, Mathf.FloorToInt(length / (plank + gap)));
        float step = length / planks;
        for (int i = 0; i < planks; i++)
        {
            float z = -halfLength + step * (i + 0.5f);
            b.Box(new Vector3((R() - 0.5f) * 0.12f, -0.07f + (R() - 0.5f) * 0.02f, z),
                new Vector3(width + 0.16f + R() * 0.16f, 0.14f, step - gap), R() < 0.28f ? Dark : Wood);
        }
        foreach (float side in new[] { -1f, 1f })
            b.Box(new Vector3(side * (half - 0.4f), -0.3f, 0f), new Vector3(0.24f, 0.32f, length), Dark);

        if (bridge)
        {
            // Railing: thick round posts with light cut tops, a chunky top rail and a lower rail.
            int bays = Mathf.Max(1, Mathf.RoundToInt((length - 0.5f) / 2.2f));
            float bay = (length - 0.5f) / bays;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half - 0.08f);
                for (int i = 0; i <= bays; i++)
                {
                    bool end = i == 0 || i == bays;
                    b.Cylinder(new Vector3(x, -0.35f, -halfLength + 0.25f + bay * i), end ? 0.16f : 0.12f, (end ? 1.35f : 1.15f) + 0.35f, 10, Wood, EndGrain);
                }
                b.Box(new Vector3(x, 0.98f, 0f), new Vector3(0.16f, 0.13f, length - 0.5f), Wood);
                b.Box(new Vector3(x, 0.5f, 0f), new Vector3(0.1f, 0.1f, length - 0.5f), Dark);
            }
        }
        else
        {
            // Docks: no rails, just stout corner posts standing up above the deck, like a jetty.
            foreach (float side in new[] { -1f, 1f })
            foreach (float end in new[] { -1f, 1f })
            {
                float x = side * (half + 0.05f), z = end * (halfLength - 0.15f);
                float ground = Ground(x, z);
                float bottom = Mathf.Min(-0.4f, ground - 0.4f);
                b.Cylinder(new Vector3(x, bottom, z), 0.17f, 0.75f - bottom, 10, Wood, EndGrain);
            }
        }

        // Round piles under cross beams, on stone footings where they reach the ground.
        int spans = Mathf.Max(1, Mathf.RoundToInt(length / 3.2f));
        for (int i = 0; i <= spans; i++)
        {
            float z = -halfLength + 0.6f + (length - 1.2f) * i / spans;
            b.Box(new Vector3(0f, -0.55f, z), new Vector3(width + 0.1f, 0.22f, 0.28f), Dark);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half - 0.4f);
                float ground = Ground(x, z), upper = -0.45f;
                if (upper - ground < 0.2f) continue;
                b.Cylinder(new Vector3(x, ground - 0.4f, z), 0.16f, upper - ground + 0.4f, 10, Dark, EndGrain);
                b.Box(new Vector3(x, ground + 0.02f, z), new Vector3(0.55f, 0.25f, 0.55f), Stone);
            }
        }

        if (!bridge) return;
        // Stone abutments where bridge ends meet the banks.
        foreach (float end in new[] { -1f, 1f })
        {
            float z = end * (halfLength - 0.4f);
            float ground = Mathf.Min(Ground(-half, z), Ground(half, z));
            float upper = -0.16f, bottom = ground - 0.4f;
            if (upper - bottom > 0.3f && upper - bottom < 4f)
                b.Box(new Vector3(0f, (upper + bottom) * 0.5f, z), new Vector3(width + 0.4f, upper - bottom, 0.9f), Stone);
        }
    }

    private static Material FindMaterial(string name)
    {
        return AssetDatabase.FindAssets($"{name} t:Material").Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault(m => m != null && m.name == name);
    }

    private sealed class Builder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        private void Quad(Vector3 a, Vector3 bb, Vector3 c, Vector3 d, Vector3 normal, int submesh)
        {
            int start = vertices.Count;
            vertices.AddRange(new[] { a, bb, c, d });
            normals.AddRange(new[] { normal, normal, normal, normal });
            uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            // a, b, c, d run counter-clockwise seen from the normal side; Unity draws clockwise front faces.
            triangles[submesh].AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        public void Box(Vector3 c, Vector3 size, int submesh)
        {
            Vector3 h = size * 0.5f;
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                Vector3 f = c + Vector3.Scale(n, h);
                Quad(f - u - v, f + u - v, f + u + v, f - u + v, n, submesh);
            }
            Face(Vector3.up, new Vector3(0, 0, h.z), new Vector3(h.x, 0, 0));
            Face(Vector3.down, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z));
            Face(Vector3.forward, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0));
            Face(Vector3.back, new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0));
            Face(Vector3.right, new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0));
            Face(Vector3.left, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0));
        }

        // Upright log from its bottom centre: smooth sides and a flat light top like freshly cut wood.
        public void Cylinder(Vector3 bottom, float radius, float height, int sides, int submesh, int capSubmesh)
        {
            Vector3 up = Vector3.up * height;
            int start = vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices.Add(bottom + n * radius); normals.Add(n); uvs.Add(new Vector2(i / (float)sides, 0));
                vertices.Add(bottom + n * radius + up); normals.Add(n); uvs.Add(new Vector2(i / (float)sides, height));
            }
            for (int i = 0; i < sides; i++)
            {
                int s = start + i * 2;
                triangles[submesh].AddRange(new[] { s, s + 3, s + 1, s, s + 2, s + 3 });
            }
            int centre = vertices.Count;
            vertices.Add(bottom + up); normals.Add(Vector3.up); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(bottom + up + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                normals.Add(Vector3.up); uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++)
                triangles[capSubmesh].AddRange(new[] { centre, centre + i + 1, centre + i + 2 });
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 4;
            for (int i = 0; i < 4; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
