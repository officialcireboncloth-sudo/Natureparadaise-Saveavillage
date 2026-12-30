using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

// "request-katalog" in Temp/WaterPreview, one prefab name filter per line: draws the previews of every matching prefab in one
// sheet, katalog.png; the names in reading order are in katalog.txt. Changes nothing.
[InitializeOnLoad]
internal static class TreeCatalogue
{
    const int Cell = 200, Columns = 8;
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static GameObject[] prefabs;
    static TreeCatalogue() => EditorApplication.update += Update;

    static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string request = Path.Combine(Folder, "request-katalog");
        if (prefabs == null)
        {
            if (!File.Exists(request)) return;
            string[] filters = File.ReadAllLines(request).Where(l => l.Trim().Length > 0).ToArray();
            File.Delete(request);
            prefabs = filters.SelectMany(f => AssetDatabase.FindAssets(f.Trim() + " t:Prefab")).Distinct().Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null).Take(48).ToArray();
        }
        int rows = Mathf.Max(1, Mathf.CeilToInt(prefabs.Length / (float)Columns));
        var sheet = new Texture2D(Columns * Cell, rows * Cell, TextureFormat.RGBA32, false);
        Scene stage = EditorSceneManager.NewPreviewScene();
        var eye = new GameObject("Eye", typeof(Camera)); SceneManager.MoveGameObjectToScene(eye, stage);
        var sun = new GameObject("Sun", typeof(Light)); SceneManager.MoveGameObjectToScene(sun, stage);
        sun.GetComponent<Light>().type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, 30f, 0f);
        Camera cam = eye.GetComponent<Camera>();
        cam.scene = stage; cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .74f, .84f);
        var target = new RenderTexture(Cell, Cell, 24); cam.targetTexture = target;
        for (int i = 0; i < prefabs.Length; i++)
        {
            var body = Object.Instantiate(prefabs[i]); SceneManager.MoveGameObjectToScene(body, stage);
            foreach (LODGroup lod in body.GetComponentsInChildren<LODGroup>()) lod.ForceLOD(0);
            Renderer[] shown = body.GetComponentsInChildren<Renderer>();
            if (shown.Length > 0)
            {
                Bounds b = shown[0].bounds; foreach (Renderer r in shown) b.Encapsulate(r.bounds);
                eye.transform.rotation = Quaternion.Euler(15f, 20f, 0f);
                eye.transform.position = b.center - eye.transform.forward * 60f;
                cam.farClipPlane = 200f; cam.orthographicSize = Mathf.Max(.2f, b.extents.magnitude * .85f);
                cam.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, Cell, Cell), i % Columns * Cell, (rows - 1 - i / Columns) * Cell);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(body);
        }
        cam.targetTexture = null; Object.DestroyImmediate(target);
        EditorSceneManager.ClosePreviewScene(stage);
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(Folder, "katalog.png"), sheet.EncodeToPNG());
        File.WriteAllText(Path.Combine(Folder, "katalog.txt"), string.Join("\n", prefabs.Select((p, i) => $"{i / Columns + 1}.{i % Columns + 1} {p.name}")) + "\nDONE\n");
        Object.DestroyImmediate(sheet);
        prefabs = null;
    }
}
