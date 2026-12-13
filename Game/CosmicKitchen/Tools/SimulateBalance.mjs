import { existsSync, readFileSync } from "node:fs";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

// The tower uses the same fixed-step simulation for balance checks and play.
if (!existsSync(new URL("../Assets/Configs/Resources/RestaurantConfig/DiningAreas.json", import.meta.url))) {
    const check = fileURLToPath(new URL("./TestOrbit.ps1", import.meta.url));
    const result = spawnSync("pwsh", ["-NoProfile", "-File", check], { stdio: "inherit" });
    if (result.error) throw result.error;
    process.exit(result.status ?? 1);
}

const config = name => JSON.parse(readFileSync(new URL(
    `../Assets/Configs/Resources/RestaurantConfig/${name}.json`, import.meta.url), "utf8"));
const economy = config("Economy");
const dishes = config("Menu").rows;
const ingredients = new Map(config("Ingredients").rows.map(item => [item.id, item]));
const tables = config("DiningAreas").rows.sort((left, right) => left.unlockPrice - right.unlockPrice);
const counter = config("Restaurant").counter;
const characters = config("Characters");
const waiter = characters.rows.find(row => row.id === characters.defaultWaiterId);
const chef = characters.rows.find(row => row.id === characters.defaultChefId);
const startingCoins = config("Coins").initialAmount;
const hours = Number(process.argv[2] ?? 24);
const runs = Number(process.argv[3] ?? 8);
const daySeconds = 1440 / economy.gameMinutesPerSecond;
const profiles = [
    { name: "regular", shoppingSeconds: 26, manualShare: .25, upgradesSeconds: 35 },
    { name: "frequent", shoppingSeconds: 12, manualShare: .65, upgradesSeconds: 20 }
];

const cost = dish => dish.ingredients.reduce((sum, item) =>
    sum + ingredients.get(item.ingredientId).salePrice * item.quantity, 0);
for (const dish of dishes) {
    dish.margin = dish.salePrice - cost(dish);
    if (dish.margin <= 0)
        throw new Error(`Unprofitable dish ${dish.id}`);
}

function waiterLeg(slot, table, offset) {
    const pickupX = counter.position.x + counter.size.x * ((slot + .5) / 8 - .5);
    const pickupY = counter.position.y - counter.size.y * .5 - 46;
    const side = offset.x < 0 || (offset.x === 0 && offset.y < 0) ? -1 : 1;
    const aisleX = table.position.x + 161 * side;
    return (Math.abs(pickupX - aisleX) + Math.abs(pickupY - (table.position.y + 72)) + 42)
        / (100 * waiter.walkSpeed);
}

function simulate(profile, seed) {
    let coins = startingCoins, level = 1, experience = 0, tableCount = 1;
    let served = 0, failed = 0, payroll = 0, wageRemainder = 0, revenue = 0, lane = 0;
    let nextPayroll = daySeconds, lastManual = null, menu = [dishes[0]];
    const unlocked = new Set([dishes[0].id]), stock = new Map();
    const visits = [], waiters = [{ slot: 1, free: 0 }], chefs = [];
    const milestones = {};
    const random = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 2 ** 32);
    const available = id => stock.get(id) ?? 0;
    const unlockedIngredients = dish => dish.ingredients.every(item => unlocked.has(ingredients.get(item.ingredientId).unlockDishId));
    const record = (name, now) => { milestones[name] ??= now / 3600; };

    for (const item of dishes[0].ingredients)
        stock.set(item.ingredientId, item.quantity);

    function topUp(dish, servings) {
        const needed = dish.ingredients.map(item => ({
            id: item.ingredientId, quantity: Math.max(0, item.quantity * servings - available(item.ingredientId))
        }));
        const total = needed.reduce((sum, item) => sum + item.quantity * ingredients.get(item.id).salePrice, 0);
        if (coins < total) return false;
        coins -= total;
        for (const item of needed)
            stock.set(item.id, available(item.id) + item.quantity);
        return true;
    }

    function beginCooking(visit, now, manual) {
        if (!visit.dish.ingredients.every(item => available(item.ingredientId) >= item.quantity))
            return false;
        for (const item of visit.dish.ingredients)
            stock.set(item.ingredientId, available(item.ingredientId) - item.quantity);
        visit.stage = "cooking";
        visit.ready = now + visit.dish.cookSeconds * (manual ? .5 / (1 + .08 * (level - 1)) : 1) + .5;
        return true;
    }

    for (let now = 0; now < hours * 3600; now++) {
        if (now >= nextPayroll) {
            const accumulated = wageRemainder + waiters.length * economy.waiterDailyWage + chefs.length * economy.chefDailyWage;
            const due = Math.floor(accumulated);
            wageRemainder = accumulated - due;
            const wage = Math.min(coins, due);
            coins -= wage;
            payroll += wage;
            nextPayroll += daySeconds;
        }

        if (now % profile.upgradesSeconds === 0) {
            if (chefs.length === 0 && coins >= 100) {
                coins -= 100;
                chefs.push({ slot: 1, job: null });
                record("first chef", now);
            }
            const buffer = Math.max(15, cost(menu[0]) * 5);
            const afford = amount => coins >= amount + buffer;
            const addTable = () => {
                if (tableCount < tables.length && level >= tables[tableCount].requiredLevel &&
                    afford(tables[tableCount].unlockPrice)) {
                    coins -= tables[tableCount++].unlockPrice;
                    if (tableCount === tables.length) record("all areas", now);
                }
            };
            if (tableCount < 2 || (tableCount < 5 && level >= 4)) addTable();
            const targetWorkers = Math.min(4, 1 + Math.floor((level + 1) / 3));
            if (waiters.length < targetWorkers && afford(waiter.hirePrice)) {
                coins -= waiter.hirePrice;
                waiters.push({ slot: 1 + 2 * waiters.length, free: 0 });
            }
            if (chefs.length > 0 && chefs.length < targetWorkers && afford(chef.hirePrice)) {
                coins -= chef.hirePrice;
                chefs.push({ slot: 1 + 2 * chefs.length, job: null });
            }
            const newDish = dishes.find(dish => !unlocked.has(dish.id) && dish.requiredLevel <= level && afford(dish.unlockPrice));
            if (newDish) {
                coins -= newDish.unlockPrice;
                unlocked.add(newDish.id);
                if (newDish.category === "Premium") record("first premium", now);
                if (newDish.category === "Specialty") record("first specialty", now);
                if (unlocked.size === dishes.length) record("all recipes", now);
            } else if (level >= 6) {
                addTable();
            }
            const candidates = dishes.filter(dish => unlocked.has(dish.id) && unlockedIngredients(dish)
                && (coins >= cost(dish) || !servingImpossible(dish)))
                .sort((left, right) => right.margin - left.margin);
            menu = candidates.length === 0 ? [dishes[0]] : candidates.slice(0, coins > cost(candidates[0]) * 15 ? 3 : 1);
        }

        if (now % profile.shoppingSeconds === 0) {
            for (const visit of visits)
                if (visit.stage === "queued") topUp(visit.dish, 1);
            for (const dish of menu) {
                if (!topUp(dish, 4)) topUp(dish, 1);
            }
            const starter = dishes[0];
            if (servingImpossible(starter) && coins < cost(starter)) {
                for (const item of starter.ingredients)
                    stock.set(item.ingredientId, Math.max(available(item.ingredientId), item.quantity));
            }
        }

        for (let index = visits.length - 1; index >= 0; index--) {
            const visit = visits[index];
            if (visit.stage === "leaving" && now >= visit.release) {
                visits.splice(index, 1);
                continue;
            }
            if (visit.stage === "arriving" && now >= visit.seated) {
                visit.stage = "wants";
                visit.deadline = now + 85;
            }
            if (visit.stage === "ordering" && now >= visit.ordered) {
                visit.stage = "queued";
                visit.claim = now + 6;
                visit.deadline = now + 85 + 2 * visit.dish.cookSeconds;
            }
            if (visit.stage === "delivering" && now >= visit.delivered && visit.delivered <= visit.deadline) {
                visit.stage = "leaving";
                visit.release = now + 8;
                coins += visit.dish.salePrice;
                revenue += visit.dish.salePrice;
                served++;
                record("first sale", now);
                experience += visit.dish.experience;
                let required = () => economy.levelExperience[Math.min(level - 1, economy.levelExperience.length - 1)];
                while (experience >= required()) {
                    experience -= required();
                    level++;
                    if ([5, 9, 12, 13].includes(level)) record(`level ${level}`, now);
                }
            } else if (visit.stage !== "leaving" && now >= visit.deadline) {
                failed++;
                coins = Math.max(0, coins - Math.min(economy.maxTimeoutPenalty,
                    Math.ceil(visit.dish.salePrice * economy.timeoutPenaltyPercent / 100)));
                visit.stage = "leaving";
                visit.release = now + 1;
            } else if (visit.stage === "cooking" && now >= visit.ready) {
                visit.stage = "ready";
            }
        }

        if (!lastManual || !["cooking", "ready"].includes(lastManual.stage)) {
            const candidate = visits.find(visit => visit.stage === "queued" && now < visit.claim);
            if (candidate && random() < profile.manualShare / 6 && beginCooking(candidate, now, true)) {
                lastManual = candidate;
                candidate.slot = 2;
            }
        }
        for (const cook of chefs) {
            if (cook.job && ["cooking", "ready"].includes(cook.job.stage)) continue;
            cook.job = visits.find(visit => visit.stage === "queued" && now >= visit.claim && beginCooking(visit, now, false));
            if (cook.job) cook.job.slot = cook.slot;
        }
        for (const server of waiters) {
            if (server.free > now) continue;
            const ready = visits.find(visit => visit.stage === "ready");
            const next = ready ?? visits.find(visit => visit.stage === "wants");
            if (!next) continue;
            const leg = waiterLeg(ready ? next.slot : server.slot, next.table, next.offset);
            if (ready) {
                const exchange = Math.abs(next.slot - server.slot) * counter.size.x / 8 / (100 * waiter.walkSpeed);
                next.stage = "delivering";
                next.delivered = now + exchange + leg + .5;
                server.free = next.delivered + leg + exchange;
            } else {
                next.stage = "ordering";
                next.ordered = now + leg + 1.6;
                server.free = next.ordered + leg;
            }
        }

        if (now % 2 === 0) {
            const prosperity = Math.min(100, 5 * menu.length + 5 * new Set(menu.map(dish => dish.category)).size
                + tableCount + 4 + 8 * (waiters.length + chefs.length));
            const demand = .065 + .095 * prosperity / 100 + .03 * (tableCount - 1) / (tables.length - 1);
            const chance = Math.min(demand, .09 + .027 * Math.min(waiters.length, Math.max(1, chefs.length)));
            if (random() < chance && visits.length < tableCount * 4) {
                const open = [];
                for (const table of tables.slice(0, tableCount))
                    table.chairOffsets.forEach((offset, index) => {
                        if (!visits.some(visit => visit.table.id === table.id && visit.index === index))
                            open.push({ table, offset, index });
                    });
                const seat = open[Math.floor(random() * open.length)];
                if (seat) {
                    let choice = random() * menu.reduce((sum, dish) => sum + dish.orderChance, 0);
                    const dish = menu.find(item => (choice -= item.orderChance) < 0) ?? menu[0];
                    const destination = seat.table.position;
                    const travel = (Math.abs(1530 - destination.y) + Math.abs(destination.x - 57) +
                        (lane++ % 3) * 24) / 150 + .6;
                    visits.push({ ...seat, dish, stage: "arriving", seated: now + travel, deadline: Infinity });
                }
            }
        }
    }

    function servingImpossible(dish) {
        return !dish.ingredients.every(item => available(item.ingredientId) >= item.quantity);
    }

    return { level, recipes: unlocked.size, areas: tableCount, served, failed, coins, payroll, revenue, milestones };
}

const median = values => {
    const sorted = values.slice().sort((a, b) => a - b);
    return +(sorted[Math.floor(sorted.length / 2)] ?? 0).toFixed(2);
};
for (const profile of profiles) {
    const results = Array.from({ length: runs }, (_, i) => simulate(profile, 1729 + i * 977));
    const summary = Object.fromEntries(Object.keys(results[0]).filter(key => key !== "milestones")
        .map(key => [key, median(results.map(result => result[key]))]));
    const stamps = [...new Set(results.flatMap(result => Object.keys(result.milestones)))];
    summary.milestonesHours = Object.fromEntries(stamps.map(key => {
        const times = results.map(result => result.milestones[key]).filter(time => time !== undefined);
        return [key, { median: median(times), reached: times.length }];
    }));
    console.log(JSON.stringify({ profile: profile.name, hours, runs, ...summary }, null, 2));
}
