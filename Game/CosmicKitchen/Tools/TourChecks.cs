using System;
using System.Linq;
using System.Collections.Generic;
using CosmicKitchen;

partial class DinerCheck
{
    // Independent solver. Enumerate exact orthogonal routes, then join their
    // endpoints in any order. Playing the answer tests the input rules too.
    static int[] ChainSolution(Diner d,TourBoard b)
    {
        var routes=new List<int[]>[b.menu.Length];
        for(int i=0;i<b.menu.Length;i++){
            var parts=d.dishes[b.menu[i]].ingredients.Select(p=>p.index).ToArray();
            var row=routes[i]=new List<int[]>();
            var way=new int[parts.Length];
            void Walk(int depth){
                if(depth==parts.Length){row.Add((int[])way.Clone());return;}
                for(int j=0;j<b.cells.Length;j++){
                    if(depth>0){
                        int a=way[depth-1];
                        if(Math.Abs(a%b.size-j%b.size)+Math.Abs(a/b.size-j/b.size)!=1)continue;
                    }
                    if(!parts.Contains(b.cells[j]))continue;
                    bool used=false;
                    for(int k=0;k<depth;k++)if(b.cells[way[k]]==b.cells[j])used=true;
                    if(used)continue;
                    way[depth]=j;Walk(depth+1);
                }
            }
            Walk(0);
            Check(row.Count>0,"no individual route "+b.stage+" "+d.dishes[b.menu[i]].id);
        }
        var solution=new List<int>();
        bool Join(int mask){
            if(mask==(1<<b.menu.Length)-1)return true;
            for(int i=0;i<routes.Length;i++)if((mask&(1<<i))==0)
                foreach(var p in routes[i]){
                    if(mask!=0&&p[0]!=solution.Last())continue;
                    int n=solution.Count;
                    solution.AddRange(p.Skip(mask==0?0:1));
                    if(Join(mask|(1<<i)))return true;
                    solution.RemoveRange(n,solution.Count-n);
                }
            return false;
        }
        Check(Join(0),"not chainable "+b.stage);
        return solution.ToArray();
    }
    static void TourChecks()
    {
        var d=New(0);
        var starter=d.OpenTour();
        starter.Tick(600);
        Check(!starter.started&&starter.left==30&&starter.stage==1,"tour ready");
        starter.Pick(0,false);
        starter.Tick(30);
        Check(starter.Pick(1,true)==-2&&!d.SettleTour(starter).Won&&d.coins==100&&d.tourCleared==0,"timeout");
        d.Arrive();d.spawn=999;
        for(int i=0;i<100;i++)d.Step(.05f);
        starter=d.OpenTour();
        starter.Pick(0,false);starter.Pick(1,true);starter.Pick(2,true);
        var first=d.SettleTour(starter);
        Check(first.servedOpening&&d.tour==null&&d.coins==150&&d.stock.Sum()==0&&d.completed==0,"opening checkout");
        for(int i=0;i<145;i++)d.Step(.05f);
        Check(d.coins==168&&d.completed==1&&d.SettleTour(starter)==null,"delayed checkout once");
        Check(TourPay.Price(6,5)==95&&TourPay.Price(6,10)==128&&TourPay.Price(6,20)==173&&
            TourPay.Price(6,30)==238&&TourPay.Price(6,40)==367&&TourPay.Price(6,49)==566,"commission anchors");
        Check(TourPay.Streak(1)==0&&TourPay.Streak(2)==10&&TourPay.Streak(3)==20&&TourPay.Streak(5)==30&&
            TourPay.Streak(10)==50&&TourPay.Chain(2,4)==5&&TourPay.Chain(3,5)==10&&TourPay.Chain(4,4)==25,"bonuses");
        var walk=New(0);walk.Arrive();var opening=walk.OpenTour();
        for(int a=0;a<3;a++)opening.Pick(a,true);
        Check(walk.SettleTour(opening).servedOpening&&walk.guests[0].phase==Phase.Arriving,"fast opener");
        walk.spawn=999;
        for(int j=0;j<320;j++)walk.Step(.05f);
        Check(walk.completed==1&&walk.coins==168,"arrival eats and checks out once");
        var templates=New(0);
        for(int group=0;group<3;group++){
            d=new Diner{level=group==0?1:49,coins=999999,chefs=group};
            d.Bind(templates.dishes,templates.foods);
            if(group>0)for(int i=0;i<d.menu.Length;i++)d.menu[i]=group==2||string.IsNullOrEmpty(d.dishes[i].firstBoss);
            for(int stage=1;stage<=250;stage++){
                var b=d.OpenTour();
                Check(b.stage==stage&&b.Bind(d)&&b.chefSeconds==2*group,"tour binding "+stage);
                Check(b.World==((stage-1)/20)%5&&b.size<=6&&b.seconds<=66,"region");
                if(group<2)Check(b.menu.All(i=>string.IsNullOrEmpty(d.dishes[i].firstBoss)),"boss lock");
                var cells=(int[])b.cells.Clone();
                var answer=ChainSolution(d,b);
                int before=d.coins,stock=d.stock.Sum();
                Check(d.SettleTour(b)==null,"early settlement");
                foreach(int cell in answer)Check(b.Pick(cell,true)!=-2,"chain input "+stage);
                Check(b.Full&&b.longest==b.menu.Length&&cells.SequenceEqual(b.cells),"perfect chain "+stage);
                int initialXp=d.xp,initialGoal=d.Goal,initialLevel=d.level;
                var result=d.SettleTour(b);
                if(stage>5&&b.World!=1)Check(b.MetGoal&&result.ExtraXP==b.experience/5,"world bonus");
                Check(d.xp==initialXp+b.experience+result.ExtraXP-(d.level==initialLevel?0:initialGoal),"XP payment");
                Check(result.Won&&d.coins==before+result.Gold&&d.tourCleared==stage&&d.tourStreak==stage&&
                    d.SettleTour(b)==null&&d.coins==before+result.Gold&&result.Gold<=b.price*1.75,"payout "+stage);
                Check((d.stock.Sum()>stock)==(stage%5==0),"chest "+stage);
                var free=TourBoard.Create(d,stage);
                for(int i=free.menu.Length-1;i>=0;i--){
                    free.Clear();
                    foreach(int p in free.Hint(i,true))free.Pick(p,false);
                    Check(free.Done(i),"independent dish "+stage+" group "+group+" slot "+i+" menu "+string.Join(",",free.menu)+" served "+free.served);
                }
                Check(free.Full&&free.longest==1,"no mandatory combo");
            }
            var last=d.OpenTour();last.Pick(0,false);last.Tick(100);
            Check(!d.SettleTour(last).Won&&d.tourStreak==0&&d.tourRecord==250&&d.OpenTour().stage==251,"streak only reset");
        }
        Console.WriteLine("PASS tour: 750 perfect + 750 individual routes, five worlds, endless, timer, opening, payout, streak and chests");
    }
}
