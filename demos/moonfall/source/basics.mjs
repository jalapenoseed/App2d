// App2d side-view plates. Spellworks supplies the palette recipes, easing,
// deterministic particle field, starbursts, linework and radial lights.
// Work in game units. Nothing in this renderer owns game state or time.
import { TAU, sin, cos, pow, max, min, abs, hash, sm, pulse, mix, sat, rgb, line, fill, dot2, glow, stroke, star } from './engine/core.mjs'
import { sequence } from './engine/spells.mjs'

// frames, world width, seconds. Flight alone loops.
export const specs = {
  'energy-cast':[18,64,.6], 'energy-flight':[12,96,.4], 'energy-impact':[12,96,.4],
  'sticky-cast':[12,64,.35], 'sticky-flight':[12,96,.4], 'sticky-fuse':[45,64,1.5],
  'sticky-impact':[18,160,.6], 'sticky-fizzle':[6,48,.2],
  'heal-cast':[30,96,1], 'heal-pulse':[18,112,.6], 'heal-cancel':[6,64,.2]
}
const [lilac,violet,pearl]=sequence({id:'ebolt'}).colors
const [amber,crimson,lemon]=sequence({id:'fireball'}).colors
const [mint,jade,gold]=sequence({id:'heal'}).colors
const ice='78eaff', white='ffffed', hot='ff4510', cyan='3bbdff', rose='ff5760'
const path=(n,f)=>Array.from({length:n+1},(_,j)=>f(j/n,j))
const polar=(r,a)=>[r*cos(a),r*sin(a)]
const arc=(r,a,d=TAU)=>path(Math.ceil(abs(d)*r*.7)+5,f=>polar(r,a+d*f))
const out=p=>1-(1-sat(p))**3
const wrap=p=>p-Math.floor(p)
function band(g,pts,w,col,a){
  const left=[],right=[]
  for(let i=0;i<pts.length;i++){
    const [x,y]=pts[i],[ax,ay]=pts[max(0,i-1)],[bx,by]=pts[min(pts.length-1,i+1)]
    const s=w(i/(pts.length-1))/(Math.hypot(bx-ax,by-ay)||1),u=(by-ay)*s,v=(ax-bx)*s
    left.push([x+u,y+v]);right.push([x-u,y-v])
  }
  fill(g,left.concat(right.reverse()),rgb(col,a))
}
function flare(g,x,y,r,col,a){
  glow(g,x,y,r*1.56,col,.56*a);star(g,x,y,r,col,a);star(g,x,y,r*.48,white,a)
}
function arcBolt(g,points,w,c,a){
  stroke(g,points,c,w,a)
  band(g,points,f=>(1-f**2)*w*.29,white,a)
}
function core(g,p,fire,r){
  g.save();g.scale(r,r)
  const u=p*TAU,bright=fire?lemon:ice,mid=fire?amber:cyan,dark=fire?crimson:violet
  glow(g,0,0,3.05,dark,.86);glow(g,0,0,1.9,mid,.74)
  const grad=g.createRadialGradient(.17,-.16,.02,.04,0,1)
  for(const [pos,c] of [[0,white],[.29,bright],[.64,mid],[.87,dark],[1,mid]])grad.addColorStop(pos,rgb(c))
  dot2(g,0,0,1,grad)
  for(let j=0;j<3;j++){
    const q=u+TAU*j/3
    const pts=path(15,f=>polar(.3+f*.76,q+f*2.7+.14*sin(u*3+f*12+j)))
    band(g,pts,f=>.12*sin(f*Math.PI),bright,.87)
    band(g,pts,f=>.04*sin(f*Math.PI),white,1)
    band(g,arc(1.035,q+.11,1.71),f=>.08*sin(f*Math.PI),j===2?white:bright,.98)
  }
  glow(g,0,0,.88,white,.88)
  if(!fire){
    g.rotate(.18*sin(u))
    star(g,0,0,.88,white,.97);g.scale(2,.23);star(g,0,0,1.24,white,.93)
  }else{
    fill(g,[[-.05,.57],[-.42,.15],[-.3,-.21],[-.13,-.02],[.15,-.78],[.34,.06]],rgb(white))
  }
  g.restore()
}
function charge(g,p,fire){
  const n=fire?3:4,t=p*TAU,s=sm(-.12,.87,p),R=23-s*11,a=sm(-.22,.21,p)
  const hi=fire?lemon:ice,mid=fire?amber:cyan,lo=fire?crimson:violet
  glow(g,0,0,28,lo,.43*a)
  for(let j=0;j<n;j++){
    const u=j*TAU/n+t*.36,delta=TAU/n,q=1-sm(.75,1,p)
    line(g,arc(R,u+.1,delta-.22),rgb(mid,a*.62*q),.49)
    stroke(g,arc(R-1,u+.12,delta*.59),hi,.43,a*q)
    const [x,y]=polar(R,u)
    flare(g,x,y,2.35,hi,a*q)
    const pts=path(19,(f,k)=>{
      const r=R*(1.1-.9*f),angle=u+f*2.17+.18*sin(f*6.2-t*2)
      const offset=fire?.065*sin(f*18+t):.19*(hash(k+Math.floor(p*11)*27)-.5)
      return polar(r,angle+offset*sin(f*Math.PI))
    })
    band(g,pts,f=>(fire?2.2:.82)*sin(f*Math.PI),mid,a*.8)
    stroke(g,pts,hi,fire?.45:.71,a)
  }
  for(let j=0;j<31;j++){
    const f=wrap(hash(j)+p*1.32),u=TAU*hash(37+j)+f*1.08
    const [x,y]=polar(28-23*f,u),k=a*sin(f*Math.PI)
    if(j%5===0)flare(g,x,y,1.82,hi,k)
    else line(g,[[x,y],polar(26-23*f,u+.072)],rgb(j%2?mid:hi,k),.27+.38*hash(j*13))
  }
  core(g,p,fire,1.45+6.08*s+sin(t*2)*.28)
}
function flight(g,p,fire){
  const u=TAU*p
  glow(g,-22,0,38,fire?crimson:violet,.66,.35)
  for(let j=0;j<(fire?9:5);j++){
    const off=j*2.4,length=j?29+29*hash(j*29):64
    const tail=path(29,(f,k)=>{
      const scale=sin(f*Math.PI),lobe=sin(f*11-u+off)
      const snap=fire?0:(hash(k*7+Math.floor(wrap(p)*12)*31+j)-.5)*5.4*scale
      return [-f*length,(1-f)*5.5*cos(off)+(3.2+3.5*f)*lobe*scale+snap+f*(fire?-4:3*cos(off))]
    })
    if(fire){
      band(g,tail,f=>(4+.9*sin(f*22+off))*(1-f)**.76,j%2?hot:crimson,.85)
      band(g,tail,f=>1.94*(1-f)**.82,j%2?amber:lemon,.91)
    }else{
      band(g,tail,f=>2.6*(1-f),violet,.6)
      arcBolt(g,tail,j?.69:1.24,j%2?lilac:cyan,j?.82:1)
    }
  }
  for(let j=0;j<28;j++){
    const f=wrap(hash(j)+p),x=-f*65,y=(4+12*f)*sin(j*7.42+f*3)-(fire?f*7:0)
    const c=fire?(j%3?amber:lemon):(j%3?ice:lilac)
    line(g,[[x,y],[x+1.2+3.8*hash(7+j),y-.37]],rgb(c,1-f*f),.33+.66*hash(j+14))
  }
  core(g,p,fire,7.05+.5*sin(u*2))
  const hi=fire?lemon:ice
  for(let j of [-1,1]){
    const pts=path(18,f=>[9.5-18*f,j*(3.4+8*sin(f*2.34)+.74*sin(u*2+f*6))])
    band(g,pts,f=>.71*sin(f*Math.PI),hi,.93)
  }
}
function lightning(g,p){
  const q=out(p),a=1-p**1.58,r=7+35*q
  glow(g,0,0,47,violet,.88*a);glow(g,0,0,r,cyan,.65*a)
  for(let j=0;j<3;j++){
    const u=j*TAU/3+.8*p
    stroke(g,arc(r,u,1.86),j%2?lilac:ice,1.08,a*.65)
    band(g,arc(r*.88,u-.35,1.44),f=>1.4*sin(f*Math.PI),pearl,a*.63)
  }
  for(let j=0;j<11;j++){
    const seed=j*19+Math.floor(p*8)*147
    const u=j*2.39996+.07*sin(seed),length=r*(.69+.32*hash(j+6))
    const pts=path(10,(f,k)=>polar(length*(.04+f*.96),u+.58*(hash(seed+k)-.5)))
    arcBolt(g,pts,(j%3?1.37:2.11)*(1-.64*p),j%2?lilac:cyan,a)
    const [x,y]=pts[7]
    const sub=path(4,(f,k)=>[x+f*length*.23*cos(u+.78)+hash(seed+3*k)*2,y+f*length*.23*sin(u+.78)])
    arcBolt(g,sub,.85,ice,a)
    flare(g,...pts[10],2.55,white,a)
  }
  for(let j=0;j<41;j++){
    const u=j*2.4,f=wrap(hash(j*21)+p*.56),d=r*f
    line(g,[polar(d,u),polar(d+4*(1-p),u)],rgb(j%2?white:cyan,a),.63)
  }
  const b=1-sm(.12,.77,p)
  glow(g,0,0,25,white,b)
  star(g,0,0,34,white,b);glow(g,0,0,44,pearl,b,.12)
}
function fuse(g,p){
  const u=p*TAU,z=.5+.5*cos((1+5*p)*u),r=21-6*p,hi=p>.72?white:lemon
  glow(g,0,0,31,crimson,.52+.49*z)
  // A clock that loses one tooth every eighth of a fuse.
  line(g,arc(r,0),rgb('481126',.79),2.6)
  for(let i=0;i<8;i++){
    const v=i*TAU/8-Math.PI/2
    const start=max(v,u-Math.PI/2),end=v+TAU/8-.056
    if(end>start)stroke(g,arc(r,start,end-start),i%2?amber:lemon,1.62,.94)
    const d=polar(r+2.6,v)
    if(i/8>=p)flare(g,...d,i%2?1.38:2.26,hi,.97)
  }
  for(let j=0;j<22;j++){
    const f=wrap(hash(j)+p*2)
    const [x,y]=polar((10+f*16),TAU*hash(j+48)+p*4)
    line(g,[[x,y],[x-1,y+3]],rgb(amber,(1-f)*.96),.7)
  }
  flare(g,...polar(r,u-Math.PI/2),5.1,hi,1)
  core(g,p*2,true,6+2.6*p+2.1*z)
  glow(g,0,0,16,white,sm(.87,1,p)*.82)
}
function burst(g,p){
  const a=1-p**2,q=out(p*1.46),r=9+63*q
  glow(g,0,0,78,crimson,a*.95)
  glow(g,0,0,68,hot,a*.69)
  for(let j=0;j<8;j++){
    const u=TAU*j/8+p*.41
    const b=1-sm(.2,.69,p)
    band(g,arc(r,u,.72),f=>(.7+2.6*b)*sin(f*Math.PI),amber,b)
    stroke(g,arc(r-2,u,.41),lemon,1.32,b)
  }
  // Two staggered lobes of curling smoke and incandescent gas.
  for(let layer=0;layer<2;layer++){
    for(let j=0;j<13;j++){
      const seed=layer*29+j,u=(j+layer*.42)*TAU/13
      const f=sat((p-hash(seed+7)*.099)/(1-.21*hash(seed*3)))
      if(!f||f>=1)continue
      const d=out(f*1.44)*(26+hash(seed*5)*14)*(layer?.69:1)
      const x=d*cos(u),y=d*sin(u)-16*f*f
      const w=(12+14*hash(seed+4))*sm(-.08,.31,f)*(1-sm(.35,1,f))
      const heat=1-sm(.17,.82,f),alpha=(1-f*f)*.98
      dot2(g,x,y,w,rgb('381a35',alpha))
      dot2(g,x-1.6,y-1,w*.88,rgb('733040',alpha))
      const xx=x-3*cos(u),yy=y-3*sin(u)
      dot2(g,xx,yy,w*.96,rgb(crimson,heat))
      dot2(g,xx-1,yy-1,w*.78,rgb(hot,heat))
      band(g,arc(w*.82,u-1.05,2.15).map(([a,b])=>[a+xx,b+yy]),k=>w*.13*sin(k*Math.PI),amber,heat)
      if(layer)dot2(g,xx*.88,yy*.88,w*.72,rgb(lemon,heat))
    }
  }
  for(let j=0;j<25;j++){
    const u=j*2.4,delay=.16*hash(j+78),f=sat((p-delay)*1.61)
    const length=out(f*2)*(34+35*hash(j*3))
    if(f<=0||f>=1)continue
    const pts=path(13,k=>polar(length*(k*.81+.15),u+.12*sin(f*6+k*3)))
    band(g,pts,k=>6*(1-k)**1.35,hot,(1-f)*.93)
    band(g,pts,k=>2.24*(1-k)**1.15,lemon,(1-f)*.94)
  }
  const flash=1-sm(.15,.56,p)
  glow(g,0,0,53,lemon,flash)
  glow(g,0,0,76,lemon,flash,.16)
  star(g,0,0,45,white,flash)
  for(let j=0;j<82;j++){
    const u=j*2.4,f=sat((p-.117*hash(j+13))*(1+.6*hash(j+3)))
    if(f<=0||f>=1)continue
    const d=(21+48*hash(j*33))*out(f)
    const [x,y]=polar(d,u),h=8*f*(2*f-1)
    const c=j%3?amber:lemon
    if(j%8===0)flare(g,x,y+h,2.3,c,1-f)
    line(g,[[x,y+h],[x-(1-f)*7*cos(u),y+h-(1-f)*7*sin(u)]],rgb(c,1-f**3),.69+hash(j))
  }
}
function fizzle(g,p,fire){
  const a=1-p**1.32,r=fire?19:27
  glow(g,0,0,r*(1-p),fire?hot:'96dfe2',a*.88)
  for(let j=0;j<15;j++){
    const u=j*2.4,d=(fire?.19:.47)+.47*hash(j+13)
    const [x,y]=polar(d*r*out(p),u)
    const k=fire?8*p*p:5*p*p,c=fire?(j%2?amber:lemon):'ade7e8'
    line(g,[[x,y+k],[x-2*cos(u),y+k-3*sin(u)]],rgb(c,a),1.03)
    if(!fire&&j%3===0)line(g,arc(8+17*p,u,.53),rgb(c,a),.68)
  }
}
function leaf(g,x,y,u,r,c,a){
  if(a<=.001||r<.05)return
  g.save();g.translate(x,y);g.rotate(u)
  const pts=path(12,k=>[r*k,-r*.19*sin(k*Math.PI)])
  band(g,pts,k=>r*.255*sin(k*Math.PI),c,a)
  line(g,pts,rgb(white,a*.82),.39)
  g.restore()
}
function flower(g,x,y,u,r,a){
  for(let i=0;i<6;i++)leaf(g,x,y,u+TAU*i/6,r,i%2?gold:mint,a)
  flare(g,x,y,r*.62,white,a)
}
function heal(g,p,done){
  const t=done?1+.62*p:p,s=done?1:sm(-.16,1.02,p)
  const a=done?1-sm(.32,1.035,p):sm(-.15,.24,p)
  const R=done?22+21*out(p):29-s*7
  glow(g,0,0,44,mint,.34*s*a)
  // Green and gold stems climb on opposite sides of the figure.
  for(let i=0;i<3;i++){
    const u=i*TAU/3+t*4.8
    const k=done?1:sm(-.13,.87,p)
    const pts=path(56,f=>{
      const q=u+f*6.66*k,rad=R*(.93+.19*cos(f*6.28))
      return [cos(q)*rad,34-66*k*f+5*sin(q)]
    })
    const c=i===1?gold:mint
    band(g,pts,f=>(1.09+.8*s)*sin(f*Math.PI),jade,.65*a)
    stroke(g,pts,c,.71,a*.93)
    for(let j=6;j<56;j+=10){
      const f=j/56
      leaf(g,...pts[j],u+f*6.66*k-.88,(3.6+2*s)*k,c,.93*a)
    }
    flare(g,...pts[56],3.83,c,a)
  }
  g.save();g.translate(0,38);g.scale(1,.2)
  stroke(g,arc(R*1.16,0),mint,1.34,a)
  stroke(g,arc(R,0),gold,.82,a*.78)
  g.restore()
  const n=done?66:39
  for(let j=0;j<n;j++){
    const f=wrap(hash(j+13)+t*.81),u=TAU*hash(j+11)+1.8*t
    const x=R*cos(u)*(.3+.83*hash(j+22)),y=38-f*78
    const k=sin(f*Math.PI)*a,c=j%2?mint:gold
    if(j%5===0)flare(g,x,y,1.73+2.36*hash(j+23),c,k)
    else line(g,[[x,y],[x-.28,y+2.44]],rgb(c,k),.33+.69*hash(j+19))
  }
  if(done){
    const d=8+39*out(p),k=1-sm(.16,.91,p)
    stroke(g,arc(d,0),mint,.96,k)
    for(let j=0;j<8;j++){
      const u=j*TAU/8+.52*p
      flower(g,...polar(d*.93,u),u,4.45+.93*cos(j),k)
    }
    glow(g,0,0,33,gold,k*.78)
    flower(g,0,0,t*2,13+8*p,k)
    star(g,0,0,32,white,k)
  }else{
    const blossom=sm(.32,.99,p)
    glow(g,0,0,17,mint,.82*s)
    flower(g,0,0,t*2,5+8*blossom,s)
  }
}
const draw={
  'energy-cast':(g,p)=>charge(g,p,false), 'energy-flight':(g,p)=>flight(g,p,false), 'energy-impact':lightning,
  'sticky-cast':(g,p)=>charge(g,p,true), 'sticky-flight':(g,p)=>flight(g,p,true), 'sticky-fuse':fuse,
  'sticky-impact':burst, 'sticky-fizzle':(g,p)=>fizzle(g,p,true),
  'heal-cast':(g,p)=>heal(g,p,false), 'heal-pulse':(g,p)=>heal(g,p,true), 'heal-cancel':(g,p)=>fizzle(g,p,false)
}
export function drawBasic(g,key,p){
  const size=g.canvas.width,scale=size/specs[key][1]
  g.save()
  g.clearRect(0,0,size,size)
  g.translate(size*(key.endsWith('-flight')?.72:.5),size*.5)
  g.scale(scale,scale)
  g.lineJoin='round';g.lineCap='round'
  draw[key](g,sat(p))
  g.restore()
}
