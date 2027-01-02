// Makes the island's own trees: crowns of soft puffs covered with broad leaves, curved trunks with roots and boughs.
// node pohon.js  -> ../*.bytes (read by PulauPrototipe.Pohon.cs) and pratinjau.png
const fs=require('fs'),zlib=require('zlib'),path=require('path');
const V=(x,y,z)=>[x,y,z],add=(a,b)=>[a[0]+b[0],a[1]+b[1],a[2]+b[2]],sub=(a,b)=>[a[0]-b[0],a[1]-b[1],a[2]-b[2]],mul=(a,k)=>[a[0]*k,a[1]*k,a[2]*k],dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2],cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],len=a=>Math.hypot(...a),nor=a=>{const l=len(a)||1;return mul(a,1/l)},mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),clamp=(x,a=0,b=1)=>Math.min(b,Math.max(a,x));
const hex=s=>[0,2,4].map(i=>parseInt(s.substr(i,2),16)/255);
function rnd(seed){let s=seed*7919+13;return()=>{s=(s*48271)%2147483647;return s/2147483647}}
class M{constructor(){this.p=[];this.n=[];this.c=[];this.t=[]}
 dot(p,n,c,w=0){this.p.push(p);this.n.push(nor(n));this.c.push([...c,w]);return this.p.length-1}
 tri(a,b,c){this.t.push(a,b,c)}
 // tube along points with radii; w = sway by height
 tube(pts,rad,sides,c0,c1,R,sway){let last=null;let side=null;pts.forEach((p,i)=>{const d=nor(sub(pts[Math.min(i+1,pts.length-1)],pts[Math.max(i-1,0)]));side=side?nor(sub(side,mul(d,dot(side,d)))):nor(cross(d,V(.3,.1,1)));const up=cross(d,side),row=[];for(let k=0;k<=sides;k++){const a=k/sides*Math.PI*2,lump=1+.1*Math.sin(a*3+i*.7),n=add(mul(side,Math.cos(a)),mul(up,Math.sin(a)));const stripe=.5+.5*Math.sin(a*5+i*1.3);row.push(this.dot(add(p,mul(n,rad[i]*lump)),n,mix(c0,c1,clamp(.25+.55*stripe*(.6+.4*R())+.25*i/pts.length)),sway(p)))}if(last)for(let k=0;k<sides;k++){this.tri(last[k],row[k],row[k+1]);this.tri(last[k],row[k+1],last[k+1])}last=row})}
}
function sphere(d){// directions evenly spread
 const o=[];for(let i=0;i<d;i++){const y=1-2*(i+.5)/d,r=Math.sqrt(1-y*y),a=i*2.399963;o.push(V(Math.cos(a)*r,y,Math.sin(a)*r))}return o}
function ball(m,c,r,col,nmix,centre,sw,rows=5,cols=8){const id=[];for(let j=0;j<=rows;j++){const row=[];for(let k=0;k<=cols;k++){const t=j/rows*Math.PI,a=k/cols*Math.PI*2,d=V(Math.sin(t)*Math.cos(a),Math.cos(t),Math.sin(t)*Math.sin(a)),p=add(c,V(d[0]*r[0],d[1]*r[1],d[2]*r[2]));row.push(m.dot(p,mix(d,nor(sub(p,centre)),nmix),col(p,d),sw(p)))}id.push(row)}for(let j=0;j<rows;j++)for(let k=0;k<cols;k++){m.tri(id[j][k],id[j][k+1],id[j+1][k+1]);m.tri(id[j][k],id[j+1][k+1],id[j+1][k])}}
function leaf(m,p,n,down,size,wide,c,cTip,nn,w){ // broad leaf, slightly folded, lying on the puff with its tip lifted
 const side=nor(cross(n,down)),a=add(p,mul(down,-size*.45)),b=add(add(p,mul(down,size*.62)),mul(n,size*.34)),mid=add(p,mul(n,size*.13)),l=add(add(p,mul(side,-size*wide)),mul(down,.02*size)),r=add(add(p,mul(side,size*wide)),mul(down,.02*size));
 const l2=add(mix(l,b,.5),mul(side,-size*wide*.28)),r2=add(mix(r,b,.5),mul(side,size*wide*.28));
 const i=m.dot(a,nn,mul(c,.86),w),j=m.dot(l,add(nn,mul(side,-.18)),c,w),k=m.dot(r,add(nn,mul(side,.18)),c,w),q=m.dot(l2,add(nn,mul(side,-.15)),mix(c,cTip,.6),w),s=m.dot(r2,add(nn,mul(side,.15)),mix(c,cTip,.6),w),t=m.dot(b,nn,cTip,w);
 m.tri(i,j,k);m.tri(j,q,k);m.tri(q,s,k);m.tri(q,t,s)}
function crown(m,puffs,pal,R,dens,size,far){ // pal: deep, mid, light, tip
 const min=Math.min(...puffs.map(q=>q.c[1]-q.r[1])),max=Math.max(...puffs.map(q=>q.c[1]+q.r[1]));let cen=V(0,0,0),all=0;for(const q of puffs){cen=add(cen,mul(q.c,q.r[0]));all+=q.r[0]}cen=mul(cen,1/all);const core=sub(cen,V(0,(max-min)*.18,0));const sw=p=>clamp((p[1]-min*.5)/(max-min*.5))*.9+.1;
 const tone=(p,d,v)=>{const h=(p[1]-min)/(max-min),own=d[1]*.5+.5,t=clamp(.1+.42*h+.46*own+v);return t<.5?mix(pal[0],pal[1],t*2):mix(pal[1],pal[2],(t-.5)*2)};
 const inside=(p,me)=>puffs.some(q=>{if(q===me)return false;const d=sub(p,q.c);return Math.hypot(d[0]/q.r[0],d[1]/q.r[1],d[2]/q.r[2])<.8});
 for(const q of puffs){const shade=.05*(R()-.5);ball(m,q.c,mul(q.r,.86),(p,d)=>mul(tone(p,d,-.3+shade),.86),.3,core,sw,far?5:6,far?7:10);
  const many=Math.round(dens*q.r[0]*(q.r[0]+q.r[1])/2);for(const d0 of sphere(many)){const d=nor(add(d0,V((R()-.5)*.3,(R()-.5)*.3,(R()-.5)*.3)));if(d[1]<-.82)continue;const p=add(q.c,V(d[0]*q.r[0]*.97,d[1]*q.r[1]*.97,d[2]*q.r[2]*.97)),lift=.04*R();if(inside(p,q))continue;
   const n=nor(V(d[0]/q.r[0],d[1]/q.r[1],d[2]/q.r[2]));let down=sub(V((R()-.5)*1.1,-1,(R()-.5)*1.1),mul(n,-n[1]));if(len(down)<.2)down=cross(n,V(1,0,R()));down=nor(sub(down,mul(n,dot(down,n))));
   const v=(R()-.5)*.26+shade,c=tone(p,d,v),nn=mix(d,nor(sub(p,core)),.38);leaf(m,add(p,mul(n,lift-.06)),n,down,size*(.78+.5*R()),.5,c,mix(c,pal[3],.3+.35*clamp(d[1])),nn,sw(p))}}}
const bark=[hex('5A3B2A'),hex('9A6B48')],curve=(a,b,bend,n)=>Array.from({length:n+1},(_,i)=>{const t=i/n;return add(mix(a,b,t),mul(bend,Math.sin(t*Math.PI)))});
function stem(m,R,top,r0,r1,bend,col=bark){const pts=curve(V(0,-.25,0),top,bend,7),rad=pts.map((_,i)=>{const t=i/7;return (r0+(r1-r0)*t)*(1+1.1*Math.exp(-t*9))});m.tube(pts,rad,9,...col,R,p=>clamp(p[1]/7)*.25);
 for(let k=0;k<5;k++){const a=k*1.257+R()*.5,d=V(Math.cos(a),0,Math.sin(a));m.tube([add(mul(d,r0*.5),V(0,.42*r0*2.2,0)),add(mul(d,r0*1.55),V(0,.02,0)),add(mul(d,r0*2.3),V(0,-.16,0))],[r0*.42,r0*.26,r0*.06],6,...col,R,()=>0)}return pts}
function bough(m,R,a,b,r,lift=.25){m.tube(curve(a,b,V(0,-lift,0),4),[r,r*.85,r*.68,r*.5,r*.3],7,...bark,R,p=>clamp(p[1]/7)*.3)}
const P=(x,y,z,r,f=.8)=>({c:V(x,y,z),r:V(r,r*f,r)});
const green={segar:[hex('2F6B35'),hex('5CA23A'),hex('9CCB45'),hex('D2E56A')],tua:[hex('24583A'),hex('438A3F'),hex('7DB548'),hex('B4D65C')],hangat:[hex('3F7030'),hex('78A93A'),hex('B9CF4B'),hex('E6E67A')],cemara:[hex('1F4E3A'),hex('35753F'),hex('5E9C47'),hex('9CC862')]};
const kinds={
 // Broad and low like a rain tree: one sits well in its shade.
 Rindang(far){const R=rnd(3),m=new M(),t=stem(m,R,V(.15,2.5,0),.34,.24,V(.18,0,.1));const puffs=[P(-1.55,3.55,.15,1.25,.66),P(1.6,3.7,-.05,1.3,.66),P(.1,4.35,-.35,1.55,.7),P(-.15,3.6,1.15,1.2,.66),P(.2,3.55,-1.35,1.25,.66),P(-.95,4.25,.55,1.05,.7),P(1.05,4.35,.55,1.05,.7),P(-2.35,3.35,-.3,.72,.7),P(2.35,3.45,.35,.76,.7),P(.95,3.35,1.5,.72,.72),P(-1.05,3.25,1.25,.66,.72),P(-.5,4.95,-.15,.85,.66)];for(const i of[0,1,3,4])bough(m,R,t[7],add(puffs[i].c,V(0,-.25,0)),.17);bough(m,R,t[7],puffs[2].c,.2,0);crown(m,puffs,green.segar,R,far?34:96,far?.66:.46,far);return m},
 // Tall and round, three storeys.
 Tinggi(far){const R=rnd(11),m=new M(),t=stem(m,R,V(-.1,3.1,0),.27,.17,V(-.16,0,.08));const puffs=[P(0,3.35,.35,1.25,.78),P(-.85,3.75,-.25,1.05,.8),P(.9,3.85,-.15,1.1,.8),P(.05,4.75,0,1.25,.82),P(-.35,5.75,.05,.95,.88),P(.35,5.45,-.25,.9,.85),P(-.75,3.1,.75,.68,.8),P(.95,3.15,.65,.7,.8),P(-.8,4.75,.3,.66,.85),P(.85,4.85,.3,.64,.85)];bough(m,R,t[6],puffs[1].c,.12);bough(m,R,t[6],puffs[2].c,.12);bough(m,R,t[7],puffs[3].c,.15,0);crown(m,puffs,green.tua,R,far?34:100,far?.62:.43,far);return m},
 // Two slender stems, airy, warm green.
 Ramping(far){const R=rnd(29),m=new M(),col=[hex('7B6450'),hex('C9B192')],a=stem(m,R,V(-.55,3.4,.1),.16,.1,V(-.22,0,0),col);m.tube(curve(V(.1,-.1,0),V(.75,2.9,-.1),V(.2,0,0),6),[.17,.14,.13,.12,.11,.1,.08],8,...col,R,p=>clamp(p[1]/7)*.3);const puffs=[P(-.6,3.7,.1,.98,.84),P(-.95,4.6,0,.72,.9),P(-.2,4.75,.15,.78,.9),P(.8,3.2,-.1,.86,.84),P(1,4,-.15,.62,.9),P(-1.25,3.85,.3,.5,.85),P(.1,3.95,.45,.5,.85),P(1.35,3.3,.2,.48,.85),P(-.5,5.25,0,.5,.9)];crown(m,puffs,green.hangat,R,far?40:118,far?.5:.35,far);return m},
 // A young one.
 Muda(far){const R=rnd(41),m=new M(),t=stem(m,R,V(.06,1.5,0),.15,.1,V(.1,0,.04));const puffs=[P(-.42,1.85,.18,.72,.84),P(.45,1.95,0,.74,.84),P(.02,2.55,-.02,.76,.88),P(.02,1.8,-.42,.66,.84),P(.15,1.72,.5,.46,.84),P(-.35,2.45,.2,.46,.86)];bough(m,R,t[7],puffs[2].c,.08,0);crown(m,puffs,green.segar,R,far?48:136,far?.44:.32,far);return m},
 // A conifer of drooping skirts.
 Cemara(far){const R=rnd(53),m=new M();stem(m,R,V(0,5.6,0),.24,.05,V(.05,0,0),[hex('4A3226'),hex('80583C')]);const pal=green.cemara,tiers=7,min=1,max=6.4,sw=p=>clamp(p[1]/7)*.7;
  for(let k=0;k<tiers;k++){const t=k/(tiers-1),y=1.55+t*4.05,r=1.72*(1-t*.8),h=1.25-.35*t,n=far?8:12,top=V(0,y+h*.72,0),off=R()*6;
   const ring=[];for(let i=0;i<=n;i++){const a=i%n/n*Math.PI*2+off,z=(i%2?1:.86);ring.push([V(Math.cos(a)*r*.9*z,y-.1,Math.sin(a)*r*.9*z),a])}
   const c0=m.dot(top,V(0,1,0),mix(pal[1],pal[2],t*.6),sw(top));const ids=ring.map(([p,a])=>m.dot(p,V(Math.cos(a),.35,Math.sin(a)),mix(pal[0],pal[1],.15+.5*t),sw(p)));const u=m.dot(V(0,y+.15,0),V(0,-1,0),mul(pal[0],.8),0);for(let i=0;i<n;i++){m.tri(c0,ids[i+1],ids[i]);m.tri(u,ids[i],ids[i+1])}
   const rows=far?2:4;for(let q=0;q<rows;q++){const f=(q+.75)/rows,cnt=Math.round((far?9:17)*f*(1.25-t*.7))+5;for(let i=0;i<cnt;i++){const a=(i+R()*.6)/cnt*Math.PI*2+q,d=V(Math.cos(a),0,Math.sin(a)),p=add(mul(d,r*f*.9),V(0,y-.1+h*.82*(1-f)+.03,0)),n2=nor(add(d,V(0,r/h*.95,0))),dn=nor(sub(mul(d,1),V(0,h*.82/r+.1,0)));const tt=clamp(.18+.45*t+.3*f*(1-t*.3)+(R()-.5)*.24);const c=tt<.5?mix(pal[0],pal[1],tt*2):mix(pal[1],pal[2],(tt-.5)*2);leaf(m,p,n2,dn,(far?.62:.44)*(1.1-.45*t)*(.85+.3*R()),.36,c,mix(c,pal[3],.45),add(d,V(0,.75,0)),sw(p))}}}return m}
};
// ---- picture ----
function png(w,h,rgb){const raw=Buffer.alloc((w*3+1)*h);for(let y=0;y<h;y++){rgb.copy(raw,y*(w*3+1)+1,y*w*3,(y+1)*w*3)}const crcT=Array.from({length:256},(_,n)=>{for(let k=0;k<8;k++)n=n&1?0xedb88320^(n>>>1):n>>>1;return n>>>0});const chunk=(t,d)=>{const b=Buffer.concat([Buffer.from(t),d]);let c=0xffffffff;for(const x of b)c=crcT[(c^x)&255]^(c>>>8);const o=Buffer.alloc(8+d.length+4);o.writeUInt32BE(d.length,0);b.copy(o,4);o.writeUInt32BE((c^0xffffffff)>>>0,8+d.length);return o};const ih=Buffer.alloc(13);ih.writeUInt32BE(w,0);ih.writeUInt32BE(h,4);ih[8]=8;ih[9]=2;return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',ih),chunk('IDAT',zlib.deflateSync(raw)),chunk('IEND',Buffer.alloc(0))])}
function picture(list,file){const W=1700,H=640,S=2,w=W*S,h=H*S,col=new Float32Array(w*h*3),z=new Float32Array(w*h).fill(-1e9);for(let i=0;i<w*h;i++){col[i*3]=.48;col[i*3+1]=.7;col[i*3+2]=.27}
 const pit=32*Math.PI/180,right=V(1,0,0),fwd=V(0,-Math.sin(pit),Math.cos(pit)),up=V(0,Math.cos(pit),Math.sin(pit)),sun=nor(V(-.5,.85,-.35)),px=82*S;
 list.forEach(([m,ox])=>{const sh=m.p.map(p=>V(ox+dot(p,right),dot(p,up),dot(p,fwd)));const lit=m.n.map((n,i)=>{const l=clamp(dot(n,sun)*.62+.42),k=l*l*(3-2*l),c=m.c[i];return V(...[0,1,2].map(j=>c[j]*([.56,.66,.74][j]*(1-k)+[1.14,1.08,.94][j]*k)))});
  // ground shadow
  for(let a=0;a<m.p.length;a++){}
  for(let t=0;t<m.t.length;t+=3){const I=[m.t[t],m.t[t+1],m.t[t+2]],q=I.map(i=>V(sh[i][0]*px+60*S,h-90*S-sh[i][1]*px,-sh[i][2]));const x0=Math.max(0,Math.floor(Math.min(q[0][0],q[1][0],q[2][0]))),x1=Math.min(w-1,Math.ceil(Math.max(q[0][0],q[1][0],q[2][0]))),y0=Math.max(0,Math.floor(Math.min(q[0][1],q[1][1],q[2][1]))),y1=Math.min(h-1,Math.ceil(Math.max(q[0][1],q[1][1],q[2][1])));const A=(q[1][0]-q[0][0])*(q[2][1]-q[0][1])-(q[2][0]-q[0][0])*(q[1][1]-q[0][1]);if(Math.abs(A)<1e-6)continue;
   for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){const X=x+.5,Y=y+.5,b=((X-q[0][0])*(q[2][1]-q[0][1])-(q[2][0]-q[0][0])*(Y-q[0][1]))/A,c=((q[1][0]-q[0][0])*(Y-q[0][1])-(X-q[0][0])*(q[1][1]-q[0][1]))/A,a=1-b-c;if(a<0||b<0||c<0)continue;const d=a*q[0][2]+b*q[1][2]+c*q[2][2],o=y*w+x;if(d<=z[o])continue;z[o]=d;for(let j=0;j<3;j++)col[o*3+j]=a*lit[I[0]][j]+b*lit[I[1]][j]+c*lit[I[2]][j]}}});
 const out=Buffer.alloc(W*H*3);for(let y=0;y<H;y++)for(let x=0;x<W;x++)for(let j=0;j<3;j++){let s=0;for(let b=0;b<S;b++)for(let a=0;a<S;a++)s+=clamp(col[((y*S+b)*w+x*S+a)*3+j]);out[(y*W+x)*3+j]=Math.round(s/S/S*255)}fs.writeFileSync(file,png(W,H,out))}
function save(m,file){const n=m.p.length,t=m.t.length,b=Buffer.alloc(8+n*40+t*4);b.writeInt32LE(n,0);b.writeInt32LE(t,4);let o=8;for(let i=0;i<n;i++)for(const v of[...m.p[i],...m.n[i],...m.c[i]]){b.writeFloatLE(v,o);o+=4}for(const i of m.t){b.writeInt32LE(i,o);o+=4}fs.writeFileSync(file,b)}
const out=path.join(__dirname,'..');const show=[];let x=2.6;for(const k of Object.keys(kinds)){const near=kinds[k](false),far=kinds[k](true);save(near,`${out}/Pohon_${k}.bytes`);save(far,`${out}/Pohon_${k}_Jauh.bytes`);show.push([near,x]);x+=k==='Rindang'?5:3.7;console.log(k,near.t.length/3,far.t.length/3)}
picture(show,path.join(__dirname,'pratinjau.png'));
if(process.argv[2]){let y=2.6;picture(Object.keys(kinds).map(k=>{const r=[kinds[k](true),y];y+=k==='Rindang'?5:3.7;return r}),path.join(__dirname,'pratinjau_jauh.png'))}
