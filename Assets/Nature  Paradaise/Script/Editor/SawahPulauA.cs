using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

static class SawahPulauA
{
    const string Base = "Assets/Nature  Paradaise/";
    const string Flag = "Library/SawahPulauA01";
    const string Title = "Sawah Barat";
#pragma warning disable CS0649
    [Serializable] class Plan { public int x,z,n; public float[] old,height,margin; public Shape[] plots,canals; }
    [Serializable] class Shape {
        public float[] points,height;
        public float level;
        public string stage;
        public Vector3[] Path() => Enumerable.Range(0,points.Length/2).Select(i=>new Vector3(points[i*2],height?.Length>0?height[i]:level,points[2*i+1])).ToArray();
    }
#pragma warning restore CS0649
    static Vector3 Map(float x,float y) => new Vector3(315.55065f,0,72.54762f)+Quaternion.Euler(0,65.720581f,0)*new Vector3(-x,0,y)*.26f;
    static readonly Vector3 Center=Map(315,535)+Vector3.up*25;
    class Batch {
        readonly List<Vector3> v=new();
        readonly List<Color> c=new();
        readonly List<int> ids=new();
        public int Add(Vector3 p,Color color){v.Add(p-Center);c.Add(color);return v.Count-1;}
        public void Tri(int a,int b,int d){ids.Add(a);ids.Add(b);ids.Add(d);}
        public void Strip(int a,int b){Tri(a,a+1,b);Tri(b,a+1,b+1);}
        public void Save(Transform root,string name,Material mat,string folder){
            var mesh=new Mesh{name=name};
            if(v.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(ids,0);mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");
            var g=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            g.transform.SetParent(root,false);
            g.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.GetComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
    static bool Interior(Vector3 p,Vector3[] a){
        bool inside=false;
        for(int k=0;k<a.Length;k++){
            var l=a[k];var r=a[(k+1)%a.Length];
            if((l.z>p.z)!=(r.z>p.z)&&p.x<l.x+(p.z-l.z)*(r.x-l.x)/(r.z-l.z))inside=!inside;
            if((l+Vector3.Project(p-l,r-l)-p).sqrMagnitude<.085f&&Vector3.Dot(p-l,r-l)>=0&&Vector3.Dot(p-r,l-r)>=0)return false;
        }
        return inside;
    }
    static Color Tint(float r,float g,float b,float a){
        var col=new Color(r,g,b,a);
        return QualitySettings.activeColorSpace==ColorSpace.Linear?col.linear:col;
    }
    static int Fields(Plan plan,Transform root,Material mat,string folder){
        var water=new Batch();
        var rand=new System.Random(731);
        float R()=> (float)rand.NextDouble();
        int count=0,idx=0;
        foreach(var shape in plan.plots){
            ++idx;
            var a=shape.Path();
            var mid=a.Aggregate(Vector3.zero,(p,b)=>p+b)/a.Length;
            bool gold=shape.stage=="Ready",young=shape.stage=="Sprout";
            int center=water.Add(mid,young?Tint(.31f,.66f,.58f,0):Tint(.32f,.62f,.51f,0));
            foreach(var p in a)water.Add(p+(p-mid).normalized*.14f,Tint(.36f,.49f,.29f,0));
            for(int i=0;i<a.Length;i++)water.Tri(center,center+1+i,center+1+(i+1)%a.Length);
            if(string.IsNullOrEmpty(shape.stage))continue;
            var batch=new Batch();
            var yaw=Quaternion.Euler(0,65.72f+R()*9-4,0);
            float gap=young?.52f:.62f;
            for(float z=-8;z<8;z+=gap)
            for(float x=-16;x<16;x+=gap){
                var p=mid+yaw*new Vector3(x+.12f*(R()-.5f),0,z+.12f*(R()-.5f));
                if(!Interior(p,a))continue;
                count++;
                float size=(young?.37f:gold?1.04f:.81f)*(.85f+.25f*R());
                var tip=gold?Tint(.99f,.79f,.23f,1):Tint(.58f+.18f*R(),.84f,.23f,1);
                var foot=gold?Tint(.51f,.49f,.12f,.5f):Tint(.18f,.41f,.13f,.5f);
                for(int k=0;k<10;k++){
                    var dir=Quaternion.Euler(0,k*137.5f+R()*32,0)*Vector3.forward;
                    var side=Vector3.Cross(dir,Vector3.up)*(young?.024f:.044f);
                    var b=p+dir*(young?.035f:.08f);
                    float len=size*(.56f+.5f*R());
                    var bend=b+dir*len*.15f+Vector3.up*len*.66f;
                    int f=batch.Add(b-side-Vector3.up*.04f,foot);
                    batch.Add(b+side-Vector3.up*.04f,foot);
                    batch.Add(bend-side,Color.Lerp(foot,tip,.65f));batch.Add(bend+side,Color.Lerp(foot,tip,.65f));
                    batch.Strip(f,f+2);
                    batch.Tri(f+2,f+3,batch.Add(b+dir*len*(.18f+.32f*R())+Vector3.up*len,tip));
                    if(gold&&k%3==0){
                        var head=b+Vector3.up*len+dir*len*.25f;
                        int m=batch.Add(head-side,tip);
                        batch.Add(head+side,tip);
                        batch.Tri(m,m+1,batch.Add(head+dir*.17f-Vector3.up*.13f,Tint(1,.65f,.14f,1)));
                    }
                }
            }
            batch.Save(root,"Petak "+idx+" "+shape.stage,mat,folder);
        }
        foreach(var line in plan.canals){
            var a=line.Path();
            int prev=-1;
            for(int i=0;i<a.Length;i++){
                var side=Vector3.Cross(Vector3.up,a[Math.Min(a.Length-1,i+1)]-a[Math.Max(0,i-1)]).normalized*.59f;
                var col=Tint(.21f,.59f,.56f,0);
                int v=water.Add(a[i]-side,col);water.Add(a[i]+side,col);
                if(prev>=0)water.Strip(prev,v);
                prev=v;
            }
        }
        water.Save(root,"Irigasi dan genangan",mat,folder);
        return count;
    }
    static void Props(Transform root,Terrain terrain){
        void Place(string key,float x,float y,float angle,float height,bool plank=false){
            string name="TFP_"+key;
            string path=AssetDatabase.FindAssets(name+" t:Prefab",new[]{Base+"Pack"}).Select(AssetDatabase.GUIDToAssetPath).First(p=>Path.GetFileNameWithoutExtension(p)==name);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),root);
            var t=go.transform;
            Bounds BoundsOf()=>go.GetComponentsInChildren<MeshRenderer>(true).Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            t.rotation=Quaternion.identity;
            var size=BoundsOf().size;
            if(plank){
                bool along=size.x>size.z;
                t.localScale=Vector3.Scale(t.localScale,new Vector3((along?1.84f:.32f)/size.x,.12f/size.y,(along?.32f:1.84f)/size.z));
                if(!along)angle+=90;
                foreach(var c in go.GetComponentsInChildren<Collider>()) {c.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
            }else t.localScale*=height/size.y;
            t.rotation=Quaternion.Euler(0,65.72f+angle,0);
            var b=BoundsOf();var p=Map(x,y);
            p.y=plank?height:terrain.SampleHeight(p)+terrain.transform.position.y-.04f;
            t.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        Place("Scarecrow_01A_Static",254,545,12,1.85f);
        Place("Water_Pump_01A",385,482,-32,1.16f);
        Place("Bucket_Wood_01A",388,484,15,.45f);
        Place("Sack_Pile_01A",357,596,7,.8f);
        Place("Wheelbarrow_01A",365,597,-53,.94f);
        for(int k=-1;k<=1;k++)Place("Wooden_Plank_01A",316+k*.7f,565+k*1.06f,-34,25.49f,true);
        var cross=new GameObject("Lintasan pematang");
        cross.transform.SetParent(root,false);
        cross.transform.SetPositionAndRotation(Map(316,565)+Vector3.up*25.55f,Quaternion.Euler(0,31.72f,0));
        cross.AddComponent<BoxCollider>().size=new Vector3(1.83f,.12f,.96f);
    }
    static void Finish(Terrain t,Plan plan){
        var td=t.terrainData;
        if(td.name!="Terrain Pulau A Sawah")return;
        Undo.RecordObject(t,Title);
        t.heightmapPixelError=Mathf.Min(t.heightmapPixelError,1f);
        var lines=plan.canals.Select(l=>l.Path()).ToArray();
        float Nearest(Vector3 pos,out float y){
            float min=100;
            y=0;
            foreach(var line in lines)for(int i=1;i<line.Length;i++){
                Vector3 v=line[i]-line[i-1],w=pos-line[i-1];
                v.y=w.y=0;
                float u=Mathf.Clamp01(Vector3.Dot(v,w)/v.sqrMagnitude);
                float d=(w-u*v).magnitude;
                if(d<min){min=d;y=Mathf.Lerp(line[i-1].y,line[i].y,u);}
            }
            return min;
        }
        var h=td.GetHeights(plan.x,plan.z,plan.n,plan.n);
        var origin=t.transform.position;
        for(int z=0;z<plan.n;z++)for(int x=0;x<plan.n;x++){
            if(plan.margin[z*plan.n+x]>.4f)continue;
            var pt=origin+Vector3.Scale(new Vector3(x+plan.x,0,z+plan.z),td.heightmapScale);
            float d=Nearest(pt,out float y);
            if(d<.56f)h[z,x]=Mathf.Min(h[z,x],(y-origin.y-.19f+.23f*Mathf.SmoothStep(0,1,(d-.23f)/.33f))/td.size.y);
        }
        td.SetHeights(plan.x,plan.z,h);
        td.SetTreeInstances(td.treeInstances.Where(tree=>Nearest(origin+Vector3.Scale(tree.position,td.size),out _)>2.15f).ToArray(),false);
        foreach(var r in t.transform.root.GetComponentsInChildren<MeshRenderer>()){
            if((r.bounds.center-Center).sqrMagnitude>1200||r.bounds.size.magnitude>16)continue;
            if(Nearest(r.bounds.center,out _)>1.9f)continue;
            if(!System.Text.RegularExpressions.Regex.IsMatch(r.name,"Pinggir sawah|Rock|Batu|Tree|Bush|Birch|Oak",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
            var go=PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject)??r.gameObject;
            if(go.transform.childCount>20||go.transform==t.transform.root)continue;
            Undo.RecordObject(go,Title);go.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        }
        EditorUtility.SetDirty(td);AssetDatabase.SaveAssetIfDirty(td);t.Flush();
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
    }
    [MenuItem("Nature Paradise/Pulau A/Pasang Sawah Barat")]
    static void Install(){
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!=Base+"Map/Scenes/World/Map.unity")return;
        var island=scene.GetRootGameObjects().Single(t=>t.name=="Pulau_A").transform;
        if(island.Find(Title))return;
        bool dirty=scene.isDirty;
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        try{
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(Base+"Script/Editor/SawahPulauA.json"));
            var terrain=island.GetComponentsInChildren<Terrain>().Single(t=>t.name=="Terrain_A");
            var source=terrain.terrainData;
            var origin=terrain.transform.position;
            int n=plan.n;
            var heights=source.GetHeights(plan.x,plan.z,n,n);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                int k=z*n+x;
                if(Mathf.Abs(plan.height[k]-plan.old[k])<.001f)continue;
                if(Mathf.Abs(origin.y+heights[z,x]*source.size.y-plan.old[k])>.04f)throw new InvalidDataException("Kontur sawah berubah "+k);
                heights[z,x]=(plan.height[k]-origin.y)/source.size.y;
            }
            float Margin(Vector3 p){
                Vector3 v=p-origin;
                int x=Mathf.RoundToInt(v.x/source.heightmapScale.x)-plan.x,z=Mathf.RoundToInt(v.z/source.heightmapScale.z)-plan.z;
                return x<0||x>=n||z<0||z>=n?100:plan.margin[z*n+x];
            }
            var folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Base+"Map","SawahBarat"));
            if(string.IsNullOrEmpty(folder))throw new IOException("Folder sawah");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Base+"Map/Sawah.shader");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Shader sawah");
            var mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,folder+"/Padi dan air.mat");
            var root=new GameObject(Title);
            root.transform.SetParent(island,false);root.transform.position=Center;
            Undo.RegisterCreatedObjectUndo(root,Title);
            int count=Fields(plan,root.transform,mat,folder);
            var tdPath=folder+"/Terrain Pulau A Sawah.asset";
            if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),tdPath))throw new IOException("Salinan terrain gagal");
            var td=AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            td.name="Terrain Pulau A Sawah";
            td.SetHeights(plan.x,plan.z,heights);
            td.SetTreeInstances(source.treeInstances.Where(t=>Margin(origin+Vector3.Scale(source.size,t.position))>1).ToArray(),false);
            int res=td.detailResolution;
            int x0=plan.x*res/(td.heightmapResolution-1),z0=plan.z*res/(td.heightmapResolution-1);
            int len=Mathf.CeilToInt(n*res/(td.heightmapResolution-1f));
            for(int layer=0;layer<td.detailPrototypes.Length;layer++){
                var map=td.GetDetailLayer(x0,z0,len,len,layer);
                for(int z=0;z<len;z++)for(int x=0;x<len;x++)
                    if(Margin(origin+new Vector3((x0+x+.5f)*td.size.x/res,0,(z0+z+.5f)*td.size.z/res))<.42f)map[z,x]=0;
                td.SetDetailLayer(x0,z0,layer,map);
            }
            
            var collider=terrain.GetComponent<TerrainCollider>();
            Undo.RecordObjects(new UnityEngine.Object[]{terrain,collider},Title);
            terrain.terrainData=td;collider.terrainData=td;terrain.Flush();
            Props(root.transform,terrain);
            foreach(var plot in plan.plots){
                var path=plot.Path();
                var g=new GameObject("Batas vegetasi");
                g.transform.SetParent(root.transform,false);
                g.transform.rotation=Quaternion.Euler(0,65.72f,0);
                var box=g.AddComponent<BoxCollider>();box.enabled=false;
                var bounds=new Bounds(g.transform.InverseTransformPoint(path[0]),Vector3.zero);
                foreach(var p in path)bounds.Encapsulate(g.transform.InverseTransformPoint(p));
                box.center=bounds.center;box.size=bounds.size+Vector3.up;
                g.AddComponent<TerrainVegetationExclusion>().padding=.32f;
            }
            int hidden=0;
            foreach(var path in new[]{"Permukiman dan Tebing Pulau A/Pepohonan desa","Permukiman dan Tebing Pulau A/Semak dan bunga","Permukiman dan Tebing Pulau A/Vegetasi bibir tebing","Permukiman dan Tebing Pulau A/Tebing darat","Vegetasi dan Formasi Batu Pulau A/Batu Besar/Pinggir sawah","Permukiman dan Tebing Pulau A/Jalan desa","Detail Jalan Pulau A"}){
                var parent=island.Find(path);
                if(!parent)continue;
                foreach(Transform child in parent){
                    if(child.name=="Lapisan kontur")continue;
                    bool nested=child.name.StartsWith("Sektor ")||path=="Detail Jalan Pulau A";
                    foreach(Transform t in nested?child.Cast<Transform>().ToArray():new[]{child}){
                        float d=Margin(t.name.StartsWith("Batu ") && t.TryGetComponent<MeshRenderer>(out var rock)?rock.bounds.center:t.position);
                        if(d>4.7f||!t.gameObject.activeSelf)continue;
                        if(d<.85f || (path.EndsWith("Pepohonan desa") && d<2.25f)){
                            Undo.RecordObject(t.gameObject,Title);t.gameObject.SetActive(false);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);hidden++;
                        }else{
                            float dy=td.GetInterpolatedHeight((t.position.x-origin.x)/td.size.x,(t.position.z-origin.z)/td.size.z)-source.GetInterpolatedHeight((t.position.x-origin.x)/td.size.x,(t.position.z-origin.z)/td.size.z);
                            if(Mathf.Abs(dy)<.01f)continue;
                            Undo.RecordObject(t,Title);t.position+=Vector3.up*dy;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                        }
                    }
                }
            }
            EditorUtility.SetDirty(td);AssetDatabase.SaveAssetIfDirty(td);
            Finish(terrain,plan);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            string report=$"8 petak, {count} rumpun, {hidden} tertutup, {folder}";
            if(!dirty&&EditorSceneManager.SaveScene(scene))report+=" saved";
            File.WriteAllText(Flag+".status",report);
            Debug.Log(report);
        }catch(Exception ex){
            Undo.RevertAllDownToGroup(group);
            File.WriteAllText(Flag+".status",ex.ToString());Debug.LogException(ex);
        }
    }
}
