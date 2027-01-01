import {readFileSync} from 'node:fs'
import {runInNewContext} from 'node:vm'
import {test} from 'node:test'
import assert from 'node:assert/strict'

function runtime() {
    const library={}, requests=[], heap=new Uint8Array(32)
    let clock=0
    const wx={
        loadSubpackage:task=>requests.push(task),
        getFileSystemManager:()=>({readFile:task=>{
            assert.equal(task.filePath,'ck-menu/assets.bin')
            task.success({data:Uint8Array.of(1,2,3).buffer})
        }})
    }
    const GameGlobal={WXGameKit:{network:{XMLHttpRequest:class {
        open(method,url) { this.method=method; this.url=url }
        send(){ requests.push(this) }
        abort(){ this.aborted=true }
    }}}}
    runInNewContext(readFileSync(new URL('WeChatPacks.jslib',import.meta.url),'utf8'),{
        GameGlobal,
        wx,Module:{},LibraryManager:{library},mergeInto:Object.assign,
        Date:{now:()=>clock},console:{warn(){}},HEAPU8:heap,UTF8ToString:s=>s
    })
    return {wx,requests,heap,poll:library.CKPackPoll,read:library.CKPackRead,timeout:()=>clock+=31000}
}

test('lobby reads the configured SDK preload URL, rejects failed requests and retries',()=>{
    const {requests,poll,read,wx,timeout}=runtime()
    const name='StreamingAssets/lobby-'+'1'.repeat(32)+'.bundle'
    wx.getFileSystemManager=()=>({readFileSync:()=>JSON.stringify({network:{
        dataFileCDN:'https://example.test/wxgame/',preload:{preloadList:[name]}
    }})})
    assert.equal(poll('lobby'),0)
    assert.equal(requests[0].url,'https://example.test/wxgame/'+name)
    assert.equal(requests[0].responseType,'arraybuffer')
    timeout()
    assert.equal(poll('lobby'),-1)
    assert(requests[0].aborted)
    poll('lobby')
    requests[1].status=404
    requests[1].onload()
    assert.equal(poll('lobby'),-1)
    poll('lobby')
    requests[2].status=200
    requests[2].response=new ArrayBuffer(12)
    requests[2].onload()
    assert.equal(poll('lobby'),12)
    assert.equal(read('lobby',4,12),1)
})

test('one in-flight request per group and one copy into Unity',()=>{
    const {requests,heap,poll,read}=runtime()
    assert.equal(poll('menu'),0)
    assert.equal(poll('menu'),0)
    assert.equal(poll('crew'),0)
    assert.deepEqual(requests.map(t=>t.name),['ck-menu','ck-crew'])
    requests[0].success()
    assert.equal(poll('menu'),3)
    assert.equal(read('menu',4,3),1)
    assert.deepEqual(Array.from(heap.slice(4,7)),[1,2,3])
    assert.equal(read('menu',4,3),0)
    assert.equal(poll('crew'),0)
})

test('timeouts, stale responses and short buffers do not corrupt the next request',()=>{
    const {requests,heap,poll,read,timeout}=runtime()
    poll('menu')
    timeout()
    assert.equal(poll('menu'),-1)
    poll('menu')
    requests[0].success()
    assert.equal(poll('menu'),0)
    requests[1].success()
    assert.equal(read('menu',4,2),0)
    assert.ok(heap.every(b=>b===0))
})

test('missing API, rejected request and invalid file are retryable',()=>{
    const {requests,poll,wx}=runtime()
    poll('menu')
    requests[0].fail('offline')
    assert.equal(poll('menu'),-1)
    wx.getFileSystemManager=()=>({readFile:t=>t.success({data:new ArrayBuffer(0)})})
    poll('menu')
    requests[1].success()
    assert.equal(poll('menu'),-1)
    delete wx.loadSubpackage
    assert.equal(poll('daybgm'),-1)
})
