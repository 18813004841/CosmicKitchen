using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    // Keep the cards in design space. Only the header follows the safe top edge.
    public sealed class BackpackFrame : RawImage
    {
        RectTransform heading,action;
        RawImage sky;
        float actionY;
        float top=960,bottom=-960,halfWidth=540,headerTop=960;

        public void Bind(RectTransform group,Button button)
        {
            heading=group;
            sky=new GameObject("Rain sky",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            sky.rectTransform.SetParent(transform.parent,false);
            sky.transform.SetSiblingIndex(transform.GetSiblingIndex());
            sky.raycastTarget=false;
            sky.color=new Color(.76f,.76f,.76f);
            sky.enabled=false;
            action=(RectTransform)button.transform;
            actionY=action.anchoredPosition.y;
            LateUpdate();
        }

        void LateUpdate()
        {
            Fit(GameViewport.SafeArea,new Vector2(Screen.width,Screen.height));
        }

        public void Fit(Rect safe,Vector2 screen)
        {
            if(!heading || safe.width<=0 || safe.height<=0)return;
            float units=Mathf.Max(1080/safe.width,1920/safe.height);
            float edge=safe.height*units*.5f;
            float upper=(screen.y-safe.center.y)*units+1;
            float lower=-safe.center.y*units-1;
            float side=Mathf.Max(540,Mathf.Ceil(Mathf.Max(safe.center.x,screen.x-safe.center.x)*units));
            if(top==upper && bottom==lower && halfWidth==side && headerTop==edge)return;
            top=upper;
            bottom=lower;
            halfWidth=side;
            headerTop=edge;
            float extra=Mathf.Max(0,edge-960);
            float lift=extra+Mathf.Min(16,extra);
            heading.anchoredPosition=Vector2.up*lift;
            action.anchoredPosition=new Vector2(action.anchoredPosition.x,actionY+lift);
            // Crop the rain to the extra screen area, leaving the original skyline at 1:1.
            sky.enabled=top>961;
            if(sky.enabled)
            {
                if(!sky.texture)sky.texture=Resources.Load<Texture2D>("Home/WorkshopSky");
                float height=top-900;
                float span=2*side;
                float aspect=(float)sky.texture.width/sky.texture.height;
                float width=Mathf.Max(span,height*aspect);
                sky.rectTransform.sizeDelta=new Vector2(span,height);
                sky.rectTransform.anchoredPosition=Vector2.up*(top+900)*.5f;
                sky.uvRect=new Rect((1-span/width)*.5f,1-height*aspect/width,span/width,height*aspect/width);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Strip(float top,float bottom,Rect source,Color topColor,Color bottomColor)
            {
                // Keep the skyline and lamp proportional on phones with side insets.
                float scale=top<=440?1:Mathf.Min(halfWidth/540,1.25f);
                float v0=1-(585+(source.yMin-585)/scale)/1024;
                float v1=1-(585+(source.yMax-585)/scale)/1024;
                float left=source.xMin/1536,right=source.xMax/1536;
                int start=mesh.currentVertCount;
                mesh.AddVert(new Vector3(-halfWidth,top),topColor,new Vector2(left,v0));
                mesh.AddVert(new Vector3(halfWidth,top),topColor,new Vector2(right,v0));
                mesh.AddVert(new Vector3(halfWidth,bottom),bottomColor,new Vector2(right,v1));
                mesh.AddVert(new Vector3(-halfWidth,bottom),bottomColor,new Vector2(left,v1));
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }

            var wood=new Color(.66f,.60f,.54f);
            var timber=new Rect(399,875,934,79);
            for(int y=440;y>bottom;y-=90)
            {
                // Vary the grain on the extra boards below the original panel.
                var board=y>=-910?timber:new Rect(468+(y/90%3)*32,880,842,80);
                Strip(y,y-91,board,wood,wood);
            }
            var shade=new Color(.23f,.23f,.23f);
            if(sky && sky.enabled)
            {
                var join=Color.Lerp(shade,Color.white,60f/232);
                Strip(960,900,new Rect(254,353,1080,60),new Color(.23f,.23f,.23f,0),join);
                Strip(900,728,new Rect(254,413,1080,172),join,Color.white);
            }
            else Strip(960,728,new Rect(254,353,1080,232),shade,Color.white);
            Strip(728,437,new Rect(254,585,1080,291),Color.white,Color.white);
        }
    }
}
