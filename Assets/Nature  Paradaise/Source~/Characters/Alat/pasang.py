# Puts the split character on the player's own skeleton: fits it to the rest pose, copies weights, previews real actions, writes it out.
import bpy,sys,math,json,numpy as np
from mathutils import Matrix,Vector,kdtree
D=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.open_mainfile(filepath=D+'/rig.blend')
rig=bpy.data.objects['Armature'];old=bpy.data.objects['PlayerModel'];mw=rig.matrix_world
if rig.animation_data:rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
P='mixamorig:';bone=lambda n:np.array((mw@rig.data.bones[P+n].head_local)[:])
with bpy.data.libraries.load(D+'/bagian2.blend') as (a,b):b.objects=[n for n in a.objects if n.startswith('tripo_part') or n in('Mata','Alis')]
parts={(o.name if o.name in('Mata','Alis') else int(o.name.split('_')[-1])):o for o in b.objects}
G={'Rambut':[0],'Kulit':[12,7,8,9,10,11,13,14,5,6],'Atasan':[1],'Bawahan':[2],'Sepatu':[3,4],'Mata':['Mata'],'Alis':['Alis']}
YAW=math.radians(float(sys.argv[sys.argv.index('--')+2]) if len(sys.argv)>sys.argv.index('--')+2 else 24);HEADYAW=math.radians(float(sys.argv[sys.argv.index('--')+3]) if len(sys.argv)>sys.argv.index('--')+3 else 20)
C=np.array([-.012,.013,0]);cs,sn=math.cos(-YAW),math.sin(-YAW);RY=np.array([[cs,-sn,0],[sn,cs,0],[0,0,1]])
turn=lambda p:(np.asarray(p,float)-C)@RY.T
V={k:turn(np.array([v.co[:] for v in o.data.vertices])) for k,o in parts.items()}
def mid(ids,z,w=.01):
    p=np.concatenate([V[i] for i in ids]);p=p[abs(p[:,2]-z)<w];return np.array([(p[:,0].min()+p[:,0].max())/2,(p[:,1].min()+p[:,1].max())/2,z])
J={}
for s,fore,up,hand,leg,shoe in(('Right',13,10,(7,11),5,4),('Left',9,14,(8,),6,3)):
    J[s+'Hand']=mid([fore,*hand],.488);J[s+'ForeArm']=mid([fore,up],.622);J[s+'HandEnd']=mid(hand,.42)
    J[s+'Leg']=mid([leg],.288);J[s+'Foot']=mid([leg],.095)
    f=V[shoe];a=J[s+'Foot'];d=f[f[:,2]<.05];far=d[np.argsort(-np.linalg.norm(d[:,:2]-a[:2],axis=1))[:60]].mean(0);J[s+'ToeBase']=a+(far-a)*.62;J[s+'ToeBase'][2]=.010;J[s+'ToeEnd']=far*1.;J[s+'ToeEnd'][2]=.010
q=turn([[-.113,-.033,.742],[.089,.059,.742]]);J['RightArm'],J['LeftArm']=q
for s,x in(('Right',-1),('Left',1)):J[s+'UpLeg']=np.array([x*.052,0,.505]);J[s+'Shoulder']=np.array([x*.03,0,.768])
n=mid([12],.815);h=mid([12],.845)
J['Hips']=np.array([0,0,.535]);J['Spine']=np.array([0,0,.585]);J['Spine1']=np.array([0,0,.64]);J['Spine2']=np.array([0,0,.705]);J['Neck']=np.array([n[0],n[1],.79]);J['Head']=np.array([n[0],n[1],.828])
for k,v in J.items():print('SENDI',k,v.round(3))
SC=.965
def swing(a,b):
    a=a/np.linalg.norm(a);b=b/np.linalg.norm(b);return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())
T={}  # new body -> player's rest pose
def seg(name,A,B,a,b,thick=SC,limit=(.7,1.45)):
    R=swing(B-A,b-a);ax=(B-A)/np.linalg.norm(B-A);k=np.linalg.norm(b-a)/np.linalg.norm(B-A);print('RUAS',name,round(k/SC,2));k=min(max(k,limit[0]),limit[1]);S=np.eye(3)*thick+(k-thick)*np.outer(ax,ax);L=R@S;T[name]=(L,a-L@A)
def plain(name,A,a,yaw=0,s=SC,sz=None):
    c,d=math.cos(yaw),math.sin(yaw);L=np.array([[c,-d,0],[d,c,0],[0,0,1]])@np.diag([s,s,sz or s]);T[name]=(L,a-L@A)
ch=[('Hips','Spine'),('Spine','Spine1'),('Spine1','Spine2'),('Spine2','Neck')]
for x,y in ch:plain(x,J[x],bone(x),sz=(bone(y)[2]-bone(x)[2])/(J[y][2]-J[x][2]))
plain('Neck',J['Neck'],bone('Neck'),HEADYAW/2);plain('Head',J['Head'],bone('Head'),HEADYAW)
for s in('Right','Left'):
    plain(s+'Shoulder',J[s+'Shoulder'],bone(s+'Shoulder'))
    for x,y in(('Arm','ForeArm'),('ForeArm','Hand'),('UpLeg','Leg'),('Leg','Foot'),('Foot','ToeBase')):seg(s+x,J[s+x],J[s+y],bone(s+x),bone(s+y))
    seg(s+'Hand',J[s+'Hand'],J[s+'HandEnd'],bone(s+'Hand'),bone(s+'Hand')+(bone(s+'Hand')-bone(s+'ForeArm')));L=T[s+'Hand'][0];u=(J[s+'HandEnd']-J[s+'Hand']);u/=np.linalg.norm(u);e=bone(s+'Hand')-bone(s+'ForeArm');R=swing(u,e);T[s+'Hand']=(R*SC,bone(s+'Hand')-R@J[s+'Hand']*SC)
    u=J[s+'ToeEnd']-J[s+'ToeBase'];e=bone(s+'ToeBase')-bone(s+'Foot');e[2]=0;R=swing(u,e);T[s+'ToeBase']=(R*SC,bone(s+'ToeBase')-R@J[s+'ToeBase']*SC)
    # soles flat
for s in('Right','Left'):
    for n in('Foot','ToeBase'):T[s+n]=(T[s+n][0],T[s+n][1]+np.array([0,0,.0135]))  # soles on the ground
names=list(T);ix={n:i for i,n in enumerate(names)}
# the player's weights, fingers folded into the hand
om=old.data;ov=np.array([(old.matrix_world@v.co)[:] for v in om.vertices]);W=np.zeros((len(ov),len(names)))
gmap={}
for g in old.vertex_groups:
    nm=g.name.replace(P,'')
    if 'Hand' in nm:nm=nm[:nm.index('Hand')]+'Hand'
    if 'Toe' in nm:nm=nm[:nm.index('Toe')]+'ToeBase'
    gmap[g.index]=ix.get(nm)
for v in om.vertices:
    for e in v.groups:
        if gmap.get(e.group) is not None:W[v.index,gmap[e.group]]+=e.weight
W/=np.maximum(W.sum(1,keepdims=True),1e-6)
back={n:(np.linalg.inv(L),None) for n,(L,t) in T.items()}
posed=sum(W[:,[i]]*((ov-T[n][1])@back[n][0].T) for i,n in enumerate(names))
allow={'Rambut':['Head'],'Mata':['Head'],'Alis':['Head'],12:['Head','Neck','Spine2'],'Atasan':['Hips','Spine','Spine1','Spine2','Neck','LeftShoulder','RightShoulder','LeftArm','RightArm'],'Bawahan':['Hips','Spine','LeftUpLeg','RightUpLeg','LeftLeg','RightLeg']}
for i in(7,11,13,10):allow[i]=['RightShoulder','RightArm','RightForeArm','RightHand']
for i in(8,9,14):allow[i]=['LeftShoulder','LeftArm','LeftForeArm','LeftHand']
allow[5]=['RightUpLeg','RightLeg','RightFoot'];allow[6]=['LeftUpLeg','LeftLeg','LeftFoot'];allow[4]=['RightFoot','RightToeBase'];allow[3]=['LeftFoot','LeftToeBase']
def weigh(v,faces,names_ok,smooth):
    ok=[ix[n] for n in names_ok]
    if len(ok)==1:w=np.zeros((len(v),len(names)));w[:,ok[0]]=1;return w
    src=np.where(W[:,ok].sum(1)>.6)[0];kd=kdtree.KDTree(len(src))
    for i in src:kd.insert(posed[i],int(i))
    kd.balance();w=np.zeros((len(v),len(names)))
    for i,p in enumerate(v):
        for co,j,d in kd.find_n(p,10):w[i,ok]+=W[j,ok]/(d+.004)**2
    w/=w.sum(1,keepdims=True);e=np.array([[f[a],f[(a+1)%3]] for f in faces for a in range(3)]);e=np.concatenate([e,e[:,::-1]]);deg=np.bincount(e[:,0],minlength=len(v))[:,None]
    for _ in range(smooth):
        s=np.zeros_like(w);np.add.at(s,e[:,0],w[e[:,1]]);w=.5*w+.5*s/np.maximum(deg,1)
    return w/w.sum(1,keepdims=True)
BUDGET={'Rambut':.42,'Kulit':.42,'Atasan':.30,'Bawahan':.28,'Sepatu':.34,'Mata':.5,'Alis':.5}
coll=bpy.context.scene.collection;made=[]
# an arm is one surface: welded before its weights are made, so no seam opens at the elbow or wrist
for keep,more in((13,(10,7,11)),(9,(14,8))):
    bpy.ops.object.select_all(action='DESELECT')
    for i in(keep,*more):
        o=parts[i];coll.objects.link(o);o.parent=None;o.matrix_world=Matrix.Identity(4);o.select_set(True);o.data.uv_layers[0].name='UVMap'
    bpy.context.view_layer.objects.active=parts[keep];bpy.ops.object.join();bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.remove_doubles(threshold=.0006);bpy.ops.object.mode_set(mode='OBJECT')
G['Kulit']=[12,13,9,5,6]
for name,ids in G.items():
    objs=[]
    for i in ids:
        o=parts[i]
        if o.name not in coll.objects:coll.objects.link(o)
        o.parent=None;o.matrix_world=Matrix.Identity(4);me=o.data;me.uv_layers[0].name='UVMap'
        bpy.context.view_layer.objects.active=o;m=o.modifiers.new('d','DECIMATE');m.ratio=.6 if i==12 else BUDGET[name];bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.ops.object.modifier_apply(modifier='d')
        v=turn(np.array([x.co[:] for x in me.vertices]));f=[p.vertices[:] for p in me.polygons];w=weigh(v,f,allow.get(i) or allow[name],14)
        if i in(13,9):  # the arm narrows inside the sleeve, so its cut end never shows
            s='Right' if i==13 else 'Left';A,B=J[s+'Arm'],J[s+'ForeArm'];ax=(B-A)/np.linalg.norm(B-A);q=A+((v-A)@ax)[:,None]*ax;k=np.clip((v[:,2]-.648)/.025,0,1)[:,None];v=v+(q-v)*.30*k
        if i==12:
            k=np.clip((v[:,2]-.825)/.02,0,1)[:,None];h_=np.zeros_like(w);h_[:,ix['Head']]=1;w=w*(1-k)+h_*k
        if name=='Atasan':  # the side of the shirt stays with the chest; only the sleeve follows the arm
            st=lambda x,a,b:np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1));k=np.maximum(st(abs(v[:,0]),.088,.104),st(v[:,2],.700,.745))
            for n in('LeftArm','RightArm'):
                j=ix[n];lost=w[:,j]*(1-k);w[:,j]-=lost;w[:,ix['Spine2']]+=lost*.6;w[:,ix['Spine1']]+=lost*.4
        r=sum(w[:,[j]]*(v@T[n][0].T+T[n][1]) for j,n in enumerate(names));me.vertices.foreach_set('co',r.astype(np.float32).ravel());me.update()
        o.vertex_groups.clear()
        for j,n in enumerate(names):
            g=None
            for k in np.where(w[:,j]>.01)[0]:
                g=g or o.vertex_groups.new(name=P+n);g.add([int(k)],float(w[k,j]),'REPLACE')
        for p in me.polygons:p.use_smooth=True
        objs.append(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    if len(objs)>1:bpy.ops.object.join()
    o=bpy.context.view_layer.objects.active;o.name=name;m=o.modifiers.new('rig','ARMATURE');m.object=rig;made.append(o);print('JADI',name,len(o.data.vertices),len(o.data.polygons))
print('LANTAI',min((o.matrix_world@v.co).z for o in made for v in o.data.vertices),min(ov[:,2]))
bpy.ops.wm.save_as_mainfile(filepath=D+'/cowok.blend')
