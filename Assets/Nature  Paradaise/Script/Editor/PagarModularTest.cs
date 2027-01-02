using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>"request-cekpagar" in Temp/WaterPreview: builds FenceLayouts on a hill in a preview scene, saves pagar_N.png.</summary>
[InitializeOnLoad]
static class PagarModularTest
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static PagarModularTest() => EditorApplication.update += Poll;

    // A smooth hill: 1.4 m high, centred at x = 0.
    static float Height(float x, float z) => 1.4f * Mathf.Exp(-(x * x) / 10f) * Mathf.Exp(-(z - 1f) * (z - 1f) / 40f);

    static void Poll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string request = Path.Combine(Folder, "request-cekpagar");
        if (!File.Exists(request)) return;
        File.Delete(request);
        var log = new List<string>();
        var scene = EditorSceneManager.NewPreviewScene();
        var made = new List<Object>();
        try
        {
            void Add(GameObject g) { UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene); }
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.3f; light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            Add(light.gameObject);
            // Hill mesh.
            var mesh = new Mesh(); made.Add(mesh);
            int n = 60; var v = new Vector3[(n + 1) * (n + 1)]; var tri = new List<int>();
            for (int z = 0; z <= n; z++) for (int x = 0; x <= n; x++) { float wx = -15 + x * .5f, wz = -12 + z * .5f; v[z * (n + 1) + x] = new Vector3(wx, Height(wx, wz), wz); }
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { int i = z * (n + 1) + x; tri.AddRange(new[] { i, i + n + 1, i + 1, i + 1, i + n + 1, i + n + 2 }); }
            mesh.vertices = v; mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            var hill = new GameObject("Hill"); hill.AddComponent<MeshFilter>().sharedMesh = mesh;
            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.45f, .6f, .32f) }; made.Add(groundMat);
            hill.AddComponent<MeshRenderer>().sharedMaterial = groundMat; Add(hill);
            var camObj = new GameObject("Cam"); var cam = camObj.AddComponent<Camera>(); Add(camObj);
            cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .78f, .92f); cam.fieldOfView = 38f;
            FenceLayoutEditor.GroundOverride = (f, p) => new Vector3(p.x, Height(p.x, p.z), p.z);

            var pts = new List<Vector3> { new(-6f, 0f, -1f), new(4f, 0f, -1f), new(4f, 0f, 4f) };
            for (int i = 0; i <= FenceLayoutEditor.Presets.Length; i++)
            {
                var go = new GameObject("Pagar"); Add(go);
                var fence = go.AddComponent<FenceLayout>();
                if (i < FenceLayoutEditor.Presets.Length) FenceLayoutEditor.ApplyPreset(fence, i);
                else
                {
                    fence.mode = FenceLayout.LayoutMode.Objects; fence.preset = FenceLayoutEditor.Presets.Length;
                    fence.objects = new[] {
                        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/SM_Bush.prefab"),
                        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/SM_Bush_01.prefab"),
                        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BluBlu Games/Low Poly Forest Mini Pack/Prefabs/SM_Tree_01.prefab") };
                    fence.spacing = 2.2f;
                }
                foreach (var p in pts) fence.points.Add(new Vector3(p.x, Height(p.x, p.z), p.z));
                FenceLayoutEditor.Rebuild(fence);
                var gen = go.transform.Find("Generated");
                log.Add($"{(i < FenceLayoutEditor.Presets.Length ? FenceLayoutEditor.Presets[i].name : "Objek")}: {gen.GetComponentsInChildren<MeshRenderer>().Length} mesh, {gen.GetComponentsInChildren<Collider>().Length} collider");
                cam.transform.position = new Vector3(-1.5f, 4.5f, -13.5f);
                cam.transform.LookAt(new Vector3(.5f, 1.1f, 1f));
                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                RenderTexture.active = null; cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(Folder, $"pagar_{i + 1}.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            }
        }
        catch (System.Exception e) { log.Add("ERROR " + e); }
        finally
        {
            FenceLayoutEditor.GroundOverride = null;
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            log.Add("DONE");
            File.WriteAllLines(Path.Combine(Folder, "cekpagar.txt"), log);
        }
    }
}
