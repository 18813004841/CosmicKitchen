const assert = require("node:assert/strict");
const test = require("node:test");
const Shift = require("./shift.js");
const Crew = require("./crew.js");

// Full-kitchen fixtures for the existing equipment, economy and crew simulations.
class Simulation extends Shift {
    constructor(options) { super({...options, unrestricted:true}); }
}

test("vacuum purchase and upgrades stop at level five",()=>{
    const crew=new Crew();
    crew.balance=9999;
    assert.ok(!crew.upgradeVacuum());
    crew.balance=235000;
    for(let n=1;n<=5;n++) {
        assert.ok(crew.upgradeVacuum());
        assert.equal(crew.vacuumLevel,n);
    }
    assert.equal(crew.balance,0);
    crew.balance=500000;
    assert.ok(!crew.upgradeVacuum());
});

test("vacuum patrol, landing, retarget, speed, cooldown and closing",()=>{
    const points=[{x:590,y:10,landed:Shift.durationSeconds-1},{x:540,y:-20,landed:Shift.durationSeconds-1}];
    const make=vacuumLevel=>{
        const s=new Simulation({recipes,vacuumLevel});
        s.cash=[5,10];
        s.sales=[{food:5,promo:0},{food:10,promo:0}];
        return s;
    };
    assert.equal(make(0).moveVacuum(3,points),-1);
    const s=make(1), fast=make(5);
    assert.equal(s.moveVacuum(1,points),-1);
    assert.ok(s.vacuum.x>65 && s.vacuum.target===-1);
    s.seconds=fast.seconds=Shift.durationSeconds-1;
    assert.equal(s.moveVacuum(.2,points,()=>0),-1);
    assert.equal(s.vacuum.target,1);
    s.pickCoin(1);
    assert.equal(s.moveVacuum(.2,points),-1);
    assert.equal(s.vacuum.target,0);
    assert.equal(fast.moveVacuum(1,points,()=>.9),-1);
    assert.ok(Math.abs(Math.hypot(fast.vacuum.x-65,fast.vacuum.y)-800/3)<1e-6);
    assert.equal(fast.moveVacuum(.8,points),-1);
    assert.equal(fast.moveVacuum(.2,points),0);
    assert.equal(fast.vacuum.suction,.63);
    assert.ok(s.vacuum.x>133 && s.vacuum.x<134);
    assert.equal(s.moveVacuum(.8,points),-1);
    assert.equal(s.moveVacuum(4.7,points),0);
    assert.ok(s.vacuum.suction>fast.vacuum.suction);
    s.pickCoin(0);
    assert.equal(s.earned,15);
    fast.pickCoin(0);
    assert.equal(fast.moveVacuum(.05,points),-1);
    fast.close();
    assert.equal(fast.moveVacuum(2,points),-1);
    assert.equal(fast.earned,5);
});

const recipes = [17, 25, 29, 30, 33].map(price => ({ price }));
const shift = (...crew) => new Simulation({ recipes, crew, rng: () => 0 });
function prepSide(day) {
    if (!day.queue[0].fries) return;
    if(day.fryTime<0) assert.ok(day.startFrying());
    day.fryTime=day.readyTime; // scripted checkout without advancing guest timers
    assert.ok(day.takeFries() && day.serveFries());
}
function finish(day,events) {
    assert.equal(events.at(-1).type,"counter");
    prepSide(day);
    const result=[];
    if(day.queue[0].drink && !day.drinkServed)
        assert.ok((day.filled || day.hold("pour",day.times[2])) && day.serveDrink());
    assert.ok(day.hold("pack",day.times[3],result));
    for (let i=0;i<day.cash.length;i++) day.pickCoin(i);
    return [events[0],result.at(-1)];
}
const types = events => events.map(e => e.type);

test("only a complete order pays, once, using the best promotion", () => {
    const day = shift({ skill: "宣传", value: 10 }, { skill: "宣传", value: 15 });
    assert.deepEqual(day.queue.map(g => g.orders), [[0, 1], [2], [3, 4, 1]]);
    assert.deepEqual(types(day.serve(1)), ["dish"]);
    assert.deepEqual(day.serve(1), []);
    assert.deepEqual(day.serve(2), []);
    assert.equal(day.balance, 300);
    assert.deepEqual(types(finish(day,day.serve(0))), ["dish", "paid"]);
    assert.equal(day.served, 1);
    assert.equal(day.balance, 348);
    assert.equal(day.earned, 48);
    assert.equal(day.promotionEarned, 6);
    assert.deepEqual(day.queue.map(g => g.face), [1, 2, 3]);
});

test("waiting customers lose patience concurrently and replacements wait only after arrival", () => {
    const day = shift();
    day.serve(0);
    day.tick(25.75);
    assert.deepEqual(day.queue.map(g => g.remaining), [0.25, 11.25, 23.25]);
    const events = day.tick(12);
    assert.deepEqual(events.map(e => e.guest.id), [1, 2]);
    assert.deepEqual(events.map(e => e.fee), [8, 6]);
    assert.equal(day.penalty, 14);
    assert.equal(day.balance, 286);
    assert.equal(day.netEarned, -14);
    assert.equal(day.earned, 0);
    assert.equal(day.lost, 2);
    assert.deepEqual(day.queue.map(g => g.remaining), [11.25, 28 - 11.75, 28 - 0.75]);
    assert.equal(new Set(day.queue.map(g => g.face)).size, 3);
});

test("each guest gets one patience refill, including those still waiting", () => {
    const day = shift({ skill: "安抚", value: 25 }, { skill: "安抚", value: 50 });
    assert.deepEqual(types(day.tick(26)), ["soothe"]);
    assert.equal(day.queue[0].remaining, 13);
    assert.deepEqual(types(day.tick(11)), ["soothe"]);
    assert.equal(day.queue[1].remaining, 18.5);
    assert.equal(day.penalty, 0);
    assert.deepEqual(types(day.tick(2)), ["leave"]);
    assert.equal(day.queue[0].id, 2);
    assert.equal(day.queue[0].remaining, 16.5);
});

test("settlement uses actual fees on promoted orders and never charges a shortfall later", () => {
    const day = new Simulation({ recipes, crew: [{ skill: "宣传", value: 15 }], balance: 3, rng: () => 0 });
    day.serve(0);
    assert.deepEqual(day.tick(37).map(e => e.fee), [3, 0]);
    assert.equal(day.lost, 2);
    assert.equal(day.balance, 0);
    assert.equal(day.netEarned, -3);
    day.serve(0);
    day.serve(1);
    finish(day,day.serve(2));
    assert.equal(day.earned, 101);
    assert.equal(day.balance, 101);
    assert.equal(day.netEarned, 98);
    // First replacement is a promoted 20-coin salad, due at 26 + 28 seconds.
    assert.equal(day.tick(17)[0].fee, 4);
    day.tick(Shift.durationSeconds);
    assert.equal(day.balance, 3 + day.netEarned);
    const next = new Simulation({ recipes, balance: day.balance });
    assert.equal(next.balance, day.balance);
    assert.equal(next.netEarned, 0);
    assert.equal(next.lost, 0);
    assert.equal(next.penalty, 0);
});

test("assist serves the first missing dish and observes the shortest cooldown", () => {
    const solo = shift();
    assert.equal(solo.assistLeft, Infinity);
    assert.deepEqual(solo.assist(), []);
    const day = shift({ skill: "助攻", value: 30 }, { skill: "助攻", value: 15 });
    day.serve(0);
    const events = finish(day,day.assist());
    assert.equal(events[0].slot, 1);
    assert.deepEqual(types(events), ["dish", "paid"]);
    assert.equal(day.assistLeft, 15);
    day.tick(14.5);
    assert.deepEqual(day.assist(), []);
    day.tick(0.5);
    assert.deepEqual(types(finish(day,day.assist())), ["dish", "paid"]);
    assert.equal(day.served, 2);
});

test("early closing keeps collected money without charging for waiting guests",()=>{
    const s=shift();
    assert.equal(s.seconds,150);
    s.tick(Shift.durationSeconds - 60);
    assert.equal(s.seconds,60);
    assert.ok(!s.ended);
    const balance=s.balance,penalty=s.penalty;
    s.cash=[10,5];
    s.sales=s.cash.map(food=>({food,promo:0}));
    s.pickCoin(0);
    s.close();
    assert.ok(s.ended && !s.seconds && !s.queue.length && !s.cash.length);
    assert.equal(s.balance,balance+10);
    assert.equal(s.penalty,penalty);
    assert.deepEqual(s.tick(60),[]);
});

test("closing cancels incomplete orders and takes priority over simultaneous expirations", () => {
    const day = new Simulation({ recipes, crew: [{ skill: "助攻", value: 30 }], rng: () => 0.99 });
    day.tick(Shift.durationSeconds-1);
    assert.equal(new Set(day.queue[0].orders).size, 3);
    assert.deepEqual(types(day.serve(0)), ["dish"]);
    day.queue[0].remaining = 1;
    const before = [day.lost, day.penalty, day.balance];
    assert.deepEqual(types(day.tick(5)), ["end"]);
    assert.deepEqual([day.lost, day.penalty, day.balance], before);
    assert.equal(day.earned, 0);
    assert.equal(day.ended, true);
    assert.equal(day.seconds, 0);
    assert.deepEqual(day.queue, []);
    assert.deepEqual(day.serve(0), []);
    assert.deepEqual(day.assist(), []);
    assert.deepEqual(day.tick(1), []);
    assert.deepEqual([day.lost, day.penalty, day.balance], before);
});

test("a frame hitch and 150 seconds at 60 fps produce the same sequence", () => {
    const crew = { skill: "安抚", value: 50 };
    const slow = shift(crew), fast = shift(crew);
    const events = [];
    for (let frame = 0; frame < Shift.durationSeconds*60; frame++) events.push(...fast.tick(1 / 60));
    const timeline = list => list.map(e => [e.type, e.guest?.id]);
    assert.deepEqual(timeline(events), timeline(slow.tick(Shift.durationSeconds)));
    assert.equal(fast.netEarned, slow.netEarned);
    assert.equal(fast.balance, slow.balance);
    assert.equal(fast.ended, true);
});

test("only noble guests get a large board, with ordinary boards restored afterwards", () => {
    const menu = ["ETL","LBF","CTF","BEN","ETP"].map(parts => ({parts,price:1}));
    for (const day of [1,2,3,6,7,14,15,100]) {
        const s = new Simulation({day, recipes:menu});
        const deal = (seconds, served) => {
            s.seconds = seconds;
            s.served = served;
            return s.dealBoard().size;
        };
        const normal = day < 3 ? 3 : 4;
        assert.equal(deal(119,0),3);
        assert.equal(deal(76,10),3);
        assert.equal(deal(75,3),normal);
        assert.equal(deal(61,5),normal);
        assert.equal(deal(60,5),normal);
        assert.equal(deal(59,6),normal);
        assert.ok(s.prioritize(s.queue[1]) || day < 3);
        assert.equal(deal(59,6),normal);
        assert.equal(deal(30,9),normal);
        assert.equal(deal(29,10), normal);
        for (let i=11; i<35; i++) assert.equal(deal(40-i,i),normal);
    }
    const slow = new Simulation({day:15,recipes:menu});
    slow.seconds = 14;
    slow.served = 8;
    assert.equal(slow.dealBoard().size,4);
    for(const day of [3,6,7,8,15]){
        const s=new Simulation({day,recipes:menu});
        s.served=2;
        s.replace(s.queue[0],true);
        const [noble,waiting]=s.queue;
        assert.ok(noble.noble && noble.drink && noble.fries);
        assert.equal(s.dealBoard().size,day===7||day===15?6:5);
        const patience=waiting.remaining;
        s.tick(1);
        assert.equal(waiting.remaining,patience);
        assert.equal(s.prioritize(waiting),false);
        s.replace(noble,true);
        assert.ok(s.dealBoard().size<=4);
    }
});

test("all three dishes have orthogonal paths on every grid size", () => {
    const menu = ["ETL","LBF","CTF","BEN","ETP"].map(parts => ({parts,price:1}));
    const game = new Simulation({ recipes:menu });
    game.queue.shift();
    game.queue.shift();
    for (let size = 3; size <= 6; size++) {
        const orders = game.queue[0].orders.map(i => menu[i].parts);
        for (let run = 0; run < 50; run++) {
            const { cells } = game.fillBoard(size, orders, 9);
            assert.equal(cells.length, size * size);
            function walk(from, remaining) {
                if (!remaining.length) return true;
                return cells.some((key,i) => remaining.includes(key) &&
                    (from == null || Math.abs(from % size - i % size) +
                        Math.abs(Math.floor(from / size) - Math.floor(i / size)) === 1) &&
                    walk(i, remaining.replace(key, "")));
            }
            for (const id of game.queue[0].orders) assert.ok(walk(null, menu[id].parts));
        }
    }
});

test("switching tables keeps partial dishes and does not charge a VIP who skipped soda", () => {
    const s = new Simulation({day:5, recipes, rng:()=>.99});
    const [first, vip, slow] = s.queue;
    assert.ok(vip.vip && slow.regular);
    s.serve(0);
    assert.equal(s.hold("pour",s.times[2]),true);
    s.tick(5);
    assert.ok(s.prioritize(vip));
    const due = s.quote(vip);
    assert.equal(due, 87);
    finish(s,s.serve(0));
    assert.equal(s.earned, due);
    assert.equal(s.counter, null);
    assert.equal(s.filled,true);
    assert.equal(s.queue[0], first);
    assert.deepEqual(first.done, [true,false]);
});

test("shared gesture pays the pair bonus without pausing patience", () => {
    const s = new Simulation({day:2, recipes});
    const drag = {};
    s.serve(0,drag);
    assert.equal(s.earned,0);
    finish(s,s.serve(1,drag));
    assert.equal(s.earned,53);
    s.tick(11);
    assert.equal(s.queue[0].remaining,26);
});

test("manual counter prevents auto payout, forfeits loose coins at closing and rejects duplicates", () => {
    const s = new Simulation({day:12, recipes, crew:[{skill:"助攻",value:2}]});
    s.assist();
    s.serve(1);
    const due=s.counter.price;
    assert.equal(s.balance,300);
    assert.equal(s.prioritize(s.queue[1]),false);
    s.tick(5);
    assert.deepEqual(s.assist(),[]);
    assert.equal(s.hold("pack",s.times[3]),false);
    assert.equal(s.task,null);
    assert.equal(s.hold("pour",.3),false);
    s.cancelHold();
    assert.equal(s.hold("pour",.3),false);
    assert.equal(s.hold("pour",.9),true);
    assert.ok(s.serveDrink());
    assert.deepEqual(s.pickCoin(0),[]);
    assert.equal(s.hold("pack",2),false);
    prepSide(s);
    assert.equal(s.hold("pack",s.times[3]-.1),false);
    assert.ok(s.hold("pack",.1));
    assert.equal(s.pickCoin(0).length,1);
    assert.deepEqual(s.pickCoin(0),[]);
    s.tick(Shift.durationSeconds);
    assert.ok(s.ended && s.earned<due);
    assert.deepEqual(s.pickCoin(1),[]);
    assert.ok(s.ended);
    assert.equal(s.served,1);
    assert.equal(s.earned,Shift.change(due)[0]);
    assert.equal(s.balance,300+s.netEarned);
});

test("unfinished packing is cancelled at closing", () => {
    const s=shift();
    s.serve(0); s.serve(1);
    prepSide(s); assert.ok(s.hold("pour",s.times[2]) && s.serveDrink());
    s.hold("pack",.25);
    s.tick(Shift.durationSeconds);
    assert.ok(s.ended && !s.counter && !s.earned);
});

test("food only ticket goes straight from packing to coins", () => {
    const s = new Simulation({day:5, recipes, rng:()=>.99});
    const guest=s.queue[1];
    assert.equal(guest.drink,false);
    s.prioritize(guest);
    s.serve(0);
    assert.equal(s.hold("pour",s.times[2]),true);
    assert.ok(s.hold("pack",s.times[3]));
    assert.equal(s.cash.reduce((a,b)=>a+b),guest.price);
});

test("serve again with a partially collected payment, then sweep both orders",()=>{
    const s=shift();
    const [a,b]=s.queue;
    s.serve(0); s.serve(1);
    const due=s.counter.price;
    prepSide(s); assert.ok(s.hold("pour",s.times[2]) && s.serveDrink()); s.hold("pack",s.times[3]);
    assert.equal(s.queue[0],b);
    assert.equal(s.earned,0);
    s.pickCoin(0);
    s.serve(0);
    assert.ok(s.hold("pack",s.times[3]));
    assert.equal(s.served,2);
    assert.deepEqual(s.cash,[0,...Shift.change(due).slice(1),...Shift.change(b.price)]);
    for(let i=0;i<s.cash.length;i++) s.pickCoin(i);
    assert.equal(s.earned,due+b.price);
    assert.equal(s.balance,300+s.earned);
});

test("change conserves value and uses bills, gold, silver and copper",()=>{
    assert.deepEqual(Shift.change(216),[100,100,10,5,1]);
    for(let n=0;n<=1500;n++) {
        const change=Shift.change(n);
        assert.equal(change.reduce((sum,v)=>sum+v,0),n);
        assert.ok(change.every(v=>[1,5,10,100].includes(v) || (n>=600 && v>=200 && v%100===0)));
    }
});

test("a fully missed payment gives no income or promotional earnings",()=>{
    const s=shift({skill:"宣传",value:15});
    s.serve(0);s.serve(1);prepSide(s); assert.ok(s.hold("pour",s.times[2]) && s.serveDrink());s.hold("pack",s.times[3]);
    assert.ok(s.cash.length>0);
    s.tick(Shift.durationSeconds);
    assert.ok(s.ended && !s.cash.length && s.served===1);
    assert.equal(s.promotionEarned,0);
    assert.equal(s.earned,0);
});

test("full tray blocks collection without losing the cooked portion",()=>{
    const s=shift();
    s.serve(0); s.serve(1);
    for(let i=0;i<6;i++){
        if (i%3===0) {
            assert.ok(s.startFrying());
            s.tick(s.readyTime-.1);
            assert.equal(s.takeFries(),false);
            s.tick(.11);
        }
        assert.equal(s.startFrying(),false);
        assert.equal(s.fryerPortions,3-i%3);
        assert.equal(s.takeFries(),i<5);
    }
    assert.equal(s.fries,5);
    assert.equal(s.fryerPortions,1);
    assert.equal(s.fryTime,s.readyTime);
    assert.ok(s.serveFries() && !s.serveFries() && s.takeFries());
    assert.equal(s.fries,5);
    assert.equal(s.fryerPortions,0);
    assert.equal(s.takeFries(),false);
    assert.ok(s.hold("pour",s.times[2]) && s.serveDrink()); s.hold("pack",2);
    assert.ok(!s.queue[0].fries && !s.serveFries());
    assert.equal(s.fries,5);
    s.tick(Shift.durationSeconds);
    assert.ok(!s.startFrying() && !s.serveFries() && !s.takeFries());
});

test("fries belong to the requesting guest when prioritizing another table",()=>{
    const s=new Simulation({day:4,recipes,rng:()=>0});
    const [first,next]=s.queue;
    assert.ok(s.startFrying());
    s.tick(s.readyTime);
    assert.ok(s.takeFries() && s.serveFries());
    assert.ok(s.prioritize(next) && !next.gotFries);
    assert.ok(s.prioritize(first) && first.gotFries);
});

test("a ready drink waits through food-only tickets and cannot be duplicated",()=>{
    const s=new Simulation({day:5,recipes,rng:()=>.99});
    assert.ok(s.prioritize(s.queue[1]));
    assert.ok(s.hold("pour",s.times[2]) && !s.hold("pour",s.times[2]));
    finish(s,s.serve(0));
    assert.ok(s.filled && s.queue[0].drink);
    s.serve(0);
    finish(s,s.serve(1));
    assert.equal(s.filled,false);
});

test("station thresholds, full tray and click pour without automatic service",()=>{
    for(const [level,count] of [[0,3],[2,3],[3,4],[4,4],[5,5]]) {
        const s=new Simulation({recipes,levels:[level,3,3,0]});
        assert.ok(s.startPour() && !s.startPour() && s.startFrying());
        s.cancelHold();
        s.tick(s.readyTime+2);
        assert.equal(s.fries,count);
        assert.ok(s.filled && !s.drinkServed && s.fryTime<0);
        s.startFrying();
        s.tick(s.readyTime+2);
        assert.equal(s.fries,5);
        assert.equal(s.fryerPortions,count*2-5);
        assert.ok(s.serveFries());
        s.tick(.4);
        assert.equal(s.fries,5);
        assert.equal(s.fryerPortions,count*2-6);
    }
});

test("automated service waits for sides, delivers once and leaves payment on counter",()=>{
    const s=new Simulation({recipes,autoServe:true,levels:[5,3,3,3]});
    const first=s.queue[0];
    s.startFrying();
    s.startPour();
    s.serve(0); s.serve(1);
    s.tick(1);
    assert.ok(first.gotDrink && !s.packing && !s.filled);
    s.tick(s.readyTime-1+.2);
    assert.ok(s.fries===1 && !first.gotFries && !s.packing);
    s.tick(.3);
    assert.ok(first.gotFries && s.packing && !s.served);
    s.cancelHold();
    assert.equal(s.tick(2).filter(e=>e.type==="paid").length,1);
    assert.ok(s.cash.length && !s.earned);
    assert.equal(s.fries,3);
    assert.ok(s.queue[1].gotFries);
});

test("noble blocks delivery to other guests, stock remains when no one ordered",()=>{
    const s=new Simulation({recipes,day:5,autoServe:true,levels:[0,0,3,0]});
    const [a,b,c]=s.queue;
    a.noble=true;
    a.gotDrink=a.gotFries=true;
    b.drink=b.fries=true;
    c.fries=false;
    s.fries=2;
    s.startPour();
    s.tick(1);
    assert.ok(s.filled && s.fries===2 && !b.gotDrink && !b.gotFries);
    a.noble=false;
    s.tick(.01);
    assert.ok(!s.filled && b.gotDrink && b.gotFries && s.fries===1);
    s.tick(.5);
    assert.equal(s.fries,1);
});

test("one to three spaced visits, even without cash, can be dismissed",()=>{
    for(const roll of [0,.4,.99]){
        const s=new Simulation({recipes,visitorRoll:()=>roll});
        let seen=0;
        for(let i=0;i<Shift.durationSeconds;i++){
            s.tick(1);
            s.moveThief(1,()=>-1);
            if (s.dismissThief()) seen++;
        }
        assert.equal(seen,1+Math.floor(roll*3));
    }
});

test("visitor retargets the largest uncollected value and takes only one",()=>{
    const s=new Simulation({recipes,visitorRoll:()=>0});
    s.cash=[1,5,10,100,100];
    s.sales=s.cash.map(food=>({food,promo:0}));
    s.tick(14);
    s.moveThief(1,()=>300);
    s.pickCoin(3);
    const losses=[];
    for(let i=0;i<8;i++) {
        s.tick(1);
        const loss=s.moveThief(1,()=>300);
        if(loss) losses.push(loss);
    }
    assert.deepEqual(losses,[{target:4,value:100}]);
    assert.equal(s.earned,100);
    assert.deepEqual(s.cash,[1,5,10,0,0]);
    assert.deepEqual(s.pickCoin(4),[]);
});

test("tutorial requires receipt confirmation and never advances on exit", () => {
    const p = new Shift.Progress();
    const menu = ["ETL","LBF","CTF","BEN","ETP"].map((parts,i)=>({...recipes[i],parts}));
    const start = () => new Shift({day:p.completed+1,recipes:menu});
    const exit = start();
    exit.close();
    assert.equal(p.confirm(exit),false);
    for (const limit of [1,3]) {
        const s = start();
        s.tick(3600);
        assert.equal(s.queue.length,limit);
        assert.equal(s.lost,0);
        assert.ok(!s.hold("pour",10));
        if (limit===1) assert.ok(!s.startFrying());
        for (let i=0;i<limit;i++) {
            const g=s.queue[0];
            assert.deepEqual(g.orders,[i]);
            assert.equal(s.dealBoard().size,3);
            assert.equal(g.fries,i===2);
            assert.ok(!g.drink);
            s.serve(0);
            if (i===2) {
                assert.equal(p.guide(s)[1],"#potato");
                s.startFrying();
                s.tick(20);
                assert.equal(p.guide(s)[1],"#fryer");
                s.takeFries();
                assert.equal(p.guide(s)[1],"#tray");
                s.serveFries();
                assert.deepEqual(p.guide(s),[]);
            }
            assert.ok(s.hold("pack",3));
            assert.ok(!s.ended);
            assert.deepEqual(p.guide(s),["横向滑动，收取金币","#cash"]);
            s.cash.forEach((_,j)=>s.pickCoin(j));
        }
        assert.ok(s.ended && s.earned>0);
        assert.equal(start().queue.length,limit);
        assert.ok(p.confirm(s));
        assert.ok(!p.confirm(s));
    }
    assert.ok(p.menu);
    const timed = start();
    timed.tick(Shift.durationSeconds);
    assert.ok(timed.ended && p.confirm(timed));
});

test("prepared fries skip completed steps and unlocks follow confirmed shifts",()=>{
    const s = new Shift({day:2,recipes});
    s.startFrying();
    s.tick(20);
    s.takeFries();
    for(let i=0;i<2;i++) { s.serve(0); s.hold("pack",3); s.cash.forEach((_,j)=>s.pickCoin(j)); }
    s.serveFries();
    s.serve(0);
    assert.deepEqual(s.progression.guide(s),[]);
    for (let n=0;n<=10;n++) {
        const p=new Shift.Progress(n);
        assert.equal(p.menu,n>=2);
        assert.equal(p.crew,n>=4);
        assert.equal(p.drinks,n>=6);
        assert.equal(p.equipment,n>=10);
        const game=new Shift({day:n+1,recipes});
        assert.equal(game.queue[0].drink,p.drinks);
        assert.equal(game.hold("pour",2),p.drinks);
    }
});

test("only newly available features fly in at each milestone",()=>{
    const features = {1:"fries",2:"menu",4:"crew",6:"drinks",10:"equipment"};
    for (let n=0;n<=12;n++) {
        assert.equal(new Shift.Progress(n).newFeature,features[n]);
        assert.equal(new Shift.Progress(n,true).newFeature,undefined);
    }
});

test("patience warnings repeat independently every two seconds and reset on recovery",()=>{
    const a = {remaining:5, patience:20}, b = {...a};
    assert.ok(Shift.updateWarning(a,90));
    assert.ok(!Shift.updateWarning(a,88.01));
    assert.ok(Shift.updateWarning(b,88.01));
    assert.ok(Shift.updateWarning(a,88));
    assert.ok(Shift.updateWarning(a,86));
    a.remaining = 6;
    assert.ok(!Shift.updateWarning(a,85.9));
    a.remaining = 4;
    assert.ok(Shift.updateWarning(a,85.8));
});

test("idle pulses follow only the needed station after the puzzle",()=>{
    for (const day of [3,4,7]) {
        const s = new Shift({day,recipes});
        const pulse = (idle=10)=>s.progression.weakTarget(s,idle);
        assert.equal(pulse(),undefined);
        s.queue[0].orders.forEach((_,i)=>s.serve(i));
        assert.equal(pulse(9.99),undefined);
        if (day===7) {
            assert.equal(pulse(),'[data-task="pour"]');
            s.hold("pour",3);
            s.serveDrink();
        }
        assert.equal(pulse(),day===3?undefined:"#potato");
        s.startFrying();
        assert.equal(pulse(),undefined);
        s.tick(10);
        if(day>3) assert.equal(pulse(),"#fryer");
        s.takeFries();
        if(day>3) assert.equal(pulse(),"#tray");
        s.serveFries();
        if(day>3) assert.equal(pulse(),'[data-task="pack"]');
        s.hold("pack",3);
        assert.equal(s.progression.guide(s,3)[1],day===3?"#cash":undefined);
        if(day>3) {
            assert.ok(s.cash.some(Boolean));
            assert.deepEqual(s.progression.guide(s,30),[]);
            assert.equal(pulse(30),undefined);
        }
    }
});

test("automatic stations never ask for manual delivery, tray loading or packing",()=>{
    const s = new Shift({day:7,recipes,autoServe:true,levels:[0,3,3,3]});
    const pulse = ()=>s.progression.weakTarget(s,10);
    s.queue[0].orders.forEach((_,i)=>s.serve(i));
    assert.equal(pulse(),'[data-task="pour"]');
    s.startPour();
    assert.equal(pulse(),"#potato");
    s.startFrying();
    s.tick(s.readyTime);
    assert.equal(pulse(),undefined);
    s.tick(.5);
    assert.ok(s.packing);
    assert.equal(pulse(),undefined);
});

test("idle hand follows the current action only during the first three shifts",()=>{
    for (const day of [1,2,3,7]) {
        const s = new Shift({day,recipes});
        const target = seconds => s.progression.guide(s,seconds)[1];
        assert.equal(target(2.99),day===1 ? "#board" : undefined);
        assert.equal(target(3),day<=3 ? "#board" : undefined);
        s.queue[0].orders.forEach((_,slot)=>s.serve(slot));
        assert.equal(target(2.99),day===1 ? '[data-task="pack"]' : undefined);
        assert.equal(target(3),day===3 ? "#potato" : day<=2 ? '[data-task="pack"]' : undefined);
        s.close();
        assert.deepEqual(s.progression.guide(s,9),[]);
    }
});
