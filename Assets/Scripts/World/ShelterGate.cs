using Sanctuary.Home;
using UnityEngine;

namespace Sanctuary.World
{
    sealed class ShelterGate
    {
        // The footprint remains on the ground, independent of the illustrated facade.
        public const float Offset=4.3f, Yaw=17;
        public static readonly Quaternion Rotation=Quaternion.Euler(0,Yaw,0);
        public static readonly Vector2 HalfSize=new Vector2(2.17f,1.52f);
        public Vector3 ButtonPoint {get;}
        readonly Material floor,portal;
        readonly SpriteRenderer house;
        readonly Vector3 footprint;
        float clock;

        // Inner door bounds in each source sprite, measured from the top left.
        // The last number is the drop of the lintel from left to right.
        readonly struct Door
        {
            public readonly float x,y,w,h,drop;
            public Door(float x,float y,float w,float h,float drop)
            { this.x=x;this.y=y;this.w=w;this.h=h;this.drop=drop; }
        }
        static readonly Door[] Doors={
            new Door(151,267,87,142,26), new Door(111,267,81,143,25),
            new Door(109,266,84,144,26), new Door(143,236,78,123,22),
            new Door(130,237,84,122,23), new Door(125,259,87,144,28),
            new Door(89,232,104,165,30), new Door(126,269,87,137,26),
            new Door(121,239,90,157,25), new Door(139,250,129,147,23),
            new Door(134,306,81,91,10), new Door(147,326,80,91,6),
            new Door(154,350,71,76,6), new Door(214,378,74,70,0),
            new Door(227,351,59,57,0)
        };

        public ShelterGate(Transform root,Vector3 point,int level,Mesh quad,HomeScene home,Camera view)
        {
            root.position=point;
            footprint=point+Vector3.forward*Offset;
            floor=new Material(Resources.Load<Shader>("World/ShelterGate"));
            portal=new Material(Resources.Load<Shader>("World/ShelterBuilding"));
            Transform Plane(string name,Material mat)
            {
                var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(root,false);
                part.GetComponent<MeshFilter>().sharedMesh=quad;
                part.GetComponent<MeshRenderer>().sharedMaterial=mat;
                return part.transform;
            }
            var ring=Plane("Return zone",floor);
            ring.localRotation=Quaternion.Euler(90,0,0);
            ring.position=footprint+Vector3.up*.032f;
            float diameter=2*(Expedition.ExitRadius+.5f);
            ring.localScale=new Vector3(diameter,diameter,1);
            floor.SetVector("_Shelter",new Vector4(diameter,Yaw*Mathf.Deg2Rad,Expedition.ExitRadius,0));

            house=new GameObject("Shelter "+level,typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            house.transform.SetParent(root,false);
            var sprite=home.shelters[level-1];
            house.sprite=sprite;
            house.sharedMaterial=home.HouseMaterial(level);
            var face=view.transform.rotation;
            float unit=5.45f/sprite.rect.width;
            var basePoint=footprint-Vector3.forward*1.58f+Vector3.up*.06f;
            house.transform.SetPositionAndRotation(basePoint+face*Vector3.up*(unit*sprite.pivot.y),face);
            house.transform.localScale=Vector3.one*(unit*sprite.pixelsPerUnit);

            var d=Doors[level-1];
            float x=(d.x+d.w*.5f-sprite.pivot.x)*unit;
            float y=(sprite.rect.height-d.y-(d.h+d.drop)*.5f)*unit;
            var door=Plane("Portal",portal);
            door.SetPositionAndRotation(basePoint+face*new Vector3(x,y,-.02f),face);
            door.localScale=new Vector3(d.w,d.h,1)*unit*1.8f;
            portal.SetFloat("_Slope",d.drop/d.h);
            ButtonPoint=footprint+new Vector3(x,0,-1.39f);
            floor.SetFloat("_DoorX",x);
        }

        public void Update(Vector3 squad,float progress,float dt)
        {
            clock+=dt;
            floor.SetFloat("_Clock",clock);
            portal.SetFloat("_Clock",clock);
            var v=squad-footprint;
            float near=Mathf.Clamp01((3.65f-Mathf.Abs(v.x))*1.5f)*Mathf.Clamp01(v.z+1.5f)
                *Mathf.Clamp01(5-v.z);
            float alpha=1-.73f*near;
            house.color=new Color(1,1,1,alpha);
            portal.SetFloat("_Fade",alpha);
            floor.SetFloat("_Charge",progress);
            portal.SetFloat("_Charge",progress);
        }

        public void Dispose()
        {
            if(Application.isPlaying){Object.Destroy(floor);Object.Destroy(portal);}
            else {Object.DestroyImmediate(floor);Object.DestroyImmediate(portal);}
        }
    }
}
