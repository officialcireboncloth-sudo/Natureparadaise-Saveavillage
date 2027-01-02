# the other icons: empty border away, at most 512 px, into the project under the same name
import bpy,sys,os,json,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; L=json.load(open(a[0])); out=a[1]
for s,d in L[int(a[2])::6]:
    n=os.path.basename(s)
    if n.startswith('icon_crop_') or n.startswith('icon_tree_fruit_'): continue
    im=bpy.data.images.load(s); w,h=im.size; p=np.empty(w*h*4,np.float32); im.pixels.foreach_get(p); p=p.reshape(h,w,4); bpy.data.images.remove(im); ys,xs=np.nonzero(p[...,3]>.04); y0,y1,x0,x1=ys.min(),ys.max()+1,xs.min(),xs.max()+1; c=p[y0:y1,x0:x1]; H,W=c.shape[:2]
    if n.startswith('fish.'): sh,sw=H+16,W+16
    else: sh=sw=int(max(H,W)*1.06)
    q=np.zeros((sh,sw,4),np.float32); q[(sh-H)//2:(sh-H)//2+H,(sw-W)//2:(sw-W)//2+W]=c
    o=bpy.data.images.new('o',sw,sh,alpha=True); o.pixels.foreach_set(q.ravel()); k=min(1,512/max(sw,sh)); o.scale(max(1,round(sw*k)),max(1,round(sh*k))); o.filepath_raw=out+'/'+n; o.file_format='PNG'; o.save(); bpy.data.images.remove(o)
