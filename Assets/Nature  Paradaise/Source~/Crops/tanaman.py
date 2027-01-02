# All plants of the field, five stages each and what is picked. python tanaman.py OUT [names]
import sys,os,json,struct; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from alas import *
F=unit((0,.8,-.72)); G=137.508
WOODC,WOODL=(128,88,52),(172,128,80); STEMG,STEML=(74,122,44),(128,172,72)
def detail(f):
    """What is drawn inside a flower or fruit never moves the rest of the plant: both distances look alike."""
    def g(m,*a,**k):
        keep=m.r; m.r=m.d; f(m,*a,**k); m.r=keep
    return g
def jit(m,d,a): return unit(np.asarray(d,float)+m.r.normal(0,a,3))
def ring(m,n,r,y=0,start=0,wob=.12):
    for i in range(n): a=math.radians(start+360*i/n+m.r.uniform(-20,20)*wob*4); q=r*(1+m.r.uniform(-wob,wob)); yield V(math.sin(a)*q,y,-math.cos(a)*q),a
def dome(m,c,rx,ry,n,f,low=-.2,sink=.8,heart=(44,84,34)):
    """Leaves lying over each other like on the trees of the island, round a dark heart."""
    if heart: blob(m,V(*c)-V(0,ry*.72,0),(0,1,0),ry*1.44,rx*.74,BALL,heart,10,6,kind=STEM,ao=.5,bump=lambda v,a:.1*np.sin(a*4+v*9))
    for i in range(n):
        y=low+(1-low)*(i+.5)/n; a=math.radians(G*i+m.r.uniform(-9,9)); r=math.sqrt(max(0,1-y*y)); d=V(r*math.sin(a),y,-r*math.cos(a)); o=unit(d*V(1/rx,1/ry,1/rx)); m.face=unit(o+V(0,.25,-.3)); f(V(*c)+d*V(rx,ry,rx)*sink*m.r.uniform(.9,1.06),unit(o*(.5+.35*max(0,y))+V(0,-.62*(1-max(0,y)**2),0)+m.r.normal(0,.16,3)),i); m.face=None
def front(m,c,rx,ry,n,wide=68,lo=8,hi=68,out=1.04):
    """n places on the side of a bush that is looked at, well apart: where and which way is out."""
    found=[]
    def one(): a,e=math.radians(m.r.uniform(-wide,wide)),math.radians(m.r.uniform(lo,hi)); return V(math.sin(a)*math.cos(e),math.sin(e),-math.cos(a)*math.cos(e))
    while len(found)<n: found.append(max((one() for _ in range(18)),key=lambda d:min([np.linalg.norm(d-o) for o in found] or [1])))
    return [(V(*c)+d*V(rx,ry,rx)*out,d) for d in found]
def spots(m,n,w,lo,hi,z,away=.0):
    """n places on the side that is looked at, well apart"""
    out=[]; 
    while len(out)<n:
        best=max((V(m.r.uniform(-w,w),m.r.uniform(lo,hi),0) for _ in range(14)),key=lambda p:min([np.linalg.norm(p-o) for o in out] or [1])*(1-.3*abs(p[0])/w)); out.append(best)
    return [V(p[0],p[1],z(p[0],p[1]) if callable(z) else z) for p in out]
def bar(m,a,b,r,c=None):
    a,b=V(*a),V(*b); k=m.r.uniform(-8,8); c=c or mix(WOODC,WOODL,m.r.uniform(.2,.9)); tube(m,[a,mix(a,b,.5)+m.r.normal(0,.004,3),b],r,r*.9,V(*c)+k,V(*c)+k+6,sides=6,kind=WOOD,cap=True,ao=.95)
def trellis(m,h=1.06,w=.4,slats=4,z=.06,back=.1):
    """Wooden slats to climb on, leaning back a little."""
    at=lambda x,y:V(x,y,z+back*y/h)
    for x in (-w,w): bar(m,at(x,-.04),at(x+.01*np.sign(x),h+.06),.024)
    bar(m,at(0,-.04),at(0,h+.02),.017)
    for i in range(slats): y=h*(.2+.8*i/(slats-1))-.03; bar(m,at(-w-.06,y+m.r.uniform(-.012,.012))-V(0,0,.03),at(w+.06,y+m.r.uniform(-.012,.012))-V(0,0,.03),.0165)
    return at
def climb(m,at,h,w,n,leaf1,col=STEMG,thick=.012,vines=3,leafz=-.075):
    """Vines up the slats with leaves looking at the camera."""
    for k in range(vines):
        x0=(k-(vines-1)/2)*.07; x1=(k-(vines-1)/2)/max(1,(vines-1)/2)*w*.72 if vines>1 else 0; pts=[V(x0,0,0)]+[at(x0+(x1-x0)*min(1,t*1.7)+.045*math.sin(t*9+k*2),h*t)+V(0,0,-.05) for t in np.linspace(.12,.98,7)]; tube(m,pts,thick,thick*.5,col,STEML,sides=5,smoothen=13)
    cols=max(2,int(round(math.sqrt(n*w*2/h)))); rows=int(math.ceil(n/cols)); i=0
    for r in range(rows):
        for c in range(cols):
            if i>=n: break
            x=(c+.5+(.25 if r%2 else -.25))/cols*2*w-w; y=h*(.1+.9*(r+.5)/rows); p=at(x+m.r.uniform(-.03,.03),y+m.r.uniform(-.03,.03))+V(0,0,leafz+m.r.uniform(-.05,.03)); leaf1(p,unit((x*.55+m.r.normal(0,.22),.5+m.r.normal(0,.2),-1)),i); i+=1
    for k in range(3 if m.q>.7 else 0): # curls that hold on
        x=m.d.uniform(-w,w); y=h*m.d.uniform(.45,1); c=at(x,y)+V(0,0,-.1); tube(m,[c+V(math.cos(t*1.9)*.03*(1-t/9),t*.016,math.sin(t*1.9)*.03*(1-t/9)) for t in range(7)],.0035,.002,STEML,sides=3,smoothen=12)
def stemup(m,a,b,r0=.014,r1=.008,c=STEMG,c2=STEML,bow=.03):
    a,b=np.asarray(a,float),np.asarray(b,float); tube(m,[a,mix(a,b,.5)+V(m.r.uniform(-bow,bow),0,m.r.uniform(-bow,bow)),b],r0,r1,c,c2,sides=5,smoothen=6)

# --- fruit, used on the plant and in the hand ---------------------------------------------------------------------------
@detail
def sepal(m,c,axis,n,L,W,low=(70,122,44),high=(126,170,72),open=70,bend=30):
    a,s,_=frame(axis)
    for i in range(n): r=turn(s,a,360*i/n+m.r.uniform(-8,8)); leaf(m,c,turn(a,np.cross(a,r),open),L,W,'lance',low,high,bend=bend,rows=3,cols=1,veins=0,up=a,ao=.95)
@detail
def bramble(m,c,r,col,light,axis=(0,-1,0),pale=None):
    """Raspberry, blackberry: many little globes."""
    a,s,u=frame(axis); c=np.asarray(c,float); L=r*2.3
    if m.q<.7: blob(m,c-a*L*.45,a,L,r,lambda v:math.sin(math.pi*min(1,v*.93+.07))**.55,lambda v:mix(col,light,.4),8,5,bump=lambda v,t:.1*np.cos(t*5+v*20)); sepal(m,c-a*L*.43,-a,4,r*.9,r*.5); return
    blob(m,c-a*L*.42,a,L*.9,r*.82,BALL,mix(col,(20,5,15),.35),8,5,ao=.6); rows=5
    for i in range(rows):
        v=.1+.86*i/(rows-1); rad=r*.86*math.sin(math.pi*min(1,v*.86+.12))**.6; n=max(1,int(round(rad*2*math.pi/(r*.62)))) if i<rows-1 else 1
        for j in range(n): t=2*math.pi*(j+.5*(i%2))/n; rr=rad if i<rows-1 else 0; ball(m,c+a*L*(v-.47)+(s*math.cos(t)+u*math.sin(t))*rr,r*.38,mix(col,light,m.r.uniform(.15,.75)),5,3,ao=1.)
    sepal(m,c-a*L*.43,-a,5,r*1.05,r*.5)
@detail
def blueb(m,c,r,face=F,ripe=1):
    c=np.asarray(c,float); face=unit(face); col=mix((168,196,120),(70,92,178),ripe); lite=mix((204,220,160),(134,158,224),ripe); blob(m,c-face*r*.92,face,r*1.86,r,lambda v:BALL(v)*(1 if v<.9 else 1),lambda v:mix(col,lite,.25+.5*v),10,6,extra=0)
    if m.q>.7: 
        sepal(m,c+face*r*.8,face,5,r*.55,r*.42,mix((120,150,80),(44,52,110),ripe),mix((160,190,110),(92,108,178),ripe),open=48,bend=-20); ball(m,c+face*r*.84,r*.27,mix((120,150,80),(36,40,88),ripe),6,3,squash=.25,axis=face)
@detail
def chili(m,c,L,axis=(0,-1,0),col=(214,38,24),light=(246,96,48),r=None):
    r=r or L*.13; blob(m,c,axis,L,r,lambda v:min(1,(v/.06+.3))*(1-v**2.2)**.8 if v<1 else 0,lambda v:mix(light,col,smooth(0,.35,v)),8,8,bow=.13); a=unit(axis); blob(m,np.asarray(c)-a*L*.03,a,L*.08,r*1.02,lambda v:math.sqrt(max(0,1-v*v))if v<.99 else 0,(92,146,54),7,3,kind=STEM); tube(m,[np.asarray(c)-a*L*.02,np.asarray(c)-a*L*.2+V(.01,0,0)],L*.03,L*.022,(92,142,52),sides=5,ao=1.)
@detail
def cuke(m,c,L,axis=(0,-1,0),r=None,col=(48,104,34),tip=(170,200,92),flower=True):
    r=r or L*.155; rng=m.r.uniform(0,9); blob(m,c,axis,L,r,lambda v:(1-abs(2*v-1)**3.4)**.5,lambda v:mix(mix((84,136,52),col,smooth(0,.2,v)),tip,smooth(.72,1,v)),12,9,bow=.09,bump=(lambda v,t:.035*np.cos(t*6)+.05*np.maximum(0,np.sin(t*9+rng+v*6)*np.sin(v*38+t*3))**3) if m.q>.7 else None,kind=FRUIT,extra=1); a=unit(axis); tube(m,[np.asarray(c)-a*L*.13,np.asarray(c)+a*L*.03],L*.025,L*.045,(96,146,56),sides=5,ao=1.)
    if flower: petals(m,np.asarray(c)+a*L*.985,a,5,L*.13,L*.1,(226,150,24),(250,206,70),open=60,rows=3)
@detail
def squash(m,c,L,axis=(0,-1,0)):
    r=L*.15; blob(m,c,axis,L,r,lambda v:(.72+.28*smooth(.1,.6,v))*(1-abs(2*v-1)**5)**.5,lambda v:mix((66,112,42),(44,92,36),v),12,8,bow=.06,bump=lambda v,t:.045*np.cos(t*5),kind=FRUIT,extra=2); a=unit(axis); blob(m,np.asarray(c)-a*L*.16,a,L*.2,r*.62,lambda v:.5+.5*v,(126,164,76),6,3,kind=STEM,bump=lambda v,t:.16*np.cos(t*6))
@detail
def aubergine(m,c,L,axis=(0,-1,0)):
    r=L*.29; blob(m,c,axis,L,r,lambda v:(.48+.52*smooth(.08,.72,v))*(1-max(0,(v-.6)/.4)**2.6)**.5*min(1,v/.04+.5),lambda v:mix((98,48,128),(62,24,92),v),14,10,bow=.07,kind=FRUIT,extra=3); a=unit(axis); c=np.asarray(c,float); blob(m,c-a*L*.05,a,L*.13,r*.62,lambda v:.35+.65*math.sqrt(v),(104,150,62),8,3,kind=STEM); sepal(m,c+a*L*.02,a,5,L*.27,L*.17,(92,138,54),(134,176,78),open=34,bend=24); tube(m,[c-a*L*.2+V(.01,0,0),c-a*L*.03],L*.035,L*.05,(98,142,58),sides=6,ao=1.)
@detail
def bean(m,c,L,axis=(0,-1,0),col=(150,200,60),light=(206,234,112),plump=0,n=6):
    r=L*(.062+.055*plump); blob(m,c,axis,L,r,lambda v:min(1,v/.1+.15)*(1-max(0,(v-.78)/.22)**2)**.7,lambda v:mix(col,light,.35+.4*math.sin(v*math.pi)),8,17 if plump else 9,bow=.1,bump=lambda v,t:(.1+.1*plump)*np.sin(v*math.pi*2*n),flat=.62 if plump else .85,extra=1); a=unit(axis); c=np.asarray(c,float); tube(m,[c-a*L*.12,c+a*L*.02],L*.016,L*.028,(104,150,58),sides=4,ao=1.); 
    if plump: sepal(m,c,a,4,L*.17,L*.09)
@detail
def kiwi(m,c,r,axis=(0,-1,0)): blob(m,c,axis,r*2.35,r,BALL,lambda v:mix((150,108,62),(120,82,46),v),11,7,kind=FUZZ); a=unit(axis); c=np.asarray(c,float); tube(m,[c-a*r*.5,c+a*r*.1],r*.1,r*.16,(112,120,58),sides=4,ao=1.); ball(m,c+a*r*2.3,r*.14,(74,50,30),6,3,kind=STEM)
@detail
def melon(m,c,r,kind=NET,stalk=True,top=(0,1,0)):
    a=unit(top); c=np.asarray(c,float); blob(m,c-a*r*.98,a,r*1.96,r,BALL,(214,200,128) if kind==NET else (72,142,62),18,11,kind=kind,bump=lambda v,t:.012*np.cos(t*10)*math.sin(v*math.pi)); e=c+a*r*.94
    if stalk: tube(m,[e,e+a*r*.18,e+a*r*.3+V(r*.16,0,0)],r*.1,r*.075,(124,156,72),sides=6,ao=1.,cap=True)

# --- flowers --------------------------------------------------------------------------------------------------------------
@detail
def bud(m,c,d,L,col,green=(104,150,62)): d=unit(d); c=np.asarray(c,float); d=unit(d+V(0,.9,0)); blob(m,c,d,L*1.25,L*.42,lambda v:math.sin(math.pi*v**.75)**.8,lambda v:mix(mix(col,(120,160,80),.4),col,smooth(.2,.6,v)),7,5,kind=PETAL,ao=1.); sepal(m,c,d,5,L*.7,L*.34,open=34,bend=-30)
@detail
def pom(m,c,n,R,inner,outer,tight,rows=5,count=9,W=.5,shape='oval',cupped=.3,curlback=12):
    """Full flower: rings of petals, the outer ones flat."""
    c=np.asarray(c,float); n=unit(n); back=[i/(rows-1) for i in range(rows)]; ball(m,c+n*R*.14,R*.3,mix(inner,tight,.5),7,4,kind=PETAL,squash=.8,axis=n)
    for i,t in enumerate(back): k=int(round(count*(.55+.75*t))); k=k if m.q>.7 else max(5,int(k*.6)); L=R*(.42+.58*t); petals(m,c,n,k,L,L*W*(1 if m.q>.7 else 1.5),mix(tight,inner,t),mix(inner,outer,t),shape,open=14+70*t**.9,bend=curlback*(1-t*.3)-18*(1-t),fold=cupped,start=G*i,radius=R*.05,rows=3,lift=R*.2*(1-t))
    sepal(m,c-n*R*.03,n,6,R*.5,R*.24,open=100,bend=0); ball(m,c-n*R*.06,R*.2,(98,146,58),6,4,kind=STEM,axis=n)
@detail
def daisy(m,c,n,R,count=15,heart=(240,178,36),inner=(236,236,226),outer=(255,255,250),hs=.3,double=0,W=.34,seedy=None):
    c=np.asarray(c,float); n=unit(n); count=count if m.q>.7 else int(count*.6); W=W if m.q>.7 else W*1.5
    for d in range(1+double): petals(m,c,n,count,R*(1-.1*d),R*W,inner,outer,'spoon',open=82-10*d,bend=6,start=180/count*d,radius=R*hs*.55,rows=3,lift=R*.03*d)
    blob(m,c-n*R*.05,n,R*hs*.72,R*hs,lambda v:math.sqrt(max(0,1-v**2.4)),lambda v:mix(heart,seedy or mix(heart,(190,110,20),.55),smooth(.25,.95,v)),12,6,kind=SOIL if seedy else PETAL,extra=3,bump=lambda v,t:.05*np.cos(t*9+v*30)); sepal(m,c-n*R*.04,n,7,R*.45,R*.22,open=96,bend=0); ball(m,c-n*R*.08,R*.16,(98,146,58),6,4,kind=STEM,axis=n)
@detail
def rose(m,c,n,R,deep=(150,16,30),mid=(206,34,46),edge=(238,96,92)):
    c=np.asarray(c,float); n=unit(n); blob(m,c,n,R*.62,R*.24,lambda v:.75+.25*v if v<.97 else 0,deep,8,4,kind=PETAL,ao=.75)
    for i,(k,o,L,W) in enumerate([(3,6,.66,.56),(4,16,.72,.66),(5,30,.8,.8),(5,50,.92,.96),(6,72,1.0,.98)]):
        if m.q<.7 and i in(1,3): continue
        petals(m,c,n,k,R*L,R*W*(1.0 if m.q>.7 else 1.25),mix(deep,mid,i/5),mix(mid,edge,.25+i*.15),'spoon',open=o,bend=4+10*i,fold=.62-.1*i,start=i*49,radius=R*(.06+.035*i),rows=4,cols=2,ao=.8+.05*i)
    sepal(m,c,n,5,R*.6,R*.24,open=105,bend=10)
@detail
def hib(m,c,n,R,inner=(146,8,34),outer=(236,52,54)):
    c=np.asarray(c,float); n=unit(n); petals(m,c,n,5,R,R*.98,inner,outer,'spoon',open=62,bend=26,fold=.12,rows=5,cols=2,radius=R*.03,wave=.03); a=jit(m,n,.12); e=c+a*R*.85; tube(m,[c,mix(c,e,.5)+V(0,-.004,0),e],R*.05,R*.035,(250,190,160),(250,200,90),sides=5,ao=1.)
    for i in range(9 if m.q>.7 else 3): ball(m,mix(c,e,.5+.055*i)+m.r.normal(0,R*.05,3),R*.045,(252,206,70),5,3)
    sepal(m,c-n*R*.05,n,5,R*.4,R*.2,open=80,bend=0)
@detail
def star(m,c,n,R,outer=(255,255,250),inner=(238,238,205),k=5):
    petals(m,c,n,k,R,R*.58,inner,outer,'oval',open=72,bend=10,fold=.12,rows=3); ball(m,np.asarray(c)+unit(n)*R*.06,R*.13,(248,214,90),5,3)
@detail
def trumpet(m,c,n,R):
    c=np.asarray(c,float); n,s,u=frame(n); k=m.seg(20,10)+1; a=np.linspace(0,2*np.pi,k); rows=[(-.7,.05),(-.45,.1),(-.2,.22),(-.05,.5),(.04,.85),(0,1.)]; P=np.zeros((6,k,3)); C=np.zeros_like(P); UV=np.zeros((6,k,2))
    for i,(z,r) in enumerate(rows): rr=R*r*(1+.06*np.cos(a*5)*(i>3)); P[i]=c+n*(z*R)+np.outer(np.cos(a)*rr,s)+np.outer(np.sin(a)*rr,u); C[i]=mix((214,228,170),(252,252,255),min(1,i/2.5)); UV[i]=np.stack([a/np.pi-1,np.full(k,i/5)],1)
    N=np.zeros_like(P); N[:]=n; d=P-c; d-=(d@n)[...,None]*n; l=np.linalg.norm(d,axis=2,keepdims=True); N=N*.9-d/np.maximum(l,1e-6)*.45; N/=np.linalg.norm(N,axis=2,keepdims=True); m.grid(P,C,UV,PETAL,0,N=N,ao=1.)
    for i in range(5): t=i*72; leaf(m,c+n*R*.01,turn(s,n,t),R*.93,R*.1,'lance',(240,244,216),(250,251,244),bend=0,rows=3,cols=1,kind=PETAL,veins=0,up=n,ao=1.)
    for i in range(3): ball(m,c-n*R*.1+(s*math.cos(i*2.1)+u*math.sin(i*2.1))*R*.07,R*.055,(250,226,130),5,3)
@detail
def orchid(m,c,n,R,col=(206,120,200),pale=(244,206,240)):
    c=np.asarray(c,float); n,s,u=frame(n,(0,1,0)); 
    for a in (0,125,235): leaf(m,c-n*.002,turn(u,n,a)+n*.15,R*.95,R*.55,'oval',pale,col,bend=14,rows=4,cols=1,kind=PETAL,veins=0,up=n,ao=1.)
    for a in (68,-68): leaf(m,c+n*.004,turn(u,n,a)+n*.12,R,R*1.0,'spoon',pale,mix(col,(232,150,226),.3),bend=12,rows=4,cols=2,kind=PETAL,veins=0,up=n,ao=1.)
    leaf(m,c+n*.008,-u+n*.7,R*.55,R*.42,'broad',(236,190,70),(168,30,96),bend=40,fold=-.3,rows=4,cols=1,kind=PETAL,veins=0,up=n,ao=1.); ball(m,c+n*R*.14,R*.1,(252,238,240),6,4)
@detail
def tulipf(m,c,d,R,L=None,inner=(196,40,84),outer=(246,128,150),open=12):
    L=L or R*2.1; c=np.asarray(c,float); ball(m,c,R*.3,(150,180,90),6,4,kind=STEM)
    for k,(st,o) in enumerate([(0,open),(60,open+7)]): petals(m,c,d,3,L*(1 if k else .97),R*1.6,mix(inner,(240,200,110),.25),outer,'broad',open=o+22,bend=-34+open*.5,fold=.62,start=st+30,radius=R*.22,rows=6,cols=2,jitter=2)
@detail
def spike(m,c,d,L,r,col=(132,96,196),light=(184,152,232)):
    c=np.asarray(c,float); d,s,u=frame(d); n=7 if m.q>.7 else 4
    for i in range(n):
        v=i/(n-1); k=4 if m.q>.7 else 2
        for j in range(k): a=(j+.5*(i%2))/k*2*math.pi; o=s*math.cos(a)+u*math.sin(a); rr=r*(1-.55*v**1.5); blob(m,c+d*L*v*.9+o*rr*.15,unit(o+d*.75),rr*1.25,rr*.5*(1 if m.q>.7 else 1.5),lambda q:math.sin(math.pi*min(1,q*.9+.08))**.7,mix(col,light,m.r.uniform(.1,.9)),4,3,kind=PETAL,ao=.95)
@detail
def ear(m,c,d,L,r,col,light,awns=True):
    """Ear of wheat."""
    c=np.asarray(c,float); d,s,u=frame(d); n=8 if m.q>.7 else 5
    for i in range(n):
        v=i/(n-1)
        for j in range(3): a=(j/3+i*.17)*2*math.pi; o=s*math.cos(a)+u*math.sin(a); p=c+d*L*v*.9+o*r*.35; x=unit(o*.55+d); blob(m,p,x,r*2.0,r*.56,lambda q:math.sin(math.pi*min(1,q*.93+.05))**.8,mix(col,light,m.r.uniform(.1,.9)),4,3,kind=FRUIT,extra=4,ao=.95); 
    if awns and m.q>.7:
        for i in range(7): a=i/7*2*math.pi; o=s*math.cos(a)+u*math.sin(a); p=c+d*L*(.35+.09*i); tube(m,[p,p+(d+o*.3)*L*.55],.0026,.0012,light,sides=3,ao=1.)
@detail
def panicle(m,pts,col,light,grain=.022):
    pts=np.asarray(pts,float); t=tube(m,pts,.004,.0025,mix(col,(120,150,60),.5),col,sides=3,smoothen=8,ao=1.); k=30 if m.q>.7 else 13
    for i in range(k): v=.22+.78*i/k; x=v*(len(t)-1); a=int(min(len(t)-2,x)); p=mix(t[a],t[a+1],x-a); d=unit(t[a+1]-t[a]); o=unit(m.r.normal(0,1,3)); blob(m,p+o*.007,unit(d*.9+o*.55+V(0,-.35,0)),grain*2.1*(1 if m.q>.7 else 1.4),grain*.55*(1 if m.q>.7 else 1.5),lambda q:math.sin(math.pi*min(1,q*.93+.05))**.7,mix(col,light,m.r.uniform(0,1)),4,3,kind=FRUIT,extra=4,ao=1.)

# --- plants: f(m, s) with s = 2 young, 3 flowering, 4 ready ---------------------------------------------------------------
def berrybush(m,s,col,light,low,high,stake=True,white=(252,246,242)):
    g=(0,0,.56,.92,1)[s]; H=.74*g; R=.37*g
    if s>2:
        for x in (-.33,.33): bar(m,(x,-.03,.12),(x,.8,.15),.019)
        for y in (.36,.68): bar(m,(-.39,y,.11),(.39,y+.01,.11),.0135)
    for p,a in ring(m,6,R*.5): stemup(m,(p[0]*.15,0,p[2]*.15),p*1.25+V(0,H*.85,0),.013*g+.003,.006,(112,84,62),(120,140,70))
    def l(p,d,i):
        d=unit(d+V(0,.15,0)); _,sd,_=frame(d); L=.155*(.55+.5*g)*m.r.uniform(.85,1.1); a,b=V(*low)+m.r.uniform(-8,8),V(*high)+m.r.uniform(-10,10)
        for k,e in((0,1),(-62,.8),(62,.8)): leaf(m,p,turn(d,np.cross(d,sd),k),L*e,L*.66*e,'oval',a,b,bend=42,teeth=5,veins=6,fold=.25,stalk=L*.12,rows=5)
    dome(m,(0,H*.5,0),R*1.08,H*.55,int(12+14*g),l)
    at=(0,H*.5,0); rx,ry=R*1.08,H*.55
    if s==3:
        for p,o in front(m,at,rx,ry,9,out=1.12): petals(m,p,jit(m,unit(F+o*.4),.1),5,.046,.042,(246,238,226),white,open=72,rows=3); ball(m,p+F*.008,.015,(214,206,110),6,4)
        for p,o in front(m,at,rx,ry,4,lo=0,hi=30,out=1.12): bramble(m,p,.026,(138,168,84),(190,212,130))
    if s==4:
        for i,(p,o) in enumerate(front(m,at,rx,ry,13,out=1.14)): bramble(m,p,.048 if i<10 else .036,col if i<11 else mix(col,(214,60,60),.55),light if i<11 else (236,120,110),axis=(0,-1,-.15))
def blueberry(m,s):
    g=(0,0,.56,.92,1)[s]; H=.72*g; R=.36*g
    for p,a in ring(m,6,R*.5): stemup(m,p*.2,p*1.1+V(0,H*.8,0),.013,.006,(116,86,62),(128,146,76))
    dome(m,(0,H*.5,0),R*1.08,H*.54,int(30+44*g),lambda p,d,i:leaf(m,p,unit(d+V(0,.28,0)),.15*(.6+.45*g),.078*(.6+.45*g),'oval',V(62,116,58)+m.r.uniform(-8,8),V(140,184,92)+m.r.uniform(-10,10),bend=34,veins=6,fold=.2,rows=4))
    at=(0,H*.5,0); rx,ry=R*1.08,H*.54
    if s==3:
        for p,o in front(m,at,rx,ry,9,out=1.12):
            for k in range(3): blob(m,p+m.r.normal(0,.016,3),jit(m,(0,-1,-.3),.2),.04,.016,lambda v:(.75+.25*math.sin(v*5)) if 0<v<.96 else .4,lambda v:mix((244,226,226),(255,252,246),v),7,5,kind=PETAL)
    if s==4:
        for p,o in front(m,at,rx,ry,10,out=1.13):
            for k in range(4): a=k*2.2+m.r.uniform(0,1); blueb(m,p+V(math.cos(a)*.036,math.sin(a)*.033,m.r.uniform(-.018,.012)),.036*m.r.uniform(.85,1.12),jit(m,F,.35),1 if m.r.random()>.1 else .35)
def rosette(m,n,L,W,low,high,rise,shape='broad',veins=7,wave=.03,bend=45,turns=2,fold=.12,r0=.03,y=.02,rows=6,teeth=0,stalk=0,stalkc=None,curl=0):
    for i in range(n): t=(i+.5)/n; a=math.radians(G*i+m.r.uniform(-8,8)); el=rise[0]+(rise[1]-rise[0])*t; d=V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)); k=1-.3*t; leaf(m,V(d[0]*r0,y,d[2]*r0),d,L*k*m.r.uniform(.92,1.06),W*k,shape,V(*low)+m.r.uniform(-7,7),V(*high)+m.r.uniform(-9,9),bend=bend,fold=fold,wave=wave,veins=veins,rows=rows,teeth=teeth,stalk=stalk,stalkc=stalkc,curl=curl)
@detail
def florets(m,c,R,col,light,squash=.72,n=34,lump=.3):
    c=np.asarray(c,float); n=n if m.q>.7 else n//2; ball(m,c-V(0,R*.1,0),R*.86,mix(col,(20,40,20),.25),12,6,kind=STEM,squash=squash,ao=.65)
    for i in range(n): y=-.25+1.25*(i+.5)/n; a=math.radians(G*i); r=math.sqrt(max(0,1-y*y)); d=V(r*math.sin(a),y*squash,-r*math.cos(a)); e=R*lump*m.r.uniform(.85,1.15)*(1 if m.q>.7 else 1.35); ball(m,c+d*R*.84,e,mix(col,light,.15+.65*max(0,y)+m.r.uniform(-.1,.1)),8 if m.q>.7 else 6,5,kind=SOIL,extra=1,ao=.72+.28*max(0,y*.6+.4),axis=d,bump=lambda v,t:.09*np.cos(t*5+i)*np.sin(v*15))
def brassica(m,s,head):
    low,high=((66,112,78),(138,178,126)); g=(0,0,.62,.86,1)[s]
    rosette(m,(0,0,8,11,13)[s],.36*g,.25*g,low,high,(.3,1.05) if s>2 else (.45,1.2),veins=27,wave=.045,bend=40,r0=.04,y=.05,stalk=.05*g,stalkc=(196,212,160),rows=7)
    if s==2: return
    if head=='b': h=.3*g; tube(m,[(0,0,0),(0,h*.9,0)],.055*g,.07*g,(150,184,100),(168,196,112),sides=8); florets(m,(0,h+.07,-.015),.1 if s==3 else .2,(58,108,50),(120,164,82),n=22 if s==3 else 46)
    else: florets(m,(0,.15 if s==3 else .21,-.015),.1 if s==3 else .205,(222,208,168),(255,250,230),n=20 if s==3 else 44,squash=.7); rosette(m,7,.3*g,.2*g,(104,150,92),(176,206,142),(.95,1.15),veins=7,bend=-22,r0=.11*g if s==4 else .06,y=.05,wave=.04)
@detail
def cabbagehead(m,c,R,low=(124,166,80),high=(188,214,126)):
    c=np.asarray(c,float); ball(m,c,R*.93,mix(low,high,.6),14,9,kind=STEM,ao=.85)
    for i in range(9 if m.q>.7 else 6):
        a=math.radians(G*i); n=12; el=.15+.9*(i/9); d=V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)); side=unit(np.cross((0,1,0),d)); h=m.seg(6,4)+1; k=7 if m.q>.7 else 5; P=np.zeros((h,k,3)); C=np.zeros_like(P); UV=np.zeros((h,k,2))
        for r in range(h):
            v=r/(h-1); lat=-1.1+2.1*v; w=1.0*WIDTH['broad'](np.array([min(.985,.12+v*.86)]))[0]
            for q in range(k): x=-1+2*q/(k-1); dd=turn(turn(V(math.sin(a),0,-math.cos(a)),side,-math.degrees(lat+el*.5)),turn(V(math.sin(a),0,-math.cos(a)),side,-math.degrees(lat+el*.5)+90),x*w*52); P[r,q]=c+dd*R*(1.0+.012*i+.05*abs(x)**4+.05*v**6); C[r,q]=mix(low,high,.25+.6*v*(1-.25*abs(x))); UV[r,q]=(x,v)
        m.grid(P,C,UV,LEAF,26,centre=c,ao=.95)
def cabbage(m,s):
    g=(0,0,.62,.84,1)[s]; rosette(m,(0,0,9,11,12)[s],.38*g,.33*g,(78,130,66),(150,192,104),(.2,.95) if s>2 else (.5,1.25),veins=27,wave=.05,bend=30 if s>2 else 20,r0=.05,y=.03,rows=7,stalkc=(210,224,170))
    if s>2: cabbagehead(m,(0,.13 if s==3 else .215,-.01),.115 if s==3 else .215)
def pepper(m,s):
    g=(0,0,.55,.9,1)[s]; H=.72*g; R=.31*g; stemup(m,(0,0,0),(0,H*.55,0),.018,.012)
    for p,a in ring(m,5,R*.7): stemup(m,(0,H*.25,0),p+V(0,H*.8,0),.011,.006)
    dome(m,(0,H*.56,0),R*1.12,H*.5,int(40+62*g),lambda p,d,i:leaf(m,p,unit(d+V(0,.12,0)),.17*(.6+.42*g),.085*(.6+.42*g),'lance',V(58,118,42)+m.r.uniform(-8,8),V(142,190,76)+m.r.uniform(-8,8),bend=52,veins=6,fold=.25,rows=4,stalk=.02))
    at=(0,H*.56,0); rx,ry=R*1.12,H*.5
    if s==3: [star(m,p,jit(m,F,.2),.036) for p,o in front(m,at,rx,ry,10,out=1.14)]
    if s==4: [chili(m,p+V(0,.05,-.01),.18*m.r.uniform(.85,1.1),axis=(m.r.uniform(-.25,.25),-1,-.22),col=(214,38,24) if i<9 else (236,140,40),r=.02) for i,(p,o) in enumerate(front(m,at,rx,ry,12,out=1.12,lo=14,hi=62))]
def eggplant(m,s):
    g=(0,0,.55,.9,1)[s]; H=.78*g; R=.33*g; stemup(m,(0,0,0),(0,H*.6,0),.021,.014,(92,104,70),(116,140,80))
    for p,a in ring(m,4,R*.6): stemup(m,(0,H*.25,0),p+V(0,H*.75,0),.013,.008,(92,104,70))
    dome(m,(0,H*.6,.03),R*1.1,H*.46,int(18+24*g),lambda p,d,i:leaf(m,p,unit(d+V(0,.1,0)),.27*(.55+.45*g),.18*(.55+.45*g),'heart',V(70,116,62)+m.r.uniform(-7,7),V(146,182,100)+m.r.uniform(-8,8),bend=52,veins=5,fold=.16,wave=.05,rows=6,stalk=.03,stalkc=(122,104,120)))
    if s==3:
        for p,o in front(m,(0,H*.58,.0),R*1.1,H*.46,7,out=1.16): star(m,p,jit(m,F,.15),.062,outer=(192,142,220),inner=(150,96,190)); 
    if s==4:
        for p in ((-.2,.58,-.33),(.17,.64,-.33),(-.02,.45,-.41),(.3,.5,-.26)): aubergine(m,V(*p)+m.r.normal(0,.01,3),.255,axis=(m.r.uniform(-.12,.12),-1,-.16))
def flowerbush(m,s,draw,n,R0,leaf1,H1=.72,budc=None,spread=.27,leaves=26):
    """Stems with a flower each, all looking at the camera; leaves below."""
    g=(0,0,.5,.9,1)[s]; H=H1*g; 
    heads=[V(0,H,-.02)]+[V(spread*x,H*y,z) for x,y,z in [(-.82,.86,-.1),(.84,.9,-.08),(-.42,.62,-.3),(.46,.66,-.29),(-.98,.56,-.18),(1.0,.55,-.17),(.02,.42,-.38)][:n-1]]
    if s==2: heads=heads[:3]
    for h in heads: stemup(m,(h[0]*.15,0,h[2]*.2),h-V(0,0,-.01),.011,.0075)
    dome(m,(0,H*.3,0),.28*(.5+.5*g),H*.42,int(leaves*1.35*(.45+.55*g)),leaf1)
    for h in heads:
        for k in (.5,.72): a=m.r.uniform(0,6.28); leaf1(mix(V(0,0,0),h,k),unit((math.sin(a),.35,-math.cos(a))),0)
    if s==3:
        for h in heads: bud(m,h-V(0,.01,0),unit(F+V(h[0]*.6,.5,0)),R0*.85,budc)
    if s==4:
        for i,h in enumerate(heads): draw(m,h,unit(F+V(h[0]*.45,.0,0)+m.r.normal(0,.05,3)),R0*(1 if i<3 else .88))
cutleaf=lambda m,low,high,L,W,teeth=4,shape='oval':(lambda p,d,i:leaf(m,p,unit(d+V(0,.15,0)),L*m.r.uniform(.85,1.1),W,shape,V(*low)+m.r.uniform(-7,7),V(*high)+m.r.uniform(-9,9),bend=45,teeth=teeth,veins=5,fold=.2,rows=5))
def chrys(m,c,n,R): pom(m,c,n,R,(246,214,96),(255,244,190),(226,164,40),rows=6,count=13,W=.36,shape='spoon',curlback=-10)
def dahlia(m,c,n,R): pom(m,c,n,R,(226,72,112),(250,164,178),(178,30,80),rows=6,count=11,W=.42,shape='oval',cupped=.5,curlback=4)
def marigold(m,c,n,R): pom(m,c,n,R,(242,132,24),(254,186,52),(206,84,14),rows=5,count=12,W=.55,shape='broad',cupped=.1,curlback=26)
def daisyplant(m,s):
    g=(0,0,.62,.95,1)[s]; rosette(m,int(10+6*g),.3*(g+.12),.085*g,(66,116,48),(142,182,86),(.25,1.0),shape='spoon',teeth=5,veins=5,bend=50,wave=.02)
    if s<3: return
    for i,(x,y,z) in enumerate([(0,.62,.02),(-.2,.54,-.05),(.21,.56,-.03),(-.1,.4,-.2),(.13,.41,-.2),(-.31,.38,-.12),(.32,.37,-.12),(.01,.29,-.3)]): h=V(x,y,z)*V(1,.92 if s==3 else 1,1); stemup(m,(x*.15,.02,z*.1),h,.008,.006); (bud(m,h-V(0,.01,0),F,.075,(250,250,240)) if s==3 else daisy(m,h,unit(F+V(x*.5,0,0)),.1 if i<5 else .085))
def hibiscus(m,s): shrub(m,s,(54,106,48),(128,176,78),.17,.12,'heart',4,lambda p,n,i:hib(m,p,n,.135),6,lambda p,n:bud(m,p,n,.085,(218,40,50)),H1=.84)
def jasmine(m,s):
    def cl(p,n,i):
        for k in range(3): a=k*2.1+i; star(m,p+V(math.cos(a)*.042,math.sin(a)*.036,-.01*k),jit(m,n,.22),.05)
    shrub(m,s,(48,102,54),(118,168,84),.145,.082,'oval',0,cl,11,lambda p,n:[bud(m,p+V(k*.02-.02,k%2*.018,0),jit(m,n,.25),.048,(252,246,236)) for k in range(3)],H1=.78)
def roseplant(m,s): shrub(m,s,(50,98,46),(122,164,76),.12,.082,'oval',5,lambda p,n,i:rose(m,p,n,.108),7,lambda p,n:bud(m,p,n,.085,(212,38,52)),H1=.84,stemc=(104,112,62))
def shrub(m,s,low,high,L,W,shape,teeth,flower,n,budf,H1=.8,stemc=(112,92,66)):
    g=(0,0,.52,.9,1)[s]; H=H1*g; R=.34*g
    for p,a in ring(m,6,R*.55): stemup(m,p*.18,p*1.1+V(0,H*.82,0),.014,.007,stemc,(112,142,70))
    dome(m,(0,H*.53,0),R*1.08,H*.52,int(34+50*g),lambda p,d,i:leaf(m,p,unit(d+V(0,.2,0)),L*(.6+.42*g)*m.r.uniform(.88,1.1),W*(.6+.42*g),shape,V(*low)+m.r.uniform(-8,8),V(*high)+m.r.uniform(-10,10),bend=38,veins=5,fold=.18,teeth=teeth,rows=4))
    if s>2:
        for i,(p,o) in enumerate(front(m,(0,H*.53,0),R*1.08,H*.52,n,out=1.16)): d=unit(F+o*.45); budf(p,d) if s==3 else flower(p,d,i)
def lavender(m,s):
    g=(0,0,.6,.9,1)[s]
    for i in range(int(40+50*g)): a=math.radians(G*i); el=.35+.95*(i/(40+50*g)); d=V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)); leaf(m,V(d[0]*.05,.01,d[2]*.05),d,.25*g*m.r.uniform(.8,1.15),.02*g+.004,'strap',(92,122,92),(162,184,142),bend=28,veins=0,rows=3,cols=1,kind=GRASS)
    if s>2:
        for i in range(17): a=math.radians(G*i); r=.31*math.sqrt((i+.5)/17); e=V(math.sin(a)*r,(.66-.5*r)*(.82 if s==3 else 1)*m.r.uniform(.94,1.05),-math.cos(a)*r-.03); d=unit(e*V(.6,1,.6)); stemup(m,(e[0]*.15,.05,e[2]*.15),e,.005,.004,(112,142,92),(140,160,120)); spike(m,e-d*.02,d,.08 if s==3 else .17,.016 if s==3 else .03,col=(128,142,138) if s==3 else (124,88,190),light=(168,150,196) if s==3 else (190,160,236))
def vineleaf(m,kind,R,low,high):
    o,l={'heart':(HEART,7),'five':(LOBED(5,.28,.45),5),'deep':(LOBED(7,.55,.4),7),'squash':(LOBED(5,.36,.5),5),'three':(LOBED(3,.5,.5),3)}[kind]
    def f(p,n,i): r=R*m.r.uniform(.82,1.12); k=m.shade; palm(m,p,n,V(m.r.normal(0,.35),-1,.1),r,o,V(*low)*V(.8,.88,.8)*k+m.r.uniform(-8,8),V(*high)*V(.82,.9,.8)*k+m.r.uniform(-9,9),cup=.16,lobes=l,droop=.14)
    return f
def climber(m,s,lf,n,fl,fr,nf,ng,h=1.02,w=.4,vines=3,fruits=None):
    """Everything that climbs: wooden slats from the young stage on."""
    at=trellis(m,h,w); m.shade=.62; climb(m,at,h*(.6 if s==2 else .93),w*(.55 if s==2 else .9),int(n*(.25 if s==2 else .5)),lf,vines=0,leafz=-.005); m.shade=1; g=(0,0,.5,.95,1)[s]; climb(m,at,h*(.68 if s==2 else g),w*(.66 if s==2 else 1),int(n*(.5 if s==2 else 1)),lf,vines=vines)
    if s>=3:
        for p in spots(m,nf if s==3 else max(2,nf//3),w*.9,h*.3,h*.97,0): fl(at(p[0],p[1])+V(0,0,-.165),unit(F+V(p[0]*.3,0,0)))
    if s==4:
        for i,p in enumerate(fruits or spots(m,ng,w*.88,h*.38,h*.93,0)): fr(at(p[0],p[1])+V(0,0,-.15),i)
def yflower(m,R=.06,c1=(232,150,24),c2=(252,208,72)): return lambda p,n:(petals(m,p,n,5,R,R*.82,c1,c2,'oval',open=66,bend=18,rows=4),ball(m,p+n*R*.12,R*.17,(232,160,40),5,3))
def onion(m,s):
    g=(0,0,.55,.85,1)[s]; H=.72*g; r=(0,0,.028,.1,.165)[s]
    if s>2: bulb(m,(0,r*.55,0),r)
    for i in range(int(4+4*g)): a=math.radians(G*i); k=m.r.uniform(.16,.34)*g; e=V(math.sin(a)*k,H*m.r.uniform(.8,1.05),-math.cos(a)*k); y=r*1.35 if s>2 else 0; tube(m,[V(0,y,0),V(e[0]*.3,y+(e[1]-y)*.5,e[2]*.3),e,e+V(e[0]*.45,-.05*(i%2)+.05,e[2]*.45)],.026*(.5+.5*g),.004,(104,158,78),(104,158,72),sides=6,smoothen=8,kind=GRASS)
def bulb(m,c,r,top=True):
    c=np.asarray(c,float); blob(m,c-V(0,r*.86,0),(0,1,0),r*2.25,r,lambda v:math.sin(math.pi*min(1,v*1.18))**.62 if v<.72 else max(.16,math.sin(math.pi*min(1,v*1.18))**.62),lambda v:mix(mix((196,128,60),(222,150,72),smooth(.1,.5,v)),(206,178,112),smooth(.72,1,v)),16,12,kind=FRUIT,extra=5,bump=lambda v,t:.012*np.cos(t*12))
def orchidp(m,s):
    g=(0,0,.62,.9,1)[s]; 
    for i in range(int(5+3*g)): a=math.radians(90+180*(i%2)+m.r.uniform(-38,38)); el=.3+.1*i; leaf(m,(0,.02+.008*i,0),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)-.12),.33*g*m.r.uniform(.85,1.05),.115*g,'strap',(58,112,54),(126,176,86),bend=55,fold=.3,veins=0,rows=6)
    if s<3: return
    for side,top in ((-1,.78),(1,.68),(.15,.9)):
        pts=[V(0,.04,0),V(side*.05,top*.6,.03),V(side*.16,top*.95,0),V(side*.29,top*.94,-.07),V(side*.37,top*.8,-.13)]; t=tube(m,pts,.0085,.005,(96,128,62),(140,110,110),sides=5,smoothen=14); n=5
        for k in range(n):
            x=(.42+.56*k/(n-1))*(len(t)-1); i=int(min(len(t)-2,x)); p=mix(t[i],t[i+1],x-i)+V(0,-.02 if k%2 else .012,-.025); q=(1-.1*k)
            if s==3 or k==n-1: blob(m,p,F,.045,.019,BALL,mix((206,150,200),(160,180,110),.3),7,5,kind=PETAL)
            else: orchid(m,p,jit(m,unit(F+V(side*.15,-.2,0)),.1),.082*q)
def radish(m,s):
    g=(0,0,.6,.88,1)[s]; r=(0,0,.03,.1,.155)[s]; 
    if s>2: turnip(m,(0,r*.5,0),r)
    y=r*1.25 if s>2 else .0
    for i in range(int(6+3*g)): a=math.radians(G*i); el=1.05+.3*(i%3)/2; leaf(m,(0,y,0),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)),.36*g*m.r.uniform(.85,1.1),.15*g,'spoon',(84,138,54),(158,198,92),bend=52,teeth=5,veins=5,wave=.05,rows=6,stalk=.06*g,stalkc=(196,120,120))
def turnip(m,c,r,root=False):
    c=np.asarray(c,float); blob(m,c+V(0,r*.98,0),(0,-1,0),r*2,r,BALL,lambda v:mix((214,44,74),(250,240,236),smooth(.62,.86,v)),15,10,kind=FRUIT,extra=0)
    if root: tube(m,[c-V(0,r*.9,0),c-V(r*.1,r*1.35,0),c-V(-r*.12,r*1.75,0)],r*.16,r*.02,(250,240,236),sides=6,ao=1.)
@detail
def tussock(m,n,H,W,low,high,lean=.34):
    for i in range(n if m.q>.7 else int(n*.55)): a=math.radians(G*i+m.r.uniform(-15,15)); t=(i+.5)/n; el=1.53-lean*1.5*t*m.r.uniform(.6,1.1); d=V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)); leaf(m,V(math.sin(a)*.06*t,0,-math.cos(a)*.06*t),d,H*m.r.uniform(.75,1.08),W*(1 if m.q>.7 else 1.6),'blade',V(*low)+m.r.uniform(-9,9),V(*high)+m.r.uniform(-12,12),bend=14+52*t,veins=0,rows=5,cols=1,fold=.5,kind=GRASS)
def rice(m,s):
    g=(0,0,.72,.96,1)[s]; low,high=((70,130,42),(162,206,80)) if s<4 else ((128,142,44),(232,204,84)); tussock(m,int(40+26*g),.66*g,.036,low,high)
    if s>2:
        for i in range(16): a=math.radians(G*i); r=.05+.1*math.sqrt(i/16); f=V(math.sin(a),0,-math.cos(a)); h=m.r.uniform(.66,.8); c=((132,172,66),(182,208,104)) if s==3 else ((236,174,56),(255,220,116)); panicle(m,[f*.03,f*r*.7+V(0,h*.6,0),f*r*1.2+V(0,h,0),f*(r+.14)+V(0,h*.99,-.03),f*(r+.22)+V(0,h*.82,-.04)],*c)
def wheat(m,s):
    g=(0,0,.72,.96,1)[s]; low,high=((72,130,52),(164,204,92)) if s<4 else ((196,150,52),(246,208,104)); tussock(m,int(32+22*g),.58*g,.034,low,high,lean=.3)
    if s>2:
        for i in range(15): a=math.radians(G*i); r=.27*math.sqrt((i+.5)/15); h=m.r.uniform(.68,.86); e=V(math.sin(a)*r,h,-math.cos(a)*r-.02); d=unit(e*V(.9,1,.9)+V(0,0,-.1)); stemup(m,e*V(.3,0,.3),e,.009,.007,(128,160,72) if s==3 else (200,166,80),(150,184,90) if s==3 else (222,184,96)); ear(m,e,d,.19,.032,*(((126,170,70),(184,210,116)) if s==3 else ((232,170,62),(255,222,128))))
def spinach(m,s):
    g=(0,0,.55,.8,1)[s]; rosette(m,int(8+13*g),.43*g,.21*g,(44,104,44),(116,172,74),(.35,1.35),shape='spoon',veins=6,wave=.05,bend=46,r0=.03,stalk=.07*g,stalkc=(150,186,98),rows=7,curl=.12)
def kangkung(m,s):
    g=(0,0,.55,.82,1)[s]
    for p,a in ring(m,int(7+6*g),.13*g,wob=.5):
        H=.66*g*m.r.uniform(.8,1.08); e=p*1.55+V(0,H,0); stemup(m,p*.5,e,.011,.006,(138,178,96),(150,194,96))
        for k in range(6): t=.28+.72*k/5; q=mix(p*.5,e,t); b=a+k*2.4; el=.55+.5*t; leaf(m,q,V(math.sin(b)*math.cos(el),math.sin(el),-math.cos(b)*math.cos(el)),.2*(.6+.4*g),.085*(.6+.4*g),'arrow',V(62,128,44)+m.r.uniform(-8,8),V(146,196,80)+m.r.uniform(-8,8),bend=52,veins=5,rows=4,stalk=.03,fold=.2)
def sunhead(m,c,n,R): daisy(m,c,n,R,19,heart=(122,74,34),inner=(238,148,20),outer=(255,212,54),hs=.44,double=1,W=.3,seedy=(74,42,24))
def sunflower(m,s):
    g=(0,0,.45,.92,1)[s]; H=1.22*g; top=V(0,H,-.05); stemup(m,(0,0,0),top,.024*(.6+.4*g),.016); n=int(4+8*g)
    for i in range(n): t=(i+.6)/n; a=math.radians(G*i+40); leaf(m,mix(V(0,0,0),top,.1+.78*t),V(math.sin(a)*.9,.42,-math.cos(a)*.9),.3*(1-.35*t)*(.6+.4*g),.22*(1-.35*t)*(.6+.4*g),'heart',(66,120,44),(146,190,80),bend=55,veins=5,fold=.15,rows=6,stalk=.05,teeth=5)
    small=V(-.19,H*.72,-.14); 
    if s>2: stemup(m,(0,H*.5,-.02),small,.013,.01); small2=V(.2,H*.6,-.15); stemup(m,(0,H*.4,-.02),small2,.012,.009)
    if s==3: [bud(m,p-V(0,.02,0),unit(F+V(0,.4,0)),r,(240,190,60)) for p,r in ((top,.15),(small,.1),(small2,.09))]
    if s==4: sunhead(m,top,unit(F),.235); sunhead(m,small,unit(F+V(-.3,0,0)),.145); sunhead(m,small2,unit(F+V(.3,0,0)),.13)
TUL=[((222,52,104),(255,150,178)),((214,60,40),(250,150,96)),((206,120,24),(254,214,96))]
def tulip(m,s):
    g=(0,0,.6,.95,1)[s]
    for i,(x,z,h) in enumerate([(0,.05,.66),(-.21,-.06,.56),(.21,-.05,.58),(-.07,-.24,.44),(.15,-.24,.42)]):
        b=V(x*.8,0,z*.8)
        for k in range(3): a=m.r.uniform(0,2)+k*2.1; el=1.05; leaf(m,b,V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)),  .42*g*(h/.6)**.5,.12*g,'oval',(78,134,82),(150,190,122),bend=30,fold=.45,veins=0,rows=6,cols=1,kind=GRASS)
        if s>2: e=V(x,h*(.94 if s==3 else 1),z); d=unit(V(x*.4,1,-.42)); stemup(m,b,e,.01,.0085,(110,158,84),(140,180,100)); c=TUL[0]; tulipf(m,e,d,.056 if s==3 else .088,.13 if s==3 else .175,*((mix(c[0],(150,180,90),.4),mix(c[1],(190,200,120),.25)) if s==3 else c),open=-6 if s==3 else 9)
def melonp(m,s):
    climber(m,s,vineleaf(m,'five',.15,(70,120,50),(150,188,92)),22,yflower(m),None or (lambda p,i:(melon(m,p+V(0,-.1,-.05),.125 if i<2 else .1,NET),[bar(m,p+V(x,-.245,-.15),p+V(x,-.235,.14),.011) for x in(-.07,.07)])),7,3,fruits=[V(-.24,.66,0),V(.24,.72,0),V(0,.42,0)])
def watermelon(m,s):
    lf=vineleaf(m,'deep',.15,(66,118,62),(144,182,104)); climber(m,s,lf,20,yflower(m),lambda p,i:None,6,0,h=.86,fruits=[V(0,.5,0)])
    if s==3: [melon(m,(x,.07,-.3),.065,STRIPE) for x in(-.18,.2)]
    if s==4: melon(m,(-.2,.185,-.27),.2,STRIPE,top=(.25,1,-.25)); melon(m,(.25,.145,-.31),.155,STRIPE,top=(-.3,1,-.3)); [lf(V(x,.06,z),unit((x,.9,-.4)),0) for x,z in((-.44,-.2),(.46,-.14),(.04,-.42))]
@detail
def strawb(m,c,L,axis=(0,-1,-.25),ripe=1.,cap=True):
    """c = where the stalk meets the berry; the seeds sit in small dents all round."""
    d=unit(axis); c=np.asarray(c,float); W=L*.43; prof=lambda v:max(0,math.sin(math.pi*min(1,.03+.97*v)**.6))**.68
    top=mix((226,232,168),(236,62,44),ripe); low=mix((206,216,138),(200,14,28),ripe); blob(m,c,d,L,W,prof,lambda v:mix(top,low,smooth(.0,.5,v)),15,10,ao=1.,extra=1)
    _,s,u=frame(d); n=34 if m.q>.7 else 14; P=[];N=[];T=[];C=[]
    for i in range(n):
        v=.1+.8*(i+.5)/n; a=math.radians(G*i); o=s*math.cos(a)+u*math.sin(a); e=.02; sl=(prof(v+e)-prof(v-e))*W/(2*e*L); nn=unit(o-d*sl); p=c+d*L*v+o*prof(v)*W*1.012+nn*L*.006; t=unit(d-nn*(d@nn)); b=np.cross(nn,t); k=len(P); h=L*(.036 if n>20 else .05); P+=[p-t*h,p+b*h*.55,p+t*h,p-b*h*.55]; N+=[nn]*4; C+=[(255,222,120)]*4; T+=[(k,k+1,k+2),(k,k+2,k+3)]
    P=np.array(P); N=np.array(N); T=[(x,y,z) if np.cross(P[y]-P[x],P[z]-P[x])@N[x]<0 else (x,z,y) for x,y,z in T]
    m.add(P,N,np.array(C,float),np.zeros((len(P),2)),STEM,0,T,1.)
    if cap: sepal(m,c-d*L*.045,-d,8,L*.44,L*.19,(70,130,44),(146,194,80),open=84,bend=46); tube(m,[c-d*L*.2+V(.1*L,0,0),c+d*L*.02],L*.03,L*.045,(112,160,66),sides=5,ao=1.)
def strawleaf(m,b,d,h,R,low=(50,112,40),high=(126,176,72)):
    """Three toothed leaflets on one long stalk."""
    d=unit(V(d[0],0,d[2])); e=b+d*h*.62+V(0,h,0); tube(m,[b,b+d*h*.16+V(0,h*.6,0),e],.0085,.0065,(128,168,80),(146,184,92),sides=5,smoothen=5); f=unit(d+V(0,.28,0)); _,sd,_=frame(f); lo,hi=V(*low)+m.r.uniform(-7,7),V(*high)+m.r.uniform(-9,9)
    for k,q in((0,1),(-74,.92),(74,.92)): leaf(m,e,turn(f,np.cross(f,sd),k),R*q,R*.84*q,'broad',lo,hi,bend=46,teeth=6,veins=7,fold=.24,rows=6,stalk=R*.06)
def straw(m,n,R):
    for i in range(n if m.q>.7 else n//2): a=m.r.uniform(0,6.28); r=R*math.sqrt(m.r.uniform(.08,1)); p=V(math.sin(a)*r,.012+.012*m.r.random(),-math.cos(a)*r*.85); t=m.r.uniform(0,3.14); leaf(m,p,(math.cos(t),.05,math.sin(t)),m.r.uniform(.14,.24),.016,'strap',(206,166,84),(240,210,128),bend=6,fold=.1,veins=0,kind=GRASS,rows=3,cols=1,ao=.86)
def wflower(m,p,n,R): petals(m,p,n,5,R,R*.98,(246,246,226),(255,255,252),'broad',open=72,bend=12,rows=4,fold=.1); sepal(m,p-n*R*.06,-n,5,R*.7,R*.34,open=96,bend=0); ball(m,p+n*R*.12,R*.3,(244,194,44),8,5,kind=SOIL,extra=1,squash=.6,axis=n)
def strawberry(m,s):
    """Low rosette on straw; flowers and berries arch out over the front edge."""
    g=(0,0,.62,.95,1)[s]; straw(m,(0,0,22,34,38)[s],.3+.13*g); n=(0,0,7,14,16)[s]
    for i in range(n): a=G*i+m.r.uniform(-9,9); t=(i+.5)/n; r=math.radians(a); back=.5-.5*math.cos(r+math.pi)*-1; h=(.14+.22*(1-t)**.0*t+.05*back)*(.62+.42*g); strawleaf(m,V(math.sin(r)*.035,.02,-math.cos(r)*.035),V(math.sin(r),0,-math.cos(r)*.9),h,.165*(.66+.36*g)*(1-.14*t))
    if s<3: return
    B=V(0,.05,-.03)
    def hang(x,y,z): e=V(x,y,z); tube(m,[B,V(x*.45,y+.13,z*.5),V(x*.9,y+.085,z*.94),e],.0075,.005,(134,172,84),(150,188,92),sides=5,smoothen=8,ao=.95); return e
    if s==3:
        for x,y,z in((-.25,.24,-.27),(-.09,.32,-.3),(.1,.24,-.37),(.27,.28,-.25),(.0,.41,-.16),(-.2,.37,-.14),(.21,.4,-.12)): e=hang(x,y-.03,z); wflower(m,e+V(0,.03,-.02),unit(F+V(x*.5,.2,0)),.058)
        strawb(m,hang(-.16,.17,-.38),.06,ripe=0.); strawb(m,hang(.2,.17,-.37),.055,ripe=.1)
    else:
        for x,y,z,L,k in((-.29,.2,-.29,.15,1),(-.13,.19,-.41,.165,1),(.05,.2,-.43,.17,1),(.22,.19,-.37,.155,1),(.34,.22,-.22,.135,1),(-.04,.32,-.33,.14,1),(-.2,.33,-.25,.125,1),(.15,.33,-.29,.135,1),(-.4,.19,-.16,.11,.45),(.29,.35,-.15,.095,.3)): strawb(m,hang(x,y,z),L,axis=(x*.3,-1,-.3),ripe=k)
        for x,y,z in((-.09,.45,-.15),(.1,.47,-.1)): wflower(m,hang(x,y-.03,z)+V(0,.03,-.02),unit(F+V(x*.5,.2,0)),.05)
@detail
def pumpkin(m,c,R,top=(0,1,0),ripe=1.,squash=.78,ribs=9):
    """Ribbed globe, dented at the stalk; the grooves are painted darker."""
    a=unit(top); c=np.asarray(c,float); H=R*2*squash; f=(1,.9); q=m.q; m.q=max(1,q) if q>.7 else q; lo,hi=mix((84,128,48),(214,84,10),ripe),mix((136,170,76),(255,156,38),ripe)
    k=m.seg(ribs*4,4); k=ribs*4 if q>.7 else ribs*2; old=m.seg; m.seg=lambda n,least=2: k if n==999 else old(n,least)
    dent=lambda v:max(0,1-(2*v-1)**2)**.42
    blob(m,c-a*H*.5,a,H,R,dent,lambda v:mix(lo,hi,smooth(.05,.75,v)),999,12,ao=1.,bump=lambda v,t:.085*(np.abs(np.cos(t*ribs/2))**.7-.7)*min(1,math.sin(v*math.pi)*2+.25),extra=0); m.seg=old; m.q=q
    w=k+1; C=m.c[-1]; rows=len(C)//w; t=np.linspace(0,2*np.pi,w); g=(1-np.abs(np.cos(t*ribs/2)))**2; C[:,:3]*=(1-.34*np.tile(g,rows))[:,None]
    P=m.p[-1]; x=P-c; y=(x@a)/(H*.5); r=np.linalg.norm(x-np.outer(x@a,a),axis=1)/R; P-=np.outer(np.sign(y)*np.exp(-(r/.34)**2)*H*.11,a)
    e=c+a*H*.38; _,s,_=frame(a); tube(m,[e,e+a*R*.2,e+a*R*.38+s*R*.1,e+a*R*.47+s*R*.27],R*.17,R*.095,(118,146,66),(160,172,98),sides=7,ao=1.,cap=True,smoothen=6)
def pumpkinp(m,s):
    """Climbs the slats like the melons; small ones rest on a slat up there, the heavy one on the ground."""
    lf=vineleaf(m,'squash',.18,(62,118,46),(146,188,86)); fl=lambda p,n:(blob(m,p-n*.05,n,.1,.05,lambda v:.28+.72*v**1.6 if v<.97 else .7,lambda v:mix((206,186,70),(255,176,28),smooth(.05,.5,v)),8,6,kind=PETAL,ao=1.),petals(m,p+n*.02,n,5,.085,.062,(240,140,16),(255,206,64),'oval',open=58,bend=40,rows=4),ball(m,p+n*.045,.016,(248,206,72),6,4))
    def small(p,i): R=(.125,.115)[i]; pumpkin(m,p+V(0,-.1,-.07),R); [bar(m,p+V(x,-.1-R*.86,-.17),p+V(x,-.1-R*.82,.14),.012) for x in(-.07,.07)]
    climber(m,s,lf,19,fl,small,6,0,fruits=[V(-.24,.74,0),V(.22,.84,0)])
    if s==3: [pumpkin(m,(x,.075,-.3),R,ripe=0.) for x,R in((-.17,.085),(.2,.07))]
    if s==4: pumpkin(m,(-.1,.185,-.33),.245,top=(.1,1,-.22)); pumpkin(m,(.3,.12,-.3),.155,top=(-.2,1,-.25)); [lf(V(x,y,z),unit((x,.9,-.5)),0) for x,y,z in((-.44,.07,-.2),(.47,.06,-.16),(.16,.05,-.47))]
def paint(m,f):
    """Darkens or lightens the body just made, by place on it: v along, t round."""
    u=m.u[-1]; m.c[-1][:,:3]=(m.c[-1][:,:3]*f(u[:,1],(u[:,0]+1)*np.pi)[:,None]).clip(0,255)
def fern(m,at,d,L,low,high,n=6,w=.3):
    """Feathery leaf: carrot tops."""
    d=unit(d); at=np.asarray(at,float); _,s,u=frame(d); P=[at+d*L*t-V(0,L*.42*t**2.6,0) for t in np.linspace(0,1,6)]; tube(m,P,.0075,.003,(122,168,74),(140,186,84),sides=4); n=n if m.q>.7 else 4
    for i in range(n):
        t=.3+.68*i/(n-1); k=min(4,int(t*5)); p=mix(P[k],P[k+1],t*5-k); dd=unit(P[k+1]-P[k]); r=L*w*(1.15-t*.75)
        for e in(-1,1): leaf(m,p,unit(dd*.75+s*e),r,r*.44*(1 if m.q>.7 else 1.5),'oval',low,high,bend=22,teeth=4,veins=3,fold=.2,rows=4,cols=1)
    leaf(m,P[-2],unit(P[-1]-P[-2]),L*.24,L*.1,'oval',low,high,bend=20,teeth=4,veins=3,rows=4,cols=1)
@detail
def carrotr(m,c,L,axis=(0,-1,0),r=None):
    """c = the shoulder"""
    r=r or L*.17; blob(m,c,axis,L,r,lambda v:min(1,(v/.05+.45))*(1-.72*v**.9)*math.sqrt(max(0,1-v**9)),lambda v:mix((252,140,44),(232,98,20),smooth(0,.6,v)),12,13,ao=1.,bump=lambda v,t:.035*math.sin(v*46)+.02*np.cos(t*3+v*9)); paint(m,lambda v,t:1-.2*(np.sin(v*46+np.cos(t*2)*2)>.72))
def carrot(m,s):
    g=(0,0,.6,.9,1)[s]
    for x,z,k in((0,-.1,1.),(-.25,.0,.86),(.25,.01,.9),(-.1,.2,.7),(.14,.2,.74)):
        up=(0,0,0,.04,.15)[s]*k; r=(0,0,.01,.045,.08)[s]*k
        if s>2: carrotr(m,V(x,up,z),.28,axis=(x*.2,-1,.16),r=r)
        for i in range(int(3+3*g)): a=math.radians(G*i+x*300); el=(1.02 if s<4 else 1.16)+.26*(i%3)/2; fern(m,V(x,up-.008,z),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)),.42*g*k*(1 if s<4 or abs(math.sin(a))>.5 or math.cos(a)<0 else .8)*m.r.uniform(.85,1.1),V(62,126,42)+m.r.uniform(-7,7),V(142,194,78)+m.r.uniform(-9,9))
@detail
def tuber(m,c,L,axis,col=(206,164,98),light=(232,198,136),eyes=5,thin=.36,taper=0.):
    a=unit(axis); c=np.asarray(c,float)-a*L*.5; s=m.r.uniform(0,6); blob(m,c,a,L,L*thin,lambda v:BALL(v)**.72 if not taper else .1+.9*math.sin(math.pi*min(1,max(0,v))**.82)**1.15 if 0<v<1 else 0,lambda v:mix(col,light,.25+.5*v),14,11,kind=SOIL,extra=1,bow=.05,bump=lambda v,t:.07*np.sin(t*2+s+v*5)+.03*np.cos(t*5+v*11)); paint(m,lambda v,t:1-.3*np.exp(-((np.sin(t*2+v*9+s)*np.cos(v*13+s))-1)**2/.02)*(eyes>0))
def heap(m,R=.34,z=-.16): blob(m,(0,-.05,z),(0,1,0),.13,R,lambda v:math.sqrt(max(0,1-v**1.5)),lambda v:mix((88,58,38),(134,94,60),v),18,6,kind=SOIL,extra=0,bump=lambda v,t:.08*np.sin(t*3+1)+.06*np.sin(t*7+v*9))
def potato(m,s):
    g=(0,0,.58,.95,1)[s]; H=.62*g; R=.31*g; z=.05 if s==4 else 0; 
    if s==4: heap(m)
    for p,a in ring(m,6,R*.5): stemup(m,p*.2+V(0,0,z),p*1.2+V(0,H*.8,z),.014,.008)
    dome(m,(0,H*.52,z),R*1.1,H*.5,int(20+22*g),lambda p,d,i:[leaf(m,p,turn(unit(d+V(0,.12,0)),(0,1,0),k),.165*(.58+.44*g)*e,.115*(.58+.44*g)*e,'broad',V(60,112,46)+m.r.uniform(-8,8),V(132,178,80)+m.r.uniform(-8,8),bend=48,veins=6,fold=.2,rows=5) for k,e in((0,1),(-55,.66),(55,.66))])
    if s>=3:
        for p,o in front(m,(0,H*.54,z),R*1.1,H*.5,9 if s==3 else 4,lo=38,hi=78,out=1.08): star(m,p,jit(m,F,.2),.055,outer=(250,246,255),inner=(214,190,236)); ball(m,p+F*.02,.013,(250,190,40),5,4)
    if s==4:
        for x,y,zz,L,d in((-.25,.085,-.36,.17,(1,.2,.3)),(-.06,.1,-.43,.2,(1,-.1,-.2)),(.15,.095,-.4,.175,(1,.1,.5)),(.31,.075,-.28,.15,(.6,.1,-1)),(.04,.13,-.27,.17,(1,.1,.1))): tuber(m,(x,y,zz),L,d)
def sweetpotato(m,s):
    g=(0,0,.6,.92,1)[s]; lf=vineleaf(m,'heart',.1,(66,116,50),(148,186,88)); z=.06 if s==4 else 0
    if s==4: heap(m)
    for k in range(int(3+5*g)):
        a=math.radians(k*G); L=.42*g*m.r.uniform(.8,1.05); d=V(math.sin(a),0,-math.cos(a)*.85); P=[V(0,.03,z),d*L*.35+V(0,.17*g,z),d*L*.72+V(0,.15*g,z),d*L+V(0,.05,z)]; tube(m,P,.011,.006,(140,96,104),(150,130,90),sides=5,smoothen=7)
    dome(m,(0,.1*g,z),.4*g,.24*g,int(14+20*g),lambda p,d,i:lf(p,unit(d+V(0,.55,-.35)),i),low=-.1)
    if s>=3:
        for p,o in front(m,(0,.12*g,z),.4*g,.25*g,7 if s==3 else 3,lo=28,hi=75,out=1.06): trumpet(m,p,unit(F+o*.3),.062)
    if s==4:
        for x,y,zz,L,d in((-.24,.09,-.37,.25,(1,.15,.45)),(-.02,.11,-.43,.28,(1,-.05,-.25)),(.24,.09,-.36,.25,(1,.1,-.6)),(.04,.14,-.28,.22,(1,.1,.15))): yam(m,(x,y,zz),L,d)
def yam(m,c,L,d): tuber(m,c,L,d,(150,52,70),(200,92,104),0,.25,1.05)
@detail
def beet(m,c,r,root=False):
    c=np.asarray(c,float); blob(m,c+V(0,r*.98,0),(0,-1,0),r*2,r,lambda v:BALL(v)*(1+.06*math.sin(v*3)),lambda v:mix((128,24,66),(176,38,84),smooth(.1,.7,v)),15,11,kind=FRUIT,extra=0); paint(m,lambda v,t:1-.22*(np.sin(v*30)>.8)*(v<.45)); [tube(m,[c+V(x*r*.3,r*.9,0),c+V(x*r*.5,r*1.2,-.01)],r*.14,r*.1,(190,40,84),sides=5,ao=1.) for x in(-.6,0,.6)]
    if root: tube(m,[c-V(0,r*.88,0),c-V(r*.12,r*1.4,0),c-V(-r*.16,r*1.9,0)],r*.2,r*.02,(150,40,74),sides=6,ao=1.)
BEETL=((54,100,44),(112,158,66))
def beetroot(m,s):
    g=(0,0,.6,.88,1)[s]; r=(0,0,.03,.1,.165)[s]
    if s>2: beet(m,(0,r*.55,-.02),r)
    y=r*1.35 if s>2 else 0
    for i in range(int(6+5*g)): a=math.radians(G*i); el=.98+.38*(i%3)/2; leaf(m,(0,y,0),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)),.34*g*m.r.uniform(.85,1.1),.17*g,'spoon',*[V(*c)+m.r.uniform(-8,8) for c in BEETL],bend=54,veins=6,wave=.07,rows=7,stalk=.13*g,stalkc=(196,36,84))
@detail
def garlicb(m,c,r,top=True):
    c=np.asarray(c,float); n=7; blob(m,c-V(0,r*.72,0),(0,1,0),r*2.1,r,lambda v:max(.13,math.sin(math.pi*min(1,v*1.12+.02))**.72) if v<.985 else .1,lambda v:mix((236,222,214),(252,248,238),smooth(.1,.5,v)),n*4,12,kind=FRUIT,extra=5,bump=lambda v,t:.1*(np.abs(np.cos(t*n/2))**.6-.7)*min(1,2.2*max(0,.86-v))); paint(m,lambda v,t:1-.25*(1-np.abs(np.cos(t*n/2)))**2.2*(v<.8)); 
    k=len(m.c[-1]); m.c[-1][:,:3]*=np.stack([np.ones(k),1-.08*(np.sin(m.u[-1][:,0]*np.pi*9)>.5),np.ones(k)],1)
def garlic(m,s):
    g=(0,0,.58,.86,1)[s]; 
    for x,z,k in((0,-.12,1.),(-.24,.05,.82),(.24,.06,.85)):
        r=(0,0,.02,.06,.118)[s]*k; y=r*1.45 if s>2 else 0
        if s>2: garlicb(m,(x,r*.62,z),r)
        tube(m,[(x,y*.9,z),(x,y+.13*g,z)],.022*g*k,.018*g*k,(216,222,168),(140,180,96),sides=7)
        for i in range(int(3+4*g)): a=math.radians(180*i+20*m.r.normal()+x*80); el=.95+.38*i/6; leaf(m,(x,y+.05*g+.018*i,z),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)*.8-.1),.42*g*k*m.r.uniform(.85,1.08),.05*(.6+.4*g),'blade',V(78,132,78)+m.r.uniform(-7,7),V(156,194,112)+m.r.uniform(-8,8),bend=62,fold=.6,veins=0,rows=6,cols=1,kind=GRASS)
        if s==3: e=V(x+.02,y+.5*g*k,z-.03); stemup(m,(x,y+.1,z),e,.008,.006,(150,186,106)); ball(m,e+V(0,.02,0),.036*k,(238,226,246),8,6,kind=SOIL,extra=1); ball(m,e+V(0,.055*k,0),.012,(190,206,140),5,4)
def frill(m,n,L,W,low,high,rise,r0=.03,y=.03,bend=40,wave=.13,curl=.1): rosette(m,n,L,W,low,high,rise,shape='broad',veins=7,wave=wave,bend=bend,r0=r0,y=y,rows=9,teeth=7,curl=curl,stalkc=(214,230,170))
def lettuce(m,s):
    g=(0,0,.62,.84,1)[s]; frill(m,(0,0,10,15,19)[s],.35*g,.31*g,(92,158,48),(188,222,98),(.12,1.0))
    if s>2: frill(m,(0,0,0,7,12)[s],.24*g,.24*g,(150,200,76),(222,240,146),(.75,1.45),r0=.03,y=.1*g,bend=-26,wave=.12,curl=.28)
@detail
def tomatof(m,c,r,ripe=1.,axis=F):
    c=np.asarray(c,float); up=unit((axis[0]*.4,1,axis[2]*.35)); blob(m,c-up*r*.84,up,r*1.68,r,lambda v:max(0,1-(2*v-1)**2)**.46,lambda v:mix(mix((150,186,76),(216,28,22),ripe),mix((196,214,112),(250,84,44),ripe),smooth(.35,1,v)),14,9,bump=lambda v,t:.03*np.cos(t*5)*v**2); e=c+up*r*.8; sepal(m,e,up,5,r*.95,r*.3,(66,126,44),(130,176,72),open=82,bend=-16); tube(m,[e,e+up*r*.45+V(r*.1,0,.3*r)],r*.11,r*.09,(104,154,62),sides=5,ao=1.)
def tomato(m,s):
    g=(0,0,.52,.93,1)[s]; H=.98*g; 
    for x in (-.17,.17): bar(m,(x,-.04,.05),(x*.45,1.1,.07),.018)
    bar(m,(-.2,.5,.045),(.2,.51,.045),.013); bar(m,(-.16,.82,.05),(.16,.825,.05),.012)
    for k in(-1,1): tube(m,[(k*.03,0,0),(k*.1,H*.35,-.01),(k*.03,H*.7,.0),(k*.07,H,0)],.018,.009,(96,140,60),(128,172,76),sides=6,smoothen=8)
    def l(p,d,i):
        d=unit(d+V(0,-.02,0)); _,sd,_=frame(d); ax=np.cross(d,sd); L=.15*(.6+.42*g)*m.r.uniform(.85,1.1); lo,hi=V(58,112,42)+m.r.uniform(-8,8),V(136,182,76)+m.r.uniform(-9,9); tube(m,[p,p+d*L*.5],.005,.004,(116,160,70),sides=4)
        for k,e,q in((0,1,.45),(-58,.72,.28),(58,.72,.28)): leaf(m,p+d*L*q,turn(d,ax,k),L*e,L*.58*e,'oval',lo,hi,bend=50,teeth=5,veins=5,fold=.2,rows=5)
    dome(m,(0,H*.54,0),.29*(.55+.45*g),H*.5,int(18+20*g),l,sink=.75)
    at=(0,H*.52,0); rx,ry=.31,H*.5
    if s==3:
        for p,o in front(m,at,rx,ry,9,out=1.14): petals(m,p,unit(F+o*.3+V(0,-.25,0)),5,.042,.022,(240,180,30),(255,220,70),'oval',open=72,bend=30,rows=3); ball(m,p+F*.014,.011,(244,170,30),5,3)
        for p,o in front(m,at,rx,ry,3,lo=-10,hi=10,out=1.14): tomatof(m,p,.034,0.)
    if s==4:
        for x,y,z,b in((-.17,.74,-.29,1),(.15,.8,-.27,.9),(.19,.47,-.34,1),(-.14,.42,-.37,1),(.0,.6,-.37,.95)):
            tube(m,[(x*.5,y+.12,z*.6),(x,y+.09,z*.96),(x,y-.1,z)],.008,.005,(116,160,66),sides=5,smoothen=6)
            for k,(u,v,r) in enumerate(((-.055,.02,.066),(.06,-.015,.064),(-.01,-.115,.058))): tomatof(m,V(x+u,y+v,z-.045-.01*k),r,1. if k<2 or b==1 else .3)
@detail
def bellp(m,c,L,axis=(0,-1,0),col=(206,26,24),light=(246,82,48)):
    a=unit(axis); c=np.asarray(c,float); blob(m,c,a,L,L*.43,lambda v:min(1,(max(0,v)/.1)**.5)*(1-.22*v)*math.sqrt(max(0,1-max(0,(v-.72)/.28)**2.6)),lambda v:mix(light,col,smooth(.0,.45,v)),16,12,bump=lambda v,t:.1*(np.abs(np.cos(t*2))-.6)*(.35+.65*v)); paint(m,lambda v,t:1-.24*(1-np.abs(np.cos(t*2)))**2.5); P=m.p[-1]; x=P-c; h=(x@a)/L; r=np.linalg.norm(x-np.outer(x@a,a),axis=1)/(L*.43); P+=np.outer(np.exp(-(r/.4)**2)*(h<.3)*L*.09,a); ball(m,c+a*L*.05,L*.17,(92,148,54),8,4,kind=STEM,squash=.35,axis=a); tube(m,[c+a*L*.05,c-a*L*.13,c-a*L*.22+V(L*.06,0,0)],L*.07,L*.055,(98,150,58),sides=6,ao=1.,cap=True)
def bellpepper(m,s):
    g=(0,0,.55,.9,1)[s]; H=.74*g; R=.32*g; stemup(m,(0,0,0),(0,H*.55,0),.02,.013); 
    if s>2: bar(m,(0,-.03,.06),(0,.86,.08),.017)
    for p,a in ring(m,5,R*.7): stemup(m,(0,H*.25,0),p+V(0,H*.8,0),.012,.007)
    dome(m,(0,H*.58,.02),R*1.1,H*.47,int(34+50*g),lambda p,d,i:leaf(m,p,unit(d+V(0,.14,0)),.2*(.58+.42*g),.115*(.58+.42*g),'oval',V(48,106,42)+m.r.uniform(-8,8),V(126,178,74)+m.r.uniform(-8,8),bend=50,veins=6,fold=.22,rows=5,stalk=.02))
    at=(0,H*.56,0); rx,ry=R*1.12,H*.48
    if s==3: [star(m,p,jit(m,F,.2),.044) for p,o in front(m,at,rx,ry,9,out=1.15)]
    if s==4:
        for x,y,z,L,c in((-.2,.64,-.31,.2,0),(.1,.7,-.33,.2,1),(-.05,.43,-.41,.215,0),(.27,.5,-.3,.195,0),(-.31,.38,-.25,.18,2)): bellp(m,(x,y,z),L,(m.r.uniform(-.1,.1),-1,-.2),*(((206,26,24),(246,82,48)),((242,158,16),(255,208,66)),((70,136,40),(138,188,70)))[c])
@detail
def cob(m,c,L,axis,husk=1.,silk=True,fine=False):
    """Corn: kernels in rows, open husk below."""
    a=unit(axis); c=np.asarray(c,float); R=L*.16; n=7; k=n*4; len_=m.seg(26,3); blob(m,c,a,L,R,lambda v:min(1,v/.08+.5)*(1-.45*max(0,(v-.45)/.55)**1.8)*math.sqrt(max(0,1-v**14)),lambda v:mix((250,190,40),(255,222,98),v),k,26 if fine else 12,ao=1.,bump=lambda v,t:.05*np.cos(t*n*2)+(.035*math.cos(math.acos(1-2*min(1,max(0,v)))*(len_/2)) if fine else 0)); paint(m,lambda v,t:(1-.2*(np.cos(t*n*2)<-.4))*(1-.2*(np.cos(np.arccos(np.clip(1-2*v,-1,1))*len_/2)<-.2)*fine)); _,s,_=frame(a)
    for i in range(5 if m.q>.7 else 4): r=turn(s,a,i*72+36); d=unit(a*1.0+r*(.34 if i%2 else .5)*husk); leaf(m,c-a*L*.1+r*R*.3,d,L*(.78 if i%2 else .68),R*2.1,'oval',(112,164,66),(188,214,120),bend=34*husk,fold=.5,veins=0,rows=6,cols=1,kind=GRASS,up=-r)
    if silk: [tube(m,[c+a*L*.96,c+a*L*1.06+r,c+a*L*1.1+r*2.4-V(0,.02,0)],.0035,.002,(170,104,50),(210,150,80),sides=3) for r in[turn(s,a,q*72)*.012 for q in range(5)]]
def corn(m,s):
    g=(0,0,.5,.92,1)[s]
    for x,z,h in((0,-.06,1.28),(-.24,.08,1.14),(.25,.09,1.18)):
        H=h*g; top=V(x*1.1,H,z); tube(m,[(x,0,z),(x*1.05,H*.5,z),top],.024*(.55+.45*g),.012,(104,152,62),(140,184,84),sides=7); n=int(4+5*g)
        for i in range(n): t=.1+.78*i/(n-1); a=math.radians(90+180*i+m.r.uniform(-28,28)); el=.92; leaf(m,mix(V(x,0,z),top,t),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)*.9-.08),.5*g*(1-.25*abs(t-.45))*m.r.uniform(.9,1.08),.1*(.55+.45*g),'blade',V(58,118,42)+m.r.uniform(-8,8),V(142,190,78)+m.r.uniform(-8,8),bend=98,fold=.42,wave=.06,veins=0,rows=8,kind=GRASS)
        if s>2:
            for i in range(7): a=i*.9; e=V(math.sin(a)*.09,.17-.03*(i%2),-math.cos(a)*.07)*(1 if i else V(0,1.2,0)); tube(m,[top-V(0,.02,0),top+e*.55,top+e+V(e[0]*.3,-.02,e[2]*.3)],.0085,.005,(222,188,96),(240,214,136),sides=4,kind=SOIL)
        if s==3: 
            for e in(-1,1): blob(m,V(x+e*.03,H*(.42+.1*e),z-.04),unit((e*.35,1,-.3)),.15,.027,lambda v:math.sin(math.pi*min(1,v*.9+.08))**.7,(138,186,84),7,6,kind=GRASS); tube(m,[V(x+e*.07,H*(.42+.1*e)+.13,z-.08),V(x+e*.09,H*(.42+.1*e)+.17,z-.1),V(x+e*.13,H*(.42+.1*e)+.15,z-.12)],.008,.003,(214,120,90),(236,170,130),sides=4)
        if s==4: 
            for e in((-1,1) if x==0 else (np.sign(x),)): y=H*(.44+.12*(e if x==0 else .2)); cob(m,V(x+e*.045,y,z-.07),.27,(e*.38,1,-.5))
def crown(m,c,a,n,L,low=(74,128,70),high=(154,190,112)):
    _,s,_=frame(a)
    for i in range(n): t=i/n; r=turn(s,a,G*i); leaf(m,c+r*L*.06,unit(a*(.45+1.5*t)+r*(1-.55*t)),L*(.7+.3*t),L*.16,'blade',low,high,bend=40-30*t,fold=.5,veins=0,rows=4,cols=1,kind=GRASS,ao=1.,up=unit(a-r*.6))
@detail
def pineapplef(m,c,L,axis=(0,1,0),ripe=1.,top=18):
    """Scales in crossing spirals, crown of leaves."""
    a=unit(axis); c=np.asarray(c,float); q=lambda v,t:np.cos(t*4+v*15)*np.cos(t*4-v*15)
    blob(m,c,a,L,L*.37,lambda v:min(1,.55+v/.16)*math.sqrt(max(0,1-max(0,(v-.45)/.56)**3.2))*(.93+.07*v),lambda v:mix(mix((92,138,60),(232,146,24),ripe),mix((140,176,84),(255,196,62),ripe),.2+.6*v),32,20,ao=1.,bump=lambda v,t:.085*(np.abs(q(v,t))-.4)); paint(m,lambda v,t:.66+.44*np.abs(q(v,t))**.6); k=m.c[-1]; w=np.abs(q(m.u[-1][:,1],(m.u[-1][:,0]+1)*np.pi))<.12; k[w,:3]=k[w,:3]*.72+np.array([40,58,16])*.28; crown(m,c+a*L*.93,a,top if m.q>.7 else top//2,L*.72)
def pineapple(m,s):
    g=(0,0,.58,.9,1)[s]; n=int(10+20*g)
    for i in range(n): t=(i+.5)/n; a=math.radians(G*i); el=.28+1.0*t; L=.52*g*(1-.22*t)*m.r.uniform(.9,1.08); leaf(m,V(math.sin(a)*.045,.03,-math.cos(a)*.045),V(math.sin(a)*math.cos(el),math.sin(el),-math.cos(a)*math.cos(el)),L*(1 if s<3 or not(abs(math.sin(a))<.6 and math.cos(a)>0 and t>.3) else .68),.07*(.6+.4*g),'blade',V(66,118,76)+m.r.uniform(-7,7),V(160,188,120)+m.r.uniform(-9,9),bend=46,fold=.6,veins=0,rows=6,cols=1 if m.q<.7 else 2,kind=GRASS)
    if s==2: return
    h=.2 if s==3 else .25; ax=unit((.03,1,-.24)); tube(m,[(0,0,0),(0,h+.03,-.04)],.03,.032,(128,166,86),sides=7)
    if s==3: pineapplef(m,(0,h,-.04),.17,ax,0.,10); [petals(m,V(0,h,-.04)+ax*(.03+.11*v)+unit((math.sin(t),.1,-math.cos(t)))*.055,unit((math.sin(t),.3,-math.cos(t))),3,.035,.022,(150,90,200),(206,160,240),open=35,rows=3) for v,t in((.1,-.7),(.35,.1),(.6,-.4),(.2,.8),(.75,.5))]
    else: pineapplef(m,(0,h,-.04),.37,ax)
@detail
def bunch(m,c,L,col=(92,36,120),light=(168,104,192)):
    """Grapes: wide at the shoulders, one at the tip."""
    c=np.asarray(c,float); n=30 if m.q>.7 else 13; r=L*(.115 if n>20 else .17); blob(m,c-V(0,L*.02,0),(0,-1,0),L*.86,L*.25,lambda v:math.sin(math.pi*min(1,v*.8+.2))**.7,mix(col,(20,8,30),.45),7,6,ao=.7)
    for i in range(n): v=((i+.5)/n)**.82; a=math.radians(G*i); w=L*.34*math.sin(math.pi*min(1,.2+v*.78))**.8; ball(m,c+V(math.sin(a)*w,-L*.95*v,-math.cos(a)*w*.9),r*m.r.uniform(.9,1.1),mix(col,light,m.r.uniform(.05,.75)),7 if n>20 else 6,5,ao=1.)
    tube(m,[c+V(0,-L*.1,0),c+V(.005,L*.1,0),c+V(.02,L*.2,.03)],L*.035,L*.03,(124,110,62),sides=5,ao=1.)
def grape(m,s): climber(m,s,vineleaf(m,'five',.155,(70,118,46),(154,186,86)),21,lambda p,n:[ball(m,p+V(math.sin(i*2.4)*.03*(1-i/12),-.011*i+.05,-math.cos(i*2.4)*.03*(1-i/12)),.014,mix((206,220,130),(244,246,190),m.r.random()),5,3,kind=SOIL,extra=1) for i in range(11)],lambda p,i:bunch(m,p+V(0,.1,-.06),.25*(1,.95,1.05,.9,.92)[i%5]),8,5,fruits=[V(-.25,.8,0),V(.22,.84,0),V(-.02,.62,0),V(.27,.5,0),V(-.25,.44,0)])
def passionfl(m,p,n,R):
    petals(m,p,n,10,R,R*.42,(226,226,200),(255,252,246),'oval',open=78,bend=14,rows=4,jitter=2); n,s,u=frame(n); k=26 if m.q>.7 else 12
    for i in range(k): r=turn(s,n,360*i/k); leaf(m,p+n*R*.1+r*R*.1,unit(r+n*.3),R*.62,R*.07*(26/k),'strap',(92,30,120),(206,190,250),bend=10,fold=0,veins=0,rows=3,cols=1,kind=PETAL,up=n,ao=1.)
    ball(m,p+n*R*.16,R*.14,(206,220,120),6,4); [ball(m,p+n*R*.3+turn(s,n,72*i)*R*.17,R*.055,(240,204,70),4,3) for i in range(5)]
@detail
def passionf(m,c,r,ripe=1.):
    c=np.asarray(c,float); blob(m,c+V(0,r,0),(0,-1,-.12),r*2.15,r,BALL,lambda v:mix(mix((126,168,70),(74,26,70),ripe),mix((170,200,104),(140,58,112),ripe),smooth(.1,.9,v)),13,9,extra=0); sepal(m,c+V(0,r*.98,0),(0,-1,0),3,r*.8,r*.5,open=62,bend=-20); tube(m,[c+V(0,r*.95,0),c+V(.01,r*1.6,.02)],r*.08,r*.07,(118,150,66),sides=5,ao=1.)
def passion(m,s): climber(m,s,vineleaf(m,'three',.15,(54,110,48),(132,180,80)),24,lambda p,n:passionfl(m,p,n,.082),lambda p,i:passionf(m,p+V(0,0,-.05),.066*m.r.uniform(.92,1.06),1. if i!=3 else .1),7,8)
def lilyf(m,c,n,R,col=(236,88,140),pale=(255,226,236)):
    n=unit(n); c=np.asarray(c,float); blob(m,c-n*R*.5,n,R*.55,R*.17,lambda v:.3+.7*v,(176,204,120),7,4,kind=PETAL)
    for st,w in((0,.5),(60,.38)): petals(m,c,n,3,R*1.08,R*w*1.15,pale if st else mix(pale,col,.35),col if st else mix(col,pale,.15),'oval',open=54,bend=52,fold=.24,start=st+30,rows=7,cols=2,jitter=2,wave=.05)
    f,s,u=frame(n); 
    for i in range(6): r=turn(s,n,60*i+15); e=c+n*R*.62+r*R*.2; tube(m,[c,c+n*R*.35+r*R*.07,e],R*.016,R*.012,(214,226,160),sides=3,ao=1.); blob(m,e-u*R*.07,u,R*.14,R*.034,BALL,(176,84,30),4,3,kind=SOIL,extra=1)
    tube(m,[c,c+n*R*.74],R*.024,R*.03,(190,214,130),sides=4,ao=1.)
def lily(m,s):
    g=(0,0,.52,.92,1)[s]; tops=[(0,-.02,.94),(-.22,-.08,.78),(.22,-.07,.82),(-.1,-.26,.56),(.14,-.25,.6)]
    for j,(x,z,h) in enumerate(tops[:5 if s>2 else 4]):
        b=V(x*.55,0,z*.5); e=V(x,h*g,z); stemup(m,b,e,.014,.009,(92,142,66),(128,172,82)); n=int(7+7*g)
        for i in range(n): t=.08+.8*i/(n-1); a=math.radians(G*i+j*50); leaf(m,mix(b,e,t),V(math.sin(a)*.95,.55,-math.cos(a)*.95),.2*(1-.35*t)*(.6+.4*g),.04*(.7+.3*g),'lance',V(60,116,50)+m.r.uniform(-7,7),V(140,186,88)+m.r.uniform(-8,8),bend=48,fold=.35,veins=0,rows=5,cols=1,kind=GRASS)
        if s==3: [blob(m,e+V(q*.03,0,0),unit((q*.5+x*.4,1,-.55)),.15-.02*abs(q),.03,lambda v:math.sin(math.pi*min(1,v*.88+.1))**.8,lambda v:mix((168,196,110),(240,150,178),smooth(.2,.9,v)),8,6,kind=PETAL) for q in(-1,1)]
        if s==4: lilyf(m,e,unit(F+V(x*.9,.0,0)),.15 if j<3 else .135,*(((236,88,140),(255,226,236)) if j%2==0 else ((246,150,180),(255,246,240))))
PL={
 'Blackberry':lambda m,s:berrybush(m,s,(52,24,66),(112,66,128),(52,100,46),(126,168,80)), 'Raspberry':lambda m,s:berrybush(m,s,(206,26,54),(246,104,116),(66,118,54),(146,188,94)), 'Blueberry':blueberry,
 'Broccoli':lambda m,s:brassica(m,s,'b'),'Cauliflower':lambda m,s:brassica(m,s,'c'),'Cabbage':cabbage,'ChiliPepper':pepper,'Eggplant':eggplant,
 'Chrysanthemum':lambda m,s:flowerbush(m,s,chrys,7,.128,cutleaf(m,(62,112,52),(136,176,88),.15,.085,4),budc=(246,220,120)),
 'Dahlia':lambda m,s:flowerbush(m,s,dahlia,6,.138,cutleaf(m,(50,98,44),(124,168,78),.17,.095,4),budc=(226,90,120)),
 'Marigold':lambda m,s:flowerbush(m,s,marigold,8,.112,cutleaf(m,(56,108,40),(138,182,76),.15,.05,6,'lance'),H1=.64,budc=(246,160,40),leaves=34),
 'Daisy':daisyplant,'Hibiscus':hibiscus,'Jasmine':jasmine,'Rose':roseplant,'Lavender':lavender,'Onion':onion,'Orchid':orchidp,'Radish':radish,'Rice':rice,'Wheat':wheat,'Spinach':spinach,'WaterSpinach':kangkung,'Sunflower':sunflower,'Tulip':tulip,
 'Cucumber':lambda m,s:climber(m,s,vineleaf(m,'five',.14,(62,118,44),(148,192,80)),24,yflower(m),lambda p,i:cuke(m,p+V(0,.05,-.05),.27*m.r.uniform(.85,1.05),axis=(m.r.uniform(-.1,.1),-1,-.1)),8,7),
 'Zucchini':lambda m,s:climber(m,s,vineleaf(m,'squash',.17,(66,116,58),(150,186,104)),19,yflower(m,.085),lambda p,i:squash(m,p+V(0,.05,-.06),.32*m.r.uniform(.88,1.05),axis=(m.r.uniform(-.1,.1),-1,-.12)),6,5),
 'GreenBean':lambda m,s:climber(m,s,vineleaf(m,'heart',.105,(62,122,48),(150,196,88)),38,lambda p,n:star(m,p,n,.036,outer=(252,246,250),inner=(226,200,226)),lambda p,i:[bean(m,p+V(k*.022-.02,.03-.02*k,-.04-.01*k),  .23*m.r.uniform(.85,1.1),axis=(m.r.uniform(-.14,.14),-1,-.1)) for k in range(3)],10,8),
 'Pea':lambda m,s:climber(m,s,lambda p,n,i:[leaf(m,p,unit(n*.25+V(x,y,-.1)),.1,.075,'broad',V(66,122,58)*m.shade+m.r.uniform(-8,8),V(134,180,92)*m.shade+m.r.uniform(-8,8),bend=20,veins=4,rows=4,up=n) for x,y in((-.9,.1),(.9,.1),(-.6,.8),(.6,.8))],24,lambda p,n:(petals(m,p,n,3,.045,.05,(236,232,244),(255,255,255),'broad',open=62,rows=3),ball(m,p+n*.012,.014,(240,214,236),5,3)),lambda p,i:bean(m,p+V(0,.05,-.04),.21*m.r.uniform(.88,1.06),axis=(m.r.uniform(-.25,.25),-1,-.1),col=(150,204,62),light=(214,242,120),plump=1),9,11),
 'Kiwi':lambda m,s:climber(m,s,vineleaf(m,'heart',.15,(64,116,46),(146,188,82)),24,lambda p,n:(petals(m,p,n,6,.055,.05,(244,234,200),(255,252,236),'broad',open=70,rows=3),ball(m,p+n*.01,.018,(236,196,80),6,3)),lambda p,i:[kiwi(m,p+V(k*.08-.04,-.02*k,-.04),.056,axis=(m.r.uniform(-.1,.1),-1,-.08)) for k in range(2)],8,7),
 'Moonflower':lambda m,s:climber(m,s,vineleaf(m,'heart',.135,(48,102,58),(122,168,94)),26,lambda p,n:blob(m,p-n*.05,n,.13,.02,lambda v:.3+.7*math.sin(math.pi*v**1.6) if v<.99 else 0,lambda v:mix((170,196,120),(250,250,244),smooth(.2,.7,v)),8,6,kind=PETAL),lambda p,i:trumpet(m,p+V(0,0,-.05),unit(F+V(p[0]*.4,-.1,0)),.108),8,8),
 'Melon':melonp,'Watermelon':watermelon,'Strawberry':strawberry,'Pumpkin':pumpkinp,
 'Carrot':carrot,'Potato':potato,'SweetPotato':sweetpotato,'Beetroot':beetroot,'Garlic':garlic,'Lettuce':lettuce,'Tomato':tomato,'BellPepper':bellpepper,'Corn':corn,'Pineapple':pineapple,'Grape':grape,'PassionFruit':passion,'Lily':lily}

def mound(m): blob(m,(0,-.03,0),(0,1,0),.085,.24,lambda v:math.sqrt(max(0,1-v**1.5)),lambda v:mix((92,60,38),(134,92,58),v),16,6,kind=SOIL,extra=0,bump=lambda v,t:.06*np.sin(t*3+1)+.05*np.sin(t*7+v*9))
SEEDC={'Blackberry':(196,158,98),'Blueberry':(190,150,92),'Broccoli':(122,84,58),'Cabbage':(122,84,58),'Cauliflower':(122,84,58),'GreenBean':(244,236,210),'Pea':(160,196,92),'Rice':(232,186,84),'Wheat':(226,180,90),'Kiwi':(60,48,42),'Onion':(52,48,54),'Watermelon':(56,42,36),'Sunflower':(92,86,88),'WaterSpinach':(112,84,58),'Strawberry':(226,188,110),'Pumpkin':(246,236,206),'Corn':(250,190,60),'Tomato':(232,204,140),'BellPepper':(240,222,170),'Beetroot':(150,112,74),'Carrot':(168,128,78),'Lettuce':(226,214,186),'Grape':(150,98,58),'PassionFruit':(50,40,38)}
def seed(m,name):
    mound(m)
    if name in('Tulip','Lily'): bulb(m,(0,.085,0),.075); return
    if name=='Potato': tuber(m,(-.05,.07,-.02),.13,(1,.2,.3)); tuber(m,(.08,.065,.03),.11,(1,.1,-.5)); return
    if name=='Garlic': [blob(m,p,(math.sin(a)*.3,1,-math.cos(a)*.3),.085,.026,lambda v:math.sin(math.pi*min(1,v*.85+.12))**.8,(250,240,228),7,6,kind=FRUIT,extra=5) for p,a in ring(m,3,.06,.045)]; return
    if name=='SweetPotato': yam(m,(0,.075,0),.19,(1,.15,.2)); return
    if name=='Pineapple': crown(m,V(0,.06,0),V(0,1,0),12,.13); return
    for p,a in ring(m,5,.075,.056,wob=.3): c=V(*SEEDC.get(name,(232,208,156))); blob(m,p,(math.sin(a*3),.35,math.cos(a*3)),.05,.0165,BALL,lambda v:mix(c,c*1.15,v).clip(0,255),7,5,kind=FRUIT,extra=4,ao=1.)
SPR={'Beetroot':((104,110,60),(160,186,96)),'Garlic':((88,140,80),(160,198,116)),'Corn':((72,132,48),(150,196,84)),'Pineapple':((74,126,78),(156,190,120)),'Lily':((66,124,56),(146,192,94)),'Lettuce':((110,174,58),(190,224,104)),'Strawberry':((66,128,48),(142,190,82)),'Pumpkin':((74,134,52),(154,198,92)),'Broccoli':((84,132,80),(150,188,122)),'Cauliflower':((84,132,80),(150,188,122)),'Lavender':((104,134,98),(168,190,148)),'Moonflower':((58,112,62),(128,174,96)),'Onion':((100,154,76),(150,196,100)),'Tulip':((78,134,82),(150,190,122))}
def sprout(m,name):
    low,high=SPR.get(name,((84,142,52),(164,208,92))); mound(m)
    if name in('Rice','Wheat','Onion','Garlic'): tussock(m,13,.26,.02,low,high,.3); return
    if name=='Corn':
        for x,z,k in((0,-.03,1.2),(-.15,.05,.85),(.15,.06,.9)): [leaf(m,(x,.03,z),unit((math.sin(i*2.5)*.4,1,-math.cos(i*2.5)*.4)),.25*k,.036*k,'blade',low,high,bend=60,fold=.5,veins=0,rows=6,cols=1,kind=GRASS) for i in range(4)]
        return
    if name=='Pineapple': crown(m,V(0,.04,0),V(0,1,0),13,.24,low,high); return
    if name=='Lily':
        for x,z,k in((0,-.03,1.2),(-.13,.05,.9),(.13,.05,.9)): stemup(m,(x,.03,z),(x,.03+.15*k,z),.012,.009,(130,174,84)); [leaf(m,(x,.05+.016*i*k,z),V(math.sin(i*2.4)*.8,.7,-math.cos(i*2.4)*.8),.1*k,.03*k,'lance',low,high,bend=35,fold=.3,veins=0,rows=4,cols=1,kind=GRASS) for i in range(8)]
        return
    if name=='Tulip':
        for i in range(3): leaf(m,(0,.04,0),unit((math.sin(i*2.1)*.35,1,-math.cos(i*2.1)*.35)),.3-.04*i,.075,'oval',low,high,bend=14,fold=.5,veins=0,rows=6,cols=1,kind=GRASS)
        return
    for x,z,k in ((0,-.03,1.5),(-.12,.03,1.0),(.115,.045,1.1)):
        h=.13*k; b=V(x,.035,z); stemup(m,b,b+V(0,h,0),.0095*k,.0075*k,(150,188,104),(150,194,96),bow=.008); t=m.r.uniform(-25,25)
        for a in (90,-90): r=math.radians(a+t); leaf(m,b+V(0,h,0),V(math.sin(r),.42,-math.cos(r)*.8-.15),.125*k,.082*k,'broad',low,high,bend=38,veins=4,fold=.1,rows=5)
        for a in (0,180): r=math.radians(a+t); leaf(m,b+V(0,h,0),V(math.sin(r)*.6,1.,-math.cos(r)*.6),.075*k,.04*k,'oval',mix(low,high,.4),mix(high,(220,236,150),.3),bend=20,veins=4,rows=4)

# --- what is picked, lying with its best side to -Z / up ------------------------------------------------------------------
def stemmed(m,draw,R,L,n=1,leafs=((62,112,52),(140,180,90)),shape='oval',W=.07,sc=STEMG):
    """Cut flowers, heads looking at the camera."""
    for i in range(n): x=(i-(n-1)/2)*R*1.5; h=V(x,L-abs(x)*.5,-.02*i); stemup(m,(x*.12,0,0),h,.0125,.01,sc); [leaf(m,mix(V(x*.12,0,0),h,t),unit((e,.7,-.2)),.17,W,shape,*leafs,bend=35,rows=5,veins=5) for t,e in((.38,-1),(.56,1))]; draw(m,h,unit((x*1.2,.35,-1)),R)
def picked(m,name):
    A=(1,.12,0)
    if name in('Blackberry','Raspberry'): c=((52,24,66),(112,66,128)) if name=='Blackberry' else ((206,26,54),(246,104,116)); [bramble(m,p,.1,*c,axis=x) for p,x in(((-.11,.12,0),(-.15,-1,-.2)),((.12,.11,.02),(.2,-1,-.2)),((.02,.1,-.17),(.1,-1,-.5)))]
    elif name=='Blueberry': [blueb(m,p,r,(x,.7,-.7)) for p,r,x in(((-.12,.11,0),.11,-.2),((.11,.105,.02),.105,.3),((.0,.095,-.17),.095,0),((.02,.25,-.03),.09,.1))]; leaf(m,(.02,.2,.08),(.8,.5,.3),.22,.11,'oval',(62,116,58),(140,184,92),rows=6)
    elif name=='Broccoli': tube(m,[(0,0,0),(0,.3,0)],.07,.1,(168,196,118),(150,184,96),sides=9,cap=True); florets(m,(0,.36,0),.22,(58,108,50),(120,164,82),n=54)
    elif name=='Cauliflower': florets(m,(0,.22,0),.22,(222,208,168),(255,250,230),n=54); rosette(m,9,.34,.2,(104,150,92),(176,206,142),(.5,.9),bend=-35,r0=.1,y=.03,wave=.04)
    elif name=='Cabbage': cabbagehead(m,(0,.27,0),.27); rosette(m,5,.34,.32,(92,142,70),(164,204,112),(.5,.8),bend=-30,r0=.1,y=.02,wave=.04)
    elif name=='ChiliPepper': [chili(m,p,.4,axis=x,r=.048) for p,x in(((-.2,.08,.05),(1,-.05,-.25)),((-.17,.06,-.1),(1,0,.15)),((-.12,.16,-.02),(1,-.15,-.05)))]
    elif name=='Cucumber': cuke(m,(-.24,.09,0),.5,axis=A,r=.08); cuke(m,(-.2,.08,-.16),.46,axis=(1,.05,-.1),r=.075)
    elif name=='Zucchini': squash(m,(-.24,.1,0),.52,axis=A); squash(m,(-.2,.09,-.17),.46,axis=(1,.04,-.12))
    elif name=='Eggplant': aubergine(m,(-.22,.13,0),.48,axis=(1,-.02,-.1))
    elif name=='GreenBean': [bean(m,(-.2+.01*i,.05+.03*(i%3),.1-.045*i),.42,axis=(1,.03*(i%2),m.r.uniform(-.15,.15))) for i in range(6)]
    elif name=='Pea': [bean(m,(-.19,.06+.05*(i%2),.1-.1*i),.38,axis=(1,.05,m.r.uniform(-.2,.2)),col=(150,204,62),light=(214,242,120),plump=1) for i in range(3)]
    elif name=='Kiwi': kiwi(m,(-.13,.1,.03),.095,axis=A); kiwi(m,(-.02,.09,-.17),.088,axis=(1,.05,.3))
    elif name=='Melon': melon(m,(0,.2,0),.2,NET)
    elif name=='Watermelon': melon(m,(0,.2,0),.2,STRIPE)
    elif name=='Strawberry': [strawb(m,p,L,axis=x) for p,L,x in(((-.13,.235,.02),.25,(-.22,-1,-.25)),((.15,.215,.03),.23,(.25,-1,-.2)),((.02,.2,-.15),.24,(.08,-1,-.5)))]
    elif name=='Pumpkin': pumpkin(m,(0,.17,0),.225,top=(.08,1,-.2)); [palm(m,(x,.27,.03),unit((x*2,.9,-.7)),(x,-.25,-.3),.13,LOBED(5,.36,.5),(62,118,46),(146,188,86),lobes=5) for x in(-.13,)]
    elif name=='Carrot': [(carrotr(m,V(x,.33-abs(x)*.3,.02-.05*i),.36,axis=(-x*.5+.04,-1,-.12)),[fern(m,V(x,.325-abs(x)*.3,.02-.05*i),unit((x*1.6+math.sin(k*2.4)*.4,1,-math.cos(k*2.4)*.3)),.24,(62,126,42),(142,194,78),n=5) for k in range(4)]) for i,x in enumerate((-.13,.13,0))]
    elif name=='Potato': tuber(m,(-.13,.12,.06),.29,(1,.15,.2)); tuber(m,(.14,.11,.03),.26,(1,-.1,-.5)); tuber(m,(0,.1,-.15),.27,(1,.05,.1))
    elif name=='SweetPotato': yam(m,(-.02,.11,.08),.44,(1,.1,.15)); yam(m,(.02,.1,-.12),.42,(1,-.08,-.25))
    elif name=='Beetroot': beet(m,(0,.3,0),.18,True); [leaf(m,(0,.5,0),unit((math.sin(i*1.26)*.65,1,-math.cos(i*1.26)*.35)),.24,.13,'spoon',*BEETL,bend=36,wave=.06,rows=6,stalk=.1,stalkc=(196,36,84)) for i in range(5)]
    elif name=='Garlic': garlicb(m,(-.06,.17,.03),.19); [blob(m,p,x,.17,.055,lambda v:math.sin(math.pi*min(1,v*.86+.11))**.8,lambda v:mix((240,214,210),(255,250,240),v),9,8,kind=FRUIT,extra=5,bow=.1) for p,x in(((.13,.06,-.14),(.6,.5,-.3)),((.02,.055,-.2),(1,.15,-.1)))]
    elif name=='Lettuce': [rosette(m,*q,shape='broad',veins=7,wave=.17,r0=.03,rows=10,stalkc=(214,230,170)) for q in((14,.34,.33,(92,158,48),(188,222,98),(.35,1.1)),)]; rosette(m,11,.26,.27,(150,200,76),(222,240,146),(.8,1.45),shape='broad',veins=7,wave=.17,bend=-26,y=.1,rows=10,curl=.28,stalkc=(214,230,170))
    elif name=='Tomato': tomatof(m,(-.13,.13,.03),.15); tomatof(m,(.15,.12,.02),.14); tomatof(m,(.01,.11,-.18),.135)
    elif name=='BellPepper': bellp(m,(-.13,.33,.03),.33,(-.12,-1,-.12)); bellp(m,(.14,.31,-.03),.31,(.12,-1,-.2),(242,158,16),(255,208,66))
    elif name=='Corn': cob(m,(-.06,.07,.02),.44,(-.25,1,-.15),fine=True); cob(m,(.08,.06,-.06),.41,(.3,1,-.2),fine=True)
    elif name=='Pineapple': pineapplef(m,(0,.02,0),.36,(.05,1,-.15),1.,22)
    elif name=='Grape': bunch(m,(0,.42,0),.42); palm(m,(-.1,.45,.0),unit((-.5,.5,-.8)),(-.5,-.5,-.2),.14,LOBED(5,.28,.45),(70,118,46),(154,186,86),lobes=5)
    elif name=='PassionFruit':
        passionf(m,(-.14,.14,.03),.135); passionf(m,(.13,.13,.05),.125); blob(m,(.02,.1,-.2),unit((.05,.75,-.7)),.13,.13,lambda v:math.sqrt(max(0,1-(1-v)**2)),(110,42,92),13,7); n=unit((.05,.75,-.7)); c=V(.02,.1,-.2)+n*.128; blob(m,c-n*.004,n,.012,.128,lambda v:1-.12*v,(250,236,214),16,2,kind=STEM); blob(m,c+n*.004,n,.02,.1,BALL,(244,150,24),12,4); f,a,b=frame(n); [blob(m,c+n*.018+a*math.cos(q*G)*.085*math.sqrt(q/14)+b*math.sin(q*G)*.085*math.sqrt(q/14)+n*.004,a*math.cos(q*G)+b*math.sin(q*G),.034,.0125,BALL,(44,34,30),6,4) for q in range(14)]
    elif name=='Lily': stemmed(m,lilyf,.17,.38,2,shape='lance',W=.05)
    elif name=='Onion': bulb(m,(0,.17,0),.2); [tube(m,[(0,.42,0),(.02*i-.02,.47,0),(.05*i-.05,.53,-.01)],.02,.008,(206,178,112),(190,150,90),sides=5,ao=1.) for i in range(3)]
    elif name=='Radish': turnip(m,(0,.27,0),.17,True); [leaf(m,(0,.43,0),unit((math.sin(i*1.26)*.6,1,-math.cos(i*1.26)*.35)),.3,.12,'spoon',(84,138,54),(158,198,92),bend=36,teeth=5,wave=.05,rows=6,stalk=.05,stalkc=(196,120,120)) for i in range(5)]
    elif name=='Rice': [panicle(m,[(-.06+.02*i,0,0),(-.05+.03*i,.22,0),((i-3)*.05,.4,-.02),((i-3)*.085,.48,-.05),((i-3)*.115,.42,-.08)],(236,174,56),(255,220,116),.02) for i in range(7)]; tube(m,[(0,.1,0),(0,.14,0)],.055,.055,(176,120,62),sides=8,kind=WOOD)
    elif name=='Wheat': [(stemup(m,(0,0,0),(x,.34-abs(x)*.4,-.01*i),.008,.006,(200,166,80),(222,184,96)),ear(m,(x,.34-abs(x)*.4,-.01*i),unit((x*2,1,-.1)),.19,.027,(232,170,62),(255,222,128))) for i,x in enumerate((-.15,-.09,-.03,.03,.09,.15))]; tube(m,[(0,.1,0),(0,.14,0)],.04,.04,(176,120,62),sides=8,kind=WOOD)
    elif name=='Spinach': [leaf(m,((i-3)*.015,0,.01*i),unit(((i-3)*.16,1,-.12)),.34,.17,'spoon',(44,104,44),(116,172,74),bend=18,veins=6,wave=.05,stalk=.12,stalkc=(150,186,98),rows=7,up=(0,.1,-1)) for i in range(7)]; tube(m,[(0,.08,.03),(0,.11,.03)],.06,.06,(206,120,110),sides=8,kind=WOOD)
    elif name=='WaterSpinach':
        for i in range(8): x=(i-3.5)*.045; e=V(x*1.6,.34,-.01*i); stemup(m,(x*.35,0,.01*i),e,.011,.007,(138,178,96),(150,194,96)); [leaf(m,mix(V(x*.35,0,0),e,t+m.r.uniform(-.07,.05)),unit((w*m.r.uniform(.3,1.3),.9,-.4)),.2,.075,'arrow',(62,128,44),(146,196,80),bend=30,rows=4,stalk=.03,up=(0,.2,-1)) for t,w in((.6,-.7),(.78,.7),(.97,.1))]
        tube(m,[(0,.08,.03),(0,.11,.03)],.05,.05,(206,120,110),sides=8,kind=WOOD)
    elif name=='Chrysanthemum': stemmed(m,chrys,.15,.4,2)
    elif name=='Dahlia': stemmed(m,dahlia,.16,.4,2)
    elif name=='Marigold': stemmed(m,marigold,.13,.36,3)
    elif name=='Daisy': stemmed(m,daisy,.12,.4,3)
    elif name=='Hibiscus': stemmed(m,hib,.2,.34,1,leafs=((54,106,48),(128,176,78)),shape='heart',W=.14)
    elif name=='Rose': stemmed(m,rose,.14,.42,2,leafs=((50,98,46),(122,164,76)),W=.1)
    elif name=='Jasmine': stemmed(m,lambda m,h,n,R:[star(m,h+V(math.cos(k*1.26)*.075,math.sin(k*1.26)*.07,-.02),jit(m,n,.18),.075) for k in range(5)]+[star(m,h+V(0,0,-.05),n,.075)],.16,.34,1,leafs=((48,102,54),(118,168,84)),W=.1)
    elif name=='Moonflower': stemmed(m,lambda m,h,n,R:trumpet(m,h+n*R*.68,n,R),.2,.34,1,leafs=((48,102,58),(122,168,94)),shape='heart',W=.16)
    elif name=='Sunflower': stemmed(m,sunhead,.2,.4,1,shape='heart',W=.15)
    elif name=='Tulip': [(stemup(m,(x*.2,0,0),(x,.34-abs(x)*.3,-.01),.012,.01,(110,158,84)),tulipf(m,(x,.34-abs(x)*.3,-.01),unit((x*1.2,1,-.35)),.075,.17,*TUL[0],open=9),leaf(m,(x*.3,.02,0),unit((x*2+.1,1,-.2)),.28,.06,'oval',(78,134,82),(150,190,122),bend=20,fold=.4,kind=GRASS,veins=0)) for x in(-.13,0,.13)]
    elif name=='Lavender': [(stemup(m,(x*.15,0,0),(x,.3-abs(x)*.3,-.008*i),.005,.004,(112,142,92)),spike(m,(x,.29-abs(x)*.3,-.008*i),unit((x*1.5,1,-.1)),.19,.033,(124,88,190),(190,160,236))) for i,x in enumerate((-.16,-.11,-.06,0,.06,.11,.16))]; tube(m,[(0,.1,0),(0,.14,0)],.035,.035,(196,160,110),sides=8,kind=WOOD)
    elif name=='Orchid': t=tube(m,[(-.08,0,0),(-.03,.2,0),(.08,.36,0),(.22,.4,-.03)],.011,.007,(96,128,62),(140,110,110),smoothen=10); [orchid(m,p,jit(m,(0,.35,-1),.08),.115*q) for p,q in((V(-.06,.14,-.03),1),(V(.0,.28,-.04),.95),(V(.12,.36,-.05),.88))]; [blob(m,p,(.4,.5,-.5),.055,.022,BALL,(196,160,180),7,5,kind=PETAL) for p in(V(.2,.38,-.03),V(.24,.38,-.05))]

def save(path,ms):
    with open(path,'wb') as f:
        f.write(struct.pack('<i',len(ms)))
        for m in ms:
            p,n,c,u,k,t=done(m); f.write(struct.pack('<ii',len(p),len(t))); f.write(p.astype('<f4').tobytes()); f.write(n.astype('<f4').tobytes()); q=c.copy(); q[:,3]*=255; f.write(q.clip(0,255).round().astype('u1').tobytes()); f.write(u.astype('<f4').tobytes()); f.write(k.astype('<f4').tobytes()); f.write(t.astype('<i4').tobytes())
    return [len(x) for x in [np.vstack(m.t) for m in ms]]
FIT={'Pumpkin':.82,'Watermelon':.86}
def inplot(m,name):
    """One plant, one plot: leaves that reach over the edge are bent back, the big gourds are made smaller."""
    k=FIT.get(name,1)
    for p in m.p:
        p*=k
        for a in(0,2): x=np.abs(p[:,a]); o=x>.4; p[o,a]=np.sign(p[o,a])*(.4+.1*(1-np.exp(-(x[o]-.4)/.1)))
if __name__=='__main__':
    out=sys.argv[1]; names=sys.argv[2:] or list(PL); os.makedirs(out,exist_ok=True)
    for i,name in enumerate(PL):
        if name not in names: continue
        line=name
        for s,st in enumerate(('Seed','Sprout','Young','Flowering','Ready','Harvest')):
            ms=[]
            for q in (1,.5):
                m=M(1.55 if s==5 and q==1 else q,7*i+3); (seed(m,name) if s==0 else sprout(m,name) if s==1 else picked(m,name) if s==5 else PL[name](m,s)); ms.append(m); s in(2,3,4) and inplot(m,name)
            n=save(f'{out}/{name}_{st}.tanam',ms); line+=f'  {st} {n[0]}/{n[1]}'
        print(line,flush=True)
