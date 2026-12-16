using UnityEditor;
using UnityEngine;
public static class RimbaBridgeBuilder {
    const string Folder="Assets/Nature  Paradaise/mesh/World/Bridges/Rimba/";
    static float Height(float x) => 1.96f*(1-x*x/72.25f);
    [MenuItem("Tools/Rimba/Buat Prefab")]
    static void Build(){
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Rimba.fbx");
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Rimba.png");
        if(!shader || !source || !texture){Debug.LogError("Periksa URP dan folder Rimba");return;}
        var root=new GameObject("Jembatan Rimba");
        try {
            var mesh=Object.Instantiate(source,root.transform,false);
            var renderer=mesh.GetComponentInChildren<MeshRenderer>();
            var wood=new Material(shader);
            wood.SetTexture("_BaseMap",texture);
            wood.SetFloat("_Cull",0);
            wood.SetFloat("_Smoothness",.24f);
            var glass=new Material(shader);
            glass.SetColor("_BaseColor",new Color(1,.65f,.24f));
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor",new Color(3,1.15f,.22f));
            glass.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(wood,AssetDatabase.GenerateUniqueAssetPath(Folder+"Kayu.mat"));
            AssetDatabase.CreateAsset(glass,AssetDatabase.GenerateUniqueAssetPath(Folder+"Kaca.mat"));
            var mats=renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++) mats[i]=(mats[i] && mats[i].name.Contains("Lentera")) || (!mats[i] && i==1) ? glass : wood;
            if(mats.Length==2 && mats[0]==mats[1]) mats=new[]{wood,glass};
            renderer.sharedMaterials=mats;
            for(int i=0;i<16;i++){
                float x=-8.5f+i*17f/16, end=x+17f/16;
                var segment=new GameObject("Lintasan "+i);
                segment.transform.SetParent(root.transform,false);
                segment.transform.localPosition=new Vector3((x+end)/2,(Height(x)+Height(end))/2,0);
                var slope=new Vector2(end-x,Height(end)-Height(x));
                segment.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(slope.y,slope.x)*Mathf.Rad2Deg);
                var deck=segment.AddComponent<BoxCollider>();
                deck.center=new Vector3(0,-.1f,0);
                deck.size=new Vector3(slope.magnitude+.012f,.2f,6);
                foreach(int sign in new[]{-1,1}){
                    var rail=segment.AddComponent<BoxCollider>();
                    rail.center=new Vector3(0,.5f,sign*2.84f);
                    rail.size=new Vector3(slope.magnitude+.05f,1.1f,.28f);
                }
            }
            foreach(float x in new[]{-8.5f,0f,8.5f})
            foreach(int sign in new[]{-1,1}){
                var light=new GameObject("Lentera").AddComponent<Light>();
                light.transform.SetParent(root.transform,false);
                light.transform.localPosition=new Vector3(x,Height(x)+1.67f,sign*2.3f);
                light.type=LightType.Point;
                light.shadows=LightShadows.None;
                light.color=new Color(1,.57f,.24f);
                light.intensity=3;
                light.range=4;
            }
            root.AddComponent<LanternNightGlow>();
            Selection.activeObject=PrefabUtility.SaveAsPrefabAsset(root,AssetDatabase.GenerateUniqueAssetPath(Folder+"Jembatan.prefab"));
        } finally { Object.DestroyImmediate(root); }
    }
}
