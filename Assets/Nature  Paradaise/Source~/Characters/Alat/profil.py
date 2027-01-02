import bpy,sys,json,numpy as np
from mathutils import bvhtree,Vector
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/bagian2.blend');o=bpy.data.objects['tripo_part_12'];k=json.load(open(D+'/kepala.json'));c,s=np.cos(k['a']),np.sin(k['a'])
v=np.array([x.co[:] for x in o.data.vertices]);q=np.stack([v[:,0]*c+v[:,1]*s-k['c'],-v[:,0]*s+v[:,1]*c,v[:,2]],1);t=bvhtree.BVHTree.FromPolygons(q.tolist(),[p.vertices[:] for p in o.data.polygons])
def y(x,z):
    h=t.ray_cast(Vector((x,-.3,z)),Vector((0,1,0)));return round(h[0].y*1000,1) if h[0] else None
for x in(0,.006,.012,.018):print('GARIS',x,[(z,y(x,z/1000)) for z in range(816,892,2)])
for z in(.825,.835,.845,.855,.865,.875,.885,.895,.905,.92):
    a=q[(abs(q[:,2]-z)<.0025)];f=a[a[:,1]<-.01];print('LEBAR',z,f[:,0].min().round(4),f[:,0].max().round(4),'telinga',a[:,0].min().round(4),a[:,0].max().round(4))
for z in(.862,.866,.870,.874,.878):print('HIDUNG',z,[(x,y(x/1000,z)) for x in range(-20,21,4)])
