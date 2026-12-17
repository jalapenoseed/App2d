import {additions,pulses} from './arcana.mjs'
import {mix,sm,pulse,sat,sin,cos,max,min,color} from './core.mjs'
// Times are seconds. The release cue, not the last visible ripple, ends a bind.
export const BOOK=[
 {id:'undertow',name:'Undertow',role:'Tide magic',kind:'Bind',colors:['43ecff','8753ff','f99aff'],cast:.54,impact:1.12,hold:2,tail:1.08,lead:.42,description:'A tidegate opens under the knight. Three coils pin the legs and waist until the tide breaks.'},
 {id:'ebolt',name:'Stormwire',role:'Storm magic',kind:'Lightning',colors:['c1a7ff','7943ff','f9beff'],cast:.65,impact:.84,hold:.46,tail:.88,lead:.20,description:'A forked violet arc jumps to the knight. A second pulse sends sparks down the armor.'},
 {id:'flamestrike',name:'Kilnfall',role:'Fire magic',kind:'Column',colors:['ff9c39','f73716','ffe189'],cast:.85,impact:1.04,hold:.6,tail:1.05,lead:.34,description:'A furnace seal marks the point of impact before a pillar of fire descends.'},
 {id:'heal',name:'Mender’s Grace',role:'Life magic',kind:'Heal',colors:['5bffc0','24bc8b','eeff9c'],cast:.45,impact:.64,hold:1.08,tail:1.06,lead:.17,self:true,description:'A ring of leaves opens beneath the caster as two spirals of light draw the wound closed.'},
 {id:'ward',name:'Lantern Ward',role:'Light magic',kind:'Shield',colors:['ffd57a','e57635','fff0b4'],cast:.5,impact:.78,hold:1.54,tail:.85,lead:.26,self:true,description:'A shell of golden hexagons closes around the caster. The preview compresses the game’s 20-second ward.'},
 {id:'fireball',name:'Wickfire',role:'Fire magic',kind:'Projectile',colors:['ff7338','ce183e','fff386'],cast:.5,impact:1.14,hold:.38,tail:1.06,lead:.09,description:'A burning wick races across the court, leaving a double trail and a shower of cinders.'}
]
BOOK.push(...additions)
export const defaults=id=>{
 const s=BOOK.find(x=>x.id===id)||BOOK[0]
 return {id:s.id,cast:s.cast,hold:s.hold,power:1,radius:1,density:1,tint:0,layers:{sigil:true,trail:true,body:true,sparks:true}}
}
export function recipe(src){
 const s=BOOK.find(x=>x.id===src?.id)
 if(!s)throw new Error('Unknown spell')
 let r=defaults(s.id)
 for(let [k,a,b] of [['cast',.2,1.5],['hold',.2,4],['power',.25,1.75],['radius',.6,1.4],['density',0,2],['tint',-180,180]]){
  if(Number.isFinite(src[k]))r[k]=min(b,max(a,src[k]))
 }
 for(let k of Object.keys(r.layers)) r.layers[k]=src.layers?.[k]!==false
 return r
}
export function rotate(c,deg){
 let [r,g,b]=color(c),a=deg*Math.PI/180,d=(r+g+b)/3,k=cos(a),v=sin(a)/Math.sqrt(3)
 return [d+k*(r-d)+v*(b-g),d+k*(g-d)+v*(r-b),d+k*(b-d)+v*(g-r)].map(q=>min(255,max(0,q)))
}
export function sequence(input){
 const r=recipe(input),s=BOOK.find(x=>x.id===r.id)
 let impact=s.impact+r.cast-s.cast,release=impact+r.hold,duration=release+s.tail
 let cues=[{at:0,name:'Windup'},{at:r.cast,name:s.self?'Bloom':'Cast'},{at:impact,name:r.id==='undertow'?'Bind':'Impact'},{at:release,name:'Release'}]
 return {...s,...r,impact,release,duration,cues,colors:s.colors.map(c=>rotate(c,r.tint))}
}
export function sample(sp,t){
 let {id,cast:C,impact:I,release:E,duration:D}=sp
 let hit=t-I,end=t-E,water=id==='undertow',held=water?pulse(I-.26,I+.04,E,E+.36,t):0
 let cast=pulse(0,C,I+(water?sp.hold*.84:.1),water?E+.52:I+.72,t)
 let recoil=sp.self?0:pulse(-.07,.086,.14,.46,hit)*.84+(water?pulse(-.04,.12,.15,.44,end)*.65:0)
 let sustain=pulse(C-.13,I,E,D-.095,t),wash=pulse(I-sp.lead-.15,I-.07,E+.06,D,t)
 let charge=pulse(0,C,C+(water?sp.hold+.19:.025),water?E+.23:I+.21,t)
 let shock=pulse(-.085,.02,.065,.36,hit)
 if(id==='frost'||id==='briar'){held=pulse(-.09,.13,sp.hold,sp.hold+.24,hit);recoil+=pulse(-.015,.093,.12,.4,end)*.66}
 if(id==='toll'){shock=0;recoil=0;for(let at of pulses(sp)){shock+=pulse(-.055,.023,.06,.26,hit-at);recoil+=.82*pulse(-.025,.09,.115,.34,hit-at)}}
 if(id==='eclipse')recoil+=pulse(-.044,.105,.16,.44,end)
 if(id==='rook')recoil+=pulse(-.07,.105,.14,.44,hit-sp.hold*.56)*.45
 return {t,hit,end,hold:held,cast,heal:sp.self?cast:0,recoil,sustain,wash,shock,charge,phase:sp.cues.filter(c=>c.at<=t).at(-1)?.name||'Windup'}
}
