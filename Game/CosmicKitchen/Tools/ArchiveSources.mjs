// Run from any directory using Node. This does not move or delete working assets.
import fs from 'node:fs';
import path from 'node:path';
import {createHash} from 'node:crypto';
import {fileURLToPath} from 'node:url';

const project=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const root=path.resolve(project,'../..');
const out=path.join(root,'Builds/Optimization/Archive');
const relative=f=>path.relative(root,f).split(path.sep).join('/');
const hash=f=>createHash('sha256').update(fs.readFileSync(f)).digest('hex');
const records=[], digests=new Map();
function files(folder) {
  return fs.readdirSync(folder,{withFileTypes:true}).flatMap(e=>{
    const f=path.join(folder,e.name);
    if(e.isDirectory())return files(f);
    return e.isFile()?[f]:[];
  });
}
function add(f,type,copy=''){
  const name=relative(f),digest=hash(f);
  const original=digests.get(digest)??'';
  if(!original)digests.set(digest,name);
  const meta=f.endsWith('.meta')?f.slice(0,-5):f+'.meta';
  const pair=name.includes('/Assets/')?fs.existsSync(meta)?relative(meta):'MISSING':'';
  if(copy){
    fs.mkdirSync(path.dirname(copy),{recursive:true});
    if(!fs.existsSync(copy))fs.copyFileSync(f,copy,fs.constants.COPYFILE_EXCL);
    if(hash(copy)!==digest)throw Error('Archive copy already differs: '+copy);
  }
  records.push([type,name,fs.statSync(f).size,digest,pair,copy?relative(copy):'',original]);
}
function csv(name,rows){
  fs.writeFileSync(path.join(out,name),'\ufeff'+rows.map(row=>row.map(s=>'"'+String(s).replaceAll('"','""')+'"').join(',')).join('\r\n')+'\r\n');
}
fs.mkdirSync(out,{recursive:true});
for(const item of fs.readdirSync(root,{withFileTypes:true})){
  if(!item.name.startsWith('cosmic-kitchen-'))continue;
  const source=path.join(root,item.name);
  const kind=item.name.endsWith('.zip')?'Packages':item.name.includes('-crew')?'Crew':
    item.name.includes('-1f-')?'FirstFloor':/-shop-|-staff-|-loading|-title/.test(item.name)?'Interface':
    /-alien-|-customer-|-chef-/.test(item.name)?'Characters':'Restaurant';
  for(const f of item.isDirectory()?files(source):item.isFile()?[source]:[])
    add(f,kind,path.join(out,'Sources',kind,relative(f)));
}
for(const folder of ['Assets','Tools','ProjectSettings','Packages']){
  for(const f of files(path.join(project,folder))){
    const name=relative(f);
    const type=folder!=='Assets'?folder:
      name.includes('/QFramework')?'Framework':
      name.includes('/Resources/')?'Resources':
      name.includes('/Editor/')?'Editor':
      name.includes('/Prefabs/')?'Prefabs':
      name.includes('/Scenes/')?'Scenes':'Project';
    add(f,type);
  }
}
for(const name of fs.readdirSync(project))if(name.endsWith('.md'))add(path.join(project,name),'Guide');
add(path.join(root,'.gitignore'),'BuildRules');
const headers=['category','source','bytes','sha256','asset_or_meta','archive','identical_to'];
csv('sources.csv',[headers,...records]);
csv('duplicates.csv',[headers,...records.filter(row=>row[6])]);
csv('meta-check.csv',[headers,...records.filter(row=>row[4]==='MISSING')]);
const history=[['type','path','bytes']];
for(const item of fs.readdirSync(path.join(root,'Builds'),{withFileTypes:true})){
  if(item.name==='Optimization')continue;
  const src=path.join(root,'Builds',item.name);
  for(const f of item.isDirectory()?files(src):item.isFile()?[src]:[])
    history.push([item.name,relative(f),fs.statSync(f).size]);
}
csv('historical-builds.csv',history);
const totals={indexed:records.length,archived:records.filter(row=>row[5]).length,
  identical:records.filter(row=>row[6]).length,unpaired:records.filter(row=>row[4]==='MISSING').length,
  historical:history.length-1};
fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify(totals,null,2));
console.log(totals);
