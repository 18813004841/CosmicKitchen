class TutorialProgress {
    constructor(completed = 0, unrestricted = false) {
        this.completed = completed;
        this.unrestricted = unrestricted;
    }
    get limit() { return this.unrestricted ? 0 : [1, 3][this.completed] ?? 0; }
    get menu() { return this.unrestricted || this.completed >= 2; }
    get crew() { return this.unrestricted || this.completed >= 4; }
    get equipment() { return this.unrestricted || this.completed >= 10; }
    get fries() { return this.unrestricted || this.completed >= 1; }
    get drinks() { return this.unrestricted || this.completed >= 6; }
    get newFeature() {
        if (this.unrestricted || this.completed < 1) return;
        const before = new TutorialProgress(this.completed-1);
        return ["fries","menu","crew","drinks","equipment"].find(key=>this[key] && !before[key]);
    }
    get showHand() { return !this.unrestricted && this.completed < 3; }
    weakTarget(s, idle) {
        if (this.unrestricted || this.showHand || idle < 10 || s.ended || !s.counter || s.packing) return;
        const g = s.queue[0];
        if (g.drink && !g.gotDrink && !s.pouring && (!s.filled || !s.autoServe)) return '[data-task="pour"]';
        if (g.fries && !g.gotFries) {
            if (s.fries) return s.autoServe ? undefined : "#tray";
            if (s.fryTime < 0) return "#potato";
            if (s.fryTime >= s.readyTime && !s.autoTray) return "#fryer";
            return;
        }
        if (s.canPack && !s.autoPack) return '[data-task="pack"]';
    }
    guide(s, idleSeconds = 0) {
        if (!this.showHand || s.ended || (this.completed === 2 && idleSeconds < 3)) return [];
        if (s.cash.some(Boolean)) return ["横向滑动，收取金币","#cash"];
        if (!s.queue.length) return [];
        const g = s.queue[0];
        if (!s.counter || !g.fries || g.gotFries) {
            if (this.limit === 3 && idleSeconds < 3) return [];
            return s.counter ? ["长按打包按钮",'[data-task="pack"]'] : ["按数字顺序，一笔划过食材","#board"];
        }
        if (s.fries) return ["点击托盘送餐","#tray"];
        if (s.fryTime < s.sliceTime) return ["长按土豆切条","#potato"];
        return s.fryTime < s.readyTime ? ["薯条正在油炸…"] : ["点击炸锅出锅","#fryer"];
    }
    confirm(s) {
        if (!s.completed || s.day !== this.completed + 1) return false;
        this.completed++;
        return true;
    }
}

class Shift {
    static Progress = TutorialProgress;
    static durationSeconds = 150;
    static updateWarning(guest, secondsLeft) {
        if (guest.remaining > guest.patience * .25) {
            guest.warningAt = null;
            return false;
        }
        if (guest.warningAt != null && guest.warningAt - secondsLeft < 2) return false;
        guest.warningAt = secondsLeft;
        return true;
    }
    static penaltyPercent = 20;

    constructor({ day = 1, unrestricted = false, recipes, crew = [], levels = [0,0,0,0], autoServe = false, vacuumLevel = 0, balance = 300, rng = Math.random, visitorRoll = Math.random }) {
        this.recipes = recipes;
        this.rng = rng;
        this.balance = balance;
        this.seconds = Shift.durationSeconds;
        this.day = day;
        this.progression = new TutorialProgress(day-1, unrestricted);
        this.nobleVisited = false;
        this.autoServe=autoServe;
        this.vacuum=vacuumLevel ? {level:vacuumLevel,x:65,y:0,left:false,patrolLeft:false,target:-1,suction:0} : null;
        this.autoTray=levels[1]>=3;
        this.tapPour=levels[2]>=3;
        this.autoPack=levels[3]>=3;
        this.batchSize=levels[0]>=5?5:levels[0]>=3?4:3;
        this.pourLeft=this.packLeft=this.trayDelay=0;
        this.times = levels.map((level,i)=>Shift.secondsFor(i,level));
        const count = 1 + Math.floor(visitorRoll()*3), span = Shift.durationSeconds/count;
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
        if (this.progression.limit) {
            this.visitTimes = [];
            this.queue = Array.from({length:this.progression.limit}, (_,i)=>this.guest(i,[i],30));
        } else this.queue = [
            this.guest(0, [0, 1], 26),
            this.guest(1, [2], 37),
            this.guest(2, [3, 4, 1], 49)
        ];
    }

    // The fryer belongs to the shift. A served portion belongs to one guest.
    static secondsFor(i,level) { return [1.8,6,1.2,2][i]*(10-level)/10; }
    get sliceTime() { return this.times[0]; }
    get cutTime() { return this.sliceTime+.64; }
    get readyTime() { return this.cutTime+this.times[1]; }
    get drinkServed() { return !!this.queue[0]?.gotDrink; }
    cancelSlicing() {
        if (this.fryTime < 0 || this.fryTime >= this.sliceTime) return;
        this.fryTime = -1;
        this.fryerPortions = 0;
    }

    static capacity = 5;

    startFrying() {
        if (!this.progression.fries || this.ended || this.fryTime >= 0) return false;
        this.fryerPortions = this.batchSize;
        this.fryTime = 0;
        return true;
    }
    takeFries() {
        if (this.ended || this.fryTime < this.readyTime || this.fries >= Shift.capacity) return false;
        this.fries++;
        this.fryerPortions--;
        if (!this.fryerPortions) this.fryTime = -1;
        return true;
    }
    serveFries(guest=this.queue[0]) {
        if (this.ended || !this.fries || !guest?.fries || guest.gotFries) return false;
        guest.gotFries = true;
        this.fries--;
        return true;
    }

    serveDrink(guest=this.queue[0]) {
        if (this.ended || !this.filled || !guest?.drink || guest.gotDrink) return false;
        this.filled=false;
        guest.gotDrink=true;
        return true;
    }

    get pouring() { return this.pourLeft>0 || this.task==="pour"; }
    get packing() { return this.packLeft>0 || this.task==="pack"; }
    get pourProgress() { return this.pourLeft>0?1-this.pourLeft/this.times[2]:this.progress; }
    get packProgress() { return this.packLeft>0?1-this.packLeft/this.times[3]:this.progress; }
    get canPack() {
        const guest=this.queue[0];
        return !!this.counter && (!guest.drink || guest.gotDrink) && (!guest.fries || guest.gotFries);
    }

    startPour() {
        if(!this.progression.drinks || this.ended || !this.tapPour || this.filled || this.pouring) return false;
        this.pourLeft=this.times[2];
        return true;
    }

    dispatch(events) {
        if(this.autoServe) for(const guest of this.queue) {
            if(this.serveDrink(guest)) events.push({type:"deliverDrink",guest});
            if(this.fries>(this.trayDelay>0?1:0) && this.serveFries(guest)) events.push({type:"deliverFries",guest});
            if(guest.noble || (!this.fries && !this.filled)) break;
        }
        if(this.autoTray && this.trayDelay<=0 && this.takeFries()) {
            this.trayDelay=.38; // Reserve the portion until it lands on the tray.
            events.push({type:"tray"});
        }
        if(this.autoPack && this.canPack && !this.packing) this.packLeft=this.times[3];
    }

    cancelHold() {
        this.task = null;
        this.progress = 0;
    }

    hold(task, dt, events = []) {
        if (this.ended || !Number.isFinite(dt) || dt<0) return false;
        if (task==="pour" ? !this.progression.drinks || this.filled || this.tapPour : task!=="pack" || this.autoPack || !this.canPack) return false;
        if (this.task !== task) { this.cancelHold(); this.task = task; }
        const duration = this.times[task === "pack" ? 3 : 2];
        this.progress += dt / duration;
        if (this.progress < .99999) return false;
        this.cancelHold();
        if(task==="pour") this.filled=true;
        else this.finishPacking(events);
        return true;
    }

    finishPacking(events) {
        const guest=this.queue[0], c=this.counter;
        const multiplier=guest.noble?2:1;
        const sale={food:guest.basePrice*multiplier,promo:(guest.price-guest.basePrice)*multiplier};
        for(const piece of Shift.change(c.price)) {
            this.cash.push(piece);
            this.sales.push(sale);
        }
        this.served++;
        this.counter = null;
        events.push({type:"paid",guest,payment:c.price});
        if (this.progression.limit) {
            this.queue.shift();
            if (!this.queue.length && !this.cash.some(Boolean)) this.close(events,true);
        } else this.replace(guest,true);
    }

    static change(amount) {
        const pieces = [];
        if (amount>=600) {
            const bills=Math.floor(amount/100);
            for(let i=0;i<3;i++) pieces.push(100*(Math.floor(bills/3)+(i<bills%3?1:0)));
            amount%=100;
        }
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

    static vacuumSpeedScale=2/3;
    get pickupDelay() { return (127-17*this.vacuum.level)/100/Shift.vacuumSpeedScale; }
    moveVacuum(dt, points, roll=Math.random) {
        const v=this.vacuum;
        if(!v || this.ended || dt<=0) return -1;
        v.suction=Math.max(0,v.suction-dt);
        if(v.suction>0) return -1;
        if(!this.cash[v.target]) v.target=-1;
        if(v.target<0) {
            let count=0;
            for(let i=0;i<this.cash.length;i++)
                if(this.cash[i] && this.seconds<=points[i]?.landed && roll()<1/++count) v.target=i;
        }
        const p=points[v.target];
        const dx=(p?p.x:v.patrolLeft?65:655)-v.x, dy=(p?p.y:0)-v.y;
        if(Math.abs(dx)>1) v.left=dx<0;
        const distance=Math.hypot(dx,dy), travel=dt*Shift.vacuumSpeedScale*(p?50+70*v.level:45+10*v.level);
        const factor=distance<=travel?1:travel/distance;
        v.x+=dx*factor;
        v.y+=dy*factor;
        if(!p) {
            if(distance<=travel) v.patrolLeft=!v.patrolLeft;
            return -1;
        }
        if(distance>travel+25) return -1;
        const picked=v.target;
        v.target=-1;
        v.suction=this.pickupDelay;
        return picked;
    }

    moveThief(dt, landedX) {
        if (this.ended || dt <= 0) return null;
        const now = Shift.durationSeconds - this.seconds;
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
        const events = [{type:"pickup",value,i}];
        if (this.progression.limit && !this.queue.length && !this.cash.some(Boolean)) this.close(events,true);
        return events;
    }

    close(events = [], completed = false) {
        if (this.ended) return;
        this.seconds = 0;
        this.cash.length=this.sales.length=0;
        this.ended = true;
        this.completed = completed;
        this.pourLeft=this.packLeft=this.trayDelay=0;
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
        if (this.queue[0]?.noble || this.counter || !this.seconds || this.day < 3 || index < 1) return false;
        this.queue.unshift(...this.queue.splice(index, 1));
        return true;
    }

    quote(guest) {
        if (this.counter && guest===this.queue[0]) return this.counter.price;
        const drink = guest.drink && this.day >= 4 ? Math.round(guest.basePrice / 5) : 0;
        return (guest.noble?2:1)*(guest.price + guest.tip + drink);
    }

    get netEarned() { return this.earned - this.penalty; }

    dealBoard() {
        const {day, seconds, served} = this;
        const orders = this.queue[0].orders.map(id => this.recipes[id].parts);
        const needed = orders.reduce((sum, parts) => sum + parts.length, 0);
        let size = needed > 9 || (day >= 3 && seconds <= 75 && served >= 3) ? 4 : 3;
        if (this.queue[0].noble) size = day>=7 && day%2===1 ? 6 : 5;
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

    guest(face, orders, patience, noble=false) {
        const vip = !noble && this.day >= 5 && this.nextId % 6 === 2;
        const regular = !noble && this.day >= 3 && this.nextId % 6 === 3;
        patience += (vip ? -12 : regular ? 20 : 0);
        const total = (vip ? 3 : 1) * orders.reduce((sum, i) => sum + this.recipes[i].price, 0);
        return {
            noble, fries: this.progression.limit ? this.nextId === 3 : noble || this.nextId === 1 || this.nextId % 3 === 0, gotFries: false,
            drink: this.progression.drinks && (noble || this.nextId === 1 || (this.nextId > 2 && (face + this.nextId + this.day) % 2 === 0)),
            id: this.nextId++, face, vip, regular, tip: 0, orders, done: orders.map(() => false),
            remaining: patience, patience, soothed: false,
            basePrice: total, price: Math.round(total * (100 + this.promo) / 100)
        };
    }

    replace(guest,paid=false) {
        const noble=paid && !this.nobleVisited && this.day>=3 && this.served>=2 && this.seconds>=30;
        const faces = [0, 1, 2, 3, 4].filter(face => !this.queue.some(g => g.face === face));
        const face = faces[Math.floor(this.rng() * faces.length)];
        const menu = this.recipes.map((_, i) => i);
        const count = noble ? 3 : 1 + Math.floor(this.rng() * 3);
        const orders = [];
        if (menu.length>5 && this.rng()<.5) {
            const start=Math.max(5,menu.length-5);
            orders.push(menu.splice(start+Math.floor(this.rng()*(menu.length-start)),1)[0]);
        }
        while (orders.length < count) {
            orders.push(menu.splice(Math.floor(this.rng() * menu.length), 1)[0]);
        }
        const patience = 24 + 4 * count + Math.floor(this.rng() * 9);
        this.queue.splice(this.queue.indexOf(guest), 1);
        if (noble) {
            this.nobleVisited=true;
            this.queue.unshift(this.guest(face, orders, 55,true));
        } else this.queue.push(this.guest(face, orders, patience));
    }

    tick(deltaSeconds) {
        const events = [];
        // Advance to one deadline at a time so new arrivals only wait from their arrival.
        const epsilon = 1e-8;
        if(!this.ended && deltaSeconds>0) this.dispatch(events);
        while (!this.ended && this.seconds > 0 && deltaSeconds > 0) {
            const waiting = this.progression.limit ? [] : this.queue.slice(this.counter?1:0,this.queue[0]?.noble?1:undefined);
            const step = Math.min(deltaSeconds, this.seconds, ...waiting.map(g=>g.remaining),
                this.packLeft||Infinity, this.pourLeft||Infinity, this.trayDelay||Infinity,
                this.autoTray && this.fryTime>=0 && this.fryTime<this.readyTime ? this.readyTime-this.fryTime : Infinity);
            deltaSeconds -= step;
            if (this.fryTime >= 0) this.fryTime = Math.min(this.readyTime, this.fryTime + step);
            if (!this.progression.limit) this.seconds -= step;
            this.assistLeft = this.assistLeft <= step + epsilon ? 0 : this.assistLeft - step;
            for (const guest of waiting) guest.remaining -= step;

            // Closing takes precedence over patience expiring on the same frame.
            if (this.seconds <= epsilon) {
                this.close(events,true);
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
            this.trayDelay=Math.max(0,this.trayDelay-step);
            if(this.pourLeft>0 && (this.pourLeft-=step)<=epsilon) {
                this.pourLeft=0;
                this.filled=true;
                events.push({type:"filled"});
            }
            if(this.packLeft>0 && (this.packLeft-=step)<=epsilon) {
                this.packLeft=0;
                this.finishPacking(events);
            }
            this.dispatch(events);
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
            this.counter = {price:this.quote(guest)};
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
