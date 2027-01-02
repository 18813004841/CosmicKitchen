using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    // Unlocks depend on the shelter, never on a resident's +/-1 combat level.
    public sealed class EnemyRoster
    {
        readonly List<UnitData> ordinary=new List<UnitData>();
        readonly List<UnitData> elemental=new List<UnitData>();
        public int ElementPercent {get;}
        public EnemyRoster(BattleData data,int shelter)
        {
            int tier=Mathf.Clamp(shelter,1,10);
            ElementPercent=tier<6?0:tier-1;
            var basic=data.Get(3001);
            ordinary.Add(basic);
            // Keep the variant's physique and stats, but only the basic claw attack.
            // Separate runtime IDs prevent the two skins sharing a recycled model.
            void Common(int unlock,int template)
            {
                if(tier<unlock)return;
                var source=data.Get(template);
                var unit=basic.Copy();
                unit.id=3100+unlock;
                unit.model=source.model;
                unit.name="普通"+source.name;
                unit.hp=source.hp;unit.hpGain=source.hpGain;
                unit.attack=source.attack;unit.attackGain=source.attackGain;
                unit.armor=source.armor;unit.armorGain=source.armorGain;
                unit.speed=source.speed;unit.speedGain=source.speedGain;
                ordinary.Add(unit);
            }
            Common(2,3002);
            Common(3,3003);
            Common(4,3004);
            Common(5,3006);
            void Rare(int unlock,int monster,int zombie,StickmanSkin.Style style)
            {
                if(tier<unlock)return;
                elemental.Add(data.Get(monster));
                var variant=data.Get(zombie).Copy();
                variant.skin=style.ToString();
                elemental.Add(variant);
            }
            Rare(6,2001,3002,StickmanSkin.Style.Phantom);
            Rare(7,2002,3003,StickmanSkin.Style.Gold);
            Rare(8,2003,3004,StickmanSkin.Style.Forest);
            Rare(9,2004,3005,StickmanSkin.Style.Fire);
            Rare(10,2005,3006,StickmanSkin.Style.Earth);
            if(tier>=6)
            {
                var light=basic.Copy();
                light.id=3201;
                light.name="极光僵尸";
                light.element="光";
                light.skin=StickmanSkin.Style.Sunlight.ToString();
                elemental.Add(light);
            }
        }
        public UnitData Roll(System.Random rng)
        {
            var group=rng.Next(100)<ElementPercent?elemental:ordinary;
            return group[rng.Next(group.Count)];
        }
        internal void Imbue(int index)
        {
            string[] styles={"Sunlight","Phantom","Gold","Forest","Water","Fire","Earth"};
            foreach(var list in new[]{ordinary,elemental})
                for(int i=0;i<list.Count;i++)
                {
                    var unit=list[i]=list[i].Copy();
                    unit.element=Supplies.Elements[index].ToString();
                    unit.skin=styles[index];
                }
        }
    }

    // Indoor groups enter the spatial buckets once, when the squad explores their building.
    sealed class WorldPopulation
    {
        public int Count {get;private set;}
        public ArenaWaves Waves {get;}
        const float Chunk=16,Load=20,Unload=26;
        struct Resident
        {
            public UnitData data;
            public int level;
            public int wave;
            public Vector3 point;
            public Fighter fighter;
            public CityPatrol.Agent patrol;
            public float slept;
        }
        readonly Dictionary<Vector2Int,List<Resident>> dormant=new Dictionary<Vector2Int,List<Resident>>();
        readonly Dictionary<Vector2,List<Resident>> unopened=new Dictionary<Vector2,List<Resident>>();
        readonly Dictionary<int,Stack<Transform>> pool=new Dictionary<int,Stack<Transform>>();
        readonly Expedition trip;
        readonly CityPatrol patrol;
        readonly List<Resident> travelers=new List<Resident>();
        float travelTime;
        public int Remaining
        {
            get
            {
                int total=travelers.Count+trip.Combat.enemies.Count;
                foreach(var bucket in dormant.Values)total+=bucket.Count;
                foreach(var building in unopened.Values)total+=building.Count;
                return total;
            }
        }
        readonly BattleAssets assets;
        Vector3 previous=Vector3.positiveInfinity;
        float clock;
        static Vector2Int Bucket(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Chunk),Mathf.FloorToInt(p.z/Chunk));
        public WorldPopulation(Expedition trip,BattleAssets assets,BattleData data,int seed,MeadowScenery meadow)
        {
            this.trip=trip;
            this.assets=assets;
            var rng=new System.Random(seed^0x58340);
            var levels=new System.Random(seed^0x72B19);
            Resident Create(Vector3 point,UnitData unit)=>new Resident{
                point=point,data=unit,level=Expedition.EnemyLevel(trip.Level,levels.Next(100))
            };
            var roster=new EnemyRoster(data,trip.Level);
            var bossRng=new System.Random(seed^0x39b71);
            var boss=trip.IsArena?null:BossRoster.Roll(data,trip.Level,bossRng);
            if(trip.IsArena)
            {
                roster.Imbue(trip.ArenaElement);
                Waves=new ArenaWaves(trip,roster,BossRoster.Create(data,trip.ArenaElement),rng,(point,unit,level,wave)=>
                    Wake(new Resident{point=point,data=unit,level=level,wave=wave}));
                Count=ArenaWaves.Total;
            }
            else if(trip.CityField)
            {
                patrol=new CityPatrol(trip,seed);
                var spawns=trip.CityField.Encounters;
                // Pick one outdoor slot once, before streaming any residents in or out.
                int bossSlot=-1,eligible=0;
                if(boss!=null)
                    for(int i=0;i<spawns.Count;i++)
                        if(spawns[i].lotIndex<0 && bossRng.Next(++eligible)==0)bossSlot=i;
                for(int i=0;i<spawns.Count;i++)
                {
                    var spawn=spawns[i];
                    var resident=Create(spawn.position,roster.Roll(rng));
                    if(i==bossSlot){resident.data=boss;resident.level=trip.Level;}
                    resident.patrol=patrol.Assign(i);
                    if(spawn.lotIndex<0)
                    {
                        Store(resident);
                        continue;
                    }
                    var center=trip.CityField.Lots[spawn.lotIndex].center;
                    if(!unopened.TryGetValue(center,out var room))unopened[center]=room=new List<Resident>();
                    room.Add(resident);
                }
                Count=trip.CityField.Encounters.Count;
            }
            else
            {
                var positions=new List<Vector3>();
                for(int attempt=0;attempt<trip.Capacity*30 && positions.Count<trip.Capacity;attempt++)
                {
                    float x=(float)rng.NextDouble()*2-1,z=(float)rng.NextDouble()*2-1;
                    var point=new Vector3(x*(Expedition.Width*.5f-1),0,z*(Expedition.Depth*.5f-1));
                    if(positions.Count==0)point=point.normalized*13;
                    if(point.sqrMagnitude<100)continue;
                    bool clear=true;
                    foreach(var c in meadow.Circles)
                        if((point-new Vector3(c.x,0,c.y)).sqrMagnitude<(c.z+.4f)*(c.z+.4f)){clear=false;break;}
                    if(!clear)continue;
                    foreach(var p in positions)if((p-point).sqrMagnitude<4){clear=false;break;}
                    if(!clear)continue;
                    var unit=positions.Count==0?data.Get(3001):roster.Roll(rng);
                    var resident=Create(point,unit);
                    if(positions.Count==0 && boss!=null){resident.data=boss;resident.level=trip.Level;}
                    Store(resident);
                    positions.Add(point);
                }
                Count=positions.Count;
            }
            trip.Combat.RecycleEnemy=Recycle;
        }
        void Store(Resident resident)
        {
            if(resident.patrol?.group!=null){travelers.Add(resident);return;}
            var key=Bucket(resident.point);
            if(!dormant.TryGetValue(key,out var list))dormant[key]=list=new List<Resident>();
            list.Add(resident);
        }
        void Recycle(Fighter f)
        {
            var body=f.body;
            body.gameObject.SetActive(false);
            if(!pool.TryGetValue(f.data.id,out var cache))
                pool.Add(f.data.id,cache=new Stack<Transform>());
            cache.Push(body);
            f.body=null;
        }
        void Wake(Resident resident)
        {
            Transform body;
            if(!pool.TryGetValue(resident.data.id,out var cache) || cache.Count==0)
            {
                body=assets.Spawn(resident.data,resident.point,trip.transform,BattleAssets.CombatScale);
                if(trip.IsArena && resident.data.kind=="Monster" && !BossRoster.IsBoss(resident.data))
                {
                    var colors=new[]{0xFFF4BB,0xB445FF,0xFFCB37,0x89ED49,0x37C8FF,0xFF572D,0xD99C54};
                    var tint=new MaterialPropertyBlock();
                    tint.SetColor("_Tint",Home.HomeScene.ColorOf(colors[trip.ArenaElement]));
                    foreach(var r in body.GetComponentsInChildren<Renderer>())r.SetPropertyBlock(tint);
                }
            }
            else
            {
                body=cache.Pop();
                body.SetPositionAndRotation(resident.point,Quaternion.Euler(0,180,0));
                body.gameObject.SetActive(true);
            }
            var fighter=resident.fighter;
            if(fighter==null)fighter=new Fighter(resident.data,body,resident.level);
            else
            {
                fighter.body=body;
                fighter.Tick(clock-resident.slept);
            }
            fighter.SpawnWave=resident.wave;
            fighter.alert=trip.IsArena;
            fighter.patrol=resident.patrol;
            trip.Combat.Add(fighter);
        }
        public void Roam(float dt,float radius)=>patrol.Step(dt,radius);

        // Distant hordes keep walking without loading a model or a health bar.
        void Travel(Vector3 center,float dt,bool moved)
        {
            if(patrol==null)return;
            patrol.Advance(dt);
            travelTime+=dt;
            bool tick=travelTime>=.5f;
            if(!moved && !tick)return;
            for(int i=travelers.Count-1;i>=0;i--)
            {
                var r=travelers[i];
                if(tick)
                {
                    r.point=patrol.Walk(r.patrol,r.point,travelTime);
                    travelers[i]=r;
                }
                if((r.point-center).sqrMagnitude>Load*Load)continue;
                travelers[i]=travelers[travelers.Count-1];
                travelers.RemoveAt(travelers.Count-1);
                Wake(r);
            }
            if(tick)travelTime=0;
        }
        public void Update(Vector3 center,float dt)
        {
            if(Waves!=null){Waves.Advance(dt);return;}
            clock+=dt;
            bool moved=(center-previous).sqrMagnitude>=1;
            Travel(center,dt,moved);
            // Use the same threshold as the map fog, even on a sub-metre step through a door.
            var interior=trip.CityField?trip.CityField.InteriorCenter:null;
            if(interior.HasValue && unopened.TryGetValue(interior.Value,out var room))
            {
                unopened.Remove(interior.Value);
                foreach(var resident in room)Store(resident);
            }
            else if(!moved && (patrol==null || travelTime>0))return;
            previous=center;
            var battle=trip.Combat;
            for(int i=battle.enemies.Count-1;i>=0;i--)
            {
                var f=battle.enemies[i];
                if(!f.Alive || (f.Pos-center).sqrMagnitude<Unload*Unload || f.HasEffects)continue;
                f.patrol?.Reset();
                Store(new Resident{data=f.data,point=f.Pos,fighter=f,slept=clock,patrol=f.patrol});
                battle.ReleaseEnemy(i);
            }
            var min=Bucket(center-Vector3.one*Load);
            var max=Bucket(center+Vector3.one*Load);
            for(int x=min.x;x<=max.x;x++)
            for(int y=min.y;y<=max.y;y++)
            {
                if(!dormant.TryGetValue(new Vector2Int(x,y),out var list))continue;
                for(int i=list.Count-1;i>=0;i--)
                {
                    var resident=list[i];
                    if((resident.point-center).sqrMagnitude>Load*Load)continue;
                    list[i]=list[list.Count-1];
                    list.RemoveAt(list.Count-1);
                    Wake(resident);
                }
            }
        }
    }
}
