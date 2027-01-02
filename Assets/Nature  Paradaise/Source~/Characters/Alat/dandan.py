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
be,bd=ring(bf,len(bv));hide=np.zeros((len(bv),6),bool)
for col,(nm,gap,ok,shift) in enumerate((('Atasan',.0055,('Spine','Hips','Neck','Shoulder','Arm','UpLeg'),.012),('Bawahan',.0060,('Spine','Hips','Leg'),.010),('Sepatu',0,None,0),('Kemeja',.0055,('Spine','Hips','Neck','Shoulder','Arm','UpLeg'),0),('Jeans',.0045,('Spine','Hips','Leg'),0),('Bot',0,None,0))):
    o=bpy.data.objects[nm];me=o.data;v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:] for p in me.polygons])
    if gap:
        # parts of one garment may be split along picture seams: move twins together
        key=np.round(v,5);_,tw=np.unique(key,axis=0,return_inverse=True);tw=tw.ravel();m=tw.max()+1;cnt=np.bincount(tw)[:,None];U=np.zeros((m,3));np.add.at(U,tw,v);U/=cnt;F=tw[f];e,dg=ring(F,m);U[:,1]+=shift;first=U.copy()
        edgy=np.sort(np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1);eu,ec=np.unique(edgy,axis=0,return_counts=True);rim=eu[ec==1];re_=np.concatenate([rim,rim[:,::-1]]);rd=np.bincount(re_[:,0],minlength=m)
        for _ in range(12 if nm=='Atasan' else 0):  # even hems
            s=np.zeros_like(U);np.add.at(s,re_[:,0],U[re_[:,1]]);q=rd==2;U[q]+=.5*(s[q]/2-U[q])
        top=nm in('Atasan','Kemeja')
        def need(U,g):
            r=np.zeros_like(U)
            for i,p in enumerate(U):
                c,n,t,d=skin.find_nearest(p);n=np.array(n);c=np.array(c);s=(p-c)@n;g_=g+((.012*min(max((.66-p[2])/.04,0),1) if top else .013*min(max((.15-p[2])/.05,0),1) if nm=='Jeans' else 0) if g>.002 else 0)
                if s<g_:r[i]=c+n*g_-p if d<.07 else 0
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
            q=Vector(p);n=Vector(bn[i]);h=cloth.ray_cast(q-n*.001,n,.08);c[i]=h[0] is not None
    else:
        ft=np.array(['Foot' in n or 'Toe' in n for n in names]);c=(W[:,ft].sum(1)>.55)&(bv[:,2]<.062) if nm=='Sepatu' else (bv[:,2]<.105)
    for _ in range(3 if gap else 0):  # keep a rim of skin under every hem
        x=np.ones(len(bv),bool);np.logical_and.at(x,be[:,0],c[be[:,1]]);c&=x
    hide[:,col]=c;print('TUTUP',nm,int(c.sum()),'titik kulit disembunyikan')
np.save(D+'/tutup.npy',hide)
a=bm.attributes.get('tutup') or bm.attributes.new('tutup','INT','POINT');a.data.foreach_set('value',(hide@np.array([1,2,4,8,16,32])).astype(np.int32))
# parts of clothes under other clothes: waist under a top (1 or 8), boot shaft under jeans (16)
for nm,test,bit in(('Jeans',lambda z:z>.54,9),('Bawahan',lambda z:z>.56,9),('Bot',lambda z:z>.100,16)):
    me=bpy.data.objects[nm].data;z=np.array([x.co[2] for x in me.vertices]);a=me.attributes.get('tutup') or me.attributes.new('tutup','INT','POINT');a.data.foreach_set('value',(test(z)*bit).astype(np.int32))
q=bpy.data.objects.get('KemejaPolos');k=bpy.data.objects['Kemeja'];m=q.data.materials[0];bpy.data.objects.remove(q);q=k.copy();q.data=k.data.copy();q.data.materials[0]=m;q.name='KemejaPolos';bpy.context.scene.collection.objects.link(q)
bpy.ops.wm.save_as_mainfile(filepath=D+'/karakter.blend')
