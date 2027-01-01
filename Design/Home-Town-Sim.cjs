// Run: node Design/Home-Town-Sim.cjs. Successful extractions, not play telemetry.
// Wood, stone, iron, water, food, parts, steel, alloy.
const repair = [70,108,110,43,18,7,2,0];
const full = [295,183,260,118,168,10,8,9];
const weights = [27,48,74,86,100]; // cumulative percentages
const trials = 10000;
function run(boxes, kills, bonus, partsGift = 0) {
  let seed = 20270101, extra = 123456;
  function next(x) { return (Math.imul(1664525,x)+1013904223) >>> 0; }
  const rng = () => (seed=next(seed))/4294967296;
  const bagRoll = () => (extra=next(extra))/4294967296;
  const results=[[],[],[]];
  for(let t=0;t<trials;t++){
    const stock=[0,0,0,0,0,partsGift,0,0];
    const elapsed=[0,0,0];
    function enough(target,limit,rate){
      let spare=0, deficit=0;
      for(let i=0;i<limit;i++){
        const n=stock[i]-target[i];
        if(i>=5 && n<0)return false;
        if(i<5) { if(n<0)deficit-=n; else spare+=n; }
      }
      return spare>=rate*deficit;
    }
    for(let d=1;!elapsed[2] || !elapsed[1];d++){
      const low=d<=8;
      function supply(){
        // Permute the uniform supply pool so tracked materials come first.
        const id=Math.floor(rng()*(low?22:27));
        if(id<(low?5:8))stock[id]++;
      }
      for(let b=0;b<boxes;b++){
        if(!(d===1 && b===0) && rng()<0.5)supply();
        if(bonus && b<8){
          const r=bagRoll()*100;
          const id=d===1 && b===0 ? 0 : weights.findIndex(w=>r<w);
          stock[id]+=b<4?2:1;
        }
      }
      if(d>20)for(let j=0;j<kills;j++)if(rng()<0.4)supply();
      if(!elapsed[0] && enough(repair,5,5))elapsed[0]=d;
      if(!elapsed[1] && enough(repair,8,5))elapsed[1]=d;
      if(!elapsed[2] && enough(full,8,3))elapsed[2]=d;
    }
    elapsed.forEach((n,i)=>results[i].push(n));
  }
  console.log({boxes,kills,bonus,partsGift},results.map(a=>{
    a.sort((x,y)=>x-y);
    return [a[trials/2-1],a[trials*0.9-1]];
  }));
}
// Columns: repair basics only, all repairs, repairs + upgrades. Each pair = P50/P90.
run(4,3,false);
run(2,1,true);
run(4,3,true);
run(6,5,true);
run(4,3,true,2);
