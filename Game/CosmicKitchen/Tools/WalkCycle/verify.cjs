const assert=require('node:assert/strict'),sharp=require('sharp');
process.chdir(__dirname);
const ids=Object.keys(require('./crew.cjs').shapes);
(async()=>{
for(const id of ['Luma',...ids])for(const view of ['Right','Front','Back']){
 const ys=[];
 const key=id+' '+view;
 const brows=view==='Front' && (id==='Yan'||id==='Bobo');
 const meta=await sharp('../../Assets/Art/Resources/CrewWalk/'+id+'/'+view+'.png').metadata();
 assert.deepEqual([meta.width,meta.height,meta.hasAlpha],[2048,768,true],key+' atlas');
 for(let i=0;i<24;i++){
  const buf=await sharp('../../../../CrewWalk/'+id+'/Frames/'+view+'_'+('0'+i).slice(-2)+'.png').extractChannel('alpha').raw().toBuffer();
  const parts=[];
  let floor=0;
  for(let j=0;j<buf.length;j++){
   if(buf[j]<66)continue;
   const group=[j];buf[j]=0;
   for(let k=0;k<group.length;k++){
    let pos=group[k];
    floor=Math.max(floor,pos>>9);
    if(pos<512||pos%512==0||pos%512==511||pos>=512*511)throw Error(id+view+i);
    for(const n of [pos-1,pos+1,pos-512,pos+512])if(buf[n]>=66){buf[n]=0;group.push(n)}
   }
   if(group.length>16)parts.push([group.length,j%512,j>>9]);
  }
  parts.sort((a,b)=>b[0]-a[0]);ys.push(floor);
  assert(parts.length>0,key+' blank '+i);
  const detached=parts.slice(1).filter(([size,x,y])=>!(brows && y<150 && size<200));
  assert.deepEqual(detached,[],key+' disconnected '+i);
  if(view==='Right')assert.equal(floor,482,key+' foot contact '+i);
 }
 console.log(key,'foot Y',Math.min(...ys),Math.max(...ys));
}
})()
