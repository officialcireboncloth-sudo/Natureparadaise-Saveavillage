# ikon.py D who k n : pictures for the choices of the character screen (every n-th, from k), see-through background
import bpy,sys,os,json,struct,numpy as np
from mathutils import Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));a=sys.argv[sys.argv.index('--')+1:];D,who=a[:2];K,N=map(int,a[2:4]);only=a[4:];W=who.capitalize();I=f'{D}/keluar/{W}';O=f'{I}/ikon';os.makedirs(O,exist_ok=True);names=open(I+'/Badan.txt').read().split('\n');names=[x.strip() for x in names];T=json.load(open(I+'/tulang.json'));H={b.replace('mixamorig:',''):np.array(T['heads'][i*3:i*3+3]) for i,b in enumerate(T['bones'])}
bpy.ops.wm.read_factory_settings(use_empty=True);S=bpy.context.scene
def read(n):
    b=open(f'{I}/{n}.bin','rb').read();nv,nt=struct.unpack('<ii',b[:8]);g=lambda t,c,o:np.frombuffer(b,t,nv*c,8+nv*o).reshape(-1,c)
    return dict(v=g('<f4',3,0).copy(),n=g('<f4',3,12),uv=g('<f4',2,24),i=g('<i4',4,32),w=g('<f4',4,48),t=np.frombuffer(b,'<i4',nt*3,8+nv*64).reshape(-1,3),h=np.frombuffer(b,'<i8',nt,8+nv*64+nt*12))
def down(m,ang=58):  # arms hang
    v,nn=m['v'].copy(),m['n'].copy()
    for s,x in(('Left',1),('Right',-1)):
        w=sum(m['w'][:,k]*np.array([names[j].startswith(s) and ('Arm' in names[j] or 'Hand' in names[j]) for j in m['i'][:,k]]) for k in range(4))[:,None];q=np.radians(ang)*x;R=np.array([[np.cos(q),0,np.sin(q)],[0,1,0],[-np.sin(q),0,np.cos(q)]]);p=H[s+'Arm'];v=v*(1-w)+((v-p)@R.T+p)*w;nn=nn*(1-w)+nn@R.T*w
    return v,nn
SK=None
import wajah
def turned(a,b,t,nn):  # the painted normals turn along with the surface
    _,i,inv=np.unique(np.round(a*20000).astype(np.int64),axis=0,return_index=True,return_inverse=True);inv=inv.ravel()
    def nor(p):q=p[i][inv];f=np.cross(q[t[:,1]]-q[t[:,0]],q[t[:,2]]-q[t[:,0]]);o=np.zeros((len(i),3));[np.add.at(o,inv[t[:,k]],f) for k in range(3)];return (o/np.maximum(np.linalg.norm(o,axis=1,keepdims=True),1e-12))[inv]
    return nn+(nor(b)-nor(a))
def show(n,pic=None,pose=False,on=0,tint=None,shape=0,lift=0,cut=None):
    m=read(n);v,nn=down(m) if pose else (m['v'],m['n']);t=m['t'][(m['h']&on)==0]
    if cut is not None:t=t[v[t][:,:,2].min(1)>cut]
    if shape:
        hw=sum(m['w'][:,k]*(np.array(names)[m['i'][:,k]]=='Head') for k in range(4))[:,None];v0=v;v=v+wajah.warp(v-H['Head'],who,shape,n in('Badan','Mata','Alis'))*hw;nn=turned(v0,v,m['t'],nn)
    me=bpy.data.meshes.new(n);me.from_pydata(v.tolist(),[],t.tolist());u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',m['uv'][t.ravel()].ravel());me.polygons.foreach_set('use_smooth',[True]*len(t));me.normals_split_custom_set_from_vertices((nn/np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-6)).tolist());o=bpy.data.objects.new(n,me);S.collection.objects.link(o)
    mt=bpy.data.materials.new(n);mt.use_nodes=True;nt=mt.node_tree;bs=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED');tx=nt.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(f'{I}/{pic or n+".jpg"}');bs.inputs['Roughness'].default_value=.95;out=tx.outputs[0]
    if (pic or '').endswith('png'):nt.links.new(tx.outputs[1],bs.inputs['Alpha']);mt.surface_render_method='BLENDED'
    if tint is not None:
        im=tx.image;flat=(pic or '').endswith('png');px=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4);uu=m['uv'];c=px[(uu[:,1]*im.size[1]).astype(int)%im.size[1],(uu[:,0]*im.size[0]).astype(int)%im.size[0],:3];lin=lambda q:np.where(q<.04045,q/12.92,((q+.055)/1.055)**2.4);c=c[c[:,0]-c[:,2]>.2] if n=='Badan' else px[px[...,3]>.6][:,:3] if flat else c;k=lin(np.array(tint))/lin(c.mean(0));mx=nt.nodes.new('ShaderNodeVectorMath');mx.operation='MULTIPLY';mx.inputs[1].default_value=k;nt.links.new(out,mx.inputs[0]);out=mx.outputs[0]
    nt.links.new(out,bs.inputs['Base Color']);me.materials.append(mt);return o,v[np.unique(t)]
S.render.engine='BLENDER_EEVEE';S.render.resolution_x=S.render.resolution_y=192;S.render.film_transparent=True;S.view_settings.view_transform='Standard';S.world=bpy.data.worlds.new('w');S.world.use_nodes=True;bg=next((n for n in S.world.node_tree.nodes if n.type=='BACKGROUND'),None) or S.world.node_tree.nodes.new('ShaderNodeBackground');bg.inputs[0].default_value=(.9,.95,1,1);bg.inputs[1].default_value=.75;S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGBA'
l=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN'));l.data.energy=2.6;S.collection.objects.link(l);cd=bpy.data.cameras.new('c');c=bpy.data.objects.new('c',cd);S.collection.objects.link(c);S.camera=c;cd.type='ORTHO'
def snap(name,turn,up,at=None,size=None,pts=None):
    g=np.radians(turn);d=Vector((np.sin(g),-np.cos(g),up)).normalized();q=(-d).to_track_quat('-Z','Y');R=np.array(q.to_matrix());
    if pts is not None:s=pts@R;lo,hi=s.min(0),s.max(0);at=R@((lo+hi)/2);size=max((hi-lo)[:2])*1.05
    c.location=Vector(at)+d*3;c.rotation_euler=q.to_euler();cd.ortho_scale=size;l.rotation_euler=Vector((-d.x*.8-.45,-d.y*.8,-.75)).to_track_quat('-Z','Y').to_euler();S.render.filepath=f'{O}/{name}.png';bpy.ops.render.render(write_still=True)
def clear():
    for o in list(S.collection.objects):
        if o.type=='MESH':bpy.data.objects.remove(o)
order=json.load(open(f'{D}/keluar/{who}_urut.json'));kind={q.split()[1]:q.split()[2] for q in open(D+'/bj.txt') if q.split() and q.split()[0]==who};L=json.load(open(f'{D}/keluar/daftar.json'))[who];SKIN=(.84,.60,.45);HAIR=(.36,.23,.16);BROW=(.24,.15,.11);eye=read('Mata')['v'];ec=(eye.min(0)+eye.max(0))/2;hd=H['Head'];jobs=[('k',n) for n in order]+[('r',n) for n in L['rambut']]+[('s',n) for n in L['sepatu']]+[('t','ransel'),('t','selempang'),('t','TanpaTas')]+[('m',i) for i in range(1,6)]+[('a',i) for i in range(1,6)]+[('h',i) for i in range(8)]+[('x','Botak'),('x','Telanjang'),('x','Orang')]
if only:jobs=[j for j in jobs if str(j[1]) in only]
for t,n in jobs[K::N]:
    clear();face=lambda sh=0,e=1,b=1:(show('Badan',None,False,0,SKIN,sh,cut=hd[2]-.055),show('Mata',f'Mata{e}.png',shape=sh),show('Alis',f'Alis{b}.png',shape=sh,tint=BROW))
    if t=='k':
        o,p=show(n,None,kind[n]=='atas');snap(n,12 if kind[n]!='rok' else 8,.10,pts=p)
    elif t=='s':
        o,p=show(n);q=np.array([x.co[:] for x in o.data.vertices]);near=lambda z:z-np.stack([np.sign(z[:,0])*.030,z[:,0]*0,z[:,0]*0],1);o.data.vertices.foreach_set('co',near(q).astype(np.float32).ravel());o.data.update();p=near(p);snap(n,38,.42,pts=p)
    elif t=='t':
        if n=='TanpaTas':o,p=show('kemeja' if who=='cowok' else 'gblussailor',None,True);snap(n,180,.05,pts=p)
        else:o,p=show(n);snap(n,155 if n=='ransel' else 118,.16,pts=p)
    elif t=='r':
        face();o,p=show(n,None,tint=HAIR);b=read('Badan')['v'];b=b[b[:,2]>hd[2]-.03];snap(n,24,.06,pts=np.concatenate([p,b]))
    elif t=='m':face(0,n,1);snap(f'Mata{n}',0,0,at=ec+np.array([0,0,.002]),size=.098)
    elif t=='a':face(0,1,n);snap(f'Alis{n}',0,0,at=ec+np.array([0,0,.014]),size=.098)
    elif t=='h':face(n);b=read('Badan')['v'];b=b[b[:,2]>hd[2]-.03];snap(f'Kepala{n}',0,0,at=(b.min(0)+b.max(0))/2,size=np.ptp(b[:,2])*1.15)
    elif n=='Botak':face();b=read('Badan')['v'];b=b[b[:,2]>hd[2]-.03];snap('Botak',24,.06,pts=b)
    elif n=='Telanjang':
        o,p=show('Badan',None,False,0,SKIN);p=p[p[:,2]<.11];snap('Telanjang',38,.42,pts=p)
    else:
        top,hair=('kemeja','racak') if who=='cowok' else ('gblussailor','rpanjang');show('Badan',None,True,1<<order.index(top),SKIN);show('Mata','Mata1.png');show('Alis','Alis1.png',tint=BROW);show(top,None,True);show(hair,None,tint=HAIR);snap('Orang',14,.03,at=(0,.02,hd[2]-.005),size=.42)
