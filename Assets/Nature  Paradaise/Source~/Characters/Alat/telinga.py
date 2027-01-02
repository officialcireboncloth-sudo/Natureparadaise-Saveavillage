import bpy,sys,numpy as np
D=sys.argv[sys.argv.index('--')+1]
for w,ex in(('cewek',.0585),('cowok',.0535)):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{w}4.blend')
    o=next(x for x in bpy.context.scene.objects if x.type=='MESH' and x.name.startswith(w+'3'))
    v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices])
    for s in(1,-1):
        for e in(0,.003,.006):
            k=v[(v[:,0]*s>ex+e)&(v[:,2]>.85)&(v[:,2]<.96)]
            print('EAR',w,s,e,len(k),k.min(0).round(4),k.max(0).round(4))
        for z in np.arange(.875,.945,.008):
            k=v[(v[:,0]*s>ex+.003)&(abs(v[:,2]-z)<.004)]
            if len(k):print('EAR  z%.3f y %.4f..%.4f'%(z,k[:,1].min(),k[:,1].max()))
