// Registration marks on the full resolution paintings, before any resampling.
// name, counter back, counter lip, cabinet base, lower edge of dining wall,
// door enamel, landing light and shade, reflected light on dining floor.
const themes=[
 ['Citrus',1012,1102,1270,611,null,'#c6dfc2','#86bc9e','#fff1d5'],
 ['Sakura',1010,1101,1270,613,[218,75,99],'#ffdbbc','#e98683','#ff9b7b'],
 ['Emerald',1011,1102,1274,608,[14,130,70],'#d7e7a0','#479962','#b4e293'],
 ['Frost',998,1094,1270,611,[49,129,212],'#e2faff','#77afe9','#78bcff'],
 ['Starlight',1012,1102,1271,611,[134,57,163],'#e2b5ec','#8242a3','#c388ff']
];
export async function layers(id,{sharp,blank,at,svg,piece}){
 const [name,back,lip,base,sill,enamel,edge,paint,tint]=themes[id];
 const sprites='Tools/CitrusPieces.png';
 const key=async file=>{
  const {data,info}=await sharp(file).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  // Limit the key to the glass and its one-pixel fringe. The star curtains,
  // crystals and petals contain similar hues and must remain opaque.
  const pink=i=>Math.min(data[i],data[i+2])-data[i+1];
  const core=new Uint8Array(data.length/4);
  for(let i=0;i<data.length;i+=4)if(pink(i)>190)core[i/4]=1;
  for(let i=0;i<data.length;i+=4){
   const p=pink(i),j=i/4;
   if(p<=10||!(core[j]||core[j-1]||core[j+1]||core[j-info.width]||core[j+info.width]))continue;
   const alpha=Math.max(0,1-(p-10)/208);
   data[i+3]=Math.round(255*alpha);
   if(alpha<.98){data[i]=Math.min(data[i],data[i+1]);data[i+2]=Math.min(data[i+2],data[i+1]+8);}
  }
  return sharp(data,{raw:info}).png().toBuffer();
 };
 const light=async(buffer,n)=>n?sharp(buffer).linear([.52,.59,.79,1],[6,3,8,0]).png().toBuffer():buffer;
 const wall=await key('Tools/'+name+'Wall.png'),kitchen=await key('Tools/'+name+'Kitchen.png');
 // Extend only the ceiling above a full-width painting. Recessed light
 // strips stay straight, even when a tall display exposes the entire cap.
 const ceiling=(w,h)=>svg(w,h,`<defs>
  <linearGradient id="enamel" x2="0" y2="1">
   <stop stop-color="${paint}"/><stop offset=".52" stop-color="${edge}"/>
   <stop offset=".9" stop-color="${paint}"/><stop offset="1" stop-color="#4b3045"/>
  </linearGradient>
  <linearGradient id="rim" x2="0" y2="1">
   <stop stop-color="#6b391a"/><stop offset=".25" stop-color="#ffdc86"/>
   <stop offset=".55" stop-color="#ffffed"/><stop offset=".75" stop-color="#ffcd74"/><stop offset="1" stop-color="#a85f2d"/>
  </linearGradient>
  <radialGradient id="glow"><stop stop-color="#fff"/><stop offset=".3" stop-color="#ffef9b" stop-opacity=".8"/><stop offset="1" stop-color="#fff1ba" stop-opacity="0"/></radialGradient>
 </defs>
 <rect width="100%" height="100%" fill="url(#enamel)"/>
 <g transform="translate(0 ${h})">
  <path d="M0 -12L105 -175H${w-105}L${w} -12Z" fill="#221534" opacity=".17"/>
  ${[0,95,190].map(d=>`<g transform="translate(0 -${d})">
   <path d="M48 -95L78 -40Q83 -29 106 -29H${w-106}Q${w-83} -29 ${w-78} -40L${w-48} -95" fill="none" stroke="#fff5c7" stroke-width="3" opacity=".85"/>
   <rect y="-11" width="${w}" height="11" fill="url(#rim)"/>
   ${[.2,.5,.8].map(p=>`<ellipse cx="${w*p}" cy="-58" rx="86" ry="46" fill="url(#glow)"/>
    <ellipse cx="${w*p}" cy="-58" rx="26" ry="6" fill="#fffded" stroke="#ddae57" stroke-width="2"/>`).join('')}
  </g>`).join('')}
 </g>`);
 const plate=async(buf,x,y,w,h,W,H)=>{
  const height=Math.round(h*W/w),top=H-height;
  const front=await piece(buf,x,y,w,h,W,height);
  const cap=ceiling(W,top);
  return blank(W,H).composite([at(cap),at(front,0,top)]).png().toBuffer();
 };
 const wallK=await plate(kitchen,0,0,1024,back,720,977);
 const wallD=await plate(wall,6,1,1242,sill-1,720,600);
 const wallMini=await plate(wall,6,1,1242,sill-1,600,360);
 const wallBar=await sharp(wall).extract({left:6,top:617,width:1242,height:631})
   .resize(600,305).extend({top:55,bottom:0,extendWith:'copy'}).png().toBuffer();
 // Cut both sides of the seam from one run of tiles. The shaft has its
 // own 360px cell, so the strip heights follow the runtime floor fractions.
 const tiles=await piece(kitchen,0,base+2,1024,1534-base,720,126);
 const floor=await piece(tiles,0,0,600,126,600,126);
 const stage=await blank(720,1536).composite([at(wallK),
   at(await piece(kitchen,0,back,1024,lip-back,720,125),0,977),
   at(await piece(kitchen,0,lip,1024,base-lip,720,140),0,1102),
   at(await piece(kitchen,0,base,1024,1536-base,720,294),0,1242)]).png().toBuffer();
 // Keep the leaf silhouette out of the repeating perspective floor.
 const hallFloor=svg(720,480,`<defs>
  <linearGradient id="f" x2="0" y2="1"><stop stop-color="#f6e3bb"/><stop offset=".22" stop-color="#fff4d8"/><stop offset=".54" stop-color="#fae5c5"/><stop offset="1" stop-color="#fff5e2"/></linearGradient>
  <linearGradient id="p"><stop stop-color="#ffe0af" stop-opacity=".2"/><stop offset=".3" stop-color="white" stop-opacity=".64"/><stop offset=".6" stop-color="#ffdb9a" stop-opacity=".22"/><stop offset=".85" stop-color="white" stop-opacity=".47"/><stop offset="1" stop-color="#ffe0af" stop-opacity=".4"/></linearGradient></defs>
  <rect width="720" height="480" fill="url(#f)"/><rect width="720" height="480" fill="url(#p)"/>
  <path d="${[95,201,307,413,519,625].map(x=>'M'+x+' 0L'+(360+(x-360)*1.65)+' 480').join('')}${[33,79,133,197,273,366,478].map(y=>'M0 '+y+'H720').join('')}" stroke="#b48e62" stroke-width=".8" opacity=".56"/>
  <path d="${[34,80,134,198,274,367,479].map(y=>'M0 '+y+'H720').join('')}" stroke="white"/><rect width="720" height="480" fill="${tint}" opacity="${id?.56:0}"/>`);
 const hall=await blank(720,1080).composite([at(wallD),at(hallFloor,0,600)]).png().toBuffer();
 // Lower left citrus sprig in the deck cutaway. Key out only the ivory tile
 // pixels, so the cutout can sit over the corner of the mint cabinet.
 const accents=[];
 if(!id){
  const leaves=await sharp(kitchen).extract({left:0,top:1320,width:262,height:216}).raw().toBuffer();
  for(let p=0;p<leaves.length;p+=4)
   leaves[p+3]=Math.max(0,Math.min(255,(leaves[p+1]-leaves[p]+1)*10));
  accents.push(at(await sharp(leaves,{raw:{width:262,height:216,channels:4}}).resize(138,166,{fit:'fill'}).png().toBuffer(),0,68));
 }
 const lowerWall=await piece(wall,6,1062,1242,190,720,234);
 // The wall crop above the worktop moves on taller displays. Stop it at a
 // rail and use a recessed panel below, rather than splicing two motifs.
 const brass='<linearGradient id="rail" x2="0" y2="1"><stop stop-color="#875339"/><stop offset=".3" stop-color="#ffdc92"/><stop offset=".53" stop-color="#fff9e6"/><stop offset="1" stop-color="#bf7c41"/></linearGradient>';
 const plinth=await sharp(await piece(kitchen,18,lip,988,base-lip,600,102))
  .composite([at(svg(600,102,`<defs>${brass}</defs>
   <rect width="600" height="94" fill="#2f1936" opacity=".2"/>
   <rect width="600" height="7" fill="url(#rail)"/>
   <rect width="600" y="94" height="8" fill="url(#rail)"/>`))]).png().toBuffer();
 const apron=await blank(600,234).composite([
  at(await piece(lowerWall,0,0,600,234,600,234)),at(plinth),
  at(await piece(kitchen,0,back,1024,lip-back,510,42),46),
  at(await piece(kitchen,12,lip,1000,base-lip,499,87),52,42),...accents
 ]).png().toBuffer();
 const landing=async (source,start,rows,depth)=>{
  const y=360-depth;
  const surround=svg(120,360,`<defs>
   <linearGradient id="wall"><stop stop-color="${edge}"/><stop offset=".5" stop-color="${paint}"/><stop offset="1" stop-color="${edge}"/></linearGradient>
   ${brass}
   <linearGradient id="shade" x2="0" y2="1"><stop stop-color="#22102e" stop-opacity=".38"/><stop offset="1" stop-color="#22102e" stop-opacity="0"/></linearGradient>
   </defs>
   <rect width="120" height="360" fill="url(#wall)"/>
   <rect y="5" width="120" height="40" fill="url(#shade)"/>
   <path d="M2 0V${y}M117 0V${y}" stroke="#513050" stroke-opacity=".4" stroke-width="4"/>
   <path d="M4 0V${y}M115 0V${y}" stroke="#fff6c9" stroke-width="2"/>
   <rect width="120" y="3" height="10" fill="url(#rail)"/>
   <rect width="120" y="${y-8}" height="8" fill="url(#rail)"/>`);
  return sharp(surround).composite([
   at(await piece(source,600,start,120,rows,120,depth),0,y),
   at(svg(120,12,'<defs><linearGradient id="s" x2="0" y2="1"><stop stop-color="#2f163c" stop-opacity=".3"/><stop offset="1" stop-color="#2f163c" stop-opacity="0"/></linearGradient></defs><rect width="120" height="12" fill="url(#s)"/>'),0,y)
  ]).png().toBuffer();
 };
 const shaft=await landing(tiles,0,126,50);
 const shaftBar=await landing(lowerWall,102,132,80);
 // Shorten only the straight panels on either side of the handles. The
 // rounded arch, door hardware and sill retain their native aspect ratio.
 const shell=await piece(sprites,1117,54,290,900,144,448);
 const band=async (a,b,y,h)=>at(await piece(shell,0,a,144,b-a,144,h),0,y);
 const lift=await blank(144,344).composite([
  await band(0,154,0,154),await band(154,234,154,40),
  await band(234,280,194,46),await band(280,410,240,66),await band(410,448,306,38)
 ]).png().toBuffer();
 const open=await sharp(lift).composite([at(svg(144,344,`<defs><linearGradient id="car"><stop stop-color="#174536"/><stop offset=".2" stop-color="#438e72"/><stop offset=".8" stop-color="#438e72"/><stop offset="1" stop-color="#174536"/></linearGradient></defs>
  <path d="M16 326V149 A56 56 0 0 1 128 149V326Z" fill="url(#car)" stroke="#fff4bb" stroke-width="2"/>
  <ellipse cx="72" cy="109" rx="19" ry="4" fill="#fff4aa"/><path d="M16 309H128L129 326H15Z" fill="#d6c59c"/><path d="M17 238H127" stroke="#ffda71" stroke-width="5"/>`))]).png().toBuffer();
 // Preserve the brass rim, indicator and handles in both states. Apply the
 // local enamel to the same door shell so the threshold never moves.
 async function finish(src){
  if(!enamel)return src;
  const {data,info}=await sharp(src).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  for(let i=0;i<data.length;i+=4){
   const g=data[i+1],mix=Math.min(1,Math.max(0,(g-data[i])/36));
   for(let c=0;c<3;c++){
    const value=g<130?enamel[c]*g/130:enamel[c]+(255-enamel[c])*(g-130)/125;
    data[i+c]=Math.round(data[i+c]*(1-mix)+value*mix);
   }
  }
  return sharp(data,{raw:info}).png().toBuffer();
 }
 const threshold=svg(144,344,`<defs>
  <linearGradient id="step" x2="0" y2="1"><stop stop-color="#9f7350"/><stop offset=".3" stop-color="#fff6cc"/><stop offset=".54" stop-color="#ecc784"/><stop offset=".6" stop-color="#995e37"/><stop offset="1" stop-color="#ffecae"/></linearGradient>
  </defs><path d="M7 332H137L144 340V344H0V340Z" fill="#341b3d" opacity=".36"/>
  <path d="M9 329H135L143 337V341H1V337Z" fill="url(#step)" stroke="#704223" stroke-width="1"/>`);
 const doors=[];
 for(const panel of [lift,open])doors.push(await sharp(await finish(panel)).composite([at(threshold)]).png().toBuffer());
 const stool=await piece(sprites,118,594,281,330,156,183);
 // The renderer maps 180x274 to 215x248 and 364x248 to 256x204.
 // Compensate for that mapping in the atlas. Use transparent gutters to
 // align the chair crest, worktop (row 103) and feet, including the vase.
 const chairArt=id
  ?at(await piece('Tools/CabinSeats.png',397*id+23,7,350,403,142,214),19,3)
  :at(await piece(sprites,109,186,293,305,132,192),24,3);
 const tableArt=id
  ?at(await piece('Tools/CabinSeats.png',397*id+3,441,390,310,332,226),16,22)
  :at(await piece(sprites,522,374,492,363,360,227),2,19);
 const chair=await blank(180,274).composite([chairArt]).png().toBuffer();
 const table=await blank(364,248).composite([tableArt]).png().toBuffer();
 return {doors,chair,table,light,stool,stage,hall,wallMini,wallBar,floor,shaft,shaftBar,apron};
}
