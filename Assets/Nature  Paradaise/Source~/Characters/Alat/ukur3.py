import bpy,sys,numpy as np
D=sys.argv[-1]
for n in('cowok2','cewek'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{n}.blend');o=next(x for x in bpy.data.objects if x.type=='MESH');v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);v=np.stack([v[:,1],-v[:,0],v[:,2]],1);print('==',n)
    for z in np.arange(.80,1.0,.01):
        q=v[(abs(v[:,2]-z)<.005)&(abs(v[:,0])<.12)]
        if len(q):print(round(z,2),'x',q[:,0].min().round(3),q[:,0].max().round(3),'y',q[:,1].min().round(3),q[:,1].max().round(3))
bpy.ops.wm.open_mainfile(filepath=f'{D}/cowok.blend')
for n in('Rambut','Kulit'):
    o=bpy.data.objects[n];v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);v=v[v[:,2]>.8];print(n,v.min(0).round(3),v.max(0).round(3))
    for z in(.88,.90,.92,.94):q=v[abs(v[:,2]-z)<.006];print('  ',z,q.min(0).round(3) if len(q) else '',q.max(0).round(3) if len(q) else '')
