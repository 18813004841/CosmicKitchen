// Project prefabs use independent sprites at 100 px / unit so moving an
// instance never changes its neighbours. Build from the same atlas slices as play mode.
import {createHash} from 'node:crypto';
import {existsSync,mkdirSync,readFileSync,writeFileSync} from 'node:fs';
export async function deckSprites(sharp){
 const dir='Assets/Art/DeckPreview',art='Assets/Art/Resources/';
 const meta=readFileSync(art+'Restaurant/Staff/Chef_Bobo/South.png.meta','utf8')
  .replace(/spritePixelsToUnits: .*/,'spritePixelsToUnits: 100');
 const guid=file=>createHash('md5').update(file).digest('hex');
 mkdirSync(dir,{recursive:true});
 if(!existsSync(dir+'.meta'))writeFileSync(dir+'.meta',`fileFormatVersion: 2
guid: ${guid(dir)}
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData:
  assetBundleName:
  assetBundleVariant:
`);
 async function save(name,source){
  const file=dir+'/'+name+'.png';
  await source.png().toFile(file);
  if(!existsSync(file+'.meta'))writeFileSync(file+'.meta',meta.replace(/^guid: .*/m,'guid: '+guid(file)));
 }
 const slice=(name,left,top,width,height)=>sharp(art+name+'.png').extract({left,top,width,height});
 const sheet='Suite0DayMini';
 await save('Chair',slice('Suite0Furniture',450,65,180,274));
 await save('Tabletop',slice('Suite0Furniture',18,205,364,248));
 await save('Stool',slice('CabinStools',0,0,220,330));
 await save('Door',slice('CabinLift',0,0,144,344));
 await save('Open',slice('CabinLift',0,344,144,344));
 await save('Counter',slice(sheet,0,486,600,234));
 for(const kitchen of [false,true]){
  const h=kitchen?390:350,wall=kitchen?237:301;
  const parts=[
    {input:await slice(sheet,0,kitchen?762:59,600,wall).png().toBuffer(),left:0,top:0},
    {input:await slice(sheet,600,kitchen?360:0,120,360).resize(120,h,{fit:'fill'}).png().toBuffer(),left:600,top:0},
    {input:await slice(sheet,0,360,600,126).resize(600,h-wall,{fit:'fill'}).png().toBuffer(),left:0,top:wall}
  ];
  await save(kitchen?'Kitchen':'Dining',sharp({create:{width:720,height:h,channels:4,background:'#00000000'}}).composite(parts));
 }
}
