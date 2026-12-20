class Crew {
    static grades = ["普通", "高级", "SR", "SSR", "SSSR"];
    static costs = [3000, 6000, 12000, 24000];
    static drawCost = 500;
    static autoServeCost = 10000;
    autoServe=false;
    static vacuumPrices=[10000,15000,30000,60000,120000];
    vacuumLevel=0;
    upgradeVacuum() {
        const cost=Crew.vacuumPrices[this.vacuumLevel];
        if(!cost || this.balance<cost) return false;
        this.balance-=cost;
        this.vacuumLevel++;
        return true;
    }

    buyAutoServe() {
        if(this.autoServe || this.balance<Crew.autoServeCost) return false;
        this.balance-=Crew.autoServeCost;
        this.autoServe=true;
        return true;
    }

    heroes = [
        { name:"波波", skill:"安抚", base:50, step:10 },
        { name:"露玛", skill:"助攻", base:30, step:-5 },
        { name:"阿焰", skill:"宣传", base:15, step:5 },
        { name:"顾姨", skill:"安抚", base:75, step:5 },
        { name:"金金", skill:"宣传", base:25, step:5 }
    ].map((spec, face) => ({
        ...spec, face, grade:0, points:0,
        get value() { return this.base + this.grade * this.step; },
        get requiredShards() { return this.cost === undefined ? 0 : 10 * 3 ** this.grade; },
        get cost() { return Crew.costs[this.grade]; }
    }));
    team = this.heroes.slice(0, 3);
    collection = new Set(this.team);
    balance = 300;

    get pool() { return this.heroes.filter(h => h.cost !== undefined); }

    draw(rng = Math.random) {
        const pool = this.pool;
        if (!pool.length || this.balance < Crew.drawCost) return null;
        const hero = pool[Math.floor(rng() * pool.length)];
        this.balance -= Crew.drawCost;
        const duplicate = this.collection.has(hero);
        if (duplicate) hero.points++;
        else this.collection.add(hero);
        return { hero, duplicate };
    }

    drawTen(rng = Math.random) {
        if (!this.pool.length || this.balance < 10 * Crew.drawCost) return null;
        return Array.from({length:10}, () => this.draw(rng));
    }

    canUpgrade(hero) {
        return this.collection.has(hero) && hero.cost !== undefined &&
            hero.points >= hero.requiredShards && this.balance >= hero.cost;
    }

    upgrade(hero) {
        if (!this.canUpgrade(hero)) return false;
        this.balance -= hero.cost;
        hero.points -= hero.requiredShards;
        hero.grade++;
        return true;
    }
}

if (typeof module !== "undefined") module.exports = Crew;
