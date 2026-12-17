import {Arena,book,notes,CD,TITLES} from './arena.mjs'
import {field} from './field.mjs'
import {createAudio} from './arenaSound.mjs'
const $=s=>document.querySelector(s), $$=s=>document.querySelectorAll(s)
const assets=__FILES__,icons=__ICONS__,motion=__META__
const create=(w,h)=>Object.assign(document.createElement('canvas'),{width:w,height:h})
const cv=$('canvas'),g=cv.getContext('2d',{alpha:false}),art={},audio=createAudio()
let game,draw,muted=false,busy=true,tab=false,mode='',previous=0,accum=0
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches
const fields=[],down=new Set(),held=new Map()
const svg=path=>'<svg viewBox="0 0 24 24"><path d="'+path+'"/></svg>'
const fmt=(n)=>Math.floor(n/60)+':'+String(Math.floor(n%60)).padStart(2,'0')
function volume(){ $('#sound').innerHTML=svg('M3 9H7L12 4V20L7 15H3Z '+(!muted?'M16 8Q20 12 16 16 M19 4Q26 12 19 20':'M16 9L22 15M22 9L16 15'));$('#sound').setAttribute('aria-pressed',String(!muted));audio.mute(muted)}
const isHeld=k=>down.has(k)||[...held.values()].includes(k)
const axis=()=>Number(isHeld('right')||down.has('KeyD')||down.has('ArrowRight'))-Number(isHeld('left')||down.has('KeyA')||down.has('ArrowLeft'))
function clearInput(){down.clear();held.clear();for(let btn of $$('.pad button'))btn.classList.remove('held')}
function start(practice=false,first=false){
 clearInput()
 if(!first){audio.stop();audio.unlock();volume();audio.cue('click')}
 game=new Arena({practice,audio});mode='';previous=performance.now();accum=0
 $('#modal').hidden=true;$('#tip').hidden=true
 $('#practice span').textContent=practice?'Play trial':'Practice'
 $('#practice').setAttribute('aria-pressed',practice)
 $('#opening h1').textContent=practice?'Practice':'Moonfall'
 $('#opening p').textContent=practice?'No damage · Fast recharge':'Cast any spell to begin'
 $(':focus')?.blur()
 update();draw(g,game,reduced)
}
function resume(){
 if(!game.paused)return
 clearInput();game.paused=false;mode='';$('#modal').hidden=true;$('#tip').hidden=true;accum=0;previous=performance.now()
 audio.pause(false);audio.unlock();$(':focus')?.blur()
}
function overlay(what){
 if(mode===what||busy)return
 mode=what;clearInput();$('#tip').hidden=true
 const done=game.over,pr=game.practice
 if(!done){game.paused=true;audio.pause(true)}
 $('#modal').hidden=false
 $('#panel h2').textContent=done?(what==='won'?'Dawn breaks':'Night falls'):what==='switch'?(pr?'Enter the trial?':'Try practice?'):'Paused'
 let msg=done?'<p>'+ (what==='won'?'You defeated the Antler King.':'You reached wave '+(game.wave+1)+' of 5.')+'</p>':what==='switch'?'<p>'+(pr?'Survive five waves and defeat the Antler King.':'Practice against an endless supply of enemies with fast spell recharge and no incoming damage.')+' Switching modes starts a fresh run.</p>':'<p><b>'+(pr?'Practice':'Wave '+(game.wave+1)+' of 5')+'</b> · '+(pr?'No incoming damage':'Defeat the Antler King')+'</p>'
 if(what!=='switch'){
  msg+='<p>'+game.kills+' defeated &nbsp; · &nbsp; '+game.top+' best combo &nbsp; · &nbsp; '+fmt(game.time)+'</p>'
  if(!done)msg+='<p>Tap a spell to cast. Click a foe to lock on, or tap the ground to fire a bolt. The gold arrow marks your target.</p><p>Move with <b>A / D</b>, jump with <b>Space</b>, and dash with <b>Shift</b>. Hold <b>F</b> to fire. Use <b>Tab</b> to switch targets.</p>'
  msg+='<p><b>Try this</b> &nbsp; Freeze a group with Winterglass, then shatter it with Bellfall.</p>'
 }
 $('#detail').innerHTML=msg
 $('#go').textContent=done?'Play again':what==='switch'?(pr?'Start trial':'Enter practice'):'Resume'
 $('#reset').hidden=done||what==='switch';$('#reset').textContent=pr?'Restart practice':'Restart trial'
 $('#swap').textContent=what==='switch'?'Keep playing':pr?'Play trial':'Practice'
 $('#go').focus({preventScroll:true})
}
function pause(){if(game.over)return;if(game.paused)resume();else overlay('pause')}
function selectPractice(){if(game.phase==='ready'||game.over)start(!game.practice);else overlay('switch')}
function cast(i,queue=true){
 if(!game||game.paused||game.over)return
 audio.unlock()
 if(!game.cast(i,queue)&&queue&&game.wind<=0)audio.cue('click')
}
function update(){
 const b=game,p=b.player,pr=b.practice
 $('#health').textContent=p.hp+' / 100'
 $('#hp').style.transform='scaleX('+p.hp*.01+')'
 $('#dashbar').style.transform='scaleX('+(1-p.dashCD/1.23)+')'
 $('#opening').hidden=b.phase!=='ready'
 $('#wave').textContent=pr?'Practice':('Wave '+(b.wave+1)+' / 5')
 $('#region').textContent=pr?b.kills+' defeated':TITLES[b.wave]
 $('#waveNotice').hidden=b.phase!=='between'
 if(b.phase==='between'){
  $('#waveNotice strong').textContent=b.wave===4?'The king has fallen':'Wave cleared'
  $('#waveNotice p').textContent=b.wave===4?'':'Next  ·  '+TITLES[b.wave+1]
 }
 $('#streak').hidden=b.streak<=0||b.combo<2
 $('#streak').textContent=b.combo+'× combo'
 $('#toast').hidden=b.infoLeft<=0||b.phase!=='battle';$('#toast').textContent=b.info
 fields.forEach(({el,cd},i)=>{
  let remain=b.cool[i],s=book[i]
  el.classList.toggle('selected',(b.last===i&&b.active?.t<.6)||i===b.buffer)
  const str=remain>.06?(remain<1?remain.toFixed(1):Math.ceil(remain).toString()):''
  if(cd.textContent!==str)cd.textContent=str
  if(str)cd.style.setProperty('--rem',Math.min(100,remain/(pr?Math.max(s.cast+.1,Math.min(s.dur*.62,1.66)):CD[i])*100)+'%')
 })
 if(b.over)overlay(b.phase)
}
function bind(){
 for(let s of book){
  let el=document.createElement('button')
  el.style.setProperty('--a','#'+s.colors[0]);el.className='spell';el.setAttribute('aria-label',s.name+' ('+s.key+')')
  el.innerHTML='<span class="art"><img alt="" draggable="false" src="'+icons[s.i]+'"><span class="cd"></span><span class="key">'+s.key+'</span></span><span class="label">'+s.name+'</span>'
  $('#spells').appendChild(el);fields.push({el,cd:el.querySelector('.cd')})
  el.addEventListener('pointerenter',e=>{
   if(e.pointerType!=='mouse'||game.paused||game.over)return
   const tip=$('#tip');tip.style.left=Math.min(87,Math.max(13,(s.i+.5)/15*100))+'%'
   tip.innerHTML='<i>'+s.kind+'</i><strong>'+s.name+'</strong><p>'+notes[s.i]+'</p>';tip.hidden=false
  })
  el.onpointerleave=()=>$('#tip').hidden=true
  el.onpointerdown=e=>{if(e.button!==0)return;e.preventDefault();$('#tip').hidden=true;cast(s.i);if(s.id==='energy'){held.set(e.pointerId,'fire');el.setPointerCapture(e.pointerId)}}
  el.onclick=e=>{if(!e.detail)cast(s.i)}
 }
 for(const button of $$('.pad button')){
  let key=button.dataset.key
  button.onpointerdown=e=>{
   e.preventDefault();audio.unlock();button.setPointerCapture(e.pointerId);button.classList.add('held');held.set(e.pointerId,key)
   if(key==='jump')game.jump()
   if(key==='dash')game.dash(axis())
  }
  button.onlostpointercapture=e=>{held.delete(e.pointerId);button.classList.remove('held')}
 }
 for(let type of ['pointerup','pointercancel','lostpointercapture'])addEventListener(type,e=>held.delete(e.pointerId))
 cv.onpointerdown=e=>{
  if(e.button!==0||game.paused||game.over)return
  audio.unlock();e.preventDefault();const r=cv.getBoundingClientRect(),x=(e.clientX-r.left)*1280/r.width,y=(e.clientY-r.top)*560/r.height
  if(game.lockAt(x,y)){audio.cue('click');return}
  cast(12);held.set(e.pointerId,'fire');cv.setPointerCapture(e.pointerId)
 }
 $('#menu').onclick=pause;$('#practice').onclick=selectPractice
 $('#sound').onclick=()=>{muted=!muted;audio.unlock();volume()}
 $('#full').hidden=!document.fullscreenEnabled
 $('#full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}catch{}}
 $('#go').onclick=()=>{if(game.over)start(game.practice);else if(mode==='switch')start(!game.practice);else resume()}
 $('#swap').onclick=()=>mode==='switch'?resume():start(!game.practice)
 $('#reset').onclick=()=>start(game.practice)
 addEventListener('keydown',e=>{
  if(busy||e.metaKey||e.altKey||e.ctrlKey)return
  let k=e.code
  if(k==='Escape'||k==='KeyP'){if(!e.repeat)pause();e.preventDefault();return}
  if(k==='KeyM'){if(!e.repeat)$('#sound').click();e.preventDefault();return}
  if(game.paused||game.over)return
  if(k==='Tab'){game.cycle();e.preventDefault();return}
  const i=['Digit1','Digit2','Digit3','Digit4','Digit5','Digit6','Digit7','Digit8','Digit9','Digit0','Minus','Equal','KeyC','KeyV','KeyR'].indexOf(k)
  if(i<0&&!['KeyA','KeyD','ArrowLeft','ArrowRight','KeyW','ArrowUp','Space','ShiftLeft','ShiftRight','KeyF'].includes(k))return
  e.preventDefault();if(e.repeat)return
  down.add(k);audio.unlock()
  if(i>=0)cast(i)
  else if(k==='KeyF')cast(12)
  else if(['KeyW','ArrowUp','Space'].includes(k))game.jump()
  else if(k.startsWith('Shift'))game.dash(axis())
 })
 addEventListener('keyup',e=>down.delete(e.code))
 function blur(){clearInput();if(!busy&&game.phase==='battle'&&!mode)overlay('pause')}
 addEventListener('blur',blur)
 document.addEventListener('visibilitychange',()=>{if(document.hidden){blur();audio.pause(true)}else if(!game?.paused)audio.pause(false)})
 document.addEventListener('contextmenu',e=>e.preventDefault())
}
function frame(ts){
 let dt=Math.max(0,Math.min(.12,(ts-previous)/1000));previous=ts
 if(!game.paused&&!game.over&&!document.hidden){
  accum+=dt
  if((isHeld('KeyF')||isHeld('fire'))&&!game.wind&&game.cool[12]<=0&&game.buffer==null&&game.target())game.cast(12,false)
  while(accum>=1/60){game.tick(1/60,axis());accum-=1/60}
  draw(g,game,reduced);update()
 }
 requestAnimationFrame(frame)
}
async function init(){
 const imkeys=Object.keys(assets)
 await Promise.all(imkeys.map(async key=>{let img=new Image();img.src=assets[key];await img.decode();art[key]=img}))
 draw=field(create,art,motion)
 $('#mage').src=art.portrait.src;volume();bind();start(false,true)
 $('#loading').hidden=true;busy=false;requestAnimationFrame(frame)
}
init().catch(e=>{$('#loading').textContent='Unable to load the arena. '+e.message;console.error(e)})
