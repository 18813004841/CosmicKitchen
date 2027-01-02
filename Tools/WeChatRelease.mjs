// Node 20+. Only preview and developer upload are supported. No review or public release API.
import fs from 'node:fs'
import path from 'node:path'
import os from 'node:os'
import { fileURLToPath } from 'node:url'
import { createHash, randomUUID } from 'node:crypto'
import { spawnSync } from 'node:child_process'
import { setTimeout as wait } from 'node:timers/promises'
import { stripVTControlCharacters } from 'node:util'

const tools = path.dirname(fileURLToPath(import.meta.url))
const project = path.dirname(tools)
const builds = path.join(project,'Builds'), home = path.join(builds,'Releases')
import {app,envId,cdn,prefix,offline} from './WeChatTarget.mjs'
const cli = path.join(builds,'ReleaseTools/node_modules/@cloudbase/cli/bin/tcb')
const wechat = process.env.PS_WX_CLI || 'C:/Program Files (x86)/Tencent/微信web开发者工具/cli.bat'
const text = p => fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'').trim()
const json = p => JSON.parse(text(p))
const ensure = (condition,message) => { if (!condition) throw Error(message) }
const now = () => new Date().toISOString()
const hash = bytes => createHash('sha256').update(bytes).digest('hex')
const sha = file => hash(fs.readFileSync(file))
const idPattern = /^\d+\.\d+\.\d+_\d{3,}$/
const resourcePattern = /^wxgame\/PatternSanctuary\/[0-9a-f]{16,32}\.data\.bin$/
function save(file, value) {
    const tmp = file+'.'+randomUUID()
    fs.writeFileSync(tmp,JSON.stringify(value,null,2)+'\n')
    fs.renameSync(tmp,file)
}
function plain(p) {
    ensure(!fs.lstatSync(p).isSymbolicLink(),'拒绝链接路径 '+p)
    return p
}
function files(dir) {
    return fs.readdirSync(plain(dir)).sort().flatMap(name=>{
        const file = plain(path.join(dir,name))
        return fs.statSync(file).isDirectory()? files(file).map(f=>name+'/'+f) : [name]
    })
}
function digest(dir) {
    let bytes=0
    const records=files(dir).map(f=>{
        const p=path.join(dir,f)
        bytes+=fs.statSync(p).size
        return [f,sha(p)]
    })
    return {codeBytes:bytes,codeHash:hash(JSON.stringify(records))}
}
function git(...args) {
    const r=spawnSync('git',args,{cwd:project,encoding:'utf8',windowsHide:true})
    return r.status===0?r.stdout.trim():null
}
function catalog(game) {
    const file=path.join(game,'ps-art.json')
    if(!fs.existsSync(file)) return []
    const index=json(plain(file)), names=new Set(), objects=new Map()
    ensure(index.cdn===cdn && Array.isArray(index.files) && index.files.length,'增量清单异常')
    for(const entry of index.files){
        const {key,hash:hex,slot,bytes}=entry
        ensure(typeof key==='string' && /^[\w]+(?:\/[\w]+)*$/.test(key) && !names.has(key) &&
            slot===hash(key).slice(0,32) && /^[a-f0-9]{64}$/.test(hex) &&
            Number.isSafeInteger(bytes) && bytes>0,'图片清单异常')
        names.add(key)
        const name='art/'+hex+'.bin'
        ensure(!objects.has(name)||objects.get(name).bytes===bytes,'图片长度冲突')
        objects.set(name,{key:prefix+'/'+name,bytes,sha256:hex,url:cdn+'/'+name})
    }
    if(index.files.some(i=>i.phase!==undefined)){
        for(const i of index.files){
            ensure(typeof i.phase==='string' && i.phase && Array.isArray(i.paths) && i.paths.length &&
                Array.isArray(i.deps) && i.deps.every(d=>names.has(d) && d!==i.key),'AB 依赖清单异常 '+i.key)
        }
        ensure(names.has('home_scene') && index.files.some(i=>i.phase==='home'),'缺少仓库场景或启动包')
    }
    return [...objects.values()]
}
export function inspect(dir) {
    const game=path.join(dir,'minigame')
    const config=json(path.join(game,'project.config.json'))
    const kit=json(path.join(game,'wx-game-kit/config.json'))
    ensure(config.appid===app && kit.project.app.appID===app && config.compileType==='game' && config.setting.urlCheck===true,'微信项目或域名校验配置异常')
    const data=kit.launch.data, code=kit.launch.code.fileMD5
    const key=prefix+'/'+data.fileMD5+'.data.bin'
    ensure(resourcePattern.test(key) && kit.network.dataFileCDN.replace(/\/$/,'')===cdn && !data.subPrefix && !data.loadFromSubpackage,'云端资源地址错误')
    ensure(/^[a-f0-9]{16,32}$/.test(code) && fs.existsSync(path.join(game,'wasmcode',code+'.wasm.br')) && fs.existsSync(path.join(game,'game.js')),'缺少小游戏代码')
    ensure(!kit.network.preload?.preloadList?.length,'意外的预下载清单')
    const art=catalog(game)
    const expected=[key,...art.map(x=>x.key)].map(k=>k.slice('wxgame/'.length)).sort()
    ensure(JSON.stringify(files(path.join(dir,'wxgame')).sort())===JSON.stringify(expected),'归档含有额外文件')
    for(const a of art){
        const f=plain(path.join(dir,a.key))
        ensure(fs.statSync(f).size===a.bytes && sha(f)===a.sha256,'增量图片校验失败 '+a.key)
    }
    const file=plain(path.join(dir,key)), size=fs.statSync(file).size
    ensure(size>0 && size===Number(data.isCompressed?data.optFileSize:data.fileSize),'资源长度不一致')
    const extra=art.length?{art,artBytes:art.reduce((s,a)=>s+a.bytes,0)}:{}
    return {key,bytes:size,sha256:sha(file),url:cdn+'/'+path.basename(key),...extra,...digest(game)}
}
export function archive(base,source,note,role='测试',revision=null,reports=null) {
    const label=text(path.join(source,'version.txt'))
    const match=/^v(\d+\.\d+\.\d+) \(Build (\d{3,})\)$/.exec(label)
    ensure(match,'缺少构建版本号')
    const [,version,number]=match,id=version+'_'+number
    const dest=path.join(base,id)
    ensure(!fs.existsSync(dest),'已存在历史版本 '+id+'，请从历史列表选择')
    const temp=fs.mkdtempSync(path.join(base,'.stage-'))
    const kit=json(path.join(source,'minigame/wx-game-kit/config.json'))
    ensure(kit.loadingPage.textConfig.initText.includes(label),'加载页版本不一致')
    const name=kit.launch.data.fileMD5+'.data.bin'
    ensure(resourcePattern.test(prefix+'/'+name),'资源名无效')
    const src=path.join(source,'minigame')
    files(src)
    fs.cpSync(src,path.join(temp,'minigame'),{recursive:true,filter:f=>!['project.private.config.json','.plugincache','.git','node_modules'].includes(path.basename(f))})
    fs.mkdirSync(path.join(temp,prefix),{recursive:true})
    fs.copyFileSync(path.join(source,'webgl',name),path.join(temp,prefix,name))
    const objects=catalog(src)
    ensure(objects.length || !fs.existsSync(path.join(source,'art')),'缺少增量图片清单')
    if(objects.length){
        ensure(json(path.join(src,'ps-art.json')).label===label,'增量清单版本不一致')
        const art=plain(path.join(source,'art'))
        fs.mkdirSync(path.join(temp,prefix,'art'))
        for(const a of objects) fs.copyFileSync(plain(path.join(art,path.basename(a.key))),path.join(temp,a.key))
    }
    const art = path.join(source,'art-report.json')
    if (fs.existsSync(art)) fs.copyFileSync(art,path.join(temp,'art-report.json'))
    const m={id,app,envId,version,number,label,note,role,revision,created:now(),updated:now(),status:'已归档',events:[],...inspect(temp)}
    if(reports){
        const index=json(path.join(src,'ps-art.json'))
        ensure(index.files.every(i=>i.phase && i.paths && i.deps),'不是 AB 构建')
        const summary=json(plain(path.join(reports,'summary.json')))
        ensure(summary.id===id && summary.sizes['全部 AB']===m.artBytes &&
            summary.sizes['全量含代码']===m.bytes+m.codeBytes+m.artBytes,'AB 构建报告与文件不一致')
        m.bundleCount=index.files.length
        m.startBytes=summary.coldStart['新玩家首次到仓库（含代码和基础数据）']
        for(const f of ['summary.json','sizes.csv','包体报告.md'])
            fs.copyFileSync(plain(path.join(reports,f)),path.join(temp,f))
        if(id!=='1.0.0_017' && fs.existsSync(path.join(reports,'delta.json'))){
            const d=json(plain(path.join(reports,'delta.json')))
            ensure(d.to===id && d.from==='1.0.0_017' && d.full===m.bytes+m.artBytes,'增量对比版本异常')
            m.baseline=d.from
            m.deltaBytes=d.cdn
            m.reused=d.unchanged
            m.updateBytes=d.routes[0].cdn
            for(const f of ['delta.json','delta.csv','更新对比.md'])
                fs.copyFileSync(plain(path.join(reports,f)),path.join(temp,f))
        }
    }
    save(path.join(temp,'manifest.json'),m)
    fs.renameSync(temp,dest)
    return m
}
function load(id) {
    ensure(idPattern.test(id),'无效构建编号')
    const m=json(path.join(plain(path.join(home,id)),'manifest.json'))
    ensure(m.id===id && m.app===app && m.envId===envId && id===m.version+'_'+m.number && resourcePattern.test(m.key),'归档信息异常')
    return m
}
function history() {
    return fs.readdirSync(home).filter(id=>idPattern.test(id)).filter(id=>{
        const m=json(path.join(plain(path.join(home,id)),'manifest.json'))
        return m.app===app && m.envId===envId
    }).map(load).sort((a,b)=>Number(b.number)-Number(a.number))
}
function check(m) {
    const actual=inspect(path.join(home,m.id))
    ensure(JSON.stringify(m.art)===JSON.stringify(actual.art),'增量归档清单不一致')
    for(const k of Object.keys(actual))
        ensure(JSON.stringify(m[k])===JSON.stringify(actual[k]),'归档校验失败 '+m.id+' '+k)
}
function record(m,status,keepRetirementDate=false) {
    const time=now()
    m.status=status
    if(!keepRetirementDate) m.updated=time
    m.events.push({time,status,role:m.role})
    save(path.join(home,m.id,'manifest.json'),m)
    console.log(m.id+' '+status)
}
const artPattern=/^wxgame\/PatternSanctuary\/art\/[a-f0-9]{64}\.bin$/
function resource(m,key) { return m.key===key ? m : m.art?.find(item=>item.key===key) }
export function scan(all,remote,time=Date.now()) {
    const keep=all.filter(m=>m.stable || ['体验','正式'].includes(m.role))
        .sort((a,b)=>Number(b.number)-Number(a.number)).filter(m=>m.role==='退役').slice(0,2)
    return remote.filter(r=>resourcePattern.test(r.key)||artPattern.test(r.key)).map(r=>{
        const refs=all.filter(m=>resource(m,r.key))
        let reason='未归档，保留'
        if(refs.length){
            const days=refs.some(m=>m.production)?30:7
            const dates=[r.lastModified,...refs.map(m=>m.updated)].map(s=>Date.parse(s))
            reason=refs.some(m=>m.role!=='退役')?'仍有版本保护':
                refs.some(m=>keep.includes(m))?'保留最近两个稳定备份':
                refs.some(m=>resource(m,r.key).bytes!==Number(r.size))?'大小不符，保留':
                !(time-Math.max(...dates)>=days*86400000)?'退役保护期 '+days+' 天':'可清理'
        }
        return {key:r.key,size:Number(r.size),etag:r.eTag||'',modified:r.lastModified,ids:refs.map(m=>m.id).join(', '),reason}
    })
}

function run(exe,args,options={}) {
    const result=spawnSync(exe,args,{cwd:home,encoding:'utf8',timeout:180000,windowsHide:true,
        maxBuffer:8*1024*1024,stdio:['ignore','pipe','pipe'],...options})
    const out=stripVTControlCharacters(result.stdout||'')
    const log=out+'\n'+stripVTControlCharacters(result.stderr||'')
    if(/service port disabled|服务端口已关闭/i.test(log)) throw Error('微信开发者工具 → 设置 → 安全设置 → 开启服务端口，再重试')
    if(result.error) throw result.error
    if(result.status!==0 || /\[error\]|^× /im.test(log)) {
        const plugin=log.match(/get plugin\(id:\s*(wx[0-9a-f]{16}),\s*version:\s*([0-9.]+)\) failed,\s*permission den(y|ied)/i)
        if(plugin) throw Error('小游戏 '+app+' 缺少插件 '+plugin[1]+'（版本 '+plugin[2]+'）的使用权限，请在微信开发者工具中按提示添加插件后重新预览')
        if(/登录用户不是该小程序的开发者|not (?:a |the )?developer of (?:this|the) (?:mini ?program|mini ?game)/i.test(log))
            throw Error('微信开发者工具当前账号没有 '+app+' 的开发权限。请核对 AppID，切换管理员微信或在后台添加开发者后重试')
        if(/login|登录|identity|credential/i.test(log)) throw Error('授权失效或登录失败，请重新登录对应 CLI')
        throw Error(path.basename(exe)+' '+args[0]+' 失败，退出码 '+result.status+'。请检查网络、权限和工具版本')
    }
    return out.trim()
}
function cloud(...args) {
    ensure(fs.existsSync(cli),'缺少 CloudBase CLI，参见 Tools/WeChatRelease.md')
    const out=run(process.execPath,[cli,'hosting',...args,'-e',envId,'--json'],{env:{...process.env,CI:'1'}})
    const result=JSON.parse(out)
    ensure(!result.error && result.success!==false,'CloudBase 操作失败')
    return result.data
}
function list() {
    const rows=cloud('list',prefix+'/')
    ensure(Array.isArray(rows) && rows.every(r=>typeof r.key==='string'),'腾讯云目录返回格式异常')
    return rows
}
// cli.bat forwards arguments through cmd. Keep user strings out of the command line syntax.
function wx(...args) {
    ensure(fs.existsSync(wechat),'未找到微信工具，请设置 PS_WX_CLI')
    const env={...process.env}
    const command=[wechat,...args].map((arg,i)=>{
        ensure(!/["%\r\n^&|<>]/.test(arg),'微信 CLI 参数包含不支持的特殊字符，请修改备注或路径')
        env['PS_WX_ARG'+i]=arg
        return '"%PS_WX_ARG'+i+'%"'
    }).join(' ')
    return run(process.env.ComSpec||'cmd.exe',['/d','/v:off','/s','/c','"'+command+'"'],{env,windowsVerbatimArguments:true})
}
function checkWX() {
    const out=wx('islogin','--lang','en')
    ensure(/"login"\s*:\s*true|"islogin"\s*:\s*true|^true$/im.test(out),'请先在微信开发者工具扫码登录')
}
async function verify(m) {
    const r=await fetch(m.url,{redirect:'error',signal:AbortSignal.timeout(120000)})
    ensure(r.ok && hash(new Uint8Array(await r.arrayBuffer()))===m.sha256,'公网资源校验失败 '+m.key)
}
export async function deploy(m,rows,upload,verifyRemote,sleep=wait) {
    if(!rows.some(r=>r.key===m.key)) upload()
    else console.log('已存在同名资源，不覆盖，核对内容')
    return verifyWithRetry(m,verifyRemote,sleep)
}
async function verifyWithRetry(m,verifyRemote,sleep){
    for(let n=0;;n++){
        try { await verifyRemote(m); return }
        catch(error){if(n===3) throw error; await sleep(2000*(n+1))}
    }
}
// Only reuse a completed public verification if the remote object identity still matches.
function identity(file,row) {
    if(!row || Number(row.size)!==file.bytes || !row.eTag || !row.lastModified) return null
    return hash(JSON.stringify([envId,file.url,file.sha256,file.bytes,row.eTag,row.lastModified]))
}
export function planObjects(m,rows) {
    const objects=[...(m.art||[]),m], known=new Map(rows.map(r=>[r.key,r]))
    const missing=objects.filter(o=>!known.has(o.key))
    for(const item of objects){
        const remote=known.get(item.key)
        if(remote) ensure(Number(remote.size)===item.bytes,'远端同名文件长度不符，停止发布 '+item.key)
    }
    return {objects,known,missing,bytes:missing.reduce((s,o)=>s+o.bytes,0)}
}
function describePlan(m,rows){
    const plan=planObjects(m,rows)
    console.log('云端缺少 '+plan.missing.length+' 个文件，待上传 '+(plan.bytes/1e6).toFixed(3)+' MB')
    return plan
}
export async function syncObjects(m,rows,receipts,upload,refresh,verifyRemote=verify) {
    const {objects,known,missing}=planObjects(m,rows)
    if(missing.length){
        await upload(missing)
        rows=await refresh()
    }
    const current=new Map(rows.map(r=>[r.key,r]))
    let downloaded=0,uploaded=0
    for(const item of objects){
        const stamp=identity(item,current.get(item.key))
        if(!known.has(item.key)) uploaded+=item.bytes
        else if(stamp && stamp===receipts[item.key]) continue
        await verifyWithRetry(item,verifyRemote,wait)
        downloaded+=item.bytes
        if(stamp) receipts[item.key]=stamp
    }
    return {uploaded,downloaded}
}
function uploadObjects(m,objects) {
    for(const parent of new Set(objects.map(o=>path.posix.dirname(o.key)))){
        const dir=fs.mkdtempSync(path.join(home,'.deploy-'))
        try {
            for(const o of objects.filter(o=>path.posix.dirname(o.key)===parent)){
                const file=path.join(dir,path.basename(o.key))
                fs.copyFileSync(path.join(home,m.id,o.key),file)
                ensure(sha(file)===o.sha256,'上传副本校验失败')
            }
            cloud('deploy',dir,parent,'--retry-count','3')
        } finally {
            for(const file of fs.readdirSync(dir)) fs.unlinkSync(path.join(dir,file))
            fs.rmdirSync(dir)
        }
    }
}
export function savePreview(qr,dir) {
    ensure(fs.existsSync(qr),'未获得微信二维码')
    const bytes=fs.readFileSync(qr)
    // Some Windows DevTools versions return JPEG even with a .png output path.
    const png=bytes.subarray(0,8).equals(Buffer.from('89504e470d0a1a0a','hex'))
    const jpeg=bytes.subarray(0,3).equals(Buffer.from('ffd8ff','hex')) &&
        bytes.subarray(-2).equals(Buffer.from('ffd9','hex'))
    ensure(png || jpeg,'微信二维码格式异常')
    fs.renameSync(qr,path.join(dir,png?'preview.png':'preview.jpg'))
    const previous=path.join(dir,png?'preview.jpg':'preview.png')
    if(fs.existsSync(previous))fs.unlinkSync(previous)
}
function publishWX(m,mode) {
    const dir=path.join(home,m.id)
    // The IDE writes private settings on open. Never open the immutable archive.
    const job=path.join(home,'.wx-'+m.id)
    fs.mkdirSync(job,{recursive:true})
    plain(job)
    const game=path.join(job,'minigame')
    if(!fs.existsSync(game))fs.cpSync(path.join(dir,'minigame'),game,{recursive:true})
    // The IDE may add files. Never upload a changed copy or discard user edits.
    if(digest(game).codeHash!==m.codeHash){
        const backup=fs.mkdtempSync(path.join(home,'.ide-backup-'))
        fs.renameSync(game,path.join(backup,'minigame'))
        console.log('已保留开发工具修改的副本 '+backup)
        fs.cpSync(path.join(dir,'minigame'),game,{recursive:true})
    }
    ensure(digest(game).codeHash===m.codeHash,'微信代码包副本校验失败')
    const info=path.join(job,randomUUID()+'.json'),qr=path.join(job,randomUUID()+'.png')
    const options=mode==='preview'?['--qr-format','image','--qr-output',qr]:
        ['--version',m.version,'--desc','Build '+m.number+' '+m.note]
    wx(mode,'--project',game,'--info-output',info,...options)
    if(mode==='preview'){
        savePreview(qr,dir)
    } else {
        ensure(fs.existsSync(info),'微信上传结果未确认，请先在后台核对，避免重复上传')
        const result=json(info)
        ensure(result && !result.error && !result.errCode && !result.errcode,'微信上传失败，请核对后台')
        fs.renameSync(info,path.join(dir,'upload.json'))
    }
}
function latestExport() {
    const pointer=path.join(builds,'WeChatLatest.txt')
    const name=fs.existsSync(pointer)?text(pointer):'WeChat-Optimized'
    ensure(/^WeChat-Optimized(?:-\d{8}-\d{6})?$/.test(name),'导出目录名异常')
    return plain(path.join(builds,name))
}
export function nextNumber(root=builds,counter=text(path.join(tools,'WeChatBuild.txt'))){
    ensure(/^\d+$/.test(counter),'构建计数器异常')
    let last=Number(counter)
    for(const [folder,pattern] of [['',/^AsyncTrial-(\d+)$/],['Baselines',/^\d+\.\d+\.\d+_(\d+)$/],['Releases',/^\d+\.\d+\.\d+_(\d+)$/]]){
        const dir=path.join(root,folder)
        if(!fs.existsSync(dir))continue
        for(const item of fs.readdirSync(dir,{withFileTypes:true})){
            const match=pattern.exec(item.name)
            if(item.isDirectory() && match)last=Math.max(last,Number(match[1]))
        }
    }
    ensure(last<999999,'构建编号超出范围')
    return last+1
}
function bundleArchive(number,version,note,rev){
    const work=plain(path.join(builds,'AsyncTrial-'+number))
    const src=plain(path.join(work,'Export'))
    const id=version+'_'+number
    ensure(text(path.join(src,'version.txt'))==='v'+version+' (Build '+number+')','导出版本与发布请求不一致')
    const expected=json(plain(path.join(work,'Distribution',id,'manifest.json')))
    const kit=json(path.join(src,'minigame/wx-game-kit/config.json'))
    ensure(expected.id===id && expected.codeHash===digest(path.join(src,'minigame')).codeHash &&
        expected.sha256===sha(plain(path.join(src,'webgl',kit.launch.data.fileMD5+'.data.bin'))),'AB 导出文件已变化')
    if(id==='1.0.0_017'){
        const baseline=json(path.join(builds,'Baselines',id,'manifest.json'))
        ensure(baseline.codeHash===expected.codeHash && baseline.sha256===expected.sha256,'与 Build 017 基准不一致')
    }
    return archive(home,src,note,'测试',rev,work)
}
function build(q) {
    const version=text(path.join(project,'ProjectSettings/ProjectSettings.asset')).match(/^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$/m)?.[1]
    ensure(version===q.version,'版本号未同步，请保存团结引擎 Player 设置')
    const rev={commit:git('rev-parse','HEAD'),dirty:git('status','--porcelain','--','.')!==''}
    const bundled=path.join(os.homedir(),'.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe')
    const shell=process.env.PS_WX_PWSH||(fs.existsSync(bundled)?bundled:'pwsh.exe')
    const next=nextNumber()
    if(q.bundles===true){
        ensure(!q.incremental,'不能混用图片增量和 AB 模式')
        const number=String(next).padStart(3,'0')
        console.log('本地构建 AB · v'+version+' Build '+number)
        run(shell,['-NoProfile','-File',path.join(tools,'Bundles/Build.ps1'),'-Editor',q.editor,'-BuildNumber',number],
            {cwd:project,timeout:0,stdio:['ignore','inherit','inherit']})
        const m=bundleArchive(number,version,q.note,rev)
        check(m)
        save(path.join(tools,'WeChatBuild.txt'),next)
        return m
    }
    run(shell,['-NoProfile','-File',path.join(tools,'BuildWeChat.ps1'),'-Editor',q.editor,'-ReleasePid',String(process.pid),'-MinimumBuildNumber',String(next),...(q.incremental===true?['-Incremental']:[])],
        {cwd:project,timeout:0,stdio:['ignore','inherit','inherit']})
    const source=latestExport()
    ensure((q.incremental===true)===fs.existsSync(path.join(source,'minigame/ps-art.json')),'构建与增量选项不一致')
    return archive(home,source,q.note,'测试',rev)
}
async function execute(q) {
    const {action,id,mode}=q
    if(action==='import017' && mode==='local'){
        const baseline=bundleArchive('017','1.0.0','Build 017 · AB 本地对比基准',null)
        check(baseline)
        record(baseline,'本地基准已归档')
        return
    }
    if(offline && !(action==='import'||action==='role'||(['new','reuse'].includes(action)&&mode==='local')))
        throw Error('离线模式，请先配置 Tools/WeChatTarget.json 并重新构建')
    if(action==='import'){
        const src=latestExport()
        const m=archive(home,src,'本地已有构建')
        check(m)
        record(m,'已导入本地版本')
        return
    }
    if(action==='check'){
        let failed=false
        for(const [name,test] of [['微信',checkWX],['腾讯云',list]]){
            try { test(); console.log(name+' 已连接') }
            catch(e){failed=true;console.log(name+' '+e.message)}
        }
        ensure(!failed,'请完成以上配置，再检查连接')
        return
    }
    if(action==='login'){
        run(process.execPath,[cli,'login','--flow','web'],{timeout:300000})
        console.log('腾讯云授权完成')
        return
    }
    if(action==='plan'){
        const m=load(id)
        check(m)
        const plan=describePlan(m,list())
        const files=m.art?json(path.join(home,id,'minigame/ps-art.json')).files:[]
        for(const o of plan.missing){
            const name=o===m?'基础数据':files.find(f=>o.key.endsWith('/'+f.hash+'.bin'))?.key
            console.log((name||o.key)+'  '+(o.bytes/1e6).toFixed(3)+' MB')
        }
        console.log('只读清单检查完成。未上传文件，未下载公网资源校验。')
        return
    }
    if(action==='role'){
        const m=load(id)
        ensure(['测试','体验','审核','正式','退役'].includes(q.role),'未知状态')
        if(q.role==='正式')m.production=true
        if(['体验','正式'].includes(q.role))m.stable=true
        m.role=q.role
        record(m,'本地标记为'+q.role)
        return
    }
    if(action==='scan'||action==='delete'){
        const rows=scan(history(),list())
        const report=path.join(home,'scan.json')
        if(action==='delete'){
            const previous=json(report)
            const row=rows.find(r=>r.key===q.key)
            ensure(row && row.reason==='可清理' && row.etag && Date.now()-Date.parse(previous.time)<600000 &&
                previous.rows.some(r=>JSON.stringify(r)===JSON.stringify(row)),'清理条件已变化，请重新扫描')
            const refs=history().filter(m=>resource(m,row.key))
            ensure(refs.length,'缺少资源归档')
            for(const m of refs) check(m)
            await verify(resource(refs[0],row.key))
            cloud('delete',row.key,'--yes')
            ensure(!list().some(r=>r.key===row.key),'删除未确认，请重新扫描')
            // Removing one file must not restart the retirement period for its siblings.
            for(const m of refs) record(m,'已清理 '+row.key+'，本地归档保留',true)
            rows.splice(rows.indexOf(row),1)
        }
        save(report,{time:now(),rows})
        console.log('已扫描 '+rows.length+' 个微信资源')
        return
    }
    ensure(['new','reuse'].includes(action) && ['local','cloud','preview','upload'].includes(mode),'未知操作')
    if(mode==='preview'||mode==='upload'){
        console.log('检查微信和腾讯云授权')
        checkWX();list()
    }
    const m=action==='new'?build(q):load(id)
    try {
        check(m)
        if(m.bundleCount){
            console.log(m.bundleCount+' 个 AB，CDN 全量 '+((m.bytes+m.artBytes)/1e6).toFixed(3)+' MB')
            if(m.baseline)console.log('对比 '+m.baseline+'，可复用 '+m.reused+' 个 AB，预计新增 CDN '+(m.deltaBytes/1e6).toFixed(3)+' MB。实际同步按云端文件清单执行。')
        }
        if(mode==='local'){record(m,'本地校验通过');return}
        if(m.role==='退役' && mode!=='cloud') m.role='测试'
        record(m,'正在核对腾讯云')
        const rows=list()
        const receiptFile=path.join(home,'verified-'+hash(envId+cdn)+'.json')
        const receipts=fs.existsSync(receiptFile)?json(plain(receiptFile)):{}
        describePlan(m,rows)
        const stats=await syncObjects(m,rows,receipts,items=>uploadObjects(m,items),list)
        save(receiptFile,receipts)
        record(m,'云资源校验通过，上传 '+stats.uploaded+' 字节，公网校验下载 '+stats.downloaded+' 字节')
        if(mode==='cloud'){
            console.log(m.url)
            return
        }
        if(mode==='upload' && m.role==='测试')m.role='待核对'
        record(m,mode==='preview'?'正在生成预览码':'正在上传微信开发版')
        publishWX(m,mode)
        record(m,mode==='preview'?'预览码已生成':'开发版已上传，请核对后台体验版')
        try {
            save(path.join(home,'scan.json'),{time:now(),rows:scan(history(),list())})
        } catch {console.log('云端清单刷新失败，可在云端资源页重新扫描')}
    }catch(error){
        record(m,'失败：'+error.message)
        throw error
    }
}
function main(request) {
    fs.mkdirSync(home,{recursive:true})
    plain(home)
    const lock=path.join(home,'release.lock')
    if(fs.existsSync(lock)){
        let alive=true
        const pid=Number(text(lock))
        if(Number.isInteger(pid)&&pid>0){
            try { process.kill(pid,0) } catch(e){if(e.code==='ESRCH')alive=false}
        }
        ensure(!alive,'已有发布任务正在执行')
        fs.unlinkSync(lock)
    }
    fs.writeFileSync(lock,String(process.pid),{flag:'wx'})
    try {
        const q=json(request)
        if(path.dirname(path.resolve(request))===home && /^request-[0-9a-f]{32}\.json$/.test(path.basename(request)))fs.unlinkSync(request)
        ensure(typeof q.note==='string' && q.note.length<=120 && !/["%\r\n^&|<>]/.test(q.note),'请使用 120 字以内的单行备注，避免命令行特殊符号')
        return execute(q).finally(()=>fs.unlinkSync(lock))
    }catch(e){fs.unlinkSync(lock);throw e}
}
if(process.argv[1] && path.resolve(process.argv[1])===fileURLToPath(import.meta.url)){
    try {
        await main(process.argv[2])
        console.log('完成')
    }catch(e){
        console.error(e.message)
        process.exitCode=1
    }
}
