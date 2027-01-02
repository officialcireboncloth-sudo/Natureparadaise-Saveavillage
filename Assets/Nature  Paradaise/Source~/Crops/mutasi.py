# Colours the mutated fruit: same drawing, another hue; leaves stay green. No star on the picture any more.
import bpy,sys,numpy as np
S,F=sys.argv[sys.argv.index('--')+1:][:2]
def load(f):
    im=bpy.data.images.load(f); im.colorspace_settings.name='Non-Color'; w,h=im.size; p=np.empty(w*h*4,np.float32); im.pixels.foreach_get(p); bpy.data.images.remove(im); return p.reshape(h,w,4)
def save(a,f):
    h,w=a.shape[:2]; o=bpy.data.images.new('o',w,h,alpha=True); o.colorspace_settings.name='Non-Color'; o.pixels.foreach_set(a.ravel().astype(np.float32)); o.filepath_raw=f; o.file_format='PNG'; o.save(); bpy.data.images.remove(o)
def hsv(c):
    mx=c.max(-1); mn=c.min(-1); d=mx-mn+1e-6; r,g,b=c[...,0],c[...,1],c[...,2]
    h=np.where(mx==r,((g-b)/d)%6,np.where(mx==g,(b-r)/d+2,(r-g)/d+4))*60; return h%360,np.where(mx>0,(mx-mn)/(mx+1e-6),0),mx
def rgb(h,s,v):
    h=(h%360)/60; i=np.floor(h).astype(int)%6; f=h-np.floor(h); p,q,t=v*(1-s),v*(1-f*s),v*(1-(1-f)*s)
    return np.stack([np.choose(i,[v,q,p,p,t,v]),np.choose(i,[t,v,v,q,p,p]),np.choose(i,[p,p,t,v,v,q])],-1)
def smooth(x,a,b): x=np.clip((x-a)/(b-a),0,1); return x*x*(3-2*x)
def turn(c,hue,mode):
    h,s,v=hsv(c); d=((h-hue+180)%360)-180
    if mode=='a': w=smooth(s,.06,.16)
    elif mode=='w': w=(1-smooth(s,.22,.38))*smooth(v,.3,.5)
    elif mode=='d': w=1-smooth(h,74,86)*(1-smooth(h,165,180)); w*=smooth(s,.06,.16)
    else: w=1-smooth(h,58,70)*(1-smooth(h,165,180)); w*=smooth(s,.06,.16)
    # stems and dark brown drawing lines stay
    if mode!='w': w*=1-(1-smooth(v,.22,.42))*(1-smooth(s,.5,.7)*0)*(mode!='b')
    mid=np.median(h[w>.6]) if (w>.6).any() else 0; off=((h-mid+180)%360)-180; nh=hue+np.clip(off*(.12 if mode=='b' and hue<90 else .45),-22,22)
    if mode=='w': ns=.30+.35*(1-v); nv=v
    elif mode=='b': ns=np.clip(s*1.05,.6,.86); nv=np.clip(v,0,1)**.5; nv=np.clip(.3+nv*.75,0,1)*(.35+.65*smooth(v,.04,.22))
    else: ns=np.clip(s*.8,.12,.72); nv=v*(.9 if 195<hue<330 else 1)
    return c*(1-w[...,None])+rgb(nh,ns,nv)*w[...,None]
L={}
for l in open(S+'/mutasi_warna.txt'):
    p=l.strip().split('|'); L[p[0]]=(float(p[1]),p[2])
for l in open(S+'/mutasi.txt'):
    n,p=l.strip().split('|'); hue,mode=L[n.replace(' Mutation','')]; a=load(F+'/'+p.replace('_mutation.png','.png')); a[...,:3]=np.clip(turn(a[...,:3],hue,mode),0,1); save(a,S+'/mutasi_baru/'+n+'.png')
# A full star for the rating rows, with soft points.
n=256; y,x=np.mgrid[0:n*3,0:n*3]/(n*3)-.5; y-=-.015; an=np.arctan2(x,y); seg=np.abs(((an/(2*np.pi)*5+.5)%1)-.5)*2*np.pi/5; r=np.hypot(x,y); R,Q=.44,.235; px,py=r*np.cos(seg),r*np.sin(seg); ax,ay=R,0; bx,by=Q*np.cos(np.pi/5),Q*np.sin(np.pi/5); nx,ny=(by-ay),-(bx-ax); l=np.hypot(nx,ny); dist=((px-ax)*nx+(py-ay)*ny)/l; m=(dist<0).astype(float).reshape(n,3,n,3).mean((1,3)); o=np.ones((n,n,4)); o[...,3]=m; save(o,S+'/ic_bintang_isi.png'); print('SELESAI')
