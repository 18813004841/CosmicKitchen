// Run from Game/CosmicKitchen with node Tools/RecruitArt.mjs (sharp).
import {createRequire} from 'node:module'
import {readFileSync,writeFileSync,existsSync} from 'node:fs'
import {randomUUID} from 'node:crypto'
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp')
const dir='Assets/Art/Resources/Stars/'
const repeat=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join('')
let seed=27
const rand=()=> (seed=seed*16807%2147483647)/2147483647
async function save(name,w,h,body,scale=1){
 const path=dir+'Recruit'+name+'.png'
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w*scale+'" height="'+h*scale+'" viewBox="0 0 '+w+' '+h+'">'+body+'</svg>'
 await sharp(Buffer.from(svg)).png().toFile(path)
 if(!existsSync(path+'.meta'))writeFileSync(path+'.meta',readFileSync(dir+'CardSky.png.meta','utf8')
   .replace(/guid: .*/, 'guid: '+randomUUID().replaceAll('-','')).replace('nPOTScale: 1','nPOTScale: 0').replace('enableMipMap: 1','enableMipMap: 0').replace(/wrap([UV]): 0/g,'wrap$1: 1'))
}
const gradient=(id,colors,radial=false)=>{
 const tag=radial?'radialGradient':'linearGradient'
 return `<${tag} id="${id}" ${radial?'':'x2="65%" y2="100%"'}>${colors.map((c,i)=>`<stop offset="${i/(colors.length-1)}" stop-color="#${c.slice(0,6)}" stop-opacity="${c.length>6?Number('0x'+c.slice(6))/255:1}"/>`).join('')}</${tag}>`
}
const star=(x,y,r,color='#fff')=>`<path transform="translate(${x} ${y}) scale(${r/10})" fill="${color}" d="M0 -12 Q1 -1 9 0 Q1 1 0 12 Q-1 1 -9 0 Q-1 -1 0 -12"/>`
const dust=(w,h,n)=>repeat(n,i=>{
 const x=rand()*w,y=rand()*h
 return i%11? `<circle cx="${x}" cy="${y}" r="${rand()*1.7}" fill="white" opacity="${rand()*.78}"/>`:star(x,y,rand()*5+1)
})
await save('Sky',720,1600,`<defs>${gradient('sky',['5756ad','282657','121334','090a22'],true)}</defs>
<rect width="720" height="1600" fill="url(#sky)"/>
${repeat(9,i=>`<ellipse cx="360" cy="800" rx="${410+i*25}" ry="${180+i*49}" transform="rotate(-32 360 800)" fill="none" stroke="#a4bcff" opacity=".12"/>`)}
${dust(720,1600,720)}`)
await save('Spark',96,96,`<defs>${gradient('s',['ffffff','ffe99e88','ffd67700'],true)}</defs><circle cx="48" cy="48" r="48" fill="url(#s)"/>${star(48,48,38)}`)
await save('Halo',768,768,`<defs>${gradient('h',['ffffff','fff3acaa','ffad5000'],true)}</defs>
<circle cx="384" cy="384" r="384" fill="url(#h)"/>
${repeat(72,i=>`<path transform="rotate(${i*5} 384 384)" d="M384 384 L${368+rand()*16} ${rand()*175} L392 ${rand()*160} Z" fill="url(#h)" opacity="${rand()}"/>`)}`.replaceAll('id="h"','id="h" gradientUnits="userSpaceOnUse" cx="384" cy="384" r="384"'))
await save('Prism',768,768,`<defs>
 ${gradient('ice',['ffffff','86faffbb','8574ff66','ff76d700'],true)}
 ${gradient('rim',['72ffff','fff6ba','ff90ed','977aff','b6ffff'])}
 </defs>
 <circle cx="384" cy="384" r="384" fill="url(#ice)"/>
 ${repeat(3,i=>`<circle cx="384" cy="384" r="${298+i*8}" fill="none" stroke="url(#rim)" stroke-width="${i===1?4:1}" opacity=".9"/>`)}
 ${repeat(24,i=>`<g transform="rotate(${i*15} 384 384)"><path fill="url(#rim)" d="M384 30 L396 78 L384 106 L372 78 Z"/>${star(384,78,i%3?8:26)}</g>`)}`)
await save('Prism',768,768,`<defs>
 ${gradient('ice',['ffffff','86faffbb','8574ff66','ff76d700'],true)}
 ${gradient('rim',['72ffff','fff6ba','ff90ed','977aff','b6ffff'])}
 </defs>
 <circle cx="384" cy="384" r="384" fill="url(#ice)"/>
 ${repeat(3,i=>`<circle cx="384" cy="384" r="${298+i*8}" fill="none" stroke="url(#rim)" stroke-width="${i===1?4:1}" opacity=".9"/>`)}
 ${repeat(24,i=>`<g transform="rotate(${i*15} 384 384)"><path fill="url(#rim)" d="M384 30 L396 78 L384 106 L372 78 Z"/>${star(384,78,i%3?8:26)}</g>`)}`)
for(const [q,[deep,lit,metal]] of [
 ['233559','82bbe8',['789cbe','ffffff','90bad9']],
 ['063954','38fbd3',['22a7ad','defff3','45ffcb','179bbb']],
 ['341b73','c596ff',['9064ff','fef6ff','b492ff','72edff','fff2fe','a475ff']],
 ['63213b','ffb24f',['f49029','ffffcc','ffa628','fff596','fffbea','d67120']],
 ['321367','ff80dd',['63fffc','fffec1','ff9fcf','dba3ff','81ffff','fff39e','ff92d9']],
 ['141451','749afa',['ffc763','fff9cb','fba44f','fff5a9']]
].entries()){
 const back=q===5,rich=q>=2
 const ring=(r,extra='')=>`<circle cx="210" cy="267" r="${r}" fill="none" stroke="url(#metal)" ${extra}/>`
 const rect=(d,r,fill,sw=0)=>`<rect x="${d}" y="${d}" width="${420-2*d}" height="${600-2*d}" rx="${r}" fill="${fill}" stroke="url(#metal)" stroke-width="${sw}"/>`
 const corners=repeat(4,i=>`<g transform="translate(${i%2?420:0} ${i>1?600:0}) scale(${i%2?-1:1} ${i>1?-1:1})">
 <path fill="url(#metal)" d="M8 100 L8 30 Q8 8 30 8 H111 L58 19 L37 35 L20 56 Z"/>
 <path fill="#${deep}" d="M14 45 L16 16 L45 14 Z"/>
 ${star(26,26,10)}
 ${q>=3?'<path d="M14 154 L23 84 L60 37 L40 79 L24 95 Z M48 29 L90 14 H131 L85 21 Z" fill="url(#metal)"/>':''}
 </g>`)
 await save(back?'Back':q,420,600,`<defs>
 ${gradient('metal',metal)}${gradient('sky',[lit,deep,'101331'],true)}
 ${gradient('fog',[lit+'00',lit+'77','ffffff99'])}
 <clipPath id="window">${rect(12,22,'white')}</clipPath></defs>
 ${rect(1,36,'url(#metal)')}${rect(8,29,'url(#sky)')}${rect(14,24,'none',1.5)}
 <g clip-path="url(#window)">
 ${rich?repeat(36,i=>`<path d="M210 267 L181 -84 H211 Z" fill="#${lit}" opacity="${.04+rand()*.14}" transform="rotate(${i*10} 210 267)"/>`):''}
 ${dust(420,600,158)}
 <g transform="translate(0 ${back?33:0})" opacity=".78">
 ${ring(161)}${ring(166,'stroke-dasharray="2 8" stroke-width="4"')}
 ${rich?ring(176)+repeat(12,i=>`<g transform="rotate(${i*30} 210 267)"><path d="M210 69 L217 91 L210 107 L203 91 Z" fill="url(#metal)"/>${star(210,91,6)}</g>`):''}
 ${q>=3?repeat(2,i=>`<ellipse cx="210" cy="267" rx="280" ry="96" fill="none" stroke="url(#metal)" stroke-width="3" transform="rotate(${i?32:-32} 210 267)"/>`):''}
 </g>
 ${back?`<circle cx="210" cy="300" r="124" fill="#11143f" stroke="url(#metal)" stroke-width="5"/>
 <ellipse cx="210" cy="300" rx="151" ry="42" transform="rotate(-24 210 300)" stroke="url(#metal)" stroke-width="8" fill="none"/>
 ${star(210,300,107,'url(#metal)')}${star(210,300,60,'#fff')}`:`
 <path d="M12 340 Q210 469 408 340 V589 H12 Z" fill="url(#fog)"/>
 <path d="M10 399 Q210 483 410 399 V600 H10 Z" stroke="url(#metal)" stroke-width="5" fill="#10112f"/>
 <path d="M10 408 Q210 492 410 408 M84 521 H336" fill="none" stroke="url(#metal)"/>
 <path d="M76 10 H344 L287 65 L210 79 L133 65 Z" fill="#151434" stroke="url(#metal)" stroke-width="3"/>
 ${repeat(q+1,i=>`<g transform="translate(${210+(i-q/2)*37} 441)"><path d="M0 -21 L16 0 L0 21 L-16 0 Z" fill="#161236" stroke="url(#metal)" stroke-width="2"/>${star(0,0,13,'#'+lit)}</g>`)}
 ${star(74,521,6)}${star(346,521,6)}`}
 </g>${corners}`,1.5)
}

