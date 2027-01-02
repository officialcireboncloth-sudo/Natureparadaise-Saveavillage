# The plain bald body: face wiped clean, put on the player's skeleton; eyes, brows, hair and clothes hang on it as separate parts. -> karakter.blend
import bpy,bmesh,sys,math,numpy as np
from mathutils import Matrix,Vector,kdtree
D=sys.argv[-1];N=2048;bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');S=bpy.context.scene.collection
rig=bpy.data.objects['Armature'];old=bpy.data.objects['PlayerModel']
if rig.animation_data:rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update();P_='mixamorig:';bone=lambda n:np.array((rig.matrix_world@rig.data.bones[P_+n].head_local)[:])
with bpy.data.libraries.load(D+'/polos.blend') as (a,b):b.objects=['Polos']
o=b.objects[0];S.objects.link(o);o.name='Badan';me=o.data;me.uv_layers[0].name='UVMap';v=np.array([x.co[:] for x in me.vertices])
# --- the face without eyes and brows
ed=np.array([e.vertices[:] for e in me.edges]);ed=np.concatenate([ed,ed[:,::-1]]);deg=np.maximum(np.bincount(ed[:,0],minlength=len(v)),1)[:,None]
zone=lambda p,k=.25:np.clip((1-np.sqrt(((np.abs(p[:,0])-.0195)/.0195)**2+((p[:,2]-.9355)/.0150)**2))/k,0,1)*(p[:,1]<-.02)
m=zone(v)[:,None]
for _ in range(45):
    s=np.zeros_like(v);np.add.at(s,ed[:,0],v[ed[:,1]]);v=v+(s/deg-v)*.5*m
m=(np.clip((1-np.sqrt((v[:,0]/.060)**2+((v[:,2]-.515)/.060)**2))/.4,0,1)*(v[:,1]<-.02))[:,None]  # plain shorts front
for _ in range(160):
    s=np.zeros_like(v);np.add.at(s,ed[:,0],v[ed[:,1]]);v=v+(s/deg-v)*.5*m
me.vertices.foreach_set('co',v.ravel());me.update();f=np.array([p.vertices[:] for p in me.polygons]);uv=np.array([u.uv[:] for u in me.uv_layers['UVMap'].data]).reshape(-1,3,2)
im=[n.image for n in me.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];tex=np.array(im.pixels[:],np.float32).reshape(N,N,4)
ce=v[f].mean(1);z_=zone(ce,.02);sel=np.where(z_>0)[0];um=uv.mean(1);near=np.where((z_==0)&(ce[:,1]<-.015)&(ce[:,2]>.905)&(ce[:,2]<.985))[0];sc=tex[np.clip((um[near,1]*N).astype(int),0,N-1),np.clip((um[near,0]*N).astype(int),0,N-1),:3];med=np.median(sc,0);good=np.abs(sc-med).max(1)<.16;near=near[good];sc=sc[good]
kd=kdtree.KDTree(len(near));[kd.insert(ce[i],j) for j,i in enumerate(near)];kd.balance();done=np.zeros((N,N),bool)
for t in sel:
    p=uv[t]*N-.5;lo=np.maximum(np.floor(p.min(0)).astype(int)-2,0);hi=np.minimum(np.ceil(p.max(0)).astype(int)+2,N-1);X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1));d=(p[1,1]-p[2,1])*(p[0,0]-p[2,0])+(p[2,0]-p[1,0])*(p[0,1]-p[2,1])
    if abs(d)<1e-9:continue
    a=((p[1,1]-p[2,1])*(X-p[2,0])+(p[2,0]-p[1,0])*(Y-p[2,1]))/d;b_=((p[2,1]-p[0,1])*(X-p[2,0])+(p[0,0]-p[2,0])*(Y-p[2,1]))/d;c=1-a-b_;q=(a>-.25)&(b_>-.25)&(c>-.25)&~done[Y,X]
    for yy,xx,i,j,k in zip(Y[q],X[q],a[q],b_[q],c[q]):
        pt=i*v[f[t,0]]+j*v[f[t,1]]+k*v[f[t,2]];w=[(1/(r+.008)**2,n) for _,n,r in kd.find_n(pt,60)];g=sum(x*sc[n] for x,n in w)/sum(x for x,_ in w);e=np.exp(-((abs(pt[0])-.0185)/.012)**2-((pt[2]-.9345)/.006)**2);h=float(zone(pt[None],.12)[0]);tex[yy,xx,:3]=tex[yy,xx,:3]*(1-h)+h*g*(1-e*np.array([.13,.17,.19]));done[yy,xx]=1
img=bpy.data.images.new('Badan',N,N);img.pixels.foreach_set(tex.ravel());img.filepath_raw=D+'/Badan.png';img.file_format='PNG';img.save();img.pack()
for n in me.materials[0].node_tree.nodes:
    if n.type=='TEX_IMAGE':n.image=img
# --- eyes and brows, each a thin layer over the face
K=1.152;parts=[o]
for nm,lift in(('Mata',.0008),('Alis',.0013)):
    bpy.data.objects.remove(bpy.data.objects[nm]);bm=bmesh.new();bm.from_mesh(me);bm.normal_update();c0=v;keep=(abs(v[:,0])<.0445)&(v[:,2]>.908)&(v[:,2]<.9665)&(v[:,1]<-.02);ns=[x.normal.copy() for x in bm.verts]
    for x,n_ in zip(bm.verts,ns):x.co+=n_*lift
    L=bm.loops.layers.uv.active
    for fc in bm.faces:
        for l in fc.loops:i=l.vert.index;l[L].uv=((v[i,0]+.052/K)/(.104/K),(v[i,2]-.9095)/(.064/K))
    bm.verts.ensure_lookup_table();bmesh.ops.delete(bm,geom=[x for x in bm.verts if not keep[x.index]],context='VERTS');m2=bpy.data.meshes.new(nm);bm.to_mesh(m2);ob=bpy.data.objects.new(nm,m2);S.objects.link(ob);m2.materials.clear()
    mt=bpy.data.materials.new(nm);mt.use_nodes=True;nt=mt.node_tree;tx=nt.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(D+'/'+nm+'2.png');tx.image.pack();tx.extension='CLIP';bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED');nt.links.new(tx.outputs[0],bs.inputs['Base Color']);nt.links.new(tx.outputs[1],bs.inputs['Alpha']);m2.materials.append(mt);parts.append(ob)
# --- joints of this body, and how each moves onto the player's rest pose
J={'Hips':(0,0,.56),'Spine':(0,0,.61),'Spine1':(0,0,.67),'Spine2':(0,0,.735),'Neck':(0,.018,.838),'Head':(0,.004,.868)}
for s,x in(('Left',1),('Right',-1)):
    for n,(a,b_,c) in dict(Shoulder=(.035,.02,.812),Arm=(.118,.035,.803),ForeArm=(.25,.030,.790),Hand=(.385,.010,.785),HandEnd=(.44,0,.777),UpLeg=(.052,0,.53),Leg=(.074,.006,.305),Foot=(.103,.037,.075),ToeBase=(.107,-.035,.011),ToeEnd=(.107,-.085,.011)).items():J[s+n]=(a*x,b_,c)
J={k:np.array(q,float) for k,q in J.items()};SC=.90;T={}
swing=lambda a,b:np.array(Vector(a/np.linalg.norm(a)).rotation_difference(Vector(b/np.linalg.norm(b))).to_matrix())
def seg(n,A,B_,a,b,th):
    ax=(B_-A)/np.linalg.norm(B_-A);k=np.linalg.norm(b-a)/np.linalg.norm(B_-A);'Hand' in n or print('RUAS',n,round(k,2));L=swing(B_-A,b-a)@(np.eye(3)*th+(k-th)*np.outer(ax,ax));T[n]=(L,a-L@A)
def plain(n,A,a,s,sz):L=np.diag([s,s,sz]);T[n]=(L,a-L@A)
for x,y in(('Hips','Spine'),('Spine','Spine1'),('Spine1','Spine2'),('Spine2','Neck')):plain(x,J[x],bone(x),SC,(bone(y)[2]-bone(x)[2])/(J[y][2]-J[x][2]))
skin=np.array([(bpy.data.objects['Kulit'].matrix_world@x.co)[:] for x in bpy.data.objects['Kulit'].data.vertices]);eye=bone('Head')[2]+(.8935-.828)*.965;c=skin[(abs(skin[:,0])<.012)&(abs(skin[:,2]-(eye+.02))<.006)];cy=(c[:,1].min()+c[:,1].max())/2;q=v[(abs(v[:,0])<.012)&(abs(v[:,2]-.95)<.006)];hs=K*.965;L=np.eye(3)*hs;T['Head']=(L,np.array([0,cy-hs*(q[:,1].min()+q[:,1].max())/2,eye-hs*.9316]));print('MATA tinggi',round(eye,4),'tengah',round(cy,4),'dagu',round(float((L@np.array([0,0,.866])+T['Head'][1])[2]),4))
plain('Neck',J['Neck'],bone('Neck'),.98,.9)
for s in('Left','Right'):
    plain(s+'Shoulder',J[s+'Shoulder'],bone(s+'Shoulder'),SC,SC)
    for x,y,t in(('Arm','ForeArm',.80),('ForeArm','Hand',.88),('UpLeg','Leg',.90),('Leg','Foot',.90)):seg(s+x,J[s+x],J[s+y],bone(s+x),bone(s+y),t)
    e=bone(s+'Hand')-bone(s+'ForeArm');R=swing(J[s+'HandEnd']-J[s+'Hand'],e);T[s+'Hand']=(R*.92,bone(s+'Hand')-R@J[s+'Hand']*.92)
    for n,y in(('Foot','ToeBase'),('ToeBase','ToeEnd')):
        A=J[s+n];e=bone(s+'ToeBase')-bone(s+'Foot');e[2]=0;d=J[s+y]-A;d[2]=0;R=swing(d,e);at=bone(s+n).copy();at[2]=.9*A[2]+.0;T[s+n]=(R*.9,at-R@A*.9)
    for fn in('Thumb','Index','Middle','Ring','Pinky'):
        side=1 if s=='Left' else -1;hv=v*np.array([side,1,1])
        if fn=='Thumb':
            th=hv[(hv[:,0]>.41)&(hv[:,0]<.46)&(hv[:,1]<-.030)];tip=th[np.argsort(th[:,1])[:25]].mean(0);base=np.array([.402,-.012,.776])
        else:
            a=hv[abs(hv[:,0]-.472)<.004];ys=np.sort(a[:,1]);cut=np.where(np.diff(ys)>.0012)[0];edge=[ys[0]-1e-4,*[(ys[c]+ys[c+1])/2 for c in cut],ys[-1]+1e-4]
            if len(edge)!=5:edge=list(np.linspace(ys[0],ys[-1],5))
            q_=('Index','Middle','Ring','Pinky').index(fn);g_=a[(a[:,1]>edge[q_])&(a[:,1]<edge[q_+1])];mid_=g_.mean(0);tipx=hv[(hv[:,0]>.45)&(abs(hv[:,1]-mid_[1])<.004)][:,0].max();tip=np.array([tipx,mid_[1],mid_[2]]);base=np.array([.438,mid_[1]*.94,.779])
        flip=np.array([side,1,1]);b1,b2,b3=(bone(f'{s}Hand{fn}{i}') for i in(1,2,3));end=b3+(b3-b2);L_=np.array([0,np.linalg.norm(b2-b1),np.linalg.norm(b3-b1),np.linalg.norm(end-b1)]);L_/=L_[3];js=[(base+(tip-base)*k)*flip for k in L_];rb=[b1,b2,b3,end]
        if side>0:print('JARI',fn,base.round(3),tip.round(3))
        for i in(1,2,3):seg(f'{s}Hand{fn}{i}',js[i-1],js[i],rb[i-1],rb[i],.92)
names=list(T);ix={n:i for i,n in enumerate(names)};om=old.data;ov=np.array([(old.matrix_world@x.co)[:] for x in om.vertices]);W=np.zeros((len(ov),len(names)));gm={}
for g in old.vertex_groups:
    n=g.name.replace(P_,'')
    if 'Toe' in n:n=n[:n.index('Toe')]+'ToeBase'
    if n.endswith('4'):n=n[:-1]+'3'
    gm[g.index]=ix.get(n)
for x in om.vertices:
    for e in x.groups:
        if gm.get(e.group) is not None:W[x.index,gm[e.group]]+=e.weight
W/=np.maximum(W.sum(1,keepdims=True),1e-6);posed=sum(W[:,[i]]*((ov-T[n][1])@np.linalg.inv(T[n][0]).T) for i,n in enumerate(names))
def weights(vv,ff):
    w=np.zeros((len(vv),len(names)));side=np.where(vv[:,0]>=0,'Left','Right');reg=np.where((vv[:,2]>.7)&(abs(vv[:,0])>.15),'arm',np.where(vv[:,2]<.48,'leg','trunk'))
    for sd in('Left','Right'):
        for rg in('arm','leg','trunk'):
            I=np.where((side==sd)&(reg==rg))[0]
            if len(I)==0:continue
            ok=[i for i,n in enumerate(names) if (rg=='arm' and n.startswith(sd) and ('Arm' in n or 'Hand' in n or 'Shoulder' in n)) or (rg=='leg' and n.startswith(sd) and('Leg' in n or 'Foot' in n or 'Toe' in n)) or (rg=='trunk' and ('Spine' in n or n in('Hips','Neck','Head') or (n.startswith(sd) and ('Shoulder' in n or n.endswith('Arm') and 'Fore' not in n or 'UpLeg' in n))))]
            src=np.where(W[:,ok].sum(1)>.6)[0];kd=kdtree.KDTree(len(src));[kd.insert(posed[i],int(i)) for i in src];kd.balance()
            for i in I:
                for co,j,d in kd.find_n(vv[i],8):w[i,ok]+=W[j,ok]/(d+.003)**2
    w/=w.sum(1,keepdims=True);e=np.concatenate([ff[:,[0,1]],ff[:,[1,2]],ff[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=len(vv)),1)[:,None];calm=np.where((abs(vv[:,0])>.40)[:,None],.0,1.)
    for k in range(12):
        s=np.zeros_like(w);np.add.at(s,e[:,0],w[e[:,1]]);w=w+(s/dg-w)*.5*(calm if k>2 else 1)
    h=np.clip((vv[:,2]-.862-.10*np.clip(vv[:,1]+.01,0,1))/.014,0,1)[:,None];H=np.zeros_like(w);H[:,ix['Head']]=1;w=w*(1-h)+H*h;return w/w.sum(1,keepdims=True)
for ob in parts:
    me=ob.data;bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob;md=ob.modifiers.new('d','DECIMATE');md.ratio=.46 if ob.name=='Badan' else .999
    if ob.name=='Badan':  # the face keeps every triangle
        g=ob.vertex_groups.new(name='muka');g.add([int(i) for i in np.where((v[:,2]>.86)&(v[:,1]<.02)|(abs(v[:,0])>.39))[0]],1,'REPLACE');md.vertex_group='muka';md.invert_vertex_group=True
    bpy.ops.object.modifier_apply(modifier='d');vv=np.array([x.co[:] for x in me.vertices]);ff=np.array([p.vertices[:] for p in me.polygons]);w=weights(vv,ff) if ob.name=='Badan' else np.eye(len(names))[np.full(len(vv),ix['Head'])]
    if ob.name=='Badan':np.save(D+'/badan_w.npy',w);np.save(D+'/badan_t.npy',vv);np.save(D+'/badan_L.npy',np.array([T[n][0] for n in names]));np.save(D+'/badan_o.npy',np.array([T[n][1] for n in names]))
    r=sum(w[:,[j]]*(vv@T[n][0].T+T[n][1]) for j,n in enumerate(names));me.vertices.foreach_set('co',r.astype(np.float32).ravel());me.update();ob.vertex_groups.clear()
    for j,n in enumerate(names):
        k=np.where(w[:,j]>.01)[0]
        if len(k):
            g=ob.vertex_groups.new(name=P_+n)
            for i in k:g.add([int(i)],float(w[i,j]),'REPLACE')
    for p in me.polygons:p.use_smooth=True
    md=ob.modifiers.new('rig','ARMATURE');md.object=rig;print('JADI',ob.name,len(me.vertices),len(me.polygons),'bawah',round(float(r[:,2].min()),4),'atas',round(float(r[:,2].max()),4))
np.save(D+'/nama.npy',np.array(names));bpy.data.objects.remove(bpy.data.objects['Kulit']);bpy.ops.wm.save_as_mainfile(filepath=D+'/karakter.blend')
