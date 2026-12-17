import {sequence} from './engine/spells.mjs'
import {sm,mix,pulse,sat,sin,cos,TAU,max,min} from './engine/core.mjs'
// The first 12 spells are proposals. C, V and R match the live selectors.
const list=[
 ['fossil','Fossil Tide','A fossil tears through the ground, catches its prey and flings it skyward.','Launch','undertow',.62,1.68,1.65,4.33,'71f6e0 347de4 fff1af','brute'],
 ['moon','Moon Thief','Pull the moon out of the sky. Strike once, then catch them on the bounce.','Gravity','eclipse',.65,1.94,1.11,4.13,'ffe89c 81caff fffff0','centaur'],
 ['toll','Bellfall','Drop a bronze bell on a charging foe. The third toll sends them flying.','Stagger','toll',.52,.99,1.51,3.44,'ffd06a cc632b fff4c1','brute'],
 ['briar','Rose Tithe','Barbed roses take root. Each bloom carries stolen life back to you.','Life drain','briar',.45,.91,1.74,3.56,'ff4875 82ee71 ffd18c','swordsman'],
 ['rook','Crowstep','Scatter into a flock and slip behind your target for a surprise strike.','Flank','rook',.48,1.08,1.02,3.10,'c9afff 9956f5 ff789a','centaur'],
 ['undertow','Abyssal Haul','Coils tether the target and drag it into close range.','Pull','undertow',.48,1.06,1.58,3.55,'55efff 8042fc fda4ff','swordsman'],
 ['echo','Prism Choir','Two spectral doubles join your cast. Three beams meet in one blast.','Convergence','ebolt',.74,1.55,.68,3.1,'ffadf5 9b69ff 73ffff','centaur'],
 ['frost','Winterglass','Stop a charge in a crown of ice. Shatter the prison to launch the foe.','Freeze','frost',.4,.87,1.12,2.95,'a5ffff 4484ff e6fcff','brute'],
 ['ward','Gilt Reversal','Catch the incoming bolt and return it to its sender.','Reflect','ward',.43,.71,1.39,2.94,'ffcf70 ff7529 fff9ca','centaur'],
 ['clock','Stolen Seconds','Let a foe rush in, then wind them back to where they started.','Rewind','mark',.46,1.34,1.12,3.3,'70ffed 347eb9 ffe5a3','swordsman'],
 ['nightsight','Lantern Pact','Summon three watchlights. Each fires once at the marked enemy.','Summon','nightsight',.34,.58,2.03,3.43,'ffd15c f97026 fff7c2','brute'],
 ['eclipse','Hollow Star','A little black sun pulls the target off its feet, then collapses.','Gravity','eclipse',.57,1.14,1.26,3.52,'ff9c64 b04bfa ffd7a6','swordsman'],
 ['energy','Energy Blast','Charge for 0.6 seconds to launch a crackling orb.','Projectile','ebolt',.6,.835,.31,1.96,'90edff 665cff ffffff','swordsman'],
 ['sticky','Sticky Blast','An ember sticks to the target and burns down a 1.5-second fuse.','Delayed burst','fireball',.35,.585,1.5,3.05,'ff9b36 e53b18 fff49d','brute'],
 ['heal','Heal','Hold for one second to restore 20% of your maximum health.','Restore','heal',1,1,.48,2.14,'72ffbf 3ad393 eeffaf','swordsman']
]
export const book=list.map(([id,name,desc,kind,src,cast,impact,hold,dur,pal,foe],i)=>{
 const colors=pal.split(' '),recipe={id:src,cast,hold,power:1.13,density:.92,radius:({briar:1.25,frost:1.31,ward:1.15,undertow:1.12,eclipse:1.38})[id]||1}
 let sp=sequence(recipe);Object.assign(sp,{impact,release:impact+hold,duration:dur,colors:colors.map(c=>[0,2,4].map(j=>parseInt(c.slice(j,j+2),16)))})
 return {i,id,name,desc,kind,src,cast,impact,hold,release:impact+hold,dur,colors,recipe,sp,foe,key:'1234567890-=CVR'[i],sky:['toll','briar','ward','clock','energy','sticky'].includes(id)?'dusk':'night'}
})
export const Y=527,HX=308,EX=895
const arc=p=>p<=0||p>=1?0:4*p*(1-p)
export function state(s,t){
 let {id,impact:I,release:E,hold:H,cast:C}=s,h=t-I,u=t-E;
 let hero=HX,x=EX,fx=x,y=0,rot=0,face=1,dir=1,opacity=1,walk=0,heroHP=.57,hits=[],gain=[],att=0,pan=0,scale=1,hold=0,ghost=0
 let hit=(a,d=12,k=1)=>hits.push([a,d,k])
 if(id==='fossil'){
  x=825;fx=x;walk=min(.73,t);x+=120*(1-sm(0,.73,t))
  let grab=sm(0,.27,h),fling=sat((h-.23)/.87)
  x+=69*grab+123*fling;y=-79*grab*(1-fling)-135*arc(fling);rot=.24*grab*(1-fling)+TAU*fling
  hit(I,24,1.28);hit(I+1.1,16,1.25)
 }else if(id==='moon'){
  x=822+38*sm(0,.24,h)+170*sm(.65,1.15,h);fx=822
  y=-68*arc(h/.57)-143*arc((h-.65)/.82);rot=.3*arc(h/.57)+.47*arc((h-.65)/.82)
  hit(I,20,1.12);hit(I+.65,22,1.58)
 }else if(id==='toll'){
  walk=min(t,.82);x=805+175*(1-sm(0,.82,t));fx=x;
  for(let j=0;j<3;j++){let tm=I+j*H*.4,a=t-tm;hit(tm,j===2?20:7,j===2?1.2:.62)
  x+=(j===2?176:18)*sm(0,j===2?.48:.13,a);if(j===2){rot=.57*arc(a/.68);y=-99*arc(a/.68)}else fx+=18*sm(0,.32,a)}
 }else if(id==='briar'){
  walk=min(t,.77);x=fx=885+111*(1-sm(0,.77,t))
  for(let i=0;i<3;i++){let a=I+.42+i*.435;hit(a,8,.23);gain.push([a+.6,8])}
 }else if(id==='rook'){
  x=795-128*sm(.04,.42,u);fx=795;hero=t<I+.31?HX:1044;face=hero===HX?1:-1;
  opacity=1-pulse(C-.08,C+.23,I+.29,I+.6,t);dir=t>I+.54?-1:1;rot=-.32*arc(u/.54);y=-50*arc(u/.54);hit(I+.13,7,.21);hit(E,25,.86)
 }else if(id==='undertow'){
  x=fx=945-343*sm(.27,H-.15,h);y=-26*pulse(.16,.39,H-.16,H+.05,h);hit(I,10,.48);hit(E+.02,12,.66)
 }else if(id==='echo'){
  fx=910;x=910+105*sm(.34,.81,h);rot=.37*arc((h-.28)/.69);y=-81*arc((h-.28)/.69)
  for(let i=0;i<3;i++)hit(I+.14*i,10+i*3,i===2?1.12:.4)
 }else if(id==='frost'){
  walk=min(.79,t);x=fx=795+184*(1-sm(0,.79,t));x+=163*sm(0,.41,u);y=-100*arc(u/.63);rot=.6*arc(u/.63)
  hit(I,6,.42);hit(E+.025,26,1.02)
 }else if(id==='ward'){
  fx=hero;x=931+81*sm(.98,1.36,h);hit(I+.99,28,.9);rot=.24*arc((h-.99)/.48)
 }else if(id==='clock'){
  let p=sm(0,I,t)*(1-sm(.07,H,h));x=1030-503*p;fx=530;walk=p*1.91;ghost=pulse(.03,.22,H-.17,H+.1,h);hit(I,5,.44);hit(E,17,.71)
 }else if(id==='nightsight'){
  fx=hero;x=861;for(let j=0;j<3;j++){let a=I+.83+j*.48;hit(a,11,.41);x+=39*sm(a,a+.16,t)}
 }else if(id==='eclipse'){
  fx=762;x=1020-258*sm(-.13,.61,h)+242*sm(.045,.66,u)
  y=-(123+13*sin(6*t))*pulse(-.15,.71,H-.03,H+.73,h);rot=-.36*pulse(0,.71,H-.05,H+.24,h)+TAU*sm(.06,.75,u)
  hit(E+.09,36,1.19)
 }else if(id==='energy'){hit(I,16,.71);x+=69*sm(0,.19,h)}
 else if(id==='sticky'){x=895-165*sm(.08,1.34,h)+158*sm(0,.42,u);walk=sat((h-.07)/1.27)*1.2;y=-90*arc(u/.6);hit(E,27,1.22)}
 else if(id==='heal'){gain.push([1,20])}
 let last=hits.filter(([a])=>a<=t).at(-1),since=last?t-last[0]:99
 let shock=hits.reduce((v,[a,d,k])=>v+k*pulse(-.031,.015,.055,.28,t-a),0)
 return {s,t,h,u,hero,x,fx,y,rot,face,dir,opacity,walk,ghost,hits,gain,since,shock,
 hp:90-hits.reduce((v,[a,d])=>v+d*sm(a,a+.14,t),0),mp:heroHP*100+gain.reduce((v,[a,d])=>v+d*sm(a,a+.15,t),0)}
}
