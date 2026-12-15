// Pack the painted day/night pairs for the shared Unity / desktop projection.
// Run from Game/CosmicKitchen with sharp or SHARP_MODULE as for RoomSkins.mjs.
import {createRequire} from 'node:module';
import {readFileSync,existsSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const root='Assets/Art/Resources/';
const template=readFileSync(root+'Room1Mini.png.meta','utf8');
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
const stars=Array.from({length:180},(_,i)=>{
 const x=(i*97)%512,y=(i*i*37+i*43)%512,r=i%9?1:3;
 return `<path d="M${x} ${y-r}l.65 ${r-.65} ${r-.65} .65 -${r-.65} .65 -.65 ${r-.65} -.65 -${r-.65} -${r-.65} -.65 ${r-.65} -.65Z" fill="white" opacity=".65"/>`;
}).join('');
await save('CabinDust',sharp(svg(512,512,stars)));
const {layers}=await import('./Citrus.mjs');
const liftTiles=[];
// Silhouettes in the centre stool's 220 x 300 source cell. Cut out the spaces
// between the legs too. Day and night paintings share the same registration.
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
async function stoolTile(src,id,n,art){
 const [cx,hip,a,b,path]=stools[id];
 const mask=svg(220,300,`<path d="${path}" fill="white" fill-rule="evenodd"/>`);
 const cell=await sharp(src).extract({left:768*n+276,top:630,width:220,height:300}).png().toBuffer();
 const cut=await sharp(cell).ensureAlpha().composite([{input:mask,blend:'dest-in'}]).png().toBuffer();
 // The cushion and entire crest use a single uniform scale. Only bare
 // leg shafts span the distance between the seat trim and the foot cap.
 const foot=[0,291,294,246,268][id],scale=[0,.87,.92,.83,.83][id];
 const shade=svg(220,330,`<defs><radialGradient id="s"><stop stop-color="#29182a" stop-opacity=".43"/><stop offset="1" stop-color="#29182a" stop-opacity="0"/></radialGradient></defs><ellipse cx="110" cy="271" rx="106" ry="20" fill="url(#s)"/>`);
 if(!id)return blank(220,330).composite([at(shade),at(await art.light(art.stool,n),32,89)]).png().toBuffer();
 const w=Math.round(220*scale),x=110-Math.round(cx*scale);
 const top=Math.max(0,hip-Math.floor(109/scale));
 const start=110-Math.round((hip-top)*scale),joint=110+Math.round((a-hip)*scale);
 const end=272-Math.round((foot-b)*scale);
 const band=async(y,z,p,q)=>at(await piece(cut,0,y,220,z-y,w,q-p),x,p);
 return blank(220,330).composite([at(shade),await band(top,a,start,joint),
  await band(a,b,joint,end),await band(b,300,end,end+Math.round((300-b)*scale))]).png().toBuffer();
}
// The shadow lives on the table transform rather than in the stretchy floor.
const shadow=svg(320,48,`<defs><radialGradient id="shade">
 <stop stop-color="#291228" stop-opacity=".68"/><stop offset=".68" stop-color="#321022" stop-opacity=".33"/>
 <stop offset="1" stop-color="#39112b" stop-opacity="0"/></radialGradient></defs>
 <ellipse cx="160" cy="24" rx="160" ry="24" fill="url(#shade)"/>`);
for(let id=0;id<5;id++){
 const art=await layers(id,{sharp,blank,at,piece,svg});
 const {chair,table}=art;
 const particle=await piece(root+'Room'+(id||4)+'Furnishing.png',384,42,224,224,140,140);
 await save('Suite'+id+'Furniture',blank(720,540).composite([at(chair,450,65),at(table,18,205),at(particle,240,26),at(shadow,20,472)]));
 for(const n of [0,1]){
  const name='Suite'+id+(n?'Night':'Day'),src='Tools/Suite'+id+'.png';
  const tile=key=>art.light(art[key],n);
  stoolTiles.push(at(await stoolTile(src,id,n,art),id*220,n*330));
  await save(name+'Kitchen',sharp(await tile('stage')));
  await save(name+'Dining',sharp(await tile('hall')));
  for(const [state,door] of art.doors.entries())
   liftTiles.push(at(await art.light(door,n),id*144,(2*n+state)*344));
  await save(name+'Mini',blank(720,1080).composite([
   at(await tile('wallMini')),at(await tile('shaft'),600),
   at(await tile('floor'),0,360),at(await tile('apron'),0,486),
   at(await tile('shaftBar'),600,360),at(await tile('wallBar'),0,720)
  ]));
 }
}
await save('CabinLift',blank(720,1376).composite(liftTiles));
// Slide the actual leaves (including handles) behind a stationary arch.
// Transparent centre pixels reveal the passengers and car during closing.
const panels=[],rims=[];
for(let n=0;n<2;n++)for(let id=0;id<5;id++){
 const src=await sharp(root+'CabinLift.png').extract({left:id*144,top:n*688,width:144,height:344}).raw().toBuffer();
 // Draw the fixed arch in front of passengers only after they cross the sill.
 const rim=await sharp(root+'CabinLift.png').extract({left:id*144,top:n*688+344,width:144,height:344})
  .composite([{input:svg(144,344,'<path d="M16 327V149 A56 56 0 0 1 128 149V327Z" fill="white"/>'),blend:'dest-out'}]).png().toBuffer();
 rims.push(at(rim,id*144,n*344));
 for(let frame=0;frame<16;frame++){
  const gap=Math.round(frame*56/16);
  const data=Buffer.alloc(112*234*4);
  for(let y=0;y<234;y++)for(let x=0;x<112;x++){
   const dx=x+.5-56,dy=Math.min(0,y+.5-56);
   if(Math.abs(dx)<gap || dx*dx+dy*dy>56*56)continue;
   const sx=x+16+(dx<0?gap:-gap);
   // Keep the lintel lamp at the crown instead of splitting it into two.
   const sy=y+93+(gap>0&&y<24?Math.round((24-y)*.96):0);
   const source=(sy*144+sx)*4;
   data.set(src.subarray(source,source+4),(y*112+x)*4);
  }
  const tile=await sharp(data,{raw:{width:112,height:234,channels:4}}).resize(96,200,{fit:'fill'}).png().toBuffer();
  panels.push(at(tile,frame*100+2,(id+5*n)*204+2));
 }
}
await save('LiftPanels',blank(1600,2040).composite(panels));
await save('LiftRim',blank(720,688).composite(rims));
await save('CabinStools',blank(1100,660).composite(stoolTiles));
for(let i=0;i<6;i++){
 const sky=await piece('Tools/CabinSkies.png',i%3*418+2,Math.floor(i/3)*627+2,414,623,416,624);
 await save('OrbitSky'+i,sharp(sky));
}
await (await import("./DeckSprites.mjs")).deckSprites(sharp);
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
await save('CabinRim',sharp(svg(720,80,`<defs><linearGradient id="brass">
  <stop stop-color="#954323"/><stop offset=".18" stop-color="#fdce72"/><stop offset=".24" stop-color="#fffed5"/>
  <stop offset=".53" stop-color="#dfa452"/><stop offset=".78" stop-color="#fff8cd"/><stop offset="1" stop-color="#b76d39"/>
  </linearGradient><linearGradient id="shine" x2="0" y2="1">
  <stop stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#ffe7b2" stop-opacity=".15"/></linearGradient></defs>
  <rect width="720" height="76" fill="url(#shine)"/>
  <path d="M0 77H720" stroke="url(#brass)" stroke-width="5"/>`)));
