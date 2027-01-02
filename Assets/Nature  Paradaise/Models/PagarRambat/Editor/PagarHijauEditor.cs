using UnityEditor;
using UnityEngine;

namespace NatureParadise.EditorTools {
public static class PagarHijauEditor {
    const string Root = "Assets/Nature  Paradaise/Models/PagarRambat/";
    const string Menu = "Tools/Nature Paradise/Pagar Rambat/";
    [MenuItem(Menu+"Mulai 2 m")] static void StartFence()=>Place("PagarRambat_2m",0,true);
    [MenuItem(Menu+"Tambah 2 m")] static void Long()=>Place("PagarRambat_2m",0);
    [MenuItem(Menu+"Tambah 1 m")] static void Short()=>Place("PagarRambat_1m",0);
    [MenuItem(Menu+"Kiri 90 derajat (2 m)")] static void Left()=>Place("PagarRambat_2m",-90);
    [MenuItem(Menu+"Kanan 90 derajat (2 m)")] static void Right()=>Place("PagarRambat_2m",90);
    [MenuItem(Menu+"Tutup ujung")] static void End()=>Place("TiangRambat",0);
    [MenuItem(Menu+"Tambah lilit 2 m")] static void Ivy()=>Place("Lilit_2m",0);
    static void Place(string id,float turn,bool first=false){
        var prev=Selection.activeTransform;
        Transform socket=null;
        if(!first){
            if(prev) foreach(var t in prev.GetComponentsInChildren<Transform>(true))
                if(t.name.StartsWith("End")) {socket=t;break;}
            if(!socket){Debug.LogWarning("Pilih akar modul pagar yang memiliki End.");return;}
        }
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Root+id+".fbx");
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"PagarRambat_Albedo.png");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!model||!tex||!shader){Debug.LogError("Periksa folder PagarRambat dan URP Lit.");return;}
        string path=Root+"PagarRambat.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){
            mat=new Material(shader);
            mat.SetTexture("_BaseMap",tex);
            mat.SetFloat("_Smoothness",0.16f);
            AssetDatabase.CreateAsset(mat,path);
        }
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(obj,"Pasang pagar");
        var tr=obj.transform;
        if(first)tr.position=Vector3.zero;
        else{
            tr.SetPositionAndRotation(socket.position,Quaternion.AngleAxis(turn,Vector3.up)*prev.rotation);
            tr.localScale=prev.lossyScale;
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
        foreach(var r in obj.GetComponentsInChildren<MeshRenderer>()){
            r.sharedMaterial=mat;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            Undo.AddComponent<BoxCollider>(r.gameObject);
        }
        Selection.activeGameObject=obj;
    }
}
}

