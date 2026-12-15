import {servingTray} from './ServingTray.mjs';
import {restingArm,portrait} from './RestingArms.mjs';
// Run from Game/CosmicKitchen. Author landmarks in 200-unit, Y-down art space.
// Bake joint targets to ordinary Spine 3.8 local timelines (no runtime IK).
import fs from 'node:fs';
import {createRequire} from 'node:module';
import {execFileSync} from 'node:child_process';
const require=createRequire(import.meta.url);
const sharp=require(process.env.SHARP_PATH || 'sharp');
const art='Assets/Art/Resources/', out=art+'KitchenRigs/';
fs.mkdirSync(out,{recursive:true});
const skins=['Luma','Yan','Jinjin','Bobo','AuntGu'];
// Jaw contour, left and right shoulder-to-hem seams, grips, foot split, crown seam.
const layouts={
Guest:[
 ['0 99 59 99 80 108 112 126 140 101 200 100',[66,109,56,133,51,159],[136,109,145,131,151,157],[47,145,153,145],164,101, [80,53,105,59,131,49]],
 ['0 110 78 99 92 102 101 107 115 99 126 98 200 111',[91,105,81,138,68,157],[112,105,119,129,123,155],[75,130,129,145],165,98],
 ['0 101 91 100 103 99 200 100',[89,108,84,126,78,148],[100,108,106,126,115,148],[71,136,117,136],171,95],
 ['0 90 68 91 101 104 130 91 200 90',[75,100,68,133,66,158],[127,99,130,134,133,156],[59,146,146,145],160,102],
 ['0 101 51 97 77 99 88 101 102 99 112 102 130 98 146 98 200 102',[72,109,61,137,54,154],[128,109,140,137,147,154],[53,145,147,145],154,96]
],
Waiter:[
 ['0 91 94 91 106 91 200 91',[90,103,83,123,69,155],[112,103,118,123,133,155],[68,142,132,142],155,101],
 ['0 89 79 97 102 114 121 96 200 89',[81,111,77,130,69,148],[118,111,123,130,133,148],[58,136,142,136],148,99],
 ['0 98 64 96 87 104 103 112 128 99 200 94',[70,105,62,123,54,159],[130,105,138,123,146,159],[49,140,150,140],160,99],
 ['0 90 83 89 100 94 117 89 200 90',[83,98,80,110,68,149],[118,98,121,110,134,149],[56,139,143,138],155,98],
 ['0 98 70 87 85 90 101 95 112 90 129 87 200 98',[82,105,72,117,61,120,49,118,43,104,41,89],[119,105,128,117,139,120,152,118,158,104,160,89],[53,92,148,92],171,100]
],
Chef:[
 ['0 99 67 96 84 108 101 109 120 106 134 96 200 98',[72,104,72,119,61,148],[128,104,129,119,136,148],[54,135,146,135],163,99,[68,55,90,60,110,60,131,54]],
 ['0 99 89 91 96 92 104 92 111 91 200 99',[90,105,84,120,63,150],[110,105,117,120,138,150],[60,137,140,137],157,99,[109,57,133,61,153,50]],
 ['0 97 92 88 100 96 108 88 200 97',[92,105,85,121,64,151],[108,105,115,121,136,151],[62,139,138,139],143,100,[77,46,96,50,113,54,141,50]],
]}


// Seated silhouettes in the bar painting. Coordinates at 1000 px wide.
const rear=[
 [117,306,'0 184 62 187 89 176 141 176 170 188 217 184', [57,195,46,221,32,235],[176,195,188,221,203,235],[32,197,202,197]],
 [315,308,'218 183 277 177 305 198 326 198 354 177 413 184',[291,196,285,211,256,233],[338,196,346,211,376,233],[250,197,378,197]],
 [497,305,'414 178 476 171 497 178 519 170 582 177',[476,190,465,213,448,231],[519,190,529,213,548,231],[439,196,556,196]],
 [683,306,'584 164 633 157 683 148 730 157 780 164',[640,190,631,218,602,244],[725,190,733,218,761,244],[604,196,761,196]],
 [883,307,'781 191 819 182 862 193 886 195 909 191 947 182 999 191',[820,194,810,211,795,224],[945,194,956,211,968,224],[804,199,962,199]]
];
const props={
 Heart:[26,24,13,12,'<path fill="#ff4778" d="M13 22C-9 9 6 -4 13 6C20 -4 35 9 13 22Z"/><path stroke="#fff4eb" d="M6 9L8 7"/>'],
 Fume:[25,25,12,12,'<path stroke="#fff3da" stroke-width="5" fill="none" d="M4 9Q10 10 9 3M16 3Q15 10 22 9M22 16Q15 15 16 22M9 22Q10 15 4 16"/><path stroke="#ef344f" stroke-width="3" fill="none" d="M4 9Q10 10 9 3M16 3Q15 10 22 9M22 16Q15 15 16 22M9 22Q10 15 4 16"/>'],
 Steam:[25,29,12,14,'<path d="M7 26C18 16 -2 14 9 4M16 22C27 12 9 12 20 3" stroke="#fffde6" opacity=".85" stroke-width="3" fill="none"/>'],
 Spoon:[40,16,34,8,'<path d="M10 8H35" stroke="#15304a" stroke-width="6"/><path d="M10 8H35" stroke="#d1fcff" stroke-width="3"/><ellipse cx="10" cy="8" rx="8" ry="5" fill="#92dbea"/><ellipse cx="10" cy="6" rx="5" ry="2" fill="#ffab25" stroke="none"/>'],
 Pad:[36,41,7,34,'<rect x="2" y="5" width="32" height="34" rx="4" fill="#eba03d"/><path d="M6 8H30V35H6Z" fill="#fff8d8"/><rect x="12" y="2" width="12" height="8" rx="2" fill="#5de4c5"/><path d="M10 16H26M10 22H24M10 28H19"/>'],
 Pen:[30,12,21,6,'<path d="M2 6L9 3H27V9H9Z" fill="#ffbd35"/><path d="M9 3V9"/>'],
 Tray:[84,18,47,15,servingTray],
 Pan:[105,31,94,8,'<path d="M62 16L99 4L102 10L65 23Z" fill="#9f5337"/><path d="M2 10Q9 32 36 29Q63 30 71 10Z" fill="#39476e"/><ellipse cx="36" cy="10" rx="34" ry="6" fill="#192037"/><path d="M9 17Q21 27 36 25" stroke="#92cce0" fill="none"/>'],
 Spatula:[49,18,7,8,'<rect x="2" y="5" width="36" height="6" rx="3" fill="#ffac49"/><path d="M31 6L45 2V16H31Z" fill="#c5eff7"/>'],
 Board:[104,12,52,6,'<rect x="2" y="2" width="100" height="8" rx="4" fill="#ffb45c"/>'],
 Food:[34,18,17,9,'<path d="M2 14L5 5L13 9L18 3L23 11L31 6V15Z" fill="#9ade47"/><circle cx="13" cy="10" r="5" fill="#ff6234"/><circle cx="24" cy="11" r="4" fill="#ffd938"/>']
};
const svg=(w,h,body,scale)=>Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="'+Math.round(w*scale)+'" height="'+Math.round(h*scale)+'" viewBox="0 0 '+w+' '+h+'">'+body+'</svg>');
const round=x=>Math.round(x*10000)/10000;
const pairs=a=>a.join(' ');
// --guests refreshes the diner artwork without regenerating staff or animation keys.
const guestsOnly=process.argv.includes('--guests');
const previous=guestsOnly?JSON.parse(fs.readFileSync(out+'Cast.json')).rigs:null;
const rigs=[];
for(const role of ['Guest','Waiter','Chef','Bar'])for(let i=0;i<(role==='Chef'?3:5);i++){
 const id=role+skins[i],dir='Assets/KitchenRigs/'+id+'/';
 const diner=role==='Guest'||role==='Bar';
 if(guestsOnly&&!diner){rigs.push(previous.find(r=>r.id===id));continue;}
 fs.mkdirSync(dir,{recursive:true});
 const regions=[];
 if(!process.argv.includes('--pack')){
 const back=role==='Bar',chef=role==='Chef',server=role==='Waiter';
 const [cx,base,jaw,L,R,hands,hem,split,crown]=back?rear[i]:[100,188,...layouts[role][i]];
 const left=back?[0,218,414,583,781][i]:0,right=back?[218,414,583,781,1000][i]:200;
 const height=back?334:200,unit=back?2:2.56;
 const src=back?art+'BarGuests.png':art+'Restaurant/'+(server||chef?'Staff/':'Guests/')+role+'_'+skins[i]+'/South.png';
 const raw=await sharp(src).resize(back?2000:512).ensureAlpha().png().toBuffer();
 // Keep the authored 200-unit skeleton and crop bounds. Rasterize the high
 // contrast face, crown and front torso against the original art at 2x.
 // The rear painting is sampled directly from its native 2172px source.
 const detail=diner?await sharp(src).resize({width:back?4000:1024,kernel:'lanczos3'})
   .sharpen({sigma:1.45,m1:.22,m2:1.6,x1:4,y2:13,y3:10})
   .ensureAlpha().raw().toBuffer({resolveWithObject:true}):null;
 const detailed=name=>diner&&(name==='head'||name==='crown'||!back&&name==='body');
 const bones=[],slots=[],attachments={},animations={},at={};
 function bone(name,parent,x,y){
   at[name]=[x,y]; const [px,py]=at[parent]||[x,y];
   bones.push({name,parent,x:round(x-px),y:round(py-y)});
 }
 bone('root',undefined,cx,base);
 bone('body','root',cx,base-(back?54:36));
 bone('head','body',cx,Number(jaw.split(' ')[3]));
 
 const end='H'+left+'Z';
 const neck='M'+jaw+'V0H'+left+'Z';
 const arms=[L,R].map((a,k)=>{
   if(server&&i===4)return 'M'+pairs(a)+'V81L'+(k?138:62)+' 84Z';
   const top=back?184:Math.max(93,a[1]-6);
   return 'M'+pairs(a)+'H'+(k?right:left)+'V'+top+'H'+(a[0]+(k?9:-9))+'Z';
 });
 const neckline='M'+jaw+'V'+height+end;
 async function part(name,image,x,y,w,h){
   const input=await image.png().toBuffer();
   if(!guestsOnly||detailed(name))fs.writeFileSync(dir+name+'.png',input);

   slots.push({name,bone:name,attachment:name});
   attachments[name]={[name]:{x:round(x-at[name][0]),y:round(at[name][1]-y),width:round(w),height:round(h)}};
 }
 async function cut(name,path,holes=[],margin=1.4){
   const maskAt=scale=>svg(back?1000:200,height,'<g fill="white" stroke="white" stroke-width="'+(margin*2)+'"><path d="'+path+'"/></g>'+holes.map(d=>'<path fill="black" stroke="black" stroke-width="0.6" d="'+d+'"/>').join(''),scale);
   const mask=maskAt(unit);
   const alpha=await sharp(mask).flatten({background:'black'}).greyscale().raw().toBuffer();
   const {data,info}=await sharp(raw).raw().toBuffer({resolveWithObject:true});
   let x0=info.width,x1=0,y0=info.height,y1=0;
   for(let p=0;p<alpha.length;p++){
     const x=p%info.width,y=Math.floor(p/info.width);
     if(x<left*unit||x>=right*unit){data[p*4+3]=0;continue;}
     if(!(data[p*4+3]=Math.round(data[p*4+3]*alpha[p]/255)))continue;
     x0=Math.min(x0,x);y0=Math.min(y0,y);x1=Math.max(x1,x);y1=Math.max(y1,y);
   }
   // Remove disconnected edge slivers from the neighboring silhouette.
   if(!name.startsWith('foot')||chef&&i===2){
     const seen=new Uint8Array(info.width*info.height), queue=new Int32Array(seen.length);
     let largest=0,keep=[];
     for(let n=0;n<seen.length;n++){
       if(seen[n]||data[n*4+3]<12)continue;
       let count=1;queue[0]=n;seen[n]=1;
       for(let j=0;j<count;j++){
         const p=queue[j];
         for(const q of [p-1,p+1,p-info.width,p+info.width]){
           if(!seen[q]&&data[q*4+3]>=12){seen[q]=1;queue[count++]=q;}
         }
       }
       if(count>largest){largest=count;keep=queue.slice(0,count);}
     }
     seen.fill(0);for(const p of keep)seen[p]=1;
     for(let n=0;n<seen.length;n++)if(!seen[n])data[n*4+3]=0;
   }
   let solid=0;
   for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++)if(data[(y*info.width+x)*4+3]>90)solid++;
   if(solid<70)throw Error('Empty layer '+id+'/'+name);
   const width=x1-x0+1,heightPx=y1-y0+1;
   let image=sharp(data,{raw:info}).extract({left:x0,top:y0,width,height:heightPx});
   if(detailed(name)){
     // Re-evaluate the vector seams at subpixel positions. Reuse the original
     // connected-component test to exclude adjacent diners from each crop.
     const crop={left:2*x0,top:2*y0,width:2*width,height:2*heightPx};
     const coverage=await sharp(maskAt(2*unit)).extract(crop).flatten({background:'black'}).greyscale().raw().toBuffer();
     const rgba=await sharp(detail.data,{raw:detail.info}).extract(crop).raw().toBuffer();
     for(let y=0,p=0;y<crop.height;y++)for(let x=0;x<crop.width;x++,p++){
       const keep=data[4*((y0+(y>>1))*info.width+x0+(x>>1))+3];
       let opacity=keep?coverage[p]:0;
       if(name==='body'){
         // Continue the original fabric under the sleeve cut. Without this
         // overlap, rotating a sleeve exposes the background at the armpit.
         const inner=p+(x<crop.width/2?1:-1)*Math.round(unit*12);
         opacity=Math.max(opacity,coverage[inner]);
       }
       rgba[4*p+3]=Math.round(rgba[4*p+3]*opacity/255);
     }
     image=sharp(rgba,{raw:{width:crop.width,height:crop.height,channels:4}});
   }
   await part(name,image,(x0+width/2)/unit,(y0+heightPx/2)/unit,width/unit,heightPx/unit);
 }

 if(!back)for(const k of [0,1]){
   const x=k?split:0,foot='foot'+k;
   bone(foot,'root',split+(k?1:-1)*14,hem);
   await cut(foot,'M'+x+' '+(hem+2)+'H'+(k?right:split)+'V200H'+x+'Z',[],0);
 }
 const cap=crown?'M'+pairs(crown)+'V0H'+crown[0]+'Z':null;
 const lower=back?neckline:neckline.replace('V200','V'+(hem+3));
 await cut('body',lower,arms,back?4:2);
 await cut('head',neck,cap?[cap]:[],1);
 if(cap){
   bone('crown','head',crown[2],crown[3]);await cut('crown',cap,[],1.5);
 }
 const tools=chef?['Board','Pan','Food','Spatula','Tray','Steam']:server?['Tray','Pad','Pen']:back?[]:['Spoon','Heart','Fume'];
 const restArt=[0,1].map(k=>restingArm(id,k));
 const relaxedHands=chef&&i===0;
 const elbow=k=>!back&&i!==4&&!(role==='Guest'&&i===1&&!k);
 for(const k of [0,1]){
   const a=k?R:L;
   const shoulder=a[0]+(k?1:-1)*(chef?[7,1,0][i]:server?[1,0,4,3,0][i]:back?0:[3,0,0,4,0][i]);
   bone('arm'+k,'body',shoulder,a[1]);
   const hx=hands[2*k],hy=hands[2*k+1];
   if(elbow(k)){
     const ex=(hx+shoulder)/2,ey=(hy+a[1])/2;
     bone('elbow'+k,'arm'+k,ex,ey);
     const slope=(hx-shoulder)/(hy-a[1]);
     const radius=(chef?[8,2.8,2.4]:server?[4,3.5,8,5]:[6,2.4,2,8])[i];
     // Joint underlays sit behind the painted sleeves at extreme bends.
     const color=(chef?['#ed5528','#d991d5','#30cdde']:server?['#ed7362','#bad73a','#a76dba','#527de2']:['#e43c45','#b39ddf','#f388a4','#f3ac1b'])[i];
     for(const isShoulder of [true,false]){
       const n=(isShoulder?'socket':'hinge')+k;
       const x=isShoulder?shoulder:ex,y=isShoulder?a[1]:ey;
       const r=isShoulder?radius*1.07:radius;
       bone(n,(isShoulder?'arm':'elbow')+k,x,y);
       const d=2*r+2;
       const disk=svg(d,d,'<circle cx="'+d/2+'" cy="'+d/2+'" r="'+(r-.45)+'" fill="'+color+'" stroke="#271b33" stroke-width="1"/>',unit);
       await part(n,sharp(disk),x,y,d,d);
     }
     const edge=dir=>{
       const points=[];
       for(let j=-12;j<=12;j++){
         const a=Math.PI*j/24,u=radius*Math.sin(a),v=dir*radius*.52*Math.cos(a);
         points.push(ex+u+v*slope,ey-u*slope+v);
       }
       return 'M0 '+(ey+ex*slope-dir*6)+'L'+pairs(points)+'L200 '+(ey+(ex-200)*slope-dir*6);
     };
     await cut('arm'+k,arms[k],[neck,edge(1)+'V200H0Z'],1);
     const forearm=relaxedHands?'gripHand'+k:'elbow'+k;
     if(relaxedHands)bone(forearm,'elbow'+k,ex,ey);
     await cut(forearm,arms[k],[neck,edge(-1)+'V0H0Z'],1);
     if(relaxedHands){
       // Side view, thumb towards the apron. Leave the upper edge open at the sleeve.
       const n='restHand'+k;
       bone(n,'elbow'+k,ex,ey);
       const hand=svg(24,34,`
         <g transform="${k?'translate(24 0) scale(-1 1)':''}">
           <path d="M${k?11:9} 4 Q4.5 11 3.5 17 C2 22 3 28 5.5 30.5 Q8 33 10 30
             Q12 30 12.5 27 L12.6 23 Q15 25 16 22 Q17 20 15 15 Q16 11 ${k?23:22} 8"
             fill="#ff6029" stroke="#29152a" stroke-width="1.25" stroke-linejoin="round" stroke-linecap="round"/>
           <path d="M4.3 20 Q4 29 9 30.5 Q6 31.5 4.7 27 Q3.5 24 4.3 20" fill="#dc3e20"/>
           <path d="M12.6 23 Q11.5 21 12 19 M10 30 Q8.6 28 8.8 25.7"
             stroke="#682626" stroke-width=".85" stroke-linecap="round" fill="none"/>
         </g>`,unit);
       await part(n,sharp(hand),ex+(k?3:-3),ey+11,24,34);
     }
   }else await cut('arm'+k,arms[k],[neck],back?2:1);
   if(restArt[k]){
     const n='restHand'+k;
     bone(n,'body',shoulder,a[1]);
     const {data,info}=await sharp(svg(200,200,restArt[k],unit)).trim({threshold:1}).png().toBuffer({resolveWithObject:true});
     await part(n,sharp(data),(info.width/2-info.trimOffsetLeft)/unit,(info.height/2-info.trimOffsetTop)/unit,info.width/unit,info.height/unit);
   }
   bone('palm'+k,(elbow(k)?'elbow':'arm')+k,hx,hy);
 }
 for(const tool of tools){
   const [w,h,x,y,d]=props[tool];
   const parent=({Tray:'palm0',Pad:'palm0',Pen:'palm1',Spoon:'palm1',Pan:'palm1',Spatula:'palm0'})[tool]||'root';
   const [px,py]=at[parent];
   bone(tool,parent,px,py);
   const scale=back?1.65:1;
   await part(tool,sharp(svg(w,h,'<g stroke="#20172b" stroke-width="2.4" stroke-linejoin="round" stroke-linecap="round">'+d+'</g>',unit*scale)),px+(w/2-x)*scale,py+(h/2-y)*scale,w*scale,h*scale);
 }
 // Rear diners face away from us. The near silhouette occludes both arms.
 if(back)slots.sort((a,b)=>Number(!a.name.startsWith('arm'))-Number(!b.name.startsWith('arm')));
 // Smooth periodic poses sampled to linear keys. Hands solve in world space,
 // so the supporting palm compensates for body bob and roll.
 function clip(name,duration,visible=[],count=24){
   const b={};animations[name]={bones:b};
   const key=(bone,kind,time,v)=>((b[bone]??={})[kind]??=[]).push({time,...v});
   // Hide the whole work arm, including hinge covers, but keep the tray arm active.
   const relaxed=k=>restArt[k]&&(name==='Idle'||(name==='Hold'&&k===1));
   if(restArt[0])for(const k of [0,1]){
     const show=Number(relaxed(k));
     key('restHand'+k,'scale',0,{x:show,y:show});
     if(show)key('arm'+k,'scale',0,{x:0,y:0});
   }
   if(relaxedHands)for(const k of [0,1]){
     const idle=Number(name==='Idle');
     for(const cover of ['socket','hinge'])key(cover+k,'scale',0,{x:1-idle,y:1-idle});
     key('restHand'+k,'scale',0,{x:idle,y:idle});
     key('gripHand'+k,'scale',0,{x:1-idle,y:1-idle});
   }
   for(const t of tools)key(t,'scale',0,{x:+visible.includes(t),y:+visible.includes(t)});
   for(let j=0;j<=count;j++){
     const t=j/count,time=round(t*duration),a=t*Math.PI*2,s=Math.sin(a),c=Math.cos(a);
     const bell=(u,w)=>Math.pow(Math.max(0,1-((t-u)/w)**2),2);
     const rot=(n,r)=>key(n,'rotate',time,{angle:round(-r)});
     const move=(n,x,y)=>key(n,'translate',time,{x:round(x),y:round(-y)});
     const scale=(n,x)=>key(n,'scale',time,{x:round(x),y:round(x)});
     const walk=name==='Walk'||name==='Carry',reach=bell(.58,.42);
     const bite=bell(.45,.36),strike=bell(.56,.19);
     const wind=name==='Toss'?bell(.20,.19):0;
     const snap=name==='Toss'?bell(.375,.16):0;
     const catchPan=name==='Toss'?bell(.75,.16):0;
     // Two strokes per phrase: a quick scrape followed by a stronger lift and catch.
     const cooking=name==='Stir';
     const drive=cooking?.72*bell(.18,.085)+bell(.665,.10):0;
     const raise=cooking?.56*bell(.09,.09)+bell(.54,.13)+.42*bell(.805,.115):0;
     const stir=cooking?Math.sin(2*a-.65)*.72+drive*.42-raise*.28:0;
     let dx=0,dy=-1.35*s,roll=1.25*s,nod=1.8*Math.sin(a-.85),swing=[-3*s,3*s];
     const resting=name==='Idle'||name==='Hold';
     let breath=0,settle=0;
     if(resting){
       // Two unequal breaths. The inhale peaks early, then the shoulders
       // descend slowly and pause before the next breath.
       const peak=.17+.012*((i+role.length)%4);
       const breathe=u=>{
         const p=(u+1)%1;
         const q=p<.48?p:p-.48;
         const rise=q<peak?q/peak:Math.max(0,1-(q-peak)/.265);
         return rise*rise*(3-2*rise)*(p<.48?1:.77);
       };
       breath=breathe(t);
       settle=breathe(t-.035);
       const side=i%2?-1:1;
       const glance=bell(.69+.025*i,.16);
       const effort=back?.72:chef?[.86,.7,.76][i]:server?.72:.82;
       const expansion=name==='Hold'?0:effort*breath*(back?.012:.018);
       // Expand about the waist, never translate the feet or seat.
       const waist=back?base:hem;
       dx=side*.32*glance;
       dy=-(waist-at.body[1])*expansion-(back?0:effort*breath*.62);
       roll=side*(.38*glance-.12*breath);
       nod=-roll*.85+side*(.55*settle-.24*breath+1.1*glance);
       scale('body',1+expansion);
       scale('head',1/(1+expansion));
       move('head',side*.28*glance,-.32*settle);
       // Relax the outstretched art pose, leaving room for skirts and broad torsos.
       const rest=back?[14,44,49,13,23][i]:chef?[11,17,21][i]:server?[9,7,5,10,0][i]:[2,5,8,3,2][i];
       swing=[-rest-roll+.68*settle,rest*.91-roll-.54*breathe(t-.055)];
     }
     if(walk){
       dx=2*s;dy=-3.6*s*s;roll=3*c;nod=-3.1*Math.cos(a-.55)+1.7*Math.sin(2*a-.7);
       swing=[19*Math.cos(a-.3),-19*Math.cos(a-.3)];
     }
     if(name==='Call'){swing[1]=back?-48-12*Math.sin(a*2):-97-13*Math.sin(a*2);nod=-5*c;roll=-2-2*s;}
     if(name==='Eat'){nod=6*bell(.51,.31)-3*bell(.8,.18);dy+=5*bite+1.6*bell(.76,.09);roll+=2*bite;dx+=2*bite;}
     if(name==='Impatient'||name==='Angry'){roll=3*s;nod=6*Math.sin(2*a);swing=back?[8*s,-8*s]:[-12,-16+24*c];dy+=3*c;}
     if(name==='Angry'){dy-=6*bell(.28,.23);roll+=7*bell(.55,.23);swing=[28*reach,-55*reach];}
     if(name==='Happy'){dy=-10*bell(.45,.4);swing=[59*reach,-59*reach];nod=-7*reach;}
     if(name==='Sit'){dy=6*bell(.7,.29);nod=5*bell(.6,.35);roll=0;}
     if(name==='Order'){nod=6+5*Math.sin(2*a);roll=-5;dy=3;}
     if(name==='Pickup'||name==='Serve'){dx=-6*reach;dy=6*reach;roll=-9*reach;nod=7*reach;}
     if(name==='Chop'){roll=3*strike-2*c;dy=4*strike;nod=6*strike;}
     if(cooking){
       const follow=.72*bell(.21,.10)+bell(.70,.11);
       const strength=[1,.82,.9][i];
       dx=2.6*stir-1.4*raise;
       dy=(7*drive-6*raise)*strength;
       roll=1.8*stir-2.2*raise;
       nod=5.2*follow-3.2*raise-roll*.6;
       move('head',-1.2*stir,(3.2*follow-1.8*raise)*strength);
       if(cap)move('crown',0,2.1*follow-2.6*bell(.77,.08));
     }
     if(name==='Toss'){dx=3*wind-4*snap;dy=4*wind-6*snap+3*catchPan;roll=3*wind-5*snap+2*catchPan;nod=4*wind-7*bell(.46,.20)+4*catchPan;}
     if(name==='Plate'||name==='Present'){dy=name==='Present'?-3*reach:4*reach;nod=name==='Present'?-3*reach:5*reach;roll=-1.5*reach;}
     move('body',dx,dy);rot('body',roll);rot('head',nod);
     if(cap)rot('crown',resting?.48*(settle-breath)-.18*nod:-nod*.5+3*Math.sin(a-1.2));
     for(const k of [0,1]){
       const dir=k?-1:1;
       if(!back){
         const lift=walk?Math.max(0,dir*s):0;
         move('foot'+k,walk?dir*7*c:0,-9*lift+(name==='Happy'?dy:Math.min(0,dy+2)));
         rot('foot'+k,walk?dir*9*s-6*lift*c:0);
       }
       if(back&&resting)move('arm'+k,dir*[1,11,8,2,8][i],-[0,12,10,0,4][i]);
       if(relaxed(k))rot('restHand'+k,-roll+dir*.65*settle);
       rot('arm'+k,swing[k]);
       if(elbow(k))rot('elbow'+k,dir*(resting?1.2+.6*settle:walk?10+8*dir*Math.sin(a-.4):name==='Call'&&k?-29:4+2*c));
     }
     function grip(k,x,y,prop,angle=0){
       const arm='arm'+k,[ax,ay]=at[arm],[bx,by]=at.body;
       const r=roll*Math.PI/180,ux=x-bx-dx,uy=y-by-dy;
       const vx=ux*Math.cos(r)+uy*Math.sin(r)+bx-ax,vy=uy*Math.cos(r)-ux*Math.sin(r)+by-ay;
       const hx=hands[k*2]-ax,hy=hands[k*2+1]-ay;
       const theta=(Math.atan2(vy,vx)-Math.atan2(hy,hx))*180/Math.PI;
       const ratio=Math.hypot(vx,vy)/Math.hypot(hx,hy);
       const bend=elbow(k)?(k?-1:1)*Math.acos(Math.max(.64,Math.min(1,ratio))):0;
       const half=bend*180/Math.PI;
       const stretch=Math.max(.76,Math.min(1.2,ratio/Math.cos(bend)));
       b[arm].rotate.pop();rot(arm,theta+half);scale(arm,stretch);
       if(elbow(k)){
         b['elbow'+k].rotate.pop();rot('elbow'+k,-2*half);
       }
       rot('palm'+k,half-theta-roll);scale('palm'+k,1/stretch);
       if(prop){
         rot(prop,angle);
         // Compensate at the grip for the limited reach of short arms.
         if(prop==='Tray'||prop==='Pan'||prop==='Spatula'||prop==='Spoon'){
           const len=stretch*Math.cos(bend)/ratio;
           move(prop,(chef&&prop==='Tray'?25:0)+(x-bx-dx-(ax-bx)*Math.cos(r)+(ay-by)*Math.sin(r))*(1-len),
                     (y-by-dy-(ax-bx)*Math.sin(r)-(ay-by)*Math.cos(r))*(1-len));
         }
       }
     }
     if(name==='Eat'){
       if(back){b.arm1.rotate.pop();rot('arm1',-28*bite+4*s);}
       else{
         const mouth=[94,89,77,84,87][i];
         const gripX=[128,121,121,117,124][i];
         grip(1,130-(130-gripX)*bite,136-(136-mouth-23)*bite,'Spoon',-26+70*bite);
       }
     }
     if(name==='Happy'||name==='Angry'||name==='Impatient'&&!back){
       const effect=name==='Happy'?'Heart':'Fume';
       move(effect,48+3*s,-136-(name==='Happy'?24*t:4*c));
       rot(effect,10*s);
     }
     if(name==='Plate'||name==='Present'){
       move('Steam',3*s,-79+5*c-6*reach);
       rot('Steam',6*s);
     }
     if(name==='Order'){
       grip(0,80,136,'Pad',-9);
       grip(1,119+4*Math.sin(3*a),122+4*s,'Pen',-25);
     }
     if(visible.includes('Tray')){
       const lower=name==='Pickup'||name==='Serve'?reach:0;
       grip(0,chef?80:58-8*lower,chef?142-(name==='Present'?12:3)*reach:129+10*lower,'Tray');
       if(chef)grip(1,120,142-(name==='Present'?12:3)*reach);
     }
     if(name==='Chop'){
       grip(0,72+4*strike,122+7*strike,'Spatula',-16+32*strike);
       grip(1,132,137);move('Board',0,-41);move('Food',6,-51+2*strike);
     }
     if(name==='Stir'||name==='Toss'){
       // Art coordinates: the bowl centre is 58 units left of the grip.
       const px=145-3*stir+4*wind-7*snap+2*catchPan;
       const py=128+2*stir+4*wind-10*snap+4*catchPan-8*raise+3*drive;
       const angle=2*stir-6*wind+12*snap-4*catchPan+5*raise-3*drive;
       const rad=angle*Math.PI/180;
       const bowlX=px-58*Math.cos(rad), bowlY=py-58*Math.sin(rad);
       grip(1,px,py,'Pan',angle);
       // Draw the blade through the far side, scoop, then lift clear of the toss.
       const clear=name==='Toss'?bell(.51,.34):0;
       const hx=62+11*stir-3*clear, hy=119-3*stir-5*clear-12*raise+7*drive;
       const tipY=bowlY+(cooking?4*Math.cos(2*a)+3*drive:0)-16*clear;
       const tilt=Math.asin(Math.max(-.88,Math.min(.88,(tipY-hy)/33)))*180/Math.PI;
       grip(0,hx,hy,'Spatula',tilt);
       // Free flight starts at the raised lip and ends at the catch position.
       const u=Math.max(0,Math.min(1,(t-.375)/.375));
       const fly=name==='Toss'?4*u*(1-u):0;
       const airborne=fly>0;
       const fx=airborne?81.27+7.87*u-15*fly:bowlX+6*stir;
       const fy=airborne?106+30*u-25*fly:bowlY;
       move('Food',fx-cx,fy-base-3);
       rot('Food',angle+11*stir+fly*(72*u-40));

     }
   }
   // Keep constant timelines compact. Avoid a turn through 360 degrees at atan2's branch cut.
   for(const tracks of Object.values(b))for(const [kind,keys] of Object.entries(tracks)){
     if(kind==='rotate')for(let k=1;k<keys.length;k++){
       while(keys[k].angle-keys[k-1].angle>180)keys[k].angle-=360;
       while(keys[k].angle-keys[k-1].angle< -180)keys[k].angle+=360;
     }
     if(keys.every(v=>Object.keys(v).every(k=>k==='time'||v[k]===keys[0][k])))keys.length=1;
   }
 }
 clip('Idle',6,[],48);
 if(!back&&!chef)clip('Walk',.524);
 if(chef){
   clip('Chop',.55,['Board','Food','Spatula']);clip('Stir',1.6,['Pan','Food','Spatula'],64);
   clip('Toss',1.25,['Pan','Food','Spatula']);clip('Plate',.73,['Tray','Steam']);clip('Present',.72,['Tray','Steam']);
 }else if(server){
   clip('Order',.45,['Pad','Pen']);clip('Pickup',.45,['Tray']);clip('Carry',.524,['Tray']);
   clip('Hold',6,['Tray'],48);clip('Serve',.45,['Tray']);
 }else{
   clip('Sit',.4);clip('Call',1.2);clip('Eat',1.75,back?[]:['Spoon']);clip('Impatient',1,back?[]:['Fume']);
   if(!back){clip('Happy',.55,['Heart']);clip('Angry',.55,['Fume']);}
 }
 if(!guestsOnly)fs.writeFileSync(dir+'source.json',JSON.stringify({skeleton:{spine:'3.8.99',images:'./'},bones,slots,skins:[{name:'default',attachments}],animations}));
 }
 if(!guestsOnly)execFileSync(process.execPath,['Tools/KitchenRig.mjs',id,'--model-only']);
 const model=JSON.parse(fs.readFileSync(dir+'model.rig.json'));
 const {bones}=model;
 if(role==="Chef"||role==="Waiter")await portrait(sharp,fs,dir,model,out+id+"Idle.png");
 for(const p of model.parts){
   const input=fs.readFileSync(dir+p.image+'.png');
   const {width,height}=await sharp(input).metadata();
   regions.push({name:p.name,input,width,height});
 }
 const index=n=>bones.findIndex(b=>b.name===n);
 const pad=role==='Bar'?3:4;
 let x=pad,y=pad,row=0;
 for(const region of regions.sort((a,b)=>b.height-a.height)){
   if(region.width>1016)throw Error('Attachment too wide '+id);
   if(x+region.width+pad>1024){x=pad;y+=row+2*pad;row=0}
   if(y+region.height+pad>1024)throw Error('atlas overflow '+id);
   region.left=x;region.top=y;x+=region.width+2*pad;row=Math.max(row,region.height);
 }
 await sharp({create:{width:1024,height:1024,channels:4,background:'#00000000'}})
   .composite(regions.map(({input,left,top})=>({input,left,top}))).png().toFile(out+id+'.png');
 rigs.push({id,bones:bones.map(b=>({parent:index(b.parent),x:b.x,y:b.y})),
   parts:model.parts.map(p=>{
     const r=regions.find(q=>q.name===p.name);
     return {joint:index(p.bone),x:p.x,y:p.y,w:p.width,h:p.height,u:r.left,v:r.top,sw:r.width,sh:r.height,tray:p.name==='Tray'};
   }),clips:model.clips.map(c=>({name:c.name,tracks:c.tracks.map(t=>({
     joint:index(t.bone),axis:['localPosition.x','localPosition.y','localEulerAngles.z','localScale.x','localScale.y'].indexOf(t.property),
     times:t.times,values:t.values.map(v=>round(t.property.startsWith('localPosition')?v*100:v))
   }))}))});
 console.log(id,model.parts.length,'slots',model.clips.length,'actions');
}
fs.writeFileSync(out+'Cast.json',JSON.stringify({rigs}));









