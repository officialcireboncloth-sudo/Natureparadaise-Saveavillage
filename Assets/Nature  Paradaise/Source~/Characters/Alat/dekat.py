# dekat.py D prefix first who hair... : big close photos from four sides
import bpy,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,pre,first,who=a[:4];n=int(first)
for hair in a[4:]:
    bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend');S=s=bpy.context.scene
    ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=480;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=.25
    for d in((0,-1,.02),(.75,-.66,.05),(-.75,-.66,.05),(1,.12,.05)):
        d=Vector(d).normalized();c.location=Vector((0,0,.912))+d*4;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{pre}_{n:03d}.png';bpy.ops.render.render(write_still=True);n+=1
