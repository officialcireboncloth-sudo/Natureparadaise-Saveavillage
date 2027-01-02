import bpy,sys,struct,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
I=sys.argv[-1]+'/keluar/Cewek'
for n,L in(('grokrenda',[(x,z) for x in(-.03,.04) for z in(.44,.455,.47,.485,.50,.515,.54,.56)]),('grokpita',[(x,z) for x in(-.040,-.031,-.02) for z in(.372,.380,.39,.41)])):
    b=open(f'{I}/{n}.bin','rb').read();nv,nt=struct.unpack('<ii',b[:8]);g=lambda t,c,o:np.frombuffer(b,t,nv*c,8+nv*o).reshape(-1,c);v=g('<f4',3,0);nn=g('<f4',3,12);uv=g('<f4',2,24);t=np.frombuffer(b,'<i4',nt*3,8+nv*64).reshape(-1,3);im=bpy.data.images.load(f'{I}/{n}.jpg');px=np.array(im.pixels[:]).reshape(im.size[1],im.size[0],4);T=BVHTree.FromPolygons(v.tolist(),t.tolist())
    for x,z in L:
        y=-1;s=f'{n} x{x} z{z}:'
        for _ in range(3):
            q,m,i,d=T.ray_cast(Vector((x,y,z)),Vector((0,1,0)))
            if q is None:break
            u=uv[t[i]].mean(0);c=px[int(u[1]*1023),int(u[0]*1023),:3];fn=np.cross(v[t[i,1]]-v[t[i,0]],v[t[i,2]]-v[t[i,0]]);fn/=np.linalg.norm(fn)+1e-12;s+=f' | y{q.y:.4f} muka{fn[1]:+.1f} normal{nn[t[i]].mean(0).round(1)} warna{c.round(2)}';y=q.y+.0002
        print('T',s)
