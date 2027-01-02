# kaki.py D who out shoe... : one foot and its shoe from six sides, close
import sys
src=open(sys.argv[sys.argv.index('--')+1]+'/putar.py').read();cut=src.index("l=bpy.data.objects.new('l'");tail=src[cut:];exec(src[:cut]);exec(tail[:tail.index(';i=0')]);i=0;S.render.resolution_x=S.render.resolution_y=300
LOW={'sneaker':1,'lari':1};cd.ortho_scale=.24
for n in a[3:]:
    qs=[mesh('Badan','Badan.jpg',1<<(len(order)+LOW.get(n,0))),mesh(n,n+'.jpg',0)];v=np.array([x.co[:] for x in qs[1].data.vertices]);v=v[v[:,0]>0];m=(v.min(0)+v.max(0))/2
    for g,up in((0,.25),(60,.3),(120,.3),(180,.3),(210,.35),(300,.3)):
        q=np.radians(g);d=Vector((np.sin(q),-np.cos(q),up)).normalized();c.location=Vector((m[0],m[1],.075))+d*.16*1 if 0 else Vector((m[0],m[1],.075))+d*3;cd.clip_start=2.9 if 90<g<270 or 1 else .1;cd.clip_start=3-.11;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();l.rotation_euler=(Vector((-d.x*.8+d.y*.5,-d.y*.8-d.x*.5,-.7))).to_track_quat('-Z','Y').to_euler();S.render.filepath=f'{D}/{out}_{i:02d}.png';bpy.ops.render.render(write_still=True);i+=1
    [bpy.data.objects.remove(q) for q in qs]
