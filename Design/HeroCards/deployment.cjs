// Run with node and @napi-rs/canvas. Each wide portrait has room for a solo deployment.
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const fs=require('node:fs')
process.chdir(__dirname)
const atlas=createCanvas(4096,4096),g=atlas.getContext('2d')
g.scale(2,2)
const palette=['#766583','#dfbf73','#805697','#dfaa56','#4b8459','#4a81a6','#bb6240','#95715c']
function shade(y,end,first,last){
 const fill=g.createLinearGradient(0,y,0,end)
 fill.addColorStop(0,first);fill.addColorStop(1,last)
 g.fillStyle=fill;g.fillRect(0,y,512,end-y)
}
async function build(){
 const worlds=await Promise.all([0,1,2,3].map(n=>loadImage('Scenes/land'+n+'.png')))
 for(let n=0;n<36;n++){
  const hero=await loadImage('Custom/Heroes/'+(1001+n)+'.png')
  const element=n===0?0:1+(n-1)%7
  const scene=[13,0,5,3,4,19,21,6][element]
  const image=worlds[Math.floor(scene/9)],d=image.width/3
  g.save();g.translate(n%4*512,Math.floor(n/4)*227)
  g.beginPath();g.rect(0,0,512,227);g.clip()
  shade(0,227,palette[element],'#251d29')
  g.globalAlpha=.54
  g.drawImage(image,scene%3*d,(Math.floor(scene/3)%3+.04)*d,d,.91*d,0,-86,512,466)
  g.globalAlpha=1
  shade(0,227,'#17131311','#130b1288')
  g.save();g.shadowColor='#030204b0';g.shadowBlur=10;g.shadowOffsetY=4
  g.drawImage(hero,144,-26,224,224*560/384);g.restore()
  shade(138,227,'#07060800','#090707ff')
  g.restore()
 }
 fs.writeFileSync('../../Assets/Art/Resources/Formation/Lineup.jpg',atlas.toBuffer('image/jpeg',95))
}
build()
