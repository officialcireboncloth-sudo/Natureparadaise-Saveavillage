# cat_kain.py : turns a photo-like cloth picture into a painted one: small patches of one colour, soft dark folds
import bpy,numpy as np
def box(A,r):
    for ax in(0,1):
        P=np.concatenate([np.repeat(A.take([0],ax),r+1,ax),A,np.repeat(A.take([-1],ax),r,ax)],ax);C=np.cumsum(P,ax,dtype=np.float64);n=A.shape[ax];A=(C.take(range(2*r+1,2*r+1+n),ax)-C.take(range(n),ax))/(2*r+1)
    return A
def brush(P,r=3):  # Kuwahara: every point takes the calmest of the four patches it lies in
    L=P@np.array([.3,.59,.11]);h=r//2+1;M=box(P,h);m=box(L[...,None],h)[...,0];V=box((L*L)[...,None],h)[...,0]-m*m;best=np.full(L.shape,9.);R=P.copy()
    for i in(-h,h):
        for j in(-h,h):v=np.roll(V,(i,j),(0,1));k=v<best;best=np.where(k,v,best);R[k]=np.roll(M,(i,j),(0,1))[k]
    return R
def folds(o,size=512):
    S=bpy.context.scene;me=o.data;pic=bpy.data.images.new('ao',size,size);pic.colorspace_settings.name='Non-Color';keep=[m for m in me.materials];mt=bpy.data.materials.new('ao');mt.use_nodes=True;nt=mt.node_tree;[nt.nodes.remove(q) for q in list(nt.nodes)];ao=nt.nodes.new('ShaderNodeAmbientOcclusion');ao.inputs['Distance'].default_value=.035;ao.samples=8;ao.only_local=True;e=nt.nodes.new('ShaderNodeEmission');u=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(ao.outputs['AO'],e.inputs[0]);nt.links.new(e.outputs[0],u.inputs[0]);tx=nt.nodes.new('ShaderNodeTexImage');tx.image=pic;nt.nodes.active=tx;me.materials.clear();me.materials.append(mt)
    S.render.engine='CYCLES';S.cycles.samples=6;S.cycles.device='CPU';S.render.threads_mode='FIXED';S.render.threads=3;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.bake(type='EMIT',margin=6);A=np.array(pic.pixels[:],np.float32).reshape(size,size,4)[...,0];me.materials.clear();[me.materials.append(m) for m in keep];return A
PLAIN={'ckaus':.86,'grokpita':.80}
CALM={'grokrenda':0,'grokpita':.30,'gvestjas':.35}
def shut(A,r):  # small dark spots close, wide shade stays
    for f in(np.maximum,np.minimum):
        for ax in(0,1):
            B=A.copy()
            for d in range(-r,r+1):B=f(B,np.roll(A,d,ax))
            A=B
    return A
def paint(PX,o,strong=.55,name=''):
    if PLAIN.get(name):  # stains on a cloth of one colour
        L=PX@np.array([.3,.59,.11]);m=np.median(L[L>.02]);c=np.median(PX[abs(L-m)<.06],0);PX=PX.copy();PX[L<m*PLAIN[name]]=c*.97
    if name in('grokrenda','grokpita'):  # one colour all over; the folds are shaded by their own shape
        L=PX@np.array([.3,.59,.11]);m=np.median(L[L>.05]);c=np.median(PX[abs(L-m)<.04],0)*(1.04 if name=='grokrenda' else 1.15);PX=np.broadcast_to(c,PX.shape).astype(np.float32).copy()
    P=brush(PX,3);A=box(folds(o)[...,None].astype(np.float64),1)[...,0];A=np.repeat(np.repeat(A,PX.shape[0]//A.shape[0],0),PX.shape[1]//A.shape[1],1);A=box(A[...,None],1)[...,0];m=np.median(A[(A<.999)&(A>.4)]) if ((A<.999)&(A>.4)).any() else 1;A=np.where(A<.33,m*.92,np.clip(A,.45,1));A=.3*A+.7*shut(A,6);A=box(A[...,None],2)[...,0];strong=CALM.get(name,strong);k=np.clip(A/max(m,.3),0,1.25);s=np.maximum(1+(k-1)*strong,.76);L=(P@np.array([.3,.59,.11]))[...,None];sat=L+(P-L)*1.10;dark=np.clip(1-s,0,1)[...,None];tint=1-dark*np.array([.80,1.0,1.08]);lift=np.clip(s-1,0,1)[...,None]*.5;R=np.clip(sat*tint*(1+lift),0,1);return (.85*R+.15*np.clip(PX*s[...,None],0,1)).astype(np.float32)
