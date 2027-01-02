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



static class FasilitasPulauA {

 const string Base="Assets/Nature  Paradaise/", Title="Arena dan dermaga", Flag="Library/FasilitasPulauA05";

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
    public void Face(V a,V b,V c,V d,int col,float k=1){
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
    public void Beam(V a,V b,float w,float h,int col){
        V dir=(b-a).normalized;
        if(Mathf.Abs(dir.y)>.999f){Box((a+b)*.5f,new V(w,(b-a).magnitude,w),col);return;}
        V right=V.Cross(Y,dir).normalized*w*.5f,up=V.Cross(dir,right).normalized*h*.5f;
        V[] corners={right-up,right+up,-right+up,-right-up};
        for(int i=0;i<4;i++){
            V u=corners[i],v=corners[(i+1)%4];Face(a+u,a+v,b+v,b+u,col);
        }
        Face(a+corners[3],a+corners[2],a+corners[1],a+corners[0],col);
        Face(b+corners[0],b+corners[1],b+corners[2],b+corners[3],col);
    }
    public Mesh Finish(string name){
        var mesh=new Mesh{name=name};if(pts.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(pts);mesh.SetColors(colors);mesh.SetTriangles(ids,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
 }
 const int White=0xfff4d0,Dark=0x39464a,Wood=0xaf693b;
 static Terrain terrain;
 static Transform root,site;
 static Art art;
 static Material mat;
 static string folder;
 static readonly Q rot=Q.Euler(0,65.720581f,0);
 static V Point(float x,float y)=>new V(315.55065f,0,72.54762f)+rot*new V(-x,0,y)*.26f;
 static float Elev(V p)=>terrain.SampleHeight(p)+terrain.transform.position.y;
 static float H(V p)=>Elev(site.TransformPoint(p))-site.position.y;
 static V On(V p)=>new V(p.x,H(p),p.z);
 static void StartSite(string name,float x,float y,float level=0){
    site=new GameObject(name).transform;site.SetParent(root,false);
    var p=Point(x,y);p.y=level==0?Elev(p):level;
    site.SetPositionAndRotation(p,rot);art=new Art();
 }
 static void Save(){
    Mesh mesh=art.Finish(site.name);
    string path=folder+"/"+site.name+".asset";
    var stored=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    if(stored){
        Undo.RegisterCompleteObjectUndo(stored,Title);
        stored.Clear();stored.SetVertices(mesh.vertices);stored.SetColors(mesh.colors);stored.SetTriangles(mesh.triangles,0);stored.RecalculateNormals();stored.RecalculateBounds();
        EditorUtility.SetDirty(stored);AssetDatabase.SaveAssetIfDirty(stored);
        UnityEngine.Object.DestroyImmediate(mesh);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }else AssetDatabase.CreateAsset(mesh,path);
    site.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
    site.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
 }
 static void Solid(V p,V size,float yaw=0){
    if(yaw==0){var box=site.gameObject.AddComponent<BoxCollider>();box.center=p;box.size=size;return;}
    var g=new GameObject("Pijakan");g.transform.SetParent(site,false);g.transform.localPosition=p;g.transform.localRotation=Q.Euler(0,yaw,0);
    g.AddComponent<BoxCollider>().size=size;
 }
 static Transform Pack(string key,V point,float angle,float scale=1){
    var path=AssetDatabase.FindAssets(key+" t:Prefab",new[]{Base+"Pack"}).Select(AssetDatabase.GUIDToAssetPath).First(p=>Path.GetFileName(p)==key+".prefab");
    var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),site);
    var t=go.transform;t.localRotation=Q.Euler(0,angle,0);t.localScale*=scale;
    t.localPosition=On(point);
    if(!key.StartsWith("TFP_Horse_01")){
        var b=go.GetComponentsInChildren<MeshRenderer>(true).Select(r=>r.bounds).Aggregate((a,v)=>{a.Encapsulate(v);return a;});
        t.position+=site.TransformPoint(On(point))-new V(b.center.x,b.min.y+.035f,b.center.z);
    }
    PrefabUtility.RecordPrefabInstancePropertyModifications(t);return t;
 }
 static void Arena(){
    StartSite("Arena berkuda",550,292);
    var path=new List<(V,V)>();
    void Add(V v,V n)=>path.Add((v,n));
    for(int s=1;s>=-1;s-=2){
        for(int i=0;i<30;i++){
            float a=Mathf.PI*i/30;Add(s*X*8.55f,s*(Z*Mathf.Cos(a)+X*Mathf.Sin(a)));
        }
        for(int i=0;i<30;i++)Add(s*X*(8.55f-17.1f*i/30),-s*Z);
    }
    V P(int i,float radius)=>path[i%120].Item1+path[i%120].Item2*radius;
    float top=.065f;
    for(int i=0;i<120;i++){
        void Strip(float r,float r2,int color)=>art.Face(P(i,r)+Y*top,P(i,r2)+Y*top,P(i+1,r2)+Y*top,P(i+1,r)+Y*top,color);
        Strip(3.45f,3.67f,0x94734a);Strip(3.67f,6.38f,0xc48b53);Strip(6.38f,6.67f,0xa2774c);
        Strip(0,3.45f,0x84a643);
        foreach(float r in new[]{3.51f,6.56f}){
            int step=r<4&&i%60<30?6:3;
            if(i%step!=0)continue;
            V a=P(i,r),b=P(i+step,r);
            if(Mathf.Abs(a.x)<1.5f)continue;
            art.Box(a+Y*.51f,new V(.16f,1.28f,.16f),Wood);
            art.Box(a+Y*1.16f,new V(.19f,.08f,.19f),LightWood);
            if(Mathf.Abs((a+b).x)<3.8f)continue;
            foreach(float height in new[]{.51f,.96f})art.Beam(a+Y*height,b+Y*height,.095f,.14f,0xe6bd81);
        }
    }
    art.Box(new V(0,.005f,0),new V(17.1f,.12f,6.9f),0x84a643);
    Pack("TFP_Horse_Stable_01A",new V(3.55f,0,-16),-90);
    Pack("TFP_Horse_Stable_01A",new V(6.87f,0,-16),-90);
    Pack("TFP_Horse_Stable_01A",new V(10.19f,0,-16),-90);
    Pack("TFP_Hay_Bale_01A",new V(10.22f,0,-11.96f),12,1.8f);
    Pack("TFP_Hay_Bale_01B",new V(9.11f,0,-12.2f),-12,1.7f);
    Pack("TFP_Horse_01A",new V(5,0,-1),-56);
    Pack("TFP_Horse_01C",new V(-4,0,.5f),73);
    Save();
 }
 static void Line(float x,float z,float u,float v,float y=.074f,float width=.095f,int c=White){
    art.Beam(new V(x,y,z),new V(u,y,v),width,.012f,c);
 }
 static void Border(float w,float h,float y=.074f){
    for(int s=1;s>=-1;s-=2){Line(w*s,-h,w*s,h,y);Line(-w,h*s,w,h*s,y);}
 }
 static void Net(float w,float high,float bottom,bool beach){
    int edge=beach?0xff9e35:White;
    foreach(int s in new[]{-1,1}){
        art.Box(new V(w*s,high*.5f,0),new V(.16f,high+.29f,.16f),beach?Wood:Dark);
        art.Box(new V(w*s,high+.15f,0),new V(.19f,.09f,.19f),edge);
        Solid(new V(w*s,high*.5f,0),new V(.16f,high,.16f));
    }
    for(int i=0;i<=60;i++){
        float x=w*(i/30f-1);
        art.Box(new V(x,(high+bottom)*.5f,0),new V(.019f,high-bottom,.019f),Dark);
    }
    for(int j=0;j<=7;j++)art.Box(new V(0,Mathf.Lerp(bottom,high,j/7f),0),new V(w*2,j==7?.085f:.021f,.03f),j==7?edge:Dark);
 }
 static void Tennis(){
    StartSite("Lapangan tenis",847,350);
    art.Box(-Y*.04f,new V(14.2f,.21f,19),0x537e66);
    art.Box(Y*.06f,new V(9.8f,.014f,15.8f),0x527f88);
    Solid(-Y*.04f,new V(14.2f,.21f,19));
    Border(4.9f,7.9f);
    foreach(int s in new[]{-1,1}){
        Line(s*3.68f,-7.9f,s*3.68f,7.9f);
        Line(-3.68f,4.35f*s,3.68f,4.35f*s);
        for(int i=-4;i<=4;i++)art.Box(new V(i*1.7f,.71f,s*9.32f),new V(.11f,1.62f,.11f),Dark);
        foreach(float y in new[]{.38f,.94f,1.47f})
            art.Box(new V(0,y,s*9.32f),new V(13.7f,.077f,.08f),0x9c6743);
        foreach(int end in new[]{-1,1}){
            for(int k=1;k<=4;k++)art.Box(new V(6.8f*s,.56f,end*(9.32f-1.86f*k)),new V(.12f,1.34f,.12f),Dark);
            foreach(float y in new[]{.43f,1.1f})art.Box(new V(s*6.8f,y,end*5.6f),new V(.09f,.11f,7.5f),0x9c6743);
        }
    }
    Line(0,-4.35f,0,4.35f);Net(5.25f,1.07f,.13f,false);Save();
 }
 static void Football(){
    StartSite("Lapangan sepak bola",1112,462);
    for(int j=0;j<10;j++)art.Box(new V(0,-.04f,(j-4.5f)*1.51f),new V(15.8f,.21f,1.51f),j%2==0?0x679749:0x709e4d);
    Solid(-Y*.04f,new V(15.8f,.21f,15.1f));
    Border(6.67f,6.32f);Line(-6.67f,0,6.67f,0);
    for(int i=0;i<48;i++){
        float a=i*Mathf.PI/24,b=(i+1)*Mathf.PI/24;
        Line(1.85f*Mathf.Cos(a),1.85f*Mathf.Sin(a),1.85f*Mathf.Cos(b),1.85f*Mathf.Sin(b));
    }
    art.Box(.076f*Y,new V(.21f,.014f,.21f),White);
    foreach(int s in new[]{-1,1}){
        float z=6.32f*s;
        Line(-3.24f,4.27f*s,3.24f,4.27f*s);
        foreach(int k in new[]{-1,1}){
            Line(3.24f*k,4.27f*s,3.24f*k,z);
            art.Box(new V(k*1.91f,1,z),new V(.125f,2.05f,.125f),White);
            art.Beam(new V(k*1.91f,2,z),new V(k*1.91f,.08f,z+s),.08f,.08f,White);
            Solid(new V(k*1.91f,1,z),new V(.125f,2,.125f));
        }
        art.Box(new V(0,2,z),new V(3.94f,.135f,.135f),White);
        for(int i=0;i<21;i++)art.Beam(new V((i-10)*.19f,2,z),new V((i-10)*.19f,.08f,z+s),.022f,.022f,White);
        for(int i=1;i<=10;i++)art.Box(new V(0,2-.192f*i,z+s*i*.1f),new V(3.8f,.022f,.022f),White);
    }
    Save();
 }
 static void Beach(){
    StartSite("Voli pantai",723,832);
    var td=terrain.terrainData;var org=terrain.transform.position;
    int i=Mathf.RoundToInt((site.position.x-org.x)/td.heightmapScale.x)-54;
    int j=Mathf.RoundToInt((site.position.z-org.z)/td.heightmapScale.z)-54;
    var h=td.GetHeights(i,j,109,109);
    for(int z=0;z<=108;z++)for(int x=0;x<=108;x++){
        var p=site.InverseTransformPoint(org+V.Scale(td.heightmapScale,new V(i+x,0,j+z)));
        float d=Mathf.Max(Mathf.Abs(p.x)-5.6f,Mathf.Abs(p.z)-7.63f);
        float f=1-Mathf.SmoothStep(0,1,d/4);
        h[z,x]=Mathf.Lerp(h[z,x],(site.position.y-org.y)/td.size.y,f);
    }
    td.SetHeights(i,j,h);terrain.Flush();
    Border(4.37f,7.1f,.035f);
    Net(4.99f,2.31f,1.36f,true);
    Save();
 }
 static void Dock(Transform island){
    var old=island.Find("Toko dan Lokasi Pulau A/07 Toko Pancing/Dermaga Toko Pancing");
    if(!old||old.childCount!=14)throw new Exception("Cek modul dermaga sebelum mengganti");
    Undo.RecordObject(old.gameObject,Title);old.gameObject.SetActive(false);
    StartSite("Dermaga lengkung selatan",952,892,17.55f);
    void Deck(Func<float,V> path,int n,float width,int interval){
        V Left(int i){
            V d=path(Mathf.Min(n,i+1)/(float)n)-path(Mathf.Max(0,i-1)/(float)n);
            return V.Cross(Y,d).normalized*width*.5f;
        }
        for(int i=0;i<=n;i++){
            V a=path(i/(float)n),u=Left(i);
            if(i%interval==0||i==n)foreach(int s in new[]{-1,1}){
                V post=a+s*u;
                if(Mathf.Abs(post.x)<1.42f&&Mathf.Abs(post.z)<2.1f||Mathf.Abs(post.x-15.5f)<1.8f&&Mathf.Abs(post.z)<2)continue;
                float depth=Mathf.Max(1,post.y-H(post)+.45f);
                art.Box(post-Y*(depth-.53f)*.5f,new V(.29f,depth+.53f,.29f),0x794228);
                art.Box(post+Y*.536f,new V(.33f,.081f,.33f),0xd59457);
                art.Box(post+Y*.34f,new V(.316f,.095f,.316f),0xe4bc80);
            }
            if(i==n)break;
            V b=path((i+1f)/n),v=Left(i+1);
            int c=i%4==0?0xb57746:i%3==0?0xc68b55:0xb97e4d;
            V r=V.Lerp(a-u,b-v,.145f),l=V.Lerp(a+u,b+v,.145f);
            art.Face(a-u,a+u,l,r,0x784127);
            art.Face(r,l,b+v,b-v,c);
            foreach(int s in new[]{-1,1})art.Beam(a+s*u-Y*.115f,b+s*v-Y*.115f,.155f,.23f,0x794124);
        }
        for(int i=0;i<n;i+=3){
            V a=path(i/(float)n),b=path(Math.Min(i+3,n)/(float)n);
            Solid((a+b)*.5f-Y*.135f,new V(width,.263f,(a-b).magnitude+.24f),Mathf.Atan2(b.x-a.x,b.z-a.z)*Mathf.Rad2Deg);
        }
    }
    Deck(t=>new V(-1.18f*(1-t),.721f*(1-t)-.015f,-11.4f*(1-t)),38,2.94f,10);
    Deck(t=>new V(27.5f*t,0,0),90,2.77f,10);
    Deck(t=>new V(-17.6f*Mathf.Sin(t*1.52f),0,18.2f*(1-Mathf.Cos(t*1.52f))),94,2.9f,10);
    Deck(t=>new V(15.7f+2.9f*Mathf.Sin(1.5f*t),-.025f,14.4f*t),48,2.66f,10);
    Save();
 }
 static bool Covered(V w){
    bool Zone(float x,float y,float width,float depth){
        V p=Q.Inverse(rot)*(w-Point(x,y));
        return Mathf.Abs(p.x)<width&&Mathf.Abs(p.z)<depth;
    }
    return Zone(550,292,15.43f,6.78f)||Zone(528,232,4.4f,3)||Zone(847,350,7.22f,9.66f)||Zone(1112,462,8.03f,7.6f)||Zone(723,832,5.66f,7.64f);
 }
 [MenuItem("Nature Paradise/Pulau A/Pasang arena dan dermaga")]
 static void Build(){
    var scene=SceneManager.GetActiveScene();
    if(scene.path!=Base+"Map/Scenes/World/Map.unity"||EditorApplication.isPlayingOrWillChangePlaymode)return;
    var island=scene.GetRootGameObjects().Single(o=>o.name=="Pulau_A").transform;
    if(island.Find(Title))return;
    bool dirty=scene.isDirty;
    Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
    try{
        terrain=island.GetComponentsInChildren<Terrain>().Single(t=>t.name=="Terrain_A");
        var td=terrain.terrainData;
        if(td.name!="Terrain Pulau A Sawah"||Mathf.Abs(Elev(Point(723,832))-18)>.45f)throw new Exception("Periksa terrain");
        Undo.RegisterCompleteObjectUndo(td,Title);
        root=new GameObject(Title).transform;root.SetParent(island,false);
        Undo.RegisterCreatedObjectUndo(root.gameObject,Title);
        folder=Base+"Map/FasilitasPulauA";
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Base+"Map/FasilitasPulauA.shader");
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader");
        mat=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Fasilitas Pulau A.mat");if(!mat)throw new Exception("material");
        Arena();Tennis();Football();Beach();Dock(island);
        var org=terrain.transform.position;
        td.SetTreeInstances(td.treeInstances.Where(tree=>!Covered(org+V.Scale(tree.position,td.size))).ToArray(),false);
        foreach(string cat in new[]{"Pepohonan desa","Semak dan bunga","Vegetasi bibir tebing"}){
            var g=island.Find("Permukiman dan Tebing Pulau A/"+cat);
            if(g)foreach(Transform t in g)if(t.gameObject.activeSelf&&Covered(t.position)){
                Undo.RecordObject(t.gameObject,Title);t.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
            }
        }
        int res=td.detailResolution;
        foreach(Transform t in root){
            if(t==site)continue;
            int x0=Mathf.FloorToInt((t.position.x-org.x-22)/td.size.x*res),z0=Mathf.FloorToInt((t.position.z-org.z-22)/td.size.z*res);
            int n=Mathf.CeilToInt(res*44/td.size.x);
            for(int layer=0;layer<td.detailPrototypes.Length;layer++){
                var d=td.GetDetailLayer(x0,z0,n,n,layer);
                for(int z=0;z<n;z++)for(int x=0;x<n;x++)if(d[z,x]>0&&Covered(org+new V((x0+x+.5f)*td.size.x/res,0,(z0+z+.5f)*td.size.z/res)))d[z,x]=0;
                td.SetDetailLayer(x0,z0,layer,d);
            }
        }
        EditorUtility.SetDirty(td);AssetDatabase.SaveAssetIfDirty(td);

        Undo.CollapseUndoOperations(group);EditorSceneManager.MarkSceneDirty(scene);
        string report="dirty "+dirty;
        foreach(Transform t in root)report+="\n"+t.name+" "+t.position+" "+t.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
        File.WriteAllText(Flag+".status",report);
        SceneView.lastActiveSceneView?.LookAt(root.GetChild(0).position+Y-rot*Z*5,Q.Euler(48,245.72f,0),16,true,true);
    }catch(Exception ex){Undo.RevertAllDownToGroup(group);File.WriteAllText(Flag+".status",ex.ToString());Debug.LogException(ex);}
 }
}


