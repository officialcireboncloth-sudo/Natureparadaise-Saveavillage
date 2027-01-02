# gerak.py D who out "hair top bottom shoes" ... : the exported pieces posed on the player's bones, seen from the front side and behind
import bpy,sys,json,struct,math,numpy as np
from mathutils import Matrix,Vector,Euler
a=sys.argv[sys.argv.index('--')+1:];D,who,out=a[:3];I=f'{D}/keluar/{who.capitalize()}';order=json.load(open(f'{D}/keluar/{who}_urut.json'));bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');S=bpy.context.scene;rig=bpy.data.objects['Armature']
for o in list(bpy.data.objects):
    if o.type=='MESH':bpy.data.objects.remove(o)
if rig.animation_data:rig.animation_data.action=None
for b in rig.pose.bones:
    b.matrix_basis=Matrix.Identity(4)
def mesh(n,pic,on):
    b=open(f'{I}/{n}.bin','rb').read();nv,nt=struct.unpack('<ii',b[:8]);o=8
    def r(k,t,s):
        nonlocal o;x=np.frombuffer(b,t,k,o);o+=x.nbytes;return x.reshape(-1,s)
    v=r(nv*3,'<f4',3);r(nv*3,'<f4',3);uv=r(nv*2,'<f4',2);ids=r(nv*4,'<i4',4);w=r(nv*4,'<f4',4);t=r(nt*3,'<i4',3);h=r(nt,'<i8',1)[:,0];t=t[(h&on)==0];m=bpy.data.meshes.new(n);m.from_pydata(v.tolist(),[],t.tolist());u=m.uv_layers.new(name='UVMap');u.data.foreach_set('uv',uv[t.ravel()].ravel());m.polygons.foreach_set('use_smooth',[True]*len(t));q=bpy.data.objects.new(n,m);S.collection.objects.link(q);names=open(f'{I}/{n}.txt').read().split('\n')
    for j,nm in enumerate(names):
        g=q.vertex_groups.new(name='mixamorig:'+nm)
        for k in range(4):
            for i in np.where((ids[:,k]==j)&(w[:,k]>.004))[0]:g.add([int(i)],float(w[i,k]),'ADD')
    q.modifiers.new('a','ARMATURE').object=rig;mt=bpy.data.materials.new(n);mt.use_nodes=True;bs=next(x for x in mt.node_tree.nodes if x.type=='BSDF_PRINCIPLED');tx=mt.node_tree.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(f'{I}/{pic}');mt.node_tree.links.new(tx.outputs[0],bs.inputs['Base Color']);bs.inputs['Roughness'].default_value=.85
    if pic.endswith('png'):mt.node_tree.links.new(tx.outputs[1],bs.inputs['Alpha'])
    m.materials.append(mt);return q
def turn(n,x=0,y=0,z=0):  # world axes
    b=rig.pose.bones['mixamorig:'+n];bpy.context.view_layer.update();h=b.matrix.translation.copy();R=(rig.matrix_world.inverted().to_3x3()@Euler((x,y,z)).to_matrix()@rig.matrix_world.to_3x3()).normalized().to_4x4();b.matrix=Matrix.Translation(h)@R@Matrix.Translation(-h)@b.matrix;bpy.context.view_layer.update()
def pose(k):
    for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
    if k==0:
        for s,q in(('Left',1),('Right',-1)):turn(s+'Arm',y=.62*q);turn(s+'ForeArm',y=.2*q)
    if k==1:
        turn('LeftArm',y=.95);turn('RightArm',y=-.95);turn('LeftArm',x=.7);turn('RightArm',x=-.7);turn('LeftForeArm',x=-.6);turn('RightForeArm',x=-.9);turn('LeftUpLeg',x=-.65);turn('LeftLeg',x=.5);turn('RightUpLeg',x=.5);turn('RightLeg',x=.45);turn('Spine',x=.1)
    if k==2:
        turn('Spine',x=.35);turn('Spine1',x=.25)
        for s,q in(('Left',1),('Right',-1)):turn(s+'Arm',y=.3*q);turn(s+'Arm',z=-1.0*q);turn(s+'ForeArm',z=-.4*q);turn(s+'UpLeg',x=-.5);turn(s+'Leg',x=.6)
S.render.engine='BLENDER_EEVEE';S.render.resolution_x=S.render.resolution_y=430;S.view_settings.view_transform='Standard'
if not S.world:S.world=bpy.data.worlds.new('w')
S.world.use_nodes=True;bg=next((n for n in S.world.node_tree.nodes if n.type=='BACKGROUND'),None) or S.world.node_tree.nodes.new('ShaderNodeBackground');bg.inputs[0].default_value=(.55,.66,.64,1);bg.inputs[1].default_value=.75
l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN'));l.data.energy=2.4;l.rotation_euler=(.8,.15,-.5);S.collection.objects.link(l);cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=1.12
i=0
for s in a[3:]:
    hair,top,bot,shoe=s.split();on=(1<<order.index(top))|(1<<order.index(bot))|((1<<len(order)) if shoe!='-' else 0);qs=[mesh('Badan','Badan.jpg',on),mesh('Mata','Mata1.png',0),mesh('Alis','Alis1.png',0),mesh(hair,hair+'.jpg',0),mesh(top,top+'.jpg',on),mesh(bot,bot+'.jpg',on)]+([mesh('bot','bot.jpg',on)] if shoe!='-' else [])
    for nm,at,d,z,sc in(('Idle',.3,(.5,-1,.25),.12,.42),('Idle',.3,(-1,-.15,.15),.12,.42),('Walking',.3,(.8,-.7,.2),.12,.5),('Idle',.3,(.3,-1,.1),.5,1.12),('Walking',.55,(.8,-.7,.1),.5,1.12),('Idle',.3,(.2,-1,.05),.87,.36)):
        act=next(x for x in bpy.data.actions if x.name.endswith('| '+nm));rig.animation_data_create();rig.animation_data.action=act
        if act.slots:rig.animation_data.action_slot=act.slots[0]
        fr=act.frame_range;S.frame_set(int(fr[0]+(fr[1]-fr[0])*at));p=rig.matrix_world@rig.pose.bones['mixamorig:Hips'].head;cd.ortho_scale=sc;d=Vector(d).normalized();c.location=Vector((p.x,p.y,z))+d*3;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();S.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True);i+=1
    [bpy.data.objects.remove(q) for q in qs]
