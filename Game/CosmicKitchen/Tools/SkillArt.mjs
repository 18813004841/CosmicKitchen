// Original glyphs and impact animation sheets shared by the game and desktop preview.
import {createRequire} from 'node:module';
const sharp=createRequire(import.meta.url)(process.env.SHARP_PATH||'sharp');
const ink='#171536',white='#fffdea';
const rep=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join('');
const group=(content,t,opacity=1)=>'<g transform="'+t+'" opacity="'+opacity+'">'+content+'</g>';
const move=(s,x,y,scale=1,rot=0)=>group(s,'translate('+x+' '+y+') rotate('+rot+') scale('+scale+')');
const path=(d,c,w=3,line=ink)=>'<path d="'+d+'" fill="'+c+'" stroke="'+line+'" stroke-width="'+w+'"/>';
const line=(d,c=white,w=5)=>path(d,'none',w,c);
const dot=(x,y,r,c,w=0)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" stroke="'+ink+'" stroke-width="'+w+'"/>';
const ring=(r,c,w=3,ry=r)=>'<ellipse rx="'+r+'" ry="'+ry+'" fill="none" stroke="'+c+'" stroke-width="'+w+'"/>';
const star=(c)=>path('M0 -32L8 -9L29 0L8 8L0 32L-8 8L-29 0L-8 -9Z',c);
const shield=c=>path('M0 -32L29 -21L25 6Q24 20 0 34Q-24 20 -25 6L-29 -21Z',c)+path('M0 -26L22 -18L18 6Q16 16 0 26Z','#ffffff70',0);
const fire=c=>path('M-24 -10Q-17 -7 -17 0Q-5 -14 -11 -35Q13 -25 14 -4L21 -15C45 45 -43 50 -24 -10Z',c)+path('M-1 -9Q24 21 0 26Q-16 22 -1 -9',white,0);
const gem=c=>path('M0 -34L22 -10L14 17L0 32L-19 12L-22 -10Z',c)+path('M0 -32L-5 -6L-21 -10ZM-5 -6L20 -10L0 29Z','#ffffffb0',0);
const bolt=c=>path('M-2 -32H24L5 -6H22L-16 34L-7 6H-24Z',c);
const boltArrow=c=>path('M-6 25V-7H-17L0 -34L17 -7H6V25L0 33Z',c);
const splash=c=>path('M-30 17Q-12 14 -7 -12L-19 -8Q0 -40 26 -19Q4 -17 15 4Q20 16 31 10Q17 33 -30 17Z',c)+line('M-14 13Q0 9 1 -8',white,4);
const drop=c=>path('M0 -33Q31 3 20 18C9 38 -27 32 -22 5Q-21 -3 0 -33Z',c)+line('M-13 6Q-14 16 -6 19');
const heart=c=>path('M0 29C-60 -13 -18 -42 0 -18C18 -42 60 -13 0 29Z',c)+line('M-21 -9Q-20 -16 -14 -16');
const aim=c=>ring(22,c,6)+rep(4,i=>move(line('M0 -32V-16',white),0,0,1,90*i))+dot(0,0,7,c);
const bowl=c=>path('M-33 -3H33Q28 28 0 27Q-28 28 -33 -3Z',c)+path('M-31 -4Q0 -14 31 -4Q0 5 -31 -4','#ffac32')+rep(3,i=>move(line('M0 -15Q5 -19 0 -25',white,4),14*i-14,0));
const snow=c=>rep(6,i=>move(line('M0 0V-31M-8 -23L0 -16L8 -23',c,4),0,0,1,60*i));
const orbit=c=>move(ring(35,c,5,12),0,0,1,-30)+dot(0,0,16,c,3)+dot(-5,-6,5,white);
const cross=path('M-8 -24H8V-8H24V8H8V24H-8V8H-24V-8H-8Z',white);
const rock=c=>path('M-25 -9L-7 -26L19 -20L30 3L12 26L-16 23L-29 9Z',c)+path('M-23 -8L-7 -23L16 -18L6 -6Z',white,0)+line('M-16 21L-10 8L5 4L10 -5',ink,3);
const bubbles=c=>dot(-9,9,19,c,3)+dot(-15,3,6,white)+dot(14,-15,12,c,3)+dot(20,18,7,white,2);
const curve=c=>path('M-27 11C-30 -28 18 -38 24 -6L34 -9L20 13L0 -3L11 -4Q-2 -24 -27 11Z',c);
const boost=c=>path('M-27 3L0 -23L27 3V22L0 -1L-27 22Z',c);
const nodes=c=>line('M-24 14L0 -21L23 16Z',white)+[[-24,14],[0,-21],[23,16]].map(([x,y])=>dot(x,y,10,c,3)).join('');
const rows=[
 // Portrait order is the row index used by StarView.
 ['Yan','a11745','ff7924',c=>[fire(c),path('M-27 4V-17Q-24 -27 -15 -21Q-8 -31 1 -23Q10 -28 15 -19Q23 -24 26 -14V7L14 28H-13Z',c)+line('M-13 -20V-7M0 -21V-7M14 -17V-7M-25 1H5L-2 12',ink,4),shield(c)+move(fire('#ffe344'),0,0,.68)]],
 ['Bobo','883dba','ff8cdd',c=>[ring(31,c,4)+move(star(white),0,0,.84),ring(31,white)+move(shield(c),0,0,.75),curve(c)+move(curve(white),0,0,1,180)]],
 ['Meteor','824227','ffba54',c=>[path('M-24 -6L28 -30L9 21Z','#ff7024')+move(rock(c),-8,8,.81),rock(c)+move(gem('#ff6333'),0,2,.46),shield(c)+move(star(white),0,0,.68)]],
 ['Lava','a33222','ffb429',c=>[move(fire(c),-8,-10,.68)+path('M-34 3H9L30 -10L34 -3L14 10Q-7 39 -34 3Z',white),path('M-28 27V-10Q0 -46 28 -10V27Z','#673158')+move(fire(c),0,6,.71),rep(5,i=>move(path('M-6 -15L0 -34L6 -15Z',c),0,0,1,i*72))+move(star(white),0,0,.52)]],
 ['Crystal','3343b3','68eaff',c=>[move(gem(c),-18,5,.63,-29)+move(gem(c),18,5,.63,29)+gem(c),shield(c)+move(gem(white),0,0,.66),path('M0 -31L32 23H-32Z',c)+line('M-29 22L0 4L29 22M0 4V-28',ink,3)]],
 ['Core','482897','df75ff',c=>[move(orbit(c),0,0,1,15)+dot(0,0,13,ink),rep(3,i=>move(curve(c),0,0,.9,120*i))+dot(0,0,8,white),shield(c)+move(orbit(ink),0,0,.67)]],
 ['Jinjin','955118','ffdc33',c=>[move(boltArrow(c),-16,4,.78,-24)+move(boltArrow(c),16,4,.78,24)+boltArrow(white),bolt(c),ring(29,white,4)+move(bolt(c),0,0,.85)]],
 ['Orbit','125592','52fac0',c=>[curve(c)+move(boltArrow(white),-3,12,.76,90),aim(c)+move(gem(c),0,0,.39),orbit(c)+move(star(white),17,-19,.47)]],
 ['Aurora','1859b5','6dffff',c=>[move(boltArrow(c),0,0,1,35)+move(star(white),-16,-15,.48),snow(c),shield(c)+move(snow(ink),0,0,.58)]],
 ['Galaxy','562bae','fea0ff',c=>[move(star(c),0,0,1,35)+line('M-24 28L25 -27',white,4),aim(c),nodes(c)]],
 ['Luma','a62754','ff6334',c=>[move(fire(c),0,0,1,44)+dot(-7,8,12,'#fff667'),move(fire(c),0,0,.72)+move(star(white),18,-16,.39),move(fire(c),-15,9,.61,35)+move(fire('#ffda39'),12,-6,.65,35)]],
 ['AuntGu','a74234','ffce55',c=>[bowl(c),heart('#ff5373')+move(cross,0,0,.6),bowl(c)+move(cross,16,-13,.7)]],
 ['Spore','166450','b0fa43',c=>[drop(c),path('M-27 30Q-33 -26 30 -26Q30 25 -27 30Z',c)+line('M-27 30L13 -10M-7 10V-6M-7 10H10',ink,4),bubbles(c)]],
 ['Tide','1637ad','38d8ff',c=>[splash(c),drop(c)+move(splash(white),0,9,.5),shield(c)+move(splash(white),0,0,.73)]],
 ['Void','51158a','c75aff',c=>[rep(4,i=>move(curve(c),0,0,.92,i*90))+move(star(white),0,0,.47),fire(c),nodes(c)+move(fire('#ff7cce'),0,0,.56)]]
];
const stats=[move(boltArrow('#ff8358'),0,0,1,42),shield('#6de3ff'),heart('#ff6086'),bolt('#ffda40')];
const badge=(bg,c,glyph)=>dot(0,0,48,ink)+dot(0,0,44,c)+dot(0,0,40,bg)+path('M-38 -6A39 39 0 0 1 38 -6Q0 -21 -38 -6','#ffffff31',0)+glyph;
const icons=rows.flatMap(([id,b,c,draw])=>draw('#'+c).map(icon=>badge('#'+b,'#'+c,icon))).concat(stats.map(x=>badge('#283661','#fcdb80',x)));
async function bake(name,cols,count,draw){
 const body=rep(count,i=>'<svg x="'+(i%cols*100)+'" y="'+(Math.floor(i/cols)*100)+'" width="100" height="100" viewBox="-50 -50 100 100">'+draw(i)+'</svg>');
 const h=Math.ceil(count/cols);
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+cols*128+'" height="'+h*128+'" viewBox="0 0 '+cols*100+' '+h*100+'" stroke-linejoin="round" stroke-linecap="round">'+body+'</svg>';
 await sharp(Buffer.from(svg)).png().toFile('Assets/Art/Resources/Stars/'+name+'.png');
}
await bake('SkillIcons',8,64,i=>icons[i]||'');

// First cell is a traveling wisp. Remaining cells animate the hit and dissipation.
function impact(i){
 if(i>=120)return [
   move(boltArrow('#ffce26'),0,0,1.4,205),move(gem('#74faff'),0,0,1.28,19),
   move(fire('#ff5920'),0,0,1.25,144),move(drop('#b1ff42'),0,0,1.25),
   move(curve('#66ffd6'),0,0,1.25),move(splash('#52dfff'),0,0,1.2),
   move(rock('#ff995f'),0,0,1.23),move(star(white),0,0,1.35)
 ][i-120];
 const [id,b,h]=rows[Math.floor(i/8)],c='#'+h;
 const n=i%8;
 if(!n)return dot(0,0,46,c+'33')+dot(0,0,33,c+'88')+dot(0,0,23,c)+dot(0,0,13,white);
 const t=(n-1)/6,r=9+Math.sqrt(t)*35;
 // A fast outer shock front separates from the slower elemental core.
 const burst=rep(18,k=>{
   const angle=k*20+t*12, reach=23+Math.sqrt(t)*24-k%3*4;
   const shard=path('M0 0L-2 12L0 25L2 12Z',c,0)+path('M0 3L-1 11L0 20L1 11Z',white,0);
   return move(move(shard,0,-reach,(1-.86*t)*(k%2?.72:1.16)),0,0,1,angle);
 });
 let shape='';
 switch(id){
 case 'Yan':shape=rep(3,k=>move(fire(k===1?'#ff6b13':'#ff3826'),(k-1)*22,9-t*20,k===1?1.18:.72,(k-1)*18));break;
 case 'Bobo':shape=ring(r,c,5)+ring(r*.8,white)+move(star(c),0,0,1-t*.7,t*60)+move(bubbles(c),23,-21,.55);break;
 case 'Meteor':shape=ring(r,'#ffcd63',4,r*.32)+move(rock(c),0,-24+Math.min(1,t*3)*30,1-t*.55,t*60)+rep(6,k=>move(move(rock(c),0,-r,.21),0,0,1,k*60));break;
 case 'Lava':shape=move(splash(c),0,0,1.33,t*62-40)+rep(5,k=>move(move(drop('#ff6d22'),0,-r,.25),0,0,1,k*72));break;
 case 'Crystal':shape=rep(6,k=>move(move(gem(c),0,-r*.75,.55),0,0,1,k*60+30*t))+move(star(white),0,0,.66);break;
 case 'Core':shape=rep(3,k=>move(ring(46-t*22,k===0?white:c,4,15),0,0,1,k*60+t*100))+dot(0,0,26-17*t,ink)+ring(26-17*t,white);break;
 case 'Jinjin':shape=rep(3,k=>move(boltArrow(k===1?white:c),17*(k-1),-18+t*42+(k===1?5:-6),1,205));break;
 case 'Orbit':shape=rep(2,k=>move(curve(c),0,0,1.33,180*k+t*230))+move(star(white),0,0,.7);break;
 case 'Aurora':shape=move(snow(white),0,0,1.4,t*44)+move(gem(c),0,0,.77);break;
 case 'Galaxy':shape=move(star(c),0,0,1.5,35+t*45)+move(star(white),0,0,1.1,-t*40);break;
 case 'Luma':shape=rep(7,k=>move(move(dot(0,0,14,'#ff5420')+dot(0,0,10,'#ffbf20'),0,-r*.74),0,0,1,k*52))+move(fire('#fff764'),0,0,1-t*.55);break;
 case 'AuntGu':shape=move(bowl(c),0,12,1.15)+move(bubbles('#ff9f43'),0,-9-20*t,.84);break;
 case 'Spore':shape=rep(7,k=>move(move(dot(0,0,13,c+'bb')+dot(-3,-5,4,white),0,-r*.8),0,0,1,k*52))+move(drop(c),0,-9*t,.83);break;
 case 'Tide':shape=move(splash(c),-9+17*t,-7,1.38)+move(splash(white),-16+24*t,15,1);break;
 case 'Void':shape=rep(4,k=>move(curve(c),0,0,1.34,k*90-t*160))+move(fire('#ff65d2'),0,0,.72);break;
 }
 const flash=n<=2?move(star(white),0,0,n===1?1.42:.47,15):'';
 const glow=rep(10,k=>dot(0,0,46-k*4,c+'22'));
 const art=move(shape,0,0,.68-.41*t*t).replaceAll('stroke-width="3"','stroke-width="1.4"');
 const wave=ring(r,c,3.4-2*t)+ring(r-1,white,1.25-t)+ring(r*.8,c+'99',1);
 return group(glow+wave+burst+art+flash,'scale(1)',Math.min(1,(1.07-t)*2.8));
}
await bake('SkillHits',8,128,impact);
