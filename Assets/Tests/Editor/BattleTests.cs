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
                    for(int step=0;step<15;step++)battle.Step(.05f);
                    Check(caster.cooldown>0,"Did not cast "+d.id);
                    if(d.job=="Healer")Check(ally.hp>100,"Healing "+d.id);
                    else if(d.job=="Warlock")
                    {
                        Check(ally.blessing==d && ally.Max>1100,"Blessing "+d.id);
                        ally.Tick(13);
                        Check(ally.blessing==null && Mathf.Abs(ally.hp-100)<.01f,"Expiry "+d.id);
                    }
                    else Check(other.hp<other.Max,"No hit "+d.id);
                    if(extra!=null)
                    {
                        float expected=700-160/1.35f;
                        Check(Mathf.Abs(other.hp-expected)<.01f && Mathf.Abs(extra.hp-expected)<.01f,"Piercing");
                    }
                    switch(d.id)
                    {
                        case 1016: Check(ally.hp>450,"Light rescue");break;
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
    }
}
