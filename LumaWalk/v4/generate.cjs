const sharp=require('sharp');
const {load,render}=require('./rig.cjs');
process.chdir(__dirname);
const directions=['Right','Front','Back'];
const file=(name,i)=>'Frames/'+name+'_'+String(i).padStart(2,'0')+'.png';
async function sheet(files,width,height,cols,size,bg){
  const input=await Promise.all(files.map(async (file,i)=>({
    input:await sharp(file).resize(size).png().toBuffer(),
    left:(i%cols)*size,top:Math.floor(i/cols)*size
  })));
  return sharp({create:{width,height,channels:4,background:bg}}).composite(input);
}
async function build(){
 await load();
 for(const name of directions){
   const frames=[];
   for(let i=0;i<24;i++){
     const filename=file(name,i);
     await render(name,i/24).png().toFile(filename);
     frames.push(filename);
   }
   // Preserve even partially transparent edge pixels exactly.
   const atlas=Buffer.alloc(4096*1536*4);
   for(let i=0;i<frames.length;i++){
     const rgba=await sharp(frames[i]).raw().toBuffer();
     for(let row=0;row<512;row++)
       rgba.copy(atlas,4*((i%8)*512+(Math.floor(i/8)*512+row)*4096),row*2048,(row+1)*2048);
   }
   await sharp(atlas,{raw:{width:4096,height:1536,channels:4}}).png().toFile(name+'.png');
   await (await sheet(frames,6*272,4*272,6,272,'#e6eef6')).png().toFile('Checks/'+name+'All.png');
 }
}
build().catch(err=>{console.error(err);process.exitCode=1;});
