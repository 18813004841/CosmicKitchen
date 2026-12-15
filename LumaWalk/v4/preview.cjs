const fs=require('fs'),sharp=require('sharp');
const {step}=require('./rig.cjs');
process.chdir(__dirname);
const names=['Right','Front','Back'];
const file=(n,i)=>'Frames/'+n+'_'+String(i).padStart(2,'0')+'.png';
function ground(view,t){
  const slide=view==='Right',back=view==='Back';
  let out='<svg width="512" height="512" xmlns="http://www.w3.org/2000/svg">';
  for(const d of [1,-1]){
    const {reach,lift,angle}=step(t+(d===1?0:.5));
    const depth=reach/51*(back?-1:1);
    const x=slide?264+reach+angle*.46:(back?256:252)+d*(back?1:-1)*43;
    const y=slide?483:469+14*depth;
    const opacity=.16-lift/230;
    out+='<ellipse cx="'+x+'" cy="'+y+'" rx="'+(slide?48:32)+'" ry="'+(slide?4:6)+'" fill="#26395a" opacity="'+opacity+'"/>';
  }
  return Buffer.from(out+'</svg>');
}
async function gif(title,area,delay,size,views=names){
 const frames=[], width=size*views.length, height=Math.round(size*area.height/area.width);
 for(let i=0;i<24;i++){
   const layers=[];
   for(const [j,n] of views.entries()){
     const input=await sharp({create:{width:512,height:512,channels:3,background:'#edf2f7'}})
       .composite([{input:ground(n,i/24)},{input:file(n,i)}]).png().toBuffer();
     const cell=await sharp(input).extract(area).resize(size,height).png().toBuffer();
     layers.push({input:cell,left:j*size,top:0});
   }
   frames.push(await sharp({create:{width,height,channels:3,background:'#edf2f7'}}).composite(layers).removeAlpha().raw().toBuffer());
 }
 await sharp(Buffer.concat(frames),{raw:{width,height:height*24,channels:3,pageHeight:height}})
  .gif({delay:Array(24).fill(delay),loop:0,effort:6,dither:.3}).toFile(title+'.gif');
 const meta=await sharp(title+'.gif').metadata();
 if(meta.pages!==24||!meta.delay.every(x=>x===delay))throw Error('GIF timing');
 console.log(title,meta.pages,meta.width,meta.height,delay);
}
(async()=>{
 await gif('Front-Back',{left:94,top:42,width:324,height:470},50,324,['Front','Back']);
 await gif('Walk',{left:68,top:34,width:376,height:478},40,340);
 await gif('Details',{left:102,top:222,width:308,height:284},100,360);
 const page=fs.readFileSync('viewer.html','utf8').replace('/*ATLASES*/',JSON.stringify(names.map(n=>'data:image/png;base64,'+fs.readFileSync(n+'.png').toString('base64'))));
 fs.writeFileSync('Luma.html',page);
})().catch(e=>{console.error(e);process.exitCode=1});
