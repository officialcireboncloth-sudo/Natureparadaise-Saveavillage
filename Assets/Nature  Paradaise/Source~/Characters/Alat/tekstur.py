import bpy,sys
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/gpendeklinen.blend');s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH'
im=next(n.image for m in bpy.data.materials if m.node_tree for n in m.node_tree.nodes if n.type=='TEX_IMAGE');im.scale(700,700);im.filepath_raw=D+'/tek.png';im.file_format='PNG';im.save()
