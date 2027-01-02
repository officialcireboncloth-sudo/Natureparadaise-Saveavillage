# dada.py : rounder, lower bust for the girl, the same rule for skin and every top (player's rest pose, z up, looking along -y)
import numpy as np
C=.005;X0,Z0,NX,NZ=-.15,.58,61,49
def blur(G,s):
    k=np.exp(-.5*(np.arange(-12,13)*C/s)**2);k/=k.sum()
    for ax in(0,1):G=np.apply_along_axis(lambda q:np.convolve(np.pad(q,12,'edge'),k,'valid'),ax,G)
    return G
def smooth(a,b,x):t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def bust(v,soft=.021,down=.020,flat=.10):
    v=v.copy();f=(v[:,1]<.02)&(abs(v[:,0])<.15)&(v[:,2]>Z0)&(v[:,2]<Z0+NZ*C);ix=np.clip(((v[:,0]-X0)/C).round().astype(int),0,NX-1);iz=np.clip(((v[:,2]-Z0)/C).round().astype(int),0,NZ-1);G=np.full((NX,NZ),9.);np.minimum.at(G,(ix[f],iz[f]),v[f,1]);G[G>8]=np.nan
    for _ in range(80):
        if np.isfinite(G).all():break
        P=np.pad(G,1,constant_values=np.nan);s=np.stack([P[1+i:1+i+NX,1+j:1+j+NZ] for i in(-1,0,1) for j in(-1,0,1)]);ok=np.isfinite(s);m=np.where(ok.any(0),np.where(ok,s,0).sum(0)/np.maximum(ok.sum(0),1),np.nan);G=np.where(np.isfinite(G),G,m)
    G=np.nan_to_num(G);S=blur(G,soft);zs=Z0+np.arange(NZ)*C;mid=abs(np.arange(NX)*C+X0)<.07;ch=S[mid].mean(0);a,b=np.interp([.655,.785],zs,ch);line=np.interp(zs,[.655,.785],[a,b]);D=S-G+flat*np.maximum(line[None]-S,0);D=blur(np.maximum(D,-.001),.009)
    fx=np.clip((v[:,0]-X0)/C,0,NX-1.001);fz=np.clip((v[:,2]-Z0)/C,0,NZ-1.001);i,j=fx.astype(int),fz.astype(int);s,t=fx-i,fz-j;d=(D[i,j]*(1-s)+D[i+1,j]*s)*(1-t)+(D[i,j+1]*(1-s)+D[i+1,j+1]*s)*t
    m=smooth(.645,.675,v[:,2])*(1-smooth(.755,.785,v[:,2]))*(1-smooth(.085,.125,abs(v[:,0])))*(1-smooth(-.02,.02,v[:,1]));v[:,1]+=d*m
    low=smooth(.650,.712,v[:,2])*(1-smooth(.722,.800,v[:,2]))*(1-smooth(.09,.13,abs(v[:,0])))*(1-smooth(-.035,.01,v[:,1]));v[:,2]-=down*low;return v
