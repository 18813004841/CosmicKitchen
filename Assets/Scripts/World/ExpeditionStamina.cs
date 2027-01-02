using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class Expedition
    {
        public float Stamina {get;private set;}
        public const int Minute=60;
        const float ExhaustedScale=.3f;
        float StaminaScale=>Stamina>0?1:ExhaustedScale;
        int mealWave;
        internal bool FreeRations=>deployed?Practice:IsArena && home.Loot.ArenaRemaining==0;
        internal bool CanPack=>FreeRations || (home.Loot.supplies[Supplies.Food]>=selected.Count &&
            home.Loot.supplies[Supplies.Water]>=selected.Count);

        void StartRations(bool supplied)
        {
            Stamina=supplied?3*Minute:Minute;
            if(supplied && !Practice)SpendMeal(selected.Count);
        }

        // Validate both stocks before calling. On the field, use pickups before stored supplies.
        void SpendMeal(int count)
        {
            void Spend(int item)
            {
                int carried=loot==null?0:Mathf.Min(count,loot.Bag.supplies[item]);
                if(carried>0)loot.Bag.supplies[item]-=carried;
                home.Loot.supplies[item]-=count-carried;
            }
            Spend(Supplies.Food);
            Spend(Supplies.Water);
            home.Save();
        }

        void TickStamina(float dt)
        {
            // Intermission time belongs to the portal, including the walk back to it.
            float rest=IsArena?Waves.PortalTime:0;
            Stamina=Mathf.Max(0,Stamina-Mathf.Max(0,dt-rest));
            foreach(var f in Combat.party)f.staminaScale=StaminaScale;
            ui.ShowStamina();
        }

        internal int MealCost
        {
            get
            {
                int count=0;
                foreach(var hero in Combat.party)if(hero.Alive)count++;
                return count;
            }
        }
        internal bool AlreadyAte=>mealWave==Waves.Wave;
        internal int Rations(int item)=>loot.Bag.supplies[item]+home.Loot.supplies[item];
        internal bool CanRefill(int cost)=>!AlreadyAte && cost>0 && (Practice ||
            Rations(Supplies.Food)>=cost && Rations(Supplies.Water)>=cost);

        internal void Refill()
        {
            if(!IsArena || !Exploring || leaving || ui.HoldingPack || ui.ArenaPaused || !InPortal)return;
            int cost=MealCost;
            if(!CanRefill(cost))return;
            if(!Practice)SpendMeal(cost);
            mealWave=Waves.Wave;
            Stamina+=2*Minute;
            TickStamina(0);
            ui.RefreshPortalMeals(true);
        }
    }

    public sealed partial class ExpeditionUI
    {
        Image staminaFill;
        Text staminaValue;
        int shownSeconds=-1;
        float staminaPeak=3*Expedition.Minute;
        Button mealButton;
        int mealWave,mealCount=-1,foodStock,waterStock;

        void ShowRations()
        {
            int cost=trip.Selection.Count;
            if(cost==0 || trip.Exploring)return;
            var shade=Box(picker,"Rations",new Color(.025f,.018f,.012f,.83f),0,0,5000,5000);
            shade.raycastTarget=true;
            var frame=Plate(shade.transform,"Frame",Bronze,0,0,942,1012);
            var panel=Plate(frame.transform,"Panel",Ink,0,0,934,1004).transform;
            Caption(panel,"出战补给",52,Cream,0,415,800);
            Caption(panel,trip.FreeRations?"练习模式 · 补给不消耗库存":$"出战 {cost} 人   每人消耗 1 份粮食和 1 份净化水",32,Gold,0,334,870);
            Row(Supplies.Food,198);
            Row(Supplies.Water,40);
            Caption(panel,trip.CanPack?"补给出战 03:00    不补给 01:00":"补给不足，可不补给出战 01:00",40,trip.CanPack?Green:Gold,0,-108,860);
            Caption(panel,"耐力耗尽后移速和攻击力降低 70%",30,Cream,0,-185,898);
            Caption(panel,trip.IsArena?"每波结束可在中央传送阵补给一次，增加 2 分钟":"进入外界后无法中途补给",29,Gold,0,-244,840);
            SteelButton(panel,"返回编队",-309,414,220,92,32,Close);
            SteelButton(panel,"不补给出战",-218,-384,382,124,37,()=>Depart(false));
            SteelButton(panel,"补给出战",218,-384,402,124,38,()=>Depart(true),true).interactable=trip.CanPack;
            void Depart(bool supplied)
            {
                if(supplied && !trip.CanPack)return;
                Close();
                trip.Deploy(supplied);
            }
            void Close()
            {
                shade.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(shade.gameObject);else DestroyImmediate(shade.gameObject);
            }
            void Row(int item,float y)
            {
                int stock=home.Loot.supplies[item];
                var row=Plate(panel,Supplies.Names[item],ColorOf(0x382E24),0,y,846,138).transform;
                Supplies.Icon(row,item,-352,0,106);
                Caption(row,Supplies.Names[item],36,Cream,-186,0,182);
                Caption(row,trip.FreeRations?"免费":$"库存 {stock}",31,White,50,0,204);
                Caption(row,$"需要 {cost}",32,trip.FreeRations || stock>=cost?Green:Gold,284,0,226);
            }
        }

        void BuildStamina(RectTransform top)
        {
            var panel=Plate(top,"Stamina",navy,-336,-77,350,80).transform;
            staminaValue=Caption(panel,"",28,Cream,0,13,340);
            var track=Box(panel,"Track",Bronze,0,-17,302,13).rectTransform;
            staminaFill=Box(track,"Remaining",Green,0,0,302,13);
            var rt=staminaFill.rectTransform;
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,.5f);
            ShowStamina();
        }

        internal void ShowStamina()
        {
            int seconds=Mathf.CeilToInt(trip.Stamina);
            if(seconds==shownSeconds)return;
            shownSeconds=seconds;
            staminaPeak=Mathf.Max(staminaPeak,seconds);
            staminaValue.text=seconds==0?"疲惫  移速和攻击 -70%":$"耐力   {seconds/60:00}:{seconds%60:00}";
            staminaFill.rectTransform.sizeDelta=new Vector2(302*seconds/staminaPeak,13);
            staminaValue.color=staminaFill.color=seconds<=30?ColorOf(0xFF806D):seconds<=60?Gold:Green;
        }

        void BuildPortalMeals()
        {
            mealButton=SteelButton(portalReturn.transform,"补给",0,-132,592,126,31,trip.Refill);
            Supplies.Icon(mealButton.transform,Supplies.Food,-226,0,80,false).raycastTarget=false;
            Supplies.Icon(mealButton.transform,Supplies.Water,226,0,80,false).raycastTarget=false;
            mealButton.GetComponentInChildren<Text>().rectTransform.sizeDelta=new Vector2(380,100);
        }

        internal void RefreshPortalMeals(bool force=false)
        {
            int count=trip.MealCost,food=trip.Rations(Supplies.Food),water=trip.Rations(Supplies.Water);
            if(!force && mealWave==trip.Waves.Wave && mealCount==count && foodStock==food && waterStock==water)return;
            mealWave=trip.Waves.Wave;mealCount=count;foodStock=food;waterStock=water;
            mealButton.interactable=trip.CanRefill(count);
            var label=mealButton.GetComponentInChildren<Text>();
            string cost=trip.Practice?"免费":$"粮食 {food}/{count}   水 {water}/{count}";
            label.text=trip.AlreadyAte?"本波已补给":(mealButton.interactable?"补给 +120秒":"补给不足")+"\n"+cost;
            label.color=trip.AlreadyAte?Green:mealButton.interactable?Cream:Gold;
        }
    }
}
