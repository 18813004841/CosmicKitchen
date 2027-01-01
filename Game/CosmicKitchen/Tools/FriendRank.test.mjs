import { strict as assert } from 'node:assert'
import { readFileSync,writeFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import vm from 'node:vm'
import {fileURLToPath} from 'node:url'
const render=process.env.RANK_PREVIEW
const noop=()=>{}
const ctx=new Proxy({measureText:s=>({width:20*s.length}),createLinearGradient:()=>({addColorStop:noop})},{get:(o,k)=>o[k]||noop})
const graphics=render && createRequire(import.meta.url)('@napi-rs/canvas')
if(render)graphics.GlobalFonts.register(readFileSync(new URL('./NotoSC.otf',import.meta.url)),'PingFang SC')
const canvas=render?graphics.createCanvas(600,780):{width:600,height:780,getContext:()=>ctx}
let send,start,move,offline=false,stored=[],friends=[],writes=0
const wx={
    getSharedCanvas:()=>canvas,
    onMessage:fn=>send=fn,onTouchStart:fn=>start=fn,onTouchMove:fn=>move=fn,
    getUserCloudStorage:o=>offline?o.fail(Error('offline')):o.success({KVDataList:stored}),
    setUserCloudStorage:o=>{writes++;stored=o.KVDataList;o.success({})},
    getFriendCloudStorage:o=>o.success({data:friends})
}
const env=vm.createContext({wx,setTimeout,clearTimeout})
const run=s=>vm.runInContext(s,env)
run(readFileSync(new URL('./FriendRank.js',import.meta.url),'utf8'))
const settle=()=>new Promise(resolve=>setImmediate(resolve))
const open={type:'WXRender',width:600,height:780,x:0,y:0,devicePixelRatio:1}
const touch=(clientY,clientX=200)=>({touches:[{clientX,clientY}]})
if(render) {
    env.atlas=await graphics.loadImage(readFileSync(new URL('./WeChatArt/FriendCakes.packed.png',import.meta.url)))
    env.honorAtlas=await graphics.loadImage(readFileSync(new URL('./WeChatArt/HonorCharms.packed.png',import.meta.url)))
    assert.equal(env.honorAtlas.width,3*env.honorAtlas.height)
    run('cakes=atlas; charms=honorAtlas')
}
const day=run('beijingDay()')
const score=(n,today=0,stolen=0)=>send(JSON.stringify({type:'revenue',score:n,today,day,todayStolen:stolen}))
score(850,80);await settle()
friends=[{nickname:'我',KVDataList:stored}]
send(open);await settle()
start(touch(34,500))
assert.equal(run('rows.length'),0)
assert.equal(run('ownRank'),null)
send({type:'WXDestroy'})
friends=[]
assert.equal(writes,2)
assert.equal(JSON.parse(stored[0].value).honors,3) // solo first on both revenue boards, no theft
score(850,80,120);await settle()
assert.equal(writes,3)
assert.equal(JSON.parse(stored[0].value).todayStolen,120)
score(170);await settle()
assert.equal(writes,3)
send(open);await settle()
assert.equal(run('rows.length'),0)
friends=['橘子','小月','阿熊','奶糖','木木','星星','阿橘','甜甜','小鱼','荷叶'].map((nickname,i)=>({
    nickname,KVDataList:[{key:'ckRevenueV2',value:JSON.stringify({wxgame:{score:[52380,38650,31920,910,885,880,880,760,540,230][i]},day:i===2?day-1:day,today:100-i,honors:[7,1,2,4,3,0,0,7,0,0][i],todayStolen:[70,80,650,490,0,225,120,50,110][i]})}]
}))
friends.unshift({nickname:'小宇',KVDataList:stored},{KVDataList:[{key:'ckRevenueV2',value:'bad'}]})
send(open);await settle()
assert.equal(run('rows.length'),11)
assert.equal(run('rows[0].honors'),7)
assert.equal(run('ownRank.honors'),3)
assert.equal(run('badges(0).length'),0)
assert.equal(run('badges(7).join()'),'0,1,2')
assert.equal(run('ownRank.rank'),8)
assert.equal(run('rows[6].rank'),6)
assert.equal(run('mine.honors'),3) // retains earlier medals when overtaken
if(render) {
    const portraits=['blue_giant_pastry','amber_rind_pizza','Burger','blue_bean_toast','bubble_melon_salad','azurefin_noodles','dawn_corn_cake','glass_prawn_salad','cobalt_crab_cakes','aurora_soy_pot']
    for(const [i,name] of portraits.entries()){
        env.img=await graphics.loadImage(fileURLToPath(new URL('../Assets/Art/Resources/Restaurant/Orders/'+name+'.png',import.meta.url)))
        env.index=i
        run('entries.find(e=>e.name===rows[index].name).url=String(index); images.set(String(index),img)')
    }
    run('rank();paint()')
    writeFileSync(render,canvas.toBuffer('image/png'))
}
start(touch(500));move(touch(10))
assert.equal(run('offset'),run('limit()'))
if(render)writeFileSync(render+'.scroll.png',canvas.toBuffer('image/png'))
start(touch(740,500))
assert.equal(run('tab===TOTAL'),true)
start(touch(34,300))
assert.equal(run('tab===TODAY'),true)
assert.equal(run('offset'),0)
assert.equal(run('rows.length'),10)
assert.equal(run('ownRank.score'),80)
assert.equal(run('ownRank.rank'),10)
assert.equal(run('rows.some(e=>e.name==="阿熊")'),false)
start(touch(34,505))
assert.equal(run('tab===STOLEN'),true)
assert.equal(run('rows.length'),8)
assert.equal(run('rows.some(e=>e.name==="阿熊")'),false)
assert.equal(run('rows[0].name'),'奶糖')
assert.equal(run('rows[0].score'),490)
assert.equal(run('ownRank.score'),120)
assert.equal(run('ownRank.rank'),3)
assert.equal(run('rows[3].rank'),3)
assert.equal(run('rows.some(e=>e.name==="木木" || e.name==="荷叶")'),false)
if(render)writeFileSync(render+'.stolen.png',canvas.toBuffer('image/png'))
start(touch(500));move(touch(160))
assert.ok(run('offset')>0)
start(touch(34,95))
assert.equal(run('offset'),0)
assert.equal(run('ownRank.rank'),8)
send({type:'WXDestroy'})
assert.equal(run('rows.length'),0)
offline=true
score(1300);await settle()
send(open);await settle()
assert.match(run('status'),/重试/)
offline=false
assert.equal(run('rows.length'),11)
assert.equal(run('rows[0].honors'),7)
assert.equal(run('ownRank.honors'),3)
assert.equal(run('badges(0).length'),0)
assert.equal(run('badges(7).join()'),'0,1,2')
start(touch(570));await settle()
assert.equal(JSON.parse(stored[0].value).wxgame.score,1300)
assert.equal(JSON.parse(stored[0].value).todayStolen,120)
send(open);send({type:'WXDestroy'});await settle()
assert.equal(run('rows.length'),0)
console.log('PASS WeChat cumulative, daily and stolen boards, empty board, malformed record, ties, self, scroll, retry and close')

// Run the Unity bridge against the same message handler as the open data context.
const library = {}
const style = {}
let mode, failMessage, contexts=0
const native = {
    canvas:{style},
    postMessage(message) {
        if (failMessage===message.type) throw Error('native error')
        send(message)
    }
}
const bridge = {
    Module:{}, LibraryManager:{library}, mergeInto:Object.assign,
    console:{warn:noop},
    wx:{
        getDeviceInfo:()=>({platform:'ios'}),
        getWindowInfo:()=>({windowWidth:360,windowHeight:780}),
        getOpenDataContext(options) {
            contexts++
            mode=options.sharedCanvasMode
            return native
        }
    }
}
vm.runInNewContext(readFileSync(new URL('./WeChatProgress.jslib',import.meta.url),'utf8'),bridge)
const board=library.CKFriendBoard
const showBoard=()=>board(1,1300,30/360,215/780,300/360,330/780,80,day,240)
assert.equal(board(0,1300,0,0,0,0,80,day,240),1)
assert.equal(mode,'screenCanvas')
assert.equal(style.top,'9999px')
assert.equal(showBoard(),1)
await settle()
assert.equal(contexts,1)
assert.equal(JSON.parse(stored[0].value).todayStolen,240)
assert.ok(Math.abs(parseFloat(style.top)-215)<0.01)
assert.deepEqual([style.left,style.width,style.height],['30px','300px','330px'])
assert.ok(Math.abs(run('point({touches:[{clientX:180,clientY:315}]}).y')-780*100/330)<0.01)
assert.equal(run('point({touches:[{clientX:180,clientY:140}]})'),undefined)
assert.equal(board(2),1)
assert.equal(style.top,'9999px')
assert.equal(run('view'),null)
failMessage='WXRender'
assert.equal(showBoard(),0)
assert.equal(style.top,'9999px')
failMessage='WXDestroy'
assert.equal(showBoard(),1)
assert.equal(board(2),0)
assert.equal(style.top,'9999px')
failMessage=null
assert.equal(showBoard(),1)
assert.equal(board(2),1)
await settle()
assert.equal(run('rows.length'),0)
friends=[{nickname:'我',KVDataList:stored},{nickname:'并列',KVDataList:[{key:'ckRevenueV2',value:JSON.stringify({wxgame:{score:3000},day,today:500,todayStolen:240})}]}]
send({...open,medals:true});await settle()
assert.equal(JSON.parse(stored[0].value).honors,7)
assert.equal(run('ownRank.honors'),7)
assert.equal(board(4,1300,.1,.4,.18,.03,80,day,240),1)
await settle()
assert.equal(run('view.shelf'),true)
assert.equal(run('entries.length'),0)
assert.equal(run('mine.honors'),7)
assert.equal(run('point({touches:[{clientX:45,clientY:315}]})'),undefined)
assert.deepEqual([native.canvas.width,native.canvas.height],[300,116])
if(render) {
    canvas.width=300
    canvas.height=116
    run('paint()')
    writeFileSync(render+'.shelf.png',canvas.toBuffer('image/png'))
    canvas.width=600
    canvas.height=780
}
assert.equal(board(2),1)
send({type:'WXDestroy'})
offline=true
send({...open,medals:true});await settle()
assert.ok(run("status.includes('重试')"))
send({type:'WXDestroy'})
offline=false
native.canvas={}
assert.equal(showBoard(),0)
bridge.Module={}
bridge.wx.getOpenDataContext=()=>{throw Error('unsupported')}
assert.equal(showBoard(),0)
console.log('PASS WeChat screen canvas placement, touch, close, reopen and native failure fallback')

// Two isolated open data contexts read the same initial snapshot before either writes.
const cloud=new Map([['ckRevenueV2',JSON.stringify({wxgame:{score:10000},today:3000,day,stolen:800,tag:'old',honors:2})]])
const reads=keyList=>keyList.filter(key=>cloud.has(key)).map(key=>({key,value:cloud.get(key)}))
let clock=Date.now(), uploads=0, loseReceipt=false
const source=readFileSync(new URL('./FriendRank.js',import.meta.url),'utf8')
function device(desktop){
    let post
    const api={...wx,onMessage:f=>post=f,onTouchStart:noop,onTouchMove:noop,
        getUserCloudStorage({keyList,success}){
            const KVDataList=reads(keyList)
            queueMicrotask(()=>success({KVDataList}))
        },
        setUserCloudStorage({KVDataList,success,fail}){
            assert.equal(KVDataList.length,1)
            const [{key,value}]=KVDataList
            assert.equal(key,desktop?'ckRevenuePC3':'ckRevenuePhone3')
            assert.ok(Buffer.byteLength(value)<1024)
            uploads++
            cloud.set(key,value)
            if(loseReceipt) return fail(Error('lost receipt'))
            success({})
        },
        getFriendCloudStorage({keyList,success}){
            success({data:[{nickname:'本人',KVDataList:reads(keyList)},
                {nickname:'好友',KVDataList:reads(keyList).filter(p=>p.key!=='ckRevenueV2').map(p=>({
                    key:p.key,value:JSON.stringify({...JSON.parse(p.value),tag:'other'+p.key})
                }))}]})
        }}
    const context=vm.createContext({wx:api,setTimeout,clearTimeout,Date:{now:()=>clock}})
    vm.runInContext(source,context)
    return {
        post,run:s=>vm.runInContext(s,context),
        upload:(score,today,stolen,save='',date=day)=>post({type:'revenue',score,today,todayStolen:stolen,save,day:date,desktop})
    }
}
const phone=device(false),pc=device(true)
// Existing V3 save cursors used to contain lifetime loss totals. An upgrade must
// reset every loss cursor, including the other save, without replaying income.
const oldSlot={wxgame:{score:12000},today:3200,day,stolen:5300,tag:'existing',honors:4,
    saves:[['legacy',10000,5000,day,3000],['b'.repeat(32),2000,300,day,200]]}
cloud.set('ckRevenuePhone3',JSON.stringify(oldSlot))
phone.upload(10000,3000,8)
await settle()
phone.upload(2000,200,4,'b'.repeat(32))
await settle()
assert.equal(phone.run('mine.stolen'),12)
assert.equal(phone.run('mine.score'),12000)
assert.equal(phone.run('mine.today'),3200)
assert.equal(phone.run('mine.honors'),6)
cloud.delete('ckRevenuePhone3')
console.log('PASS lifetime-to-daily migration of multiple save slots, revenue and honors preserved')
pc.upload(6000,2000,500)
await settle()
assert.equal(pc.run('mine.score'),10000)
assert.equal(pc.run('mine.honors'),2)
assert.equal(pc.run('mine.stolen'),500) // ignore legacy lifetime amount 800
cloud.delete('ckRevenuePC3')
phone.upload(10000,3000,800)
pc.upload(6000,2000,500)
await settle()
for(const client of [phone,pc]){
    client.post(open)
    await settle()
    assert.equal(client.run('entries.length'),2)
    assert.equal(client.run('entries.filter(e=>e.self).length'),1)
    assert.equal(client.run('ownRank.score'),16000)
    assert.ok(client.run('entries.every(e=>e.score===16000 && e.today===5000 && e.stolen===1300)'))
    client.post({type:'WXDestroy'})
}
const beforeRepeat=uploads
phone.upload(10000,3000,800)
pc.upload(100,100,10)
await settle()
assert.equal(uploads,beforeRepeat)
const second='a'.repeat(32)
phone.upload(50,50,30,second)
await settle()
phone.upload(10020,3020,800)
await settle()
phone.upload(50,50,30,second)
await settle()
assert.equal(phone.run('mine.score'),16070)
assert.equal(phone.run('mine.today'),5070)
assert.equal(phone.run('mine.stolen'),1330)
phone.post(open)
await settle()
phone.run('tab=STOLEN;rank()')
assert.equal(phone.run('ownRank.score'),1330)
clock+=86400000
phone.run('rank()')
assert.equal(phone.run('rows.length'),0)
assert.equal(phone.run('ownRank'),null)
phone.post({type:'WXDestroy'})
phone.upload(10020,3020,800,'',day)
await settle()
assert.equal(phone.run('mine.stolen'),0)
pc.upload(6070,70,7,'',day+1)
await settle()
assert.equal(pc.run('mine.today'),70)
assert.equal(pc.run('mine.stolen'),7)
assert.equal(pc.run('mine.score'),16140)
assert.equal(JSON.parse(cloud.get('ckRevenueV2')).wxgame.score,10000)
loseReceipt=true
phone.upload(90,40,50,second,day+1)
await settle()
loseReceipt=false
const afterLoss=uploads
phone.upload(90,40,50,second,day+1)
await settle()
assert.equal(uploads,afterLoss)
assert.equal(phone.run('mine.score'),16180)
assert.equal(phone.run('mine.today'),110)
assert.equal(phone.run('mine.stolen'),57)
const phoneData=cloud.get('ckRevenuePhone3')
cloud.set('ckRevenuePhone3',JSON.stringify({...JSON.parse(phoneData),saves:[]}))
phone.upload(90,40,50,second,day+1)
await settle()
assert.equal(uploads,afterLoss)
cloud.set('ckRevenuePhone3',phoneData)
console.log('PASS lost upload receipt, idempotent retry and damaged checkpoint protection')
console.log('PASS simultaneous phone/PC, legacy floor, merged friends, retries, save switching, midnight')

let bound='game',flip=true,copies=0
bridge.GL={textures:{9:'rank'}}
bridge.GLctx={TEXTURE_BINDING_2D:1,UNPACK_FLIP_Y_WEBGL:2,
    getParameter:key=>key===1?bound:flip,
    bindTexture:(_,v)=>bound=v,pixelStorei:(_,v)=>flip=v,
    texSubImage2D(...args){
        assert.equal(bound,'rank')
        assert.equal(flip,false)
        assert.equal(args.at(-1),native.canvas)
        copies++
    }}
bridge.wx.getDeviceInfo=()=>({platform:'windows'})
bridge.wx.getOpenDataContext=options=>{mode=options.sharedCanvasMode;return native}
native.postMessage=pc.post
assert.equal(showBoard(),2)
assert.equal(mode,'offscreenCanvas')
assert.equal(board(2),1)
assert.equal(board(4,1300,.1,.4,.18,.03,80,day,240),2)
assert.equal(pc.run('view.shelf'),true)
assert.equal(board(2),1)
assert.equal(showBoard(),2)
assert.equal(pc.run('view.shelf'),false)
assert.deepEqual([native.canvas.width,native.canvas.height],[600,780])
assert.equal(pc.run('target.desktop'),true)
assert.equal(pc.run('view.width'),300)
assert.equal(library.CKCopyFriendBoard(9),1)
assert.equal(copies,1)
assert.equal(bound,'game')
assert.equal(flip,true)
bridge.GLctx.texSubImage2D=()=>{throw Error('unavailable')}
assert.equal(library.CKCopyFriendBoard(9),0)
assert.equal(bound,'game')
assert.equal(flip,true)
assert.equal(board(2),1)
await settle()
assert.equal(pc.run('view'),null)
console.log('PASS desktop offscreen canvas, texture copy, GL restoration and close')


