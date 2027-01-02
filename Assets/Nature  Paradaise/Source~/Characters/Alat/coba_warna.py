# the five eyes and five brows as pictures with see-through ground
import bpy,numpy as np,tulis
def faces(D,who,out):
    iris=dict(cowok=(.36,.20,.10),cewek=(.45,.24,.12))[who]
    for i in range(1,6):
        for k in('mata','alis'):
            f=f'{D}/mata/{who}_{k}{i}.png';im=bpy.data.images.load(f,check_existing=False);n=im.size[0];p=np.array(im.pixels[:],np.float32).reshape(n,n,4)
            if k=='mata':
                q=bpy.data.images.load(f.replace('.png','_iris.png'));q=np.array(q.pixels[:],np.float32).reshape(n,n,4)[...,:1];L=p[...,:3].max(-1,keepdims=True);white=np.clip((L-.90)/.08,0,1);p[...,:3]=p[...,:3]*(1-q)+q*(white*p[...,:3]+(1-white)*np.clip(np.array(iris)*L*2.0+.25*np.clip(L-.55,0,1),0,1))
            g=bpy.data.images.new('x',n,n,alpha=True);g.pixels.foreach_set(p.astype(np.float32).ravel());g.update();g.scale(1024,1024);tulis.save(g,f'{out}/{k.capitalize()}{i}.png')
