// Luma walk. One stride starts at right heel contact in all three views.
const sharp=require('sharp');
const {sin,cos,atan2,PI,sqrt,hypot,max,min}=Math, rad=PI/180, tau=2*PI;
const fmt=x=>+x.toFixed(3);
const pair=(x,y)=>fmt(x)+' '+fmt(y);
const g=(tr,s)=>'<g transform="'+tr+'">'+s+'</g>';
const tr=(x,y)=>'translate('+pair(x,y)+') ';
const rot=a=>'rotate('+fmt(a)+') ';
const sc=(x,y=x)=>'scale('+pair(x,y)+') ';
const line='#200f13', skin='#ff652b';
function path(d,fill,stroke=line,w=2.4){
  return '<path d="'+d+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="'+w+'"/>';
}
const ink=(d,c=line,w=2)=>path(d,'none',c,w);
const paint=(d,c)=>path(d,c,'none');
const ellipse=(x,y,a,b,c,s='none',w=1)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+a+'" ry="'+b+'" fill="'+c+'" stroke="'+s+'" stroke-width="'+w+'"/>';
function gradient(id,a,b,axis='x'){
  return '<linearGradient id="'+id+'" x2="'+(axis==='x'?1:0)+'" y2="'+(axis==='y'?1:0)+'"><stop stop-color="'+a+'"/><stop offset="1" stop-color="'+b+'"/></linearGradient>';
}
const defs=gradient('hide','#924a2f','#56291e','y')+gradient('cork','#f6aa5c','#cd7038','y')+
  gradient('skin','#ff712f','#fc5626')+gradient('apron','#483837','#584645')+
  gradient('rivet','#fff4d8','#736871','y')+
  '<filter id="away" color-interpolation-filters="sRGB"><feColorMatrix values=".79 0 0 0 0 0 .67 0 0 0 0 0 .74 0 0 0 0 0 1 0"/></filter>';
const url=id=>'url(#'+id+')';
const art={};
async function load(root='../Source'){
  // Keep the strap edges over the shoulders. No arm or leg ink is in the torso.
  const outlines={
    South:'M106 50 H410 V246 H319 Q306 255 303 281 Q314 303 319 322 L326 325 L335 355 L348 416 Q259 435 145 417 L155 375 L170 340 L176 326 L185 323 Q194 294 203 281 Q196 249 187 247 L106 247Z',
    North:'M110 45 H400 V254 H315 Q307 268 305 286 L318 323 L326 325 L337 370 L350 416 Q256 434 162 416 L180 349 L186 325 L193 323 L206 286 Q202 262 196 255 L110 255Z'
  };
  for(const id of ['South','North','Right']){
    const source=sharp(root+'/'+id+'.png');
    let x=0,y=0,w=512,h=512;
    if(id==='Right'){
      x=140;y=0;w=570;h=1240;
      source.extract({left:x,top:y,width:w,height:h});
    }else{
      const mask=Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512">'+paint(outlines[id],'white')+'</svg>');
      source.composite([{input:mask,blend:'dest-in'}]);
    }
    const data=await source.png().toBuffer();
    art[id]='<image x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" xlink:href="data:image/png;base64,'+data.toString('base64')+'"/>';
  }
  // Side atlas includes a baked-in shoulder. Continue the existing apron underneath it.
  art.Right+=path('M278 846 Q246 780 275 695 Q312 614 368 666 Q413 695 429 745 Q406 857 334 875 Q300 881 278 846Z',url('apron'),'#1c0d0b',8)+
    paint('M275 821 Q284 759 341 722 L406 747 Q367 749 320 804 Z','#36292a')+
    '<g stroke-dasharray="11 13">'+ink('M286 839 Q294 728 393 707','#d19952',4)+'</g>';
}

// Monotone cubic keys in 24ths of one cycle, derivatives in units per tick.
function curve(t,keys){
  let i=1;
  while(i<keys.length-1&&t>keys[i][0])i++;
  const [x,y,d=0]=keys[i-1], [X,Y,D=0]=keys[i], span=X-x,u=(t-x)/span;
  return y+(Y-y)*u*u*(3-2*u)+span*u*(1-u)*(d*(1-u)-D*u);
}
function step(t){
  const p=24*(t%1);
  // Uniform ground speed from heel contact to toe-off. Ease through the
  // two reversals during swing without moving the planted foot sideways.
  const reach=p<=14?51-8.5*p:curve(p,[[14,-68,-8.5],[15,-72],[18,-12,29],[21,54,10],[22.2,60],[24,51,-8.5]]);
  const angle=curve(p,[[0,-10,3],[2,0],[9,0],[12,11,7],[14,28,6],[15.4,33],[18,16,-10],[21,-9,-4],[22.5,-13],[24,-10,3]]);
  const lift=curve(p,[[0,0],[14,0],[16,10,7],[18.6,23],[21,14,-6],[24,0]]);
  return {reach,angle,lift,p};
}
function torso(t){
  const a=t*tau;
  // Load the planted leg, then rise as the free foot passes it.
  const y=curve(24*(t%.5),[[0,-3,2.3],[2.4,1],[6,-4,-2.1],[9.5,-9],[12,-3,2.3]]);
  return {a,y,sway:7.3*sin(a+.05),roll:1.6*sin(a-.32)};
}

// Sandals are rigid. Pitch exposes the outsole from the toe or heel end;
// there is no vertical stretch on the foot during the passing pose.
function stud(x,y){
  return ellipse(x,y,4.1,4.1,url('rivet'),line,1.6)+ellipse(x-1.1,y-1,1.3,1.2,'#fff9e4');
}
function cork(width,depth){
  const w=width;
  let s='';
  if(depth>0.1){
    s+=path('M-'+w+' -7 Q0 -15 '+w+' -7 Q'+w+' '+depth+' 2 '+depth+' Q-'+w+' '+depth+' -'+w+' -7Z','#7f3f25',line,2.1);
    for(let j=-2;j<=2;j++)s+=ink('M'+j*9+' -4 l-1 '+(depth*.68+2),'#4d271d',1.8);
  }
  s+=path('M-'+w+' -21 Q-4 -15 '+w+' -21 L'+w+' -6 Q'+w+' 0 '+(w-6)+' 0 L-1 0 Q-4 0 -4 -3 Q-4 -6 -7 -6 H-14 Q-17 -6 -17 -3 Q-17 0 -20 0 H-'+(w-6)+' Q-'+w+' 0 -'+w+' -6Z',url('cork'));
  s+=ink('M-'+(w-2)+' -17 Q0 -12 '+(w-2)+' -17','#ffd489',1.6);
  // Fixed pores stay in shoe space through the entire rotation.
  for(let j=0;j<24;j++){
    const x=(j%12+.51+.27*sin(j*17.8))*(2*w-5)/12-w+2.5,y=(j<12?-11.6:-6.8)+1.7*cos(j*12.1);
    if(y>-9&&x>-20&&x<0)continue;
    s+=ellipse(x,y,.65+j%3*.27,1+j%2*.3,'#ad5b2c');
  }
  return s;
}
function sideSandal(kx,ky){
  const w=39;

  const top=path('M-'+w+' -21 C-'+w+' -34 '+w+' -34 '+w+' -21 Q'+w+' -13 0 -14 Q-'+w+' -14 -'+w+' -21Z','#f6aa5b',line,2.2);
  const strap='M-20 -18 C-16 -40 0 -48 19 -39 Q6 -40 1 -19 Q0 -14 -5 -14 L-15 -14 Q-20 -14 -20 -18Z';
  const band=path(strap,url('hide'),line,2.1)+
    ink('M-16 -24 Q-10 -39 5 -40','#b76d47',1.6)+stud(-11,-21);
  // Trace the calf, ankle, heel and toes as one outline in sole coordinates.
  const ax=-11,ay=-35;
  const b=atan2(kx-ax,ay-ky);
  const knee=axis(kx,ky,b),ankle=axis(ax,ay,b);
  const K=knee.p,A=ankle.p;
  const heel='C-33 -22 -33 -30 -26 -35';
  const toe='C16 -41 '+(w-6)+' -38 '+(w-5)+' -24 Q'+(w-9)+' -17 2 -18 Q-23 -17 -30 -22Z';
  const shape=['M','-30 -22',heel,
    'Q',A(-14,-3),A(-14,-9),
    'C',A(-14,-18),K(-17,17),K(-17,0),
    'Q',K(0,-13),K(17,0),
    'C',K(17,17),A(14,-18),A(14,-10),
    'Q',A(14,-5),'8 -40',toe].join(' ');
  const calf=path(shape,skin);
  const inner=paint('M'+K(-15,1)+' Q'+A(-12,-16)+' '+A(-12,-9)+' Q'+A(-8,-25)+' '+K(10,3)+'Z','#e64a20');
  const toeLight=ink('M14 -37 Q23 -37 26 -31','#ff914b',2.25);
  return cork(w,0)+top+calf+inner+toeLight+band;
}
function profileFoot(t,hipX,hipY,far,pose=step(t)){
  const {angle,reach,lift}=pose, r=angle*rad;
  const c=cos(r),s=sin(r);
  // Roll about the planted heel/toe, not about the centre of the shoe.
  const pivot=angle>0?33:-33;
  // The rounded corner is a quadratic arc. Compensate for its lowest
  // point during roll, keeping the outsole on one ground line.
  const x=264+reach+pivot*(1-c),y=482-lift-pivot*s-6*s*s/(Math.abs(s)+c);

  const T=tr(x,y)+rot(angle);
  const ax=x-12*c+32*s,ay=y-12*s-32*c;
  const dx=ax-hipX,dy=ay-hipY,D=hypot(dx,dy);
  const compression=62*62-D*D/4;
  const bend=sqrt((compression+hypot(compression,190))*.5);
  const kx=min(297,hipX+dx*.5+bend*dy/D),ky=min(396,hipY+dy*.5-bend*dx/D);
  const leg=g(T,sideSandal((kx-x)*c+(ky-y)*s,(ky-y)*c-(kx-x)*s));
  return far?'<g filter="url(#away)">'+leg+'</g>':leg;
}
// In the two axial views both shoe centre lines point along the walk.
// Pitch reveals the tread, but never turns either foot out to the side.
function endSole(w,reveal){
  let out='';
  if(reveal>.04){
    const a=w-4;
    out+=path('M-'+a+' -9 Q0 -16 '+a+' -9 Q'+a+' '+reveal+' 0 '+reveal+' Q-'+a+' '+reveal+' -'+a+' -9Z','#874529',line,2.1);
    for(let i=-2;i<=2;i++){
      const x=i*7;
      out+=ink('M'+x+' -6 V'+fmt(reveal*(.74-.065*i*i)-1),'#53291c',1.75);
    }
  }
  out+=path('M-'+w+' -21 Q0 -17 '+w+' -21 V-8 Q'+w+' 0 '+(w-7)+' 0 H-'+(w-7)+' Q-'+w+' 0 -'+w+' -8Z',url('cork'));
  out+=ink('M-'+(w-2)+' -15 Q0 -11 '+(w-2)+' -15','#ffd082',1.5);
  for(let i=0;i<20;i++){
    out+=ellipse((i%10+.5+.25*sin(i*17))*(2*w-6)/10-w+3,(i<10?-10.6:-5.9)+1.4*cos(i*10),.84+i%3*.18,.94,'#b56731');
  }
  return out+path('M-'+w+' -21 C-'+w+' -34 '+w+' -34 '+w+' -21 C'+w+' -13 -'+w+' -13 -'+w+' -21Z','#ffb966',line,2.1);
}
function axialSandal(back,angle,kx,ky){
  const pitch=sin(angle*rad);
  const reveal=max(0,back?pitch*25:-pitch*30);
  const w=back?25:28;
  const K=axis(kx,ky,atan2(kx,-35-ky)).p;
  const shoe=endSole(w,reveal);
  const calf=['M-14 -38 C-14 -49',K(-16,12),K(-16,0),'Q',K(0,-13),K(16,0),'C',K(16,12),'14 -49 14 -38'].join(' ');
  const shadow=paint('M'+K(-14,0)+' Q-12 -51 -12 -40 Q-8 -53 '+K(10,0)+'Z','#e95220');
  let upper;
  if(back){
    // Seen from behind, both strap ends recede behind the bare heel.
    const tabs=path('M-23 -23 Q-23 -39 -14 -40 H14 Q23 -39 23 -23 Q0 -16 -23 -23Z',url('hide'));
    const heel=path(calf+' C14 -34 17 -31 17 -27 C17 -18 -17 -18 -17 -27 C-17 -31 -14 -34 -14 -38Z',skin);
    const arch=paint('M-15 -28 Q-9 -22 9 -25 Q15 -26 15 -30 C19 -19 -17 -18 -15 -28Z','#e1491d');
    upper=tabs+heel+shadow+arch+ink('M-8 -34 Q0 -32 8 -34','#d7471d',1.65)
        +ink('M-9 -28 Q-6 -26 -3 -26','#ff9c49',1.75);
  }else{
    // A transverse strap and centered toe cap replace the oblique side view.
    const foot=path(calf+' C19 -36 23 -32 22 -26 C21 -18 -21 -18 -22 -26 C-23 -32 -19 -36 -14 -38Z',skin);
    const band=path('M-24 -24 C-24 -52 24 -52 24 -24 L19 -23 C18 -38 -18 -38 -19 -23Z',url('hide'),line,2.1);
    const trim=ink('M-16 -35 Q0 -48 16 -35','#c37e56',1.65);
    const caps=[-1,1].map(d=>g(tr(d*21,-27)+sc(.68),stud(0,0))).join('');
    upper=foot+shadow+ink('M-12 -28 Q-7 -31 0 -31','#ff9948',1.9)+band+trim+caps;
  }
  return g(tr(0,-reveal),shoe+upper);
}
function straightFoot(t,d,back,pelvisX,pose=step(t)){
  const {angle,reach,lift}=pose, depth=(back?-1:1)*reach/51;
  const scale=1+.046*depth;
  const x=(back?256:252)+d*43;
  const y=468+14*depth-lift*.91;
  const u=(pelvisX+d*40-x)/scale, v=(372-y)/scale;
  return g(tr(x,y)+sc(scale),axialSandal(back,angle,u,v));
}
// A single silhouette through shoulder, elbow, wrist and fingers. Each point
// is specified along and across the local axis of its bone.
function axis(x,y,b){
  const X=(u,v)=>x+u*cos(b)-v*sin(b),Y=(u,v)=>y+u*sin(b)+v*cos(b);
  return {p:(u,v)=>pair(X(u,v),Y(u,v)),X,Y,tr:tr(x,y)+rot(b/rad)};
}
function limb(id,ex,ey,wx,wy,wrist,dist,profile,back){
  const a=atan2(-ex,ey),b=atan2(ex-wx,wy-ey);
  const upper=axis(0,0,a),mid=axis(ex,ey,(a+b)/2),fore=axis(ex,ey,b),hand=axis(wx,wy,wrist);
  const U=upper.p,M=mid.p,F=fore.p,H=hand.p;
  const r=profile?24:21, c=1+dist*.065, er=16+c, wr=12.3*c;
  const h=(u,v)=>H(u*c,v*c);
  const contour=[
    'M',U(0,-r),
    'C',U(r*.82,-r),U(r+3,-2),U(r,16),
    'C',U(r-1.6,25.6),M(er,-12),M(er,0),
    'C',M(er,12),H(wr+1,-10),H(wr,0),
    // Loose curl, little finger on the outside; the thumb turns into the palm.
    'C',h(16,11),h(14,22),h(9,27),
    'Q',h(7,30),h(4,29),
    'C',h(1,34),h(-5,34),h(-7,30),
    'C',h(-12,31),h(-16,26),h(-14,19),
    'C',h(-23,18),h(-19,7),h(-14,2),
    'Q',h(-12,0),h(-12,-4),
    'C',H(-wr-1,-12),M(-er+1,9),M(-er+1,0),
    'C',M(-er+1,-9),U(-r+1,24),U(-r,14),
    'C',U(-r-2,-6),U(-r*.8,-r),U(0,-r),'Z'
  ].join(' ');
  const spots=g(upper.tr,ellipse(6,-4,7.2,9.1,'#9b3441','#672034',1.25)+
    ellipse(15,10,4.6,6.2,'#9b3441','#672034',1.2)+
    ellipse(3,14,3.5,4.1,'#a63b43','#672034',1.1));
  const shade=paint('M'+U(-r-8,-2)+' Q'+U(-r+3,2)+' '+M(-er+5,-3)+' Q'+F(-er+6,12)+' '+h(-8,-1)+' Q'+h(-18,18)+' '+h(-6,29)+' L'+h(-26,33)+' L'+M(-40,0)+'Z','#eb4e22');
  const fingers=g(hand.tr+sc(c),ink('M-14 19 Q-13 12 -9 10 M-7 30 Q-10 26 -8 21 M4 29 Q1 26 2 21','#632122',1.9)+
    ink('M-12 1 q4 -2 7 -1','#a43b20',1.45)+
    (back?'':paint('M-11 4 Q-18 14 -16 15 Q-13 10 -9 8Z','#ff8a44')));
  const crook=g(mid.tr,ink('M-15 -3 Q-12 1 -8 1','#a23924',1.65));
  const highlight=g(upper.tr,paint('M-3 -18 Q10 -21 17 -7 Q9 -16 -3 -18Z','#ff9947'));
  return '<clipPath id="'+id+'">'+paint(contour,'white')+'</clipPath>'+
    paint(contour,url('skin'))+'<g clip-path="url(#'+id+')">'+shade+spots+crook+highlight+fingers+'</g>'+ink(contour,line,2.45);
}
function frontalArm(d,a,back){
  const sense=back?-1:1;
  // Phase is anatomical. The right arm swings forward with the left foot.
  const drive=d*sense*cos(a+.05), swing=d*sense*cos(a-.16), near=sense*swing;
  const forward=max(0,swing),trail=max(0,-swing);
  const shoulder=(back?256:252)+d*((back?65:71)-near*1.5);
  const y=(back?275:266)+1.25*drive;
  const ex=25-3*drive*drive-2*drive;
  const ey=46-7*drive*drive+3*drive;
  const wx=37-25*forward*forward-6*trail*trail;
  const wy=86-19*forward*forward-10*trail*trail;
  const wrist=rad*(8+24*forward-9*trail+d*sense*5*sin(a-.18));
  const shape=limb('elbow'+(d+1),ex,ey,wx,wy,wrist,near,false,back);
  const transform=tr(shoulder,y)+sc(d,1);
  // Cover the shoulder with the strap even when the hand passes over the apron.
  const overlay=near>0?'<clipPath id="pass"><rect x="0" y="321" width="512" height="151"/></clipPath><g clip-path="url(#pass)">'+g(transform,'<use xlink:href="#arm'+(d+1)+'"/>')+'</g>':'';
  return {arm:g(transform,'<g id="arm'+(d+1)+'">'+shape+'</g>'),overlay};
}
function frontal(t,back){
  const {a,y,sway,roll}=torso(t), sense=back?-1:1;
  const x=256-sense*sway;
  let feet='',under='',over='';
  for(const d of [-1,1]){
    feet+=straightFoot(t+(d===sense ? .5 : 0),d,back,x);
    const {arm,overlay}=frontalArm(d,a,back);
    under+=arm;over+=overlay;
  }
  const torsoTransform=tr(x,279+y)+rot(-sense*roll)+tr(-256,-279);
  const chest=path(back?'M204 257 C188 282 183 315 193 326 H317 C327 314 324 284 309 258Z':
    'M196 252 C180 272 170 312 184 326 H319 C333 311 322 268 307 252Z','#fb5c26');
  return feet+g(torsoTransform,chest+under+art[back?'North':'South']+over);
}
function profileArm(a,far){
  const s=far?-1:1;
  const upper=rad*(10+35*s*cos(a+.08)), lower=rad*(-18+31*s*cos(a-.16));
  const ex=54*sin(upper),ey=54*cos(upper);
  const wx=ex+45*sin(lower),wy=ey+45*cos(lower);
  const wrist=-lower*.72+rad*(5+5*s*sin(a-.15));
  const shape=limb(far?'farArm':'nearArm',ex,ey,wx,wy,wrist,0,true,false);
  const arm=g(tr((far?275:229)-s*4*cos(a),267+s*1.45*cos(a))+sc(-1,1),shape);
  return far?'<g filter="url(#away)">'+arm+'</g>':arm;
}
function profile(t){
  const {a,y}=torso(t);
  const lean=2.4+1.55*sin(2*a-.28),body=tr(250,342+y)+rot(lean)+tr(-250,-342);
  const coat=g(tr(254,421)+sc(.351,.297)+tr(-428,-1199),art.Right);
  return g(body,profileArm(a,true))+profileFoot(t+.5,246,333+y,true)+
    profileFoot(t,250,333+y,false)+g(body,coat+profileArm(a,false));
}
function render(name,t){
  const body=name==='Right'?profile(t):frontal(t,name==='Back');
  const svg='<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="512" height="512" stroke-linecap="round" stroke-linejoin="round"><defs>'+defs+'</defs>'+body+'</svg>';
  return sharp(Buffer.from(svg),{density:144}).resize(512);
}
module.exports={load,render,step,torso,defs,axis,ellipse,paint,path,ink,g,sc,tr,rot,pair,
                art,profileArm,profileFoot,straightFoot,frontalArm};
