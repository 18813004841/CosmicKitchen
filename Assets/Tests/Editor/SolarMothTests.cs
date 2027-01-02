using System;
using System.Linq;
using UnityEngine;
using Sanctuary.World;

public static class SolarMothTests
{
    [UnityEditor.MenuItem("Tools/Sanctuary/Test Solar Moth")]
    public static void Run()
    {
        var root=new GameObject("Moth combat test");
        try
        {
            var assets=Resources.Load<BattleAssets>("BattleAssets");
            var battle=new Battle(root.AddComponent<BattleView>());
            var data=new UnitData{kind="Monster",model="SolarMoth",element="光",hp=1000,attack=30,
                power=1,range=6,cd=3,velocity=5};
            var moth=new Fighter(data,assets.Spawn(data,Vector3.zero,root.transform,BattleAssets.CombatScale),1);
            var heroData=BattleData.Load().Get(1001).Copy();
            heroData.hp=1000;
            heroData.armor=0;
            var hero=new Fighter(heroData,assets.Spawn(heroData,Vector3.forward*4,root.transform),1);
            hero.cooldown=100;
            battle.Add(moth);
            battle.Add(hero);
            var beam=moth.body.GetComponent<SolarBeam>();
            beam.animator.Rebind();
            beam.animator.Update(0);
            var clips=beam.animator.runtimeAnimatorController.animationClips;
            if(!clips.Any(c=>c.name=="Flight" && c.isLooping) ||
                !clips.Any(c=>c.name=="Attack" && Mathf.Approximately(c.length,SolarBeam.Duration)))
                throw new Exception("Solar Moth clips missing");
            float start=hero.hp;
            battle.Step(.01f);
            for(int i=0;i<30;i++){battle.Step(1f/24);beam.animator.Update(1f/24);}
            if(hero.hp!=start || !beam.animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Attack"))
                throw new Exception("Invalid moth charge");
            battle.Step(.06f);
            float after=hero.hp;
            if(after>=start)throw new Exception("No beam impact");
            for(int i=0;i<50;i++){battle.Step(.04f);beam.animator.Update(.04f);}
            if(hero.hp!=after)throw new Exception("Repeated beam damage");
            battle.ClearPath=(a,b)=>false;
            for(int i=0;i<40;i++)battle.Step(.04f);
            if(hero.hp!=after)throw new Exception("Beam passed through cover");
            Debug.Log("SOLAR combat tests passed");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
}
