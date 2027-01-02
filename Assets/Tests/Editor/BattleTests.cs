using System;
using UnityEngine;
using Sanctuary.World;

namespace Sanctuary.Home.Editor
{
    public static class BattleTests
    {
        static void Check(bool ok,string why)
        {
            if(!ok)throw new Exception(why);
        }

        [UnityEditor.MenuItem("Tools/Sanctuary/Test battle")]
        public static void Run()
        {
            var data=BattleData.Load();
            var assets=Resources.Load<BattleAssets>("BattleAssets");
            Check(data.units.Length==47,"V3 roster");
            CheckLevelGaps(data);
            CheckFeedback(data);
            CheckEnemyShots(data);
            foreach(var d in data.units)
            {
                var root=new GameObject("Test "+d.id);
                try
                {
                    var battle=new Battle(root.AddComponent<BattleView>());
                    Fighter Add(UnitData u,float x)
                    {
                        var f=new Fighter(u,assets.Spawn(u,Vector3.right*x,root.transform),1);
                        battle.Add(f);
                        return f;
                    }
                    var caster=Add(d,0);
                    var other=Add(data.Get(caster.Hero?2005:1001),1);
                    other.cooldown=100;
                    var ally=Add(data.Get(1001),-.5f);
                    ally.cooldown=100;
                    ally.hp=100;
                    if(!caster.Hero)ally.body.position=Vector3.left*10;
                    var extra=d.id==1001?Add(data.Get(2005),2):null;
                    bool enemyGraphic=false;
                    var profiles=new System.Collections.Generic.List<Vector3>();
                    for(int step=0;step<15;step++)
                    {
                        battle.Step(.05f);
                        var fx=root.transform.Find("Hero effects");
                        if(step==0)
                        {
                            Check(fx && fx.GetComponent<MeshFilter>().sharedMesh.vertexCount>0 &&
                                fx.GetComponent<MeshRenderer>().sharedMaterial.mainTexture,"Skill art "+d.id);
                            if(!caster.Hero)Check(fx.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_EnemyTex"),
                                "Enemy atlas "+d.id);
                        }
                        if(!caster.Hero && !enemyGraphic)
                        {
                            fx.GetComponent<MeshFilter>().sharedMesh.GetUVs(0,profiles);
                            int profile=d.id==3006?6:d.id==2003?2:5;
                            enemyGraphic=profiles.Exists(v=>v.z==profile);
                        }
                    }
                    Check(caster.Hero || enemyGraphic,"Missing enemy skill geometry "+d.id);
                    Check(caster.cooldown>0,"Did not cast "+d.id);
                    if(d.job=="Healer")Check(ally.hp>100,"Healing "+d.id);
                    else if(d.job=="Warlock")
                    {
                        Check(ally.blessing==d && ally.Max>ally.data.hp,"Blessing "+d.id);
                        ally.Tick(13);
                        Check(ally.blessing==null && Mathf.Abs(ally.hp-100)<.01f,"Expiry "+d.id);
                    }
                    else Check(other.hp<other.Max,"No hit "+d.id);
                    if(extra!=null)
                    {
                        float expected=other.Max-160/1.35f;
                        Check(Mathf.Abs(other.hp-expected)<.01f && Mathf.Abs(extra.hp-expected)<.01f,"Piercing");
                        caster.cooldown=100;
                        battle.Step(d.range/d.velocity);
                        caster.cooldown=0;
                        battle.Step(d.range/d.velocity+.01f);
                        Check(other.hp<expected && extra.hp<expected,"Reused projectile must hit both targets again");
                    }
                    {
                        var view=root.GetComponent<BattleView>();
                        view.UpdateEffects(5);
                        view.UpdateEffects(0);
                        Check(!root.transform.Find("Hero effects").GetComponent<MeshRenderer>().enabled,
                            "Skill cleanup "+d.id);
                    }
                    switch(d.id)
                    {
                        case 1016:
                            Check(Mathf.Abs(ally.hp-251.2f)<.01f,"Light rescue below 30% HP");
                            Check(caster.cooldown>5 && caster.cooldown<=6,"Healer cast interval");
                            break;
                        case 1017: Check(other.Ratio<1,"Drain");break;
                        case 1018: Check(ally.shield>0,"Shield");break;
                        case 1019: float hp=ally.hp;ally.Tick(1);Check(ally.hp>hp,"Regeneration");break;
                        case 1020: Check(ally.cooldown<80,"Cooldown reduction");break;
                        case 1021: Check(ally.Attack>100 && ally.Recovery>1,"Fury");break;
                        case 1022: Check(ally.Armor>36 && ally.reduction>0,"Protection");break;
                    }
                    if(d.id==1003)
                    {
                        float before=other.hp;
                        other.Tick(3);
                        Check(Mathf.Abs(before-other.hp-3*caster.Attack*d.a/1.35f)<.01f,"Corrosion");
                    }
                    if(d.id==1007)
                    {
                        float first=other.Max-other.hp;
                        Check(caster.Strike(other,d.power)>first,"Burn marks");
                    }
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            Debug.Log("BATTLE TESTS PASSED: 47");
        }

        static void CheckLevelGaps(BattleData data)
        {
            for(int level=1;level<=ShelterBoard.MaxLevel;level++)
            {
                var hero=new Fighter(data.Get(1001),null,level);
                float previous=0;
                for(int gap=0;gap<=2 && level+gap<=ShelterBoard.MaxLevel;gap++)
                {
                    var zombie=new Fighter(data.Get(3001),null,level+gap);
                    // Both have the same attack interval. Give the hero the opening hit.
                    float hits=Mathf.Ceil(zombie.Max/(hero.Attack*hero.data.power*100/(100+zombie.Armor)));
                    float cost=(hits-1)*zombie.Attack*zombie.data.power*100/(100+hero.Armor)/hero.Max;
                    Check(cost>previous,"Increasing threat at level "+level+" gap "+gap);
                    if(gap==0)Check(cost<.5f,"Same-level zombie remains beatable");
                    if(gap==2 && level==1)Check(cost>=1,"Starter cannot tank a level 3 zombie");
                    previous=cost;
                }
            }
        }

        static void CheckEnemyShots(BattleData data)
        {
            foreach(int id in new[]{2001,2002,2004,3006})
            {
                var root=new GameObject("Enemy shot");
                try
                {
                    var battle=new Battle(root.AddComponent<BattleView>());
                    Fighter Add(int unit,float x)
                    {
                        var actor=new GameObject("Actor").transform;
                        actor.SetParent(root.transform);
                        actor.position=Vector3.right*x;
                        var f=new Fighter(data.Get(unit),actor,1);
                        battle.Add(f);
                        return f;
                    }
                    var attacker=Add(id,0);
                    var hero=Add(1001,attacker.data.range-.1f);
                    hero.cooldown=20;
                    battle.Step(.03f);
                    Check(attacker.AttackHold>0,"Attack movement lock "+id);
                    hero.body.position+=new Vector3(7,0,4);
                    battle.Step(1);
                    Check(hero.hp<hero.Max && attacker.AttackHold==0,"Follow beyond range "+id);
                    float remaining=hero.hp;
                    attacker.cooldown=0;
                    battle.Step(.05f);
                    Check(attacker.cooldown<=0 && hero.hp==remaining,"Cannot launch out of range "+id);
                    hero.body.position=Vector3.right*2;
                    battle.Step(.02f);
                    battle.ClearPath=(a,b)=>false;
                    battle.Step(.45f);
                    Check(hero.hp==remaining,"Walls still stop enemy shots "+id);
                }
                finally {UnityEngine.Object.DestroyImmediate(root);}
            }
        }

        static void CheckFeedback(BattleData data)
        {
            var root=new GameObject("Combat feedback test");
            try
            {
                var view=root.AddComponent<BattleView>();
                var body=new GameObject("Target").transform;
                body.SetParent(root.transform);
                var f=new Fighter(data.Get(1001),body,1);
                view.Register(f);
                UnityEngine.UI.Text[] Values()=>root.GetComponentsInChildren<UnityEngine.UI.Text>();
                bool Has(string value)=>Array.Exists(Values(),text=>text.text==value);
                f.Heal(30);
                Check(Values().Length==0,"No overheal popup");
                f.shield=20;
                f.Hurt(15,1);
                Check(Values().Length==1 && Has("-15") && f.hp==f.Max,"Shield only");
                view.UpdateEffects(1);
                f.Hurt(35,1);
                f.Hurt(10,1);
                f.Heal(500);
                Check(Values().Length==3 && Has("-5") && Has("-40") && Has("+40"),
                    "Shield split, merged health loss and actual recovery");
                view.UpdateEffects(.05f);
                Check(body.localScale.y<1 && body.position==Vector3.zero,"Hit pose without displacement");
                var pos=Values()[0].transform.position;
                view.UpdateEffects(0);
                Check(Values()[0].transform.position==pos,"Pause floating feedback");
                view.UpdateEffects(1);
                Check(body.localScale==Vector3.one && Values().Length==0,"Recover pose and retire popups");
                f.hp=9;
                f.Hurt(200,1);
                view.UpdateEffects(.04f);
                view.Unregister(f,false);
                var last=Values()[0].transform.position;
                body.position=Vector3.right*12;
                view.UpdateEffects(.05f);
                Check(Has("-9") && body.localScale==Vector3.one &&
                    Mathf.Abs(Values()[0].transform.position.x-last.x)<.1f,"Lethal value stays at death site");
                Check(root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length==3,"Reuse floating text");
            }
            finally {UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
