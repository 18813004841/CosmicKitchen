const fs=require('node:fs')
const sharp=require('sharp')
process.chdir(__dirname+'/Custom')
async function pack(){
 const cards=JSON.parse(fs.readFileSync('cards.json','utf8'))
 for(const d of cards){
  for(const k of ['background','overlay']){
   const bytes=await sharp(d[k]).webp({quality:95,alphaQuality:100}).toBuffer()
   d[k]='data:image/webp;base64,'+bytes.toString('base64')
  }
 }
 const html=fs.readFileSync('../editor.html','utf8')
 fs.writeFileSync('换背景.html',html.replace('/*CARDS*/',()=>JSON.stringify(cards)))
}
pack()
