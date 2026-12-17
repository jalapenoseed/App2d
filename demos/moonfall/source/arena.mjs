import {book,Y} from './score.mjs'
import {meta} from './meta.mjs'
export {book,Y}
export const CD=[6.4,7.6,4.8,5.6,4.3,4.1,4.8,4.9,4.6,4.6,5.8,6.1,.95,2.1,8]
export const clamp=(x,l=57,r=1223)=>Math.max(l,Math.min(r,x))
const sat=x=>clamp(x,0,1), lerp=(a,b,p)=>a+(b-a)*p,smooth=p=>(p=sat(p),p*p*(3-2*p))
const side=(a,b)=>a>b?1:-1
const enemies={
 swordsman:{life:75,speed:133,range:95,cool:1.24,wind:.53,damage:10,strike:.30},
 brute:{life:131,speed:79,range:133,cool:1.7,wind:.78,damage:17,strike:.52},
 centaur:{life:93,speed:101,range:736,cool:2.48,wind:.78,damage:10,strike:.444},
 king:{life:380,speed:130,range:645,cool:1.86,wind:.73,damage:13,strike:.444}
}
const waves=[
 [['swordsman',843,0],['brute',1105,0]],
 [['centaur',1090,0],['swordsman',798,0],['swordsman',88,2.9]],
 [['brute',88,0],['brute',1178,0],['centaur',1015,2.4]],
 [['centaur',92,0],['swordsman',1152,0],['swordsman',235,1.2],['brute',1190,3.8]],
 [['king',1060,0],['swordsman',84,3.7],['brute',1168,10]]
]
export const TITLES=['The first watch','Crossfire','Iron guard','Last light','The antler king']
export const notes=[
 'Catch a foe in the jaws of a fossil. The landing hits nearby enemies.',
 'Pull down the moon for two crushing impacts. Catch a group in the bounce.',
 'Strike three times. The last toll knocks enemies away.',
 'Root an enemy and steal health with three blooms.',
 'Vanish into a flock and strike from the other side.',
 'Drag a target toward you. Follow up with Bellfall.',
 'Conjure two doubles. Fire three beams at one target.',
 'Freeze nearby foes. Hit the ice with another spell to shatter it.',
 'Reflect bolts and block melee hits for two seconds.',
 'Rewind the enemy’s last two seconds of movement.',
 'Summon three lanterns that seek out enemies in turn.',
 'Draw enemies into a black star. The collapse launches them.',
 'Fire a fast orb. Hold F to keep casting.',
 'Stick an ember to a foe. It explodes after 1.5 seconds.',
 'Channel a bloom that restores 20 health.'
]
const cleanAudio={cue(){},cast(){}}
export class Arena{
 constructor({practice=false,audio=cleanAudio}={}){
  this.audio=audio;this.practice=practice;this.phase='ready';this.time=0;this.age=0;this.wave=0
  this.player={x:294,y:Y,face:1,vx:0,vy:0,hp:100,ifr:0,ward:0,dash:0,dashCD:0,blink:0,hit:0,land:0,move:0}
  this.mobs=[];this.fx=[];this.bolts=[];this.msgs=[];this.sparks=[];this.shadows=[];this.seq=0;this.pending=[];this.kills=0;this.lock=null
  this.cool=book.map(()=>0);this.wind=0;this.active=null;this.last=0;this.buffer=null;this.shake=0;this.paused=false;this.streak=0;this.combo=0;this.top=0;this.dmg=0;this.flash=0;this.info='';this.infoLeft=0;this.newWave(0)
 }
 newWave(n){
  this.wave=n;this.age=0;this.lock=null;this.bolts.length=0;this.combo=0;this.streak=0
  this.pending=(this.practice?[['swordsman',814,0],['centaur',1130,0]]:waves[n]).map(([type,x,d])=>({type,x,d}))
  if(n){this.phase='battle';this.heal(10);this.cool.fill(0);this.player.dashCD=0;this.player.ifr=1;this.audio.cue(n===4?'boss':'wave')}
  this.spawnDue()
 }
 spawnDue(){
  for(let i=this.pending.length-1;i>=0;i--){
   let {type,x,d}=this.pending[i];if(this.age<d)continue
   this.pending.splice(i,1);let p=this.player
   if(Math.abs(p.x-x)<225)x=p.x>640?88:1192
   if(this.mobs.some(m=>Math.abs(x-m.x)<110))x=clamp(x+150*side(640,x))
   const cfg=enemies[type],boss=type==='king',hp=this.practice?245:cfg.life
   this.mobs.push({type:boss?'centaur':type,cfg,boss,id:++this.seq,x,y:Y,hp,max:hp,face:side(p.x,x),vx:0,vy:0,move:0,root:0,stun:0,freeze:0,ifr:0,hit:0,flash:0,rot:0,attack:null,cd:1+this.mobs.length*.26,arrive:this.phase==='ready'?0:.78,trail:[],history:[],record:0,down:0})
   if(this.phase!=='ready')this.burst(x,Y-15,'95cdff',22,175)
  }
 }
 start(){if(this.phase==='ready')this.phase='battle'}
 get over(){return this.phase==='won'||this.phase==='lost'}
 get alive(){return this.mobs.filter(m=>m.hp>0)}
 nearest(x,active=true){
  let best=null,d=Infinity
  for(const m of this.mobs){if(m.hp<=0||active&&m.arrive>.33)continue
   const k=Math.abs(x-m.x);if(k<d){best=m;d=k}
  }
  return best
 }
 target(){return this.lock?.hp>0?this.lock:this.nearest(this.player.x)||this.nearest(this.player.x,false)}
 lockAt(x,y){
  let m=this.nearest(x,false)
  if(m&&Math.abs(m.x-x)<(m.type==='centaur'?102:75)&&y>m.y-228&&y<m.y+25){this.lock=m;this.burst(m.x,m.y-160,'ffe68c',6,65);return true}
  return false
 }
 cycle(){let a=this.alive;if(a.length)this.lock=a[(a.indexOf(this.target())+1)%a.length]}
 text(x,y,label,col='fff5d8',size=25){this.msgs.push({x,y,col,label,size,life:.88})}
 burst(x,y,color,n=13,s=120){for(let i=0;i<n;i++){let a=Math.random()*Math.PI*2,v=(.18+Math.random())*s,life=.27+Math.random()*.38;this.sparks.push({x,y,vx:Math.cos(a)*v,vy:Math.sin(a)*v-55,life,max:life,color,size:1+Math.random()*3})}}
 hint(msg){this.info=msg;this.infoLeft=1}
 jump(){
  let p=this.player;if(this.paused||this.over||p.y<Y-1||p.dash>0)return
  this.start();p.vy=-706;p.land=0;this.audio.cue('jump');this.burst(p.x,p.y,'b9d8d9',9,83)
 }
 dash(axis){
  let p=this.player;if(this.paused||this.over||p.dashCD>0)return
  this.start();p.dash=.213;p.dashCD=1.23;p.ifr=.34;p.face=axis?Math.sign(axis):p.face;p.vy=0
  this.audio.cue('dash');this.burst(p.x,p.y-66,'6bdffa',12,132)
 }
 cast(index,queue=true){
  if(this.over||this.paused||!book[index])return false
  let s=book[index],p=this.player,m=this.target()
  if(this.cool[index]>.04){if(queue)this.hint(s.name+'  •  '+this.cool[index].toFixed(1)+'s');return false}
  if(this.wind>0){if(queue){this.buffer=index;this.hint('Next  ·  '+s.name)}return false}
  if(!m&&![8,10,14].includes(index)){if(queue)this.hint('Waiting for the next wave');return false}
  this.start();this.infoLeft=0;this.buffer=null
  let dir=m?side(m.x,p.x):p.face;if(!p.dash)p.face=dir
  const a={s,t:0,x:m?.x??p.x,y:m?.y??Y,hx:p.x,hy:p.y,dir,hand:[p.x,p.y-74],origin:[p.x,p.y],projectile:null,impact:s.impact,release:s.release,point:null,moon:[800,158],enemies:this.alive,victim:m,fired:false,life:s.dur,seq:0,anchor:null}
  this.fx.push(a);this.active=a;this.wind=s.cast+.045;this.last=index
  this.cool[index]=this.practice?Math.max(s.cast+.1,Math.min(s.dur*.62,1.66)):CD[index]
  this.audio.cast(s);return true
 }
 heal(amount){
  let p=this.player,g=Math.min(amount,100-p.hp)
  if(g>0){p.hp+=g;this.text(p.x,p.y-163,'+'+g,'95ffbc');this.burst(p.x,p.y-56,'91ffb4',18,134)}
 }
 strike(m,dmg,stun=0,kick=0,launch=0,color='ffde91',kind=''){
  if(!m||m.hp<=0)return
  let extra=0
  if(m.freeze>0&&kind!=='frost'){m.freeze=0;for(const z of this.fx)if(z.s.id==='frost'&&z.t>=z.impact&&z.t<z.release&&!this.mobs.some(v=>v.freeze>0&&Math.abs(v.x-z.x)<175))z.shattered=z.t;extra=20;this.burst(m.x,m.y-75,'8aecff',24,240);this.text(m.x,m.y-198,'SHATTER','a7edff',20)}
  if(m.root>0&&kind==='moon'){extra+=15;this.text(m.x,m.y-188,'CRUSH','ffbd81',20)}
  let n=dmg+extra
  this.dmg+=Math.min(n,m.hp);m.hp=Math.max(0,m.hp-n);m.hit=.21;m.flash=.14
  if(stun>.15||extra)m.attack=null
  m.stun=Math.max(m.stun,(m.boss?.72:1)*stun)
  if(kick)m.vx=kick*(m.boss?.62:1);if(launch)m.vy=-launch*(m.boss?.7:1)
  this.shake=Math.max(this.shake,Math.min(9,n*.19))
  this.burst(m.x,m.y-75,color,Math.min(30,8+Math.floor(n/3)),140+n*2)
  this.text(m.x+Math.random()*44-22,m.y-(m.boss?199:137),String(n),extra?'9cffff':'fff4d6',n>=30?34:25)
  this.combo=this.streak>0?this.combo+1:1;this.streak=2.45;this.top=Math.max(this.top,this.combo)
  if(!m.hp){
   m.down=.54;m.attack=null;this.kills++;this.burst(m.x,m.y-66,'ffd298',36,255)
   this.audio.cue('down');if(this.lock===m)this.lock=null
   if(this.practice)this.pending.push({type:['brute','centaur','swordsman'][this.kills%3],d:this.age+1.2,x:this.player.x<620?1100:164})
  }else this.audio.cue('hit')
 }
 hurt(n,dir){
  const p=this.player;if(p.ifr>0||p.blink>0||this.over)return
  if(p.ward>0||this.practice){
   if(p.ward>0){this.text(p.x,p.y-172,'BLOCK','ffeca3',20);this.audio.cue('reflect')}
   p.ifr=.19;return
  }
  p.hp=Math.max(0,p.hp-n);p.hit=.22;p.ifr=.76;p.vx=dir*347;this.flash=.24;this.shake=7
  this.text(p.x,p.y-172,'−'+n,'ff9479');this.burst(p.x,p.y-107,'ff755e',18,110);this.audio.cue('hurt')
  if(!p.hp){this.phase='lost';this.audio.cue('lose')}
 }
 area(x,radius,fn){for(const m of this.mobs)if(m.hp>0&&Math.abs(m.x-x)<=radius)fn(m)}
 shadow(who,col){this.shadows.push({x:who.x,y:who.y,face:who.face,color:col,life:.24,key:who.type?who.type+'-walk':'hero-dash',n:who.move})}
 stepCast(a,dt){
  let s=a.s,p=this.player,m=a.victim,id=s.id,t=a.t+=dt,I=a.impact,E=a.release,h=t-I,u=t-E,dir=a.dir,co=s.colors[0]
  const due=(at)=>t>=at&&t-dt<at+1e-8&&!a['at'+at]&&(a['at'+at]=true)
  const hit=(v,n,stun=.2,kick=0,up=0)=>this.strike(v,n,stun,kick,up,co,id)
  let live=m?.hp>0
  a.hx=p.x;a.hy=p.y
  const grip=meta['hero-cast'].hand[Math.min(18,Math.round(t/s.cast*18))]
  a.hand=[p.x+dir*grip[0]*1.84,p.y-grip[1]*1.84]
  if(live&&(t<=I+dt||['briar','undertow','rook','echo','nightsight'].includes(id))){
   a.x=m.x;a.y=['fossil','moon','frost','clock','toll','eclipse'].includes(id)?Y:m.y
  }
  if(!a.fired&&t>=s.cast){
   a.fired=true
   if(id==='energy'||id==='sticky'){
    a.origin=[...a.hand];a.projectile=[...a.hand];a.impact=a.release=9;a.life=10
   }
   if(id==='ward')p.ward=2.17
   if(id==='heal'){this.heal(20);this.burst(p.x,p.y-61,co,20,128)}
   if(id==='rook'){p.blink=.77;p.ifr=.93;a.origin=[p.x,p.y];this.shadow(p,co)}
  }
  if(id==='energy'||id==='sticky'){
   if(a.projectile){
    let q=a.projectile,goal=live?[m.x,m.y-72]:[q[0]+dir*600,q[1]]
    let dx=goal[0]-q[0],dy=goal[1]-q[1],L=Math.hypot(dx,dy)||1,step=dt*1480
    q[0]+=dx/L*Math.min(step,L);q[1]+=dy/L*Math.min(step,L)
    let v=this.alive.find(v=>Math.abs(v.x-q[0])<42&&Math.abs(v.y-72-q[1])<85)
    if(v||q[0]<-15||q[0]>1295||t>s.cast+1){
     a.victim=v;a.point=[...q];a.projectile=null;a.impact=t;a.release=t+(id==='sticky'&&v?1.5:0);a.life=a.release+.61
     if(id==='energy')hit(v,17,0,dir*104)
     else if(v)this.burst(v.x,v.y-70,co,9)
    }
   }else if(id==='sticky'&&a.point){
    if(t<a.release&&live)a.point=[m.x,m.y-75]
    if(due(a.release)&&m)this.area(a.point[0],181,v=>hit(v,49,.48,side(v.x,a.point[0]-dir*15)*348,393))
   }
   return
  }
  if(id==='fossil'){
   if(due(I)){
    a.catchX=a.x
    if(live){a.catchY=m.y;m.vy=m.vx=0;m.rot=0;m.control=a;hit(m,40,1.15)}
   }
   if(h>=0&&h<1.1&&live&&m.control===a){
    let v=sat((h-.21)/.89);m.x=clamp(a.catchX+dir*(48*smooth(h/.32)+87*v));m.y=lerp(a.catchY??Y,Y,v)-59*smooth(h/.24)*(1-v)-118*4*v*(1-v)
    m.rot=dir*(.28*(1-v)+Math.PI*2*v)
   }
   if(due(I+1.10)){
    if(m?.control===a){m.control=null;m.rot=0;m.y=Y}
    this.area(m?.x??a.x,175,v=>hit(v,26,.37,dir*174));this.shake=8
   }
  }else if(id==='moon'){
   for(let j=0;j<2;j++)if(due(I+.65*j)){
    this.area(a.x,224,v=>hit(v,j?40:34,.65,dir*(j?488:83),j?493:298));this.shake=9
   }
  }else if(id==='toll'){
   for(let j=0;j<3;j++)if(due(I+.604*j)){
    this.area(a.x,135,v=>hit(v,j===2?31:15,.63,j===2?586*dir:0,j===2?390:0));this.shake=j===2?7:3.7
   }
  }else if(id==='briar'){
   if(due(I)&&live){m.root=s.hold;m.vx=0;hit(m,7,.19)}
   for(let i=0;i<3;i++){
    let at=I+.42+i*.435
    if(due(at)&&live){hit(m,11);a['sap'+i]=true}
    if(due(at+.6)&&a['sap'+i])this.heal(6)
   }
  }else if(id==='rook'){
   if(due(I)){
    let dest=a.x+dir*106;if(dest<60||dest>1220)dest=a.x-dir*111
    this.shadow(p,co);p.x=clamp(dest);p.face=side(a.x,p.x);p.y=Y;p.vy=0;p.vx=0;this.burst(p.x,p.y-99,co,24)
    hit(m,19,.88)
   }
   if(due(E))this.area(a.x,172,v=>hit(v,35,.42,side(v.x,p.x)*409,280))
  }else if(id==='undertow'){
   if(due(I)&&live){a.catchX=m.x;a.dest=clamp(p.x+dir*115);m.rot=0;m.control=a;m.vx=m.vy=0;hit(m,15,1.68)}
   if(live&&m.control===a&&h>=0&&u<0){m.x=lerp(a.catchX,a.dest,smooth((h-.18)/1.16));m.y=Y-17*Math.sin(Math.PI*sat(h/s.hold));this.shake=Math.max(1.1,this.shake)}
   if(due(E)){if(m?.control===a){m.control=null;m.y=Y}hit(m,22,.55)}
  }else if(id==='echo'){
   for(let j=0;j<3;j++)if(due(I+.14*j)){
    for(let v of this.alive)if(v===m||((v.x-p.x)*(v.x-a.x)<0))hit(v,v===m?21:10,.23,j===2?dir*281:0)
   }
  }else if(id==='frost'){
   if(due(I))this.area(a.x,149,v=>{hit(v,12,1.03);v.freeze=s.hold+.09;v.vx=0})
   if(due(E))this.area(a.x,195,v=>{if(v.freeze>0){v.freeze=0;hit(v,34,.4,dir*321,410)}})
  }else if(id==='clock'){
   if(due(I)&&live){a.trace=m.history.slice().reverse();m.rot=0;m.control=a;m.vx=m.vy=0;hit(m,11,1.3)}
   if(h>=0&&u<0&&live&&m.control===a&&a.trace?.length){
    const q=smooth(h/s.hold),f=q*(a.trace.length-1),l=a.trace[Math.floor(f)],r=a.trace[Math.ceil(f)]
    if(Math.floor(h*17)!==Math.floor((h-dt)*17))this.shadow(m,co)
    m.x=lerp(l[0],r[0],f%1);m.y=lerp(l[1],r[1],f%1)
   }
   if(due(E)){if(m?.control===a)m.control=null;hit(m,26,.87)}
  }else if(id==='nightsight'){
   for(let j=0;j<3;j++)if(due(I+.27+j*.48)){
    let v=live?m:this.nearest(p.x,false);if(!v)continue
    let ang=t*1.44+j*2.0944
    this.bolts.push({friendly:true,target:v,x:p.x+Math.cos(ang)*(62+j*14),y:p.y-57-j*32,damage:23,color:'ffcc5e',speed:Math.max(520,Math.abs(v.x-p.x)/.55),time:0})
   }
  }else if(id==='eclipse'){
   if(h>=-.25&&u<0)this.area(a.x,418,v=>{
    if(v.control)return
    v.attack=null;v.stun=.22;v.x=lerp(v.x,a.x,1-Math.exp(-dt*4));v.y=lerp(v.y,Y-75+12*Math.sin(t*8+v.id),1-Math.exp(-dt*6));v.vy=v.vx=0;v.rot=-.19*dir
   })
   if(due(E+.06)){this.area(a.x,245,v=>{v.rot=0;hit(v,53,.42,side(v.x,a.x-1)*522,358)});this.shake=9}
  }
 }


 stepMob(m,dt){
  let p=this.player,c=m.cfg,dx=p.x-m.x,l=Math.abs(dx),dir=side(p.x,m.x)
  for(let n of ['root','freeze','stun','hit','cd','arrive','flash'])m[n]=Math.max(0,m[n]-dt)
  if(m.hp<=0){m.down-=dt;return}
  m.record-=dt;if(m.record<=0){m.record=.04;m.history.push([m.x,m.y]);if(m.history.length>51)m.history.shift()}
  if(m.control||m.arrive>0)return
  m.x=clamp(m.x+m.vx*dt);m.vx*=Math.exp(-5*dt)
  m.vy+=1540*dt;m.y+=m.vy*dt;if(m.y>=Y){m.y=Y;m.vy=0}
  if(m.stun>0||m.freeze>0||m.y<Y-8)return
  m.rot=0; if(m.attack){
   let a=m.attack;a.t+=dt
   if(a.t>=a.wind&&!a.done){
    a.done=true
    if(m.type==='centaur'&&!a.close){
     const x=m.x+a.dir*58,y=m.y-(m.boss?112:80),dist=Math.max(.01,Math.hypot(p.x-x,p.y-63-y)),ang=Math.atan2(p.y-63-y,p.x-x)
     for(let angle of m.boss?[ang-.16,ang,ang+.16]:[ang]){
      let speed=m.boss?425:352
      this.bolts.push({x,y,vx:Math.cos(angle)*speed,vy:Math.sin(angle)*speed,owner:m,color:m.boss?'ff586c':'ff935b',time:0,damage:c.damage})
     }
     this.audio.cue('bolt')
    }else{
     let reach=a.reach,impactX=clamp(m.x+a.dir*reach*.78,8,1272)
     this.burst(impactX,Y-20,'ff9e5c',15,151)
     if(m.type==='brute'||m.boss)this.shake=5
     if((p.x-m.x)*a.dir>=-30&&l<=reach&&p.y>Y-(m.type==='brute'?53:100)){
      if(p.ward>0)this.strike(m,18,.6,-dir*199,110,'ffd868')
      this.hurt(c.damage,a.dir)
     }
    }
   }
   if(a.t>=a.wind+a.recover)m.attack=null
   return
  }
  m.face=dir
  let ranged=m.type==='centaur',ready=ranged?l<c.range:l<c.range-14
  if(ready&&m.cd<=0&&p.blink<=0){
   let close=ranged&&l<145
   m.attack={t:0,dir,wind:(m.boss&&m.hp<m.max*.5?.58:c.wind),reach:close?174:c.range,close,done:false,recover:m.type==='brute'?.55:.35}
   m.cd=(m.boss&&m.hp<m.max*.5?1.45:c.cool)+c.wind;return
  }
  if(m.root>0)return
  let running=!ready||l>(ranged?513:c.range*.76)
  let v=running?dir:ranged&&l<310?-dir:0
  if(v&&p.blink<=0){
   const old=m.x;m.x=clamp(m.x+v*c.speed*dt);m.move+=Math.abs(m.x-old)/137
  }
 }
 tick(dt,axis=0){
  if(this.paused||this.over)return
  this.time+=dt;if(this.phase==='ready'&&axis===0)return
  this.start();this.age+=dt;this.shake=Math.max(0,this.shake-dt*31);this.flash=Math.max(0,this.flash-dt);this.streak=Math.max(0,this.streak-dt);this.infoLeft-=dt
  let p=this.player
  for(let n of ['ifr','ward','dash','dashCD','blink','hit','land'])p[n]=Math.max(0,p[n]-dt)
  this.cool=this.cool.map(v=>Math.max(0,v-dt));this.wind=Math.max(0,this.wind-dt)
  if(this.buffer!=null&&this.wind<=0){let index=this.buffer;this.buffer=null;this.cast(index)}
  if(p.dash>0){
   if(Math.floor(this.time*27)!==Math.floor((this.time-dt)*27))this.shadow(p,'7de4ff')
   p.x=clamp(p.x+p.face*1030*dt)
  }else{
   let speed=305*(this.wind>0?.71:1)
   if(axis){if(this.wind<=0)p.face=axis;p.move+=dt*.98}
   else if(this.wind>0&&this.active)p.face=this.active.dir
   p.x=clamp(p.x+(axis*speed+p.vx)*dt)
   p.vx*=Math.exp(-6*dt)
   p.vy+=1660*dt;p.y+=p.vy*dt
   if(p.y>=Y){if(p.vy>390){p.land=.14;this.burst(p.x,Y,'b7bdc5',5,67)}p.y=Y;p.vy=0}
  }
  p.walk=axis!==0
  this.spawnDue()
  for(let a of this.fx)this.stepCast(a,dt)
  this.fx=this.fx.filter(a=>a.t<a.life)
  for(let m of this.mobs)this.stepMob(m,dt)
  this.mobs=this.mobs.filter(m=>m.hp>0||m.down>0)
  for(let i=0;i<this.mobs.length;i++)for(let j=0;j<i;j++){
   let a=this.mobs[i],b=this.mobs[j];if(a.hp<=0||b.hp<=0||a.control||b.control||a.stun||b.stun)continue
   let d=Math.abs(a.x-b.x),gap=(a.type==='centaur'||b.type==='centaur'?123:85)
   if(d<gap){let dd=side(a.x,b.x)*Math.min((gap-d)*.55,140*dt);if(!a.root)a.x=clamp(a.x+dd);if(!b.root)b.x=clamp(b.x-dd)}
  }
  for(let b of this.bolts){
   b.time+=dt
   if(b.friendly){
    let v=b.target?.hp>0?b.target:this.nearest(b.x,false)
    if(!v){b.dead=true;continue}
    b.target=v;let dx=v.x-b.x,dy=v.y-78-b.y,l=Math.hypot(dx,dy)||.001
    b.vx=dx/l*b.speed;b.vy=dy/l*b.speed
    if(l<29){this.strike(v,b.damage,.24,side(v.x,p.x)*113,0,b.color);b.dead=true}
   }else{
    let range=Math.hypot(p.x-b.x,p.y-72-b.y)
    if(p.ward>0&&range<107){
     b.friendly=true;b.target=b.owner;b.speed=710;b.damage=36;b.color='ffde73';this.burst(b.x,b.y,b.color,21,227)
     this.audio.cue('reflect');this.text(p.x,p.y-184,'RETURN','ffdf89',18)
    }else if(range<47&&Math.abs(b.x-p.x)<34){
     this.hurt(b.damage,Math.sign(b.vx));b.dead=true
    }
   }
   b.x+=dt*b.vx;b.y+=dt*b.vy
  }
  this.bolts=this.bolts.filter(b=>!b.dead&&b.x>0&&b.x<1280&&b.y<Y+12&&b.time<4.3)
  for(let d of this.sparks){d.x+=d.vx*dt;d.y+=d.vy*dt;d.vy+=470*dt;d.vx*=Math.exp(-1.5*dt)}
  for(let name of ['msgs','sparks','shadows'])this[name]=this[name].filter(v=>(v.life-=dt)>0)
  if(!this.practice&&this.phase==='battle'&&!this.alive.length&&!this.pending.length){
   this.phase='between';this.wait=2.5;this.bolts=[];this.buffer=null;this.infoLeft=0
  }
  if(this.phase==='between'&&(this.wait-=dt)<=0){
   if(this.wave===4){this.phase='won';this.audio.cue('win')}
   else{this.fx=[];this.active=null;this.wind=0;this.newWave(this.wave+1)}
  }
 }
}
