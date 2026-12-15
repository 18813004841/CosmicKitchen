const sharp=require('sharp');
const {render,prepare,shapes}=require('./crew.cjs');
process.chdir(__dirname);
require('fs').mkdirSync('../../Library/CrewChecks',{recursive:true});
(async()=>{
const pics=[];
for(const [j,id] of Object.keys(shapes).entries()){
 const p=await prepare(id);
 for(const [k,n] of ['Front','Back','Right'].entries()){
 const buf=await render(p,n,+(process.argv[2]||0)/24).png().toBuffer();
 pics.push({input:buf,left:k*390,top:j*443});
 }
}
await sharp({create:{width:1292,height:1841,channels:3,background:'#eff4f9'}}).composite(pics).png().toFile('../../Library/CrewChecks/poses.png')
})()
