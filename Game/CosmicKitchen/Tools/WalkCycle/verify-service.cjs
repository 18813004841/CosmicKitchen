const sharp=require('sharp'),fs=require('node:fs'),assert=require('node:assert/strict');
const {engine}=require('./bake.cjs');
const base=require('./service.cjs'),trio=process.argv.includes('--waiters');
const {ids,clips}=trio?require('./waiters.cjs'):base;
const {trayPose}=base;
const root='../../../../'+(trio?'WaiterTrio':'CrewService');
const {clips:tracks}=JSON.parse(fs.readFileSync(engine+'/TrayMotion.json'));
function checkAlpha(alpha,name,allowBrows,ground){
  let bottom=0;
  const pieces=[];
  for(let i=0;i<alpha.length;i++){
    if(alpha[i]<66)continue;
    const todo=[i];
    alpha[i]=0;
    for(let k=0;k<todo.length;k++){
      const j=todo[k],x=j%512,y=j>>9;
      bottom=Math.max(y,bottom);
      assert(x>0&&x<511&&y>0&&y<511,name+' touches edge');
      for(const n of [j-1,j+1,j-512,j+512]){
        if(alpha[n]>=66){alpha[n]=0;todo.push(n)}
      }
    }
    if(todo.length>16)pieces.push({x:i%512,y:i>>9,size:todo.length});
  }
  pieces.sort((a,b)=>b.size-a.size);
  assert(pieces[0]?.size>10000,name+' empty');
  for(const part of pieces.slice(1))
    assert(allowBrows&&part.y<150&&part.size<200,name+' detached part '+JSON.stringify(part));
  if(ground)assert(Math.abs(bottom-482)<=1,name+' foot '+bottom);
}
(async()=>{
  let samples=0;
  for(const id of ids)for(const clip of clips){
    const meta=await sharp(engine+'/'+id+'/'+clip+'.png').metadata();
    assert.deepEqual([meta.width,meta.height,meta.hasAlpha],[2048,768,true]);
    const track=tracks.find(t=>t.name===clip);
    const atlas=await sharp(root+'/'+id+'/'+clip+'.png').raw().toBuffer();
    const poses=new Set();
    for(let i=0;i<24;i++){
      const q=trayPose(clip,i/24);
      const key=['Right','Front','Back'].includes(clip)?q.food:track.keys[i];
      for(const field of ['x','y','size'])assert(Math.abs(key[field]-q.food[field])<.001);
      if(clip.startsWith('Carry'))assert.deepEqual(key,track.keys[0]);
      if(clip==='Order')assert.equal(key.size,0);
      const name=id+'/Frames/'+clip+'_'+String(i).padStart(2,'0');
      const image=sharp(root+'/'+name+'.png');
      const data=await image.clone().raw().toBuffer();
      poses.add(require('crypto').createHash('sha1').update(data).digest('hex'));
      for(let y=0;y<512;y++){
        const pos=4*((i%8)*512+(Math.floor(i/8)*512+y)*4096);
        assert(data.subarray(y*2048,y*2048+2048).equals(atlas.subarray(pos,pos+2048)),name+' atlas mismatch');
      }
      const alpha=await image.extractChannel('alpha').raw().toBuffer();
      const brows=(id==='Yan'||id==='Bobo')&&(clip==='Order'||clip==='CarryFront');
      checkAlpha(alpha,name,brows,!['Front','Back','CarryFront','CarryBack'].includes(clip));
      samples++;
    }
    assert(poses.size>=21,id+' '+clip+' repetitive '+poses.size);
    console.log(id,clip,poses.size,'unique poses');
  }
  console.log('Verified',samples,'service frames and sockets.');
})().catch(e=>{console.error(e);process.exitCode=1});
