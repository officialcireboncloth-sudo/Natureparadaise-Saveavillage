import bpy,sys
D=sys.argv[-1]
for n in('pas_cowok_racak','pas_cewek_r10'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{n}.blend')
    for o in bpy.data.objects:
        if o.type=='MESH':print('LB',n,o.name,[ (m.name,[(q.type,q.image.name if q.type=='TEX_IMAGE' else '') for q in m.node_tree.nodes][:6]) for m in o.data.materials],o.data.uv_layers.keys())
