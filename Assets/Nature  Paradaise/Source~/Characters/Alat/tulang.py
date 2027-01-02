# tulang.py D who : puts the bald body on the player's skeleton, exports body, eyes and brows, keeps what the clothes need in tl_<who>.npz
import bpy,bmesh,sys,json,numpy as np
from mathutils import Matrix,Vector,kdtree
D,who=sys.argv[-2:];OUT=f'{D}/keluar/{who.capitalize()}';sys.path.insert(0,D);import tulis
bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');S=bpy.context.scene.collection;rig=bpy.data.objects['Armature'];old=bpy.data.objects['PlayerModel']
if rig.animation_data:rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update();P_='mixamorig:';bone=lambda n:np.array((rig.matrix_world@rig.data.bones[P_+n].head_local)[:])
for n in('Mata','Alis'):bpy.data.objects.remove(bpy.data.objects[n])
with bpy.data.libraries.load(f'{D}/{who}4.blend') as (a,b):b.objects=[x for x in a.objects if x in('Mata','Alis') or x.startswith(who+'3')]
parts={('Badan' if o.name.startswith(who) else o.name.split('.')[0]):o for o in b.objects}
for o in parts.values():S.objects.link(o)
o=parts['Badan'];me=o.data;v=np.array([x.co[:] for x in me.vertices]);G=who=='cewek'
# joints of this body in its T-pose
J={'Hips':(0,.005,.53),'Spine':(0,0,.575),'Spine1':(0,0,.63),'Spine2':(0,.004,.695),'Neck':(0,.018,.806 if not G else .796),'Head':(0,.006,.838 if not G else .832)}
xs,ya=(.100,.034) if G else (.112,.036)
for s,x in(('Left',1),('Right',-1)):
    hip=.055 if G else .052;kx=.082 if G else .078;fx=.112 if G else .103
    for n,(a_,b_,c_) in dict(Shoulder=(.035,.022,.785 if not G else .778),Arm=(xs,ya,.772 if not G else .766),ForeArm=(.245,.036,.760 if not G else .753),Hand=(.372,.028 if not G else .016,.753 if not G else .747),HandEnd=(.44,.018 if not G else .0,.745 if not G else .736),UpLeg=(hip,.006,.50),Leg=(kx,.014,.290),Foot=(fx,.034,.075),ToeBase=(fx+.010,-.035,.011),ToeEnd=(fx+.018,-.085,.011)).items():J[s+n]=(a_*x,b_,c_)
J={k:np.array(q,float) for k,q in J.items()};SC=.90;T={}
swing=lambda a,b:np.array(Vector(a/np.linalg.norm(a)).rotation_difference(Vector(b/np.linalg.norm(b))).to_matrix())
def seg(n,A,B_,a,b,th):
    ax=(B_-A)/np.linalg.norm(B_-A);k=np.linalg.norm(b-a)/np.linalg.norm(B_-A);'Hand' in n or print('TL ruas',n,round(k,2));L=swing(B_-A,b-a)@(np.eye(3)*th+(k-th)*np.outer(ax,ax));T[n]=(L,a-L@A)
def plain(n,A,a,s,sz):L=np.diag([s,s,sz]);T[n]=(L,a-L@A)
for x,y in(('Hips','Spine'),('Spine','Spine1'),('Spine1','Spine2'),('Spine2','Neck')):plain(x,J[x],bone(x),SC,(bone(y)[2]-bone(x)[2])/(J[y][2]-J[x][2]))
skin=np.array([(bpy.data.objects['Kulit'].matrix_world@x.co)[:] for x in bpy.data.objects['Kulit'].data.vertices]);eye=bone('Head')[2]+(.8935-.828)*.965;c=skin[(abs(skin[:,0])<.012)&(abs(skin[:,2]-(eye+.02))<.006)];cy=(c[:,1].min()+c[:,1].max())/2;q=v[(abs(v[:,0])<.012)&(abs(v[:,2]-.925)<.006)];hs=1.06;L=np.eye(3)*hs;ez=.905;T['Head']=(L,np.array([0,cy-hs*(q[:,1].min()+q[:,1].max())/2,eye-hs*ez]));print('TL mata',round(eye,4),'puncak',round(float(hs*v[:,2].max()+T['Head'][1][2]),3))
plain('Neck',J['Neck'],bone('Neck'),.96,.95)
for s in('Left','Right'):
    plain(s+'Shoulder',J[s+'Shoulder'],bone(s+'Shoulder'),SC,SC)
    for x,y,t in(('Arm','ForeArm',.86),('ForeArm','Hand',.90),('UpLeg','Leg',.92),('Leg','Foot',.92)):seg(s+x,J[s+x],J[s+y],bone(s+x),bone(s+y),t)
    e=bone(s+'Hand')-bone(s+'ForeArm');R=swing(J[s+'HandEnd']-J[s+'Hand'],e);T[s+'Hand']=(R*.92,bone(s+'Hand')-R@J[s+'Hand']*.92)
    for n,y in(('Foot','ToeBase'),('ToeBase','ToeEnd')):
        A=J[s+n];e=bone(s+'ToeBase')-bone(s+'Foot');e[2]=0;d=J[s+y]-A;d[2]=0;sg=1 if s=='Left' else -1;q_=np.radians(18 if G else 20)*sg;e=np.array([[np.cos(q_),np.sin(q_),0],[-np.sin(q_),np.cos(q_),0],[0,0,1]])@e;R=swing(d,e)@np.diag([.88,.87,.9]);an=bone(s+'Foot').copy();an[2]=0;o_=an-R@np.array([J[s+'Foot'][0],J[s+'Foot'][1],0]);T[s+n]=(R,o_)
    side=1 if s=='Left' else -1;hv=v*np.array([side,1,1])
    for fn in('Thumb','Index','Middle','Ring','Pinky'):
        if fn=='Thumb':th=hv[(hv[:,0]>.40)&(hv[:,0]<.475)];tip=th[np.argsort(th[:,1])[:20]].mean(0);base=np.array([.398,tip[1]*.35,.744 if not G else .738])
        else:
            a=hv[abs(hv[:,0]-.474)<.004];ys=np.sort(a[:,1]);gp=np.diff(ys);gp[(ys[1:]-ys[0]<.006)|(ys[-1]-ys[:-1]<.006)]=0;cut=np.sort(np.argsort(-gp)[:3]);edge=[ys[0]-1e-4,*[(ys[c]+ys[c+1])/2 for c in cut],ys[-1]+1e-4]
            if len(edge)!=5:print('TL jari rata',s,len(edge));edge=list(np.linspace(ys[0],ys[-1],5))
            q_=('Index','Middle','Ring','Pinky').index(fn);g_=a[(a[:,1]>=edge[q_])&(a[:,1]<=edge[q_+1])];mid_=g_.mean(0) if len(g_) else np.array([.474,(edge[q_]+edge[q_+1])/2,a[:,2].mean()]);tipx=hv[(hv[:,0]>.45)&(abs(hv[:,1]-mid_[1])<.004)][:,0].max();tip=np.array([tipx,mid_[1],mid_[2]]);base=np.array([.438,mid_[1]*.96,mid_[2]+.003])
        flip=np.array([side,1,1]);b1,b2,b3=(bone(f'{s}Hand{fn}{i}') for i in(1,2,3));end=b3+(b3-b2);L_=np.array([0,np.linalg.norm(b2-b1),np.linalg.norm(b3-b1),np.linalg.norm(end-b1)]);L_/=L_[3];js=[(base+(tip-base)*k)*flip for k in L_];rb=[b1,b2,b3,end]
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
    w=np.zeros((len(vv),len(names)));side=np.where(vv[:,0]>=0,'Left','Right');reg=np.where((vv[:,2]>.67)&(abs(vv[:,0])>.14),'arm',np.where(vv[:,2]<.44,'leg','trunk'))
    for sd in('Left','Right'):
        for rg in('arm','leg','trunk'):
            I=np.where((side==sd)&(reg==rg))[0]
            if len(I)==0:continue
            ok=[i for i,n in enumerate(names) if (rg=='arm' and n.startswith(sd) and ('Arm' in n or 'Hand' in n or 'Shoulder' in n)) or (rg=='leg' and n.startswith(sd) and('Leg' in n or 'Foot' in n or 'Toe' in n)) or (rg=='trunk' and ('Spine' in n or n in('Hips','Neck','Head') or (n.startswith(sd) and ('Shoulder' in n or n.endswith('Arm') and 'Fore' not in n or 'UpLeg' in n))))]
            src=np.where(W[:,ok].sum(1)>.6)[0];kd=kdtree.KDTree(len(src));[kd.insert(posed[i],int(i)) for i in src];kd.balance()
            for i in I:
                for co,j,d in kd.find_n(vv[i],8):w[i,ok]+=W[j,ok]/(d+.003)**2
    w/=w.sum(1,keepdims=True);e=np.concatenate([ff[:,[0,1]],ff[:,[1,2]],ff[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=len(vv)),1)[:,None];calm=np.where((abs(vv[:,0])>.40)[:,None],.0,1.)
    for k in range(26):
        s=np.zeros_like(w);np.add.at(s,e[:,0],w[e[:,1]]);w=w+(s/dg-w)*.5*(calm if k>2 else 1)
    chin=.843 if not G else .838;h=np.clip((vv[:,2]-chin-.10*np.clip(vv[:,1]+.01,0,1))/.014,0,1)[:,None];H=np.zeros_like(w);H[:,ix['Head']]=1;w=w*(1-h)+H*h;return w/w.sum(1,keepdims=True)
f=np.array([p.vertices[:] for p in me.polygons]);w=weights(v,f);Ls=np.array([T[n][0] for n in names]);Os=np.array([T[n][1] for n in names]);full=sum(w[:,[j]]*(v@Ls[j].T+Os[j]) for j in range(len(names)))
np.savez_compressed(f'{D}/tl_{who}.npz',t=v,w=w,L=Ls,O=Os,names=np.array(names));print('TL badan',full.min(0).round(3),full.max(0).round(3))
bones=[b for b in rig.data.bones if b.name.startswith(P_) and not b.name.endswith('_end')];json.dump(dict(bones=[b.name for b in bones],heads=[round(float(c),6) for b in bones for c in rig.matrix_world@b.head_local]),open(OUT+'/tulang.json','w'))
# which garment hides which bit of skin
order=[l.split()[1] for l in open(D+'/bj.txt') if l.split() and l.split()[0]==who];order=[n for n in order];hid=np.zeros(len(v),np.int64)
size={l.split()[1]:(l.split()[2],float(l.split()[3]),float(l.split()[4])) for l in open(D+'/bj.txt') if l.split() and l.split()[0]==who}
for k,n in enumerate(order):  # all skin between the edges of a garment is under it
    kd_,p1,p2=size[n];c=np.load(f'{D}/bj_{who}_{n}.npy').copy();X=abs(v[:,0]);z=v[:,2]
    if kd_=='atas':c&=~((X<.11)&(z>.785));c|=(X<.13)&(z>p2+.022)&(z<.715)|(X>=(.11 if n=='gblusrenda' else .094))&(X<p1-(.055 if n in('cnoragi','ckemejapantai','gblusrenda') else .022))&(z>.66)
    else:c|=(X<.25)&(z>p2+(np.where(v[:,1]<-.01,.022,.055) if kd_=='rok' else .022))&(z<p1-.014)
    if n=='grokpita':c|=(X>.09)&(X<.25)&(v[:,1]<-.02)&(z>.366)&(z<p1-.014)
    hid|=c.astype(np.int64)<<k
hid|=(v[:,2]<.094).astype(np.int64)<<len(order);an_=v[(abs(v[:,2]-.095)<.006)&(abs(v[:,0])<.2)];yf=an_[:,1].min()+.004;print('TL punggung kaki',yf.round(3));hid|=((v[:,2]<.050)|((v[:,2]<.063)&(v[:,1]<yf))).astype(np.int64)<<(len(order)+1)
json.dump(order,open(f'{D}/keluar/{who}_urut.json','w'))
kd=kdtree.KDTree(len(v));[kd.insert(q,i) for i,q in enumerate(v)];kd.balance()
for nm,ob in parts.items():
    me=ob.data;bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
    if nm=='Badan':
        g=ob.vertex_groups.new(name='muka');g.add([int(i) for i in np.where((v[:,2]>.84)&(v[:,1]<.03)|(abs(v[:,0])>.38))[0]],1,'REPLACE');md=ob.modifiers.new('d','DECIMATE');md.ratio=.44;md.vertex_group='muka';md.invert_vertex_group=True;bpy.ops.object.modifier_apply(modifier='d')
    vv=np.array([x.co[:] for x in me.vertices]);near=np.array([kd.find(q)[1] for q in vv])
    if nm!='Badan':vv=vv+np.array([x.normal[:] for x in me.vertices])*(.0005 if nm=='Alis' else .0003)
    ww=w[near] if nm=='Badan' else np.eye(len(names))[np.full(len(vv),ix['Head'])]
    r=sum(ww[:,[j]]*(vv@Ls[j].T+Os[j]) for j in range(len(names)))
    if nm=='Badan' and G:import dada;r=dada.bust(r)
    me.vertices.foreach_set('co',r.astype(np.float32).ravel());me.update();[setattr(p,'use_smooth',True) for p in me.polygons]
    h=None
    if nm=='Badan':ff=np.array([p.vertices[:] for p in me.polygons]);h=hid[near][ff];h=h[:,0]&h[:,1]&h[:,2]
    tulis.part(ob,nm,ww,names,OUT,h,2048 if nm=='Badan' else 0);print('TL jadi',nm,len(me.vertices),len(me.polygons))
import coba_warna;coba_warna.faces(D,who,OUT)
