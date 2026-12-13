// Transparent expression cels, drawn in the local pixel space of each head.
import {createRequire} from 'node:module';
const sharp=createRequire(import.meta.url)(process.env.SHARP_PATH||'sharp');
const ink='#21132b',white='#fff4cc';
const ellipse=(x,y,w,h,c,stroke='none',sw=0)=>`<ellipse cx="${x}" cy="${y}" rx="${w}" ry="${h}" fill="${c}" stroke="${stroke}" stroke-width="${sw}"/>`;
const path=(d,c='none',width=2.6,stroke=ink)=>`<path d="${d}" fill="${c}" stroke="${stroke}" stroke-width="${width}" stroke-linecap="round" stroke-linejoin="round"/>`;
const group=(t,s)=>`<g transform="${t}">${s}</g>`;
const sizes=[[209,185],[258,138],[177,124],[512,512],[512,512],[200,200],[200,200],[200,200]];
for(const [id,[w,h]] of sizes.entries()){
 for(const mood of ['Focus','Push','Smile']){
  const focus=mood==='Focus',push=mood==='Push';
  const eye=(x,y,rx,ry,side=0,base=white)=>{
    let cell=ellipse(0,0,17,18,base,ink,2);
    if(focus){
      cell+=ellipse(side*4,7,6,9,ink)+ellipse(side*4-1,4,2,2,'white');
      cell+=path(side?'M-15 -13 L14 -6':'M-14 -8 Q0 -4 14 -8','none',3);
    }else cell+=path(push?'M-10 -7 L9 1 L-10 7':'M-10 4 Q0 -9 10 4','none',4);
    return group(`translate(${x} ${y}) scale(${(side===-1?-1:1)*rx/17} ${ry/18})`,cell);
  };
  const mouth=(x,y,scale)=>group(`translate(${x} ${y}) scale(${scale})`,push?
    ellipse(0,1,8,10,'#701d45',ink,2)+ellipse(0,6,5,3,'#ff8590'):
    focus?path('M-10 2 Q-1 -4 10 2','none',3):
    path('M-13 -5 Q0 3 13 -5 Q1 20 -13 -5Z','#951f46',2)+ellipse(0,4,5,2,'#ff8989'));
  let art='';
  if(id===0){
    art=ellipse(96,81,30,24,'#ff622c')+eye(85,84,11,17,1)+eye(107,84,11,17,-1);
    art+=path(focus?'M69 60 Q75 58 94 71 M99 71 Q113 56 122 60':'M68 63 Q79 55 90 61 M103 61 Q114 55 123 63','none',4);
    if(focus||push)art+=path('M49 89 Q97 117 141 89 L131 136 Q96 183 60 138Z','#ff622c',0)+mouth(96,125,1.64);
  }else if(id===1){
    art=ellipse(128,81,43,24,'#da9fe7')+eye(109,77,20,20,1)+eye(148,77,20,20,-1);
    art+=path('M90 76 Q80 76 76 68 M167 76 Q177 76 181 68','none',2);
    art+=ellipse(132,107,17,8,'#e9b6ef')+mouth(131,107,.79);
  }else if(id===2){
    art=eye(91,50,19,28,0);
    if(!focus)art+=ellipse(105,87,14,11,'#39d4e5')+mouth(102,87,.74);
  }else if(id===3){
    art=eye(194,109,18,22,1)+eye(316,109,18,22,-1);
    if(focus||push)art+=path('M225 182 Q257 198 286 182 L275 238 Q255 248 235 238Z','#e8e92f',0)+mouth(256,210,1.5);
  }else if(id===4){
    art=ellipse(256,166,43,23,'#5377f4')+eye(240,172,16,12,1)+eye(273,172,16,12,-1);
    if(focus||push)art+=path('M214 178 Q256 201 296 178 L275 215 Q253 242 225 207Z','#5377f4',0)+mouth(256,199,1.25);
  }else{
    const eyes=id===5?[[76,91,17,1],[124,91,17,-1]]:id===6?[[100,91,24,0]]:[[69,90,13,1],[100,85,16,0],[131,90,13,-1]];
    for(const [x,y,r,side] of eyes)art+=eye(x,y,r,r,side);
    if(push)art+=ellipse(100,112,12,7,'#3a1a45',ink,2)+ellipse(100,115,6,2,'#ff9999');
  }
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${art}</svg>`;
  await sharp(Buffer.from(svg)).png().toFile('Assets/Art/Resources/Stars/Face'+id+mood+'.png');
 }
}
