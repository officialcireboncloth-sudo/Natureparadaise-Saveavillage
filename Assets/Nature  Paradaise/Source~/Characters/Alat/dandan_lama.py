# Dresses the body: every garment is pushed just outside the skin, takes the skin's own weights, and the skin it covers is noted so it can be hidden.
import bpy,sys,numpy as np
from mathutils import Vector,bvhtree
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/karakter.blend');body=bpy.data.objects['Badan'];bm=body.data;P='mixamorig:'
bv=np.array([x.co[:] for x in bm.vertices]);bf=np.array([p.vertices[:] for p in bm.polygons]);names=[g.name for g in body.vertex_groups];W=np.zeros((len(bv),len(names)))
for x in bm.vertices:
    for g in x.groups:W[x.index,g.group]=g.weight
W/=W.sum(1,keepdims=True);skin=bvhtree.BVHTree.FromPolygons(bv.tolist(),bf.tolist());bn=np.array([x.normal[:] for x in bm.vertices])
def ring(f,n):
    e=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);return e,np.maximum(np.bincount(e[:,0],minlength=n),1)[:,None]
be,bd=ring(bf,len(bv));hide=np.zeros((len(bv),3),bool)
for col,(nm,gap,ok,shift) in enumerate((('Atasan',.0055,('Spine','Hips','Neck','Shoulder','Arm','UpLeg'),.012),('Bawahan',.0060,('Spine','Hips','Leg'),.010),('Sepatu',0,None,0))):
    o=bpy.data.objects[nm];me=o.data;v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:] for p in me.polygons])
    if gap:
        # parts of one garment may be split along picture seams: move twins together
        key=np.round(v,5);_,tw=np.unique(key,axis=0,return_inverse=True);tw=tw.ravel();m=tw.max()+1;cnt=np.bincount(tw)[:,None];U=np.zeros((m,3));np.add.at(U,tw,v);U/=cnt;F=tw[f];e,dg=ring(F,m);U[:,1]+=shift;first=U.copy()
        def need(U,g):
            r=np.zeros_like(U)
            for i,p in enumerate(U):
                c,n,t,d=skin.find_nearest(p);n=np.array(n);c=np.array(c);s=(p-c)@n
                if s<g:r[i]=c+n*g-p if d<.07 else 0
            return r
        for k in range(14):
            d=need(U,gap)
            for _ in range(8 if k<10 else 1):
                s=np.zeros_like(d);np.add.at(s,e[:,0],d[e[:,1]]);s/=dg;d=np.where((np.linalg.norm(s,axis=1)>np.linalg.norm(d,axis=1))[:,None],s,d*.5+s*.5)
            U+=d
        print('PAS',nm,'geser rata',round(float(np.linalg.norm(U-first,axis=1).mean()),4),'masih tembus',int((np.linalg.norm(need(U,.001),axis=1)>0).sum()),'/',m)
        w=np.zeros((m,len(names)));good=np.array([any(a in n for a in ok) for n in names])
        for i,p in enumerate(U):
            c,n,t,d=skin.find_nearest(p);a=1/(np.linalg.norm(bv[bf[t]]-np.array(c),axis=1)+.001);w[i]=(a[:,None]*W[bf[t]]).sum(0)
        w*=good;w/=np.maximum(w.sum(1,keepdims=True),1e-6)
        for _ in range(5):
            s=np.zeros_like(w);np.add.at(s,e[:,0],w[e[:,1]]);w=.5*w+.5*s/dg
        w/=w.sum(1,keepdims=True);v=U[tw];w=w[tw];me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update();o.vertex_groups.clear()
        for j,n in enumerate(names):
            k=np.where(w[:,j]>.01)[0]
            if len(k):
                g=o.vertex_groups.new(name=n)
                for i in k:g.add([int(i)],float(w[i,j]),'REPLACE')
        cloth=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());c=np.zeros(len(bv),bool)
        for i,p in enumerate(bv):
            q=Vector(p);n=Vector(bn[i]);h=cloth.ray_cast(q-n*.001,n,.06);c[i]=h[0] is not None
    else:
        ft=np.array(['Foot' in n or 'Toe' in n for n in names]);c=(W[:,ft].sum(1)>.55)&(bv[:,2]<.062)
    for _ in range(3 if gap else 0):  # keep a rim of skin under every hem
        x=np.ones(len(bv),bool);np.logical_and.at(x,be[:,0],c[be[:,1]]);c&=x
    hide[:,col]=c;print('TUTUP',nm,int(c.sum()),'titik kulit disembunyikan')
np.save(D+'/tutup.npy',hide)
a=bm.attributes.get('tutup') or bm.attributes.new('tutup','INT','POINT');a.data.foreach_set('value',(hide@np.array([1,2,4])).astype(np.int32))
# a dressed copy for the preview
c=body.copy();c.data=bm.copy();c.name='Badan Berbaju';bpy.context.scene.collection.objects.link(c);import bmesh
b=bmesh.new();b.from_mesh(c.data);b.verts.ensure_lookup_table();h=hide.any(1);bmesh.ops.delete(b,geom=[x for x in b.faces if all(h[q.index] for q in x.verts)],context='FACES');b.to_mesh(c.data);bpy.ops.wm.save_as_mainfile(filepath=D+'/karakter.blend')
