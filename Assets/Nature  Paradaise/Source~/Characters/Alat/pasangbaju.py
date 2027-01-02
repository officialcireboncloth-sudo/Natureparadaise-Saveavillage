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
big=o.copy();big.data=o.data.copy();S.collection.objects.link(big);bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;md=o.modifiers.new('d','DECIMATE');md.ratio=min(1,22000/len(me.polygons));bpy.ops.object.modifier_apply(modifier='d')
# the picture is printed anew from the full model: thinning it tears stripes and checks along the seams
for l in list(me.uv_layers):me.uv_layers.remove(l)
me.uv_layers.new(name='UVMap');bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.002,area_weight=.3);bpy.ops.object.mode_set(mode='OBJECT')
def simple(m,im):
    nt=m.node_tree;[nt.nodes.remove(q) for q in list(nt.nodes)];a_=nt.nodes.new('ShaderNodeTexImage');a_.image=im;e_=nt.nodes.new('ShaderNodeEmission');u_=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(a_.outputs[0],e_.inputs[0]);nt.links.new(e_.outputs[0],u_.inputs[0]);return a_
for m in big.data.materials:
    bs=next(q for q in m.node_tree.nodes if q.type=='BSDF_PRINCIPLED');simple(m,bs.inputs['Base Color'].links[0].from_node.image)
pic=bpy.data.images.new('gambar_'+name,1024,1024);mt=bpy.data.materials.new('kain_'+name);mt.use_nodes=True;nt=mt.node_tree;tx=nt.nodes.new('ShaderNodeTexImage');tx.image=pic;nt.nodes.active=tx;me.materials.clear();me.materials.append(mt);me.polygons.foreach_set('material_index',[0]*len(me.polygons))
S.render.engine='CYCLES';S.cycles.samples=4;S.cycles.device='CPU';S.render.threads_mode='FIXED';S.render.threads=4;big.select_set(True);o.select_set(True);bpy.context.view_layer.objects.active=o
bpy.ops.object.bake(type='EMIT',use_selected_to_active=True,cage_extrusion=.008,max_ray_distance=.04,margin=6)
px=np.array(pic.pixels[:],np.float32).reshape(1024,1024,4);hole=px[...,:3].max(2)<.002;n0=int(hole.sum())
for _ in range(400):  # spots no ray reached take the colour next to them
    if not hole.any():break
    ac=np.zeros_like(px);ct_=np.zeros((1024,1024),np.float32)
    for ax in(0,1):
        for d in(-1,1):g_=np.roll(~hole,d,ax);ac+=np.roll(px,d,ax)*g_[...,None];ct_+=g_
    now=hole&(ct_>0)
    if not now.any():break
    px[now]=ac[now]/ct_[now][:,None];hole&=~now
if name=='grokrenda':  # the lining of this skirt is dark: same cream everywhere
    L_=px[...,:3].mean(2);cr=np.median(px[L_>.7][:,:3],0);dk=L_<.68;px[dk,:3]=cr*.97
px[...,3]=1;pic.pixels.foreach_set(px.ravel());pic.update();print('BJ titik kosong',n0);pic.pack();nt.links.new(tx.outputs[0],nt.nodes['Principled BSDF'].inputs['Base Color']);bpy.data.objects.remove(big)
for m in me.materials:
    for q in m.node_tree.nodes:
        if q.type=='TEX_IMAGE' and q.image.size[0]>1024:q.image.scale(1024,1024)
        if q.type=='BSDF_PRINCIPLED':
            for s_ in('Metallic','Roughness','Normal'):
                for l in list(q.inputs[s_].links):m.node_tree.links.remove(l)
            q.inputs['Roughness'].default_value=.85;q.inputs['Metallic'].default_value=0
get=lambda:np.array([q.co[:] for q in me.vertices])
def put(v):me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update()
if name=='gpendeklinen':  # stained picture: one even colour, folds stay in the shape itself
    px[...,:3]=np.median(px[...,:3].reshape(-1,3),0)*1.08;pic.pixels.foreach_set(px.ravel());pic.update();pic.pack()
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
v=get()
def sl(p,ax,at,hw,mask):
    q=p[(abs(p[:,ax]-at)<hw)&mask(p)];return None if len(q)<4 else ((q.min(0)+q.max(0))/2,q.max(0)-q.min(0))
def follow(g,ax,rg,mask,axes,hw=.012,frac=1.,app=None):
    zs=np.arange(rg[0],rg[1],.008);d=[]
    for z in zs:
        x,y=sl(g,ax,z,hw,mask),sl(bt,ax,z,hw,mask);d.append((y[0]-x[0]) if x and y else np.full(3,np.nan))
    d=np.array(d);ok=~np.isnan(d[:,0])
    if not ok.any():return np.zeros_like(g)
    d=np.stack([np.interp(zs,zs[ok],d[ok,i]) for i in range(3)],1);k=np.ones(9)/9;d=np.stack([np.convolve(np.pad(d[:,i],4,'edge'),k,'valid') for i in range(3)],1)
    return np.stack([np.interp(g[:,ax],zs,d[:,i])*frac if i in axes else np.zeros(len(g)) for i in range(3)],1)*(mask(g) if app is None else app(g))[:,None]
if kind=='atas':
    xm=abs(v[:,0]).max();sx=P1/xm;arm=abs(v[:,0])>xm*.72;zc=(v[arm,2].min()+v[arm,2].max())/2;lo=np.percentile(v[:,2],.3);ARM=.757;sz=(ARM-P2)/(zc-lo)
    # body depth of the garment at its chest against the body's own
    t=abs(v[:,0])*sx<.07;q=t&(abs((v[:,2]-zc)*sz+ARM-.68)<.03);dep=np.percentile(v[q,1],97)-np.percentile(v[q,1],3);bq=(abs(bt[:,0])<.07)&(abs(bt[:,2]-.68)<.03);bd=np.percentile(bt[bq,1],97)-np.percentile(bt[bq,1],3);sy=(bd+.028)/dep;sy=np.clip(sy,.75*(sx+sz)/2,1.35*(sx+sz)/2)
    v=np.stack([v[:,0]*sx,v[:,1]*sy,(v[:,2]-zc)*sz+ARM],1);print('BJ skala',round(sx,3),round(sy,3),round(sz,3))
    m=(np.clip((abs(v[:,0])-.11)/.05,0,1)*np.clip((v[:,2]-.63)/.045,0,1))[:,None];off=np.zeros_like(v)
    for s in(1,-1):off+=follow(v,0,(min(.17*s,(P1-.01)*s),max(.17*s,(P1-.01)*s)),lambda p,s=s:(p[:,0]*s>.11)&(p[:,2]>.675)&(p[:,2]<.84),(1,2),app=lambda p,s=s:(p[:,0]*s>.11)*np.clip((p[:,2]-.63)/.05,0,1))  # the sleeve only, not a hem that stands out as wide
    v=v+off*m+follow(v,2,(P2+.03,.72),lambda p:abs(p[:,0])<.13,(1,),app=lambda p:np.ones(len(p)))*(1-m)
    if who=='cewek':  # shaped to the waist: every slice is brought near the width and depth of the body
        zs=np.arange(P2+.005,.70,.008);fx=[];fy=[];cy=[]
        for z in zs:
            x,y=sl(v,2,z,.012,lambda p,z=z:abs(p[:,0])<(.24 if z<.655 else .15)),sl(bt,2,z,.012,lambda p:abs(p[:,0])<.14)
            if x is None or y is None:fx.append(np.nan);fy.append(np.nan);cy.append(np.nan);continue
            fx.append(np.clip((y[1][0]+.026)/x[1][0],.72,1.06));fy.append(np.clip((y[1][1]+.026)/x[1][1],.66,1.1));cy.append(x[0][1])
        fx,fy,cy=map(np.array,(fx,fy,cy));ok=~np.isnan(fx)
        if ok.any():
            k=np.ones(5)/5;fx,fy,cy=[np.convolve(np.pad(np.interp(zs,zs[ok],q[ok]),2,'edge'),k,'valid') for q in(fx,fy,cy)];w_=(1-m[:,0])*np.clip((.71-v[:,2])/.03,0,1);z_=v[:,2];v[:,0]*=1+(np.interp(z_,zs,fx)-1)*w_;c0=np.interp(z_,zs,cy);v[:,1]=c0+(v[:,1]-c0)*(1+(np.interp(z_,zs,fy)-1)*w_);print('BJ bentuk',fx.round(2)[::4],fy.round(2)[::4])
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
put(v);hid0=np.zeros(len(me.polygons),int)
# out of the skin, smoothly; twins on picture seams move together
f=np.array([p.vertices[:] for p in me.polygons]);_,tw=np.unique(np.round(v,5),axis=0,return_inverse=True);tw=tw.ravel();M=tw.max()+1;U=np.zeros((M,3));np.add.at(U,tw,v);U/=np.bincount(tw)[:,None];F=tw[f];e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=M),1)[:,None];first=U.copy()
def gap(p):
    if kind=='atas':return .0055+.007*min(max((.64-p[2])/.04,0),1)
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
for rnd in range(4):  # the outside of the cloth is asked where it must be; one smooth push moves all layers together, so nothing creases
    s=np.zeros(M);J=np.zeros((M,6),int);Wj=np.zeros((M,6));use=np.zeros(M)
    for i,p in enumerate(U):
        c_,n_,t_,d_=skin.find_nearest(p);nn=kd.find_n(p,6);J[i]=[q[1] for q in nn];z=np.array([1/(q[2]+.006) for q in nn]);Wj[i]=z/z.sum();s[i]=np.copysign(d_,(np.array(p)-np.array(c_))@np.array(n_));use[i]=np.clip((.065-d_)/.03,0,1)
    near_=s<.05;hi=np.full(len(bt),-9.);np.maximum.at(hi,J[near_,0],s[near_])
    for _ in range(3):
        h_=hi.copy();np.maximum.at(h_,e2[:,0],hi[e2[:,1]]);hi=h_
    known=hi>-8;G_=np.array([gap(q) for q in bt])+.0040;want=np.where(known,np.maximum(0,G_-hi),0)
    if kind!='atas':z0=.56 if who=='cewek' else .485;lim=np.maximum(.0075+.5*np.clip(z0-bt[:,2],0,.2),G_);want=np.where(known&(hi>lim),lim-hi,want)
    for _ in range(4):h_=want.copy();np.maximum.at(h_,e2[:,0],want[e2[:,1]]);want=np.where(want>=0,h_,want)
    for _ in range(40):h_=np.zeros_like(want);np.add.at(h_,e2[:,0],want[e2[:,1]]);want=.5*want+.5*h_/d2
    nb_=bn.copy()
    for _ in range(25):h_=np.zeros_like(nb_);np.add.at(h_,e2[:,0],nb_[e2[:,1]]);nb_=.5*nb_+.5*h_/d2[:,None]
    nb_/=np.maximum(np.linalg.norm(nb_,axis=1,keepdims=True),1e-6);V_=nb_*want[:,None];D_=(Wj[:,:,None]*V_[J]).sum(1)*use[:,None]
    for _ in range(25):q_=np.zeros_like(D_);np.add.at(q_,e[:,0],D_[e[:,1]]);D_=.5*D_+.5*q_/dg
    U+=D_;print('BJ dorong',rnd,round(float(abs(want).max()),4))
if kind=='atas':  # cloth hangs from chest and shoulder blades down to the hip, it does not follow the hollow of the back
    cy=(U[abs(U[:,0])<.1,1].min()+U[abs(U[:,0])<.1,1].max())/2;NA,ZT=40,.70;zs=np.arange(P2-.02,ZT+.011,.01);tor=(abs(U[:,0])<.135)&(U[:,2]<ZT+.01);th=np.arctan2(U[:,0],U[:,1]-cy);ra=np.hypot(U[:,0],U[:,1]-cy);ia=((th/(2*np.pi)+.5)*NA).astype(int)%NA;iz=np.clip(((U[:,2]-zs[0])/.01).round().astype(int),0,len(zs)-1);R_=np.zeros((NA,len(zs)));np.maximum.at(R_,(ia[tor],iz[tor]),ra[tor])
    for a in range(NA):
        k=R_[a]>0
        if k.any():R_[a]=np.interp(zs,zs[k],R_[a][k])
    z0=int(np.argmin(abs(zs-(P2+.035))));z1=int(np.argmin(abs(zs-.69)));dsp=np.zeros_like(R_)
    for a in range(NA):
        ln=np.interp(zs,[zs[z0],zs[z1]],[R_[a,z0],R_[a,z1]]);back=.5+.5*np.cos(2*np.pi*(a+.5)/NA-np.pi);amt=(.62 if who=='cowok' else .30)+(.25 if who=='cowok' else .28)*back;dsp[a]=np.clip(ln-R_[a],0,.03)*amt*(zs>=zs[z0])*(zs<=zs[z1])
    for _ in range(6):dsp=(np.roll(dsp,1,0)+np.roll(dsp,-1,0)+2*dsp)/4;dsp[:,1:-1]=(dsp[:,:-2]+dsp[:,2:]+2*dsp[:,1:-1])/4
    fa=(th/(2*np.pi)+.5)*NA-.5;a0=np.floor(fa).astype(int);ta=fa-a0;fz=np.clip((U[:,2]-zs[0])/.01,0,len(zs)-1.001);b0=fz.astype(int);tb=fz-b0;g=lambda a,b:dsp[a%NA,b];dd=(g(a0,b0)*(1-ta)+g(a0+1,b0)*ta)*(1-tb)+(g(a0,b0+1)*(1-ta)+g(a0+1,b0+1)*ta)*tb;dd*=np.clip((.14-abs(U[:,0]))/.02,0,1)*(U[:,2]<ZT+.01);U[:,0]+=np.sin(th)*dd;U[:,1]+=np.cos(th)*dd;print('BJ gantung',round(float(dd.max()),4))
left=int((np.linalg.norm(need(U,.001),axis=1)>0).sum());print('BJ pas',name,'geser',round(float(np.linalg.norm(U-first,axis=1).mean()),4),'tembus',left,'/',M)
v=U[tw];put(v);[setattr(p,'use_smooth',True) for p in me.polygons]
# back sides and cloth pressed right under the outside would flicker through it
ct=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());bad=np.zeros(len(f),bool);
for i,p in enumerate(me.polygons):
    if not hid0[i]:continue
    if hid0[i]==2 or (kind=='atas' and p.center.z<P2+.05):bad[i]=True;continue
    c_,n_,t_,d_=skin.find_nearest(p.center)
    if c_ is not None:bad[i]=ct.ray_cast(p.center+n_*.0006,n_,.016)[0] is not None or ct.ray_cast(p.center-n_*.0006,-n_,.006)[0] is not None
nb=0
for i,p in enumerate(me.polygons):  # inside of the cloth that came to lie a hair above its outside
    if True:continue
    c_,n_,t_,d_=skin.find_nearest(p.center)
    if c_ is None or d_>.06 or p.normal.dot(n_)>-.2:continue
    h=ct.ray_cast(p.center-n_*.00002,-n_,.008)
    if h[0] is not None and h[1].dot(n_)>.2:bad[i]=True;nb+=1
print('BJ balik',nb);turn=[]
for _ in range(2):  # nothing may be taken away that leaves a hole to look through
    kp=np.where(~bad)[0];kt=bvhtree.BVHTree.FromPolygons(v.tolist(),f[kp].tolist());back=0
    for i in np.where(bad)[0]:
        p=me.polygons[i];c_,n_,t_,d_=skin.find_nearest(p.center)
        if kt.ray_cast(p.center-n_*.004,n_,.05)[0] is None :bad[i]=False;back+=1;turn+=[i]*int(hid0[i]==2)
    if not back:break
b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();[b.faces[i].normal_flip() for i in set(turn)];bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(bad|((kind=='atas')&(v[f][:,:,2].max(1)<P2-.004)))[0]],context='FACES');b.verts.ensure_lookup_table();bmesh.ops.remove_doubles(b,verts=[q for q in b.verts if q.is_boundary],dist=.00003)
uvl=b.loops.layers.uv.active;PX=px[...,:3];
def tint(u):return PX[int(u[1]*1024)%1024,int(u[0]*1024)%1024]
be_=[x for x in b.edges if x.is_boundary];seen=set();nh=0;drop=[]
for e0 in be_:  # small holes (behind a cut button or knot) are closed with the cloth around them
    if e0 in seen:continue
    st=[e0];comp=[];seen.add(e0)
    while st:
        x=st.pop();comp.append(x)
        for q in x.verts:
            for y_ in q.link_edges:
                if y_.is_boundary and y_ not in seen:seen.add(y_);st.append(y_)
    L_=sum(x.calc_length() for x in comp);zz=[q.co.z for x in comp for q in x.verts];slit=kind=='atas' and max(zz)-min(zz)<.032 and min(zz)>P2+.008 and max(zz)<P2+.07 and L_<.6
    if (L_>(.26 if name=='gvestjas' else .16) and not slit) or len(comp)<3:continue
    src={q:q.link_loops[0][uvl].uv.copy() for x in comp for q in x.verts}
    cs=np.array([tint(u) for u in src.values()]);md_=np.median(cs,0);u0=list(src.values())[int(np.argmin(abs(cs-md_).sum(1)))]
    for g_ in bmesh.ops.triangle_fill(b,use_beauty=True,use_dissolve=False,edges=comp)['geom']:
        if isinstance(g_,bmesh.types.BMFace):
            g_.smooth=True;nh+=1;g_.normal_update();c_,n_,t_,d_=skin.find_nearest(g_.calc_center_median())
            if c_ is not None and kt.ray_cast(g_.calc_center_median()+n_*.012,-n_,.026)[0] is not None:drop.append(g_)  # cloth is there already
            elif c_ is not None and g_.normal.dot(n_)<0:g_.normal_flip()
            for l_ in g_.loops:l_[uvl].uv=u0
bmesh.ops.delete(b,geom=drop,context='FACES_ONLY');print('BJ tambal',nh-len(drop))
rim=[(q,[e_.other_vert(q) for e_ in q.link_edges if e_.is_boundary]) for q in b.verts if q.is_boundary];rim=[(q,n) for q,n in rim if len(n)==2]
for _ in range(30):  # even edges on hem, sleeves and legs
    mv=[(q,((n[0].co+n[1].co)/2-q.co)*.5) for q,n in rim]
    for q,d in mv:q.co+=d
b.to_mesh(me);b.free();print('BJ pas dibuang',int(bad.sum()),'tepi',len(rim));v=get();f=np.array([p.vertices[:] for p in me.polygons])
if name=='gvestrajut':  # white shirt showing in the seam above the ribbed edge takes the navy of the vest
    im=next(q.image for m in me.materials for q in m.node_tree.nodes if q.type=='TEX_IMAGE');px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4)[...,:3].mean(2);uv=me.uv_layers.active.data;lum=np.array([np.mean([px[int(uv[l].uv[1]*im.size[1])%im.size[1],int(uv[l].uv[0]*im.size[0])%im.size[0]] for l in p.loop_indices]) for p in me.polygons]);cz=np.array([p.center[2] for p in me.polygons]);low=cz<P2+.045;dk=[uv[me.polygons[i].loop_start].uv.copy() for i in np.where(low&(lum<np.percentile(lum[low],35)))[0][:1]][0]
    for i in np.where(low&(lum>.3))[0]:
        for l in me.polygons[i].loop_indices:uv[l].uv=dk
cloth=bvhtree.BVHTree.FromPolygons(v.tolist(),f.tolist());c=np.zeros(len(bt),bool)
for i,p in enumerate(bt):
    n=Vector(bn[i]);q=Vector(p);far=.12 if kind=='rok' else .07;c[i]=cloth.ray_cast(q-n*.001,n,far)[0] is not None
be=np.array([x.vertices[:] for x in body.data.edges]);be=np.concatenate([be,be[:,::-1]])
for _ in range(3):x=np.ones(len(bt),bool);np.logical_and.at(x,be[:,0],c[be[:,1]]);c&=x
# small islands of body left in the middle of the cloth (hem of the undershirt) are covered too
adj=[[] for _ in bt];[(adj[p].append(q)) for p,q in be];done=c.copy();isl=0
for i in range(len(bt)):
    if done[i]:continue
    st=[i];cp=[];done[i]=True
    while st:
        x=st.pop();cp.append(x)
        for y_ in adj[x]:
            if not done[y_]:done[y_]=True;st.append(y_)
    if len(cp)<260:c[cp]=True;isl+=len(cp)
# and what still stands outside the cloth: body points with cloth just beneath them, away from the openings
DEEP=.016 if kind=='atas' else .030;ins=np.array([cloth.find_nearest(Vector(p),DEEP)[0] is not None for p in bt]);lo_,hi_=(P2+.02,.72) if kind=='atas' else (P2+.02,P1-.012)
for i in np.where(~c&ins&(bt[:,2]>lo_)&(bt[:,2]<hi_))[0]:
    if kind=='atas' and abs(bt[i,0])>.1:continue
    if cloth.ray_cast(Vector(bt[i])-Vector(bn[i])*DEEP,Vector(bn[i]),DEEP+.02)[0] is not None:c[i]=True;isl+=1
for _ in range(2):  # no single corner of skin may stay between covered ones
    x=np.zeros(len(bt));np.add.at(x,be[:,0],c[be[:,1]].astype(float));g_=np.maximum(np.bincount(be[:,0],minlength=len(bt)),1);c|=(x/g_>.5)&(bt[:,2]>lo_)&(bt[:,2]<hi_)
print('BJ pulau',isl)
np.save(f'{D}/bj_{who}_{name}.npy',c);print('BJ tutup',int(c.sum()),'ukuran',v.min(0).round(3),v.max(0).round(3))
for x in list(bpy.data.objects):
    if x is not o:bpy.data.objects.remove(x)
bpy.ops.wm.save_as_mainfile(filepath=f'{D}/bj_{who}_{name}.blend',compress=True)
