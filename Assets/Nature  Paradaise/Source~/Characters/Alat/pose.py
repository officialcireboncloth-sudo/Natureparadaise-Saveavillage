# pose.py -- folder lama|baru keluaran : the same actions on the old or new body
import bpy,sys,math
from mathutils import Vector
D,which,out=sys.argv[sys.argv.index('--')+1:][:3]
bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');rig=bpy.data.objects['Armature']
for o in bpy.data.objects:
    if o.type=='MESH':o.hide_render=(o.name=='PlayerModel')!=(which=='lama') or o.name.startswith('cs_')
s=bpy.context.scene;s.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'CYCLES';w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.8,.8,.82,1);w.node_tree.nodes['Background'].inputs[1].default_value=.75;sl=bpy.data.objects.new('m',bpy.data.lights.new('m','SUN'));sl.data.energy=1.6;sl.rotation_euler=(.9,0,-.3);s.collection.objects.link(sl);[setattr(n.inputs['Roughness'],'default_value',.9) for m in bpy.data.materials if m.node_tree for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'];s.render.resolution_x=460;s.render.resolution_y=480;s.view_settings.view_transform='Standard';s.view_settings.exposure=0
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';cd.ortho_scale=1.08
shots=[(None,0,(0,-1,.05)),('Idle',.3,(0,-1,.1)),('Idle',.3,(-.8,-.6,.1)),('Idle',.3,(0,1,.1)),('Walking',.25,(-.8,-.6,.15)),('Running',.3,(-.9,-.4,.1)),('Hoeing',.45,(-.8,-.6,.15)),('Sickle',.5,(-.3,-.9,.2)),('Chopping Tree',.4,(-.7,-.7,.1)),('Hold Two Hands',.5,(-.6,-.8,.15)),('Riding Idle',.5,(-.8,-.6,.1)),('Pick Up From Floor',.5,(-.8,-.6,.1))]
for i,(a,t,d) in enumerate(shots):
    if a:
        act=next(x for x in bpy.data.actions if x.name.endswith('| '+a));rig.animation_data_create();rig.animation_data.action=act
        if hasattr(rig.animation_data,'action_slot') and act.slots:rig.animation_data.action_slot=act.slots[0]
        f=act.frame_range;s.frame_set(int(f[0]+(f[1]-f[0])*t))
    h=rig.matrix_world@rig.pose.bones['mixamorig:Hips'].head;mid=Vector((h.x,h.y,.52));v=Vector(d).normalized();c.location=mid+v*4;c.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True)
