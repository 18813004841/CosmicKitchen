// Decode the entire game's raster inventory and index contact sheets.
import {createRequire} from 'node:module';
import {readdirSync,existsSync,writeFileSync,mkdirSync} from 'node:fs';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const out='../../Builds/CabinPreview/Inventory/';
mkdirSync(out,{recursive:true});
const files=readdirSync('Assets',{recursive:true}).filter(f=>/\.(png|jpg|jpeg|webp|tga)$/i.test(f)).sort();
const rows=['sheet,slot,file,width,height,alpha,meta'];
for(let start=0;start<files.length;start+=144){
 const sheet=1+start/144;
 const tiles=[];
 for(const f of files.slice(start,start+144)){
   const path='Assets/'+f.replaceAll('\\','/');
   const img=sharp(path),m=await img.metadata(),slot=tiles.length;
   rows.push([sheet,slot+1,path,m.width,m.height,m.hasAlpha,existsSync(path+'.meta')].join(','));
   const input=await img.resize(76,76,{fit:'contain',background:'#00000000'}).png().toBuffer();
   tiles.push({input,left:slot%12*80+2,top:Math.floor(slot/12)*80+2});
 }
 await sharp({create:{width:960,height:Math.ceil(tiles.length/12)*80,channels:3,background:'#27415c'}}).composite(tiles).png().toFile(out+sheet+'.png');
}
writeFileSync(out+'inventory.csv',rows.join('\n')+'\n');
console.log(files.length+' assets decoded');
