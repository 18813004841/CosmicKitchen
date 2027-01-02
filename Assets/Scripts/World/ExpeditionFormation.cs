using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    public sealed partial class Expedition
    {
        const float FormationRadius=1.25f;
        Material formationInk;
        Transform formationGuide;

        void CreateFormationGuide()
        {
            formationGuide=Child("Formation center");
            formationGuide.SetParent(squad,false);
            formationGuide.localPosition=Vector3.up*.045f;
            formationGuide.localRotation=Quaternion.Euler(90,0,0);
            formationGuide.localScale=Vector3.one*(FormationRadius*5.6f);
            formationGuide.gameObject.AddComponent<MeshFilter>().sharedMesh=displayMesh;
            formationInk=new Material(Resources.Load<Shader>("World/FormationGuide"));
            formationGuide.gameObject.AddComponent<MeshRenderer>().sharedMaterial=formationInk;
        }

        // Goals are relative to the player-controlled squad, never pursuit destinations.
        readonly Vector3[] goals=new Vector3[Limit];
        readonly List<Vector3> threats=new List<Vector3>();
        float formationTimer;
        int formationSize;
        static readonly Vector3[] slots=BuildSlots();

        static Vector3[] BuildSlots()
        {
            var points=new Vector3[25];
            for(int i=0;i<12;i++)
            {
                var axis=Quaternion.Euler(0,30*i,0)*Vector3.forward;
                points[1+i]=axis*.78f;
                points[13+i]=axis*FormationRadius;
            }
            return points;
        }

        void UpdateFormation(Vector3 center,float dt)
        {
            var party=Combat.party;
            formationGuide.localRotation=Quaternion.LookRotation(Heading)*Quaternion.Euler(90,0,0);
            // A forward-facing arrow needs extra clearance above the front row's health bars.
            formationInk.SetFloat("_ArrowDistance",1.55f+Mathf.Max(0,Heading.z));
            formationTimer-=dt;
            if(formationTimer<=0 || formationSize!=party.Count)
            {
                formationTimer=.16f;
                formationSize=party.Count;
                threats.Clear();
                float radius=Mathf.Min(8,home.enemyAlertRadius);
                if(party.Count>1)
                    foreach(var enemy in Combat.enemies)
                    {
                        if(!enemy.Alive || (enemy.Pos-center).sqrMagnitude>radius*radius)continue;
                        if(CityField && !CityField.Clear(center,enemy.Pos))continue;
                        threats.Add(enemy.Pos-center);
                    }
                for(int i=0;i<party.Count;i++)
                {
                    var hero=party[i];
                    goals[i]=threats.Count==0 ? (party.Count==1?Vector3.zero:offsets[hero.body])
                        : ChooseSlot(center,hero,i);
                }
            }
            for(int i=0;i<party.Count;i++)
            {
                var hero=party[i];
                var local=hero.body.localPosition;
                var goal=Vector3.ClampMagnitude(goals[i],FormationRadius);
                if(CityField)
                {
                    // Pull a blocked slot inward at doors instead of crossing a wall.
                    if(!CityField.Clear(center,center+local))local=Vector3.zero;
                    while(goal.sqrMagnitude>.01f && !CityField.Clear(center,center+goal))goal*=.5f;
                }
                float step=hero.stun>0 || hero.root>0?0:dt*4.2f*hero.staminaScale*(hero.slow>0?1-hero.slowRate:1);
                var target=Vector3.MoveTowards(local,goal,step);
                if(CityField)
                {
                    if(!CityField.Clear(center+local,center+target) || !CityField.Clear(center,center+target))
                        target=Vector3.MoveTowards(local,Vector3.zero,step);
                    hero.body.localPosition=target;
                }
                else if(IsArena)hero.body.position=ArenaPoint(center+target,.65f);
                else if(target!=local)
                {
                    var p=scenery.Move(center+local,target-local);
                    p.x=Mathf.Clamp(p.x,.75f-Width/2,Width/2-.75f);
                    p.z=Mathf.Clamp(p.z,.75f-Depth/2,Depth/2-.75f);
                    hero.body.position=center+Vector3.ClampMagnitude(p-center,FormationRadius);
                }
            }
        }

        Vector3 ChooseSlot(Vector3 center,Fighter hero,int index)
        {
            bool melee=hero.data.job=="Warrior" || hero.data.id==1001;
            bool support=hero.data.job=="Healer" || hero.data.job=="Warlock";
            var current=hero.body.localPosition;
            if(hero.root>0 || hero.stun>0)return current;
            float best=float.NegativeInfinity;
            var result=Vector3.zero;
            foreach(var slot in slots)
            {
                float score=-.16f*(slot-current).magnitude;
                for(int j=0;j<index;j++)
                    score-=12*Mathf.Max(0,.9f-(slot-goals[j]).magnitude);
                float nearest=float.MaxValue,pressure=0;
                foreach(var threat in threats)
                {
                    float distance=(slot-threat).magnitude;
                    nearest=Mathf.Min(nearest,distance);
                    pressure+=Mathf.Max(0,8-distance);
                    if(melee && distance<=hero.data.range)score+=2;
                }
                pressure/=threats.Count;
                if(melee)
                    score+=pressure-2*Mathf.Abs(nearest-1.55f);
                else
                {
                    // Avoid a flanker within striking distance, then prefer the
                    // side opposite the larger group over a sideways sidestep.
                    score+=Mathf.Min(nearest,3f)*1.35f-pressure*1.45f;
                    if(!support)score-=3*Mathf.Max(0,nearest-hero.data.range+.2f);
                }
                if(score<=best)continue;
                if(CityField && !CityField.Clear(center,center+slot))continue;
                if(scenery && (scenery.Move(center,slot)-center-slot).sqrMagnitude>.001f)continue;
                best=score;
                result=slot;
            }
            return result;
        }
    }
}
