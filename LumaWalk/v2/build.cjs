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
// Arm-local X points away from the apron. Project the elbow and wrist
// independently so the hand arcs inward on the forward swing.
function relaxedArm(side,a,back){
  const swing=side*cos(a-.15), near=(back?-1:1)*swing;
  const forward=Math.max(0,swing), trailing=Math.max(0,-swing);
  const e=27-5*forward-2*trailing, h=44-4*swing*swing;
  const x=32-21*forward-6*trailing;
  const y=77-17*forward*forward-10*trailing*trailing;
  const scale=1+.10*near;
  const skin="rgb(255,"+Math.round(100+4*near)+",43)";
  const outline='#23121a';
  const bend=forward*9, r=14*scale;
  const arm=`<path d="M-19 11 Q-21 -16 -4 -19 C17 -24 ${e+17} ${h-22} ${e+17} ${h}
    C${e+17} ${h+10} ${x+r+2} ${y-8} ${x+r} ${y}
    C${x+r} ${y+10} ${x+r-1-bend} ${y+27} ${x+6-bend} ${y+30}
    Q${x+2-bend} ${y+34} ${x-2-bend} ${y+32}
    Q${x-9-bend} ${y+33} ${x-11-bend} ${y+26}
    Q${x-15-bend} ${y+24} ${x-13-bend} ${y+14}
    C${x-22-bend} ${y+18} ${x-22-bend} ${y+6} ${x-13} ${y-2}
    Q${e-16} ${h+11} ${e-17} ${h+2} Q3 25 -19 11Z" fill="${skin}" stroke="${outline}" stroke-width="2.6" stroke-linejoin="round"/>  <g fill="#993543" stroke="#622037" stroke-width="1.3" transform="rotate(-32 14 4)">
    <ellipse cx="16" cy="0" rx="6.8" ry="10"/>
    <ellipse cx="11" cy="17" rx="4.5" ry="5.3"/>
    <ellipse cx="18" cy="24" rx="3.4" ry="4.4"/>
  </g>`;
  const hand=`<path transform="translate(${x} ${y})" d="M${-13-bend} 14 q1 -5 4 -7 M${-11-bend} 26 q-1 -4 1 -9 M${-2-bend} 32 q-2 -5 0 -11" fill="none" stroke="#782424" stroke-width="2" stroke-linecap="round"/>`;
  const svg=`<g transform="translate(${(back?256:252)+side*(back?66:72)} ${back?275:267}) scale(${side} 1)">${arm+hand}</g>`;
  // The apron straps always cover the shoulder. Only the forearm can cross the waist.
  const overlay=near>0?`<clipPath id="waist"><rect x="0" y="${back?306:298}" width="512" height="180"/></clipPath><g clip-path="url(#waist)">${svg}</g>`:'';
  return {svg,overlay};
}
function straight(t,k){
  const a=t*tau, back=k==='B', sign=back?-1:1;
  const dx=-sign*8*sin(a), dy=5*sin(2*a+.28)-4, roll=-sign*2.3*sin(a-.18);
  let feet='',behind='',ahead='';
  for(let i=0;i<2;i++){
    const d=i?1:-1, {stride,lift}=step(t+i*.5), depth=sign*stride;
    const px=back?(i?303:208):(i?308:195);
    const x=px+dx*.5-d*lift*10+d*depth*3;
    const y=470+12*depth-15*lift;
    const sy=1+depth*.065;
    const ankle=x-d*(back?4:8);
    feet+='<path d="M'+(ankle-14)+' 376 h28 l0 '+(y-376-31*sy)+' h-28 Z" fill="#fa6128" stroke="#391710" stroke-width="2"/>';
    feet+=joint(k+(i?'R':'L'),x,y,px,483,d*(lift*10+depth*3),1+depth*.11,sy);
    const arm=relaxedArm(d,a,back);
    behind+=arm.svg;
    ahead+=arm.overlay;
  }
  return feet+'<g transform="translate('+(256+dx)+' '+(265+dy)+') rotate('+roll+') translate(-256 -265)">'+behind+cache[k]+ahead+'</g>';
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
