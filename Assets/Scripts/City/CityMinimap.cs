using UnityEngine;
using UnityEngine.Rendering;

namespace Sanctuary.City
{
    // Bake a north-up street plan only when the city changes.
    sealed class CityMinimap
    {
        readonly float scale;
        readonly int W,H;
        readonly Vector2 density;
        readonly Texture2D texture;
        readonly Color32[] pixels;
        readonly Camera camera;
        readonly Material material;
        readonly CommandBuffer draw=new CommandBuffer{name="City minimap"};
        bool visible;
        public Rect Bounds { get; private set; }
        public Texture2D PlanTexture=>texture;

        public CityMinimap(Vector2 dimensions,Camera camera,Shader shader)
        {
            // Keep compact districts sharp when stretched across the full map panel.
            scale=Mathf.Max(3,1024f/Mathf.Max(dimensions.x,dimensions.y));
            W=Mathf.CeilToInt(dimensions.x*scale);H=Mathf.CeilToInt(dimensions.y*scale);
            density=new Vector2(W/dimensions.x,H/dimensions.y);
            texture=new Texture2D(W,H,TextureFormat.RGBA32,true)
                {name="Street plan",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave};
            pixels=new Color32[W*H];
            this.camera=camera;
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,mainTexture=texture};
            material.SetVector("_CitySize",new Vector4(dimensions.x,dimensions.y,0,0));
            draw.DrawMesh(Resources.GetBuiltinResource<Mesh>("Quad.fbx"),Matrix4x4.identity,material);
        }

        static Color32 Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        void Stamp(Vector2 center,Vector2 axis,float x,float y,int rgb,bool rounded=false,bool hatch=false)
        {
            var p=Vector2.Scale(center,density)+new Vector2(W*.5f,H*.5f);
            float dx=(Mathf.Abs(axis.x)*x+Mathf.Abs(axis.y)*y)*density.x+1;
            float dy=(Mathf.Abs(axis.y)*x+Mathf.Abs(axis.x)*y)*density.y+1;
            int left=Mathf.Max(0,Mathf.FloorToInt(p.x-dx)),right=Mathf.Min(W,Mathf.CeilToInt(p.x+dx));
            int bottom=Mathf.Max(0,Mathf.FloorToInt(p.y-dy)),top=Mathf.Min(H,Mathf.CeilToInt(p.y+dy));
            var color=Tint(rgb);
            for(int j=bottom;j<top;j++)
            for(int i=left;i<right;i++)
            {
                float a=(i+.5f-p.x)/density.x,b=(j+.5f-p.y)/density.y;
                float u=Mathf.Abs(a*axis.x+b*axis.y);
                float v=Mathf.Abs(b*axis.x-a*axis.y);
                // Coverage in texels keeps diagonal edges smooth even at 4x zoom.
                float distance=Mathf.Max(u-x,v-y);
                if(distance*scale>=.5f)continue;
                if(rounded)
                {
                    float end=Mathf.Max(0,u-x+y);
                    if(end>0)distance=Mathf.Sqrt(end*end+v*v)-y;
                }
                float coverage=.5f-distance*scale;
                if(coverage<=0)continue;
                var ink=color;
                if(hatch)
                {
                    int shade=((i+j)%9<2?-5:0)+(int)(b*axis.x-a*axis.y);
                    ink.r=(byte)(ink.r+shade);
                    ink.g=(byte)(ink.g+shade);
                    ink.b=(byte)(ink.b+shade);
                }
                int index=j*W+i;
                pixels[index]=coverage>=1?ink:Color32.Lerp(pixels[index],ink,coverage);
            }
        }
        void LaneMarks(CityPlan.Road road)
        {
            if(road.width<5)return;
            int lanes=road.width>10?4:2;
            float next=0;
            for(int j=1;j<road.points.Count;j++)
            {
                var a=road.points[j-1];
                var delta=road.points[j]-a;
                float length=delta.magnitude;
                var dir=delta.normalized;
                for(;next<length;next+=2.8f)
                for(int i=1;i<lanes;i++)
                {
                    var p=a+dir*next+CityPlan.Left(dir)*(road.width*((float)i/lanes-.5f));
                    Stamp(p,dir,.67f,.125f,i*2==lanes?0xDFCE9D:0xA2ADAD);
                }
                next-=length;
            }
        }

        void Landmark(CityPlan.Lot lot)
        {
            var h=lot.half;
            var d=lot.right;
            var c=lot.center;
            if(lot.type==CityPlan.Car)
            {
                Stamp(c,d,h.x,h.y,0x1D2225,true);
                Stamp(c,d,h.x*.93f,h.y*.84f,0x9C7252,true);
                Stamp(c,d,h.x*.65f,h.y*.71f,0x2D3739);
                Stamp(c,d,h.x*.32f,h.y*.72f,0x916952);
                Stamp(lot.At(0,h.y*.69f),d,h.x*.45f,.08f,0xC5A37C);
            }
            else if(lot.type==CityPlan.Tree || lot.type==CityPlan.Rock)
            {
                bool tree=lot.type==CityPlan.Tree;
                float r=h.x;
                Stamp(c-Vector2.up*.22f,d,r,r,0x142526,true);
                for(int i=0;i<6;i++)
                {
                    float a=i*2.4f;
                    var p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i==5?0:.53f*r);
                    Stamp(p,d,r*.54f,r*.54f,tree?0x475344:0x565955,true);
                    Stamp(p+Vector2.up*(.14f*r),d,r*.39f,r*.39f,
                        tree?(i%2==0?0x758263:0x637557):0x84847B,true);
                }
            }
        }

        void InteriorWall(CityPlan.Lot lot,Rect wall)
        {
            var mid=wall.center;
            if(Mathf.Abs(mid.x)>=lot.half.x-.5f || Mathf.Abs(mid.y)>=lot.half.y-.5f)return;
            Stamp(lot.At(mid.x,mid.y),lot.right,wall.width*.5f,wall.height*.5f,0xD7BD99);
        }

        public void Bake(CityPlan plan,CityBuildings buildings=null)
        {
            System.Array.Fill(pixels,Tint(0x192D2B));
            for(int pass=0;pass<2;pass++)
            foreach(var road in plan.roads)
            for(int j=1;j<road.points.Count;j++)
            {
                var a=road.points[j-1];var b=road.points[j];
                float r=road.width*.5f+(pass==0?.35f:0);
                Stamp((a+b)*.5f,(b-a).normalized,(b-a).magnitude*.5f+r,r,
                    pass==0?0x97A09A:road.width>10?0x53666B:0x46595F,true);
            }
            foreach(var road in plan.roads)LaneMarks(road);
            foreach(var lot in plan.lots)
            {
                if(lot.type>=CityPlan.BuildingCount){Landmark(lot);continue;}
                var h=lot.half;
                Stamp(lot.center+new Vector2(.3f,-.55f),lot.right,h.x+.15f,h.y+.15f,0x122222);
                Stamp(lot.center,lot.right,h.x,h.y,lot.Through?0xFAE2A2:0xDECEAC);
                Stamp(lot.center,lot.right,h.x-.52f,h.y-.52f,0x59493C);
                Stamp(lot.center,lot.right,h.x-.72f,h.y-.72f,
                    CityPlan.Tower(lot.type)?0x925953:lot.Through?0xA37854:0x90806B,hatch:true);
                Stamp(lot.At(CityPlan.Entry(lot.type),-h.y),lot.right,1.05f,.7f,0xFFCB58);
                if(lot.Through)Stamp(lot.At(0,h.y),lot.right,1.05f,.7f,0xFFCB58);
            }
            buildings?.MarkWalls(InteriorWall);
            texture.SetPixels32(pixels);
            texture.Apply();
        }
        public void Show(Vector3 point,Vector3 forward)
        {
            float w=camera.pixelWidth,h=camera.pixelHeight;
            float size=Mathf.Round(Mathf.Min(Mathf.Min(w*.3f,h*.31f),Mathf.Clamp(Mathf.Min(w,h)*.245f,108,260)));
            float gap=Mathf.Round(Mathf.Max(6,size*.065f));
            Bounds=new Rect(w-size-gap,gap,size,size);
            float radius=Mathf.Min(78f,Mathf.Min(W,H)*.5f/scale);
            SetOverlay(point,forward,new Vector4(Bounds.center.x,h-Bounds.center.y,size,radius));
        }
        public void ShowLocation(Vector3 point,Vector3 forward)
        {
            // Project after pan and zoom. Keep the arrow size independent of map scale.
            var uv=camera.WorldToViewportPoint(point);
            float w=camera.pixelWidth,h=camera.pixelHeight;
            float size=Mathf.Clamp(Mathf.Min(w,h)*.074f,34,76);
            SetOverlay(point,forward,new Vector4(uv.x*w,uv.y*h,size,0));
        }
        void SetOverlay(Vector3 point,Vector3 forward,Vector4 layout)
        {
            material.SetVector("_Layout",layout);
            material.SetVector("_Player",new Vector4(point.x,point.z,forward.x,forward.z));
            if(visible)return;
            camera.AddCommandBuffer(CameraEvent.AfterEverything,draw);
            visible=true;
        }
        public void Hide()
        {
            if(visible && camera)camera.RemoveCommandBuffer(CameraEvent.AfterEverything,draw);
            visible=false;
        }
        public void Dispose()
        {
            Hide();draw.Release();
            if(Application.isPlaying){Object.Destroy(material);Object.Destroy(texture);}
            else {Object.DestroyImmediate(material);Object.DestroyImmediate(texture);}
        }
    }
}
