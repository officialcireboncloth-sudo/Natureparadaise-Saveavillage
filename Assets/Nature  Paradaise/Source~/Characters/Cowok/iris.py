import bpy,sys,math,numpy as np
from mathutils import Matrix
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[-1]);m=[o for o in bpy.data.objects if o.type=='MESH'][0]
M=Matrix.Rotation(-math.pi/2,4,'Z')@m.matrix_world
v=np.array([(M@x.co)[:] for x in m.data.vertices]);print('KOTAK',v.min(0).round(3),v.max(0).round(3))
for z in np.arange(.02,1,.04):
    s=v[abs(v[:,2]-z)<.008];x=np.sort(s[:,0]);cut=np.where(np.diff(x)>.008)[0];e=[x[0]]+[a for c in cut for a in (x[c],x[c+1])]+[x[-1]];r=[]
    for i in range(0,len(e),2):
        g=s[(s[:,0]>=e[i])&(s[:,0]<=e[i+1])]
        if len(g)>8:r.append(f'x[{e[i]:.3f},{e[i+1]:.3f}] y[{g[:,1].min():.3f},{g[:,1].max():.3f}]')
    print('IRIS',round(float(z),2),' | '.join(r))
