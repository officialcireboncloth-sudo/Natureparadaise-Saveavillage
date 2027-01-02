import bpy,sys,math,numpy as np
from mathutils import Matrix
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[-1]+'/tripo/bagian.fbx');R=Matrix.Rotation(-math.pi/2,4,'Z')
for o in bpy.data.objects:
    if o.type!='MESH':print('LAIN',o.name,o.type);continue
    me=o.data;me.transform(R@o.matrix_world);o.parent=None;o.matrix_world=Matrix.Identity(4);v=np.array([x.co[:] for x in me.vertices]);ed={}
    for p in me.polygons:
        for a,b in p.edge_keys:ed[(a,b)]=ed.get((a,b),0)+1
    print('BAGIAN',o.name,len(v),len(me.polygons),'lo',v.min(0).round(3),'hi',v.max(0).round(3),'tepi',sum(c==1 for c in ed.values()),[x.name for x in me.materials],len(me.uv_layers))
print('GAMBAR',[(i.name,tuple(i.size)) for i in bpy.data.images])
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1]+'/bagian.blend')
