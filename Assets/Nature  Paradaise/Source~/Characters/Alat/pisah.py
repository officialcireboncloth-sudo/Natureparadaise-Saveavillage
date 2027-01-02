# Labels every face skin / hair / top / shorts / shoes by texture colour and height, smooths the labels, and photographs them.
import bpy,sys,math,numpy as np
from mathutils import Matrix,Vector
D=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=D+'/tripo/badan.fbx');m=[o for o in bpy.data.objects if o.type=='MESH'][0];me=m.data
R=Matrix.Rotation(-math.pi/2,4,'Z')@m.matrix_world;m.matrix_world=Matrix.Identity(4);me.transform(R)
n=len(me.polygons);im=[i for i in bpy.data.images if i.size[0]][0];W,H=im.size;px=np.empty(W*H*4,np.float32);im.pixels.foreach_get(px);px=px.reshape(H,W,4)
uv=np.empty(len(me.loops)*2,np.float32);me.uv_layers[0].data.foreach_get('uv',uv);uv=uv.reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*H).astype(int),0,H-1),np.clip((uv[:,0]*W).astype(int),0,W-1),:3]
ce=np.empty(n*3,np.float32);me.polygons.foreach_get('center',ce);ce=ce.reshape(-1,3);z=ce[:,2]
mx=c.max(1);sat=(mx-c.min(1))/np.maximum(mx,1e-3);print('WARNA',[(round(float(np.percentile(mx[(z>a)&(z<b)],50)),2),round(float(np.percentile(sat[(z>a)&(z<b)],50)),2)) for a,b in((0,.05),(.15,.22),(.32,.45),(.55,.7),(.83,.86),(.93,1))])
skin=(sat>.38)&(mx>.28)
L=np.where(skin,0,np.where(z>.80,1,np.where(z>.515,2,np.where(z>.2,3,4))))
# neighbours
k=np.array([p.vertices[:] for p in me.polygons]);ed={}
nb=[[] for _ in range(n)]
for f,t in enumerate(k):
    for a,b in((0,1),(1,2),(2,0)):
        e=(min(t[a],t[b]),max(t[a],t[b]));g=ed.pop(e,None)
        if g is None: ed[e]=f
        else: nb[f].append(g);nb[g].append(f)
N=np.array([(q+[i]*3)[:3] for i,q in enumerate(nb)])
for _ in range(12):
    v=np.zeros((n,5));np.add.at(v,(np.arange(n),L),1.5)
    for j in range(3):np.add.at(v,(np.arange(n),L[N[:,j]]),1)
    L=v.argmax(1)
# small islands take their surroundings' label
for turn in range(3):
    seen=np.full(n,-1);isl=0
    for s in range(n):
        if seen[s]>=0:continue
        st=[s];seen[s]=isl;mem=[s]
        while st:
            f=st.pop()
            for g in N[f]:
                if seen[g]<0 and L[g]==L[s]:seen[g]=isl;st.append(g);mem.append(g)
        if len(mem)<700:
            bd=[L[g] for f in mem for g in N[f] if L[g]!=L[s]]
            if bd:L[mem]=np.bincount(bd).argmax()
        isl+=1
print('JUMLAH',np.bincount(L,minlength=5));np.save(D+'/label.npy',L)
cols=[(.9,.6,.4),(.15,.1,.1),(.3,.5,.9),(.3,.8,.3),(.9,.3,.3)];me.materials.clear()
for i,q in enumerate(cols):mt=bpy.data.materials.new(str(i));mt.diffuse_color=(*q,1);me.materials.append(mt)
me.polygons.foreach_set('material_index',L.astype(np.int32));me.update()
bpy.ops.wm.save_as_mainfile(filepath=D+'/label.blend')
s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH';s.display.shading.color_type='MATERIAL';s.render.resolution_x=450;s.render.resolution_y=900;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');cam=bpy.data.objects.new('c',cd);s.collection.objects.link(cam);s.camera=cam;cd.type='ORTHO';cd.ortho_scale=1.05
for i,d in enumerate([(0,-1,0),(-1,0,0),(0,1,0),(1,0,0)]):
    v=Vector(d);cam.location=Vector((0,0,.5))+v*5;cam.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/l_{i}.png';bpy.ops.render.render(write_still=True)
