const sharp=require('sharp');
const {step,torso,ellipse,path,ink,paint,pair,g,tr,rot,sc}=require('../../../../LumaWalk/v4/rig.cjs');
const {outlined,image,svg,farLayer}=require('./crew.cjs');
const {trayPose,stationery,pulse,solve,arm,palm,at,transform,resources}=require('./service.cjs');
const {sin,cos,PI,min,max}=Math,rad=PI/180;
const outline='#1b1321';
const shape=(d,c,w=2.35)=>path(d,c,outline,w);
const around=(x,y,a)=>tr(x,y)+rot(a)+tr(-x,-y);
const dot=(x,y,r,c)=>ellipse(x,y,r,r,c);
const profiles={
  Motuan:{
    source:'Waiter_AuntGu',skin:'#39bdb8',shade:'#117586',ar:10,grip:1.05,padX:241,padY:319,padScale:.94,
    hip:342,lane:41,stance:39,ankle:29,roll:29,shoulder:[49,281],sideShoulder:[239,288],
    profile:[0,712,421,690,.505,.46,363],
    front:'M140 30 H377 V212 L334 218 L301 236 L325 274 L315 287 L298 299 L318 355 Q255 385 194 356 L215 298 L193 277 L214 232 L173 217 L140 215Z',
    back:'M136 32 H381 V210 L338 218 L296 235 L323 274 L294 297 L316 352 Q255 377 196 353 L214 297 L191 275 L220 234 L160 216 L136 213Z'
  },
  Rongqiu:{
    source:'Waiter_Jinjin',skin:'#b97aca',shade:'#834c9e',ar:17,grip:1.3,padX:241,padY:336,padScale:1.04,
    hip:367,lane:52,stance:48,ankle:47,roll:36,shoulder:[106,300],sideShoulder:[204,313],
    profile:[718,726,1120,687,.51,.465,382],
    front:'M161 204 L210 169 L212 158 L226 114 H290 L300 160 L318 179 L352 207 L347 246 L390 298 L349 320 L358 368 Q254 404 145 369 L161 323 L117 297 L151 247Z',
    back:'M163 209 L209 167 L227 115 H287 L307 171 L353 206 L349 248 L388 293 L349 319 L361 366 L287 369 L255 380 L229 369 L148 367 L161 319 L118 291 L154 240Z'
  },
  Taoyu:{
    source:'Waiter_Luma',skin:'#ff7363',shade:'#c24446',ar:7.5,grip:1,padX:238,padY:314,padScale:.93,
    hip:357,lane:27,stance:36,ankle:18,roll:30,shoulder:[34,282],sideShoulder:[242,294],
    profile:[1450,720,1770,701,.465,.476,402],
    front:'M177 52 H342 V269 L306 280 L284 294 L317 372 L323 393 L289 404 Q280 405 270 400 Q259 411 248 400 Q238 407 226 400 L187 394 L190 380 L230 293 L205 280 L180 265Z',
    back:'M174 52 H341 V262 L315 276 L282 289 L321 364 L329 388 L297 396 Q282 399 272 392 Q259 402 247 393 Q238 400 225 395 L184 387 L189 370 L229 289 L205 276 L176 260Z'
  }
};
const ids=Object.keys(profiles);
const clips=['Idle','Right','Front','Back','Order','Pickup','CarryRight','CarryFront','CarryBack','Hold','Serve'];

async function cut(tex,d){
  const data=await sharp(tex).composite([{input:svg(paint(d,'white')),blend:'dest-in'}]).png().toBuffer();
  return image(data,512,512);
}
async function axialArt(p,back){
  const file=resources+'Restaurant/Staff/'+p.source+'/'+(back?'North':'South')+'.png';
  const mask=back?p.back:p.front;
  if(p.id==='Rongqiu'){
    const face=await cut(file,mask);
    const ears=[];
    for(const [d,x,y,sign] of [
      ['M120 40H229V107L236 143L219 164L192 149L128 116Z',221,152,-1],
      ['M70 125L169 149L210 167L200 191L151 219H66Z',202,178,-1],
      ['M281 50H405V112L315 157L295 163L280 141Z',294,150,1],
      ['M325 150L427 130V222L351 216L305 189L303 165Z',309,178,1]
    ])ears.push({x,y,sign,art:await cut(file,d)});
    return (bounce,a)=>ears.map(({x,y,sign,art},i)=>g(around(x,y,sign*bounce*(sin(a-.35*i)*.8+sin(2*a-.5*i))),art)).join('')+face;
  }
  if(p.id==='Taoyu'){
    const head=await cut(file,'M160 40 H337V231 H160Z');
    const body=await cut(file,mask.replace(/M\d+ 52 H(\d+)/,'M175 229 H$1'));
    return (bounce,a)=>g(around(260,230,bounce*(.6*sin(a)+.44*sin(2*a))),head)+body;
  }
  const body=await cut(file,mask);
  return ()=>body;
}
async function prepare(id){
  const p={...profiles[id],id};
  const [left,width,cx,cy,sx,sy,base]=p.profile;
  const core=await sharp('WaiterProfiles.png').extract({left,width,top:0,height:724}).png().toBuffer();
  p.right=g(tr(254,base)+sc(sx,sy)+tr(left-cx,-cy),image(core,width,724));
  p.frontArt=await axialArt(p,false);p.backArt=await axialArt(p,true);
  p.tray=image(await sharp(resources+'Stars/Tray.png').png().toBuffer(),160,160);
  p.contact=await Promise.all(Array.from({length:24},async(_,i)=>{
    const key=step(i/24);
    const pix=await sharp(svg(g(tr(sideX(p,key),256)+rot(key.angle),shoe(p,true,false,key.angle))),{density:144})
      .resize(512).extractChannel('alpha').raw().toBuffer();
    let j=pix.length-1;while(j>=0&&pix[j]<66)j--;
    if(j<0)throw Error('Missing foot '+id);
    return (j>>9)-256;
  }));
  return p;
}

// Side shoes roll about the planted edge. Axial views use different toe caps and heels.
function shoe(p,side,back,angle){
  const pitch=max(0,sin(angle*rad)*(back?1:-1)),depth=side?0:pitch*17;
  const w=p.id==='Rongqiu'?37:p.id==='Motuan'?26:19;
  let out='';
  if(depth>.1){
    out+=shape('M-'+w+' -10 Q0 -17 '+w+' -10 Q'+w+' '+depth+' 0 '+depth+' Q-'+w+' '+depth+' -'+w+' -10Z',
      p.id==='Rongqiu'?'#b99a66':p.id==='Motuan'?'#f698aa':'#dd5048',1.8);
    for(const i of [-2,-1,0,1,2])out+=ink('M'+(w*i*.32)+' -6 v'+(5+depth*(.7-i*i*.06)),outline,1.1);
  }
  if(p.id==='Motuan'){
    const d=side?'M-33 -33 H-7 Q-6 -21 14 -21 C45 -21 46 -3 30 -2 Q-2 3 -29 -3 Q-39 -5 -33 -33Z':
      back?'M-21 -34 H21 Q20 -23 27 -16 C35 5 -35 5 -27 -16 Q-20 -23 -21 -34Z':
      'M-21 -34 H21 Q20 -22 29 -16 C43 5 -43 5 -29 -16 Q-20 -22 -21 -34Z';
    out+=shape(d,p.skin)+ink(side?'M4 -17 Q23 -20 29 -14':'M-17 -17 Q-10 -21 0 -19','#84e2dc',2.1);
    if(back)out+=ink('M-23 -10 Q0 -2 23 -10',p.shade,2);
    else for(const k of [-1,0,1]){
      const x=(side?7:0)+k*17;
      out+=ellipse(x,-4-k*k*1.6,7.8,3.6,'#ff92a3',outline,1.7)+ellipse(x,-4-k*k*1.6,3,1.35,'#af4964');
    }
  }else if(p.id==='Rongqiu'){
    const cream='#fff2d6',green='#3c713e';
    out+=shape(side?'M-45 -13 L-43 -44 Q-29 -59 1 -51 Q6 -46 16 -40 Q42 -39 47 -16 Q21 0 -45 -13Z':
      back?'M-41 -14 L-37 -40 Q-26 -52 0 -52 Q26 -52 37 -40 L41 -14Z':
      'M-42 -15 Q-37 -59 0 -52 Q37 -59 42 -15Z',green);
    if(!back){
      out+=shape(side?'M2 -11 Q4 -38 19 -39 Q44 -39 47 -16Z':'M-34 -14 Q-33 -33 0 -33 Q33 -33 34 -14Z',cream);
      const laces=side?'M-17 -44 Q0 -49 11 -36 M-9 -36 Q2 -40 7 -30':'M-18 -44 Q0 -48 18 -44 M-21 -36 Q0 -40 21 -36';
      out+=ink(laces,outline,8)+ink(laces,cream,4.8);
    }else out+=shape('M-16 -43 Q0 -49 16 -43 L18 -16 H-18Z','#598357',1.7)+ink('M-11 -33 H11','#e1cca2',2.5);
    out+=shape(side?'M-45 -19 Q-4 -10 47 -19 Q51 -3 39 -2 Q0 3 -39 -2 Q-47 -3 -45 -19Z':
      'M-42 -18 Q0 -12 42 -18 Q46 -3 34 -2 Q0 2 -34 -2 Q-46 -3 -42 -18Z',cream);
    out+=ink(side?'M-40 -7 Q2 -1 42 -7':'M-38 -7 Q0 -2 38 -7','#cfad75',1.8);
  }else{
    const d=side?'M-26 -25 H-10 Q-12 -18 6 -19 C28 -21 44 -11 39 -6 Q38 -2 29 -4 Q27 1 15 0 L-23 -2 Q-33 -3 -26 -25Z':
      back?'M-8 -25 H8 Q8 -19 16 -16 C26 -12 24 -4 15 -3 Q0 3 -15 -3 C-24 -4 -26 -12 -16 -16 Q-8 -19 -8 -25Z':
      'M-8 -24 H8 Q9 -19 17 -17 C31 -13 25 1 10 -2 Q0 3 -10 -2 C-25 1 -31 -13 -17 -17 Q-9 -19 -8 -24Z';
    out+=shape(d,p.skin);
    out+=ink(side?'M29 -4 Q30 -11 12 -11 M36 -5 Q33 -14 18 -15':
      back?'M-14 -9 Q0 -2 14 -9':'M-10 -2 Q-13 -9 -7 -14 M10 -2 Q13 -9 7 -14',back?p.shade:outline,1.9);
  }
  return g(tr(0,-depth),out);
}
function sideX(p,key){
  const r=key.angle*rad;
  return (p.id==='Taoyu'?271:260)+key.reach+Math.sign(r)*p.roll*(1-cos(r));
}
function leg(p,d,t,pose,side,back){
  const time=t+(d===(back?-1:1)?.5:0);
  const key=pose.walk?step(time):{reach:side?-d*p.stance:51,lift:0,angle:0};
  if(side&&d<0&&pose.step){
    key.reach+=22*pose.step;key.lift=9*sin(PI*pose.step);
  }
  const r=side?key.angle*rad:0;
  const near=(back?-1:1)*key.reach/51;
  const z=side?1:1+.047*near;
  const fx=side?sideX(p,key):256+d*p.lane;
  const fy=side?482-key.lift-p.contact[pose.walk?Math.round(time*24)%24:6]:468+14*near-key.lift*.91;
  const dx=side?(p.id==='Taoyu'?-18:p.id==='Motuan'?-20:-15):0;
  const x=fx+dx*cos(r)+p.ankle*sin(r),y=fy+dx*sin(r)-p.ankle*cos(r)*z;
  const hx=pose.x+(side?-2:d*p.lane*.82),hy=pose.y+p.hip;
  const kneeX=(x+hx)/2+(side?min(29,8+key.lift*.95+max(0,pose.y)*.88):0);
  const kneeY=hy*.46+y*.54;
  const curve='M'+pair(hx,hy)+' Q'+pair(kneeX*2-(x+hx)*.5,kneeY)+' '+pair(x,y);
  const section=(w,c)=>ink(curve,outline,w+4.6)+ink(curve,c,w);
  let limb='';
  if(p.id==='Motuan'){
    const c='#443944';
    const bag='M'+pair(hx-31,hy-3)+' Q'+pair(kneeX-49,kneeY)+' '+pair(x-30,y-21)+
      ' Q'+pair(x-28,y+1)+' '+pair(x,y)+' Q'+pair(x+28,y+1)+' '+pair(x+30,y-21)+
      ' Q'+pair(kneeX+49,kneeY)+' '+pair(hx+31,hy-3)+'Z';
    limb+=shape(bag,c)+g(tr(x,y),shape('M-19 -6 Q0 -2 19 -6 L17 3 Q0 6 -17 3Z','#312b3b',2)+
      ink('M-15 -6 Q-21 -11 -20 -26 M10 -5 Q18 -15 16 -28',outline,1.9));
  }else if(p.id==='Rongqiu'){
    limb=section(65,p.skin);
  }else limb=section(13,p.skin)+g(tr(kneeX,kneeY),ink('M-4 -2 Q0 0 4 -2 M-3 3 H3',p.shade,1.5));
  return limb+g(tr(fx,fy)+rot(r/rad)+sc(z),shoe(p,side,back,key.angle));
}

// Each side of the octopus has two trailing tentacles and one independent
// working tentacle. The suction cups follow the curl through the wrist.
function curl(p,x,y,d,kind,bend,length=1){
  const upper=kind===0,lower=kind===2;
  const curve=upper?'M-9 -5 C24 26 36 9 41 -20 C51 -74 109 -52 95 -28 Q92 -19 84 -21 C78 -23 84 -34 73 -34 C56 -34 76 36 26 36 Q2 32 -12 14Z':
    lower?'M-11 -5 C10 25 57 28 69 63 C88 119 32 122 49 94 Q55 90 56 97 Q72 74 20 61 Q-8 49 -14 19Z':
    'M-11 -9 Q15 5 62 -4 C114 -13 133 32 115 52 Q102 62 95 49 C91 41 99 38 104 44 Q109 31 86 25 C48 17 10 51 -14 12Z';
  let art=shape(curve,p.skin);
  const spots=upper?[[45,21],[54,10],[58,-4],[60,-18],[63,-30],[72,-37]]:
    lower?[[25,57],[38,62],[48,69],[55,78],[56,88]]:
    [[69,20],[82,19],[95,23],[105,30],[110,40],[108,48]];
  art+=ink('M'+spots.map(([x,y])=>x+' '+y).join(' L'),outline,10.3);
  art+=ink('M'+spots.map(([x,y])=>x+' '+y).join(' L'),'#fea5af',7.8);
  for(const [i,[u,v]] of spots.entries())art+=dot(u,v,2.5-i*.13,'#882d4b');
  return g(tr(x,y)+sc(d,1)+rot(bend)+sc(length),art);
}
function trailing(p,pose,side,back,a){
  if(p.id!=='Motuan')return '';
  const gain=pose.walk?1:.48;
  let result='';
  for(const d of (side?[-1]:[-1,1])){
    const x=side?245:256+d*44,y=side?288:284;
    const drive=sin(a+.6)*d*gain;
    const up=curl(p,x,y,d,0,-7+drive*12,side?.88:.94);
    const low=curl(p,x,y,d,2,2-9*drive,side?.94:1);
    if(side){
      result+=farLayer(curl(p,x+5,y-5,d,0,19-10*drive,1.10)+curl(p,x+8,y-4,d,2,20+5*drive,.88));
    }
    result+=up+low;
  }
  return g(transform(pose),result);
}
function relaxed(p,d,a,pose,side,back,idle){
  const s=side?{x:p.sideShoulder[0]+(d===1?40:0),y:p.sideShoulder[1]}:
    {x:256+d*p.shoulder[0],y:p.shoulder[1]};
  const drive=d*cos(a+.08),swing=d*cos(a-.17);
  const gain=idle?.10:1;
  if(p.id==='Motuan'){
    if(!side)return curl(p,s.x,s.y,d,1,1+gain*drive*13, .87+gain*.07*swing);
    return curl(p,s.x,s.y,d,1,d===1?26+drive*20:32-drive*22,.78);
  }
  const bunny=p.id==='Rongqiu',L=bunny?38:35;
  let e,w,angle;
  if(side){
    const b=rad*(-10+gain*38*drive),c=rad*(17+gain*32*swing);
    e={x:s.x+L*sin(b),y:s.y+L*cos(b)};
    w={x:e.x+L*.72*sin(c),y:e.y+L*.72*cos(c)};
    angle=-c/rad*.7;
  }else{
    const near=gain*swing;
    const lift=gain*(back?-swing:swing);
    e={x:s.x+d*((bunny?18:24)-3*near),y:s.y+L-5*near*near};
    w={x:e.x+d*((bunny?3:13)-18*max(near,0)**2+3*min(near,0)**2),
      y:e.y+L*.69-13*max(lift,0)**2-6*min(lift,0)**2};
    angle=d*((bunny?4:-13)+21*max(near,0)+3*sin(a));
  }
  const palm=bunny?
    shape('M-16 -6 C-24 4 -21 21 -15 24 Q-11 27 -7 23 Q-4 32 4 27 Q11 30 15 21 Q22 15 16 -5',p.skin)+
    ink('M-7 23 L-10 14 M4 27 L4 17 M-15 21 Q-19 17 -15 10',outline,1.95):
    shape('M-7 -7 Q-24 5 -24 25 Q-23 33 -15 25 L-10 19 C-14 32 -12 51 -6 48 Q1 48 4 21 Q9 43 15 37 C20 33 17 13 7 -7',p.skin)+
    ink('M-10 19 L-8 15 M4 21 L4 16',p.shade,1.7);
  return arm(p,s,e,w)+g(tr(w.x,w.y)+rot(angle)+sc(side?-1:d,1),palm);
}
function serviceArm(p,s,e,w,dir,tray){
  if(p.id!=='Motuan')return arm(p,s,e,w)+(tray?palm(p,w,dir):'');
  const path='M'+pair(s.x,s.y)+' C'+pair(s.x+(e.x-s.x)*.6,e.y)+
    ' '+pair(e.x,e.y+10)+' '+pair(w.x,w.y);
  const limb=ink(path,outline,27)+ink(path,p.skin,22);
  if(!tray)return limb;
  return limb+g(tr(w.x,w.y)+sc(dir,1),
    shape('M-4 -11 C10 -12 26 -17 46 -12 Q60 -7 48 -2 C31 6 19 11 -4 11',p.skin,2.1)+
    [9,22,35,46].map((x,i)=>ellipse(x,-7-i*.7,6,3.4,'#ffa1ae',outline,1.6)).join(''));
}
function writingSegment(p,start,end,r){
  const d='M'+pair(start.x,start.y)+' L'+pair(end.x,end.y);
  return ink(d,outline,r*2+4.4)+ink(d,p.skin,r*2);
}
function placeArms(p,pose,t,side,back,q,pad,clip){
  let below='',above='',behind='';
  const T=transform(pose),idle=clip==='Idle'||clip==='Hold';
  const a=t*PI*2,carry=clip.startsWith('Carry')||clip==='Hold';
  for(const d of [1,-1]){
    const far=side&&d===1,working=pad||clip==='Pickup'||clip==='Serve'&&!far||carry&&d===(back?1:-1);
    const sx=side?p.sideShoulder[0]+(far?39:0):256+d*p.shoulder[0];
    const sy=side?p.sideShoulder[1]:p.shoulder[1];
    const s=at(pose,{x:sx,y:sy});
    let art='',writing='';
    if(working){
      let w,e,dir=side?1:d;
      if(pad){
        w=d<0?pad.left:pad.right;
        const bend=p.id==='Rongqiu'?7:p.id==='Taoyu'?32:21;
        e={x:s.x+d*bend+.25*(w.x-s.x),y:max(s.y+43,w.y+13)+2*sin(a)};
        if(d===1)writing=writingSegment(p,e,w,p.ar*.9)+dot(e.x,e.y,p.ar*.97,p.skin);
      }else if(side){
        const nearGrip=p.id==='Rongqiu'?70:p.id==='Taoyu'?58:56;
        w={x:q.x-(far?26:nearGrip),y:q.y+21};
        e=solve(s,w,p.id==='Rongqiu'?56:52);
      }else{
        w={x:q.x-d*(p.id==='Rongqiu'?6:23),y:q.y+21};
        e={x:s.x+d*(p.id==='Rongqiu'?-9:14),y:max(w.y+16,s.y+47)};
      }
      art=writing?writingSegment(p,s,e,p.ar):serviceArm(p,s,e,w,dir,!pad);
    }else{
      const drive=clip==='Serve'?1.4+q.reach*1.32:a;
      art=g(T,relaxed(p,d,drive,pose,side,back,idle));
    }
    if(far){behind+=farLayer(art);continue}
    if(side){
      // Keep the printed sleeve edge in front of the limb at the shoulder.
      const cuff=p.id==='Rongqiu'?'M165 315 Q204 326 238 322':p.id==='Motuan'?'M211 284 Q238 283 260 291':'M227 296 Q242 293 256 299';
      const mask='<path transform="'+T+'" d="'+cuff+' L283 250 H530 V544 H0 V240Z"/>';
      above+='<clipPath id="cuff">'+mask+'</clipPath><g clip-path="url(#cuff)">'+art+'</g>'+g(T,ink(cuff,outline,2.2));
    }else{
      if(working&&!back){
        // Keep the raised forearm above the shirt while the shoulder remains
        // just inside the diagonal sleeve. A horizontal crop cuts off the pen arm.
        const boundary=p.id==='Rongqiu'?'M0 294 H118 Q142 304 161 322 L188 243':
          p.id==='Motuan'?'M0 271 H192 Q202 290 218 298 L231 248':
          'M0 277 H208 Q224 281 237 292 L243 257';
        const reflect=d===1?tr(512,0)+sc(-1,1):'';
        const mask='<path transform="'+T+reflect+'" d="'+boundary+' H512 V540 H0 Z"/>';
        above+='<clipPath id="s'+(d+1)+'">'+mask+'</clipPath><g clip-path="url(#s'+(d+1)+')">'+art+'</g>'+writing;
      }else{
        below+=art;
        if(!working&&!idle&&d*cos(a-.17)>0){
          const line=s.y+(p.id==='Rongqiu'?24:14);
          above+='<clipPath id="s'+(d+1)+'"><rect y="'+line+'" width="512" height="200"/></clipPath><g clip-path="url(#s'+(d+1)+')">'+art+'</g>';
        }
      }
    }
  }
  return {below,above,behind};
}
function body(p,pose,side,back,a,bounce){
  const T=transform(pose);
  let art=side?p.right:(back?p.backArt:p.frontArt)(bounce,a);
  if(p.id==='Rongqiu'){
    if(side){
      // The far lower ear is visible underneath the near three in profile.
      art=g(around(218,182,2*bounce*sin(a-.27)),shape('M219 161 Q160 163 122 218 C104 248 144 262 164 236 Q187 197 221 193Z','#995dae')+
        shape('M205 179 Q132 204 136 233 Q157 239 173 212Z','#f38d9d',1.8))+art;
    }
    if(back||side){
      const tail=shape('M-19 21 Q-36 18 -30 0 Q-34 -14 -18 -20 Q-16 -34 -3 -29 Q7 -37 17 -24 Q33 -25 29 -8 Q40 1 29 12 Q32 22 19 23 Q7 38 -4 29 Q-19 34 -19 21Z',p.skin)+
        ink('M-23 6 Q-18 21 -5 19 M3 -20 Q12 -21 16 -13','#d39ae2',2.3);
      const part=g(tr(side?164:257,(side?364:371)+bounce*sin(2*a))+rot(bounce*2*sin(a)),tail);
      art=side?part+art:art+part;
    }
  }
  return g(T,art);
}
function poseFor(clip,t,side,back,q,pad){
  const {a,y,roll,sway}=torso(t);
  const walk=['Right','Front','Back'].includes(clip)||clip.startsWith('Carry');
  if(walk)return {walk,x:side?254:254+(back?1:-1)*sway*.81,y:y*(clip.startsWith('Carry')?.82:1),
    angle:side?1.8+1.14*sin(2*a-.38):(back?1:-1)*roll*.9};
  if(pad)return {x:254-6*pad.write+3*pad.nod,y:2+6*pad.write+7*pad.nod,angle:-3.3*pad.write+2.2*pad.nod+sin(a)};
  if(side){
    const serve=clip==='Serve';
    return {x:254+(serve?22:14)*q.reach,y:1+(serve?7:12)*q.dip-4*q.spring,
      angle:1+(serve?8:5)*q.reach-2*q.spring,step:serve?pulse(t,.03,.39,.99):0};
  }
  return {x:254+2.3*sin(a),y:-2*cos(a),angle:.87*sin(a-.25)};
}
async function render(p,clip,t,icon){
  const side=['Right','Pickup','Serve','CarryRight'].includes(clip);
  const back=clip==='Back'||clip==='CarryBack';
  const tray=clip==='Pickup'||clip==='Serve'||clip==='Hold'||clip.startsWith('Carry');
  const q=trayPose(clip,t),pad=clip==='Order'?stationery(p,t):null;
  const pose=poseFor(clip,t,side,back,q,pad),a=t*PI*2;
  const bounce=pose.walk?1.9:1.1;
  let feet='';
  for(const d of [1,-1]){
    const limb=leg(p,d,t,pose,side,back);
    feet+=side&&d===1?farLayer(limb):limb;
  }
  if(p.id==='Rongqiu'){
    const hip=side?'M179 354 Q164 389 202 405 Q231 417 295 408 Q339 404 331 356Z':
      'M158 350 Q144 411 225 414 H285 Q368 411 352 350Z';
    feet=g(transform(pose),shape(hip,p.skin))+feet+g(transform(pose),
      paint(side?'M186 348 H320 V390 Q266 420 191 390Z':'M176 355 H335 L320 401 Q258 423 183 401Z',p.skin));
  }
  const {below,above,behind}=placeArms(p,pose,t,side,back,q,pad,clip);
  const core=body(p,pose,side,back,a,bounce);
  const plate=tray?g(tr(q.x-80,q.y-80),p.tray):'';
  const {x,y,size}=q.food;
  const dish=tray&&icon&&size>0?g(tr(x-size/2,y-size/2),image(icon,size,size)):'';
  const parts=behind+feet+trailing(p,pose,side,back,a)+below+(back?plate+dish:'')+core+above+
    (back?'':plate+dish)+(pad?pad.art:'');
  return sharp(svg(parts),{density:144}).resize(512).png().toBuffer();
}
module.exports={ids,clips,prepare,render};
