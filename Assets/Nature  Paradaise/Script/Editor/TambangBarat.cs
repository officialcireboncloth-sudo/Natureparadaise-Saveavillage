using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;


static class TambangBarat {
 const string Base="Assets/Nature  Paradaise/", Title="Gua Tambang Barat", Flag="Library/TambangBarat01";

 static Color C(int rgb,float k=1){
    var c=new Color((rgb>>16)*k/255,((rgb>>8)&255)*k/255,(rgb&255)*k/255,rgb==0xffcf62?0:1);
    return QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;
 }
 static readonly V X=V.right,Y=V.up,Z=V.forward;
 const int Oak=0x93552d,LightWood=0xc68645,Iron=0x414253,Gold=0xffcf62;
 class Art {
    public List<V> pts=new();
    List<int> ids=new();
    List<Color> colors=new();
    System.Random rng=new(852);
    public float R()=> (float)rng.NextDouble();
    void Face(V a,V b,V c,V d,int col,float k=1){
        int j=pts.Count;
        pts.AddRange(new[]{a,b,c,d});
        var color=C(col,k);
        for(int i=0;i<4;i++)colors.Add(color);
        ids.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
    }
    public void Box(V p,V size,int col,float yaw=0,float tilt=0){
        var r=Q.Euler(0,yaw,tilt);
        V a=r*X*size.x*.5f,b=r*Y*size.y*.5f,c=r*Z*size.z*.5f;
        void Side(V o,V u,V v)=>Face(p+o-u-v,p+o+u-v,p+o+u+v,p+o-u+v,col);
        Side(c,a,b);Side(-c,b,a);Side(a,b,c);Side(-a,c,b);Side(b,c,a);Side(-b,a,c);
    }
    public void Rock(float x,float y,float z,float w,float h,float depth,int shade=0x898483){
        int n=8;
        float angle=R(), lean=R()*.42f-.21f;
        var prev=new V[n];
        for(int j=0;j<4;j++){
            V[] ring=new V[n];
            for(int i=0;i<n;i++){
                float a=angle+i*Mathf.PI*2/n+j*.075f;
                float rad=(j==0?.86f:j==1?1:j==2?.87f:.57f)*(.88f+.22f*R());
                ring[i]=new V(x+w*(rad*Mathf.Cos(a)+lean*j/3),y+h*((j==0?0:j==1?.32f:j==2?.79f:.98f)+.09f*(R()-.5f)),z+depth*rad*Mathf.Sin(a));
            }
            if(j>0)for(int i=0;i<n;i++){
                int b=(i+1)%n;
                Face(prev[i],ring[i],ring[b],prev[b],shade,.74f+j*.084f+.07f*R());
            }
            prev=ring;
        }
        var top=new V(x+lean*w,y+h,z);
        for(int i=0;i<n;i++)Face(prev[i],top,top,prev[(i+1)%n],shade,1.09f);
    }
    public void Arch(){
        for(int i=0;i<3;i++){
            float z=.51f-i*1.42f;int wood=i==0?Oak:i==1?0x613820:0x392328;
            foreach(int s in new[]{-1,1}){
                Box(new V(s*1.82f,1.64f,z),new V(.43f,3.66f,.56f),wood,0,-s*3);
                Box(new V(s*1.35f,3.03f,z),new V(.25f,1.26f,.32f),wood,0,s*46);
                if(i!=0)continue;
                foreach(float y in new[]{.41f,2.65f,3.61f}){
                    Box(new V(s*(1.73f+y*.052f),y,z),new V(.49f,.17f,.63f),Iron);
                    Box(new V(s*(1.73f+y*.052f),y,z+.33f),V.one*.092f,0xb4a68a,0,45);
                }
                Box(new V(s*1.81f,2.4f,1.07f),new V(.12f,.16f,.84f),Iron);
                Box(new V(s*1.81f,2.16f,1.34f),new V(.05f,.45f,.05f),Iron);
                Box(new V(s*1.81f,1.95f,1.34f),new V(.24f,.38f,.24f),Gold);
                foreach(float y in new[]{1.74f,2.16f})Box(new V(s*1.81f,y,1.34f),new V(.34f,.075f,.34f),Iron);
            }
            Box(new V(0,3.62f,z),new V(4.79f,.51f,.57f),i==0?LightWood:wood);
        }
        Box(new V(0,1.96f,-3.27f),new V(4.6f,4.54f,.24f),0x0e0915);
        foreach(int s in new[]{-1,1})Box(new V(s*2,1.63f,-1.6f),new V(.3f,3.98f,3.86f),0x281e24);
        Box(new V(0,3.65f,-1.58f),new V(4.1f,.4f,3.79f),0x281d23);
        foreach(int s in new[]{-1,1}){
            Box(new V(0,4.13f,1.12f),new V(.105f,1.16f,.1f),LightWood,0,s*43);
            Box(new V(-s*.307f,4.46f,1.12f),new V(.59f,.125f,.16f),0xc1c8cc,0,s*43);
        }
    }
    public void Cart(V p){
        Box(p+Y*.36f,new V(1.92f,.2f,1.14f),Iron);
        for(int s=-1;s<=1;s+=2){
            for(int i=0;i<3;i++){
                Box(p+new V(0,.58f+i*.235f,s*.59f),new V(1.94f,.218f,.08f),i==1?Oak:0xa96633);
                Box(p+new V(.93f*s,.58f+i*.235f,0),new V(.085f,.22f,1.15f),Oak);
            }
            Box(p+new V(0,1.22f,s*.6f),new V(2,.13f,.14f),Iron);
            foreach(int t in new[]{-1,1}){
                Box(p+new V(t*.79f,.84f,s*.64f),new V(.11f,.85f,.09f),Iron);
                var hub=p+new V(t*.61f,.25f,s*.51f);
                for(int j=0;j<4;j++)Box(hub,new V(.46f,.19f,.16f),Iron,0,j*45);
                Box(hub+Z*s*.1f,V.one*.16f,0x958471,0,45);
            }
        }
        for(int i=0;i<10;i++)Rock(p.x+R()*1.35f-.68f,p.y+1.01f,p.z+R()*.69f-.34f,.33f,.3f+R()*.32f,.29f,i%3==0?0xbc7948:0x565263);
    }
    public Mesh Mesh(){
        var m=new Mesh{name="Gua dan rel"};
        m.SetVertices(pts);m.SetColors(colors);m.SetTriangles(ids,0);m.RecalculateNormals();m.RecalculateBounds();return m;
    }
 }
 [MenuItem("Nature Paradise/Pulau A/Pasang Gua Tambang Barat")]
 static void Build(){
    var scene=SceneManager.GetActiveScene();
    if(scene.path!=Base+"Map/Scenes/World/Map.unity"||EditorApplication.isPlayingOrWillChangePlaymode)return;
    var island=scene.GetRootGameObjects().Single(o=>o.name=="Pulau_A").transform;
    if(island.Find(Title))return;
    bool dirty=scene.isDirty;
    Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
    try{
        var terrain=island.GetComponentsInChildren<Terrain>().Single(t=>t.name=="Terrain_A");
        var origin=terrain.transform.position;
        var center=new V(379.97187f,0,176.33683f);
        center.y=terrain.SampleHeight(center)+origin.y;
        if(Mathf.Abs(center.y-23.47f)>.15f)throw new InvalidDataException("Lokasi gua sudah berubah");
        var root=new GameObject(Title).transform;
        root.SetParent(island,false);root.SetPositionAndRotation(center,Q.Euler(0,65.720581f,0));
        Undo.RegisterCreatedObjectUndo(root.gameObject,Title);
        float Ground(V p)=>terrain.SampleHeight(root.TransformPoint(p))+origin.y-center.y;
        var art=new Art();
        art.Arch();
        art.Box(new V(0,1.64f,-.47f),new V(3.79f,3.88f,.12f),0x130e19);
        art.Box(new V(0,.015f,.17f),new V(3.19f,.042f,1.32f),0x392834);
        void Block(string name,V p,V size){
            var g=new GameObject(name);g.transform.SetParent(root,false);g.transform.localPosition=p;
            g.AddComponent<BoxCollider>().size=size;
        }
        Block("Ujung lorong",-Z*3.14f+Y*1.52f,new V(4,3.5f,.4f));
        var door=new GameObject("Pintu Tambang");
        door.transform.SetParent(root,false);door.transform.localPosition=Z*.62f;
        var box=door.AddComponent<BoxCollider>();box.isTrigger=true;box.center=Y*1.18f;box.size=new V(2.55f,2.4f,1.55f);
        door.AddComponent<HouseScenePortal>().Configure(false,"CaveInterior","cave-interior-entry","","Tambang");
        art.Rock(0,-.54f,-6.12f,5.22f,7.28f,3.12f);
        art.Rock(-3.5f,-.55f,-6.57f,3.51f,7.86f,3.34f,0x797771);
        art.Rock(.12f,3.5f,-1.77f,3.72f,2.36f,2.42f,0x928e85);
        art.Rock(-.57f,4.48f,-3.75f,3.59f,2.22f,2.18f);
        Block("Massif",new V(0,2.6f,-5.83f),new V(10,6,5.4f));
        foreach(int s in new[]{-1,1}){
            art.Rock(4.15f*s,-.68f,-1.54f,2.37f,5.7f+.4f*s,3.17f);
            art.Rock(6.65f*s,-.83f,-3.7f,3.28f,5.73f-.89f*s,3.83f,0x817d79);
            art.Rock(3.65f*s,-.59f,.85f,1.73f,3.93f-.44f*s,1.87f,0x979189);
            art.Rock(6.12f*s,-.58f,.75f,2.26f,3.1f+.43f*s,2.26f);
            art.Rock(8.41f*s,-.6f,-.13f,2.18f,2.63f,1.8f,0x767475);
            Block("Dinding batu",new V(4.58f*s,1.6f,-2.51f),new V(5.9f,4.6f,8.7f));
            Block("Kaki tebing",new V(8*s,1,-3),new V(2.26f,3,7.4f));
            for(int j=0;j<13;j++){
                float x=s*(2.85f+art.R()*5.88f),z=1.8f+art.R()*1.78f;
                float r=.29f+art.R()*.63f;
                art.Rock(x,Ground(new V(x,0,z))-.24f,z,r,r*1.47f,r*.83f,j%2==0?0x79746f:0xa8a299);
            }
        }
        art.Rock(-10.4f,-1,-4.24f,3.18f,5.14f,3.17f);
        art.Rock(-12,-.48f,-1.74f,2.13f,3.38f,2.36f);
        Block("Sambungan bukit",new V(-10.59f,1.64f,-3.82f),new V(4,4,5.7f));
        V PathAt(float s,float offset=0){
            float a=Mathf.Clamp((s-2)/6f,0,Mathf.PI*.5f);
            V p=new V(-6+(6+offset)*Mathf.Cos(a)-Mathf.Max(0,s-2-3*Mathf.PI),0,Mathf.Min(2,s)+(6+offset)*Mathf.Sin(a));
            p.y=Ground(p);return p;
        }
        float end=27;
        for(float u=-.35f;u<end;u+=.77f){
            var a=PathAt(u);float yaw=-Mathf.Clamp((u-2)/6f,0,Mathf.PI*.5f)*Mathf.Rad2Deg;
            art.Box(a+Y*.035f,new V(1.74f,.105f,.235f),u<0?0x462f29:Oak,yaw+art.R()*3-1.5f);
        }
        for(float u=-.45f;u<end;u+=.4f)foreach(float side in new[]{-.525f,.525f}){
            V a=PathAt(u,side),b=PathAt(u+.4f,side);
            float yaw=Mathf.Atan2(b.x-a.x,b.z-a.z)*Mathf.Rad2Deg;
            art.Box((a+b)*.5f+Y*.118f,new V(.106f,.087f,(a-b).magnitude+.04f),u<0?0x24202a:Iron,yaw);
        }
        V cart=PathAt(24.35f)+Y*.156f;
        art.Cart(cart);Block("Gerobak bijih",cart+Y*.71f,new V(1.93f,1.43f,1.3f));
        void Prop(string key,float x,float z,float height,float angle){
            var path=AssetDatabase.FindAssets(key+" t:Prefab",new[]{Base+"Pack"}).Select(AssetDatabase.GUIDToAssetPath).First(p=>Path.GetFileNameWithoutExtension(p)==key);
            var g=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),root);
            var t=g.transform;t.localRotation=Q.Euler(0,angle,0);
            Bounds BoundsOf()=>g.GetComponentsInChildren<MeshRenderer>(true).Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            t.localScale*=height/BoundsOf().size.y;
            var b=BoundsOf();V p=new V(x,0,z);p.y=Ground(p)-.035f;
            t.position+=root.TransformPoint(p)-new V(b.center.x,b.min.y,b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        Prop("TFP_Wooden_Crate_01A",4.3f,4.14f,1.04f,14);
        Prop("TFP_Wood_Barrel_01A",3.01f,4.53f,.98f,-7);
        Prop("TFP_Wooden_Crate_01B",-17.35f,5.98f,.85f,-13);
        Prop("TFP_Sack_Pile_01A",-19.14f,6.08f,.71f,18);
        for(int s=-1;s<=1;s+=2){
            var lamp=new GameObject("Lentera tambang");lamp.transform.SetParent(root,false);
            lamp.transform.localPosition=new V(1.81f*s,1.95f,1.65f);
            var l=lamp.AddComponent<Light>();l.type=LightType.Point;l.shadows=LightShadows.None;l.range=3.2f;l.intensity=1.63f;l.color=new Color(1,.57f,.19f);
        }
        var folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Base+"Map","TambangBarat"));
        var mesh=art.Mesh();
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Base+"Map/TambangBarat.shader");
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Shader");
        var mat=new Material(shader){name="Batu kayu besi"};
        AssetDatabase.CreateAsset(mesh,folder+"/Gua dan rel.asset");
        AssetDatabase.CreateAsset(mat,folder+"/Batu kayu besi.mat");
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
        bool Overlap(V point){
            V p=root.InverseTransformPoint(point);
            return p.x>-13.8f&&p.x<10.5f&&p.z>-8.7f&&p.z<4.9f ||
                   p.x>-22.5f&&p.x<2.5f&&p.z>=4.8f&&p.z<11.2f || Mathf.Abs(p.x)<2.28f&&p.z>=10&&p.z<15;
        }
        var td=terrain.terrainData;
        int res=td.detailResolution;
        int sx=Mathf.FloorToInt((center.x-origin.x-30)/td.size.x*res),sz=Mathf.FloorToInt((center.z-origin.z-30)/td.size.z*res);
        int n=Mathf.CeilToInt(res*60/td.size.x);
        Undo.RegisterCompleteObjectUndo(td,Title);
        for(int layer=0;layer<td.detailPrototypes.Length;layer++){
            var d=td.GetDetailLayer(sx,sz,n,n,layer);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
                if(d[z,x]>0&&Overlap(origin+new V((sx+x+.5f)*td.size.x/res,0,(sz+z+.5f)*td.size.z/res)))d[z,x]=0;
            td.SetDetailLayer(sx,sz,layer,d);
        }
        EditorUtility.SetDirty(td);AssetDatabase.SaveAssetIfDirty(td);
        var trees=td.treeInstances.Where(t=>!Overlap(origin+V.Scale(t.position,td.size))).ToArray();
        if(td.treeInstanceCount!=trees.Length){
            Undo.RegisterCompleteObjectUndo(td,Title);
            td.SetTreeInstances(trees,false);EditorUtility.SetDirty(td);AssetDatabase.SaveAssetIfDirty(td);
        }
        foreach(string cat in new[]{"Pepohonan desa","Semak dan bunga","Vegetasi bibir tebing"}){
            var g=island.Find("Permukiman dan Tebing Pulau A/"+cat);
            if(g)foreach(Transform t in g)if(t.gameObject.activeSelf&&Overlap(t.position)){
                Undo.RecordObject(t.gameObject,Title);t.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
            }
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Physics.SyncTransforms();
        var nearby=Physics.OverlapBox(center+root.forward*1.65f+Y*1.14f,new V(1.27f,.86f,1.78f),root.rotation,~0,QueryTriggerInteraction.Ignore);
        var report="tris "+mesh.triangles.Length/3+" blockers "+string.Join(",",nearby.Select(c=>c.name))+" dirty "+dirty;
        if(!dirty&&nearby.Length==0&&EditorSceneManager.SaveScene(scene))report+=" saved";
        File.WriteAllText(Flag+".status",report);
        SceneView.lastActiveSceneView?.LookAt(center+Y*1.85f-root.right*5+root.forward*2,Q.Euler(32,245.72f,0),11,true,true);
    }catch(Exception ex){Undo.RevertAllDownToGroup(group);File.WriteAllText(Flag+".status",ex.ToString());Debug.LogException(ex);}
 }
}
