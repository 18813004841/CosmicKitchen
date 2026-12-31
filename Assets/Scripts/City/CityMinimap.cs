using UnityEngine;
using UnityEngine.Rendering;

namespace Sanctuary.City
{
    // Bake a north-up street plan only when the city changes.
    sealed class CityMinimap
    {
        const int Scale=3, W=(int)CityPlan.Width*Scale, H=(int)CityPlan.Depth*Scale;
        readonly Texture2D texture=new Texture2D(W,H,TextureFormat.RGBA32,true)
            {name="Street plan",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        readonly Color32[] pixels=new Color32[W*H];
        readonly Camera camera;
        readonly Material material;
        readonly CommandBuffer draw=new CommandBuffer{name="City minimap"};
        bool visible;
        public Rect Bounds { get; private set; }
        public Texture2D PlanTexture=>texture;

        public CityMinimap(Camera camera,Shader shader)
        {
            this.camera=camera;
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,mainTexture=texture};
            material.SetVector("_CitySize",new Vector4(CityPlan.Width,CityPlan.Depth,0,0));
            draw.DrawMesh(Resources.GetBuiltinResource<Mesh>("Quad.fbx"),Matrix4x4.identity,material);
        }

        static Color32 Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        void Stamp(Vector2 center,Vector2 axis,float x,float y,int rgb,bool rounded=false)
        {
            var p=center*Scale+new Vector2(W*.5f,H*.5f);
            x*=Scale;y*=Scale;
            float dx=Mathf.Abs(axis.x)*x+Mathf.Abs(axis.y)*y;
            float dy=Mathf.Abs(axis.y)*x+Mathf.Abs(axis.x)*y;
            int left=Mathf.Max(0,Mathf.FloorToInt(p.x-dx)),right=Mathf.Min(W,Mathf.CeilToInt(p.x+dx));
            int bottom=Mathf.Max(0,Mathf.FloorToInt(p.y-dy)),top=Mathf.Min(H,Mathf.CeilToInt(p.y+dy));
            var color=Tint(rgb);
            for(int j=bottom;j<top;j++)
            for(int i=left;i<right;i++)
            {
                float a=i+.5f-p.x,b=j+.5f-p.y;
                float u=Mathf.Abs(a*axis.x+b*axis.y);
                float v=Mathf.Abs(b*axis.x-a*axis.y);
                if(u>x || v>y)continue;
                if(rounded)
                {
                    float end=Mathf.Max(0,u-x+y);
                    if(end*end+v*v>y*y)continue;
                }
                pixels[j*W+i]=color;
            }
        }
        public void Bake(CityPlan plan)
        {
            System.Array.Fill(pixels,Tint(0x202F30));
            for(int pass=0;pass<2;pass++)
            foreach(var road in plan.roads)
            for(int j=1;j<road.points.Count;j++)
            {
                var a=road.points[j-1];var b=road.points[j];
                float r=road.width*.5f+(pass==0?.52f:0);
                Stamp((a+b)*.5f,(b-a).normalized,(b-a).magnitude*.5f+r,r,
                    pass==0?0x849392:road.width>10?0x607478:0x4F6367,true);
            }
            foreach(var lot in plan.lots)
            {
                if(lot.type>=CityPlan.BuildingCount)continue;
                var h=lot.half;
                Stamp(lot.center,lot.right,h.x,h.y,lot.Through?0xFAE2A2:0xDECEAC);
                Stamp(lot.center,lot.right,h.x-.7f,h.y-.7f,
                    CityPlan.Tower(lot.type)?0xA45F62:CityPlan.Size(lot.type)==3?0xBC7144:CityPlan.Size(lot.type)==4?0x398B83:0x93836C);
                Stamp(lot.At(CityPlan.Entry(lot.type),-h.y),lot.right,1.05f,.7f,0xFFCB58);
                if(lot.Through)Stamp(lot.At(0,h.y),lot.right,1.05f,.7f,0xFFCB58);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
        }
        public void Show(Vector3 point,Vector3 forward)
        {
            float w=camera.pixelWidth,h=camera.pixelHeight;
            float size=Mathf.Round(Mathf.Min(Mathf.Min(w*.3f,h*.31f),Mathf.Clamp(Mathf.Min(w,h)*.245f,108,260)));
            float gap=Mathf.Round(Mathf.Max(6,size*.065f));
            Bounds=new Rect(w-size-gap,gap,size,size);
            SetOverlay(point,forward,new Vector4(Bounds.center.x,h-Bounds.center.y,size,78));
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
