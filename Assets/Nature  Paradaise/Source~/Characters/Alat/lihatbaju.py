# lihatbaju.py D prefix first who hair part+part ... : dressed body, five photos per outfit
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,pre,first,who,hair=a[:5];n=int(first)
for fit in a[5:]:
    bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend');S=s=bpy.context.scene;body=next(x for x in bpy.data.objects if x.type=='MESH' and x.name.startswith(who+'3'));hid=np.zeros(len(body.data.vertices),bool)
    G=[]
    for g in fit.split('+'):
        with bpy.data.libraries.load(f'{D}/bj_{who}_{g}.blend') as (x,y):y.objects=['Baju']
        S.collection.objects.link(y.objects[0]);G.append(y.objects[0]);hid|=np.load(f'{D}/bj_{who}_{g}.npy')
    if len(G)>1:  # waist under the top is not drawn
        from mathutils import bvhtree
        T=bvhtree.BVHTree.FromPolygons([q.co[:] for q in G[0].data.vertices],[tuple(p.vertices) for p in G[0].data.polygons]);lo=min(q.co.z for q in G[0].data.vertices)
        ang=lambda p:int((np.arctan2(p.x,p.y)/(2*np.pi)+.5)*40)%40;hem=np.full(40,9.)
        for q in G[0].data.vertices:
            if abs(q.co.x)<.17:k=ang(q.co);hem[k]=min(hem[k],q.co.z)
        hem=np.max([np.roll(hem,d) for d in(-1,0,1)],0)
        b=bmesh.new();b.from_mesh(G[1].data);bmesh.ops.delete(b,geom=[q for q in b.verts if q.co.z>hem[ang(q.co)]+.012],context='VERTS');b.to_mesh(G[1].data);b.free()
    b=bmesh.new();b.from_mesh(body.data);b.verts.ensure_lookup_table();bmesh.ops.delete(b,geom=[b.verts[i] for i in np.where(hid)[0]],context='VERTS');b.to_mesh(body.data);b.free()
    ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=400;s.render.resolution_y=480;s.view_settings.view_transform='Standard';cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO';cd.ortho_scale=1.06
    for d in((0,-1,.03),(.75,-.66,.1),(1,.05,.05),(.6,.8,.1),(0,1,.05)):
        d=Vector(d).normalized();c.location=Vector((0,0,.5))+d*4;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/{pre}_{n:03d}.png';bpy.ops.render.render(write_still=True);n+=1
