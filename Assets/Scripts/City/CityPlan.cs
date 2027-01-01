using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.City
{
    // All planning uses the XZ ground plane, represented as Vector2.
    public sealed class CityPlan
    {
        public static readonly Vector2Int DefaultSize=new Vector2Int(260,216);
        public static Vector2Int ClampSize(Vector2Int size)=>new Vector2Int(
            Mathf.Clamp(size.x,50,520),Mathf.Clamp(size.y,50,520));
        bool Compact=>Mathf.Min(Width,Depth)<160;
        public readonly Vector2 Dimensions;
        public float Width=>Dimensions.x;
        public float Depth=>Dimensions.y;
        // The scenery apron is visual only. Both movement systems stop at this inner edge.
        public const float WallInset=2f/3f;
        public Vector2 WalkLimit=>Dimensions*.5f-Vector2.one*WallInset;
        public readonly List<Road> roads=new List<Road>();
        public readonly List<Lot> lots=new List<Lot>();
        public const int Market=9, Depot=10, BuildingCount=50;
        // Preserve the original eleven IDs and keyboard shortcuts.
        public static int Style(int size,int slot)
        {
            if(size<3)return slot<3?size*3+slot:11+size*7+slot-3;
            return slot==0?Market+size-3:32+(size-3)*9+slot-1;
        }
        public static int Size(int t)=>t<9?t/3:t<11?t-6:t<32?(t-11)/7:t<41?3:4;
        public static int Slot(int t)=>t<9?t%3:t<11?0:t<32?3+(t-11)%7:1+(t-32)%9;
        public static bool Tower(int t)=>t<BuildingCount && Size(t)>0 && Slot(t)>=6;
        public const int Car=BuildingCount, Tree=Car+1, Rock=Tree+1;
        public readonly int[] counts=new int[BuildingCount];
        public int CabinIndex {get;private set;}=-1;
        readonly System.Random random;
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        public static Vector2 Left(Vector2 v)=>new Vector2(-v.y,v.x);

        public sealed class Road
        {
            public readonly float width;
            public readonly List<Vector2> points=new List<Vector2>();
            public Road(float width){this.width=width;}
        }

        public struct Lot
        {
            public Vector2 center,right,half;
            public Vector2 Back=>Left(right);
            public int type;
            public bool Through=>type>=0 && type<BuildingCount && Size(type)>=3;
            public Vector2 At(float x,float y)=>center+x*right+y*Back;
            public Lot(Vector2 center,Vector2 right,Vector2 half,int type)
            {
                this.center=center;this.right=right;this.half=half;this.type=type;
            }
            float Span(Vector2 axis)=>Mathf.Abs(Vector2.Dot(axis,right))*half.x+Mathf.Abs(Vector2.Dot(axis,Back))*half.y;
            bool Separate(Lot other,Vector2 axis,float gap)=>
                Mathf.Abs(Vector2.Dot(center-other.center,axis))>Span(axis)+other.Span(axis)+gap;
            public bool Overlaps(Lot other,float gap)=>!Separate(other,right,gap) && !Separate(other,Back,gap)
                && !Separate(other,other.right,gap) && !Separate(other,other.Back,gap);
            public bool Inside(CityPlan plan)=>Mathf.Abs(center.x)+Span(Vector2.right)<plan.Width/2-1 &&
                Mathf.Abs(center.y)+Span(Vector2.up)<plan.Depth/2-1;
        }

        readonly List<Lot> pavement=new List<Lot>();
        readonly List<Lot> approaches=new List<Lot>();
        readonly List<Lot> rearPaths=new List<Lot>();
        public static float Entry(int type)=>type==1||type==4?-1.6f:type==2?1.6f:0;
        public bool Clear(Lot lot,int skip=-1)
        {
            if(!lot.Inside(this))return false;
            float radius=lot.half.magnitude;
            float reach=radius+10;
            if(lot.type!=Car)foreach(var strip in pavement)
            {
                if((strip.center-lot.center).sqrMagnitude>reach*reach)continue;
                if(lot.Overlaps(strip,.24f))return false;
            }
            for(int i=0;i<lots.Count;i++)
            {
                var other=lots[i];
                float range=radius+(other.Through?28:10);
                if(i!=skip && (lot.center-other.center).sqrMagnitude<range*range && lot.Overlaps(other,.65f))return false;
            }
            // Houses are placed first, so their index also identifies their front path.
            for(int i=0;i<approaches.Count;i++)
                if(i!=skip && (lot.center-approaches[i].center).sqrMagnitude<reach*reach && lot.Overlaps(approaches[i],.1f))return false;
            for(int i=0;i<rearPaths.Count;i++)
                if(i!=skip && lot.Overlaps(rearPaths[i],.1f))return false;
            return true;
        }

        Road Curve(float width,bool closed,params Vector2[] knots)
        {
            var road=new Road(width);
            int n=knots.Length;
            Vector2 Get(int i)=>knots[closed?(i+n)%n:Mathf.Clamp(i,0,n-1)];
            for(int i=0;i<(closed?n:n-1);i++)
            {
                var a=Get(i-1);var b=Get(i);var c=Get(i+1);var d=Get(i+2);
                int steps=Mathf.CeilToInt(Vector2.Distance(b,c)/3);
                for(int k=0;k<steps;k++)
                {
                    float t=(float)k/steps;
                    road.points.Add(.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));
                }
            }
            road.points.Add(closed?knots[0]:knots[n-1]);
            roads.Add(road);
            return road;
        }

        // Scale the connected road network before placing full-size buildings and props.
        void PrepareRoad(Road road)
        {
            if(!Compact && Dimensions!=DefaultSize)
            {
                var scale=new Vector2(Width/DefaultSize.x,Depth/DefaultSize.y);
                var original=road.points.ToArray();
                road.points.Clear();
                road.points.Add(Vector2.Scale(original[0],scale));
                for(int i=1;i<original.Length;i++)
                {
                    var a=Vector2.Scale(original[i-1],scale);
                    var b=Vector2.Scale(original[i],scale);
                    int steps=Mathf.CeilToInt(Vector2.Distance(a,b)/3);
                    for(int j=1;j<steps;j++)road.points.Add(Vector2.Lerp(a,b,(float)j/steps));
                    road.points.Add(b);
                }
            }
            for(int i=1;i<road.points.Count;i++)
            {
                var a=road.points[i-1];var b=road.points[i];
                pavement.Add(new Lot((a+b)/2,(b-a).normalized,new Vector2((b-a).magnitude/2+.35f,road.width/2+1.05f),-1));
            }
        }

        // Fit streets directly in world units so a narrow lot still has room for houses.
        void CompactNetwork()
        {
            bool horizontal=Width>Depth || (Width==Depth && random.Next(2)==0);
            float length=horizontal?Width:Depth, span=horizontal?Depth:Width;
            Vector2 Point(float along,float across)=>horizontal?new Vector2(along,across):new Vector2(across,along);
            int sections=Mathf.Max(2,Mathf.CeilToInt(length/42));
            var spine=new Vector2[sections+1];
            float bend=Mathf.Min(8,span*.075f);
            for(int i=0;i<=sections;i++)
                spine[i]=Point((length+12)*((float)i/sections-.5f),Range(-bend,bend));
            Curve(span<100?7:13,false,spine);
            int side=random.Next(2)==0?1:-1;
            for(int i=1;i<sections;i++)
            {
                float offset=Range(-6,6);
                var join=spine[i];
                var end=join+Point(offset,side*(span*.5f+bend+5));
                var mid=Vector2.Lerp(join,end,.55f)+Point(Range(-4,4),0);
                Curve(span>=90 && i%2==1?7:3.2f,false,join,mid,end);
                if(span>=80 || random.Next(3)==0)
                    Curve(3.2f,false,join,join+Point(-offset,-side*(span*.5f+bend+5)));
                side=-side;
            }
        }

        void Network()
        {
            Vector2 origin=new Vector2(Range(-14,14),Range(-9,9));
            float tilt=Range(-.31f,.31f);
            Vector2 east=new Vector2(1,tilt), north=new Vector2(-tilt+Range(-.18f,.18f),1);
            Vector2 X(float x)=>origin+east*x+Vector2.up*Range(-13,13);
            Vector2 Y(float y)=>origin+north*y+Vector2.right*Range(-13,13);
            var h=Curve(13,false,X(-160),X(-88),X(-42),origin,X(55),X(97),X(160));
            var v=Curve(13,false,Y(-138),Y(-72),Y(-34),origin,Y(46),Y(84),Y(138));
            var ring=new Vector2[12];
            float phase=Range(.12f,.39f);
            for(int i=0;i<ring.Length;i++)
            {
                float a=phase+i*Mathf.PI/6+Range(-.09f,.09f);
                ring[i]=origin*.54f+new Vector2(Mathf.Cos(a)*Range(77,103),Mathf.Sin(a)*Range(60,85));
            }
            Curve(7,true,ring);
            // Branches start at exact knots. The minor streets meet a sampled arterial point.
            for(int i=0;i<4;i++)
            {
                int k=i*3+1;
                var p=ring[k];
                var dir=p.normalized;
                var bend=p+dir*31+Left(dir)*Range(-17,17);
                Curve(7,false,p,bend,p+dir*135+Left(dir)*Range(-37,37));
                // Sometimes a service road fills an outer block instead of a radial subdivision.
                if(Mathf.Abs(bend.x)<119 && Mathf.Abs(bend.y)<98 && random.Next(3)==0)
                {
                    var end=ring[(k+2)%12];
                    Curve(3.2f,false,bend,(bend+end)*.5f+dir*Range(5,16),end);
                }
                var trunk=(i%2==0?h:v).points;
                var anchor=trunk[Mathf.RoundToInt((trunk.Count-1)*(i<2?Range(.61f,.68f):Range(.32f,.39f)))];
                var from=ring[(k+random.Next(2))%12];
                var mid=(from+anchor)*.5f+Left((anchor-from).normalized)*Range(-10,10);
                Curve(3.2f,false,from,mid,anchor);
                if(random.Next(3)!=0)
                {
                    var outer=ring[k-1];
                    Curve(3.2f,false,mid,(mid+outer)*.5f+dir*Range(-6,6),outer);
                }
            }
        }

        public CityPlan(int seed):this(seed,DefaultSize){}
        public CityPlan(int seed,Vector2Int dimensions):this(seed,(Vector2)ClampSize(dimensions)){}
        internal CityPlan(int seed,Vector2 dimensions)
        {
            Dimensions=dimensions;
            random=new System.Random(seed);
            // Reserve the two widest sites before infill. Retry a fragmented road network.
            for(int attempt=0;attempt<12;attempt++)
            {
                roads.Clear();lots.Clear();pavement.Clear();approaches.Clear();rearPaths.Clear();
                Array.Clear(counts,0,counts.Length);
                if(Generate(Compact || attempt==11 || Width*Depth<42000))return;
            }
            throw new InvalidOperationException("No landmark sites for seed "+seed);
        }
        bool Generate(bool flexible)
        {
            if(Compact)CompactNetwork();else Network();
            foreach(var road in roads)PrepareRoad(road);
            var frontage=new List<Lot>();
            foreach(var road in roads)
            {
                for(int j=1;j<road.points.Count;j++)
                {
                    var a=road.points[j-1];var b=road.points[j];
                    for(int side=-1;side<=1;side+=2)
                    {
                        var right=(b-a).normalized*side;
                        var curb=(a+b)*.5f+Left(right)*(road.width/2+1.7f);
                        frontage.Add(new Lot(curb,right,Vector2.zero,0));
                    }
                }
            }
            for(int i=frontage.Count-1;i>0;i--)
            {
                int j=random.Next(i+1);
                var old=frontage[i];frontage[i]=frontage[j];frontage[j]=old;
            }
            bool Place(int type)
            {
                if(Size(type)>=3)
                    foreach(var site in frontage)
                        if(site.center.sqrMagnitude<75*75 && House(site,type,true))return true;
                foreach(var site in frontage)if(House(site,type))return true;
                return false;
            }
            // A compact map may not have a block big enough for every landmark.
            if(flexible && !Place(0))return false;
            if(!Compact)
            {
                if(!Place(Depot) && !flexible)return false;
                if(!Place(Market) && !flexible)return false;
                Place(Style(4,random.Next(1,10)));
                Place(Style(3,random.Next(1,10)));
                for(int size=2;size>=0;size--)
                    for(int slot=0;slot<10;slot++)
                        if(!(flexible && size==0 && slot==0) && !Place(Style(size,slot)) && !flexible)return false;
            }
            foreach(var site in frontage)
            {
                float pick=Range(0,1);
                if(pick<.23f)continue;
                int group=pick<.57f?0:pick<.84f?1:2;
                if(Mathf.Min(Width,Depth)<90)group=Mathf.Min(1,group);
                if(!House(site,Style(group,random.Next(10))) && Compact && group>0)
                    House(site,Style(0,random.Next(10)));
            }
            foreach(var site in frontage)
            {
                if(random.Next(15)!=0)continue;
                var car=new Lot(site.center+Left(site.right)*1.2f,site.right,new Vector2(2.15f,1.05f),Car);
                if(Clear(car))lots.Add(car);
            }
            int attempts=Mathf.RoundToInt(720f*Width*Depth/(DefaultSize.x*DefaultSize.y));
            for(int i=0;i<attempts;i++)
            {
                var p=new Vector2(Range(1-Width/2,Width/2-1),Range(1-Depth/2,Depth/2-1));
                float r=Range(.69f,1.56f);
                var prop=new Lot(p,Vector2.right,Vector2.one*r,random.Next(4)==0?Rock:Tree);
                if(Clear(prop))lots.Add(prop);
            }
            // Leave the centre open. Wrecks hug a lane except for occasional skids.
            foreach(var street in roads)
            {
                if(street.width<5)continue;
                float remaining=Range(5,24);
                for(int j=1;j<street.points.Count;j++)
                {
                    var v=street.points[j]-street.points[j-1];
                    remaining-=v.magnitude;
                    if(remaining>0)continue;
                    var dir=v.normalized*(random.Next(2)==0?1:-1);
                    var p=street.points[j]+Left(dir)*(street.width*.5f-1.6f);
                    bool skid=random.Next(4)==0;
                    float turn=skid?Range(-.85f,.85f):Range(-.17f,.17f);
                    var car=new Lot(p,dir*Mathf.Cos(turn)+Left(dir)*Mathf.Sin(turn),new Vector2(2.38f,1.13f),Car);
                    if(Clear(car))lots.Add(car);
                    remaining=Range(14,34);
                }
            }
            for(int i=0;i<lots.Count;i++)
                if(lots[i].type==0 && (CabinIndex<0 || lots[i].center.sqrMagnitude<lots[CabinIndex].center.sqrMagnitude))
                    CabinIndex=i;
            return true;
        }
        bool House(Lot site,int type,bool interior=false)
        {
            int group=Size(type);
            var half=group==0?new Vector2(3.35f,2.85f):group==1?new Vector2(5,4.25f):new Vector2(7,5.8f);
            if(group>=3)half*=group-1;
            float setback=group>=3?Range(1.8f,5.5f):Range(.55f,2.15f);
            var lot=new Lot(site.center+Left(site.right)*(half.y+setback),site.right,half,type);
            if(interior && (Mathf.Abs(lot.center.x)>85 || Mathf.Abs(lot.center.y)>67))return false;
            if(!Clear(lot))return false;
            float length=setback+.9f;
            var path=new Lot(lot.At(Entry(type),-half.y-length/2),site.right,new Vector2(.73f,length/2),-1);
            foreach(var other in lots)if(path.Overlaps(other,.1f))return false;
            if(lot.Through)
            {
                var rear=new Lot(lot.At(0,half.y+1.3f),site.right,new Vector2(1.55f,1.3f),-1);
                if(!rear.Inside(this))return false;
                foreach(var other in lots)if(rear.Overlaps(other,.1f))return false;
                rearPaths.Add(rear);
            }
            approaches.Add(path);
            lots.Add(lot);counts[type]++;
            return true;
        }
    }
}
