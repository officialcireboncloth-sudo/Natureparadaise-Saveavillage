# Finds which way the head faces and where its eyes, brows and mouth are.
import bpy,sys,json,numpy as np
from mathutils import bvhtree
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/botak.blend');o=bpy.data.objects['tripo_part_12'];v=np.array([x.co[:] for x in o.data.vertices]);h=v[v[:,2]>.83]
t=bvhtree.BVHTree.FromPolygons(v.tolist(),[p.vertices[:] for p in o.data.polygons]);s=h[::9];best=(9,)
def cost(a,c):
    n=np.array([np.cos(a),np.sin(a),0]);m=s-2*((s@n)-c)[:,None]*n;return np.mean([min(t.find_nearest(p)[3],.01) for p in m])
for a in np.radians(np.arange(-5,40,2.5)):
    for c in np.arange(-.012,.0121,.003):best=min(best,(cost(a,c),a,c))
for st in(.02,.008,.003):
    _,a0,c0=best
    for a in a0+np.linspace(-1,1,5)*st:
        for c in c0+np.linspace(-1,1,5)*st*.06:best=min(best,(cost(a,c),a,c))
e,a,c=best;print('CERMIN selisih',round(e,5),'putar',round(float(np.degrees(a)),2),'geser',round(float(c),5))
with bpy.data.libraries.load(D+'/bagian.blend') as (x,b):b.objects=['tripo_part_12']
sm=b.objects[0].data;im=[n.image for n in sm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];W,H=im.size;tex=np.array(im.pixels[:]).reshape(H,W,4)[...,:3];uv=np.array([u.uv[:] for u in sm.uv_layers[0].data]).reshape(-1,3,2).mean(1);col=tex[np.clip((uv[:,1]*H).astype(int),0,H-1),np.clip((uv[:,0]*W).astype(int),0,W-1)]
ce=np.array([p.center[:] for p in sm.polygons]);R=np.array([[np.cos(a),np.sin(a),0],[-np.sin(a),np.cos(a),0],[0,0,1]]);q=ce@R.T;q[:,0]-=c;mx=col.max(1);sat=(mx-col.min(1))/mx
for n,m in(('PUTIH',(sat<.25)&(mx>.6)),('GELAP',(mx<.4))):
    for side in(-1,1):
        k=m&(q[:,0]*side>.004)&(q[:,1]<-.035)&(q[:,2]>.84)&(q[:,2]<.94)&(abs(q[:,0])<.05);p=q[k];print(n,side,len(p),p.min(0).round(4) if len(p) else '',p.max(0).round(4) if len(p) else '',p.mean(0).round(4) if len(p) else '')
w=v@R.T;w[:,0]-=c;f=w[(abs(w[:,0])<.004)&(w[:,1]<-.03)];print('PROFIL',[(round(float(z),3),round(float(f[abs(f[:,2]-z)<.004][:,1].min()),4)) for z in np.arange(.79,.95,.01) if (abs(f[:,2]-z)<.004).any()])
json.dump({'a':float(a),'c':float(c)},open(D+'/kepala.json','w'))
