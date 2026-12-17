import {createFX} from './livefx.mjs'
import {meta as base} from './meta.mjs'
import {Y,clamp,book} from './arena.mjs'
import {sin,cos,TAU,sm,mix,hash,dot2,glow,stroke,star,rgb,fill,line} from './engine/core.mjs'
const path=(n,f)=>Array.from({length:n+1},(_,i)=>f(i/n,i))
const sat=x=>clamp(x,0,1),kHero=.466
function text(g,s,x,y,size,c,face='sans-serif'){
 g.save();g.textAlign='center';g.font='bold '+size+'px '+face;g.fillStyle='#'+c;g.lineWidth=3
 g.strokeStyle='#0a1323cf';g.strokeText(s,x,y);g.fillText(s,x,y);g.restore()
}
function drawRelic(g,x,dir,t,heat){
 let c=heat?'ff9970':'6ce7de'
 g.save();g.translate(x,Y);g.scale(dir,1)
 const stone=(a,c)=>{fill(g,a,c);line(g,a,'#101526',2,true)}
 glow(g,1,-22,111,c,.14,.77)
 stone([[-28,3],[-23,-47],[-16,-62],[-14,-121],[0,-143],[12,-121],[16,-63],[25,-39],[28,3]],'#263b50')
 stone([[-19,-116],[-7,-137],[-7,-36],[-31,-15],[-22,-72]],'#162b41')
 stone([[0,-136],[13,-118],[17,-59],[25,-38],[2,-48]],'#344c5e')
 for(let [b,w] of [[-13,35],[-27,31],[-53,23],[-114,19]]){
  stone([[-w,b+10],[-w,b],[w,b],[w+2,b+10]],'#334457')
  line(g,[[-w,b],[w,b]],'#ac874a',2)
 }
 line(g,[[0,-98],[6,-87],[0,-74],[-6,-87],[0,-98]],rgb(c,.5),2)
 let cy=-155+3*sin(t*2+dir)
 for(let side of [-1,1])stone([[-3,-119],[side*22,-131],[side*23,-161],[side*13,-136],[0,-130]],'#907446')
 fill(g,[[0,cy-31],[12,cy],[-1,cy+23],[-12,cy]],'#144b68')
 fill(g,[[0,cy-31],[12,cy],[-1,cy+17],[4,cy]],rgb(c,.94))
 fill(g,[[0,cy-31],[4,cy],[-12,cy]],rgb(c,.67))
 line(g,[[0,cy-31],[12,cy],[-1,cy+23],[-12,cy],[0,cy-31]],'#f7df9a',1)
 g.globalCompositeOperation='lighter'
 glow(g,0,cy,78,c,.62+.13*sin(t*3));star(g,0,cy,11,'fcffe9')
 for(let i=0;i<16;i++){let f=(hash(i)+t*.34)%1;dot2(g,33*sin(i+f*2),cy+15-f*69,1.6,rgb(c,1-f))}
 g.restore()
}
function antlers(g,x,y,t){
 g.save();g.translate(x,y);g.rotate(.04*sin(t*3))
 for(let d of [-1,1]){
  g.save();g.scale(d,1)
  for(let [v,w] of [[[[0,8],[22,-4],[46,-12],[61,-32],[70,-62]],5],[[[23,-4],[35,-23],[31,-45]],4],[[[56,-27],[81,-31],[88,-48]],3],[[[41,-11],[52,-35],[50,-53]],3]]){
   line(g,v,'#26172b',w+4);line(g,v,'#eead53',w);line(g,v,'#fff5b2',w*.36)
   let a=v.at(-1);glow(g,...a,25,'ff7c3e',.6);star(g,...a,5,'ffeaba')
  }
  g.restore()
 }
 fill(g,[[-30,3],[-38,-20],[-17,-8],[0,-34],[17,-8],[38,-20],[30,3]],'#f7c568')
 dot2(g,0,-9,8,'#bb3c42');glow(g,0,-10,28,'ff574b',.8);g.restore()
}
export function field(create,art,motion){
 const meta={...base,...motion},fx=createFX(create,art,meta)
 function actor(g,key,j,x,y,k,dir,alpha=1,tilt=0,add=false){
  let m=meta[key];if(!m||!art[key]||alpha<.01)return
  let {w,h,n,cols}=m,f=clamp(Math.floor(j),0,n-1)
  g.save();g.translate(x,y-70);g.rotate(tilt);g.translate(0,70);g.scale(k*dir,k);g.globalAlpha=sat(alpha)
  if(add)g.globalCompositeOperation='lighter'
  g.drawImage(art[key],f%cols*w,Math.floor(f/cols)*h,w,h,-m.x,-m.y,w,h);g.restore()
 }
 function hero(g,b){
  let p=b.player,a=b.active,t=b.time,k='idle',f=(t*10)%24
  let cast=a&&a.t<a.s.cast+.21
  if(p.dash>0){k='dash';f=(1-p.dash/.213)*8.99}
  else if(cast){k=a.s.id==='heal'?'heal':'cast';let dt=a.t-a.s.cast
   if(dt>0){k='recover'+k;f=dt*30}else f=(meta['hero-'+k].n-1)*a.t/a.s.cast}
  else if(p.hit>0){k='hit';f=(1-p.hit/.22)*10}
  else if(p.y<Y-2){k=p.vy<0?'jump':'fall';f=k==='jump'?sat(1+p.vy/706)*11:sat(p.vy/710)*7}
  else if(p.walk){k='run';f=(p.move*27.7)%20}
  else if(p.land>0){k='land';f=(1-p.land/.14)*6}
  let alpha=p.blink>0?.15:p.ifr>0&&p.hit>0?.7:1
  if(p.ward>0)glow(g,p.x,p.y-74,159,'ffc256',.27)
  actor(g,'hero-'+k,f,p.x,p.y+2,kHero,p.face,alpha)
  if(p.hit>0)actor(g,'hero-'+k,f,p.x,p.y+2,kHero,p.face,p.hit*2,0,true)
  if(b.wind>0&&a){
   let w=80,q=sat(a.t/a.s.cast)
   g.fillStyle='#050b18';g.fillRect(p.x-41,p.y-181,82,6);g.fillStyle='#'+a.s.colors[0];g.fillRect(p.x-40,p.y-180,w*q,4);glow(g,p.x-40+w*q,p.y-178,11,a.s.colors[0],1)
  }
 }
 function mob(g,b,m){
  const t=b.time,k=m.boss?.505:m.type==='centaur'?.379:.40
  let key=m.type+'-idle',f=(t*12)%24
  const a=m.attack
  if(m.hit>0||m.hp<=0){key=m.type+'-hit';f=m.hp<=0?7:(1-m.hit/.21)*11}
  else if(a){
   key=m.type+'-attack'
   let s=m.cfg.strike;f=(a.done?s+(1-s)*(a.t-a.wind)/a.recover:s*a.t/a.wind)*17
  }else if(m.move>0&&!m.stun&&!m.root&&Math.abs(m.x-b.player.x)>(m.type==='centaur'?490:m.cfg.range*.76)){key=m.type+'-walk';f=(m.move*24)%24}
  let x=m.x,y=m.y+3,fall=m.hp<=0?(1-m.down/.54):0,amp=1-sm(.23,.93,fall)
  if(m.arrive>0){
   let p=m.arrive/.78
   glow(g,x,Y-67,74,'6ba9ff',p,2.6)
   stroke(g,path(42,q=>[x+66*sin(q*TAU),Y-90+99*cos(q*TAU)]),'62dfff',2,p)
   amp*=1-p
  }
  if(m.boss)glow(g,x,y-115,190,'ed4760',.45)
  if(m.freeze>0)glow(g,x,y-84,125,'61d9ff',.65)
  actor(g,key,f,x,y+58*fall,k,-m.face,amp,m.rot-m.face*fall*1.57)
  if(m.flash>0||m.freeze>0)actor(g,key,f,x,y+58*fall,k,-m.face,amp*(m.freeze?.34:m.flash*3.44),m.rot-m.face*fall*1.57,true)
  if(m.boss&&m.hp>0)antlers(g,x+18*m.face,y-197,t)
  if(!m.hp)return
  let r=m.boss?83:m.type==='centaur'?51:39,yy=Math.max(108,m.y-(m.boss?274:m.type==='centaur'?193:170))
  g.save()
  g.fillStyle='#080e19';g.fillRect(x-r-2,yy-2,r*2+4,9)
  g.fillStyle='#57283b';g.fillRect(x-r,yy,r*2,5)
  g.fillStyle=m.freeze?'#8bf8ff':m.boss?'#ffb063':'#ff8075';g.fillRect(x-r,yy,r*2*m.hp/m.max,5)
  if(b.target()===m){
   let y0=yy-7+sin(5*t)*2
   fill(g,[[x-8,y0-10],[x,y0-6],[x+8,y0-10],[x,y0]],'#ffe2a5');glow(g,x,y0,17,'ffbd5a',.69)
   if(b.lock===m)line(g,[[x-10,y0-16],[x,y0-12],[x+10,y0-16]],'#fff1c7',2)
  }
  if(a&&!a.done){
   let v=a.t/a.wind
   if(m.type==='centaur'&&!a.close){
    let dx=m.x+a.dir*84,dy=m.y-(m.boss?112:80)
    glow(g,dx,dy,42,'ff5841',v);star(g,dx,dy,26*v,'ffbf95')
   }
   let xi=clamp(x+a.dir*22,11,1270),end=clamp(x+a.dir*a.reach,11,1270)
   if(m.type!=='centaur'||a.close){
    glow(g,(xi+end)*.5,Y-2,Math.abs(end-xi),'ff4827',.37+.28*v,.18)
    line(g,[[xi,Y-2],[end,Y-2]],'#fd7c67aa',3)
    line(g,[[xi,Y-2],[mix(xi,end,v),Y-2]],'#ffe3ac',4)
   }
   let q=x-m.face*(r+18)
   dot2(g,q,yy,13,'#5c211f');text(g,'!',q,yy+7,20,'ffbd79')
  }
  g.restore()
 }
 return function paint(g,b,reduce=false){
  let t=b.time,p=b.player,shake=reduce?0:b.shake
  g.save();g.lineCap='round';g.lineJoin='round'
  if(shake){g.translate(640+cos(t*140)*shake*.68,Y*.5+sin(t*151)*shake*.54);g.scale(1+shake*.0025,1+shake*.0032);g.translate(-640,-Y*.5)}
  g.drawImage(art.night,0,0)
  if(b.wave===1||b.wave===3||b.wave===4){
   g.globalAlpha=sm(0,1,b.age)*(b.wave===4?.88:.58)
   g.drawImage(art.dusk,0,0);g.globalAlpha=1
  }
  g.fillStyle='#04132a1e';g.fillRect(0,0,1280,560)
  for(let j=0;j<16;j++){
   let v=hash(24*j),x=120+((v*1200+t*(3+j*.21))%1150)
   star(g,x,87+119*hash(j+14),1+hash(j)*3.3,'fff4ce',.3+.3*cos(t*2+j))
  }
  for(let j=0;j<75;j++){
   let q=(hash(j+22)+t*(.054+hash(j*11)*.039))%1
   let x=hash(j*8+55)*1310+23*sin(j+t*.64)+26*q,y=Y-274*q
   let amp=sin(Math.PI*q)*(.47+.42*cos(t*2+j))
   let c=j%4?'ffd775':'65ffe1'
   if(j%3===0)glow(g,x,y,13,c,amp*.63)
   dot2(g,x,y,1.1+1.4*hash(j),rgb(c,amp))
  }
  drawRelic(g,38,1,t,b.wave===4);drawRelic(g,1242,-1,t+.48,b.wave===4)
  for(let m of [p,...b.mobs])glow(g,m.x,Y,103,'000418',.93*sat(1+(m.y-Y)/241),.146)
  for(let a of b.fx)fx(g,a,false)
  for(let sh of b.shadows)actor(g,sh.key,sh.n%9,sh.x,sh.y,sh.key==='hero-dash'?kHero:.4,sh.key==='hero-dash'?sh.face:-sh.face,sh.life*1.5,0,true)
  for(let m of b.mobs)mob(g,b,m)
  hero(g,b)
  for(let a of b.fx)fx(g,a,true)
  for(let d of b.bolts){
   let c=d.color
   g.save();g.translate(d.x,d.y);g.rotate(Math.atan2(d.vy,d.vx));g.globalCompositeOperation='lighter'
   for(let j=0;j<9;j++)dot2(g,-j*6,3*sin(j+t*16),12-j,rgb(c,.53-j*.05))
   glow(g,0,0,57,c,1);star(g,0,0,18,'fff6d4');g.restore()
  }
  for(let q of b.sparks){
   let f=q.life/q.max
   line(g,[[q.x,q.y],[q.x-q.vx*.038,q.y-q.vy*.025]],rgb(q.color,f),q.size*f)
  }
  for(let m of b.msgs){
   let v=m.life/.88;g.globalAlpha=sat(v*2)
   text(g,m.label,clamp(m.x,68,1212),Math.max(106,m.y-70*(1-v)),m.size,m.col,'Georgia')
  }
  if(b.flash>0&&!reduce){g.globalAlpha=b.flash*.81;g.fillStyle='#ff1c30';g.fillRect(0,0,1280,560)}
  g.restore()
 }
}
