// Run with Node and @napi-rs/canvas. Portraits.png is a 4 × 2 atlas.
const {createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
const fs=require('node:fs')
process.chdir(__dirname)
const heroes=[
 ['小黑','无','#dce2ef','#495264','M0 -24 21 -12 21 12 0 24 -21 12 -21 -12Z M0 -15 -13 -7 -13 7 0 15 13 7 13 -7Z'],
 ['曙锋','光','#9efff4','#146078','M0 -29 6 -8 20 -19 10 -5 27 0 10 5 20 19 6 8 0 29 -6 8 -20 19 -10 5 -27 0 -10 -5 -20 -19 -6 -8Z'],
 ['夜刃','暗','#deaaff','#532591','M8 -23 A24 24 0 1 0 23 9 A19 19 0 0 1 8 -23 M13 -16 16 -8 24 -5 16 -2 13 6 10 -2 2 -5 10 -8Z'],
 ['破军','金','#ffe377','#935108','M0 -26 13 -8 0 24 -13 -8Z M-16 -5 -25 -11 -20 5 -5 22Z M16 -5 25 -11 20 5 5 22Z'],
 ['青锋','木','#c0ff7e','#28732d','M-19 23 Q-15 13 -8 5 L12 -11 Q3 1 -7 14 C18 17 21 -10 21 -24 C7 -15 -27 -19 -18 10 L-24 20Z'],
 ['沧澜','水','#89e7ff','#105595','M0 -27 C-3 -18 -20 -3 -20 6 A20 20 0 0 0 20 6 C20 -3 3 -18 0 -27 M-12 1 Q-16 17 1 18 Q-9 14 -12 1Z'],
 ['炎斩','火','#ff9962','#a42615','M-5 25 Q-30 15 -15 -9 Q-14 -2 -9 0 Q1 -9 -5 -27 Q11 -20 11 -3 L17 -10 Q30 16 5 25 Q13 14 0 4 Q0 10 -5 14 Q-9 20 -5 25Z'],
 ['岩魁','土','#ffc18a','#80452b','M-26 12 -12 -10 -6 -2 3 -21 26 12 9 12 2 -1 -4 12Z M-20 17 20 17 15 23 -15 23Z']
]
const save=(canvas,file)=>fs.writeFileSync(file+'.png',canvas.toBuffer('image/png'))
const W=384,H=560
async function render(){
 const art=await loadImage('Portraits.png')
 const board=createCanvas(1728,1240), b=board.getContext('2d')
 b.fillStyle='#101421'
 b.fillRect(0,0,board.width,board.height)
 heroes.forEach(([name,element,light,dark,symbol],i)=>{
  const card=createCanvas(W,H), face=card.getContext('2d')
  const frame=createCanvas(W,H), c=frame.getContext('2d')
  function shape(d,fill,stroke,width=2){
   const p=new Path2D(d)
   if(fill){c.fillStyle=fill;c.fill(p,'evenodd')}
   if(stroke){c.strokeStyle=stroke;c.lineWidth=width;c.stroke(p)}
  }
  function gradient(y,h,...colors){
   const g=c.createLinearGradient(0,y,0,y+h)
   colors.forEach((v,j)=>g.addColorStop(j/(colors.length-1),v))
   return g
  }
  function label(value,x,y,size,color){
   c.font='bold '+size+'px "Microsoft YaHei"'
   c.textAlign='center'
   c.fillStyle=color
   c.fillText(value,x,y)
  }
  const outline=new Path2D()
  outline.roundRect(5,5,374,550,27)
  face.save()
  face.clip(outline)
  face.fillStyle='#090b14'
  face.fillRect(0,0,W,H)
  face.drawImage(art,i%4*384+2,Math.floor(i/4)*512+2,380,508,2,2,380,508)
  face.restore()
  c.save()
  c.clip(outline)
  c.fillStyle=gradient(337,166,'#08091500','#08091545','#080915ef','#080915')
  c.fillRect(0,337,W,225)
  c.fillStyle=gradient(439,121,dark+'00',dark+'70')
  c.fillRect(0,439,W,121)
  shape('M22 0H102V85L62 113 22 85Z','#08091896')
  shape('M22 0H102V79L62 106 22 79Z',gradient(0,100,dark,'#0b0e1c'),light,3)
  c.save()
  c.translate(62,49)
  c.shadowBlur=12;c.shadowColor=dark
  shape(symbol,light)
  c.restore()
  shape('M252 0H384V59H277Q268 59 264 50L242 0Z','#090d1deb',light)
  for(const flip of [false,true]){
   c.save()
   if(flip){c.translate(W,0);c.scale(-1,1)}
   shape('M25 458L113 456 121 458 113 460Z M123 458L129 452 135 458 129 464Z',light)
   shape('M0 484L23 515 76 560H0Z',dark,light,3)
   shape('M0 508L51 560H0Z',light)
   c.restore()
  }
  c.restore()
  c.strokeStyle='#060916';c.lineWidth=10;c.stroke(outline)
  c.strokeStyle=gradient(0,H,'#ffffff',light,dark,light,'#fffbeb',dark,light)
  c.lineWidth=6;c.stroke(outline)
  save(frame,'frames/'+(1001+i))
  label('Lv. 1',317,43,29,'#ffffff')
  label(name,192,477,49,'#ffffff')
  label(i?element+'系 · 战士':'无属性 · 初始英雄',192,525,25,light)
  face.drawImage(frame,0,0)
  save(card,''+(1001+i))
  b.drawImage(card,48+i%4*416,44+Math.floor(i/4)*592)
 })
 save(board,'Preview')
}
module.exports=heroes
if(require.main===module){
 fs.mkdirSync('frames',{recursive:true})
 render()
}
