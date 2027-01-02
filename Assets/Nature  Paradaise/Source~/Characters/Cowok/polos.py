import bpy,sys,math,numpy as np
from mathutils import Matrix,Vector
D=sys.argv[-1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=D+'/tripo/polos.fbx');o=[x for x in bpy.data.objects if x.type=='MESH'][0];me=o.data
M=o.matrix_world.copy();o.parent=None;o.matrix_world=Matrix.Identity(4);me.transform(M);v=np.array([x.co[:] for x in me.vertices]);d=v.max(0)-v.min(0);print('UKURAN',d.round(3),len(v),len(me.polygons))
if d[1]>d[0]:me.transform(Matrix.Rotation(-math.pi/2,4,'Z'))
o.name='Polos';bpy.ops.wm.save_as_mainfile(filepath=D+'/polos.blend')
s=bpy.context.scene
ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];ev=ev[:ev.index(";s.render.resolution")];exec(ev)
s.render.resolution_x=s.render.resolution_y=520;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';v=np.array([x.co[:] for x in me.vertices]);H=v[:,2].max();top=v[v[:,2]>H*.86];h=Vector(((top[:,0].min()+top[:,0].max())/2,(top[:,1].min()+top[:,1].max())/2,H*.91))
for i,(d,mid,sc) in enumerate([((0,-1,.02),Vector((0,0,H/2)),H*1.1),((0,1,.02),Vector((0,0,H/2)),H*1.1),((1,-.25,.05),Vector((0,0,H/2)),H*1.1),((0,-1,0),h,H*.24),((-.7,-.7,.05),h,H*.24),((1,0,0),h,H*.24)]):
    n=Vector(d).normalized();cd.ortho_scale=sc;c.location=mid+n*4;c.rotation_euler=(-n).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/po_{i:02d}.png';bpy.ops.render.render(write_still=True)
