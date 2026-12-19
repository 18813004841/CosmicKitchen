// Character portraits and props used by the gallery.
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
 await bake('Unit'+i,200,200,body+head,defs);
}
await bake('Toque',100,100,rect(22,50,56,39,7,snow)+circle(24,43,21,snow)+circle(75,43,21,snow)+circle(50,30,25,snow)+rect(23,35,54,28,5,snow,0)+rect(22,74,56,11,3,gold));
await bake('Pan',100,100,path('M62 53 L96 37 97 46 63 63Z',gold)+path('M4 43 H76 Q66 82 25 68Z','#586080')+rect(3,40,74,8,4,'#b9def0'));
await bake('Tray',100,100,group('translate(0 39) scale(1.190476)',servingTray));
