// Pack the in-game carousel in ID order. Run from project root like lineup.cjs.
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const fs=require('node:fs')
const dir='Assets/Art/Resources/Formation'
fs.mkdirSync(dir,{recursive:true})
async function build(){
 const {units}=JSON.parse(fs.readFileSync('Assets/Configs/Resources/Battle.json','utf8'))
 const cards=createCanvas(1536,1920),c=cards.getContext('2d')
 const colors={'无':'#a99ac7','光':'#f1d498','暗':'#b796db','木':'#87c897','火':'#e88766','土':'#c89276','金':'#ffbb54','水':'#74c5ee'}
 for(const u of units.filter(u=>u.kind==='Hero')){
  const n=u.id-1001
  if(n<0||n>=36)throw Error(u.id)
  c.save()
  c.translate((n%6)*256,Math.floor(n/6)*320)
  c.fillStyle=colors[u.element]
  c.beginPath();c.rect(0,0,256,320);c.fill();c.clip()
  c.drawImage(await loadImage(__dirname+'/Custom/Heroes/'+u.id+'.png'),-53,-27,383,558)
  c.restore()
 }
 fs.writeFileSync(dir+'/Cards.jpg',cards.toBuffer('image/jpeg',95))
 const stage=createCanvas(1080,1114),b=stage.getContext('2d')
 b.drawImage(await loadImage(__dirname+'/../world-lv02-autumn.png'),0,0,941,690,0,0,1080,1114)
 const shade=b.createLinearGradient(0,0,0,1114)
 shade.addColorStop(0,'#11201850');shade.addColorStop(1,'#07181710')
 b.fillStyle=shade;b.fillRect(0,0,1080,1114)
 fs.writeFileSync(dir+'/Autumn.jpg',stage.toBuffer('image/jpeg',95))
}
build()
