// Only the open data context reads friend data. Keep legacy best scores on their own key.
const key = 'ckRevenueV2'
const canvas = wx.getSharedCanvas()
const ctx = canvas.getContext('2d')
const ink = '#613516', teal = '#087465', cream = '#fff6de'
const listTop = 82, listHeight = 516, podiumHeight = 306, rowHeight = 70
const beijingDay = () => Math.floor((Date.now() + 28800000) / 86400000)
let target, mine, pending, view, images, cakes, midnight
let generation = 0, daily = false, offset = 0, drag, status = ''
let entries = [], rows = [], ownRank

function loadCakes() {
    if (cakes || !wx.createImage) return
    const image = wx.createImage()
    image.onload = () => { cakes = image; paint() }
    image.onerror = () => {
        image.onerror = () => console.warn('FriendRank: cake atlas unavailable')
        image.src = 'cakes.png'
    }
    image.src = 'friend-rank/cakes.png'
}
function request(api, args) {
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => reject(new Error('timeout')), 9000)
        wx[api](Object.assign({}, args, {
            success(r) { clearTimeout(timer); resolve(r) },
            fail(e) { clearTimeout(timer); reject(e) }
        }))
    })
}
function valid(n) { return Number.isSafeInteger(n) && n >= 0 }
function read(user) {
    const pair = (user.KVDataList || []).find(p => p.key === key)
    if (!pair) return null
    const value = JSON.parse(pair.value)
    const score = value.wxgame.score
    if (!valid(score) || !valid(value.today) || !valid(value.day) || value.today > score)
        throw Error('invalid revenue')
    return {score, today:value.today, day:value.day, tag:value.tag}
}
async function sync() {
    const old = read(await request('getUserCloudStorage',{keyList:[key]}))
    mine = old
    if (!target) return
    const snapshot = target, day = beijingDay()
    const score = Math.max(snapshot.score, old ? old.score : 0)
    const today = Math.max(snapshot.day === day ? snapshot.today : 0,
                           old && old.day === day ? old.today : 0)
    if (old && old.tag && score === old.score && today === (old.day === day ? old.today : 0)) return
    const tag = old && old.tag || Date.now().toString(36) + Math.random().toString(36).slice(2)
    const value = JSON.stringify({wxgame:{score, update_time:Math.floor(Date.now()/1000)},today,day,tag})
    await request('setUserCloudStorage',{KVDataList:[{key,value}]})
    mine = {score,today,day,tag}
    if (target !== snapshot) await sync()
}
function upload() {
    if (!pending) pending = sync().then(() => { pending=null; return true }, e => {
        pending=null
        console.warn('FriendRank sync',e && (e.errno || e.errCode || e.message))
        return false
    })
    return pending
}
function rank() {
    const day = beijingDay()
    offset = 0
    ownRank = null
    rows = entries.filter(e=>!daily || (e.day===day && e.today>0))
        .map(e=>({...e,score:daily ? e.today : e.score})).sort((a,b)=>b.score-a.score)
    rows.forEach((row,i)=>{
        row.rank = i && rows[i-1].score===row.score ? rows[i-1].rank : i+1
        if (row.self) ownRank = row
    })
}
function scheduleReset() {
    clearTimeout(midnight)
    midnight = setTimeout(()=>{
        if (!view) return
        rank()
        paint()
        scheduleReset()
    }, (beijingDay()+1)*86400000-28800000-Date.now()+100)

}
async function show(message) {
    const id = ++generation
    view = message
    drag = null
    entries = []
    images = new Map()
    status = '正在加载好友榜…'
    rank()
    loadCakes()
    scheduleReset()
    paint()
    try {
        const synced = await upload()
        if (id !== generation) return
        const result = await request('getFriendCloudStorage',{keyList:[key]})
        if (id !== generation) return
        for (const user of result.data || []) {
            let record
            try { record=read(user) } catch (_) { continue }
            if (!record) continue
            const self = !!(mine && mine.tag && record.tag === mine.tag)
            entries.push({...record,name:self?'我':user.nickname || user.nickName || '好友',
                          url:user.avatarUrl,self})
        }
        status = synced ? '' : '个人成绩未同步，点击重试'
        rank()
    } catch (e) {
        if (id !== generation) return
        console.warn('FriendRank list',e && (e.errno || e.errCode || e.message))
        status = '暂时无法同步，点击重试'
    }
    paint()
}
function box(x,y,w,h,r,color) {
    ctx.fillStyle=color
    ctx.beginPath()
    ctx.moveTo(x+r,y)
    ctx.arcTo(x+w,y,x+w,y+h,r)
    ctx.arcTo(x+w,y+h,x,y+h,r)
    ctx.arcTo(x,y+h,x,y,r)
    ctx.arcTo(x,y,x+w,y,r)
    ctx.fill()
}
function text(value,x,y,size,color,align='center',width=600) {
    ctx.fillStyle=color
    ctx.font='bold '+size+'px "PingFang SC", "Microsoft YaHei", sans-serif'
    ctx.textBaseline='middle'
    ctx.textAlign=align
    const chars=Array.from(String(value))
    let label=chars.join('')
    while (chars.length>1 && ctx.measureText(label).width>width) {
        chars.pop()
        label=chars.join('')+'…'
    }
    ctx.fillText(label,x,y)
}
function avatar(row,x,y,r,border='#e4a242') {
    const url=row.url
    if (url && !images.has(url)) {
        const img=wx.createImage(), cache=images
        cache.set(url,null)
        img.onload=()=>{ if(images===cache) { cache.set(url,img); paint() } }
        img.src=url
    }
    const img=images.get(url)
    box(x-r-4,y-r-4,2*r+8,2*r+8,r+4,border)
    box(x-r,y-r,2*r,2*r,r,'#243463')
    if (!img) { text(Array.from(row.name)[0] || '★',x,y,r,'#ffda70'); return }
    ctx.save()
    ctx.beginPath()
    ctx.arc(x,y,r,0,2*Math.PI)
    ctx.clip()
    ctx.drawImage(img,x-r,y-r,r*2,r*2)
    ctx.restore()
}
function amount(n) { return String(n).replace(/\B(?=(\d{3})+(?!\d))/g,',') }
function coin(x,y) {
    box(x-15,y-15,30,30,15,'#b87012')
    box(x-14,y-15,28,28,14,'#ffda52')
    box(x-11,y-12,22,22,11,'#f39b1b')
    text('★',x,y-1,17,'#fff3a2')
}

function gradient(y,h,a,b) {
    const g=ctx.createLinearGradient(0,y,0,y+h)
    g.addColorStop(0,a)
    g.addColorStop(1,b)
    return g
}
function money(n,x,y,size,maxWidth,color=ink) {
    const label=amount(n)
    const fitted=Math.min(size,maxWidth/(label.length*.65))
    text(label,x,y,fitted,color)
}
function crown(x,y) {
    ctx.fillStyle=gradient(y,27,'#ffec76','#ef8a07')
    ctx.strokeStyle='#c8790c'
    ctx.lineWidth=1.5
    ctx.beginPath()
    ctx.moveTo(x-27,y+5)
    for(const [dx,dy] of [[-12,13],[0,0],[12,13],[27,5],[21,27],[-21,27]])
        ctx.lineTo(x+dx,y+dy)
    ctx.closePath()
    ctx.fill()
    ctx.stroke()
    for(const dx of [-27,0,27]) box(x+dx-4,y+(dx?1:-4),8,8,4,'#ffbe29')
    box(x-4,y+13,8,9,4,'#dc3920')
}
function podium(row,i) {
    const x=rows.length===2 ? [195,405][i] : [300,99,501][i]
    const r=[57,50,48][i], y=[97,121,128][i]
    const metal=['#eba221','#8795b0','#c3713e'][i]
    const light=['#ffdd55','#dee6ff','#ffb172'][i]
    // The atlas is pistachio, caramel, strawberry. Leave the plaque free for live text.
    const w=[224,211,211][i], h=[203,187,181][i]
    const top=301-h
    if(cakes) ctx.drawImage(cakes,[400,0,800][i],0,400,400,x-w/2,top,w,h)
    else {
        box(x-86,top+38,172,h-47,25,metal)
        box(x-83,top+41,166,h-53,22,'#ffedcc')
    }
    avatar(row,x,y,r,metal)
    if(i===0) crown(x,8)
    const cy=y+r-7
    box(x-21,cy-21,42,42,21,metal)
    box(x-19,cy-19,38,38,19,gradient(cy-19,38,'#fff9de',light))
    text(row.rank,x,cy,25,ink)
    const center=top+h*.51
    text(row.name,x,center-12,21,ink,'center',111)
    ctx.save()
    ctx.translate(x-42,center+12)
    ctx.scale(.68,.68)
    coin(0,0)
    ctx.restore()
    money(row.score,x+11,center+12,20,84)
}
function line(row,y,pinned) {
    const c=pinned?cream:ink
    text(pinned?(row.rank?'第'+row.rank+'名':row.label):row.rank,59,y,23,c,'center',105)
    avatar(row,146,y,pinned?32:26)
    text(row.name,196,y,25,c,'left',154)
    const label=amount(row.score)
    text(label,571,y,Math.min(27,240/label.length),pinned?'#ffdf80':ink,'right')
    coin(Math.max(387,548-ctx.measureText(label).width),y)
}
function limit() {
    return Math.max(0,podiumHeight+rowHeight*(rows.length-3)-listHeight)
}
function paint() {
    if(!view) return
    ctx.save()
    ctx.scale(canvas.width/600,canvas.height/780)
    ctx.fillStyle=cream
    ctx.fillRect(0,0,600,780)
    box(5,5,590,66,33,'#e0b779')
    box(7,7,586,62,31,gradient(7,62,'#fff6df','#f2d5a6'))
    const left=daily?299:5
    box(left,4,296,67,33,'#c77b13')
    box(left+2,5,292,62,31,gradient(5,62,'#ffef83','#ffab04'))
    text('营业额总榜',153,36,31,daily?'#886748':ink)
    text('今日营业额',447,36,31,daily?ink:'#886748')
    ctx.save()
    ctx.beginPath()
    ctx.rect(0,listTop,600,listHeight)
    ctx.clip()
    ctx.translate(0,listTop-offset)
    if(offset<podiumHeight) for(let i=0;i<Math.min(3,rows.length);i++) podium(rows[i],i)
    for(let i=3;i<rows.length;i++) {
        const top=podiumHeight+(i-3)*rowHeight
        if(top+rowHeight<offset) continue
        if(top>=offset+listHeight) break
        for(let dx=15;dx<580;dx+=8) box(dx,top,4,1.5,.7,'#e6bf84')
        line(rows[i],top+rowHeight/2,false)
    }
    if(!rows.length || (rows.length===1 && ownRank))
        text(status || (daily?'今日暂无好友成绩':'暂无好友成绩'),300,rows.length?396:243,26,ink)
    ctx.restore()
    if(limit()>0) {
        const h=Math.max(36,listHeight*listHeight/(limit()+listHeight))
        box(593,listTop,5,listHeight,2,'#f4dfb8')
        box(593,listTop+(listHeight-h)*offset/limit(),5,h,2,'#edaa36')
    }
    box(2,608,596,90,23,'#094e4a')
    box(3,609,594,85,22,gradient(609,85,'#0b8975',teal))
    const current=daily?(target && target.day===beijingDay()?target.today:0):(target?target.score:0)
    const retry=status.includes('重试')
    if (retry && rows.length && !(rows.length===1 && ownRank)) {
        box(120,548,360,46,23,'#fff0c8')
        text('个人成绩未同步，点击重试',300,571,22,ink)
    }
    const self=entries.find(e=>e.self)
    const local={name:'我',url:self && self.url,score:current,label:(status || current)?'待同步':'未上榜'}
    line(!retry && ownRank || local,651,true)
    // Reserved only. There is deliberately no share API or hit target here.
    box(90,713,420,60,30,'#bfae98')
    box(92,715,416,55,28,gradient(715,55,'#f6ecdf','#d9c8b6'))
    text('↗  分享战绩',230,743,26,'#786a5d')
    box(337,724,148,37,18,'#ab9a88')
    text('暂未开放',411,742,21,'#fff8ef')
    ctx.restore()
}
function point(e) {
    if(!view || !e.touches || !e.touches.length) return
    const t=e.touches[0], d=view.devicePixelRatio||1
    const x=(t.clientX*d-view.x)*600/view.width
    const y=(t.clientY*d-view.y)*780/view.height
    if(x>=0 && x<=600 && y>=0 && y<=780) return {x,y}
}
wx.onTouchStart(e=>{
    drag=null
    const p=point(e)
    if(!p) return
    if(p.y<72) {
        daily=p.x>=300
        rank()
        paint()
    } else if(p.y>=listTop && p.y<listTop+listHeight) {
        if(status.includes('重试') && (!rows.length || (rows.length===1 && ownRank) || p.y>=548)) show(view)
        else drag=p.y
    } else if(p.y>=608 && p.y<=698 && status.includes('重试')) show(view)
})
wx.onTouchMove(e=>{
    const p=point(e)
    if(!p || drag==null) return
    offset=Math.max(0,Math.min(limit(),offset+drag-p.y))
    drag=p.y
    paint()
})
wx.onMessage(data=>{
    if(typeof data==='string') {
        try { data=JSON.parse(data) } catch (_) { return }
    }
    if(data.type==='revenue' && valid(data.score) && valid(data.day) && valid(data.today) && data.today<=data.score) {
        target={score:data.score,day:data.day,today:data.today}
        upload()
    } else if(data.type==='WXRender') {
        daily=false
        show(data)
    } else if(data.type==='WXDestroy') {
        generation++
        clearTimeout(midnight)
        view=images=drag=null
        rows=[]
        entries=[]
        ownRank=null
    }
})
