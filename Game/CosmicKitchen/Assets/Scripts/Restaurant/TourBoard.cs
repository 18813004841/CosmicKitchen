using System;
using System.Collections.Generic;
using System.Linq;

namespace CosmicKitchen
{
    // A tile represents a type, not a unit of stock. Nothing is removed on delivery.
    // Only indices into the append-only menu/pantry are serialized.
    [Serializable]
    public sealed class TourBoard
    {
        public int stage, size, seconds, chefSeconds, price, experience;
        public int[] cells, menu;
        public float left;
        public bool started, carry, usedHint, specialtyFirst;
        public int specialty;
        public int served, combo, longest, counterSales;
        public int[] trail = new int[0];

        [NonSerialized] Dish[] recipes;
        public int World => ((stage-1)/20)%5;
        public int Slot => (stage-1)%5;
        public bool Full => served==(1<<menu.Length)-1;
        public bool Done(int order) => (served & (1<<order))!=0;
        public int Count
        {
            get { int n=0;for(int i=0;i<menu.Length;i++)if(Done(i))n++;return n; }
        }
        public static readonly string[] Worlds={"蓝星美食街","月球夜市","熔岩美食城","冰晶王国","银河皇家宴会"};
        static readonly string[] Specials={"开市小桌","新品试吃","午市急单","熟客预约","星球盛宴"};
        static readonly string[] Opening={"第一位客人","带个朋友","一楼满座","四人预约","第四把椅子"};
        public string Title => stage<=5?Opening[stage-1]:Specials[Slot];
        public string Location => (stage>100?"无限巡演 · ":"")+Worlds[World];

        // Regional goals are optional. They never change the win condition.
        public string Goal
        {
            get {
                switch(World){
                    case 0:return "连做至少两道菜";
                    case 1:return "首道上"+recipes[specialty].label;
                    case 2:return "用时不超过 "+(seconds/2)+" 秒";
                    case 3:return "全程不看提示";
                    default:return "一笔连完整桌";
                }
            }
        }
        public bool MetGoal
        {
            get {
                if(stage<=5||!Full)return false;
                switch(World){
                    case 0:return longest>=2;
                    case 1:return specialtyFirst;
                    case 2:return seconds-left<=seconds/2;
                    case 3:return !usedHint;
                    default:return longest==menu.Length;
                }
            }
        }

        static readonly string[] StarterGrid={
            "lte elt tel","lte bfl feb","tcfl elbf fetc bltf",
            "cfel btlc fben cnfe","lfeub utcfl eelbc cflfe ubluc"
        };
        static readonly string[] StarterOrders={"s","sh","shp","psm","shpu"};
        const string Keys="sphmu";
        static readonly string[] Dishes={"salad","pizza","burger","ramen","moon_potato_soup"};
        const string Pantry="letbfcnu";
        static readonly string[] Ingredients={"lettuce","egg","tomato","beef","flour","cheese","noodles","moon_potato_soup_ingredient"};

        public static TourBoard Create(Diner diner,int number)
        {
            var b=new TourBoard{stage=number,recipes=diner.dishes};
            if(number<=5)
            {
                b.size=number<=2?3:number<=4?4:5;
                b.menu=StarterOrders[number-1].Select(k=>Array.FindIndex(diner.dishes,d=>d.id==Dishes[Keys.IndexOf(k)])).ToArray();
                b.cells=StarterGrid[number-1].Replace(" ","").Select(k=>Array.FindIndex(diner.foods,f=>f.id==Ingredients[Pantry.IndexOf(k)])).ToArray();
                b.seconds=new[]{30,35,40,40,50}[number-1];
            }
            else
            {
                int count=Math.Min(6,3+(number>=21?1:0)+(number>=61?1:0)+(b.Slot==4?2:b.Slot==3?1:0));
                b.size=count<=3?4:count<=5?5:6;
                b.Generate(diner,count);
                b.seconds=Math.Min(60,22+count*6+(b.Slot==4?4:0))-(b.Slot==2?8:0);
            }
            b.chefSeconds=Math.Min(3,diner.chefs)*2;
            b.seconds+=b.chefSeconds;
            b.left=b.seconds;
            b.price=TourPay.Price(number,diner.level);
            b.experience=TourPay.Experience(number,diner.level,b.menu.Length);
            return b;
        }

        // Grow a menu around a regional specialty. The shared end of every recipe
        // is the start of the next. A distinct ingredient on each side is required.
        static readonly string[][] Local={
            new[]{"pizza","burger","bubble_melon_salad","star_scallion_rice","salad"},
            new[]{"moon_potato_soup","comet_cabbage_wrap","crater_bean_stew","dawn_corn_cake","lunar_veal_wrap"},
            new[]{"glow_pepper_noodles","nova_onion_beef","magnetic_steak","tomato_beef_ramen","saffron_meteor_stew"},
            new[]{"frost_clam_risotto","polar_eel_ramen","aurora_soy_pot","glass_prawn_salad","velvet_roe_roll"},
            new[]{"galactic_crown_feast","royal_sun_quince","blue_giant_pastry","twin_sun_pheasant","nebula_phoenix_pie"}
        };
        void Generate(Diner d,int count)
        {
            var rng=new StarRandom(unchecked(stage*1000003+179));
            var pool=Enumerable.Range(0,recipes.Length)
                .Where(i=>string.IsNullOrEmpty(recipes[i].firstBoss)||d.menu[i]).ToArray();
            int maxGrade=Math.Min(49,stage>=100?49:stage/2+6);
            var chosen=new List<int>();
            var stroke=new List<int>();
            string special=Local[World][rng.Next(Local[World].Length)];
            int budget=500;
            // A shorter dish must never auto-serve midway through a longer one.
            bool Subset(int i,int j) => recipes[i].ingredients.All(p=>recipes[j].ingredients.Any(q=>p.index==q.index));
            bool Add(int previous)
            {
                if(chosen.Count==count)return true;
                if(--budget<0)return false;
                var eligible=pool.Where(i=>(d.menu[i]||recipes[i].requiredLevel<=maxGrade||recipes[i].id==special) &&
                    !chosen.Any(j=>Subset(i,j)||Subset(j,i)) &&
                    (previous<0||recipes[i].ingredients.Any(p=>p.index==previous)))
                    .OrderBy(i=>previous<0 && recipes[i].id==special?-1:
                        rng.Next(100)+(d.menu[i]?-14:0)+(recipes[i].requiredLevel>maxGrade?150:0));
                foreach(int id in eligible)
                {
                    var rest=recipes[id].ingredients.Select(p=>p.index).Where(i=>i!=previous).OrderBy(i=>rng.Next(10000)).ToArray();
                    if(rest.Length==0||stroke.Count+rest.Length>size*size)continue;
                    chosen.Add(id);
                    int start=stroke.Count;
                    foreach(int end in rest)
                    {
                        foreach(int k in rest)if(k!=end)stroke.Add(k);
                        stroke.Add(end);
                        if(Add(end))return true;
                        stroke.RemoveRange(start,stroke.Count-start);
                        if(budget<0)break;
                    }
                    chosen.RemoveAt(chosen.Count-1);
                    if(budget<0)break;
                }
                return false;
            }
            if(!Add(-1))throw new InvalidOperationException("Tour menu cannot chain: "+stage);
            specialty=chosen[0];
            menu=chosen.OrderBy(i=>rng.Next(10000)).ToArray();
            int[] types=stroke.Distinct().ToArray();
            cells=Enumerable.Range(0,size*size).Select(i=>types[rng.Next(types.Length)]).ToArray();
            // Random self-avoiding walk. A snake always fits if the random walk gets trapped.
            var path=new List<int>();
            for(int trial=0;trial<40;trial++)
            {
                path.Clear();
                path.Add(rng.Next(cells.Length));
                while(path.Count<stroke.Count)
                {
                    int last=path[path.Count-1];
                    int[] next=Neighbours(last).Where(i=>!path.Contains(i)).ToArray();
                    if(next.Length==0)break;
                    path.Add(next[rng.Next(next.Length)]);
                }
                if(path.Count==stroke.Count)break;
            }
            for(int i=0;i<stroke.Count;i++)
            {
                int row=i/size;
                int index=path.Count==stroke.Count?path[i]:row*size+(row%2==0?i%size:size-1-i%size);
                cells[index]=stroke[i];
            }
        }

        public bool Bind(Diner diner)
        {
            recipes=diner.dishes;
            if(stage<=0||size<3||size>6||menu==null||menu.Length<1||menu.Length>6||
                menu.Any(i=>i<0||i>=recipes.Length)||menu.Distinct().Count()!=menu.Length||
                (stage>5&&!menu.Contains(specialty))||cells==null||cells.Length!=size*size||cells.Any(i=>i<0||i>=diner.foods.Length)||
                !(left>0&&left<=seconds)||seconds>66||price<1||experience<1||
                served<0||served>=(1<<menu.Length)-1||trail==null||trail.Length>5||
                trail.Any(i=>i<0||i>=cells.Length))return false;
            for(int i=0;i<menu.Length;i++)if(!Done(i)&&Hint(i,false)==null)return false;
            if(!Any(trail))Clear();
            return true;
        }

        public bool Adjacent(int a,int b) => Math.Abs(a%size-b%size)+Math.Abs(a/size-b/size)==1;
        IEnumerable<int> Neighbours(int pos)
        {
            if(pos%size>0)yield return pos-1;
            if(pos%size<size-1)yield return pos+1;
            if(pos>=size)yield return pos-size;
            if(pos+size<cells.Length)yield return pos+size;
        }
        public bool Contains(int ingredient)
        {
            foreach(int p in trail)if(cells[p]==ingredient)return true;
            return false;
        }
        public bool Matches(int order,int[] line)
        {
            if(Done(order))return false;
            var parts=recipes[menu[order]].ingredients;
            if(line.Length>parts.Length)return false;
            for(int i=0;i<line.Length;i++)
            {
                if(i>0&&!Adjacent(line[i-1],line[i]))return false;
                int k=cells[line[i]];
                for(int j=0;j<i;j++)if(cells[line[j]]==k)return false;
                bool found=false;
                foreach(var p in parts)if(p.index==k){found=true;break;}
                if(!found)return false;
            }
            return true;
        }
        bool Any(int[] line)
        {
            for(int i=0;i<menu.Length;i++)if(Matches(i,line))return true;
            return false;
        }
        // Hints search from the player's current route first, then allow a fresh start.
        public int[] Hint(int order,bool fromHere)
        {
            int[] route=new int[recipes[menu[order]].ingredients.Length];
            if(Done(order)||fromHere&&!Matches(order,trail))return null;
            bool Visit(int pos,int at)
            {
                int part=cells[pos];
                for(int j=0;j<at;j++)if(cells[route[j]]==part)return false;
                if(!recipes[menu[order]].ingredients.Any(p=>p.index==part))return false;
                route[at]=pos;
                if(at+1==route.Length)return true;
                foreach(int n in Neighbours(pos))if(Visit(n,at+1))return true;
                return false;
            }
            if(fromHere&&trail.Length>0)
            {
                trail.CopyTo(route,0);
                if(trail.Length==route.Length)return route;
                foreach(int n in Neighbours(trail[trail.Length-1]))if(Visit(n,trail.Length))return route;
            }
            else for(int i=0;i<cells.Length;i++)if(Visit(i,0))return route;
            return null;
        }
        public void Clear()
        {
            trail=new int[0];carry=false;combo=0;
        }
        public void Tick(float secondsPassed)
        {
            if(started&&secondsPassed>0&&!Full)left=Math.Max(0,left-secondsPassed);
        }
        // -2 rejected, -1 valid partial stroke, otherwise the just-served menu slot.
        public int Pick(int cell,bool dragging)
        {
            if(cell<0||cell>=cells.Length||left<=0||Full)return -2;
            started=true;
            int n=trail.Length;
            if(n>0&&cell==trail[n-1])return -1;
            if(n>1&&cell==trail[n-2]){Array.Resize(ref trail,n-1);return -1;}
            int[] next=new int[n+1];
            trail.CopyTo(next,0);next[n]=cell;
            if(!Any(next))
            {
                if(dragging)return -2;
                Clear();next=new[]{cell};
                if(!Any(next))return -2;
            }
            trail=next;
            for(int i=0;i<menu.Length;i++)
            {
                if(recipes[menu[i]].ingredients.Length!=trail.Length||!Matches(i,trail))continue;
                if(served==0)specialtyFirst=menu[i]==specialty;
                served|=1<<i;
                combo=carry?combo+1:1;
                longest=Math.Max(longest,combo);
                trail=new[]{cell};
                carry=Any(trail);
                if(!carry)trail=new int[0];
                return i;
            }
            return -1;
        }
    }
}
