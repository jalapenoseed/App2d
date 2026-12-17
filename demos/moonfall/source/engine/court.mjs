import {TAU,sin,cos,pow,max,min,floor,hash,seed,mix,color,shade,rgb,glow,line,fill,dot2,star} from './core.mjs'
function gradient(g,y,z,C){
 let a=g.createLinearGradient(0,y,0,z);C.forEach((c,i)=>a.addColorStop(i/(C.length-1),'#'+c));return a
}
// A procedurally painted night panorama. Its mountains move more slowly than the battlements.
function vista(g,w,h,yaw,horizon,fast) {
 const R=seed(2683),sky=['080e20','17294d','38668b','9b9ab3','393e5e','131932']
 g.fillStyle=gradient(g,-h*.08,horizon*1.57,sky);g.fillRect(0,0,w,h)
 let mx=w*(.514-.3*sin(yaw)),my=horizon-h*(w<h?.246:.334),r=min(w*.065,h*.063)
 g.globalCompositeOperation='lighter'
 glow(g,mx,my,h*.44,'57aae4',.43)
 for(let i=0;i<(fast?80:540);i++){
  let x=R()*w,y=R()*h*.48,k=R()
  if(k>.97)star(g,x,y,h*.0039,'d3faff',.67)
  dot2(g,x,y,h*(.00038+.00095*k),'rgba(193,223,255,'+(.13+.65*R())+')')
 }
 glow(g,mx,my,h*.165,'95cffa',.84)
 g.globalCompositeOperation='source-over'
 dot2(g,mx,my,r,gradient(g,my-r,my+r,['f8fffc','c4eafa','83bce4']))
 g.save();g.clip()
 for(let i=0;i<125;i++){let x=R()*2-1,y=R()*2-1;dot2(g,mx+x*r,my+y*r,r*pow(R(),3)*.25,'rgba(52,120,169,.066)')}
 g.restore()
 // Wisps stitched from long, irregular brush strokes.
 for(let j=0;j<(fast?9:37);j++){
  let x=R()*w,y=R()*h*.35+.024*h,len=h*(.11+R()*.6)
  for(let i=0;i<(fast?4:15);i++){
   let f=R()-.5,u=x+f*len,v=y+(.02*R()-.004+f*.042)*h
   dot2(g,u,v,(.039+.211*R())*len,rgb(j%3?'101c3c':'9ac7f0',.02+.078*R()),h*(.001+R()*.013))
  }
 }
 function pine(x,y,H,c){
  let p=[[x,y-H]]
  for(let side of [-1,1]){
   for(let i=0;i<10;i++){
    let f=side===-1?i/10:1-i/10,d=(.012+.18*f)*H
    p.push([x+side*d*(.62+R()*.55),y-H*(.92-f)], [x+side*d*.39,y-H*(1.07-f)])
   }
   if(side===-1)p.push([x,y])
  }
  fill(g,p,c)
 }
 function tower(x,y,H,d,c,lit){
  let top=y-H,roof=H*(.26+.12*R()),b=top+roof
  g.fillStyle=c;g.fillRect(x-d,b,2*d,H-roof)
  fill(g,[[x-d*1.35,b],[x-.48*d,b-roof*.32],[x,top],[x+.45*d,b-roof*.32],[x+1.3*d,b]],c)
  g.fillStyle='rgba(3,8,23,.3)';g.fillRect(x,b,d,H-roof)
  g.fillStyle=c
  for(let j of [0,.12,.44])g.fillRect(x-1.18*d,b+j*H,d*2.36,H*.024)
  for(let a of [-1,1]){
   g.fillRect(x+a*d*.91-.05*d,b-H*.044,.18*d,H*.074)
   if(lit) for(let k=0;k<3;k++){
    if(R()>.78)continue
    let u=x+a*d*.42,v=b+.045*H+k*H*.142
    g.fillStyle=rgb('ffc37c',R()*.5+.3);g.fillRect(u,v,d*.154,H*.051)
    if(!fast)glow(g,u,v,d*.81,'ff935d',.37)
   }
   g.fillStyle=c
  }
  g.fillRect(x-.025*d,top-.04*H,.06*d,H*.08)
 }
 for(let k=0;k<4;k++){
  let col=['#3e5881','#263f65','#152b47','#0a172e'][k],P=[],S=k*.063+yaw*.24
  for(let i=-3;i<=243;i++){
   let u=i/240,a=u+S
   let y=horizon+h*(k*.041-.134+(.068-k*.01)*sin(a*13.8+2)+.025*cos(a*31)+.013*cos(a*58)+.009*sin(a*113)+R()*.016)
   P.push([u*w,y])
  }
  fill(g,P.concat([[w,h],[0,h]]),col)
  if(!k)for(let i=0;i<18;i++){let j=5+floor(R()*225),[x,y]=P[j];fill(g,[[x,y],[x-w*.016,y+h*.073],P[j-3]],'rgba(183,208,255,.085)')}
  if(k===1||k===2){
   for(let [center,scale] of (k===1?[[.38,.63],[.91,.65],[.16,.34]]:[[.72,1],[.075,.68]])){
    let x0=w*(center-.15*sin(yaw)*k),Y=horizon+.098*h
    for(let i=0;i<12;i++){
     let dx=(R()-.5)*h*.28*scale
     tower(x0+dx,Y,(.128+R()*.2)*h*scale,.005*h*(1+R()*2)*scale,col,k===2)
    }
    tower(x0,Y,h*.459*scale,h*.026*scale,col,true)
    for(let a of [-1,1])tower(x0+a*h*.027*scale,Y,h*(a===1?.368:.325)*scale,h*.0115*scale,col,true)
   }
  }
  if(k>1)for(let i=0;i<P.length;i+=fast?6:1){let [x,y]=P[i];pine(x,y+h*.017,h*(.015+R()*.083)*(k===2?.62:1),col)}
  glow(g,w*.505,horizon+h*.013,w*.87,'76b4e9',.25,h/w*.147)
 }
 for(let k=0;k<120;k++){let x=R()*w,y=horizon+R()*h*.061-.028*h;dot2(g,x,y,h*.0014,rgb('ffc680',R()*.9));glow(g,x,y,.009*h,'ffa462',.21)}
 // Framing cloister, pennants and chains
 for(let side of [-1,1]){
  g.save();g.translate(side<0?0:w,horizon);g.scale(-side*min(h,w*.56),h)
  let ink='#090f21',blue='#121e36',edge='#28364c'
  for(let k of [.015,.113]){
   let W=k>.1?.028:.044
   g.fillStyle=ink;g.fillRect(k-W,-.8,2*W,.97)
   g.fillStyle=blue;g.fillRect(k-W*.32,-.8,W,.97)
   g.fillStyle=edge;g.fillRect(k+W*.77,-.8,W*.08,.97)
   for(let h0 of [-.386,-.345,-.138,-.1,-.075,-.046,.064]){
    g.fillStyle=ink;g.fillRect(k-1.26*W,h0,W*2.52,.017);g.fillStyle=edge;g.fillRect(k-.57*W,h0,W*1.82,.0032)
   }
  }
  g.beginPath();g.moveTo(0,-.8);g.lineTo(.506,-.8);g.lineTo(.456,-.532);g.quadraticCurveTo(.14,-.45,.135,-.312);g.lineTo(.02,-.28);g.lineTo(0,-.004);g.fillStyle=ink;g.fill()
  for(let j=0;j<2;j++){
   let pts=[]
   for(let i=0;i<22;i++){let k=i/21;pts.push([.134+k*.372,-.336-.232*k+sin(k*3.14)*(.078+j*.063)])}
   g.beginPath();for(let p of pts)g.lineTo(...p);g.strokeStyle=ink;g.lineWidth=.002;g.stroke()
  }
  let x=.187,y=-.27
  g.fillStyle='#675043';g.fillRect(.083,y,.173,.006)
  fill(g,[[x-.037,y],[x+.037,y],[x+.033,y+.171],[x,y+.213],[x-.039,y+.169]],'#431c38')
  fill(g,[[x,y],[x+.032,y],[x+.028,y+.157],[x,y+.198]],'#64223c')
  g.beginPath();g.moveTo(x,y+.064);g.lineTo(x+.019,y+.102);g.lineTo(x,y+.149);g.lineTo(x-.019,y+.102);g.closePath();g.lineWidth=.0019;g.strokeStyle='#b28463';g.stroke()
  star(g,x,y+.105,.021,'e3ac68',.7)
  for(let j=0;j<6;j++){pine(.026+R()*.124,.071,.078+.205*R(),ink)}
  g.restore()
 }

}
const polar=(a,d,y=0)=>[d*sin(a),y,d*cos(a)]
export function circle(cam,center,r,start=0,end=TAU,N=80,noise=0,phase=0){
 const pts=[]
 for(let i=0;i<=N;i++){let a=mix(start,end,i/N),d=r*(1+noise*(.61*sin(7*a+phase)+.39*sin(13*a-phase)))
  pts.push(cam.project([center[0]+d*cos(a),center[1],center[2]+d*sin(a)]))
 }
 return pts
}
function paving(g,cam,fast){
 let {project:P,w,h,scale:s,yaw,pitch}=cam,R=seed(923)
 const q=(a,d,y)=>P(polar(a,d,y)),o=[0,0,0]
 const loop=(rad,c,th)=>line(g,circle(cam,o,rad,0,TAU,100),c,th,true)
 fill(g,circle(cam,o,4.82),'#141723')
 for(let j=0;j<8;j++){
  let d=[0,.82,1.59,2.29,2.96,3.42,3.59,4.17,4.78],n=[10,16,22,28,34,34,40,44][j]
  for(let i=0;i<n;i++){
   let a=(i+.5*(j%2))*TAU/n,b=a+TAU/n,p=[]
   for(let k=0;k<=4;k++)p.push(q(mix(a,b,k/4),d[j]))
   for(let k=4;k>=0;k--)p.push(q(mix(a,b,k/4),d[j+1]))
   let base=j===5?'3f3850':j>5?'192035':'273049',v=.76+R()*.36
   fill(g,p,rgb(shade(base,v)));line(g,p,'#141c30',s*.006,true)
   line(g,p.slice(0,5),rgb('8db9dd',.135),s*.006)
   if(!fast){
    for(let v=0;v<6;v++){let A=mix(a,b,R()*.83),d0=mix(d[j],d[j+1],R());line(g,[q(A,d0),q(A+R()*.035,d0+R()*.045)],R()>.5?'#ffffff0b':'#0806221f',s*.009)}
   }
  }
 }
 const gold='#957754',lit='#eec27f'
 for(let d of [.36,.425,.95,1.01,3.32,3.398,3.43,3.58,3.625,4.13,4.22,4.64])loop(d,gold,s*(d===3.43?.017:.006))
 for(let i=0;i<16;i++){
  let a=i*TAU/16,d=i%2?.91:1.34
  fill(g,[q(a-.24,.366),q(a,d),q(a,.412)],'#9b7755')
  fill(g,[q(a+.24,.366),q(a,d),q(a,.412)],'#58454a')
  line(g,[q(a-.05,3.4),q(a,3.11),q(a+.05,3.4)],gold,.008*s)
  fill(g,[q(a-.016,3.52),q(a,3.398),q(a+.016,3.52),q(a,3.61)],lit)
 }
 for(let i=0;i<112;i++){
  let a=i*TAU/112,u=[q(a-.01,3.535),q(a-.007,3.47),q(a+.006,3.538),q(a+.009,3.47)]
  if(i%7)line(g,u.slice(i%2,i%3?4:3),rgb('ffcc87',.53),s*.008)
 }
 const shadow=g.createRadialGradient(w*.5,h*.48,0,w*.5,h*.53,w*.62)
 shadow.addColorStop(0,'#28446f08');shadow.addColorStop(1,'#070a19b9');g.fillStyle=shadow;g.fillRect(0,0,w,h)
 let p=P([0,.01,-2.75]);g.globalCompositeOperation='lighter';glow(g,p[0],p[1],s*1.94,'589dd1',.22,.77);g.globalCompositeOperation='source-over'
}
export function court(g,cam,fast=false){
 let {w,h,pitch,yaw,project:P}=cam
 let horizon=min(h*.61,P([0,0,-4.82])[1]+.015*h)
 if(pitch>.7)horizon=.39*h
 vista(g,w,h,yaw,horizon,fast)
 paving(g,cam,fast)
}
export function braziers(g,cam,t){
 let {w,h,project:P,pitch,scale:s}=cam
 if(pitch>.72)return
 for(let side of [-1,1]){
  let p=P([side*3.46,0,-1.93]),x=p[0],y=p[1],u=p[3]
  if(x<-u*.4||x>w+.4*u)continue
  g.save();g.translate(x,y);g.scale(u,u)
  for(let i=-1;i<=1;i++) {
   let a=i*.133;fill(g,[[a-.042,0],[a+.042,0],[.058,-.719],[-.058,-.719]],'#161425')
  }
  for(let i=0;i<5;i++){let y=-.694-.035*i,d=.12+i*.041
   fill(g,[[-d+.02,y+.04],[d-.02,y+.04],[d,y],[-d,y]],i%2?'#422131':'#251b28')
   g.fillStyle='#b56738';g.fillRect(-d,y,2*d,.008)
  }
  g.globalCompositeOperation='lighter'
  glow(g,0,-.89,.94,'ff6729',.50);glow(g,0,-.9,.42,'ff7c29',.53)
  for(let i=0;i<27;i++){
   let a=t*(6+hash(i)*8)+i,x=(hash(3*i)-.5)*.365,H=.13+.09*cos(a)+.21*(1-Math.abs(x)*5)
   fill(g,[[x-.042,-.84],[x+.05,-.84],[x+.05*sin(a),-.83-H*.52],[x+.072*cos(a+.8),-.84-H],[x-.06,-.88]],i%3?'#f868104f':'#ffd5579c')
  }
  for(let j=0;j<18;j++){
   let k=(t*.53+hash(j))%1
   dot2(g,(hash(j*4)-.5)*.38+k*.16+sin(t+j)*.04,-.91-k*.99,.009,rgb('ff9e44',1-k),.014)
  }
  glow(g,0,0,.58,'f67637',.27,.55);g.restore()
 }
}
