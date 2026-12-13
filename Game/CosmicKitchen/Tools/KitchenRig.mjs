import fs from 'node:fs';
import {crc32,deflateSync} from 'node:zlib';
import {fileURLToPath} from 'node:url';
process.chdir(fileURLToPath(new URL('../Assets/KitchenRigs/',import.meta.url)));
const check=(x,msg)=>{if(!x)throw Error(msg)};
const name=x=>{check(/^[a-zA-Z_][\w-]*$/.test(x)&&typeof x==='string','Invalid name '+x);return x};
function convert(data,id){
  const {bones,slots,skins,animations}=data;
  check(skins.length===1 && !data.ik && !data.transform && !data.path,'Only one skin and unconstrained bones supported');
  const map=new Map();
  for(const b of bones){
    check(!map.has(name(b.name))&&(!b.parent||map.has(b.parent))&&(b.scaleX??1)===1&&(b.scaleY??1)===1,'Unsupported bone '+b.name);
    map.set(b.name,b);
  }
  const parts=slots.map(s=>{
    const a=skins[0].attachments[s.name][s.attachment];
    check(map.has(s.bone)&&(!a.type||a.type==='region')&&a.width>0&&a.height>0,'Invalid region '+s.name);
    const image=name(a.path??a.name??s.attachment);
    check(fs.existsSync(id+'/'+image+'.png'),'Missing '+image);
    return {...a,image,name:name(s.name),bone:s.bone};
  });
  const clips=Object.entries(animations).map(([key,anim])=>{
    const tracks=[];
    check(Object.keys(anim).every(k=>k==='bones'),'Only bone timelines supported');
    for(const [bone,timelines] of Object.entries(anim.bones)){
      const b=map.get(bone);
      check(b,'Missing bone '+bone);
      for(const [kind,frames] of Object.entries(timelines)){
        check(['rotate','translate','scale'].includes(kind)&&frames.length,'Unsupported '+kind);
        const times=frames.map(f=>f.time??0);
        check(frames.every((f,i)=>!f.curve&&Number.isFinite(times[i])&&(!i?times[i]===0:times[i]>times[i-1])),'Use linear keys starting at zero');
        const add=(property,fn)=>tracks.push({bone,property,times,values:frames.map(fn)});
        if(kind==='rotate') add('localEulerAngles.z',f=>(b.rotation??0)+(f.value??f.angle??0));
        else for(const axis of ['x','y']){
          if(kind==='translate') add('localPosition.'+axis,f=>((b[axis]??0)+(f[axis]??0))/100);
          else add('localScale.'+axis,f=>f[axis]??1);
        }
      }
    }
    check(tracks.some(t=>t.times.at(-1)>0),'Empty clip');
    return {name:name(key),tracks};
  });
  check(clips.length,'Missing animations');
  fs.writeFileSync(id+'/model.rig.json',JSON.stringify({bones,parts,clips},null,2));
}
function demo(){
  const u=n=>{const b=Buffer.alloc(4);b.writeUInt32BE(n);return b};
  const chunk=(type,bytes)=>{const b=Buffer.concat([Buffer.from(type),bytes]);return Buffer.concat([u(bytes.length),b,u(crc32(b))])};
  const ink='17243b',cream='fff3cc',gold='ffa942',mint='54f1dc';
  function paint(key,w,h,shapes){
    const pix=Buffer.alloc((w*4+1)*h);
    for(const [color,x,y,a,b] of shapes)
      for(let j=0;j<h;j++)for(let i=0;i<w;i++)
        if(((i+.5-x)/a)**2+((j+.5-y)/b)**2<=1)pix.writeUInt32BE(parseInt(color+'ff',16),j*(w*4+1)+1+i*4);
    fs.writeFileSync('Orbit/'+key+'.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u(w),u(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',deflateSync(pix)),chunk('IEND',Buffer.alloc(0))]));
  }
  paint('head',144,124,[[ink,72,71,71,52],[cream,72,71,66,47],[ink,72,78,55,33],[mint,48,76,6,12],[mint,96,76,6,12],[mint,72,87,7,3],[ink,72,15,17,15],[gold,72,15,12,10]]);
  paint('body',98,90,[[ink,49,45,49,45],[gold,49,45,44,40],[cream,49,55,27,22],[ink,49,56,11,11],[mint,49,56,7,7]]);
  paint('paw',38,60,[[ink,19,30,19,30],[cream,19,30,14,25],[gold,19,42,12,12]]);
  const bones=[{name:'base'},{name:'face',parent:'base',y:68},{name:'left',parent:'base',x:-46,y:17},{name:'right',parent:'base',x:46,y:17}];
  const slots=[],attachments={};
  for(const [bone,image,width,height,y] of [['base','body',98,90,0],['left','paw',38,60,-16],['right','paw',38,60,-16],['face','head',144,124,0]]){
    slots.push({name:bone,bone,attachment:image});
    attachments[bone]={[image]:{width,height,y}};
  }
  const rotate=(...values)=>({rotate:values.map((value,i)=>({time:i*2/(values.length-1),value}))});
  const motion=right=>({bones:{base:{translate:[{},{time:.5,y:6},{time:1,y:10},{time:1.5,y:6},{time:2}]},face:rotate(-4,4,-4),left:rotate(-12,-24,-12),right}});
  return {bones,slots,skins:[{name:'default',attachments}],animations:{Idle:motion(rotate(12,24,12)),Wave:motion(rotate(12,130,100,145,100,145,100,130,12))}};
}
const input=process.argv[2];
if(input==='--demo'){const data=demo();fs.writeFileSync('Orbit/source.json',JSON.stringify(data,null,2));convert(data,'Orbit');}
else {const id=name(input);convert(JSON.parse(fs.readFileSync(id+'/source.json','utf8')),id)}
if(process.argv.includes('--model-only'))process.exit(0);
const id=input==='--demo'?'Orbit':input;
const model=JSON.parse(fs.readFileSync(id+'/model.rig.json'));
for(const p of model.parts)p.src='data:image/png;base64,'+fs.readFileSync(id+'/'+p.image+'.png').toString('base64');
const html=fs.readFileSync(new URL('KitchenRig.template.html',import.meta.url),'utf8');
fs.writeFileSync(new URL(id+'.html',import.meta.url),html.replace('/*MODEL*/',()=>JSON.stringify(model).replaceAll('<','\\u003c')));


