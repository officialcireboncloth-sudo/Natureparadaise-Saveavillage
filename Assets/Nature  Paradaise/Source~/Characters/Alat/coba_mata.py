# coba_mata.py D who : every eye and brow on the clean head
import bpy,sys,numpy as np
from mathutils import Vector
D,who=sys.argv[-2:];bpy.ops.wm.open_mainfile(filepath=f'{D}/{who}3.blend');S=bpy.context.scene;o=next(x for x in bpy.data.objects if x.type=='MESH');W=.136;Z0=.908
[bpy.data.objects.remove(x) for x in list(bpy.data.objects) if x is not o]
v=np.array([q.co[:] for q in o.data.vertices]);nv=np.array([q.normal[:] for q in o.data.vertices])
def layer(name,off):
    F=[p.vertices[:] for p in o.data.polygons if p.normal.y<-.12 and v[list(p.vertices)][:,2].min()>.882 and v[list(p.vertices)][:,2].max()<.955 and abs(v[list(p.vertices)][:,0]).max()<.060 and v[list(p.vertices)][:,1].max()<-.01];ix=sorted({i for f in F for i in f});mp={i:k for k,i in enumerate(ix)}
    m=bpy.data.meshes.new(name);m.from_pydata([tuple(v[i]+nv[i]*off+np.array([0,-off*.6,0])) for i in ix],[],[tuple(mp[i] for i in f) for f in F]);u=m.uv_layers.new(name='UV');u.data.foreach_set('uv',np.array([((m.vertices[l.vertex_index].co.x+W/2)/W,(m.vertices[l.vertex_index].co.z-Z0+W/2)/W) for l in m.loops],np.float32).ravel());m.polygons.foreach_set('use_smooth',[True]*len(F));x=bpy.data.objects.new(name,m);S.collection.objects.link(x);return x
def pic(x,file,tint=None,iris=None):
    im=bpy.data.images.load(file,check_existing=False);p=np.array(im.pixels[:],np.float32).reshape(2048,2048,4)
    if tint is not None:p[...,:3]*=np.array(tint)*1.7
    if iris is not None:
        k=bpy.data.images.load(file.replace('.png','_iris.png'));k=np.array(k.pixels[:],np.float32).reshape(2048,2048,4)[...,:1];L=p[...,:3].max(-1,keepdims=True);white=np.clip((L-.90)/.08,0,1);p[...,:3]=p[...,:3]*(1-k)+k*(white*p[...,:3]+(1-white)*np.clip(np.array(iris)*L*2.0+.25*np.clip(L-.55,0,1),0,1))
    n=bpy.data.images.new(x.name,2048,2048,alpha=True);n.pixels.foreach_set(p.ravel());n.update();n.pack();m=bpy.data.materials.new(x.name);m.use_nodes=True;nt=m.node_tree;b=next(q for q in nt.nodes if q.type=='BSDF_PRINCIPLED');t=nt.nodes.new('ShaderNodeTexImage');t.image=n;nt.links.new(t.outputs['Color'],b.inputs['Base Color']);nt.links.new(t.outputs['Alpha'],b.inputs['Alpha']);b.inputs['Roughness'].default_value=.55;m.surface_render_method='BLENDED';x.data.materials.clear();x.data.materials.append(m)
al,ey=layer('Alis',.0004),layer('Mata',.0007);p_=dict(cowok=[(.22,.14,.10),(.36,.20,.10)],cewek=[(.30,.17,.12),(.45,.24,.12)])[who]
s=S;ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=420;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=.17
for i in range(1,6):
    pic(al,f'{D}/mata/{who}_alis{i}.png',p_[0]);pic(ey,f'{D}/mata/{who}_mata{i}.png',None,p_[1])
    if i==1:bpy.ops.wm.save_as_mainfile(filepath=f'{D}/{who}4.blend')
    for j,d in enumerate([(0,-1,0),(.7,-.7,.02)]):
        d=Vector(d).normalized();c.location=Vector((0,0,.905))+d*3;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/cm_{int(who=="cewek")}{j}{i}.png';bpy.ops.render.render(write_still=True)
