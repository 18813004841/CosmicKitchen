// Bake original vector artwork into the two clients' shared resource folder.
import {servingTray} from './ServingTray.mjs';
import {createRequire} from 'node:module';
import fs from 'node:fs';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const out='Assets/Art/Resources/Stars/';
fs.mkdirSync(out,{recursive:true});
const rep=(n,f)=>Array.from({length:n},(_,i)=>f(i)).join('');
const g=(id,a,b)=>'<linearGradient id="'+id+'" x2="0" y2="1"><stop stop-color="'+a+'"/><stop offset="1" stop-color="'+b+'"/></linearGradient>';
const path=(d,c,w=3)=>'<path d="'+d+'" fill="'+c+'" stroke-width="'+w+'"/>';
const circle=(x,y,r,c,w=3)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" stroke-width="'+w+'"/>';
const rect=(x,y,w,h,r,c,s=3)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'" fill="'+c+'" stroke-width="'+s+'"/>';
const group=(t,p)=>'<g transform="'+t+'">'+p+'</g>';
const sym=p=>p+group('translate(200 0) scale(-1 1)',p);
const gold='url(#gold)',skin='url(#skin)',ink='#19163c',snow='#fffadc';
function vector(w,h,d,defs='',scale=2){
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w*scale+'" height="'+h*scale+'" viewBox="0 0 '+w+' '+h+'"><defs>'+g('gold','#fff799','#f98928')+defs+'</defs><g stroke="'+ink+'" stroke-linecap="round" stroke-linejoin="round">'+d+'</g></svg>';
 return Buffer.from(svg);
}
async function bake(name,w,h,d,defs='',scale=2){
 await sharp(vector(w,h,d,defs,scale)).png().toFile(out+name+'.png');
}
// The same palette and crest define each recruit from the rear.
const backs=[];
const boardingOnly=process.argv.includes('--boarding');
const colors=['#b7aaff','#ff75af','#9ceaff','#ff642d','#42e9c1','#9cd5ff','#cb8cff','#885aff','#ffee54','#fc5292','#ffa459','#7985ff','#a4fbda','#b79788','#6dd9ec','#fe8cff','#b8eeff','#ffe269','#fd9be4'];
for(let i=5;i<24;i++){
 const c=colors[i-5],v=i-5,dark=['#553889','#a12a66','#1669ab','#9e212d','#146488'][v%5];
 const defs=g('skin',c,dark)+g('coat','#736edd','#233275');
 const eye=(x,y,r)=>circle(x,y,r,snow)+circle(x+1,y+1,r*.63,ink,0)+circle(x-2,y-3,r*.23,'white',0);
 const gem=(x,y)=>group('translate('+x+' '+y+')',path('M0 -12 L10 0 0 12 -10 0Z',gold)+path('M0 -7 L5 0 0 5 -5 0Z',c,0));
 const crest=[
 sym(path('M53 76 L21 57 12 20 61 47 83 70Z',gold)+path('M42 65 L24 40 60 59Z',dark,0)),
 path('M17 81 Q22 15 100 14 Q178 15 183 81 Q160 108 100 88 Q35 103 17 81Z',skin)+circle(65,46,14,snow)+circle(120,38,10,snow)+circle(153,60,9,snow),
 sym(path('M58 61 Q8 65 8 29 Q36 48 48 20 Q80 29 84 64Z',skin)+path('M24 44 L59 47 66 60Z',gold)),
 path('M62 68 Q28 42 67 15 L84 40 110 2 121 37 152 19 138 71Z',skin)+path('M86 56 L109 27 117 54Z',gold),
 sym(path('M57 97 Q5 99 4 48 L21 53 18 30 Q64 46 69 78Z',skin)+path('M15 60 L46 83 33 56Z',gold)),
 sym(path('M70 57 Q27 38 60 11 Q41 43 86 42Z',gold)+circle(58,15,9,c)),
 path('M49 64 L33 15 74 42 100 3 128 40 166 15 151 76Z',skin)+path('M100 12 L116 43 97 57Z',snow,0),
 path('M32 77 Q53 28 125 4 L109 28 153 18 167 78Z',skin)+gem(104,40),
 sym(path('M49 87 L14 57 35 57 8 13 72 45Z',gold)+path('M30 34 L57 51 55 64Z',skin)),
 rep(10,j=>group('rotate('+j*36+' 100 87)',path('M74 53 L100 3 123 44Z',gold)))
 ][v%10];
 const eyes=v%4==1?eye(100,91,24):v%4==3?eye(69,90,13)+eye(100,85,16)+eye(131,90,13):sym(eye(76,91,17));
 let body=sym(rect(53,165,39,25,11,skin)+path('M48 182 Q66 168 92 180 L92 194 48 194Z',ink))
 +rect(50,111,100,65,28,'url(#coat)',5)+sym(circle(56,136,24,skin)+circle(40,152,18,gold)+circle(34,148,6,snow,0))
 +path('M61 136 L100 156 139 136 127 163 100 171 72 163Z',gold)+gem(100,155);
 let head=rect(38,44,124,93,v%4===0?25:46,skin,5)+rect(48,65,104,57,26,dark,2)
 +eyes+path('M90 110 Q100 120 111 109','none',4)+sym(circle(58,109,5,'#ffb0a4',0));
 if(v%10===1)head+=crest;else head=crest+head;
 head+=path('M44 60 Q100 33 156 60 L154 69 Q100 52 46 69Z',gold)+gem(100,56);
 if(i<15)head+=sym(circle(45,70,7,gold));
 const back=rect(38,44,124,93,v%4===0?25:46,skin,5);
 const band=path('M42 61 Q100 81 158 61 L157 71 Q100 92 43 71Z',gold);
 const pack=rect(68,126,64,48,12,'url(#coat)',4)+path('M71 144H129','none',3)+gem(100,149);
 backs.push(vector(200,200,body+pack+(v%10===1?back+crest:crest+back)+band,defs));
 if(!boardingOnly)await bake('Unit'+i,200,200,body+head,defs);
}
await (await import('./LiftWalk.mjs')).bakeWalk(sharp,backs);
if(boardingOnly)process.exit(0);
const palette=[
 ['#d7d7ff','#8873c7','#413768','#6858ba'],
 ['#994d62','#4a223f','#ff7b23','#ff3b22'],
 ['#82f7ee','#289cce','#164f94','#15c6d1'],
 ['#f6ffff','#87c7fc','#448aba','#74caff'],
 ['#95e3ae','#387b89','#18474a','#47d8a0'],
 ['#ecbaff','#9c54d8','#432568','#bc51ed']
];
for(const [i,[a,b,edge,hue]] of palette.entries()){
 const defs=g('floor',a,b)+g('sky','#080e3d',hue);
 // Flat, worn stone with chipped edges and a shallow front face. No UI bevels.
 const surfaces=[
 ['#c9c1e8','#938abe','#695f97','#363158','#f5e8ff'],
 ['#ba7f73','#82505b','#533143','#331e36','#ffce8c'],
 ['#83dfd4','#429eb3','#24718c','#104464','#c4fff3'],
 ['#cdf6ff','#8abddf','#527ba9','#283e68','#ffffff'],
 ['#9eca88','#568675','#3e665b','#213b49','#d9ffae'],
 ['#d5b1e7','#996ec6','#77549a','#422951','#ffe4ff']
 ];
 const [sun,base,shade,deep,light]=surfaces[i];
 const ellipse=(x,y,w,h,col)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+w+'" ry="'+h+'" fill="'+col+'" stroke="none"/>';
 for(let v=0;v<4;v++){
  let seed=1827+i*73+v*87;
  const rand=n=>{seed=(seed*16807)%2147483647;return Math.floor(seed/2147483647*n)};
  const notch=20+rand(78),nick=45+rand(98);
  const lip='M2 182 L8 190 39 191 44 187 47 191 122 191 130 185';
  const plane='M2 11 L9 3 '+notch+' 3 '+(notch+4)+' 7 '+(notch+10)+' 3 121 3 130 10 130 '+nick+' 126 '+(nick+6)+' 130 '+(nick+10)+' 130 185 122 191 47 191 44 187 39 191 8 190 2 182 2 124 6 119 2 116Z';
  let ground=rect(0,0,132,200,0,deep,0)+path(lip+' L128 192 122 198 10 198 3 193Z',shade,0)+path(plane,'url(#soil)',1);
  ground+='<g stroke="'+light+'" opacity=".62">'+path('M4 98 L5 12 11 6 H'+notch+' M'+(notch+11)+' 6 H119 L127 12','none',2)+'</g>';
  ground+='<g opacity=".26">'+rep(54,j=>{
    let x=rand(122)+4,y=rand(174)+8;
    return ellipse(x,y,1+rand(5),.4+rand(2),j%2?shade:light);
  })+'</g>';
  ground+='<g opacity=".29">'+rep(29,j=>{
    let x=rand(117)+6,y=rand(170)+10;
    return group('translate('+x+' '+y+')',path('M-3 0 L4 -2 8 0 4 2Z',j%2?sun:shade,0));
  })+'</g>';
  const fracture='M'+(notch+5)+' 6 l-3 12 8 9 -13 13 3 10 -5 -10 10 -13 -7 -7Z';
  ground+=path(fracture,shade,0)+path('M130 '+nick+' l-14 8 -6 13 -19 9 17 -11 5 -13Z',shade,0);
  const crater=(x,y,r)=>ellipse(x,y+3,r+2,r*.61,light)+ellipse(x,y,r+1,r*.65,shade)+ellipse(x+1,y+3,r-2,r*.46,base);
  let patch='';
  if(i===0)patch=crater(0,0,17)+crater(22,-11,6)+crater(-13,17,5);
  if(i===1)patch=path('M-23 -29 L-5 -6 14 -4 6 12 21 29 4 19 -1 8 7 0 -8 -2Z','#582539',1)+path('M-16 -20 L-4 -6 12 -2 2 10 14 23 -2 11 7 0 -6 -4Z','#ff9635',0)+path('M9 -2 L16 -16 23 -18 15 -12 12 -1Z','#f97434',0);
  if(i===2)patch=rep(3,j=>group('translate(0 '+j*9+')',path('M-26 -2 Q-12 -6 2 -2 T29 -2 Q14 4 0 0 T-26 -2',light,0)))+ellipse(16,-16,5,3,sun);
  if(i===3)patch=path('M-30 12 L26 -34 -6 1 26 -9 -19 28 1 3Z',light,0)+path('M-22 -12 L4 -20 -6 -9 26 -9 1 -5 -9 8Z',sun,0);
  if(i===4)patch=rep(6,j=>group('rotate('+j*60+')',path('M0 0 Q-14 -16 2 -26 Q10 -18 0 0',j%2?sun:shade,0)))+circle(0,0,5,light,0);
  if(i===5)patch=path('M-23 11 L-4 -22 9 -32 0 2 26 -8 10 8Z',shade,0)+path('M-19 7 L5 -24 -5 1 19 -4 0 6Z',light,0);
  ground+='<g opacity="'+(v===3?.24:.61)+'">'+group('translate('+[40,89,45,79][v]+' '+[55,100,142,66][v]+') scale('+[1,.84,.68,.92][v]+')',patch)+'</g>';
  ground+=rep(3,j=>{
    const x=14+rand(100),y=18+rand(154);
    return group('translate('+x+' '+y+') scale('+(rand(5)+3)/10+')',ellipse(1,4,11,5,shade)+path('M-8 2 L-5 -5 5 -7 10 1 3 5Z',sun,1)+path('M-7 1 L-2 -4 4 -5 1 -2Z',light,0)+path('M5 -7 L10 1 3 5 1 0Z',base,0));
  });
  await bake('Tile'+i+(v?'_'+v:''),132,200,ground,g('soil',sun,base));
 }
 let sky=rect(0,0,720,1280,0,'url(#sky)',0)+rep(310,j=>circle(j*2671%720,j*j*17%1279,j%4*.65+1,'#fffaff',0))
 +circle(630,150,113,skin,4)+group('rotate(-24 630 150)','<ellipse cx="630" cy="150" rx="182" ry="27" stroke="'+a+'" fill="none" stroke-width="12"/>');
 for(let j=0;j<14;j++)sky+=group('translate('+(j%2?720:0)+' '+(j*94+75)+') rotate('+(j*51)+') scale('+(1+j%4*.4)+')',path('M-23 -11 L-3 -29 24 -10 21 13 4 22 -19 16Z',skin)+circle(5,1,7,b,0));
 const horizon=[
 path('M0 1190 Q270 987 720 1120 V1280 H0Z',skin),
 path('M0 1170 L100 1080 180 1110 306 990 394 990 570 1112 620 1099 720 1150 V1280 H0Z',skin)+path('M246 1046 L306 990 394 990 488 1065 396 1025 362 1125 332 1010 285 1081 299 1027Z',gold),
 rep(3,j=>path('M0 '+(1030+j*45)+'q60 -38 120 0 t120 0 t120 0 t120 0 t120 0 t120 0 v240 H0Z',j==1?a:b)),
 path('M0 1120 L158 961 259 1089 436 976 558 1089 633 1025 720 1134 V1280 H0Z',skin),
 rep(15,j=>circle(j*52,1089+j%3*34,63,skin)),
 rep(9,j=>group('translate('+(j*90)+' 1170)',path('M-60 0 L-45 -121 0 -175 53 -119 60 0Z',skin)+path('M0 -175 L53 -119 21 -55Z',a,0)))
 ][i];
 sky+=horizon;
 await bake('Sky'+i,720,1280,sky,defs+g('skin',a,b),1);
}
await bake('Shot1',80,80,path('M40 3 L67 40 49 34 44 77 35 77 30 34 12 40Z',gold));
await bake('Shot2',80,80,circle(40,40,33,'#8c4bff')+circle(40,40,23,'#4bfaff')+path('M40 6 L47 34 75 40 47 46 40 74 33 46 6 40 33 34Z',snow,0));
await bake('Toque',100,100,rect(22,50,56,39,7,snow)+circle(24,43,21,snow)+circle(75,43,21,snow)+circle(50,30,25,snow)+rect(23,35,54,28,5,snow,0)+rect(22,74,56,11,3,gold));
await bake('Pan',100,100,path('M62 53 L96 37 97 46 63 63Z',gold)+path('M4 43 H76 Q66 82 25 68Z','#586080')+rect(3,40,74,8,4,'#b9def0'));
await bake('Tray',100,100,group('translate(0 39) scale(1.190476)',servingTray));

await bake('CardSky',140,100,rect(0,0,140,100,0,'url(#space)',0)+rep(55,j=>circle(j*53%140,j*j*57%100,j%6===0?2:1,j%2?'#9ea6fc':'#ffffff',0))+circle(118,77,22,'#9876ea',0)+circle(114,70,6,'#7652b9',0)+circle(15,88,30,'#553074',0),g('space','#170e47','#613bad'));

const glyphs=[
 path('M10 50 L43 12 57 7 53 23 17 56Z','#ecfcff',4)+path('M17 49 L53 13 23 51Z','#70c6f5',0)+path('M9 30 L34 55 28 60 4 36Z',gold,3)+path('M19 47 L9 58 4 53 14 42Z','#fda45c',3),
 path('M7 10 Q49 4 55 55 L47 43 Q42 20 19 17Z',gold,3)+path('M9 11 L55 55 15 26Z','#ffffff',1)+path('M9 52 L48 13 39 12 59 4 51 25 50 17 15 57Z','#b3f7fc',3)+path('M11 41 L22 52 7 60 4 50Z','#f77753',2),
 path('M6 53 L37 21 45 29 13 60Z',gold,3)+path('M39 3 L45 13 59 13 50 24 53 37 39 31 26 37 28 23 18 13 32 13Z','#eea9ff',3)+circle(39,20,5,'white',0)+path('M10 15 L13 23 21 26 13 29 10 37 7 29 0 26 7 23Z','#fff7ae',1)
];
for(let i=0;i<3;i++)await bake('Role'+i,64,64,glyphs[i]);
