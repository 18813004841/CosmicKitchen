using System.Collections.Generic;
using Sanctuary.City;
using UnityEngine;

namespace Sanctuary.World
{
    sealed partial class ExpeditionLoot
    {
        sealed class Chest
        {
            public SpriteRenderer art;
            public bool opened;
        }
        struct Pickup
        {
            public SpriteRenderer art;
            public int reward;
            public Vector3 origin;
        }
        readonly Dictionary<Vector2,CityPlan.Lot> houses=new Dictionary<Vector2,CityPlan.Lot>();
        // Reserved and scanned chests can exist before the player enters a room.
        readonly HashSet<(Vector2,Rect)> unexplored=new HashSet<(Vector2,Rect)>();
        bool completionShown;
        public int RoomCount {get;}
        public int VisitedRooms=>RoomCount-unexplored.Count;
        // A null entry records a room that already rolled empty.
        readonly Dictionary<(Vector2,Rect),Chest> rooms=new Dictionary<(Vector2,Rect),Chest>();
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly Sprite[] items=new Sprite[Supplies.Count];
        readonly System.Random drops,placement,rewards,bossDrops,rations;
        readonly ChestMaterials materials;
        readonly Expedition trip;
        readonly ExpeditionUI ui;
        readonly Camera camera;
        readonly LootRules rules;
        readonly Sprite core,closed,open;
        public readonly LootBag Bag=new LootBag();
        Chest current,outdoor;
        float elapsed;

        public ExpeditionLoot(Expedition trip,ExpeditionUI ui,Camera camera,LootRules rules,int seed,bool guaranteeWood)
        {
            this.trip=trip;
            this.ui=ui;
            this.camera=camera;
            this.rules=rules;
            bossDrops=new System.Random(seed^0x44701);
            rations=new System.Random(seed^0x62751);
            drops=new System.Random(seed^0x15a3);
            placement=new System.Random(seed^0x785b);
            rewards=new System.Random(seed^0x4561);
            materials=new ChestMaterials(seed,guaranteeWood);
            scatter=new System.Random(seed^0x64af);
            core=Resources.Load<Sprite>("World/MonsterCore");
            trip.Combat.EnemyKilled+=Killed;
            if(trip.IsArena)return;
            foreach(var sprite in Resources.LoadAll<Sprite>("World/EmberChest"))
            {
                if(sprite.name=="EmberChestOpen")open=sprite;
                if(sprite.name=="EmberChestClosed")closed=sprite;
            }
            GuaranteeChest();
            RoomCount=unexplored.Count;
        }

        void GuaranteeChest()
        {
            var field=trip.CityField;
            var fallback=new Vector3(0,.32f,4);
            if(field)
            {
                var lots=field.Lots;
                foreach(var lot in lots)
                {
                    if(lot.type<0 || lot.type>=CityPlan.BuildingCount)continue;
                    houses[lot.center]=lot;
                    foreach(var room in LootRules.Rooms(lot))unexplored.Add((lot.center,room));
                }
                // Reserve a reachable room before any exploration, without revealing it on the map.
                int start=placement.Next(lots.Count);
                for(int i=0;i<lots.Count;i++)
                {
                    var lot=lots[(start+i)%lots.Count];
                    if(lot.type<0 || lot.type>=CityPlan.BuildingCount)continue;
                    var room=LootRules.Room(lot,Vector2.zero);
                    var chest=Place(lot,room,true);
                    if(chest==null)continue;
                    rooms[(lot.center,room)]=chest;
                    return;
                }
                fallback=field.StartPoint;
                foreach(var dir in new[]{Vector3.forward,Vector3.right,Vector3.back,Vector3.left})
                    if(field.Clear(fallback,fallback+dir*4)){fallback+=dir*4;break;}
                fallback.y=.32f;
            }
            outdoor=new Chest{art=Spawn(closed,fallback,1.7f)};
        }

        SpriteRenderer Spawn(Sprite sprite,Vector3 p,float height)
        {
            var art=new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            art.sprite=sprite;
            art.transform.SetParent(trip.transform,false);
            art.transform.SetPositionAndRotation(p,camera.transform.rotation);
            art.transform.localScale=Vector3.one*(height/sprite.bounds.size.y);
            return art;
        }

        internal SpriteRenderer CreateGrenade(int item,Vector3 origin)=>Spawn(ItemSprite(item),origin,.94f);

        Sprite ItemSprite(int index)
        {
            if(items[index])return items[index];
            var atlas=Supplies.Atlas(index);
            var uv=Supplies.IconUV(index);
            var rect=new Rect(uv.x*atlas.width,uv.y*atlas.height,uv.width*atlas.width,uv.height*atlas.height);
            var sprite=Sprite.Create(atlas,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            sprite.name=Supplies.Names[index];
            return items[index]=sprite;
        }

        public void Dispose()
        {
            trip.Combat.EnemyKilled-=Killed;
            foreach(var sprite in rewardIcons.Values)
            {
                if(Application.isPlaying)Object.Destroy(sprite);else Object.DestroyImmediate(sprite);
            }
            foreach(var sprite in items)if(sprite)
            {
                if(Application.isPlaying)Object.Destroy(sprite);
                else Object.DestroyImmediate(sprite);
            }
        }

        int lastCrystalWave;
        void Killed(Fighter enemy)
        {
            if(!trip.Practice && rations.NextDouble()<rules.rationChance)
            {
                int item=rations.Next(2)==0?Supplies.Food:Supplies.Water;
                var point=enemy.Pos+Vector3.forward*.86f;
                if(trip.IsArena)point=trip.ClampDrop(point);
                else if(trip.CityField && !trip.CityField.Clear(enemy.Pos,point))point=enemy.Pos;
                Drop(Supplies.First+item,point,Vector3.zero);
            }
            if(BossRoster.IsBoss(enemy.data))
            {
                if(trip.Practice)return;
                var at=trip.IsArena?trip.ClampDrop(enemy.Pos):enemy.Pos;
                int guaranteed=LootRules.ElementReward(enemy.data);
                if(guaranteed==0)guaranteed=bossDrops.Next(LootRules.FirstElementHero,LootRules.LastElementHero+1);
                var side=camera.transform.right*.65f;
                Drop(guaranteed,at,side);
                Drop(LootWeights.Current.Draw(LootWeights.Pool.Boss,enemy.level,bossDrops),at,-side);
                ScatterCores(at,enemy.level*bossDrops.Next(8,13));
                return;
            }
            if(trip.IsArena)
            {
                var pos=trip.ClampDrop(enemy.Pos);
                // A wave is cleared before the next starts. Roll crystals separately from items.
                if(lastCrystalWave!=enemy.SpawnWave || drops.NextDouble()<.2)
                {
                    lastCrystalWave=enemy.SpawnWave;
                    ScatterCores(pos,enemy.level);
                }
                if(trip.Practice)return;
                var special=ArenaWaves.Reward(enemy.SpawnWave,trip.Level,rewards);
                if(special!=0)
                {
                    var visual=Spawn(ArenaSprite(special),pos+Vector3.up*.52f,1.55f);
                    pickups.Add(new Pickup{art=visual,reward=special,origin=pos});
                }
                return;
            }
            int reward=rules.EnemyReward(enemy.data,enemy.level,drops,trip.Level);
            int bonus=LootRules.ElementReward(enemy.data);
            Vector3 shift=bonus==0?Vector3.zero:camera.transform.right*.5f;
            Drop(bonus,enemy.Pos,shift);
            Drop(reward,enemy.Pos,-shift);
        }

        readonly Dictionary<int,Sprite> rewardIcons=new Dictionary<int,Sprite>();
        Sprite ArenaSprite(int id)
        {
            if(Supplies.IsItem(id))return ItemSprite(id-Supplies.First);
            if(rewardIcons.TryGetValue(id,out var sprite))return sprite;
            if(!LootRules.HeroReward(id))
                return ui.ShelterDrop(id);
            var sheet=Resources.Load<Texture2D>("Home/Cards");
            var uv=Home.WarehouseUI.HeroUV(id);
            sprite=Sprite.Create(sheet,new Rect(uv.x*sheet.width,uv.y*sheet.height,uv.width*sheet.width,uv.height*sheet.height),Vector2.one*.5f);
            return rewardIcons[id]=sprite;
        }
        void Collect(int reward)
        {
            if(Supplies.IsItem(reward))Bag.CollectSupply(reward);
            else if(LootRules.HeroReward(reward))Bag.heroes.Add(reward);
            else if(reward>0)Bag.shelters.Add(reward);
        }
        internal void CollectArenaFloor()
        {
            foreach(var item in pickups)Collect(item.reward);
            pickups.Clear();
            Bag.coreCount+=crystals.Count;
            crystals.Clear();
        }

        void Drop(int reward,Vector3 origin,Vector3 shift)
        {
            if(reward==0)return;
            if(LootRules.HeroReward(reward))
            {
                var card=Spawn(ArenaSprite(reward),origin+shift+Vector3.up*.65f,1.4f);
                pickups.Add(new Pickup{art=card,reward=reward,origin=origin});
                return;
            }
            if(!Supplies.IsItem(reward))
            {
                ScatterCores(origin,reward);
                return;
            }
            var art=Spawn(ItemSprite(reward-Supplies.First),origin+shift+Vector3.up*.52f,1f);
            ElementShine.Bind(art.gameObject,reward-Supplies.First);
            pickups.Add(new Pickup{art=art,reward=reward,origin=origin});
        }

        Chest Discover(Vector3 player)
        {
            if(!trip.CityField)return outdoor;
            var center=trip.CityField.InteriorCenter;
            if(!center.HasValue || !houses.TryGetValue(center.Value,out var lot))return outdoor;
            var delta=new Vector2(player.x,player.z)-lot.center;
            var room=LootRules.Room(lot,new Vector2(Vector2.Dot(delta,lot.right),Vector2.Dot(delta,lot.Back)));
            var chest=Resolve(lot,room);
            if(unexplored.Remove((lot.center,room)))CheckCompletion();
            return chest;
        }

        void CheckCompletion()
        {
            if(completionShown || unexplored.Count>0 || (outdoor!=null && !outdoor.opened))return;
            foreach(var chest in rooms.Values)
                if(chest!=null && !chest.opened)return;
            completionShown=true;
            ui.ShowExplorationComplete();
        }

        Chest Resolve(CityPlan.Lot lot,Rect room)
        {
            var key=(lot.center,room);
            if(rooms.TryGetValue(key,out var existing))return existing;
            return rooms[key]=placement.NextDouble()<rules.ChestChance(trip.Level)?Place(lot,room,false):null;
        }

        public bool Scan(Vector3 player)
        {
            if(!trip.CityField)return false;
            var center=new Vector2(player.x,player.z);
            const float range=32;
            // Resolve the same cached room rolls that walking through the door would use.
            foreach(var lot in houses.Values)
            {
                if(Vector2.Distance(lot.center,center)>range+lot.half.magnitude)continue;
                foreach(var room in LootRules.Rooms(lot))Resolve(lot,room);
            }
            bool found=false;
            foreach(var chest in rooms.Values)
            {
                if(chest==null || chest.opened)continue;
                var p=chest.art.transform.position;
                var at=new Vector2(p.x,p.z);
                if((at-center).sqrMagnitude>range*range)continue;
                ui.MarkChest(at,closed,false);
                found=true;
            }
            return found;
        }

        public bool Unlock(Vector3 player)
        {
            if(current==null || current.opened)return false;
            var p=current.art.transform.position;
            p.y=player.y;
            if((p-player).sqrMagnitude>rules.hackRange*rules.hackRange ||
                trip.CityField && !trip.CityField.Clear(player,p))return false;
            Open(current);
            trip.Art.Skills.ToolEffect(Supplies.Key,p);
            return true;
        }

        Chest Place(CityPlan.Lot lot,Rect room,bool guaranteed)
        {
            for(int attempt=0;attempt<64;attempt++)
            {
                float x=Mathf.Lerp(room.xMin+1,room.xMax-1,(float)placement.NextDouble());
                float z=Mathf.Lerp(room.yMin+1,room.yMax-1,(float)placement.NextDouble());
                if(LootRules.Room(lot,new Vector2(x,z))!=room)continue;
                if(Mathf.Abs(x-CityPlan.Entry(lot.type))<1.25f && Mathf.Abs(z)>lot.half.y-2)continue;
                var at=lot.At(x,z);
                var p=new Vector3(at.x,.32f,at.y);
                var field=trip.CityField;
                if(!field.Free(p) || !field.Free(p+Vector3.right*.55f) || !field.Free(p-Vector3.right*.55f)
                    || !field.Free(p+Vector3.forward*.45f) || !field.Free(p-Vector3.forward*.45f))continue;
                if(guaranteed && !field.Reachable(p))continue;
                var art=Spawn(closed,p,1.7f);
                art.enabled=false;
                return new Chest{art=art};
            }
            return null;
        }

        public void Step(Vector3 player,float dt)
        {
            StepCores(dt);
            var field=trip.CityField;
            for(int i=pickups.Count-1;i>=0;i--)
            {
                var item=pickups[i];
                var pos=item.origin;
                pos.y=player.y;
                float reach=PickupRadius;
                if((pos-player).sqrMagnitude>reach*reach || (field && !field.Clear(player,pos)))continue;
                if(trip.MagnetTime>0)trip.Art.Skills.Attraction(item.art.transform.position,player);
                Collect(item.reward);
                ui.ChestReward(camera,item.art.transform.position,item.reward);
                trip.Art.Remove(item.art.gameObject);
                pickups.RemoveAt(i);
            }
            if(trip.IsArena)return;
            var chest=Discover(player);
            if(current!=chest)
            {
                if(current!=null)current.art.enabled=false;
                current=chest;
                if(current!=null)
                {
                    current.art.enabled=true;
                    var p=current.art.transform.position;
                    if(field)ui.MarkChest(new Vector2(p.x,p.z),current.art.sprite,current.opened);
                }
                elapsed=0;
                ui.HideHack();
            }
            if(chest==null || chest.opened)return;
            var point=chest.art.transform.position;
            var ground=new Vector3(point.x,player.y,point.z);
            if((ground-player).sqrMagnitude>rules.hackRange*rules.hackRange || (field && !field.Clear(player,ground)))
            {
                elapsed=0;
                ui.HideHack();
                return;
            }
            elapsed+=dt;
            float progress=elapsed/Mathf.Max(.1f,rules.hackSeconds);
            if(progress<1)
            {
                ui.ShowHack(camera,point,progress);
                return;
            }
            Open(chest);
        }

        void Open(Chest chest)
        {
            var field=trip.CityField;
            var point=chest.art.transform.position;
            chest.opened=true;
            chest.art.sprite=open;
            ui.HideHack();
            if(field)ui.MarkChest(new Vector2(point.x,point.z),open,true);
            int reward=trip.ChestReward(rewards);
            Collect(reward);
            var (item,count)=materials.Next();
            if(count>0)
            {
                Bag.supplies[item]+=count;
                Bag.bankedChestMaterials=true;
            }
            ui.ChestReward(camera,point,reward,item,count);
            CheckCompletion();
        }
    }
}
