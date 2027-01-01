using System.Collections.Generic;
using Sanctuary.City;
using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    sealed class CityRescue
    {
        internal sealed class Person
        {
            public Vector3 start;
            public Vector2? room;
            public UnitData unit;
            public Transform model;
            public Fighter follower;
            public bool found,lost;
            public float elapsed;
            public RectTransform pin,sign;
            public Image progress;
        }
        readonly List<Person> people=new List<Person>();
        internal Vector3? FirstSite=>people.Count==0?(Vector3?)null:people[0].start;
        readonly Expedition trip;
        readonly ExpeditionUI ui;
        readonly BattleAssets assets;
        readonly CityBattlefield field;
        readonly Camera camera;
        readonly System.Random rng;

        public CityRescue(Expedition trip,BattleAssets assets,BattleData data,ExpeditionUI ui,Camera camera,int seed)
        {
            this.trip=trip;
            this.assets=assets;
            this.ui=ui;
            this.camera=camera;
            field=trip.CityField;
            rng=new System.Random(seed^0x6197A);
            int tier=Mathf.Clamp((trip.Level-1)/3,0,4);
            int count=rng.Next(tier>=2?1:0,tier+2);
            for(int i=0;i<count;i++)
            {
                var person=new Person{unit=LootRules.Hero(data,LootRules.RecruitStart+rng.Next(5))};
                person.unit.job="Civilian"; // Unarmed in the field. Card stats come from the original template.
                int roll=rng.Next(100);
                int kind=roll<60?0:roll<75?1:roll<90?2:3;
                if(!Place(person,kind) && !Place(person,0) && !Place(person,2))break;
                people.Add(person);
            }
        }

        bool Place(Person person,int kind)
        {
            var lots=field.Lots;
            int n=kind==2?field.Encounters.Count:lots.Count;
            int first=rng.Next(n);
            for(int j=0;j<n;j++)
            {
                int index=(first+j)%n;
                Vector2? room=null;
                Vector2 site;
                if(kind==2)
                {
                    var spawn=field.Encounters[index];
                    if(spawn.street==null)continue;
                    site=new Vector2(spawn.position.x,spawn.position.z)+Vector2.right*1.6f;
                }
                else
                {
                    var lot=lots[index];
                    if(kind==1)
                    {
                        if(lot.type!=CityPlan.Car)continue;
                        site=lot.At(0,lot.half.y+1);
                    }
                    else
                    {
                        if(lot.type<0 || lot.type>=CityPlan.BuildingCount ||
                            (kind==3 && CityPlan.Size(lot.type)<2))continue;
                        room=lot.center;
                        site=lot.At(0,kind==3?lot.half.y*.55f:0);
                    }
                }
                var point=new Vector3(site.x,.2f,site.y);
                if((point-trip.Entrance).sqrMagnitude<64 || !field.Free(point) ||
                    field.Indoors(point)!=room.HasValue || !field.Reachable(point))continue;
                bool near=false;
                foreach(var other in people)if((other.start-point).sqrMagnitude<36)near=true;
                if(near)continue;
                person.room=room;
                person.start=point;
                return true;
            }
            return false;
        }

        public void Step(Vector3 center,float dt)
        {
            Person nearest=null;
            float best=4;
            foreach(var p in people)
            {
                if(p.lost || p.follower!=null)continue;
                float d=(center-p.start).sqrMagnitude;
                bool visible=p.room.HasValue?field.InteriorCenter==p.room:
                    d<=18*18 && field.Clear(center,p.start);
                if(!p.found && visible)
                {
                    p.found=true;
                    p.model=assets.Spawn(p.unit,p.start,trip.transform,BattleAssets.CombatScale*.9f);
                    p.model.name="Survivor "+p.unit.id;
                    ui.DiscoverPerson(p);
                }
                if(!p.found)continue;
                if(p.model.gameObject.activeSelf!=visible)p.model.gameObject.SetActive(visible);
                if(visible && d<=best && field.Clear(center,p.start)){best=d;nearest=p;}
            }
            int slot=0;
            foreach(var p in people)
            {
                if(p.lost)continue;
                if(p.follower!=null)
                {
                    if(p.follower.Alive)Follow(p.follower,center,slot++,dt);
                    continue;
                }
                if(p!=nearest){p.elapsed=0;continue;}
                p.elapsed+=dt;
                if(p.elapsed<3)continue;
                p.follower=new Fighter(p.unit,p.model,trip.Level);
                trip.Combat.Escort(p.follower);
                ui.ItemNotice("救援成功，请护送幸存者撤离");
            }
        }

        void Follow(Fighter f,Vector3 center,int index,float dt)
        {
            if(dt<=0 || f.stun>0 || f.root>0)return;
            var pos=f.Pos;
            var side=Vector3.Cross(Vector3.up,trip.Heading);
            var goal=center-trip.Heading*(1.75f+.84f*(index/2))+side*(index%2==0?-.58f:.58f);
            float danger=16;
            foreach(var e in trip.Combat.enemies)
            {
                float d=(e.Pos-pos).sqrMagnitude;
                if(!e.Alive || d>=danger || !field.Clear(e.Pos,pos))continue;
                danger=d;
                goal=center+Vector3.ClampMagnitude(center-e.Pos,1.1f);
            }
            if(!field.Clear(center,goal))goal=center;
            if(!field.Clear(pos,goal))goal=field.Pursue(pos);
            float speed=(pos-center).sqrMagnitude>9?8:5;
            var next=field.Move(pos,Vector3.ClampMagnitude(goal-pos,speed*dt));
            if((next-pos).sqrMagnitude>.000001f)f.body.SetPositionAndRotation(next,Quaternion.LookRotation(next-pos));
        }

        bool AtExit(Fighter f)=>f.Alive && (f.Pos-trip.ExitCenter).sqrMagnitude<=64 &&
            field.CanReachShelter(f.Pos,trip.ExitCenter);

        public void Display(Vector3 center)
        {
            int ready=0;
            foreach(var p in people)
            {
                if(p.lost || !p.found)continue;
                if(p.follower!=null && !p.follower.Alive)
                {
                    p.lost=true;
                    p.pin.gameObject.SetActive(false);
                    p.sign.gameObject.SetActive(false);
                    ui.ItemNotice("幸存者遇难");
                    continue;
                }
                if(p.follower!=null && trip.Extracting && AtExit(p.follower))ready++;
                ui.PersonStatus(p,camera,center);
            }
            ui.EscortStatus(ready,trip.Combat.escorts.Count);
        }

        public void Extract(LootBag bag)
        {
            foreach(var f in trip.Combat.escorts)
                if(AtExit(f))bag.heroes.Add(f.data.id);
        }
    }

    public sealed partial class ExpeditionUI
    {
        readonly List<CityRescue.Person> people=new List<CityRescue.Person>();
        Text escortLabel;
        int escorted=-1,atExit=-1;
        internal void EscortStatus(int ready,int total)
        {
            if(!trip.Extracting)ready=-1;
            if(total==escorted && ready==atExit)return;
            escorted=total;
            atExit=ready;
            if(total==0)
            {
                if(escortLabel)escortLabel.transform.parent.gameObject.SetActive(false);
                return;
            }
            if(!escortLabel)
            {
                var panel=Plate(safe,"Escort",navy,-336,-300,320,68);
                panel.rectTransform.anchorMin=panel.rectTransform.anchorMax=new Vector2(.5f,1);
                escortLabel=Caption(panel.transform,"",27,Green,0,0,310);
            }
            escortLabel.transform.parent.gameObject.SetActive(true);
            escortLabel.color=ready<0 || ready==total?Green:Gold;
            escortLabel.text=ready<0?$"护送幸存者   {total}":ready==total?$"已到达撤离点   {total}":$"尚有 {total-ready} 人未到达";
        }
        internal void DiscoverPerson(CityRescue.Person p)
        {
            people.Add(p);
            p.pin=Disc(radar,"Survivor pin",Ink,0,0,34).rectTransform;
            Label(p.pin,"+",35,Green,0,1,38);
            player.SetAsLastSibling();
            p.sign=Node(safe,"Rescue",0,0,80,80);
            Disc(p.sign,"Back",Ink,0,0,78);
            p.progress=Disc(p.sign,"Rescue progress",Green,0,0,74);
            p.progress.type=Image.Type.Filled;
            p.progress.fillMethod=Image.FillMethod.Radial360;
            p.progress.fillOrigin=(int)Image.Origin360.Top;
            Disc(p.sign,"Inset",navy,0,0,61);
            Caption(p.sign,"!",46,Green,0,1,65);
        }

        internal void PersonStatus(CityRescue.Person p,Camera camera,Vector3 center)
        {
            bool waiting=p.follower==null;
            bool show=waiting && p.model.gameObject.activeSelf && (p.start-center).sqrMagnitude<225;
            p.sign.gameObject.SetActive(show);
            if(!show)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe,
                camera.WorldToScreenPoint(p.start+Vector3.up*1.6f),null,out var at);
            p.sign.anchoredPosition=at+Vector2.up*46;
            p.progress.fillAmount=p.elapsed/3;
        }

        void TrackPeople(Vector2 size)
        {
            foreach(var p in people)
            {
                if(p.lost)continue;
                var pos=p.follower==null?p.start:p.follower.Pos;
                var at=(new Vector2(pos.x,pos.z)-origin)*units;
                bool show=Mathf.Abs(at.x)<=size.x/2 && Mathf.Abs(at.y)<=size.y/2;
                p.pin.gameObject.SetActive(show);
                if(!show)continue;
                float gap=expanded?50:34;
                if(player.gameObject.activeSelf && (at-player.anchoredPosition).sqrMagnitude<gap*gap)
                    at.x=player.anchoredPosition.x+(at.x>0?-gap:gap);
                var limit=size*.5f-Vector2.one*17;
                p.pin.anchoredPosition=Vector2.Max(-limit,Vector2.Min(limit,at));
            }
        }
    }
}
