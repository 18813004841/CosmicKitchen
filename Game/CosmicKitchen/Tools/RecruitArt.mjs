// Run from Game/CosmicKitchen with node Tools/RecruitArt.mjs (sharp).
import {createRequire} from 'node:module'
import {readFileSync,writeFileSync,existsSync} from 'node:fs'
import {randomUUID} from 'node:crypto'
const sharp=createRequire(import.meta.url)(process.env.SHARP_MODULE||'sharp')
const dir='Assets/Art/Resources/Stars/'
await sharp('Tools/RecruitBack.svg').png().toFile(dir+'RecruitBack.png')
const repeat=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join('')
let seed=27
const rand=()=> (seed=seed*16807%2147483647)/2147483647
async function save(name,w,h,body,scale=1){
 const path=dir+'Recruit'+name+'.png'
 const svg='<svg xmlns="http://www.w3.org/2000/svg" width="'+w*scale+'" height="'+h*scale+'" viewBox="0 0 '+w+' '+h+'">'+body+'</svg>'
 await sharp(Buffer.from(svg)).png().toFile(path)
 if(!existsSync(path+'.meta'))writeFileSync(path+'.meta',readFileSync(dir+'RecruitBack.png.meta','utf8')
   .replace(/guid: .*/, 'guid: '+randomUUID().replaceAll('-','')).replace('nPOTScale: 1','nPOTScale: 0').replace('enableMipMap: 1','enableMipMap: 0').replace(/wrap([UV]): 0/g,'wrap$1: 1'))
}
const gradient=(id,colors,radial=false)=>{
 const tag=radial?'radialGradient':'linearGradient'
 return `<${tag} id="${id}" ${radial?'':'x2="65%" y2="100%"'}>${colors.map((c,i)=>`<stop offset="${i/(colors.length-1)}" stop-color="#${c.slice(0,6)}" stop-opacity="${c.length>6?Number('0x'+c.slice(6))/255:1}"/>`).join('')}</${tag}>`
}
const star=(x,y,r,color='#fff')=>`<path transform="translate(${x} ${y}) scale(${r/10})" fill="${color}" d="M0 -12 Q1 -1 9 0 Q1 1 0 12 Q-1 1 -9 0 Q-1 -1 0 -12"/>`
await save('Spark',96,96,`<defs>${gradient('s',['ffffff','ffe99e88','ffd67700'],true)}</defs><circle cx="48" cy="48" r="48" fill="url(#s)"/>${star(48,48,38)}`)
await save('Halo',768,768,`<defs>${gradient('h',['ffffff','fff3acaa','ffad5000'],true)}</defs>
<circle cx="384" cy="384" r="384" fill="url(#h)"/>
${repeat(72,i=>`<path transform="rotate(${i*5} 384 384)" d="M384 384 L${368+rand()*16} ${rand()*175} L392 ${rand()*160} Z" fill="url(#h)" opacity="${rand()}"/>`)}`.replaceAll('id="h"','id="h" gradientUnits="userSpaceOnUse" cx="384" cy="384" r="384"'))
