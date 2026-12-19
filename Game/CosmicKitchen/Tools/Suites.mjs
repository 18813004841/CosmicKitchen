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
// Twelve square, aligned, transparent icon cells. Keep small transparent gutters.
await save('CabinIcons',sharp('Tools/CabinSymbols.png').resize(768,576));
const {layers}=await import('./Citrus.mjs');
// Silhouettes in the centre stool's 220 x 300 source cell. Cut out the spaces
// between the legs too.
const stools=[
 [111,50,130,179,
 'M31 54Q31 31 108 29Q191 30 191 54V88Q190 101 135 104V113L128 116V181C204 187 198 214 128 219V237L138 243Q184 249 182 265V276C173 298 50 298 40 276V262Q41 249 86 243L95 237V219C19 214 23 187 95 181V116L87 112V104Q31 101 31 88Z M95 192Q10 201 95 209Z M128 192Q215 201 128 209Z'],
 [114,94,145,204,
 'M26 104Q15 57 111 57Q205 58 200 111L197 123Q197 132 179 134L209 282Q197 294 176 288L172 270L164 268L160 247H75L72 268L65 272L60 289Q34 294 27 282L54 144Q29 149 33 127Q17 112 26 104Z M92 141L80 209H155L141 141Z M78 216L76 231H159L156 216Z'],
 [111,88,153,211,
 'M30 101Q29 70 110 69Q190 70 191 99L190 119L187 121V134Q184 141 164 143L196 288Q180 297 159 291L155 273L148 271L144 251H74L70 273L65 274L61 291Q44 297 32 287L59 143Q34 140 34 132V120L30 117Z M87 146L79 217H140L134 146Z M77 228L75 238H144L141 228Z'],
 [110,143,165,192,
 'M43 130Q17 112 18 82Q19 39 94 35Q111 30 130 36Q190 37 202 78Q207 110 180 130Q189 145 165 150L181 210L190 237Q188 249 165 244L160 227L153 225L150 217H73L68 227L62 228L57 244Q38 248 32 238L42 210L56 150Q30 145 43 130Z M84 152L77 192H144L135 152L118 152L110 163L103 152Z M75 201L74 208H148L145 201Z'],
 [110,142,168,217,
 'M39 131Q36 117 23 104Q5 77 23 65L34 61Q35 31 76 35C88 11 133 10 144 35Q180 31 183 61Q213 72 197 101Q183 114 180 131L182 136V151Q181 161 130 165V216L135 224Q175 230 171 243V255C163 271 57 273 47 254V240Q47 231 83 224L89 217L90 165Q38 161 38 150Z']
];
const stoolTiles=[];
async function stoolTile(src,id,art){
 const [cx,hip,a,b,path]=stools[id];
 const mask=svg(220,300,`<path d="${path}" fill="white" fill-rule="evenodd"/>`);
 const cell=await sharp(src).extract({left:276,top:630,width:220,height:300}).png().toBuffer();
 const cut=await sharp(cell).ensureAlpha().composite([{input:mask,blend:'dest-in'}]).png().toBuffer();
 // The cushion and entire crest use a single uniform scale. Only bare
 // leg shafts span the distance between the seat trim and the foot cap.
 const foot=[0,291,294,246,268][id],scale=[0,.87,.92,.83,.83][id];
 const shade=svg(220,330,`<defs><radialGradient id="s"><stop stop-color="#29182a" stop-opacity=".43"/><stop offset="1" stop-color="#29182a" stop-opacity="0"/></radialGradient></defs><ellipse cx="110" cy="271" rx="106" ry="20" fill="url(#s)"/>`);
 if(!id)return blank(220,330).composite([at(shade),at(art.stool,32,89)]).png().toBuffer();
 const w=Math.round(220*scale),x=110-Math.round(cx*scale);
 const top=Math.max(0,hip-Math.floor(109/scale));
 const start=110-Math.round((hip-top)*scale),joint=110+Math.round((a-hip)*scale);
 const end=272-Math.round((foot-b)*scale);
 const band=async(y,z,p,q)=>at(await piece(cut,0,y,220,z-y,w,q-p),x,p);
 return blank(220,330).composite([at(shade),await band(top,a,start,joint),
  await band(a,b,joint,end),await band(b,300,end,end+Math.round((300-b)*scale))]).png().toBuffer();
}
for(let id=0;id<5;id++){
 const art=await layers(id,{sharp,blank,at,piece,svg});
 stoolTiles.push(at(await stoolTile('Tools/Suite'+id+'.png',id,art),id*220,0));
 await save('Suite'+id+'DayKitchen',sharp(art.stage));
}
await save('CabinStools',blank(1100,660).composite(stoolTiles));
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
