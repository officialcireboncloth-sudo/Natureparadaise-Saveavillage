# low leather boots for both feet
import bpy,numpy as np
from mathutils import kdtree
# name: height to the top edge, how far the shaft opens, low (leaves the ankle bare)
ALL={'bot':(.1098,.10,0),'sneaker':(.070,.0,1),'hightop':(.108,.06,0),'loafer':(.108,.04,0),'maryjane':(.108,.04,0),'hujan':(.126,.16,0),'lari':(.074,.0,1)}
def make(D,who,OUT,bt,W,names,move,tulis,kind='bot'):
    tall,open_,low=ALL[kind]
    bpy.ops.wm.open_mainfile(filepath=f'{D}/{kind}.blend');o=next(x for x in bpy.data.objects if x.name.startswith('tripo'));o.parent=None;bpy.context.view_layer.update();me=o.data;me.transform(o.matrix_world.copy());o.matrix_world.identity()
    for x in list(bpy.data.objects):
        if x is not o:bpy.data.objects.remove(x)
    bpy.context.collection.objects.link(o) if o.name not in bpy.context.collection.objects else None
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;md=o.modifiers.new('d','DECIMATE');md.ratio=5200/len(me.polygons);bpy.ops.object.modifier_apply(modifier='d')
    v=np.array([x.co[:] for x in me.vertices]);v=np.stack([v[:,1],-v[:,0],v[:,2]],1) if np.ptp(v[:,0])>np.ptp(v[:,1]) else v
    if v[v[:,2]>np.percentile(v[:,2],85),1].mean()<(v[:,1].min()+v[:,1].max())/2:v=v*np.array([-1,-1,1])  # the toes look forward
    v[:,:2]-=(v[:,:2].min(0)+v[:,:2].max(0))/2;v[:,2]=(v[:,2]-v[:,2].min())/np.ptp(v[:,2]);ft=bt[(bt[:,2]<.045)&(bt[:,0]>0)];lo,h=ft.min(0),ft.max(0)
    v[:,0]*=(h[0]-lo[0]+.012)/np.ptp(v[:,0]);v[:,1]*=(h[1]-lo[1]+.016)/np.ptp(v[:,1]);v[:,2]*=tall;g_=np.radians(8.5 if who=='cowok' else 3.4);v[:,:2]=v[:,:2]@np.array([[np.cos(g_),-np.sin(g_)],[np.sin(g_),np.cos(g_)]]).T;v[:,:2]+=(lo[:2]+h[:2])/2;up=np.clip((v[:,2]-.045)/.035,0,1)[:,None];an=bt[(abs(bt[:,2]-.095)<.006)&(bt[:,0]>0)&(bt[:,0]<.2)];am=(an.min(0)+an.max(0))[:2]/2;sh=v[v[:,2]>min(.085,tall*.9)];sm=(sh.min(0)+sh.max(0))[:2]/2;v[:,:2]=v[:,:2]+up*((am-sm)*.9+(v[:,:2]-sm)*open_) if not low else v[:,:2];print('BG bot asli',v.min(0).round(3),v.max(0).round(3))
    if low:  # the collar comes to lie round the ankle, heel and all
        an=bt[(bt[:,2]>.044)&(bt[:,2]<tall+.004)&(bt[:,0]>0)&(bt[:,0]<.2)];hi=an[an[:,2]>tall-.014];x0,x1,y1=hi[:,0].min(),hi[:,0].max(),an[:,1].max();ym=v[:,1].min()+np.ptp(v[:,1])*.56;s=lambda q:(lambda k:k*k*(3-2*k))(np.clip(q,0,1));heel=s((v[:,1]-ym)/.030);C=v[(v[:,2]>tall*.66)&(v[:,1]>ym+.02)];c0,c1,cy=C[:,0].min(),C[:,0].max(),C[:,1].max();wall=.0055;want=max(1,(x1-x0+2*wall)/(c1-c0));dx=(x0+x1)/2-(c0+c1)/2;dy=max(0,y1+wall-cy);h=s((v[:,2]-.004)/.030);cm=(c0+c1)/2;v[:,0]+=heel*(.45+.55*h)*dx+heel*h*(v[:,0]-cm)*(want-1);v[:,1]+=heel*(.5+.5*h)*dy;print('BG kerah',kind,'geser',round(dx,4),'lebar',round(want,2),'mundur',round(dy,4))
    n=len(v);f=[tuple(p.vertices) for p in me.polygons];uv=np.array([u.uv[:] for u in me.uv_layers.active.data]);im=tulis.image_of(me.materials[0]);m=bpy.data.meshes.new('b');m.from_pydata(np.concatenate([v,v*np.array([-1,1,1])]).tolist(),[],f+[tuple(n+i for i in q[::-1]) for q in f]);u=m.uv_layers.new(name='UVMap');b=uv.reshape(-1,3,2);u.data.foreach_set('uv',np.concatenate([b,b[:,::-1]]).astype(np.float32).ravel());q=bpy.data.objects.new('Bot',m);bpy.context.collection.objects.link(q)
    vv=np.array([x.co[:] for x in m.vertices]);good=np.array([any(a in k for a in('Leg','Foot','Toe')) for k in names]);w=np.zeros((len(vv),len(names)))
    for s in(0,1):
        src=np.where(((bt[:,0]>=0)==bool(s))&(bt[:,2]<.3))[0];kd=kdtree.KDTree(len(src));[kd.insert(bt[i],int(i)) for i in src];kd.balance()
        for i in np.where((vv[:,0]>=0)==bool(s))[0]:
            for c,j,d in kd.find_n(vv[i],8):w[i]+=W[j]/(d+.004)**2
    w*=good;w/=w.sum(1,keepdims=True);r=move(vv,w);
    # under long trousers the shaft stays away, from a little above the hem
    import json
    order=json.load(open(f'{D}/keluar/{who}_urut.json'));C=np.array([r[list(p.vertices)].mean(0) for p in m.polygons]);hide=np.zeros(len(C),np.int64)
    for t,g in enumerate(order):
        b=open(f'{OUT}/{g}.bin','rb').read();k=int.from_bytes(b[:4],'little');P=np.frombuffer(b,'<f4',k*3,8).reshape(-1,3)
        if P[:,2].min()>.10:continue
        for s in(1,-1):
            pp=P[(P[:,0]*s>0)&(P[:,2]<.25)];c0=np.array([.089*s,.025]);A=lambda p:((np.arctan2(p[:,0]-c0[0],p[:,1]-c0[1])/(2*np.pi)+.5)*24).astype(int)%24;hem=np.full(24,9.);np.minimum.at(hem,A(pp),pp[:,2]);hem=np.where(hem>8,np.median(hem[hem<8]),hem);hem=np.max([np.roll(hem,i) for i in(-1,0,1)],0);I=C[:,0]*s>0;hide[I]|=((C[I,2]>hem[A(C[I])]+.006).astype(np.int64)<<t)
    m.vertices.foreach_set('co',r.astype(np.float32).ravel());m.update();[setattr(p,'use_smooth',True) for p in m.polygons];print('BG bot',r.min(0).round(3),r.max(0).round(3),tulis.part(q,kind,w,names,OUT,hide,1024,im),len(m.polygons))
