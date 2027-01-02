# pasangrambut.py -- D first body hair sx sy sz dx dy dz : puts one hairstyle on one bald head and photographs it
import bpy,sys,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];D,first,who,hair=a[:4];sx,sy,sz,dx,dy,dz=map(float,a[4:10]);import os
bpy.ops.wm.open_mainfile(filepath=f'{D}/{who[:5]}4.blend');S=bpy.context.scene;o=next(x for x in bpy.data.objects if x.type=='MESH' and x.name not in('Mata','Alis'));[bpy.data.objects.remove(x) for x in list(bpy.data.objects) if x.type in('CAMERA','LIGHT')]
def turn(o):
    v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);o.parent=None;o.matrix_world.identity();v=np.stack([v[:,1],-v[:,0],v[:,2]],1);o.data.vertices.foreach_set('co',v.astype(np.float32).ravel());o.data.update();return v
me=o.data;v=np.array([q.co[:] for q in me.vertices])
if 0:  # lashes that stick out sideways are laid flat on the skin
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
    if hair=='rlurus':  # its plate is bluish, below the fringe
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3]
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();p_=np.array([(h.matrix_world@f.calc_center_median())[:] for f in b.faces]);k=(c[:,2]>c[:,0]*1.02)&(p_[:,2]<.685)&(p_[:,2]>.49)&(abs(p_[:,1])<.15);print('RAMBUT papan',int(k.sum()));bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(k)[0]],context='FACES');b.to_mesh(hm);b.free();L=px[...,:3].max(2);cool=(px[...,0]-px[...,2]<.24*px[...,0])&(L>.03);ref=np.median(c[c[:,0]>c[:,2]*1.03],0);px[cool,:3]=ref*(.75+.5*np.clip(L[cool]/np.percentile(L[cool],95),0,1))[:,None];im.pixels.foreach_set(px.ravel());im.update();im.pack();print('RAMBUT poni',int(cool.sum()),ref.round(3))
    if hair=='rpanjang':  # a grey face plate came with it
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3];grey=(c[:,0]-c[:,2])/np.maximum(c[:,0],.01)<.27
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();wv=[h.matrix_world@f.calc_center_median() for f in b.faces];n_=np.array([(h.matrix_world.to_3x3()@f.normal)[:] for f in b.faces]);p_=np.array([q[:] for q in wv]);f_=p_[grey&(n_[:,0]>.9)];lo,hi=np.percentile(f_,2,0),np.percentile(f_,98,0);print('RAMBUT papan',int(grey.sum()),lo.round(3),hi.round(3))
        k=grey&(p_[:,0]>lo[0]-.16)&(abs(p_[:,1])<max(abs(lo[1]),hi[1])+.03)&(p_[:,2]>lo[2]-.03)&(p_[:,2]<hi[2]-.03);on=set(np.where(k)[0].tolist());edge=set(on)
        for _ in range(4):edge={x.index for i in edge for e in b.faces[i].edges for x in e.link_faces if x.index not in on and (c[x.index,0]-c[x.index,2])/max(c[x.index,0],.01)<.42};on|=edge
        bmesh.ops.delete(b,geom=[b.faces[i] for i in on],context='FACES');b.to_mesh(hm);b.free()
    ears={'r9':(-.03,.12,.37,.52),'r10':(-.06,.085,.44,.62)}.get(hair)
    if ears:  # ears (and a face) copied from the picture
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3]
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();p_=np.array([(h.matrix_world@f.calc_center_median())[:] for f in b.faces]);k=(c[:,0]>.62)&(p_[:,0]>ears[0])&(p_[:,0]<ears[1])&(p_[:,2]>ears[2])&(p_[:,2]<ears[3]);on=set(np.where(k)[0].tolist());edge=set(on)
        for _ in range(3):edge={x.index for i in edge for e in b.faces[i].edges for x in e.link_faces if x.index not in on and c[x.index,0]>.55 and p_[x.index,0]<ears[1]+.01 and ears[2]-.02<p_[x.index,2]<ears[3]+.02};on|=edge
        print('RAMBUT telinga',len(on),p_[k].min(0).round(2) if k.any() else '',p_[k].max(0).round(2) if k.any() else '');bmesh.ops.delete(b,geom=[b.faces[i] for i in on],context='FACES');b.to_mesh(hm);b.free()
    if hair in('kepangdua','belah','undercut','cepak','gondrong','kuncirkecil','ponisamping','wolf','rtinggi'):  # a grey dummy head came with it
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3];sat=(c[:,0]-c[:,2])/np.maximum(c[:,0],.02)
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();bad=sat<{'undercut':.34,'ponisamping':.33,'kepangdua':.06,'rtinggi':.24}.get(hair,.16);print('RAMBUT boneka',int(bad.sum()),np.percentile(sat,[2,10,25,50,75]).round(2),np.percentile(c[:,0],[10,50,90]).round(2));bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(bad)[0]],context='FACES');b.to_mesh(hm);b.free()
    if hair=='racak':  # came with a whole head: keep the black hair only
        import bmesh
        hm=h.data;im=[n.image for n in hm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in hm.uv_layers[0].data]).reshape(-1,3,2).mean(1);c=px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3]
        b=bmesh.new();b.from_mesh(hm);b.faces.ensure_lookup_table();p_=np.array([(h.matrix_world@f.calc_center_median())[:] for f in b.faces]);bad=(c[:,0]-c[:,2]>.09)|(c.max(1)>.36)|(p_[:,2]<.13);bmesh.ops.delete(b,geom=[b.faces[i] for i in np.where(bad)[0]],context='FACES');b.faces.ensure_lookup_table();b.faces.index_update();seen=set();kill=[];n0=len(b.faces)
        for f in b.faces:
            if f.index in seen:continue
            st=[f];seen.add(f.index);g=[]
            while st:
                q=st.pop();g.append(q)
                for e in q.edges:
                    for x in e.link_faces:
                        if x.index not in seen:seen.add(x.index);st.append(x)
            z=np.mean([(h.matrix_world@q.calc_center_median()).z for q in g[::max(1,len(g)//20)]])
            if len(g)<n0*.02:kill+=g
        print('RAMBUT kepala dibuang',int(bad.sum()),len(kill));bmesh.ops.delete(b,geom=kill,context='FACES');b.to_mesh(hm);b.free()
    if hair in('kepangdua','undercut','ponisamping'):
        md=np.median(c,0);g=((px[...,0]-px[...,2])<.33*px[...,0]);Lq=px[...,:3].max(2);px[g,:3]=md*np.clip(Lq[g]/md.max(),.7,1.15)[:,None];im.pixels.foreach_set(px.ravel());im.update();im.pack()
    if hair=='rpanjang':px[((px[...,0]-px[...,2])<.3*px[...,0]),:3]=np.median(c,0);im.pixels.foreach_set(px.ravel());im.update();im.pack()
    if hair=='rtinggi':  # its face looks sideways
        from mathutils import Matrix
        h.matrix_world=Matrix.Rotation(np.radians(69),4,'Z')@h.matrix_world;bpy.context.view_layer.update()
    w=turn(h);print('RAMBUT',hair,w.min(0).round(3),w.max(0).round(3));w-=np.array([(w[:,0].min()+w[:,0].max())/2,0,w[:,2].max()])
w=w*np.array([sx,sy,sz])+np.array([dx,dy,dz]);
back,spread=(list(map(float,a[10:12]))+[0,0])[:2];q=np.clip((.985-w[:,2])/.05,0,1);rear=np.clip((w[:,1]-.0)/.06,0,1);w[:,1]+=np.maximum(w[:,1]+.02,0)*back*(.25+.75*q);w[:,2]-=(back>0)*rear*q*.034;g=np.clip((1.0-w[:,2])/.075,0,1);f=np.clip((-w[:,1]-.02)/.05,0,1);w[:,0]+=np.tanh(w[:,0]/.018)*spread*(f*f*(3-2*f))*(g*g*(3-2*g))

sh={'rlurus':.62}.get(hair,1)  # long sides end above the arms
w[:,2]=np.where(w[:,2]<.85,.85-(.85-w[:,2])*sh,w[:,2])
lift=(list(map(float,a[12:13]))+[0])[0]  # shorten the fringe so the eyes stay clear
if lift:k=np.clip((-w[:,1]-.05)/.015,0,1)*np.clip((.046-abs(w[:,0]))/.012,0,1)*(w[:,2]<.975)*(w[:,2]>.90);w[:,2]+=(.975-w[:,2])*lift*k
h.data.vertices.foreach_set('co',w.astype(np.float32).ravel());h.data.update()
if hair=='rpanjang':
    import bmesh
    b=bmesh.new();b.from_mesh(h.data);bmesh.ops.delete(b,geom=[f for f in b.faces if (lambda c:abs(c.x)<.056 and .74<c.z<.885 and c.y<.02 and not(c.y<-.075))(f.calc_center_median())],context='FACES');b.to_mesh(h.data);b.free()
for p in h.data.polygons:p.use_smooth=True
# hair that sank into the head comes back out, and a thin scalp in the hair's colour closes what is left open
from mathutils.bvhtree import BVHTree
import bmesh
keep=[p for p in me.polygons if v[list(p.vertices)][:,2].min()>(.60 if hair=='rtinggi' else .80) and abs(v[list(p.vertices)][:,0]).max()<(.25 if hair=='rtinggi' else .11)]
T=BVHTree.FromPolygons([tuple(q) for q in v],[tuple(p.vertices) for p in keep]);w=np.array([q.co[:] for q in h.data.vertices]);GAP=.0035;moved=0;smear=set()
COVER=hair in('rlurus','r8','rpanjang','rkuncir','racak');EX=.0585 if who=='cewek' else .0535
EC=(.0150,.9065,.0138,.0195) if who=='cewek' else (.0115,.9145,.0122,.0200)  # outline of the ear seen from the side: y z half-y half-z
er=lambda q:(((q[1]-EC[0])/EC[2])**2+((q[2]-EC[1])/EC[3])**2)**.5
ear=lambda q:not COVER and abs(q[0])>.044 and er(q)<1.12
if hair=='ikal':  # two curls stood up like horns: they melt into the rest
    e_=np.array([e.vertices[:] for e in h.data.edges]);e_=np.concatenate([e_,e_[:,::-1]]);g_=np.maximum(np.bincount(e_[:,0],minlength=len(w)),1)[:,None];k=np.clip((w[:,2]-.970)/.012,0,1)[:,None];s_=w.copy()
    for _ in range(45):q=np.zeros_like(w);np.add.at(q,e_[:,0],s_[e_[:,1]]);s_=s_+(q/g_-s_)*.7
    d_=w-s_;l_=np.linalg.norm(d_,axis=1,keepdims=True);L_=.0045;f_=np.where(l_>L_,(L_+.0015*np.tanh((l_-L_)/.0015))/np.maximum(l_,1e-9),1);print('RAMBUT tanduk',int((l_>L_).sum()),np.percentile(l_,[50,90,99]).round(4));w=w+(s_+d_*f_-w)*k
    for _ in range(3):q=np.zeros_like(w);np.add.at(q,e_[:,0],w[e_[:,1]]);w=w+(q/g_-w)*.5*k*(l_>L_*.8)
need=np.zeros_like(w);L0=w.copy()
for i in np.where(((w[:,2]>.80)&(abs(w[:,0])<.085)&(w[:,1]>-.10)&(w[:,1]<.085))|((hair=='rtinggi')&(w[:,2]<=.835)&(w[:,2]>.62)))[0]:
    hit=T.find_nearest(Vector(w[i]),.05)
    if hit[0] is None or ear(w[i]):continue
    d=(Vector(w[i])-hit[0]).dot(hit[1]);G_=GAP+.030*(hair=='rtinggi')*min(max((.835-w[i][2])/.05,0),1)  # room for collars and jackets
    if d<G_ and d>-.045:need[i]=(hit[0]+hit[1]*G_)[:]-w[i];moved+=1
ed=np.array([e.vertices[:] for e in h.data.edges]);ed=np.concatenate([ed,ed[:,::-1]]);dg=np.maximum(np.bincount(ed[:,0],minlength=len(w)),1)[:,None];disp=need.copy();nl=np.linalg.norm(need,axis=1)
for k in range(64):
    q=np.zeros_like(w);np.add.at(q,ed[:,0],disp[ed[:,1]]);q/=dg;s=np.linalg.norm(q,axis=1);low=(q*need).sum(1)/np.maximum(nl,1e-9)<nl*(1. if k<50 else .8);disp=np.where((low&(nl>0))[:,None],need if k<50 else .5*(need+q),q)
w=w+disp;h.data.vertices.foreach_set('co',w.astype(np.float32).ravel());h.data.update()
# B: hair stuck inside the ears, crumbs and ragged temples go
line0=(lambda y:np.interp(y,[-.08,-.055,-.035,-.01,.02],[.978,.969,.950,.934,.912]))
b=bmesh.new();b.from_mesh(h.data);b.faces.ensure_lookup_table();kill=[]
if not COVER:  # the ear stands free: hair stops in one smooth curve along its outline
    near={q for q in b.verts if abs(q.co.x)>.044 and abs(q.co.x)<.090 and er(q.co)<1.0 and T.find_nearest(q.co,.016)[0] is not None}
    out=[f for f in b.faces if sum(q in near for q in f.verts)>=2];bmesh.ops.delete(b,geom=out,context='FACES')
    for q in near:
        if q.is_valid and q.link_faces:
            k=1/max(er(q.co),.2);q.co.y=EC[0]+(q.co.y-EC[0])*k;q.co.z=EC[1]+(q.co.z-EC[1])*k
    b.verts.ensure_lookup_table();rim=[q for q in b.verts if q.is_boundary and abs(q.co.x)>.044 and er(q.co)<1.14 and T.find_nearest(q.co,.016)[0] is not None]
    for q in rim:
        k=1/max(er(q.co),.2);q.co.y=EC[0]+(q.co.y-EC[0])*k;q.co.z=EC[1]+(q.co.z-EC[1])*k
    b.faces.ensure_lookup_table()
for f in b.faces:
    c=f.calc_center_median();ax_=abs(c.x)
    if hair=='rtinggi' and ax_>.040 and -.045<c.y<.006 and .875<c.z<.9295-.25*min(0,c.y+.022) and T.find_nearest(c,.0075)[0] is not None:kill.append(f);continue
    if hair=='undercut' and c.y<.0 and c.z<line0(c.y)+.006:
        hit=T.find_nearest(c,.008)
        if hit[0] is not None:kill.append(f)
bmesh.ops.delete(b,geom=kill,context='FACES');b.faces.ensure_lookup_table();b.faces.index_update();seen=bytearray(len(b.faces));kill=[];nc=0
for f in b.faces:
    if seen[f.index]:continue
    st=[f];seen[f.index]=1;g=[]
    while st:
        q=st.pop();g.append(q)
        for e in q.edges:
            for x in e.link_faces:
                if not seen[x.index]:seen[x.index]=1;st.append(x)
    if len(g)<(260 if hair in('kepangdua','rtinggi') else 70):kill+=g;nc+=1
bmesh.ops.delete(b,geom=kill,context='FACES')
if hair in('rtinggi','undercut'):  # the cut edge at the temples becomes one soft line
    for _ in range(40):
        mv=[]
        for q in b.verts:
            if q.is_boundary and .036<abs(q.co.x)<.078 and -.062<q.co.y<.004 and .905<q.co.z<.962:
                n=[e.other_vert(q).co for e in q.link_edges if e.is_boundary]
                if len(n)==2:mv.append((q,((n[0]+n[1])/2-q.co)*.6))
        for q,d in mv:q.co+=d
b.to_mesh(h.data);b.free();w=np.array([q.co[:] for q in h.data.vertices]);print('RAMBUT serpihan dibuang',nc)
im=[n.image for n in h.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uv=np.array([u.uv[:] for u in h.data.uv_layers[0].data]);uv=uv[::max(1,len(uv)//20000)];import os
def even(im,uv,keep=False):
    p=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);L=p[...,:3]@np.array([.35,.45,.2],np.float32);med=np.median(L[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1)]);sh=np.clip(1+.5*(L/med-1),.72,1.28);ribbon=(L>.55) if keep else np.zeros(L.shape,bool);p[...,:3]=np.where(ribbon[...,None],p[...,:3],BASE*sh[...,None]);n=im.copy();n.pixels.foreach_set(np.clip(p,0,1).ravel());n.update();n.pack();return n
BASE=np.array([float(q) for q in os.environ.get('WARNA','.30,.19,.14').split(',')],np.float32);im2=even(im,uv,hair=='r10')
for n in h.data.materials[0].node_tree.nodes:
    if n.type=='TEX_IMAGE':n.image=im2
    if n.type=='BSDF_PRINCIPLED':
        n.inputs['Roughness'].default_value=.62
        for s_ in('Roughness','Metallic','Normal'):
            for l in list(n.inputs[s_].links):h.data.materials[0].node_tree.links.remove(l)
if hair=='r10':  # what is left of the copied ear takes the hair's colour
    ul=h.data.uv_layers[0].data;Lp=px[...,:3]@np.array([.35,.45,.2],np.float32);at=lambda q:Lp[min(im.size[1]-1,int(q[1]*im.size[1])),min(im.size[0]-1,int(q[0]*im.size[0]))];good=next(u.uv[:] for u in ul if .12<at(u.uv)<.35)
    for p in h.data.polygons:
        if w[list(p.vertices)[0]][1]<.040 if len(w)==len(h.data.vertices) else h.data.vertices[p.vertices[0]].co.y<.040:
            if any(at(ul[l].uv)>.5 for l in p.loop_indices):
                for l in p.loop_indices:ul[l].uv=good
hc_=np.median(px[np.clip((uv[:,1]*im.size[1]).astype(int),0,im.size[1]-1),np.clip((uv[:,0]*im.size[0]).astype(int),0,im.size[0]-1),:3],0)*.8;hc=BASE*.88
if len(a)>13 and a[13].startswith('tirai'):  # own back hair: overlapping strands hanging from the back of the skull, tirai:end:start:halfangle:curl
    ze,zs,ha,cu=map(float,a[13].split(':')[1:]);rng=np.random.default_rng(3);V=[];Q=[];K=[];M=13
    for lay,(nn,off) in enumerate([(13,.0055),(12,.010)]):
        for i in range(nn):
            th=np.radians((-1+2*(i+.5*0)/(nn-1))*ha);off-=.003*(hair in('rpanjang','rlurus'));wd=2*.078*np.radians(ha)/(nn-1)*.82;e=ze+rng.uniform(-.006,.008)+(.012*lay);tone=rng.uniform(.86,1.1);ph=rng.uniform(0,6.28);b0=len(V)
            for j in range(M):
                s=j/(M-1);z=zs+(e-zs)*s;k=np.sqrt(max(0,1-max(0,(z-.935)/.066)**2));of2=off*min(1,.15+s*5);bx,by_=(.058,.071) if who=='cewek' else (.050,.0605);rx=(bx+of2)*k+.0015;ry=(by_+of2)*k+.0015
                lo=max(0,(.90-z)/.2);rx+=.006*lo;ry+=.004*lo-cu*max(0,(s-.7)/.3)**2;th2=th+.02*np.sin(ph+s*5);c=np.array([np.sin(th2)*rx,np.cos(th2)*ry,z]);tx=np.array([np.cos(th2),-np.sin(th2),0]);no=np.array([np.sin(th2),np.cos(th2),0]);ww=wd*(.62+.38*min(1,s*3))*(1 if s<.8 else max(.5,1-((s-.8)/.2)**2*.5));hh=.0042*(1 if s<.85 else .55)
                for u in range(7):
                    q=-1+u/3;V.append(c+tx*q*ww+no*hh*(1-q*q))
                if j:
                    for u in range(6):A=b0+(j-1)*7+u;Q.append((A,A+7,A+8,A+1));K.append(tone)
    tm=bpy.data.meshes.new('Belakang');tm.from_pydata([tuple(q) for q in V],[],Q);q=bpy.data.objects.new('Belakang',tm);S.collection.objects.link(q);at=tm.attributes.new('warna','FLOAT_COLOR','FACE');lin=np.where(BASE<.04045,BASE/12.92,((BASE+.055)/1.055)**2.4);at.data.foreach_set('color',np.concatenate([np.array(K)[:,None]*lin,np.ones((len(K),1))],1).astype(np.float32).ravel());tm.polygons.foreach_set('use_smooth',[True]*len(Q))
    m=bpy.data.materials.new('tirai');m.use_nodes=True;nt=m.node_tree;b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED');an=nt.nodes.new('ShaderNodeAttribute');an.attribute_name='warna';nt.links.new(an.outputs['Color'],b.inputs['Base Color']);b.inputs['Roughness'].default_value=.6;tm.materials.append(m);print('RAMBUT tirai',len(Q))
elif len(a)>13:  # back hair borrowed from another finished style: name:minY:minZ
    bn,by,bz=a[13].split(':');by=float(by);bz=float(bz)
    with bpy.data.libraries.load(f'{D}/pas_{who}_{bn}.blend') as (x,y):y.objects=[n for n in x.objects if n.startswith('tripo')]
    for q in [q for q in y.objects if q and q.dimensions.x<.9]:
        S.collection.objects.link(q);q.name='Belakang';q.matrix_world.identity();b=bmesh.new();b.from_mesh(q.data);bmesh.ops.delete(b,geom=[f for f in b.faces if (lambda c:c.y<by or c.z<bz or c.z>1.0 or T.find_nearest(c,.021 if c.z>.90 or bn=='cepak' else .012)[0] is None)(f.calc_center_median())],context='FACES')
        b.faces.ensure_lookup_table();b.faces.index_update();seen=set();kill=[]
        for f in b.faces:
            if f.index in seen:continue
            st=[f];seen.add(f.index);g=[]
            while st:
                z=st.pop();g.append(z)
                for e in z.edges:
                    for x in e.link_faces:
                        if x.index not in seen:seen.add(x.index);st.append(x)
            if len(g)<400:kill+=g
        bmesh.ops.delete(b,geom=kill,context='FACES')
        for z in b.verts:z.co.x*=.985;z.co.y=(z.co.y)*.97
        b.to_mesh(q.data);b.free()
        bi=[n.image for n in q.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0].copy();bp=np.array(bi.pixels[:],np.float32).reshape(-1,4);L=bp[:,:3].max(1);u=np.array([u.uv[:] for u in q.data.uv_layers[0].data]);ref=np.median(bp.reshape(bi.size[1],bi.size[0],4)[np.clip((u[:,1]*bi.size[1]).astype(int),0,bi.size[1]-1),np.clip((u[:,0]*bi.size[0]).astype(int),0,bi.size[0]-1),:3].max(1));bp[:,:3]=BASE*np.clip(1+.5*(L/ref-1),.72,1.28)[:,None];bi.pixels.foreach_set(bp.ravel());bi.update();bi.pack();q.data.materials[0]=q.data.materials[0].copy();[setattr(n,'image',bi) for n in q.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'];print('RAMBUT belakang',len(q.data.polygons))
line=np.interp(v[:,1],[-.08,-.055,-.035,-.01,.02,.04,.062],[.978,.969,.950,.934,.912,.886,.872] if who!='cewek' else ([.970,.967,.950,.903,.882,.880,.872] if hair=='r7' else [.970,.967,.942,.925,.912,.886,.872]));ax=abs(v[:,0]);sc=np.minimum(np.minimum(v[:,2]-line,.08-ax),np.maximum(np.maximum(EX+.001-ax,v[:,2]-.938),np.maximum(-.035-v[:,1],v[:,1]-.03)))
nv=np.array([q.normal[:] for q in me.vertices]);P=v+nv*.0012;VV=[];F=[]
for p in me.polygons:
    ii=list(p.vertices);ss=sc[ii]
    if ss.max()<=0:continue
    poly=[]
    for k in range(len(ii)):
        A,B_=ii[k],ii[(k+1)%len(ii)]
        if sc[A]>0:poly.append(P[A])
        if (sc[A]>0)!=(sc[B_]>0):q=sc[A]/(sc[A]-sc[B_]);poly.append(P[A]+(P[B_]-P[A])*q-nv[A]*.0008)
    if len(poly)>2:F.append(tuple(range(len(VV),len(VV)+len(poly))));VV+=[tuple(q) for q in poly]
cm=bpy.data.meshes.new('KulitRambut');cm.from_pydata(VV,[],F);b=bmesh.new();b.from_mesh(cm);bmesh.ops.remove_doubles(b,verts=b.verts,dist=.00004);b.to_mesh(cm);b.free();cap=bpy.data.objects.new('KulitRambut',cm);S.collection.objects.link(cap)
m=bpy.data.materials.new('kr');m.use_nodes=True;b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');b.inputs['Base Color'].default_value=(*(np.where(hc<.04045,hc/12.92,((hc+.055)/1.055)**2.4)),1);b.inputs['Roughness'].default_value=.9;cm.materials.append(m)
for p in cm.polygons:p.use_smooth=True
print('RAMBUT keluar',moved,'kulit',len(F))
bpy.ops.wm.save_as_mainfile(filepath=f'{D}/pas_{who}_{hair}.blend')
s=S;ev=open(D+'/kepala.py').read();ev=ev[ev.index("s.render.engine='BLENDER_EEVEE'"):];exec(ev[:ev.index(";s.render.resolution")]);s.render.resolution_x=s.render.resolution_y=560;s.view_settings.view_transform='Standard'
cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO'
for i,(d,sc,z) in enumerate([((.0,-1,.02),.33,.90),((.7,-.72,.04),.33,.90),((1,0,.04),.33,.90),((.7,.72,.06),.33,.90),((0,1,.05),.33,.90),((-.7,.72,.06),.33,.90),((-1,0,.04),.33,.90),((0,-.35,1),.33,.94)]):
    d=Vector(d).normalized();cd.ortho_scale=sc;m=Vector((0,0,z));c.location=m+d*5;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.resolution_x=s.render.resolution_y=320;s.render.filepath=f'{D}/tn_{int(first)+i:03d}.png';bpy.ops.render.render(write_still=True)

import os
if os.environ.get('DEKAT'):
    for i,d in enumerate([(0,-1,.02),(.62,-.78,.03)]):
        d=Vector(d).normalized();cd.ortho_scale=.20;m=Vector((0,-.02,.905));c.location=m+d*5;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.resolution_x=s.render.resolution_y=480;s.render.filepath=f'{D}/td_{int(first)+i:03d}.png';bpy.ops.render.render(write_still=True)
