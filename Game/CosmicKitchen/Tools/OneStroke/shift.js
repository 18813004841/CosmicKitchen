class Shift {
    static penaltyPercent = 20;

    constructor({ equipment = [], day = 1, recipes, crew = [], balance = 300, rng = Math.random }) {
        this.recipes = recipes;
        this.rng = rng;
        this.balance = balance;
        this.seconds = 120;
        this.day = day;
        this.gear = Array.from({length:8},(_,i)=>equipment[i] || 0);
        this.robot = this.gear[6] ? 35 - this.gear[6]*5 : Infinity;
        this.cups = this.drinks = this.hints = this.misses = this.diagonalAttempts = 0;
        this.fiveAt = -1;
        this.sixDealt = false;
        this.festival = day < 3 ? 0 : 1 + Math.floor(rng() * (this.gear[1] ? 3 : 2));
        this.energy = this.fever = this.brewing = 0;
        if (this.automatic) this.brew();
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

    get automatic() { return this.gear[1] >= 4; }
    get ready() { return this.cups > 0; }
    get capacity() { return this.gear[1] >= 3 ? 2 : 1; }
    get duration() { return this.gear[5] >= 2 ? 13 : 10; }
    get multiplier() { return this.gear[5] >= 3 ? 2.5 : 2; }
    get unlimited() { return this.gear[4] >= 4 || (this.fever && this.gear[5] >= 5); }
    wild(size) {
        const id = this.queue[0].id;
        return (this.gear[3] && (id-1) % (6-this.gear[3]) === 0) || (this.fever && this.gear[5] >= 4)
            ? (id*7+1) % (size*size) : -1;
    }

    brew() {
        if (this.ended || !this.gear[1] || this.cups >= this.capacity || this.brewing) return false;
        this.brewing = this.gear[1] >= 2 ? 3 : 5;
        return true;
    }

    prioritize(guest) {
        const index = this.queue.indexOf(guest);
        if (this.ended || this.day < 3 || index < 1) return false;
        this.queue.unshift(...this.queue.splice(index, 1));
        return true;
    }

    quote(guest) {
        const drink = this.ready ? Math.round(guest.basePrice * (this.gear[1]>=5 ? 35 : 20) / 100) * (this.festival === 3 ? 2 : 1) : 0;
        return Math.floor((guest.price + guest.tip + drink) * (this.fever ? this.multiplier : 1));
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
        patience += (vip ? -12 : regular ? 20 : 0) + (this.festival === 1 ? 6 : 0);
        const total = (vip ? 3 : 1) * orders.reduce((sum, i) => sum + this.recipes[i].price, 0);
        return {
            id: this.nextId++, face, vip, regular, tip: 0, diagonals:0, orders, done: orders.map(() => false),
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
        while (!this.ended && deltaSeconds > 0) {
            const frozen = this.fever > 0;
            const step = Math.min(deltaSeconds, this.seconds, this.robot || Infinity,
                this.brewing ? this.brewing / (frozen ? 2 : 1) : Infinity, this.fever || Math.min(...this.queue.map(g => g.remaining)));
            this.robot = Math.max(0, this.robot - step);
            this.fever = Math.max(0, this.fever - step);
            if (this.brewing) {
                this.brewing = Math.max(0, this.brewing - step * (frozen ? 2 : 1));
                if (!this.brewing) { this.cups++; if (this.automatic) this.brew(); }
            }
            deltaSeconds -= step;
            this.seconds -= step;
            this.assistLeft = this.assistLeft <= step + epsilon ? 0 : this.assistLeft - step;
            if (!frozen) for (const guest of this.queue) guest.remaining -= step;

            // Closing takes precedence over patience expiring on the same frame.
            if (this.seconds <= epsilon) {
                this.seconds = 0;
                this.ended = true;
                this.queue.length = 0;
                events.push({ type: "end" });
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
            if (this.robot <= epsilon) {
                const waiting = this.queue.find((g,i) => i && g.orders.length === 1);
                if (waiting) {
                    waiting.done[0] = true;
                    events.push(this.checkout(waiting));
                    this.robot = 35 - this.gear[6]*5;
                }
            }
        }
        return events;
    }

    serve(slot, gesture = {}, automatic = false) {
        const guest = this.queue[0];
        if (this.ended || !Number.isInteger(slot) || guest.done[slot] !== false) return [];
        guest.done[slot] = true;
        if (!automatic && this.day >= 2) {
            if (gesture.owner !== guest) Object.assign(gesture, {owner:guest, count:0, value:0});
            gesture.value += this.recipes[guest.orders[slot]].price;
            const count = ++gesture.count;
            if (count >= 2) guest.tip = Math.round(gesture.value * (count === 3 ? .6 : .25));
            if (!this.fever) {
                this.energy += [0,5,25,25][count] * (this.festival === 2 ? 2 : 1) * (this.gear[5] ? 1.2 : 1);
                if (this.energy >= 100) { this.energy = 0; this.fever = this.duration; }
            }
        }
        const events = [{ type: "dish", guest, slot }];
        if (guest.done.every(Boolean)) events.push(this.checkout(guest));
        return events;
    }

    checkout(guest) {
        this.served++;
        const payment = this.quote(guest);
        this.balance += payment;
        this.earned += payment;
        if (this.ready) {
            this.drinks++;
            this.cups--;
            if (this.automatic) this.brew();
        }
        this.promotionEarned += guest.price - guest.basePrice;
        this.replace(guest);
        return {type:"paid",guest,payment};
    }

    assist() {
        if (this.ended || this.assistLeft > 0) return [];
        this.assistLeft = this.assistCooldown;
        return this.serve(this.queue[0].done.indexOf(false), {}, true);
    }
}

if (typeof module !== "undefined") module.exports = Shift;
