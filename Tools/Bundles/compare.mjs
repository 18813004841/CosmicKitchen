import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {syncObjects} from '../WeChatRelease.mjs'

const read=p=>JSON.parse(fs.readFileSync(p))
const mb=n=>(n/1e6).toFixed(3)
const sum=items=>items.reduce((n,o)=>n+o.bytes,0)

export async function compare(work,dir,baseline,bosses){
 const old=read(path.join(baseline,'manifest.json')),m=read(path.join(dir,'manifest.json'))
 const before=read(path.join(baseline,'ps-art.json')),after=read(path.join(dir,'minigame/ps-art.json'))
 assert.equal(old.label,before.label)
 assert.equal(m.label,after.label)
 assert.equal(before.cdn,after.cdn)
 const prev=new Map(before.files.map(i=>[i.key,i])),now=new Map(after.files.map(i=>[i.key,i]))
 const existing=new Map([old,...old.art].map(o=>[o.key,o]))
 for(const item of before.files)assert(old.art.some(o=>o.sha256===item.hash && item.bytes===o.bytes))
 // Run the real release planner against an in-memory model of the previous CDN.
 const rows=[],receipts={},uploads=[]
 const simulate=(version,record)=>syncObjects(version,rows,receipts,missing=>{
   for(const o of missing){
     rows.push({key:o.key,size:o.bytes,eTag:o.sha256,lastModified:'2027-01-01T00:00:00Z'})
     if(record)uploads.push(o.key)
   }
 },()=>rows,o=>{
   if(record)assert.equal(createHash('sha256').update(fs.readFileSync(path.join(dir,o.key))).digest('hex'),o.sha256)
   else assert.equal(existing.get(o.key).sha256,o.sha256)
 })
 await simulate(old,false)
 const delta=await simulate(m,true)
 const expected=[m,...m.art].filter(o=>!existing.has(o.key))
 assert.equal(delta.uploaded,sum(expected))
 assert.deepEqual(uploads.sort(),expected.map(o=>o.key).sort())
 for(const o of [m,...m.art])if(existing.has(o.key))assert.equal(existing.get(o.key).sha256,o.sha256)
 const base=existing.has(m.key)?0:m.bytes
 const cached=i=>prev.get(i.key)?.slot===i.slot && prev.get(i.key)?.hash===i.hash
 const status=i=>!prev.has(i.key)?'新增':cached(i)?'复用':'变化'
 const changes=after.files.filter(i=>!cached(i))
 const removed=before.files.filter(i=>!now.has(i.key))
 function closure(items,phases){
   const seen=new Set()
   function add(key){
     if(seen.has(key))return
     seen.add(key)
     for(const dep of items.get(key).deps)add(dep)
   }
   for(const i of items.values())if(phases.includes(i.phase))add(i.key)
   return [...seen].map(k=>items.get(k))
 }
 const startup=['home','window']
 const oldHome=new Set(closure(prev,startup).map(i=>i.key))
 const combat=['heroes','lineup','models','battle','battleMusic','rewards']
 const world=[...combat,'world']
 const cases=[
   ['进入仓库',[]],['高等级仓库',['tier2','tier3']],
   ['仓库音乐及出战预加载完成',['radio','lineup','heroes']],
   ['进入城镇',['town','heroes']],['外界无 Boss（含战斗音乐及结算）',world],
   ...bosses.map(b=>['外界 · '+b.name,[...world,b.key]]),
   ...bosses.filter(b=>b.arena!==null).map(b=>['竞技场 '+b.arena+' · '+b.name,[...combat,'arena'+b.arena,b.key]]),
   ['全部资源',null]]
 const routes=cases.map(([name,phases])=>{
    const list=phases?closure(now,[...startup,...phases]):after.files
    const ab=sum(list.filter(i=>!cached(i)))
   const oldList=phases?closure(prev,[...startup,...phases]):before.files
   return {name,ab,cdn:base+ab,withCode:base+ab+m.codeBytes,oldCold:old.bytes+sum(oldList),
        homeOnly:base+sum(list.filter(i=>!oldHome.has(i.key)||!cached(i))),cold:m.bytes+sum(list)}
 })
 const table=[['包名','阶段','对比结果','旧字节','新字节','旧 SHA256','新 SHA256']]
 for(const key of new Set([...now.keys(),...prev.keys()])){
   const a=prev.get(key),b=now.get(key)
   table.push([key,b?.phase||a.phase,b?status(b):'删除',a?.bytes||0,b?.bytes||0,a?.hash||'',b?.hash||''])
 }
 fs.writeFileSync(work+'/delta.csv','\ufeff'+table.map(r=>r.join(',')).join('\r\n'))
 const result={from:old.id,to:m.id,cdn:delta.uploaded,base,art:delta.uploaded-base,full:m.bytes+m.artBytes,
    code:m.codeBytes,unchanged:after.files.length-changes.length,removed:removed.map(i=>i.key),
    changed:changes.map(i=>({key:i.key,phase:i.phase,bytes:i.bytes,status:status(i)})),routes,uploads}
 fs.writeFileSync(work+'/delta.json',JSON.stringify(result,null,2))
 const report=['# '+old.id+' → '+m.id+' 更新对比','单位为十进制 MB。仅使用本地文件与模拟清单，未连接腾讯云或上传微信。',
 '## 发布端','假设 CDN 已有上版全部对象，需上传 '+mb(result.cdn)+' MB，含基础数据 '+mb(base)+' MB 和 AB '+mb(result.art)+' MB。若无可复用对象，需上传 '+mb(result.full)+' MB。微信代码包另计 '+mb(m.codeBytes)+' MB。',
 '## 玩家累计 CDN 下载量','每行均从更新后首次启动算起，行与行不能相加。完整缓存指上版所有 AB 仍有效，仅仓库缓存指只保留上版首屏必需包。清缓存列也适用于从未使用此 AB 方案的玩家。微信代码分发由平台决定，表中不计入。高等级存档的其他路径还需补齐未缓存的等级图集。',
 ['|路径|完整缓存|仅仓库缓存|新版清缓存|旧版清缓存|','|---|---:|---:|---:|---:|',...routes.map(r=>'|'+[r.name,mb(r.cdn),mb(r.homeOnly),mb(r.cold),mb(r.oldCold)].join('|')+'|')].join('\n'),
 '## Boss 按需加载','外界 1～3 级无 Boss，4 级起每局有三分之一概率抽到一个 Boss。竞技场按属性固定，第 5、10 波复用同一份预制体。出战准备期间只预取本局所需的 Boss，离开后释放内存并保留磁盘缓存。各战斗路径按包含战斗音乐及结算、未加载仓库音乐和可选阵容展示背景计算。',
 ['|Boss|文件|竞技场|MB|','|---|---|---|---:|',...bosses.map(b=>'|'+[b.name,b.key+'.ab',b.arena??'仅外界',mb(b.bytes)].join('|')+'|')].join('\n'),
 '## 变动的 AB','按整包计，复用 '+result.unchanged+' 个，删除 '+removed.length+' 个。',
 ['|文件名|阶段|变化|旧 MB|新 MB|','|---|---|---|---:|---:|',...changes.sort((a,b)=>b.bytes-a.bytes).map(i=>'|'+[i.key+'.ab',i.phase,status(i),mb(prev.get(i.key)?.bytes||0),mb(i.bytes)].join('|')+'|')].join('\n')]
 fs.writeFileSync(work+'/更新对比.md',report.join('\n\n')+'\n')
 return {reuse:result.unchanged,changed:changes.map(i=>i.key),bytes:result.art}
}
