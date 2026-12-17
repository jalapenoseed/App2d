import {TAU,sin,cos,abs,sat,min,max,sqrt,pow,sm,mix,lerp,pulse,hash,color,shade,mul,add,sub,mad,basis,cross,dot,norm,up,spline,frame,glow,rgb,dot2,fill,line,star,stroke} from './core.mjs'
import {circle} from './court.mjs'
// Parallel-transport frame keeps the illuminated ventral stripes steady through a turn.
function arm(r,curve,radius,amount,width,offset,pal,time,detail){
 const {project:P,view}=r.cam
 const L=detail?100:65,N=detail?16:12,inds=detail?26:19
 let last=null,side,prevT,violet=pal[1],cyan=pal[0],rose=pal[2]
 const skin=lerp(shade(violet,.50),shade(cyan,.32),.08)
 for(let i=0;i<=L;i++){
  let f=i/L,u=f*amount,center=spline(curve,u),T=norm(sub(spline(curve,u+.003),spline(curve,u-.003)))
  if(!side)side=frame(T)[0]
  side=norm(mad(side,T,-dot(side,T)))
  let perp=cross(T,side),angle=offset+1.9*u+sin(time+f*5)*.32
  let X=basis([0,0,0],side,perp,cos(angle),sin(angle)),Z=cross(T,X)
  let rad=radius*width*(1-.32*f-.662*pow(f,5.4))*(1+.046*sin(f*45-time*5)),ring=[]
  for(let j=0;j<N;j++){
   let a=TAU*j/N,cs=cos(a),sn=sin(a),n=add(mul(X,cs),mul(Z,sn))
   let p=mad(center,n,rad),v=abs(dot(n,view)),top=max(0,dot(n,up)),edge=pow(1-v,2)
   let stripe=pow(max(0,cos(a*2+.4)),12),spot=pow(max(0,dot(n,[-.31,.62,.72])),38)
   let c=add(add(shade(skin,.43+.64*top+.22*cs),mul(cyan,.01+edge*.73+stripe*.75)),add(mul(rose,.179*max(0,sn*2)+.02),[spot*99,spot*108,spot*124]))
   ring.push([P(p),c])
  }
  if(last)for(let j=0;j<N;j++){
   let k=(j+1)%N,[a,A]=ring[j],[b,B]=ring[k],[c,C]=last[k],[d,D]=last[j]
   r.tri(a,b,c,A,B,C);r.tri(a,c,d,A,C,D)
  }
  // A cup has a hollow, a pearl lip and a dark base, all projected in its local plane.
  if(i>1&&i<L-4&&i%Math.floor(L/inds)===1){
   for(let ang of [.72,2.46,3.89,5.55]){
    let n=add(mul(X,cos(ang)),mul(Z,sin(ang)))
    if(dot(n,view)<-.25)continue
    let tangent=cross(T,n),cup=mad(center,n,rad*.987),R=rad*.32,A=P(mad(cup,n,rad*.064))
    let B,C,D
    const rim=lerp(cyan,[255,255,255],.5)
    for(let j=0;j<=8;j++){
     let a=TAU*j/8,d=basis([0,0,0],T,tangent,cos(a)*R,sin(a)*R),b=P(mad(add(cup,d),n,-rad*.029)),c=P(mad(mad(cup,d,.89),n,rad*.13)),e=P(mad(mad(cup,d,.56),n,rad*.15))
     if(j){
      r.tri(B,b,C,cyan);r.tri(C,b,c,cyan)
      r.tri(C,c,D,rim);r.tri(D,c,e,rim);r.tri(A,D,e,shade(skin,.46),shade(skin,.83),shade(skin,.81))
     }
     B=b;C=c;D=e
    }
   }
  }
  last=ring
 }
}
export function coils(r,sp,b,target,full){
 const {t,hit,end}=b,A=target.x,open=sm(-.55,.056,hit),close=sm(-.02,.46,end),w=sm(0,.3,open)*(1-close),length=open*(1-close*.985)
 if(w<.008||length<.018)return
 const point=(x,y,z)=>[x+A,y,z],curl=.048*sin(4.5*t),v=sp.radius
 let hip=target.hip(0,.965,0)
 let C=[point(.91*v,.011,-.29),point(1.016*v,.53,-.36),point(.87*v+curl,1.18,-.47),point(.55,1.29,-.45),point(.16,1.01,-.45)]
 // The arc, waist loop and free tip are one continuous centreline.
 for(let i=0;i<=11;i++){
  let a=TAU*i/12
  C.push(add(hip,[-.445*sin(a),.085*cos(a)+.027*sin(5*t+a),-.426*cos(a)]))
 }
 C.push(point(.19,1.28,-.42),point(.554,1.54,-.45),point(.954+curl,1.912,-.34),point(.884+curl,2.25+curl,-.153),point(.662+curl,2.387,.03),point(.435+curl,2.309,.123),point(.423,2.161,.131),point(.557,2.214+curl,.113))
 C=C.map(([x,y,z],i)=>[x,max(.02,y-.186*close*(i<5?1:2)),z])
 arm(r,C,.151,length,w,.24,sp.colors,t,full)
 for(let i of [0,1]){
  let sg=i?1:-1,base=target.legs[i][2],knee=target.legs[i][1],k=sm(-.499+.063*i,.041+i*.042,hit)*(1-sm(-.004+i*.046,.417+i*.038,end))
  if(k<.01)continue
  let S=[point(sg*.87*v,.012,.387),point(sg*.953*v,.283,.454),point(sg*(.81*v+curl),.671+curl,.466),point(sg*.651,.735+curl,.411),point(sg*.515,.54,.337)]
  for(let j=0;j<16;j++){
   let h=j/15,a=TAU*(1.28*h+.033),p=lerp(knee,base,h*.91)
   S.push(add(p,[sg*.195*cos(a),.093+.027*cos(a*1.5+t*4),.203*sin(a)]))
  }
  S.push(add(base,[sg*.115,.016,.224]),add(base,[sg*.229,.164,.186]))
  arm(r,S,.105,k,sm(.02,.32,k),sg*1.23,sp.colors,t,full)
 }
}
export function tidePool(g,cam,sp,b,origin){
 const {wash,t,hit,end}=b
 if(wash<=.002)return
 const {project:P}=cam,[x,y]=P(origin),[c,d,m]=sp.colors
 const R=sp.radius*1.239*(.46+.54*wash+.11*sm(0,.36,end)),s=P(origin)[3],strength=wash*sp.power
 g.save();g.globalAlpha=wash
 let sea=g.createRadialGradient(x,y,0,x,y,R*s)
 sea.addColorStop(0,'#030821');sea.addColorStop(.65,rgb(shade(d,.24)));sea.addColorStop(.83,rgb(shade(c,.43)));sea.addColorStop(1,'#102556')
 fill(g,circle(cam,origin,R,0,TAU,128,.028,4*t),sea)
 g.globalCompositeOperation='lighter'
 glow(g,x,y,1.52*R*s,c,strength*.24,.44)
 for(let i=0;i<9;i++){
  let f=i/9,a=i+1.67*t
  let path=circle(cam,origin,R*(1-.014*i),0,TAU,88,.027+.043*f,4*t+i*.38)
  line(g,path,rgb(i%4?c:d,(.25-.18*f)*sp.power),s*(.025+.012*f))
 }
 for(let i=0;i<136;i++){
  let q=hash(i),a=TAU*hash(i+312)+t*(.27+q),len=(.041+hash(i+919)*.55)
  let p=circle(cam,origin,R*(.12+.896*sqrt(q)),a,a+len,14,.04,3*t+q*13)
  line(g,p,rgb(i%7?c:m,(.057+.47*q**4)*sp.power*hash(i+242)),s*(.004+.018*hash(i+265)))
 }
 for(let j=0;j<2;j++){
  let f=sat((j?end:hit+.43)/.67)
  if(f>0&&f<1)stroke(g,circle(cam,origin,R*(.79+.61*f),0,TAU,92,.017,t*4),c,s*.014,(1-f)*strength)
 }
 g.restore()
}
export function spray(g,cam,sp,b,origin,front){
 const {wash,t,hit,end}=b
 if(wash<.003)return
 const {project:P}=cam,[c,d,m]=sp.colors,heavy=pulse(-.58,-.34,-.161,.258,hit)+pulse(-.016,.245,.43,.89,end)
 g.save();g.globalCompositeOperation='lighter'
 if(front)for(let j of [-1,1,0]){
  let root=add(origin,[j?j*.87*sp.radius:.91*sp.radius,.016,j?.388:-.29])
  let [x,y,,s]=P(root)
  glow(g,x,y,s*.43,c,wash*.68,.47)
  for(let i=0;i<5;i++)line(g,circle(cam,root,(.11+i*.037)*wash,0,TAU,29,.12,t*7+i),rgb(i%2?'90cfff':c,.412*wash),s*(.011+.006*cos(t*7+i)))
  for(let i=0;i<22*sp.density;i++){
   let f=(t*2.4+hash(i))%1,u=i*TAU/22+t*.422,r=.07+f*.221
   let [X,Y]=P(add(root,[r*cos(u),f*(1-f)*(.61+.55*heavy)*hash(i+3),r*sin(u)]))
   line(g,[[X,Y],[X+.009*s*cos(u),Y-.029*s*(1-f)]],rgb(c,wash*.75*(1-f*f)),.013*s)
  }
 }
 for(let i=0;i<155*sp.density;i++){
  let f=(hash(i+511)+t*(.84+hash(i+14)))%1,angle=TAU*hash(i)
  if((sin(angle+cam.yaw)>0)!==front)continue
  let root=hash(11*i+13),dist=sp.radius*(.73+hash(i+7)*.402),R=dist+(.15+.287*heavy)*f
  let H=(.045+root*(.26+heavy*.63))*wash,pt=(u,r)=>P(add(origin,[r*cos(angle),4*u*(1-u)*H,r*sin(angle)]))
  let [x,y,,s]=pt(f,R),size=s*(.005+.017*hash(412+i)),alpha=wash*(1-f**4)*sp.power
  if(i%4===1) {
   let points=[];for(let j=0;j<=6;j++){let q=j/6;points.push(pt(f*q,dist+(R-dist)*q))}
   line(g,points,rgb(c,alpha*.31),size*1.68)
  }
  if(i%6===2){
   g.strokeStyle=rgb(c,alpha*.67);g.lineWidth=s*.005;g.beginPath();g.arc(x,y,size*2,0,TAU);g.stroke()
   dot2(g,x-size,y-size,size*.64,rgb('ffffff',alpha))
  }else{
   dot2(g,x,y,size,rgb(i%4?c:'d0faff',alpha*.89),size*1.31)
   if(i%5===3)glow(g,x,y,size*6,c,alpha*.55)
  }
 }
 g.restore()
}
