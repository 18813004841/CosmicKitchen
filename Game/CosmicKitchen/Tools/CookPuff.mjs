// 16 hand-timed cels at 20 fps: two side hits and a centre rebound.
import {createRequire} from 'node:module';
const sharp=createRequire(import.meta.url)(process.env.SHARP_PATH||'sharp');
const ink='#422840', cream='#fff9e9',shade='#c5c7e4';
const circle=(x,y,r,fill,stroke='none',width=0)=>
  `<circle cx="${x}" cy="${y}" r="${r}" fill="${fill}" stroke="${stroke}" stroke-width="${width}"/>`;
const path=(d,fill,stroke='none',w=0)=>`<path d="${d}" fill="${fill}" stroke="${stroke}" stroke-width="${w}" stroke-linejoin="round" stroke-linecap="round"/>`;
const group=(tr,art)=>`<g transform="${tr}">${art}</g>`;
const {cos,sin,PI}=Math;
for(let f=0;f<16;f++){
  const beat=f<6?0:f<11?1:2, k=f-[0,6,11][beat];
  const dir=[-1,1,-1][beat], hit=[1,.83,.46,.18,-.17,-.24][k];
  const shift=dir*[8,5,1,-3,-4,-5][k], a=f*PI/8;
  let art='';
  // The scalloped rim bursts outwards while the opaque core stays over the pan.
  const puffs=[[44,103,23],[65,94,21],[92,96,25],[119,95,22],[146,104,23],
    [129,115,24],[97,117,25],[70,117,24],[49,113,19],[98,105,30]]
    .map(([x,y,r],i)=>{
      const kick=beat===2?i===2:beat===0?i===1:i===3;
      const w=kick?1:.36;
      return [x+shift*w+4*sin(3*a+i*2),y-11*hit*w+4*cos(2*a+i*2),r+hit*w*6+2*sin(3*a+i)];
    });
  for(const [x,y,r] of puffs)art+=circle(x,y,r+2.4,ink);
  for(const [x,y,r] of puffs)art+=circle(x,y,r,shade);
  for(const [x,y,r] of puffs)art+=circle(x-1,y-4,r-3,cream);
  // Fast sweeping arcs break up the centre of the cloud.
  for(let i=0;i<3;i++){
    const u=(f*3/16+i/3)%1;
    art+=group(`translate(${38+116*u} ${97+12*sin(u*PI*2+a)}) rotate(${-20+36*cos(a*2+i)}) scale(${sin(PI*u)})`,
      path('M-25 7 Q-3 -15 14 -7 Q27 0 16 8 Q21 -1 11 -3 Q1 -6 -25 7','#babddb')+
      path('M-24 0 Q-12 -12 1 -12 L-24 0','#fff'));
  }
  for(const side of [-1,1]){
    const p=(k+(side===dir?0:2))/6;
    if(p>=1)continue;
    let trail='';
    for(let j=0;j<3;j++){
      const x=49+27*p+j*3, y=76-32*p+j*7;
      const len=(1-p)*(j===1?28:18);
      trail+=path(`M${x} ${y} l${len} ${-len*.72} l${-len*.68} ${len*.73}Z`,'#ffbb28',ink,1.5);
    }
    art+=group(`translate(96 0) scale(${side} 1)`,trail);
  }
  for(let i=0;i<6;i++){
    const p=(f+(i%3)*5+Math.floor(i/3)*2)%16/16;
    if(p>.44)continue;
    const u=p/.44,side=i<3?-1:1,r=10*(1-u)+1;
    const x=96+side*(46+38*Math.sqrt(u)),y=83-48*u+8*sin(i);
    art+=circle(x,y,r,cream,ink,1.8);
    art+=circle(x-side*8,y+9,r*.46,cream,ink,1.2);
  }
  if(k<4){
    const x=96+dir*(52+k*7),y=66-7*k;
    art+=group(`translate(${x} ${y}) rotate(${dir*(k*20-15)}) scale(${[1,1.15,.76,.4][k]})`,
      path('M-16 1 L-6 -4 -9 -14 1 -7 10 -17 8 -5 18 0 6 4 7 14 -2 7 -11 12 -7 4Z','#ff9a20',ink,2)+
      path('M-9 0 -2 -2 4 -9 3 -2 10 0 2 2 2 8 -2 3Z','#fff773'));
  }
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="384" height="384" viewBox="0 0 192 192">${art}</svg>`;
  await sharp(Buffer.from(svg)).png().toFile('Assets/Art/Resources/Stars/CookPuff'+f+'.png');
}
