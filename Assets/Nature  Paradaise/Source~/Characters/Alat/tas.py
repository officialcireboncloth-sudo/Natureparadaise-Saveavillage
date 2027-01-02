# tas.py D who : both bags, hung over every top (<bag>_<top>.bin); the straps lie on the cloth itself
import bpy,sys,json,struct,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:];D,who=a[:2];sys.path.insert(0,D);import tulis
OUT=f'{D}/keluar/{who.capitalize()}';order=json.load(open(f'{D}/keluar/{who}_urut.json'));kinds={l.split()[1]:l.split()[2] for l in open(D+'/bj.txt') if l.split() and l.split()[0]==who};names=[x.strip() for x in open(OUT+'/Badan.txt').read().split('\n')];tops=[g for g in order if kinds[g]=='atas'];HOOD=('ghudi','chudi','cvarsity');G=who=='cewek'
def read(n):
    b=open(f'{OUT}/{n}.bin','rb').read();nv,nt=struct.unpack('<ii',b[:8]);g=lambda t,c,o:np.frombuffer(b,t,nv*c,8+nv*o).reshape(-1,c);ids,w=g('<i4',4,32),g('<f4',4,48);W=np.zeros((nv,len(names)));[np.add.at(W,(np.arange(nv),ids[:,k]),w[:,k]) for k in range(4)];return g('<f4',3,0).astype(float),W,np.frombuffer(b,'<i4',nt*3,8+nv*64).reshape(-1,3)
def model(file,tris):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{file}.blend');o=max((x for x in bpy.data.objects if x.type=='MESH'),key=lambda x:len(x.data.polygons));o.parent=None;bpy.context.view_layer.update();me=o.data;me.transform(o.matrix_world.copy());o.matrix_world.identity()
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;md=o.modifiers.new('d','DECIMATE');md.ratio=min(1,tris/len(me.polygons));bpy.ops.object.modifier_apply(modifier='d');me.calc_loop_triangles();v=np.array([x.co[:] for x in me.vertices]);f=np.array([t.vertices[:] for t in me.loop_triangles]);U=np.array([u.uv[:] for u in me.uv_layers.active.data]);uv=np.array([U[list(t.loops)] for t in me.loop_triangles]);im=tulis.image_of(me.materials[0]).copy();im.scale(1024,1024);px=np.array(im.pixels[:],np.float32).reshape(1024,1024,4)
    # depth along y, pocket and buckle to the back (+y): the side whose outermost points cover least
    def spread(ax,s):q=v[:,ax]*s;I=q>q.max()-.10*np.ptp(q);o_=[k for k in(0,1,2) if k!=ax];return np.prod([np.ptp(np.sort(v[I,k])) for k in o_])
    ax=0 if np.ptp(v[:,0])<np.ptp(v[:,1]) else 1;s=1 if spread(ax,1)<spread(ax,-1) else -1
    if ax==0:v=np.stack([-v[:,1]*s,v[:,0]*s,v[:,2]],1)
    elif s<0:v=v*[-1,-1,1]
    v-=(v.min(0)+v.max(0))/2;print('TAS',file,'sumbu',ax,s,np.ptp(v,0).round(3),len(f));return v,f,uv,px
def atlas(px,leather):  # the bag's picture above, a strip of stitched leather below
    S=1024;B=120;R=np.ones((S,S,4),np.float32);yy=(np.arange(S-B)/(S-B)*S).astype(int);R[B:]=px[yy];h=np.arange(B)[:,None]/B;x=np.arange(S)[None];rng=np.random.default_rng(3);n=np.repeat(np.repeat(rng.random((B//6+1,S//16+1)),6,0),16,1)[:B,:S];e=np.minimum(h,1-h);k=.88+.16*np.clip(e*5,0,1)+.05*(n-.5);c=leather[None,None]*k[...,None];st=(abs(e-.16)<.03)&((x%20)<12);c=np.where(st[...,None],np.minimum(leather*1.55,1),c);R[:B,:,:3]=c;im=bpy.data.images.new('tas',S,S);im.pixels.foreach_set(R.ravel());im.update();return im,B/S
def cat(P,n):  # smooth line through the points
    P=np.array(P,float);P=np.concatenate([[2*P[0]-P[1]],P,[2*P[-1]-P[-2]]]);o=[]
    for t in np.linspace(0,len(P)-3-1e-6,n):i=int(t);s=t-i;p=P[i:i+4];o.append(.5*(2*p[1]+(p[2]-p[0])*s+(2*p[0]-5*p[1]+4*p[2]-p[3])*s*s+(3*p[1]-p[0]-3*p[2]+p[3])*s**3))
    return np.array(o)
class Cloth:
    def __init__(s,n):
        v,W,t=read(n);arm=W[:,[i for i,k in enumerate(names) if 'Arm' in k or 'Hand' in k]].sum(1);hd=n in HOOD;keep=arm[t].mean(1)<.55;s.v,s.W=v,W;s.t=t[keep];s.hood=False;b,Wb,tb=read('Badan');ab=Wb[:,[i for i,k in enumerate(names) if 'Arm' in k or 'Hand' in k or k=='Head']].sum(1);tb=tb[ab[tb].mean(1)<.5];k=len(v);s.V=np.concatenate([v,b]);s.WW=np.concatenate([W,Wb]);s.T=np.concatenate([s.t,tb+k]);s.tree=BVHTree.FromPolygons(s.V.tolist(),s.T.tolist())
    def out(s,frm,to):  # the outermost cloth on the way; under a hood the cloth below it
        frm,to=Vector(frm),Vector(to);d=(to-frm);L=d.length;d.normalize();at=0;hits=[]
        while at<L:
            q,n,i,x=s.tree.ray_cast(frm+d*at,d,L-at)
            if q is None:break
            at+=x;hits.append((at,i));at+=.0006
        if not hits:return None
        if s.hood and frm.z+d.z*hits[-1][0]>.735:
            sk=[h for h in hits if h[1]<len(s.t)] or hits;f0=sk[0][0];hits=[h for h in sk if h[0]<f0+.016]
        at,i=hits[-1];p=np.array(frm+d*at);tv=s.T[i];k=1/(np.linalg.norm(s.V[tv]-p,axis=1)+1e-4);return p,(s.WW[tv]*(k/k.sum())[:,None]).sum(0),np.array(d)
def strap(C,inner,outer,wide,thick,ends,n=54):
    """A belt along the line; ends: (point, weights, reach) the belt runs into."""
    I_,O_=cat(inner,n),cat(outer,n);T=np.gradient(O_,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True);Nn=O_-I_;Nn/=np.linalg.norm(Nn,axis=1,keepdims=True);mid=[C.out(i,o+(o-i)*.5) for i,o in zip(I_,O_)];ok=[k for k,m in enumerate(mid) if m];P=np.array([np.interp(range(n),ok,[mid[k][0][q] for k in ok]) for q in range(3)]).T;W=np.array([mid[min(ok,key=lambda q:abs(q-k))][1] for k in range(n)])
    def soft(A,m):
        for _ in range(m):B=A.copy();B[1:-1]=(A[:-2]+2*A[1:-1]+A[2:])/4;A=B
        return A
    P0=P.copy();S_=soft(P,6)
    for _ in range(3):gap=((P0-S_)*Nn).sum(1).clip(0);S_=soft(S_+Nn*gap[:,None],2)
    P=S_;W=soft(W,5)
    T=np.gradient(P,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True);N=Nn-(Nn*T).sum(1,keepdims=True)*T;N=soft(N/np.linalg.norm(N,axis=1,keepdims=True),4);N/=np.linalg.norm(N,axis=1,keepdims=True);B=np.cross(T,N);rows=[]
    for j in(-1,0,1):  # both edges rest on the cloth too
        h=np.zeros(n)
        for k in range(n):
            q=C.out(P[k]+B[k]*j*wide/2-N[k]*.022,P[k]+B[k]*j*wide/2+N[k]*.022)
            if q:h[k]=np.dot(q[0]-P[k],N[k])
        rows.append(soft(np.maximum(h,-.003)[:,None],4)[:,0])
    h=np.array(rows);h=np.maximum(h,h.mean(0)-.002);vs=[];
    for k,(pt,ew,reach) in zip((0,n-1),ends):
        if pt is None:continue
        for m in range(n):
            x=np.clip(1-abs(m-k)/reach,0,1);x=x*x*(3-2*x);P[m]=P[m]*(1-x)+(np.array(pt)+ (P[m]-P[k])*.25)*x;W[m]=W[m]*(1-x)+ew*x;h[:,m]*=1-x
    L=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]);V,F,UV,WW=[],[],[],[];ring=[(-1,.0),(-1,thick),(0,thick*1.25),(1,thick),(1,.0)]
    for k in range(n):
        for j,z in ring:V.append(P[k]+B[k]*j*wide/2+N[k]*(h[j+1,k]+.0012+z));WW.append(W[k])
    across=[.0,.12,.5,.88,1.]
    for k in range(n-1):
        for c in range(5):
            e=(c+1)%5;q=[k*5+c,k*5+e,k*5+5+e,k*5+5+c];u=[(L[k]/.9,across[c]),(L[k]/.9,across[e]),(L[k+1]/.9,across[e]),(L[k+1]/.9,across[c])];
            if c==4:u=[(x,0.05) for x,_ in u]
            for t in((0,1,2),(0,2,3)):F.append([q[i] for i in t]);UV.append([u[i] for i in t])
    return np.array(V),np.array(F),np.array(UV),np.array(WW)
def write(name,parts,im,strip,pic):
    V,F,UV,W=[],[],[],[];k=0
    for v,f,uv,w,isbelt in parts:
        uv=uv.copy();uv[...,1]=(uv[...,1]*strip*.94+strip*.03) if isbelt else strip+uv[...,1]*(1-strip);uv[...,0]=uv[...,0]%1 if isbelt else uv[...,0];V.append(v);F.append(f+k);UV.append(uv);W.append(w);k+=len(v)
    V,F,UV,W=map(np.concatenate,(V,F,UV,W));me=bpy.data.meshes.new(name);me.from_pydata(V.tolist(),[],F.tolist());u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',UV.reshape(-1,2).astype(np.float32).ravel());o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);import bmesh;b=bmesh.new();b.from_mesh(me)
    b.to_mesh(me);b.free();[setattr(p,'use_smooth',True) for p in me.polygons];n=tulis.part(o,name,W,names,OUT,None,1024 if pic else 0,im if pic else None);bpy.data.objects.remove(o);return n
def rigid(C,pick):w=C.W[pick].mean(0);top=np.argsort(-w)[:3];r=np.zeros_like(w);r[top]=w[top];return r/r.sum()
import os
for bag in('ransel','selempang'):
    v0,f,uv,px=model('tas'+bag,3600);im,strip=atlas(px,np.array((.36,.20,.13)));v0*=np.array([.185,.105,.245] if bag=='ransel' else [.150,.058,.150])/np.ptp(v0,0)
    for g in tops:
        C=Cloth(g);P=C.v
        if bag=='ransel':
            zc=.655;back=[];
            for z in np.linspace(.58,.73,7):
                for x in np.linspace(-.06,.06,5):
                    q=C.out((x,.02,z),(x,.25,z));back.append((z,q[0][1]) if q else (z,.09))
            back=np.array(back);k=np.polyfit(back[:,0],back[:,1],1);k[0]=np.clip(k[0],-.25,.35);b0=np.percentile(back[:,1]-k[0]*(back[:,0]-zc),78);v=v0.copy();v[:,1]+=-v0[:,1].min()+b0-.006+k[0]*v[:,2];v[:,2]+=zc;wr=rigid(C,(P[:,1]>.05)&(abs(P[:,0])<.07)&(P[:,2]>.60)&(P[:,2]<.74));parts=[(v,f,uv,np.tile(wr,(len(v),1)),False)];yb=lambda z:b0+k[0]*(z-zc)
            for s in(1,-1):
                inner=[(.040*s,.03,.70),(.060*s,.025,.70),(.066*s,.015,.70),(.055*s,.02,.69),(.050*s,.02,.650),(.045*s,.02,.620),(.045*s,.02,.592),(.050*s,.03,.575)]
                outer=[(.042*s,.17,.750),(.064*s,.085,.860),(.072*s,-.03,.865),(.074*s,-.16,.735),(.085*s,-.16,.665),(.150*s,-.065,.620),(.165*s,.060,.590),(.082*s,.17,.572)]
                parts.append((*strap(C,inner,outer,.027,.0055,[((.040*s,yb(.745)+.012,.745),wr,5),((.078*s,yb(.570)+.016,.570),wr,6)]),True))
        else:
            an=np.radians(118);u=np.array([np.sin(an),-np.cos(an)]);zc=.515;rr=[]
            for z in(.47,.50,.53,.56):
                for da in(-.25,0,.25):
                    q=C.out((0,.02,z),(.30*np.sin(an+da),.02-.30*np.cos(an+da),z))
                    if q:rr.append(np.hypot(q[0][0],q[0][1]-.02))
            R=max(np.percentile(rr,80),.128 if G else .120);rot=np.array([[u[1],u[0]],[-u[0],u[1]]]);v=v0.copy();v[:,1]-=v0[:,1].min();v[:,:2]=v[:,:2]@rot.T;v[:,0]+=u[0]*R;v[:,1]+=.02+u[1]*R;v[:,2]+=zc;wr=np.zeros(len(names));wr[names.index('Hips')]=.75;wr[names.index('Spine')]=.25;parts=[(v,f,uv,np.tile(wr,(len(v),1)),False)];side=np.array([u[1],-u[0]]);ztop=zc+.052;e=[np.array([*(np.array([0,.02])+u*(R+.026)+side*.070*q),ztop]) for q in(1,-1)];e.sort(key=lambda q:q[1])
            inner=[(.045,.0,.58),(.03,.01,.62),(.0,.015,.66),(-.035,.015,.69),(-.058,.02,.70),(-.055,.03,.70),(-.035,.03,.68),(.0,.03,.64),(.035,.03,.60),(.05,.035,.58)]
            outer=[(e[0][0]*1.25,-.07,.580),(.085,-.17,.630),(.015,-.18,.690),(-.045,-.17,.750),(-.072,-.03,.870),(-.068,.085,.860),(-.045,.19,.765),(.010,.20,.700),(.065,.20,.630),(e[1][0]*1.05,.20,.585)]
            parts.append((*strap(C,inner,outer,.022,.0045,[(e[0],wr,7),(e[1],wr,7)],72),True))
        n=write(f'{bag}_{g}',parts,im,strip,False)
        if g==('gblussailor' if G else 'kemeja'):write(bag,parts,im,strip,True)
    print('TAS',who,bag,'titik',n)
