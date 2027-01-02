# mulus.py : closes tears in a garment. The trunk is looked at from all round; where the cloth is missing, turned or cracked, a clean patch lies over it, painted from the cloth beside it
import bpy,bmesh,numpy as np
from mathutils import Vector,bvhtree
TAMBAL=()
NT,NP=256,1024   # columns of the patch, and of its picture
def near(A,bad,it=400):  # bad cells take the mean of good neighbours, then settle
    A=A.copy();ok=~bad
    for _ in range(it):
        if ok.all():break
        s=np.zeros_like(A);c=np.zeros(ok.shape)
        for ax,d in((0,1),(0,-1),(1,1),(1,-1)):
            g=np.roll(ok,d,ax);r=np.roll(A,d,ax)
            if ax==1:g=g.copy();g[:,0 if d==1 else -1]=False
            s+=r*(g if A.ndim==2 else g[...,None]);c+=g
        now=~ok&(c>0);A[now]=(s[now].T/c[now]).T;ok=ok|now
    for _ in range(60):
        P=np.concatenate([A[:,:1],A,A[:,-1:]],1);m=(np.roll(A,1,0)+np.roll(A,-1,0)+P[:,:-2]+P[:,2:])/4;A[bad]=m[bad]
    return A
def grow(B,a,b):
    R=B.copy()
    for i in range(-a,a+1):
        for j in range(-b,b+1):
            q=np.roll(np.roll(B,i,0),j,1);q=q.copy()
            if j>0:q[:,:j]=0
            if j<0:q[:,j:]=0
            R|=q
    return R
def ext(A,a,b,f):
    R=A.copy()
    for i in range(-a,a+1):
        q=np.roll(A,i,0);P=np.pad(q,((0,0),(b,b)),'edge')
        for j in range(2*b+1):R=f(R,P[:,j:j+A.shape[1]])
    return R
def part_of_edge(G):  # holes that run out over the hem or the neckline
    S=np.zeros_like(G);S[:,0]=G[:,0];S[:,-1]=G[:,-1]
    while True:
        N=(grow(S,1,0)|grow(S,0,1))&G
        if (N==S).all():return S
        S=N
def mend(o,kind,name,PX,z0,z1,reach=3,deep=.0024):
    me=o.data;v=np.array([x.co[:] for x in me.vertices]);f=[tuple(p.vertices) for p in me.polygons];T=bvhtree.BVHTree.FromPolygons(v.tolist(),f);uv=np.array([u.uv[:] for u in me.uv_layers.active.data]);ls=[p.loop_start for p in me.polygons]
    NZ=max(8,int((z1-z0)/.003)+1);zs=np.linspace(z0,z1,NZ);NQ=204;FT,FZ=2,3;H0,W0=PX.shape[:2]
    tr=(abs(v[:,0])<(.16 if kind=='atas' else .3))&(v[:,2]>z0-.01)&(v[:,2]<z1+.01);cy=np.array([(lambda q:(q.min()+q.max())/2 if len(q) else np.nan)(v[tr&(abs(v[:,2]-z)<.012)&(abs(v[:,0])<.10),1]) for z in zs]);ok=np.isfinite(cy);cy=np.interp(zs,zs[ok],cy[ok]);cy=np.convolve(np.pad(cy,6,'edge'),np.ones(13)/13,'valid')
    lim=.155 if kind=='atas' else .32
    def shoot(nt,zz,paint):
        R=np.full((nt,len(zz)),np.nan);K=np.zeros((nt,len(zz),3)) if paint else None;B=np.zeros((nt,len(zz)),bool);cc=np.interp(zz,zs,cy)
        for a in range(nt):
            t=2*np.pi*a/nt;s,c=np.sin(t),np.cos(t);far=min(.34,lim/max(abs(s),1e-3)) if kind=='atas' else .34;way=Vector((-s,-c,0))
            for k,z in enumerate(zz):
                h,n,i,d=T.ray_cast(Vector((s*far,cc[k]+c*far,z)),way,far-.03)
                if h is None:continue
                R[a,k]=far-d;B[a,k]=n.x*s+n.y*c<-.02
                if not paint:continue
                q=f[i];P=[v[x] for x in q[:3]];e1,e2,w=P[1]-P[0],P[2]-P[0],np.array(h)-P[0];d11,d12,d22,w1,w2=e1@e1,e1@e2,e2@e2,w@e1,w@e2;dn=max(d11*d22-d12*d12,1e-16);b1=(d22*w1-d12*w2)/dn;b2=(d11*w2-d12*w1)/dn;u=uv[ls[i]]*(1-b1-b2)+uv[ls[i]+1]*b1+uv[ls[i]+2]*b2;K[a,k]=PX[int(u[1]*H0)%H0,int(u[0]*W0)%W0]
        return R,K,B
    # three fine rows and two fine columns look into every cell, so that no slit slips through
    zf=np.clip(np.linspace(z0-(z1-z0)/(NZ-1)/3,z1+(z1-z0)/(NZ-1)/3,NZ*FZ),z0,z1);Rf,_,Bf=shoot(NT*FT,zf,False);Rc=Rf.reshape(NT,FT,NZ,FZ);miss=(~np.isfinite(Rc));gone=miss.all((1,3));some=miss.any((1,3))&~gone;back=Bf.reshape(NT,FT,NZ,FZ).any((1,3))
    with np.errstate(all='ignore'):
        import warnings;warnings.simplefilter('ignore');R0=np.nanmax(Rc,(1,3));Rl=np.nanmin(Rc,(1,3))
    edge=part_of_edge(gone);wide=grow(~grow(~edge,2,2),2,2)&edge;away=wide|(grow(wide,1,1)&gone)   # a narrow slit up from the hem is a tear as well
    R0=near(np.where(gone,0,R0),gone);Rl=np.where(gone,R0,Rl);hi=ext(R0,reach,reach,np.maximum);cl=ext(hi,reach,reach,np.minimum);crack=(cl-Rl>deep)&~gone;bad=(crack|back|gone|(some&~grow(away,1,1)))&~away;bad&=~(grow(away,1,1)&~gone&~crack)
    if not bad.any():print('BG mulus',name,'bersih');return PX,0
    fill=near(R0,bad);R1=np.where(bad,np.where(gone,fill,np.maximum(np.minimum(fill,cl+.001),R0)),R0);P_=np.concatenate([R1[:,:1],R1,R1[:,-1:]],1);soft=(np.roll(R1,1,0)+np.roll(R1,-1,0)+P_[:,:-2]+P_[:,2:]+2*R1)/6;R1=np.where(bad,np.maximum(soft,np.where(gone,0,R0))+.0004,R0-.0012);use=grow(bad,1,1)&~away
    NPZ=np.linspace(z0,z1,NQ);Rq,Kq,Bq=shoot(NP,NPZ,True);ia=(np.arange(NP)*NT/NP).round().astype(int)%NT;ik=np.clip((np.arange(NQ)*(NZ-1)/(NQ-1)).round().astype(int),0,NZ-1);at=lambda M:M[ia][:,ik]
    low=~np.isfinite(Rq)|Bq|(at(cl)-np.nan_to_num(Rq)>deep*.8);low=grow(low,2,1);Kq=near(Kq,low,400)
    main=int(H0*.8);rows=(np.arange(main)+.5)*H0/main-.5;r0=np.clip(rows.astype(int),0,H0-1);r1=np.minimum(r0+1,H0-1);t=(rows-r0)[:,None,None];new=np.concatenate([PX[r0]*(1-t)+PX[r1]*t,np.zeros((H0-main,W0,3),PX.dtype)]);new[main:main+NQ]=Kq.transpose(1,0,2);new[main+NQ:]=Kq[:,-1][None]
    th=2*np.pi*np.arange(NT)/NT;P=np.stack([np.sin(th)[:,None]*R1,cy[None]+np.cos(th)[:,None]*R1,np.tile(zs,(NT,1))],2);b=bmesh.new();b.from_mesh(me);ul=b.loops.layers.uv.active
    for g in b.faces:
        for l in g.loops:l[ul].uv.y*=(main-1)/H0
    vs={};n=0
    def V(a,k):
        a%=NT
        if (a,k) not in vs:vs[a,k]=b.verts.new(P[a,k])
        return vs[a,k]
    for a in range(NT):
        a1=(a+1)%NT
        for k in range(NZ-1):
            if not(use[a,k] and use[a1,k] and use[a,k+1] and use[a1,k+1]) or not(bad[a,k] or bad[a1,k] or bad[a,k+1] or bad[a1,k+1]):continue
            c=[(a,k),(a+1,k),(a+1,k+1),(a,k+1)]
            for tri in((0,1,2),(0,2,3)):
                q=b.faces.new([V(*c[i]) for i in tri]);q.normal_update();q.smooth=True
                for l,i in zip(list(q.loops),tri):l[ul].uv=(min(c[i][0]/NT,.9995),(main+1+c[i][1]*(NQ-2)/(NZ-1))/H0)
                if q.normal.x*np.sin(th[a])+q.normal.y*np.cos(th[a])<0:q.normal_flip()
                n+=1
    b.to_mesh(me);b.free();print('BG mulus',name,'tambalan',n,'rusak %.1f%%'%(100*bad.mean()));return new,n
def calm(o,n_it=3):  # even light over scratches: normals of neighbours flow together
    me=o.data;v=np.array([x.co[:] for x in me.vertices]);_,tw=np.unique(np.round(v,5),axis=0,return_inverse=True);tw=tw.ravel();M=tw.max()+1;F=np.array([p.vertices[:3] for p in me.polygons]);A=np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]]);N=np.zeros((M,3));T=tw[F]
    for k in range(3):np.add.at(N,T[:,k],A)
    unit=lambda q:q/np.maximum(np.linalg.norm(q,axis=1,keepdims=True),1e-12);N=unit(N);e=np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]])
    for _ in range(n_it):g=np.clip((N[e[:,0]]*N[e[:,1]]).sum(1,keepdims=True),0,1);s=N.copy();np.add.at(s,e[:,0],N[e[:,1]]*g*.5);N=unit(s)
    me.normals_split_custom_set_from_vertices(N[tw].tolist())
