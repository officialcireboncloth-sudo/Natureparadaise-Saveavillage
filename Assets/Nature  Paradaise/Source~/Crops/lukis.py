# Paints the icons of the new plants from their pictures: painted grain, brown rim, seed bag with the fruit on it, mutation with star.
import bpy,sys,os,numpy as np
S=sys.argv[sys.argv.index('--')+1]; F=sys.argv[sys.argv.index('--')+2]; rng=np.random.default_rng(3)
L=dict(Strawberry='strawberry',Pumpkin='pumpkin',Pineapple='pineapple',Grape='grape',PassionFruit='passion_fruit',Carrot='carrot',Potato='potato',SweetPotato='sweet_potato',Lettuce='lettuce',Garlic='garlic',Tomato='tomato',BellPepper='bell_pepper',Corn='corn',Beetroot='beetroot',Lily='lily',Peach='peach',Papaya='papaya',DragonFruit='dragonfruit'); TREES=('Peach','Papaya','DragonFruit')
def load(f):
    im=bpy.data.images.load(f); im.colorspace_settings.name='Non-Color'; w,h=im.size; p=np.empty(w*h*4,np.float32); im.pixels.foreach_get(p); bpy.data.images.remove(im); return p.reshape(h,w,4)[::-1].copy()
def save(a,f):
    h,w=a.shape[:2]; o=bpy.data.images.new('o',w,h,alpha=True); o.colorspace_settings.name='Non-Color'; o.pixels.foreach_set(a[::-1].ravel().astype(np.float32)); o.filepath_raw=f; o.file_format='PNG'; o.save(); bpy.data.images.remove(o)
def blur(a,n):
    for _ in range(n): a=(a+np.roll(a,1,0)+np.roll(a,-1,0)+np.roll(a,1,1)+np.roll(a,-1,1))/5
    return a
def size(a,n): # area average after bilinear
    h,w=a.shape[:2]; k=max(1,int(round(max(h,w)/n))); q=a; 
    y=np.linspace(0,h-1,n*k); x=np.linspace(0,w-1,n*k); yi=np.clip(y.astype(int),0,h-2); xi=np.clip(x.astype(int),0,w-2); fy=(y-yi)[:,None,None]; fx=(x-xi)[None,:,None]; p=q*np.array([1,1,1,1]); p[...,:3]*=p[...,3:]; b=(p[yi][:,xi]*(1-fx)+p[yi][:,xi+1]*fx)*(1-fy)+(p[yi+1][:,xi]*(1-fx)+p[yi+1][:,xi+1]*fx)*fy; b=b.reshape(n,k,n,k,4).mean((1,3)); b[...,:3]/=np.maximum(b[...,3:],1e-4); return b
def noise(n,c): 
    g=rng.random((n//c+3,n//c+3)); y,x=np.mgrid[0:n,0:n]/c; yi,xi=y.astype(int),x.astype(int); fy,fx=y-yi,x-xi; fy=fy*fy*(3-2*fy); fx=fx*fx*(3-2*fx); return (g[yi,xi]*(1-fx)+g[yi,xi+1]*fx)*(1-fy)+(g[yi+1,xi]*(1-fx)+g[yi+1,xi+1]*fx)*fy
def over(b,t,y,x):
    h,w=t.shape[:2]; r=b[y:y+h,x:x+w]; a=t[...,3:]; r[...,:3]=t[...,:3]*a+r[...,:3]*(1-a); r[...,3:]=np.maximum(r[...,3:],a)
def painted(p,n):
    al=p[...,3]; ys,xs=np.nonzero(al>.05); c=p[ys.min():ys.max()+1,xs.min():xs.max()+1]; s=int(max(c.shape[:2])*1.1); q=np.zeros((s,s,4)); oy,ox=(s-c.shape[0])//2,(s-c.shape[1])//2; q[oy:oy+c.shape[0],ox:ox+c.shape[1]]=c; q=size(q,n)
    rgb=q[...,:3]; a=q[...,3]; g=rgb.mean(-1,keepdims=True); rgb=g+(rgb-g)*1.06; soft=np.stack([blur(rgb[...,i],3) for i in range(3)],-1); rgb=rgb+(rgb-soft)*.9 # crisper drawing
    rgb=(rgb-.5)*1.1+.5; rgb*=1+(noise(n,max(2,n//150))-.5)[...,None]*.13+(noise(n,max(6,n//22))-.5)[...,None]*.13; rgb=rgb*np.array([1.03,1,.93])
    d=np.abs(rgb-np.stack([blur(rgb[...,i],2) for i in range(3)],-1)).max(-1); inner=np.clip((1-blur((a>.5).astype(float),max(2,n//90)))*1.9-.05,0,1)*(a>.3); rgb=rgb*(1-inner[...,None]*.55)+np.array([.3,.16,.07])*inner[...,None]*.55
    return np.dstack([rgb.clip(0,1),a])
def star(s):
    n=s.shape[0]; y,x=np.mgrid[0:n,0:n]/n; cx,cy,R=.81,.8,.17; an=np.arctan2(x-cx,cy-y); rr=np.hypot(x-cx,y-cy)/R; w=np.abs(((an/(2*np.pi)*5)%1)-.5)*2; e=.5+.5*w**1.5; a1=np.clip((e-rr)*n*R/1.2,0,1); a2=np.clip((e*.8-rr)*n*R/1.2,0,1); c=np.array([.42,.24,.06])*(1-a2[...,None])+a2[...,None]*(np.array([1,.8,.25])+(.5-(y-cy)/R)[...,None]*np.array([0,.1,.2])); s=s.copy(); s[...,:3]=s[...,:3]*(1-a1[...,None])+c*a1[...,None]; s[...,3]=np.maximum(s[...,3],a1); return s.clip(0,1)
def empty(f,ty,by):
    """The user's own bag with the drawing taken off: paper from the left and right edge drawn across, its own grain on top."""
    b=load(f); n=b.shape[0]; y,x=np.mgrid[0:n,0:n]; u,v=x/n,y/n; lx,rx=.155,.875; box=(u>lx)&(u<rx)&(v>ty)&(v<by); rgb=b[...,:3]; g=rgb.mean(-1); sat=rgb.max(-1)-rgb.min(-1)
    A=np.stack([np.ones_like(u),u,v,u*u,v*v,u*v,u**3,v**3],-1); ring=(b[...,3]>.99)&(u>.1)&(u<.92)&(v>ty-.02)&(v<by+.05)&(rgb[...,0]>.6)&(rgb[...,0]-rgb[...,1]>.08)&(rgb[...,0]-rgb[...,1]<.24)&(rgb[...,1]>.5)&(rgb[...,2]>.34); ok=ring
    for _ in range(4): fit=np.stack([A@np.linalg.lstsq(A[ok],rgb[...,c][ok],rcond=None)[0] for c in range(3)],-1); ok=ring&(np.abs(rgb-fit).max(-1)<.045)
    grain=(noise(n,2)-.5)*.045+(noise(n,5)-.5)*.03+(noise(n,40)-.5)*.05; new=fit+grain[...,None]; off=np.abs(rgb-fit).max(-1)>.055; m=(off&box).astype(float); m=(blur(m,6)>.06).astype(float); m=blur(m,5)*box; w=np.clip(m*1.5,0,1)[...,None]; b[...,:3]=rgb*(1-w)+new*w; return b.clip(0,1)
I=F+'/Textures/UI/Icons/'; bag=empty(I+'Seeds/icon_seed_raspberry.png',.215,.9); save(bag,S+'/kantong.png'); tb=bag
if os.path.exists(I+'Trees/icon_tree_seed_apple.png'): pass
for k,i in L.items():
    p=load(f'{S}/potret/potret_i_{k}.png'); tree=k in TREES; d=S+'/ikonbaru/'; a=painted(p,286); base='icon_tree_fruit_' if tree else 'icon_crop_'; save(a,d+base+i+'.png'); save(star(a),d+base+i+'_mutation.png')
    b=bag.copy(); q=painted(p,352); sh=np.zeros((352,352,4)); sh[...,:3]=(.36,.2,.08); sh[...,3]=blur(q[...,3],8)*.3; over(b,sh,120,84); over(b,q,112,80); b[...,3]=bag[...,3]; save(b,d+('icon_tree_seed_' if tree else 'icon_seed_')+i+'.png')
