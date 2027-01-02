import bpy,sys,numpy as np
from mathutils import Vector,bvhtree
D,g,x0,x1,z0,z1=sys.argv[sys.argv.index('--')+1:];bpy.ops.wm.open_mainfile(filepath=f'{D}/bj_cewek_{g}.blend');o=bpy.data.objects['Baju'];me=o.data;v=[q.co[:] for q in me.vertices];T=bvhtree.BVHTree.FromPolygons(v,[tuple(p.vertices) for p in me.polygons])
im=next(n.image for n in me.materials[0].node_tree.nodes if n.type=='TEX_IMAGE');px=np.array(im.pixels[:]).reshape(1024,1024,4);uv=me.uv_layers.active.data
for z in np.linspace(float(z0),float(z1),5):
    for x in np.linspace(float(x0),float(x1),7):
        p=Vector((x,1,z));s=''
        for k in range(3):
            h=T.ray_cast(p,Vector((0,-1,0)))
            if h[0] is None or h[0].y<-.02:break
            f=me.polygons[h[2]];u=np.mean([uv[l].uv[:] for l in f.loop_indices],0);c=px[int(u[1]*1024)%1024,int(u[0]*1024)%1024,:3];s+=f' y{h[0].y:.4f} n{h[1].y:+.1f} c{c[0]:.2f},{c[1]:.2f},{c[2]:.2f}';p=h[0]-Vector((0,1e-5,0))
        print('ND',round(x,3),round(z,3),s)
