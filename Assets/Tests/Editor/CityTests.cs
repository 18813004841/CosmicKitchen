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
            Debug.Log("CITY TESTS PASSED: 64 seeds, "+min+" to "+max+" houses");
        }
    }
}
