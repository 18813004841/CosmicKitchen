// Run with Node, @napi-rs/canvas and sharp. Requires Microsoft YaHei.
const {createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
const fs=require('node:fs')
const sharp=require('sharp')
const styles=require('./render.cjs')
process.chdir(__dirname)
const units=require('../../Assets/Configs/Resources/Battle.json').units.filter(d=>d.kind==='Hero')
const skins=['Original','Sunlight','Phantom','Gold','Forest','Water','Fire','Earth']
const jobs={Starter:'Fist',Warrior:'Sword',Archer:'Arrow',Healer:'Heal',Warlock:'Bless',Mage:'Fireball'}
const output='Custom'
// Atlas boundaries follow the artwork where a weapon crosses a grid line.
const cuts={
 Heroes:['M0 512H370V660L303 714 292 735 261 748 330 770 348 840V1024H0Z','M370 512H768V1024H348V840L330 770 261 748 292 735 303 714 370 660Z','M768 512H1155V1024H768Z','M1155 512H1536V1024H1155Z'],
 Archer:['M0 512H366V1024H0Z','M366 512H748V1024H366Z','M748 512H1174V1024H748Z','M1174 512H1536V1024H1174Z'],
 Mage:['M0 512H381V1024H0Z','M381 512H760V720L749 759V1024H381Z','M760 512H1163V1024H749V759L760 720Z','M1163 512H1536V1024H1163Z']
}
function pose(atlas,src,i){
 const a=createCanvas(1536,1024),c=a.getContext('2d')
 let x=i%4*384,y=i<4?0:512
 if(src==='Healer'&&i>=4&&i<=5){
  c.beginPath();c.rect(i===4?0:368,512,i===4?368:400,512);c.clip()
 }else if(i>=4&&cuts[src]) c.clip(new Path2D(cuts[src][i-4]))
 else{
  if(src==='Archer'&&i===2)x-=7
  c.beginPath();c.rect(x,y,src==='Archer'&&i===1?369:src==='Archer'&&i===2?391:384,512);c.clip()
 }
 c.drawImage(atlas,0,0)
 const alpha=c.getImageData(0,0,1536,1024).data
 let l=1536,r=0,t=1024,b=0
 for(let k=3;k<alpha.length;k+=4)if(alpha[k]>100){
  const px=(k>>2)%1536,py=Math.floor(k/6144)
  l=Math.min(l,px);r=Math.max(r,px);t=Math.min(t,py);b=Math.max(b,py)
 }
 const scale=Math.min(326/(r-l),345/(b-t))
 const body=layer(),ctx=body.getContext('2d')
 const center=src==='Heroes'&&i===5?279:245
 ctx.drawImage(a,192-(l+r)*scale/2,center-(t+b)*scale/2,1536*scale,1024*scale)
 return body
}
async function scenery(index,atlases){
 const n=Math.floor(index/9),col=index%3,row=Math.floor(index/3)%3
 const atlas=atlases['land'+n]??=await loadImage('Scenes/land'+n+'.png')
 const y=n===2?[0,398,794,1254]:[0,418,836,1254]
 const a=layer(),c=a.getContext('2d')
 c.beginPath();c.roundRect(8,8,368,544,22);c.clip()
 c.fillStyle='#0a0d19';c.fillRect(0,0,384,560)
 c.drawImage(atlas,418*col+4,y[row]+4,410,y[row+1]-y[row]-8,8,8,368,446)
 return a
}
function save(image,file){
 const path=output+'/'+file+'.png'
 fs.mkdirSync(require('node:path').dirname(path),{recursive:true})
 fs.writeFileSync(path,image.toBuffer('image/png'))
}
function layer(w=384,h=560){
 const a=createCanvas(w*2,h*2)
 a.getContext('2d').scale(2,2)
 return a
}
async function badge(job,role){
 const a=layer(140,52),c=a.getContext('2d')
 const shape=new Path2D('M3 14L14 3H137L126 40 115 49H3Z')
 const g=c.createLinearGradient(0,0,0,52)
 g.addColorStop(0,'#30374b');g.addColorStop(1,'#080c18')
 c.lineJoin='round';c.lineWidth=5;c.strokeStyle='#060916';c.stroke(shape)
 c.fillStyle=g;c.fill(shape);c.strokeStyle='#ffdfa1';c.lineWidth=1.8;c.stroke(shape)
 const mark=await loadImage('../../Assets/Art/Resources/SkillArt/'+jobs[job]+'.png')
 c.save();c.translate(28,26)
 if(job==='Warrior'||job==='Archer')c.rotate(-Math.PI/4)
 c.drawImage(mark,-19,-19,38,38);c.restore()
 c.fillStyle='#ffebbd';c.font='bold 29px "Microsoft YaHei"';c.textAlign='center'
 c.fillText(job==='Starter'?'初始':role,83,36)
 save(a,'Badges/'+job)
 return a
}
async function build(){
 const cards=[],manifest=[],badges={},atlases={}
 for(const d of units){
  const i=skins.indexOf(d.skin),job=d.job==='无'?'Starter':d.job
  if(!jobs[job]||styles[i]?.[1]!==d.element)throw Error('Check unit '+d.id)
  const [, ,color,dark,icon]=styles[i]
  const src=job==='Warrior'||job==='Starter'?'Heroes':job
  const atlas=atlases[src]??=await loadImage('Scenes/'+src+'.png')
  const tag=badges[job]??=await badge(job,d.role)
  const card=layer(),overlay=layer(),c=overlay.getContext('2d')
  const part=async n=>c.drawImage(await loadImage('Parts/'+d.skin+'/'+n+'.png'),0,0,384,560)
  const background=await scenery(d.id-1001,atlases)
  save(background,'Backgrounds/'+d.id)
  c.save();c.beginPath();c.roundRect(8,8,368,544,22);c.clip()
  const fade=c.createLinearGradient(0,0,0,451)
  fade.addColorStop(0,'#05071a10');fade.addColorStop(.35,'#05071a45')
  fade.addColorStop(.7,'#05071a48');fade.addColorStop(1,'#080a19fa')
  c.fillStyle=fade;c.fillRect(0,0,384,452)
  c.fillStyle='#080a19';c.fillRect(0,452,384,108)
  c.translate(192,407);c.scale(1,.135)
  const g=c.createRadialGradient(0,0,0,0,0,162)
  g.addColorStop(0,color+'88');g.addColorStop(1,dark+'00')
  c.fillStyle=g;c.fillRect(-165,-165,330,330)
  for(const radius of [134,149]){
   c.beginPath();c.arc(0,0,radius,0,Math.PI*2);c.lineWidth=3;c.strokeStyle=color+'ab';c.stroke()
  }
  c.restore()
  const body=d.id===1003?await loadImage('Sets/Heroes/1003.png'):pose(atlas,src,i)
  if(d.id===1003)fs.copyFileSync('Sets/Heroes/1003.png',output+'/Heroes/1003.png')
  else save(body,'Heroes/'+d.id)
  c.save();c.shadowBlur=27;c.shadowColor='#08091cde';c.shadowOffsetY=8
  c.drawImage(body,0,0,384,560);c.restore()
  await part('Frame')
  c.drawImage(tag,17,18,140,52)
  c.save();c.translate(137,490);c.scale(.78,.78)
  c.fillStyle=color;c.shadowColor=dark;c.shadowBlur=15;c.fill(new Path2D(icon),'evenodd');c.restore()
  c.fillStyle='#fffdf7';c.font='bold 42px "Microsoft YaHei"';c.textAlign='center'
  c.fillText(d.name,220,505)
  save(overlay,'Overlays/'+d.id)
  for(const a of [background,overlay])card.getContext('2d').drawImage(a,0,0,384,560)
  save(card,'Fronts/'+d.id)
  cards.push(card)
  manifest.push({id:d.id,name:d.name,role:d.role,element:d.element,front:'Fronts/'+d.id+'.png',badge:'Badges/'+job+'.png',back:'Backs/'+d.skin+'.png',hero:'Heroes/'+d.id+'.png',frame:'Frames/'+d.skin+'.png',background:'Backgrounds/'+d.id+'.png',overlay:'Overlays/'+d.id+'.png'})
  fs.mkdirSync(output+'/Backs',{recursive:true})
  fs.copyFileSync('Parts/'+d.skin+'/Back.png',output+'/Backs/'+d.skin+'.png')
 }
 for(const skin of skins)for(const layer of ['Frame']){
  fs.mkdirSync(output+'/'+layer+'s',{recursive:true})
  fs.copyFileSync('Parts/'+skin+'/'+layer+'.png',output+'/'+layer+'s/'+skin+'.png')
 }
 // Only the final textures belong in the game project.
 const art='../../Assets/Art/HeroCards/'
 for(const file of new Set(manifest.flatMap(d=>[d.front,d.background,d.overlay]))){
  fs.mkdirSync(require('node:path').dirname(art+file),{recursive:true})
  await sharp(output+'/'+file).resize(file.startsWith('Badges/')?140:384).png().toFile(art+file)
 }
 fs.writeFileSync(output+'/cards.json',JSON.stringify(manifest,null,2))
 function grid(name,items,cols,w){
  const h=w*560/384,g=w/12
  const a=createCanvas((w+g)*cols+g,(h+g)*Math.ceil(items.length/cols)+g),c=a.getContext('2d')
  c.fillStyle='#141928';c.fillRect(0,0,a.width,a.height)
  c.imageSmoothingQuality='high'
  items.forEach((card,j)=>c.drawImage(card,g+j%cols*(w+g),g+Math.floor(j/cols)*(h+g),w,h))
  save(a,name)
 }
 grid('Preview',[0,1,9,17,25,33].map(i=>cards[i]),3,384)
 grid('All',cards,6,288)
 await sharp(output+'/All.png').resize(972).toFile(output+'/Overview.png')
}
build()
