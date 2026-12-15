// Run with node Tools/StarArt.mjs --boarding. One stride per row of eight
// cells, two characters across. Guest ids 0..4 followed by employee ids 0..23.
import fs from 'node:fs';
import {createHash} from 'node:crypto';

export async function bakeWalk(sharp,backs){
 const root='Assets/Art/Resources/';
 const guests=['Luma','Yan','Jinjin','Bobo','AuntGu'].map(name=>root+'Restaurant/Guests/Guest_'+name+'/North.png');
 const staff=['Chef_Luma','Chef_Yan','Chef_Jinjin','Waiter_Yan','Waiter_Bobo'].map(name=>root+'Restaurant/Staff/'+name+'/North.png');
 const cut=[166,169,174,168,163,164,159,159,165,168]; // below the garment, on a 200-unit canvas
 const cells=[];
 for(const [actor,art] of [...guests,...staff,...backs].entries()){
  const unit=actor<10?1:1.09;
  const knee=cut[actor]||177;
  const src=(await sharp(art).png().toBuffer()).toString('base64');
  for(let frame=0;frame<8;frame++){
   const phase=frame*Math.PI/4;
   const step=Math.sin(phase);
   const sway=step*2.4;
   const bob=step*step*1.9;
   // Swing foot lifts, supporting foot stays planted. Overlap the calves
   // slightly under the hem to avoid a transparent joint as the hips rise.
   const foot=side=>{
    const swing=Math.max(0,side*step);
    return `<g transform="translate(0 ${-swing*7}) rotate(${side*swing*6} ${100+side*20} ${knee})"><use xlink:href="#actor" clip-path="url(#leg${side})"/></g>`;
   };
   const svg=`<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="128" height="128" viewBox="0 0 200 200">
    <defs>
     <image id="actor" width="200" height="200" xlink:href="data:image/png;base64,${src}"/>
     <clipPath id="leg-1"><rect y="${knee}" width="100" height="60"/></clipPath>
     <clipPath id="leg1"><rect x="100" y="${knee}" width="100" height="60"/></clipPath>
     <clipPath id="body"><rect width="200" height="${knee+4}"/></clipPath>
    </defs>
    <g transform="translate(100 188) scale(${1/unit}) translate(-100 ${actor<10?-188:-196})">
     ${foot(-1)}${foot(1)}
     <g transform="translate(0 ${-bob}) rotate(${sway} 100 ${knee})"><use xlink:href="#actor" clip-path="url(#body)"/></g>
    </g></svg>`;
   cells.push({input:await sharp(Buffer.from(svg)).png().toBuffer(),left:((actor%2)*8+frame)*128,top:(actor>>1)*128});
  }
 }
 const file=root+'LiftWalk.png';
 await sharp({create:{width:2048,height:1920,channels:4,background:'#00000000'}}).composite(cells).png().toFile(file);
 if(!fs.existsSync(file+'.meta')){
  const meta=fs.readFileSync(root+'CabinLift.png.meta','utf8');
  fs.writeFileSync(file+'.meta',meta.replace(/^guid: .*/m,'guid: '+createHash('md5').update('CosmicKitchen/LiftWalk').digest('hex')));
 }
}
