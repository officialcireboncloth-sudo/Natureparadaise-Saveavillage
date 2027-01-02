import bpy,sys,numpy as np
from mathutils import Vector
D,n=sys.argv[-2:];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f'{D}/tripo/{n}.fbx');o=[x for x in bpy.data.objects if x.type=='MESH'];print('ISI',n,[(x.name,len(x.data.vertices),len(x.data.polygons)) for x in o])
v=np.array([(x.matrix_world@q.co)[:] for x in o for q in x.data.vertices]);lo,hi=v.min(0),v.max(0);print('BATAS',n,lo.round(3),hi.round(3))
for x in o:
    if len(x.data.polygons)>150000:bpy.context.view_layer.objects.active=x;m=x.modifiers.new('d','DECIMATE');m.ratio=120000/len(x.data.polygons);bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.wm.save_as_mainfile(filepath=f'{D}/{n}.blend');s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH';s.display.shading.light='STUDIO';s.display.shading.color_type='TEXTURE';s.render.resolution_x=s.render.resolution_y=460
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';cd.ortho_scale=(hi-lo).max()*1.1;m=Vector((lo+hi)/2)
for i,d in enumerate([(0,-1,.05),(1,-.3,.1),(0,1,.1),(0,-.5,1)]):
    d=Vector(d).normalized();c.location=m+d*5;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/tl_{n}_{i}.png';bpy.ops.render.render(write_still=True)
