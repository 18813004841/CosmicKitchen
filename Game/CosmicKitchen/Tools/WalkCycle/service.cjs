const sharp=require('sharp');
const rig=require('../../../../LumaWalk/v4/rig.cjs');
const {tr,rot,sc,g,path,ellipse,ink,paint,pair,axis,torso,step}=rig;
const crew=require('./crew.cjs');
const {farLayer,outlined,svg,image}=crew;
const {sin,cos,atan2,PI,max,min,hypot,sqrt}=Math;
const rad=PI/180, tau=PI*2, edge='#1c1323';
const ids=['Luma',...Object.keys(crew.shapes)];
const clips=['Order','Pickup','CarryRight','Serve','CarryFront','CarryBack'];
const dot=(x,y,r,c)=>ellipse(x,y,r,r,c);
const ease=(t,a,b)=>{
  const u=min(1,max(0,(t-a)/(b-a)));
  return u*u*(3-2*u);
};
const pulse=(t,a,b,c)=>ease(t,a,b)-ease(t,b,c);
const resources='../../Assets/Art/Resources/';

async function prepare(id){
  let p;
  if(id==='Luma'){
    await rig.load('../../../../LumaWalk/Source');
    p={id,ar:17,skin:'#ff652b',shade:'#c54324',shoulder:[70,266],side:[229,267],
      frontArt:rig.art.South,backArt:rig.art.North,
      sideArt:g(tr(254,421)+sc(.351,.297)+tr(-428,-1199),rig.art.Right)};
  }else p=await crew.prepare(id);
  p.tray=image(await sharp(resources+'Stars/Tray.png').png().toBuffer(),160,160);
  p.grip=id==='Luma'?1.28:id==='AuntGu'?1.15:1;
  return p;
}

// A single socket drives the palm, tray and order icon. Coordinates are in a 512px cell.
// Only the dish is separate at runtime, so new recipes don't require new animations.
function trayPose(clip,t){
  const pickup=clip==='Pickup',serve=clip==='Serve';
  const reach=pickup?pulse(t,0,.38,.87):serve?pulse(t,.06,.61,1):0;
  const dip=pickup?pulse(t,.035,.42,.84):serve?pulse(t,.18,.66,.98):0;
  const spring=pickup?pulse(t,.58,.82,1):serve?pulse(t,0,.14,.36):0;
  const x=clip==='CarryFront'||clip==='Hold'?126:clip==='CarryBack'?386:369+(serve?31:19)*reach;
  const y=302+(serve?15:32)*dip-(serve?14:7)*spring;
  const amount=pickup?ease(t,.27,.42):serve?1-ease(t,.69,.83):clip.startsWith('Carry')||clip==='Hold'?1:0;
  const size=100*amount;
  const px=x+(1-amount)*(pickup?26:56),py=y+2-size*.49+(serve?7:-8)*(1-amount);
  return {x,y,reach,dip,spring,food:{x:px,y:py,size}};
}

// Two linked segments. Solve the elbow against the wrist, then soften the inside
// corner. The gripping hand uses its own local frame, independent of body lean.
function arm(p,s,e,w,plate=false){
  const ax=atan2(s.x-e.x,e.y-s.y),bx=atan2(e.x-w.x,w.y-e.y);
  const r=p.ar, R=r*(p.id==='AuntGu'?1.28:p.id==='Luma'?1.22:1);
  const U=axis(s.x,s.y,ax),E=axis(e.x,e.y,(ax+bx)/2),W=axis(w.x,w.y,bx);
  const route='M'+pair(s.x,s.y)+' L'+pair(.18*s.x+.82*e.x,.18*s.y+.82*e.y)+
    ' Q'+pair(e.x,e.y)+' '+pair(.82*e.x+.18*w.x,.82*e.y+.18*w.y)+' L'+pair(w.x,w.y);
  const stroke=r>10?2.4:2;
  const pass=(width,color)=>dot(s.x,s.y,R+width,color)+ink(route,color,2*(r+width));
  let limb=pass(stroke,edge)+pass(0,p.skin);
  limb+=g(E.tr,ink('M'+(r-5)+' 1 q3 0 4 -2',p.shade,1.5));
  if(p.id==='Luma'){
    limb+=g(U.tr,ellipse(-4,-4,7,8,'#a6383c','#642131',1.5)+dot(8,8,4,'#a63740')+
      dot(-5,12,3,'#a6383c')+ink('M-11 -12 Q-6 -19 3 -17','#ff994d',2));
  }
  if(p.id==='AuntGu'){
    limb+=g(W.tr,outlined('M-6 -30 L6 -22 L3 -11 L-5 -17Z','#7fd7fd',1.4)+paint('M-4 -27 L4 -21 L2 -17Z','#d2faff'));
    if(plate)limb+=g(U.tr,outlined('M-18 8 H18 V27 H-18Z','#ada8bb')+
      outlined('M-22 14 Q-24 -21 -1 -22 Q24 -23 25 15 L11 20 Q-5 10 -22 14Z','#b5aab0')+
      ink('M-16 -2 Q-9 -20 6 -16','#f6ede3',3)+ellipse(7,4,4,4,'#d7caca',edge)+ink('M5 6 l4 -4','#51434b',1.4));
    else limb+=g(U.tr,ellipse(-7,0,3,5,'#264ba8')+dot(-9,9,2,'#244ba5')+dot(-2,-6,2.2,'#22499c'));
  }
  return limb;
}
function solve(s,w,length){
  const dx=w.x-s.x,dy=w.y-s.y,D=hypot(dx,dy);
  const rest=length*length-D*D*.25;
  const bend=sqrt((rest+hypot(rest,180))*.5+20);
  return {x:(s.x+w.x)/2-bend*dy/D,y:(s.y+w.y)/2+bend*dx/D};
}
function palm(p,w,dir){
  const r=p.ar*.80/p.grip;
  return g(tr(w.x,w.y)+sc(dir*p.grip,p.grip),
    outlined('M-5 '+(-r)+' Q0 -10 8 -11 L20 -16 Q26 -16 26 -12 L40 -12 Q45 -11 42 -7 Q42 -4 36 -3 Q25 9 11 9 L-5 '+r,p.skin,1.9)+
    ink('M22 -7 Q33 -6 41 -9 M20 -2 Q31 -1 36 -3',p.shade,1.5));
}
function chest(p,back){
  if(p.id==='Luma')return path(back?'M204 257 C188 282 183 315 193 326 H317 C327 314 324 284 309 258Z':
    'M196 252 C180 272 170 312 184 326 H319 C333 311 322 268 307 252Z','#fb5c26');
  if(p.id==='AuntGu')return outlined('M215 261 Q203 221 238 241 H277 Q313 219 300 263 L286 266 H223Z',p.skin);
  return '';
}
function shoulder(p,d,back=false){
  if(p.id==='Luma'&&back)return {x:256+d*65,y:275};
  return {x:254+d*p.shoulder[0],y:p.shoulder[1]};
}
function at(pose,q){
  const a=pose.angle*rad,x=q.x-254,y=q.y-330;
  return {x:pose.x+x*cos(a)-y*sin(a),y:330+pose.y+x*sin(a)+y*cos(a)};
}
const transform=pose=>tr(pose.x,330+pose.y)+rot(pose.angle)+tr(-254,-330);
function below(id,y,art){
  return '<clipPath id="'+id+'"><rect y="'+y+'" width="512" height="300"/></clipPath><g clip-path="url(#'+id+')">'+art+'</g>';
}
function legs(p,pose,t,side,back,walking){
  let feet='';
  for(const d of [1,-1]){
    const time=t+(d===(back?-1:1)?.5:0);
    const rest={angle:0,lift:0,reach:side?-d*(p.id==='Luma'?43:32):51};
    if(pose.step && d===-1){
      rest.reach+=22*pose.step;
      rest.lift=9*sin(PI*pose.step);
    }
    const key=walking?step(time):rest;
    if(p.id==='Luma')feet+=side?rig.profileFoot(time,pose.x+(d===1?-8:-4),333+pose.y,d===1,key):
      rig.straightFoot(time,d,back,pose.x,key);
    else{
      const part=crew.leg(p,walking?time:6/24,d,side,back,pose.x,pose.y,key);
      feet+=side&&d===1?farLayer(part):part;
    }
  }
  return feet;
}
function stationery(p,t){
  const a=t*tau,write=pulse(t,.08,.27,.77),nod=pulse(t,.66,.82,1);
  const cx=(p.padX||226)-3*write,cy=(p.padY||320)-9*write+6*nod+(p.id==='Jinjin'?12:0);
  const scale=p.padScale||(p.id==='Luma'?1:.88);
  const turn=-9+4*write,book=tr(cx,cy)+rot(turn)+sc(scale);
  const B=axis(cx,cy,turn*rad);
  const pt=(x,y)=>({x:B.X(x*scale,y*scale),y:B.Y(x*scale,y*scale)});
  const left=pt(-39,19);
  const tip=pt(19-21*write+write*15*sin(a*3),-22+33*write+write*5*sin(a*6));
  const right={x:tip.x+32,y:tip.y-13};
  const pad=outlined('M-37 -41 H34 Q40 -41 40 -35 V38 Q40 44 34 44 H-37 Q-43 44 -43 38 V-35 Q-43 -41 -37 -41Z','#226486',2.7)+
    outlined('M-35 -34 H32 V34 H-35Z','#fff6d6',1.8)+
    [-24,-12,0,12,24].map(x=>ink('M'+x+' -44 v12',edge,5)+ink('M'+x+' -44 v12','#ffc45c',2.9)).join('')+
    [-16,0,16].map((v,i)=>g(tr(0,v),ink('M-14 0 H'+[21,12,18][i],'#ad7351',2.6)+
      ink('M-29 -2 l4 5 6 -8','#25977a',3))).join('');
  const support=outlined('M-46 5 C-55 6 -58 24 -48 31 Q-40 36 -31 29 Q-26 25 -30 22 Q-25 18 -30 15 Q-25 8 -35 8Z',p.skin)+
    ink('M-40 15 H-30 M-38 22 H-30',p.shade,1.6);
  const pencil=g(tr(tip.x,tip.y)+rot(-29+4*cos(3*a)),outlined('M0 0 L13 -6 H68 Q72 0 68 6 H13Z','#ffbb32',2)+
    outlined('M0 0 L13 -6 V6Z','#ffd8a3',1.2)+paint('M0 0 L6 -3 V3Z',edge)+
    outlined('M59 -6 H68 Q74 0 68 6 H59Z','#fa6c78',1.5)+ink('M55 -5 V5','#fdf1ac',4));
  const grip=g(tr(right.x,right.y)+rot(-18)+sc(p.grip),
    outlined('M9 11 Q5 17 -8 11 Q-16 8 -12 3 Q-18 0 -13 -5 Q-15 -12 -5 -12 L6 -10 Q13 -7 10 1',p.skin)+
    ink('M-12 3 L-5 3 M-13 -5 L-5 -5 M7 -9 Q-1 -10 0 -2 Q3 2 9 2',edge,1.5));
  return {left,right,write,nod,art:g(book,pad+support)+pencil+grip};
}
function order(p,t){
  const a=t*tau,{left,right,write,nod,art}=stationery(p,t);
  const pose={x:254-6*write+3*nod,y:2+6*write+8*nod,angle:-3.7*write+3*nod+sin(a)};
  const T=transform(pose);
  const feet=legs(p,pose,t,false,false,false);
  let under='',over='';
  for(const d of [-1,1]){
    const s=at(pose,shoulder(p,d)),w=d<0?left:right;
    const e={x:s.x+d*(p.id==='Luma'?7:18)+.17*(w.x-s.x),y:max(s.y+39,w.y+13)+2*sin(a)};
    const limb=arm(p,s,e,w,d===1);
    under+=limb;
    over+=below('write'+(d+1),s.y+(p.id==='Jinjin'?14:23),limb);
  }
  return feet+g(T,chest(p,false))+under+g(T,p.frontArt)+over+art;
}

function sideService(p,clip,t,q){
  const walking=clip==='CarryRight',serve=clip==='Serve';
  const {y,a}=torso(t);
  const pose=walking?{x:254,y:y*.83,angle:1.6+.9*sin(2*a-.38)}:
    {x:254+(serve?24:15)*q.reach,y:2+(serve?6:15)*q.dip-4*q.spring,
      angle:1+(serve?10:5)*q.reach-2*q.spring,step:serve?pulse(t,.03,.39,.99):0};
  const T=transform(pose);
  const feet=legs(p,pose,t,true,false,walking);
  const [sx,sy]=p.side.slice(-2);
  const s=at(pose,{x:sx,y:sy});
  const w={x:q.x-58*p.grip-(p.arm===47?6:0),y:q.y+21};
  const e=solve(s,w,p.id==='Luma'?53:p.arm);
  let near=arm(p,s,e,w);
  if(p.id==='Jinjin')near=below('cuff',s.y,near);
  let far='';
  if(walking||serve){
    const swing=walking?a:1.3+q.reach*1.35;
    far=g(T,p.id==='Luma'?rig.profileArm(swing,true):farLayer(crew.arm(p,1,swing,true,false).svg));
  }else{
    const s2=at(pose,{x:sx+36,y:sy+2});
    const w2={x:q.x-24*p.grip,y:q.y+19};
    const e2=solve(s2,w2,p.id==='Luma'?54:p.arm);
    far=farLayer(arm(p,s2,e2,w2)+palm(p,w2,1));
  }
  return far+feet+g(T,p.sideArt)+near+palm(p,w,1)+g(tr(q.x-80,q.y-80),p.tray);
}

function axialService(p,t,q,back){
  const {a,y,roll,sway}=torso(t),d=back?1:-1;
  const pose={x:254+d*sway*.72,y:y*.83,angle:d*roll*.7};
  const T=transform(pose),feet=legs(p,pose,t,false,back,true);
  const s=at(pose,shoulder(p,d,back)),w={x:q.x-d*23,y:q.y+21};
  const e={x:s.x+d*(p.id==='Luma'?5:16),y:max(w.y+12,s.y+44)};
  const support=arm(p,s,e,w)+palm(p,w,d);
  const tray=g(tr(q.x-80,q.y-80),p.tray);
  let free,pass;
  if(p.id==='Luma'){
    const l=rig.frontalArm(-d,a,back);free=l.arm;pass=l.overlay;
  }else{
    const l=crew.arm(p,-d,a,false,back);free=l.svg;
    pass=l.near>0?below('cross',p.shoulder[1]+39,free):'';
  }
  const body=g(T,(back?p.backArt:p.frontArt)+pass);
  const under=feet+g(T,chest(p,back)+free)+support;
  return back?under+tray+body:under+body+below('support',s.y+22,support)+tray;
}
async function render(p,clip,t,icon){
  const q=trayPose(clip,t),back=clip==='CarryBack';
  const person=clip==='Order'?order(p,t):back||clip==='CarryFront'?
    axialService(p,t,q,back):sideService(p,clip,t,q);
  const {x,y,size}=q.food;
  const dish=icon&&size>0?g(tr(x-size/2,y-size/2),image(icon,size,size)):'';
  return sharp(svg(back?dish+person:person+dish),{density:144}).resize(512).png().toBuffer();
}
module.exports={prepare,render,trayPose,ids,clips,resources,stationery,pulse,solve,arm,palm,below,at,transform};
