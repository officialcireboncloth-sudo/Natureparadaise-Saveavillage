import bpy,sys
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[sys.argv.index('--')+1])
for o in list(bpy.data.objects):
    if o.type=='MESH' and o.name.startswith('cs_'): bpy.data.objects.remove(o)
rig=bpy.data.objects['Armature']
for b in rig.data.bones:
    if b.name.startswith('mixamorig:'): print('TULANG',b.name,b.parent and b.parent.name,round(b.length,4))
rest=[a.fcurves if hasattr(a,'fcurves') else None for a in bpy.data.actions][:1]
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index('--')+2])
