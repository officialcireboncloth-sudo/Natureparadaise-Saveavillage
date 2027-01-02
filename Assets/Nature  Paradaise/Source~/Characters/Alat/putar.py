# putar.py D who out folder name... : one garment on the body in rest pose, seen from 6 sides, close; red = open edges inside the cloth
import bpy,sys,json,struct,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,who,out=a[:3];I=f'{D}/keluar/{who.capitalize()}';order=json.load(open(f'{D}/keluar/{who}_urut.json'));kind={l.split()[1]:l.split()[2] for l in open(D+'/bj.txt') if l.split() and l.split()[0]==who};bpy.ops.wm.read_factory_settings(use_empty=True);S=bpy.context.scene
def read(n,on=0):
    b=open(f'{I}/{n}.bin','rb').read();nv,nt=struct.unpack('<ii',b[:8]);v=np.frombuffer(b,'<f4',nv*3,8).reshape(-1,3);nn=np.frombuffer(b,'<f4',nv*3,8+nv*12).reshape(-1,3);uv=np.frombuffer(b,'<f4',nv*2,8+nv*24).reshape(-1,2);t=np.frombuffer(b,'<i4',nt*3,8+nv*64).reshape(-1,3);h=np.frombuffer(b,'<i8',nt,8+nv*64+nt*12);return v,nn,uv,t[(h&on)==0]
def mesh(n,pic,on):
    v,nn,uv,t=read(n,on);m=bpy.data.meshes.new(n);m.from_pydata(v.tolist(),[],t.tolist());u=m.uv_layers.new(name='UVMap');u.data.foreach_set('uv',uv[t.ravel()].ravel());m.polygons.foreach_set('use_smooth',[True]*len(t));m.normals_split_custom_set_from_vertices(nn.tolist());q=bpy.data.objects.new(n,m);S.collection.objects.link(q);mt=bpy.data.materials.new(n);mt.use_nodes=True;bs=next(x for x in mt.node_tree.nodes if x.type=='BSDF_PRINCIPLED');tx=mt.node_tree.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(f'{I}/{pic}');mt.node_tree.links.new(tx.outputs[0],bs.inputs['Base Color']);bs.inputs['Roughness'].default_value=.9;m.materials.append(mt);return q
S.render.engine='BLENDER_EEVEE';S.render.resolution_x=S.render.resolution_y=360;S.view_settings.view_transform='Standard';S.world=bpy.data.worlds.new('w');S.world.use_nodes=True;bg=next((n for n in S.world.node_tree.nodes if n.type=='BACKGROUND'),None) or S.world.node_tree.nodes.new('ShaderNodeBackground');bg.inputs[0].default_value=(.55,.66,.64,1);bg.inputs[1].default_value=.8
l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN'));l.data.energy=2.2;S.collection.objects.link(l);cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';i=0
for n in a[3:]:
    on=1<<order.index(n);qs=[mesh('Badan','Badan.jpg',on),mesh(n,n+'.jpg',0)];v=np.array([x.co[:] for x in qs[1].data.vertices]);top=kind[n]=='atas';z=(v[:,2].min()+v[:,2].max())/2;cd.ortho_scale=max(np.ptp(v[:,2])*1.12,.34 if top else .30)
    for k in range(6):
        g=k*np.pi/3+(0 if k%3 else 0);d=Vector((np.sin(g),-np.cos(g),.12)).normalized();c.location=Vector((0,.02,z))+d*3;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();l.rotation_euler=(Vector((-d.x*.8+d.y*.5,-d.y*.8-d.x*.5,-.7))).to_track_quat('-Z','Y').to_euler();S.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True);i+=1
    [bpy.data.objects.remove(q) for q in qs]
