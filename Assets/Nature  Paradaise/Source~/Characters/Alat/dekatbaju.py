# dekatbaju.py D out who name... : big front and back photo of single garments on the body (covered skin hidden, and again with whole skin)
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,out,who=a[:3];n=0
for g in a[3:]:
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{who}4.blend');S=s=bpy.context.scene;body=next(x for x in bpy.data.objects if x.type=='MESH' and x.name.startswith(who+'3'));hid=np.load(f'{D}/bj_{who}_{g}.npy')
    with bpy.data.libraries.load(f'{D}/bj_{who}_{g}.blend') as (x,y):y.objects=['Baju']
    o=y.objects[0];S.collection.objects.link(o);z=np.array([q.co[2] for q in o.data.vertices]);b=bmesh.new();b.from_mesh(body.data);b.verts.ensure_lookup_table();bmesh.ops.delete(b,geom=[b.verts[i] for i in np.where(hid)[0]],context='VERTS');b.to_mesh(body.data);b.free()
    ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=640;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=max(.36,float(np.ptp(z))*1.25);m=float((z.min()+z.max())/2)
    for d in((0,-1,.03),(.75,-.66,.1),(.6,.8,.1)):
        d=Vector(d).normalized();c.location=Vector((0,0,m))+d*4;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{out}_{n:03d}.png';bpy.ops.render.render(write_still=True);n+=1
