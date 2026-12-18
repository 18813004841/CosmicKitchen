class Shift {
    static penaltyPercent = 20;

    constructor({ day = 1, recipes, crew = [], balance = 300, rng = Math.random, visitorRoll = Math.random }) {
        this.recipes = recipes;
        this.rng = rng;
        this.balance = balance;
        this.seconds = 120;
        this.day = day;
        this.fiveAt = -1;
        this.sixDealt = false;
        const count = 1 + Math.floor(visitorRoll()*3), span = 120/count;
        this.visitTimes = Array.from({length:count}, (_,i)=>span*i+13+visitorRoll()*(span-25));
        this.visits = 0;
        this.thief = null;
        this.filled = false;
        this.cancelHold();
        this.fries = 0;
        this.fryerPortions = 0;
        this.fryTime = -1;
        this.sales = [];
        this.cash = [];
        this.counter = null;
        this.promotionEarned = this.earned = this.served = this.lost = this.penalty = 0;
        this.ended = false;
        this.nextId = 1;

        const values = skill => crew.filter(hero => hero.skill === skill).map(hero => hero.value);
        this.soothe = Math.max(0, ...values("安抚"));
        this.promo = Math.max(0, ...values("宣传"));
        this.assistCooldown = Math.min(...values("助攻"));
        this.assistLeft = this.assistCooldown === Infinity ? Infinity : 0;
        this.queue = [
            this.guest(0, [0, 1], 26),
            this.guest(1, [2], 37),
            this.guest(2, [3, 4, 1], 49)
        ];
    }

    // The fryer belongs to the shift. A served portion belongs to one guest.
    static cutTime = 2;
    static readyTime = Shift.cutTime + 6;
    static capacity = 5;
    static batchSize = 3;
    startFrying() {
        if (this.ended || this.fryTime >= 0) return false;
        this.fryerPortions = Shift.batchSize;
        this.fryTime = 0;
        return true;
    }
    takeFries() {
        if (this.ended || this.fryTime < Shift.readyTime || this.fries >= Shift.capacity) return false;
        this.fries++;
        this.fryerPortions--;
        if (!this.fryerPortions) this.fryTime = -1;
        return true;
    }
    serveFries() {
        const guest = this.queue[0];
        if (this.ended || !this.fries || !guest?.fries || guest.gotFries) return false;
        guest.gotFries = true;
        this.fries--;
        return true;
    }

    cancelHold() {
        this.task = null;
        this.progress = 0;
    }

    hold(task, dt, events = []) {
        const c = this.counter, guest = this.queue[0];
        if (this.ended || !Number.isFinite(dt) || dt < 0) return false;
        if (task === "pour") {
            if (this.filled) return false;
        } else if (task !== "pack" || !c || (guest.drink && !this.filled) ||
                   (guest.fries && !guest.gotFries)) return false;
        if (this.task !== task) { this.cancelHold(); this.task = task; }
        const duration = task === "pack" ? 1.6 : this.day >= 7 ? .55 : .75;
        this.progress += dt / duration;
        if (this.progress < .99999) return false;
        this.cancelHold();
        if (task === "pour") {
            this.filled = true;
        } else {
            if (guest.drink) this.filled = false;
            const sale={food:guest.basePrice,promo:guest.price-guest.basePrice};
            for(const piece of Shift.change(c.price)) {
                this.cash.push(piece);
                this.sales.push(sale);
            }
            this.served++;
            this.counter = null;
            events.push({type:"paid",guest,payment:c.price});
            this.replace(guest);
        }
        return true;
    }

    static change(amount) {
        const pieces = [];
        for (const value of [100,10,5,1]) {
            while (amount >= value) { pieces.push(value); amount -= value; }
        }
        return pieces;
    }

    dismissThief() {
        if (!this.thief || this.thief.fleeing || this.ended) return false;
        this.thief.fleeing = true;
        return true;
    }

    moveThief(dt, landedX) {
        if (this.ended || dt <= 0) return null;
        const now = 120 - this.seconds;
        while (this.visits < this.visitTimes.length && now >= this.visitTimes[this.visits]) {
            this.thief = {x:this.visits%2 ? 760 : -40, fleeing:false};
            this.visits++;
        }
        const thief = this.thief;
        if (!thief) return null;
        const age = now - this.visitTimes[this.visits-1];
        if (age >= 6) thief.fleeing = true;
        let target = -1, best = 0, goal = this.visits%2 ? 760 : -40;
        if (thief.fleeing) goal = thief.x < 360 ? -48 : 768;
        else for (let i=0; i<this.cash.length; i++) {
            if (this.cash[i] <= best) continue;
            const x = landedX(i);
            if (x < 0) continue;
            best = this.cash[i];
            target = i;
            goal = x;
        }
        const distance = goal - thief.x;
        if (distance) thief.left = distance < 0;
        const travel = Math.min(dt, age) * (thief.fleeing ? 530 : 146);
        thief.x += Math.sign(distance) * Math.min(Math.abs(distance),travel);
        if (Math.abs(thief.x-goal) > .1) return null;
        if (target < 0) this.thief = null;
        else if (age >= 1.8) {
            this.cash[target] = 0;
            thief.fleeing = true;
            return {target,value:best};
        }
        return null;
    }

    pickCoin(i) {
        if (!Number.isInteger(i) || !this.cash[i]) return [];
        const value = this.cash[i];
        this.cash[i] = 0;
        this.balance += value;
        this.earned += value;
        const sale=this.sales[i], food=Math.min(value,sale.food);
        const promo=Math.min(value-food,sale.promo);
        sale.food-=food;
        sale.promo-=promo;
        this.promotionEarned+=promo;
        return [{type:"pickup",value,i}];
    }

    close(events) {
        this.cash.length=this.sales.length=0;
        this.ended = true;
        this.thief = null;
        this.fries = 0;
        this.fryerPortions = 0;
        this.fryTime = -1;
        this.filled = false;
        this.cancelHold();
        this.counter = null;
        this.queue.length = 0;
        events.push({type:"end"});
    }

    prioritize(guest) {
        const index = this.queue.indexOf(guest);
        if (this.counter || !this.seconds || this.day < 3 || index < 1) return false;
        this.queue.unshift(...this.queue.splice(index, 1));
        return true;
    }

    quote(guest) {
        if (this.counter && guest===this.queue[0]) return this.counter.price;
        const drink = guest.drink && this.day >= 4 ? Math.round(guest.basePrice / 5) : 0;
        return Math.floor((guest.price + guest.tip + drink));
    }

    get netEarned() { return this.earned - this.penalty; }

    // Same one-off challenges as DayService. A swap spends a deal, not a completed ticket.
    dealBoard() {
        const {day, seconds, served, lost} = this;
        const orders = this.queue[0].orders.map(id => this.recipes[id].parts);
        const needed = orders.reduce((sum, parts) => sum + parts.length, 0);
        let size = needed > 9 || (day >= 3 && seconds <= 75 && served >= 3) ? 4 : 3;
        if (day >= 7 && seconds <= 60 && seconds >= 15 && served - lost >= 6) {
            if (this.fiveAt < 0) {
                size = 5;
                this.fiveAt = served;
                this.lostAtFive = lost;
            } else if (day >= 15 && seconds <= 30 && !this.sixDealt &&
                       served >= this.fiveAt + 4 && lost === this.lostAtFive) {
                size = 6;
                this.sixDealt = true;
            }
        }
        return this.fillBoard(size, orders, needed);
    }

    fillBoard(size, orders, needed) {
        const day = this.day;
        if (day === 1 && size === 3 && this.queue[0].id === 1) return { size, cells: [..."BNEBLTFCP"] };

        const random = count => Math.floor(this.rng() * count);
        const pantry = [...new Set(this.recipes.flatMap(recipe => [...recipe.parts]))];
        const cells = Array.from({length:size * size}, () => pantry[random(pantry.length)]);
        // Separate segments of a randomly oriented snake guarantee a route for every dish.
        const transpose = random(2), flip = random(2);
        let offset = random(cells.length - needed + 1);
        const bridge = day >= 2 && orders.length === 2 && [...orders[0]].find(k => orders[1].includes(k));
        for (const [slot, parts] of orders.entries()) {
            const keys = [...parts];
            if (bridge) {
                keys.splice(keys.indexOf(bridge), 1);
                if (!slot) keys.push(bridge);
            }
            while (keys.length) {
                const row = Math.floor(offset / size);
                const col = (row % 2 === flip) ? offset % size : size - 1 - offset % size;
                cells[transpose ? col * size + row : row * size + col] = keys.splice(random(keys.length - (bridge && !slot && keys.length > 1 ? 1 : 0)), 1)[0];
                offset++;
            }
        }
        return { size, cells };
    }

    guest(face, orders, patience) {
        const vip = this.day >= 5 && this.nextId % 6 === 2;
        const regular = this.day >= 3 && this.nextId % 6 === 3;
        patience += (vip ? -12 : regular ? 20 : 0);
        const total = (vip ? 3 : 1) * orders.reduce((sum, i) => sum + this.recipes[i].price, 0);
        return {
            fries: this.nextId === 1 || this.nextId % 3 === 0, gotFries: false,
            drink: this.nextId === 1 || (this.nextId > 2 && (face + this.nextId + this.day) % 2 === 0),
            id: this.nextId++, face, vip, regular, tip: 0, orders, done: orders.map(() => false),
            remaining: patience, patience, soothed: false,
            basePrice: total, price: Math.round(total * (100 + this.promo) / 100)
        };
    }

    replace(guest) {
        const faces = [0, 1, 2, 3, 4].filter(face => !this.queue.some(g => g.face === face));
        const face = faces[Math.floor(this.rng() * faces.length)];
        const menu = this.recipes.map((_, i) => i);
        const count = 1 + Math.floor(this.rng() * 3);
        const orders = [];
        while (orders.length < count) {
            orders.push(menu.splice(Math.floor(this.rng() * menu.length), 1)[0]);
        }
        const patience = 24 + 4 * count + Math.floor(this.rng() * 9);
        this.queue.splice(this.queue.indexOf(guest), 1);
        this.queue.push(this.guest(face, orders, patience));
    }

    tick(deltaSeconds) {
        const events = [];
        // Advance to one deadline at a time so new arrivals only wait from their arrival.
        const epsilon = 1e-8;
        while (!this.ended && this.seconds > 0 && deltaSeconds > 0) {
            const waiting = this.counter ? this.queue.slice(1) : this.queue;
            const step = Math.min(deltaSeconds, this.seconds, Math.min(...waiting.map(g=>g.remaining)));
            deltaSeconds -= step;
            if (this.fryTime >= 0) this.fryTime = Math.min(Shift.readyTime, this.fryTime + step);
            this.seconds -= step;
            this.assistLeft = this.assistLeft <= step + epsilon ? 0 : this.assistLeft - step;
            for (const guest of waiting) guest.remaining -= step;

            // Closing takes precedence over patience expiring on the same frame.
            if (this.seconds <= epsilon) {
                this.seconds = 0;
                this.close(events);
                break;
            }
            for (const guest of this.queue.filter(g => g.remaining <= epsilon)) {
                if (this.soothe && !guest.soothed) {
                    guest.soothed = true;
                    guest.remaining = guest.patience * this.soothe / 100;
                    events.push({ type: "soothe", guest });
                } else {
                    // As in DayService, charge each full ticket at departure, never going into debt.
                    const fee = Math.min(this.balance, Math.round(guest.price * Shift.penaltyPercent / 100));
                    this.balance -= fee;
                    this.penalty += fee;
                    this.lost++;
                    this.replace(guest);
                    events.push({ type: "leave", guest, fee });
                }
            }
        }
        return events;
    }

    serve(slot, gesture = {}, automatic = false) {
        const guest = this.queue[0];
        if (!this.seconds || !Number.isInteger(slot) || guest.done[slot] !== false) return [];
        guest.done[slot] = true;
        if (!automatic && this.day >= 2) {
            if (gesture.owner !== guest) Object.assign(gesture, {owner:guest, count:0, value:0});
            gesture.value += this.recipes[guest.orders[slot]].price;
            const count = ++gesture.count;
            if (count >= 2) guest.tip = Math.round(gesture.value * (count === 3 ? .6 : .25));
        }
        const events = [{ type: "dish", guest, slot }];
        if (guest.done.every(Boolean)) {
            this.counter = {price:this.quote(guest),pack:false};
            events.push({type:"counter",guest});
        }
        return events;
    }

    assist() {
        if (!this.seconds || this.counter || this.assistLeft > 0) return [];
        this.assistLeft = this.assistCooldown;
        return this.serve(this.queue[0].done.indexOf(false), {}, true);
    }
}

if (typeof module !== "undefined") module.exports = Shift;
