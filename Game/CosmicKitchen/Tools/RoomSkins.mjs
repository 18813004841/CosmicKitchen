// Bake the four original restaurant interiors. From the project root run
// node Tools/RoomSkins.mjs [1..4] with sharp installed (or set SHARP_MODULE).
// Geometry is in 720-wide design units. Window openings, seat anchors and
// the split at the worktop correspond to ShipFlight, RoomStyles and OrbitView.
import {createRequire} from 'node:module';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const out='Assets/Art/Resources/';
const themes=[
 // outline, shadow, body, accent, highlight, wall (3 stops), metal (3 stops)
 ['#502134','#631938','#b3264b','#f36680','#ffc3b1','#ffa28d','#ffe8d1','#f4a68e','#ac5233','#ffb343','#fff1ad'],
 ['#0a3541','#003e43','#047b68','#48b977','#d8f497','#48a49c','#cef3ca','#5ac0a4','#8d5124','#ffc253','#fff5ae'],
 ['#232c69','#293581','#4363c2','#65c4fa','#d4fbff','#3a449f','#68e2f6','#dbc6ff','#5768ba','#97efff','#fffdff'],
 ['#160f31','#1c1046','#422481','#8a52cc','#de98ff','#141237','#263278','#4a2671','#934627','#f8af40','#fff5a1']
];
const rep=(count,fn)=>Array.from({length:count},(_,i)=>fn(i)).join('');
const seq=(arr,fn)=>arr.map(fn).join('');
const round=x=>Math.round(x*100)/100;
const fill=c=>c==='none'||c.startsWith('#')||c.startsWith('rgb')?c:'url(#'+c+')';
const g=(s,attrs)=>'<g '+attrs+'>'+s+'</g>';
const at=(x,y,s,r=0,k=1,h=k)=>g(s,'transform="translate('+round(x)+' '+round(y)+') rotate('+round(r)+') scale('+round(k)+' '+round(h)+')"');
const pair=(s,w=720)=>s+at(w,0,s,0,-1,1);
const fade=(alpha,s)=>g(s,'opacity="'+alpha+'"');
const color=(c,s)=>g(s,'stroke="'+c+'"');
const style=(c,t)=>' fill="'+fill(c)+'" stroke-width="'+t+'"/>';
const p=(d,c,t=3)=>'<path d="'+d+'"'+style(c,t);
const line=(d,c,t=2)=>color(fill(c),p(d,'none',t));
const box=(x,y,w,h,r,c,t=3)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+r+'"'+style(c,t);
const ring=(x,y,a,b,c,t=2)=>color(fill(c),oval(x,y,a,b,'none',t));
const oval=(x,y,a,b,c,t=3)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+a+'" ry="'+b+'"'+style(c,t);
const dot=(x,y,r,c,t=0)=>oval(x,y,r,r,c,t);
const radial=(n,f)=>rep(n,i=>at(0,0,f(i),360*i/n));
const stops=cs=>seq(cs,(c,i)=>'<stop offset="'+i/(cs.length-1)+'" stop-color="'+c+'"/>');
const grad=(id,cs,horiz=false)=>'<linearGradient id="'+id+'" x2="'+(horiz?1:0)+'" y2="'+(horiz?0:1)+'">'+stops(cs)+'</linearGradient>';
const aura=(id,c)=>'<radialGradient id="'+id+'"><stop stop-color="'+c+'"/><stop offset="1" stop-color="'+c+'" stop-opacity="0"/></radialGradient>';
const pattern=(id,w,h,content)=>'<pattern id="'+id+'" width="'+w+'" height="'+h+'" patternUnits="userSpaceOnUse">'+content+'</pattern>';
const gleam=(x,y,s=1,c='#fffef2')=>at(x,y,p('M0 -19 Q1 -2 13 0 Q1 2 0 19 Q-1 2 -13 0 Q-1 -2 0 -19',c,0),0,s);
const gloss=(x,y,r=1)=>at(x,y,fade(.82,line('M-21 4 Q-13 -4 5 -4','#fff',4)+dot(14,-4,2.5,'#fff')),-9,r);
const W='#fffbef',night='#071840';
for(let id=1;id<=4;id++){
 if(process.argv[2] && Number(process.argv[2])!==id)continue;
 const [ink,dark,base,vivid,pale,wall1,wall2,wall3,bronze,gold,ivory]=themes[id-1];
 const pick=(...choices)=>choices[id-1];
 let seed=23045+id;
 const rnd=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
 const definitions=
 grad('wall',[wall1,wall2,wall3])+grad('light',[W,ivory,gold])+grad('face',[pale,vivid,base,dark])+
 grad('tone',[base,vivid,pale])+grad('deep',[ink,dark,base])+grad('panel',[dark,base,dark])+
 grad('metal',[ivory,gold,bronze,gold])+grad('edge',[bronze,gold,ivory,gold,bronze],true)+
 grad('rod',[bronze,gold,ivory,W,gold,bronze,'#793037',gold],true)+
 grad('velour',[vivid,base,dark,base,vivid],true)+grad('glaze',[base,vivid,pale,vivid,base],true)+
 grad('amber',['#b54318','#ff910e','#ffdf5c','#fff2a1'])+grad('bark',['#a64b38','#6b2b30','#381829'])+
 grad('petal',['#fff8df','#ffd1d0','#fc789b'])+grad('pink',['#ffbac6','#ff7392','#c72866'])+
 grad('leaf',['#e3fc69','#63be48','#027559'])+grad('evergreen',['#52e39c','#009773','#005651'])+
 grad('lime',['#fcffc2','#c0ed4e','#288e6b'])+grad('ice',['#fffaff','#c3f6ff','#7cd7ff','#7580e2','#334aaf'])+
 grad('snow',['#fff','#e4faff','#a7c2ff'])+grad('glass',['#7be7ee','#bcffc8','#fff8db'])+
 grad('cosmos',['#10133d','#382271','#275497','#387db7'])+grad('jade',['#67faff','#159fb0','#135176'])+
 grad('timber',['#ffce7b','#ea9554','#bd5a38'])+grad('lacquer',['#f66a45','#c6352a','#75132a'])+
 grad('paving',[wall2,wall3,wall1])+grad('marble',['#fffae1','#edffd9','#9adea7'])+
 grad('sky',['#121841','#254893','#78378a'])+grad('arctic',['#172269','#4252b4','#71e0ff','#daeaff'])+
 aura('ray',ivory)+aura('halo','#fff')+aura('shade',ink)+aura('haze',pale)+aura('ruby',vivid)+
 pattern('waves',44,22,rep(2,j=>at(j*22,j*11,rep(4,i=>line('M'+(-21+5*i)+' 11 a'+(21-5*i)+' '+(21-5*i)+' 0 0 1 '+(42-i*10)+' 0',ivory,1.5)))))+
 pattern('weave',24,24,box(0,0,24,24,0,'#bd7934',0)+line('M0 0L24 24 M24 0L0 24','#ffdc78',5)+line('M12 0L24 12 12 24 0 12Z','#75482b',1.6))+
 pattern('quilt',44,36,line('M0 0L44 36 M44 0L0 36',dark,3)+line('M0 3L44 39 M44 3L0 39',vivid,1.5)+dot(22,18,3,gold,1))+
 pattern('stars',86,74,gleam(24,25,.34,ivory)+dot(14,66,1.4,W)+dot(76,11,1,gold)+dot(58,39,2,pale)+dot(42,57,1.2,W));
 // Supersample once and add subtle, deterministic paper tooth at print resolution.
 async function save(part,h,art,scale=1.5){
  const svg='<svg xmlns="http://www.w3.org/2000/svg" width="2160" height="'+3*h+'" viewBox="0 0 720 '+h+'"><defs>'+definitions+'</defs><g stroke="'+ink+'" stroke-linejoin="round" stroke-linecap="round">'+art+'</g></svg>';
  const {data,info}=await sharp(Buffer.from(svg)).resize(Math.round(720*scale),Math.round(h*scale)).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  let noise=642;
  for(let i=0;i<data.length;i+=4){
   noise=(Math.imul(noise,1664525)+1013904223)>>>0;
   if(!data[i+3])continue;
   const n=(noise>>>30)-1.5;
   for(let j=i;j<i+3;j++)data[j]=Math.max(0,Math.min(255,data[j]+n*1.2));
  }
  await sharp(data,{raw:info}).png({compressionLevel:8}).toFile(out+'Room'+id+part+'.png');
 }
 const rivet=(x,y,r=6)=>dot(x,y,r,'metal',1.7)+dot(x-r*.25,y-r*.33,r*.3,W);
 const bead=(x,y,r,c='face')=>dot(x,y,r,c,2)+dot(x-r*.27,y-r*.36,r*.25,W);
 const tassel=(x,y,s=1)=>at(x,y,p('M-4 5 Q-7 13 -9 39 Q0 44 9 39 Q7 15 4 5Z','glaze',2)+line('M-3 9L-5 37 M2 9L3 38',pale,1.6)+rivet(0,3,7),0,s);
 const diamond=(x,y,s=1)=>at(x,y,p('M0 -24 L15 -3 0 24 -15 -3Z','ice',2.5)+p('M0 -23L0 -3H-14M0 -3L14 -3 0 23',W,0)+p('M0 -3 L-14 -3 0 23','#68aff3',0),0,s);
 const jewel=(x,y,s=1)=>at(x,y,oval(0,0,18,23,'metal',3)+oval(0,0,13,17,'jade',2)+dot(-4,-7,4,W)+gleam(5,6,.37),0,s);
 const sakura=(x,y,s=1,r=0,t='petal')=>at(x,y,radial(5,()=>p('M0 0 Q-18 -15 -7 -26 Q-3 -29 0 -22 Q3 -29 7 -26 Q18 -15 0 0Z',t,1.2))+
 radial(5,()=>line('M0 -3 V-13','#cb4161',1.2)+dot(0,-12,2,'#ffbd43'))+dot(0,0,5,'#ffe85f',1.5),r,s);
 const leaf=(x,y,s,a,c='leaf')=>at(x,y,p('M0 0Q-30 -26 0 -62Q30 -26 0 0Z',c,2.5)+fade(.32,p('M0 0Q-29 -26 0 -62Q-9 -28 0 0',W,0))+line('M0 2 Q-6 -25 0 -52','#137d52',2),a,s);
 const flake=(x,y,s=1)=>at(x,y,radial(6,()=>line('M0 1 V-29 M-10 -25L0 -16 10 -25 M-6 -14 L0 -9 6 -14',ink,6)+line('M0 1 V-29 M-10 -25L0 -16 10 -25 M-6 -14 L0 -9 6 -14',W,3))+dot(0,0,8,'ice',2),0,s);
 const star=(x,y,s=1)=>at(x,y,p('M0 -31L9 -10 31 -8 15 7 19 27 0 17 -19 27 -15 7 -31 -8 -9 -10Z','metal',2.5)+p('M0 0L0 -29 9 -10 28 -7 M0 0L-18 25 -14 6 -29 -8',ivory,0)+dot(0,0,5,W),0,s);
 const emblem=(x,y,s=1)=>pick(sakura(x,y,s),at(x,y,leaf(1,11,.55,-58)+leaf(0,11,.55,58)+leaf(0,12,.73,0,'lime')+rivet(0,12),0,s),flake(x,y,s),star(x,y,s));
 const scattering=(x,y,w,h,n)=>rep(n,()=>{
   const a=x+rnd()*w,b=y+rnd()*h,size=.3+rnd()*.6;
   if(id===1)return at(a,b,p('M0 0Q-12 -4 -6 -16Q7 -12 0 0Z','pink',.8),rnd()*360,size);
   return fade(.5+rnd()*.5,gleam(a,b,size*.6,id===2?ivory:W));
 });

 // Four architectural vocabularies. The large props sit outboard of the chef.
 function bough(){
   const wood='M-40 234 Q13 95 121 84 Q178 76 213 41 M50 117 Q105 109 154 142 M74 104 Q90 59 125 38 M139 80 Q211 98 271 62 M0 149 Q36 79 34 40';
   const blossoms=seq([[0,102,38],[15,71,36],[47,76,32],[90,56,26],[120,35,44],[166,33,28],[187,92,22],[57,110,36],[90,111,22],[131,128,26],[9,158,25],[240,72,19],[263,46,16]],([x,y,r])=>
     leaf(x,y,.7,30+r*2,'evergreen')+leaf(x,y,.55,-20-r*2)+
     rep(14,j=>{const a=rnd()*6.28,b=r*Math.sqrt(rnd());return dot(x+b*Math.cos(a),y+b*Math.sin(a),8+rnd()*10,['#d14669','#f87591','#ffabc0','#ffdde1'][j%4]);})+
     rep(5,i=>sakura(x+Math.cos(i*2.5)*r*.75,y+Math.sin(i*2.5)*r*.72,.39+rnd()*.38,i*39,i===0?'pink':'petal')));
   return line(wood,ink,11)+line(wood,'#983e3e',5)+blossoms+scattering(4,76,252,121,18);
 }
 function paperLamp(x,y,s){
   return at(x,y,oval(0,0,110,126,'ray',0)+line('M0 -170V61',ink,4)+tassel(0,63,1.1)+
    rectCap(-64)+oval(0,0,42,59,'lacquer',3)+oval(0,0,35,57,'amber',1.4)+
    oval(0,7,34,46,'ray',0)+fade(.54,rep(7,i=>{const b=38-Math.pow(i-3,2)*1.1;return line('M-'+b+' '+(i*12-36)+'q'+b+' 7 '+(2*b)+' 0','#a62733',1.7);}))+
    sakura(0,0,.93,18)+rectCap(53)+gleam(-24,-29,.57),0,s);
 }
 function rectCap(y){return box(-22,y,44,13,4,'bark')+box(-21,y+4,42,3,0,gold,0)}
 function teaSet(){
   // A lacquered floating shelf with a glazed pot and cups.
   const pot=p('M34 9 C81 -17 80 45 39 38','none',13)+line('M34 9 C81 -17 80 45 39 38','#6fbaa2',7)+
    p('M-37 10 Q-53 16 -76 -14 L-88 -10 Q-65 47 -36 36Z','glass')+
    oval(0,23,46,34,'glass')+oval(0,-4,33,7,'evergreen')+rivet(0,-15,9)+sakura(-5,24,.66)+gloss(-23,12,.63);
   const cup=p('M-24 0 H24 Q22 32 0 32 Q-22 32 -24 0Z','petal')+oval(0,0,24,6,'light')+oval(0,0,18,3,'#98ad4f',0)+sakura(0,17,.33);
   return box(-94,50,188,20,7,'bark')+box(-98,45,196,11,5,'light')+at(-13,-5,pot,0,.89)+at(53,18,cup,0,.95)+at(-67,26,cup,0,.69);
 }
 function vines(){
   return rep(6,i=>{
    const x=12+i*30, length=200-25*i+(i%2)*30;
    return line('M'+x+' 0q-16 '+length*.45+' 4 '+length,'#124f43',4)+
     rep(5,j=>leaf(x-4,length*(1-j*.2),.28+rnd()*.46,150+(j%2?68:-20),['leaf','evergreen','lime'][(i+j)%3]));
   })+rep(10,i=>leaf(98,10,.99+rnd()*.9,102+i*16,i%3===0?'leaf':'evergreen'))+
    seq([[43,81,18],[83,58,15],[130,89,19],[15,136,17],[187,44,12]],([x,y,r])=>bead(x,y,r,'amber')+leaf(x,y-r*.8,.28,72)+gleam(x+9,y+6,.4));
 }
 function citrus(){
    return oval(0,0,117,142,'ray',0)+
     p('M-39 -16L-26 48 Q0 55 26 48L39 -16Z','rod')+
     oval(0,-16,40,13,'edge')+oval(0,-17,33,9,'#5e3622',2)+
     p('M-10 -20L-12 -89L-45 -119L-41 -122L-6 -103L12 -151L18 -144L7 -96L38 -123L42 -120L5 -69L9 -20Z','bark')+
     rep(30,i=>{const a=i*2.4,b=62*Math.sqrt(i/30);return leaf(Math.cos(a)*b,-132+Math.sin(a)*b*.72,.65+rnd()*.54,Math.cos(a)*76-8,i%2?'leaf':'evergreen');})+
     seq([[-49,-148,24],[11,-173,23],[57,-137,21],[-6,-100,26],[-66,-92,16],[45,-78,14]],([x,y,r])=>
       bead(x,y,r,'amber')+leaf(x,y-r*.8,.55,63)+dot(x+6,y+7,1.7,bronze)+gleam(x-9,y-8,.48))+
     rep(9,i=>leaf(-32+i*8,-22,.52+rnd()*.24,98+i*20,i%2?'lime':'leaf'))+oval(0,37,12,12,'panel')+rivet(0,37,6);
 }
 function bottles(){
   const bottle=p('M-9 -62H9V-37 Q31 -20 26 -1 L23 26 Q0 33 -23 26L-26 -1Q-31 -20 -9 -37Z','glass')+p('M-22 -13Q0 -2 22 -13L19 21 Q0 27 -19 21Z','amber',1)+box(-13,-67,26,9,2,'metal')+oval(0,4,13,13,W,2)+leaf(0,10,.22,11)+line('M-16 -26 Q-24 -20 -20 5',W,4);
   return box(-85,31,172,18,6,'metal')+box(-91,27,182,10,3,'panel')+at(-49,-7,bottle,0,.87)+at(0,-12,bottle,0,1.25)+at(57,-4,bottle,0,.81)+
    leaf(0,-94,.75,44)+leaf(0,-94,.52,-48)+leaf(56,-53,.39,83)+gleam(-22,-14,.6);
 }
 function dropLamp(x,y,s){
   return at(x,y,line('M0 -149V-42',bronze,3)+oval(0,0,85,105,'ray',0)+p('M0 -57 Q66 0 0 47 Q-66 0 0 -57Z','glass')+
    p('M0 -57 Q28 0 0 47 Q-28 0 0 -57Z','light',2)+rivet(0,-50,8)+bead(0,45,7,'amber')+gleam(-14,-4,.5),0,s);
 }
 function crystal(x,y,k,a,c='ice'){
   return at(x,y,p('M-19 0L-23 -88L0 -129L24 -82L17 0Z',c,3)+
    p('M-22 -88L-5 -68L0 -127Z',W,0)+p('M0 -127L-5 -68L23 -82Z','#bceeff',0)+
    p('M-5 -68L22 -82L16 -2L-5 -2Z','#526bcd',0)+fade(.55,p('M-5 -26L20 -61L18 -47L-5 -16Z','#90eaff',0))+
    line('M-4 -3L-5 -68L-19 -85',W,2)+gleam(-7,-76,.48),a,k);
 }
 function crystals(){
   return oval(0,-18,126,185,'haze',0)+
    crystal(-35,0,.87,-24)+crystal(20,8,1.31,19)+crystal(-14,0,1.62,-5)+crystal(22,4,.95,37)+
    crystal(0,6,.85,9)+crystal(0,14,.74,-38)+crystal(-37,9,.39,-28)+
    p('M-93 24 Q-74 -7 -52 7 Q-20 -9 8 11 Q33 -11 66 5 Q79 3 93 25Z','snow')+
    gleam(45,-135,1.2)+gleam(-47,-64,.87)+gleam(-7,-127,.65);
 }
 function pine(){
    const branch=rep(5,i=>at(0,18*i,p('M0 -88 Q-14 -46 -'+(21+10*i)+' 3 Q0 29 '+(21+i*10)+' 3 Q19 -46 0 -88Z','face')+
     p('M-'+(21+10*i)+' 2 Q-30 -39 -3 -30 Q24 -30 '+(21+10*i)+' 2 Q-3 -14 -'+(21+10*i)+' 2Z','snow',1.6)))+
     rep(9,i=>bead(Math.sin(i*4)*i*5,i*13-33,4.5,'light'));
    return branch+gleam(0,-94,1.3);
 }
 function aurora(w){
   return box(0,0,w,722,0,'arctic',0)+box(0,0,w,722,0,'stars',0)+
    fade(.53,rep(13,i=>at(0,i*12,line('M-15 315 Q231 530 385 360 T750 337',i%4===0?'#8acbff':'#5affee',6))))+
    p('M0 660V429L66 475L144 387L266 521L404 414L489 543L583 407L640 472L720 410V700Z','ice',0)+
    p('M0 700V556L144 387L106 494L176 472L260 546L404 414L379 548L488 580L583 407L564 541L720 509V700Z','face',0)+
    p('M0 570Q134 483 317 557T720 510V722H0Z','snow',0)+
    rep(30,i=>at(12+i*24,555+Math.sin(i*.45)*14,p('M0 -85L-15 -40H-10L-24 -5H-17L-34 32H34L17 -5H25L10 -40H15Z',i%2?'#505ab1':'#7193e6',0),0,.46+rnd()*.37))+
    p('M0 541 Q190 635 343 573 T720 565V722H0Z','ice',0);
 }
 function chandelier(){
   return oval(0,-5,125,140,'ruby',0)+rep(5,i=>at(-47+i*23,0,line('M0 -154V'+(i%2?36:0),gold,2)+diamond(0,i%2?39:0,.58)))+
    box(-69,-36,138,14,7,'metal')+star(0,-36,.86);
 }
 function orrery(){
   const dial=ring(0,0,75,75,ink,13)+ring(0,0,75,75,gold,8)+
    radial(20,i=>line('M0 -72v'+(i%5?7:12),ivory,2.2));
   return dot(0,0,126,'ray')+box(-8,25,16,85,6,'rod')+oval(0,106,45,10,'edge')+
    oval(0,94,27,10,'metal')+at(0,0,dial,-25)+
    at(0,0,ring(0,0,88,26,gold,5),47)+dot(0,0,43,'face',3)+
    fade(.84,p('M-42 -6Q-19 9 41 -17 Q43 12 27 26 Q-29 35 -42 -6','#8d7bfa',0))+
    at(0,0,p('M-42 -15 Q-95 12 0 9 T42 -15 Q136 19 0 22 T-42 -15Z','light',1.2),-19)+
    gleam(-15,-20,.82)+star(48,-57,.69)+bead(-63,42,8,'jade')+gleam(-54,-51,.65);
 }
 function curtain(){
   return p('M-16 0H234 Q179 113 41 135 Q88 178 74 245 L-20 273Z','velour',4)+
    p('M-20 8H162 Q99 108 24 130 Q39 207 18 249 L-20 251Z','velour',3)+
    line('M0 134 Q144 141 231 3',gold,8)+line('M0 119 Q126 129 206 0',ivory,2)+
    line('M0 147 L42 130 Q68 171 68 207',gold,4)+tassel(68,193,.91)+jewel(39,128,1.22);
 }
 function drape(){
   return box(0,0,720,724,0,'cosmos',0)+box(0,0,720,722,0,'stars',0)+
    pair(box(6,276,173,461,86,'panel',4)+color(gold,box(12,284,161,440,81,'none',3))+
     box(26,308,133,401,67,'cosmos')+box(27,310,132,398,64,'stars',0)+
     line('M164 407V696M22 423V698',ivory,3)+line('M100 265 V402',gold,3)+star(100,394,.61))+
    radialMap();
 }
 function radialMap(){
   return at(360,504,fade(.41,rep(4,i=>ring(0,0,87+i*23,87+i*23,gold,2))+
     radial(40,i=>line('M0 -155V-'+(i%5?144:65),gold,1.5))+star(0,0,1.6)));
 }
 function upper(dining){
   let a=box(0,0,720,726,0,'wall',0);
   switch(id){
    case 1:
     a+=fade(.32,box(0,185,720,541,0,'waves',0))+
      pair(box(0,0,132,726,4,'bark')+box(6,4,118,720,3,'light')+
        rep(4,i=>box(i*33,0,5,720,0,'bark',0))+rep(13,i=>box(0,i*59,130,4,0,'bark',0)))+
      box(0,0,720,47,0,'bark')+box(0,38,720,9,0,'metal');
     break;
    case 2:
     a+=ellipseRoof()+fade(.35,box(0,320,720,400,0,'glass',0))+
      pair(rep(2,i=>box(10+i*157,0,14,720,4,'rod'))+box(13,341,149,365,74,'glass')+
       box(18,604,148,18,5,'panel')+box(19,603,146,5,1,'light',1)+
       rep(11,i=>leaf(i*16,721,.9+rnd()*.85,Math.sin(i)*46,i%2?'leaf':'evergreen')));
     break;
    case 3:
     a=aurora(720)+pair(box(0,0,17,722,0,'ice'));
     break;
    case 4:
     a=drape();
     break;
   }
   return a;
 }
 function ellipseRoof(){
   return fade(.67,rep(6,i=>line('M360 -200Q'+(i*156-20)+' 22 '+i*144+' 696',dark,8))+
     rep(5,i=>line('M0 '+(75+i*142)+'q360 -100 720 0',base,8)))+
     fade(.32,p('M60 0H191L539 706H425Z M315 0H385L722 687V719H670Z',W,0));
 }
 function crown(){
   if(id===1)return pair(at(0,11,bough(),0,.88))+at(356,39,box(-80,-24,160,63,21,'bark')+box(-74,-18,148,51,18,'lacquer')+sakura(0,7,1.05)+pair(line('M14 7H61',gold,3),0));
   if(id===2)return pair(at(0,0,vines(),0,.86)+dropLamp(211,88,.78))+dropLamp(360,97,1.02);
   if(id===3)return rep(13,i=>at(i*59,0,crystal(0,0,.55+rnd()*.6,175+rnd()*10),0,.84))+
    p('M0 56Q67 93 137 41 Q220 76 272 42 Q393 86 447 34 Q567 71 616 34 Q700 72 720 51V-7H0Z','snow')+
    pair(line('M108 64V130',W,2)+flake(108,126,.84))+flake(360,89,1.28);
   return pair(line('M0 3 Q174 192 358 1',gold,5)+rep(7,i=>diamond(78+i*35,93-2.6*(i-3)**2,.4)))+
     pair(at(0,0,curtain(),0,.84,.71))+at(360,94,chandelier(),0,.89);
 }
 function side(which){
   switch(id){
    case 1:return which?at(619,575,teaSet(),0,.91)+at(720,396,bough(),0,-.56,.49):
         at(0,343,bough(),0,.64)+paperLamp(84,529,1.02)+paperLamp(164,455,.58);
    case 2:return which?at(624,573,bottles(),0,.9)+at(720,341,vines(),0,-.47,.54):at(85,565,citrus(),0,.78);
    case 3:return which?at(617,647,crystals(),0,1.03)+flake(660,401,.6):
      at(77,551,pine(),0,1.36)+at(22,645,crystals(),0,.83)+flake(119,407,.56);
    case 4:return which?at(624,533,orrery(),0,.89):at(90,533,orrery(),0,-.89,.89);
   }
 }
 function pane(x,y,w,h,r){
   const mid=x+w/2;
   const frame=(n,c,t=3)=>box(x-n,y-n,w+2*n,h+2*n,r+n,c,t);
   return frame(19,pick('bark','panel','ice','panel'),4)+frame(14,pick('lacquer','glaze','snow','metal'),2)+
    frame(7,'metal',2)+frame(1,'sky',5)+frame(-2,'stars',0)+at(x+w*.32,y+h*.51,dot(0,0,70,'ray')+dot(0,0,40,'pink',2)+ring(0,0,68,12,ivory,5)+p('M-37 -11Q0 -20 37 -11V0Q0 -6 -37 0Z','petal',0),-17,h/180)+
    rep(8,i=>rivet(mid+(i-3.5)*Math.min(52,(w-r*2)/7),y-12,3.5)+rivet(mid+(i-3.5)*Math.min(52,(w-r*2)/7),y+h+12,3.5))+
    pair(line('M'+(x+6)+' '+(y+r)+'q0 -'+r*.75+' '+r*.65+' -'+r*.92,W,4),mid*2)+
    gleam(x+r*.54,y+3,.62);
 }

 function paving(h,w=720){
   let a='';
   if(id===1){
     a=box(0,0,w,h,0,'#753626',0)+rep(Math.ceil(h/61),j=>rep(4,i=>{
       const x=i*269-(j%2?138:16);
       return at(x,61*j,box(0,0,267,59,4,'timber',0)+line('M4 3 H265','#ffe9ac',3)+
        fade(.28,rep(6,k=>line('M'+(12+rnd()*114)+' '+(9+k*8)+'q41 '+(18*rnd()-9)+' 119 1','#944322',1.4)))+
        fade(.54,box(1,1,265,57,4,'#ffe1a4',0)));
     }))+pair(box(10,0,15,h,1,'lacquer',1)+box(16,0,3,h,1,ivory,0),w)+scattering(12,6,w-20,h,Math.round(h*.105));
   }
   if(id===2){
     a=box(0,0,w,h,0,'#31625c',0)+rep(Math.ceil(h/89),j=>rep(9,i=>{
       const u=at(90*i,j*89+1,box(0,0,88,87,7,(i+j)%2?'#9ed8ac':'#daedb7',0)+
        fade(.48,line('M5 81V6H82',W,3))+
        fade(.23,at(44,44,radial(4,()=>p('M0 0Q-17 -19 0 -32 Q17 -19 0 0','#71a468',0)))));
       return u+rivet(i*90,j*89,5);
     }))+pair(box(11,0,13,h,3,'rod',2),w);
   }
   if(id===3){
     a=box(0,0,w,h,0,'ice',0)+rep(Math.ceil(h/103),j=>rep(8,i=>at(103*i,j*103,
       fade(.27,box(0,0,101,101,13,(i+j)%2?'ice':'snow',0))+
       line('M6 85V21 Q6 6 21 6 H88',W,3)+
       fade(.19,p('M8 48L49 8H82L8 78Z M21 94L94 21V32L32 94Z',W,0))+
       ((j+i)%3===0?fade(.15,flake(51,51,.93)):''))))+scattering(6,8,w-10,h,Math.round(h*.12));
   }
   if(id===4){
     a=box(0,0,w,h,0,'cosmos',0)+
      rep(Math.ceil(h/109),j=>rep(7,i=>at(i*110,j*110,
        box(1,1,109,109,2,(i+j)%2?'#241a46':'#31235f',0)+line('M0 0H110V110',bronze,1.6)+
        fade(.38,line('M0 56Q56 51 55 0 Q59 54 110 56 Q54 60 55 110Q51 53 0 56',gold,1.6))+gleam(0,0,.67,ivory))))+
      fade(.56,box(0,0,w,h,0,'stars',0))+at(w/2,0,box(-69,0,138,h,0,'velour')+
       pair(box(-67,0,11,h,0,'rod',1)+line('M-48 0V'+h,gold,2),0)+
       rep(Math.ceil(h/84),j=>at(0,42+j*84,fade(.5,line('M-42 0L0 -42 42 0 0 42Z',ivory,2))+gleam(0,0,1.36,ivory))));
   }
   return a+box(0,0,w,12,0,'metal',2)+fade(.46,box(0,11,w,6,0,ink,0));
 }
 const topMaterial=pick('timber','marble','snow','cosmos');
 function worktop(){
   let a=box(-10,720,740,110,11,topMaterial,3);
   if(id===1)a+=fade(.45,rep(20,i=>line('M'+(-95+rnd()*707)+' '+(723+rnd()*68)+'q65 '+(rnd()*7-3)+' 164 1','#ae4333',1.6)))+
    scattering(8,731,693,60,17);
   if(id===2)a+=fade(.5,rep(5,i=>at(i*181,720,p('M-61 80L0 0H45L-19 80 M9 80L73 0H86L23 80Z',W,0))))+
    pair(at(8,782,leaf(0,0,.87,8)+leaf(0,1,.76,66)+leaf(1,1,.58,41,'lime')));
   if(id===3)a+=fade(.87,rep(6,i=>at(i*124,720,p('M-42 73L23 0H52L-10 73 M0 73L65 0H72L11 73Z','#aff3ff',0))))+scattering(3,731,711,52,19);
   if(id===4)a+=box(0,721,720,78,0,'stars',0)+fade(.36,at(360,753,rep(4,i=>ring(0,0,156+i*34,15+6*i,gold,2))))+pair(star(24,757,.56));
   return a+box(-6,720,732,8,1,'metal',2)+box(-5,790,730,27,6,pick('bark','panel','ice','deep'),2)+
    box(-7,789,734,8,3,'light',1.5)+line('M0 811 H720',gold,3)+rep(13,i=>rivet(12+i*58,804,4))+
    gloss(96,797,.7)+gleam(545,793,.67);
 }
 function trim(){
   const body=box(0,816,720,255,0,'panel',0);
   let a='';
   if(id===1)a=rep(3,i=>at(i*240,0,box(8,822,224,221,16,'lacquer',2)+fade(.32,box(9,822,222,220,14,'waves',0))+
    color(gold,box(16,830,208,201,13,'none',2))))+rep(4,i=>at(i*240,900,box(-15,-81,30,244,3,'bark',2)+sakura(0,100,1)));
   if(id===2)a=rep(3,i=>at(240*i,0,box(13,827,214,218,26,'metal')+box(21,837,198,196,20,'weave')+
    rep(5,j=>leaf(33+j*44,1033,.81,8+27*Math.sin(j*4),'evergreen'))))+rep(4,i=>at(i*240,1000,box(-8,-174,16,229,6,'rod')+emblem(0,6,.92)));
   if(id===3)a=box(0,813,720,254,0,'ice',0)+rep(9,i=>at(i*90,820,p('M-5 0 L32 70 76 0 L91 0 91 220 3 220Z','face',1.5)+
     fade(.5,p('M0 0L91 140L76 220L45 220Z M39 0L90 65L91 80Z',W,0))))+
     rep(4,i=>flake(i*240,983,1.28))+rep(24,i=>at(i*31,817,p('M-16 0 L0 '+(30+35*rnd())+' 15 0Z','snow',1.4)));
   if(id===4)a=box(0,819,720,256,0,'quilt',0)+rep(4,i=>at(i*240,0,box(-16,819,32,248,5,'rod')+jewel(0,989,1.3)))+
    rep(3,i=>at(240*i,844,line('M0 0Q120 107 240 0',gold,6)+line('M0 20Q120 128 240 20',gold,3)));
   return body+a+box(-3,1044,726,29,4,'deep',3)+line('M0 1046H720M0 1066H720',gold,4);
 }
 function stool(){
   // Local origin at the centre of the seat. Keep the floor clear below 1182.
   const shadow=oval(0,252,109,29,'shade',0)+fade(.4,oval(0,253,93,16,ink,0));
   let stem='',pad='';
   if(id===1){
    stem=pair(p('M-58 41L-25 41L-61 247 Q-76 254 -84 245Z','bark',4)+
      p('M-78 218 L-57 220L-61 247Q-76 254 -84 245Z','metal',2)+line('M-53 73L-71 200','#d16945',4),0)+
      box(-79,150,158,19,6,'lacquer',3)+box(-84,147,168,9,4,'light',2)+sakura(0,157,.71);
    pad=box(-82,22,164,38,14,'bark')+box(-86,23,172,19,8,'metal')+
      p('M-95 3 Q-105 -31 -50 -34 Q0 -47 50 -34 Q104 -31 95 3 Q101 34 56 34 Q0 46 -56 34 Q-102 33 -95 3Z','pink',4)+
      line('M-94 5Q0 34 94 5','#ae2457',4)+line('M-94 3 Q0 27 94 3','#ffe0b0',3)+gloss(-47,-22,1.15)+
      pair(tassel(-78,28,.92)+sakura(-76,26,.64,15),0)+sakura(0,21,.79);
   }
   if(id===2){
    stem=oval(0,241,83,18,'panel')+oval(0,236,81,16,'edge')+
      p('M-59 230 Q1 197 -24 63 H24 Q-3 197 59 230 Q0 254 -59 230','rod')+
      pair(leaf(-1,225,1.06,-58)+leaf(0,231,1.19,-28,'evergreen'),0)+leaf(0,229,1,0,'lime')+
      ring(0,153,64,13,ink,14)+ring(0,153,64,13,gold,7)+oval(0,150,21,12,'rod');
    pad=box(-76,8,152,60,26,'weave')+box(-84,41,168,14,7,'metal')+
      rep(7,i=>at(-72+i*24,12,p('M-21 0 Q-32 28 0 36 Q34 27 21 0Z','evergreen',2)))+
      oval(0,0,99,35,'panel',3)+oval(0,-6,98,29,'leaf',3)+
      fade(.5,rep(11,i=>line('M0 -7 L'+round(Math.cos(i*.566)*92)+' '+round(-6+Math.sin(i*.566)*24),W,2)))+
      gloss(-37,-22,.9)+sakura(0,39,.81,0,'light');
   }
   if(id===3){
    stem=oval(0,239,84,21,'ice')+p('M-66 220L-27 169L-47 61H47L27 169L66 220L0 247Z','ice',3)+
     p('M-46 62 L-12 86 L-3 237 L-27 169Z M45 64L14 81 L0 245 L62 219L24 171Z','#727be2',1.8)+
     p('M-12 86L14 81L0 245Z',W,0)+ring(0,155,67,14,ink,14)+ring(0,155,67,14,ivory,8)+diamond(0,154,.89)+gleam(46,217);
    pad=p('M-94 2 L94 2 77 57 0 75 -77 57Z','ice')+rep(5,j=>at(-70+35*j,15,p('M-19 0 L0 40 19 0Z','face',2)))+
     oval(0,-4,97,34,'snow')+rep(7,i=>oval(-80+27*i,7+Math.sin(i*.524)*9,20,17,'snow',2.3))+
     oval(0,-4,90,20,W,0)+gleam(-65,-27,.58)+flake(0,46,.71);
   }
   if(id===4){
    stem=oval(0,242,80,17,'edge')+oval(0,235,73,17,'panel')+
     p('M-67 231L-45 202H45L67 231Q0 249 -67 231Z','metal')+box(-18,41,36,183,8,'rod')+
     pair(p('M-9 211Q-104 127 -18 45H-5Q-65 114 -9 211Z','edge'),0)+
     ring(0,153,74,17,ink,13)+ring(0,153,74,17,gold,8)+jewel(0,144,1)+
     oval(0,207,42,13,'edge')+gleam(-37,213,.83);
    pad=box(-79,12,158,53,22,'metal')+box(-94,-3,188,53,26,'panel')+box(-91,7,182,39,20,'quilt',0)+
     oval(0,-2,94,37,'face',4)+ring(0,-5,88,27,gold,2.5)+gloss(-34,-20,1.3)+
     line('M-86 43Q0 67 86 43',gold,5)+star(0,47,.85)+pair(tassel(-74,41,.77),0);
   }
   return shadow+stem+pad;
 }
 function chairArt(){
   // 180 x 410 slot. Design the visible top 250 first, then the feet.
   let back='';
   if(id===1)back=p('M-54 231L-84 72Q0 -41 84 72L54 231Z','bark',5)+
     p('M0 219L-78 71Q0 -32 78 71Z','petal',3)+rep(9,i=>line('M0 195 L'+(-72+i*18)+' '+(68-40*Math.sin(i*.39)),'#c65962',2))+
     box(-70,116,140,146,40,'pink')+pair(sakura(-55,104,.75,19),0)+sakura(0,56,1.13);
   if(id===2)back=box(-67,91,134,208,49,'weave')+
     pair(leaf(0,231,2.6,-23,'evergreen'),0)+leaf(0,187,2.87,0,'leaf')+
     pair(line('M-5 118L-36 83 M-7 94L-28 67 M-7 144L-42 116','#278547',3),0)+
     pair(leaf(0,215,1.74,-45,'lime'),0)+oval(0,194,61,42,'velour')+sakura(0,156,.69,0,'light');
   if(id===3)back=box(-76,120,152,177,42,'ice')+
     pair(crystal(-40,186,1.12,-11),0)+crystal(0,196,1.44,0)+
     box(-66,110,132,154,33,'face')+flake(0,72,1.1)+pair(gleam(-63,100),0)+
     rep(5,i=>oval(-56+28*i,113,24,16,'snow',2));
   if(id===4)back=p('M-61 250L-85 54Q-47 68 0 10Q47 68 85 54L61 250Z','metal',4)+
     p('M-51 239L-73 69Q-43 75 0 28Q43 75 73 69L51 239Z','panel')+
     box(-59,83,118,155,40,'quilt',2)+pair(oval(-74,58,9,13,'jade'),0)+
     star(0,45,.99)+pair(line('M-64 78Q-43 71 -16 48',gold,4),0);
   return at(540,68,box(-56,178,112,179,31,'panel')+back+
    oval(0,224,79,40,'face')+pair(box(-57,234,19,148,7,'rod'),0));
 }
 function tableArt(){
   // 364 x 248 slot. The number plaquette covers the lower left quadrant.
   let front='',surface='';
   const side=pair(box(-143,40,29,148,10,'panel')+box(-147,158,37,24,7,'metal'),0);
   if(id===1){
    surface='timber';
    front=box(-154,45,308,95,10,'bark')+box(-144,51,288,73,8,'lacquer')+
     box(-140,65,280,57,6,'waves',0)+box(-52,33,104,113,6,'pink')+
     pair(line('M-43 44V141',ivory,3)+tassel(-41,138,.74),0)+sakura(0,90,1.23,-8);
   }
   if(id===2){
    surface='marble';
    front=box(-135,37,270,113,19,'weave')+box(-141,131,282,18,7,'metal')+
     rep(7,i=>at(-137+i*46,40,p('M-30 0Q-36 41 0 68Q36 41 30 0Z','evergreen')+line('M0 4V55','#beea77',3)))+
     oval(0,101,45,41,'edge')+oval(0,101,39,35,'panel')+emblem(0,110,1.08);
   }
   if(id===3){
    surface='snow';
    front=p('M-158 37H158L140 117L73 147H-73L-140 117Z','ice')+
     rep(8,i=>at(-126+i*36,54,p('M-22 0 L0 '+(i%2?56:39)+' 22 0Z','snow',2)))+
     p('M-54 69L0 52L54 69L0 157Z','panel',4)+flake(0,95,1.11)+gleam(107,105,.87);
   }
   if(id===4){
    surface='cosmos';
    front=box(-152,32,304,98,26,'panel')+pair(p('M-170 41Q-135 225 0 97V42Z','velour',3)+
     line('M-165 48Q-127 202 0 87',gold,6)+line('M-163 52Q-117 166 0 79',ivory,2)+
     tassel(-148,108,1.12),0)+oval(0,86,59,55,'metal',3)+oval(0,86,52,48,'cosmos')+
     at(0,86,ring(0,0,59,18,gold,4),-23)+star(0,86,1.24);
   }
   return at(200,225,fade(.39,oval(0,186,172,23,ink,0))+side+front+
    box(-175,4,350,61,26,'metal',4)+box(-177,-11,354,63,25,surface,4)+
    line('M-142 -4 H142',ivory,4)+
    (id===4?box(-170,-7,340,48,19,'stars',0):'')+
    gloss(-125,3,1.44)+gleam(132,51,.83));
 }


 // Keep the aisles legible with a different floor plan per collection.
 function diningFloor(){
   const h=686;
   const border=(x,length,c,w=5)=>box(x,0,w,length,0,c,0);
   const medallion=(y,s)=>at(360,y,dot(0,0,48,'metal',2)+dot(0,0,43,'panel',2)+
     ring(0,0,39,39,ivory,1.5)+emblem(0,0,1.23),0,s);
   let deck=paving(h),edges='';
   if(id===1){
     const silk=box(303,0,114,h,0,'velour',3)+fade(.28,box(306,0,108,h,0,'waves',0))+
       pair(border(307,h,'rod',8)+border(319,h,gold,2))+
       rep(6,i=>at(360,34+i*120,line('M-32 0Q0 -9 0 -54Q0 -9 32 0Q0 9 0 54Q0 9 -32 0Z',gold,2)+
         sakura(0,0,.89,i*29,'petal')));
     deck+=silk+scattering(280,0,160,680,20);
     edges=pair(box(2,-1,27,694,0,'bark')+box(3,-1,6,694,0,'rod',0))+
       pair(at(20,84,box(-23,-91,47,100,5,'bark')+box(-27,-16,56,14,4,'metal')+
          at(7,-7,paperLamp(0,-55,.88),0,.96)))+
       at(-6,528,bough(),-20,.43,.5)+at(726,478,bough(),19,-.32,.4);
   }else if(id===2){
     const lotus=at(360,265,fade(.72,dot(0,0,97,'panel',4)+dot(0,0,92,'metal',1)+dot(0,0,86,'jade',2)+
       radial(12,()=>leaf(0,-13,1.1,0,'lime'))+radial(8,()=>leaf(0,-9,.65,0,'evergreen'))+
       dot(0,0,19,'metal',1)+sakura(0,0,.6,0,'light')));
     deck+=pair(border(299,h,'rod',7)+border(310,h,dark,2))+
       box(313,1,94,h,0,'panel',1)+rep(8,i=>at(360,44+i*88,
        fade(.64,line('M0 -45L44 0 0 45 -44 0Z',ivory,2)+radial(4,()=>leaf(0,-2,.57,0,'lime')))))+lotus;
     const flowers=rep(8,i=>leaf(0,20+i*10,.93+rnd()*.49,62+i*10,i%3?'evergreen':'leaf'))+
        pair(sakura(26,56,.58,9,'light')+sakura(13,90,.4,0,'light'),40);
     edges=pair(box(0,0,22,h,1,'panel')+border(18,h,'rod',8)+
       at(17,58,citrus(),0,.6)+at(1,242,flowers,-12,.75)+at(0,515,flowers,-10,1.13));
   }else if(id===3){
     deck+=fade(.36,box(0,0,720,h,0,'arctic',0))+
       fade(.39,at(360,252,ring(0,0,159,159,W,4)+ring(0,0,147,147,W,2)+
        radial(12,i=>at(0,-140,diamond(0,0,.74)))+flake(0,0,4.2)))+
       pair(at(0,0,p('M0 0H61L9 205L34 298L12 405L43 610L6 686H0Z','ice',1)))+
       scattering(50,20,610,640,61);
     edges=pair(at(10,117,crystals(),0,.68)+at(1,584,crystals(),0,.73))+
       pair(at(0,338,crystals(),0,.38));
   }else{
     deck+=fade(.55,box(0,0,720,h,0,'shade',0))+pair(border(0,h,'panel',27)+border(15,h,'rod',8)+
       rep(7,i=>jewel(18,i*102+46,.69)))+
       seq([75,266,459,643],y=>medallion(y,.94));
     edges=pair(at(15,80,box(-23,-79,46,69,16,'rod')+oval(0,-5,39,11,'metal')+
         star(0,-69,.85)+bead(0,-32,13,'jade')+gleam(10,-39,.63)))+
       pair(at(5,563,orrery(),0,.54));
   }
   return deck+box(0,0,720,11,0,'metal',1)+fade(.17,box(0,11,720,24,0,ink,0))+edges;
 }
 // A small transparent sprite between the medallion and chair, shared by the
 // scene and the desktop preview. All drift goes behind the interactive props.
 function mote(){
   return at(310,96,pick(
      p('M-33 41 Q-58 -37 5 -50L16 -37L38 -43Q46 14 -33 41Z','petal',2)+
        line('M-28 31Q-14 -7 12 -24','#f65883',4),
      dot(0,0,70,'ray')+dot(0,0,34,'ray')+dot(0,0,11,'#fffcaf')+gleam(0,0,1.41),
      flake(0,0,1.69),dot(0,0,66,'ray')+gleam(0,0,2.73,ivory)+gleam(0,0,1.94)));
 }

 const clip=(x,y,w,h,art)=>'<svg x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" overflow="hidden">'+art+'</svg>';
 const left=side(false),right=side(true),roof=crown();
 const wall=upper(false)+roof+left+right+scattering(32,376,656,299,19)+pane(51,149,612,196,98);
 const bar=trim()+worktop();
 await save('Kitchen',1280,wall+at(0,1060,paving(220))+bar+seq([134,360,586],x=>at(x,890,stool())));
 const upperHall=upper(true)+roof+pane(22,178,676,172,61);
 await save('Dining',1080,upperHall+at(0,394,diningFloor()));
 const badge=at(100,96,dot(0,0,64,'metal',4)+dot(0,0,55,'panel',3)+ring(0,0,50,50,ivory,1.8)+
   emblem(0,1,pick(1.97,1.5,1.68,1.52))+gleam(-42,-43,.85)+gleam(43,38,.55));
 await save('Furnishing',540,chairArt()+tableArt()+badge+mote(),1.6);

 // Each deck has its own small composition. Keep the moving aperture registered
 // to ShipFlight and the galley foreground on MiniRoom.Bar, in front of chefs.
 function lift(){
   return at(600,0,box(0,0,120,292,0,'deep')+box(0,0,120,290,0,'stars',0)+
    pair(box(0,0,8,290,0,'rod',2)+box(0,31,13,9,2,'metal',1),120)+
    p('M7 289V142C7 59 113 59 113 142V289Z','metal',4)+
    p('M16 286V148C16 76 104 76 104 148V286Z','panel')+
    p('M23 283V166C23 115 97 115 97 166V283Z','velour')+
    line('M60 125V282',ink,4)+pair(line('M31 267V165Q32 148 45 144',gold,2),120)+
    pair(rivet(49,219,5),120)+emblem(60,107,.75)+box(5,280,110,9,3,'metal')+gleam(99,110,.67));
 }
 const wallMini=at(0,0,upper(false),0,600/720,.26)+
  at(0,0,roof,0,600/720,.43)+at(0,-171,left,0,.73,.52)+at(74,-171,right,0,.73,.52)+
  pane(160,24,277,86,43);
 const kitchenMini=clip(0,0,600,185,wallMini)+at(0,280,paving(80))+
   at(0,-46.4,bar,0,600/720,.32)+seq([123,303,483],x=>at(x,243,stool(),0,.39))+lift();
 const diningMini=clip(0,0,600,246,at(0,0,upper(true)+roof,0,600/720,.54)+
  at(0,-42.1,pane(22,178,676,172,61),0,600/720,126/172))+at(0,245,paving(115))+lift();
 await save('Mini',720,clip(0,0,720,360,kitchenMini)+clip(0,360,720,360,diningMini),2);
}

