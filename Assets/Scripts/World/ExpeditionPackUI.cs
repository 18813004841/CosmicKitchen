using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI
    {
        RectTransform pack,wheel,guide,tip;
        Image shade;
        readonly Image[] sockets=new Image[Supplies.Count];
        readonly Text[] quantities=new Text[Supplies.Count];
        static readonly int[] Timed={3,4,5,Supplies.Rage,Supplies.Cloak,Supplies.Barrier,Supplies.Magnet};
        readonly Text[] durations=new Text[Timed.Length];
        Text title,effect,instruction,paused;
        int aimed=-1;
        float previousScale;
        internal bool HoldingPack=>wheel && wheel.gameObject.activeSelf;

        Image Disc(Transform parent,string name,Color color,float x,float y,float diameter)
        {
            var image=Box(parent,name,color,x,y,diameter,diameter);
            image.sprite=circle;
            return image;
        }

        Text PackText(Transform parent,string text,int size,Color color,float y)
        {
            var label=Label(parent,text,size,color,0,y,420);
            label.font=Supplies.Font;
            return label;
        }

        void CreatePack()
        {
            pack=Node(safe,"Field pack",448,-402,138,138);
            pack.anchorMin=pack.anchorMax=new Vector2(.5f,1);
            var button=pack.gameObject.AddComponent<RawImage>();
            button.color=ColorOf(0xD2C3AC);
            button.texture=Resources.Load<Texture2D>("Home/FieldPack");
            pack.gameObject.AddComponent<WorldPack>().ui=this;
            for(int i=0;i<Timed.Length;i++)
            {
                var buff=Disc(pack,"Buff",navy,-111-i*105,0,84);
                Supplies.Icon(buff.transform,Timed[i],0,0,76);
                durations[i]=Label(buff.transform,"",26,Gold,0,-52,100);
                buff.gameObject.SetActive(false);
            }
            shade=Box(safe,"Paused backdrop",new Color(.01f,.025f,.055f,.63f),0,0,6000,6000);
            shade.raycastTarget=true;
            shade.gameObject.SetActive(false);
            wheel=Node(pack,"Wheel",0,0,0,0);
            wheel.gameObject.SetActive(false);
            void Sector(float radius,Color color)
            {
                var fan=Disc(wheel,"Fan",color,0,0,radius*2);
                fan.type=Image.Type.Filled;
                fan.fillMethod=Image.FillMethod.Radial360;
                fan.fillOrigin=(int)Image.Origin360.Top;
                fan.fillAmount=90/360f;
                fan.rectTransform.localRotation=Quaternion.Euler(0,0,129);
            }
            Sector(874,new Color(.13f,.10f,.08f,.83f));
            Sector(656,new Color(.59f,.43f,.26f,.7f));
            Sector(650,new Color(.09f,.08f,.07f,.87f));
            Sector(485,new Color(.59f,.43f,.26f,.7f));
            Sector(479,new Color(.09f,.08f,.07f,.87f));
            guide=Box(wheel,"Aim",Gold,0,0,0,5).rectTransform;
            guide.pivot=new Vector2(0,.5f);
            foreach(int side in new[]{-1,1})
            {
                var arrow=Box(guide,"Arrow",Gold,-16,side*10,40,7).rectTransform;
                arrow.anchorMin=arrow.anchorMax=new Vector2(1,.5f);
                arrow.localRotation=Quaternion.Euler(0,0,-side*32);
            }
            for(int i=0;i<sockets.Length;i++)
            {
                if(!Supplies.Usable(i))continue;
                var rim=Disc(wheel,"Item "+i,Bronze,0,0,152);
                sockets[i]=rim;
                Disc(rim.transform,"Inset",navy,0,0,142);
                Supplies.Icon(rim.transform,i,0,0,135);
                Disc(rim.transform,"Badge rim",Bronze,51,-55,60);
                var badge=Disc(rim.transform,"Quantity",ColorOf(0x191410),51,-55,54);
                quantities[i]=Label(badge.transform,"",27,White,0,0,54);
                quantities[i].resizeTextForBestFit=true;
                quantities[i].resizeTextMaxSize=27;
            }
            paused=PackText(Box(wheel,"Paused",navy,-117,295,354,62).transform,"已暂停",30,Gold,0);
            tip=Box(wheel,"Detail",Gold,-131,-415,388,176).rectTransform;
            var inner=Box(tip,"Inset",navy,0,0,384,172).transform;
            title=PackText(inner,"",36,Gold,51);
            effect=PackText(inner,"",30,Green,0);
            instruction=PackText(inner,"",26,White,-49);
            var center=Node(wheel,"Center",0,0,138,138).gameObject.AddComponent<RawImage>();
            center.texture=button.texture;
            center.color=button.color;
            center.raycastTarget=false;
        }

        internal bool OpenPack()
        {
            if(!trip.Exploring || expanded || HoldingPack || ArenaPaused)return false;
            previousScale=Time.timeScale;
            Time.timeScale=0;
            stick.gameObject.SetActive(false);
            shade.gameObject.SetActive(true);
            shade.transform.SetAsLastSibling();
            pack.SetAsLastSibling();
            wheel.gameObject.SetActive(true);
            int total=0;
            for(int i=0;i<sockets.Length;i++)
            {
                if(!sockets[i])continue;
                int count=trip.AvailableSupply(i);
                sockets[i].gameObject.SetActive(count>0);
                if(count>0)total++;
                quantities[i].text=count.ToString();
            }
            // Three inner, five middle and six outer slots, including one exploration tool.
            int index=0;
            foreach(int i in Supplies.Equipment)
            {
                if(!sockets[i] || !sockets[i].gameObject.activeSelf)continue;
                int first=index<3?0:index<8?3:8;
                int n=Mathf.Min(total-first,first==0?3:first==3?5:6);
                float angle=(index-first-(n-1)*.5f)*(first==0?30:first==3?17:13)*Mathf.Deg2Rad;
                if(first==8)angle+=11*Mathf.Deg2Rad;
                sockets[i].rectTransform.anchoredPosition=new Vector2(-Mathf.Cos(angle),-Mathf.Sin(angle))*(first==0?332:first==3?555:786);
                index++;
            }
            paused.text=total>0?"Ⅱ  已暂停":"已暂停 · 暂无道具";
            AimPack(Vector2.zero);
            return true;
        }

        internal void AimPack(Vector2 point)
        {
            aimed=-1;
            float nearest=112*112;
            for(int i=0;i<sockets.Length;i++)
            {
                if(!sockets[i] || !sockets[i].gameObject.activeSelf)continue;
                float distance=(point-sockets[i].rectTransform.anchoredPosition).sqrMagnitude;
                if(distance<nearest){nearest=distance;aimed=i;}
            }
            for(int i=0;i<sockets.Length;i++)
            {
                if(!sockets[i])continue;
                sockets[i].color=i==aimed?Gold:Bronze;
                sockets[i].transform.localScale=Vector3.one*(i==aimed?1.15f:1);
            }
            guide.gameObject.SetActive(aimed>=0);
            tip.gameObject.SetActive(aimed>=0);
            if(aimed<0)return;
            var vector=sockets[aimed].rectTransform.anchoredPosition;
            guide.sizeDelta=new Vector2(vector.magnitude-98,5);
            guide.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(vector.y,vector.x)*Mathf.Rad2Deg);
            title.text=Supplies.Names[aimed];
            effect.text=Supplies.Effects[aimed];
            instruction.text=!Supplies.Healing(aimed)?"松手使用":
                trip.Combat.party.Exists(f=>f.Alive && f.hp<f.Max)?"松手使用":"生命已满";
        }

        internal void ClosePack(bool use)
        {
            Time.timeScale=previousScale;
            wheel.gameObject.SetActive(false);
            shade.gameObject.SetActive(false);
            if(stick)stick.gameObject.SetActive(true);
            if(use && aimed>=0)trip.UseSupply(aimed);
            aimed=-1;
        }

        Text itemNotice;
        float noticeEnd;
        internal void ClearItemNotice()
        {
            if(itemNotice)itemNotice.transform.parent.gameObject.SetActive(false);
        }
        internal void ItemNotice(string message)
        {
            if(!itemNotice)
            {
                var panel=Plate(safe,"Item feedback",navy,0,344,590,78);
                itemNotice=Caption(panel.transform,"",32,Cream,0,0,560);
            }
            itemNotice.text=message;
            itemNotice.transform.parent.gameObject.SetActive(true);
            noticeEnd=Time.unscaledTime+1.6f;
        }

        void UpdateBuffs()
        {
            if(itemNotice && Time.unscaledTime>=noticeEnd)itemNotice.transform.parent.gameObject.SetActive(false);
            if(!pack || !trip.Exploring || trip.Combat.party.Count==0)return;
            var hero=trip.Combat.party[0];
            int visibleCount=0;
            for(int i=0;i<Timed.Length;i++)
            {
                float time=i==0?hero.bootsTime:i==1?hero.swordTime:i==2?hero.guardTime:
                    i==3?hero.rageTime:i==4?hero.cloakTime:i==5?(hero.shield>0?hero.shieldTime:0):trip.MagnetTime;
                var root=durations[i].transform.parent.gameObject;
                bool visible=time>0 && !HoldingPack;
                if(root.activeSelf!=visible)root.SetActive(visible);
                if(visible)
                {
                    ((RectTransform)root.transform).anchoredPosition=new Vector2(-120-105*visibleCount++,0);
                    durations[i].text=Mathf.CeilToInt(time)+"s";
                }
            }
        }
    }
}
