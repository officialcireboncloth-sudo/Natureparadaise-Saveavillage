# pose2.py -- folder keluaran bagian,... [dekat] : chosen parts on real actions
import bpy,sys,math
from mathutils import Vector
D,out,show,kind=(sys.argv[sys.argv.index('--')+1:]+['gerak'])[:4];bpy.ops.wm.open_mainfile(filepath=D+'/karakter.blend');rig=bpy.data.objects['Armature']
for o in bpy.data.objects:
    if o.type=='MESH':o.hide_render=o.name not in show.split(',')
import bmesh
BIT=dict(Atasan=1,Bawahan=2,Sepatu=4,Kemeja=8,KemejaPolos=8,Jeans=16,Bot=32);on=sum(BIT.get(x,0) for x in show.split(','))
for n in show.split(','):
    me=bpy.data.objects[n].data
    if 'tutup' in me.attributes:
        h=[d.value for d in me.attributes['tutup'].data];b=bmesh.new();b.from_mesh(me);b.verts.ensure_lookup_table();bmesh.ops.delete(b,geom=[f for f in b.faces if (h[f.verts[0].index]&h[f.verts[1].index]&h[f.verts[2].index]&on)],context='FACES');b.to_mesh(me)
s=bpy.context.scene;ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=460;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO'
B=[(None,0,(0,-1,.05),1.08),('Idle',.3,(0,-1,.1),1.08),('Idle',.3,(-.8,-.6,.1),1.08),('Idle',.3,(0,1,.1),1.08)]
near=[('Idle',.3,(0,-1,.02),.27),('Idle',.3,(-.7,-.7,.05),.27),('Idle',.3,(1,-.1,.05),.27),('Idle',.3,(0,1,.1),.27)]
shots=near if kind=='dekat' else B if kind=='diam' else B+[('Walking',.25,(-.8,-.6,.15),1.08),('Running',.3,(-.9,-.4,.1),1.08),('Hoeing',.45,(-.8,-.6,.15),1.08),('Sickle',.5,(-.3,-.9,.2),1.08),('Chopping Tree',.4,(-.7,-.7,.1),1.08),('Hold Two Hands',.5,(-.6,-.8,.15),1.08),('Riding Idle',.5,(-.8,-.6,.1),1.08),('Pick Up From Floor',.5,(-.8,-.6,.1),1.08)]
for i,(a,t,d,sc) in enumerate(shots):
    if a:
        act=next(x for x in bpy.data.actions if x.name.endswith('| '+a));rig.animation_data_create();rig.animation_data.action=act
        if act.slots:rig.animation_data.action_slot=act.slots[0]
        f=act.frame_range;s.frame_set(int(f[0]+(f[1]-f[0])*t))
    h=rig.matrix_world@rig.pose.bones['mixamorig:Hips'].head;mid=Vector((h.x,h.y,.52))
    if sc<.5:mid=rig.matrix_world@rig.pose.bones['mixamorig:Head'].head+Vector((0,0,.06))
    v=Vector(d).normalized();cd.ortho_scale=sc;c.location=mid+v*4;c.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True)
