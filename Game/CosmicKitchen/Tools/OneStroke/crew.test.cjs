const assert = require("node:assert/strict");
const test = require("node:test");
const Crew = require("./crew.js");
const Shift = require("./shift.js");
const rules = require("../../Assets/Configs/Resources/RestaurantConfig/Expedition.json");

test("ten draws charge only a complete batch and award repeats within the batch", () => {
    const crew = new Crew();
    crew.balance=10*Crew.drawCost-1;
    assert.equal(crew.drawTen(),null);
    assert.equal(crew.balance,10*Crew.drawCost-1);
    crew.balance++;
    const cards=crew.drawTen(()=>.99);
    assert.equal(cards.length,10);
    assert.equal(crew.balance,0);
    assert.equal(cards[0].duplicate,false);
    assert.equal(cards[0].hero.points,9);
    assert.ok(cards.slice(1).every(c=>c.duplicate));
    for(const hero of crew.heroes) hero.grade=Crew.grades.length-1;
    crew.balance=10*Crew.drawCost;
    assert.equal(crew.drawTen(),null);
    assert.equal(crew.balance,10*Crew.drawCost);
});

test("each new hero starts at ordinary, repeats give one personal point without promoting", () => {
    const crew = new Crew();
    assert.equal(crew.collection.size, 3);
    assert.equal(new Set(crew.heroes.map(h => h.name)).size, crew.heroes.length);
    assert.equal(Crew.drawCost, rules.dayDrawPrice);
    crew.balance = Crew.drawCost - 1;
    assert.equal(crew.draw(), null);
    assert.equal(crew.balance, Crew.drawCost - 1);
    crew.balance = Crew.drawCost * 12;
    const { hero, duplicate } = crew.draw(() => 0.99);
    assert.equal(duplicate, false);
    assert.equal(hero.points, 0);
    for (let i = 0; i < 11; i++) {
        const repeat = crew.draw(() => 0.99);
        assert.equal(repeat.hero, hero);
        assert.equal(repeat.duplicate, true);
    }
    assert.equal(crew.collection.size, 4);
    assert.equal(hero.points, 11);
    assert.ok(crew.heroes.every(h => h.grade === 0 && (h === hero || !h.points)));
    assert.equal(crew.draw(), null);
    assert.equal(crew.balance, 0);
});

test("upgrades require ownership, points and funds, consume only ten and affect the next shift", () => {
    const crew = new Crew();
    const hero = crew.team[1], unowned = crew.heroes[3];
    const day = () => new Shift({ recipes:[17,25,29,30,33].map(price => ({price})), crew:crew.team });
    const cooldown = day().assistCooldown;
    crew.balance = 3000;
    unowned.points = 10;
    assert.equal(crew.upgrade(unowned), false);
    hero.points = 9;
    assert.equal(crew.upgrade(hero), false);
    assert.equal(crew.balance, 3000);
    hero.points = 13;
    crew.balance--;
    assert.equal(crew.upgrade(hero), false);
    assert.equal(hero.points, 13);
    crew.balance++;
    assert.equal(crew.upgrade(hero), true);
    assert.equal(crew.balance, 0);
    assert.equal(hero.grade, 1);
    assert.equal(hero.points, 3);
    assert.ok(day().assistCooldown < cooldown);
    crew.balance = Crew.drawCost;
    assert.equal(crew.draw(() => 0.25).hero, hero);
    assert.equal(hero.points, 4);
    assert.equal(hero.grade, 1);
});

test("each tier has its own cost, maxed heroes leave the pool and a full roster cannot be charged", () => {
    const crew = new Crew();
    assert.deepEqual(Crew.grades, rules.qualityNames);
    crew.balance = 500000;
    for (const hero of crew.heroes) {
        if (!crew.collection.has(hero)) assert.equal(crew.draw(() => 0).hero, hero);
        hero.points = 410;
        for (const cost of rules.dayUpgradeCoins) {
            assert.equal(hero.requiredShards, [10,30,90,270][hero.grade]);
            const before = crew.balance;
            assert.equal(crew.upgrade(hero), true);
            assert.equal(crew.balance, before - cost);
        }
        assert.equal(Crew.grades[hero.grade], "SSSR");
        assert.ok(!crew.pool.includes(hero));
        assert.equal(crew.upgrade(hero), false);
        assert.equal(hero.points, 10);
    }
    const before = crew.balance;
    assert.equal(crew.draw(), null);
    assert.equal(crew.balance, before);
});
