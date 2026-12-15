const sharp=require('sharp'),fs=require('fs');
process.chdir(__dirname);
const N=12, W=512, names=['Right','Front','Back'], tau=2*Math.PI;
const sin=Math.sin, cos=Math.cos;
const cache={};
async function part(id,src,points){
  const mask=Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512"><polygon fill="white" points="'+points+'"/></svg>');
  const cut=await sharp('Source/'+src+'.png').composite([{input:mask,blend:'dest-in'}]).raw().toBuffer();
  // Drop stray fragments of neighbouring parts along the seam.
  const seen=new Uint8Array(512*512);
  for(let j=0;j<seen.length;j++){
    if(seen[j]||cut[j*4+3]<12)continue;
    const island=[j];seen[j]=1;
    for(let a=0;a<island.length;a++){
      for(let n of [island[a]-1,island[a]+1,island[a]-512,island[a]+512]){
        if(!seen[n] && cut[n*4+3]>=12){seen[n]=1;island.push(n)}
      }
    }
    if(island.length<240)for(let p of island)cut[p*4+3]=0;
  }
  const buf=await sharp(cut,{raw:{width:512,height:512,channels:4}}).png().toBuffer();
  cache[id]='<image width="512" height="512" xlink:href="data:image/png;base64,'+buf.toString('base64')+'"/>';
}
async function load(){
  const front='0,0 512,0 512,248 324,248 316,248 310,258 304,275 302,284 322,285 329,309 334,332 340,365 365,397 365,417 325,421 245,426 164,419 151,380 162,367 169,332 174,310 184,282 201,282 198,264 193,252 187,248 0,248';
  const back='0,0 512,0 512,255 324,255 313,255 309,268 305,289 319,289 326,313 332,334 337,362 346,410 337,418 251,425 170,417 166,375 176,341 186,313 192,292 205,290 202,266 198,257 188,255 0,255';
  await part('F','South',front);
  await part('B','North',back);
  await part('F0','South','90,248 185,248 194,251 200,267 201,282 187,282 179,304 174,314 169,335 163,367 160,378 83,391');
  await part('F1','South','316,247 400,248 410,390 342,390 333,330 328,308 321,284 304,284 306,266 313,252');
  await part('B0','North','93,255 190,255 201,261 205,290 192,292 186,313 181,329 178,345 175,366 164,380 90,386');
  await part('B1','North','309,258 395,255 409,391 342,391 337,362 334,343 331,324 324,313 319,289 306,289 309,266');
  for(const k of ['F','B']){
    const src=k==='F'?'South':'North';
    await part(k+'L',src,'119,430 173,426 230,426 238,501 124,501');
    await part(k+'R',src,'265,426 330,425 375,425 386,501 264,501');
  }
  for(const [k,left,top,width,height] of [['body',140,0,570,1240],['arm',810,220,350,520],['leg',810,820,350,380]]){
    const b=await sharp('Source/Right.png').extract({left,top,width,height}).png().toBuffer();
    cache[k]='<image x="'+left+'" y="'+top+'" width="'+width+'" height="'+height+'" xlink:href="data:image/png;base64,'+b.toString('base64')+'"/>';
  }
}
function joint(id,x,y,px,py,a,sx=1,sy=sx,far=false){
  return '<g transform="translate('+x+' '+y+') rotate('+a+') scale('+sx+' '+sy+') translate('+(-px)+' '+(-py)+')" '+(far?'filter="url(#far)"':'')+'>'+cache[id]+'</g>';
}
// Contact, compression, pass and rise. Each foot travels at constant speed in stance.
function step(t){
  const u=t%1, v=Math.max(0,2*u-1);
  return {stride:u<=.5?1-4*u:-cos(Math.PI*v)-.29*sin(tau*v),lift:sin(v*Math.PI),toe:sin(tau*v)};
}
function side(t){
  const a=t*tau, bounce=5*sin(2*a+.28), hip=422+bounce;
  function leg(p,far){
    const {stride,lift,toe}=step(p);
    const angle=6*lift+17*toe-4*stride;
    const y=482-29*lift-38*Math.abs(sin(angle*Math.PI/180));
    const x=264+stride*51;
    return joint('leg',x,y,984,1150,angle,.313,.342,far);
  }
  function arm(far){
    const s=far?-1:1;
    return joint('arm',far?283:235,hip-148,968,364,s*38*cos(a-.17)-4,.333,.345,far);
  }
  return arm(true)+leg(t+.5,true)+leg(t,false)+joint('body',253,hip,428,1199,2.4+1.7*sin(a*2-.4),.351,.297)+arm(false);
}
function straight(t,k){
  const a=t*tau, back=k==='B', sign=back?-1:1;
  const dx=-sign*8*sin(a), dy=5*sin(2*a+.28)-4, roll=-sign*2.3*sin(a-.18);
  let feet='',arms='';
  for(let i=0;i<2;i++){
    const d=i?1:-1, {stride,lift}=step(t+i*.5), depth=sign*stride;
    const px=back?(i?303:208):(i?308:195);
    const x=px+dx*.5-d*lift*10+d*depth*3;
    const y=470+12*depth-15*lift;
    const sy=1+depth*.065;
    const ankle=x-d*(back?4:8);
    feet+='<path d="M'+(ankle-14)+' 376 h28 l0 '+(y-376-31*sy)+' h-28 Z" fill="#fa6128" stroke="#391710" stroke-width="2"/>';
    feet+=joint(k+(i?'R':'L'),x,y,px,483,d*(lift*10+depth*3),1+depth*.11,sy);
    const shoulder=back?(i?310:198):(i?315:183);
    arms+='<ellipse cx="'+(shoulder+dx-d*7)+'" cy="'+(dy+(back?276:267))+'" rx="15" ry="17" fill="#ff662d"/>';
    arms+=joint(k+i,shoulder+dx,dy+(back?274:266)+d*roll,shoulder,back?274:266,d*(depth*9+lift*3),1-depth*.08,1-depth*.15);
  }
  return feet+arms+joint(k,256+dx,265+dy,256,265,roll);
}
async function render(d,i){
  const body=d?straight(i/N,d===1?'F':'B'):side(i/N);
  const svg='<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="512" height="512"><defs><filter id="far" color-interpolation-filters="sRGB"><feColorMatrix values=".77 0 0 0 0 0 .69 0 0 0 0 0 .73 0 0 0 0 0 1 0"/></filter></defs>'+body+'</svg>';
  const file='Frames/'+names[d]+'_'+String(i).padStart(2,'0')+'.png';
  await sharp(Buffer.from(svg),{density:144}).resize(W).png().toFile(file);
  return file;
}
async function main(){
  await load();
  const frames=[];
  for(let d=0;d<3;d++){
    const row=[];
    for(let i=0;i<N;i++)row.push(await render(d,i));
    frames.push(row);
    await sharp({create:{width:W*6,height:W*2,channels:4,background:'#00000000'}}).composite(row.map((input,i)=>({input,left:i%6*W,top:Math.floor(i/6)*W}))).png().toFile(names[d]+'.png');
  }
  const pages=[];
  for(let i=0;i<N;i++){
    const layers=[];
    for(let d=0;d<3;d++)layers.push({input:await sharp(frames[d][i]).resize(340).png().toBuffer(),left:d*340,top:0});
    pages.push(await sharp({create:{width:1020,height:340,channels:3,background:'#edf2f6'}}).composite(layers).removeAlpha().raw().toBuffer());
  }
  await sharp(Buffer.concat(pages),{raw:{width:1020,height:340*N,channels:3,pageHeight:340}}).gif({delay:Array(N).fill(70),loop:0,effort:5}).toFile('Walk.gif');
  await sharp({create:{width:1536,height:384,channels:4,background:'#eef3f7'}}).composite(await Promise.all(frames.flat().map(async(f,i)=>({input:await sharp(f).resize(128).png().toBuffer(),left:i%12*128,top:Math.floor(i/12)*128})))).png().toFile('Review.png');
}
main().catch(e=>{console.error(e);process.exitCode=1});
