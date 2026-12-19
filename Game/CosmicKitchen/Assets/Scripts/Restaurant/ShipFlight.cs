using System;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        const float SkyPeriod=1200, FirstDeckSky=715;
        float flightSeconds, skyTop;
        void Fly(float dt)=>flightSeconds=(flightSeconds+dt)%120;
        float Drift=>flightSeconds*(SkyPeriod/120);
        float Hover=>5*(float)Math.Sin(flightSeconds*Math.PI/4);

        void DetailSky(RoomFrame frame)
        {
            float row=Math.Min(350,(bottom-150)*.46f);
            float latitude=FirstDeckSky+Hover+row*(1.115f*.608f*.5f-.185f)-20;
            skyTop=latitude-(frame.top+frame.wall-(roomStyle.GlassOffset-frame.trimBelow)/frame.sw);
            DrawSpace();
        }

        void DrawSpace()
        {
            sky.transform.localPosition=new Vector3(0,0,0);
            sky.transform.localScale=new Vector3(7.2f,height*.01f,1);
            SkyUV(0,0,0);SkyUV(1,720,0);SkyUV(2,720,height);SkyUV(3,0,height);
            skyMesh.uv=skyUV;
        }

        MeshRenderer sky;
        Mesh skyMesh;
        readonly Vector2[] skyUV=new Vector2[4];
        void SkyUV(int index,float x,float y)
            =>skyUV[index]=new Vector2((Drift+x)/SkyPeriod,1-(skyTop+y)/SkyPeriod);
        Material skyMaterial;
        void InitSky()
        {
            var skyTexture=Texture("FlightSky");
            skyTexture.wrapMode=TextureWrapMode.Repeat;
            skyMaterial=new Material(groundFloor.detailWall.sharedMaterial){mainTexture=skyTexture};
            var space=new GameObject("Space",typeof(MeshFilter),typeof(MeshRenderer));
            space.transform.SetParent(restaurant.parent,false);
            sky=space.GetComponent<MeshRenderer>();
            sky.sortingOrder=-2000;
            sky.sharedMaterial=skyMaterial;
            skyMesh=new Mesh{name="Space"};
            skyMesh.MarkDynamic();
            skyMesh.vertices=new[]{Vector3.zero,Vector3.right,new Vector3(1,-1,0),Vector3.down};
            skyMesh.colors32=new Color32[]{Color.white,Color.white,Color.white,Color.white};
            skyMesh.triangles=new[]{0,1,2,0,2,3};
            space.GetComponent<MeshFilter>().sharedMesh=skyMesh;
        }
    }
}
