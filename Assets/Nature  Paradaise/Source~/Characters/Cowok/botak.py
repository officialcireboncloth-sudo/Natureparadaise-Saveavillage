# Gives the head a whole scalp, so the character is bald and any hair can sit on top. Saves bagian2.blend
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/bagian.blend');o=bpy.data.objects['tripo_part_12'];me=o.data;me.uv_layers[0].name='UVMap'
im=next(i for i in bpy.data.images if 'part_12_' in i.name);W,H=im.size;px=np.array(im.pixels[:]).reshape(H,W,4)[...,:3]
bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0004)
# only the one big surface: stray crumbs go
seen={};groups=[]
for v in bm.verts:
    if v in seen:continue
    g=[v];seen[v]=1
    for q in g:
        for e in q.link_edges:
            w=e.other_vert(q)
            if w not in seen:seen[w]=1;g.append(w)
    groups.append(g)
groups.sort(key=len);print('PULAU',[len(g) for g in groups][-6:]);bmesh.ops.delete(bm,geom=[v for g in groups[:-1] for v in g],context='VERTS')
def loops():
    es={e for e in bm.edges if e.is_boundary};r=[]
    while es:
        e=es.pop();l=[e];st=list(e.verts)
        while st:
            v=st.pop()
            for x in v.link_edges:
                if x in es:es.remove(x);l.append(x);st.append(x.other_vert(v))
        r.append(l)
    return sorted(r,key=len)
L=loops();print('LUBANG',[(len(l),[round(x,3) for x in (sum((e.verts[0].co for e in l),Vector())/len(l))]) for l in L])
top=[l for l in L if sum(e.verts[0].co.z for e in l)/len(l)>.80]
# the skull: an ellipsoid through the forehead and the rim under the hair
rim={v for l in top for e in l for v in e.verts};P=np.array([v.co[:] for v in bm.verts]);R=np.array([v.co[:] for v in rim]);print('TEPI',R.min(0).round(3),R.max(0).round(3),'KEPALA',P[P[:,2]>.85].min(0).round(3),P[P[:,2]>.85].max(0).round(3))
