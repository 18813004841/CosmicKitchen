using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Sanctuary.City.Editor
{
    public static class CityTests
    {
        static void Require(bool ok,string message)
        {
            if(!ok)throw new Exception(message);
        }
        [MenuItem("Sanctuary/Test city layouts")]
        public static void Run()
        {
            int min=10000,max=0;
            for(int seed=0;seed<64;seed++)
            {
                var city=new CityPlan(seed);
                Require(city.CabinIndex>=0 && city.lots[city.CabinIndex].type==0,"Missing S1 site");
                foreach(int type in new[]{CityPlan.Market,CityPlan.Depot})
                {
                    Require(city.counts[type]==1,"Landmark count in seed "+seed);
                    var site=city.lots.Find(l=>l.type==type);
                    var original=city.lots.Find(l=>l.type==8);
                    Require(site.half==original.half*(type==CityPlan.Market?2:3),"Landmark size");
                }
                int total=0;
                for(int t=0;t<city.counts.Length;t++)
                {
                    Require(CityPlan.Style(CityPlan.Size(t),CityPlan.Slot(t))==t,"Style mapping");
                    if(CityPlan.Size(t)<3)Require(city.counts[t]>0,"Missing layout in seed "+seed);
                    total+=city.counts[t];
                }
                min=Math.Min(min,total);max=Math.Max(max,total);
                for(int i=0;i<city.lots.Count;i++)
                    Require(city.Clear(city.lots[i],i),"Overlapping lot in seed "+seed);
                foreach(float w in new[]{3.2f,7f,13f})
                    Require(city.roads.Exists(r=>r.width==w),"Missing road width");
                // Reachability through exact shared samples (including branch junctions).
                var reached=new System.Collections.Generic.HashSet<Vector2>(city.roads[0].points);
                for(int pass=0;pass<city.roads.Count;pass++)
                {
                    int previous=reached.Count;
                    foreach(var street in city.roads)
                        if(street.points.Exists(reached.Contains))reached.UnionWith(street.points);
                    if(previous==reached.Count)break;
                }
                foreach(var street in city.roads)Require(reached.Contains(street.points[0]),"Disconnected street");
            }
            foreach(var size in new[]{new Vector2Int(160,160),new Vector2Int(161,519),
                new Vector2Int(520,160),new Vector2Int(360,290),new Vector2Int(520,520)})
            {
                var city=new CityPlan(70931,size);
                Require(city.Dimensions==size && city.CabinIndex>=0,"Invalid size or cabin "+size);
                foreach(var lot in city.lots)Require(lot.Inside(city),"Outside "+size);
                Require(city.roads[0].points.Exists(p=>p.x>size.x*.5f) &&
                        city.roads[1].points.Exists(p=>p.y>size.y*.5f),"Road coverage "+size);
            }
            Require(CityPlan.ClampSize(Vector2Int.zero)==new Vector2Int(50,50),"Minimum city size");
            foreach(var size in new[]{new Vector2Int(50,50),new Vector2Int(50,520),
                new Vector2Int(520,50),new Vector2Int(79,61),new Vector2Int(159,159)})
            for(int seed=0;seed<(size.x==50 && size.y==50?64:4);seed++)
            {
                var city=new CityPlan(seed,size);
                Require(city.Dimensions==size && city.CabinIndex>=0,"Compact cabin "+size);
                for(int i=0;i<city.lots.Count;i++)
                {
                    var lot=city.lots[i];
                    Require(city.Clear(lot,i),"Compact lot "+size+" seed "+seed);
                    if(lot.type<CityPlan.BuildingCount)
                        Require(CityPlan.Size(lot.type)<(Math.Min(size.x,size.y)<90?2:3),"Oversized house");
                }
            }
            Debug.Log("CITY TESTS PASSED: 64 default seeds, "+min+" to "+max+" houses, 5 custom sizes, 80 compact layouts");
        }
    }
}
