# bersih.py -- D old new : cuts eyes, lashes and painted brows out of a Tripo head, closes the skin smoothly, face gets its own straight-on texture tile
import bpy,bmesh,sys,numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
D,old,new=sys.argv[-3:];bpy.ops.wm.open_mainfile(filepath=f'{D}/{old}.blend');S=bpy.context.scene;o=next(x for x in bpy.data.objects if x.type=='MESH');v=np.array([(o.matrix_world@q.co)[:] for q in o.data.vertices]);o.parent=None;o.matrix_world.identity();v=np.stack([v[:,1],-v[:,0],v[:,2]],1);o.data.vertices.foreach_set('co',v.astype(np.float32).ravel());o.data.update();girl=old=='cewek'
CX,CZ,A,B=(.0325,.9065,.0225,.0165) if girl else (.0262,.9192,.0182,.0105)
# flat photo of the face for the tile
s=S;s.render.engine='BLENDER_WORKBENCH';s.display.shading.light='FLAT';s.display.shading.color_type='TEXTURE';s.view_settings.view_transform='Standard';s.render.resolution_x=s.render.resolution_y=1024;s.render.image_settings.file_format='PNG';s.display.render_aa='8'
W=.136;Z0=.908;c=bpy.data.objects.new('c',bpy.data.cameras.new('c'));S.collection.objects.link(c);S.camera=c;c.data.type='ORTHO';c.data.ortho_scale=W;c.location=(0,-3,Z0);c.rotation_euler=(np.pi/2,0,0);s.render.filepath=f'{D}/ubin_{new}.png';bpy.ops.render.render(write_still=True)
im=bpy.data.images.load(s.render.filepath);im.colorspace_settings.name='sRGB';P=np.array(im.pixels[:],np.float32).reshape(1024,1024,4)[...,:3];yy,xx=np.mgrid[0:1024,0:1024];X=(xx+.5)/1024*W-W/2;Z=(yy+.5)/1024*W-W/2+Z0
# what to repaint: eyes with their lashes, and the brows
bad=np.zeros(P.shape[:2],bool)
for g in(-1,1):
    bad|=((X-g*(CX+.001))/(A+.009))**2+((Z-CZ)/(B+.006))**2<1
    bad|=(abs(X-g*(.0305 if girl else .0258))<(.0300 if girl else .0330))&(Z>(CZ+.008))&(Z<(.944 if girl else .943))
Q=P.copy();Q[bad]=np.nan
x,z=X/.05,(Z-CZ)/.04;G=np.stack([np.ones_like(x),x,z,x*x,z*z,x*z,x**4,z**3],-1);use=~bad&(abs(X)<.051)&(abs(X)>.010)&(Z>.872)&(Z<.962);use&=(np.arange(1024)[:,None]%4==0)&(np.arange(1024)[None]%4==0);F=P.copy();soft=bad.astype(np.float32)
for _ in range(70):soft=(np.roll(soft,2,0)+np.roll(soft,-2,0)+np.roll(soft,2,1)+np.roll(soft,-2,1)+soft)/5
soft=np.maximum(soft,bad)[...,None]
g=G[use];cs=P[use];k=np.ones(len(g),bool)
for _ in range(4):co=np.linalg.lstsq(g[k],cs[k],rcond=None)[0];e=abs(g@co-cs).max(1);k=e<max(.02,2*e[k].std())
F=F*(1-soft)+np.clip(G@co,0,1).astype(np.float32)*soft;print('BERSIH kulit',k.mean().round(2),e[k].mean().round(4))
# cut and close
b=bmesh.new();b.from_mesh(o.data);uvl=b.loops.layers.uv.active
def inside(p,k=1.):return ((abs(p.x)-CX)/(A*k))**2+((p.z-CZ)/(B*k))**2<1 and p.y<-.005
kill=[f for f in b.faces if inside(f.calc_center_median())];print('BERSIH buang',len(kill));bmesh.ops.delete(b,geom=kill,context='FACES');b.faces.ensure_lookup_table();b.faces.index_update();seen=set();comps=[]
for f in b.faces:
    if f.index in seen:continue
    st=[f];seen.add(f.index);g=[]
    while st:
        q=st.pop();g.append(q)
        for e in q.edges:
            for x in e.link_faces:
                if x.index not in seen:seen.add(x.index);st.append(x)
    comps.append(g)
comps.sort(key=len);junk=[f for g in comps[:-1] for f in g if f.calc_center_median().z>.86 and f.calc_center_median().y<0];print('BERSIH serpihan',[len(g) for g in comps[:-1]][-8:]);bmesh.ops.delete(b,geom=junk,context='FACES')
# lash stubs still standing off the skin: sharp folds beside the hole
for side in(-1,1):
    for rep in range(3 if girl else 0):
        ed=[e for e in b.edges if e.is_boundary and e.verts[0].co.x*side>0 and e.verts[0].co.z>.88 and e.verts[0].co.y<0];spike={f for e in ed for f in e.link_faces if ((abs(f.calc_center_median().x)-CX)/(A+.008))**2+((f.calc_center_median().z-CZ)/(B+.004))**2<1 and (f.normal.y>-.25 and abs(f.calc_center_median().x)<.046)}
        if not spike:break
        bmesh.ops.delete(b,geom=list(spike),context='FACES')
    ed=[e for e in b.edges if e.is_boundary and e.verts[0].co.x*side>0 and e.verts[0].co.z>.86 and e.verts[0].co.y<.0];nb={}
    for e in ed:
        for i in(0,1):nb.setdefault(e.verts[i],[]).append(e.verts[1-i])
    left=set(nb);loops=[]
    while left:
        a=next(iter(left));lp=[a];left.discard(a)
        while True:
            n=[q for q in nb[lp[-1]] if q in left]
            if not n:break
            lp.append(n[0]);left.discard(n[0])
        loops.append(lp)
    lp=max(loops,key=len);print('BERSIH lubang',side,[len(l) for l in loops])
    near=[q for q in b.verts if q.link_faces and 1.35<((abs(q.co.x)-CX)/A)**2+((q.co.z-CZ)/B)**2<4.5 and q.co.x*side>0 and q.co.y<0 and q.normal.y<-.2];C=np.array([(q.co.x,q.co.z,q.co.y) for q in near])*100;C=C[np.unique(C[:,:2].round(3),axis=0,return_index=True)[1]]
    U=lambda r:np.where(r>1e-9,r*r*np.log(np.maximum(r,1e-9)),0);keep=np.ones(len(C),bool)
    for pas in range(3):
        A_=np.stack([np.ones(len(C)),C[:,0],C[:,1],C[:,0]**2,C[:,1]**2,C[:,0]*C[:,1],C[:,0]**3,C[:,1]**3],1);co=np.linalg.lstsq(A_[keep],C[keep,2],rcond=None)[0];e=abs(A_@co-C[:,2]);keep=e<max(.12,2.2*np.std(e[keep]))
    C=C[keep];n=len(C);K=U(np.linalg.norm(C[:,None,:2]-C[None,:,:2],axis=2))+np.eye(n)*.3;Pm=np.concatenate([np.ones((n,1)),C[:,:2]],1);M=np.block([[K,Pm],[Pm.T,np.zeros((3,3))]]);w=np.linalg.solve(M,np.concatenate([C[:,2],np.zeros(3)]));H=lambda p:(U(np.linalg.norm(p[:,None]-C[None,:,:2],axis=2))@w[:n]+w[n]+p@w[n+1:])/100
    ring=[Vector((q.co.x,q.co.z)) for q in lp];R=np.array([r[:] for r in ring])
    gx=np.arange(-.03,.0301,.0017);pts=[(CX*side+x+(.00085 if j%2 else 0),CZ+z) for j,z in enumerate(np.arange(-.022,.0221,.0015)) for x in gx]
    def isin(p):
        r=False
        for i in range(len(R)):
            a,e=R[i],R[i-1]
            if (a[1]>p[1])!=(e[1]>p[1]) and p[0]<(e[0]-a[0])*(p[1]-a[1])/(e[1]-a[1])+a[0]:r=not r
        return r
    pts=[p for p in pts if isin(p) and np.linalg.norm(R-np.array(p),axis=1).min()>.0009];al=ring+[Vector(p) for p in pts];nr=len(ring)
    vo,eo,fo,ov,oe,of=delaunay_2d_cdt(al,[(i,(i+1)%nr) for i in range(nr)],[],1,1e-7);y=H(np.array([q[:] for q in vo])*100);vs=[lp[next(k for k in ov[i] if k<nr)] if any(k<nr for k in ov[i]) else b.verts.new((vo[i].x,y[i],vo[i].y)) for i in range(len(vo))]
    for f in fo:
        try:
            q=b.faces.new([vs[i] for i in f]);q.normal_update()
            if q.normal.y>0:q.normal_flip()
            q.smooth=True;q.tag=True
        except ValueError:pass
    # let the seam settle
    b.verts.index_update();soft=[q for q in b.verts if ((abs(q.co.x)-CX)/(A*1.3))**2+((q.co.z-CZ)/(B*1.3))**2<1 and q.co.x*side>0 and q.co.y<0]
    yl=np.array([q.co.y for q in lp])
    for _ in range(8):yl=.5*yl+.25*(np.roll(yl,1)+np.roll(yl,-1))
    for q,yq in zip(lp,yl):q.co.y=yq
    fresh=[vs[i] for i in range(len(vo)) if not any(k<nr for k in ov[i])];nbr=[[e.other_vert(q) for e in q.link_edges] for q in fresh]
    for q in fresh:q.co.y=yl.mean()
    for _ in range(700):
        for q,n_ in zip(fresh,nbr):q.co.y+=1.5*(sum(z.co.y for z in n_)/len(n_)-q.co.y)
    for q in fresh:u=1-((abs(q.co.x)-CX)/A)**2-((q.co.z-CZ)/B)**2;q.co.y-=(.0030 if girl else .0008)*max(0,u)
    soft=[q for q in b.verts if ((abs(q.co.x)-CX)/(A*1.55))**2+((q.co.z-CZ)/(B*1.6))**2<1 and q.co.x*side>.0055 and q.co.y<0]
    for _ in range(36):bmesh.ops.smooth_vert(b,verts=soft,factor=.5,use_axis_x=False,use_axis_y=True,use_axis_z=False)
if girl:  # small lumps left of the lashes on cheek and temple
    for _ in range(30):
        mv=[]
        for q in b.verts:
            ax=abs(q.co.x)
            if ax>.026 and ax<.0605 and .876<q.co.z<.946 and q.co.y<-.004 and len(q.link_edges)>2:
                u=min(1,(ax-.026)/.008,(.0605-ax)/.004,(q.co.z-.876)/.008,(.946-q.co.z)/.008,(-.004-q.co.y)/.006);m=sum((e.other_vert(q).co for e in q.link_edges),Vector())/len(q.link_edges);n=q.normal;mv.append((q,n*((m-q.co).dot(n))*.6*u))
        for q,d in mv:q.co+=d
        b.normal_update()
b.normal_update();b.faces.ensure_lookup_table()
# tile: front of the face reads from the right hand quarter
for f in b.faces:
    m=f.calc_center_median();front=m.z>.845 and m.z<.970 and abs(m.x)<.0565 and m.y<-.02 and (f.normal.y<-.35 or f.tag)
    front=front or f.tag or (.030<abs(m.x)<.0606 and .893<m.z<.957 and m.y<.004)
    for l in f.loops:
        if front:l[uvl].uv=(.75+.25*min(.999,max(.001,(l.vert.co.x+W/2)/W)),.25*min(.999,max(.001,(l.vert.co.z-Z0+W/2)/W)))
        else:l[uvl].uv=l[uvl].uv*.75
    f.smooth=True
b.to_mesh(o.data);b.free();o.data.name=o.name=new
bi=[n.image for n in o.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];bs=bi.copy();bs.scale(3072,3072);N=np.ones((4096,4096,4),np.float32);N[:3072,:3072]=np.array(bs.pixels[:],np.float32).reshape(3072,3072,4);N[:1024,3072:,:3]=F
ni=bpy.data.images.new(new,4096,4096);ni.pixels.foreach_set(N.ravel());ni.update();ni.pack();[setattr(n,'image',ni) for n in o.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE']
bpy.data.objects.remove(c);bpy.ops.wm.save_as_mainfile(filepath=f'{D}/{new}.blend')
c=bpy.data.objects.new('c',bpy.data.cameras.new('c'));S.collection.objects.link(c);S.camera=c;c.data.type='ORTHO';c.data.ortho_scale=.16;s.render.resolution_x=s.render.resolution_y=560
for i,(d,l,t) in enumerate([((0,-1,0),'FLAT','TEXTURE'),((0,-1,0),'STUDIO','MATERIAL'),((.7,-.7,0),'STUDIO','TEXTURE'),((1,0,0),'STUDIO','MATERIAL')]):
    s.display.shading.light=l;s.display.shading.color_type=t;d=Vector(d);c.location=Vector((0,0,.91))+d*3;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();s.render.filepath=f'{D}/wb_{int(girl)}{i}.png';bpy.ops.render.render(write_still=True)
