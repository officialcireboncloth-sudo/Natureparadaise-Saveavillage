# pasangbaju.py D who name kind top end [yaw width] : lays one garment on the bald body in its T-pose -> bj_<who>_<name>.blend (object 'Baju', bool attr of covered skin in bj_*.npy)
# kind atas: top=sleeve end |x|, end=hem z ; kind bawah/rok: top=waist z, end=lowest z
import bpy,bmesh,sys,numpy as np
from mathutils import Vector,bvhtree
a=sys.argv[sys.argv.index('--')+1:];D,who,name,kind=a[:4];P1,P2=map(float,a[4:6]);yaw=float(a[6]) if len(a)>6 else 0;wide=float(a[7]) if len(a)>7 else 1
bpy.ops.wm.open_mainfile(filepath=f'{D}/{who}4.blend');S=bpy.context.scene;body=next(x for x in bpy.data.objects if x.type=='MESH' and x.name not in('Mata','Alis'))
bt=np.array([(body.matrix_world@q.co)[:] for q in body.data.vertices]);bf=[tuple(p.vertices) for p in body.data.polygons];bn=np.array([q.normal[:] for q in body.data.vertices]);skin=bvhtree.BVHTree.FromPolygons(bt.tolist(),bf);rng=np.random.default_rng(3)
with bpy.data.libraries.load(f'{D}/{name}.blend') as (x,y):y.objects=[n for n in x.objects if n.startswith('tripo')]
o=y.objects[0];S.collection.objects.link(o);o.parent=None;bpy.context.view_layer.update();me=o.data;me.transform(o.matrix_world.copy());o.matrix_world.identity();o.name='Baju'
v=np.array([q.co[:] for q in me.vertices]);c,s=np.cos(np.radians(yaw)),np.sin(np.radians(yaw));v=np.stack([v[:,0]*c-v[:,1]*s,v[:,0]*s+v[:,1]*c,v[:,2]],1);v=np.stack([v[:,1],-v[:,0],v[:,2]],1);v[:,:2]-=(v[:,:2].min(0)+v[:,:2].max(0))/2
me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update();print('BJ asli',name,v.min(0).round(3),v.max(0).round(3))
bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;md=o.modifiers.new('d','DECIMATE');md.ratio=min(1,20000/len(me.polygons));bpy.ops.object.modifier_apply(modifier='d')
for m in me.materials:
    for q in m.node_tree.nodes:
        if q.type=='TEX_IMAGE' and q.image.size[0]>1024:q.image.scale(1024,1024)
        if q.type=='BSDF_PRINCIPLED':
            for s_ in('Metallic','Roughness','Normal'):
                for l in list(q.inputs[s_].links):m.node_tree.links.remove(l)
            q.inputs['Roughness'].default_value=.85;q.inputs['Metallic'].default_value=0
get=lambda:np.array([q.co[:] for q in me.vertices])
def put(v):me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update()
def lining(keep):
    v=get();f=np.array([p.vertices[:] for p in me.polygons]);t=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());r=rng.normal(size=(24,3));r/=np.linalg.norm(r,axis=1)[:,None];see=np.zeros(len(f))
    for i,p in enumerate(me.polygons):
        n=p.normal
        for d in r:
            d=Vector(d);d=-d if d.dot(n)<0 else d;see[i]+=t.ray_cast(p.center+n*.0015,d)[0] is None
    see/=len(r);out=see>.28;cnt=np.maximum(np.bincount(f.ravel(),minlength=len(v)),1)
    for _ in range(3):vv=np.bincount(f.ravel(),np.repeat(out.astype(float),3),len(v))/cnt;out=vv[f].mean(1)>.5
    for _ in range(keep):g=np.zeros(len(v),bool);g[f[out].ravel()]=1;out=g[f].any(1)
    b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(~out)[0]],context='FACES');b.to_mesh(me);b.free();print('BJ lapis',len(f),'->',len(me.polygons))
lining(3);v=get()
def sl(p,ax,at,hw,mask):
    q=p[(abs(p[:,ax]-at)<hw)&mask(p)];return None if len(q)<4 else ((q.min(0)+q.max(0))/2,q.max(0)-q.min(0))
def follow(g,ax,rg,mask,axes,hw=.012,frac=1.):
    zs=np.arange(rg[0],rg[1],.008);d=[]
    for z in zs:
        x,y=sl(g,ax,z,hw,mask),sl(bt,ax,z,hw,mask);d.append((y[0]-x[0]) if x and y else np.full(3,np.nan))
    d=np.array(d);ok=~np.isnan(d[:,0])
    if not ok.any():return np.zeros_like(g)
    d=np.stack([np.interp(zs,zs[ok],d[ok,i]) for i in range(3)],1);k=np.ones(9)/9;d=np.stack([np.convolve(np.pad(d[:,i],4,'edge'),k,'valid') for i in range(3)],1)
    return np.stack([np.interp(g[:,ax],zs,d[:,i])*frac if i in axes else np.zeros(len(g)) for i in range(3)],1)*mask(g)[:,None]
if kind=='atas':
    xm=abs(v[:,0]).max();sx=P1/xm;arm=abs(v[:,0])>xm*.72;zc=(v[arm,2].min()+v[arm,2].max())/2;lo=np.percentile(v[:,2],.3);ARM=.757;sz=(ARM-P2)/(zc-lo)
    # body depth of the garment at its chest against the body's own
    t=abs(v[:,0])*sx<.07;q=t&(abs((v[:,2]-zc)*sz+ARM-.68)<.03);dep=np.percentile(v[q,1],97)-np.percentile(v[q,1],3);bq=(abs(bt[:,0])<.07)&(abs(bt[:,2]-.68)<.03);bd=np.percentile(bt[bq,1],97)-np.percentile(bt[bq,1],3);sy=(bd+.028)/dep;sy=np.clip(sy,.75*(sx+sz)/2,1.35*(sx+sz)/2)
    v=np.stack([v[:,0]*sx,v[:,1]*sy,(v[:,2]-zc)*sz+ARM],1);print('BJ skala',round(sx,3),round(sy,3),round(sz,3))
    m=np.clip((abs(v[:,0])-.11)/.05,0,1)[:,None];off=np.zeros_like(v)
    for s in(1,-1):off+=follow(v,0,(min(.17*s,(P1-.01)*s),max(.17*s,(P1-.01)*s)),lambda p,s=s:p[:,0]*s>.11,(1,2))
    v=v+off*m+follow(v,2,(P2+.03,.72),lambda p:abs(p[:,0])<.13,(1,))*(1-m)
else:
    hi,lo=np.percentile(v[:,2],99.8),np.percentile(v[:,2],.2);sz=(P1-P2)/(hi-lo);v[:,2]=(v[:,2]-lo)*sz+P2
    zz=P1-.02 if kind=='rok' else .50;q=abs(v[:,2]-zz)<.012;gw=v[q,0].max()-v[q,0].min();gd=v[q,1].max()-v[q,1].min();bq=(abs(bt[:,2]-zz)<.012)&(abs(bt[:,0])<.16);bw=np.ptp(bt[bq,0]);bd=np.ptp(bt[bq,1]);sx=(bw+.016)/gw*wide;sy=(bd+.016)/gd;print('BJ skala',round(sx,3),round(sy,3),round(sz,3));v[:,0]*=sx;v[:,1]*=sy
    if kind=='rok':v=v+np.array([0,(bt[bq,1].min()+bt[bq,1].max())/2-(v[q,1].min()+v[q,1].max())/2,0])
    else:
        k=np.clip((.47-v[:,2])/.05,0,1)[:,None];d=np.zeros_like(v)
        for s in(1,-1):d+=follow(v,2,(P2+.01,.43),lambda p,s=s:(p[:,0]*s>0)&(p[:,2]<.48)&(abs(p[:,0])<.25),(0,1))
        v=v+d*k+follow(v,2,(.46,P1-.01),lambda p:(abs(p[:,0])<.16)&(p[:,2]>=.42),(1,))*(1-k)
def hidden(strict):  # back sides of the cloth, and cloth completely under other cloth
    v=get();f=[tuple(p.vertices) for p in me.polygons];ct=bvhtree.BVHTree.FromPolygons(v.tolist(),f);h=np.zeros(len(f),int);rd=[Vector(q) for q in np.random.default_rng(5).normal(size=(30,3))];[q.normalize() for q in rd]
    for i,p in enumerate(me.polygons):
        c_,n_,t_,d_=skin.find_nearest(p.center)
        if c_ is None or d_>.055 or (kind=='rok' and p.center.z<P1-.09) or ct.ray_cast(p.center+n_*.0006,n_,.035)[0] is None:continue
        inn=p.normal.dot(n_)<-.05;h[i]=2 if inn else sum(ct.ray_cast(p.center+p.normal*.001,(q if q.dot(p.normal)>0 else -q),.3)[0] is None for q in rd)<(14 if kind=='atas' and p.center.z<P2+.05 and abs(p.center.x)<.2 else 2)
    return h
put(v);hid0=hidden(0)
# out of the skin, smoothly; twins on picture seams move together
f=np.array([p.vertices[:] for p in me.polygons]);_,tw=np.unique(np.round(v,5),axis=0,return_inverse=True);tw=tw.ravel();M=tw.max()+1;U=np.zeros((M,3));np.add.at(U,tw,v);U/=np.bincount(tw)[:,None];F=tw[f];e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=M),1)[:,None];first=U.copy()
def gap(p):
    if kind=='atas':return .0055+.011*min(max((.64-p[2])/.04,0),1)
    return .0045
def need(U,g=None):
    r=np.zeros_like(U)
    for i,p in enumerate(U):
        if kind=='rok' and p[2]<.44:
            # the cloth spans both legs
            pass
        c,n,t,d=skin.find_nearest(p)
        if c is None or d>.06:continue
        n=np.array(n);c=np.array(c);s=(p-c)@n;G=gap(p) if g is None else g
        if s<G:r[i]=c+n*G-p
    return r
# layers keep their order: between skin and outermost cloth all distances are squeezed together, the outside stays where it is
from mathutils import kdtree
kd=kdtree.KDTree(len(bt));[kd.insert(q,i) for i,q in enumerate(bt.tolist())];kd.balance()
e2=np.array([x.vertices[:] for x in body.data.edges]);e2=np.concatenate([e2,e2[:,::-1]]);d2=np.maximum(np.bincount(e2[:,0],minlength=len(bt)),1)
for rnd in range(3):
    s=np.zeros(M);N=np.zeros((M,3));J=np.zeros((M,4),int);Wj=np.zeros((M,4));use=np.zeros(M,bool)
    for i,p in enumerate(U):
        c_,n_,t_,d_=skin.find_nearest(p);nn=kd.find_n(p,4);J[i]=[q[1] for q in nn];z=np.array([1/(q[2]+.002) for q in nn]);Wj[i]=z/z.sum();N[i]=(Wj[i][:,None]*bn[J[i]]).sum(0);N[i]/=max(np.linalg.norm(N[i]),1e-6);s[i]=np.copysign(d_,(np.array(p)-np.array(c_))@np.array(n_));use[i]=d_<.06
    lo=np.full(len(bt),9.);hi=np.full(len(bt),-9.);np.minimum.at(lo,J[use,0],s[use]);np.maximum.at(hi,J[use,0],s[use])
    for _ in range(4):
        l_=lo.copy();h_=hi.copy();np.minimum.at(l_,e2[:,0],lo[e2[:,1]]);np.maximum.at(h_,e2[:,0],hi[e2[:,1]]);lo,hi=l_,h_
    lo=np.where(lo>8,.02,lo);hi=np.where(hi<-8,.02,hi)
    for _ in range(10):
        l_=np.zeros_like(lo);h_=np.zeros_like(hi);np.add.at(l_,e2[:,0],lo[e2[:,1]]);np.add.at(h_,e2[:,0],hi[e2[:,1]]);lo=.5*lo+.5*l_/d2;hi=.5*hi+.5*h_/d2
    a_=(Wj*lo[J]).sum(1);b_=(Wj*hi[J]).sum(1);G_=np.array([gap(p) for p in U]);top=np.maximum(b_,G_+.0045);a_=np.minimum(a_,G_);r_=(top-G_)/np.maximum(top-a_,1e-4);new=np.where(s<top,G_+(s-a_)*r_,s);dd=(new-s)*use;dd=np.where(s+dd<G_*.6,G_*.6-s,dd)*use
    D_=N*dd[:,None]
    for _ in range(3):q_=np.zeros_like(D_);np.add.at(q_,e[:,0],D_[e[:,1]]);D_=.5*D_+.5*q_/dg
    U+=D_
left=int((np.linalg.norm(need(U,.001),axis=1)>0).sum());print('BJ pas',name,'geser',round(float(np.linalg.norm(U-first,axis=1).mean()),4),'tembus',left,'/',M)
v=U[tw];put(v);[setattr(p,'use_smooth',True) for p in me.polygons]
# back sides and cloth pressed right under the outside would flicker through it
ct=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());bad=np.zeros(len(f),bool);
for i,p in enumerate(me.polygons):
    if not hid0[i]:continue
    if hid0[i]==2 or (kind=='atas' and p.center.z<P2+.05):bad[i]=True;continue
    c_,n_,t_,d_=skin.find_nearest(p.center)
    if c_ is not None:bad[i]=ct.ray_cast(p.center+n_*.0006,n_,.016)[0] is not None or ct.ray_cast(p.center-n_*.0006,-n_,.006)[0] is not None
b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(bad)[0]],context='FACES');b.to_mesh(me);b.free();print('BJ pas dibuang',int(bad.sum()));v=get();f=np.array([p.vertices[:] for p in me.polygons])
cloth=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());c=np.zeros(len(bt),bool)
for i,p in enumerate(bt):
    n=Vector(bn[i]);q=Vector(p);far=.12 if kind=='rok' else .07;c[i]=cloth.ray_cast(q-n*.001,n,far)[0] is not None
be=np.array([x.vertices[:] for x in body.data.edges]);be=np.concatenate([be,be[:,::-1]])
for _ in range(3):x=np.ones(len(bt),bool);np.logical_and.at(x,be[:,0],c[be[:,1]]);c&=x
np.save(f'{D}/bj_{who}_{name}.npy',c);print('BJ tutup',int(c.sum()),'ukuran',v.min(0).round(3),v.max(0).round(3))
for x in list(bpy.data.objects):
    if x is not o:bpy.data.objects.remove(x)
bpy.ops.wm.save_as_mainfile(filepath=f'{D}/bj_{who}_{name}.blend',compress=True)
