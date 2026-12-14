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
// Align the painted seams with the boarding point, leaving extra trim under the hull rail.
const doorCenters=[187,542,888,1236,1592],liftTiles=[];
// Back of the worktop, front edge, brass trim, window wall, clear floor.
const splits=[[578,604,627,410,927],[606,638,664,416,930],[607,637,660,449,931],[603,633,654,440,888],[588,618,640,399,910]];
const hues=[['#ffdfad','#c99465','#432b39'],['#ffdfcd','#dd9277','#633345'],['#fff7d0','#b0ca89','#16413c'],['#dbfaff','#85b2ed','#183061'],['#efccff','#9660b4','#3b1956']];
// Glass outlines on the 768px source panels, relative to y=126. Follow the
// lamps, foliage and petals in front of the glazing instead of cutting a box.
const windows=[
 [290,'M209 67H565A96.5 96.5 0 0 1 565 260H209A96.5 96.5 0 0 1 209 67Z'],
 [279,'M229 48H576C644 48 692 108 677 174Q649 189 649 226Q617 257 576 257H219Q179 256 150 229Q151 190 120 174Q109 128 134 94Q149 105 139 109Q140 120 150 118L156 112Q173 123 170 109L166 104Q182 90 156 92L159 84L149 89L145 87L136 91Q146 73 170 61Q179 72 184 58L196 63L198 75Q207 80 212 70L219 81L229 76L232 68L224 63L232 58Z'],
 [325,'M172 103H194L181 128L202 116L200 135L213 122L219 147L225 121L240 135L235 116L256 127L241 104H345L340 112L360 100L362 117L376 101L385 132L393 102L408 117L406 101L431 112L423 103H522L512 129L534 115L530 135L544 121L550 147L557 122L571 134L565 116L586 128L573 103H594C718 104 719 291 598 296H190L175 293Q165 282 149 286Q173 274 201 280Q186 260 153 270L154 261L137 265L138 252L129 255L131 245L110 251L103 246L100 253L94 242L88 244C57 181 96 104 172 103Z'],
 [318,'M211 102H289L292 106L295 102H326L337 121L347 104L351 109L356 101L385 159L410 101L416 110L420 106L432 123L443 102H476L478 106L481 102H552A90 90 0 0 1 552 282H211A90 90 0 0 1 211 102Z'],
 [275,'M195 59H253L259 83L265 59H377L383 73L375 81L382 84L386 100L389 84L396 79L389 74L395 59H504L510 83L516 59H574A89.5 89.5 0 0 1 574 238H195A89.5 89.5 0 0 1 195 59Z']
];
async function glazedWall(file,id,n,top){
 const [center,path]=windows[id];
 const mask=svg(768,top,`<path transform="translate(0 126)" fill="white" d="${path}"/>`);
 const wall=await sharp(file).extract({left:n*768,top:0,width:768,height:top}).ensureAlpha()
  .composite([{input:mask,blend:'dest-out'}]).png().toBuffer();
 // A subtle reflection is fixed to the glass. All stars and planets come from FlightSky.
 const glass=await sharp(svg(768,top,`<defs><linearGradient id="g" x2="0" y2="1">
  <stop stop-color="#408aff" stop-opacity=".28"/><stop offset=".45" stop-color="#3151bb" stop-opacity=".04"/>
  <stop offset="1" stop-color="#54bdff" stop-opacity=".23"/></linearGradient></defs>
  <rect y="${center-120}" width="768" height="240" fill="url(#g)"/>
  <path transform="translate(0 ${center})" fill="#cbf8ff" opacity="${n?.045:.085}" d="M70 120L244 -120H298L124 120ZM143 120L317 -120H327L153 120ZM516 120L690 -120H708L534 120Z"/>`))
  .composite([{input:mask,blend:'dest-in'}]).png().toBuffer();
 return sharp(wall).composite([at(glass)]).png().toBuffer();
}
// Extra headroom for tall devices. Only the top is cropped when space is tight.
async function roomWall(panel,id,n,end,height){
 const h=Math.round((end-1)*720/764),extra=height-h;
 const [light,dark,ink]=hues[id],tone=['#14667b','#9f4359','#196342','#36568c','#54216d'][id];
 const ceiling=svg(720,extra,`<defs><linearGradient id="c" x2="0" y2="1">
  <stop stop-color="${ink}"/><stop offset=".78" stop-color="${n?ink:tone}"/><stop offset="1" stop-color="${ink}"/></linearGradient>
  <linearGradient id="rail"><stop stop-color="${dark}"/><stop offset=".45" stop-color="${light}"/><stop offset=".75" stop-color="#fbc66f"/><stop offset="1" stop-color="${dark}"/></linearGradient>
  <radialGradient id="bloom"><stop stop-color="#fff7ce" stop-opacity=".83"/><stop offset=".32" stop-color="${light}" stop-opacity=".28"/><stop offset="1" stop-color="${light}" stop-opacity="0"/></radialGradient></defs>
  <rect width="720" height="${extra}" fill="url(#c)"/>
  <g transform="translate(0 ${extra})"><path d="M0 -135Q360 55 720 -135M0 -115Q360 55 720 -115" stroke="${light}" stroke-opacity=".32" stroke-width="3" fill="none"/>
  ${[24,92,628,696].map(x=>`<path d="M${x} 0L${360+(x-360)*.58} -260" stroke="${dark}" opacity=".43" stroke-width="6"/>`).join('')}
  <rect y="-13" width="720" height="10" fill="url(#rail)"/><rect y="-12" width="720" height="2" fill="white"/>
  ${[100,230,360,490,620].map(x=>`<ellipse cx="${x}" cy="-12" rx="25" ry="9" fill="${ink}"/><ellipse cx="${x}" cy="-12" rx="23" ry="7" fill="url(#rail)"/><ellipse cx="${x}" cy="-12" rx="19" ry="5" fill="#fffbe9"/><ellipse cx="${x}" cy="-12" rx="74" ry="50" fill="url(#bloom)"/>`).join('')}</g>`);
 return blank(720,height).composite([at(ceiling),at(await piece(panel,2,1,764,end-1,720,h),0,extra)]).png().toBuffer();
}
// Only the fluted metal above the car follows the deck height.
function liftPanel(id,night){
 const [light,,ink]=hues[id],tone=['#208796','#bd5267','#328058','#4281be','#7338a2'][id];
 return svg(120,360,`<defs>
 <linearGradient id="wall"><stop stop-color="${ink}"/><stop offset=".46" stop-color="${tone}"/><stop offset=".92" stop-color="${ink}"/></linearGradient>
 <linearGradient id="brass"><stop stop-color="#834125"/><stop offset=".4" stop-color="${light}"/><stop offset=".65" stop-color="#ffd279"/><stop offset="1" stop-color="#8c4627"/></linearGradient>
 </defs><rect width="120" height="360" fill="url(#wall)"/>
 <rect x="12" width="86" height="360" fill="#080f2a" opacity="${night?.63:.35}"/>
 <path d="M16 360V12H94V360 M23 360V19H87V360" fill="none" stroke="${light}" opacity=".38" stroke-width="2"/>
 <path d="M23 19L55 37L87 19 M23 26L55 44L87 26" stroke="${light}" stroke-width="2" opacity=".5" fill="none"/>
 <rect x="2" width="8" height="360" fill="url(#brass)"/><rect x="100" width="8" height="360" fill="url(#brass)"/>`);
}
// Open state shares the painted arch and threshold. Keep the cabin behind passing guests.
function liftInterior(id){
 const [light,,ink]=hues[id];
 return svg(252,438,`<defs>
 <linearGradient id="cab" x2="0" y2="1"><stop stop-color="#0b0d26"/><stop offset=".46" stop-color="${ink}"/><stop offset="1" stop-color="#182039"/></linearGradient>
 <radialGradient id="spot"><stop stop-color="${light}" stop-opacity=".7"/><stop offset="1" stop-color="${light}" stop-opacity="0"/></radialGradient>
 </defs><path d="M38 411V164Q38 104 115 104T192 164V411Z" stroke="#ffce76" stroke-width="5" fill="url(#cab)"/>
 <path d="M39 411L68 370H162L191 411Z" fill="#827590"/>
 <path d="M68 157V370H162V157 M68 302H162" fill="none" stroke="${light}" stroke-width="3" opacity=".65"/>
 <ellipse cx="115" cy="174" rx="72" ry="61" fill="url(#spot)"/><ellipse cx="115" cy="148" rx="36" ry="8" fill="${light}"/>
 <ellipse cx="115" cy="397" rx="67" ry="12" fill="url(#spot)"/>
 <path d="M48 176V386M182 176V386" stroke="${light}" stroke-width="6" stroke-linecap="round"/>
 <path d="M36 412H194" stroke="#ffe694" stroke-width="6"/>`);
}
function floor(id,night,mini){
 const [light,dark,ink]=hues[id],w=mini?600:720,h=mini?126:648;
 let body=`<defs>
 <linearGradient id="base" x2="0" y2="1"><stop stop-color="${night?ink:dark}"/><stop offset=".42" stop-color="${night?'#192343':light}"/><stop offset="1" stop-color="${night?ink:dark}"/></linearGradient>
 <radialGradient id="pool"><stop stop-color="${id===3?'#a4edff':'#ffdb81'}" stop-opacity=".8"/><stop offset="1" stop-color="#ffba69" stop-opacity="0"/></radialGradient>
 <radialGradient id="shadow"><stop stop-color="#210f27" stop-opacity=".62"/><stop offset="1" stop-color="#250f32" stop-opacity="0"/></radialGradient>
 </defs><rect width="100%" height="100%" fill="url(#base)"/>`;
 for(let y=0;y<=h;y+=mini?42:89){
  body+=`<path d="M0 ${y}h${w}" stroke="${ink}" opacity=".26" stroke-width="3"/><path d="M0 ${y+2}h${w}" stroke="white" opacity=".38"/>`;
  for(let x=0;x<=w;x+=120)body+=`<path d="M${x} ${y}v89" stroke="${ink}" opacity=".21" stroke-width="2"/>
    <path d="M${x} ${y-6}l6 6 -6 6 -6 -6Z" fill="#e8ae64" stroke="#fff3c1" opacity=".8"/>`;
 }
 for(const x of mini?[86,230,374,518]:[174,498])for(const y of mini?[67]:[54,411]){
  body+=`<ellipse cx="${x}" cy="${y}" rx="${mini?112:207}" ry="${mini?65:155}" fill="url(#pool)" opacity="${night?.92:.46}"/>
  <ellipse cx="${x}" cy="${y+21}" rx="83" ry="19" fill="url(#shadow)" opacity="${mini?1:0}"/>`;
 }
 return svg(w,h,body+'<path d="M0 2h720" stroke="#ffcf75" stroke-width="5"/>');
}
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
async function stoolTile(src,id,n){
 const [cx,hip,a,b,path]=stools[id];
 const mask=svg(220,300,`<path d="${path}" fill="white" fill-rule="evenodd"/>`);
 const cell=await sharp(src).extract({left:768*n+276,top:630,width:220,height:300}).png().toBuffer();
 const cut=await sharp(cell).ensureAlpha().composite([{input:mask,blend:'dest-in'}]).png().toBuffer();
 // Fit the plain shafts between the fixed hip and floor marks. Lower the
 // crest of tall backs above the brooch so the hands remain visible.
 const foot=[293,291,294,246,268][id],scale=[.87,.89,.95,.83,.83][id];
 const w=Math.round(220*scale),x=110-Math.round(cx*scale);
 const top=Math.max(0,hip-Math.floor(109/scale));
 const start=110-Math.round((hip-top)*scale),joint=110+Math.round((a-hip)*scale);
 const end=294-Math.round((foot-b)*scale);
 const band=async(y,z,p,q)=>at(await piece(cut,0,y,220,z-y,w,q-p),x,p);
 const parts=[];
 if(id>=3){
  const pin=id===3?97:96,mark=110-Math.round((hip-pin)*scale);
  parts.push(await band(top,pin,33,mark),await band(pin,a,mark,joint));
 }else parts.push(await band(top,a,start,joint));
 parts.push(await band(a,b,joint,end),await band(b,300,end,end+Math.round((300-b)*scale)));
 const shade=svg(220,330,`<defs><radialGradient id="s"><stop stop-color="#180c29" stop-opacity=".76"/><stop offset="1" stop-color="#180c29" stop-opacity="0"/></radialGradient></defs><ellipse cx="110" cy="291" rx="105" ry="20" fill="url(#s)"/>`);
 return blank(220,330).composite([at(shade),...parts]).png().toBuffer();
}
function apron(id,night){
 const [light,dark,ink]=hues[id],tone=['#15818a','#ce755e','#63954c','#427abd','#783785'][id];
 const groove=x=>`<rect x="${x}" y="12" width="205" height="189" rx="23" fill="none" stroke="${ink}" stroke-width="6"/>
  <rect x="${x}" y="14" width="205" height="189" rx="23" fill="none" stroke="${light}" opacity=".67" stroke-width="2"/>`;
 return svg(720,226,`<defs>
 <linearGradient id="enamel" x2="0" y2="1"><stop stop-color="${ink}"/><stop offset=".55" stop-color="${tone}"/><stop offset="1" stop-color="${ink}"/></linearGradient>
 <linearGradient id="gold"><stop stop-color="#8e4637"/><stop offset=".18" stop-color="#ffd481"/><stop offset=".3" stop-color="#fffbd2"/><stop offset=".66" stop-color="#e6a550"/><stop offset=".94" stop-color="#ffe9a9"/><stop offset="1" stop-color="#924535"/></linearGradient>
 <linearGradient id="shine" x2="0" y2="1"><stop stop-color="${dark}" stop-opacity="0"/><stop offset=".55" stop-color="${light}" stop-opacity=".28"/><stop offset="1" stop-color="${dark}" stop-opacity="0"/></linearGradient>
 </defs><rect width="720" height="226" fill="url(#enamel)"/>
 ${[37,257,477].map(groove).join('')}
 <rect width="720" height="226" fill="url(#shine)"/>
 ${[17,247,467,697].map(x=>`<rect x="${x}" y="0" width="7" height="214" fill="url(#gold)"/>`).join('')}
 <rect width="720" y="211" height="10" fill="url(#gold)"/><rect y="211" width="720" height="2" fill="${light}"/>
 <rect width="720" height="226" fill="#120c30" opacity="${night?.36:.06}"/>`);
}
// The shadow lives on the table transform rather than in the stretchy floor.
const shadow=svg(320,48,`<defs><radialGradient id="shade">
 <stop stop-color="#291228" stop-opacity=".68"/><stop offset=".68" stop-color="#321022" stop-opacity=".33"/>
 <stop offset="1" stop-color="#39112b" stop-opacity="0"/></radialGradient></defs>
 <ellipse cx="160" cy="24" rx="160" ry="24" fill="url(#shade)"/>`);
for(let id=0;id<5;id++){
 const sx=397*id;
 const chair=await piece('Tools/CabinSeats.png',sx+23,7,350,403,180,274);
 const table=await piece('Tools/CabinSeats.png',sx+3,441,390,310,364,248);
 const particle=await piece(root+'Room'+(id||4)+'Furnishing.png',384,42,224,224,140,140);
 await save('Suite'+id+'Furniture',blank(720,540).composite([at(chair,450,65),at(table,18,205),at(particle,240,26),at(shadow,20,472)]));
 for(const n of [0,1]){
  const name='Suite'+id+(n?'Night':'Day'),src='Tools/Suite'+id+'.png';
  // Stacked decks share a solid ceiling. Only the wall paintings change;
  // preserve the original stool masks, worktop and floor registration.
  const wallSrc=id===2||id===3?'Tools/Suite'+id+'Indoor.png':src;
  const part=(a,b,w,h)=>piece(src,n*768+2,a,764,b-a,w,h);
  const [top,rim,trim,wall,ground]=splits[id];
  const panel=await glazedWall(wallSrc,id,n,top);
  stoolTiles.push(at(await stoolTile(src,id,n),id*220,n*330));
  // The seat no longer shares the counter's perspective or layer.
  const kitchen=await blank(720,1536).composite([
    at(await roomWall(panel,id,n,top,977)),at(await part(top,rim,720,100),0,977),
    at(await part(rim,trim,720,25),0,1077),at(apron(id,n),0,1102),
    at(await part(ground,1023,720,208),0,1328)
  ]).png().toBuffer();
  await save(name+'Kitchen',sharp(kitchen));
  const hall=await roomWall(panel,id,n,wall,600);
  const tiles=await sharp(floor(id,n,false)).resize(720,480,{fit:'fill'}).png().toBuffer();
  await save(name+'Dining',blank(720,1080).composite([at(hall),at(tiles,0,600)]));
  const lift=liftPanel(id,n);
  // Ice has a separate indoor door pair. Match the 115px seam and 411px sill.
  const closed=id===3
   ?await piece('Tools/CabinDoorsIndoor.png',n*768+123,0,575,999,252,438)
   :await sharp('Tools/CabinDoors.png').extract({left:doorCenters[id]-115,top:n*444+2,width:252,height:438}).png().toBuffer();
  const open=await sharp(closed).composite([at(liftInterior(id))]).png().toBuffer();
  for(const [state,tile] of [closed,open].entries())
   liftTiles.push(at(await sharp(tile).resize(168,292).png().toBuffer(),id*168,(2*n+state)*292));
  await save(name+'Mini',blank(720,720).composite([
   at(await piece(panel,2,windows[id][0]-229,764,458,600,360),0,0),at(lift,600),
   at(floor(id,n,true),0,360),at(lift,600,360)
  ]));
 }
}
await save('CabinLift',blank(840,1168).composite(liftTiles));
await save('CabinStools',blank(1100,660).composite(stoolTiles));
for(let i=0;i<6;i++){
 const sky=await piece('Tools/CabinSkies.png',i%3*418+2,Math.floor(i/3)*627+2,414,623,416,624);
 await save('OrbitSky'+i,sharp(sky));
}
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
