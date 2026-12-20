// Regenerate daytime kitchens and controls from the source paintings.
import {createRequire} from 'node:module';
import {readFileSync,existsSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const root='Assets/Art/Resources/';
const template=readFileSync(root+'Suite0DayKitchen.png.meta','utf8');
const blank=(width,height)=>sharp({create:{width,height,channels:4,background:'#00000000'}});
const piece=(file,left,top,width,height,w,h)=>sharp(file).extract({left,top,width,height}).resize(w,h,{fit:'fill'}).png().toBuffer();
const at=(input,left=0,top=0)=>({input,left,top});
const svg=(w,h,body)=>Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}">${body}</svg>`);
async function save(name,art){
 const file=root+name+'.png';
 await art.png().toFile(file);
 if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',template.replace(/^guid: .*/m,'guid: '+createHash('md5').update('CosmicKitchen/'+name).digest('hex')));
}
// Same order as the six live HUD symbols.
const icons=await sharp('Tools/CabinSymbols.png').resize(768,576).png().toBuffer();
const cells=await Promise.all([1,4,5,6,7,9].map(async (k,i)=>at(
 await piece(icons,k%4*192,Math.floor(k/4)*192,192,192,192,192),i%3*192,Math.floor(i/3)*192)));
await save('CabinIcons',blank(576,384).composite(cells));
const {layers}=await import('./Citrus.mjs');
const art=await layers({sharp,blank,at,piece,svg});
const shade=svg(220,330,`<defs><radialGradient id="s"><stop stop-color="#29182a" stop-opacity=".43"/><stop offset="1" stop-color="#29182a" stop-opacity="0"/></radialGradient></defs><ellipse cx="110" cy="271" rx="106" ry="20" fill="url(#s)"/>`);
await save('Suite0DayKitchen',sharp(art.stage));
await save('CabinStools',blank(220,330).composite([at(shade),at(art.stool,32,89)]));
// Neutral highlight layers keep the gold, mint and berry controls tintable.
await save('ButtonGlass',sharp(svg(240,72,`<defs>
 <linearGradient id="gloss" x2="0" y2="1">
 <stop stop-color="#fff" stop-opacity=".56"/><stop offset=".46" stop-color="#fff" stop-opacity=".04"/>
 <stop offset=".55" stop-color="#982e13" stop-opacity=".03"/><stop offset="1" stop-color="#7d3119" stop-opacity=".2"/>
 </linearGradient></defs>
 <rect x="2" y="2" width="236" height="68" rx="34" fill="url(#gloss)"/>
 <path d="M24 10Q31 6 43 7H196" stroke="white" stroke-linecap="round" stroke-width="3" opacity=".7" fill="none"/>
 <ellipse cx="17" cy="17" rx="4" ry="3" fill="white" opacity=".6"/>`)));
await save('CabinPlate',sharp(svg(144,144,`<defs><radialGradient id="china">
 <stop stop-color="#ffffff"/><stop offset=".69" stop-color="#fff5e1"/><stop offset=".78" stop-color="#eed1ac"/>
 <stop offset=".85" stop-color="#fff6dc"/><stop offset=".97" stop-color="#fffdf6"/><stop offset="1" stop-color="#c78650"/>
 </radialGradient></defs><circle cx="72" cy="72" r="70" fill="url(#china)"/>
 <circle cx="72" cy="72" r="65" stroke="#e8b568" stroke-width="2" fill="none"/>`)));
