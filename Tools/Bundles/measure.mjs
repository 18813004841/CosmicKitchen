import fs from 'node:fs'
import path from 'node:path'
import {createHash} from 'node:crypto'
import assert from 'node:assert/strict'
import {archive,inspect,syncObjects} from '../WeChatRelease.mjs'
import {compare} from './compare.mjs'

const work=process.argv[2], base=work+'/Distribution', source=work+'/Export'
fs.mkdirSync(base,{recursive:true})
const read=f=>JSON.parse(fs.readFileSync(f))
const {label,files}=read(source+'/minigame/ps-art.json')
const id=label.replace(/^v(.+) \(Build (\d+)\)$/,'$1_$2')
const dest=path.join(base,id)
const m=fs.existsSync(dest)?inspect(dest):archive(base,source,'本地 AB 测量')
assert.deepEqual(read(dest+'/minigame/ps-art.json'),read(source+'/minigame/ps-art.json'))
const sha=b=>createHash('sha256').update(b).digest('hex')
const lookup=new Map(files.map(f=>[f.key,f]))
for(const f of files){
  assert.equal(sha(fs.readFileSync(work+'/Bundles/'+f.key+'.ab')),f.hash)
  for(const dep of f.deps)assert(lookup.has(dep))
}
assert.equal(sha(fs.readFileSync(source+'/webgl/'+path.basename(m.key))),m.sha256)
// All remote operations are replaced with an in-memory index and local file reads.
let rows=[],receipts={}
const sync=()=>syncObjects(m,rows,receipts,objects=>{
 for(const o of objects){
  assert(!rows.find(r=>r.key===o.key))
  rows.push({key:o.key,size:o.bytes,eTag:o.sha256,lastModified:'2027-01-02T00:00:00Z'})
 }
},()=>rows,o=>assert.equal(sha(fs.readFileSync(path.join(dest,o.key))),o.sha256))
const cold=await sync(),warm=await sync()
assert.equal(cold.uploaded,m.bytes+m.artBytes)
assert.equal(warm.uploaded+warm.downloaded,0)
const absent=lookup.get('town_ruins')
rows=rows.filter(r=>!r.key.includes(absent.hash))
const oneMissing=await sync()
assert.equal(oneMissing.uploaded,absent.bytes)
const game=dest+'/minigame'
const roots=read(game+'/game.json').subpackages.map(s=>s.root)
let main=0,wasm=0
for(const rel of fs.readdirSync(game,{recursive:true})){
 const stat=fs.statSync(path.join(game,rel))
 if(!stat.isFile()||rel.includes('.symbols.unityweb'))continue
 if(roots.some(r=>rel.replaceAll('\\','/').startsWith(r)))wasm+=stat.size
 else main+=stat.size
}
assert.equal(m.codeBytes,main+wasm)
const data=fs.readFileSync(path.join(dest,m.key)),parts={}
for(let i=22;i<data.readUInt32LE(18);){
 const n=data.readUInt32LE(i+8)
 assert(n>0 && i+12+n<=data.length)
 parts[data.toString('utf8',i+12,i+12+n)]=data.readUInt32LE(i+4)
 i+=12+n
}
function size(...phases){
 const seen=new Set()
 function add(key){
   if(seen.has(key))return
   seen.add(key)
   lookup.get(key).deps.forEach(add)
 }
 files.filter(f=>phases.includes(f.phase)).forEach(f=>add(f.key))
 return [...seen].reduce((s,k)=>s+lookup.get(k).bytes,0)
}
const home=size('home','window'),start=main+wasm+m.bytes+home,total=main+wasm+m.bytes+m.artBytes
const afterHome=(...args)=>size('home','window',...args)-home
const ready=afterHome('lineup','window','heroes')
const code=fs.readFileSync(work+'/Game/Assets/Scripts/World/BossRoster.cs','utf8')
const bosses=[...code.matchAll(/^\s*\("([a-zA-Z0-9]+)","([^"]+)"/gm)].map((match,i)=>{
 const [,model,name]=match,key='boss_'+model.toLowerCase()
 const item=lookup.get(key)
 assert.equal(item.phase,key)
 assert.equal(item.paths.length,1)
 assert.equal(size(key),item.bytes)
 return {key,model,name,arena:i<7?i:null,bytes:item.bytes}
})
assert.equal(bosses.length,8)
assert.equal(files.filter(i=>i.key.startsWith('boss_')).length,bosses.length)
assert(!files.some(i=>i.deps.some(d=>d.startsWith('boss_'))))
const coldStart={
 '新玩家首次到仓库（含代码和基础数据）':start,
 '仓库音乐加载完毕（默认开启）':start+size('radio'),
 '音乐和局域网出战预加载均完成':start+size('radio')+ready,
 '存档需要两张额外建筑图集时的首屏':start+afterHome('tier2','tier3')
}
const scenarios={
 '仓库音乐':size('radio'),'出战准备界面（含窗口）':ready,
 '首次打开城镇':afterHome('town','heroes'),'首次打开图鉴':afterHome('gallery','window','heroes'),
 '首次打开背包首页或商店':afterHome('window','heroes'),'查看避难所卡片（另按等级加载建筑）':size('card'),
 '出战后后台加载的战斗音乐':size('battleMusic'),
 '阵容预览背景（可选，另需模型）':size('stage'),
 '出战准备到外界（无 Boss，含模型，不含音乐）':size('models','battle','world'),
 '战斗期间预取结算界面':size('rewards')
}
for(const b of bosses){
 scenarios['出战准备到外界 · '+b.name]=size('models','battle','world',b.key)
 if(b.arena!==null)scenarios['出战准备到竞技场 '+b.arena+' · '+b.name]=size('models','battle','arena'+b.arena,b.key)
}
const sizes={'微信主包':main,'代码分包':wasm,'CDN 基础数据':m.bytes,'仓库启动 AB':home,'新玩家启动 CDN 合计':home+m.bytes,'全部 AB':m.artBytes,'全部 CDN':m.artBytes+m.bytes,'全量含代码':total}
const check=fs.readFileSync(work+'/check.log','utf8')
assert(check.includes('AB START bytes='+home) && check.includes('AB CHECK OK bundles='+files.length))
const saved=fs.readFileSync(work+'/saved.log','utf8')
assert(saved.includes('AB START bytes='+size('home','window','tier2','tier3')) && saved.includes('AB SAVE OK'))
const checks={releases:(check.match(/^AB RELEASE remaining=/gm)||[]).length,
  savedStartup:size('home','window','tier2','tier3'),audioErrors:/Cannot create Sound instance|Cannot load audio data/.test(check+saved)}
assert.equal(checks.releases,10)
for(const b of bosses)assert(check.includes('AB BOSS OK '+b.model))
assert(check.includes('AB ROUTE 1 arena=-1 boss=none'))
assert(check.includes('AB ROUTE 4 arena=-1'))
const previous=path.join(work,'../Baselines/1.0.0_017/ps-art.json')
let comparison=null
if(id!=='1.0.0_017' && fs.existsSync(previous) && read(previous).cdn===read(dest+'/minigame/ps-art.json').cdn)
 comparison=await compare(work,dest,path.dirname(previous),bosses)
const result={id,sizes,parts,coldStart,scenarios,bosses,comparison,checks,localSimulation:{cold,warm,oneMissing}}
console.log(result)
fs.writeFileSync(work+'/summary.json',JSON.stringify(result,null,2))
const mb=n=>(n/1e6).toFixed(3)
const rowsFor=obj=>Object.entries(obj).map(([k,v])=>'| '+k+' | '+mb(v)+' | '+v+' |').join('\n')
const groups={home:'仓库启动',battle:'战斗通用',world:'外界',town:'城镇',gallery:'图鉴',card:'卡片',window:'窗口',radio:'仓库音乐',legacy:'隐藏角色备用',tier2:'建筑 6–10 级',tier3:'建筑 11–15 级',lineup:'出战准备',models:'战斗模型',stage:'阵容预览',battleMusic:'战斗音乐',rewards:'结算'}
groups.heroes='英雄卡牌'
for(const b of bosses)groups[b.key]=b.name
const table=[['加载组','AB 文件','MB','字节','直接依赖']]
for(const f of files.sort((a,b)=>a.phase.localeCompare(b.phase)||b.bytes-a.bytes))
 table.push([groups[f.phase]||f.phase,f.key+'.ab',mb(f.bytes),f.bytes,f.deps.join(' / ')||'-'])
fs.writeFileSync(work+'/sizes.csv','\ufeff'+table.map(t=>t.join(',')).join('\r\n'))
const header='| 项目 | MB | 字节 |\n|---|---:|---:|\n'
const report=['# PatternSanctuary 本地 AB 构建 '+label,
'1 MB = 1,000,000 字节。统计本地文件，排除调试符号。未上传微信或腾讯云。实际传输还受缓存、重试和平台处理影响。',
header+rowsFor(sizes),'## 基础数据内部文件（不含文件头）',header+rowsFor(parts),
'## 启动累计量','按空缓存计。首屏不含仓库激活后异步请求的音乐、出战准备界面。老存档根据现有建筑等级与下一级预览需求补齐图集。',header+rowsFor(coldStart),
'## 各阶段新增量','每行假设对应资源均未缓存。多条路径共享的包可复用，已预加载的包不必再次下载。',header+rowsFor(scenarios),
comparison?'与本地 Build 017 相比，'+comparison.reuse+' 个包可复用。发生变化的 AB 合计 '+comparison.bytes+' 字节，另计代码和基础数据。':'',
'## 全部 '+files.length+' 个资源包',table.map((r,i)=>'| '+r.join(' | ')+' |'+(i?'':'\n|---|---|---:|---:|---|')).join('\n'),
'## 本地验证','编辑器检查了外界 1 级、4 级和七张竞技场地图的 Boss 选择、独立加载与释放，并实例化了全部八种 Boss。另一份含 5、10、15 级建筑的存档验证了背包、商店、图鉴和城镇。未验证微信真机的帧耗时、音频、弱网和缓存上限。',
checks.audioErrors?'编辑器读取微信目标 AB 时出现音频格式错误，声音播放尚待验证。':'',
'## 本地模拟','发布端首次同步 '+cold.uploaded+' 字节，重复同步 '+warm.uploaded+' 字节，移除 town_ruins 后补传 '+oneMissing.uploaded+' 字节。客户端以功能为单位加载，缓存校验通过时复用。基础数据文件变化时仍需整份替换。']
fs.writeFileSync(work+'/包体报告.md',report.join('\n\n')+'\n')
