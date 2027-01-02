import bpy,sys,numpy as np
D=sys.argv[-1];sys.path.insert(0,D);import tulis,cat_kain
for n in('grokrenda','grokpita'):
    bpy.ops.wm.open_mainfile(filepath=f'{D}/bj_cewek_{n}.blend');o=bpy.data.objects['Baju'];me=o.data;im=tulis.image_of(me.materials[0]);PX=np.array(im.pixels[:],np.float32).reshape(im.size[1],im.size[0],4)[...,:3];A=cat_kain.folds(o);v=np.array([x.co[:] for x in me.vertices]);uv=np.array([u.uv[:] for u in me.uv_layers.active.data]);lv=np.array([l.vertex_index for l in me.loops]);nn=np.array([x.normal[:] for x in me.vertices]);L=PX@np.array([.3,.59,.11]);g=lambda M:M[np.clip((uv[:,1]*M.shape[0]).astype(int),0,M.shape[0]-1),np.clip((uv[:,0]*M.shape[1]).astype(int),0,M.shape[1]-1)];l_=g(L);a_=g(A);p=v[lv];N=nn[lv];out=(N[:,0]*p[:,0]+N[:,1]*(p[:,1]-.02))>0
    print('S',n,len(v),'L',np.percentile(l_,[5,25,50,75,95]).round(2),'AO',np.percentile(a_[out],[5,25,50,75,95]).round(2))
    z0=p[:,2].min()
    if n=='grokpita':
        I=(p[:,1]<-.02)&(abs(p[:,0])<.05)&(p[:,2]<z0+.03)&out
        for q in np.where(I&((l_<np.median(l_)*.85)|(a_<.5)))[0][:25]:print('  titik',p[q].round(3),'L',l_[q].round(2),'AO',a_[q].round(2),'n',N[q].round(2))
    else:
        for z in np.arange(z0,p[:,2].max(),.012):
            I=(abs(p[:,2]-z)<.006)&(p[:,1]<-.03)&out
            if I.any():print('  z',z.round(3),'L',np.percentile(l_[I],[20,50,80]).round(2),'AO',np.percentile(a_[I],[20,50,80]).round(2))
