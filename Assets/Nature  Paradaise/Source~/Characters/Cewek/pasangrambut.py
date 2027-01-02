# pasangrambut.py -- D first body hair sx sy sz dx dy dz : puts one hairstyle on one bald head and photographs it
import bpy,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,first,who,hair=a[:4];sx,sy,sz,dx,dy,dz=map(float,a[4:10]);bpy.ops.wm.open_mainfile(filepath=f'{D}/{who}.blend');S=bpy.context.scene;o=next(x for x in bpy.data.objects if x.type=='MESH')
def turn(o):
    v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);o.parent=None;o.matrix_world.identity();v=np.stack([v[:,1],-v[:,0],v[:,2]],1);o.data.vertices.foreach_set('co',v.astype(np.float32).ravel());o.data.update();return v
v=turn(o);me=o.data
if who=='cewek':  # lashes that stick out sideways are laid flat on the skin
    fr=v[:,1]<0;ax=abs(v[:,0]);up=v[fr&(abs(v[:,2]-.932)<.006)];dn=v[fr&(abs(v[:,2]-.888)<.006)];surf=lambda r,x:np.interp(x,np.arange(0,.056,.004),[r[abs(abs(r[:,0])-k)<.005][:,1].min() if (abs(abs(r[:,0])-k)<.005).any() else 0 for k in np.arange(0,.056,.004)])
    box=fr&(ax>.033)&(ax<.062)&(v[:,2]>.897)&(v[:,2]<.926);base=(surf(up,ax)+surf(dn,ax))/2;flap=box&(ax<.056)&(v[:,1]<base-.0010);print('BULU',int(flap.sum()));v[flap,1]=base[flap]+.001;v[flap,0]=np.sign(v[flap,0])*np.minimum(ax[flap],.050);ed=np.array([e.vertices[:] for e in me.edges]);ed=np.concatenate([ed,ed[:,::-1]]);dg=np.maximum(np.bincount(ed[:,0],minlength=len(v)),1)[:,None];ax=abs(v[:,0]);k=(np.clip((ax-.036)/.004,0,1)*np.clip((.060-ax)/.004,0,1)*np.clip(1-abs(v[:,2]-.911)/.020,0,1)**.5*(v[:,1]<0))[:,None]
    for _ in range(80):q=np.zeros_like(v);np.add.at(q,ed[:,0],v[ed[:,1]]);v=v+(q/dg-v)*.6*k
    me.vertices.foreach_set('co',v.astype(np.float32).ravel());me.update()
    m=bpy.data.materials.new('kulit');m.use_nodes=True;b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');im=[n.image for n in me.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=me.uv_layers[0].data;c=[px[int(uv[l].uv[1]*im.size[1])%im.size[1],int(uv[l].uv[0]*im.size[0])%im.size[0],:3] for p in me.polygons for l in p.loop_indices if abs(abs(v[me.loops[l].vertex_index,0])-.042)<.006 and abs(v[me.loops[l].vertex_index,2]-.885)<.006 and v[me.loops[l].vertex_index,1]<0]
    c=np.median(np.array(c),0);b.inputs['Base Color'].default_value=(*(np.where(c<.04045,c/12.92,((c+.055)/1.055)**2.4)),1);b.inputs['Roughness'].default_value=.9;me.materials.append(m)
    for p in me.polygons:
        ce=v[list(p.vertices)].mean(0)
        if sum(flap[i] for i in p.vertices)>=2 or (.0395<abs(ce[0])<.056 and abs(ce[2]-.911)<.014 and ce[1]<0):p.material_index=len(me.materials)-1
if hair=='ikal':
    with bpy.data.libraries.load(D+'/cowok.blend') as (x,y):y.objects=['Rambut']
    h=y.objects[0];S.collection.objects.link(h);h.modifiers.clear();w=np.array([(h.matrix_world@q.co)[:] for q in h.data.vertices]);h.parent=None;h.matrix_world.identity();w-=np.array([.004,.0164,.953])
else:
    with bpy.data.libraries.load(f'{D}/{hair}.blend') as (x,y):y.objects=[n for n in x.objects if n.startswith('tripo')]
    h=y.objects[0];S.collection.objects.link(h);bpy.context.view_layer.update();
    if hair in('rpanjang','rlurus'):  # a grey face plate came with it
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3];grey=(c[:,0]-c[:,2])/np.maximum(c[:,0],.01)<.27
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();wv=[h.matrix_world@f.calc_center_median() for f in b.faces];n_=np.array([(h.matrix_world.to_3x3()@f.normal)[:] for f in b.faces]);p_=np.array([q[:] for q in wv]);f_=p_[grey&(n_[:,0]>.9)];lo,hi=np.percentile(f_,2,0),np.percentile(f_,98,0);print('RAMBUT papan',int(grey.sum()),lo.round(3),hi.round(3))
        k=grey&(p_[:,0]>lo[0]-.16)&(abs(p_[:,1])<max(abs(lo[1]),hi[1])+.03)&(p_[:,2]>lo[2]-.03)&(p_[:,2]<hi[2]-.03);on=set(np.where(k)[0].tolist());edge=set(on)
        for _ in range(4):edge={x.index for i in edge for e in b.faces[i].edges for x in e.link_faces if x.index not in on and (c[x.index,0]-c[x.index,2])/max(c[x.index,0],.01)<.42};on|=edge
        bmesh.ops.delete(b,geom=[b.faces[i] for i in on],context='FACES');b.to_mesh(hm);b.free()
    w=turn(h);print('RAMBUT',hair,w.min(0).round(3),w.max(0).round(3));w-=np.array([(w[:,0].min()+w[:,0].max())/2,0,w[:,2].max()])
w=w*np.array([sx,sy,sz])+np.array([dx,dy,dz]);
back,spread=(list(map(float,a[10:12]))+[0,0])[:2];q=np.clip((.985-w[:,2])/.05,0,1);rear=np.clip((w[:,1]-.0)/.06,0,1);w[:,1]+=np.maximum(w[:,1]+.02,0)*back*(.25+.75*q);w[:,2]-=(back>0)*rear*q*.034;g=np.clip((1.0-w[:,2])/.075,0,1);f=np.clip((-w[:,1]-.02)/.05,0,1);w[:,0]+=np.tanh(w[:,0]/.018)*spread*(f*f*(3-2*f))*(g*g*(3-2*g))
h.data.vertices.foreach_set('co',w.astype(np.float32).ravel());h.data.update()
if hair in('rpanjang','rlurus'):
    import bmesh
    b=bmesh.new();b.from_mesh(h.data);bmesh.ops.delete(b,geom=[f for f in b.faces if (lambda c:abs(c.x)<.056 and .822<c.z<.885 and c.y<.02 and not(c.y<-.075))(f.calc_center_median())],context='FACES');b.to_mesh(h.data);b.free()
for p in h.data.polygons:p.use_smooth=True
bpy.ops.wm.save_as_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend')
s=S;ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=560;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO'
for i,(d,sc,z) in enumerate([((.12,-1,.02),.30,.90),((.7,-.75,.04),.30,.90),((1,.1,.04),.30,.90),((.15,-1,.03),1.08,.5)]):
    d=Vector(d).normalized();cd.ortho_scale=sc;m=Vector((0,0,z));c.location=m+d*5;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/tn_{int(first)+i:02d}.png';bpy.ops.render.render(write_still=True)
