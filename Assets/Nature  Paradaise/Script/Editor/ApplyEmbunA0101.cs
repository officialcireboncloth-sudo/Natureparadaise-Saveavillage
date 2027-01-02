using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;
using System;
[InitializeOnLoad]
static class ApplyEmbunA0101 {
 const string Data="Assets/Nature  Paradaise/Script/Editor/EmbunLayoutA.json";
 const string Receipt="Library/EmbunRidge03.status";
 const string Title="Permukiman dan Tebing Pulau A";
 #pragma warning disable CS0649
 [Serializable] class Job { public Entry[] items; public Tile[] tiles; }
 [Serializable] class Tile { public string id; public float[] xyz; public int[] tri; }
 [Serializable] class Entry { public string group,key,tag,guid,mat; public float x,y,z,yaw; public float[] size; }
 #pragma warning restore CS0649
 static ApplyEmbunA0101(){
   EditorApplication.delayCall+=Pending;
   EditorApplication.delayCall+=PersistTiles;
   EditorSceneManager.sceneOpened+=(scene,mode)=>EditorApplication.delayCall+=Pending;
 }
 static void Pending(){
   if(File.Exists("Library/EmbunA.pending") && !File.Exists(Receipt)) Run();
 }
 [MenuItem("Nature Paradise/Pulau A/Pasang Permukiman dan Tebing")]
 static void Install(){ Run(); }
 static T Asset<T>(string guid) where T:UnityEngine.Object {
 var v=AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
 if(!v)throw new Exception("Missing "+guid);
 return v;
 }
 static void Run(){
 if(EditorApplication.isPlayingOrWillChangePlaymode)return;
 var scene=SceneManager.GetActiveScene();
 if(scene.path!="Assets/Nature  Paradaise/Map/Scenes/World/Map.unity")return;
 var island=scene.GetRootGameObjects().Single(r=>r.name=="Pulau_A").transform;
 var village=island.Find(Title);
 if(village && village.Find("Tebing darat/Lapisan kontur"))return;
 var previous=village?village.Find("Tebing darat"):null;
 if(previous && (previous.GetComponentsInChildren<MeshFilter>(true).Length!=243 ||
    previous.GetComponentsInChildren<Transform>(true).Any(t=>t!=previous && !t.name.StartsWith("Sektor ") && !t.name.StartsWith("Batu "))))
    throw new Exception("Tebing darat sudah diubah, periksa dahulu.");
 var dirty=scene.isDirty;
 GameObject root=null;
 try{
 File.WriteAllText(Receipt,"Preparing, dirty="+dirty);
 var layout=JsonUtility.FromJson<Job>(File.ReadAllText(Data));
 var items=layout.items;
 if(items.Length!=918 || layout.tiles.Length!=58)throw new Exception("Invalid Embun layout");
 var terrain=island.GetComponentsInChildren<Terrain>().Single(t=>t.name=="Terrain_A");
 foreach(var e in items.Where(x=>x.tag=="house")){
 var y=terrain.SampleHeight(new Vector3(e.x,e.y,e.z))+terrain.transform.position.y;
 if(Mathf.Abs(y-e.y)>.22f)throw new Exception("Terrain changed "+e.group+" "+y);
 }
 root=new GameObject(village?"Tebing darat":Title);
 root.transform.SetParent(village?village:island,false);
 if(village)items=items.Where(e=>e.tag=="rock").ToArray();
 foreach(var e in items){
 var parent=root.transform;
 foreach(var part in e.group.Split('/').Skip(village?1:0)){
 var sub=parent.Find(part);
 if(!sub){sub=new GameObject(part).transform;sub.SetParent(parent,false);}
 parent=sub;
 }
 var pos=new Vector3(e.x,e.y,e.z);
 var rot=Quaternion.Euler(0,e.yaw,0);
 var size=new Vector3(e.size[0],e.size[1],e.size[2]);
 if(e.tag=="rock"){
 var mesh=AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(e.guid)).OfType<Mesh>().Single();
 var g=new GameObject("Batu "+e.key);
 g.transform.SetParent(parent,false);
 var scale=new Vector3(size.x/mesh.bounds.size.x,size.y/mesh.bounds.size.y,size.z/mesh.bounds.size.z);
 g.transform.localScale=scale;
 g.transform.SetPositionAndRotation(pos-rot*Vector3.Scale(mesh.bounds.center,scale),rot);
 g.AddComponent<MeshFilter>().sharedMesh=mesh;
 g.AddComponent<MeshRenderer>().sharedMaterial=Asset<Material>(e.mat);
 continue;
 }
 var obj=(GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(e.guid),parent);
 obj.transform.SetPositionAndRotation(pos,rot);
 obj.transform.localScale=size;
 PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
 if(e.tag=="house"){
 var block=obj.AddComponent<BoxCollider>();
 block.size=new Vector3(6.1f,3.3f,5.02f);
 block.center=new Vector3(0,1.61f,0);
 obj.AddComponent<TerrainVegetationExclusion>();
 }
 }
 var backing=new GameObject("Lapisan kontur").transform;
 backing.SetParent(village?root.transform:root.transform.Find("Tebing darat"),false);

 var material=Asset<Material>(items.First(e=>e.tag=="rock").mat);
 var meshes=BuildTiles(layout,terrain);
 foreach(var tile in layout.tiles){
    var mesh=meshes["Kontur "+tile.id];
    if(mesh.vertexCount*3!=tile.xyz.Length)throw new Exception(mesh.name);
    var obj=new GameObject(mesh.name);
    obj.transform.SetParent(backing,false);
    obj.transform.position=terrain.transform.position;
    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
    obj.AddComponent<MeshRenderer>().sharedMaterial=material;
 }
 if(root.GetComponentsInChildren<MeshRenderer>(true).Any(r=>r.sharedMaterials.Any(m=>!m)))throw new Exception("Missing material");
 Undo.IncrementCurrentGroup();
 int step=Undo.GetCurrentGroup();
 Undo.RegisterCreatedObjectUndo(root,Title);
 if(previous)Undo.DestroyObjectImmediate(previous.gameObject);
 Undo.CollapseUndoOperations(step);
 EditorSceneManager.MarkSceneDirty(scene);
 var report=items.Length+" placed, "+island.GetComponentsInChildren<TerrainVegetationExclusion>().Length+" guards, "+meshes.Count+" contour meshes";
 File.WriteAllText(Receipt,report+" in scene");
 if(!dirty && EditorSceneManager.SaveScene(scene))File.WriteAllText(Receipt,report+" saved");
 Debug.Log("Pulau A "+File.ReadAllText(Receipt)+(dirty?". Simpan Map untuk menyertakan perubahan.":""));
 }catch(Exception ex){
 if(root && !File.ReadAllText(Receipt).Contains("placed"))UnityEngine.Object.DestroyImmediate(root);
 File.WriteAllText(Receipt,ex.ToString());Debug.LogException(ex);
 }
 }

 static System.Collections.Generic.Dictionary<string,Mesh> BuildTiles(Job layout,Terrain terrain){
    var result=new System.Collections.Generic.Dictionary<string,Mesh>();
    const string folder="Assets/Nature  Paradaise/Map/TerrainData/Pulau_A";
    if(!AssetDatabase.IsValidFolder(folder+"/KonturDesa"))AssetDatabase.CreateFolder(folder,"KonturDesa");
    foreach(var tile in layout.tiles){
       var path=folder+"/KonturDesa/Kontur "+tile.id+".asset";
       var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
       if(!mesh){
          if(File.Exists(path))throw new IOException(path);
       mesh=new Mesh {name="Kontur "+tile.id};
       var pts=new Vector3[tile.xyz.Length/3];
       var uv=new Vector2[pts.Length];
       for(int i=0;i<pts.Length;i++){
          int k=i*3;
          var p=new Vector3(tile.xyz[k],tile.xyz[k+1],tile.xyz[k+2]);
          pts[i]=p-terrain.transform.position;
          uv[i]=new Vector2(p.x,p.z)*.25f;
       }
       mesh.vertices=pts;mesh.triangles=tile.tri;mesh.uv=uv;
       mesh.colors=Enumerable.Repeat(Color.white,pts.Length).ToArray();
       mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();

          AssetDatabase.CreateAsset(mesh,path);
       }
       if(!File.Exists(path)||mesh.vertexCount*3!=tile.xyz.Length)throw new IOException(path);
       result.Add("Kontur "+tile.id,mesh);
    }
    return result;
 }
 static void PersistTiles(){
    const string receipt="Library/EmbunVerified05.status";
    var scene=SceneManager.GetActiveScene();
    if(EditorApplication.isPlayingOrWillChangePlaymode||File.Exists(receipt)||!File.Exists("Library/RoadsideA01.pending")||scene.path!="Assets/Nature  Paradaise/Map/Scenes/World/Map.unity")return;
    var island=scene.GetRootGameObjects().Single(r=>r.name=="Pulau_A").transform;
    var backing=island.Find(Title+"/Tebing darat/Lapisan kontur");
    var roads=island.Find("Detail Jalan Pulau A");
    if(!backing||!roads)return;
    try{
       var tiles=BuildTiles(JsonUtility.FromJson<Job>(File.ReadAllText(Data)),island.GetComponentsInChildren<Terrain>().Single(t=>t.name=="Terrain_A"));
       var filters=backing.GetComponentsInChildren<MeshFilter>();
       foreach(var f in filters)if(f.name=="EmbunRidge02")f.name="Kontur 0_576";
       if(filters.Length!=tiles.Count||filters.Any(f=>!tiles.ContainsKey(f.name)))throw new Exception("Unexpected tiles "+filters.Length+" "+string.Join(",",filters.Select(f=>f.name)));
       foreach(var f in filters){ f.sharedMesh=tiles[f.name]; EditorUtility.SetDirty(f); }
       EditorSceneManager.MarkSceneDirty(scene);
       const string copy="Assets/Nature  Paradaise/Map/Scenes/World/RoadsideA_Snapshot_0101.unity";
       if(File.Exists(copy)||!EditorSceneManager.SaveScene(scene,copy,true))throw new IOException("Snapshot failed");
       File.Copy(copy,"Library/RoadsideA_Snapshot_0101.unity",false);
       AssetDatabase.DeleteAsset(copy);
       File.WriteAllText(receipt,filters.Length+" tiles + "+roads.childCount+" streets in snapshot");
    }catch(Exception ex){ File.WriteAllText(receipt,ex.ToString());Debug.LogException(ex); }
 }
}

