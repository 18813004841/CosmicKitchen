"use strict";

const $ = selector => document.querySelector(selector);
const kitchen = $("#kitchen");
const plates = $("#plates");
const dayMusic = new Audio();
dayMusic.preload = "none";
dayMusic.src = "../../Assets/Audio/Resources/BounceBean-Full-Loop.ogg";
dayMusic.loop = true;
dayMusic.volume = .32;

function syncDayMusic() {
    if (!shift || shift.ended || paused || document.hidden) {
        dayMusic.pause();
        if (shift?.ended) dayMusic.currentTime = 0;
        return;
    }
    dayMusic.play().catch(error => {
        if (error.name !== "AbortError") console.warn("无法播放营业背景音乐", error);
    });
}
document.addEventListener("visibilitychange", syncDayMusic);

const icon = (id, style = "") => `<svg class="${style}" aria-hidden="true"><use href="#${id}"/></svg>`;

function fit() {
    const insets = getComputedStyle(document.body);
    const width = document.documentElement.clientWidth - parseFloat(insets.paddingLeft) - parseFloat(insets.paddingRight);
    const viewportHeight = document.documentElement.clientHeight - parseFloat(insets.paddingTop) - parseFloat(insets.paddingBottom);
    const height = Math.min(1560, Math.max(1280, 720 * viewportHeight / width));
    kitchen.style.height = height + "px";
    kitchen.style.setProperty("--extra", height - 1280 + "px");
    // On shorter screens reserve space for all three dishes without moving the board between guests.
    kitchen.style.setProperty("--board-scale", Math.min(1, (528 + (height - 1280) * .4) / 678));
    kitchen.style.transform = `scale(${Math.min(width / 720, viewportHeight / height)})`;
}
window.addEventListener("resize", fit);
fit();

// Atlas order follows art/DinerIcons.png, one row per four items.
const foods = {
    C: [0,"芝士"], T: [1,"番茄"], F: [2,"面粉"], L: [3,"生菜"],
    B: [4,"牛肉"], E: [5,"鸡蛋"], N: [6,"面条"], P: [7,"月薯"]
};
const recipes = [
    {name:"鲜蔬沙拉", parts:"ETL", price:17},
    {name:"牛肉汉堡", parts:"LBF", price:25},
    {name:"芝士披萨", parts:"CTF", price:29},
    {name:"牛肉拉面", parts:"BEN", price:30},
    {name:"月薯浓汤", parts:"ETP", price:33}
];
const item = (id, label) =>
    `<i class="item" role="img" aria-label="${label}" style="--x:${id%4};--y:${Math.floor(id/4)}"></i>`;
const illustrated = (name,src) => '<i class="item" role="img" aria-label="'+name+'" style="background:center/contain no-repeat url('+src+')"></i>';
const food = code => foods[code] ? item(...foods[code]) : illustrated(...pantryArt[code]);
const dish = id => recipes[id].art ? illustrated(recipes[id].name,recipes[id].art) : item(id+8, recipes[id].name);
const coin = '<i class="sprite coin"></i>';
// Portraits in DayGuests.png, read left to right.
const guestNames = ["音桃", "星芙", "暮暮", "绯萝", "咔哒"];
const staff = [
    ["#aefadc","#19b699"], ["#ffe189","#ed7143"], ["#f4c2ff","#8859cc"],
    ["#b1e8ff","#345bab"], ["#b6faf3","#338cae"]
];
const crew = new Crew();
const { team, collection } = crew;
// Optional late-game preview for the standalone build. No save data is changed.
const previewDay = Number(new URLSearchParams(location.search).get("day"));
const preview = [1,2,3,4,5,7,10,11,12,15].includes(previewDay);
const progressKey = "cosmic-kitchen.tutorial.v1";
let checkpoint;
try { if (!preview) checkpoint = JSON.parse(localStorage.getItem(progressKey)); }
catch { /* Private browsing may only allow in-memory progress. */ }
const progress = new Shift.Progress(preview ? previewDay-1 : checkpoint?.completed ?? 0);
let lastReport = checkpoint?.report;
let pendingCounterUnlock = checkpoint?.pendingCounterUnlock ?? false;
function saveCheckpoint() {
    if (preview) return;
    try { localStorage.setItem(progressKey, JSON.stringify({completed:progress.completed, report:lastReport, pendingCounterUnlock})); }
    catch { console.warn("无法保存营业进度"); }
}
if (lastReport) crew.balance = lastReport.balance;
let day = progress.completed, shift = null, paused = false, lastTime, frameId;
let board, gridSize, pitch, selection, hint, stroke, drag;
const current = () => shift?.queue[0];

function palette([a,b]) {
    return `--a:${a};--b:${b}`;
}
function avatar(index, crew = false) {
    const image = `<i class="${crew ? "assistants" : "guests"}" data-face="${index}" style="--x:${index%3};--y:${Math.floor(index/3)}"></i>`;
    return crew ? `<div class="avatar" style="${palette(staff[index])}">${image}</div>` : image;
}

function notify(text) {
    const el = $("#message");
    el.textContent = text;
    el.classList.remove("show");
    void el.offsetWidth;
    el.classList.add("show");
}

let returnTo;
function showDialog(html, dismiss = closeDialog) {
    const overlay = $("#overlay");
    if (overlay.hidden) returnTo = document.activeElement;
    for (const el of kitchen.querySelectorAll("header, #lobby, #service")) el.inert = true;
    overlay.hidden = false;
    $(".dialog").innerHTML = '<button class="close" aria-label="关闭">×</button>' + html;
    $(".dialog h2").id = "panelTitle";
    $(".close").onclick = dismiss;
    ($(".dialog [autofocus]") || $(".close")).focus({preventScroll:true});
}
function refreshLedger() {
    const value=crew.balance.toLocaleString("zh-CN");
    const label=$("#ledgerBalance b");
    label.textContent=crew.balance>=1000000?String(crew.balance):value;
    const coinVisible=crew.balance<10000;
    $("#ledgerBalance .coin").hidden=!coinVisible;
    const length=label.textContent.length;
    const size=length>=7?21:25;
    label.style.fontSize=size+"px";
    label.style.transform="rotate(1.3deg) scaleX("+Math.min(1,(coinVisible?86:122)/(length*size))+")";
    $("#report").setAttribute("aria-label","营业账本，当前余额 "+value+" 金币");
}

function closeDialog() {
    if(!$("#lobby").hidden) refreshLedger();
    $("#overlay").hidden = true;
    $(".dialog").replaceChildren();
    for (const el of kitchen.querySelectorAll("[inert]")) el.inert = false;
    returnTo?.focus({preventScroll:true});
}
$("#overlay").onclick = e => {
    if (e.target === $("#overlay") && !$(".settlement")) $(".close").click();
};

function power(hero, value = hero.value) {
    if (hero.skill === "宣传") return `菜价 +${value}%`;
    if (hero.skill === "安抚") return `耐心 +${value}%`;
    return `冷却 ${value} 秒`;
}
function ability(hero) {
    if (hero.skill === "宣传") return `所有菜品售价提高 ${hero.value}%`;
    if (hero.skill === "安抚") return `耐心耗尽时恢复 ${hero.value}%，每位顾客限一次`;
    return `帮炒一道菜，冷却 ${hero.value} 秒`;
}
function revealCard(hero) {
    return `<div class="recruitFlip">
        <div class="hireBack"></div><div class="hireEdge"></div>
        <div class="hireFront"><div class="hireArt face${hero.face}"></div><strong>${hero.name}</strong></div>
        <i>✦</i><i>✦</i><i>✦</i></div>`;
}
function card(hero) {
    const grade=hero.grade;
    const trim = ["#c5e6ff", "#69ffdf", "#e2c3ff", "#ffdc66", "#ffc3f5"][grade];
    return `<button class="card" style="${palette(staff[hero.face])};--trim:${trim}">
        <em class="grade">${Crew.grades[grade]}</em>${avatar(hero.face, true)}
        <span class="details"><strong>${hero.name} · ${hero.skill}</strong><small>${power(hero)}</small></span>
    </button>`;
}

let featuredDish=null;
function showMenu(page = 0) {
    const rows=page===11 ? recipes.slice(0,5) : specials.slice(page*5,page*5+5);
    showDialog('<h2>菜单</h2>'+funds()+'<div class="menuList">'+rows.map((r,i)=>{
        const owned=recipes.includes(r);
        return '<div>'+(r.art?illustrated(r.name,r.art):dish(i))+'<strong>'+r.name+'</strong>'+
            '<span>'+[...r.parts].map(food).join("")+'</span><b>'+coin+r.price+'</b>'+
            '<button '+(owned || crew.balance<r.cost?'disabled':'')+'>'+(owned?'已解锁':'解锁<br>'+r.cost.toLocaleString())+'</button></div>';
    }).join("")+'</div><div class="menuPages"><button>‹ 上一页</button><strong>'+
        (page===11?'初始菜品':'第 '+(page+1)+' 阶 · 共 11 阶')+'</strong><button>下一页 ›</button></div>');
    const turns=document.querySelectorAll(".menuPages button");
    turns[0].onclick=()=>showMenu((page+11)%12);
    turns[1].onclick=()=>showMenu((page+1)%12);
    document.querySelectorAll(".menuList button").forEach((button,i)=>button.onclick=()=>{
        const row=rows[i];
        if(recipes.includes(row) || crew.balance<row.cost) return;
        crew.balance-=row.cost;
        recipes.push(row);
        featuredDish=recipes.length-1;
        showMenu(page);
        notify(row.name+"已加入菜单");
    });
}

function showDorm(previous = closeDialog) {
    const residents = [...collection];
    const progress = h => h.cost === undefined ? "已满级" :
        crew.canUpgrade(h) ? "可升级" : `${h.points}/${h.requiredShards} 碎片`;
    showDialog(`<h2>员工宿舍</h2>
        <div id="residents">${residents.map(h => `<div>${card(h)}
            <small>${team.includes(h) ? "已上阵" : "休息中"} · ${progress(h)}</small></div>`).join("")}</div>
        <p class="note">${residents.length ? "点选员工可上阵或升级" : "宿舍还空着，先招募一位助手吧"}</p>
        <button id="find" class="goldButton">招募助手</button>`, previous);
    $("#residents").querySelectorAll(".card").forEach((el, i) => {
        const employee = residents[i];
        el.onclick = () => staffPicker(team.findIndex(h => h.skill === employee.skill),
            employee, () => showDorm(previous));
    });
    $("#find").onclick = recruitPanel;
}

function showCrew() {
    showDialog(`<h2>助手排班</h2>
        <div id="crew">${team.map(h => card(h)).join("")}</div>
        <div class="skills">${team.map(h => `<p><strong>${h.skill}</strong>${ability(h)}</p>`).join("")}</div>
        <p class="note">点选助手可升级或更换同技能的伙伴</p>
        <div class="crewActions"><button class="quiet">员工宿舍</button>
            <button id="find" class="goldButton">招募助手</button></div>`);
    [...$("#crew").children].forEach((el,i) => el.onclick = () => showSwap(i));
    $(".quiet").onclick = () => showDorm(showCrew);
    $("#find").onclick = recruitPanel;
}

function showSwap(slot) {
    const active=team[slot];
    const choices=[active,...[...collection].filter(h=>h!==active && h.skill===active.skill)];
    showDialog(`<h2>替换上阵</h2><div class="swaps">${choices.map((h,i)=>`
        <section>${avatar(h.face,true)}<div><strong>${h.name} · ${Crew.grades[h.grade]}</strong>
        <span>${i ? "候补" : "上阵中"} · ${h.skill}</span><p>${h.skill==="安抚" ? "耐心恢复 "+h.value+"% · 每人一次" : ability(h)}</p></div>
        <button class="goldButton">${i?"上阵":"详情"}</button></section>`).join("")}
        ${choices.length===1?"<p>暂无同技能替补，可招募更多助手</p>":""}</div>
        <button id="recruitMore" class="goldButton">招募助手</button>`,showCrew);
    document.querySelectorAll(".swaps button").forEach((button,i)=>button.onclick=()=>{
        if(!i) return staffPicker(slot,active,()=>showSwap(slot));
        team[slot]=choices[i];
        showOnDuty();
        showCrew();
    });
    $("#recruitMore").onclick=recruitPanel;
}

function funds() {
    return `<div class="funds">${coin}${crew.balance.toLocaleString("zh-CN")}</div>`;
}

function staffPicker(slot, resident = null, back = showCrew) {
    const active = team[slot], h = resident || active;
    const peers = [...collection].filter(other => other.skill === h.skill && other !== h);
    const max = h.cost === undefined, need = h.requiredShards;
    const assist = h.skill === "助攻", soothe = h.skill === "安抚";
    const unit = assist ? "秒" : "%";
    const metric = assist ? "代炒间隔" : soothe ? "耐心恢复" : "售价提升";
    const description = assist ? "点击助攻，帮炒一道菜" : soothe ? "耐心耗尽时恢复，每人一次" : "提高所有菜品的售价";
    const missing = !max && h.points >= need && crew.balance < h.cost;
    showDialog(`<div class="heroUpgrade">
        <div class="upgradeTitle"><h2>英雄升级</h2>${funds()}</div>
        <div class="heroBanner ${assist ? "luma" : ""}">
            ${assist ? "" : avatar(h.face,true)}
            <div><strong>${h.name}</strong><span>${h === active ? "上阵中" : "已招募"}</span>
            <div><span>${Crew.grades[h.grade]}</span> → <span>${max ? "满级" : Crew.grades[h.grade+1]}</span></div></div>
        </div>
        <div class="skillTicket">
            ${assist ? '<i class="wok"></i>' : avatar(h.face,true)}
            <div><strong>${h.skill}</strong><span>${assist ? "手动触发" : "被动技能"}</span><br>${description}</div>
            <div>${metric}<b>${h.value}${unit}</b>${max ? "" : "→"}<strong>${max ? "已满级" : (h.value+h.step)+unit}</strong></div>
        </div>
        <div class="heroProgress">✦ 英雄碎片<small>${missing ? "还差 "+(h.cost-crew.balance).toLocaleString()+" 金币" : ""}</small>
            <strong>${max ? "已满级" : h.points+"/"+need}</strong></div>
        <div class="heroMeter"><i class="filled" style="flex:0 0 ${max?100:Math.min(100,h.points*100/need)}%"></i></div>
        <div class="upgradeActions"><button class="equip">${h === active ? "查看阵容" : "替换"+active.name}</button>
            <button class="goldButton upgrade" ${crew.canUpgrade(h) ? "" : "disabled"}>${max ? "已满级" : "升级 "+coin+h.cost.toLocaleString("zh-CN")}</button></div>
        ${peers.map(other=>'<button class="peer">查看'+other.name+' · '+Crew.grades[other.grade]+'</button>').join("")}
    </div>`, back);
    $(".equip").onclick = () => {
        team[slot] = h;
        showOnDuty();
        showCrew();
    };
    $(".upgrade").onclick = () => {
        if (crew.upgrade(h)) {
            staffPicker(slot,h,back);
            notify(`${h.name} 已升至 ${Crew.grades[h.grade]}`);
        }
    };
    $(".dialog").querySelectorAll(".peer").forEach((el,i) => el.onclick = () => staffPicker(slot,peers[i],back));
}

function drawTen() {
    const cards=crew.drawTen();
    if(!cards) return;
    const fresh=cards.filter(c=>!c.duplicate);
    function reveal(index) {
        if(index>=fresh.length) return showBatch(cards,fresh.length);
        const hero=fresh[index].hero;
        const last=index===fresh.length-1;
        const skip=()=>advance(fresh.length);
        showDialog(`<h2>新伙伴加入！<small>${index+1} / ${fresh.length}</small></h2>${revealCard(hero)}
            <p>${ability(hero)}</p>
            <button class="goldButton" id="nextPartner">${last?"查看汇总":"下一位"}</button>
            <button class="quiet" id="skipPartners">跳过动画</button>`,skip);
        const next=$("#nextPartner");
        const timer=setTimeout(()=>advance(index+1),1550);
        function advance(to) {
            if(!next.isConnected) return;
            clearTimeout(timer);
            reveal(to);
        }
        next.onclick=()=>advance(index+1);
        $("#skipPartners").onclick=skip;
        chime([523,784,1046]);
    }
    reveal(0);
}

function showBatch(cards,added) {
    chime([523,659,784,1046]);
    showDialog(`<h2>十连招募</h2>${funds()}
        <div class="batch">${cards.map(({hero,duplicate},i)=>`<div style="--i:${i}">
        ${avatar(hero.face,true)}<strong>${hero.name}</strong>
        <span class="${duplicate?"":"fresh"}">${duplicate?"碎片 +1":"新伙伴"}</span></div>`).join("")}</div>
        <p>新伙伴 ${added} 位　 ·　 专属碎片 ${10-added} 枚</p>
        <div class="offers"><button class="goldButton" id="visitDorm">员工宿舍</button>
        <button id="drawTen" class="goldButton" disabled>再抽十次 ${(Crew.drawCost*10).toLocaleString()}</button></div>
        <button class="quiet">返回招募</button>`,recruitPanel);
    $("#visitDorm").onclick=()=>showDorm(recruitPanel);
    const repeat=$("#drawTen");
    repeat.onclick=drawTen;
    if(crew.balance>=Crew.drawCost*10) setTimeout(()=>repeat.disabled=false,620);
    $(".quiet").onclick=recruitPanel;
}

function recruitPanel() {
    const maxed = !crew.pool.length;
    const offer=(id,title,cost)=>`<div><button id="${id}" class="goldButton" ${!maxed && crew.balance>=cost?"":"disabled"}>${title}</button>
        <small>${maxed?"全部满级":coin+cost.toLocaleString()+(cost>crew.balance?" · 差 "+(cost-crew.balance).toLocaleString():" 金币")}</small></div>`;
    showDialog(`<h2>招募助手</h2>
        ${funds()}
        <div class="packFan" aria-hidden="true"><i></i><i></i><i></i></div>
        <button class="quiet" id="visitDorm">员工宿舍　${collection.size} 人　›</button>
        <p class="note">只出普通卡，重复卡转为 1 枚专属碎片<br>升级依次需要 10、30、90、270 枚碎片和金币</p>
        <div class="offers">${offer("draw","招募一次",Crew.drawCost)}${offer("drawTen","十连招募",10*Crew.drawCost)}</div>
        <button class="quiet" id="lineup">查看阵容</button>`);
    $("#visitDorm").onclick = () => showDorm(recruitPanel);
    $("#lineup").onclick = showCrew;
    $("#drawTen").onclick = drawTen;
    $("#draw").onclick = () => {
        const result = crew.draw();
        if (!result) return;
        const { hero, duplicate } = result;
        const slot = team.findIndex(h => h.skill === hero.skill);
        showDialog(`<h2>${duplicate ? "英雄碎片 +1" : "新伙伴加入！"}</h2>${revealCard(hero)}
            <p>${duplicate ? `${hero.name} · ${Crew.grades[hero.grade]}　英雄碎片 ${hero.points}/${hero.requiredShards}` : ability(hero)}</p>
            <button class="goldButton">${duplicate ? (crew.canUpgrade(hero) ? "去升级" : "查看升级") : "立即上阵"}</button>
            <button class="quiet">返回招募</button>`);
        $(".dialog .goldButton").onclick = () => {
            if (duplicate) return staffPicker(slot, hero, () => showDorm(recruitPanel));
            team[slot] = hero;
            showOnDuty();
            showCrew();
        };
        $(".quiet").onclick = recruitPanel;
    };
}

const levels=[0,0,0,0], stationPrices=[1200,3600,10800,32400,97200];
function stationPanel() {
    const names=["切条台","油炸锅","饮料机","打包台"];
    const time=(i,n)=>Number(Shift.secondsFor(i,n).toFixed(2))+"秒";
    const owned=crew.autoServe, price=Crew.autoServeCost;
    const lv=crew.vacuumLevel, cost=Crew.vacuumPrices[lv];
    const vacuum=`<div class="vacuumRow"><i class="coinVacuum"></i>
        <section><strong>自动收币机 Lv.${lv}</strong><span>巡逻并自动吸取钱币</span><b style="--level:${lv}"></b></section>
        <button ${!cost || crew.balance<cost?"disabled":""}>${!cost?"已满级":(lv?"升级":"购买")+"<br>"+cost.toLocaleString()+" 金币"}</button>
        <small>${!cost?"已解锁拖尾":crew.balance<cost?"还差 "+(cost-crew.balance).toLocaleString():lv?"提升收币速度":"永久生效"}</small></div>`;
    const permit=`<div class="dispatch"><i class="equipment"></i>
        <section><strong>自动出餐</strong><span>按订单自动送出<br>备好的薯条和饮料</span></section>
        <button ${owned || crew.balance<price?"disabled":""}>${owned?"已拥有":"购买<br>"+price.toLocaleString()+" 金币"}</button>
        <small>${!owned && crew.balance<price?"还差 "+(price-crew.balance).toLocaleString():"永久生效"}</small></div>`;
    showDialog('<h2>厨房设备</h2>'+funds()+'<div class="workshop">'+levels.map((level,i)=>{
        const max=level>=5, cost=stationPrices[level], buy=!max && crew.balance>=cost;
        const perk=i===0?(level>=5?"每锅 5 包":level>=3?"每锅 4 包 · 5级 5包":"3级 4包 · 5级 5包"):
            (level>=3?"已开启 · ":"3级 · ")+["","自动装盘","点击接饮料","自动打包"][i];
        return '<div><i class="equipment"></i><section><strong>'+names[i]+'　Lv.'+level+'</strong><span>'+
            time(i,level)+(max?'':' → '+time(i,level+1))+'</span><b style="--level:'+level+'"></b><em>'+perk+'</em></section>'+
            '<button '+(buy?'':'disabled')+'>'+(max?'已满级':'升级<br>'+cost.toLocaleString()+' 金币')+'</button><small>'+(max?'已提速至上限':buy?'节省 '+time(i,9):'还差 '+(cost-crew.balance).toLocaleString())+'</small></div>';
    }).join("")+permit+vacuum+'</div>');
    document.querySelectorAll(".workshop button").forEach((button,i)=>{
        if(i===5) {
            button.onclick=()=>{ if(crew.upgradeVacuum()) { stationPanel(); chime([523,784,1046]); } };
            return;
        }
        tile(button.parentNode.firstElementChild,[22,25,15,26,23][i]);
        button.onclick=()=>{
            if(i===4) {
                if(crew.buyAutoServe()) { stationPanel(); chime([523,784,1046]); }
                return;
            }
            const cost=stationPrices[levels[i]];
            if(levels[i]>=5 || crew.balance<cost) return;
            crew.balance-=cost;
            levels[i]++;
            stationPanel();
            chime([523,784,1046]);
        };
    });
}
$("#stations").onclick=stationPanel;
$("#menu").onclick = ()=>showMenu();
$("#dorm").onclick = () => showDorm();
$("#staff").onclick = showCrew;
$("#recruit").onclick = recruitPanel;
$("#report").onclick = showSettlement;

function showSettlement() {
    const report = $("#service").hidden ? lastReport : shift;
    if (!report) return showDialog("<h2>营业账本</h2><p>完成首次营业后，可在这里查看收支。</p>");
    const { served, lost, earned, penalty, netEarned, promo, promoter, promotionEarned } = report;
    const amount = value => value.toLocaleString("zh-CN", { signDisplay:"exceptZero" });
    function returnToDiner() {
        if (!$("#service").hidden && progress.confirm(shift)) {
            lastReport = {served,lost,earned,penalty,netEarned,promo,promoter,promotionEarned,balance:crew.balance};
            const feature = progress.newFeature;
            pendingCounterUnlock = feature === "fries" || feature === "drinks";
            saveCheckpoint();
            night();
            closeDialog();
            if (!pendingCounterUnlock && feature) playUnlock(feature);
            return;
        }
        closeDialog();
    }
    showDialog(`<div class="settlement">
        <div class="mascot" aria-hidden="true">${avatar(0)}</div>
        <h2>营业结算</h2>
        <div class="profit ${netEarned < 0 ? "loss" : ""}">
            <strong>${netEarned < 0 ? "今日亏损" : "今日盈利"}</strong>
            <b>${coin}${amount(netEarned)}</b>
        </div>
        <div class="totals">
            <div>完成订单<strong><b>${served}</b> 单</strong></div>
            <div>流失顾客<strong class="${lost ? "loss" : ""}"><b>${lost}</b> 位</strong></div>
        </div>
        <div class="ledger">
            <div>营业收入<b>${coin}${amount(earned)}</b></div>
            ${promo ? `<div class="promo"><i class="bust">${staffSprite(promoter.face)}</i><span>${promoter.name} · 宣传 +${promo}%<small>已计入营业收入</small></span><b>${coin}${amount(promotionEarned)}</b></div>` : ""}
            <div>超时惩罚<b class="${penalty ? "loss" : ""}">${coin}${amount(-penalty)}</b></div>
            <div>当前余额<b>${coin}${crew.balance.toLocaleString("zh-CN")}</b></div>
        </div>
        <p class="note">每笔超时订单扣 ${Shift.penaltyPercent}%，余额最低为 0</p>
        <button class="goldButton" autofocus>回到餐厅</button>
    </div>`,returnToDiner);
    const button = $(".settlement .goldButton");
    button.onclick = returnToDiner;
    if ($("#service").hidden || matchMedia("(prefers-reduced-motion: reduce)").matches) return;

    const overlay = $("#overlay"), receipt = $(".settlement");
    const digits = $(".profit b").lastChild;
    const start = performance.now();
    let frame;
    function reveal(event) {
        // A tap during the entrance completes it without also dismissing the receipt.
        event?.stopPropagation();
        cancelAnimationFrame(frame);
        overlay.removeEventListener("click", reveal, true);
        receipt.classList.remove("entering");
        digits.data = amount(netEarned);
    }
    function count(now) {
        const elapsed = now - start;
        if (elapsed >= 1200) return reveal();
        const progress = Math.min(1, Math.max(0, (elapsed - 280) / 600));
        digits.data = amount(Math.round(netEarned * (1 - (1 - progress) ** 2)));
        frame = requestAnimationFrame(count);
    }
    receipt.classList.add("entering");
    overlay.addEventListener("click", reveal, true);
    count(start);
}

// Top-left rectangles in the two 1254px staff sheets, indexed by crew face.
const lobbyFaces = [
    ["A",697,631,394,569], ["A",118,25,485,563], ["A",696,24,418,564],
    ["B",150,6,413,578], ["A",213,632,333,568]
];
function staffSprite(face, slot = 0, headOnly = false) {
    let [sheet,x,y,w,h] = lobbyFaces[face];
    if (headOnly) {
        const side = Math.min(w,h*.74);
        x += (w-side)/2;
        y += h*.015;
        w = h = side;
    }
    return `<i class="sheet${sheet}" style="--x:${x};--y:${y};--w:${w};--h:${h};--slot:${slot}"></i>`;
}
function showOnDuty() {
    $("#onDuty").innerHTML = team.map(({face}, slot) => staffSprite(face,slot)).join("");
}
const unlocks = {
    fries: ["薯条制作","#tray","#fryer","#potato"],
    drinks: ["饮料机",'[data-task="pour"]'],
    crew: ["招募、排班与宿舍","#recruit","#staff","#dorm"],
    menu: ["菜单","#menu"],
    equipment: ["厨房设备","#stations"]
};

async function playUnlock(feature) {
    const [title,...selectors] = unlocks[feature];
    const targets = selectors.map($);
    const layer = $("#service").hidden ? $("#lobby") : counter;
    const shade = document.createElement("div");
    shade.className = "unlockShade";
    const label = document.createElement("strong");
    label.className = "unlockTitle";
    label.textContent = "已解锁  " + title;
    const stage = kitchen.getBoundingClientRect();
    const unit = stage.width / 720;
    const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
    kitchen.inert = true;
    layer.append(shade);
    kitchen.append(label);
    chime([523,659,784,1046]);
    try {
        const flights = targets.map((el,i)=>{
            const rect = el.getBoundingClientRect();
            const x = (stage.left+stage.width/2-rect.left-rect.width/2)/unit;
            const y = (stage.top+stage.height/2-rect.top-rect.height/2)/unit;
            const lane = (i-(targets.length-1)/2)*170;
            const zoom = (targets.length===1 ? 228 : 156)*unit/Math.max(rect.width,rect.height);
            const pose = (dx,dy,k)=>"translate("+dx+"px,"+dy+"px) scale("+k+")";
            const focus = pose(x+lane,y,zoom);
            const glow = "drop-shadow(0 0 14px #ffdc61)";
            el.style.zIndex = 9;
            const frames = reduced ? [{opacity:0},{opacity:1}] : [
                {transform:pose(x,y,.02),opacity:0,offset:0},
                {transform:focus,opacity:1,filter:glow,offset:.2},
                {transform:focus,filter:glow,offset:.39},
                {transform:pose((x+lane)/2,y/2-62,(zoom+1)/2),offset:.61},
                {transform:pose(0,0,1),filter:glow,offset:.84},
                {transform:pose(0,0,1.1),offset:.92},
                {transform:pose(0,0,1),offset:1}
            ];
            return el.animate(frames,{duration:reduced?650:1220,delay:i*100,fill:"backwards"}).finished;
        });
        await Promise.allSettled(flights);
    } finally {
        for (const el of targets) el.style.zIndex = "";
        shade.remove();
        label.remove();
        kitchen.inert = false;
    }
}

function night() {
    $("#menu").hidden = !progress.menu;
    $("#stations").hidden = !progress.equipment;
    for (const id of ["#staff","#recruit","#dorm","#onDuty"]) $(id).hidden = !progress.crew;
    $("#start").classList.toggle("prompt", progress.completed === 1);
    refreshLedger();
    syncDayMusic();
    kitchen.className = "night";
    $("#service").hidden = true;
    $("#lobby").hidden = false;
    $("#message").classList.remove("show");
    showOnDuty();
}

let cues;
const casts = [];
function chime(notes) {
    if (cues?.state !== "running" || document.hidden) return;
    notes.forEach((hz, i) => {
        const start = cues.currentTime + i * .11;
        const tone = cues.createOscillator(), gain = cues.createGain();
        tone.frequency.value = hz;
        gain.gain.setValueAtTime(0, start);
        gain.gain.linearRampToValueAtTime(.13, start + .012);
        gain.gain.exponentialRampToValueAtTime(.001, start + .22);
        tone.connect(gain).connect(cues.destination);
        tone.start(start);
        tone.stop(start + .23);
    });
}

function cast(guest, slot = -1) {
    const node = document.createElement("div");
    node.className = "flight skillOrb" + (slot < 0 ? " heal" : "");
    node.textContent = slot < 0 ? "♥" : "✦";
    kitchen.append(node);
    const hero = team.find(h => h.skill === (slot < 0 ? "安抚" : "助攻"));
    const source = document.createElement("div");
    source.className = "heroCast" + (slot < 0 ? " healing" : "");
    source.innerHTML = `<i class="bust">${staffSprite(hero.face)}</i><span>${hero.name}<strong>${hero.skill}</strong></span>`;
    source.setAttribute("aria-hidden","true");
    $(".orderHeader").append(source);
    casts.push({ guest, slot, node, source, start:shift.seconds });
    updateCasts();
}

// Use the shift clock so pausing also suspends the flight and its impact.
function updateCasts() {
    for (let i = casts.length - 1; i >= 0; i--) {
        const {guest, slot, node, source, start} = casts[i];
        const heal = slot < 0;
        const valid = !shift.ended && (heal ? shift.queue.includes(guest) :
            guest === current() && !guest.done[slot]);
        const age = start - shift.seconds;
        const t = Math.min(1,Math.max(0,(age-.30)/.52));
        const reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
        const enter = reduced ? 1 : Math.min(1,age/.21);
        source.style.transform = "translateX("+(-140*(1-enter)**2)+"%)";
        source.style.opacity = i === casts.length-1 ? enter : 0;
        node.hidden = age < .30;
        if (!valid || t >= 1) {
            node.remove();
            source.remove();
            casts.splice(i,1);
            if (!valid) continue;
            if (heal) {
                notify(`安抚生效 · 耐心恢复 ${shift.soothe}%`);
                chime([659,988,1318]);
            } else {
                handle(shift.assist());
                chime([523,784]);
            }
            continue;
        }
        const target = heal ? $("#line").children[shift.queue.indexOf(guest)].querySelector(".guests")
            : $("#dishes").children[slot].firstElementChild;
        const rect = kitchen.getBoundingClientRect(), scale = 720 / rect.width;
        const a = source.getBoundingClientRect(), b = target.getBoundingClientRect();
        const p = reduced ? 1 : t;
        const tx = (b.left+b.width/2-rect.left)*scale;
        const ty = (b.top+b.height/2-rect.top)*scale;
        const x = (a.left+a.width*.19-rect.left)*scale;
        const y = (a.top+a.height*.5-rect.top)*scale;
        const q = 1-p;
        node.style.left = q*q*x + 2*q*p*(heal ? (x+tx)/2 : -29) + p*p*tx + "px";
        node.style.top = q*q*y + 2*q*p*(heal ? ty-32 : (ty+y)/2) + p*p*ty + "px";
        node.style.transform = "scale("+(.36+.23*p)+")";
    }
}

async function newDay() {
    if (!$("#overlay").hidden || (shift && !shift.ended)) return;
    if (window.AudioContext) {
        cues ??= new AudioContext();
        cues.resume().catch(() => {});
    }
    day = progress.completed + 1;
    const activeTeam = progress.crew ? team : [];
    shift = new Shift({ day, levels, autoServe:crew.autoServe, vacuumLevel:crew.vacuumLevel, recipes, crew:activeTeam, balance:crew.balance });
    if(featuredDish!=null) {
        shift.queue[0]=shift.guest(0,[featuredDish,1],36);
        shift.queue[0].drink=progress.drinks;
        shift.queue[0].fries=true;
        featuredDish=null;
    }
    shift.promoter = activeTeam.find(h => h.skill === "宣传");
    $('[data-task="pour"]').hidden = !progress.drinks;
    for (const id of ["#tray","#fryer","#potato"]) $(id).hidden = !progress.fries;
    paused = false;
    syncDayMusic();
    kitchen.className = "day";
    $("#message").classList.remove("show");
    $("#service").hidden = false;
    $("#lobby").hidden = true;
    $("#calendar span").textContent = "营业中";
    $("#powers").innerHTML = activeTeam.map(h => `<button class="power" data-skill="${h.skill}">
        <div class="avatar" style="${palette(staff[h.face])}">${staffSprite(h.face,0,true)}</div><span>${h.skill}<small>${power(h)}</small></span></button>`).join("");
    [...$("#powers").children].forEach((el, i) => {
        const hero = team[i];
        el.onclick = () => {
            if (!advance()) return;
            if (!shift.seconds || shift.counter) return;
            if (hero.skill !== "助攻" || shift.assistLeft > 0) return notify(ability(hero));
            if (!casts.some(c => c.slot >= 0)) cast(current(), current().done.indexOf(false));
        };
    });
    changeGuest();
    resetGuide();
    $('[data-task="pack"]').setAttribute("aria-label",shift.autoPack?"自动打包":"长按打包");
    $('[data-task="pour"]').setAttribute("aria-label",shift.tapPour?"点击接饮料":"长按接饮料");

    refreshQueue();
    if (pendingCounterUnlock && ["fries","drinks"].includes(progress.newFeature)) {
        pendingCounterUnlock = false;
        saveCheckpoint();
        await playUnlock(progress.newFeature);
        lastGuideInput = performance.now();
    }
    updateClock();
    lastTime = performance.now();
    frameId = requestAnimationFrame(frame);
}

const counter = $("#counter"), cash = $("#cash");
let hand = null, visibleTicket = null, cashOwner = null;
const cashPoints = [];

// Scatter across the patience bars and ticket header.
function scatterPoint(bill) {
    const width=bill?40:23;
    let best,score=-Infinity;
    for (let n=0;n<28;n++) {
        const x=55+width+Math.random()*(610-2*width);
        let clearance=720;
        for (const [i,p] of cashPoints.entries()) if(shift.cash[i])
            clearance=Math.min(clearance,Math.abs(x-p.x)-width-p.width);
        if(clearance>score){best={x,width}; score=clearance;}
        if(score>=0) break;
    }
    return best;
}

function renderCash() {
    if(cashOwner !== shift) {
        $("#thief").hidden=true;
        $("#vacuum").hidden=!shift.vacuum;
        cashOwner = shift;
        cashPoints.length = 0;
        cash.replaceChildren();
    }
    cash.hidden = !shift.cash.some(Boolean);
    if(cash.hidden || cashPoints.length===shift.cash.length) return;
    let batch=0;
    shift.coinLanding=shift.seconds-.46;
    for(let i=cashPoints.length;i<shift.cash.length;i++) {
        const value=shift.cash[i], p=scatterPoint(value>=100);
        const el=document.createElement("div");
        el.className="loose money"+Math.min(100,value)+(value>100?" bundle":"");
        el.textContent=value;
        el.setAttribute("aria-label",value+" 元");
        p.y=Math.random()*55-26;
        el.style.cssText="left:"+p.x+"px;top:"+(34+p.y)+"px;--dx:"+(155-p.x)+"px;--dy:-95px;--delay:"+Math.min(batch++*32,240)+"ms;--tilt:"+(Math.random()*20-10)+"deg";
        cash.append(el);
        cashPoints.push({...p,el,showHandAt:performance.now()+620+Math.min((batch-1)*32,240),landed:shift.seconds-.62-Math.min((batch-1)*.032,.24)});
    }
}

function collectDrop(i) {
    if(!shift.cash[i]) return;
    const el=cashPoints[i].el;
    flyToWallet(el);
    el.hidden=true;
    chime([660+90*(i%5)]);
    handle(shift.pickCoin(i));
}
function renderVacuumTrail(v, oldX) {
    const layer=$("#vacuumTrail");
    layer.hidden=!v || v.level!==5 || shift.ended;
    if(layer.hidden) return;
    const trail=v.trail??=[], now=Shift.durationSeconds-shift.seconds;
    while(trail.length && now-trail[0].time>=.34) trail.shift();
    if(v.x!==oldX && (!trail.length || now-trail[trail.length-1].time>=.025))
        trail.push({x:v.x+(v.left?29:-29),y:v.y,time:now});
    const ctx=layer.getContext("2d");
    ctx.clearRect(0,0,720,100);
    for(const [n,p] of trail.entries()) {
        const fade=1-(now-p.time)/.34;
        function dot(dy,r,color) {
            ctx.beginPath();
            ctx.arc(p.x,p.y+50+dy,r*fade,0,Math.PI*2);
            ctx.fillStyle=color;
            ctx.fill();
        }
        ctx.globalAlpha=fade;
        dot(0,10,"#19efff57");
        dot(0,5,"#c7ffffed");
        if(n%3===0) dot(-10,3,"#ffd450");
    }
}
function updateVacuum(dt) {
    const v=shift.vacuum, el=$("#vacuum");
    el.hidden=!v || shift.ended;
    if(el.hidden) { $("#vacuumTrail").hidden=true; return; }
    const oldX=v.x, i=shift.moveVacuum(dt,cashPoints);
    renderVacuumTrail(v,oldX);
    if(i>=0) collectDrop(i);
    const age=shift.pickupDelay-v.suction;
    const pulse=v.suction>0?Math.max(0,1-age/.2):0, pop=pulse*Math.cos(age*28);
    el.style.transform="translate("+(v.x-40)+"px,"+(v.y-38+1.3*Math.sin(shift.seconds*16))+"px) scale("+
        (v.left?-1:1)*(1+pop*.075)+","+(1-pop*.086)+")";
    el.classList.toggle("sucking",pulse>0);
    if(pulse>0) el.style.setProperty("--pulse",pulse);
    if(v.target<0) {
        if(el.childElementCount) el.replaceChildren();
        return;
    }
    if(!el.childElementCount) el.innerHTML="<i></i><i></i><i></i>";
    for(let n=-1;n<=1;n++) {
        const t=(1+(Shift.durationSeconds-shift.seconds)*4+n*.35)%1;
        const style=el.children[n+1].style;
        style.width=(6+7*t)+"px";
        style.opacity=Math.sin(t*Math.PI);
        style.transform="translate("+(51-26.5*t)+"px,"+n*(11-8*t)+"px)";
    }
}
const intruder = $("#thief");
intruder.onpointerdown = e => {
    if (!e.isPrimary || e.button!==0 || paused || !shift?.dismissThief()) return;
    notify("赶走了小偷");
    chime([780,960]);
};
function updateThief(dt) {
    const stolen=shift.moveThief(dt,i=>shift.seconds<=cashPoints[i].landed?cashPoints[i].x:-1);
    if(stolen) {
        cashPoints[stolen.target].el.hidden=true;
        renderCash();
        notify("小偷偷走了 "+stolen.value+" 金币");
    }
    const thief=shift.thief;
    intruder.hidden=shift.ended || !thief;
    if(intruder.hidden) return;
    intruder.classList.toggle("fleeing",!!thief.fleeing);
    const bob=Math.abs(Math.sin(shift.seconds*12))*6;
    intruder.style.transform="translate("+(thief.x-45)+"px,"+(-bob)+"px) scaleX("+(thief.left?-1:1)+")";
}

function releaseHand() {
    if (hand?.btn?.id === "potato") shift.cancelSlicing();
    hand = null;
    shift?.cancelHold();
    renderCounter();
}

function tile(el, index) {
    el.style.backgroundPosition = (index%8*100/7)+"% "+(Math.floor(index/8)*100/3)+"%";
}

function renderPotatoShower(elapsed) {
    const layer=$("#potatoShower");
    layer.hidden=elapsed<0 || elapsed>=.94;
    if(layer.hidden) return;
    if(!layer.childElementCount) layer.innerHTML="<i></i><b></b>".repeat(16);
    for(let i=0;i<16;i++) {
        const stick=layer.children[2*i], splash=layer.children[2*i+1];
        const local=elapsed-i*.0115, flight=.39+.025*(i%4);
        const u=Math.min(1,Math.max(0,local/flight)), impact=local-flight;
        const endX=410+i*23%66, endY=39+i*7%13;
        const x=(535+i%5*10)*(1-u)+endX*u+(i*29%55-27)*4*u*(1-u);
        const y=(-60+i*19%34)*(1-u*u)+endY*u*u-(26+i*17%36)*4*u*(1-u);
        const sink=Math.min(1,Math.max(0,impact/.20));
        stick.hidden=sink>=1;
        if(!stick.hidden) {
            const angle=(-16+i*11%33)*(1-u)+(i%2?-1:1)*(240+i*19%56)*u;
            stick.style.opacity=1-sink;
            stick.style.height=(32+i*7%16)+"px";
            stick.style.transform="translate("+x+"px,"+(y+sink*6)+"px) translate(-50%,-50%) rotate("+angle+"deg) scale("+(1-sink/3)+","+(1-sink)+")";
        }
        splash.hidden=impact<0 || impact>=.29;
        if(!splash.hidden) {
            const v=impact/.29;
            const sx=endX+(i%2?-1:1)*v*17, sy=endY-(13+i*11%24)*4*v*(1-v);
            splash.style.transform="translate("+sx+"px,"+sy+"px) scale("+(1-v)+")";
        }
    }
}

function renderFryer() {
    const t=shift.fryTime, ready=t>=shift.readyTime, frying=t>=shift.cutTime && !ready;
    const potato=$("#potato"), fryer=$("#fryer"), tray=$("#tray");
    tile(tray,16+shift.fries);
    tray.setAttribute("aria-label","薯条 "+shift.fries+"/"+Shift.capacity);
    tray.classList.toggle("lit", !!shift.fries && current().fries && !current().gotFries);
    tile(fryer,ready?25:24);
    if (ready) fryer.dataset.remaining=shift.fryerPortions+"包";
    else delete fryer.dataset.remaining;
    fryer.classList.toggle("lit",ready && shift.fries<Shift.capacity);
    fryer.classList.toggle("cooking",frying);
    fryer.style.setProperty("--cook",(t-shift.cutTime)/(shift.readyTime-shift.cutTime));
    potato.classList.toggle("lit",t<0 && !shift.fries && current().fries && !current().gotFries);
    renderPotatoShower(t-shift.sliceTime);
    const cut=t>=0 && t<shift.sliceTime, flying=$("#flying"), slash=$("#slash");
    potato.classList.toggle("busy",t>=0);
    flying.hidden=!cut;
    slash.hidden=true;
    if (cut) {
        const phase=.68*t/shift.sliceTime;
        const y=-120*Math.sin(Math.min(phase/.08,1)*Math.PI/2);
        const strike=phase*8.5+.28, beat=strike%1;
        tile(flying,22);
        flying.style.transform="translateY("+y+"px) rotate("+(10*Math.sin(strike*6.28))+"deg) scale(1.16)";
        if(beat<.82) {
            tile(slash,Math.floor(strike)%2===0?27:28);
            slash.hidden=false;
            slash.style.opacity=Math.sin(beat/.82*Math.PI);
            slash.style.translate="-5px "+(y-16+beat*32)+"px";
        }
    }
}

function kitchenTap(id) {
    if (id==="potato") {
        if (!shift.startFrying()) return notify(shift.fryTime>=shift.readyTime?"点击炸锅取出薯条":"薯条制作中");
    } else if (id==="fryer") {
        if (!shift.takeFries()) return notify(shift.fryTime<0?"先按住土豆切条":shift.fryTime<shift.readyTime?"还在油炸":"托盘已满");
        fly('<i class="equipment friesIcon"></i>',$("#fryer"),$("#tray"));
    } else {
        if (!shift.serveFries()) return notify(!current().fries?"顾客没有点薯条":current().gotFries?"已送出薯条":shift.fryTime>=shift.readyTime?"点击炸锅取出薯条":shift.fryTime<0?"先按住土豆切条":"还在油炸");
        fly('<i class="equipment friesIcon"></i>',$("#tray"),$("#friesOrder"));
    }
    chime([440,660]);
    renderCounter();
}

function renderCounter() {
    const c=shift?.counter, guest=current();
    counter.hidden=!guest;
    if (!guest) return;
    renderCash();
    const needFries=guest.fries && !guest.gotFries, needsDrink=guest.drink && !shift.drinkServed;
    $("#completed").textContent=guest.done.filter(Boolean).length+" / "+guest.orders.length;
    $("#friesOrder").hidden=!guest.fries;
    $("#drinkOrder").hidden=!guest.drink;
    $("#friesOrder").classList.toggle("served",!!guest.gotFries);
    $("#drinkOrder").classList.toggle("served",!!shift.drinkServed);
    $("#hint").disabled=!!c;
    $("#hint").hidden=progress.limit===1 && !c;
    if (c) {
        let action = needsDrink ? (shift.filled ? (shift.autoServe?"自动送餐":"递饮料") : shift.pouring?"接饮料中":shift.tapPour?"点击接饮料":"接饮料") : shift.autoPack?"自动打包":"打包";
        if (needFries) {
            action = shift.fries ? (shift.autoServe?"自动送餐":"送薯条") : shift.fryTime < 0 ? "按住切条" :
                shift.fryTime < shift.readyTime ? "制作中" : shift.autoTray?"自动装盘":"取薯条";
        }
        $("#hint span").textContent = action;
    }
    if (visibleTicket!==guest) {
        visibleTicket=guest;
        if (hand?.task !== "pour" && hand?.btn?.id !== "potato") hand=null;
        $(".packing").innerHTML=dish(guest.orders[0]);
    }
    if(c) drag=null;
    renderFryer();
    const pack=$('[data-task="pack"]'), pour=$('[data-task="pour"]');
    pack.disabled=!c || needFries || needsDrink;
    pour.disabled=shift.filled && (!guest.drink || shift.drinkServed);
    pack.classList.toggle("holding",shift.packing);
    tile(pour,shift.filled?15:shift.pouring?Math.max(1,Math.round(14*shift.pourProgress)):0);
    const zoom=$("#pourZoom");
    zoom.hidden=!shift.pouring;
    if (!zoom.hidden) {
        tile(zoom,Math.max(1,Math.round(14*shift.pourProgress)));
        zoom.style.setProperty("--fill",Math.round(100*shift.pourProgress)+"%");
    }
    if (shift.packing) {
        const btn=pack;
        const phase=(a,b)=>{
            const t=Math.min(1,Math.max(0,(shift.packProgress-a)/(b-a)));
            return t*t*(3-2*t);
        };
        const p=Math.min(1,shift.packProgress/.56),frame=Math.round(p*31);
        btn.style.setProperty("--lift",phase(.53,.72));
        btn.style.setProperty("--bag",phase(.60,.76));
        btn.style.setProperty("--drop",phase(.735,.915));
        btn.style.setProperty("--cut",24*(1-phase(.90,.97))+"%");
        btn.style.setProperty("--settle",Math.sin(Math.PI*Math.min(1,Math.max(0,(shift.packProgress-.895)/.095))));
        const fall=Math.min(1,Math.max(0,(p-.065)/.18));
        const tuck=Math.min(1,Math.max(0,(p-.635)/.19));
        btn.style.setProperty("--col",frame%8*100/7+"%");
        btn.style.setProperty("--row",Math.floor(frame/8)*100/7+"%");
        btn.style.setProperty("--front",(4+Math.floor(frame/8))*100/7+"%");
        btn.style.setProperty("--size",Math.min(1,fall*3)*(1-.55*tuck)*42+"%");
        btn.style.setProperty("--foodY",(109+116*fall*fall+41*tuck)/4.49+"%");
    }
}

// A swipe that starts between pieces can collect them without stealing the puzzle gesture.
let sweepStart = null;
$("#service").addEventListener("pointerdown", e=>{
    sweepStart = !cash.hidden && !paused && e.isPrimary && e.button===0 && !e.target.closest("#cash,#counter,#thief")
        ? {id:e.pointerId,x:e.clientX,y:e.clientY} : null;
},true);
for (const event of ["pointermove","pointerup","pointercancel"]) {
    window.addEventListener(event,e=>{
        if(e.pointerId!==sweepStart?.id) return;
        if(event!=="pointercancel" && (e.buttons || event==="pointerup") && advance()) sweep(e,sweepStart);
        if(event!=="pointermove") sweepStart=null;
    },true);
}

function sweep(e,trail=hand) {
    if(cash.hidden || !trail || paused || !shift || shift.ended) return;
    const r=cash.getBoundingClientRect();
    const x=e.clientX,y=e.clientY;
    const {x:a=x,y:b=y}=trail, dx=x-a,dy=y-b;
    Object.assign(trail,{x,y});
    for (const [i,p] of cashPoints.entries()) {
        if (!shift.cash[i]) continue;
        const rect=p.el.getBoundingClientRect();
        if(rect.width<r.width/720*16) continue;
        const u=rect.left+rect.width/2,v=rect.top+rect.height/2;
        const t=Math.max(0,Math.min(1,((u-a)*dx+(v-b)*dy)/(dx*dx+dy*dy||1)));
        if(Math.hypot(u-a-dx*t,v-b-dy*t)>r.width/720*(p.width+11)) continue;
        collectDrop(i);
        if (shift.ended || cash.hidden) return;
    }
}

cash.onpointerdown=counter.onpointerdown=e=>{
    if (!e.isPrimary || e.button!==0 || !advance()) return;
    const btn=e.target.closest("button");
    if (btn?.id && e.currentTarget===counter) {
        if (btn.id==="potato" && shift.fryTime<0) {
            hand={id:e.pointerId,btn};
            counter.setPointerCapture(e.pointerId);
        }
        return kitchenTap(btn.id);
    }
    if (e.currentTarget === cash ? cash.hidden : !btn || btn.disabled) return;
    if (btn?.dataset.task==="pour" && shift.filled) {
        if (shift.serveDrink()) {
            chime([660,880]);
            fly('<i class="sodaCup"></i>',btn,$("#drinkOrder"));
            renderCounter();
        }
        else notify("顾客没有点饮料");
        return;
    }
    if(btn?.dataset.task==="pour" && shift.tapPour) {
        if(shift.startPour()) { renderCounter(); chime([523]); }
        return;
    }
    if(btn?.dataset.task==="pack" && shift.autoPack) return;
    hand={id:e.pointerId,btn,task:btn?.dataset.task};
    e.currentTarget.setPointerCapture(e.pointerId);
    if (btn) shift.hold(hand.task,0);
    else sweep(e);
};
cash.onpointermove=counter.onpointermove=e=>{
    if (e.pointerId!==hand?.id || !advance() || !hand) return;
    if (!hand.btn) return sweep(e);
    const r=hand.btn.getBoundingClientRect();
    if(e.clientX<r.left || e.clientX>r.right || e.clientY<r.top || e.clientY>r.bottom) releaseHand();
};
cash.onpointerup=counter.onpointerup=e=>{
    if (e.pointerId!==hand?.id) return;
    counter.onpointermove(e);
    releaseHand();
};
cash.onpointercancel=cash.onlostpointercapture=counter.onpointercancel=counter.onlostpointercapture=e=>{
    if(e.pointerId===hand?.id) releaseHand();
};
window.addEventListener("blur",()=>{if(hand) releaseHand()});
document.addEventListener("visibilitychange",()=>{if(document.hidden && hand) releaseHand()});

function changeGuest() {
    ({size:gridSize, cells:board} = shift.dealBoard());
    pitch = 624 / gridSize;
    plates.style.setProperty("--size", gridSize);
    plates.innerHTML = board.map(key => '<div class="plate">' + food(key) + '</div>').join("");
    selection = current().done.indexOf(false);
    drag = null;
    stroke = [];
    hint = demoRoute = null;
    if (progress.showHand) resetGuide();
}

function refreshQueue() {
    const noble=current().noble;
    $("#line").classList.toggle("royalVisit",!!noble);
    if(noble && !current().announced) {
        current().announced=shift.seconds;
        chime([523,659,784,1046]);
    }
    $("#royal").hidden=!noble || current().announced-shift.seconds>=1.85;
    $("#line").innerHTML = shift.queue.map((g, index) => `
        <div class="ticket ${index ? "" : "front"}" data-id="${g.id}">
            ${g.noble ? '<i class="guests duke"></i>' : avatar(g.face)}
            <span class="count">${g.noble?'×2':g.orders.length+'道'}${g.drink ? '<i class="cupMark" aria-label="含饮料"></i>' : ""}</span>
            <div class="track" role="meter" aria-label="${g.noble?'公爵':guestNames[g.face]}的耐心" aria-valuemin="0" aria-valuemax="100"><i></i></div>
        </div>`).join("");
    // A newly prioritized ticket inherits its own patience immediately.
    shift.queue.forEach((g,i) => {
        const track = $("#line").children[i]?.querySelector(".track");
        if (!track) return;
        const ratio = Math.max(0,Math.min(1,g.remaining/g.patience));
        track.firstElementChild.style.width = 100*ratio + "%";
        track.setAttribute("aria-valuenow",Math.round(100*ratio));
    });

    if (!noble && day >= 3) shift.queue.forEach((guest, i) => {
        if (!i) return;
        $("#line").children[i].onclick = () => {
            if (!advance() || drag || !shift.prioritize(guest)) return;
            changeGuest();
            refreshQueue();
            updateClock();
        };
    });
    const guest = current();
    $("#orderTitle").textContent = noble ? "公爵 ×2" : guestNames[guest.face] + "的订单";

    $("#orderPrice").textContent = "+" + shift.quote(guest);
    $("#dishes").innerHTML = guest.orders.map((id, i) => `
        <button ${guest.done[i] ? 'class="served" disabled' : ""}>
            ${dish(id)}<strong aria-hidden="true" style="font-size:${Math.min(29,Math.floor(238/recipes[id].name.length))}px">${recipes[id].name}</strong>
            <span class="parts"></span>
            <span class="status" role="img" aria-label="${guest.done[i] ? "已上桌" : "待制作"}">${guest.done[i] ? icon("tick") : ""}</span>
        </button>`).join("");
    [...$("#dishes").children].forEach((button, i) => button.onclick = () => guide(i));
    refreshBoard();
    renderCounter();
    wallet(shift.balance);
}

let lastGuideInput = 0, demoRoute = null, swipeAnimation;
const pointerDemo = document.createElement("i");
pointerDemo.className = "tutorialHand";
pointerDemo.setAttribute("aria-hidden","true");

function resetGuide() {
    lastGuideInput = performance.now();
    counter.querySelector(".idlePulse")?.classList.remove("idlePulse");
    swipeAnimation?.cancel();
    swipeAnimation = null;
    pointerDemo.remove();
    $("#guide").hidden = true;
    counter.querySelector(".guided")?.classList.remove("guided");
    if (demoRoute) {
        demoRoute = null;
        if (!shift.ended && !shift.counter && current()) refreshBoard();
    }
}

for (const event of ["pointerdown","pointerup","pointercancel"])
    window.addEventListener(event,e=>{
        if (e.isPrimary && shift && !shift.ended && !paused) resetGuide();
    },true);

function updateGuide() {
    if (paused || drag || hand || sweepStart || shift.ended) return;
    const idle = (performance.now()-lastGuideInput)/1000;
    if (!progress.showHand) {
        const target = progress.weakTarget(shift,idle);
        for (const button of counter.querySelectorAll("button"))
            button.classList.toggle("idlePulse", !!target && button.matches(target));
        return;
    }
    const [text,target] = progress.guide(shift,idle);
    const guide = $("#guide");
    guide.hidden = !text;
    guide.classList.toggle("opening", progress.limit===1);
    if (text && guide.textContent !== text) guide.textContent = text;
    for (const button of counter.querySelectorAll("button"))
        button.classList.toggle("guided", !!target && button.matches(target));
    if (!target) {
        pointerDemo.remove();
        return;
    }
    if (target === "#cash") {
        const remaining = cashPoints.filter((p,i)=>shift.cash[i]);
        const now = performance.now();
        if (!remaining.length || remaining.some(p=>now < p.showHandAt)) {
            pointerDemo.remove();
            return;
        }
        // A horizontal swipe through the middle stays within every coin's pickup radius.
        const xs = remaining.map(p=>p.x);
        const start = Math.max(24, Math.min(...xs)-72);
        const end = Math.min(696, Math.max(...xs)+72);
        const span = start + ":" + end;
        if (pointerDemo.parentNode === cash && pointerDemo.dataset.span === span) return;
        swipeAnimation?.cancel();
        pointerDemo.dataset.span = span;
        pointerDemo.style.transform = "";
        pointerDemo.style.left = "0px";
        pointerDemo.style.top = "34px";
        cash.append(pointerDemo);
        if (matchMedia("(prefers-reduced-motion: reduce)").matches) {
            pointerDemo.style.left = Math.min(...xs)+"px";
            return;
        }
        const duration = Math.max(800, Math.min(1800, (end-start)*1000/360));
        swipeAnimation = pointerDemo.animate([
            {transform:"translateX("+start+"px)",opacity:1,easing:"ease-in-out"},
            {transform:"translateX("+end+"px)",opacity:1,offset:duration/(duration+450)},
            {transform:"translateX("+end+"px)",opacity:0,offset:(duration+120)/(duration+450)},
            {transform:"translateX("+end+"px)",opacity:0}
        ], {duration:duration+450,iterations:Infinity});
        return;
    }
    pointerDemo.style.left = pointerDemo.style.top = "";
    const host = $(target);
    if (pointerDemo.parentNode === host) return;
    swipeAnimation?.cancel();
    pointerDemo.style.transform = "";
    host.append(pointerDemo);
    if (target === "#board") {
        demoRoute = route(selection);
        if (!demoRoute) { pointerDemo.remove(); return; }
        refreshBoard();
        const path = demoRoute.map(i => {
            const [x,y] = center(i);
            return {opacity:1,transform:"translate("+(x-312)+"px,"+(y-312)+"px)"};
        });
        pointerDemo.style.transform = path[0].transform;
        if (!matchMedia("(prefers-reduced-motion: reduce)").matches)
            swipeAnimation = pointerDemo.animate([...path, {...path.at(-1),opacity:0}], {duration:2100,iterations:Infinity});
    }
}

function updateClock() {
    updateGuide();
    if (day >= 2 && current() && !shift.ended) {
        $("#orderPrice").textContent = "+" + shift.quote(current());
    }
    const sec = Math.ceil(shift.seconds);
    const time = progress.limit ? "不限时" : `${String(Math.floor(sec/60)).padStart(2,"0")}:${String(sec%60).padStart(2,"0")}`;
    if ($("#time").textContent !== time) $("#time").textContent = time;
    $("#clockBox").classList.toggle("urgent", sec <= 10);
    let warn = false;
    shift.queue.forEach((g,i) => {
        const el = $("#line").children[i];
        const track = el.querySelector(".track");
        const age = (g.healStart ?? Infinity) - shift.seconds;
        const shown = g.remaining * Math.max(0, Math.min(1, (age - .82) / .32));
        const ratio = shown / g.patience;
        if (Shift.updateWarning(g,shift.seconds)) {
            warn = true;
            if (!matchMedia("(prefers-reduced-motion: reduce)").matches)
                el.querySelector(".guests").animate([0,-10,10,-8,8,-5,5,0].map(x => ({translate:x+"px"})), 680);
        }
        track.className = "track" + (ratio <= .25 ? " low" : ratio <= .55 ? " warn" : "");
        track.firstElementChild.style.width = 100*ratio + "%";
        track.setAttribute("aria-valuenow", Math.round(100*ratio));
    });
    if (warn) chime([988,740,988]);
    const assist = $('[data-skill="助攻"]');
    if (!assist) return;
    assist.classList.toggle("ready", !shift.assistLeft);
    assist.querySelector("small").textContent = shift.assistLeft ? `冷却 ${Math.ceil(shift.assistLeft)}s` : "帮炒一道";
}

function flyToWallet(el) {
    const wallet=$("#wallet i");
    const a=el.getBoundingClientRect(), b=wallet.getBoundingClientRect();
    const x=a.left+a.width/2, y=a.top+a.height/2;
    const dx=b.left+b.width/2-x, dy=b.top+b.height/2-y;
    const sprite=el.cloneNode(true);
    const scale=kitchen.getBoundingClientRect().width/720;
    const carrier=document.createElement("div");
    carrier.style.cssText="position:fixed;pointer-events:none;z-index:100;width:0;height:0;left:"+x+"px;top:"+y+"px";
    sprite.style.cssText="pointer-events:none;animation:none;left:0;top:0;scale:1";
    carrier.append(sprite);
    document.body.append(carrier);
    carrier.animate([
        {translate:"0 0",scale},
        {scale,translate:dx*.35+"px "+(dy*.35-55*scale)+"px",offset:.46},
        {translate:dx+"px "+dy+"px",scale:scale*.6}
    ],{duration:340,easing:"ease-in",fill:"forwards"}).onfinish=()=>{
        carrier.remove();
        wallet.animate([{scale:1},{scale:1.22},{scale:1}],{duration:165});
    };
}

function fly(html, from, to, delay = 0) {
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const rect = kitchen.getBoundingClientRect();
    const scale = 720 / rect.width;
    const coords = element => {
        const r = element.getBoundingClientRect();
        return [(r.left + r.width/2 - rect.left)*scale, (r.top + r.height/2 - rect.top)*scale];
    };
    const [x,y] = coords(from);
    const [u,v] = coords(to);
    const node = document.createElement("div");
    node.className = "flight";
    node.innerHTML = html;
    node.style.left = x + "px";
    node.style.top = y + "px";
    kitchen.append(node);
    node.animate([
        { transform: "scale(.35)", opacity: 0 },
        { transform: `translate(${(u-x)*.33}px,${(v-y)*.45-40}px) scale(1.12)`, opacity:1, offset:.36 },
        { transform: `translate(${u-x}px,${v-y}px) scale(.7)`, opacity:1 }
    ], { duration:370, delay, fill:"backwards", easing:"ease-out" }).onfinish = () => node.remove();
}

function wallet(amount) {
    const number = $("#wallet b");
    number.textContent = amount.toLocaleString("zh-CN");
    number.style.fontSize = "32px";
    if (number.scrollWidth > 76) number.style.fontSize = Math.floor(32 * 75 / number.scrollWidth) + "px";
}

function finishDay() {
    resetGuide();
    cash.hidden=true;
    cash.replaceChildren();
    drag=hand=null;
    crew.balance=shift.balance;
    syncDayMusic();
    $("#time").textContent="00:00";
    wallet(crew.balance);
    $("#message").classList.remove("show");
}

function handle(events) {
    if (!events.length) return;
    if (events.length === 1 && events[0].type === "pickup") { renderCash(); wallet(shift.balance); return; }
    if (shift.ended) {
        finishDay();
        showSettlement();
        returnTo = $("#start");
        return;
    }
    for (const e of events) {
        if (e.type === "soothe" && shift.queue.includes(e.guest)) {
            e.guest.healStart = shift.seconds;
        }
        if (e.type === "leave") notify(e.fee ? `顾客超时离开　−${e.fee} 金币` : "顾客超时离开");
        if (e.type === "paid") $("#message").classList.remove("show");
        if (e.type === "dish" && e.guest === current()) {
            selection = Math.max(0,current().done.indexOf(false));
            hint = null;
            stroke = [];
            if(!shift.counter) notify(`${recipes[e.guest.orders[e.slot]].name} 已做好`);
        }
    }
    if (!current()) {
        $("#line").replaceChildren();
        $("#dishes").replaceChildren();
        $("#orderTitle").textContent = progress.limit && shift.cash.some(Boolean) ? "收齐金币后结算" : "等待顾客入座…";
        $("#completed").textContent = $("#orderPrice").textContent = "";
        $("#hint").hidden = $("#friesOrder").hidden = $("#drinkOrder").hidden = true;
        counter.hidden = true;
        renderCash();
        updateClock();
        return;
    }
    if (Number($(".front").dataset.id) !== current().id) changeGuest();
    refreshQueue();
    for (const e of events) {
        if (e.type === "soothe" && shift.queue.includes(e.guest)) cast(e.guest);
        if(e.type==="tray") fly('<i class="equipment friesIcon"></i>',$("#fryer"),$("#tray"));
        if(e.type==="filled" || e.type==="tray" || e.type==="paid" && shift.autoPack) chime([523,784]);
        if(e.type==="deliverDrink" || e.type==="deliverFries") {
            const drink=e.type==="deliverDrink", index=shift.queue.indexOf(e.guest);
            if(index<0) continue;
            const target=index ? $("#line").children[index].querySelector(".guests") : $(drink?"#drinkOrder":"#friesOrder");
            fly(drink?'<i class="sodaCup"></i>':'<i class="equipment friesIcon"></i>',
                $(drink?'[data-task="pour"]':'#tray'),target);
            chime([660,880]);
        }
    }
    updateClock();
}

// Count real elapsed time even after a throttled frame. Only an explicit pause stops the shift.
function advance() {
    if (kitchen.inert || !shift || paused || shift.ended) return false;
    const now = performance.now();
    const dt=(now-lastTime)/1000;
    if(hand?.task) {
        const deliveries=[];
        if(shift.hold(hand.task,Math.min(dt,shift.seconds),deliveries)) {
            hand=null;
            handle(deliveries);
            if (shift.ended) return false;
            chime([523,784]);
        }
        renderCounter();
    }
    const cooking=shift.fryTime>=0 && shift.fryTime<shift.readyTime;
    handle(shift.tick(dt));
    if(!shift.ended && (shift.pourLeft || shift.packLeft)) renderCounter();
    if (shift.coinLanding!=null && shift.seconds<=shift.coinLanding) {
        shift.coinLanding=null;
        chime([2093,2637,3136]);
    }
    if (!$("#royal").hidden && (!current()?.noble || drag || current().announced-shift.seconds>=1.85))
        $("#royal").hidden=true;
    updateThief(dt);
    updateVacuum(dt);
    if(cooking && current() && !shift.ended) {
        if(shift.fryTime>=shift.readyTime) { chime([784,988]); renderCounter(); }
        else renderFryer();
    }

    lastTime = now;
    if (casts.length) updateCasts();
    return !shift.ended;
}
let lastPaint = 0;
function frame() {
    if (!advance()) return;
    if (lastTime - lastPaint >= 100) {
        updateClock();
        lastPaint = lastTime;
    }
    frameId = requestAnimationFrame(frame);
}
function pause() {
    if (!advance()) return;
    releaseHand();
    resetGuide();
    paused = true;
    document.body.classList.add('paused');
    syncDayMusic();
    cancelAnimationFrame(frameId);
    drag = null;
    function resume() {
        closeDialog();
        paused = false;
        document.body.classList.remove('paused');
        syncDayMusic();
        lastGuideInput = lastTime = performance.now();
        frameId = requestAnimationFrame(frame);
    }
    showDialog(`<h2>营业暂停</h2><div class="pauseSheet">
        <div class="summary">已接待 ${shift.served} 位　 ${coin}${shift.earned}</div>
        <section>${dish(0)}<div><strong>连线出餐</strong><p>横竖连接食材，滑回上一格可撤销<br>${progress.limit?"完成后长按打包按钮":"一笔双菜 +25%，三菜 +60%"}</p></div></section>
        <section ${progress.fries?"":"hidden"}><i class="equipment"></i><div><strong>提前备餐</strong><p>按住切条，${shift.autoTray?"自动装盘":"点锅装盘"}，${shift.autoServe?"成品自动送餐":"点盘送餐"}<br>${progress.drinks ? (shift.tapPour?"点击接饮料":"长按接饮料")+(shift.autoServe?"，自动递送，":"，点按递送，") : ""}${shift.autoPack?"自动打包":"长按打包"}</p></div></section>
        <section ${progress.limit?"hidden":""}>${coin}<div><strong>${progress.showHand?"记得收款":"小心小偷"}</strong><p>${progress.showHand?"滑过钱币收款，":""}点击小偷赶走它<br>超时扣单价的 ${Shift.penaltyPercent}%${progress.showHand?"，打烊后散钱不计入":""}</p></div></section>
        <small>${progress.limit?"本次营业不限时，打包后横向滑动收取金币":"贵族光临时优先服务，其他顾客暂停消耗耐心"}</small></div>
        <div class="offers"><button class="goldButton" id="leaveDay">回到餐厅</button>
        <button class="goldButton" id="resumeDay">继续营业</button></div>
        <small>提前离开保留已收金币，本次营业不计入进度</small>`,resume);
    tile($(".pauseSheet .equipment"),23);
    $("#resumeDay").onclick=resume;
    $("#leaveDay").onclick=()=>{
        shift.close();
        paused=false;
        document.body.classList.remove("paused");
        finishDay();
        updateCasts();
        night();
        returnTo=$("#start");
        closeDialog();
    };
}
$("#start").onclick = newDay;
$("#pause").onclick = pause;
window.addEventListener("keydown", e => {
    if (e.key === "Escape") {
        if ($("#overlay").hidden) pause();
        else $(".close").click();
    }
});

const center = i => [pitch * (i % gridSize + .5), pitch * (Math.floor(i / gridSize) + .5)];
function adjacent(i,j) {
    return Math.abs(i % gridSize - j % gridSize) + Math.abs(Math.floor(i / gridSize) - Math.floor(j / gridSize)) === 1;
}
function recipe(slot) {
    return recipes[current().orders[slot]];
}
function matches(slot, path) {
    const types = path.map(i => board[i]);
    return !current().done[slot] && new Set(path).size === path.length && new Set(types).size === types.length &&
        types.every(key => recipe(slot).parts.includes(key));
}
function route(slot, path = []) {
    if (!matches(slot,path)) return null;
    const parts = recipe(slot).parts;
    if (path.length === parts.length) return path;
    for (const key of parts) {
        for (let i = 0; i < board.length; i++) {
            if (board[i] !== key || (path.length && !adjacent(path.at(-1), i))) continue;
            const result = route(slot, [...path,i]);
            if (result) return result;
        }
    }
    return null;
}

function guide(slot) {
    const guest = current();
    if (!advance() || !shift.seconds || shift.counter || current() !== guest || guest.done[slot]) return;
    selection = slot;
    stroke = [];
    hint = route(slot);
    refreshBoard();
}

$("#hint").onclick = () => {
    if (!advance()) return;
    if (shift.counter) return;
    if (hint || stroke.length) {
        stroke = [];
        hint = null;
        refreshBoard();
    } else guide(selection);
};

function line(path, strokeColor, width) {
    if (!path?.length) return "";
    const points = path.map(i => center(i).join(",")).join(" ");
    return `<polyline stroke="${strokeColor}" stroke-width="${width}" points="${points}" fill="none"/>`;
}

function refreshBoard() {
    const pathHint = demoRoute || hint;
    [...$("#dishes").children].forEach((row, i) => {
        const active = i === selection;
        row.setAttribute("aria-pressed", active);
        const keys = active && pathHint ? pathHint.map(cell => board[cell]) : [...recipe(i).parts];
        row.querySelector(".parts").innerHTML = keys.map(key => {
            const used = active && stroke.some(cell => board[cell] === key);
            return `<span class="${used ? "used" : ""}">${food(key)}${used ? icon("tick") : ""}</span>`;
        }).join("");
    });
    if (shift.seconds && !shift.counter) $("#hint span").textContent = stroke.length ? "重连" : hint ? "收起" : "提示";

    const grid = Array.from({length:gridSize}, (_, i) =>
        line([i, i + gridSize * (gridSize - 1)],"#699690",4) +
        line([i * gridSize, (i + 1) * gridSize - 1],"#699690",4)).join("");
    $("#trails").innerHTML = grid + line(pathHint,"#ed7712",27) + line(pathHint,"#ffda36",19) + line(pathHint,"#fffcc2",7)
        + line(stroke,"#16aa92",25) + line(stroke,"#64ffc3",17) + line(stroke,"#dcffec",7);

    [...plates.children].forEach((el,i) => {
        const picked = !demoRoute && stroke.includes(i);
        const guided = pathHint?.includes(i);
        const touched = drag && stroke.at(-1)===i;
        el.className = "plate" + (picked ? " picked" : guided ? " guided" : "") + (touched ? " touch" : "");
        while (el.lastElementChild !== el.firstElementChild) el.lastElementChild.remove();
        if (picked || guided) {
            const num = (picked ? stroke : pathHint).indexOf(i) + 1;
            el.insertAdjacentHTML("beforeend", `<b>${num}</b>` + icon("shine","spark") + icon("shine","spark"));
        }
    });
}

function pick(index, first) {
    if (stroke.at(-1) === index) return;
    const guest = current();
    if (stroke.at(-2) === index) stroke.pop();
    else {
        let path = [...stroke,index];
        if (stroke.length && !adjacent(stroke.at(-1),index)) {
            if (!first) return;
            path = [index];
        }
        const options = guest.orders.map((_,i) => i).filter(i => !guest.done[i]);
        if (!options.some(i => matches(i,path))) {
            if (!first) return;
            path = [index];
            if (!options.some(i => matches(i,path))) {
                notify("先选当前顾客需要的食材");
                return;
            }
        }
        if (!matches(selection,path)) selection = options.find(i => matches(i,path));
        stroke = path;
    }
    if (hint && stroke.some((idx,i) => hint[i] !== idx)) hint = null;
    if (stroke.length === recipe(selection).parts.length) {
        fly(dish(guest.orders[selection]), plates.children[index], $("#dishes").children[selection].firstElementChild);
        handle(shift.serve(selection, drag || {}));
        // The last ingredient can be the first one of the next recipe.
        if (guest === current() && !shift.counter) {
            const next = guest.orders.findIndex((_,i) => matches(i,[index]));
            if (next >= 0) {
                selection = next;
                stroke = [index];
            }
        }
    }
    refreshBoard();
}

function point(event) {
    const rect = plates.getBoundingClientRect();
    return [(event.clientX - rect.left) * 624 / rect.width, (event.clientY - rect.top) * 624 / rect.height];
}
function sample(x,y,first) {
    if (x < 0 || y < 0 || x >= 624 || y >= 624) return;
    const index = Math.floor(x/pitch) + Math.floor(y/pitch)*gridSize;
    const [cx,cy] = center(index);
    if (!first && Math.hypot(x-cx,y-cy) > pitch * .43) return;
    pick(index,first);
}
plates.onpointerdown = e => {
    if (!e.isPrimary || e.button !== 0 || !advance() || !current() || !shift.seconds || shift.counter) return;
    const [x,y] = point(e);
    drag = {x,y,id:e.pointerId};
    plates.setPointerCapture(e.pointerId);
    sample(x,y,true);
};
plates.onpointermove = e => {
    if (e.pointerId !== drag?.id || !advance() || !drag) return;
    const [x,y] = point(e);
    const dx = x - drag.x, dy = y - drag.y;
    const steps = Math.ceil(Math.hypot(dx,dy) / (pitch * .15));
    for (let s = 1; s <= steps && drag; s++) {
        sample(drag.x+dx*s/steps, drag.y+dy*s/steps, false);
    }
    if (drag) Object.assign(drag,{x,y});
};
plates.onpointerup = plates.onpointercancel = plates.onlostpointercapture = e => {
    if (e.pointerId !== drag?.id) return;
    drag = null;
    if (progress.limit === 1 && !shift.counter && !shift.ended && current()) {
        stroke = [];
        hint = null;
        refreshBoard();
    }
};

night();
if (preview || !progress.completed) newDay();
