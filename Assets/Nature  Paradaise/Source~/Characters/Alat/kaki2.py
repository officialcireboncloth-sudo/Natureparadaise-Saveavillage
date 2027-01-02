import bpy,sys,numpy as np
from mathutils import Matrix
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');o=bpy.data.objects['PlayerModel'];rig=bpy.data.objects['Armature']
v=np.array([(o.matrix_world@x.co)[:] for x in o.data.vertices])
def arah(v,n):
    f=v[(v[:,2]<v[:,2].min()+.05)&(v[:,0]>0)];c=f[:,:2]-f[:,:2].mean(0);e=np.linalg.svd(c,full_matrices=False)[2][0];e=e*(-1 if e[1]>0 else 1);print('KK',n,'arah keluar',round(float(np.degrees(np.arctan2(e[0],-e[1]))),1),'panjang',np.ptp(c@e).round(3),'lebar',np.ptp(c@np.array([-e[1],e[0]])).round(3),f.min(0).round(3),f.max(0).round(3))
arah(v,'lama')
for w in('cowok','cewek'):
    Z=np.load(f'{D}/tl_{w}.npz');arah(Z['t'],w+' T');r=sum(Z['w'][:,[j]]*(Z['t']@Z['L'][j].T+Z['O'][j]) for j in range(51));arah(r,w+' di tulang')
import struct
b=open(D+'/keluar/Cowok/bot.bin','rb').read();n=struct.unpack('<i',b[:4])[0];arah(np.frombuffer(b,'<f4',n*3,8).reshape(-1,3),'bot')
