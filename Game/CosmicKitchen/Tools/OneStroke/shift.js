class Shift {
    static penaltyPercent = 20;

    constructor({ recipes, crew = [], balance = 300, rng = Math.random }) {
        this.recipes = recipes;
        this.rng = rng;
        this.balance = balance;
        this.seconds = 120;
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

    get netEarned() { return this.earned - this.penalty; }

    // Match DayService. Only deal when a different guest reaches the counter.
    dealBoard(day) {
        const experience = Math.min(8, Math.max(0, day - 1)) * 5;
        const score = 120 - this.seconds + experience + 6 * this.served - 8 * this.lost;
        const orders = this.queue[0].orders.map(id => this.recipes[id].parts);
        const needed = orders.reduce((sum, parts) => sum + parts.length, 0);
        const size = Math.max(needed > 9 ? 4 : 3, Math.min(6, 3 + Math.floor(score / 40)));
        if (day === 1 && size === 3 && this.queue[0].id === 1) return { size, cells: [..."BNEBLTFCP"] };

        const random = count => Math.floor(this.rng() * count);
        const pantry = [...new Set(this.recipes.flatMap(recipe => [...recipe.parts]))];
        const cells = Array.from({length:size * size}, () => pantry[random(pantry.length)]);
        // Separate segments of a randomly oriented snake guarantee a route for every dish.
        const transpose = random(2), flip = random(2);
        let offset = random(cells.length - needed + 1);
        for (const parts of orders) {
            const keys = [...parts];
            while (keys.length) {
                const row = Math.floor(offset / size);
                const col = (row % 2 === flip) ? offset % size : size - 1 - offset % size;
                cells[transpose ? col * size + row : row * size + col] = keys.splice(random(keys.length), 1)[0];
                offset++;
            }
        }
        return { size, cells };
    }

    guest(face, orders, patience) {
        const total = orders.reduce((sum, i) => sum + this.recipes[i].price, 0);
        return {
            id: this.nextId++, face, orders, done: orders.map(() => false),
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
            const step = Math.min(deltaSeconds, this.seconds, ...this.queue.map(g => g.remaining));
            deltaSeconds -= step;
            this.seconds -= step;
            this.assistLeft = this.assistLeft <= step + epsilon ? 0 : this.assistLeft - step;
            for (const guest of this.queue) guest.remaining -= step;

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
        }
        return events;
    }

    serve(slot) {
        const guest = this.queue[0];
        if (this.ended || !Number.isInteger(slot) || guest.done[slot] !== false) return [];
        guest.done[slot] = true;
        const events = [{ type: "dish", guest, slot }];
        if (guest.done.every(Boolean)) {
            this.served++;
            this.balance += guest.price;
            this.earned += guest.price;
            this.promotionEarned += guest.price - guest.basePrice;
            this.replace(guest);
            events.push({ type: "paid", guest });
        }
        return events;
    }

    assist() {
        if (this.ended || this.assistLeft > 0) return [];
        this.assistLeft = this.assistCooldown;
        return this.serve(this.queue[0].done.indexOf(false));
    }
}

if (typeof module !== "undefined") module.exports = Shift;
