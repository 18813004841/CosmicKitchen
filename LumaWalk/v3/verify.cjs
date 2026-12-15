const {load,render,step}=require('./rig.cjs');
const sharp=require('sharp'), assert=require('node:assert/strict');
process.chdir(__dirname);
async function validate(){
  await load();
  for(const name of ['Right','Front','Back']){
    let last,first,changes=[],bottoms=[];
    const atlas=await sharp(name+'.png').raw().toBuffer();
    for(let i=0;i<=24;i++){
      const frame=i===24?render(name,1):sharp('Frames/'+name+'_'+String(i).padStart(2,'0')+'.png');
      const {data:buf,info}=await frame.raw().toBuffer({resolveWithObject:true});
      assert.equal(info.width,512);assert.equal(info.height,512);assert.equal(info.channels,4);
      if(i===24)assert(buf.equals(first),'non-periodic pose');
      if(!i)first=buf;
      let bottom=0,delta=0;
      for(let y=0;y<512;y++){
        const pos=((i%8)*512+(Math.floor((i%24)/8)*512+y)*4096)*4;
        assert(buf.subarray(y*2048,(y+1)*2048).equals(atlas.subarray(pos,pos+2048)), 'atlas mismatch');
        for(let x=0;x<512;x++){
          const p=4*(y*512+x)+3;
          if(buf[p]>127)bottom=y;
          if(buf[p]>16)assert(x>0&&x<511&&y>0&&y<511);
          if(last)delta+=Math.abs(buf[p]-last[p]);
        }
      }
      if(last)changes.push(Math.round(delta/255));
      bottoms.push(bottom);
      last=buf;
    }
    console.log(name,'bottom range',Math.min(...bottoms),Math.max(...bottoms),'pixel change per step',Math.min(...changes),Math.max(...changes),'seam',changes.at(-1));
  }
  const speed=Array.from({length:14},(_,i)=>step(i/24).reach-step((i+1)/24).reach);
  assert(speed.every(v=>Math.abs(v-8.5)<1e-7));
  console.log('Verified periodic motion, margins, 72 atlas cells, uniform stance travel.');
}
validate().catch(e=>{console.error(e);process.exitCode=1});
