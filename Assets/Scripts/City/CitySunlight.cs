using UnityEngine;
using UnityEngine.Rendering;

namespace Sanctuary.City
{
    public sealed partial class CityBuildings
    {
        RenderTexture canopy;
        Material sunPass;
        // The city is static. Project the actual meshes into a light-space height map
        // once per layout, including the roof ornaments but excluding the visitor.
        internal void BakeSun(CityPlan plan,Mesh mesh,Material street)
        {
            if(!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))
            {
                if(canopy){canopy.Release();Release(canopy);canopy=null;}
                return;
            }
            if(!sunPass)sunPass=new Material(Resources.Load<Shader>("World/GardenSun")){hideFlags=HideFlags.HideAndDontSave};
            var size=plan.Dimensions+Vector2.one*48;
            int Side(float n)=>Mathf.Min(4096,SystemInfo.maxTextureSize,Mathf.CeilToInt(n*13));
            int w=Side(size.x),h=Side(size.y);
            if(!canopy || canopy.width!=w || canopy.height!=h)
            {
                if(canopy){canopy.Release();Release(canopy);}
                canopy=new RenderTexture(w,h,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear){
                    name="Garden sunlight",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,
                    hideFlags=HideFlags.HideAndDontSave};
                canopy.Create();
            }
            var scale=new Vector4(1/size.x,1/size.y,1f/w,1f/h);
            sunPass.SetVector("_GardenScale",scale);
            using(var cmd=new UnityEngine.Rendering.CommandBuffer())
            {
                cmd.SetRenderTarget(canopy);
                cmd.ClearRenderTarget(false,true,Color.clear);
                cmd.DrawMesh(mesh,parent.localToWorldMatrix,sunPass,0,0);
                foreach(var house in houses)if(house.renderer)CastHouse(cmd,house);
                Graphics.ExecuteCommandBuffer(cmd);
            }
            foreach(var target in new[]{street,material})
            {
                target.SetTexture("_GardenSun",canopy);
                target.SetVector("_GardenScale",scale);
            }
        }

        void CastHouse(CommandBuffer cmd,House house)
        {
            var r=house.renderer;
            cmd.DrawMesh(r.GetComponent<MeshFilter>().sharedMesh,r.localToWorldMatrix,sunPass,0,0);
            house.cast=true;
        }

        // Lots are fixed even when a renderer returns to the pool. Append each
        // new roof once, keeping the previous depth with the shader's Max blend.
        void CastNewHouses()
        {
            if(!canopy)return;
            CommandBuffer cmd=null;
            foreach(var house in nearby)
            {
                if(house.cast)continue;
                if(cmd==null)
                {
                    cmd=new CommandBuffer();
                    cmd.SetRenderTarget(canopy,RenderBufferLoadAction.Load,RenderBufferStoreAction.Store);
                }
                CastHouse(cmd,house);
            }
            if(cmd==null)return;
            using(cmd)Graphics.ExecuteCommandBuffer(cmd);
        }
    }
}