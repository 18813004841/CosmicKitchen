// Draw the battle HUD at double resolution with @napi-rs/canvas.
const {createCanvas}=require('@napi-rs/canvas')
const fs=require('node:fs'),path=require('node:path')
let c,g
function start(w,h){c=createCanvas(w,h);g=c.getContext('2d')}
function save(name){fs.writeFileSync(path.join(__dirname,'../../Assets/Art/Resources/',name+'.png'),c.toBuffer('image/png'))}
function polygon(points,color){
 g.fillStyle=color;g.beginPath()
 for(let i=0;i<points.length;i+=2)g.lineTo(points[i],points[i+1])
 g.closePath();g.fill()
}
function metal(x,y,w,h,colors){
 const a=g.createLinearGradient(x,y,x+w,y+h)
 colors.forEach((v,i)=>a.addColorStop(i/(colors.length-1),v))
 return a
}
const brass=['#4f3020','#fff0cf','#8a5b38','#c29767','#664932','#e3c69a','#67472e']
function plate(x,y,w,h,cut){
 g.save();g.translate(x,y)
 function layer(d,col){
  const t=cut+d*.5
  polygon([d,t,t,d,w-t,d,w-d,t,w-d,h-t,w-t,h-d,t,h-d,d,h-t],col)
 }
 layer(0,'#100e0c');layer(4,metal(0,0,w,h,brass));layer(10,'#332015')
 layer(14,metal(0,0,w,h,brass));layer(16,metal(0,0,0,h,['#141110','#2f2923','#191511']))
 let seed=25
 const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
 for(let i=0;i<w*h*.28;i++){
  g.fillStyle=rand()<.5?'#fff2cf0b':'#00000016'
  g.fillRect(18+rand()*(w-40),18+rand()*(h-40),rand()*4,rand()*3)
 }
 g.restore()
}
function disc(x,y,r,col){
 g.fillStyle=col;g.beginPath();g.arc(x,y,r,0,Math.PI*2);g.fill()
}
start(1024,1024)
plate(0,0,720,280,38)
g.fillStyle=metal(38,0,644,0,['#6f482500','#d3a06c','#986335','#d3a06c','#6f482500'])
g.fillRect(38,140,644,3)
plate(0,304,600,600,36)
for(let i=0;i<4;i++){
 g.save();g.translate(300,604);g.rotate(i*Math.PI/2);g.translate(-300,-300)
 polygon([5,74,5,35,35,5,74,5,63,26,45,26,26,45,26,63],metal(0,0,60,60,brass))
 disc(22,22,6,'#28180f');disc(21,21,4,'#f5d8aa');g.restore()
}
disc(818,512,202,'#f3e9d862');disc(818,512,197,'#f3e9d817')
g.globalCompositeOperation='destination-out';disc(818,512,197,'#000');g.globalCompositeOperation='source-over'
disc(818,512,197,'#1a171440')
for(let i=0;i<4;i++){
 g.save();g.translate(818,512);g.rotate(i*Math.PI/2)
 polygon([-9,-166,0,-184,9,-166],'#fff7ead0');g.restore()
}
disc(820,832,128,'#f8f1e792')
g.globalCompositeOperation='destination-out';disc(820,832,120,'#000');g.globalCompositeOperation='source-over'
disc(820,832,120,metal(0,720,0,220,['#fff8ee67','#decdb63a']))
polygon([812,24,870,138,812,116,754,138],'#072a2a')
polygon([812,36,861,129,812,109,763,129],'#3fffd7')
save('Home/FieldHUD')
start(256,256)
const iron=metal(52,0,30,0,['#0c1015','#514337','#282521','#0a0e16'])
g.fillStyle=iron;g.fillRect(56,40,23,186)
for(const [y,w,h] of [[220,62,20],[209,46,13],[173,34,40],[165,40,10],[41,36,18],[27,30,19]]){
 g.fillStyle=metal(67-w/2,0,w,0,['#15181d','#645747','#15141a','#423325'])
 g.fillRect(67-w/2,y,w,h)
}
g.strokeStyle='#19161a';g.lineWidth=17;g.beginPath();g.moveTo(67,56);g.quadraticCurveTo(133,1,159,58);g.stroke()
const glow=g.createRadialGradient(159,87,7,159,87,87)
glow.addColorStop(0,'#ffea96');glow.addColorStop(.38,'#ff8a1d83');glow.addColorStop(1,'#ff630000')
disc(159,87,87,glow);disc(159,87,25,'#ffba3a');disc(159,84,21,'#fff4aa')
polygon([106,83,143,52,174,52,212,83],metal(116,0,84,0,['#30241a','#8b7053','#211816','#342e23']))
g.fillStyle='#2b1a10';g.fillRect(105,80,108,7)
save('World/StreetLamp')
