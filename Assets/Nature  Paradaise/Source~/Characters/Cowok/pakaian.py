# Separate garments (shirt, jeans, boots): thinned, inner lining removed, laid on the plain body in its T-pose, then moved with it onto the player's rest pose.
import bpy,sys,math,numpy as np
from mathutils import Vector,bvhtree,kdtree
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/karakter.blend');S=bpy.context.scene;rig=bpy.data.objects['Armature'];body=bpy.data.objects['Badan'];P='mixamorig:'
bt=np.load(D+'/badan_t.npy');W=np.load(D+'/badan_w.npy');L=np.load(D+'/badan_L.npy');O=np.load(D+'/badan_o.npy');names=[str(x) for x in np.load(D+'/nama.npy')];rng=np.random.default_rng(3)
def act(o):bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def sl(p,a,at,hw,mask):  # box centre and size of a slice, None if empty
    q=p[(abs(p[:,a]-at)<hw)&mask(p)];return None if len(q)<4 else ((q.min(0)+q.max(0))/2,q.max(0)-q.min(0))
def follow(g,a,rangs,mask,axes,hw=.012,fade=.03):
    zs=np.arange(rangs[0],rangs[1],.008);d=[]
    for z in zs:
        x,y=sl(g,a,z,hw,mask),sl(bt,a,z,hw,mask);d.append((y[0]-x[0]) if x and y else np.full(3,np.nan))
    d=np.array(d);ok=~np.isnan(d[:,0]);d=np.stack([np.interp(zs,zs[ok],d[ok,i]) for i in range(3)],1);k=np.ones(7)/7;d=np.stack([np.convolve(np.pad(d[:,i],3,'edge'),k,'valid') for i in range(3)],1)
    m=mask(g);off=np.stack([np.interp(g[:,a],zs,d[:,i]) if i in axes else np.zeros(len(g)) for i in range(3)],1);return off*m[:,None]
def load(n,tris):
    with bpy.data.libraries.load(f'{D}/{n}.blend') as (a,b):b.objects=[x for x in a.objects if x.startswith('tripo')]
    o=b.objects[0];S.collection.objects.link(o);o.parent=None;bpy.context.view_layer.update();M=o.matrix_world.copy();me=o.data;me.transform(M);o.matrix_world.identity();v=np.array([x.co[:] for x in me.vertices]);v=np.stack([v[:,1],-v[:,0],v[:,2]],1);me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update();me.uv_layers[0].name='UVMap';hi=o.copy();hi.data=me.copy();S.collection.objects.link(hi)
    act(o);md=o.modifiers.new('d','DECIMATE');md.ratio=tris/len(me.polygons);bpy.ops.object.modifier_apply(modifier='d')
    for m in me.materials:
        for q in m.node_tree.nodes:
            if q.type=='TEX_IMAGE' and q.image.size[0]>1024:q.image.scale(1024,1024)
    return o,hi
def lining(o,keep=3):
    me=o.data;v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:] for p in me.polygons]);t=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());r=rng.normal(size=(28,3));r/=np.linalg.norm(r,axis=1)[:,None];see=np.zeros(len(f))
    for i,p in enumerate(me.polygons):
        n=p.normal
        for d in r:
            d=Vector(d);d=-d if d.dot(n)<0 else d;see[i]+=t.ray_cast(p.center+n*.0015,d)[0] is None
    see/=len(r);out=see>.30;vv=np.zeros(len(v));c=np.bincount(f.ravel(),minlength=len(v))
    for _ in range(3):vv=np.bincount(f.ravel(),np.repeat(out.astype(float),3),len(v))/np.maximum(c,1);out=vv[f].mean(1)>.5
    for _ in range(keep):g=np.zeros(len(v),bool);g[f[out].ravel()]=1;out=g[f].any(1)
    import bmesh
    b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(~out)[0]],context='FACES');b.to_mesh(me);print('LAPIS',o.name,len(f),'->',len(me.polygons))
get=lambda o:np.array([x.co[:] for x in o.data.vertices])
def put(o,v):o.data.vertices.foreach_set('co',v.astype(np.float32).ravel());o.data.update()
def finish(o,nm,v,ok,split):
    me=o.data;f=np.array([p.vertices[:] for p in me.polygons]);w=np.zeros((len(v),len(names)));good=np.array([any(a in n for a in ok) for n in names]);side=v[:,0]>=0
    for s in(0,1):
        src=np.where(((bt[:,0]>=0)==bool(s))|(~split(bt)))[0];kd=kdtree.KDTree(len(src));[kd.insert(bt[i],int(i)) for i in src];kd.balance()
        for i in np.where(side==bool(s))[0]:
            for co,j,d in kd.find_n(v[i],8):w[i]+=W[j]/(d+.004)**2
    w*=good;w/=np.maximum(w.sum(1,keepdims=True),1e-9);e=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=len(v)),1)[:,None]
    for _ in range(8):s=np.zeros_like(w);np.add.at(s,e[:,0],w[e[:,1]]);w=.5*w+.5*s/dg
    w/=w.sum(1,keepdims=True);r=sum(w[:,[j]]*(v@L[j].T+O[j]) for j in range(len(names)));put(o,r);o.vertex_groups.clear();o.name=nm
    for j,n in enumerate(names):
        k=np.where(w[:,j]>.01)[0]
        if len(k):
            g=o.vertex_groups.new(name=P+n)
            for i in k:g.add([int(i)],float(w[i,j]),'REPLACE')
    for p in me.polygons:p.use_smooth=True
    o.modifiers.new('rig','ARMATURE').object=rig;print('PAKAIAN',nm,len(v),len(me.polygons),r.min(0).round(3),r.max(0).round(3))
# --- shirt
o,hi=load('kemeja',17000);lining(o,2);me=o.data
S.render.engine='CYCLES';S.cycles.samples=24;S.cycles.device='CPU'
if not S.world:S.world=bpy.data.worlds.new('w')
S.world.light_settings.distance=.03;ao=bpy.data.images.new('ao',1024,1024);mt=me.materials[0]=me.materials[0].copy();nd=mt.node_tree.nodes.new('ShaderNodeTexImage');nd.image=ao;mt.node_tree.nodes.active=nd
for x in bpy.data.objects:x.hide_render=x is not hi
hi.data.materials[0]=mt;act(hi);S.render.bake.use_selected_to_active=False;S.render.bake.margin=8;bpy.ops.object.bake(type='AO')
for x in bpy.data.objects:x.hide_render=False
mt.node_tree.nodes.remove(nd)
a=np.array(ao.pixels[:],np.float32).reshape(1024,1024,4)[:,:,:1];a=np.clip((a-.15)/.8,0,1);plain=np.concatenate([np.repeat(.93*(.45+.55*a),3,2),np.ones_like(a)],2);pi=bpy.data.images.new('KemejaPolos',1024,1024);pi.pixels.foreach_set(plain.astype(np.float32).ravel());pi.filepath_raw=D+'/KemejaPolos.png';pi.file_format='PNG';pi.save();pi.pack()
v=get(o);v=v*np.array([.60,.62,.52])+np.array([0,0,.80-.61*.52]);arm=lambda p:abs(p[:,0])>.15;tor=lambda p:abs(p[:,0])<.13
m=np.clip((abs(v[:,0])-.14)/.06,0,1)[:,None]
for s in(1,-1):
    sd=lambda p,s=s:p[:,0]*s>.13
    v=v+follow(v,0,(min(.19*s,.31*s),max(.19*s,.31*s)),sd,(1,2))*m
v=v+follow(v,2,(.50,.74),tor,(1,))*(1-m);put(o,v);finish(o,'Kemeja',v,('Spine','Hips','Neck','Shoulder','Arm','UpLeg'),lambda p:abs(p[:,0])>.14)
q=o.copy();q.data=o.data.copy();q.name='KemejaPolos';S.collection.objects.link(q);mm=q.data.materials[0].copy();q.data.materials[0]=mm
for n in mm.node_tree.nodes:
    if n.type=='TEX_IMAGE':n.image=pi
bpy.data.objects.remove(hi)
# --- jeans
o,hi=load('jeans',17000);bpy.data.objects.remove(hi);lining(o,3);v=get(o);v=v*np.array([.57,.60,.565])+np.array([0,0,.070]);k=np.clip((.50-v[:,2])/.05,0,1)[:,None];d=np.zeros_like(v)
for s in(1,-1):d+=follow(v,2,(.08,.47),lambda p,s=s:(p[:,0]*s>0)&(p[:,2]<.50)&(abs(p[:,0])<.2),(0,1))
v=v+d*k+follow(v,2,(.50,.63),lambda p:(abs(p[:,0])<.16)&(p[:,2]>=.45),(1,))*(1-k);finish(o,'Jeans',v,('Spine','Hips','Leg'),lambda p:p[:,2]<.50)
# --- boots, one model for both feet
o,hi=load('bot',5200);bpy.data.objects.remove(hi);lining(o,3);v=get(o);ft=bt[(bt[:,2]<.05)&(bt[:,0]>0)];lo,h_=ft.min(0),ft.max(0);print('KAKI',lo.round(3),h_.round(3));k=(h_[1]-lo[1])*1.13/.944;v=v*np.array([k,k,.140])+np.array([(lo[0]+h_[0])/2,(lo[1]+h_[1])/2,0]);c=np.array([.103,.036,0]);q=np.clip((v[:,2]-.045)/.035,0,1)*.20;v[:,:2]-=(v[:,:2]-c[:2])*q[:,None];put(o,v)
q=o.copy();q.data=o.data.copy();S.collection.objects.link(q);q.data.vertices.foreach_set('co',(v*np.array([-1,1,1])).astype(np.float32).ravel());q.data.flip_normals();bpy.ops.object.select_all(action='DESELECT');q.select_set(True);o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.join()
finish(o,'Bot',get(o),('Leg','Foot','Toe'),lambda p:p[:,2]<.50)
bpy.ops.wm.save_as_mainfile(filepath=D+'/karakter.blend')
