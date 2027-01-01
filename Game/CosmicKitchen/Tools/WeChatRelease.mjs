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
const project = path.dirname(tools), root = path.resolve(project, '../..')
const builds = path.join(root,'Builds'), home = path.join(builds,'Releases')
const app = 'wx4d0797dc944ba5d2', envId = 'professional-lemur-d6cb0bad33167'
const cdn = 'https://'+envId+'-1566952428.tcloudbaseapp.com/wxgame'
const cli = path.join(builds,'ReleaseTools/node_modules/@cloudbase/cli/bin/tcb')
const wechat = process.env.CK_WX_CLI || 'C:/Program Files (x86)/Tencent/微信web开发者工具/cli.bat'
const text = p => fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'').trim()
const json = p => JSON.parse(text(p))
const ensure = (condition,message) => { if (!condition) throw Error(message) }
const now = () => new Date().toISOString()
const hash = bytes => createHash('sha256').update(bytes).digest('hex')
const sha = file => hash(fs.readFileSync(file))
const idPattern = /^\d+\.\d+\.\d+_\d{3,}$/
const resourcePattern = /^wxgame\/[0-9a-f]{16,32}\.data\.bin$/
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
    const r=spawnSync('git',args,{cwd:root,encoding:'utf8',windowsHide:true})
    return r.status===0?r.stdout.trim():null
}
function lobbyPath(kit) {
    const paths=kit.network.preload?.preloadList ?? []
    ensure(Array.isArray(paths) && paths.length<=1,'预下载清单异常')
    if(!paths.length)return null
    ensure(typeof paths[0]==='string' && /^StreamingAssets\/lobby-[0-9a-f]{32}\.bundle$/.test(paths[0])
        && !kit.network.streamingCDN && !kit.fileSystem?.streamingPrefix,'大厅资源路径异常')
    return paths[0]
}
export function inspect(dir) {
    const game=path.join(dir,'minigame')
    const config=json(path.join(game,'project.config.json'))
    const kit=json(path.join(game,'wx-game-kit/config.json'))
    ensure(config.appid===app && kit.project.app.appID===app && config.compileType==='game' && config.setting.urlCheck===true,'微信项目或域名校验配置异常')
    const data=kit.launch.data, code=kit.launch.code.fileMD5
    const key='wxgame/'+data.fileMD5+'.data.bin'
    ensure(resourcePattern.test(key) && kit.network.dataFileCDN.replace(/\/$/,'')===cdn && !data.subPrefix && !data.loadFromSubpackage,'云端资源地址错误')
    ensure(/^[a-f0-9]{16,32}$/.test(code) && fs.existsSync(path.join(game,'wasmcode',code+'.wasm.br')) && fs.existsSync(path.join(game,'game.js')),'缺少小游戏代码')
    const lobby=lobbyPath(kit), expected=[path.basename(key)], extra={}
    if(lobby){
        expected.push(lobby)
        const file=plain(path.join(dir,'wxgame',lobby))
        const checksum=sha(file)
        ensure(lobby==='StreamingAssets/lobby-'+checksum.slice(0,32)+'.bundle','大厅资源哈希不一致')
        extra.lobby={key:'wxgame/'+lobby,url:cdn+'/'+lobby,sha256:checksum,bytes:fs.statSync(file).size}
    }
    ensure(JSON.stringify(files(path.join(dir,'wxgame')).sort())===JSON.stringify(expected.sort()),'归档的 wxgame 目录包含额外文件')
    const file=plain(path.join(dir,key)), size=fs.statSync(file).size
    ensure(size>0 && size===Number(data.isCompressed?data.optFileSize:data.fileSize),'资源长度不一致')
    return {key,bytes:size,sha256:sha(file),url:cdn+'/'+path.basename(key),...extra,...digest(game)}
}
export function archive(base,source,note,role='测试',revision=null) {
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
    ensure(resourcePattern.test('wxgame/'+name),'资源名无效')
    const src=path.join(source,'minigame')
    files(src)
    fs.cpSync(src,path.join(temp,'minigame'),{recursive:true,filter:f=>!['project.private.config.json','.plugincache','.git','node_modules'].includes(path.basename(f))})
    fs.mkdirSync(path.join(temp,'wxgame'))
    fs.copyFileSync(path.join(source,'webgl',name),path.join(temp,'wxgame',name))
    const lobby=lobbyPath(kit)
    if(lobby){
        fs.mkdirSync(path.join(temp,'wxgame','StreamingAssets'))
        fs.copyFileSync(plain(path.join(source,'webgl',lobby)),path.join(temp,'wxgame',lobby))
    }
    const m={id,app,version,number,label,note,role,revision,created:now(),updated:now(),status:'已归档',events:[],...inspect(temp)}
    save(path.join(temp,'manifest.json'),m)
    fs.renameSync(temp,dest)
    return m
}
function load(id) {
    ensure(idPattern.test(id),'无效构建编号')
    const m=json(path.join(plain(path.join(home,id)),'manifest.json'))
    ensure(m.id===id && m.app===app && id===m.version+'_'+m.number && resourcePattern.test(m.key),'归档信息异常')
    return m
}
const history=()=>fs.readdirSync(home).filter(id=>idPattern.test(id)).map(load).sort((a,b)=>Number(b.number)-Number(a.number))
function check(m) {
    const actual=inspect(path.join(home,m.id))
    for(const k of new Set([...Object.keys(actual),'lobby']))
        ensure(JSON.stringify(m[k])===JSON.stringify(actual[k]),'归档校验失败 '+m.id+' '+k)
}
function record(m,status) {
    m.status=status
    m.updated=now()
    m.events.push({time:m.updated,status,role:m.role})
    save(path.join(home,m.id,'manifest.json'),m)
    console.log(m.id+' '+status)
}
export function scan(all,remote,time=Date.now()) {
    const keep=all.filter(m=>m.stable || ['体验','正式'].includes(m.role))
        .sort((a,b)=>Number(b.number)-Number(a.number)).filter(m=>m.role==='退役').slice(0,2)
    return remote.filter(r=>resourcePattern.test(r.key)).map(r=>{
        const refs=all.filter(m=>m.key===r.key)
        let reason='未归档，保留'
        if(refs.length){
            const days=refs.some(m=>m.production)?30:7
            const dates=[r.lastModified,...refs.map(m=>m.updated)].map(s=>Date.parse(s))
            reason=refs.some(m=>m.role!=='退役')?'仍有版本保护':
                refs.some(m=>keep.includes(m))?'保留最近两个稳定备份':
                refs.some(m=>m.bytes!==Number(r.size))?'大小不符，保留':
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
    const rows=cloud('list','wxgame/')
    ensure(Array.isArray(rows) && rows.every(r=>typeof r.key==='string'),'腾讯云目录返回格式异常')
    return rows
}
// cli.bat forwards arguments through cmd. Keep user strings out of the command line syntax.
function wx(...args) {
    ensure(fs.existsSync(wechat),'未找到微信工具，请设置 CK_WX_CLI')
    const env={...process.env}
    const command=[wechat,...args].map((arg,i)=>{
        ensure(!/["%\r\n^&|<>]/.test(arg),'微信 CLI 参数包含不支持的特殊字符，请修改备注或路径')
        env['CK_ARG'+i]=arg
        return '"%CK_ARG'+i+'%"'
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
    for(let n=0;;n++){
        try { await verifyRemote(m); return }
        catch(error){if(n===3) throw error; await sleep(2000*(n+1))}
    }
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
        ensure(fs.existsSync(qr) && fs.readFileSync(qr).subarray(1,4).toString()==='PNG','未获得微信二维码')
        fs.renameSync(qr,path.join(dir,'preview.png'))
    } else {
        ensure(fs.existsSync(info),'微信上传结果未确认，请先在后台核对，避免重复上传')
        const result=json(info)
        ensure(result && !result.error && !result.errCode && !result.errcode,'微信上传失败，请核对后台')
        fs.renameSync(info,path.join(dir,'upload.json'))
    }
}
function build(q) {
    const version=text(path.join(project,'ProjectSettings/ProjectSettings.asset')).match(/^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$/m)?.[1]
    ensure(version===q.version,'版本号未同步，请保存团结引擎 Player 设置')
    const rev={commit:git('rev-parse','HEAD'),dirty:git('status','--porcelain','--','Game/CosmicKitchen')!==''}
    const bundled=path.join(os.homedir(),'.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe')
    const shell=process.env.CK_PWSH||(fs.existsSync(bundled)?bundled:'pwsh.exe')
    run(shell,['-NoProfile','-File',path.join(tools,'BuildWeChat.ps1'),'-Editor',q.editor,'-ReleasePid',String(process.pid)],
        {cwd:project,timeout:0,stdio:['ignore','inherit','inherit']})
    return archive(home,path.join(builds,'WeChat-Optimized'),q.note,'测试',rev)
}
async function execute(q) {
    const {action,id,mode}=q
    if(action==='import'){
        const src=path.join(builds,'WeChat-Optimized')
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
            const refs=history().filter(m=>m.key===row.key)
            for(const m of refs){check(m); await verify(m)}
            cloud('delete',row.key,'--yes')
            ensure(!list().some(r=>r.key===row.key),'删除未确认，请重新扫描')
            for(const m of refs)record(m,'云端已清理，本地归档保留')
            rows.splice(rows.indexOf(row),1)
        }
        save(report,{time:now(),rows})
        console.log('已扫描 '+rows.length+' 个微信资源')
        return
    }
    ensure(['new','reuse'].includes(action) && ['local','preview','upload'].includes(mode),'未知操作')
    if(mode!=='local'){
        console.log('检查微信和腾讯云授权')
        checkWX();list()
    }
    const m=action==='new'?build(q):load(id)
    try {
        check(m)
        if(mode==='local'){record(m,'本地校验通过');return}
        if(m.role==='退役') m.role='测试'
        record(m,'正在核对腾讯云')
        const rows=list()
        for(const item of [m.lobby,m].filter(Boolean)){
            await deploy(item,rows,()=>{
                // Upload only the missing file, never a sibling that already exists remotely.
                const dir=fs.mkdtempSync(path.join(home,'.deploy-'))
                const file=path.join(dir,path.basename(item.key))
                try {
                    fs.copyFileSync(path.join(home,m.id,item.key),file)
                    ensure(sha(file)===item.sha256,'上传副本校验失败')
                    cloud('deploy',dir,path.posix.dirname(item.key),'--retry-count','3')
                } finally {
                    if(fs.existsSync(file))fs.unlinkSync(file)
                    fs.rmdirSync(dir)
                }
            },verify)
        }
        record(m,'公网 SHA256 校验通过')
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
