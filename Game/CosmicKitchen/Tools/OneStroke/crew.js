class Crew {
    static gear = [
        ["智能眼镜",[500,1500,4000,10000],["高亮所选菜品的食材","隐藏已经划过的食材提示","只提示相邻的下一步","标出双菜的共用食材"]],
        ["星际饮料机",[500,1000,2500,5000,12000],["手制汽水，随餐多赚 20%","制饮从 5 秒缩短至 3 秒","可储存两杯，逐桌售出","自动制饮，随餐售出","特饮收入提升至 35%"]],
        ["食材吸附器",[300],["扩大手指划过食材的有效范围"]],
        ["万能调料机",[1500,3000,6000,12000,24000],["每 5 桌一格万能调料","每 4 桌一格万能调料","每 3 桌一格万能调料","每 2 桌一格万能调料","每桌一格万能调料"]],
        ["量子连接器",[2000,5000,12000,30000],["每桌可斜连 1 次","每桌可斜连 2 次","每桌可斜连 3 次","不限次数斜向连接"]],
        ["恒星能量炉",[1800,3600,8000,16000,32000],["狂热蓄能提高 20%","狂热延长至 13 秒","狂热期间收益升至 2.5 倍","狂热期间每桌都有万能格","狂热期间无限斜连"]],
        ["料理机器人",[8000,14000,24000],["每 30 秒代做排队的单菜订单","代做冷却降至 25 秒","代做冷却降至 20 秒"]],
        ["星光门牌",[1200,2800,6800],["大厅挂上薄荷星灯","升级为琥珀星灯","升级为紫晶星灯"]]
    ];
    equipment = Crew.gear.map(() => 0);
    wish = -1;

    price(i) { return Crew.gear[i]?.[1][this.equipment[i]] || 0; }
    buy(i) {
        const cost = this.price(i);
        if (!cost || cost > this.balance) return false;
        this.balance -= cost;
        this.equipment[i]++;
        if (this.wish === i) this.wish = -1;
        return true;
    }
    goal(s) {
        if (this.price(this.wish)) return this.wish;
        if (s?.hints >= 2 && this.price(0)) return 0;
        if (s?.misses >= 2 && this.price(2)) return 2;
        if (s?.diagonalAttempts >= 3 && this.price(4) && this.balance >= 1000) return 4;
        if (s?.lost >= 2 && this.price(6) && this.balance >= 6000) return 6;
        if (!this.equipment[1] && this.balance >= 500) return 1;
        if (this.equipment[1] && this.equipment[1] < 4 && s?.served >= 5 && s.drinks*2 < s.served) return 1;
        return this.equipment.map((_,i)=>i).filter(i=>this.price(i)).sort((a,b)=>this.price(a)-this.price(b))[0] ?? -1;
    }

    static grades = ["普通", "高级", "SR", "SSR", "SSSR"];
    static costs = [3000, 6000, 12000, 24000];
    static pointsPerUpgrade = 10;
    static drawCost = 500;

    heroes = [
        { name:"波波", skill:"安抚", base:50, step:10 },
        { name:"露玛", skill:"助攻", base:30, step:-5 },
        { name:"阿焰", skill:"宣传", base:15, step:5 },
        { name:"顾姨", skill:"安抚", base:75, step:5 },
        { name:"金金", skill:"宣传", base:25, step:5 }
    ].map((spec, face) => ({
        ...spec, face, grade:0, points:0,
        get value() { return this.base + this.grade * this.step; },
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

    canUpgrade(hero) {
        return this.collection.has(hero) && hero.cost !== undefined &&
            hero.points >= Crew.pointsPerUpgrade && this.balance >= hero.cost;
    }

    upgrade(hero) {
        if (!this.canUpgrade(hero)) return false;
        this.balance -= hero.cost;
        hero.points -= Crew.pointsPerUpgrade;
        hero.grade++;
        return true;
    }
}

if (typeof module !== "undefined") module.exports = Crew;
