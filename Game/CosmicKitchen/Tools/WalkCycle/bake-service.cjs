const fs=require('fs'),sharp=require('sharp'),assert=require('node:assert/strict');
const {engine,idOf,folder,saveAtlas}=require('./bake.cjs');
const base=require('./service.cjs');
const {trayPose,resources}=base;
const trio=process.argv.includes('--waiters');
const {prepare,render,ids,clips}=trio?require('./waiters.cjs'):base;
const out='../../../../'+(trio?'WaiterTrio':'CrewService'),frames=24;
const single=(id,n,i)=>out+'/'+id+'/Frames/'+n+'_'+String(i).padStart(2,'0')+'.png';
const trackFor=name=>({name,keys:Array.from({length:frames},(_,i)=>trayPose(name,i/frames).food)});
const tracks=clips.map(trackFor);
const readConfig=name=>JSON.parse(fs.readFileSync('../../Assets/Configs/Resources/RestaurantConfig/'+name+'.json','utf8').replace(/^\uFEFF/,''));
const dishes=readConfig('Menu').rows.slice(0,4);
function sockets(){
  const all=[...base.clips,'Idle','Hold'].map(trackFor);
  const file=engine+'/TrayMotion.json',text=JSON.stringify({clips:all},(_,v)=>typeof v==='number'?+v.toFixed(3):v,2);
  fs.writeFileSync(file,text+'\n');
  fs.writeFileSync(out+'/TrayMotion.json',text+'\n');
  if(!fs.existsSync(file+'.meta'))fs.writeFileSync(file+'.meta','fileFormatVersion: 2\nguid: '+idOf('TrayMotion.json')+'\nTextScriptImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n');
}
async function bake(id){
  const p=await prepare(id);
  folder(id);
  fs.mkdirSync(out+'/'+id+'/Frames',{recursive:true});
  for(const name of clips){
    const atlas=Buffer.alloc(4096*1536*4);
    for(let i=0;i<frames;i++){
      const png=await render(p,name,i/frames);
      if(!i)assert(png.equals(await render(p,name,1)),id+' '+name+' loop');
      fs.writeFileSync(single(id,name,i),png);
      const {data,info}=await sharp(png).raw().toBuffer({resolveWithObject:true});
      assert.deepEqual([info.width,info.height,info.channels],[512,512,4]);
      for(let y=0;y<512;y++){
        const start=(i%8)*512+(Math.floor(i/8)*512+y)*4096;
        data.copy(atlas,start*4,y*2048,(y+1)*2048);
      }
    }
    await saveAtlas(out,id,name,atlas);
  }
}
async function makePreview(names,file,cell,delay=50){
  const pages=[],width=cell*ids.length,height=cell*names.length;
  for(let i=0;i<frames;i++){
    const layers=[];
    for(const [j,name] of names.entries()){
      const {x,y,size}=tracks.find(t=>t.name===name).keys[i];
      for(const [k,id] of ids.entries()){
        const img=sharp(single(id,name,i));
        if(size>0){
          const icon=resources+dishes[k%dishes.length].icon+'.png';
          const side=Math.round(size);
          const food={input:await sharp(icon).resize(side,side).png().toBuffer(),
            left:Math.round(x-size*.5),top:Math.round(y-size*.5),blend:name==='CarryBack'?'dest-over':'over'};
          img.composite([food]);
        }
        const input=await sharp(await img.png().toBuffer()).resize(cell).png().toBuffer();
        layers.push({input,left:k*cell,top:j*cell});
      }
    }
    pages.push(await sharp({create:{width,height,channels:3,background:'#eaf0f6'}})
      .composite(layers).removeAlpha().raw().toBuffer());
  }
  await sharp(Buffer.concat(pages),{raw:{width,height:height*frames,channels:3,pageHeight:height}})
    .gif({delay:Array(frames).fill(delay),loop:0,effort:3,dither:.22}).toFile(out+'/'+file);
  const meta=await sharp(out+'/'+file).metadata();
  assert.equal(meta.pages,frames);assert(meta.delay.every(t=>t===delay));
  console.log(file);
}
function viewer(){
  const {units}=readConfig('Expedition');
  const config={people:ids.map(id=>({id,name:units.find(u=>u.id===id).name})),tracks,trio,
    dishes:dishes.map(d=>({name:d.label,src:'data:image/png;base64,'+fs.readFileSync(resources+d.icon+'.png').toString('base64')}))};
  fs.writeFileSync(out+'/Preview.html',fs.readFileSync('service-viewer.html','utf8').replace('/*DATA*/',JSON.stringify(config)));
}
(async()=>{
  if(process.argv.includes('--viewer'))return viewer();
  if(process.argv.includes('--preview')){
    if(trio)await makePreview(['Right','Front','Back'],'Walk.gif',276);
    await makePreview(base.clips.slice(0,4),'Service.gif',trio?250:224);
    await makePreview(['CarryRight','CarryFront','CarryBack'],'Carry.gif',trio?276:224);
    if(trio)await makePreview(['Idle','Hold'],'Rest.gif',276,100);
    return;
  }
  folder('');
  fs.mkdirSync(out,{recursive:true});
  sockets();
  const only=process.argv.slice(2).filter(id=>id!=='--waiters');
  for(const id of only.length?only:ids)await bake(id);
})().catch(e=>{console.error(e);process.exitCode=1});
