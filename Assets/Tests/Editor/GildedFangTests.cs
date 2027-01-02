using System;
using System.Linq;
using UnityEngine;
using Sanctuary.World;

public static class GildedFangTests
{
    [UnityEditor.MenuItem("Tools/Sanctuary/Test Gilded Fang")]
    public static void Run()
    {
        var root=new GameObject("Gilded Fang combat test");
        try
        {
            var assets=Resources.Load<BattleAssets>("BattleAssets");
            var battle=new Battle(root.AddComponent<BattleView>());
            var data=new UnitData{kind="Monster",model="GildedFang",element="金",hp=1000,attack=30,
                power=1,range=1.65f,cd=2};
            var beast=new Fighter(data,assets.Spawn(data,Vector3.zero,root.transform,BattleAssets.CombatScale),1);
            var heroData=BattleData.Load().Get(1001).Copy();
            heroData.hp=1000;
            heroData.armor=0;
            var hero=new Fighter(heroData,assets.Spawn(heroData,Vector3.forward*1.4f,root.transform),1);
            hero.cooldown=100;
            battle.Add(beast);
            battle.Add(hero);
            var slash=beast.body.GetComponent<GildedSlash>();
            var animator=slash.animator;
            animator.Rebind();
            animator.Update(0);
            if(!slash.bite || !slash.metal || !animator.runtimeAnimatorController.animationClips.Any(c=>c.name=="Walk" && c.isLooping))
                throw new Exception("Missing Gilded Fang references");
            var clips=animator.runtimeAnimatorController.animationClips;
            if(slash.bite.name!="BiteSocket" || Mathf.Abs(clips.Single(c=>c.name=="Walk").length-.6f)>.001f ||
               Mathf.Abs(clips.Single(c=>c.name=="Attack").length-GildedSlash.Duration)>.001f)
                throw new Exception("Incorrect bite socket or clip timing");
            void Step(int frames)
            {
                for(int i=0;i<frames;i++){battle.Step(1f/24);animator.Update(1f/24);}
            }
            float before=hero.hp;
            Step(15);
            if(hero.hp!=before || !animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Attack"))
                throw new Exception("Premature bite");
            Step(2);
            float after=hero.hp;
            if(after>=before)throw new Exception("Strike missed");
            Step(36);
            if(hero.hp!=after || beast.AttackHold<=0)throw new Exception("Repeated damage or no second strike");
            hero.body.position=Vector3.forward*4;
            Step(30);
            if(hero.hp!=after)throw new Exception("Strike damaged a fleeing target");
            var attack=clips.Single(c=>c.name=="Attack");
            slash.PlayAttack(1.4f);
            attack.SampleAnimation(animator.gameObject,GildedSlash.HitTime);
            slash.Sample(GildedSlash.HitTime);
            float reach=Vector3.Dot(slash.bite.position-beast.body.position,beast.body.forward);
            if(Mathf.Abs(reach-1.4f)>.06f)throw new Exception("Bite overshoot "+reach);
            slash.Cancel();
            if(animator.transform.localPosition.sqrMagnitude>.00001f)throw new Exception("Visual root offset");
            Debug.Log("GILDED FANG TESTS PASSED");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
}
