# lifts the painted fruit off the paper bag
import bpy,sys,os,numpy as np,glob
D='C:/Users/USER/Downloads/icon/2027-01-01/'; out=sys.argv[sys.argv.index('--')+1]; part=int(sys.argv[sys.argv.index('--')+2])
fs=sorted(glob.glob(D+'icon_crop_*.png')+glob.glob(D+'icon_tree_fruit_*.png'))[part::4]
def near(a,n,f):
    for _ in range(n):
        b=a.copy(); b[1:]=f(b[1:],a[:-1]); b[:-1]=f(b[:-1],a[1:]); b[:,1:]=f(b[:,1:],a[:,:-1]); b[:,:-1]=f(b[:,:-1],a[:,1:]); a=b
    return a
OR,AND=np.logical_or,np.logical_and
def blur(a,n):
    for _ in range(n): a=(a+np.roll(a,1,0)+np.roll(a,-1,0)+np.roll(a,1,1)+np.roll(a,-1,1))/5
    return a
for f in fs:
    im=bpy.data.images.load(f); w,h=im.size; p=np.empty(w*h*4,np.float32); im.pixels.foreach_get(p); p=p.reshape(h,w,4)[::-1]; p=p.reshape(h//2,2,w//2,2,4).mean((1,3)); bpy.data.images.remove(im); H,W=p.shape[:2]; rgb=p[...,:3]; bag=p[...,3]>.5
    ys,xs=np.nonzero(bag); x0,x1,y0,y1=xs.min(),xs.max(),ys.min(),ys.max(); yy,xx=np.mgrid[0:H,0:W]; u=(xx-x0)/(x1-x0); v=(yy-y0)/(y1-y0)
    area=(u>.07)&(u<.93)&(v>.2)&(v<.95)&near(bag,14,AND); X=np.stack([np.ones_like(u),u,v,u*u,v*v,u*v,u**3,v**3,u*u*v,u*v*v],-1)
    ok=area&((u<.2)|(u>.8)|(v<.27)|(v>.88)); 
    for it in range(5):
        fit=np.stack([X@np.linalg.lstsq(X[ok],rgb[...,c][ok],rcond=None)[0] for c in range(3)],-1); d=rgb-fit; l=d.mean(-1); ch=np.linalg.norm(d-l[...,None],axis=-1); e=ch*1.9+np.abs(l)*np.where(l<0,.55,.9); ok=area&(e<.05)
    name=os.path.basename(f); tan=any(q in name for q in('onion','kiwi','melon.','coconut','rice','banana','orchid','pear','durian','rambutan')); g=rgb.mean(-1); rough=blur(np.abs(g-blur(g,3)),3)
    sat=(rgb.max(-1)-rgb.min(-1)); fold=(ch<.075)&(l>-.1)&(l<.3)&(rough<.012)&(rgb[...,0]>.72)&(rgb[...,2]>.4)&(rgb[...,0]-rgb[...,2]>.12)
    paper=(e<.105)|fold|~area; out_=(~area)
    grow=out_.copy()
    for _ in range(90):
        g=near(grow,8,OR) if False else grow
        for _ in range(8): g=near(g,1,OR)&paper|g
        if (g==grow).all(): break
        grow=g
    if not tan: # paper seen through between leaves and stalks
        hole=near(near((fold|(e<.06))&~grow,3,AND),4,OR)&(fold|(e<.11)); grow|=hole
    fruit=bag if 'wheat' in f else ~grow; fruit=near(near(fruit,2,AND),2,OR) # thin crumbs away
    # only what hangs together with something big
    lab=np.zeros((H,W),int); left=fruit.copy(); k=0; keep=np.zeros_like(fruit); sizes=[]
    while left.any() and k<40:
        k+=1; i=np.argmax(left); s=np.zeros_like(left); s.flat[i]=True
        while True:
            g=s
            for _ in range(12): g=near(g,1,OR)&fruit
            if g.sum()==s.sum(): break
            s=g
        left&=~s; sizes.append((s.sum(),s))
    big=max(a for a,_ in sizes) if sizes else 0
    for a,s in sizes:
        if a>big*.03 and (a>big*.6 or ((fold|(e<.11))&s).sum()<a*.35): keep|=s
    al=blur(near(keep,1,OR).astype(float),2); al=np.clip((al-.45)*2.6,0,1); res=np.dstack([rgb,al])
    yy2,xx2=np.nonzero(al>.05); a,b,c,d2=yy2.min(),yy2.max()+1,xx2.min(),xx2.max()+1; cut=res[a:b,c:d2]; side=int(max(cut.shape[:2])*1.06); sq=np.zeros((side,side,4),np.float32); oy,ox=(side-cut.shape[0])//2,(side-cut.shape[1])//2; sq[oy:oy+cut.shape[0],ox:ox+cut.shape[1]]=cut
    def save(sq,path):
        o=bpy.data.images.new('o',side,side,alpha=True); o.pixels.foreach_set(sq[::-1].ravel().astype(np.float32)); o.filepath_raw=path; o.file_format='PNG'; o.save(); bpy.data.images.remove(o)
    save(sq,out+'/'+name); y,x=np.mgrid[0:side,0:side]/side; cx,cy,R=.81,.8,.17; an=np.arctan2(x-cx,cy-y); rr=np.hypot(x-cx,y-cy)/R; w=np.abs(((an/(2*np.pi)*5)%1)-.5)*2; edge=.46/(.46+(1-.46)*(1-w))*1.0; edge=.5+.5*w**1.5; a1=np.clip((edge-rr)*side*R/1.2,0,1); a2=np.clip((edge*.8-rr)*side*R/1.2,0,1); c=np.array([.42,.24,.06])*(1-a2[...,None])+a2[...,None]*(np.array([1,.8,.25])+(.5-(y-cy)/R)[...,None]*np.array([0,.1,.2])); s2=sq.copy(); s2[...,:3]=s2[...,:3]*(1-a1[...,None])+c*a1[...,None]; s2[...,3]=np.maximum(s2[...,3],a1); save(s2.clip(0,1),out+'/m/'+name.replace('.png','_mutation.png'))
    print(os.path.basename(f),side,round(float(keep.mean()),3),flush=True)
