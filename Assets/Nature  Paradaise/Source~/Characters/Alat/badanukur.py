import bpy,sys,numpy as np
D=sys.argv[-1]
for w in('cowok','cewek'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{w}4.blend');o=next(x for x in bpy.data.objects if x.type=='MESH' and x.name not in('Mata','Alis'));v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);print('BD',w,o.name,len(v),len(o.data.polygons),v.min(0).round(3),v.max(0).round(3))
    for z in np.arange(.02,.86,.04):
        k=v[(abs(v[:,2]-z)<.01)&(abs(v[:,0])<.18)];
        if len(k):print('BD z%.2f x %.3f..%.3f y %.3f..%.3f  dalam %.3f'%(z,k[:,0].min(),k[:,0].max(),k[:,1].min(),k[:,1].max(),abs(k[:,0]).min()))
    for x in np.arange(.08,.5,.04):
        k=v[abs(v[:,0]-x)<.01];k=k[k[:,2]>.6]
        if len(k):print('BD x%.2f z %.3f..%.3f y %.3f..%.3f'%(x,k[:,2].min(),k[:,2].max(),k[:,1].min(),k[:,1].max()))
