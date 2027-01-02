// node --test Tools/WeChatRelease.test.mjs
import test from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import os from 'node:os'
import {fileURLToPath} from 'node:url'
import {spawnSync} from 'node:child_process'
import {app,cdn} from './WeChatTarget.mjs'
import {archive,inspect,scan,deploy,planObjects,syncObjects,savePreview} from './WeChatRelease.mjs'

test('AB plan and sync share the same missing files and reject size conflicts',async()=>{
    const items=['hero','boss','base'].map((key,i)=>({key,bytes:i+1}))
    const m={...items[2],art:items.slice(0,2)}
    const rows=items.map(({key,bytes})=>({key,size:bytes}))
    assert.equal(planObjects(m,[]).bytes,6)
    assert.equal(planObjects(m,rows).bytes,0)
    assert.throws(()=>planObjects(m,[{key:'hero',size:4}]),/长度不符/)
    const partial=[rows[0],rows[2]]
    assert.equal(planObjects(m,partial).bytes,2)
    const result=await syncObjects(m,partial,{},batch=>assert.deepEqual(batch,[items[1]]),()=>rows,async()=>{})
    assert.equal(result.uploaded,2)
})

test('DevTools JPEG in a .png file replaces stale preview, invalid output is rejected',t=>{
    const {dir}=fixture(t)
    const qr=path.join(dir,'output.png')
    fs.writeFileSync(path.join(dir,'preview.png'),'old')
    const jpeg=Buffer.from('ffd8ffe000104a464946ffd9','hex')
    fs.writeFileSync(qr,jpeg)
    savePreview(qr,dir)
    assert.deepEqual(fs.readFileSync(path.join(dir,'preview.jpg')),jpeg)
    assert.equal(fs.existsSync(path.join(dir,'preview.png')),false)
    fs.writeFileSync(qr,'invalid')
    assert.throws(()=>savePreview(qr,dir),/格式异常/)
})

const key='wxgame/PatternSanctuary/0123456789abcdef.data.bin'
const old='2025-01-01T00:00:00Z', day=86400000
const rows=[{key,size:4,lastModified:old,eTag:'hash'}]
const retired={role:'退役',number:'003',id:'0.1.3_003',key,bytes:4,updated:old}
const reason=(items,age=31)=>scan(items,rows,Date.parse(old)+day*age)[0].reason

test('unknown, shared, active, old production and rollback assets',()=>{
    assert.notEqual(reason([]),'可清理')
    for(const role of ['审核','体验','正式','测试','待核对']) {
        assert.notEqual(reason([retired,{...retired,role}]),'可清理')
    }
    assert.notEqual(reason([retired],6),'可清理')
    assert.equal(reason([retired],7),'可清理')
    assert.notEqual(reason([{...retired,production:true}],29),'可清理')
    assert.notEqual(reason([{...retired,updated:'bad'}]),'可清理')
    const stable=[3,4,5].map(i=>({...retired,stable:true,number:String(i),key:i===3?key:key.replace('0',String(i))}))
    assert.notEqual(reason(stable.slice(0,2)),'可清理')
    assert.equal(reason(stable),'可清理')
    assert.deepEqual(scan([],['wxgame/../x','index.html','wxgame/sub/a.bin'].map(key=>({key}))),[])
})

test('no overwrite, bounded retry, fail closed on mismatch', async()=>{
    let attempts=0, uploads=0
    await deploy(retired,[],()=>uploads++,()=>{if(++attempts<3)throw Error()},async()=>{})
    assert.equal(uploads,1)
    assert.equal(attempts,3)
    await assert.rejects(deploy(retired,rows,()=>uploads++,()=>{throw Error('mismatch')},async()=>{}),/mismatch/)
    assert.equal(uploads,1)
})

function fixture(t) {
    const dir=fs.mkdtempSync(path.join(os.tmpdir(),'release test '))
    t.after(()=>fs.rmSync(dir,{recursive:true,force:true}))
    const write=(f,s)=>{
        const file=path.join(dir,f)
        fs.mkdirSync(path.dirname(file),{recursive:true})
        fs.writeFileSync(file,typeof s==='string'?s:JSON.stringify(s))
    }
    const base='Builds/Releases', src='Builds/WeChat-Optimized/'
    const appid=app, label='v0.1.3 (Build 007)'
    const fileMD5='0123456789abcdef'
    const kit={launch:{code:{fileMD5},data:{fileMD5,fileSize:4}},project:{app:{appID:appid}},
        loadingPage:{textConfig:{initText:label}},network:{dataFileCDN:cdn}}
    write(src+'version.txt',label)
    write(src+'art-report.json',{before:512,after:256})
    write(src+'minigame/game.js','test')
    write(src+'minigame/wasmcode/'+fileMD5+'.wasm.br','test')
    write(src+'minigame/project.config.json',{appid,setting:{urlCheck:true},compileType:'game'})
    write(src+'minigame/project.private.config.json','private')
    write(src+'minigame/wx-game-kit/config.json',kit)
    write(src+'webgl/'+path.basename(key),'data')
    fs.mkdirSync(path.join(dir,base))
    const m=archive(path.join(dir,base),path.join(dir,src),'中文 内测')
    return {write,dir,src,base,m}
}
test('archive, wrong project, private files and extra upload files',t=>{
    const {dir,src,base,m,write}=fixture(t)
    const dest=path.join(dir,base,m.id)
    assert.equal(inspect(dest).sha256,m.sha256)
    assert.deepEqual(JSON.parse(fs.readFileSync(path.join(dest,'art-report.json'))),{before:512,after:256})
    assert.equal(fs.existsSync(path.join(dest,'minigame/project.private.config.json')),false)
    assert.throws(()=>archive(path.join(dir,base),path.join(dir,src),'test'),/已存在/)
    write(base+'/'+m.id+'/wxgame/extra','x')
    assert.throws(()=>inspect(dest),/额外文件/)
    write(base+'/'+m.id+'/minigame/project.config.json',{appid:'wrong'})
    assert.throws(()=>inspect(dest),/微信项目/)
})

test('Windows CLI contract: preview, upload receipt, rollback, tamper and cleanup',{skip:process.platform!=='win32'},t=>{
    const {dir,write,base,src}=fixture(t)
    const main='Tools/WeChatRelease.mjs'
    write(main,fs.readFileSync(fileURLToPath(new URL('./WeChatRelease.mjs',import.meta.url)),'utf8'))
    write('Tools/WeChatTarget.mjs',fs.readFileSync(new URL('./WeChatTarget.mjs',import.meta.url),'utf8'))
    const config={app:'wx1111111111111111',envId:'test-only',origin:'https://mock.example.org'}
    write('Tools/WeChatTarget.json',config)
    const read=f=>JSON.parse(fs.readFileSync(path.join(dir,f)))
    const kit=read(src+'minigame/wx-game-kit/config.json')
    kit.project.app.appID=config.app
    kit.network.dataFileCDN=config.origin+'/wxgame/PatternSanctuary'
    write(src+'minigame/wx-game-kit/config.json',kit)
    write(src+'minigame/project.config.json',{...read(src+'minigame/project.config.json'),appid:config.app})
    write(src+'version.txt','v0.1.3 (Build 008)')
    kit.loadingPage.textConfig.initText='v0.1.3 (Build 008)'
    write(src+'minigame/wx-game-kit/config.json',kit)
    write('offline.cjs',"global.fetch=async()=>({ok:true,arrayBuffer:async()=>Buffer.from('data')})")
    write('Builds/ReleaseTools/node_modules/@cloudbase/cli/bin/tcb',[
        "const fs=require('node:fs'),a=process.argv.slice(2),p='objects.json'",
        "let data=fs.existsSync(p)?JSON.parse(fs.readFileSync(p)):[]",
        "if(a[1]==='deploy'){if(a[3]!=='wxgame/PatternSanctuary')process.exit(2);data="+JSON.stringify(rows)+"}",
        "if(a[1]==='delete'){if(a[2]!=="+JSON.stringify(key)+"||!a.includes('--yes'))process.exit(3);data=[]}",
        "fs.writeFileSync(p,JSON.stringify(data)); console.log(JSON.stringify({data}))"
    ].join('\n'))
    write('fake wx.cmd','@echo off\r\n"'+process.execPath+'" "%~dp0fake.cjs" %*\r\n')
    write('fake.cjs',[
        "const fs=require('node:fs'),a=process.argv.slice(2), get=f=>a[a.indexOf(f)+1]",
        "if(a[0]==='islogin')console.log(JSON.stringify({login:true}))",
        "if(a[0]==='preview' && fs.existsSync('plugin-denied')){console.error('[error] 80082,get plugin(id: wxe5a48f1ed5f544b7, version: 1.3.21) failed, permission deny');process.exit(0)}",
        "if(a[0]==='preview' && fs.existsSync('no-access')){console.error('[error] 登录用户不是该小程序的开发者 (code 10)');process.exit(1)}",
        "if(a[0]==='preview')fs.writeFileSync(get('--qr-output'),Buffer.from('89504e470d0a1a0a','hex'))",
        "if(a[0]==='upload'){if(get('--version')!=='0.1.3'||get('--desc')!=='Build 008 本地已有构建')process.exit(4);fs.writeFileSync(get('--info-output'),'{}')}"
    ].join('\n'))
    const m={id:'0.1.3_008'}
    const invoke=(args,success=true)=>{
        write('q.json',{action:'reuse',id:m.id,note:'',...args})
        const r=spawnSync(process.execPath,['--require',path.join(dir,'offline.cjs'),main,'q.json'],{
            cwd:dir,encoding:'utf8',windowsHide:true,env:{...process.env,PS_WX_CLI:path.join(dir,'fake wx.cmd')}})
        assert.equal(r.status,success?0:1,r.stdout+r.stderr)
        return r.stderr
    }
    write('Builds/WeChatLatest.txt','../other')
    assert.match(invoke({action:'import'},false),/导出目录名异常/)
    const exportName='WeChat-Optimized-20270101-123456'
    fs.renameSync(path.join(dir,src),path.join(dir,'Builds',exportName))
    write('Builds/WeChatLatest.txt',exportName+'\r\n')
    invoke({action:'import'})
    invoke({action:'plan'})
    assert.deepEqual(read(base+'/objects.json'),[])
    invoke({mode:'cloud'})
    assert.equal(fs.existsSync(path.join(dir,base,'.wx-'+m.id)),false)
    write(base+'/no-access','')
    assert.match(invoke({mode:'preview'},false),/没有 wx1111111111111111 的开发权限/)
    fs.unlinkSync(path.join(dir,base,'no-access'))
    write(base+'/plugin-denied','')
    assert.match(invoke({mode:'preview'},false),/缺少插件 wxe5a48f1ed5f544b7/)
    fs.unlinkSync(path.join(dir,base,'plugin-denied'))
    invoke({mode:'preview'})
    fs.renameSync(path.join(dir,'Tools/WeChatTarget.json'),path.join(dir,'saved.json'))
    invoke({mode:'upload'},false)
    invoke({mode:'cloud'},false)
    invoke({action:'scan'},false)
    fs.renameSync(path.join(dir,'saved.json'),path.join(dir,'Tools/WeChatTarget.json'))
    invoke({mode:'upload'})
    invoke({action:'scan'})
    invoke({action:'delete',key},false)
    invoke({action:'role',role:'退役'})
    const manifest=base+'/'+m.id+'/manifest.json'
    write(manifest,{...JSON.parse(fs.readFileSync(path.join(dir,manifest))),updated:old})
    invoke({action:'scan'})
    invoke({action:'delete',key})
    invoke({mode:'upload'})
    write(base+'/'+m.id+'/minigame/game.js','tamper')
    invoke({mode:'upload'},false)
})

test('incremental archive verifies each file and rejects an unlisted or altered blob',async t=>{
    const {dir,base,src,write}=fixture(t)
    const {createHash}=await import('node:crypto')
    const sha=s=>createHash('sha256').update(s).digest('hex')
    const hash=sha('art'), key='World/Arena1', slot=sha(key).slice(0,32)
    const label='v0.1.3 (Build 009)'
    const kit=JSON.parse(fs.readFileSync(path.join(dir,src,'minigame/wx-game-kit/config.json')))
    kit.loadingPage.textConfig.initText=label
    write(src+'minigame/wx-game-kit/config.json',kit)
    write(src+'version.txt',label)
    write(src+'minigame/ps-art.json',{cdn,label,files:[{key,slot,hash,bytes:3}]})
    write(src+'art/'+hash+'.bin','art')
    const m=archive(path.join(dir,base),path.join(dir,src),'incremental')
    assert.equal(m.artBytes,3)
    assert.equal(m.art[0].url,cdn+'/art/'+hash+'.bin')
    const root=path.join(dir,base,m.id)
    assert.deepEqual(inspect(root).art,m.art)
    write(base+'/'+m.id+'/'+m.art[0].key,'bad')
    assert.throws(()=>inspect(root),/图片校验失败/)
})

test('AB build numbering respects the baseline, existing history, and incomplete workspaces',async t=>{
    const {dir,write}=fixture(t)
    const {nextNumber}=await import('./WeChatRelease.mjs')
    const root=path.join(dir,'Builds')
    write('Builds/Baselines/1.0.0_017/manifest.json',{})
    assert.equal(nextNumber(root,'12'),18)
    write('Builds/AsyncTrial-018/import.log','failed')
    assert.equal(nextNumber(root,'12'),19)
    write('Builds/Releases/1.2.3_023/manifest.json',{})
    assert.equal(nextNumber(root,'12'),24)
    assert.equal(nextNumber(root,'29'),30)
    assert.throws(()=>nextNumber(root,'broken'))
})

test('AB release archive keeps local reports outside the game and checks dependencies',async t=>{
    const {dir,base,src,write}=fixture(t)
    const {createHash}=await import('node:crypto')
    const sha=s=>createHash('sha256').update(s).digest('hex')
    const label='v2.1.0 (Build 018)', id='2.1.0_018'
    const kit=JSON.parse(fs.readFileSync(path.join(dir,src,'minigame/wx-game-kit/config.json')))
    kit.loadingPage.textConfig.initText=label
    write(src+'minigame/wx-game-kit/config.json',kit)
    write(src+'version.txt',label)
    const items=['home_scene','boss_test'].map((key,i)=>({
        key,slot:sha(key).slice(0,32),phase:i?'boss_test':'home',paths:[key],deps:[],hash:sha(key),bytes:key.length
    }))
    const catalog={cdn,label,files:items}
    for(const item of items)write(src+'art/'+item.hash+'.bin',item.key)
    write(src+'minigame/ps-art.json',catalog)
    const total=items.reduce((s,i)=>s+i.bytes,0)
    const game=path.join(dir,src,'minigame')
    const code=fs.readdirSync(game,{recursive:true}).filter(n=>!n.includes('private')).reduce((s,n)=>{
        const f=fs.statSync(path.join(game,n))
        return s+(f.isFile()?f.size:0)
    },0)
    write('reports/summary.json',{id,sizes:{'全部 AB':total,'全量含代码':total+code+4},
        coldStart:{'新玩家首次到仓库（含代码和基础数据）':code+4+items[0].bytes}})
    write('reports/delta.json',{from:'1.0.0_017',to:id,full:total+4,cdn:9,unchanged:1,routes:[{cdn:0}]})
    for(const name of ['包体报告.md','sizes.csv','delta.csv','更新对比.md'])write('reports/'+name,'test')
    const publish=()=>archive(path.join(dir,base),path.join(dir,src),'AB','测试',null,path.join(dir,'reports'))
    const m=publish()
    assert.equal(m.bundleCount,2)
    assert.equal(m.deltaBytes,9)
    assert.equal(m.codeBytes,code)
    assert.equal(m.baseline,'1.0.0_017')
    assert(fs.existsSync(path.join(dir,base,id,'更新对比.md')))
    assert(!fs.existsSync(path.join(dir,base,id,'minigame','更新对比.md')))
    items[0].deps=['missing']
    write(base+'/'+id+'/minigame/ps-art.json',catalog)
    assert.throws(()=>inspect(path.join(dir,base,id)),/AB 依赖/)
})

test('public verification reuses exact receipts and uploads only missing objects',async()=>{
    const {syncObjects}=await import('./WeChatRelease.mjs')
    const items=['first','second'].map(key=>({key,sha256:key,bytes:10,url:cdn+'/'+key}))
    const m={key,sha256:'main',url:cdn+'/main',bytes:4,art:items}
    const receipts={}, uploaded=[], verified=[], remote=[]
    const sync=()=>syncObjects(m,remote,receipts,missing=>{
        for(const o of missing){
            uploaded.push(o.key)
            remote.push({key:o.key,size:o.bytes,eTag:'v1',lastModified:old})
        }
    },()=>remote,o=>verified.push(o.key))
    assert.deepEqual(await sync(),{uploaded:24,downloaded:24})
    assert.deepEqual(await sync(),{uploaded:0,downloaded:0})
    m.art=[items[0],{key:'third',sha256:'third',bytes:6,url:cdn+'/third'}]
    assert.deepEqual(await sync(),{uploaded:6,downloaded:6})
    remote[0].eTag='changed'
    assert.deepEqual(await sync(),{uploaded:0,downloaded:10})
    assert.deepEqual(uploaded,['first','second',key,'third'])
    assert.deepEqual(verified,[...uploaded,'first'])
    remote[0].size=0
    await assert.rejects(sync(),/长度不符/)
})

test('shared incremental art stays protected until all owning versions retire',()=>{
    const art={key:'wxgame/PatternSanctuary/art/'+'a'.repeat(64)+'.bin',bytes:9}
    const remote=[{key:art.key,size:9,lastModified:old,eTag:'etag'}]
    const owner={...retired,art:[art]}
    const active={...owner,id:'0.1.3_005',number:'005',role:'正式'}
    assert.equal(scan([owner,active],remote,Date.parse(old)+day*40)[0].reason,'仍有版本保护')
    assert.equal(scan([owner],remote,Date.parse(old)+day*40)[0].reason,'可清理')
    assert.equal(scan([] ,remote,Date.parse(old)+day*40)[0].reason,'未归档，保留')
})
