# Building blocks for the plants. Unity space: Y up, the side to look at is -Z. Written by tanaman.py.
import numpy as np, math
LEAF,STEM,PETAL,FRUIT,WOOD,NET,STRIPE,FUZZ,SOIL,PALM,GRASS=range(11)
V=lambda *a:np.array(a,float)
def unit(v): v=np.asarray(v,float); return v/max(1e-9,np.linalg.norm(v))
def mix(a,b,t): return np.asarray(a,float)*(1-t)+np.asarray(b,float)*t
def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def turn(v,axis,deg):
    a=unit(axis); v=np.asarray(v,float); r=math.radians(deg); c,s=math.cos(r),math.sin(r)
    return v*c+np.cross(a,v)*s+np.outer(v@a,a).reshape(v.shape)*(1-c)
def frame(d,up=(0,1,0)):
    """forward, side, up-ish of a direction"""
    d=unit(d); up=np.asarray(up,float)
    if abs(unit(up)@d)>.97: up=V(0,0,-1) if abs(d[1])>.5 else V(0,1,0)
    s=unit(np.cross(up,d)); return d,s,np.cross(d,s)

class M:
    def __init__(s,q=1,seed=1): s.p=[];s.n=[];s.c=[];s.u=[];s.k=[];s.t=[];s.ct=0;s.q=q;s.r=np.random.default_rng(seed);s.d=np.random.default_rng(seed+500);s.face=None;s.shade=1
    def seg(s,n,least=2): return max(least,int(round(n*s.q)))
    def add(s,p,n,c,u,kind,extra,t,ao=None,free=False):
        m=len(p); s.p.append(p); s.n.append(n); a=np.full((m,1),-1.) if ao is None else np.broadcast_to(np.asarray(ao,float).reshape(-1,1),(m,1)); s.c.append(np.hstack([np.broadcast_to(c,(m,3)),a])); s.u.append(u); s.k.append(np.tile([kind,extra],(m,1)).astype(float)); s.t.append(np.asarray(t,int)+s.ct); s.ct+=m
    def grid(s,P,C,UV,kind,extra=0,N=None,wrap=False,ao=None,soft=0,centre=None,out=None):
        """P: rows x columns x 3"""
        h,w,_=P.shape
        if N is None:
            a=np.gradient(P,axis=0); b=np.roll(P,-1,1)-np.roll(P,1,1) if wrap else np.gradient(P,axis=1); N=np.cross(b,a); l=np.linalg.norm(N,axis=2,keepdims=True)
            if (l<1e-10).any(): # poles take the normal of their neighbour ring
                for i in range(h):
                    if (l[i]<1e-10).all(): j=1 if i<h/2 else h-2; N[i]=N[j].sum(0)
                l=np.linalg.norm(N,axis=2,keepdims=True)
            N=N/np.maximum(l,1e-10)
        if centre is not None: N=N*np.sign(((P-centre)*N).sum(2).sum() or 1)
        if out is not None: N=N*(np.sign((N*out).sum(2,keepdims=True))+(np.sign((N*out).sum(2,keepdims=True))==0))
        t=[]
        for i in range(h-1):
            for j in range(w if wrap else w-1):
                a=i*w+j; b=i*w+(j+1)%w; c=(i+1)*w+(j+1)%w; t+=[(a,b,a+w),(b,c,a+w)]
        s.add(P.reshape(-1,3),N.reshape(-1,3),C.reshape(-1,3) if C.ndim==3 else C,UV.reshape(-1,2),kind,extra,t,ao)

WIDTH={ # half width over the length, biggest about 1
 'oval':lambda v:np.sin(np.pi*np.clip(v,0,1)**.85)**.8, 'lance':lambda v:np.sin(np.pi*np.clip(v,0,1)**.62)**.95, 'spoon':lambda v:np.clip(.22+.95*smooth(.15,.62,v),0,1)*np.sqrt(np.clip(1-((v-.62)/.38).clip(0,1)**2.4,0,1)),
 'strap':lambda v:np.clip(.62+.5*v,0,1)*np.sqrt(np.clip(1-(v.clip(.5,1)*2-1)**2.2,0,1)), 'heart':lambda v:np.where(v<.16,.62+.38*np.sin(v/.16*np.pi/2),np.cos(((np.maximum(v,.16)-.16)/.84)**1.15*np.pi/2)**.85), 'broad':lambda v:np.sin(np.pi*np.clip(v,0,1)**.95)**.5,
 'arrow':lambda v:np.where(v<.1,.75+.25*v/.1,np.clip(1-((np.maximum(v,.1)-.1)/.9)**.85,0,1)), 'blade':lambda v:np.clip(.55+.9*v,0,1)*np.clip(1-v,0,1)**.55 }
def leaf(m,at,d,L,W,shape='oval',low=(60,120,40),high=(140,190,70),bend=35,fold=.18,wave=0,teeth=0,veins=6,kind=LEAF,roll=0,up=None,rows=6,cols=2,ao=None,stalk=0,stalkc=None,curl=0,twist=0):
    """One leaf from `at` toward d; bends down by `bend` degrees over its length."""
    at=np.asarray(at,float); up=up if up is not None else m.face if m.face is not None else (0,1,0); d,side,u=frame(d,up)
    if roll: side=turn(side,d,roll); u=np.cross(d,side)
    if stalk>0:
        e=at+d*stalk; tube(m,[at,e],max(.004,W*.07),max(.0035,W*.06),stalkc or mix(low,high,.45),sides=4); at=e
    nr=m.seg(rows,3)+1; nc=max(1,int(round(cols*(1 if m.q>.7 else .5)))) ; v=np.linspace(0,1,nr); v=v*.45+.55*np.sin(v*np.pi/2); half=np.linspace(-1,1,2*nc+1)
    if teeth and m.q>.7: nr=max(nr,teeth*2+1); v=np.linspace(0,1,nr)
    w=WIDTH[shape](v)*W/2
    if teeth and m.q>.7: w=w*(1+.16*np.where(np.arange(nr)%2==1,1,-1)*(v>0)*(v<1))
    w[-1]=max(w[-1],0) if shape in('spoon','strap') else 0
    spine=np.zeros((nr,3)); dirs=[]; 
    for i in range(nr):
        a=-bend*v[i]**1.2; dd=turn(d,side,-a); dirs.append(dd)
        if i: spine[i]=spine[i-1]+dd*(L*(v[i]-v[i-1]))
    dirs=np.array(dirs); ups=np.array([np.cross(dd,side) for dd in dirs]); ups*=np.sign(ups@u)[:,None]+0.
    P=np.zeros((nr,2*nc+1,3))
    for j,h in enumerate(half):
        sd=np.array([turn(side,dirs[i],twist*v[i]) for i in range(nr)]) if twist else side
        P[:,j]=at+spine+sd*(w*h)[:,None]+ups*((abs(h)*fold*W/2*np.sin(np.pi*np.clip(v,.05,1))) + (wave*W*np.sin(v*9+h*2+at[0]*40)*abs(h)) - curl*W*h*h*v)[:,None]
    C=np.zeros((nr,2*nc+1,3))
    for j,h in enumerate(half): C[:,j]=mix(low,high,np.clip(v*.75+.25*abs(h),0,1)[:,None])
    UV=np.stack([np.broadcast_to(half,(nr,2*nc+1)),np.broadcast_to(v[:,None],(nr,2*nc+1))],2); m.grid(P,C,UV,kind,veins,out=u,ao=ao)
def palm(m,at,normal,tip,R,outline,low,high,cup=.15,lobes=5,ao=None,droop=.2,wave=.03):
    """Leaf seen round its stalk; outline(angle 0=tip) gives the radius."""
    n=unit(normal); t=unit(np.asarray(tip,float)-n*(np.asarray(tip,float)@n)); s=np.cross(n,t); k=m.seg(30,13); a=np.linspace(-np.pi,np.pi,k,endpoint=True); rings=np.array([0,.45,1.]) if m.q>.7 else np.array([0,1.]); o=outline(a)
    P=np.zeros((len(rings),k,3)); C=np.zeros_like(P); UV=np.zeros((len(rings),k,2))
    for i,r in enumerate(rings):
        x=r*o*np.sin(a); y=r*o*np.cos(a); z=cup*(r**1.5)*o-droop*(r*r)*np.maximum(0,np.cos(a))*o+wave*np.sin(a*lobes*1+1)*r; P[i]=np.asarray(at)+R*(s*x[:,None]+t*y[:,None]+n*z[:,None]); C[i]=mix(low,high,r*.9); UV[i]=np.stack([a/np.pi,np.full(k,r)],1)
    m.grid(P,C,UV,PALM,lobes,out=n,ao=ao)
LOBED=lambda n,deep,tail=.55:(lambda a:(1-deep*(.5-.5*np.cos(a*n)))*(1-(1-tail)*smooth(2.5,3.14,abs(a)))*(1+.05*np.sin(a*n*3)))
HEART=lambda a:(.72+.36*np.maximum(0,np.cos(a))**3+.25*np.exp(-((abs(a)-2.35)/.45)**2))*(1-.72*smooth(2.75,3.14,abs(a)))
def tube(m,pts,r0,r1,c,c2=None,sides=5,kind=STEM,ao=None,cap=False,smoothen=0):
    pts=np.asarray(pts,float)
    if smoothen and len(pts)>2:
        t=np.linspace(0,len(pts)-1,m.seg(smoothen,len(pts))); i=np.clip(t.astype(int),0,len(pts)-2); f=(t-i)[:,None]; g=np.vstack([2*pts[0]-pts[1],pts,2*pts[-1]-pts[-2]]); a,b,cc,dd=g[i],g[i+1],g[i+2],g[i+3]; pts=.5*(2*b+(cc-a)*f+(2*a-5*b+4*cc-dd)*f*f+(3*b-a-3*cc+dd)*f**3)
    n=len(pts); k=max(3,int(round(sides*(1 if m.q>.7 else .7)))); ang=np.arange(k)/k*2*np.pi; P=[]; NN=[]; v=np.linspace(0,1,n); side=None
    for i in range(n):
        d=unit(pts[min(i+1,n-1)]-pts[max(i-1,0)])
        if side is None: _,side,_=frame(d)
        side=unit(side-d*(side@d)); u=np.cross(d,side); r=r0+(r1-r0)*v[i]; o=np.outer(np.cos(ang),side)+np.outer(np.sin(ang),u); P.append(pts[i]+o*r); NN.append(o)
    if cap: P.append(np.tile(pts[-1],(k,1))); NN.append(np.tile(unit(pts[-1]-pts[-2]),(k,1))); P.insert(0,np.tile(pts[0],(k,1))); NN.insert(0,np.tile(unit(pts[0]-pts[1]),(k,1))); v=np.r_[0,v,1]
    P=np.array(P); C=np.array([np.tile(mix(c,c2 if c2 is not None else c,x),(k,1)) for x in v]); L=np.linalg.norm(pts[-1]-pts[0]); UV=np.stack([np.broadcast_to(ang/np.pi-1,(len(v),k)),np.broadcast_to((v*L*4)[:,None],(len(v),k))],2)
    m.grid(P,C,UV,kind,L,N=np.array(NN),wrap=True,ao=ao)
    return pts
def blob(m,at,axis,L,R,prof,col,sides=10,rings=8,kind=FRUIT,extra=0,bump=None,bow=0,ao=1.,spin=0,flat=1):
    """Round body: starts at `at`, L long along axis, R*prof(v) wide. col = colour or f(v)."""
    d,s,u=frame(axis); k=m.seg(sides,4); h=m.seg(rings,3)+1; v=(1-np.cos(np.linspace(0,np.pi,h)))/2; a=np.linspace(0,2*np.pi,k+1)+spin; P=np.zeros((h,k+1,3)); C=np.zeros_like(P); UV=np.zeros((h,k+1,2)); r=np.array([max(0,prof(x)) for x in v])*R
    for i in range(h):
        rr=np.full(k+1,r[i]); 
        if bump is not None: rr=rr*(1+bump(v[i],a))
        P[i]=np.asarray(at)+d*(L*v[i])+u*(bow*L*(4*v[i]*(1-v[i])))+np.outer(np.cos(a)*rr,s)+np.outer(np.sin(a)*rr*flat,u); C[i]=col(v[i]) if callable(col) else col; UV[i]=np.stack([a/np.pi-1,np.full(k+1,v[i])],1)
    N=None; a0=np.gradient(P,axis=0); b0=np.zeros_like(P); b0[:,1:-1]=P[:,2:]-P[:,:-2]; b0[:,0]=b0[:,-1]=P[:,1]-P[:,-2]; N=np.cross(b0,a0)
    for i in (0,h-1): N[i]=d*(-1 if i==0 else 1)*1e-3 if r[i]<1e-5 else N[i]
    N/=np.maximum(np.linalg.norm(N,axis=2,keepdims=True),1e-12); mid=np.asarray(at)+d*L*.5
    if (N[1:-1]*(P[1:-1]-mid)).sum()<0: N[1:-1]*=-1
    m.grid(P,C,UV,kind,extra,N=N,ao=ao)
BALL=lambda v:math.sqrt(max(0,1-(2*v-1)**2))
def ball(m,c,r,col,sides=8,rings=5,kind=FRUIT,extra=0,ao=1.,axis=(0,1,0),squash=1,bump=None):
    a=unit(axis); blob(m,np.asarray(c)-a*r*squash,a,2*r*squash,r,BALL,col,sides,rings,kind,extra,bump=bump,ao=ao)
def petals(m,c,n,count,L,W,inner,outer,shape='oval',open=75,bend=10,fold=.15,start=0,radius=0,rows=4,cols=1,jitter=4,ao=1.,wave=0,lift=0):
    """Ring of petals round n. open: 0 = closed along n, 90 = flat."""
    n,s,u=frame(n)
    for i in range(count):
        a=start+360*i/count+m.r.uniform(-jitter,jitter); r=turn(s,n,a); d=turn(n,np.cross(n,r),open); leaf(m,np.asarray(c)+r*radius+n*lift,d,L*m.r.uniform(.94,1.05),W,shape,inner,outer,bend=bend,fold=fold,kind=PETAL,veins=0,up=n*math.sin(math.radians(open))-r*math.cos(math.radians(open)),rows=rows,cols=cols,ao=ao,wave=wave)
def done(m):
    """Darker inside and low, rounder light over the whole plant."""
    p=np.vstack(m.p); n=np.vstack(m.n); c=np.vstack(m.c); u=np.vstack(m.u); k=np.vstack(m.k); t=np.vstack(m.t); top=max(p[:,1].max(),.05); wide=max(.05,np.percentile(np.hypot(p[:,0],p[:,2]),92))
    g=np.isin(k[:,0],(LEAF,PALM,GRASS,STEM))&(c[:,1]>=c[:,0])&(c[:,1]>c[:,2]); l=(c[g,:3]@np.array([.3,.59,.11]))[:,None]; c[g,:3]=((l+(c[g,:3]-l)*1.42)*np.array([1.03,1.0,.86])).clip(0,255)
    y=p[:,1]/top; r=np.hypot(p[:,0],p[:,2])/wide; auto=np.clip(.42+.34*np.clip(y,0,1)+.34*np.clip(r,0,1)**1.3-.1*np.clip(p[:,2]/wide,-1,1),.38,1); free=c[:,3]<0; c[free,3]=auto[free]
    soft=free&np.isin(k[:,0],(LEAF,PALM,GRASS)); mid=np.array([0,top*.35,0]); out=p-mid; out/=np.maximum(np.linalg.norm(out,axis=1,keepdims=True),1e-6); flip=(n*(out+np.array([0,.8,-.2]))).sum(1)<0; n[soft&flip]*=-1; n[soft]=n[soft]*.62+out[soft]*.3+np.array([0,.32,-.06]); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
    f=np.array([0,.66,-.75]); w=(k[:,0]==PETAL)&((n@f)<-.1); n[w]*=-1; w=k[:,0]==PETAL; n[w]=n[w]*.75+f*.32; n[w]/=np.maximum(np.linalg.norm(n[w],axis=1,keepdims=True),1e-9)
    return p,n,c,u,k,t
