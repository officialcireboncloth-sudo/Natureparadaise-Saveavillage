import bpy,sys
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[sys.argv.index('--')+1])
for o in bpy.context.scene.objects:
    if o.type=='MESH': print('MESH',o.name,len(o.data.vertices),sum(len(p.vertices)-2 for p in o.data.polygons),[round(x,3) for x in o.dimensions],o.parent and o.parent.name,len(o.vertex_groups),[m.type for m in o.modifiers],[m.name for m in o.data.materials])
    if o.type=='ARMATURE':
        print('RIG',o.name,len(o.data.bones),[round(x,3) for x in o.scale],[round(x,3) for x in o.rotation_euler]); d=sum(b.use_deform for b in o.data.bones); print('deform',d)
        main=[m for m in bpy.data.objects if m.type=='MESH' and m.find_armature()==o]
        for m in main:
            used={g.group for v in m.data.vertices for g in v.groups if g.weight>.01}; print('dipakai',m.name,[ (m.vertex_groups[i].name,[round(c,2) for c in (o.matrix_world@o.data.bones[m.vertex_groups[i].name].head_local)]) for i in sorted(used)])
print('ACTIONS',len(bpy.data.actions),[a.name for a in bpy.data.actions][:60])
