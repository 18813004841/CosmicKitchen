const assert = require("node:assert/strict");
const test = require("node:test");
const Shift = require("./shift.js");

const recipes = [17, 25, 29, 30, 33].map(price => ({ price }));
const shift = (...crew) => new Shift({ recipes, crew, rng: () => 0 });
const types = events => events.map(e => e.type);

test("only a complete order pays, once, using the best promotion", () => {
    const day = shift({ skill: "宣传", value: 10 }, { skill: "宣传", value: 15 });
    assert.deepEqual(day.queue.map(g => g.orders), [[0, 1], [2], [3, 4, 1]]);
    assert.deepEqual(types(day.serve(1)), ["dish"]);
    assert.deepEqual(day.serve(1), []);
    assert.deepEqual(day.serve(2), []);
    assert.equal(day.balance, 300);
    assert.deepEqual(types(day.serve(0)), ["dish", "paid"]);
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
    const day = new Shift({ recipes, crew: [{ skill: "宣传", value: 15 }], balance: 3, rng: () => 0 });
    day.serve(0);
    assert.deepEqual(day.tick(37).map(e => e.fee), [3, 0]);
    assert.equal(day.lost, 2);
    assert.equal(day.balance, 0);
    assert.equal(day.netEarned, -3);
    day.serve(0);
    day.serve(1);
    day.serve(2);
    assert.equal(day.earned, 101);
    assert.equal(day.balance, 101);
    assert.equal(day.netEarned, 98);
    // First replacement is a promoted 20-coin salad, due at 26 + 28 seconds.
    assert.equal(day.tick(17)[0].fee, 4);
    day.tick(120);
    assert.equal(day.balance, 3 + day.netEarned);
    const next = new Shift({ recipes, balance: day.balance });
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
    const events = day.assist();
    assert.equal(events[0].slot, 1);
    assert.deepEqual(types(events), ["dish", "paid"]);
    assert.equal(day.assistLeft, 15);
    day.tick(14.5);
    assert.deepEqual(day.assist(), []);
    day.tick(0.5);
    assert.deepEqual(types(day.assist()), ["dish", "paid"]);
    assert.equal(day.served, 2);
});

test("closing cancels incomplete orders and takes priority over simultaneous expirations", () => {
    const day = new Shift({ recipes, crew: [{ skill: "助攻", value: 30 }], rng: () => 0.99 });
    day.tick(119);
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

test("a frame hitch and 120 seconds at 60 fps produce the same sequence", () => {
    const crew = { skill: "安抚", value: 50 };
    const slow = shift(crew), fast = shift(crew);
    const events = [];
    for (let frame = 0; frame < 7200; frame++) events.push(...fast.tick(1 / 60));
    const timeline = list => list.map(e => [e.type, e.guest?.id]);
    assert.deepEqual(timeline(events), timeline(slow.tick(120)));
    assert.equal(fast.netEarned, slow.netEarned);
    assert.equal(fast.balance, slow.balance);
    assert.equal(fast.ended, true);
});

test("large boards are single deals, gated by day, time, performance and recovery", () => {
    const menu = ["ETL","LBF","CTF","BEN","ETP"].map(parts => ({parts,price:1}));
    for (const day of [1,2,3,6,7,14,15,100]) {
        const s = new Shift({day, recipes:menu});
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
        assert.equal(deal(59,6),day >= 7 ? 5 : normal);
        assert.ok(s.prioritize(s.queue[1]) || day < 3);
        assert.equal(deal(59,6),normal);
        assert.equal(deal(30,9),normal);
        assert.equal(deal(29,10), day >= 15 ? 6 : normal);
        for (let i=11; i<35; i++) assert.equal(deal(40-i,i),normal);
    }
    const slow = new Shift({day:15,recipes:menu});
    slow.seconds = 14;
    slow.served = 8;
    assert.equal(slow.dealBoard().size,4);
    const struggling = new Shift({day:15,recipes:menu});
    struggling.served = 7;
    struggling.seconds = 55;
    assert.equal(struggling.dealBoard().size,5);
    struggling.lost++;
    struggling.served += 6;
    struggling.seconds = 25;
    assert.equal(struggling.dealBoard().size,4);
});

test("all three dishes have orthogonal paths on every grid size", () => {
    const menu = ["ETL","LBF","CTF","BEN","ETP"].map(parts => ({parts,price:1}));
    const game = new Shift({ recipes:menu });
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

test("switching tables keeps partial dishes and serves one soda with the VIP", () => {
    const s = new Shift({day:5, equipment:[0,1], recipes, rng:()=>.99});
    const [first, vip, slow] = s.queue;
    assert.ok(vip.vip && slow.regular);
    s.serve(0);
    assert.ok(s.brew() && !s.brew());
    s.tick(5);
    assert.ok(s.ready && s.prioritize(vip));
    const due = s.quote(vip);
    assert.equal(due, 87 + 34);
    s.serve(0);
    assert.equal(s.earned, due);
    assert.equal(s.ready, false);
    assert.equal(s.queue[0], first);
    assert.deepEqual(first.done, [true,false]);
});

test("shared gesture pays a pair bonus and pauses patience only during fever", () => {
    const s = new Shift({day:2, recipes});
    const drag = {};
    s.energy = 70;
    s.serve(0,drag);
    assert.equal(s.earned,0);
    s.serve(1,drag);
    assert.equal(s.earned,106);
    assert.equal(s.fever,10);
    s.tick(11);
    assert.equal(s.queue[0].remaining,36);
    assert.equal(s.fever,0);
});

test("automatic soda restarts after checkout and assistants cannot build heat", () => {
    const s = new Shift({day:12, equipment:[0,4], recipes, crew:[{skill:"助攻",value:2}]});
    s.tick(3);
    s.assist();
    assert.equal(s.energy,0);
    s.serve(1);
    assert.equal(s.brewing,3);
    assert.equal(s.ready,false);
});

test("equipment is purchased, not unlocked by elapsed days", () => {
    const s = new Shift({day:30, recipes, rng:()=>.99});
    assert.equal(s.brew(),false);
    assert.notEqual(s.festival,3);
    const upgraded = new Shift({day:3, recipes, rng:()=>0, equipment:[0,5,0,1,0,3]});
    upgraded.tick(6);
    assert.equal(upgraded.cups,2);
    assert.ok(upgraded.wild(3)>=0);
    upgraded.energy=99;
    upgraded.serve(0);
    assert.equal(upgraded.fever,13);
    assert.equal(upgraded.quote(upgraded.queue[0]),Math.floor((42+15)*2.5));
});

test("robot serves a single waiting order without touching the active recipe", () => {
    const s = new Shift({day:2, recipes, equipment:[0,0,0,0,0,0,3]});
    const [a,b]=s.queue;
    s.serve(0);
    const events=s.tick(20);
    assert.equal(events[0].guest,b);
    assert.equal(s.queue[0],a);
    assert.deepEqual(a.done,[true,false]);
    assert.equal(s.earned,29);
    assert.equal(s.served,1);
});
