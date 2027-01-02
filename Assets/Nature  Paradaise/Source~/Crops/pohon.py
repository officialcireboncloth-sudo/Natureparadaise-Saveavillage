# Fruit trees in the same look as the field plants: peach, papaya, dragon fruit. python pohon.py OUT [names]
from tanaman import *
BARK,BARKL=(104,70,44),(150,108,70)
def trunk(m,pts,r0,r1,roots=5,c=BARK,c2=BARKL,sides=10,low=1.,cap=False):
    tube(m,pts,r0,r1,c,c2,sides=sides,kind=WOOD,smoothen=9,ao=.95,cap=cap)
    for i in range(roots): a=i*2*math.pi/roots+.4; d=V(math.sin(a),0,-math.cos(a)); tube(m,[V(0,r0*1.9*low,0)+d*r0*(.35 if low==1 else .6),d*r0*1.25+V(0,r0*.55*low,0),d*r0*(2.3 if low==1 else 1.75)+V(0,-.03,0)],r0*.5,r0*.16,c,c2,sides=6,kind=WOOD,ao=.9)
@detail
def peachf(m,c,r,ripe=1.,axis=(0,-1,0),face=F,rings=10):
    """Cleft on the side that is seen, red cheek."""
    a=unit(axis); c=np.asarray(c,float); blob(m,c,a,r*1.95,r,lambda v:max(0,1-(2*v-1)**2)**.47*(1-.06*v),mix((158,186,84),(250,176,74),ripe),16,rings,ao=1.,extra=0)
    f=unit(np.asarray(face,float)-a*(np.asarray(face,float)@a)); s=np.cross(a,f); P=m.p[-1]; mid=c+a*r*.95; x=(P-mid)/r; h=x@s; w=x@f; P-=np.outer(np.exp(-(h/.16)**2)*(w>0)*.085*r,f); k=np.clip(.5+.62*(x@unit(s*.8+f*.5-a*.1)),0,1)**1.2*ripe; C=m.c[-1]; C[:,:3]=C[:,:3]*(1-k[:,None])+np.array([226,62,54.])*k[:,None]; C[:,:3]*=(1-.2*np.exp(-(h/.12)**2)*(w>0))[:,None]; tube(m,[c+a*r*.1,c-a*r*.22],r*.08,r*.07,(112,80,48),sides=5,ao=1.)
def canopy(m,cl,n,lf):
    for c,rx,ry in cl: dome(m,c,rx,ry,int(n*rx*ry*(1 if m.q>.7 else .62)),lf,low=-.6,sink=.66,heart=(84,128,50))
def lance(m,L,W,low,high,bend=62): return lambda p,d,i:leaf(m,p,unit(d*V(1,.7,1)+V(0,.1,0)+m.r.normal(0,.16,3)),L*m.r.uniform(.82,1.12)*(1 if m.q>.7 else 1.25),W*(1 if m.q>.7 else 1.35),'lance',V(*low)+m.r.uniform(-9,9),V(*high)+m.r.uniform(-10,10),bend=bend,fold=.28,veins=7,rows=5,cols=1)
def peach(m,s):
    low,high=(44,94,34),(112,162,58)
    if s==2:
        top=V(.02,1.28,0); tube(m,[(0,0,0),(.02,.6,0),top],.05,.018,BARK,BARKL,sides=8,kind=WOOD,smoothen=6); lf=lance(m,.34,.1,low,high,48)
        for i in range(8): t=.3+.66*i/8; a=math.radians(G*i); p=V(.02,1.28*t,0); e=p+V(math.sin(a),.55,-math.cos(a))*.34*(1.2-t*.7); tube(m,[p,mix(p,e,.5)+V(0,-.02,0),e],.017,.008,BARK,(128,150,76),sides=5,kind=WOOD); [lf(mix(p,e,q),unit((e-p)+m.r.normal(0,.2,3)),0) for q in(.45,.65,.85,1,1,1)]
        [lf(top,(math.sin(i),.8,-math.cos(i)),0) for i in range(6)]; return
    g=.86 if s==3 else 1; trunk(m,[(0,0,0),(.03*g,.38*g,0),(0,.82*g,0)],.17*g,.125*g)
    cl=[(V(0,1.98*g,.05),.78*g,.68*g),(V(-.72*g,1.5*g,-.05),.7*g,.58*g),(V(.74*g,1.52*g,-.02),.7*g,.58*g),(V(.05,1.5*g,.62*g),.72*g,.6*g),(V(.02,1.42*g,-.5*g),.66*g,.5*g)]
    for c,_,_ in cl: tube(m,[V(0,.7*g,0),c*V(.5,.72,.5)+V(0,.06,0),c],.085*g,.03,BARK,BARKL,sides=7,kind=WOOD,smoothen=6)
    canopy(m,cl,400 if s==4 else 350,lance(m,.37*g,.135*g,low,high))
    R=.175 if s==4 else .085
    def put(deg,y,c0): # where the crown ends, seen from its middle at that height
        a=math.radians(deg); d=V(math.sin(a),0,-math.cos(a)); best=0
        for c,rx,ry in cl:
            q=1-((y*g-c[1])/ry)**2
            if q<=.05: continue
            r=rx*math.sqrt(q); o=V(c[0],0,c[2]); k=o@d; h=r*r-(o@o-k*k)
            if h>0: best=max(best,k+math.sqrt(h))
        if best>.2: peachf(m,d*(best-.02)+V(0,y*g+R*.95,0),R,1. if s==4 else .12,face=unit(d+V(0,.2,-.5)))
    for deg,y in((-62,1.42),(-38,1.78),(-20,1.36),(-4,1.98),(8,1.58),(26,1.24),(34,1.86),(56,1.5),(-44,1.18),(-10,1.08),(70,1.72),(-78,1.7),(100,1.35),(135,1.6),(170,1.3),(205,1.7),(240,1.4)): put(deg,y,cl)
def papleaf(m,b,d,L,R,low=(46,102,38),high=(116,168,64)):
    d=unit(d); e=b+d*L-V(0,L*.1,0); tube(m,[b,b+d*L*.55+V(0,L*.05,0),e],R*.05,R*.032,(150,180,92),(170,196,104),sides=5,smoothen=5); h=unit((d[0],0,d[2])); palm(m,e,unit(V(0,1,0)+h*.5+V(0,0,-.25)),unit(h-V(0,.35,0)),R,LOBED(7,.62,.5),V(*low)+m.r.uniform(-8,8),V(*high)+m.r.uniform(-8,8),cup=.06,lobes=7,droop=.3)
@detail
def papayaf(m,c,L,ripe=1.,axis=(0,-1,0)):
    a=unit(axis); c=np.asarray(c,float); blob(m,c,a,L,L*.27,lambda v:max(0,math.sin(math.pi*min(1,v*.93+.07)**1.12))**.62,lambda v:mix(mix((86,138,54),(126,168,66),v),mix((222,170,48),(252,150,40),smooth(.1,.8,v)),ripe),14,11,ao=1.,bump=lambda v,t:.035*np.cos(t*5)); ball(m,c+a*L*.995,L*.022,(96,70,40),5,3); tube(m,[c+a*L*.03,c-a*L*.1],L*.045,L*.04,(120,150,72),sides=5,ao=1.)
def papaya(m,s):
    gray,grayl=(126,112,84),(172,160,118)
    if s==2:
        tube(m,[(0,0,0),(.015,.4,0),(0,.82,0)],.06,.042,gray,(140,168,92),sides=8,kind=STEM,smoothen=5); [papleaf(m,V(0,.8-.03*i,0),(math.sin(math.radians(G*i)),.95-.1*i,-math.cos(math.radians(G*i))),.38,.27) for i in range(8)]; return
    g=.84 if s==3 else 1; H=1.95*g; P=tube(m,[(0,0,0),(.04,H*.3,0),(-.02,H*.65,.0),(0,H,0)],.15*g,.095*g,gray,grayl,sides=11,kind=STEM,smoothen=10,ao=.95)
    for i in range(1,13): y=H*i/14; r=(.15-.055*i/14)*g; k=mix(P[min(len(P)-1,int(y/H*(len(P)-1)))],P[min(len(P)-1,int(y/H*(len(P)-1))+1)],y/H*(len(P)-1)%1); a=i*2.3; blob(m,k+V(math.sin(a)*r*.95,-.02,-math.cos(a)*r*.95),(0,1,0),.05,.05,BALL,mix(gray,(70,60,44),.45),7,4,kind=STEM,flat=.5,ao=.9)
    for i in range(18 if s==4 else 14): a=math.radians(G*i); t=i/18; t=max(t,.62) if math.cos(a)>.35 else t; papleaf(m,V(0,H-.03-.1*(1-t),0),(math.sin(a),.12+1.15*t,-math.cos(a)),(.84-.3*t)*g,(.5-.13*t)*g)
    ball(m,(0,H+.02,0),.075,(160,190,96),7,5,kind=STEM)
    n=15 if s==4 else 10; L=.46 if s==4 else .26
    for i in range(n): row=i%3; a=i*2*math.pi/n*1.0; d=V(math.sin(a),0,-math.cos(a)); papayaf(m,V(0,H-(.16+.2*row)*g,0)+d*(.17+.055*row),L*m.r.uniform(.9,1.06),(1. if row==2 else .75 if row==1 else .25) if s==4 else 0.,axis=d*.22+V(0,-1,0))
def cactus(m,pts,w,low=(58,118,54),high=(122,172,84),tip=True):
    """Three winged arms with small thorns on the edge."""
    pts=np.asarray(pts,float); n=m.seg(13,6); t=np.linspace(0,len(pts)-1,n); i=np.clip(t.astype(int),0,len(pts)-2); f=(t-i)[:,None]; q=np.vstack([2*pts[0]-pts[1],pts,2*pts[-1]-pts[-2]]); a,b,c,d=q[i],q[i+1],q[i+2],q[i+3]; P0=.5*(2*b+(c-a)*f+(2*a-5*b+4*c-d)*f*f+(3*b-a-3*c+d)*f**3); k=13 if m.q>.7 else 10; ang=np.linspace(0,2*np.pi,k); w3=np.abs(np.cos(1.5*ang)) if k==13 else np.abs(np.cos(1.5*ang)); P=np.zeros((n,k,3)); C=np.zeros_like(P); UV=np.zeros((n,k,2)); side=None; D=[]
    for j in range(n):
        d=unit(P0[min(j+1,n-1)]-P0[max(j-1,0)]); side=unit(side-d*(side@d)) if side is not None else frame(d)[1]; u=np.cross(d,side); v=j/(n-1); r=w*(.3+.7*w3**1.5)*(1+.07*(j%2))*min(1,.55+v*4)*math.sqrt(max(.02,1-max(0,(v-.86)/.14)**2)); P[j]=P0[j]+np.outer(np.cos(ang)*r,side)+np.outer(np.sin(ang)*r,u); C[j]=np.array([mix(low,high,x**1.5*.85+.1*v) for x in w3]); UV[j]=np.stack([ang/np.pi-1,np.full(k,v*4)],1); D.append((side,u))
    m.grid(P,C,UV,STEM,1,wrap=False,centre=None,out=np.stack([P[j]-P0[j] for j in range(n)]),ao=.96)
    if m.q>.7:
        for j in range(1,n-1,2):
            for e in(0,2,4): x=unit(P[j,min(k-1,e*2)]-P0[j]); ball(m,P[j,min(k-1,e*2)],w*.07,(206,196,150),4,3)
    return P0
@detail
def dragonf(m,c,L,axis=(0,-1,0),ripe=1.):
    a=unit(axis); c=np.asarray(c,float); R=L*.37; col,light=mix((112,164,70),(206,26,96),ripe),mix((158,196,98),(248,84,140),ripe); blob(m,c,a,L,R,lambda v:max(0,1-(2*v-1)**2)**.47,lambda v:mix(light,col,v),13,10,ao=1.); _,s,_=frame(a)
    for i in range(20 if m.q>.7 else 11):
        N=20 if m.q>.7 else 11; v=.12+.82*i/(N-1); r=turn(s,a,G*i); p=c+a*L*v+r*R*max(0,1-(2*v-1)**2)**.47*.93; leaf(m,p,unit(a*(.75+v)+r*.55),L*(.26+.16*v),L*.17,'lance',col,mix((140,186,76),(176,206,92),v),bend=-26,fold=.25,veins=0,rows=4,cols=1,kind=PETAL,up=r,ao=1.)
def dragon(m,s):
    if s==2:
        bar(m,(0,-.04,.05),(0,1.3,.05),.045); cactus(m,[(0,0,-.03),(.05,.45,-.05),(-.03,.85,-.04),(.02,1.18,-.02)],.075); cactus(m,[(-.02,.7,-.04),(-.2,.9,-.08),(-.24,1.12,-.1)],.06); cactus(m,[(.02,.85,-.04),(.2,1.0,-.08),(.25,1.2,-.1)],.055); return
    g=.9 if s==3 else 1; H=1.72*g; tube(m,[(0,-.05,0),(0,H,0)],.095,.085,WOODC,WOODL,sides=10,kind=WOOD,ao=.95)
    for q in(0,1): a=V(1,0,0) if q else V(0,0,1); bar(m,a*-.48+V(0,H-.06-.07*q,0),a*.48+V(0,H-.06-.07*q,0),.035)
    R=.48; n=12; [bar(m,V(math.sin(i*2*math.pi/n)*R,H,-math.cos(i*2*math.pi/n)*R),V(math.sin((i+1.08)*2*math.pi/n)*R,H+.005,-math.cos((i+1.08)*2*math.pi/n)*R),.032) for i in range(n)]
    for i in range(4): a=i*math.pi/2+.5; d=V(math.sin(a),0,-math.cos(a)); cactus(m,[d*.13,d*.15+V(0,H*.35,0),d*.125+V(0,H*.7,0),d*.2+V(0,H+.03,0)],.082)
    N=17 if s==4 else 13; tips=[]
    for i in range(N): a=math.radians(G*i); d=V(math.sin(a),0,-math.cos(a)); k=m.r.uniform(.85,1.12); up=(.34 if i%3 else .5)*g; drop=(.72 if i%3 else .34)*k*g; out=(.98 if i%3 else .8)*g; cactus(m,[d*.12+V(0,H-.02,0),d*.42+V(0,H+up*.8,0),d*out*.8+V(0,H+up*.62,0),d*out+V(0,H-drop*.35,0),d*out*1.0+V(0,H-drop,0)],.088); tips.append((d*out+V(0,H-drop,0),d*out*.86+V(0,H+up*.6,0),d))
    L=.34 if s==4 else .17
    for i,(t,top,d) in enumerate(tips):
        if d[2]<.55 or i%2: dragonf(m,t+V(0,.05,0),L*m.r.uniform(.92,1.06),d*.25+V(0,-1,0),1. if s==4 else 0.)
        if s==4 and i%4==1: dragonf(m,top+d*.06+V(0,.01,0),L*.85,d*.8+V(0,.35,-.35),1.)
        if s==3 and i%3==1: p=top+V(0,.05,0); petals(m,p,unit(d+V(0,.5,-.6)),12,.2,.055,(214,222,150),(255,255,246),'lance',open=52,bend=24,rows=5); ball(m,p+unit(d+V(0,.5,-.6))*.04,.045,(248,216,100),7,4,kind=SOIL,extra=1)
TREES={'Peach':peach,'Papaya':papaya,'DragonFruit':dragon}
def tseed(m,n):
    if n=='Peach': blob(m,(0,0,0),(.12,1,0),.6,.24,lambda v:math.sin(math.pi*min(1,v*.93+.06)**.85)**.75,(150,92,52),22,14,kind=SOIL,extra=1,flat=.75,bump=lambda v,t:.11*np.sin(t*7+np.sin(v*11)*1.4)); paint(m,lambda v,t:.8+.3*np.sin(t*7+np.sin(v*11)*1.4))
    elif n=='Papaya': [ball(m,p,.11,(52,44,40),9,7,bump=lambda v,t:.12*np.sin(t*5)*np.sin(v*14),axis=(.3,1,.2)) for p in((-.14,.11,0),(.13,.11,.03),(0,.11,-.2),(.0,.28,-.05))]
    else: cactus(m,[(0,-.02,0),(.03,.25,0),(-.02,.56,0)],.13)
def tsprout(m,n):
    if n=='DragonFruit': cactus(m,[(0,0,0),(.05,.4,0),(-.02,.78,0)],.12); cactus(m,[(.02,.35,0),(.25,.6,-.02),(.3,.85,-.02)],.09); bar(m,(.0,0,.13),(0,1.1,.13),.04); return
    stemup(m,(0,0,0),(0,.66,0),.045,.035,(120,168,76),(150,194,96)); L=((84,142,52),(164,208,92))
    for a in(80,-80): r=math.radians(a); leaf(m,(0,.64,0),V(math.sin(r),.45,-math.cos(r)*.7),.62,.34,'oval',*L,bend=34,veins=6,fold=.14,rows=7)
    if n=='Papaya': [papleaf(m,V(0,.66,0),(math.sin(a),1.3,-math.cos(a)),.3,.24) for a in(0,2.2,4.1)]
    else: [leaf(m,(0,.66,0),V(math.sin(a)*.6,1,-math.cos(a)*.6),.4,.13,'lance',*L,bend=26,veins=6,rows=5) for a in(0,2.1,4.2)]
def rings(m,y,r,c=(214,172,112),d=(168,120,70)): 
    for k in range(5): blob(m,(0,y+.002*k,0),(0,1,0),.006,r*(1-.2*k),lambda v:1-.05*v,d if k%2 else c,16,2,kind=WOOD,ao=1.)
def tstump(m,n):
    if n=='DragonFruit': tube(m,[(0,-.04,0),(0,.4,0)],.14,.13,WOODC,WOODL,sides=10,kind=WOOD,cap=True,ao=.95); rings(m,.4,.125); [cactus(m,[(x,0,z),(x*1.1,.14,z*1.1),(x*1.2,.26,z*1.2)],.1) for x,z in((.2,-.1),(-.17,-.16),(.02,.22))]; return
    c=(BARK,BARKL) if n=='Peach' else ((126,112,84),(172,160,118)); R=.3 if n=='Peach' else .24; trunk(m,[(0,-.03,0),(0,.2,0),(.01,.42,0)],R,R*.86,6 if n=='Peach' else 4,*c,sides=14,low=.5,cap=True); rings(m,.42,R*.86,*(((214,172,112),(168,120,70)) if n=='Peach' else ((228,222,184),(190,184,140))))
def half(m,c,n,R,L,skin,rim,flesh,long=None,drawn=None):
    """Cut open, the face toward n; long = direction of the longer side."""
    n=unit(n); lg=unit(np.asarray(long,float)-n*(np.asarray(long,float)@n)); s=np.cross(n,lg); c=np.asarray(c,float); k=m.seg(18,10); t=np.linspace(0,2*np.pi,k+1); shape=np.outer(np.cos(t)*R,s)+np.outer(np.sin(t)*L,lg)
    for rows,col,dep in(([(1,0),(.97,-.35),(.8,-.68),(.45,-.92),(0,-1)],skin,None),([(1,0),(.93,.012),(.9,.014)],rim,1),([(.9,.014),(.5,.03),(0,.03)],flesh,1)):
        P=np.array([c+shape*a+n*R*b for a,b in rows]); C=np.array([np.tile(mix(col[0],col[1],i/(len(rows)-1)),(k+1,1)) for i in range(len(rows))]); N=np.tile(n,(len(rows),k+1,1)) if dep else None; m.grid(P,C,np.stack([np.broadcast_to(t/np.pi-1,(len(rows),k+1)),np.broadcast_to(np.linspace(0,1,len(rows))[:,None],(len(rows),k+1))],2),FRUIT if dep is None else STEM,0,N=N,centre=c,ao=1.)
    return n,s,lg
def tpicked(m,n):
    f=unit((0,.72,-.7))
    if n=='Peach':
        peachf(m,(-.11,.37,.03),.19,face=(.15,.3,-1)); leaf(m,(-.1,.38,.02),(.8,.35,-.1),.26,.1,'lance',(64,120,46),(150,196,80),bend=34,rows=6,veins=7); nn,s,l=half(m,(.15,.13,-.13),f+V(.1,0,0),.165,.17,((250,170,70),(232,84,60)),((236,96,64),(252,190,84)),((255,214,104),(226,90,54)),(0,1,0)); c=V(.15,.13,-.13); blob(m,c-l*.085-nn*.01,l,.17,.06,lambda v:math.sin(math.pi*min(1,v*.93+.06)**.85)**.75,(140,84,48),12,9,kind=SOIL,extra=1,bump=lambda v,t:.1*np.sin(t*6+v*6))
    elif n=='Papaya':
        papayaf(m,(-.27,.16,.1),.56,1.,(1,-.05,-.1)); nn,s,l=half(m,(.0,.11,-.14),f,.13,.26,((240,160,46),(226,168,56)),((244,190,84),(250,150,60)),((250,128,48),(232,88,34)),(1,.1,0)); c=V(0,.11,-.14); blob(m,c-l*.15+nn*.001,l,.3,.05,BALL,(204,74,30),12,6,flat=.3); [ball(m,c+l*x+s*y+nn*.014,.0165,(44,38,38),6,4) for x,y in[(-.11+.031*i+(.012 if i%2 else 0),(-.022,0,.022)[i%3]) for i in range(8)]+[(-.1+.03*i,(.02,-.012,.0)[i%3]) for i in range(7)]]
    else:
        dragonf(m,(-.12,.0,.03),.4,(-.1,1,-.1)); nn,s,l=half(m,(.15,.14,-.13),f,.135,.165,((214,36,104),(236,70,130)),((224,44,110),(250,150,190)),((252,248,246),(255,255,252)),(.1,1,0)); c=V(.15,.14,-.13); [ball(m,c+(s*math.cos(q*G)*.105+l*math.sin(q*G)*.13)*math.sqrt((q+.5)/46)+nn*.0045,.0055,(40,36,42),4,3) for q in range(46 if m.q>.7 else 20)]
if __name__=='__main__':
    out=sys.argv[1]; names=sys.argv[2:] or list(TREES); os.makedirs(out,exist_ok=True)
    for i,name in enumerate(TREES):
        if name not in names: continue
        line=name
        for s,st in enumerate(('Seed','Sprout','Young','FruitForming','HarvestReady','Produce','Stump')):
            ms=[]
            for q in (1,.5): m=M(1.5 if s==5 and q==1 else q,11*i+5); (tseed(m,name) if s==0 else tsprout(m,name) if s==1 else tpicked(m,name) if s==5 else tstump(m,name) if s==6 else TREES[name](m,s)); ms.append(m)
            n=save(f'{out}/T_{name}_{st}.tanam',ms); line+=f'  {st} {n[0]}/{n[1]}'
        print(line,flush=True)
