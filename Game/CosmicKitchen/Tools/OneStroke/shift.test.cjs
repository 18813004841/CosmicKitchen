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
    assert.deepEqual(day.queue.map(g => g.face), [1, 2, 3]);
});

test("waiting customers lose patience concurrently and replacements wait only after arrival", () => {
    const day = shift();
    day.serve(0);
    day.tick(25.75);
    assert.deepEqual(day.queue.map(g => g.remaining), [0.25, 11.25, 23.25]);
    const events = day.tick(12);
    assert.deepEqual(events.map(e => e.guest.id), [1, 2]);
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
    assert.deepEqual(types(day.tick(2)), ["leave"]);
    assert.equal(day.queue[0].id, 2);
    assert.equal(day.queue[0].remaining, 16.5);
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
    const before = day.lost;
    assert.deepEqual(types(day.tick(5)), ["end"]);
    assert.equal(day.lost, before);
    assert.equal(day.earned, 0);
    assert.equal(day.ended, true);
    assert.equal(day.seconds, 0);
    assert.deepEqual(day.queue, []);
    assert.deepEqual(day.serve(0), []);
    assert.deepEqual(day.assist(), []);
    assert.deepEqual(day.tick(1), []);
});

test("a frame hitch and 120 seconds at 60 fps produce the same sequence", () => {
    const crew = { skill: "安抚", value: 50 };
    const slow = shift(crew), fast = shift(crew);
    const events = [];
    for (let frame = 0; frame < 7200; frame++) events.push(...fast.tick(1 / 60));
    const timeline = list => list.map(e => [e.type, e.guest?.id]);
    assert.deepEqual(timeline(events), timeline(slow.tick(120)));
    assert.equal(fast.ended, true);
});
