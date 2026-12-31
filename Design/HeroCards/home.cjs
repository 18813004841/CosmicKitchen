// Refresh the compact gallery from the final game cards. Run with node and sharp.
const sharp=require('sharp'),fs=require('node:fs')
process.chdir(__dirname+'/../../Assets/Art')
fs.mkdirSync('Resources/Home',{recursive:true})
async function build(){
 const sky=sharp('Resources/ShelterLoading.png')
 const {width,height}=await sky.metadata()
 const shade=Buffer.from('<svg width="1024" height="256"><defs><linearGradient id="a"><stop stop-color="#0d1528" stop-opacity=".95"/><stop offset=".68" stop-color="#10182a" stop-opacity=".04"/></linearGradient><linearGradient id="b" x2="0%" y2="100%"><stop stop-color="#0d1528"/><stop offset=".28" stop-color="#0d1528" stop-opacity="0"/><stop offset=".66" stop-color="#0d1528" stop-opacity="0"/><stop offset="1" stop-color="#0d1528"/></linearGradient></defs><rect width="1024" height="256" fill="url(#a)"/><rect width="1024" height="256" fill="url(#b)"/></svg>')
 await sky.extract({left:0,top:Math.floor(height*.105),width,height:Math.floor(height*.17)})
  .resize(1024,256,{fit:'fill'}).composite([{input:shade}]).jpeg({quality:95}).toFile('Resources/Home/Sunset.jpg')
 const tiles=[]
 for(let n=0;n<36;n++){
  const input=await sharp('HeroCards/Fronts/'+(1001+n)+'.png').resize(252,368).flatten({background:'#101a2c'}).png().toBuffer()
  tiles.push({input,left:2+n%8*256,top:2+Math.floor(n/8)*372})
 }
 await sharp({create:{width:2048,height:2048,channels:3,background:'#101a2c'}})
  .composite(tiles).jpeg({quality:91,chromaSubsampling:'4:4:4'}).toFile('Resources/Home/Cards.jpg')
}
build()
