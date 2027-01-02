# Repaints the whole head: the first face where it exists, its own skin colour everywhere else.
import bpy,sys,numpy as np
from mathutils import Vector,bvhtree,kdtree
D=sys.argv[-1];N=1024;bpy.ops.wm.open_mainfile(filepath=D+'/botak.blend');new=bpy.data.objects['tripo_part_12'];new.name='Kepala'
with bpy.data.libraries.load(D+'/bagian.blend') as (a,b):b.objects=['tripo_part_12']
src=b.objects[0];src.name='lama';sm=src.data;im=[n.image for n in sm.materials[0].node_tree.nodes if n.type=='TEX_IMAGE'][0];W,H=im.size;tex=np.array(im.pixels[:],np.float32).reshape(H,W,4)[...,:3]
sv=np.array([v.co[:] for v in sm.vertices]);sf=np.array([p.vertices[:] for p in sm.polygons])
# the completed head sits a little differently: bring the first face onto it
nv=np.array([x.co[:] for x in new.data.vertices]);nt=bvhtree.BVHTree.FromPolygons(nv.tolist(),[p.vertices[:] for p in new.data.polygons]);sel=np.where((sv[:,1]<-.02)&(sv[:,2]>.80))[0]
far=lambda:np.array([nt.find_nearest(sv[i])[3] for i in sel]);d0=far();print('JARAK AWAL',np.percentile(d0,[50,90,99]).round(5))
for turn in range(40):
    A=sv[sel];B=np.array([nt.find_nearest(p)[0][:] for p in A]);e=np.linalg.norm(A-B,axis=1);g=e<=np.percentile(e,85);a,b2=A[g],B[g];ca,cb=a.mean(0),b2.mean(0);U,S,Vt=np.linalg.svd((a-ca).T@(b2-cb));R=(U@Vt).T
    if np.linalg.det(R)<0:Vt[-1]*=-1;R=(U@Vt).T
    s=S.sum()/((a-ca)**2).sum();sv=(sv-ca)@R.T*s+cb
print('JARAK AKHIR',np.percentile(far(),[50,90,99]).round(5),'skala',round(float(s),4));suv=np.array([u.uv[:] for u in sm.uv_layers[0].data]).reshape(-1,3,2);tree=bvhtree.BVHTree.FromPolygons(sv.tolist(),sf.tolist())
def look(uv):
    x=np.clip(uv[...,0]*W-.5,0,W-1.001);y=np.clip(uv[...,1]*H-.5,0,H-1.001);i=x.astype(int);j=y.astype(int);fx=(x-i)[...,None];fy=(y-j)[...,None];return (tex[j,i]*(1-fx)+tex[j,i+1]*fx)*(1-fy)+(tex[j+1,i]*(1-fx)+tex[j+1,i+1]*fx)*fy
def skin(c):m=c.max(-1);return ((m-c.min(-1))/np.maximum(m,1e-3)>.42)&(m>.5)
sc=look(suv.mean(1));ok=skin(sc);med=np.median(sc[ok],0);ok&=np.abs(sc-med).max(1)<.08;cen=sv[sf].mean(1);print('KULIT',med.round(3),ok.sum())
kd=kdtree.KDTree(int(ok.sum()));K=np.where(ok)[0];[kd.insert(cen[i],int(i)) for i in K];kd.balance()
# a plain face: sockets and brows smoothed away, because eyes and brows are layers of their own
import json
k_=json.load(open(D+'/kepala.json'));ca_,sa_=np.cos(k_['a']),np.sin(k_['a']);canon=lambda p:np.stack([p[:,0]*ca_+p[:,1]*sa_-k_['c'],-p[:,0]*sa_+p[:,1]*ca_,p[:,2]],1)
me=new.data;v=np.array([x.co[:] for x in me.vertices]);q=canon(v);ed=np.array([e.vertices[:] for e in me.edges]);ed=np.concatenate([ed,ed[:,::-1]]);deg=np.maximum(np.bincount(ed[:,0],minlength=len(v)),1)[:,None]
r=np.sqrt(((abs(q[:,0])-.027)/.030)**2+((q[:,2]-.902)/.031)**2);mask=np.clip((1-r)/.3,0,1)[:,None]*(q[:,1]<-.02)[:,None]
for _ in range(220):
    s_=np.zeros_like(v);np.add.at(s_,ed[:,0],v[ed[:,1]]);v=v+(s_/deg-v)*.5*mask
me.vertices.foreach_set('co',v.ravel());me.update();q=canon(v)
v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:] for p in me.polygons]);uv=np.array([u.uv[:] for u in me.uv_layers[0].data]).reshape(-1,3,2)
pos=np.full((N,N,3),np.nan,np.float32)
for t in range(len(f)):
    p=uv[t]*N-.5;lo=np.maximum(np.floor(p.min(0)).astype(int)-1,0);hi=np.minimum(np.ceil(p.max(0)).astype(int)+1,N-1);X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1));d=(p[1,1]-p[2,1])*(p[0,0]-p[2,0])+(p[2,0]-p[1,0])*(p[0,1]-p[2,1])
    if abs(d)<1e-9:continue
    a=((p[1,1]-p[2,1])*(X-p[2,0])+(p[2,0]-p[1,0])*(Y-p[2,1]))/d;b_=((p[2,1]-p[0,1])*(X-p[2,0])+(p[0,0]-p[2,0])*(Y-p[2,1]))/d;c=1-a-b_;m=(a>-.02)&(b_>-.02)&(c>-.02);pos[Y[m],X[m]]=(a[m,None]*v[f[t,0]]+b_[m,None]*v[f[t,1]]+c[m,None]*v[f[t,2]])
ys,xs=np.where(~np.isnan(pos[...,0]));P=pos[ys,xs];print('TITIK',len(P));out=np.zeros((N,N,4),np.float32);out[...,:3]=med;out[...,3]=1;col=np.empty((len(P),3))
for i,p in enumerate(P):
    q,n,t,d=tree.find_nearest(p);face=p[1]<-.030 and .80<p[2]<.862 and abs(p[0]+.003)<.036;c=None;k=0;px_=p[0]*ca_+p[1]*sa_;plainzone=p[2]>.866 and abs(px_)>.0075 and p[1]<.0
    if not plainzone and d<(.008 if face else .004):
        A,B,C=sv[sf[t]];e0,e1,e2=B-A,C-A,np.array(q)-A;d00,d01,d11,d20,d21=e0@e0,e0@e1,e1@e1,e2@e0,e2@e1;z=d00*d11-d01*d01
        if abs(z)>1e-16:
            b1=(d11*d20-d01*d21)/z;b2=(d00*d21-d01*d20)/z;c=look((1-b1-b2)*suv[t,0]+b1*suv[t,1]+b2*suv[t,2]);k=1-max(0,(d-.004)/.004) if face else 1-max(0,(d-.002)/.002)
            if not face:k*=np.clip(1-(np.abs(c-med).max()-.07)/.05,0,1)
    if k<1:
        w=[(1/(r+.006)**2,j) for _,j,r in kd.find_n(p,24)];g=sum(a*sc[j] for a,j in w)/sum(a for a,_ in w);g=g*.25+med*.75 if plainzone else g;c=g if c is None else c*k+g*(1-k)
    col[i]=c
# make-up of the skin itself: lips, blush, and the soft shade that gives the face its bones
q_=canon(P.astype(float));X_,Y_,Z_=q_.T;A_=np.abs(X_);front=np.clip((-.028-Y_)/.02,0,1)
G=lambda a,z,ra,rz:np.exp(-((A_-a)/ra)**2-((Z_-z)/rz)**2)*front
def tint(m,c):
    global col;col=col*(1+m[:,None]*(np.array(c)-1))
tint(G(.0255,.898,.017,.008),(.86,.80,.78));tint(G(.030,.871,.012,.008),(1.03,.92,.89));tint(G(.039,.856,.009,.010),(.90,.87,.86));tint(G(.0125,.886,.0035,.011),(.92,.89,.87));tint(G(0,.886,.0035,.016),(1.05,1.05,1.05))
tint(G(0,.8625,.009,.0022),(.80,.74,.72));tint(G(0,.8425,.011,.0022),(.88,.84,.82));tint(np.clip((.850-Z_)/.014,0,1)*front*np.clip((Z_-.822)/.006,0,1),(.95,.95,.97));tint(G(0,.8595,.013,.0018),(.95,.95,.97))
s_=np.clip(1-(A_/.0168)**2,0,1);line=.8520+.0016*(A_/.0168)**2;up=.0043*s_**.65*(1-.20*np.exp(-(A_/.0022)**2));lo_=.0058*s_**.60;soft=lambda d:np.clip(d/.0007+.5,0,1)
lip=np.where(Z_>=line,soft(line+up-Z_),soft(Z_-(line-lo_)))*(s_>0)*front;tint(lip,(.90,.66,.64));tint(np.exp(-((Z_-line)/.0007)**2)*(A_<.0172)*front,(.52,.42,.40));tint(G(0,.8487,.007,.0016),(1.07,1.08,1.08))
col=np.clip(col,0,1);out[ys,xs,:3]=col
# bleed past the seams
fill=np.zeros((N,N),bool);fill[ys,xs]=1
for _ in range(6):
    for dy,dx in((0,1),(1,0),(0,-1),(-1,0)):
        r=np.roll(fill,(dy,dx),(0,1))&~fill;out[r]=np.roll(out,(dy,dx),(0,1))[r];fill|=r
img=bpy.data.images.new('Kepala',N,N);img.pixels.foreach_set(out.ravel());img.filepath_raw=D+'/Kepala.png';img.file_format='PNG';img.save();img.pack()
mt=new.data.materials[0]
for n in mt.node_tree.nodes:
    if n.type=='TEX_IMAGE':n.image=img
new.name='tripo_part_12'
import bmesh
# a grown, handsome face: longer jaw, firm chin, cheekbones, slim nose, smaller ears
v=np.array([x.co[:] for x in me.vertices]);q=canon(v);x,y,z=q.T.copy();sg=np.sign(x);f=np.clip((-.008-y)/.03,0,1);f=f*f*(3-2*f)
S=lambda e0,e1,t:(lambda u:u*u*(3-2*u))(np.clip((t-e0)/(e1-e0),0,1));B=lambda a,yy,zz,ra,ry,rz:np.exp(-((abs(x)-a)/ra)**2-((y-yy)/ry)**2-((z-zz)/rz)**2)
ear=S(.049,.056,abs(x))*S(.855,.862,z)
nose=S(.017,.009,abs(x))*S(.8615,.8655,z)*S(.895,.884,z)*S(-.060,-.066,y)
x2=x*(1-.13*S(.872,.838,z)*f)*(1-.20*nose);y2=y+.0038*nose*S(-.066,-.078,y)
y2-=.0042*B(0,-.061,.833,.012,.02,.008)+.0016*B(.026,-.055,.909,.020,.02,.006)+.0022*B(0,-.066,.892,.006,.02,.010)
y2+=.0026*B(.0255,-.058,.8945,.0125,.02,.0075)
x2+=sg*(.0016*B(.043,-.040,.874,.012,.018,.007)-.0026*B(.040,-.038,.853,.012,.02,.009)+.0014*B(.032,-.030,.838,.010,.016,.007))
y2-=.0011*B(0,-.066,.8485,.010,.02,.0028)+.0007*B(0,-.066,.8545,.010,.02,.0020)
z2=z-.0065*S(.866,.832,z)*f
x2=x2+ear*(np.sign(x)*.0505-x2)*.34;z2=z2+ear*(.884-z2)*.14;y2=y2+ear*(y.mean()*0-.004-y2)*.0
lo=np.stack([x2,y2,z2],1);back_=np.stack([(lo[:,0]+k_['c'])*ca_-lo[:,1]*sa_,(lo[:,0]+k_['c'])*sa_+lo[:,1]*ca_,lo[:,2]],1);me.vertices.foreach_set('co',back_.ravel());me.update()
for nm,lift in(('Mata',.0011),('Alis',.0016)):
    bm=bmesh.new();bm.from_mesh(me);bm.normal_update();c0=canon(np.array([x.co[:] for x in bm.verts]));keep=(abs(c0[:,0])<.054)&(c0[:,2]>.866)&(c0[:,2]<.934)&(c0[:,1]<-.025);bm.verts.ensure_lookup_table();ns=[x.normal.copy() for x in bm.verts]
    for x,n_ in zip(bm.verts,ns):x.co+=n_*lift
    L=bm.loops.layers.uv.active
    for fc in bm.faces:
        for l in fc.loops:i=l.vert.index;l[L].uv=((c0[i,0]+.052)/.104,(c0[i,2]-.868)/.064)
    bmesh.ops.delete(bm,geom=[x for x in bm.verts if not keep[x.index]],context='VERTS');m2=bpy.data.meshes.new(nm);bm.to_mesh(m2);ob=bpy.data.objects.new(nm,m2);bpy.context.scene.collection.objects.link(ob)
    mt2=bpy.data.materials.new(nm);mt2.use_nodes=True;nt2=mt2.node_tree;tx=nt2.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(D+'/'+nm+'.png');tx.image.pack();tx.extension='CLIP';bs=next(n for n in nt2.nodes if n.type=='BSDF_PRINCIPLED');nt2.links.new(tx.outputs[0],bs.inputs['Base Color']);nt2.links.new(tx.outputs[1],bs.inputs['Alpha']);nt2.nodes.active=tx;m2.materials.append(mt2);print('LAPIS',nm,len(m2.polygons))
bpy.ops.wm.save_as_mainfile(filepath=D+'/bagian2.blend')
