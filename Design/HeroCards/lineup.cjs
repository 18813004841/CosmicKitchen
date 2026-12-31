const {createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
const fs=require('node:fs')
const heroes=require('./render.cjs')
process.chdir(__dirname)
const skins=['Original','Sunlight','Phantom','Gold','Forest','Water','Fire','Earth']
async function render(){
 const sprites=await loadImage('Heroes.png')
 const board=createCanvas(1728,1240),b=board.getContext('2d')
 b.fillStyle='#101421';b.fillRect(0,0,1728,1240)
 fs.mkdirSync('Lineup',{recursive:true})
 for(const [i,[name,element,color,dark,icon]] of heroes.entries()){
  const card=createCanvas(768,1120),c=card.getContext('2d')
  c.scale(2,2)
  const draw=async file=>c.drawImage(await loadImage('Parts/'+skins[i]+'/'+file+'.png'),0,0,384,560)
  await draw('Base')
  for(const [x,y] of [[110,415],[270,396]]){
   c.save();c.translate(x,y);c.scale(1,.17)
   const g=c.createRadialGradient(0,0,0,0,0,69)
   g.addColorStop(0,'#020316ed');g.addColorStop(1,'#02031600')
   c.fillStyle=g;c.fillRect(-70,-70,140,140);c.restore()
  }
  const scale=[.78,.78,.78,.755,.75,.727,.75,.75][i]
  const end=[494,497,495,494,501,499,501,499][i]
  c.drawImage(sprites,i%4*384,Math.floor(i/4)*512,384,512,192-192*scale,417-end*scale,384*scale,512*scale)
  await draw('Frame')
  c.save();c.translate(137,490);c.scale(.78,.78)
  c.fillStyle=color;c.shadowColor=dark;c.shadowBlur=15;c.fill(new Path2D(icon),'evenodd');c.restore()
  c.fillStyle='#fffdf7';c.font='bold 42px "Microsoft YaHei"';c.textAlign='center'
  c.fillText(name,220,505)
  fs.writeFileSync('Lineup/'+(1001+i)+'.png',card.toBuffer('image/png'))
  b.imageSmoothingQuality='high'
  b.drawImage(card,48+i%4*416,44+Math.floor(i/4)*592,384,560)
 }
 fs.writeFileSync('Lineup/Preview.png',board.toBuffer('image/png'))
}
render()
