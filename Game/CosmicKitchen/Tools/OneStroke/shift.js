class Shift {
    constructor({ recipes, crew = [], balance = 300, rng = Math.random }) {
        this.recipes = recipes;
        this.rng = rng;
        this.balance = balance;
        this.seconds = 120;
        this.earned = this.served = this.lost = 0;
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

    guest(face, orders, patience) {
        const total = orders.reduce((sum, i) => sum + this.recipes[i].price, 0);
        return {
            id: this.nextId++, face, orders, done: orders.map(() => false),
            remaining: patience, patience, soothed: false,
            price: Math.round(total * (100 + this.promo) / 100)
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
                    this.lost++;
                    this.replace(guest);
                    events.push({ type: "leave", guest });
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
