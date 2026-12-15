const sharp=require('sharp');
const {step,torso,defs,axis,ellipse,paint,path,ink,g,sc,tr,rot,pair}=require('../../../../LumaWalk/v4/rig.cjs');
const {sin,cos,PI,atan2,hypot,min,max,sqrt}=Math,rad=PI/180;
const dark='#1b1220', edge='#151021';
const shapes={
 Yan:{folder:'Chef_Yan',skin:'#edb8f9',shade:'#b978cb',ar:6,lr:6.6,shoulder:[23,261],arm:53,hip:[26,353],lane:33,
  side:[85,480,356,695,.51,.50,410,240,273],w:22,ankle:16,
  front:'M75 50H421V249L277 252L279 280L282 290L328 349L350 408L295 409Q283 409 275 403Q254 423 233 403Q224 410 212 409L170 402L160 387L198 325L229 295L231 253L75 243Z',
  back:'M88 44H427V245L277 253L282 289L309 332L325 358L332 373L344 403L296 408Q284 408 275 401Q254 421 232 402Q222 409 211 408L167 400L181 379L186 351L231 296L232 251L88 249Z'},
 Jinjin:{folder:'Chef_Jinjin',skin:'#34d6e8',shade:'#1388b9',ar:5.8,lr:6,shoulder:[37,284],arm:47,hip:[17,333],lane:28,
  side:[652,414,831,653,.458,.492,369,232,283],w:23,ankle:18,
  front:'M134 40H398V276L305 285L276 303L300 359L280 365Q269 371 253 371L249 359L246 371Q230 371 218 365L205 362L222 303L195 283L134 264Z',
  back:'M129 46H400V268L308 282L281 300L300 350L289 355Q275 363 257 362L255 355L253 362Q236 362 222 355L206 350L224 299L200 282L129 277Z'},
 Bobo:{folder:'Waiter_Yan',skin:'#e0ee48',shade:'#95c827',ar:6.6,lr:7.2,shoulder:[44,281],arm:47,hip:[30,357],lane:39,
  side:[1128,421,1332,682,.55,.526,420,229,284],w:28,ankle:29,
  front:'M126 30H390V267L293 268L304 312L339 382L330 411L302 404L298 401L290 422L271 400L253 426L235 401L222 423L205 403L189 411L166 395L175 345L201 305L204 265L126 260Z',
  back:'M122 36H402V260L300 262L312 318L344 377L320 402L304 398L292 416L271 396L254 417L240 398L223 418L206 400L187 406L173 382L181 341L190 325L211 285L210 258L122 250Z'},
 AuntGu:{folder:'Waiter_Bobo',skin:'#497aef',shade:'#3250bd',ar:12.5,lr:13,shoulder:[47,253],arm:51,hip:[31,328],lane:42,
  side:[1625,463,1822,681,.49,.444,367,232,267],w:31,ankle:33,
  front:'M143 40H394V222L285 229L282 249L292 267L284 291L303 311L313 342L285 346L277 380L223 380L215 347L189 342L213 312L220 300L210 277L222 235L143 224Z',
  back:'M138 49H374V231L288 243L296 286L311 345L272 352L198 347L215 282L224 260L225 237L138 232Z'}
};
const circle=(x,y,r,c,s='none',w=1)=>ellipse(x,y,r,r,c,s,w);
const outlined=(d,c,w=2)=>path(d,c,edge,w);
const svg=body=>Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="512" height="512" stroke-linejoin="round" stroke-linecap="round"><defs>'+defs+'</defs>'+body+'</svg>');
const farLayer=s=>'<g filter="url(#away)">'+s+'</g>';
function image(data,w,h){
 return '<image width="'+w+'" height="'+h+'" xlink:href="data:image/png;base64,'+data.toString('base64')+'"/>';
}
async function prepare(id){
 const p=shapes[id];p.id=id;
 for(const [dir,name] of [['front','South'],['back','North']]){
   const tex=await sharp('../../Assets/Art/Resources/Restaurant/Staff/'+p.folder+'/'+name+'.png').composite([{input:svg(paint(p[dir],'white')),blend:'dest-in'}]).png().toBuffer();
   p[dir+'Art']=image(tex,512,512);
 }
 const [left,width,cx,cy,sx,sy,base]=p.side;
 const tex=await sharp('Profile.png').extract({left,top:0,width,height:724}).png().toBuffer();
 p.sideArt=g(tr(256,base)+sc(sx,sy)+tr(left-cx,-cy),image(tex,width,724));
 // Measure the actual sole at each pitch, including the contour. Rounded sandals,
 // roots and square boots have different contact points when rolling off the toe.
 p.contact=await Promise.all(Array.from({length:24},async(_,i)=>{
   const {angle,reach}=step(i/24);
   const shoeArt=g(tr(sideX(p,reach,angle*rad),256)+rot(angle),shoe(p,true,false,angle));
   const alpha=await sharp(svg(shoeArt),{density:144}).resize(512).extractChannel('alpha').raw().toBuffer();
   let j=alpha.length-1;
   while(j>=0&&alpha[j]<66)j--;
   if(j<0)throw Error('Missing sole for '+id);
   return (j>>9)-256;
 }));
 return p;
}
// Straight-ahead toes and a separate rear heel. The free sole appears only during pitch.
function shoe(p,side,back,angle){
 const w=p.w,foot=side?1:back?.83:.93,skin=p.skin;
 const depth=side?0:max(0,sin(angle*rad)*(back?18:-17));
 const width=w-3;
 const tread=depth<.2||p.id==='Bobo'?'':g(sc(width/18,1),
   outlined('M-18 -7 Q0 -13 18 -7 Q18 '+depth+' 0 '+depth+' Q-18 '+depth+' -18 -7Z',p.id==='AuntGu'?'#352e3a':'#734328',1.6)+
   [-2,-1,0,1,2].map(j=>ink('M'+j*5+' -5 v'+(depth*(.72-j*j*.05)+3),dark,1.1)).join(''));
 let shoe='';
 if(p.id==='Yan'){
   const top=side?'M-15 -22 L0 -22 L9 -14 Q20 -14 22 -7 C22 0 -18 -2 -21 -6Z':'M-7 -23 L7 -23 L14 -6 H-14Z';
   shoe=outlined(top,skin)+outlined(side?'M-20 -18 Q-9 -7 10 -14 Q26 -14 22 -4 Q20 0 14 0 H-18 Q-26 -3 -20 -18Z':
     back?'M-18 -18 Q0 -12 18 -18 Q23 -5 17 -1 Q0 1 -17 -1 Q-23 -5 -18 -18Z':'M-21 -6 C-19 -21 19 -21 21 -6 Q21 0 16 0 H-16 Q-21 0 -21 -6Z','#6b392a')+
     ink(side?'M-16 -26 L3 -14 M-2 -26 L-17 -14':'M-9 -26 L12 -14 M9 -26 L-12 -14','#52281c',2.5)+
     ink('M-19 -4 Q0 -1 19 -4','#33191c',1.4)+ellipse(side?11:0,-10,3.1,1.8,'#ffd9c0');
   const x=side?-10:back?0:10;
   if(!back)shoe+=g(tr(x,-24),outlined('M0 0 Q-13 -12 -10 -4 Q-9 0 0 0 Q9 -11 9 -5 Q10 0 0 0Z','#995332',1.4)+circle(0,0,2.5,'#ac6c39',dark));
 }else if(p.id==='Jinjin'){
   shoe=outlined('M-23 -10 Q-20 -19 1 -19 Q24 -18 23 -9 L22 -3 Q0 3 -22 -3Z','#ff8317')+
     ink('M-21 -6 Q0 0 22 -6','#ffcc36',1.8);
   if(back){
     shoe+=outlined('M-17 -10 Q-13 -24 0 -23 Q15 -23 17 -10Z','#ff8a11')+
       outlined('M-7 -25 L-7 -20 Q-17 -8 0 -8 Q17 -8 7 -20 V-25',skin);
   }else{
     shoe+=outlined(side?'M-16 -22 Q-23 -9 -12 -9 L15 -9 Q15 -17 0 -19 L-2 -23':'M-7 -22 Q-19 -16 -17 -10 L16 -10 Q17 -16 7 -23',skin);
     for(let j=0;j<3;j++)shoe+=ellipse((side?-2:-12)+j*10,-12,6.1,5.8,skin,edge,1.7);
     shoe+=ink(side?'M-14 -9 Q-3 -25 4 -14 L4 -9':'M-17 -14 Q-8 -23 0 -12 Q7 -22 17 -14','#462319',5.3)+
       ink(side?'M-14 -9 Q-3 -25 4 -14 L4 -9':'M-17 -14 Q-8 -23 0 -12 Q7 -22 17 -14','#ff8b21',3.3);
   }
 }else if(p.id==='Bobo'){
   shoe=outlined(side?'M-17 -34 L-4 -34 C-7 -12 23 -23 29 -3 Q17 -9 8 -8 Q20 -7 17 0 Q5 -6 -4 -5 Q-21 -2 -28 -3 Q-13 -12 -17 -34Z':
    back?'M-9 -34 H9 Q8 -21 18 -18 Q27 -15 30 -9 Q24 -11 15 -10 Q18 0 0 0 Q-18 0 -15 -10 Q-24 -11 -30 -9 Q-27 -15 -18 -18 Q-8 -21 -9 -34Z':
    'M-9 -34 H9 C8 -14 28 -23 31 -6 Q21 -12 11 -9 Q19 -7 15 0 Q9 -3 0 -7 Q-9 -3 -15 0 Q-19 -7 -11 -9 Q-21 -12 -31 -6 C-28 -23 -8 -14 -9 -34Z','#b56b2c')+
    g(tr(side?-10:0,-23),ink('M-4 -6 Q-5 7 -11 9 M2 -4 Q1 6 6 12 M-1 9 L-4 14','#743914',1.5));
   if(back)shoe+=ink('M-13 -8 Q-10 -2 0 -2 Q10 -2 13 -8','#81401d',2.3);
 }else{
   shoe=outlined('M-31 -10 L-26 -27 Q-23 -34 0 -34 Q24 -34 27 -26 L31 -10 Q9 -6 -31 -10Z','#524955')+
     outlined('M-31 -12 Q0 -9 31 -12 L31 -4 Q27 0 22 0 H-25 Q-31 -1 -31 -4Z','#352e3a')+
     ink('M-28 -6 Q0 -4 28 -6','#5ee5ff',2.5);
   if(back)shoe+=outlined('M-20 -31 H20 L18 -14 H-18Z','#382f3d',1.6)+ink('M-9 -24 H9','#98a1aa',2.7);
   else shoe+=g(tr(side?8:0,0),outlined('M-19 -17 Q-16 -30 0 -29 Q18 -29 20 -17Z','#a39ca6',1.6)+ink('M-11 -25 L3 -26','#d7dde9',1.8));
   for(const j of [-1,1])shoe+=circle(j*23,-20,2,'#c7c0c5',dark);
 }
 return g(tr(0,p.id==='Bobo'?0:-depth)+sc(foot,1),tread+shoe);
}
// Continuous curved bones with dark outer contours and uninterrupted fills.
function tube(d,w,c){return ink(d,edge,w+3.7)+ink(d,c,w)}
function sideX(p,reach,a){return 262+reach+Math.sign(a)*(p.w-3)*(1-cos(a))}
function leg(p,time,d,side,back,x,y,pose=step(time)){
 const {reach,angle,lift}=pose;
 const depth=(back?-1:1)*reach/51, scale=side?1:1+.047*depth;
 const a=side?angle*rad:0,s=sin(a),c=cos(a);
 const x0=side?sideX(p,reach,a):254+d*p.lane;
 const y0=side?482-lift-p.contact[Math.round(time*24)%24]:468+14*depth-lift*.91;
 const ax=x0+(side?-9*c+p.ankle*s:0),ay=y0-(side?p.ankle*c+9*s:p.ankle*scale);
 const hx=side?x: x+d*p.hip[0],hy=y+p.hip[1];
 const dx=ax-hx,dy=ay-hy,D=hypot(dx,dy);
 const length=(482-p.hip[1]-p.ankle+10)/2;
 const compression=length*length-D*D/4;
 const bend=side?min(36,sqrt((compression+hypot(compression,135))*.5))*.73:0;
 const kx=hx+dx*.5+bend*dy/D,ky=hy+dy*.5-bend*dx/D;
 const route='M'+pair(hx,hy)+' L'+pair(.25*hx+.75*kx,.25*hy+.75*ky)+
   ' Q'+pair(kx,ky)+' '+pair(.75*kx+.25*ax,.75*ky+.25*ay)+' L'+pair(ax,ay);
 let body=tube(route,p.lr*2,p.skin);
 if(p.id==='AuntGu'){
   const endY=ay-6;
   const pants='M'+pair(hx,hy)+' Q'+pair(1.64*kx-.32*(hx+ax),ky)+' '+pair(ax,endY-13);
   body=tube(pants,side?55:53,'#ffb51b')+g(tr(ax,endY),outlined('M-21 -11 Q0 -6 21 -11 L18 4 H-18Z','#f8a61a')+ink('M-11 -8 L-10 3 M10 -8 L9 3','#97531b',1.25));
   const detail=(d===-1&&!back)||(d===1&&back);
   body+=g(tr(hx*.38+kx*.46+ax*.16,ky-4)+rot(side?(hx-ax)*.33:0),detail?
     outlined('M-18 -14 L9 -10 L6 14 L-21 10Z','#b9abb1',1.5)+ink('M-15 -16 L-16 -11 M-10 10 L-10 15 M8 0 L11 1','#402a2c',1.4):
     outlined('M-2 0 L20 -3 L19 18 H-3Z','#ec9216',1.7)+outlined('M2 -2 L4 -14 L1 -20 L6 -26 L6 -19 L11 -18 L14 -24 L16 -15 L11 -11 L8 -2Z','#ada3ab',1.5));
   body+=g(tr(kx,ky),ink('M-16 18 l6 3 M10 24 l5 -4','#ba6b11',1.4));
 }else if(p.id==='Jinjin'){
   for(const sign of [-1,1])body+=circle(kx+sign*2,ky-4,1.2,'#1186a5');
 }
 return body+g(tr(x0,y0)+rot(a/rad)+sc(scale),shoe(p,side,back,angle));
}
function arm(p,d,a,side,back){
 const sign=back?-1:1;
 const drive=d*sign*cos(a+.05),swing=d*sign*cos(a-.16),near=sign*swing;
 const [sx,sy]=side?p.side.slice(-2):[254+d*p.shoulder[0],p.shoulder[1]];
 const armLen=p.arm, forward=max(0,swing),r=p.ar;
 let ex,ey,wx,wy,tail;
 if(side){
   const upper=(11-34*d*cos(a+.08))*rad, lower=(-17-31*d*cos(a-.17))*rad;
   ex=armLen*sin(upper);ey=armLen*cos(upper);
   wx=ex+armLen*.86*sin(lower);wy=ey+armLen*.86*cos(lower);
   tail=-lower*.68+.12;
 }else{
   const flare=p.id==='Yan'?23:p.id==='AuntGu'?25:19;
   // On the far swing the wrist follows the outside of the skirt or apron.
   const clearance=p.id==='Yan'?9:p.id==='Bobo'?12:p.id==='AuntGu'?0:-9;
   ex=flare-3*drive+min(0,near)**2*4;ey=armLen-10*drive*drive;
   wx=flare+11-(back?13:25)*max(0,near)**2+clearance*min(0,near)**2;
   wy=armLen*1.83-22*forward*forward-12*min(0,swing)**2;
   tail=.74*atan2(ex-wx,wy-ey)+(7+4*d*sign*sin(a-.18))*rad;
 }
 const b=atan2(-ex,ey),c=atan2(ex-wx,wy-ey);
 const U=axis(0,0,b),E=axis(ex,ey,(b+c)/2),H=axis(wx,wy,tail);
 const R=p.id==='AuntGu'?r*1.28:r;
 const hs=(p.id==='AuntGu'?1.28:1)*(1+.055*near);
 const h=(u,v)=>H.p(u*hs,v*hs),wr=.84*r;
 // The wrist, fingers and forearm share a single outline in the local hand axis.
 const fingers=back?
   ['C',h(12,1),h(13,8),h(11,14),'Q',h(10,23),h(4,22),
    'Q',h(0,26),h(-4,21),'Q',h(-9,23),h(-9,12),'Q',h(-12,13),h(-12,9)]:
   ['C',h(12,1),h(14,8),h(10,16),'Q',h(9,23),h(4,22),
    'Q',h(0,27),h(-4,22),'Q',h(-10,23),h(-9,11),'Q',h(-13,14),h(-14,10)];
 const contour=['M',U.p(0,-R),'C',U.p(R,-R),U.p(R+1,6),U.p(R,14),
 'C',U.p(R-1,23),E.p(r,-9),E.p(r,0),'C',E.p(r,9),H.p(wr,-10),H.p(wr,-4),
 ...fingers,'Q',h(back?-13:-16,4),H.p(-wr,-4),
 'C',H.p(-wr,-10),E.p(-r,9),E.p(-r,0),'C',E.p(-r,-9),U.p(-R,18),U.p(-R,10),
 'Q',U.p(-R,-R),U.p(0,-R),'Z'].join(' ');
 let art=outlined(contour,p.skin,1.95)+g(E.tr,ink('M'+(-r+1)+' -2 q2 3 4 2',p.shade,1.4));
 if(p.id==='AuntGu'){
   art+=g(tr(ex,ey)+rot(c/rad),outlined('M-6 19 L1 6 L7 9 L0 24Z','#80d8ff',1.25)+paint('M0 9 L5 10 L0 20Z','#d5f9fe'));
   if(!side&&((d===1&&!back)||(d===-1&&back))){
     art+=g(rot(b/rad),outlined('M-18 8 H18 V27 H-18Z','#ada8bb')+outlined('M-22 14 Q-24 -21 -1 -22 Q24 -23 25 15 L11 20 Q-5 10 -22 14Z','#b5aab0')+ink('M-16 -2 Q-9 -20 6 -16','#f6ede3',3)+circle(7,4,4,'#d7caca',dark)+ink('M5 6 l4 -4','#51434b',1.4));
   }else art+=g(rot(b/rad),ellipse(8,0,3,5,'#264ba8')+circle(9,9,2,'#244ba5')+circle(2,-6,2.2,'#22499c'));
 }
 const creases=back?
    ink('M-9 12 L-8 7 M-4 21 L-4 16 M4 22 L4 15',edge,1.45)+ink('M-4 6 l2 -1 M2 5 l2 1',p.shade,1.25):
    ink('M-9 11 L-7 6 M-4 22 L-4 15 M4 22 L4 16',edge,1.45);
 art+=g(H.tr+sc(hs),creases);
 const T=tr(sx+(side&&d===1?27:0),sy+(side?1:1.4)*drive)+sc(side?-1:d,1);
 return {svg:g(T,art),near};
}
function render(p,view,t){
 const side=view==='Right',back=view==='Back',sense=back?-1:1;
 const {a,y,sway,roll}=torso(t);
 const x=side?254:254-sense*sway*.81;
 const lean=side?1.8+1.15*sin(2*a-.38):-sense*roll;
 const T=tr(x,300+y)+rot(lean)+tr(-254,-300);
 let under='',over='',feet='';
 for(const d of [1,-1]){
   const l=leg(p,t+(d===sense?.5:0),d,side,back,x,y);
   feet+=side&&d===1?farLayer(l):l;
   const armLayer=arm(p,d,a,side,back);
   if(side){
     if(d===1)under+=farLayer(armLayer.svg);else if(p.id==='Jinjin')over+='<clipPath id="sleeve"><rect x="0" y="283" width="512" height="180"/></clipPath><g clip-path="url(#sleeve)">'+armLayer.svg+'</g>';else over+=armLayer.svg;
   }else{
     under+=armLayer.svg;
     if(armLayer.near>0)over+='<clipPath id="cross"><rect x="0" y="'+(p.shoulder[1]+39)+'" width="512" height="200"/></clipPath><g clip-path="url(#cross)">'+armLayer.svg+'</g>';
   }
 }
 if(!side&&p.id==='AuntGu')under=outlined('M215 261 Q203 221 238 241 H277 Q313 219 300 263 L286 266 H223Z',p.skin)+under;
 const art=side?p.sideArt:back?p.backArt:p.frontArt;
 return sharp(svg(feet+g(T,under+art+over)),{density:144}).resize(512);
}
module.exports={prepare,render,shapes,leg,arm,svg,farLayer,outlined,image};
