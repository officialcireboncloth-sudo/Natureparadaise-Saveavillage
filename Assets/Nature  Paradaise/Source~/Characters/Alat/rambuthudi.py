# rambuthudi.py D who hood hair... : the same hair once more, its back tucked into the hood (<hair>_<hood>.bin); what hangs in front stays
import sys,struct,numpy as np
a=sys.argv[sys.argv.index('--')+1:];D,who,hood=a[:3];I=f'{D}/keluar/{who.capitalize()}';rd=lambda n:open(f'{I}/{n}.bin','rb').read()
def pts(b):k=struct.unpack('<i',b[:4])[0];return np.frombuffer(b,'<f4',k*3,8).reshape(-1,3).astype(float)
C=np.array([0,.03]);NT=36;sm=lambda x:(lambda q:q*q*(3-2*q))(np.clip(x,0,1))
pol=lambda p:(np.arctan2(p[:,0],p[:,1]-C[1]),np.hypot(p[:,0],p[:,1]-C[1]));bin_=lambda t:((t/(2*np.pi)+.5)*NT).astype(int)%NT
def at(G,t):f=(t/(2*np.pi)+.5)*NT-.5;i=np.floor(f).astype(int);s=f-i;return G[i%NT]*(1-s)+G[(i+1)%NT]*s
def ring(G,n):
    for _ in range(n):G=(np.roll(G,1,0)+2*G+np.roll(G,-1,0))/4
    return G
P=pts(rd(hood));t,r=pol(P);ok=(r<.16)&(P[:,2]>.76)&(abs(P[:,0])<.12);P,t,r=P[ok],t[ok],r[ok];b=bin_(t);ZR=np.array([P[b==k,2].max() if (b==k).any() else .79 for k in range(NT)]);RR=np.array([np.median(r[(b==k)&(P[:,2]>ZR[k]-.006)]) if (b==k).any() else .07 for k in range(NT)]);ZR,RR=ring(ZR,3),ring(RR,3);print('RH tepi tudung z',ZR[::4].round(3),'r',RR[::4].round(3))
for n in a[3:]:
    raw=rd(n);v=pts(raw);t,r=pol(v);z=v[:,2];zr,rr=at(ZR,t),at(RR,t);turn=np.abs(np.degrees(t));back=1-sm((turn-82)/30)  # 1 behind the ears, 0 in front
    edge=np.zeros((NT,60));bz=np.clip(((z-.70)/.006).astype(int),0,59);bb=bin_(t)
    for k in np.unique(bb*60+bz):i,j=divmod(k,60);q=r[(bb==i)&(bz==j)];edge[i,j]=np.percentile(q,97)
    for _ in range(3):edge=np.maximum(edge,np.max([np.roll(edge,1,0),np.roll(edge,-1,0)],0)*.98)
    f_=np.clip((z-.70)/.006-.5,0,58.999);j=f_.astype(int);s=f_-j;e=np.maximum(at_:=edge[bb,j]*(1-s)+edge[bb,j+1]*s,1e-3)
    cap=(rr-.010)*(1-sm((zr-.004-z)/.035))+.034*sm((zr-.004-z)/.035);k=np.minimum(1,cap/e);k=1-(1-k)*sm((zr+.085-z)/.080)*back;v[:,:2]=C+(v[:,:2]-C)*k[:,None];v[:,2]+=0
    o=bytearray(raw);o[8:8+len(v)*12]=v.astype('<f4').tobytes();open(f'{I}/{n}_{hood}.bin','wb').write(o);print('RH',n,hood,'terkecil',k.min().round(2))
