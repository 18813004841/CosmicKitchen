const fs=require('fs'),sharp=require('sharp'),assert=require('node:assert/strict');
const {createHash}=require('crypto');
const {prepare,render,shapes}=require('./crew.cjs');
process.chdir(__dirname);
const out='../../../../CrewWalk',engine='../../Assets/Art/Resources/CrewWalk';
const people=['Luma',...Object.keys(shapes)],views=['Right','Front','Back'];
const idOf=name=>createHash('md5').update('CosmicKitchen/CrewWalk/'+name).digest('hex');
function folder(dir){
 const path=dir?engine+'/'+dir:engine;
 fs.mkdirSync(path,{recursive:true});
 if(!fs.existsSync(path+'.meta'))fs.writeFileSync(path+'.meta','fileFormatVersion: 2\nguid: '+idOf(dir)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n');
}
const single=(id,n,i)=>out+'/'+id+'/Frames/'+n+'_'+('0'+i).slice(-2)+'.png';
async function bake(id){
 const p=id==='Luma'?null:await prepare(id);
 folder(id);
 fs.mkdirSync(out+'/'+id+'/Frames',{recursive:true});
 for(const n of views){
   const atlas=Buffer.alloc(4096*1536*4);
   for(let i=0;i<24;i++){
      const file=single(id,n,i);
      if(p)await render(p,n,i/24).png().toFile(file);
      else fs.copyFileSync(file.replace(out+'/Luma','../../../../LumaWalk/v4'),file);
      const {data,info}=await sharp(file).raw().toBuffer({resolveWithObject:true});
      assert.equal(info.width,512);assert.equal(info.height,512);assert.equal(info.channels,4);
      for(let j=0;j<512;j++){
         data.copy(atlas,4*((i%8)*512+(Math.floor(i/8)*512+j)*4096),j*2048,(j+1)*2048);
      }
      if(p&&!i)assert(data.equals(await render(p,n,1).raw().toBuffer()),id+' '+n+' loop');
   }
   await saveAtlas(out,id,n,atlas);
 }
}
async function saveAtlas(root,id,n,atlas){
   const source=root+'/'+id+'/'+n+'.png',dest=engine+'/'+id+'/'+n+'.png';
   await sharp(atlas,{raw:{width:4096,height:1536,channels:4}}).png().toFile(source);
   assert((await sharp(source).raw().toBuffer()).equals(atlas));
   await sharp(source).resize(2048,768).png().toFile(dest);
   if(!fs.existsSync(dest+'.meta')){
     let meta=fs.readFileSync('../../Assets/Art/Resources/CabinLift.png.meta','utf8');
     meta=meta.replace(/^guid: .*/m,'guid: '+idOf(id+'/'+n)).replace(/alphaIsTransparency: 0/g,'alphaIsTransparency: 1');
     fs.writeFileSync(dest+'.meta',meta);
   }
   console.log(id,n);
}
async function gif(ids,dirs,title,cellW,cellH){
 const pages=[],width=dirs.length*cellW,height=ids.length*cellH;
 for(let i=0;i<24;i++){
   const layers=[];
   for(const [j,id] of ids.entries())for(const [k,v] of dirs.entries()){
     const input=await sharp(title==='Crew'?single(v,id,i):single(id,v,i)).extract({left:94,top:37,width:324,height:470}).resize(cellW,cellH,{fit:'contain',background:'#00000000'}).png().toBuffer();
     layers.push({input,left:k*cellW,top:j*cellH});
   }
   const page=await sharp({create:{width,height,channels:3,background:'#eaf0f6'}}).composite(layers).removeAlpha().raw().toBuffer();
   pages.push(page);
 }
 await sharp(Buffer.concat(pages),{raw:{width,height:height*24,channels:3,pageHeight:height}}).gif({delay:Array(24).fill(40),loop:0,effort:3,dither:.24}).toFile(out+'/'+title+'.gif');
 const meta=await sharp(out+'/'+title+'.gif').metadata();assert.equal(meta.pages,24);assert(meta.delay.every(d=>d===40));
 console.log(title);
}
function viewer(){
 const config=fs.readFileSync('../../Assets/Configs/Resources/RestaurantConfig/Expedition.json','utf8');
 const {units}=JSON.parse(config.replace(/^\uFEFF/,''));
 const roster=Object.fromEntries(people.map(id=>[
   units.find(unit=>unit.id===id).name,views.map(v=>id+'/'+v+'.png')
 ]));
 const html=fs.readFileSync('../../../../LumaWalk/v4/viewer.html','utf8')
   .replaceAll('露玛 · 行走动作检查','宇宙厨房 · 行走动作检查')
   .replace('/*ATLASES*/',JSON.stringify(roster));
 fs.writeFileSync(out+'/Preview.html',html);
}
module.exports={engine,idOf,folder,saveAtlas};
if(require.main===module)(async()=>{
 if(process.argv.includes('--viewer'))return viewer();
 if(!process.argv.includes('--preview')){
   folder('');
   for(const id of process.argv.length>2?process.argv.slice(2):people)await bake(id);
 }else{
   viewer();
   await gif(views,people,'Crew',204,272);
   for(const id of people)await gif([id],views,id+'/Walk',304,440);
 }
})().catch(e=>{console.error(e);process.exitCode=1});
