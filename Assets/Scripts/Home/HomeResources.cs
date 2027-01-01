using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    [Serializable]
    public struct HomeResources
    {
        [Min(1)] public int level;
        [Min(0)] public int experience;
        [Min(1)] public int experienceRequired;
        [Min(0)] public int stamina;
        [Min(1)] public int staminaMax;
        [Min(0)] public long diamonds;
    }

    internal sealed class ResourceBar
    {
        readonly RectTransform root, fill;
        readonly Texture texture;
        readonly Font font;
        readonly Text level, stamina, energy, diamonds;
        long lastEnergy;
        HomeResources last;
        bool initialized;
        public readonly Graphic Avatar;

        // Work in source pixels under one scaled transform. Never sample the
        // printed numbers or progress from the reference texture.
        public ResourceBar(Transform hud, Texture atlas, Font face)
        {
            texture=atlas;
            font=face;
            root=RectNode(hud,"Resources",0,0,941,114);
            root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
            root.localScale=Vector3.one*WorkbenchFrame.Scale;
            root.anchoredPosition=Vector2.up*(836-57)*WorkbenchFrame.Scale;

            var avatar=RectNode(root,"Avatar",0,0,120,114);
            Part(avatar,0,0,120,75);
            Part(avatar,0,75,7,39);
            Part(avatar,62,75,58,39);
            Avatar=avatar.gameObject.AddComponent<Image>();
            Avatar.color=Color.clear;
            level=Counter("Level",7,75,55,39,23,82,52,106,21);
            stamina=Counter("Stamina",304,0,177,114,369,44,459,74,27);
            energy=Counter("Energy",481,0,195,114,551,44,651,74,27);
            var icon=RectNode(energy.transform.parent,"Energy icon",17,36,46,46).gameObject.AddComponent<RawImage>();
            icon.texture=Resources.Load<Texture2D>("Home/Energy");
            icon.raycastTarget=false;
            energy.color=HomeScene.Green;
            diamonds=Counter("Diamonds",676,0,184,114,749,44,830,74,27);

            Part(root,860,0,81,114);
            Part(root,120,0,184,60);
            Part(root,120,96,184,18);
            var xp=Frame("Experience",120,60,184,36,126,69,280,86);
            fill=RectNode(xp,"Fill",9,11,0,13);
            var bar=fill.gameObject.AddComponent<Image>();
            bar.color=HomeScene.ColorOf(0x00D8EE);
            var shine=RectNode(fill,"Highlight",0,0,0,2);
            shine.anchorMax=Vector2.one;
            var highlight=shine.gameObject.AddComponent<Image>();
            highlight.color=new Color(1,1,1,.35f);
            highlight.raycastTarget=false;
            bar.raycastTarget=false;
        }

        static RectTransform RectNode(Transform parent,string name,float x,float y,float w,float h)
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.anchorMin=t.anchorMax=t.pivot=Vector2.up;
            t.anchoredPosition=new Vector2(x,-y);
            t.sizeDelta=new Vector2(w,h);
            return t;
        }

        static Rect UV(int x,int y,int w,int h)=>new Rect(x/941f,1-(y+h)/1672f,w/941f,h/1672f);

        void Part(RectTransform parent,int x,int y,int w,int h,int ox=0,int oy=0)
        {
            var part=RectNode(parent,"Frame",x-ox,y-oy,w,h).gameObject.AddComponent<RawImage>();
            part.texture=texture;
            part.uvRect=UV(x,y,w,h);
            part.raycastTarget=false;
        }

        RectTransform Frame(string name,int x,int y,int w,int h,int left,int top,int right,int bottom)
        {
            var group=RectNode(root,name,x,y,w,h);
            Part(group,x,y,w,top-y,x,y);
            Part(group,x,bottom,w,y+h-bottom,x,y);
            Part(group,x,top,left-x,bottom-top,x,y);
            Part(group,right,top,x+w-right,bottom-top,x,y);
            var well=RectNode(group,"Well",left-x,top-y,right-left,bottom-top).gameObject.AddComponent<Image>();
            well.color=HomeScene.ColorOf(0x19191A);
            well.raycastTarget=false;
            return group;
        }

        Text Counter(string name,int x,int y,int w,int h,int left,int top,int right,int bottom,int size)
        {
            var group=Frame(name,x,y,w,h,left,top,right,bottom);
            var value=RectNode(group,"Value",left-x,(top+bottom)*.5f-y-size*.8f,right-left,size*1.6f)
                .gameObject.AddComponent<Text>();
            value.font=font;
            value.fontStyle=FontStyle.Bold;
            value.color=HomeScene.ColorOf(0xFFF6E6);
            value.alignment=TextAnchor.MiddleCenter;
            value.resizeTextForBestFit=true;
            value.resizeTextMinSize=6;
            value.resizeTextMaxSize=value.fontSize=size;
            value.raycastTarget=false;
            value.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            return value;
        }

        public void Display(HomeResources data,long balance)
        {
            if(!initialized || data.level!=last.level)
                level.text=Math.Max(1,data.level).ToString();
            if(!initialized || data.experience!=last.experience || data.experienceRequired!=last.experienceRequired)
            {
                float progress=Mathf.Clamp01((float)data.experience/Math.Max(1,data.experienceRequired));
                fill.sizeDelta=new Vector2(150*progress,13);
            }
            if(!initialized || data.stamina!=last.stamina || data.staminaMax!=last.staminaMax)
                stamina.text=Math.Max(0,data.stamina)+"/"+Math.Max(1,data.staminaMax);
            if(!initialized || balance!=lastEnergy)
                energy.text=balance.ToString("N0",CultureInfo.InvariantCulture);
            lastEnergy=balance;
            if(!initialized || data.diamonds!=last.diamonds)
                diamonds.text=Math.Max(0,data.diamonds).ToString("N0",CultureInfo.InvariantCulture);
            last=data;
            initialized=true;
        }
    }
}
