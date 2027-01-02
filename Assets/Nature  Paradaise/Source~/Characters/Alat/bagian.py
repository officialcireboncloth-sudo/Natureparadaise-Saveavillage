# bagian.py D who name... : hair (pas_*) and clothes (bj_*) moved with the body onto the player's rest pose, written for Unity
import bpy,sys,json,numpy as np
from mathutils import Vector,kdtree
a=sys.argv[sys.argv.index('--')+1:];D,who=a[:2];sys.path.insert(0,D);import tulis,mulus,dada,cat_kain
OUT=f'{D}/keluar/{who.capitalize()}';Z=np.load(f'{D}/tl_{who}.npz');bt,W,L,O=Z['t'],Z['w'],Z['L'],Z['O'];names=[str(x) for x in Z['names']];kinds={l.split()[1]:l.split()[2] for l in open(D+'/bj.txt') if l.split() and l.split()[0]==who};order=json.load(open(f'{D}/keluar/{who}_urut.json'))
def act(*os):
    bpy.ops.object.select_all(action='DESELECT')
    for o in os:o.select_set(True)
    bpy.context.view_layer.objects.active=os[0]
def put(o,v):o.data.vertices.foreach_set('co',v.astype(np.float32).ravel());o.data.update()
def move(v,w):return sum(w[:,[j]]*(v@L[j].T+O[j]) for j in range(len(names)))
def hair(v):  # what hangs below the chin keeps clear of the clothes and leans on the back as much as on the head
    low=np.clip((.835-v[:,2])/.07,0,1);low=low*low*(3-2*low);near=abs(bt[:,0])<.17;B=bt[near];wb=W[near];f=(B[:,2]>.60);B=B[f];wb=wb[f];kd=kdtree.KDTree(len(B));[kd.insert(q,i) for i,q in enumerate(B)];kd.balance();H=np.eye(len(names))[names.index('Head')];w=np.tile(H,(len(v),1));v=v.copy()
    ring={}
    for i in np.where(low>0)[0]:
        g=kd.find_n(v[i],10);k=np.array([1/(d+.006)**2 for _,_,d in g]);k/=k.sum();tb=sum(x*wb[j] for x,(_,j,_) in zip(k,g));tb=tb*np.array(['Spine' in n or n in('Neck','Head') for n in names]);tb/=max(tb.sum(),1e-6);w[i]=(1-low[i])*H+low[i]*tb
    m=w;r=move(v,m)
    # the outside of all tops (hoods apart) as two height maps, back and front; each column of hair moves out as one until it lies on top
    import glob,os
    P=[np.zeros((0,3))]
    for g in order:
        if kinds[g]!='atas' or 'hudi' in g:continue
        q=open(f'{OUT}/{g}.bin','rb').read();k=int.from_bytes(q[:4],'little');P.append(np.frombuffer(q,'<f4',k*3,8).reshape(-1,3))
    P=np.concatenate(P);P=P[abs(P[:,0])<.16];C=.006;cell=lambda p:(np.clip(((p[:,0]+.18)/C).astype(int),0,59),np.clip(((p[:,2]-.55)/C).astype(int),0,59));mid=.030
    def spread(G,fill,n):
        for _ in range(n):
            s=np.stack([np.roll(np.roll(G,i,0),j,1) for i in(-1,0,1) for j in(-1,0,1)]);m_=np.isfinite(s);G=np.where(np.isfinite(G)&(not fill),G,np.where(m_.any(0),np.where(m_,s,0).sum(0)/np.maximum(m_.sum(0),1),np.nan))
        return G
    for sg in(1,-1):
        G=np.full((60,60),-9.);p=P[(P[:,1]-mid)*sg>0];np.maximum.at(G,cell(p),p[:,1]*sg);G=np.where(G<-8,np.nan,G);G=spread(G,False,3)
        lo_=np.clip((.895-v[:,2])/.05,0,1) if sg>0 else np.clip(low*2.2,0,1);I=np.where((lo_>.02)&((r[:,1]-mid)*sg>0))[0]
        if len(I)==0:continue
        cx,cz=cell(r[I]);N=np.full((60,60),np.nan);ky=cx*60+cz
        for k in np.unique(ky):
            g=G[k//60,k%60]
            if np.isfinite(g):N[k//60,k%60]=max(0,g+.005-np.percentile(r[I[ky==k],1]*sg,4 if sg>0 else 30))
        if sg>0:  # the whole back moves as one sheet, more the lower it hangs
            need=np.array([np.nanpercentile(N[18:42,k],80) if np.isfinite(N[18:42,k]).sum()>3 else np.nan for k in range(60)]);k=np.where(np.isfinite(need))[0]
            if len(k)==0:continue
            need=np.interp(np.arange(60),k,need[k]);need=np.convolve(np.pad(need,4,'edge'),np.ones(9)/9,'valid');z=(r[:,2]-.55)/C;d=np.interp(z,np.arange(60),need);a_=np.clip((.945-v[:,2])/.13,0,1);a_=a_*a_*(3-2*a_);side=np.clip((r[:,1]-mid+.01)/.03,0,1);r[:,1]+=np.minimum(d,.10)*a_*side;print('BG dorong belakang',d[I].max().round(3));continue
        N=np.where(np.isfinite(N),np.maximum(N,np.nan_to_num(spread(N,True,1))),N);N=spread(N,True,3);d=np.nan_to_num(N[cx,cz]);r[I,1]+=sg*np.minimum(d,.040)*lo_[I]
    e=np.array([x.vertices[:] for x in o.data.edges]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=len(v)),1)[:,None];base=move(v,m);push=r-base
    for _ in range(6):s=np.zeros_like(push);np.add.at(s,e[:,0],push[e[:,1]]);push=.5*push+.5*s/dg
    r=base+push
    K=(1-.45*low)[:,None];w=H*(K)+m*(1-K);w=np.where(low[:,None]>0,w/w.sum(1,keepdims=True),H);return v,w,r
def shed(me,n):  # cloth that is seen from outside but looks inward (dark patches) is turned round
    from mathutils.bvhtree import BVHTree
    import bmesh
    v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:3] for p in me.polygons]);c=v[f].mean(1);o_=c-np.stack([np.zeros(len(c)),np.full(len(c),.015),c[:,2]],1);o_/=np.maximum(np.linalg.norm(o_,axis=1,keepdims=True),1e-6);fn=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]);fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12);d=(fn*o_).sum(1);T=BVHTree.FromPolygons(v.tolist(),f.tolist());turn=[k for k in np.where(d<-.12)[0] if T.ray_cast(Vector(c[k]+o_[k]*.0004),Vector(o_[k]),.08)[0] is None]
    b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();F=[b.faces[k] for k in turn];bmesh.ops.split(b,geom=F);b.faces.ensure_lookup_table();b.to_mesh(me);b.free()
    v=np.array([x.co[:] for x in me.vertices]);f=np.array([p.vertices[:3] for p in me.polygons]);key={tuple(np.round(q,6)) for q in c[turn]};c2=v[f].mean(1);b=bmesh.new();b.from_mesh(me);b.faces.ensure_lookup_table();F=[b.faces[k] for k in range(len(f)) if tuple(np.round(c2[k],6)) in key];bmesh.ops.reverse_faces(b,faces=F);b.to_mesh(me);b.free();print('BG lapisan',n,(d<-.12).sum(),'dibalik',len(turn),len(F))
def sides(o):  # cloth and lining are lit apart, though they share points
    me=o.data;v=np.array([x.co[:] for x in me.vertices]);_,tw=np.unique(np.round(v,5),axis=0,return_inverse=True);tw=tw.ravel();F=np.array([p.vertices[:3] for p in me.polygons]);A=np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]]);c=v[F].mean(1);out_=(A*(c-np.stack([np.zeros(len(c)),np.full(len(c),.015),c[:,2]],1))).sum(1)>0;R=np.zeros((len(F),3,3))
    for s in(True,False):
        I=out_==s;N=np.zeros((tw.max()+1,3));T=tw[F[I]]
        for k in range(3):np.add.at(N,T[:,k],A[I])
        e=np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);u=lambda q:q/np.maximum(np.linalg.norm(q,axis=1,keepdims=True),1e-12);N=u(N)
        for _ in range(3):g=np.clip((N[e[:,0]]*N[e[:,1]]).sum(1,keepdims=True),0,1);q=N.copy();np.add.at(q,e[:,0],N[e[:,1]]*g*.5);N=u(q)
        R[I]=N[T]
    me.normals_split_custom_set(R.reshape(-1,3).tolist())
for n in a[2:]:
    import bot,halus
    if n in bot.ALL:bot.make(D,who,OUT,bt,W,names,move,tulis,n);continue
    if n not in kinds:
        bpy.ops.wm.open_mainfile(filepath=f'{D}/pas_{who}_{n}.blend');S=bpy.context.scene
        bpy.context.view_layer.update();halus.head([o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith(who+'3')])
        for o in list(bpy.data.objects):
            if o.type!='MESH' or o.name in('Mata','Alis') or o.name.startswith(who+'3'):bpy.data.objects.remove(o)
        os=[o for o in bpy.data.objects];bpy.context.view_layer.update()
        main=max(os,key=lambda o:len(o.data.polygons));mi=tulis.image_of(main.data.materials[0]);mp=np.array(mi.pixels[:],np.float32).reshape(-1,4)[::7,:3];mp=mp[mp.max(1)>.004];tone=np.median(mp,0);tone=np.where(tone<.04045,tone/12.92,((tone+.055)/1.055)**2.4) if mi.colorspace_settings.name=='sRGB' else tone
        for o in os:
            o.hide_render=False;o.data.transform(o.matrix_world.copy());o.parent=None;o.matrix_world.identity()
            if not o.data.uv_layers:o.data.uv_layers.new(name='UVMap')
            o.data.uv_layers[0].name='UVMap'
            for m in o.data.materials:
                b=next(q for q in m.node_tree.nodes if q.type=='BSDF_PRINCIPLED');im=tulis.image_of(m);col=b.inputs['Base Color'].default_value[:];nt=m.node_tree;[nt.nodes.remove(q) for q in list(nt.nodes)];e=nt.nodes.new('ShaderNodeEmission');u=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(e.outputs[0],u.inputs[0]);e.inputs[0].default_value=col
                if not im:  # painted strands, running down
                    tc=nt.nodes.new('ShaderNodeNewGeometry');mp_=nt.nodes.new('ShaderNodeMapping');mp_.inputs['Scale'].default_value=(230,90,5);no=nt.nodes.new('ShaderNodeTexNoise');no.inputs['Scale'].default_value=1;no.inputs['Detail'].default_value=3;rp=nt.nodes.new('ShaderNodeValToRGB');rp.color_ramp.elements[0].position=.3;rp.color_ramp.elements[1].position=.7;rp.color_ramp.elements[0].color=(*(tone*.42),1);rp.color_ramp.elements[1].color=(*(tone*1.15),1);nt.links.new(tc.outputs['Position'],mp_.inputs[0]);nt.links.new(mp_.outputs[0],no.inputs[0]);nt.links.new(no.outputs[0],rp.inputs[0]);nt.links.new(rp.outputs[0],e.inputs[0])
                if im:x=nt.nodes.new('ShaderNodeTexImage');x.image=im;nt.links.new(x.outputs[0],e.inputs[0])
        if n in('rlurus','rpanjang') and who=='cewek':  # the filling sheet tucks in under the hair and ends with it
            import bmesh
            mv=np.array([x.co[:] for x in main.data.vertices]);low_=np.percentile(mv[mv[:,1]>.02][:,2],1)
            for o in os:
                if o is main or o.name.startswith('KulitRambut'):continue
                q=np.array([x.co[:] for x in o.data.vertices]);top=q[:,2].max();k=np.clip((top-q[:,2])/.10,0,1);q[:,1]-=.030*(1-k)+.010*k;o.data.vertices.foreach_set('co',q.astype(np.float32).ravel());b=bmesh.new();b.from_mesh(o.data);b.verts.ensure_lookup_table();gone=q[:,2]<low_;bmesh.ops.delete(b,geom=[b.verts[i] for i in np.where(gone)[0]],context='VERTS');b.to_mesh(o.data);b.free();print('BG tirai',n,o.name,round(float(top),3),round(float(low_),3),int(gone.sum()))
        act(*os);bpy.ops.object.join() if len(os)>1 else None;big=os[0];o=big.copy();o.data=big.data.copy();S.collection.objects.link(o);act(o);halus.melt(o,n);md=o.modifiers.new('d','DECIMATE');md.ratio=min(1,16000/(2*len(o.data.polygons)));bpy.ops.object.modifier_apply(modifier='d')
        me=o.data
        for l in list(me.uv_layers):me.uv_layers.remove(l)
        me.uv_layers.new(name='UVMap');bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.2,island_margin=.002,area_weight=.3);bpy.ops.object.mode_set(mode='OBJECT')
        pic=bpy.data.images.new('g',1024,1024);mt=bpy.data.materials.new('r');mt.use_nodes=True;tx=mt.node_tree.nodes.new('ShaderNodeTexImage');tx.image=pic;mt.node_tree.nodes.active=tx;me.materials.clear();me.materials.append(mt);me.polygons.foreach_set('material_index',[0]*len(me.polygons))
        S.render.engine='CYCLES';S.cycles.samples=2;S.cycles.device='CPU';S.render.threads_mode='FIXED';S.render.threads=3;act(o,big);bpy.ops.object.bake(type='EMIT',use_selected_to_active=True,cage_extrusion=.006,max_ray_distance=.03,margin=6)
        px=np.array(pic.pixels[:],np.float32).reshape(1024,1024,4);hole=px[...,:3].max(2)<.002
        if hole.any():px[hole,:3]=np.median(px[~hole][:,:3],0);Lu=px[...,:3]@np.array([.2126,.7152,.0722]);md=np.median(Lu[~hole]);q=Lu/max(md,1e-4);print('BG terang',n,np.percentile(q[~hole],[2,25,75,98]).round(2));q=halus.paint(o,np.where(q>1,q**.22,np.maximum(q,.05)**.6));px[...,:3]=np.median(px[~hole][:,:3],0)*q[...,None];px[...,3]=1;pic.pixels.foreach_set(px.ravel());pic.update()
        v=np.array([x.co[:] for x in me.vertices]);v,w,r_=hair(v);put(o,r_);[setattr(p,'use_smooth',True) for p in me.polygons];print('BG rambut',n,tulis.part(o,n,w,names,OUT,None,1024,pic),len(me.polygons));continue
    kind=kinds[n];bpy.ops.wm.open_mainfile(filepath=f'{D}/bj_{who}_{n}.blend');o=bpy.data.objects['Baju'];me=o.data;shed(me,n) if n in('grokrenda','grokpita') else None;im=tulis.image_of(me.materials[0]);PX=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4)[...,:3];zv=np.array([x.co.z for x in me.vertices]);z0,z1=(zv.min()+.003,.718) if kind=='atas' else (zv.min()+.004 if kind=='rok' else .475,zv.max()-.001);PX,_=(PX,0) if n not in mulus.TAMBAL else mulus.mend(o,kind,n,PX,z0,z1,*mulus.__dict__.get('KHUSUS',{}).get(n,()));PX=cat_kain.paint(PX,o,.55,n);bpy.context.view_layer.update();pic=bpy.data.images.new('m',PX.shape[1],PX.shape[0]);pic.pixels.foreach_set(np.concatenate([PX,np.ones((*PX.shape[:2],1),np.float32)],2).astype(np.float32).ravel());pic.update();v=np.array([x.co[:] for x in me.vertices]);f=[tuple(p.vertices) for p in me.polygons];hide=None
    if kind!='atas':  # the waist goes away under each top
        c=np.array([p.center[:] for p in me.polygons]);ang=lambda p:((np.arctan2(p[:,0],p[:,1])/(2*np.pi)+.5)*40).astype(int)%40;hide=np.zeros(len(f),np.int64);zt=np.array([v[list(q)][:,2].min() for q in f])
        for t in order:
            if kinds[t]!='atas':continue
            with bpy.data.libraries.load(f'{D}/bj_{who}_{t}.blend') as (x,y):y.meshes=[bpy_n for bpy_n in x.meshes][:]
            g=max(y.meshes,key=lambda m:len(m.vertices));tv=np.array([q.co[:] for q in g.vertices]);tv=tv[abs(tv[:,0])<.17];hem=np.full(40,9.);np.minimum.at(hem,ang(tv),tv[:,2]);hem=np.max([np.roll(hem,d) for d in(-1,0,1)],0);hide|=(zt>hem[ang(c)]+.010).astype(np.int64)<<order.index(t)
            [bpy.data.meshes.remove(m) for m in y.meshes]
    ok=('Spine','Hips','Neck','Shoulder','Arm','UpLeg') if kind=='atas' else ('Spine','Hips','Leg');good=np.array([any(q in k for q in ok) for k in names]);split=(lambda p:abs(p[:,0])>.14) if kind=='atas' else (lambda p:p[:,2]<.44);w=np.zeros((len(v),len(names)));side=v[:,0]>=0
    for s in(0,1):
        src=np.where((((bt[:,0]>=0)==bool(s))|(~split(bt)))&((W*good).sum(1)>.25))[0];kd=kdtree.KDTree(len(src));[kd.insert(bt[i],int(i)) for i in src];kd.balance()
        for i in np.where(side==bool(s))[0]:
            for co,j,d in kd.find_n(v[i],8):w[i]+=W[j]/(d+.004)**2
    axis=np.stack([np.where(abs(v[:,0])>.14,v[:,0],np.where((v[:,2]<.46)&(kind=='bawah'),.085*np.sign(v[:,0]),0)),np.full(len(v),.015),np.where(abs(v[:,0])>.14,.757,v[:,2])],1);out_=v-axis;out_/=np.maximum(np.linalg.norm(out_,axis=1,keepdims=True),1e-6);inner=((np.array([x.normal[:] for x in me.vertices])*out_).sum(1)<-.35).astype(float);v=v-out_*(.0028*inner)[:,None]*(1 if n not in('grokkotak','gplisket','grokpita') else 0)  # the lining steps in, away from the outside
    w*=good;w/=np.maximum(w.sum(1,keepdims=True),1e-9);_,tw=np.unique(np.round(v,5),axis=0,return_inverse=True);tw=tw.ravel();M=tw.max()+1;w2=np.zeros((M,len(names)));np.add.at(w2,tw,w);w2/=np.bincount(tw)[:,None];F=tw[np.array([q[:3] for q in f])];e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]);e=np.concatenate([e,e[:,::-1]]);dg=np.maximum(np.bincount(e[:,0],minlength=M),1)[:,None]
    for _ in range(70 if kind=='rok' else 12):s=np.zeros_like(w2);np.add.at(s,e[:,0],w2[e[:,1]]);w2=.5*w2+.5*s/dg
    w=w2[tw];w/=w.sum(1,keepdims=True);r_=move(v,w);put(o,dada.bust(r_) if who=='cewek' and kind=='atas' else r_);[setattr(p,'use_smooth',True) for p in me.polygons];sides(o) if n in('grokrenda','grokpita') else mulus.calm(o,1);print('BG baju',n,tulis.part(o,n,w,names,OUT,hide,1024,pic),len(f))
