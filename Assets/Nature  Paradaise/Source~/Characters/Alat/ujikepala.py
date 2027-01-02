# ujikepala.py D first who hair... : each hair on 4 head shapes with changing eyes and brows, measured and photographed
import bpy,sys,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:];D,first,who=a[:3];src=open(D+'/coba_mata.py').read();exec(src[src.index('def pic('):src.index('al,ey=')].replace('bpy.data.images.load(file,check_existing=False)','bpy.data.images.load(file)'))
n=int(first)
for hi,hair in enumerate(a[3:]):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend');S=s=bpy.context.scene;M=[o for o in bpy.data.objects if o.type=='MESH'];bd=next(o for o in M if o.dimensions.x>.9);base={o:np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]) for o in M}
    ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=230;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO'
    for k,sh in enumerate(['oval','bulat','panjang','rahang']):
        out={}
        for o,v in base.items():
            h=v-np.array([0,.0,.858]);on=np.clip((v[:,2]-.835)/.03,0,1) if o is bd else np.ones(len(v));low=np.clip((.055-h[:,2])/.05,0,1);d=np.zeros_like(v)
            if k==1:d=np.stack([h[:,0]*.07,h[:,1]*.03,-h[:,2]*.035],1)
            if k==2:d=np.stack([-h[:,0]*.045,0*low,h[:,2]*.06],1)
            if k==3:d=np.stack([h[:,0]*.10*low,0*low,0*low],1)
            w=v+d*on[:,None];out[o]=w;o.data.vertices.foreach_set('co',w.astype(np.float32).ravel());o.data.update()
        hs=[o for o in M if o is not bd and o.name not in('Mata','Alis')];E=[BVHTree.FromPolygons([tuple(q) for q in out[o]],[tuple(p.vertices) for p in o.data.polygons]) for o in hs];bv=out[bd];sk=bv[(abs(bv[:,0])<.075)&(((bv[:,1]>.01)&(bv[:,2]>.935))|(bv[:,2]>.985*bv[:,2].max()))];sk=sk[::max(1,len(sk)//500)];C=np.array([0,0,.925])
        bald=np.mean([not any(e.ray_cast(Vector(p),Vector(p-C).normalized(),.15)[0] for e in E) for p in sk])*100
        me_=out[next(o for o in M if o.name=='Mata')];cx,cz=(.0272,.9065) if who=='cewek' else (.0242,.9186);sc=(np.array([1,1.07,.955,1])[k],np.array([0,-.035,.06,0])[k]);cz2=cz+(cz-.858)*sc[1];eye=[]
        for g in(-1,1):eye.append(np.mean([any(e.ray_cast(Vector((g*cx*sc[0]+x,-.5,cz2+z)),Vector((0,1,0)),.47)[0] for e in E) for x in np.linspace(-.007,.007,6) for z in np.linspace(-.005,.005,5)])*100)
        q=(hi+k)%5+1;print('UJI %-12s %-8s botak %3.0f  pupil %3.0f/%3.0f'%(hair,sh,bald,*eye));pic(bpy.data.objects['Mata'],f'{D}/mata/{who}_mata{q}.png',None,(.36,.20,.10));pic(bpy.data.objects['Alis'],f'{D}/mata/{who}_alis{q}.png',(.24,.15,.11))
        for d in((0,-1,.02),(.68,-.73,.04)):
            d=Vector(d).normalized();cd.ortho_scale=.27;c.location=Vector((0,0,.915))+d*4;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/uk_{n:03d}.png';bpy.ops.render.render(write_still=True);n+=1
