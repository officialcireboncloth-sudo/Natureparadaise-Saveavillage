import bpy,sys,bmesh,numpy as np
D,w,n=sys.argv[sys.argv.index('--')+1:];bpy.ops.wm.open_mainfile(filepath=f'{D}/bj_{w}_{n}.blend');b=bmesh.new();b.from_mesh(bpy.data.objects['Baju'].data);seen=set()
for e in b.edges:
    if not e.is_boundary or e in seen:continue
    st=[e];c=[];seen.add(e)
    while st:
        x=st.pop();c.append(x)
        for q in x.verts:
            for y in q.link_edges:
                if y.is_boundary and y not in seen:seen.add(y);st.append(y)
    p=np.array([q.co[:] for x in c for q in x.verts])
    if p[:,1].mean()<0 or 1:print('LUB',n,len(c),round(sum(x.calc_length() for x in c),3),p.min(0).round(3),p.max(0).round(3))
