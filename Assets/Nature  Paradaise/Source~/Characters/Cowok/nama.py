import bpy,sys
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/bagian2.blend')
q=[o for o in bpy.data.objects if o.name.startswith('tripo_part_12')];print('ADA',[(o.name,len(o.data.vertices),len(o.users_scene)) for o in q])
o=max(q,key=lambda o:len(o.data.vertices))
for x in q:
    if x!=o:bpy.data.objects.remove(x)
o.name='tripo_part_12';bpy.ops.wm.save_as_mainfile(filepath=D+'/bagian2.blend')
