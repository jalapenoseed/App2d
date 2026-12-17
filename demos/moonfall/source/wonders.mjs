import {TAU,sm,sat,mix,hash,cos,sin,pulse,glow,dot2,rgb,star,line,fill,stroke,max,min} from './engine/core.mjs'
import {Y,HX} from './score.mjs'
const path=(n,f)=>Array.from({length:n+1},(_,j)=>f(j/n,j))
const circle=(x,y,r,h=r,a=0,d=TAU)=>path(64,p=>[x+cos(a+p*d)*r,y+sin(a+p*d)*h])
export function pop(g,x,y,p,c,count=27,size=1){
 if(p<0||p>1)return
 let z=1-p
 g.save();g.globalCompositeOperation='lighter'
 glow(g,x,y,195*size,c,z**3,.6);star(g,x,y,size*94*z**4,'fffae8',z**3)
 for(let i=0;i<count;i++){
  let a=i*2.3999,v=.37+hash(i*3)*.72,r=size*(28+173*(1-z*z))*v
  let X=x+r*cos(a),B=y+r*sin(a)*.82+90*p*p
  if(B>Y+13)continue
  line(g,[[X,B],[X-22*z*cos(a),B-19*z*sin(a)]],rgb(i%3?c:'ffffed',z),z*(1+hash(i*7)*4))
  if(i%4===1)star(g,X,B,11*z,c,z)
 }
 g.restore()
}
function pond(g,x,t,a,c,w=190){
 if(a<=0)return
 g.save();g.translate(x,Y)
 glow(g,0,0,w*1.55,c,a,.27)
 dot2(g,0,0,w*a,'#080c29',w*a*.112)
 g.globalCompositeOperation='lighter'
 for(let i=0;i<6;i++){
  let r=a*w*(.33+i*.142),b=i*2.1+t*((i%2)*2-1)*2
  stroke(g,circle(0,1,r,r*.125,b,4.54),c,1.8,a*.65)
 }
 for(let i=0;i<83;i++){
  let f=(hash(i)+t*(.77+hash(6*i)))%1,u=hash(83*i)*TAU,r=w*(.64+hash(i*9)*.52)*a
  let X=cos(u)*r,B=sin(u)*r*.09-a*f*(1-f)*340*hash(16*i)
  line(g,[[X,B],[X-7*f*cos(u),B+12-24*f]],rgb(c,a*(1-f)),1.7)
 }
 g.restore()
}
const bone='#fff4cb',teal='#8af9e8',dark='#072441'
function shape(g,v,c,k=dark,w=2.7){fill(g,v,c);line(g,v,k,w,true)}
function leviathan(g,b,front){
 const {h,t}=b,A=pulse(-.73,-.27,1.35,1.84,h)
 if(A<.002)return
 if(!front){pond(g,666,t,A,'3cfff5');pond(g,1080,t,pulse(.36,.76,1.62,2,h),'47bcff',148)}
 const at=u=>[819+335*u,410-620*u+648*u*u,Math.atan2(-620+1296*u,335)]
 g.save();g.globalAlpha=A;g.beginPath();g.rect(-25,-42,1340,571);g.clip()
 let [x,y,ang]=at(h),jaw=.055+.49*(1-sm(-.19,.015,h))+.45*pulse(.13,.34,.5,.74,h)
 if(!front){
  const pt=(f,e=0)=>{let [x,y,a]=at(h-.156-f*1.13),W=(46+15*sin(4.1*f))*(1-f**2)+5;return [x-sin(a)*W*e,y+cos(a)*W*e]}
  let hull=path(62,f=>pt(f,1.26)).concat(path(62,f=>pt(1-f,-1.25)))
  shape(g,hull,'rgba(14,129,163,.62)','#53fbe9',2)
  for(let f of [.25,.61,.95]){
   let [X,B,v]=at(h-.156-f*1.13)
   g.save();g.translate(X,B);g.rotate(v)
   for(let k of [-1,1]){
    let p=[[0,0],[-54,k*56],[-150,k*(105+17*cos(t*8))],[-87,k*21]]
    shape(g,p,'#196b90',teal,2)
    for(let j=0;j<5;j++)line(g,[[0,0],[-69-15*j,k*(53+11*j+12*sin(t*6))]],'#9ae8df',1.4)
   }g.restore()
  }
  for(let i=31;i>=0;i--){
   let f=i/32,[X,B,v]=at(h-.156-f*1.13),w=1-.69*f
   if(B>740)continue
   g.save();g.translate(X,B);g.rotate(v);g.scale(w,w)
   shape(g,[[6,-9],[3,-49],[-22,-77-i%3*6],[-13,-32],[-14,-4]],'#50b7c7',dark,2)
   for(let k of [-1,1]){
    let pts=path(13,q=>[-27*q+17*q*q,k*q*(62+14*sin(f*5))])
    line(g,pts,dark,11);line(g,pts,'#8adcd5',7);line(g,pts,bone,2.6)
   }
   shape(g,[[-17,-8],[3,-16],[18,0],[0,14],[-17,9]],teal,dark,2)
   dot2(g,-2,0,5,'#ffffd0');g.restore()
  }
  glow(g,x,y,234,'26e8eb',.7)
 }
 g.translate(x,y);g.rotate(ang);g.translate(-91,0)
 const tooth=(x,y,l,i)=>{shape(g,[[x,y],[x+14,y],[x+4,y+l]],i%2?bone:'#b6faf3',dark,1.65)}
 if(!front){
  g.save();g.rotate(-jaw*.71)
  shape(g,[[-60,-5],[-63,-52],[-94,-97],[-40,-80],[-13,-81],[17,-69],[41,-82],[80,-61],[148,-49],[219,-19],[233,2],[157,-1],[62,-11],[14,22]],'#6bb4ba',dark,5)
  shape(g,[[-59,-53],[-90,-98],[-19,-70],[3,-82],[30,-63],[66,-71],[106,-51],[183,-35],[226,-4],[110,-23],[60,-16],[-6,-27]],bone,dark,3.5)
  shape(g,[[-34,-42],[3,-59],[32,-43],[11,-20],[-24,-20]],dark,dark,3)
  shape(g,[[54,-44],[88,-42],[120,-28],[50,-29]],'#22617b')
  shape(g,[[137,-32],[174,-28],[190,-16],[152,-21]],dark)
  for(let i=0;i<10;i++)tooth(41+18*i,-12+1.12*i,17+hash(i)*21,i)
  shape(g,[[-13,-3],[20,1],[37,21],[19,48],[-34,15]],bone)
  glow(g,1,-39,45,'00fafa',1);dot2(g,0,-39,14,'#16fbe1',9);star(g,0,-39,24,'ffffff',1)
  line(g,[[-50,-65],[13,-61],[63,-38]],'#092034',5)
  g.restore()
 }else{
  g.save();g.rotate(jaw)
  for(let i=0;i<10;i++)tooth(35+18*i,24-i*1.6,-14-hash(11*i)*16,i)
  shape(g,[[-22,5],[35,15],[110,19],[218,2],[200,19],[89,42],[18,49],[-38,24]],'#6abac1',dark,4)
  shape(g,[[-18,20],[54,22],[110,23],[209,6],[142,27],[39,42]],bone,dark,2)
  dot2(g,4,16,15,dark);dot2(g,4,16,9,teal);g.restore()
 }
 g.restore()
 if(front){pop(g,662,514,(h+.36)/.7,'66ffe0',56,1.35);pop(g,830,404,h/.57,'abfff6');pop(g,1075,523,(h-.92)/.72,'63dcff',50,1.3);pop(g,1010,520,(h-1.1)/.56,'b0fffb')}
}
function theft(g,b,front,hand){
 const {t,h}=b,a=pulse(.24,.7,1.53,1.98,h+.0),k=pulse(.22,.61,1.42+1.94,1.86+1.94,t)
 let r=47+80*sm(.36,1.79,t)-80*sm(.85,1.74,h),x=800-235*sin(sm(.54,1.94,t)*Math.PI)+22*sm(.4,1.94,t)+48*sm(.0,.65,h)-70*sm(.88,1.74,h)
 let y=158+37*sm(.37,1.1,t)+153*sm(1.11,1.94,t)**2-136*Math.max(0,sin(TAU*.5*sat(h/.65)))-190*sm(.79,1.74,h)
 if(!front){
  g.save()
  dot2(g,800,158,49,'#0b112a');glow(g,800,158,126,'85aaff',.22)
  stroke(g,circle(800,158,49),'a6e3ff',1.7,k)
  for(let j=0;j<23;j++){let v=j*2.4,d=44*hash(j);star(g,800+cos(v)*d,158+sin(v)*d,hash(j*4)*4,'f9faff',.84)}
  let pull=pulse(.36,.68,1.19,1.86,t)
  for(let i=0;i<3;i++)stroke(g,path(51,f=>[mix(hand[0],x,f),mix(hand[1],y,f)+sin(f*Math.PI)*(17*cos(f*11+t*8+i*2)-93)]),i?'86b6ff':'ffe397',2,pull*.74)
  glow(g,x,y,r*2.64,'a2ddff',.95);glow(g,x,y,r*1.64,'fff6ad',.75)
  g.save();g.translate(x,y);g.rotate(-.34+t*.68)
  let grad=g.createRadialGradient(-r*.2,-r*.5,0,0,0,r);grad.addColorStop(0,'#ffffef');grad.addColorStop(.7,'#ffedb9');grad.addColorStop(.94,'#e7b06e');grad.addColorStop(1,'#fff7bd')
  dot2(g,0,0,r,grad)
  for(let i=0;i<19;i++){
   let u=i*2.4,d=hash(i)*r*.83,rr=(.026+.136*hash(i*14))*r
   dot2(g,cos(u)*d,sin(u)*d,rr,rgb('b77854',k*.23),rr*.82);dot2(g,cos(u)*d+2,sin(u)*d+2,rr*.85,rgb('fff3c5',k*.45),rr*.66)
  }
  for(let j=0;j<3;j++){let u=t*2+j*2.095;stroke(g,circle(0,0,r*1.12,r*1.12,u,1.7),'ffd67b',2,k);star(g,r*1.12*cos(u),r*1.12*sin(u),12,'fffadc',k)}
  g.restore();g.restore()
 }else{
  for(let d of [h,h-.65]){
   pop(g,837,383,d/.62,'ffdf87',52,1.42)
   if(d>0&&d<.54)stroke(g,circle(841,Y,367*(1-(1-d/.54)**2),38*d/.54),'ffdd6a',4,1-d/.54)
  }
 }
}
export function wonders(g,b,front,hand){
 let {s,t,h,u,x,y,fx,hero,ghost}=b,{id,colors:[c,d,e]}=s
 if(id==='fossil')leviathan(g,b,front)
 if(id==='moon')theft(g,b,front,hand)
 if(id==='clock'&&!front){
  let z=pulse(-1.08,-.32,s.hold-.17,s.hold+.53,h)
  g.save();g.translate(679,318);g.scale(.4+.6*z,.4+.6*z);g.globalAlpha=z
  glow(g,0,0,296,c,.62);dot2(g,0,0,190,'#060e23ce')
  for(let r of [118,155,164,188])stroke(g,circle(0,0,r),r>160?e:c,2,.84)
  for(let j=0;j<60;j++){
   g.rotate(TAU/60);line(g,[[0,-160],[0,j%5?-173:-187]],rgb(e,j%5?.74:1),j%5?1.5:4)
   if(j%5===0)shape(g,[[0,-123],[5,-138],[0,-152],[-5,-138]],j%15?teal:bone)
  }
  for(let j of [0,1]){
   g.save();g.rotate((t-2.36*sm(.06,s.hold,h))*(j?.68:4.9))
   shape(g,[[0,35],[-8,-25],[0,j?-91:-134],[8,-25]],j?bone:teal);g.restore()
  }
  dot2(g,0,0,13,bone);star(g,0,0,27,'ffffff');g.restore()
 }
 if(!front)return
 g.save();g.globalCompositeOperation='lighter'
 function comet(a,end,p,arc,c,r=15){
  if(p<0||p>=1)return
  let pt=v=>[mix(a[0],end[0],v),mix(a[1],end[1],v)+sin(v*Math.PI)*arc]
  for(let j=1;j<30;j++){let f=j/30,l=pt(sat(p-f*.39));dot2(g,...l,r*(1-f)*.55,rgb(c,(1-f)*.32))}
  let [X,B]=pt(p);glow(g,X,B,r*3.6,c,1);dot2(g,X,B,r*.57,'#fff8d7');star(g,X,B,r*1.37,'fffcec')
 }
 if(id==='fossil'){
  comet(hand,[665,521],(t-.505)/.61,-72,c,18)
  for(let j=0;j<68;j++){
   let v=(t*1.52+hash(j*.21))%1,d=190*hash(j*11.2)-95
   let a=pulse(.53,1.12,1.56,2.39,t)*(1-v*v)
   if(a>0){
    let xx=669+1.2*d+11*sin(t*5+j),yy=527-95*v*hash(j)
    line(g,circle(xx,yy,2+hash(j*2)*5),rgb(c,a*.78),1.55)
    dot2(g,xx,yy-2,1.25,rgb('fff5c4',a))
   }
  }
 }
 if(id==='briar')for(let j=0;j<3;j++){
  let v=(h-.42-j*.435)/.6
  for(let k=0;k<3;k++)comet([fx+45*cos(j*4),Y-178],[hero,Y-129],v,-129+40*k,k==1?'96ff72':'fb3b76',k===1?17:11)
  pop(g,hero,Y-129,(v-1)*1.6,'81ef60',14,.5)
 }
 if(id==='rook'){
  let p=pulse(.84,.99,1.04,1.35,h)
  if(p)for(let i=0;i<3;i++)stroke(g,path(29,f=>[965-301*f,302+80*f+70*f*f+i*16]),i?d:e,5,p)
  pop(g,1044,412,(h-.32)/.5,c);pop(g,780,406,u/.61,c)
 }
 if(id==='toll')for(let j=0;j<3;j++){let p=(h-j*s.hold*.4)/.54;pop(g,fx,328,p,e,31,1.21)
  if(p>0&&p<1)stroke(g,circle(fx,335+145*p,55+201*p,9+24*p),c,3.9,1-p)}
 if(id==='ward'){
  comet([900,391],[446,404],(h+.14)/.54,-30,'ff5029',22)
  comet([446,404],[914,402],(h-.4)/.59,-47,c,24)
  pop(g,446,404,(h-.4)/.47,c);pop(g,920,405,(h-.99)/.54,e)
 }
 if(id==='nightsight')for(let j=0;j<3;j++){
  let q=h-.27-.48*j,a=t*1.44+j*TAU/3
  comet([hero+cos(a)*(88+j*21),Y-100-45*j],[870+j*39,Y-139],q/.56,-98+j*34,j%2?d:c)
  pop(g,870+j*39,Y-139,(q-.56)/.47,c,17,.77)
 }
 if(id==='echo'){
  for(let j=0;j<3;j++){
   let f=sm(-.51,.14*j,h),p=pulse(-.52,-.16,.39,.72,h),col=[c,e,'ffc457'][j],X=[368+62,482+62,HX+73][j],B=[251,341,415][j]
   let target=[915,390]
   let l=path(65,v=>[mix(X,target[0],v*f),mix(B,target[1],v*f)+sin(Math.PI*v*f)*(24*sin(14*v+t*13+j)+hash(Math.floor(t*24)+v)*13-65+j*47)])
   stroke(g,l,col,6,p);glow(g,X,B,79,col,p);star(g,X,B,40,col,p)
   pop(g,915,390,(h-j*.14)/.55,col,22,1.03)
  }
 }
 if(id==='clock'){
  stroke(g,path(35,f=>[mix(530,x,f),Y-104+sin(f*16+9*t)*15]),c,4,ghost);pop(g,1030,410,u/.55,c)
 }
 if(id==='fossil'||id==='clock'||id==='echo'){
  let k=pulse(0,.43,.67,1.39,t)
  glow(g,...hand,83,c,k);star(g,...hand,34,e,k)
  for(let r of [22,32])stroke(g,circle(...hand,r),c,1.7,k)
 }
 g.restore()
}
