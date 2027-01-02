import bpy,sys,numpy as np
from mathutils import bvhtree,Vector
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/polos.blend');me=bpy.data.objects['Polos'].data;v=np.array([x.co[:] for x in me.vertices]);print('KOTAK',v.min(0).round(4),v.max(0).round(4))
f=lambda a:f'{a.min():.3f},{a.max():.3f}'
for x in(.1,.12,.14,.18,.22,.24,.26,.28,.30,.34,.38,.40,.42,.44,.46,.48):
    a=v[abs(v[:,0]-x)<.006];a=a[a[:,2]>.7];b=v[abs(v[:,0]+x)<.006];b=b[b[:,2]>.7];print('LENGAN',x,'z',f(a[:,2]),'y',f(a[:,1]),'| kiri z',f(b[:,2]),'y',f(b[:,1]))
for z in(.01,.03,.05,.07,.1,.15,.2,.25,.28,.3,.32,.35,.4,.44,.47,.5,.53,.56,.6,.65,.7,.75,.8,.83,.85,.86,.87,.88,.9,.92,.94,.96):
    a=v[(abs(v[:,2]-z)<.006)&(abs(v[:,0])<.13)];r=a[a[:,0]>.0];print('IRIS',z,'x',f(r[:,0]),'y',f(r[:,1]),'kiri x',f(a[a[:,0]<0][:,0]))
t=bvhtree.BVHTree.FromPolygons(v.tolist(),[p.vertices[:] for p in me.polygons]);print('PROFIL',[(z,round((t.ray_cast(Vector((0,-1,z/1000)),Vector((0,1,0)))[0] or Vector((0,9,0))).y*1000,1)) for z in range(846,1000,4)])
