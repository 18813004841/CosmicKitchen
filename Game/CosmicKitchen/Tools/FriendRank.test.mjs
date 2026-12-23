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
    run('cakes=atlas')
}
const day=run('beijingDay()')
const score=(n,today=0)=>send(JSON.stringify({type:'revenue',score:n,today,day}))
score(850,80);await settle()
assert.equal(writes,1)
score(170);await settle()
assert.equal(writes,1)
send(open);await settle()
assert.equal(run('rows.length'),0)
friends=['橘子','小月','阿熊','奶糖','木木','星星','阿橘','甜甜','小鱼','荷叶'].map((nickname,i)=>({
    nickname,KVDataList:[{key:'ckRevenueV2',value:JSON.stringify({wxgame:{score:[52380,38650,31920,910,885,880,880,760,540,230][i]},day:i===2?day-1:day,today:100-i})}]
}))
friends.unshift({nickname:'小宇',KVDataList:stored},{KVDataList:[{key:'ckRevenueV2',value:'bad'}]})
send(open);await settle()
assert.equal(run('rows.length'),11)
assert.equal(run('ownRank.rank'),8)
assert.equal(run('rows[6].rank'),6)
if(render) {
    const portraits=['blue_giant_pastry','amber_rind_pizza','Burger','blue_bean_toast','bubble_melon_salad','azurefin_noodles','dawn_corn_cake','glass_prawn_salad','cobalt_crab_cakes','aurora_soy_pot']
    for(const [i,name] of portraits.entries()){
        env.img=await graphics.loadImage(fileURLToPath(new URL('../Assets/Art/Resources/Restaurant/Orders/'+name+'.png',import.meta.url)))
        env.index=i
        run('rows[index].url=String(index); images.set(String(index),img)')
    }
    run('paint()')
    writeFileSync(render,canvas.toBuffer('image/png'))
}
start(touch(500));move(touch(10))
assert.equal(run('offset'),run('limit()'))
if(render)writeFileSync(render+'.scroll.png',canvas.toBuffer('image/png'))
start(touch(740,500))
assert.equal(run('daily'),false)
start(touch(34,470))
assert.equal(run('daily'),true)
assert.equal(run('offset'),0)
assert.equal(run('rows.length'),10)
assert.equal(run('ownRank.score'),80)
assert.equal(run('ownRank.rank'),10)
assert.equal(run('rows.some(e=>e.name==="阿熊")'),false)
start(touch(34))
assert.equal(run('ownRank.rank'),8)
send({type:'WXDestroy'})
assert.equal(run('rows.length'),0)
offline=true
score(1300);await settle()
send(open);await settle()
assert.match(run('status'),/重试/)
offline=false
assert.equal(run('rows.length'),11)
start(touch(570));await settle()
assert.equal(JSON.parse(stored[0].value).wxgame.score,1300)
send(open);send({type:'WXDestroy'});await settle()
assert.equal(run('rows.length'),0)
console.log('PASS WeChat cumulative and daily boards, empty board, malformed record, ties, self, scroll, retry and close')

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
const showBoard=()=>board(1,1300,30/360,215/780,300/360,330/780,80,day)
assert.equal(board(0,1300,0,0,0,0,80,day),1)
assert.equal(mode,'screenCanvas')
assert.equal(style.top,'9999px')
assert.equal(showBoard(),1)
await settle()
assert.equal(contexts,1)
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
native.canvas={}
assert.equal(showBoard(),0)
bridge.Module={}
bridge.wx.getOpenDataContext=()=>{throw Error('unsupported')}
assert.equal(showBoard(),0)
console.log('PASS WeChat screen canvas placement, touch, close, reopen and native failure fallback')


