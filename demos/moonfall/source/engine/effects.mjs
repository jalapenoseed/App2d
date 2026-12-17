import {weave,arcTrail} from "./weave.mjs"
import {TAU,sin,cos,sqrt,pow,max,min,abs,hash,lerp,sm,mix,add,sub,mul,pulse,sat,norm,up,mad,color,shade,rgb,dot2,star,fill,line,stroke,glow} from './core.mjs'
import {circle} from './court.mjs'
import {tidePool,spray} from './tide.mjs'

const path=(N,f)=>Array.from({length:N+1},(_,j)=>f(j/N))
function seal(g,x,y,r,col,col2,t,a,shape){
 if(a<=0||r<=0)return
 g.save();g.translate(x,y);g.rotate(t)
 const pt=(d,u)=>[r*d*cos(u),r*d*sin(u)]
 glow(g,0,0,r*1.7,col,a*.44)
 for(let k of [.61,.82,.97,1.08])line(g,path(62,i=>pt(k,i*TAU)),rgb(k===.82?col2:col,a*.76),r*(k===.97?.04:.019))
 for(let j=0;j<30;j++){
  let z=j*TAU/30
  line(g,[pt(.853,z),pt(j%5?.929:1.24,z)],rgb(col,a*.95),r*.027)
  if(j%5===0){
   let [u,v]=pt(1.081,z);dot2(g,u,v,r*.043,rgb('fbfffa',a))
   line(g,[pt(.62,z),pt(.81,z+.52),pt(.62,z+1.048)],rgb(col2,a),r*.029)
  }
 }
 g.rotate(-t*2)
 for(let j=0;j<shape;j++){
  let u=j/shape*TAU
  stroke(g,path(17,f=>pt(.27+.51*f,u+f*1.59)),col,r*.037,a*.9)
 }
 star(g,0,0,r*.45,'ffffff',a);g.restore()
}
function tread(g,cam,sp,b,O,front){
 const {sustain,hit,end,t,shock}=b,[c,d,e]=sp.colors,{project:P}=cam,[x,y,,s]=P(O)
 const {power,radius:R}=sp,a=sustain*power
 if(sp.id==='undertow'){
  if(!front&&sp.layers.body)tidePool(g,cam,sp,b,O)
  if(sp.layers.sparks)spray(g,cam,sp,b,O,front)
  return
 }
 if(!sp.layers.body)return
 let fire=sp.id==='flamestrike'||sp.id==='fireball',ward=sp.id==='ward',heal=sp.id==='heal'
 let w=pulse(-sp.lead-.03,.03,sp.hold,sp.hold+sp.tail-.05,hit),r=R*(.48+.54*w)
 if(!front&&w>.002){
  g.save();g.globalCompositeOperation='lighter'
  glow(g,x,y,r*s*1.59,c,w*power*.74,.38)
  for(let j=0;j<3;j++)stroke(g,circle(cam,O,r*(1-.105*j)),j===1?d:c,s*(j?.009:.015),w*power*(j?.42:.78))
  for(let j=0;j<20;j++){
   let k=j/20*TAU+t*.57
   let point=(v,f)=>P(add(O,[r*cos(f)*v,.006,r*sin(f)*v]))
   line(g,[point(.795,k),point(j%2?.92:1.045,k+.098),point(.796,k+.232)],rgb(e,w*.82),s*.009)
  }
  for(let j=0;j<2;j++){
   let f=sat((hit-.15*j)/.625)
   if(f>0&&f<1)stroke(g,circle(cam,O,r*(.41+f*1.16)),c,s*.024*(1-.8*f),power*(1-f))
  }
  g.restore()
 }
 if(w<=0)return
 g.save();g.globalCompositeOperation='lighter'
 if(sp.arcana)weave(g,cam,sp,b,O,front)
 if(ward){
  // Spherical rows of individual cells grow from the feet up.
  let r=R*1.257,angle=-cam.yaw
  let pos=(u,v)=>P(add(O,[r*cos(u)*cos(v),1.021+1.235*sin(v),r*sin(u)*cos(v)]))
  let alpha=power*w
  for(let j=-4;j<=4;j++){
   for(let i=0;i<19;i++){
    let u=(i+.5*(j%2))*TAU/19+t*.189,v=j*.282
    let depth=sin(u+cam.yaw)*cos(v)*cos(cam.pitch)+sin(cam.pitch)*sin(v)
    if((depth>0)!==front)continue
    let f=sm(-.22,.069,hit-v*.142)*(1-sm(-.01,.6,end+v*.16))
    if(f<=0)continue
    let pts=path(6,h=>pos(u+.184*f*sin(h*TAU),v+.176*f*cos(h*TAU)))
    let k=(1-abs(depth))**2,q=sin(2*t+v*6+u*2)**22*.35
    fill(g,pts,rgb(c,(.038+.26*k+q)*alpha))
    line(g,pts,rgb(e,alpha*(.118+.79*k+q)),s*.009)
   }
  }
  for(let j of [-1,1]){
   let A=front?0:Math.PI
   let pts=path(42,f=>{let u=angle+A+f*Math.PI;return pos(u,.245*j*sin(2*u+2*t))})
   stroke(g,pts,c,s*.009,a*.69)
  }
 }else if(heal){
  for(let j=0;j<3;j++){
   let height=2.26*sm(-.19,.57,hit)
   let p,seed=j*TAU/3
   for(let i=0;i<=52;i++){
    let f=i/52,u=t*3+seed+f*6.7,rad=r*(.45+.267*cos(f*6.28)+.069*sin(t*6))
    let q=P(add(O,[rad*cos(u),.049+height*f,rad*sin(u)]))
    if(i&&(sin(u+cam.yaw)>0)===front){
     line(g,[p,q],rgb(c,w*.26),s*.076)
     line(g,[p,q],rgb(c,a*(1-f*.77)),s*.023);line(g,[p,q],rgb(e,w*.9),s*.008)
     if(i%8===2){
      let k=(.3+.7*f)*w*s
      g.save();g.translate(q[0],q[1]);g.rotate(u)
      fill(g,[[0,0],[0,-.06*k],[.137*k,-.128*k],[.092*k,-.02*k]],rgb(j%2?c:e,.89*a))
      g.restore()
     }
    }
    p=q
   }
  }
 }else if(fire){
  const column=sp.id==='flamestrike',h=column?3.36:1.58
  if(column&&!front&&hit>-.29){
   let f=sm(-.29,.04,hit),p=P(add(O,[0,5,0])),q=P(add(O,[0,(1-f)*4,0]))
   for(let i=0;i<26;i++){
    let d=(hash(i)-.5)*R*s*(1.22+.54*shock),alpha=pulse(-.28,-.152,.2,.81,hit)*power
    line(g,[[p[0]+d*.91,p[1]],[q[0]+d,q[1]]],rgb(i%3?d>0?c:e:d<0?e:c,alpha*.143),s*(.016+.075*hash(i*7)))
   }
  }
  let fireAmp=pulse(column?-.11:-.044,.12,sp.hold,sp.hold+sp.tail*.86,hit)
  if(fireAmp>.002){
   for(let j=0;j<54;j++){
    let u=hash(j)*TAU+t*.86
    if((sin(u+cam.yaw)>0)!==front)continue
    let k=(hash(j*12)+t*1.9)%1,d=R*(.25+.62*hash(j*3))*fireAmp,H=(.235+.831*hash(j*5))*h*fireAmp
    let at=(z,Q=0)=>P(add(O,[(d+Q)*cos(u)+.107*sin(3*z+7*t+j)*z+Q,H*z+.04,(d+Q)*sin(u)]))
    let p=at(.68*k)
    glow(g,p[0],p[1],s*(.12+.19*hash(11*j))*R,dark(sp),(.34+.21*shock)*fireAmp*power,1.74)
    fill(g,[at(k*.26,-.116),at(k*.57,-.071),at(k+.11),at(k*.69,.023),at(.38*k,.087)],rgb(j%3?c:e,.39*power*fireAmp*(1-k)))
   }
  }
 }else if(sp.id==='ebolt'){
  for(let j=0;j<8;j++){
   let u=j*TAU/8+t*2
   if((sin(u+cam.yaw)>0)!==front)continue
   let pts=path(14,q=>P(add(O,[cos(u)*r*(1-q)+.15*(hash(q*43+j+Math.floor(t*20))-.5),q*1.38,sin(u)*r*(1-q)])))
   stroke(g,pts,j%2?c:d,s*.011,a*(.21+.65*hash(j+Math.floor(t*22))))
  }
 }
 if(!front){
  let p=P(add(O,[0,1,0]))
  glow(g,p[0],p[1],s*R*(.8+.41*shock),c,(.36*a+.72*shock*power))
 }
 g.restore()
}
const dark=sp=>sp.colors[1]
function thrown(g,cam,sp,b,hand,O){
 let {t,charge,hit,end}=b,[c,d,e]=sp.colors,{project:P}=cam,{power}=sp,H=P(hand),s=H[3]
 g.save();g.globalCompositeOperation='lighter'
 if(sp.layers.sigil&&charge>.001){
  let r=s*(.074+.206*charge)*(1+.048*sin(t*12))
  seal(g,H[0],H[1],r,c,d,t*1.64,charge*power,sp.id==='undertow'?3:5)
  glow(g,H[0],H[1],r*1.91,c,.28*charge*power)
  if(sp.layers.sparks)for(let j=0;j<24*sp.density;j++){
   let f=(hash(j)+1.41*t)%1,u=hash(j+42)*TAU+1.6*t,R=r*(1+1.41*f)
   dot2(g,H[0]+R*cos(u),H[1]+R*sin(u),s*(j%4?.008:.016),rgb(j%4?c:e,power*charge*(1-f)))
  }
 }
 if(!sp.layers.trail){g.restore();return}
 if(sp.id==='undertow'){
  let on=sm(sp.cast-.15,sp.cast+.19,t),a=on*(1-sm(-.064,.24,end))*power
  if(a>.002)for(let j=0;j<4;j++){
   let helix=path(55,k=>{
    let f=k*on,u=f*TAU*1.62-t*6+j*1.58,r=.083*sin(f*Math.PI)
    let A=lerp(hand,O,f)
    A[1]+=.26*sin(Math.PI*f)+r*cos(u);A[2]+=r*sin(u)
    return P(A)
   })
   stroke(g,helix,j%2?d:c,s*(j===0?.014:.008),a*(j?.68:.81))
   if(sp.layers.sparks)for(let i=0;i<10*sp.density;i++){
    let f=(hash(i+j*15)+t*.84)%1,p=helix[Math.floor(55*f)],x=p[0]+s*(hash(i*63)-.5)*.078,y=p[1]+s*(hash(j*53+i)-.5)*.165
    dot2(g,x,y,s*(i%2?.008:.015),rgb(i%2?c:e,a*.94));if(i%6===2)star(g,x,y,s*.045,c,a)
   }
  }
 }else if(sp.id==='ebolt'){
  let on=sm(sp.cast-.12,sp.impact,t),a=on*(1-sm(-.084,.24,end))*power
  if(a>.01)for(let j=0;j<4;j++){
   let f=Math.floor(t*19)+9*j
   let pts=path(26,k=>{
    let q=k*on,v=lerp(hand,add(O,[0,1.26,0]),q)
    v[1]+=(.126*sin(k*12+f)+(.296+.072*j)*(hash(k*159+f)-.5))*sin(q*Math.PI);v[2]+=.2*cos(k*7+j);return P(v)
   })
   stroke(g,pts,j===1?c:d,s*(j===1?.031:.018),a*(j===1?1:.77))
   for(let u of [5,13,20]){
    let p=pts[u];stroke(g,path(6,k=>[p[0]+k*s*.44,p[1]+s*(.51*k*(j%2?-1:1)+.11*hash(f+k*81))]),c,s*.009,a*.65)
   }
  }
 }else if(sp.id==='fireball'&&t>sp.cast-.1&&hit<.41){
  let progress=(t-sp.cast)/(sp.impact-sp.cast),q=sat(progress),A=add(O,[0,1.064,0])
  let fly=(f,i=0,j=0)=>P(add(lerp(hand,A,sat(f)),[0,sin(Math.PI*sat(f))*.41+.094*j*sin(i+f*21),.126*j*cos(i+f*19)]))
  let a=sm(-.14,.06,progress)*(1-sm(.009,.35,hit))*power
  for(let i=0;i<9;i++)stroke(g,path(18,k=>fly(q-(1-k)*.56,i,1-k*.6)),i%3?d:c,s*.034,a*.57)
  let p=fly(q);glow(g,p[0],p[1],s*.55,c,a);glow(g,p[0],p[1],s*.336,d,a)
  dot2(g,p[0],p[1],s*.131,rgb(e,a));star(g,p[0],p[1],s*.307,'ffffb2',a)
 }else if(sp.id==='flamestrike'){
  let f=sm(sp.cast-.33,sp.cast+.145,t),a=f*(1-sm(.04,.347,hit))*power
  if(a>0)for(let i=0;i<3;i++)stroke(g,path(32,k=>P(add(hand,[.12*sin(k*11+i*2),k*f*3.17,.12*cos(k*11+i*2)]))),i?d:c,s*.014,a*.66)
 }else if(sp.arcana&&!sp.self){arcTrail(g,cam,sp,b,hand,O)
 }else if(sp.self){
  let f=sm(sp.cast-.12,sp.impact+.37,t)
  if(f>0&&hit<.998)stroke(g,path(32,k=>P(add(lerp(hand,O,k*f),[.187*sin(k*6),.27*sin(k*4),.36*sin(k*5)]))),c,s*.016,power*(1-sm(.05,.59,hit)))
 }
 g.restore()
}
function dust(g,cam,sp,b,O){
 let {t,hit,end,sustain,shock}=b,[c,d,e]=sp.colors,{project:P}=cam,self=sp.self,water=sp.id==='undertow'
 let peak=max(0,sustain,pulse(-.069,.063,.24,.85,hit))
 if(peak<=0)return
 g.save();g.globalCompositeOperation='lighter'
 let amp=sp.power
 for(let j=0;j<(water?56:126)*sp.density;j++){
  let speed=.57+.67*hash(j*16),u=TAU*hash(j*3)+.56*t,f=(hash(j)+t*speed)%1
  let R=(.27+.8*hash(j*9))*sp.radius,H=f*2.6
  if(!self&&!water&&j%2){
   f=sat(hit*(.78+.61*hash(11*j)))
   R*=1.83*f;H=1.16+f*(hash(77*j)-.32)*3.79-2.18*f*f
   if(f>=1||H<0)continue
  }
  let A=P(add(O,[R*cos(u),H,R*sin(u)])),[x,y,,s]=A,z=hash(j+113)
  let a=peak*amp*(1-f**2)*(.281+.719*z),col=j%3===0?e:j%2?d:c
  if(j%6===0){star(g,x,y,s*(self?.063:.037),col,a);glow(g,x,y,s*.119,col,a*.72)}
  else if(self||water||j%2===0)dot2(g,x,y,s*(.004+.011*z),rgb(col,a),s*.016)
  else line(g,[[x,y],[x+.064*s*cos(u),y-.044*s]],rgb(col,a),s*.009)
 }
 if(!water){
  let [x,y,,s]=P(add(O,[0,1.18,0])),p=shock*amp
  glow(g,x,y,s*.84,c,p*.78,.35);star(g,x,y,s*.37,e,p)
 }
 g.restore()
}
export function effects(g,cam,sp,b,hand,O,front){
 tread(g,cam,sp,b,O,front)
 if(front){thrown(g,cam,sp,b,hand,O);if(sp.layers.sparks)dust(g,cam,sp,b,O)}
}
