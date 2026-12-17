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
    const { clientWidth: width, clientHeight: viewportHeight } = document.documentElement;
    const height = Math.min(1560, Math.max(1280, 720 * viewportHeight / width));
    kitchen.style.height = height + "px";
    kitchen.style.setProperty("--extra", height - 1280 + "px");
    // On shorter screens reserve space for all three dishes without moving the board between guests.
    kitchen.style.setProperty("--board-scale", Math.min(1, .9 + (height - 1280) / 2500));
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
const food = code => item(...foods[code]);
const dish = id => item(id+8, recipes[id].name);
const coin = '<i class="sprite coin"></i>';
// Portraits in DayGuests.png, read left to right.
const guestNames = ["露玛", "波波", "阿焰", "顾姨", "金金"];
const staff = [
    ["#aefadc","#19b699"], ["#ffe189","#ed7143"], ["#f4c2ff","#8859cc"],
    ["#b1e8ff","#345bab"], ["#b6faf3","#338cae"]
];
const crew = new Crew();
const { team, collection } = crew;
// Optional late-game preview for the standalone build. No save data is changed.
const previewDay = Number(new URLSearchParams(location.search).get("day"));
let day = [2,3,4,5,7,12,15].includes(previewDay) ? previewDay - 1 : 0, shift = null, paused = false, lastTime, frameId;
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
    if (shift && !shift.ended && day >= 2) {
        shift.notice = text;
        shift.noticeUntil = shift.seconds - 1.5;
        return;
    }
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
function closeDialog() {
    updateGearSign();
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
function card(hero, drawn = false) {
    const tag = drawn ? "div" : "button";
    const grade = drawn ? 0 : hero.grade;
    const trim = ["#c5e6ff", "#69ffdf", "#e2c3ff", "#ffdc66", "#ffc3f5"][grade];
    return `<${tag} class="card" style="${palette(staff[hero.face])};--trim:${trim}">
        <em class="grade">${Crew.grades[grade]}</em>${avatar(hero.face, true)}
        <span class="details"><strong>${hero.name} · ${hero.skill}</strong><small>${power(hero, drawn ? hero.base : hero.value)}</small></span>
    </${tag}>`;
}

function showMenu() {
    showDialog(`<h2>菜单</h2>
        <div class="menuList">${recipes.map((recipe, i) => `
            <div>${dish(i)}<strong>${recipe.name}</strong>
                <span>${[...recipe.parts].map(food).join("")}</span>
                <b>${coin}${recipe.price}</b>
            </div>`).join("")}</div>
        <p class="note">标价为基础售价，宣传加成按整单结算</p>`);
}

function showDorm(previous = closeDialog) {
    const residents = [...collection];
    const progress = h => h.cost === undefined ? "已满级" :
        crew.canUpgrade(h) ? "可升级" : `${h.points}/${Crew.pointsPerUpgrade} 点`;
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
    [...$("#crew").children].forEach((el,i) => el.onclick = () => staffPicker(i));
    $(".quiet").onclick = () => showDorm(showCrew);
    $("#find").onclick = recruitPanel;
}

function funds() {
    return `<div class="funds">${coin}${crew.balance.toLocaleString("zh-CN")}</div>`;
}

function staffPicker(slot, resident = null, back = showCrew) {
    const active = team[slot], h = resident || active;
    const peers = [...collection].filter(other => other.skill === h.skill && other !== h);
    const max = h.cost === undefined, need = Crew.pointsPerUpgrade;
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
        <div class="heroProgress">✦ 英雄点数<small>${missing ? "还差 "+(h.cost-crew.balance).toLocaleString()+" 金币" : ""}</small>
            <strong>${max ? "已满级" : h.points+"/"+need}</strong></div>
        <div class="heroMeter">${Array.from({length:need},(_,i)=>'<i class="'+(max || i<h.points ? "filled" : "")+'"></i>').join("")}</div>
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

function recruitPanel() {
    const maxed = !crew.pool.length;
    const ready = !maxed && crew.balance >= Crew.drawCost;
    const label = maxed ? "全部满级" : !ready ? `还差 ${Crew.drawCost - crew.balance} 金币` : `招募一次 ${coin}${Crew.drawCost}`;
    showDialog(`<h2>招募助手</h2>
        ${funds()}
        <div class="packFan" aria-hidden="true"><i></i><i></i><i></i></div>
        <button class="quiet" id="visitDorm">员工宿舍　${collection.size} 人　›</button>
        <p class="note">只出普通卡，每张重复卡为对应英雄增加 1 点<br>攒满 ${Crew.pointsPerUpgrade} 点后可花金币升级</p>
        <button id="draw" class="goldButton" ${ready ? "" : "disabled"}>${label}</button>
        <button class="quiet" id="lineup">查看阵容</button>`);
    $("#visitDorm").onclick = () => showDorm(recruitPanel);
    $("#lineup").onclick = showCrew;
    $("#draw").onclick = () => {
        const result = crew.draw();
        if (!result) return;
        const { hero, duplicate } = result;
        const slot = team.findIndex(h => h.skill === hero.skill);
        showDialog(`<h2>${duplicate ? "英雄点数 +1" : "招募成功"}</h2>${card(hero,true)}
            <p>${duplicate ? `${hero.name} · ${Crew.grades[hero.grade]}　英雄点数 ${hero.points}/${Crew.pointsPerUpgrade}` : ability(hero)}</p>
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

$("#menu").onclick = showMenu;
$("#dorm").onclick = () => showDorm();
$("#staff").onclick = showCrew;
$("#recruit").onclick = recruitPanel;
$("#report").onclick = showSettlement;

function gearSummary() {
    const id = crew.goal(shift);
    if (id < 0) return "全设备已满级";
    const gap = crew.price(id) - crew.balance;
    const tag = crew.wish >= 0 ? "心愿" : id===0 && shift?.hints>=2 ? "提示 "+shift.hints+" 次" : "推荐";
    return tag+" · "+Crew.gear[id][0]+"　"+(gap>0 ? "差 "+gap+" 金" : "可购买")+" ›";
}

function updateGearSign() {
    const id = crew.goal(shift);
    const progress = id<0 ? 100 : Math.min(100,crew.balance*100/crew.price(id));
    const levels = crew.equipment.reduce((a,b)=>a+b,0);
    const stars = levels ? "★".repeat(Math.min(5,1+Math.floor(levels/6))) : "";
    const machines = $("#machines");
    machines.innerHTML = [1,3,6].map(id => crew.equipment[id] ?
        '<button data-id="'+id+'" aria-label="'+Crew.gear[id][0]+'" data-level="'+crew.equipment[id]+'"><i></i></button>' : "").join("");
    for(const el of machines.children) el.onclick = ()=>workshop(+el.dataset.id >> 2, +el.dataset.id);
    const sign = $("#workshop");
    sign.style.setProperty("--star",["#ffe496","#7bffe6","#ffb62f","#eab0ff"][crew.equipment[7]]);
    sign.innerHTML = '<strong>厨房设备 <em>'+stars+'</em></strong><b>'+coin+crew.balance+
        '</b><span>'+gearSummary()+'</span><i style="--filled:'+progress+'%"></i>';
}

function workshop(page = Math.max(0,crew.goal(shift)) >> 2, selected = crew.goal(shift)) {
    const rows = Crew.gear.map(([name,prices,effects],i)=>{
        if ((i>>2)!==page) return "";
        const level=crew.equipment[i], cost=crew.price(i);
        const tip=effects[Math.min(level,effects.length-1)];
        const action=(level?"升级 ":"购买 ")+cost;
        return '<section class="device '+(selected===i?"featured":"")+'">'+
            '<div><strong>'+name+(level?"　Lv."+level:"")+'</strong><span>'+tip+'</span>'+
            '<small>'+(cost>crew.balance ? "还差 "+(cost-crew.balance)+" 金币" : cost ? "花费 "+cost+" 金币" : "已全部升级")+'</small></div>'+
            (cost ? '<button data-buy="'+i+'" '+(crew.balance<cost?"disabled":"")+'>'+action+'</button>'+
            '<button data-wish="'+i+'">'+(crew.wish===i?"取消心愿":"设为心愿")+'</button>' : '<strong>已满级</strong>')+'</section>';
    }).join("");
    showDialog('<h2>厨房设备</h2>'+funds()+
        '<div class="gearTabs"><button aria-pressed="'+(page===0)+'">备餐工具</button><button aria-pressed="'+(page===1)+'">星际科技</button></div>'+
        rows+'<button class="goldButton" id="gearExit">回到餐厅</button>');
    $("#gearExit").onclick=closeDialog;
    document.querySelectorAll(".gearTabs button").forEach((el,i)=>el.onclick=()=>workshop(i));
    document.querySelectorAll("[data-buy]").forEach(el=>el.onclick=()=>{
        const id=+el.dataset.buy;
        if(!el.isConnected || !crew.buy(id)) return;
        updateGearSign();
        workshop(page,id);
        notify(Crew.gear[id][0]+" 已安装 · Lv."+crew.equipment[id]);
    });
    document.querySelectorAll("[data-wish]").forEach(el=>el.onclick=()=>{
        const id=+el.dataset.wish;
        crew.wish=crew.wish===id ? -1 : id;
        updateGearSign();
        workshop(page);
    });
}
$("#workshop").onclick=()=>workshop();

function showSettlement() {
    if (!shift?.ended) return showDialog("<h2>营业账本</h2><p>完成首日营业后，可在这里查看收支。</p>");
    const { served, lost, earned, penalty, netEarned } = shift;
    const amount = value => value.toLocaleString("zh-CN", { signDisplay:"exceptZero" });
    function returnToDiner() {
        if (!$("#service").hidden) night();
        closeDialog();
    }
    showDialog(`<div class="settlement">
        <div class="mascot" aria-hidden="true">${avatar(0)}</div>
        <h2>营业结算</h2>
        <div class="profit ${netEarned < 0 ? "loss" : ""}">
            第 ${day} 天 ·
            <strong>${netEarned < 0 ? "今日亏损" : "今日盈利"}</strong>
            <b>${coin}${amount(netEarned)}</b>
        </div>
        <div class="totals">
            <div>完成订单<strong><b>${served}</b> 单</strong></div>
            <div>流失顾客<strong class="${lost ? "loss" : ""}"><b>${lost}</b> 位</strong></div>
        </div>
        <div class="ledger">
            <div>营业收入<b>${coin}${amount(earned)}</b></div>
            ${shift.promo ? `<div class="promo"><i class="bust">${staffSprite(shift.promoter.face)}</i><span>${shift.promoter.name} · 宣传 +${shift.promo}%<small>已计入营业收入</small></span><b>${coin}${amount(shift.promotionEarned)}</b></div>` : ""}
            <div>超时惩罚<b class="${penalty ? "loss" : ""}">${coin}${amount(-penalty)}</b></div>
            <div>当前余额<b>${coin}${crew.balance.toLocaleString("zh-CN")}</b></div>
        </div>
        <button id="gearOffer">${gearSummary()}<small>${crew.goal(shift)<0?"":Crew.gear[crew.goal(shift)][2][crew.equipment[crew.goal(shift)]]}</small></button>
        <button class="goldButton" autofocus>回到餐厅</button>
    </div>`,returnToDiner);
    const button = $(".settlement .goldButton");
    button.onclick = returnToDiner;
    $("#gearOffer").onclick=()=>{ returnToDiner(); workshop(); };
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
function night() {
    syncDayMusic();
    kitchen.className = "night";
    updateGearSign();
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

function newDay() {
    if (!$("#overlay").hidden || (shift && !shift.ended)) return;
    if (window.AudioContext) {
        cues ??= new AudioContext();
        cues.resume().catch(() => {});
    }
    shift = new Shift({ day:day+1, equipment:crew.equipment, recipes, crew:team, balance:crew.balance });
    shift.promoter = team.find(h => h.skill === "宣传");
    day++;
    $("#festival").hidden = day < 2;
    $("#festival button").hidden = !shift.gear[1];
    shift.wishReady = crew.wish < 0 || crew.balance >= crew.price(crew.wish);
    $("#festival button").onclick = () => { if (advance() && shift.brew()) updateClock(); };
    paused = false;
    syncDayMusic();
    kitchen.className = "day";
    $("#message").classList.remove("show");
    $("#service").hidden = false;
    $("#lobby").hidden = true;
    $("#calendar span").textContent = `第 ${day} 天`;
    $("#powers").innerHTML = team.map(h => `<button class="power" data-skill="${h.skill}">
        <div class="avatar" style="${palette(staff[h.face])}">${staffSprite(h.face,0,true)}</div><span>${h.skill}<small>${power(h)}</small></span></button>`).join("");
    [...$("#powers").children].forEach((el, i) => {
        const hero = team[i];
        el.onclick = () => {
            if (!advance()) return;
            if (hero.skill !== "助攻" || shift.assistLeft > 0) return notify(ability(hero));
            if (!casts.some(c => c.slot >= 0)) cast(current(), current().done.indexOf(false));
        };
    });
    changeGuest(day === 1);
    if (day >= 3) notify("点顾客换桌 · 双菜 +25%");
    refreshQueue();
    updateClock();
    lastTime = performance.now();
    frameId = requestAnimationFrame(frame);
}

function changeGuest(showHint = false) {
    ({size:gridSize, cells:board} = shift.dealBoard());
    pitch = 624 / gridSize;
    plates.style.setProperty("--size", gridSize);
    plates.innerHTML = board.map(key => '<div class="plate">' + food(key) + '</div>').join("");
    selection = current().done.indexOf(false);
    drag = null;
    stroke = [];
    hint = showHint ? route(0) : null;
}

function refreshQueue() {
    $("#line").innerHTML = shift.queue.map((g, index) => `
        <div class="ticket ${index ? "" : "front"}" data-id="${g.id}">
            ${avatar(g.face)}
            <span class="count">${g.orders.length}道</span>
            <div class="nameplate">
                <strong>${g.vip ? "富豪×3" : g.regular ? "慢客" : guestNames[g.face]}</strong><small></small>
                <div class="patience">${icon("heart")}<div class="track"><i></i></div></div>
            </div>
        </div>`).join("");

    if (day >= 3) shift.queue.forEach((guest, i) => {
        if (!i) return;
        $("#line").children[i].onclick = () => {
            if (!advance() || drag || !shift.prioritize(guest)) return;
            changeGuest();
            refreshQueue();
            updateClock();
        };
    });
    const guest = current();
    $("#orderTitle").textContent = guestNames[guest.face] + "的订单";
    $("#completed").textContent = `${guest.done.filter(Boolean).length} / ${guest.orders.length}`;
    $("#orderPrice").textContent = "+" + shift.quote(guest);
    $("#dishes").innerHTML = guest.orders.map((id, i) => `
        <button ${guest.done[i] ? 'class="served" disabled' : ""}>
            ${dish(id)}<strong aria-hidden="true">${recipes[id].name}</strong>
            <span class="parts"></span>
            <span class="status" role="img" aria-label="${guest.done[i] ? "已上桌" : "待制作"}">${guest.done[i] ? icon("tick") : ""}</span>
        </button>`).join("");
    [...$("#dishes").children].forEach((button, i) => button.onclick = () => guide(i));
    refreshBoard();
    wallet(shift.balance);
}

function updateClock() {
    if (day >= 2 && !shift.ended) {
        const {fever,energy,festival,ready,brewing} = shift;
        const bar = $("#festival");
        bar.classList.toggle("hot", !!fever);
        bar.style.setProperty("--charge", (fever ? fever*100/shift.duration : energy)+"%");
        bar.querySelector("strong").textContent = fever ? "狂热 ×"+shift.multiplier+" "+Math.ceil(fever)+"s" : "狂热 "+energy+"%";
        bar.querySelector("span").textContent = shift.seconds > shift.noticeUntil ? shift.notice : ["一笔双菜 +25% · 三菜 +60%","慢享日 · 耐心 +6秒","星火节 · 蓄能加倍","汽水节 · 饮品双倍"][festival];
        bar.querySelector("button").textContent = shift.cups===shift.capacity ? "待售 "+shift.cups+"杯" : brewing ? (ready?"存1杯 ":shift.automatic?"自动 ":"制饮 ")+Math.ceil(brewing)+"s" : ready?"再制一杯":"制作汽水";
        $("#orderPrice").textContent = "+" + shift.quote(current());
    }
    if (shift.gear[5]>=4 && !!shift.fever !== shift.wasHot) {
        shift.wasHot=!!shift.fever;
        refreshBoard();
    }
    const sec = Math.ceil(shift.seconds);
    const time = `${String(Math.floor(sec/60)).padStart(2,"0")}:${String(sec%60).padStart(2,"0")}`;
    if ($("#time").textContent !== time) $("#time").textContent = time;
    $("#clockBox").classList.toggle("urgent", sec <= 10);
    shift.queue.forEach((g,i) => {
        const el = $("#line").children[i];
        const track = el.querySelector(".track");
        const age = (g.healStart ?? Infinity) - shift.seconds;
        const shown = g.remaining * Math.max(0, Math.min(1, (age - .82) / .32));
        const ratio = shown / g.patience;
        if (g.remaining <= g.patience * .25 && !g.warned) {
            g.warned = true;
            chime([988,740,988]);
            if (!matchMedia("(prefers-reduced-motion: reduce)").matches)
                el.querySelector(".guests").animate([0,-10,10,-8,8,-5,5,0].map(x => ({translate:x+"px"})), 680);
        }
        track.className = "track" + (ratio <= .25 ? " low" : ratio <= .55 ? " warn" : "");
        track.firstElementChild.style.width = 100*ratio + "%";
        el.querySelector("small").textContent = Math.ceil(shown) + "s";
    });
    const assist = $('[data-skill="助攻"]');
    assist.classList.toggle("ready", !shift.assistLeft);
    assist.querySelector("small").textContent = shift.assistLeft ? `冷却 ${Math.ceil(shift.assistLeft)}s` : "帮炒一道";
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

function handle(events) {
    if (!events.length) return;
    if (shift.ended) {
        drag = null;
        crew.balance = shift.balance;
        syncDayMusic();
        $("#time").textContent = "00:00";
        wallet(crew.balance);
        $("#message").classList.remove("show");
        showSettlement();
        returnTo = $("#start");
        return;
    }
    for (const e of events) {
        if (e.type === "soothe" && shift.queue.includes(e.guest)) {
            e.guest.warned = false;
            e.guest.healStart = shift.seconds;
        }
        if (e.type === "leave") notify(e.fee ? `顾客超时离开　−${e.fee} 金币` : "顾客超时离开");
        if (e.type === "paid") {
            for (let n = 0; n < 3; n++) fly('<i class="sprite coin"></i>', $(".front"), $("#wallet i"), 90*n);
            notify(`${e.guest.tip ? "连菜 +"+e.guest.tip+" · 合计" : "整单完成"}　+${e.payment} 金币`);
        }
        if (e.type === "dish" && e.guest === current()) {
            selection = current().done.indexOf(false);
            hint = null;
            stroke = [];
            notify(`${recipes[e.guest.orders[e.slot]].name} 已上桌`);
        }
    }
    if (crew.wish>=0) {
        const reached = shift.balance >= crew.price(crew.wish);
        if (!shift.wishReady && reached) notify("心愿达成 · 打烊可买");
        shift.wishReady = reached;
    }
    if (Number($(".front").dataset.id) !== current().id) changeGuest();
    refreshQueue();
    for (const e of events)
        if (e.type === "soothe" && shift.queue.includes(e.guest)) cast(e.guest);
    updateClock();
}

// Count real elapsed time even after a throttled frame. Only an explicit pause stops the shift.
function advance() {
    if (!shift || paused || shift.ended) return false;
    const now = performance.now();
    handle(shift.tick((now - lastTime) / 1000));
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
    paused = true;
    syncDayMusic();
    cancelAnimationFrame(frameId);
    drag = null;
    function resume() {
        closeDialog();
        paused = false;
        syncDayMusic();
        lastTime = performance.now();
        frameId = requestAnimationFrame(frame);
    }
    showDialog(`<h2>一笔开席 · 暂停</h2>
        <p>第 ${day} 天　已招待 ${shift.served} 位　收入 +${shift.earned}</p>
        <p>第2天起一笔双菜 +25%，三菜 +60%。<br>狂热期间收入翻倍，暂停耐心消耗。<br>第3天起点顾客换桌，慢客愿意久等。<br>去设备店购买饮料机，随餐卖汽水。<br>第5天起富豪付三倍，等候时间短。<br>横竖连相邻的食材，顺序不限。<br>滑回上一格可撤销，点菜品看提示。<br>做完整单才收钱，超时扣整单金额的 ${Shift.penaltyPercent}%。<br>打烊时未完成的订单不扣款。</p>
        <button class="goldButton">继续营业</button>`,resume);
    $(".dialog .goldButton").onclick = resume;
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
function diagonal(i,j) {
    return Math.abs(i%gridSize-j%gridSize)===1 && Math.abs(Math.floor(i/gridSize)-Math.floor(j/gridSize))===1;
}
function diagonals(path) {
    return path.reduce((n,cell,i)=>n+(i && diagonal(path[i-1],cell)?1:0),0);
}
function canLink(line,cell) {
    const last=line.at(-1);
    return !line.length || adjacent(last,cell) || (diagonal(last,cell) &&
        (shift.unlimited || current().diagonals + diagonals(line) < shift.gear[4]));
}
function recipe(slot) {
    return recipes[current().orders[slot]];
}
function matches(slot, path) {
    const types = path.filter(i=>i!==shift.wild(gridSize)).map(i => board[i]);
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
    if (!advance() || current() !== guest || guest.done[slot]) return;
    selection = slot;
    stroke = [];
    shift.hints++;
    hint = route(slot);
    refreshBoard();
}

$("#hint").onclick = () => {
    if (!advance()) return;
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
    [...$("#dishes").children].forEach((row, i) => {
        const active = i === selection;
        row.setAttribute("aria-pressed", active);
        const keys = active && hint ? hint.map(cell => board[cell]) : [...recipe(i).parts];
        row.querySelector(".parts").innerHTML = keys.map(key => {
            const used = active && stroke.some(cell => board[cell] === key);
            return `<span class="${used ? "used" : ""}">${food(key)}${used ? icon("tick") : ""}</span>`;
        }).join("");
    });
    $("#hint span").textContent = stroke.length ? "重连" : hint ? "收起" : "提示";

    const grid = Array.from({length:gridSize}, (_, i) =>
        line([i, i + gridSize * (gridSize - 1)],"#699690",4) +
        line([i * gridSize, (i + 1) * gridSize - 1],"#699690",4)).join("");
    $("#trails").innerHTML = grid + line(hint,"#ed7712",27) + line(hint,"#ffda36",19) + line(hint,"#fffcc2",7)
        + line(stroke,"#16aa92",25) + line(stroke,"#64ffc3",17) + line(stroke,"#dcffec",7);

    [...plates.children].forEach((el,i) => {
        const picked = stroke.includes(i);
        const guided = hint?.includes(i);
        el.className = "plate" + (picked ? " picked" : guided ? " guided" : "");
        const lens=shift.gear[0], wild=i===shift.wild(gridSize);
        const lit=lens && recipe(selection).parts.includes(board[i]) &&
            (lens<2 || !stroke.some(n=>n!==shift.wild(gridSize) && board[n]===board[i])) &&
            (lens<3 || canLink(stroke,i));
        if (lit && !picked && !guided) el.classList.add("lit");
        if (wild) el.classList.add("wild");
        else if (lens>=4 && current().orders.length===2 && !current().done.some(Boolean) &&
            recipe(0).parts.includes(board[i]) && recipe(1).parts.includes(board[i])) el.classList.add("bridge");
        while (el.lastElementChild !== el.firstElementChild) el.lastElementChild.remove();
        if (picked || guided) {
            const num = (picked ? stroke : hint).indexOf(i) + 1;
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
        if (stroke.length && !canLink(stroke,index)) {
            if(diagonal(stroke.at(-1),index) && drag && !drag.blocked) { shift.diagonalAttempts++; drag.blocked=true; }
            if (!first) return;
            path = [index];
        }
        const options = guest.orders.map((_,i) => i).filter(i => !guest.done[i]);
        if (!options.some(i => matches(i,path))) {
            if (!first) return;
            path = [index];
            if (!options.some(i => matches(i,path))) {
                shift.misses++;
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
        if(!shift.unlimited) guest.diagonals += diagonals(stroke);
        handle(shift.serve(selection, drag || {}));
        // The last ingredient can be the first one of the next recipe.
        if (guest === current()) {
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
    if (!first && Math.hypot(x-cx,y-cy) > pitch * (shift.gear[2] ? .56 : .43)) return;
    pick(index,first);
}
plates.onpointerdown = e => {
    if (!e.isPrimary || e.button !== 0 || !advance()) return;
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
    if (e.pointerId === drag?.id) drag = null;
};

night();
if (day > 0) {
    // Standalone preview presets only. Normal play starts with an empty workshop.
    crew.equipment[1] = day>=11 ? 4 : day>=6 ? 2 : day>=3 ? 1 : 0;
    newDay();
}
