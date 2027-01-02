# halus.py : many thin loose strands become one smooth body of hair, filled from the scalp out: no cracks, no splinters, calm paint
import bpy,numpy as np
VOX=.00125;CLOSE={'rpanjang':5};SKULL=[None]
def edges(me):e=np.empty(len(me.edges)*2,np.int64);me.edges.foreach_get('vertices',e);return e.reshape(-1,2)
def co(me):v=np.empty(len(me.vertices)*3,np.float32);me.vertices.foreach_get('co',v);return v.reshape(-1,3).astype(float)
def tris(me):me.calc_loop_triangles();t=np.empty(len(me.loop_triangles)*3,np.int64);me.loop_triangles.foreach_get('vertices',t);return t.reshape(-1,3)
def head(os):  # the bald head, before it leaves the scene
    P=[]
    for o in os:M=np.array(o.matrix_world);v=co(o.data)@M[:3,:3].T+M[:3,3];P.append(dots(v,tris(o.data),zmin=.74,wide=.13))
    SKULL[0]=np.concatenate(P) if P else None;print('BG kepala',len(os),0 if SKULL[0] is None else len(SKULL[0]))
def dots(v,t,zmin=-9,wide=9):  # points all over the faces, closer together than a voxel
    c=v[t].mean(1);t=t[(c[:,2]>zmin)&(abs(c[:,0])<wide)];A,B,C=v[t[:,0]],v[t[:,1]],v[t[:,2]];L=np.max([np.linalg.norm(B-A,axis=1),np.linalg.norm(C-A,axis=1),np.linalg.norm(C-B,axis=1)],0);k=np.ceil(L/(VOX*.7)).astype(int).clip(1,60);out=[v]
    for n in np.unique(k):
        i=k==n;u,w=np.meshgrid(np.arange(n+1)/n,np.arange(n+1)/n);g=(u+w)<=1.0001;u,w=u[g],w[g];out.append((A[i][:,None]+(B-A)[i][:,None]*u[None,:,None]+(C-A)[i][:,None]*w[None,:,None]).reshape(-1,3))
    return np.concatenate(out)
def grow(b,n=1,diag=True):
    for s in range(n):
        o=b.copy()
        for ax in range(3):  # a cube and a cross in turn come near a ball
            src=o if (diag and s%2==1) else b;q=np.moveaxis(src,ax,0);r=np.moveaxis(o,ax,0);r_=q.copy();r[1:]|=r_[:-1];r[:-1]|=r_[1:]
        b=o
    return b
shrink=lambda b,n:~grow(~b,n)
def blur(f,k):
    for _ in range(k):
        for ax in range(3):q=np.moveaxis(f,ax,0);p=q.copy();q[1:-1]=p[1:-1]*.5+(p[:-2]+p[2:])*.25
    return f
def outside(b):  # what can be reached from the edge of the box
    o=np.zeros_like(b);o[0]=o[-1]=o[:,0]=o[:,-1]=o[:,:,0]=o[:,:,-1]=True;o&=~b;last=-1
    while True:
        for _ in range(12):o=grow(o,1,False)&~b
        n=int(o.sum())
        if n==last:return o
        last=n
def net(f,iso):  # naive surface nets
    b=f>iso;sh=np.array(b.shape);corner=[(i,j,k) for i in(0,1) for j in(0,1) for k in(0,1)];cut=lambda a,c:a[c[0]:sh[0]-1+c[0],c[1]:sh[1]-1+c[1],c[2]:sh[2]-1+c[2]]
    s=sum(cut(b,c).astype(np.int8) for c in corner);I=np.argwhere((s>0)&(s<8));idx=np.full(sh-1,-1,np.int64);idx[tuple(I.T)]=np.arange(len(I));P=np.zeros((len(I),3));m=np.zeros(len(I))
    for c in corner:
        for ax in range(3):
            if c[ax]:continue
            d=list(c);d[ax]=1;p=f[tuple((I+c).T)];q=f[tuple((I+d).T)];x=(p>iso)!=(q>iso);t=np.where(x,(iso-p)/np.where(x,q-p,1),0);g=np.array(c,float)[None].repeat(len(I),0);g[:,ax]=t;P+=g*x[:,None];m+=x
    P=I+P/m[:,None];F=[]
    for ax in range(3):
        a1,a2=(ax+1)%3,(ax+2)%3;u=np.moveaxis(b,ax,0);x=np.argwhere(u[:-1]!=u[1:])  # axes after moveaxis: ax, then the others in order
        rest=[i for i in range(3) if i!=ax];E=np.zeros((len(x),3),int);E[:,ax]=x[:,0];E[:,rest[0]]=x[:,1];E[:,rest[1]]=x[:,2];E=E[(E[:,a1]>0)&(E[:,a2]>0)&(E[:,a1]<sh[a1]-1)&(E[:,a2]<sh[a2]-1)];up=b[tuple(E.T)]
        def at(i,j):q=E.copy();q[:,a1]-=i;q[:,a2]-=j;return idx[tuple(q.T)]
        q=np.stack([at(1,1),at(0,1),at(0,0),at(1,0)],1);q[~up]=q[~up][:,::-1];F.append(q)
    return P,np.concatenate(F)
def taubin(v,e,k,last=2):
    dg=np.maximum(np.bincount(e.ravel(),minlength=len(v)),1)[:,None]
    def step(v,l):s=np.stack([np.bincount(e[:,0],v[e[:,1],i],len(v))+np.bincount(e[:,1],v[e[:,0],i],len(v)) for i in range(3)],1);return v+l*(s/dg-v)
    for _ in range(k):v=step(step(v,.6),-.62)
    for _ in range(last):v=step(v,.4)
    return v
def melt(o,n):
    me=o.data;hair=dots(co(me),tris(me));lo=hair.min(0)-VOX*9;hi=hair.max(0)+VOX*9;sh=np.ceil((hi-lo)/VOX).astype(int)+1
    def put(p):b=np.zeros(sh,bool);i=np.round((p-lo)/VOX).astype(int);i=i[((i>=0)&(i<sh)).all(1)];b[tuple(i.T)]=True;return b
    H=put(hair);S=put(SKULL[0]) if SKULL[0] is not None else np.zeros(sh,bool);r=CLOSE.get(n,3);C=shrink(grow(H,r),r-1)  # cracks up to 2r voxels close
    # Everything enclosed by hair and head is hair as well.
    solid=C|grow(S,1);h2=[d//2+1 for d in sh];c=np.zeros(h2,bool);i=np.argwhere(solid)//2;c[tuple(i.T)]=True;free=outside(c);free=np.repeat(np.repeat(np.repeat(free,2,0),2,1),2,2)[:sh[0],:sh[1],:sh[2]];inn=~grow(free,3);body=C|S|inn
    f=blur(body.astype(np.float32),3);v,q=net(f,.5);v=lo+v*VOX;e=np.concatenate([q[:,[0,1]],q[:,[1,2]],q[:,[2,3]],q[:,[3,0]]]);v=taubin(v,np.unique(np.sort(e,1),axis=0),8)
    # Only what lies on the hair stays; bare skin goes.
    near=grow(H,max(3,r+1));i=np.clip(np.round((v-lo)/VOX).astype(int),0,sh-1);ok=near[tuple(i.T)];q=q[ok[q].all(1)]
    # the largest pieces
    root=np.arange(len(v));e=np.concatenate([q[:,[0,1]],q[:,[1,2]],q[:,[2,3]]])
    while True:
        new=root.copy();np.minimum.at(new,e[:,0],root[e[:,1]]);np.minimum.at(new,e[:,1],root[e[:,0]]);new=new[new]
        if (new==root).all():break
        root=new
    k=np.bincount(root[q[:,0]],minlength=len(v));q=q[k[root[q[:,0]]]>.004*len(q)];u,inv=np.unique(q,return_inverse=True);v=v[u];q=inv.reshape(-1,4)
    new=bpy.data.meshes.new('halus');new.from_pydata(v.tolist(),[],q.tolist());[new.materials.append(m) for m in me.materials];new.uv_layers.new(name='UVMap');o.data=new;print('BG halus',n,len(me.polygons),'->',len(q),list(sh))
def paint(o,q):  # dark specks go, soft strands stay
    for _ in range(3):q=np.median(np.stack([np.roll(np.roll(q,i,0),j,1) for i in(-2,0,2) for j in(-2,0,2)]),0)
    return np.clip(1+(q-1)*.55,.72,1.18)
