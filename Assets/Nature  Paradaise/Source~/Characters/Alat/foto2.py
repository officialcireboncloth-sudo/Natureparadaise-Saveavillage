import bpy,sys,numpy as np
from mathutils import Vector
D,n,k0=sys.argv[-3:];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=f'{D}/tripo/{n}.fbx');o=[x for x in bpy.data.objects if x.type=='MESH'];v=np.array([(x.matrix_world@q.co)[:] for x in o for q in x.data.vertices]);lo,hi=v.min(0),v.max(0);print('BATAS',n,lo.round(3),hi.round(3),len(v));bpy.ops.wm.save_as_mainfile(filepath=f'{D}/{n}.blend')
s=bpy.context.scene;ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=620;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';mid=Vector((lo+hi)/2);F=Vector((1,0,0)) if hi[1]-lo[1]>hi[0]-lo[0] else Vector((0,-1,0));R=Vector((0,1,0)) if F.x else Vector((1,0,0));H=hi[2]-lo[2]
for i,(d,sc,z) in enumerate([(F,1.08,.5),(F+R*.15+Vector((0,0,.02)),.24,.9),(F*.75+R*.7,.24,.9),(R+F*.5,1.08,.5)]):
    d=d.normalized();m=Vector((mid.x,mid.y,lo[2]+H*z));cd.ortho_scale=sc*H;c.location=m+d*5;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/tm_{int(k0)+i:02d}.png';bpy.ops.render.render(write_still=True)
