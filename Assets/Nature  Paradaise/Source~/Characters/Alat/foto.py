# foto.py -- berkas.fbx keluaran.png
import bpy,sys,math,os
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=a[0])
ms=[o for o in bpy.data.objects if o.type=='MESH']
for m in ms: print('MESH',m.name,len(m.data.vertices),len(m.data.polygons),[round(x,3) for x in m.dimensions],[i.name+str(tuple(i.size)) for i in bpy.data.images],[x.name for x in m.data.materials])
pts=[m.matrix_world@Vector(c) for m in ms for c in m.bound_box];lo=Vector(map(min,zip(*pts)));hi=Vector(map(max,zip(*pts)));mid=(lo+hi)/2;print('KOTAK',lo,hi)
s=bpy.context.scene;s.render.engine='BLENDER_WORKBENCH';s.display.shading.light='STUDIO';s.display.shading.color_type='TEXTURE';s.render.resolution_x=450;s.render.resolution_y=900 if (hi-lo).z>1.5*(hi-lo).x else 450;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';cd.ortho_scale=max((hi-lo).z,(hi-lo).x*1.0)*1.05
for i,d in enumerate([(0,-1,0),(-.7,-.7,.1),(1,0,0),(0,1,0)]):
    v=Vector(d).normalized();c.location=mid+v*5;c.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{a[1]}_{i}.png';bpy.ops.render.render(write_still=True)
