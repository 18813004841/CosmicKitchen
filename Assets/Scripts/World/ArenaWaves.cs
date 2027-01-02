using UnityEngine;

namespace Sanctuary.World
{
    public sealed partial class LootBag
    {
        public int arenaDate,arenaEntries;
        public int[] bestWave=new int[7];
        static int Today=>(int)(System.DateTime.Today.Ticks/System.TimeSpan.TicksPerDay);
        public int ArenaRemaining=>arenaDate==Today?Mathf.Max(0,3-arenaEntries):3;
        internal bool StartArena()
        {
            if(arenaDate!=Today){arenaEntries=0;arenaDate=Today;}
            if(arenaEntries>=3)return false;
            arenaEntries++;
            return true;
        }
    }

    public sealed class ArenaWaves
    {
        static readonly int[] Counts={10,15,20,25,30,38,46,54,62,70};
        public const int Total=370,Seconds=30,PortalSeconds=5;
        readonly EnemyRoster roster;
        readonly UnitData boss;
        readonly System.Random rng;
        readonly Expedition trip;
        readonly System.Action<Vector3,UnitData,int,int> spawn;
        public int Wave {get;private set;}=1;
        public int Spawned {get;private set;}
        public bool Finished=>Spawned==Total && elapsed>=Seconds;
        public float PortalTime {get;private set;}
        public bool PortalOpen=>PortalTime>0;
        public float Remaining=>PortalOpen?PortalTime:Mathf.Max(0,Seconds-elapsed);
        int sent;
        float elapsed;
        internal ArenaWaves(Expedition trip,EnemyRoster roster,UnitData boss,System.Random rng,
            System.Action<Vector3,UnitData,int,int> spawn)
        {
            this.trip=trip;
            this.roster=roster;
            this.boss=boss;
            this.rng=rng;
            this.spawn=spawn;
        }

        internal void OpenIfCleared()
        {
            if(!PortalOpen && Wave<Counts.Length && elapsed>=Seconds && sent==Counts[Wave-1]
                && trip.Combat.enemies.Count==0)PortalTime=PortalSeconds;
        }

        internal void Advance(float dt)
        {
            if(PortalOpen)
            {
                if(dt<PortalTime){PortalTime-=dt;return;}
                dt-=PortalTime;
                PortalTime=0;
                elapsed=0;
                Wave++;
                sent=0;
            }
            elapsed=Mathf.Min(Seconds,elapsed+dt);
            int count=Counts[Wave-1];
            while(sent<count && elapsed>=Seconds*sent/(float)count)
            {
                var edge=trip.ArenaHalf+Vector2.one*1.6f;
                float along=(float)rng.NextDouble()*1.8f-.9f;
                int side=rng.Next(4);
                int sign=(side&1)==0?-1:1;
                var pos=side<2?new Vector3(sign*edge.x,0,along*edge.y):new Vector3(along*edge.x,0,sign*edge.y);
                // Replace one slot so the wave totals and completion checks stay in sync.
                if(sent==0 && (Wave==5 || Wave==10))spawn(pos,boss,trip.Level,Wave);
                else spawn(pos,roster.Roll(rng),Expedition.EnemyLevel(trip.Level,rng.Next(100)),Wave);
                sent++;
                Spawned++;
            }
        }

        // Roll once for ten expected drops across 300 enemies, then use the non-empty chest pool.
        public static int Reward(int wave,int level,System.Random rng)
            =>wave>=5 && wave<=10 && rng.NextDouble()<10.0/300?LootRules.Reward(level,rng,includeEmpty:false):0;
    }

    public sealed partial class Expedition
    {
        public int ArenaElement {get;private set;}=-1;
        public bool IsArena=>ArenaElement>=0;
        public bool Practice {get;private set;}
        int[] practiceSpent;
        public ArenaWaves Waves=>population?.Waves;
        internal Vector2 ArenaHalf {get;private set;}
        public string ElementName=>IsArena?Supplies.Elements[ArenaElement].ToString():"";
        internal static void OpenArena(Home.HomeScene home,int index)
        {
            int level=home.Loot.shelterRanks[index];
            if(level>0)Open(home,level,index);
        }
        void BuildArena()
        {
            var surface=Resources.Load<Texture2D>("World/Arena"+ArenaElement);
            pavement.shader=Resources.Load<Shader>("World/ArenaFloor");
            pavement.mainTexture=surface;
            pavement.renderQueue=1998;
            pavement.SetFloat("_Element",ArenaElement);
            ground.SetActive(true);
            Practice=!home.Loot.StartArena();
            if(!Practice)home.Save();
            else practiceSpent=new int[Supplies.Count];
        }

        const float PortalRadius=2.65f;
        internal Vector3 PortalScreenPoint=>view.WorldToScreenPoint(Vector3.zero);
        internal bool InPortal=>Waves.PortalOpen && squad.position.sqrMagnitude<=PortalRadius*PortalRadius;
        internal void TakePortal()
        {
            if(Exploring && !ui.HoldingPack && !ui.ArenaPaused && InPortal)EndArena(false,true);
        }

        float portalZoom;
        void FrameArena()
        {
            float size=Mathf.Max(15f,8f/view.aspect);
            var visible=new Vector2(size*view.aspect,size/Mathf.Sin(55*Mathf.Deg2Rad));
            // The overscan is only visual. Zooming must never change movement or spawn limits.
            ArenaHalf=Vector2.Max(new Vector2(13.5f,26f),visible+new Vector2(4,6));
            float near=Waves!=null && Waves.PortalOpen?
                1-Mathf.SmoothStep(0,1,(squad.position.magnitude-PortalRadius)/8):0;
            portalZoom=Mathf.MoveTowards(portalZoom,near,Time.deltaTime*3);
            FrameWorld(view,squad.position-Vector3.up*.8f);
            view.orthographicSize=size*(1+.16f*portalZoom);
            pavement.SetVector("_ArenaHalf",new Vector4(ArenaHalf.x,ArenaHalf.y,0,0));
            var extent=ArenaHalf+visible*1.18f;
            ground.transform.localScale=new Vector3(extent.x*2,extent.y*2,1);
        }

        internal Vector3 ClampDrop(Vector3 p)=>ArenaPoint(p,2.15f);
        Vector3 ArenaPoint(Vector3 p,float inset)
        {
            float x=ArenaHalf.x-inset,z=ArenaHalf.y-inset;
            p.x=Mathf.Clamp(p.x,-x,x);
            float corner=Mathf.Clamp01((Mathf.Abs(p.x)/x-.34f)/.66f);
            float limit=z*(.89f-.26f*corner);
            p.z=Mathf.Clamp(p.z,-limit,limit);
            return p;
        }

        void EndArena(bool won,bool teleported=false)
        {
            if(won && !Practice)
            {
                loot.CollectArenaFloor();
                loot.Bag.supplies[Supplies.CoreStart+ArenaElement]++;
            }
            var bag=home.Loot;
            if(bag.bestWave==null || bag.bestWave.Length!=7)System.Array.Resize(ref bag.bestWave,7);
            bag.bestWave[ArenaElement]=Mathf.Max(bag.bestWave[ArenaElement],Waves.Wave);
            if(Practice)home.Save();
            string result=(Practice?"练习  " :"")+ElementName+"属性   "+Waves.Wave+"/10   "+(won?"挑战成功":teleported?"传送回基地":"全队阵亡");
            Leave(!Practice,result);
        }

        internal void AbandonArena()=>Leave(false);
    }
}
