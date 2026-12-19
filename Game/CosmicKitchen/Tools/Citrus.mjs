// Registration marks on the full resolution paintings, before any resampling.
// Kitchen source marks and ceiling colours.
const themes=[
 ['Citrus',1012,1102,1270,'#c6dfc2','#86bc9e'],
 ['Sakura',1010,1101,1270,'#ffdbbc','#e98683'],
 ['Emerald',1011,1102,1274,'#d7e7a0','#479962'],
 ['Frost',998,1094,1270,'#e2faff','#77afe9'],
 ['Starlight',1012,1102,1271,'#e2b5ec','#8242a3'],
];
export async function layers(id,{sharp,blank,at,svg,piece}){
 const [name,back,lip,base,edge,paint]=themes[id];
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
 const kitchen=await key('Tools/'+name+'Kitchen.png');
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
 const stage=await blank(720,1536).composite([at(wallK),
   at(await piece(kitchen,0,back,1024,lip-back,720,125),0,977),
   at(await piece(kitchen,0,lip,1024,base-lip,720,140),0,1102),
   at(await piece(kitchen,0,base,1024,1536-base,720,294),0,1242)]).png().toBuffer();
 const stool=await piece(sprites,118,594,281,330,156,183);
 return {stool,stage};
}
