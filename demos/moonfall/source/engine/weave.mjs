import {TAU,sin,cos,max,min,abs,hash,lerp,sm,mix,add,mul,pulse,sat,up,mad,color,shade,rgb,dot2,star,fill,line,stroke,glow} from './core.mjs'
import {circle} from './court.mjs'
import {pulses} from './arcana.mjs'
const path=(n,fn)=>Array.from({length:n+1},(_,i)=>fn(i/n,i))
const orbit=(p,u,r,h)=>add(p,[cos(u)*r,h,sin(u)*r])
export function weave(g,cam,sp,b,O,front){
 const {t,hit,end,shock}=b,[c,d,e]=sp.colors,{project:P}=cam,[x,y,,s]=P(O)
 let {power,radius:R,id}=sp,w=pulse(-sp.lead-.058,.072,sp.hold,sp.hold+sp.tail-.08,hit),a=power*w
 if(!sp.layers.body||w<.001)return
 const loc=(h,r,u)=>P(orbit(O,u,r,h))
 g.save();g.globalCompositeOperation='lighter'
 const bright=(q,n,col,alpha,sy=1)=>glow(g,q[0],q[1],s*n,col,alpha,sy)
 const halo=(q,r,col,z)=>star(g,q[0],q[1],r*s,col,z)
 const half=(h,r,m,z,C=c,u0=0)=>stroke(g,path(48,i=>loc(h,r,u0-cam.yaw+Math.PI*((front?0:1)+i))),C,s*m,z)
 if(id==='toll'){
  const peak=P(add(O,[0,2.36,0]))
  if(!front){
   bright(peak,1.12,c,a*(.66+.32*shock),.61)
   for(let i=0;i<13;i++){
    let u=TAU*i/13+t*.47
    let q=loc(2.34,.53,u),p=loc(.02,1.05,u)
    line(g,[q,p],rgb(c,(.054+shock*.16)*a),s*(.014+.055*hash(i)))
   }
  }
  for(let at of pulses(sp)){
   let f=sat((hit-at+.018)/.806)
   if(f<=0||f>=1)continue
   let height=2.36*max(0,1-f*2.41),r=(.41+1.54*f)*R,k=a*(1-f)
   for(let j=0;j<2;j++)half(height+.062*j,r*(1-.06*j),j?.008:.024,k*(j?.64:1),j?c:e)
   if(!front&&f>.34)stroke(g,circle(cam,O,(.24+2.15*(f-.3))*R),c,s*.032,k*.88)
   if(front&&f<.43){bright(peak,1.62,c,k*.87,.07);halo(peak,.173,e,k)}
  }
 }else if(id==='frost'){
  if(!front){
   for(let j=0;j<28;j++){
    let u=TAU*j/28,k=hash(j),d0=R*(1.29+.44*k)*w
    stroke(g,path(6,(v,i)=>loc(.019,d0*v,u+.16*hash(i+j))),j%2?d:c,s*.012,a*.68)
   }
   bright([x,y],1.86*R,c,a*.83,.28)
  }else{
   for(let i=0;i<22;i++){
    let u=i*2.39996,rd=hash(i*13+18),delay=.23*hash(i*8+12)
    let k=sm(-.245+delay,.08+delay,hit)*(1-sm(-.018+delay*.28,.16+delay*.51,end))
    let h=(i<12?1.99-(sin(u)*.5+.5)*1.15:.29)*(.82+.48*rd)+(i<12?.1:.18)
    let q=loc(h*k,R*((i<12?.51+.1*rd:.8+.16*rd)+(.15+.41*rd)*k),u)
    let amp=k*a*(.16+.84*(cos(t*4+u)**12))
    halo(q,.091,e,amp);bright(q,.231,c,amp*.72)
   }
   bright([x,y-s],1.43,c,a*pulse(-.081,.067,.122,.43,end))
  }
 }else if(id==='briar'){
  if(!front)for(let i=0;i<26;i++){
   let u=TAU*i/26,leaf=(m,h)=>loc(.01,(.14+h)*R*w,u+m)
   fill(g,[leaf(0,.24),leaf(.12,.84),leaf(0,1.19),leaf(-.12,.81)],rgb(d,a*.25))
   line(g,[leaf(0,.31),leaf(0,1.17)],rgb(d,a*.46),s*.011)
  }
  if(front&&sp.layers.sparks)for(let i=0;i<32*sp.density;i++){
   let f=(hash(i)+t*.42)%1,u=i*2.4+f*.83
   let p=loc(.03+.74*f,.81+hash(i+61)*.61,u)
   halo(p,.045,e,a*sin(f*Math.PI));bright(p,.117,c,a*.68*sin(f*Math.PI))
  }
 }else if(id==='eclipse'){
  let grow=sm(-.337,.25,hit)*(1-sm(-.13,.208,end)),V=P(add(O,[0,1.31,-.094])),q=s*R*grow
  if(!front&&grow>.003){
   g.save();g.translate(V[0],V[1]);g.rotate(-.29+.066*sin(t*2))
   glow(g,0,0,q*1.93,d,a*.93);glow(g,0,0,q*1.11,c,a*.86)
   g.globalCompositeOperation='source-over'
   dot2(g,0,0,q*.822,rgb('0c041a',w*.96));dot2(g,0,0,q*.776,'#04020b')
   g.globalCompositeOperation='lighter'
   for(let j=0;j<31;j++){
    let f=hash(j)*TAU+t*(1+j%5*.7),radius=.73+hash(j*13)*.173
    let pts=path(42,v=>[cos(f+v*4)*q*radius,sin(f+v*4)*q*radius])
    line(g,pts,rgb(j%4===1?e:j%2?d:c,a*(j%7===0?.62:.27)),q*(.006+.012*hash(j*51)))
   }
   g.restore()
  }
  if(grow>.002){
   g.save();g.translate(V[0],V[1]);g.rotate(-.29+.066*sin(t*2))
   for(let i=0;i<54;i++){
    let R0=.84+hash(i*52)*.85,T=(hash(i)+t*(.6+1/R0))%1
    let start=T*TAU
    let pts=path(16,v=>{let u=start+v*1.38
     return [q*cos(u)*R0,q*sin(u)*(.14+.038*sin(t+i))*R0+q*.03*cos(4*u)]})
    if((sin(start+.69)>0)!==front)continue
    line(g,pts,rgb(i%4?i%2?d:c:e,a*(.23+.47*hash(i))),q*(.009+.017*hash(i)))
   }
   for(let j of [-1,1]){glow(g,q*j*.924,0,q*.47,c,a,.41);star(g,q*j*.921,0,q*.124,e,a)}
   g.restore()
  }
  if(front){
   let n=sm(.014,.713,end),amp=pulse(-.033,.141,.187,.778,end)*a
   if(amp>0){
    bright(V,1.93,c,amp,.19);bright(V,1.06,d,amp)
    halo(V,.46,e,amp)
    stroke(g,path(85,v=>[V[0]+s*(.25+n*1.48)*cos(v*TAU),V[1]+s*(.25+n*1.48)*sin(v*TAU)]),c,s*.02,amp)
   }
  }
 }else if(id==='rook'){
  if(!front)bright([x,y-1.12*s],1.52,d,a*.72)
  for(let j=0;j<14;j++){
   let off=hash(j*191),u=TAU*j/14+hit*(3.1+off*.92),z=R*(.71+.63*off)
   if((sin(u+cam.yaw)>0)!==front)continue
   let h=.91+.81*hash(j*6)+.49*sin(j*4+t*5)
   let p=loc(h,z,u)
   bright(p,.202,d,a*.5)
   if(sp.layers.sparks){
    let alpha=pulse(.02,.35,sp.hold,sp.hold+.21,hit)
    line(g,path(9,v=>loc(h-.2*v,z,u-v*.48)),rgb(c,.4*alpha*power),.009*s)
    halo(p,.03,e,alpha*power)
   }
  }
 }else if(id==='recall'){
  let H=1.24,origin=add(O,[0,H,-.37])
  let rad=R*(.32+.68*sm(-.44,.05,hit))*(1-sm(.05,.696,end))
  const point=(f,w=1)=>P(add(origin,[.993*rad*cos(f)*w,1.271*rad*sin(f)*w,0]))
  if(rad>.001&&!front){
   let points=path(72,v=>point(TAU*v))
   bright(P(origin),1.82*rad,d,a)
   g.globalCompositeOperation='source-over'
   fill(g,points,rgb('070623',w));g.clip()
   g.globalCompositeOperation='lighter'
   for(let i=0;i<132;i++){
    let u=hash(i+9)*TAU-t*.42,v=(t*.36+hash(i))%1,k=.1+.9*v
    let p=point(u,k),q=point(u,.88*k)
    line(g,[q,p],rgb(i%2?c:d,a*v),s*.006)
    if(i%7===0)halo(p,.039*v,e,a)
   }
   for(let i=0;i<6;i++)stroke(g,path(54,v=>point(t*1.74+i*1.047+v*4,.16+.8*v*v)),i%3?d:c,s*.009,a*.62)
   g.restore();g.save();g.globalCompositeOperation='lighter'
   for(let v of [1.02,1.08,1.18])stroke(g,path(80,f=>point(f*TAU,v)),v>1.06?d:c,s*(v===1.02?.036:.012),a)
   for(let i=0;i<24;i++){
    let f=i*TAU/24+t*.52
    line(g,[point(f,1.09),point(f+.06,1.17),point(f+.12,1.09)],rgb(e,a),s*.017)
   }
  }
  if(front){
   let k=sm(-.04,.51,hit)*(1-sm(0,.53,end)),y0=y-s*(2.185-2.06*k)
   bright([x,y0],1.21*R,c,a*k,.071);bright([x,y0],.65*R,e,a*k,.133)
  }
 }else if(id==='cure'){
  for(let i=0;i<20;i++){
   let f=sat((hit+.21-hash(i)*.57)/(sp.hold+sp.tail*.58))
   if(f===0||f===1)continue
   let u=t*1.74+TAU*hash(i+1),r=(.29+1.01*f)*R
   if((sin(u+cam.yaw)>0)!==front)continue
   let p=loc(f*2.71,r,u),k=(.131+.074*hash(i+5))*s*sin(f*Math.PI)**.58
   bright(p,.22,c,a*.54)
   g.save();g.translate(p[0],p[1]);g.rotate(.81*cos(u));g.scale(k,k)
   let z=.32+.66*abs(cos(15*t+i))
   for(let j of [-1,1]){
    let X=z*j
    fill(g,[[0,0],[.52*X,-.71],[1.08*X,-.83],[.85*X,-.16],[.35*X,.14],[.65*X,.21],[.45*X,.68],[.17*X,.48]],rgb(i%4?c:e,a*.84))
    line(g,[[0,0],[.61*X,-.47],[1.08*X,-.83]],rgb(e,a),.063)
   }
   g.restore()
  }
 }else if(id==='arcane_dart'){
  for(let j=0;j<5;j++){
   let f=sat((hit+.092-j*.034)/.61),u=j*TAU/5+3*f
   let p=loc(1.18+.78*f*cos(u),R*f,u)
   if((sin(u+cam.yaw)>0)!==front)continue
   bright(p,.34,c,a*(1-f));halo(p,.118,e,a*(1-f))
   stroke(g,path(24,v=>loc(1.18+.78*f*v*cos(u),R*f*v,u+v-1)),j%2?d:c,s*.023,a*(1-f))
  }
 }else if(id==='earthquake'){
  if(!front){
   for(let i=0;i<23;i++){
    let u=hash(i)*TAU,q=.49+sm(-.02,.376,hit)*1.38*R
    let pts=path(8,(f,j)=>loc(.025,(.22+f*q),u+hash(i*7+j)*.19))
    stroke(g,pts,c,s*.028,a*.93)
   }
  }else for(let i=0;i<39;i++){
   let u=hash(i*7)*TAU,k=sat((hit-hash(i)*.221)/1.21),q=loc(.43*sin(k*Math.PI),R*(.91+k),u)
   if(k>0)bright(q,(.12+.26*k),i%3?c:d,a*.21*(1-k),1.24)
  }
 }else if(id==='blade_spirit'){
  for(let j=0;j<7;j++){
   let u=TAU*j/7+t*3.75,f=sm(-.35+.039*j,.156+.04*j,hit)*(1-sm(0,.524,end-.022*j))
   if((sin(u+cam.yaw)>0)!==front)continue
   let h=(1.01+.31*sin(u*2+t*4))*f
   bright(loc(h,1.04*R,u),.46,d,a*.8)
   stroke(g,path(22,v=>loc(h-.52*f+.13*v,1.04*R,u+.31-v*.81)),c,s*.012,a*f*.79)
  }
 }else if(id==='nightsight'){
  for(let j=0;j<3;j++){
   let u=t*1.44+j*TAU/3,h=.92+.43*j+.13*sin(t*3+j)+sm(0,.78,end)*.86
   if((sin(u+cam.yaw)>0)!==front)continue
   let q=loc(h,(.82+.19*j)*R,u),k=sm(-.23+.1*j,.24+.1*j,hit)*(1-sm(.03,.72,end))
   bright(q,.88,c,a*k*.81);bright(q,.47,d,a*k*.8)
   bright(q,.66,e,a*k*.45,.08)
  }
 }else if(id==='mark'){
  let u=t*.47
  if(!front){
   stroke(g,path(6,(v,i)=>loc(.023,i%2?.419*R:.92*R,u+v*TAU*2)),e,s*.029,a*.98)
   for(let i=0;i<8;i++){
    let ang=TAU*i/8+t*.23
    let q=loc(.82*sm(-.19,.32,hit),1.045*R,ang)
    bright(q,.29,c,a*.48)
    line(g,[loc(.013,1.05*R,ang),loc(1.67,1.05*R,ang)],rgb(c,a*.14),s*.047)
   }
  }
 }
 g.restore()
}

export function arcTrail(g,cam,sp,b,H,O){
 let {t,hit}=b,[c,d,e]=sp.colors,{project:P}=cam,s=P(H)[3]
 let {power,id}=sp,on=sm(sp.cast-.045,sp.impact,t),fade=1-sm(.029,.396,hit),a=on*fade*power
 if(a<.002)return
 let target=add(O,[0,({toll:2.57,rook:1.26,eclipse:1.26,arcane_dart:1.21})[id]??.145,0])
 let width=id==='arcane_dart'?.31:id==='briar'?.19:.11
 for(let j=0;j<3;j++){
  let curve=f=>{
   let v=f*on,u=f*6.28+j*2.095-t*6,k=sin(v*Math.PI),p=lerp(H,target,v)
   p[1]+=k*(width*sin(u)+(id==='toll'?.523:id==='briar'?-.389:.241))
   p[2]+=k*width*cos(u)
   return P(p)
  }
  let pts=path(37,k=>curve(mix(max(0,on-.63)/on,1,k)))
  stroke(g,pts,j===0?c:d,s*(id==='arcane_dart'?.029:.012),a*(j?.54:.71))
  if(j===0){
   let [x,y]=curve(1)
   glow(g,x,y,s*.38,c,a*.92);star(g,x,y,s*(sp.self?.13:.22),e,a)
  }
 }
}
