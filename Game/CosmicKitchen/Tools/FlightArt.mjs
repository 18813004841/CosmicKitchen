// Offline texture baker. Run with Node and sharp from the game project.
import { createRequire } from 'node:module';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE || 'sharp');
const out='Assets/Art/Resources/';
const defs=`<defs>${Object.entries({
 shell:['#fff2ba','#ffb089','#ff647a','#df255b','#a61a58'],
 gold:['#fffdb9','#ffe866','#ffbd21','#ec7714'],
 glass:['#9ffeff','#32cddf','#0984b3','#14376d'],
 steel:['#7bdbdf','#3693ad','#284978','#14264b'],
 fire:['#fffbd4','#fff59e','#ffbe30','#fc4b25']
}).map(([id,stops])=>'<linearGradient id="'+id+'" x2="0" y2="1">'+stops.map((color,i)=>'<stop offset="'+i/(stops.length-1)+'" stop-color="'+color+'"/>').join('')+'</linearGradient>').join('')}</defs>`;
const path=(d,id,s=4)=>`<path d="${d}" fill="${id[0]==='#'||id==='none'?id:'url(#'+id+')'}" stroke-width="${s}"/>`;
const circle=(x,y,r,c)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/>`;
const repeat=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join('');
const sym=part=>part+'<g transform="translate(750 0) scale(-1 1)">'+part+'</g>';
async function bake(name,w,h,art){
 const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${w*2}" height="${h*2}" viewBox="0 0 ${w} ${h}">${defs}<g stroke="#171435" stroke-width="3" stroke-linejoin="round" stroke-linecap="round">${art}</g></svg>`;
 await sharp(Buffer.from(svg)).png().toFile(out+name+'.png');
}
const bolt=(x,y)=>circle(x,y,6,'url(#gold)')+circle(x-1,y-1,2,'white').replace('<circle','<circle stroke="none"');
const star=path('M0 -27 L9 -10 28 -7 14 7 17 26 0 17 -17 26 -14 7 -28 -7 -9 -10Z','gold',3);
const shine=(d,c='#fff9d8',w=4)=>path(d,'none',w).replace('<path','<path stroke="'+c+'"');
const lamp=(x,y,r)=>circle(x,y,r,'#14315b')+circle(x,y,r*.63,'#51fff6').replace('<circle','<circle stroke="none"')+circle(x-1,y-2,r*.32,'white').replace('<circle','<circle stroke="none"');
const wing=path('M337 150L217 153L249 181L335 193Z','steel')+
 path('M335 154L220 155L239 168L335 170ZM335 175L251 173L270 185L335 190Z','gold',3);
await bake('ShipCrown',750,215,
 sym(path('M88 151 Q85 81 145 53 L153 121Z','shell')+shine('M98 108Q107 83 135 67')+
 path('M192 105L168 56H180L217 99Z','steel')+circle(172,53,14,'url(#gold)')+lamp(172,53,9))+
 path('M346 86L367 35H383L404 86Z','steel')+
 '<g transform="translate(375 36) rotate(-12)"><ellipse rx="74" ry="17" stroke-width="13" fill="none"/><ellipse rx="74" ry="17" fill="none" stroke="#ffcb39" stroke-width="7"/>'+
 circle(0,0,26,'url(#glass)')+shine('M-18 -13Q-9 -23 4 -20')+shine('M-73 1Q-62 28 72 4','#ffcf31',7)+circle(56,-10,7,'#fffcbd')+'</g>'+
 path('M12 204Q45 64 375 68Q705 64 738 204Z','shell')+
 path('M53 174Q130 84 375 84Q620 84 697 174Z','glass')+
 sym(path('M112 157L195 108L235 100L158 156ZM178 153L252 98L269 98L201 153Z','#abffff',0)+
 path('M240 158L277 86L298 85L272 155Z','steel')+
 shine('M252 146L280 95','#7bfeff',3)+
 path('M34 175Q84 62 375 65V83Q158 83 71 168Z','shell',3)+
 shine('M92 124Q156 82 302 74')+
 path('M12 194Q24 139 80 137L130 182Z','shell')+
 shine('M37 160L74 146','#fff8bf',4))+
 path('M14 207Q-3 174 39 160Q375 119 711 160Q753 174 736 207Z','shell')+
 path('M20 214Q-5 211 11 179Q375 143 739 179Q755 211 730 214Z','gold')+
 sym(path('M40 184L200 172L222 196L42 202Q22 194 40 184Z','steel',3)+
 shine('M50 192L154 185','#74fffe',6)+lamp(179,184,8)+wing+bolt(257,199))+
 circle(375,151,61,'url(#steel)')+circle(375,151,54,'url(#gold)')+circle(375,151,44,'#183562')+
 '<g transform="translate(375 150) scale(1.27)">'+star+'</g>'+shine('M368 143L375 129','#ffffca',4));
const engine=path('M57 32L73 82Q139 98 205 82L221 32Z','steel')+
 path('M74 65Q139 77 204 65L209 81Q139 96 69 81Z','gold')+
 path('M82 81Q139 90 196 81L193 89Q139 99 85 89Z','#ff8035',2)+
 shine('M92 87Q139 95 186 87','#fffac5',5);
await bake('ShipKeel',750,164,sym(engine)+
 path('M16 4Q54 96 375 96Q696 96 734 4Z','steel')+
 path('M199 60Q375 89 551 60L499 97Q375 120 251 97Z','steel')+
 path('M241 79Q375 96 509 79L485 95Q375 109 265 95Z','#131c45',3)+
 repeat(5,i=>lamp(291+i*42,89+6*Math.sin(i*Math.PI/4),7))+
 path('M13 16Q63 77 375 78Q687 77 737 16L721 11H29Z','shell')+
 sym(path('M107 38L235 41L263 69L185 61Z','steel',3)+
 repeat(4,i=>shine('M'+(151+i*22)+' '+(45+i*1.6)+'l10 7','#69ffff',4))+
 shine('M44 32Q68 42 107 48','#fff0aa',4))+
 path('M285 33H465L433 70Q375 80 317 70Z','gold',3)+
 path('M314 39H436L417 60Q375 68 333 60Z','steel',3)+
 shine('M342 52Q375 56 408 52','#89fff9',6)+
 path('M18 2H732Q754 4 736 27Q375 54 14 27Q-4 4 18 2Z','gold')+
 repeat(9,i=>bolt(35+i*85,14+7*Math.sin(i*Math.PI/8)))+
 sym(shine('M60 10L201 13')));
await bake('ShipRails',750,360,sym(path('M15 0H25V360H15Q-9 180 15 0Z','shell',3)+
 path('M8 10H30V46H6Z M6 313H30V350H8Z','gold',3)+bolt(18,28)+bolt(18,331)+
 path('M7 100L21 82V278L7 260Z','steel',2)+shine('M13 118V212','#75ffff',5)+
 repeat(3,i=>shine('M13 '+(226+i*11)+'v3','#ffdf70',5))));

// Each tile spans 180 by 102 hull units, with the nozzle lip at local y=24.
const jets=repeat(32,i=>{
 const a=i*Math.PI/16;
 const sway=5*Math.sin(3*a)+3*Math.cos(7*a),heat=5*Math.sin(4*a)+4*Math.cos(7*a)+2*Math.sin(11*a);
 const plume=(w,h,c,lean)=>{
  const l=lean*sway;
  return path('M-'+w+' 12Q-'+w+' 42 '+(-w*.6+l)+' '+(h*.75)+'L'+(-w*.55+l)+' '+(h*.59)+'Q'+(-w*.32+l)+' '+(h*.86)+' '+l+' '+h+'Q'+(w*.38+l)+' '+(h*.86)+' '+(w*.5+l)+' '+(h*.62)+'L'+(w*.59+l)+' '+(h*.77)+'Q'+w+' 43 '+w+' 12Z',c,0);
 };
 const sparks=repeat(11,j=>{
  const t=(i/32*(2+j%3)+j*.618)%1;
  const x=(j%2?1:-1)*(30+17*Math.sin(j*9)+t*14)+sway*t;
  return '<ellipse cx="'+x+'" cy="'+(25+69*t)+'" rx="'+(2.7-t*2)+'" ry="'+(6-4*t)+'" fill="'+(j%2?'#ffba31':'#fffbc0')+'" opacity="'+(1-t*t)+'"/>';
 });
 return '<g transform="translate('+(90+i%8*180)+' '+Math.floor(i/8)*102+')" stroke="none">'+
 '<ellipse cy="50" rx="87" ry="49" fill="url(#aura)"/>'+
 plume(57,84+heat,'#ff5225',1)+plume(53,78+heat,'fire',.87)+plume(44,63+heat*.8,'#fff998',.65)+
 plume(34,53+heat*.63,'#fffef2',.38)+sparks+'</g>';
});
const sheet='<svg xmlns="http://www.w3.org/2000/svg" width="2048" height="512" viewBox="0 0 1440 408" preserveAspectRatio="none">'+defs+
 '<radialGradient id="aura"><stop stop-color="#ffcf31"/><stop offset=".56" stop-color="#ff7725" stop-opacity=".54"/><stop offset="1" stop-color="#ff4b17" stop-opacity="0"/></radialGradient>'+jets+'</svg>';
await sharp(Buffer.from(sheet)).png().toFile(out+'ShipJets.png');
if(process.argv.includes('--hull-only'))process.exit(0);


// The repeating field has no discontinuity at a tile boundary.
let seed=451;
function rnd(){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296}
const D=2048, data=Buffer.alloc(D*D*3), tau=Math.PI*2;
for(let j=0;j<D;j++){
 const y=tau*j/D;
 for(let i=0;i<D;i++){
  const x=tau*i/D,k=3*(j*D+i);
  let f=0;
  for(let p=1;p<=64;p*=2)f+=Math.sin(p*x+Math.sin(y*p*3)+.4)*Math.cos(p*y*2+Math.cos(p*x*2))/Math.sqrt(p);
  const band=Math.pow(.5+.5*Math.cos(3*y+2*x+.72*Math.sin(2*x)+.46*f),7);
  const light=band*(.65+f*.28+rnd()*.15),purple=.5+.5*Math.sin(2*y-x);
  data[k]=Math.max(3,9+7*f+light*(23+73*purple));
  data[k+1]=Math.max(8,19+7*f+light*(62-47*purple));
  data[k+2]=Math.max(26,56+19*f+light*103);
 }
}
let art=repeat(2700,i=>{
 const x=9+Math.floor(rnd()*(D-18)),y=9+Math.floor(rnd()*(D-18)),r=.55+2*rnd();
 return '<g transform="translate('+x+' '+y+')" opacity="'+(.35+rnd()*.65)+'">'+(i%17===0?
 path('M0 -9 Q1 -1 9 0 Q1 1 0 9 Q-1 1 -9 0 Q-1 -1 0 -9','#fffada',0):circle(0,0,r,i%3?'#a6d8ff':'#ffebaf'))+'</g>';
});
function planet(x,y,r,a,b,c,ring=true){
 const id='p'+x;
 return `<g transform="translate(${x} ${y}) rotate(-21) scale(${r/100})">
 <defs><clipPath id="${id}"><circle r="100"/></clipPath></defs>
 ${circle(0,0,100,a)}
 <g clip-path="url(#${id})">${repeat(5,i=>path('M-110 '+(-78+i*40)+' q33 -9 65 0 t70 0 t90 0 v16 q-47 10 -90 0 t-70 0 t-65 0Z',i%2?c:b,0))}
 ${path('M-110 8 Q-55 112 52 54 Q95 30 94 -61 L130 130 H-110Z','#391a6d',0).replace('<path','<path opacity=".27"')}</g>
 ${ring?path('M-97 -19 C-230 -6 -208 17 0 17 S230 -6 97 -19 C212 -20 268 32 0 32 S-212 -20 -97 -19Z','#ffeb9b',0):''}</g>`;
}
// On the 350-unit three-deck cutaway the glass centres pass through
// texture latitudes 200, 800 and 1280. Repeat the near planet across the seam.
const peach=x=>planet(x,1310,142,'#ffb168','#ff8d75','#fee09b');
art+=planet(278,202,72,'#357de3','#47bfff','#6bdaff')+
 planet(506,708,137,'#a577ed','#f580ab','#ffd28a')+
 planet(860,874,57,'#ff997e','#ff7380','#ffd395',false)+
 peach(25)+peach(D+25)+planet(765,1266,62,'#268cec','#40b4fa','#6de6ff',false)+
 planet(1102,1694,103,'#ad6bf9','#fc74aa','#fee6ad')+planet(248,1690,45,'#12accc','#81f6e4','#4375e7',false)+
 planet(1514,361,88,'#eb94ff','#9d6ef8','#fee8ff')+planet(1690,933,48,'#e9795c','#ef915b','#ffd282')+
 planet(1765,1540,71,'#1574fc','#12dddf','#93eeff')+planet(1265,1899,26,'#ff8b94','#ffd479','#ffe8e6',false);
const overlay=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${D}" height="${D}" stroke="none">${art}</svg>`);
await sharp(data,{raw:{width:D,height:D,channels:3}}).composite([{input:overlay}]).png().toFile(out+'FlightSky.png');

