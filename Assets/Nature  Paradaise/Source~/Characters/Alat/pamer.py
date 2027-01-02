# pamer.py D prefix first who mode hair... : beauty shots; mode w = six hair colours
import bpy,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,pre,first,who,mode=a[:5];src=open(D+'/coba_mata.py').read();exec(src[src.index('def pic('):src.index('al,ey=')]);n=int(first);BASE=np.array([.30,.19,.14]);COL=[(.10,.09,.10),(.62,.43,.20),(.58,.20,.09),(.80,.42,.52),(.20,.34,.60),(.72,.72,.74)] if mode=='w' else [BASE]
lin=lambda c:np.where(c<.04045,c/12.92,((c+.055)/1.055)**2.4)
for hi,hair in enumerate(a[5:]):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend');S=s=bpy.context.scene;q=(hi+(0 if who=='cewek' else 1))%5+1
    ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=400;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=.29
    pic(bpy.data.objects['Mata'],f'{D}/mata/{who}_mata{q}.png',None,(.36,.20,.10));d=Vector((.28,-1,.04)).normalized();c.location=Vector((0,0,.905))+d*4;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();store={}
    for col in COL:
        r=np.array(col)/BASE;pic(bpy.data.objects['Alis'],f'{D}/mata/{who}_alis{q}.png',np.array(col)*.62+.02)
        if mode=='w':
            for o in S.objects:
                if o.type!='MESH' or o.name in('Mata','Alis') or o.dimensions.x>.9:continue
                for m in o.data.materials:
                    b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED')
                    for x in m.node_tree.nodes:
                        if x.type=='TEX_IMAGE':
                            im=x.image;k=im.name
                            if k not in store:store[k]=np.array(im.pixels[:],np.float32).reshape(-1,4)
                            p=store[k].copy();p[:,:3]=np.clip(p[:,:3]*r,0,1);im.pixels.foreach_set(p.ravel());im.update()
                    if not b.inputs['Base Color'].links:b.inputs['Base Color'].default_value=(*lin(np.array(col)*.88),1)
                at=o.data.attributes.get('warna')
                if at:
                    if o.name not in store:z=np.empty(len(at.data)*4,np.float32);at.data.foreach_get('color',z);store[o.name]=z.reshape(-1,4)
                    z=store[o.name].copy();z[:,:3]*=lin(np.array(col))/lin(BASE);at.data.foreach_set('color',z.ravel());o.data.update()
        s.render.filepath=f'{D}/{pre}_{n:02d}.png';bpy.ops.render.render(write_still=True);n+=1
