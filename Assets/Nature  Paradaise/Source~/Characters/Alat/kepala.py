import bpy,sys
from mathutils import Vector
D,f,names,out=sys.argv[sys.argv.index('--')+1:][:4];bpy.ops.wm.open_mainfile(filepath=D+'/'+f)
for o in bpy.data.objects:o.hide_render=o.name not in names.split(',')
pts=[o.matrix_world@Vector(c) for o in bpy.data.objects if not o.hide_render for c in o.bound_box];mid=sum(pts,Vector())/len(pts)
s=bpy.context.scene;s.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'CYCLES';w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.8,.8,.82,1);w.node_tree.nodes['Background'].inputs[1].default_value=.75;sl=bpy.data.objects.new('m',bpy.data.lights.new('m','SUN'));sl.data.energy=1.6;sl.rotation_euler=(.9,0,-.3);s.collection.objects.link(sl);[setattr(n.inputs['Roughness'],'default_value',.9) for m in bpy.data.materials if m.node_tree for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'];s.render.resolution_x=s.render.resolution_y=420;s.view_settings.view_transform='Standard';s.view_settings.exposure=0
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);s.collection.objects.link(c);s.camera=c;cd.type='ORTHO';cd.ortho_scale=.24
for i,d in enumerate([(.323,-.946,.03),(-.45,-.9,.1),(1,.1,.1),(-.6,.6,.5)]):
    v=Vector(d).normalized();c.location=mid+v*3;c.rotation_euler=(-v).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True)
