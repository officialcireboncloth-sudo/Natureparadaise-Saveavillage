# one part as plain binary for Unity: counts, positions, normals, uv, 4 bones, 4 weights, triangles, hiding numbers; and its picture
import bpy,struct,numpy as np
def image_of(m):
    im=[n.image for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image] if m and m.node_tree else []
    return im[0] if im else None
def part(o,name,w,names,out,hide=None,size=1024,only=None):
    me=o.data;me.calc_loop_triangles();lt=np.array([t.loops[:] for t in me.loop_triangles]);pi=np.array([t.polygon_index for t in me.loop_triangles]);lv=np.array([l.vertex_index for l in me.loops]);uv=np.array([u.uv[:] for u in me.uv_layers.active.data]);cn=np.array([c.vector[:] for c in me.corner_normals]);co=np.array([v.co[:] for v in me.vertices])
    key=np.concatenate([lv[:,None],np.round(uv*20000),np.round(cn*8)],1).astype(np.int64);_,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True);inv=inv.ravel();vi=lv[first];tri=inv[lt];ids=np.argsort(-w,1)[:,:4];ws=np.take_along_axis(w,ids,1);ws=ws/ws.sum(1,keepdims=True)
    h=np.zeros(len(tri),np.int64) if hide is None else np.asarray(hide,np.int64)[pi]
    with open(f'{out}/{name}.bin','wb') as f:
        f.write(struct.pack('<ii',len(vi),len(tri)));f.write(co[vi].astype('<f4').tobytes());f.write(cn[first].astype('<f4').tobytes());f.write(uv[first].astype('<f4').tobytes());f.write(ids[vi].astype('<i4').tobytes());f.write(ws[vi].astype('<f4').tobytes());f.write(tri.astype('<i4').tobytes());f.write(h.astype('<i8').tobytes())
    open(f'{out}/{name}.txt','w').write('\n'.join(names))
    if size:
        im=only or image_of(me.materials[0]).copy()
        if im.size[0]!=size:im.scale(size,size)
        save(im,f'{out}/{name}.jpg')
    return len(vi)
def save(im,path):
    s=bpy.context.scene;s.view_settings.view_transform='Standard';s.render.image_settings.file_format='JPEG' if path.endswith('jpg') else 'PNG';s.render.image_settings.quality=93
    im.filepath_raw=path;im.file_format='JPEG' if path.endswith('jpg') else 'PNG';im.save()
