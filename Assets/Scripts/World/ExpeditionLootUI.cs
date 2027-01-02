using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI
    {
        Dictionary<string,Sprite> shelterDrops;
        internal Sprite ShelterDrop(int id)
        {
            if(shelterDrops==null)
            {
                shelterDrops=new Dictionary<string,Sprite>();
                foreach(var sprite in Resources.LoadAll<Sprite>("World/ShelterDrops"))
                    shelterDrops[sprite.name]=sprite;
            }
            shelterDrops.TryGetValue("ShelterDrop"+id,out var icon);
            return icon;
        }

        readonly Dictionary<Vector2,(Image icon,Image halo)> markers=new Dictionary<Vector2,(Image,Image)>();
        Image hack,progress,coreCount;
        Text coreText;
        RectTransform drop;
        CanvasGroup dropOpacity;
        Vector3 dropPoint;
        float dropStart;
        Camera hackCamera;
        Vector3 hackPoint;

        internal void MarkChest(Vector2 at,Sprite state,bool opened)
        {
            if(!markers.TryGetValue(at,out var mark))
            {
                mark.halo=Box(plan.transform,"Chest marker",Gold,0,0,32,32);
                mark.halo.sprite=circle;
                mark.icon=Box(mark.halo.transform,"Chest",Color.white,0,0,23,25);
                markers.Add(at,mark);
            }
            mark.halo.enabled=!opened;
            mark.icon.sprite=state;
            mark.icon.color=opened?new Color(.78f,.78f,.78f):Color.white;
        }

        void TrackChests(Vector2 size)
        {
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5);
            foreach(var entry in markers)
            {
                var halo=entry.Value.halo;
                var p=(entry.Key-origin)*units;
                bool visible=Mathf.Abs(p.x)<=size.x/2 && Mathf.Abs(p.y)<=size.y/2;
                if(halo.gameObject.activeSelf!=visible)halo.gameObject.SetActive(visible);
                if(!visible)continue;
                var limit=size*.5f-Vector2.one*(expanded?23:16);
                float separation=expanded?48:23;
                if(player.gameObject.activeSelf && (p-player.anchoredPosition).sqrMagnitude<separation*separation)
                    p.y+=p.y>0?-separation:separation;
                halo.rectTransform.anchoredPosition=Vector2.Max(-limit,Vector2.Min(limit,p));
                if(!halo.enabled)continue;
                halo.color=new Color(1,.71f,.16f,.26f+.38f*pulse);
                halo.rectTransform.sizeDelta=Vector2.one*(25+6*pulse)*(expanded?1.5f:1);
            }
        }

        internal void ShowHack(Camera camera,Vector3 point,float fraction)
        {
            if(!hack)
            {
                hack=Box(safe,"Hack",navy,0,0,116,116);
                hack.sprite=circle;
                progress=Box(hack.transform,"Progress",Green,0,0,110,110);
                progress.sprite=circle;
                progress.type=Image.Type.Filled;
                progress.fillMethod=Image.FillMethod.Radial360;
                progress.fillOrigin=(int)Image.Origin360.Top;
                Box(hack.transform,"Center",navy,0,0,88,88).sprite=circle;
                Label(hack.transform,"破解",28,White,0,0,88).font=home.chineseFont;
            }
            hackCamera=camera;
            hackPoint=point;
            hack.gameObject.SetActive(true);
            progress.fillAmount=fraction;
        }

        internal void HideHack()
        {
            if(hack)hack.gameObject.SetActive(false);
        }

        internal void PickedCore(Sprite sprite,long total)
        {
            if(!coreCount)
            {
                coreCount=Plate(safe,"Crystals",Bronze,-336,-299,320,70);
                Plate(coreCount.transform,"Inset",Ink,0,0,316,66);
                coreCount.rectTransform.anchorMin=coreCount.rectTransform.anchorMax=new Vector2(.5f,1);
                Box(coreCount.transform,"Crystal",White,-108,0,60,60).sprite=sprite;
                coreText=Label(coreCount.transform,"",30,Green,32,0,221);
            }
            coreText.text="x"+total.ToString("N0");
        }

        internal void ChestReward(Camera camera,Vector3 point,int reward,int material=-1,int count=0)
        {
            // The reward is in this run's bag. Only a confirmed return banks it.
            if(drop)trip.Art.Remove(drop.gameObject);
            hackCamera=camera;
            dropPoint=point;
            dropStart=Time.time;
            drop=Node(safe,"Mini drop",0,0,116,158);
            dropOpacity=drop.gameObject.AddComponent<CanvasGroup>();
            dropOpacity.blocksRaycasts=false;
            // A chest without a main reward still shows its material, never an empty label.
            if(count>0 && (reward==0 || reward==Supplies.First+material))
            {
                if(reward!=0)count++;
                reward=Supplies.First+material;
                material=-1;
            }
            if(reward==0)
            {
                Box(drop,"Empty",navy,0,0,126,61);
                Label(drop,"空箱",34,White).font=home.chineseFont;
            }
            else if(Supplies.IsItem(reward))
            {
                int i=reward-Supplies.First;
                Supplies.Icon(drop,i,0,15,130);
                Box(drop,"Name",navy,0,-70,208,47);
                string name=Supplies.Names[i]+(material<0 && count>1?" x"+count:"");
                Label(drop,name,30,Gold,0,-70,206).font=Supplies.Font;
            }
            else if(LootRules.HeroReward(reward))
            {
                var art=Node(drop,"Hero mini",0,0,108,158).gameObject.AddComponent<RawImage>();
                Home.WarehouseUI.BindHero(art,reward);
                Box(drop,"Level",navy,24,65,60,30);
                Label(drop,"Lv.1",22,Gold,24,65,60);
            }
            else
            {
                var art=Box(drop,"Shelter mini",White,0,0,118,158);
                art.sprite=ShelterDrop(reward);
            }
            if(material>=0)
            {
                Box(drop,"Chest materials",navy,0,-120,208,44);
                Label(drop,Supplies.Names[material]+" x"+count,28,Green,0,-120,206).font=Supplies.Font;
            }
            UpdateDrop();
        }

        void UpdateDrop()
        {
            float age=Time.time-dropStart;
            if(age>=1.85f){trip.Art.Remove(drop.gameObject);drop=null;return;}
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe,hackCamera.WorldToScreenPoint(dropPoint),null,out var at);
            float rise=Mathf.SmoothStep(0,1,age/.32f);
            float collect=Mathf.SmoothStep(0,1,(age-1.45f)/.4f);
            drop.anchoredPosition=Vector2.Lerp(at+Vector2.up*(105+126*rise+5*Mathf.Sin(age*6)),Vector2.zero,collect);
            drop.localScale=Vector3.one*((.55f+.45f*rise)*(1-.8f*collect));
            dropOpacity.alpha=1-collect;
        }

        void UpdateLootUI()
        {
            if(drop)UpdateDrop();
            if(!hack || !hack.gameObject.activeSelf)return;
            if(!trip.Exploring){HideHack();return;}
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe,hackCamera.WorldToScreenPoint(hackPoint),null,out var at);
            hack.rectTransform.anchoredPosition=at+Vector2.up*172;
        }
    }
}
