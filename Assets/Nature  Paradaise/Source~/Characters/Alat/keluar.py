# Writes every part as plain numbers (rest pose, player's bones) with one picture per part, for Unity.
import bpy,sys,json,os,numpy as np
from mathutils import Matrix
D=sys.argv[-1];O=D+'/unity';os.makedirs(O,exist_ok=True);bpy.ops.wm.open_mainfile(filepath=D+'/karakter.blend');rig=bpy.data.objects['Armature']
bones=[b for b in rig.data.bones if b.name.startswith('mixamorig:') and not b.name.endswith('_end')]
names=[b.name for b in bones];ix={n:i for i,n in enumerate(names)};heads=[round(float(c),6) for b in bones for c in rig.matrix_world@b.head_local];res=dict(bones=names,heads=heads,parts=[])
for o in bpy.data.objects:
    if o.type!='MESH' or o.name not in('Badan','Mata','Alis','Rambut','Atasan','Bawahan','Sepatu','Kemeja','KemejaPolos','Jeans','Bot'):continue
    me=o.data;ims=[]
    for m in me.materials:
        ims.append([n.image for n in m.node_tree.nodes if n.type=='TEX_IMAGE'][0])
    # shelf packing, biggest first
    order=sorted(range(len(ims)),key=lambda i:-ims[i].size[1]);width=max(max(i.size[0] for i in ims),2048 if len(ims)>2 else 1024 if len(ims)==2 else 0);x=y=sh=0;at={}
    for i in order:
        w,h=ims[i].size
        if x+w>width:x=0;y+=sh;sh=0
        at[i]=(x,y);x+=w;sh=max(sh,h)
    height=1
    while height<y+sh:height*=2
    px=np.zeros((height,width,4),np.float32)
    for i,(a,b) in at.items():
        w,h=ims[i].size;t=np.empty(w*h*4,np.float32);ims[i].pixels.foreach_get(t);px[b:b+h,a:a+w]=t.reshape(h,w,4)
    im=bpy.data.images.new('a',width,height,alpha=True);im.alpha_mode='STRAIGHT';im.pixels.foreach_set(px.ravel());im.filepath_raw=f'{O}/{o.name}.png';im.file_format='PNG';im.save()
    me.calc_loop_triangles();uv=me.uv_layers['UVMap'].data;key={};V=[];N=[];U=[];BI=[];BW=[];T=[];gn=[ix[g.name] for g in o.vertex_groups];mask=me.attributes['tutup'].data if 'tutup' in me.attributes else None;H=[];cn=me.corner_normals
    for t in me.loop_triangles:
        H.append((mask[t.vertices[0]].value&mask[t.vertices[1]].value&mask[t.vertices[2]].value) if mask else 0)
        i=t.material_index;a,b=at[i];w,h=ims[i].size
        for l in t.loops:
            vi=me.loops[l].vertex_index;u=uv[l].uv;q=((u[0]*w+a)/width,(u[1]*h+b)/height);k=(vi,round(q[0],5),round(q[1],5))
            if k not in key:
                key[k]=len(V)//3;V+=[round(float(c),6) for c in me.vertices[vi].co];N+=[round(float(c),4) for c in cn[l].vector];U+=[round(q[0],6),round(q[1],6)]
                g=sorted(((e.weight,gn[e.group]) for e in me.vertices[vi].groups),reverse=True)[:4];s=sum(e[0] for e in g);g+=[(0,0)]*(4-len(g));BI+=[e[1] for e in g];BW+=[round(e[0]/s,5) for e in g]
            T.append(key[k])
    res['parts'].append(dict(name=o.name,v=V,n=N,uv=U,bi=BI,bw=BW,t=T,h=H));print('KELUAR',o.name,len(V)//3,len(T)//3,(width,height))
json.dump(res,open(O+'/Cowok.json','w'),separators=(',',':'));print('UKURAN',os.path.getsize(O+'/Cowok.json')//1024,'KB')
