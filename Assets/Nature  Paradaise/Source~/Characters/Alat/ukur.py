import bpy,sys,numpy as np
D=sys.argv[-1]
bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');r=bpy.data.objects['Armature'];print('U obj',[(o.name,o.type) for o in bpy.data.objects])
for b in r.data.bones:
    n=b.name.replace('mixamorig:','')
    if not any(c.isdigit() and 'Hand' in n for c in n[-1:]) :print('U tulang',n,[round(c,3) for c in r.matrix_world@b.head_local])
for w in('cowok','cewek'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{w}4.blend')
    for o in bpy.data.objects:print('U',w,o.name,o.type,len(o.data.vertices) if o.type=='MESH' else '',len(o.data.polygons) if o.type=='MESH' else '',[i.image.name+str(tuple(i.image.size)) for m in (o.data.materials if o.type=='MESH' else []) for i in m.node_tree.nodes if i.type=='TEX_IMAGE'])
    o=next(x for x in bpy.data.objects if x.name.startswith(w+'3'));v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);print('U batas',v.min(0).round(3),v.max(0).round(3))
    for z in np.arange(.01,1.0,.03):
        q=v[(abs(v[:,2]-z)<.005)&(v[:,0]>.0)&(abs(v[:,0])<(.16 if z>.6 else .3))]
        if len(q):print('U z',round(z,2),'x',q[:,0].min().round(3),q[:,0].max().round(3),'y',q[:,1].min().round(3),q[:,1].max().round(3))
    for x in np.arange(.10,.50,.02):
        q=v[(abs(v[:,0]-x)<.004)&(v[:,2]>.6)]
        if len(q):print('U x',round(x,2),'y',q[:,1].min().round(3),q[:,1].max().round(3),'z',q[:,2].min().round(3),q[:,2].max().round(3))
for n in('pas_cowok_racak','pas_cewek_rtinggi'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{n}.blend');print('U',n,[(o.name,len(o.data.polygons)) for o in bpy.data.objects if o.type=='MESH'])
