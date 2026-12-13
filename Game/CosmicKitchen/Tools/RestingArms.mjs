// Relaxed arms in the same 200-unit art coordinates as the staff landmarks.
// The right arm mirrors the left except for the crystal shoulder guard.
export function restingArm(id,right){
 const path=(d,fill,stroke='#231731',w=1.2)=>`<path d="${d}" fill="${fill}" stroke="${stroke}" stroke-width="${w}" stroke-linejoin="round" stroke-linecap="round"/>`;
 const crease=d=>path(d,'none','#412544',.85);
 const arms={
 WaiterYan:()=>path('M83 109 Q79 107 76 113 Q69 124 68 132 Q65 138 68 145 Q71 149 73 145 L74 141 Q77 143 77 140 L75 133 Q77 124 84 116','#d4e329')+
 path('M77 113 Q70 128 70 133 L71 134 Q74 122 80 115','#afc323','none')+
 crease('M74 141 L73 138 M71 146 L71 143'),
 WaiterLuma:()=>path('M88 107 Q83 120 76 133 Q70 141 73 151 Q75 156 79 152 L81 147 Q85 150 84 145 L82 137 L94 112','#fa7661')+
 crease('M81 147 L80 144 M77 153 L78 149')+
 path('M94 101 Q85 98 83 111 L91 115 Q96 112 95 107','#23656b')+
 path('M83 109 L92 113 L90 117 L81 113Z','#fff2cf'),
 WaiterBobo:()=>path('M84 98 Q78 93 73 100 Q69 104 70 111 Q65 120 66 130 Q61 138 65 148 Q68 152 72 148 L74 142 Q78 146 78 141 L76 132 Q77 120 82 115 Q87 110 84 98','#4970ef')+
 path('M69 117 L72 121 L69 126 L67 121Z','#95e3ff','none')+
 path('M74 103 L79 100 L76 108Z','#759dfd','none')+
 crease('M74 142 Q73 138 74 137 M69 149 L70 145')+
 (right?path('M84 96 Q72 89 68 105 L80 110 L86 102Z','#9fa5bc')+path('M69 106 L81 110 L79 115 L67 111Z','#5f5a78')+path('M72 102 L75 98 L77 103Z','#f0eed9','none'):''),
 ChefYan:()=>path('M91 103 Q87 102 85 107 Q74 121 70 132 C64 137 65 145 68 148 Q71 150 73 146 L75 141 Q78 144 79 141 L77 133 Q81 121 92 110Z','#edb3f5')+
 crease('M75 141 L74 138 M70 147 L71 144'),
 ChefJinjin:()=>path('M90 107 Q80 117 78 134 Q73 139 76 148 Q79 152 82 148 L84 143 Q88 146 87 141 L84 134 Q85 121 95 112Z','#35d4e6')+
 crease('M84 143 L83 140 M80 149 L80 146')+
 path('M93 103 Q88 100 83 111 L91 116 L95 110','#f7466e')+
 path('M86 107 Q86 112 92 112 L90 108Z','#ffbb35','#fff0ab',.8)
 };
 if(!Object.hasOwn(arms,id))return null;
 return `<g transform="${right?'translate(200 0) scale(-1 1)':''}">${arms[id]()}</g>`;
}

// Flatten the first idle pose for profile cards and staff drawn as single sprites.
export async function portrait(sharp,fs,dir,model,output){
 const transforms=new Map(),images=[];
 const tracks=model.clips.find(c=>c.name==='Idle').tracks;
 for(const b of model.bones){
   const v=(p,d=0)=>tracks.find(t=>t.bone===b.name&&t.property===p)?.values[0]??d;
   const parent=b.parent?transforms.get(b.parent):'translate(100 188)';
   const scale=v('localScale.x',1);
   transforms.set(b.name,!parent||!scale?null:parent+
     ` translate(${100*v('localPosition.x',b.x/100)} ${-100*v('localPosition.y',b.y/100)}) rotate(${-v('localEulerAngles.z')}) scale(${scale})`);
 }
 for(const p of model.parts){
   const tr=transforms.get(p.bone);
   if(!tr)continue;
   const data=fs.readFileSync(dir+p.image+'.png').toString('base64');
   images.push(`<image transform="${tr}" x="${p.x-p.width/2}" y="${-p.y-p.height/2}" width="${p.width}" height="${p.height}" xlink:href="data:image/png;base64,${data}"/>`);
 }
 const svg=`<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="512" height="512" viewBox="0 0 200 200">${images.join('')}</svg>`;
 await sharp(Buffer.from(svg)).png().toFile(output);
}
