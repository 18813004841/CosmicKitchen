"use strict";

const $ = selector => document.querySelector(selector);
const kitchen = $("#kitchen");
const plates = $("#plates");
const icon = (id, style = "") => `<svg class="${style}" aria-hidden="true"><use href="#${id}"/></svg>`;

function fit() {
    const { clientWidth: width, clientHeight: viewportHeight } = document.documentElement;
    const height = Math.min(1560, Math.max(1280, 720 * viewportHeight / width));
    kitchen.style.height = height + "px";
    kitchen.style.setProperty("--extra", height - 1280 + "px");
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
const visitors = [
    ["#ffeda2","#ed993f"], ["#c6fff0","#1b998e"], ["#ffe8fb","#a175e2"],
    ["#fff0c7","#e880a7"], ["#c2fbfb","#3a82c5"]
];
const staff = [
    ["#aefadc","#19b699"], ["#ffe189","#ed7143"], ["#f4c2ff","#8859cc"],
    ["#b1e8ff","#345bab"], ["#b6faf3","#338cae"]
];
const heroes = [
    { name:"波波", face:0, skill:"安抚", value:50, grade:"SR" },
    { name:"露玛", face:1, skill:"助攻", value:30, grade:"SR" },
    { name:"阿焰", face:2, skill:"宣传", value:15, grade:"SR" },
    { name:"顾姨", face:3, skill:"安抚", value:75, grade:"SSR" },
    { name:"金金", face:4, skill:"宣传", value:25, grade:"SSR" },
    { name:"露玛", face:1, skill:"助攻", value:20, grade:"SSR" }
];
const team = heroes.slice(0, 3);
const collection = new Set(team);
let day = 0, balance = 300, shift = null, paused = false, lastTime, frameId;
let board, selection, hint, stroke, drag;
const current = () => shift?.queue[0];

function palette([a,b]) {
    return `--a:${a};--b:${b}`;
}
function avatar(index, crew = false) {
    const colors = crew ? staff : visitors;
    return `<div class="avatar" data-face="${index}" style="${palette(colors[index])}">
        <i class="${crew ? "assistants" : "guests"}" style="--x:${index%3};--y:${Math.floor(index/3)}"></i>
    </div>`;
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
    $(".close").focus({preventScroll:true});
}
function closeDialog() {
    $("#overlay").hidden = true;
    $(".dialog").replaceChildren();
    for (const el of kitchen.querySelectorAll("[inert]")) el.inert = false;
    returnTo?.focus({preventScroll:true});
}
$("#overlay").onclick = e => {
    if (e.target === $("#overlay")) $(".close").click();
};

function power(hero) {
    if (hero.skill === "宣传") return `菜价 +${hero.value}%`;
    if (hero.skill === "安抚") return `耐心 +${hero.value}%`;
    return `冷却 ${hero.value} 秒`;
}
function ability(hero) {
    if (hero.skill === "宣传") return `所有菜品售价提高 ${hero.value}%`;
    if (hero.skill === "安抚") return `耐心耗尽时恢复 ${hero.value}%，每位顾客限一次`;
    return `帮炒一道菜，冷却 ${hero.value} 秒`;
}
function card(hero, button = true) {
    const tag = button ? "button" : "div";
    const trim = hero.grade === "SSR" ? "#ffdc66" : "#e2c3ff";
    return `<${tag} class="card" style="${palette(staff[hero.face])};--trim:${trim}">
        <em class="grade">${hero.grade}</em>${avatar(hero.face, true)}
        <span class="details"><strong>${hero.name} · ${hero.skill}</strong><small>${power(hero)}</small></span>
    </${tag}>`;
}

function showCrew() {
    showDialog(`<h2>上阵助手</h2>
        <div id="crew">${team.map(h => card(h)).join("")}</div>
        <div class="skills">${team.map(h => `<p><strong>${h.skill}</strong>${ability(h)}</p>`).join("")}</div>
        <p class="note">点选助手可更换同技能的伙伴</p>
        <button id="find" class="goldButton">招募助手</button>`);
    [...$("#crew").children].forEach((el,i) => el.onclick = () => staffPicker(i));
    $("#find").onclick = recruitPanel;
}

function staffPicker(slot) {
    const active = team[slot];
    const options = [...collection].filter(h => h.skill === active.skill);
    showDialog(`<h2>更换助手 · ${active.skill}</h2>` +
        options.map(h => `<button class="option ${h === active ? "chosen" : ""}">
            ${avatar(h.face,true)}<span>${h.name} · ${h.grade}<small>${power(h)}</small></span>
            <strong>${h === active ? "已上阵" : "上阵"}</strong></button>`).join("") +
        (options.length === 1 ? '<p class="note">招募后可在此更换助手</p>' : "") +
        '<button class="goldButton" id="back">返回阵容</button>', showCrew);
    $(".dialog").querySelectorAll(".option").forEach((button,i) => {
        button.onclick = () => {
            team[slot] = options[i];
            showCrew();
        };
    });
    $("#back").onclick = showCrew;
}

const drawCost = 80;
function recruitPanel() {
    const pool = heroes.filter(h => !collection.has(h));
    const ready = balance >= drawCost && pool.length;
    const label = !pool.length ? "助手已集齐" : !ready ? "金币不足" : `招募一次 ${coin}${drawCost}`;
    showDialog(`<h2>招募助手</h2>
        <div class="funds">${coin}${balance.toLocaleString("zh-CN")}</div>
        <div class="packFan" aria-hidden="true"><i></i><i></i><i></i></div>
        <p>已收集　${collection.size} / ${heroes.length}</p>
        <button id="draw" class="goldButton" ${ready ? "" : "disabled"}>${label}</button>
        <button class="quiet">查看阵容</button>`);
    $(".quiet").onclick = showCrew;
    $("#draw").onclick = () => {
        if (!ready) return;
        const hero = pool[Math.floor(Math.random() * pool.length)];
        balance -= drawCost;
        collection.add(hero);
        const slot = team.findIndex(h => h.skill === hero.skill);
        showDialog(`<h2>招募成功</h2>${card(hero,false)}
            <p>${ability(hero)}</p>
            <button class="goldButton">立即上阵</button>
            <button class="quiet">稍后上阵</button>`);
        $(".dialog .goldButton").onclick = () => {
            team[slot] = hero;
            showCrew();
        };
        $(".quiet").onclick = closeDialog;
    };
}

$("#staff").onclick = showCrew;
$("#recruit").onclick = recruitPanel;
$("#report").onclick = () => {
    showDialog(`<h2>第 ${day} 天 · 营业账本</h2>
        <div class="ledger">
            <div>完成订单<b>${shift.served}</b></div>
            <div>超时离开<b>${shift.lost}</b></div>
            <div>今日收入<b>${coin}+${shift.earned}</b></div>
            <div>持有金币<b>${coin}${balance.toLocaleString("zh-CN")}</b></div>
        </div><button class="goldButton">收好账本</button>`);
    $(".dialog .goldButton").onclick = closeDialog;
};
function night() {
    kitchen.className = "night";
    $("#service").hidden = true;
    $("#lobby").hidden = false;
    $("#message").classList.remove("show");
    $("#report").hidden = !shift;
    if (shift) balance = shift.balance;
}

function newDay() {
    shift = new Shift({ recipes, crew:team, balance });
    day++;
    paused = false;
    kitchen.className = "day";
    $("#service").hidden = false;
    $("#lobby").hidden = true;
    $("#calendar span").textContent = `第 ${day} 天`;
    board = [..."CTFLBETPTNLBLPCF"];
    for (let n = 0; n < (day - 1) % 4; n++) {
        board = board.map((_,i) => board[12 - 4*(i%4) + Math.floor(i/4)]);
    }
    plates.innerHTML = board.map(key => `<div class="plate">${food(key)}</div>`).join("");
    $("#powers").innerHTML = team.map(h => `<button class="power" data-skill="${h.skill}">
        ${avatar(h.face,true)}<span>${h.skill}<small>${power(h)}</small></span></button>`).join("");
    [...$("#powers").children].forEach((el, i) => {
        const hero = team[i];
        el.onclick = () => {
            if (!advance()) return;
            if (hero.skill !== "助攻" || shift.assistLeft > 0) return notify(ability(hero));
            handle(shift.assist());
        };
    });
    changeGuest(day === 1);
    refreshQueue();
    updateClock();
    lastTime = performance.now();
    frameId = requestAnimationFrame(frame);
}

function changeGuest(showHint = false) {
    selection = 0;
    drag = null;
    stroke = [];
    hint = showHint ? route(0) : null;
    refreshBoard();
}

function refreshQueue() {
    $("#line").innerHTML = shift.queue.map((g, index) => `
        <div class="ticket ${index ? "" : "front"}" data-id="${g.id}">
            ${avatar(g.face)}${index ? "" : '<span class="ribbon">服务中</span>'}
            <div class="dishes" style="--n:${g.orders.length}">
                ${g.orders.map((id, j) => `<button class="${g.done[j] ? "served" : ""}" ${index || g.done[j] ? "disabled" : ""}>
                    ${dish(id)}${g.done[j] ? icon("tick") : ""}</button>`).join("")}
            </div>
            <div class="patience">${icon("heart")}<div class="track"><i></i></div><small></small></div>
        </div>`).join("");
    $(".front").querySelectorAll(".dishes button").forEach((button,i) => button.onclick = () => guide(i));
    wallet(shift.balance);
}

function updateClock() {
    const sec = Math.ceil(shift.seconds);
    const time = `${String(Math.floor(sec/60)).padStart(2,"0")}:${String(sec%60).padStart(2,"0")}`;
    if ($("#time").textContent !== time) $("#time").textContent = time;
    $("#clockBox").classList.toggle("urgent", sec <= 10);
    shift.queue.forEach((g,i) => {
        const el = $("#line").children[i];
        const track = el.querySelector(".track");
        const ratio = g.remaining / g.patience;
        track.className = "track" + (ratio <= .25 ? " low" : ratio <= .55 ? " warn" : "");
        track.firstElementChild.style.width = 100*ratio + "%";
        el.querySelector("small").textContent = Math.ceil(g.remaining) + "s";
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
        night();
        return;
    }
    for (const e of events) {
        if (e.type === "soothe") notify(`安抚生效 · 耐心恢复 ${shift.soothe}%`);
        if (e.type === "leave") notify("耐心耗尽，顾客离开了");
        if (e.type === "paid") {
            for (let n = 0; n < 3; n++) fly('<i class="sprite coin"></i>', $(".front"), $("#wallet i"), 90*n);
            notify(`整单完成　+${e.guest.price} 金币`);
        }
        if (e.type === "dish" && e.guest === current()) {
            selection = current().done.indexOf(false);
            hint = null;
            stroke = [];
            refreshBoard();
            notify(`${recipes[e.guest.orders[e.slot]].name} 已上桌`);
        }
    }
    if (Number($(".front").dataset.id) !== current().id) changeGuest();
    refreshQueue();
    updateClock();
}

// Count real elapsed time even after a throttled frame. Only an explicit pause stops the shift.
function advance() {
    if (!shift || paused || shift.ended) return false;
    const now = performance.now();
    handle(shift.tick((now - lastTime) / 1000));
    lastTime = now;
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
    cancelAnimationFrame(frameId);
    drag = null;
    function resume() {
        closeDialog();
        paused = false;
        lastTime = performance.now();
        frameId = requestAnimationFrame(frame);
    }
    showDialog(`<h2>一笔开席 · 暂停</h2>
        <p>第 ${day} 天　已招待 ${shift.served} 位　收入 +${shift.earned}</p>
        <p>只接待最左边的顾客，其他人也在等待。<br>横竖连相邻的食材，顺序不限。<br>滑回上一格可撤销，点菜品看提示。<br>做完整单才收钱，打烊时结束所有订单。</p>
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

const center = i => [78 + 156 * (i%4), 78 + 156 * Math.floor(i/4)];
function adjacent(i,j) {
    return Math.abs(i%4-j%4) + Math.abs(Math.floor(i/4)-Math.floor(j/4)) === 1;
}
function recipe(slot) {
    return recipes[current().orders[slot]];
}
function matches(slot, path) {
    const types = path.map(i => board[i]);
    return !current().done[slot] && new Set(types).size === path.length &&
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
    hint = route(slot);
    refreshBoard();
}

$("#cooking").onclick = () => guide(selection);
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
    const g = current();
    const {name, parts} = recipe(selection);
    $("#cooking").innerHTML = `${dish(g.orders[selection])}<div><strong>${name}</strong>
        <span>${g.done.filter(Boolean).length} / ${g.orders.length}<i class="sprite coin"></i>${g.price}</span></div>`;
    const keys = hint ? hint.map(i => board[i]) : [...parts];
    $("#parts").innerHTML = keys.map(key => {
        const used = stroke.some(i => board[i] === key);
        return `<span class="${used ? "used" : ""}">${food(key)}${used ? icon("tick") : ""}</span>`;
    }).join("<b>+</b>");
    $("#hint span").textContent = stroke.length ? "重连" : hint ? "收起" : "提示";

    const grid = [0,1,2,3].map(i => line([i, i+12],"#699690",4) + line([i*4,i*4+3],"#699690",4)).join("");
    $("#trails").innerHTML = grid + line(hint,"#ed7712",27) + line(hint,"#ffda36",19) + line(hint,"#fffcc2",7)
        + line(stroke,"#16aa92",25) + line(stroke,"#64ffc3",17) + line(stroke,"#dcffec",7);

    [...plates.children].forEach((el,i) => {
        const picked = stroke.includes(i);
        const guided = hint?.includes(i);
        el.className = "plate" + (picked ? " picked" : guided ? " guided" : "");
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
        if (stroke.length && !adjacent(stroke.at(-1), index)) {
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
        fly(dish(guest.orders[selection]), plates.children[index], $(".front .dishes").children[selection]);
        handle(shift.serve(selection));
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
    const index = Math.floor(x/156) + Math.floor(y/156)*4;
    const [cx,cy] = center(index);
    if (!first && Math.hypot(x-cx,y-cy) > 67) return;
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
    const steps = Math.ceil(Math.hypot(dx,dy) / 24);
    for (let s = 1; s <= steps && drag; s++) {
        sample(drag.x+dx*s/steps, drag.y+dy*s/steps, false);
    }
    if (drag) Object.assign(drag,{x,y});
};
plates.onpointerup = plates.onpointercancel = plates.onlostpointercapture = e => {
    if (e.pointerId === drag?.id) drag = null;
};

night();
