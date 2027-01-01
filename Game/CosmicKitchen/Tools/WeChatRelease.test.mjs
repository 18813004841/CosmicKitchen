// node --test Game/CosmicKitchen/Tools/WeChatRelease.test.mjs
import test from 'node:test'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import os from 'node:os'
import {fileURLToPath} from 'node:url'
import {spawnSync} from 'node:child_process'
import {createHash} from 'node:crypto'
import {archive,inspect,scan,deploy} from './WeChatRelease.mjs'

const key='wxgame/0123456789abcdef.data.bin'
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
    const appid='wx4d0797dc944ba5d2', label='v0.1.3 (Build 007)'
    const fileMD5='0123456789abcdef'
    const kit={launch:{code:{fileMD5},data:{fileMD5,fileSize:4}},project:{app:{appID:appid}},
        loadingPage:{textConfig:{initText:label}},network:{dataFileCDN:'https://professional-lemur-d6cb0bad33167-1566952428.tcloudbaseapp.com/wxgame'}}
    write(src+'version.txt',label)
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
    assert.equal(fs.existsSync(path.join(dest,'minigame/project.private.config.json')),false)
    assert.throws(()=>archive(path.join(dir,base),path.join(dir,src),'test'),/已存在/)
    write(base+'/'+m.id+'/wxgame/extra','x')
    assert.throws(()=>inspect(dest),/额外文件/)
    write(base+'/'+m.id+'/minigame/project.config.json',{appid:'wrong'})
    assert.throws(()=>inspect(dest),/微信项目/)
})

test('archive pins the preloaded lobby by hash and rejects mixed or unsafe paths',t=>{
    const {dir,write,base,src}=fixture(t)
    const file=src+'minigame/wx-game-kit/config.json'
    const kit=JSON.parse(fs.readFileSync(path.join(dir,file)))
    const digest=createHash('sha256').update('lobby').digest('hex')
    const relative='StreamingAssets/lobby-'+digest.slice(0,32)+'.bundle'
    kit.network.preload={preloadList:[relative]}
    kit.loadingPage.textConfig.initText='v0.1.7 (Build 017)'
    write(file,kit)
    write(src+'version.txt',kit.loadingPage.textConfig.initText)
    write(src+'webgl/'+relative,'lobby')
    const m=archive(path.join(dir,base),path.join(dir,src),'preload')
    assert.equal(m.lobby.sha256,digest)
    assert.equal(m.lobby.key,'wxgame/'+relative)
    assert.equal(m.lobby.url,kit.network.dataFileCDN+'/'+relative)
    const root=base+'/'+m.id
    write(root+'/'+m.lobby.key,'tamper')
    assert.throws(()=>inspect(path.join(dir,root)),/哈希/)
    kit.network.preload.preloadList=['../outside']
    write(root+'/minigame/wx-game-kit/config.json',kit)
    assert.throws(()=>inspect(path.join(dir,root)),/路径/)
})

test('Windows CLI contract: preview, upload receipt, rollback, tamper and cleanup',{skip:process.platform!=='win32'},t=>{
    const {dir,write,base,m}=fixture(t)
    const main='Game/CosmicKitchen/Tools/WeChatRelease.mjs'
    write(main,fs.readFileSync(fileURLToPath(new URL('./WeChatRelease.mjs',import.meta.url)),'utf8'))
    write('offline.cjs',"global.fetch=async()=>({ok:true,arrayBuffer:async()=>Buffer.from('data')})")
    write('Builds/ReleaseTools/node_modules/@cloudbase/cli/bin/tcb',[
        "const fs=require('node:fs'),a=process.argv.slice(2),p='objects.json'",
        "let data=fs.existsSync(p)?JSON.parse(fs.readFileSync(p)):[]",
        "if(a[1]==='deploy'){if(a[3]!=='wxgame')process.exit(2);data="+JSON.stringify(rows)+"}",
        "if(a[1]==='delete'){if(a[2]!=="+JSON.stringify(key)+"||!a.includes('--yes'))process.exit(3);data=[]}",
        "fs.writeFileSync(p,JSON.stringify(data)); console.log(JSON.stringify({data}))"
    ].join('\n'))
    write('fake wx.cmd','@echo off\r\n"'+process.execPath+'" "%~dp0fake.cjs" %*\r\n')
    write('fake.cjs',[
        "const fs=require('node:fs'),a=process.argv.slice(2), get=f=>a[a.indexOf(f)+1]",
        "if(a[0]==='islogin')console.log(JSON.stringify({login:true}))",
        "if(a[0]==='preview')fs.writeFileSync(get('--qr-output'),Buffer.from([137,80,78,71]))",
        "if(a[0]==='upload'){if(get('--version')!=='0.1.3'||get('--desc')!=='Build 007 中文 内测')process.exit(4);fs.writeFileSync(get('--info-output'),'{}')}"
    ].join('\n'))
    const invoke=(args,success=true)=>{
        write('q.json',{action:'reuse',id:m.id,note:'',...args})
        const r=spawnSync(process.execPath,['--require',path.join(dir,'offline.cjs'),main,'q.json'],{
            cwd:dir,encoding:'utf8',windowsHide:true,env:{...process.env,CK_WX_CLI:path.join(dir,'fake wx.cmd')}})
        assert.equal(r.status,success?0:1,r.stdout+r.stderr)
    }
    invoke({mode:'preview'})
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
