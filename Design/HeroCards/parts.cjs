// Run with Node and @napi-rs/canvas. All layers share an origin.
const {createCanvas,Path2D}=require('@napi-rs/canvas')
const fs=require('node:fs')
const heroes=require('./render.cjs')
process.chdir(__dirname)
const W=384,H=560,ink='#080d1a',white='#fffbed'
const names=['Original','Sunlight','Phantom','Gold','Forest','Water','Fire','Earth']
function sheet(cols,rows,w){
 const h=w*H/W,g=w/8
 const a=createCanvas(cols*(w+g)+g,rows*(h+g)+g),b=a.getContext('2d')
 b.fillStyle='#1c2231'; b.fillRect(0,0,a.width,a.height)
 return {put:(im,i)=>b.drawImage(im,g+i%cols*(w+g),g+Math.floor(i/cols)*(h+g),w,h),save:n=>save(a,n)}
}
function save(im,n){fs.writeFileSync('Parts/'+n+'.png',im.toBuffer('image/png'))}
const front=sheet(4,2,288),backs=sheet(4,2,288),study=sheet(4,1,384)
heroes.forEach(([,attr,L,D,icon],i)=>{
 const folder=names[i]+'/'
 fs.mkdirSync('Parts/'+folder,{recursive:true})
 let c
 function layer(){
  const a=createCanvas(W*2,H*2)
  c=a.getContext('2d');c.scale(2,2);c.lineJoin='round'
  return a
 }
 function p(path,f,s,w=1){
  const q=typeof path==='string'?new Path2D(path):path
  if(f){c.fillStyle=f;c.fill(q,'evenodd')}
  if(s){c.strokeStyle=s;c.lineWidth=w;c.stroke(q)}
 }
 function grad(g,...colors){colors.forEach((v,j)=>g.addColorStop(j/(colors.length-1),v));return g}
 const v=(a,b,...colors)=>grad(c.createLinearGradient(0,a,0,b),...colors)
 const glow=(x,y,r,...colors)=>grad(c.createRadialGradient(x,y,0,x,y,r),...colors)
 const rect=d=>{let q=new Path2D();q.roundRect(d,d,W-2*d,H-2*d,Math.max(4,30-d));return q}
 function circle(x,y,r,...args){const q=new Path2D();q.arc(x,y,r,0,2*Math.PI);p(q,...args)}
 function mirror(fn){for(let x of [1,-1])for(let y of [1,-1]){
  c.save();c.translate(x<0?W:0,y<0?H:0);c.scale(x,y);fn();c.restore()
 }}
 function jewel(x,y,r){
  c.save();c.translate(x,y);c.scale(r/20,r/20)
  p('M0 -25 20 0 0 25 -20 0Z',ink,L,2)
  p('M0 -20 16 0 0 20 -16 0Z',D)
  p('M-16 0 0 -20 0 5Z',white)
  p('M16 0 0 -20 0 5Z',L)
  p('M16 0 0 20 0 5Z',L+'88')
  c.restore()
 }
 const base=layer()
 c.save();c.clip(rect(8))
 c.fillStyle=glow(192,223,335,L,D,ink);c.fillRect(0,0,W,H)
 for(let j=0;j<32;j++){
  c.save();c.translate(192,300);c.rotate(j*Math.PI/16)
  p('M0 0 -40 -420 12 -420Z','#fff5ce0b');c.restore()
 }
 for(const r of [125,132,158])circle(192,215,r,null,L+'50',1)
 let seed=123
 function rand(){seed=seed*16807%2147483647;return seed/2147483647}
 for(let j=0;j<76;j++){
  let x=rand()*384,y=rand()*425,r=rand()*2+0.6
  if(j%7===0){c.save();c.translate(x,y);p('M0 -8 1 -1 5 0 1 1 0 8 -1 1 -5 0 -1 -1Z',white);c.restore()}
  else circle(x,y,r,L+'aa')
 }
 for(let j=0;j<3;j++){
  let d='M0 560'
  for(let x=0;x<=408;x+=24)d+=' L'+x+' '+(365+j*44-Math.abs(x-192)*.5-rand()*70)
  p(d+'V560Z',v(200,460,ink+['45','88','f0'][j],ink))
 }
 c.translate(192,408);c.scale(1,.16)
 circle(0,0,190,glow(0,0,190,L,D+'99',D+'00'))
 for(let r of [122,137,165])circle(0,0,r,null,L+'af',3)
 c.restore()
 save(base,folder+'Base')
 function rim(){
  p(rect(9),null,ink,18)
  p(rect(9),null,v(0,560,white,L,D,L,white,D,L),12)
  p(rect(12),null,ink,3)
  p(rect(16),null,L,1.5)
  mirror(()=>{
   p('M4 109V29Q4 4 29 4H119L79 14 60 15 15 60 14 79Z',v(0,90,L,D,ink),ink,2)
   p('M8 72V31Q8 8 31 8H72L48 18 18 48Z',ink,L,2)
   p('M14 42V30Q14 14 30 14H42L24 23Z',L)
   p('M18 80L22 58 58 22 83 18 61 26 26 61Z',L)
   p('M28 28L46 20 33 33 20 46Z',white)
   p('M6 200L12 250 21 280H6Z',ink,L,1.5)
  })
  jewel(13,280,7);jewel(371,280,7)
 }
 const frame=layer();rim()
 p('M16 386L54 437H330L368 386V524L348 544H36L16 524Z',v(390,550,D+'44',ink,D),ink,3)
 p('M16 396L58 443H326L368 396V517L341 543H43L16 517Z',v(444,540,D,ink,ink),L,2)
 p('M23 426L56 450H328L361 426 332 456H52Z',L+'88')
 p('M88 539L165 536 192 525 219 536 296 539Z',L)
 jewel(192,538,14)
 p('M144 13H240L225 20 210 21 192 34 174 21 159 20Z',ink,L,2)
 jewel(192,19,11)
 save(frame,folder+'Frame')
 const face=layer()
 c.drawImage(base,0,0,W,H);c.drawImage(frame,0,0,W,H)
 save(face,folder+'Front');front.put(face,i)
 const back=layer()
 p(rect(8),glow(192,280,320,D,ink,'#111629'))
 c.save();c.clip(rect(16))
 for(let x=-576;x<960;x+=32)p('M'+x+' 0l560 560 M'+x+' 0l-560 560',null,L+'15')
 c.restore()
 mirror(()=>{
  p('M30 280V92L92 30H192 M37 280V97L97 37H192',null,L+'99',1.5)
  p('M192 39L42 280 192 81Z',D+'38',L+'99')
  p('M47 202L50 114 113 51 158 50 116 59 60 119Z',L+'b0')
  p('M68 152L70 126 123 72Z',L+'66')
 })
 c.save();c.translate(192,280)
 for(let j=0;j<16;j++){
  if(j)c.rotate(Math.PI/8)
  const t=j%8===0?194:j%4===0?149:j%2===0?134:115
  p('M-17 -85L0 -'+t+' 17 -85Z',D,L,1.5)
  p('M-17 -85L0 -'+t+'V-85Z',L)
 }
 c.rotate(Math.PI/8)
 circle(0,0,100,ink,L,3)
 circle(0,0,91,null,L,1.5)
 for(let j=0;j<48;j++){
  c.rotate(Math.PI/24);p('M0 -88V-81',null,L,j%6?1:4)
 }
 circle(0,0,76,glow(0,0,78,D,ink),L,3)
 c.scale(2.05,2.05);c.shadowBlur=30;c.shadowColor=L+'aa'
 p(icon,v(-25,25,white,L,L))
 c.restore()
 rim();jewel(192,55,16);jewel(192,505,16)
 save(back,folder+'Back');backs.put(back,i)
 if(attr==='火')[frame,base,face,back].forEach((im,j)=>study.put(im,j))
})
front.save('Fronts');backs.save('Backs');study.save('Layers')

