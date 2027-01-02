# cekrambut.py -- D pas_file... : is the hair the right size for the head? (units: body height = .998)
import bpy,sys,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:];D=a[0]
for n in a[1:]:
    bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{n}.blend');M=[o for o in bpy.data.objects if o.type=='MESH'];bd=next(o for o in M if o.dimensions.x>.9);h=next(o for o in M if o is not bd and o.name not in('KulitRambut','Mata','Alis') and not o.name.startswith('Belakang'))
    G=lambda o:np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices]);bv,hv=G(bd),G(h);ex=[o for o in M if o.name.startswith('Belakang')];T=BVHTree.FromPolygons([tuple(x) for x in hv],[tuple(p.vertices) for p in h.data.polygons])
    hd=bv[(bv[:,2]>.90)&(abs(bv[:,0])<.085)];c=Vector((0,0,.925))
    sk=hd[((hd[:,1]>.01)&(hd[:,2]>.925))|(hd[:,2]>.98)];sk=sk[::max(1,len(sk)//1500)]
    def hit(p,d):return T.ray_cast(Vector(p)+d*.0005,d,.12)[0] is not None
    E=[BVHTree.FromPolygons([tuple(v.co) for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons]) for o in ex];bald=np.mean([not hit(p,(Vector(p)-c).normalized()) and not any(e.ray_cast(Vector(p),(Vector(p)-c).normalized(),.12)[0] for e in E) for p in sk])
    ez=.915;ey=[(x,-.12,z) for s in(-1,1) for x in s*np.linspace(.012,.040,8) for z in np.linspace(ez-.010,ez+.012,6)]
    eye=[T.ray_cast(Vector((p[0],-.5,p[2])),Vector((0,1,0)),.45)[0] is not None for p in ey];k=len(eye)//2
    print('UKUR',bd.name,bv.min(0).round(2),bv.max(0).round(2),h.name,hv.min(0).round(2),hv.max(0).round(2));W=lambda v,z:np.percentile(abs(v[abs(v[:,2]-z)<.015][:,0]),98);R=lambda v,z:np.percentile(v[(abs(v[:,2]-z)<.015)&(abs(v[:,0])<.045)][:,1],97)
    print('PAS %-16s lebar %.2fx  samping +%.3f  atas +%.3f  belakang +%.3f  botak %2.0f%%  mata %2.0f%%/%2.0f%%  ujung z %.2f'%(n,W(hv,.95)/W(hd,.95),W(hv,.95)-W(hd,.95),np.percentile(hv[:,2],99.5)-.998,R(hv,.95)-R(hd,.95),bald*100,np.mean(eye[:k])*100,np.mean(eye[k:])*100,hv[:,2].min()))
