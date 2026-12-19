using System;
using UnityEngine;

namespace CosmicKitchen
{
    readonly struct BarLayout
    {
        public const float FooterHeight=112;
        public const float WallPixels=977, SheetHeight=1536;
        public const float WallUV=WallPixels/SheetHeight, TrimUV=(WallPixels+125)/SheetHeight;
        public readonly float bar,depth,scale,width,horizontal;
        public BarLayout(float h)
        {
            width=720;
            bar=149+(h-317)*.653f;
            depth=h-bar-FooterHeight;
            horizontal=scale=Math.Min(.83f,(h-317)/1130);
        }
        public float Edge=>76*scale;
        public float Hip=>bar+112*scale;
        public float X(int seat)=>362+(seat-1)*235;
    }

    readonly struct RoomFrame
    {
        public readonly float top,wall,width,u,v,sw,sh,trimBelow;
        public RoomFrame(float h,float start)
        {
            top=start;
            width=720;
            wall=new BarLayout(h).bar-start;
            trimBelow=Math.Max(0,(712-wall)*.5f);
            sw=Math.Min(1,BarLayout.WallPixels/wall);
            u=(1-sw)*.5f;
            sh=Math.Min(wall,BarLayout.WallPixels)/BarLayout.SheetHeight;
            v=(BarLayout.WallPixels-trimBelow)/BarLayout.SheetHeight-sh;
        }
    }

    public sealed partial class RestaurantMainScene
    {
        // All in-world actors use the same 512px canvas and camera scale.
        // Cast slots belong to the artwork. Identical suffixes across jobs can depict different people.
        readonly struct HeroArt
        {
            public readonly string portrait;
            public readonly bool hatBehindEyes;
            public HeroArt(string asset,bool hatBehindEyes=false)
            {
                portrait="KitchenRigs/"+asset+"Idle";
                this.hatBehindEyes=hatBehindEyes;
            }
        }
        static readonly System.Collections.Generic.Dictionary<int,HeroArt> heroArt = new System.Collections.Generic.Dictionary<int,HeroArt> {
            [0]=new HeroArt("ChefLuma"),
            [1]=new HeroArt("ChefYan"),
            [2]=new HeroArt("ChefJinjin"),
            [3]=new HeroArt("WaiterYan"),
            [4]=new HeroArt("WaiterBobo"),
            [24]=new HeroArt("WaiterAuntGu"),
            [25]=new HeroArt("WaiterJinjin"),
            [26]=new HeroArt("WaiterLuma",hatBehindEyes:true)
        };
        public static string Portrait(int skin)=>heroArt.TryGetValue(skin,out var art)?art.portrait:"Stars/Unit"+skin;
        public static string Portrait(UnitSpec unit)=>string.IsNullOrEmpty(unit.portrait)?Portrait(unit.skin):unit.portrait;
        static readonly Color[] enamel = { Hex(0x164157), Hex(0x783c58), Hex(0x145343), Hex(0x2a5387), Hex(0x513771) };
        static readonly Color[] porcelain = { Hex(0xfff4df), Hex(0xffefe9), Hex(0xf6f8df), Hex(0xeff9ff), Hex(0xf9f0ff) };
        int ThemeId=>game.floorStyles[0];
        Color Navy=>enamel[ThemeId];
        Color Paper=>porcelain[ThemeId];
        static readonly Color Ink = Hex(0x10233e), Gold = Hex(0xffcf55),
            Pink = Hex(0xff8191), Mint = Hex(0x79ebcf), Cream = Hex(0xfff4db), Muted = Hex(0xc0d9e6);
        void Badge(float x, float y, float w, float h, Color color)
        {
            Box(x,y+3,w,h,Tint(.03f,.07f,.15f,.31f),h*.48f);
            Box(x,y,w,h,color,h*.48f);
        }
        enum Symbol { Diner, Hat, Book, Crate, Coin, Star, Dish, Rocket, Chest, Sun, Moon, Settings }
        void Icon(Symbol symbol,float cx,float cy,float side)
        {
            int i=(int)symbol;
            Region("CabinIcons",cx-side/2,cy-side/2,side,side,(i%4)*.25f,(i/4)/3f,.25f,1/3f);
        }
        void Button(float x,float y,float w,float h,string label,Color bg,Action action,int size=24,Symbol? icon=null)
        {
            bool enabled=action!=null;
            if(enabled) HitBox(x,y,w,h,action);
            bool down=enabled && Holding(x,y,w,h);
            float r=Mathf.Min(25,h*.48f);
            if(down)y+=3;
            else Box(x,y+4,w,h,Tint(.04f,.09f,.19f,.26f),r);
            Box(x,y,w,h,enabled?bg:Hex(0xdde2e6),r);
            if(enabled&&!down&&w>1.5f*h)Region("ButtonGlass",x,y,w,h,0,0,1,1);
            float offset=icon.HasValue?h*.75f:0;
            if(icon.HasValue) Icon(icon.Value,x+offset*.63f,y+h*.5f,offset);
            Text(x+offset,y,w-offset,h,label,size,enabled?Ink:Hex(0x555b70));
        }
        void Wallet(float x,float y,float w,float h,bool pill=true)
        {
            if(pill)Box(x,y,w,h,Ink,h/2);
            Icon(Symbol.Coin,x+h*.48f,y+h*.5f,h*.88f);
            string balance=game.coins.ToString("N0");
            int fontSize=Math.Min(24,(int)((w-h)*1.6f/balance.Length));
            Text(x+h*.85f,y,w-h,h,balance,fontSize,Gold);
        }
        float topInset;
        RoomFrame DrawDetailRoom(float h,float start)
        {
            roomStyle=suites[game.floorStyles[0]];
            var frame=new RoomFrame(h,start);
            DetailSky(frame);
            return frame;
        }
        BarLayout Kitchen=>new BarLayout(height);

        // Split the painting at its cream lip so cooks stay behind the counter.
        float CounterY => Kitchen.bar;

    }
}
