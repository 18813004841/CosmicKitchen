// Offline acceptance check for a completed archive. No IDE, CDN or login required.
import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
import {brotliDecompressSync} from 'node:zlib'
import {inspect} from './WeChatRelease.mjs'

const [archive,report,mode]=process.argv.slice(2)
const baseline=mode==='--baseline'
assert(archive && report,'Usage: node CheckWeChatPacks.mjs <archive directory> <art report.json>')
const read=file=>JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''))
// TuanjieWebData contains a second layer of chunked UnityFS compression.
// Read local build outputs only. A PNG can cross several raw and LZ4 chunks.
function unpack(block,size,mode){
    if(mode===0){ assert.equal(block.length,size); return block }
    assert(mode===2 || mode===3,'Unexpected UnityFS compression')
    const out=Buffer.alloc(size)
    let i=0,j=0
    function length(n){
        if(n===15){
            let b
            do { assert(i<block.length); b=block[i++]; n+=b } while(b===255)
        }
        return n
    }
    while(i<block.length){
        const token=block[i++], literals=length(token>>4)
        assert(i+literals<=block.length && j+literals<=size)
        block.copy(out,j,i,i+literals)
        i+=literals; j+=literals
        if(i===block.length)break
        const back=block.readUInt16LE(i)
        i+=2
        const count=length(token&15)+4
        assert(back>0 && back<=j && j+count<=size)
        for(let end=j+count;j<end;j++)out[j]=out[j-back]
    }
    assert.equal(j,size)
    return out
}
function unityFiles(data){
    assert.equal(data.toString('ascii',0,7),'UnityFS')
    assert.equal(data.readUInt32BE(8),8)
    let p=data.indexOf(0,data.indexOf(0,12)+1)+1
    assert.equal(Number(data.readBigUInt64BE(p)),data.length)
    const compressed=data.readUInt32BE(p+8), size=data.readUInt32BE(p+12), flags=data.readUInt32BE(p+16)
    p=(p+20+15)&~15
    const start=flags&128?data.length-compressed:p
    const table=unpack(data.subarray(start,start+compressed),size,flags&63)
    if(!(flags&128))p+=compressed
    if(flags&512)p=(p+15)&~15
    const chunks=[]
    for(let n=table.readUInt32BE(16),k=20;n>0;n--,k+=10){
        const bytes=table.readUInt32BE(k+4)
        chunks.push(unpack(data.subarray(p,p+bytes),table.readUInt32BE(k),table.readUInt16BE(k+8)&63))
        p+=bytes
    }
    return Buffer.concat(chunks)
}
const meta=read(path.join(archive,'manifest.json'))
const verified=inspect(archive)
for(const [key,value] of Object.entries(verified)) assert.deepEqual(value,meta[key],key)
const game=path.join(archive,'minigame')
const config=read(path.join(game,'game.json'))
const kit=read(path.join(game,'wx-game-kit/config.json'))
const entries=config.subpackages
const packs=baseline?[]:['lobby','menu','crew','homebgm','daybgm'].filter(k=>!verified.lobby || k!=='lobby').map(key=>'ck-'+key)
if(verified.lobby) {
    assert.equal(kit.develop.monitor.showSuggestModal,false)
    assert.equal(kit.develop.monitor.enable,true)
    assert(!entries.some(e=>e.name==='ck-lobby'))
    assert(!fs.existsSync(path.join(game,'ck-lobby')))
    assert.equal(fs.readFileSync(path.join(archive,verified.lobby.key)).toString('ascii',0,7),'UnityFS')
}
const auto=new Set(config.parallelPreloadSubpackages.map(p=>p.name))
let deferred=0
for(const name of packs){
    assert.deepEqual(entries.filter(e=>e.name===name),[{name,root:name+'/'}])
    assert(!auto.has(name),'unexpected startup dependency '+name)
    const root=path.join(game,name)
    assert.deepEqual(fs.readdirSync(root).sort(),['assets.bin','game.js'])
    const data=fs.readFileSync(path.join(root,'assets.bin'))
    assert.equal(data.toString('ascii',0,7),'UnityFS')
    assert(data.length<=16*1024*1024,name)
    deferred+=data.length+fs.statSync(path.join(root,'game.js')).size
    console.log(name,data.length)
}
const ignored=read(path.join(game,'project.config.json')).packOptions.ignore
const files=fs.readdirSync(game,{recursive:true}).filter(file=>fs.statSync(path.join(game,file)).isFile())
const upload=files.filter(f=>!ignored.some(i=>i.type==='suffix' && f.endsWith(i.value)))
const total=upload.reduce((sum,file)=>sum+fs.statSync(path.join(game,file)).size,0)
assert(total<30*1024*1024,'Review WeChat package size before upload')
const raw=brotliDecompressSync(fs.readFileSync(path.join(archive,meta.key)))
assert.equal(raw.length,kit.launch.data.fileSize)
assert.equal(raw.toString('ascii',34,43),'data.tj3d')
const offset=raw.readUInt32LE(22)
const player=unityFiles(raw.subarray(offset,offset+raw.readUInt32LE(26)))
const art=read(report).files.filter(r=>r.output.startsWith('Resources/'))
const festival=art.find(r=>r.source==='SpringFestival.png')
const spring=festival && player.includes(fs.readFileSync(path.join(path.dirname(report),festival.output)))
const rows=art.filter(r=>{
    if(baseline || !festival) return true
    if(/^Stars\/RecruitSpring([AB]|Back)\.png$/.test(r.source)) return spring
    if(/^Stars\/(Recruit(Back|Luma|Yan|Jinjin|Bobo|AuntGu|Motuan|Rongqiu|Taoyu)|UpgradeLuma)\.png$/.test(r.source)) return !spring
    if(r===festival || r.source==='SpringSky.png' || r.source==='SpringCouplets.png') return spring
    if(/^(Spring)?(DinerLobby|CrewClipboard|MenuBoard|DayGuests|NobleDuke|DinerStaff[AB])\.png$/.test(r.source))
        return r.source.startsWith('Spring')===spring
    return true
})
for(const r of art.filter(r=>!rows.includes(r))){
    const bytes=fs.readFileSync(path.join(path.dirname(report),r.output))
    assert(!player.includes(bytes),'Inactive theme in startup payload: '+r.source)
}
const menu=read(new URL('../Assets/Configs/Resources/RestaurantConfig/Menu.json',import.meta.url))
const later=new Set(menu.rows.slice(40).map(d=>d.icon+'.png'))
if(verified.lobby){
    const starters=['salad','burger','pizza','ramen','moon_potato_soup']
    const foods=new Set(menu.rows.filter(d=>starters.includes(d.id)).flatMap(d=>d.ingredients.map(i=>i.ingredientId)))
    const pantry=read(new URL('../Assets/Configs/Resources/RestaurantConfig/Ingredients.json',import.meta.url))
    for(const dish of menu.rows) if(!starters.includes(dish.id)) later.add(dish.icon+'.png')
    for(const food of pantry.rows) if(!foods.has(food.id)) later.add(food.icon+'.png')
}
let first=0
for(const r of rows){
    const bytes=fs.readFileSync(path.join(path.dirname(report),r.output))
    assert.equal(bytes.length,r.after)
    const delayed=!baseline && (later.has(r.source) || /^(Diner(StaffA|StaffB|Ledger|Lobby|Stations|Menu|Dorm|Trophy|Open)|MenuBoard|SpringDinerLobby|SpringMenuBoard|SpringDinerStaff[AB])\.png$/.test(r.source)
        || (r.source.startsWith('Stars/') && !['Stars/RecruitHalo.png','Stars/RecruitSpark.png'].includes(r.source)))
    assert.equal(player.includes(bytes),!delayed,'Unexpected startup payload: '+r.source)
    if(!delayed)first++
}
console.log({first,delayed:rows.length-first,data:meta.bytes,total,deferred,
    preload:verified.lobby?.bytes||0,estimatedStartup:total-deferred+meta.bytes,
    estimatedAll:total+meta.bytes+(verified.lobby?.bytes||0)})
