// Moonfall. Audio clock scheduling keeps the score independent of the animation rate.
// Everything here is synthesized locally, including the string and wind samples.
export function createAudio(){
  let ctx, master, music, air, dry, room, timer, noise, noteTime, step, voiceCount=0
  let muted=false, paused=false, lock=false
  const strings=new Map(),recent=new Map()
  const {min,max,sin,random,PI}=Math, tau=PI*2
  const pitch=m=>440*2**((m-69)/12), vary=()=>.978+.044*random()
  const gain=(level,out)=>{
    const g=ctx.createGain()
    g.gain.value=level
    if(out)g.connect(out)
    return g
  }
  const filter=(type,hz,Q)=>{
    const f=ctx.createBiquadFilter()
    f.type=type;f.frequency.value=hz;f.Q.value=Q
    return f
  }
  function pan(out,x){
    if(!x||!ctx.createStereoPanner)return out
    const p=ctx.createStereoPanner()
    p.pan.value=x;p.connect(out)
    return p
  }
  function start(node,when,end,offset=0){
    const current=ctx
    node.onended=()=>{if(ctx===current)voiceCount--}
    voiceCount++
    if(offset)node.start(when,offset);else node.start(when)
    node.stop(end)
  }
  function envelope(node,out,at,vol,dur,attack){
    const level=gain(0,out)
    node.connect(level)
    const v=level.gain,a=at+min(dur*.76,attack)
    v.setValueAtTime(0,at)
    v.linearRampToValueAtTime(vol,a)
    v.exponentialRampToValueAtTime(.00005,at+dur)
    v.linearRampToValueAtTime(0,at+dur+.004)
  }
  // Short-lived shaped synth voices. Scheduling does not render long sample buffers.
  function tone(at,f,f2,d,v,type='sine',a=.006,out=dry){
    if(voiceCount>=104)return
    const osc=ctx.createOscillator()
    osc.type=type
    osc.frequency.setValueAtTime(f,at)
    if(f2!==f)osc.frequency.exponentialRampToValueAtTime(f2,at+d*.79)
    envelope(osc,out,at,v,d,a)
    start(osc,at,at+d+.006)
  }
  function breath(at,d,v,f,f2,a=.015,out=dry){
    if(voiceCount>=104)return
    let n=ctx.createBufferSource(),band=filter('bandpass',f,.79)
    n.buffer=noise;n.loop=true
    band.frequency.setValueAtTime(f,at)
    band.frequency.exponentialRampToValueAtTime(f2,at+d)
    n.connect(band);envelope(band,out,at,v,d,a)
    start(n,at,at+d+.006,random()*1.7)
  }
  function thump(t,v=1,f=125){
    tone(t,f*1.3,44,.39,.19*v,'triangle',.003)
    tone(t+.012,f*.73,38,.63,.133*v)
    breath(t,.25,.49*v,1280,157,.004)
  }
  function crystal(t,f,v=.075,d=.8){
    tone(t,f*1.004,f,d,v)
    tone(t+.002,f*2.008,f*2,d*.52,v*.22)
    tone(t,f*2.73,f*2.7,d*.28,v*.1)
  }
  // A damped, fractionally tuned delay line, excited once with a short pick pulse.
  function string(midi){
    if(strings.has(midi))return strings.get(midi)
    const sr=24000,f=pitch(midi),period=sr/f-.5,lo=Math.floor(period),frac=period-lo
    const b=ctx.createBuffer(1,Math.ceil(sr*2.65),sr),x=b.getChannelData(0)
    let a=0,peak=.002,prev=0
    for(let i=0;i<x.length;i++){
      let q
      if(i<lo){
        a+=(random()*2-1-a)*.47
        const w=tau*i/period
        q=a*.52+.57*sin(w)+.19*sin(w*2)+.07*sin(3*w)
      }else{
        const z=x[i-lo]*(1-frac)+(x[i-lo-1]||0)*frac
        q=.5*(prev+z)*(1-1.26/f)
        prev=z
      }
      x[i]=q;peak=max(peak,Math.abs(q))
    }
    for(let i=0;i<x.length;i++)x[i]*=min(1,i/38,(x.length-i)/1200)/peak
    strings.set(midi,b)
    return b
  }
  function pluck(t,midi,v,x,out=music){
    if(voiceCount>=104)return
    const n=ctx.createBufferSource()
    n.buffer=string(midi);n.playbackRate.value=.998+random()*.004
    n.connect(gain(v,pan(out,x)))
    start(n,t,t+n.buffer.duration+.05)
  }
  const bars=[
    [38,50,57,62,65,69],[34,50,53,58,62,65],[41,48,57,60,65,69],[36,48,55,60,62,67],
    [43,50,55,58,62,69],[34,46,53,60,62,65],[36,48,55,60,64,67],[38,45,53,57,62,65]
  ]
  const figures=[[0,-1,2,4,-1,3],[0,1,-1,4,2,-1],[0,-1,3,5,-1,2],[0,2,3,1,-1,-1]]
  function advance(){
    if(!ctx||paused||ctx.state!=='running')return
    if(noteTime<ctx.currentTime)noteTime=ctx.currentTime+.025
    while(noteTime<ctx.currentTime+.31){
      const bar=Math.floor(step/6),pos=step%6,ch=bars[bar%8]
      const n=figures[(bar+Math.floor(bar/8))%4][pos],t=noteTime
      if(!muted){
        if(n>=0)pluck(t,ch[n],(n?.039:.062)*(.86+random()*.22),n?.25:-.21)
        if(!pos){
          if(bar%4===0)pluck(t+.07,ch[1],.018,.1)
          if(bar%2===0)tone(t,pitch(ch[1]),pitch(ch[1])*.997,4.96,.014,'sine',1.31,music)
          if(bar%4===2)breath(t,3.93,.05,310,750,1.81,air)
        }
        if(pos===4&&bar%4===1)pluck(t+.08,ch[5]+12,.018,-.38)
        if(pos===1&&bar%5===3){
          const birds=pan(air,random()*.9-.45)
          tone(t,1760,2130,.12,.003,'sine',.04,birds)
          tone(t+.14,1960,1590,.19,.0037,'sine',.052,birds)
        }
      }
      noteTime+=.39;step++
    }
  }
  function init(){
    const AC=globalThis.AudioContext||globalThis.webkitAudioContext
    if(!AC||ctx)return
    ctx=new AC({latencyHint:'interactive'})
    const compressor=ctx.createDynamicsCompressor()
    compressor.threshold.value=-13;compressor.knee.value=13;compressor.ratio.value=3.6
    compressor.attack.value=.005;compressor.release.value=.18
    compressor.connect(ctx.destination)
    master=gain(muted?0:.84,compressor)
    dry=gain(.88,master);music=gain(.68,master);air=gain(.61,master)
    // Diffuse stone reflections and a single quiet, filtered return for the lute.
    room=gain(.13)
    music.connect(gain(.29,room));dry.connect(room)
    for(let [seconds,pos] of [[.093,-.61],[.147,.58]]){
      const d=ctx.createDelay(.5),lp=filter('lowpass',2660,.57)
      d.delayTime.value=seconds;room.connect(d);d.connect(lp)
      lp.connect(pan(master,pos));lp.connect(gain(.18,d))
    }
    const echo=ctx.createDelay(.5)
    echo.delayTime.value=.2925;music.connect(echo);echo.connect(gain(.22,pan(master,-.41)))
    noise=ctx.createBuffer(1,48000,24000)
    const samples=noise.getChannelData(0)
    for(let i=0;i<samples.length;i++)samples[i]=random()*2-1
    for(let sign of [-1,1]){
      const breeze=ctx.createBufferSource(),lp=filter('lowpass',520,.68)
      breeze.buffer=noise;breeze.loop=true;breeze.playbackRate.value=sign<0?.73:1.03
      breeze.connect(lp);lp.connect(gain(.041,pan(air,sign*.75)))
      breeze.start(ctx.currentTime,sign<0?.21:.93)
      const lfo=ctx.createOscillator()
      lfo.frequency.value=sign<0?.135:.087
      lfo.connect(gain(220,lp.frequency));lfo.start()
    }
    step=0;noteTime=ctx.currentTime+.035
    timer=setInterval(advance,110)
  }
  function unlock(){
    if(lock)return
    try{
      init()
      if(ctx&&!paused&&ctx.state!=='running')ctx.resume().catch(()=>{})
      advance()
    }catch{lock=true;stop()}
  }
  function mute(on){
    muted=!!on
    if(ctx)master.gain.setTargetAtTime(muted?0:.84,ctx.currentTime,.019)
  }
  function pause(on){
    paused=!!on
    if(ctx)(paused?ctx.suspend():ctx.resume()).catch(()=>{})
  }
  function stop(){
    clearInterval(timer);recent.clear();voiceCount=0
    if(ctx){ctx.close().catch(()=>{});ctx=null}
    paused=false
  }
  function gate(id,interval){
    if(!ctx||paused||muted||ctx.state==='closed')return false
    const t=ctx.currentTime
    if(t-(recent.get(id)??-10)<interval)return false
    recent.set(id,t)
    return true
  }
  function cast(s){
    if(!s||!gate('cast',.055)||!gate('cast-'+s.id,.15))return
    const t=ctx.currentTime+.005,c=t+s.cast,i=t+s.impact,e=t+s.release
    const voice=[146.83,220,196,293.66,246.94,130.81,261.63,392,293.66,196,329.63,110,349.23,164.81,440][s.i]||220
    const f=voice*vary()
    breath(t,s.cast+.09,.126,320,2600,s.cast*.74)
    tone(t,f*.56,f,s.cast+.15,.049,'sine',s.cast*.76)
    if(s.id==='fossil'){
      breath(c,1.44,.29,285,1320,.65)
      tone(i-.47,57,124,1.15,.11,'triangle',.29)
      for(let n=0;n<10;n++)tone(i-.34+n*.076,180+random()*180,99,.084,.032,'triangle',.002)
      thump(i,1.09,154);breath(i+.09,.84,.26,2300,305,.17)
      thump(i+1.1,.82,87)
    }else if(s.id==='moon'){
      for(const [j,m] of [50,57,62,69].entries())pluck(t+.16+j*.14,m,.073,j*.17-.24,dry)
      tone(c,450,53,s.impact-s.cast+.08,.122,'sine',.46)
      thump(i,1.1);tone(i+.041,93,466,.52,.102)
      thump(i+.65,1.2,97);crystal(i+1.23,440,.049,1.23)
    }else if(s.id==='toll'){
      for(let j=0;j<3;j++){
        const a=i+j*s.hold*.4,f0=j===1?110:146.83
        thump(a,.64+j*.17)
        for(const [r,v] of [[.5,.069],[1,.094],[1.006,.045],[2,.072],[2.71,.032],[4.06,.025],[5.6,.018]])
          tone(a,f0*r*1.008,f0*r,2.41/(1+r*.18),v)
      }
    }else if(s.id==='briar'){
      breath(i-.12,1.07,.27,840,3420,.16)
      for(let n=0;n<3;n++){
        let a=i+.42+n*.435
        breath(a,.33,.19,2520,255);tone(a,173,531,.62,.048)
        crystal(a+.6,[440,523.25,659.26][n],.047,.58)
      }
    }else if(s.id==='rook'){
      for(let n=0;n<7;n++)breath(c+n*.173,.229,.18,1000+random()*900,378,.035)
      tone(i,240,120,.37,.054,'triangle');thump(e,.86,178)
      breath(e-.08,.36,.263,2700,560,.06)
    }else if(s.id==='undertow'){
      breath(c,1.34,.34,540,1910,.42);thump(i,.78,98)
      for(let j=0;j<14;j++){const p=212+random()*572;tone(c+j*.136,p,p*1.88,.15,.024,'sine',.03)}
      tone(i,81,54,s.hold+.22,.082,'triangle',.36)
      breath(e,.58,.234,1980,412);thump(e,.71,117)
    }else if(s.id==='echo'){
      for(let [j,p] of [196,246.94,293.66].entries()){
        const a=i+j*.14
        tone(t+j*.157,p*.81,p,2.1,.053,'triangle',.57)
        tone(a-.51,p*2.7,p,.57,.076,'sine',.28);thump(a,.58+j*.13)
      }
    }else if(s.id==='frost'){
      for(let j=0;j<6;j++){
        let p=[587,738,880,984,1174,1476][j]
        crystal(i-.16+j*.061,p,.041,.71)
        tone(e+random()*.18,p,p*.37,.47,.04,'triangle')
      }
      thump(i,.62,220);thump(e,.87);breath(e,.71,.32,4040,816)
    }else if(s.id==='ward'){
      crystal(c,392,.083,1.33);crystal(i,587.33,.052,1.8)
      tone(i,135,148,s.hold,.066,'sine',.24)
      breath(e-.18,.47,.098,1100,326,.16)
    }else if(s.id==='clock'){
      for(let n=0;n<12;n++){
        const a=t+n*.197,p=n%2?915:629
        tone(a,p,p*.51,.061,.056,'triangle',n>6?.044:.002)
        breath(a,.062,.16,2520,726,.001)
      }
      thump(i,.68);tone(i,92,494,s.hold+.03,.1,'sine',s.hold*.83)
      crystal(e,493.88,.085,.71)
    }else if(s.id==='nightsight'){
      for(let [j,p] of [329.63,440,659.26].entries()){
        crystal(c+j*.095,p,.045,1.1)
        const a=i+.43+j*.48
        tone(a,p*1.65,p*.39,.46,.071)
        breath(a,.38,.153,1630,342,.083);thump(a+.4,.42)
      }
    }else if(s.id==='eclipse'){
      tone(c,208,40,e-c,.106,'triangle',.59)
      tone(i,52,70,s.hold,.094,'sine',.39)
      breath(i,s.hold+.069,.34,280,1730,s.hold*.86)
      thump(e+.083,1.28,93);breath(e+.08,.83,.32,1767,170)
    }else if(s.id==='energy'){
      tone(c,713,119,.34,.091,'triangle',.011)
      for(let j=0;j<6;j++)breath(c+j*.037,.047,.205,2980,1461,.002)
    }else if(s.id==='sticky'){
      tone(c,315,93,.43,.078,'triangle')
      breath(c,.51,.218,2065,374)
      for(let j=1;j<=6;j++)tone(i+s.hold*(Math.sqrt(1+20*j)-1)/10,245+47*j,195+j*28,.105,.039)
      thump(e,1.07,131);breath(e,.76,.36,1438,260)
    }else if(s.id==='heal'){
      for(let [j,p] of [196,293.66,392,493.88].entries()){
        tone(t+j*.13,p,p*1.005,1.62,.048,'sine',.59)
        crystal(i+j*.072,2*p,.051,.84)
      }
    }
  }
  function cue(kind){
    if(!gate(kind,({hit:.066,hurt:.19,bolt:.088,coin:.085,down:.102,click:.052})[kind]||.13))return
    const t=ctx.currentTime+.003,v=vary()
    switch(kind){
      case 'jump':breath(t,.23,.125,393,1208);tone(t,111*v,276*v,.203,.046,'triangle');break
      case 'dash':breath(t,.38,.28,1905,247,.041);tone(t,250*v,71,.23,.075);break
      case 'hit':breath(t,.136,.31,2250,554,.002);tone(t,238*v,65,.152,.104,'triangle',.002);break
      case 'hurt':thump(t,.85,161);tone(t,207,109,.31,.105,'triangle');break
      case 'coin':crystal(t,784*v,.046,.27);crystal(t+.079,1174*v,.041,.41);break
      case 'down':tone(t,220*v,52,.58,.084,'triangle');breath(t,.55,.245,1112,188);break
      case 'reflect':crystal(t,587,.088,.67);tone(t,296,844,.31,.071);breath(t,.34,.224,1933,468);break
      case 'boss':thump(t,1.12,101);for(let p of [73.42,110,146.82])tone(t,p*.93,p,2.47,.079,'triangle',.43);break
      case 'wave':for(let [j,m] of [50,57,62].entries())pluck(t+j*.105,m,.113,.22*j-.2,dry);break
      case 'win':case 'lose':{
        let notes=kind==='win'?[50,57,62,66,69,74]:[57,53,50,45,38]
        notes.forEach((m,j)=>{pluck(t+j*.16,m,.131,j*.12-.25,dry);crystal(t+j*.16,pitch(m+12),.041,1.29)})
        break
      }
      case 'bolt':tone(t,378*v,117,.34,.055,'triangle');breath(t,.31,.13,1746,472);break
      case 'click':tone(t,565*v,392,.112,.042,'sine',.002);break
    }
  }
  return {unlock,mute,pause,cast,cue,stop}
}
