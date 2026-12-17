// Spellworks • deterministic math, scene projection and a small depth-buffered renderer.
// Positions are in metres, +Y up. Camera yaw zero looks along -Z.
export const TAU = Math.PI*2, {sin,cos,abs,sqrt,min,max,pow,floor,round,hypot}=Math
export const sat=x=>min(1,max(0,x)), mix=(a,b,t)=>a+(b-a)*t
export const sm=(a,b,t)=>{let u=sat((t-a)/(b-a));return u*u*(3-2*u)}
export const pulse=(a,b,c,d,t)=>sm(a,b,t)*(1-sm(c,d,t))
export const hash=i=>{let k=sin(i*136.345+3.1337)*3589.349;return k-floor(k)}
export function seed(x=1){return ()=>{x=(Math.imul(x,1664525)+1013904223)>>>0;return x/4294967296}}
export const add=(a,b)=>[a[0]+b[0],a[1]+b[1],a[2]+b[2]], sub=(a,b)=>[a[0]-b[0],a[1]-b[1],a[2]-b[2]], mul=(a,t)=>[a[0]*t,a[1]*t,a[2]*t]
export const mad=(a,b,t)=>[a[0]+b[0]*t,a[1]+b[1]*t,a[2]+b[2]*t]
export const lerp=(a,b,t)=>[mix(a[0],b[0],t),mix(a[1],b[1],t),mix(a[2],b[2],t)]
export const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2], cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
export const len=a=>sqrt(dot(a,a)),norm=a=>mul(a,1/(len(a)||1)),up=[0,1,0]
export function spline(P,u) {
 let n=P.length-1,f=sat(u)*n,i=min(n-1,Math.floor(f)),t=f-i,a=P[max(0,i-1)],b=P[i],c=P[i+1],d=P[min(i+2,n)]
 return b.map((q,j)=>q+.5*t*((c[j]-a[j])+t*((2*a[j]-5*q+4*c[j]-d[j])+t*(3*(q-c[j])+d[j]-a[j]))))
}
export function frame(axis,ref) {
 let n=norm(axis),x=norm(cross(n,ref|| (abs(n[2])<.92?[0,0,1]:[1,0,0])))
 return [x,cross(x,n)]
}
export function basis(p,x,z,a,b) {return [p[0]+x[0]*a+z[0]*b,p[1]+x[1]*a+z[1]*b,p[2]+x[2]*a+z[2]*b]}
export function camera(w,h,{focus=[0,1,0],yaw=0,pitch=.23,span=4,dist=9,cy=.5}={}) {
 const view=[sin(yaw)*cos(pitch),sin(pitch),cos(yaw)*cos(pitch)],right=[cos(yaw),0,-sin(yaw)],vert=cross(view,right)
 const scale=h/span, k=scale*dist, cx=w*.5, oy=h*cy
 function project(p){
  let dx=p[0]-focus[0],dy=p[1]-focus[1],dz=p[2]-focus[2]
  let z=dx*view[0]+dy*view[1]+dz*view[2],s=k/max(.12,dist-z)
  return [cx+(dx*right[0]+dz*right[2])*s,oy-(dx*vert[0]+dy*vert[1]+dz*vert[2])*s,z,s]
 }
 return {w,h,view,right,vert,project,scale,focus,yaw,pitch,span,dist,cy}
}
const colors=new Map()
export function color(n){
 if(typeof n!=='string')return n
 if(colors.has(n))return colors.get(n)
 let x=parseInt(n.replace('#',''),16),a=[(x>>16)&255,(x>>8)&255,x&255];colors.set(n,a);return a
}
export const shade=(a,r)=>mul(color(a),r), rgb=(c,a=1)=>{c=color(c);return 'rgba('+round(c[0])+','+round(c[1])+','+round(c[2])+','+sat(a)+')'}
const sun=norm([-.54,.83,.24]),rim=norm([.12,.76,-.94])
export class Raster {
 constructor(factory){this.layer=factory(1,1);this.g=this.layer.getContext('2d');this.lights=[]}
 start(cam,lights=[]){
  this.cam=cam;this.lights=lights;this.half=norm(add(cam.view,sun))
  const {w,h}=cam
  if(this.w!==w||this.h!==h){
   this.layer.width=this.w=w;this.layer.height=this.h=h
   this.im=this.g.createImageData(w,h);this.pix=new Uint32Array(this.im.data.buffer);this.z=new Float32Array(w*h)
  }
  this.pix.fill(0);this.z.fill(-1e4)
 }
 paint(ctx){this.g.putImageData(this.im,0,0);ctx.drawImage(this.layer,0,0)}
 light(p,n,c,metal=0,inside=false){
  c=color(c)
  if(metal<0)return mul(c,-metal)
  let view=this.cam.view
  let v=dot(n,view)
  if(v<0&&inside){n=mul(n,-1);v=-v}
  let key=max(0,dot(n,sun)),bd=max(0,dot(n,rim)),edge=pow(max(0,1-abs(v)),3)
  let k=.30+.1*n[1]+.55*key, spec=metal*(132*pow(max(0,dot(n,this.half)),20)+24*key*key)
  let f=bd**3*(.25+metal*.75)+edge*.39
  let r=c[0]*k+spec+f*90,g=c[1]*(k+.04)+spec+f*128,b=c[2]*(k+.13)+spec+f*186
  for(let j=0;j<this.lights.length;j++){
   const L=this.lights[j],dx=L[0][0]-p[0],dy=L[0][1]-p[1],dz=L[0][2]-p[2],l=dx*dx+dy*dy+dz*dz+.009
   if(l>9)continue
   let nd=(n[0]*dx+n[1]*dy+n[2]*dz)/sqrt(l),m=L[2]/(l+.35)
   let v=max(0,nd),s=m*(.035+v*.63+edge*.11+metal*.6*v*v*v*v*v*v*v*v)
   r+=L[1][0]*s*(.28+c[0]/280);g+=L[1][1]*s*(.28+c[1]/280);b+=L[1][2]*s*(.28+c[2]/280)
  }
  return [r,g,b]
 }
 // Barycentric, pixel centre sampled. A single buffer resolves overlapping limbs and braids.
 tri(a,b,c,A,B=A,C=A){
  const w=this.w,h=this.h, ax=a[0],ay=a[1],bx=b[0],by=b[1],cx=c[0],cy=c[1]
  let x0=max(0,Math.ceil(min(ax,bx,cx)-.5)),y0=max(0,Math.ceil(min(ay,by,cy)-.5))
  let x1=min(w-1,floor(max(ax,bx,cx)-.5)),y1=min(h-1,floor(max(ay,by,cy)-.5))
  if(x1<x0||y1<y0)return
  let det=(bx-ax)*(cy-ay)-(cx-ax)*(by-ay)
  if(abs(det)<1e-6)return
  let ux=(cy-ay)/det,uy=(ax-cx)/det,vx=(ay-by)/det,vy=(bx-ax)/det,z0=a[2],zd=b[2]-z0,ze=c[2]-z0
  let r=A[0],g=A[1],l=A[2],dr=B[0]-r,dg=B[1]-g,dl=B[2]-l,er=C[0]-r,eg=C[1]-g,el=C[2]-l,buffer=this.z,pix=this.pix
  for(let y=y0;y<=y1;y++){
   let u=ux*(x0+.5-ax)+uy*(y+.5-ay),v=vx*(x0+.5-ax)+vy*(y+.5-ay),i=y*w+x0
   for(let x=x0;x<=x1;x++,i++,u+=ux,v+=vx){
    if(u<-.00001||v<-.00001||u+v>1.00001)continue
    let z=z0+zd*u+ze*v
    if(z<buffer[i])continue
    buffer[i]=z
    pix[i]=(255<<24)|(min(255,max(0,l+dl*u+el*v))<<16)|(min(255,max(0,g+dg*u+eg*v))<<8)|min(255,max(0,r+dr*u+er*v))
   }
  }
 }
 face(a,b,c,col,met=0,d=null){
  const n=norm(cross(sub(b,a),sub(c,a))),P=this.cam.project,q=this.light(lerp(a,c,.5),n,col,met,true)
  let A=P(a),C=P(c);this.tri(A,P(b),C,q);if(d)this.tri(A,C,P(d),q)
 }
 // Each profile ring contains a centre, two radii, a material and optional angular offset.
 lathe(rings,N=10,X=[1,0,0],Z=[0,0,1],facets=.84){
  const P=this.cam.project;let prev
  for(let k=0;k<rings.length;k++){
   let [p,w,d,c,m=0,shift=0]=rings[k],row=[]
   for(let j=0;j<N;j++){
    const a=TAU*(j+shift)/N,cs=cos(a),sn=sin(a)
    const point=basis(p,X,Z,w*cs,d*sn)
    row.push([point,P(point),norm(add(mul(X,d*cs),mul(Z,w*sn)))])
   }
   if(prev){
    for(let j=0;j<N;j++){
     let i=(j+1)%N,A=prev[j],B=row[j],C=row[i],D=prev[i]
     let n=norm(cross(sub(B[0],A[0]),sub(C[0],A[0])))
     if(len(n)<.2)n=norm(cross(sub(C[0],A[0]),sub(D[0],A[0])))
     if(dot(n,A[2])<0)n=mul(n,-1)
     let paint=typeof c==='function'?c(j,k):c
     if(facets<1){
      let a=this.light(A[0],norm(lerp(A[2],n,facets)),paint,m,true),b=this.light(C[0],norm(lerp(C[2],n,facets)),paint,m,true)
      this.tri(A[1],B[1],C[1],a,a,b);this.tri(A[1],C[1],D[1],a,b,b)
     }else {
      let l=this.light(lerp(A[0],C[0],.5),n,paint,m,true)
      this.tri(A[1],B[1],C[1],l);this.tri(A[1],C[1],D[1],l)
     }
    }
   }
   prev=row
  }
 }
 bone(a,b,r,s,c,m=0,N=8){
  const [x,z]=frame(sub(b,a)),P=this.cam.project,mid=lerp(a,b,.5)
  let A,B,A0=P(a),B0=P(b),low=max(r,s)*A0[3]<4
  if(low)N=4
  const shared=low?this.light(mid,this.cam.view,c,m*.55):null
  let prev
  for(let i=0;i<=N;i++){
   let theta=i*TAU/N,n=add(mul(x,cos(theta)),mul(z,sin(theta))),D=P(mad(a,n,r)),E=P(mad(b,n,s))
   if(i){
    let face=add(n,prev)
    if(dot(face,this.cam.view)>-.36){
     let l=shared||this.light(mid,norm(face),c,m)
     this.tri(A,B,D,l);this.tri(B,D,E,l)
    }
    if(!low){let l=shared||this.light(mid,n,c,m*.6);this.tri(A0,A,D,l);this.tri(B0,B,E,l)}
   }
   prev=n;A=D;B=E
  }
 }
 orb(p,r,c,m=0,N=8,s=[1,1,1]){
  let rings=[]
  for(let i=-2;i<=2;i++){
   let d=r*max(.001,cos(i*TAU/8));rings.push([mad(p,up,r*sin(i*TAU/8)*s[1]),d*s[0],d*s[2],c,m])
  }
  this.lathe(rings,N,[1,0,0],[0,0,1],.65)
 }
}
export function trace(g,P,closed=false){
 g.beginPath();g.moveTo(P[0][0],P[0][1]);for(let i=1;i<P.length;i++)g.lineTo(P[i][0],P[i][1]);if(closed)g.closePath()
}
export function line(g,P,c,width=1,closed=false){
 if(!P.length)return
 trace(g,P,closed);g.strokeStyle=c;g.lineWidth=max(.2,width);g.stroke()
}
export function fill(g,P,c){if(!P.length)return;trace(g,P,true);g.fillStyle=c;g.fill()}
export function dot2(g,x,y,r,c,ry=r){if(!(r>0&&ry>0))return;g.beginPath();g.ellipse(x,y,r,ry,0,0,TAU);g.fillStyle=c;g.fill()}
export function glow(g,x,y,r,c,alpha=1,sy=1){
 if(r<=.08||alpha<=0||sy<=0)return
 let q=g.createRadialGradient(x,y,0,x,y,r)
 q.addColorStop(0,rgb(c,alpha));q.addColorStop(.19,rgb(c,alpha*.57));q.addColorStop(.48,rgb(c,alpha*.19));q.addColorStop(1,rgb(c,0))
 if(sy!==1){g.save();g.translate(0,y*(1-sy));g.scale(1,sy)}
 g.fillStyle=q;g.fillRect(x-r,y-r,2*r,2*r)
 if(sy!==1)g.restore()
}
export function stroke(g,P,col,w,alpha=1){
 if(alpha<=0||w<.03)return
 for(let [r,a] of [[6,.08],[2.8,.25],[1,.84]])line(g,P,rgb(col,alpha*a),w*r)
 line(g,P,rgb('edffff',alpha*.94),w*.38)
}
export function star(g,x,y,r,c,a=1){
 const pts=[]
 for(let j=0;j<8;j++){const k=j%2?.175:1;pts.push([x+cos(j*TAU/8)*r*k*.72,y+sin(j*TAU/8)*r*k])}
 fill(g,pts,rgb(c,a))
}
