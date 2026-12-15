// Offline regression checks for the exact indexed tracks consumed by both players.
import fs from 'node:fs';
import assert from 'node:assert/strict';
const {rigs}=JSON.parse(fs.readFileSync(new URL('../Assets/Art/Resources/KitchenRigs/Cast.json',import.meta.url)));
const skins=['Luma','Yan','Jinjin','Bobo','AuntGu'];
const actions={
 Guest:'Idle Walk Sit Call Eat Impatient Happy Angry',
 Waiter:'Idle Walk Order Pickup Carry Hold Serve',
 Chef:'Idle Chop Stir Toss Plate Present',
 Bar:'Idle Sit Call Eat Impatient'
};
let total=0,slots=0,worstHeight=0,worstTilt=0;
assert.deepEqual(rigs.map(r=>r.id),Object.keys(actions).flatMap(r=>skins.slice(0,r==='Chef'?3:5).map(s=>r+s)));
for(const r of rigs){
 const role=Object.keys(actions).find(k=>r.id.startsWith(k));
 assert.deepEqual(r.clips.map(c=>c.name).sort(),actions[role].split(' ').sort());
 const model=JSON.parse(fs.readFileSync(new URL("../Assets/KitchenRigs/"+r.id+"/model.rig.json",import.meta.url)));
 const joint=name=>model.bones.findIndex(b=>b.name===name);
 if(role==="Guest"||role==="Bar"){
   // The desktop atlas and the imported sprite must cover the same area
   // without changing the authored height, pivot or timeline.
   for(const [i,part] of model.parts.entries()){
     if(!['head','crown','body'].includes(part.image))continue;
     const slot=r.parts[i],file=new URL('../Assets/KitchenRigs/'+r.id+'/'+part.image+'.png',import.meta.url);
     const png=fs.readFileSync(file),meta=fs.readFileSync(new URL(file.href+'.meta'),'utf8');
     const density=role==='Guest'||part.image==='head'?2:1;
     const px=density*(role==='Guest'?2.56:2);
     assert.equal(png.readUInt32BE(16),slot.sw,r.id+'/'+part.image);
     assert.equal(png.readUInt32BE(20),slot.sh,r.id+'/'+part.image);
     assert.equal(slot.sw,Math.round(slot.w*px),r.id+' width');
     assert.equal(slot.sh,Math.round(slot.h*px),r.id+' height');
     assert(meta.includes('spritePixelsToUnits: '+100*density)&&meta.includes('enableMipMap: 1')&&
       meta.includes('filterMode: 2'),r.id+' texture settings');
   }
 }
 if(role==="Bar"){
   const layer=name=>r.parts.findIndex(p=>p.joint===joint(name));
   assert.equal(joint("Spoon"),-1);
   for(const arm of ["arm0","arm1"])assert(layer(arm)>=0&&layer(arm)<layer("body"),r.id);
 }
 slots+=r.parts.length;
 r.bones.forEach((b,i)=>assert(i?b.parent>=0&&b.parent<i:b.parent===-1));
 for(const p of r.parts){
   assert(r.bones[p.joint]&&p.w>0&&p.h>0&&p.u>=0&&p.v>=0&&p.u+p.sw<=1024&&p.v+p.sh<=1024);
 }
 for(const clip of r.clips){
   const label=r.id+'/'+clip.name;
   total++;
   if(["ChefYan","ChefJinjin","WaiterLuma","WaiterYan","WaiterBobo"].includes(r.id)){
     for(const side of [0,1]){
       const idle=clip.name==="Idle"||(clip.name==="Hold"&&side===1);
       const visible=name=>clip.tracks.find(t=>t.joint===joint(name+side)&&t.axis===3)?.values??[1];
       assert(joint("restHand"+side)>=0&&visible("restHand").every(v=>v===Number(idle)),label+" resting arm "+side);
       assert(visible("arm").every(v=>idle?v===0:v>0),label+" work arm "+side);
     }
   }
   if(r.id==="ChefLuma")for(const side of [0,1]){
     for(const part of ["restHand","gripHand","socket","hinge"]){
       const idx=joint(part+side);
       const visible=(part==="restHand")===(clip.name==="Idle");
       const track=clip.tracks.find(tr=>tr.joint===idx&&tr.axis===3);
       assert(track&&track.values.every(v=>v===Number(visible)),label+" hand layers "+part+side);
     }
   }
   for(const tr of clip.tracks){
     const v=tr.values;
     assert(r.bones[tr.joint]&&tr.axis>=0&&tr.axis<=4&&v.length===tr.times.length);
     assert(v.every(Number.isFinite)&&tr.times[0]===0);
     assert(tr.times.every((t,i)=>!i||t>tr.times[i-1]));
     if(tr.axis===2)assert(v.every((x,i)=>!i||Math.abs(x-v[i-1])<75),label+' angular discontinuity');
     if(!['Happy','Angry','Sit','Order','Pickup','Serve'].includes(clip.name))
       assert(Math.abs(v.at(-1)-v[0])<.001,label+' loop seam');
     if(tr.axis===3)assert.deepEqual(v,clip.tracks.find(t=>t.joint===tr.joint&&t.axis===4).values);
   }
   const cooking=['Stir','Toss'].includes(clip.name);
   const resting=clip.name==='Idle'||clip.name==='Hold';
   if(!resting&&!cooking&&!['Carry','Hold','Pickup','Serve','Plate','Present'].includes(clip.name))continue;
   for(let n=0;n<=96;n++){
     const local=r.bones.map(b=>[b.x,b.y,0,1,1]);
     for(const tr of clip.tracks){
       const v=tr.values,time=tr.times.at(-1)*(n/96);
       const j=tr.times.findIndex(t=>t>=time);
       local[tr.joint][tr.axis]=j===0?v[0]:v[j-1]+(v[j]-v[j-1])*(time-tr.times[j-1])/(tr.times[j]-tr.times[j-1]);
     }
     const world=[];
     local.forEach(([x,y,angle,scale],i)=>{
       const [u,v,a,s]=world[r.bones[i].parent]||[0,0,0,1];
       const c=s*Math.cos(a*Math.PI/180),d=s*Math.sin(a*Math.PI/180);
       world.push([u+c*x-d*y,v+d*x+c*y,a+angle,s*scale]);
     });
     if(resting){
       const [, ,tilt,scale]=world[joint('head')];
       assert(Math.abs(tilt)<1.7&&Math.abs(scale-1)<.001,label+' head drift');
       if(role!=='Bar')for(const name of ['foot0','foot1']){
         const k=joint(name),b=r.bones[k];
         assert.deepEqual(world[k],[b.x,b.y,0,1],label+' planted feet');
       }
       if(clip.name==='Idle')continue;
     }
     if(cooking){
       const [x,y,a]=world[joint("Pan")], [fx,fy]=world[joint("Food")];
       const dx=fx-x+58*Math.cos(a*Math.PI/180),dy=fy-y+58*Math.sin(a*Math.PI/180);
       if(clip.name==="Stir"||n<=36||n>=72)assert(Math.abs(dx)<7&&Math.abs(dy-3)<1,label+" rim "+n+" "+dx+" "+dy);
       if(clip.name==="Toss"&&n===54)assert(dy>25,label+" missing flight");
       continue;
     }
     const tray=r.parts.find(p=>p.tray);
     const [gripX,height,tilt,scale]=world[tray.joint];
     if(role==="Chef")assert(Math.abs(gripX+tray.x*scale)<.25,label+" off centre "+n+" "+gripX);
     assert(Math.abs(scale-1)<.01,label+' tray scale');
     worstTilt=Math.max(worstTilt,Math.abs(tilt));
     if(['Carry','Hold'].includes(clip.name))worstHeight=Math.max(worstHeight,Math.abs(height-59));
   }
 }
}
assert(worstHeight<.5&&worstTilt<.01,JSON.stringify({worstHeight,worstTilt}));
console.log('PASS',rigs.length,'rigs',slots,'slots',total,'clips',{worstHeight,worstTilt});


