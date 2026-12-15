import {readFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import assert from 'node:assert/strict';
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp');
const read=path=>readFileSync(path,'utf8').replaceAll('\r','');
const close=(actual,expected)=>assert.ok(Math.abs(actual-expected)<.05,actual+' expected '+expected);
const dir='Assets/Art/DeckPreview/',art='Assets/Art/Resources/';
const prefabs={};
for(const name of ['BarSeat','DiningTable','KitchenFloor','DiningFloor']){
 const source=read('Assets/Prefabs/Restaurant/'+name+'.prefab'),parts=source.split(/(?=^--- !u!)/m);
 const map=new Map(),nodes=prefabs[name]={};
 for(const part of parts){
  const id=part.match(/^--- !u!1 &(\d+)\n/)?.[1];
  if(id)map.set(id,part.match(/m_Name: (.*)/)[1]);
 }
 for(const part of parts){
  const key=map.get(part.match(/m_GameObject: \{fileID: (\d+)\}/)?.[1]);
  if(key)nodes[key]=(nodes[key]||'')+part;
 }
 if(name.endsWith('Floor')){
  const kitchen=name==='KitchenFloor';
  assert.match(source,/authoredHeight: 350/);
  const instances=parts.filter(s=>s.startsWith('--- !u!1001 '));
  assert.equal(instances.length,kitchen?3:4);
  for(const block of instances){
   const i=Number(block.match(/value: Table_0(\d)/)[1])-1;
   const coordinate=axis=>100*Number(block.split('propertyPath: m_LocalPosition.'+axis+'\n      value: ')[1].split('\n')[0]);
   close(coordinate('x'),kitchen?142+163*i:98+134*i);
   close(-coordinate('y'),kitchen?350*1.115*.608+82*.448:350*.806);
  }
 }
}
async function sprite(prefab,part,asset,x,top,w,h){
 const block=prefabs[prefab][part],file=dir+asset+'.png';
 const meta=read(file+'.meta'),guid=meta.match(/^guid: (\w+)/m)[1];
 assert.ok(block.includes('m_Sprite: {fileID: 21300000, guid: '+guid+','),asset);
 assert.match(meta,/spritePixelsToUnits: 100/);
 const {width,height}=await sharp(file).metadata();
 const xy=key=>block.match(new RegExp(key+': {x: ([^,]+), y: ([^,]+),')).slice(1).map(Number);
 const [px,py]=xy('m_LocalPosition'),[sx,sy]=xy('m_LocalScale');
 close(100*px,x);close(-100*py-h/2,top);
 close(sx*width,w);close(sy*height,h);
}
const row=350,first=row*1.115,lift=258;
for(const [floor,h] of [['Kitchen',first],['Dining',row]]){
 await sprite(floor+'Floor','Overview',floor,360,0,720,h);
 for(const state of ['Door','Open'])await sprite(floor+'Floor',state,state,657,row*.89-lift,lift*144/344,lift);
}
await sprite('KitchenFloor','Counter','Counter',300,first*.608,600,first*.392);
await sprite('DiningTable','Chair','Chair',0,-156*.447,248*350/403*.447,248*.447);
await sprite('DiningTable','Tabletop','Tabletop',0,-96*.447,256*.447,204*.447);
await sprite('BarSeat','Stool','Stool',0,-110*.448,220*.448,330*.448);
for(let i=0;i<5;i++)for(let night=0;night<2;night++){
 const mask=await sharp(art+'CabinStools.png').extract({left:i*220,top:night*330,width:220,height:330}).extractChannel('alpha').raw().toBuffer();
 const ink=y=>mask.subarray(y*220,y*220+220).filter(a=>a>190).length;
 const rows=Array.from({length:330},(_,y)=>y).filter(y=>ink(y)>2);
 assert.ok(ink(110)>100,'missing cushion '+i);
 assert.ok(Math.abs(rows.at(-1)-272)<=5,'feet '+i+' '+rows.at(-1));
 assert.ok(i<3?rows[0]>65:rows[0]<30,'backrest or headroom '+i+' '+rows[0]);
 const prefix=art+'Suite'+i+(night?'Night':'Day');
 const alpha=async (name,height)=>{
  const {data,info}=await sharp(prefix+name+'.png').extractChannel('alpha').raw().toBuffer({resolveWithObject:true});
  assert.equal(info.width,720);assert.equal(info.height,height);
  return data;
 };
 const mini=await alpha('Mini',1080);
 const pane=(data,x,y,w,h)=>{
  const clear=(dx,dy)=>data[(y+dy)*720+x+dx]<12;
  for(const dx of [-w,0,w])for(const dy of [-h,0,h])
   assert.ok(clear(dx,dy),'blocked window '+prefix+' '+x+' '+y);
  assert.ok(!clear(0,-h-40)&&!clear(0,h+40),'missing window rim '+prefix);
 };
 pane(await alpha('Kitchen',1536),360,977-(i===3?404:393),238,97);
 pane(await alpha('Dining',1080),360,439,224,68);
 pane(mini,300,226,186,57);
 pane(mini,300,860,114,26);
 // Compare facing edge pixels in floor-space, below the sill shadow.
 // The landing tile strip is sampled at a different height in the atlas.
 const rgb=await sharp(prefix+'Mini.png').removeAlpha().raw().toBuffer();
 for(const [floorY,floorH,shaftY,shaftH] of [[360,126,310,50],[588,132,640,80]]){
  let delta=0;
  for(let y=15;y<shaftH;y++){
   const fy=floorY+Math.floor((y+.5)*floorH/shaftH);
   const left=(fy*720+599)*3,right=((shaftY+y)*720+600)*3;
   for(let c=0;c<3;c++)delta+=Math.abs(rgb[left+c]-rgb[right+c]);
  }
  assert.ok(delta/(3*(shaftH-15))<8,'landing seam '+prefix+' '+shaftY);
 }
}
for(let i=0;i<5;i++){
 const mask=await sharp(art+'Suite'+i+'Furniture.png').extract({left:18,top:205,width:364,height:248}).extractChannel('alpha').raw().toBuffer();
 const top=Array.from({length:248},(_,y)=>y).find(y=>mask.subarray(y*364,(y+1)*364).filter(a=>a>190).length>245);
 assert.ok(Math.abs(top-103)<=3,'table surface '+i+' '+top);
}
const liftSheet=await sharp(art+'CabinLift.png').metadata();
assert.equal(liftSheet.width,5*144);assert.equal(liftSheet.height,4*344);
const rim=await sharp(art+'LiftRim.png').extractChannel('alpha').raw().toBuffer({resolveWithObject:true});
assert.equal(rim.info.width,720);assert.equal(rim.info.height,688);
for(let id=0;id<10;id++){
 const row=(Math.floor(id/5)*344+202)*720+id%5*144;
 assert.ok(rim.data[row+72]===0 && rim.data[row+9]>200 && rim.data[row+135]>200,'passenger mask '+id);
}
const leaves=await sharp(art+'LiftPanels.png').extractChannel('alpha').raw().toBuffer({resolveWithObject:true});
assert.equal(leaves.info.width,1600);assert.equal(leaves.info.height,2040);
for(let row=0;row<10;row++){
 let prev=0;
 for(let frame=0;frame<16;frame++){
  const center=(row*204+100)*1600+frame*100+50;
  let gap=0;
  while(gap<48 && leaves.data[center+gap]<128)gap++;
  assert.equal(gap,frame*3,'door opening '+row+' / '+frame);
  assert.equal(leaves.data[center-gap-1]>127,true,'left panel missing '+row);
  assert.ok(!frame || gap>prev);
  prev=gap;
 }
}
console.log('PASS 4 prefab layouts, 7 anchors, 10 door masks, 160 sliding door frames, 10 stools, 5 tabletops, 20 landing seams and 40 day/night panes');
