using System.Globalization;
using Sanctuary.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sanctuary.Home
{
    internal sealed class ResourceBar
    {
        static readonly int[] Items={Supplies.Food,Supplies.Water};
        readonly Text[] values=new Text[Items.Length];
        readonly int[] previous=new int[Items.Length];
        readonly Text energy;
        long lastEnergy=-1;
        readonly Font font;
        public readonly Graphic Avatar,Stock;

        public ResourceBar(Transform hud,Texture atlas,Font face)
        {
            font=face;
            var root=Node(hud,"Resources",0,0,941,114);
            root.localScale=Vector3.one*WorkbenchFrame.Scale;
            root.anchoredPosition=Vector2.up*(836-57)*WorkbenchFrame.Scale;

            WorkbenchArt.Plate(root,"Backing",WorkbenchArt.Leather,19.5f,0,740,114);
            var avatar=Node(root,"Avatar",-410.5f,0,120,114).gameObject.AddComponent<RawImage>();
            avatar.texture=atlas;
            avatar.uvRect=new Rect(0,1-114/1672f,120/941f,114/1672f);
            // Mirror the clean corner over the baked-in level badge.
            var corner=Node(avatar.transform,"Corner",-29,-37.5f,62,39).gameObject.AddComponent<RawImage>();
            corner.texture=atlas;
            corner.uvRect=new Rect(120/941f,1-114/1672f,-58/941f,39/1672f);
            corner.raycastTarget=false;
            Avatar=avatar;
            var gear=Node(root,"Gear",430,0,81,114).gameObject.AddComponent<RawImage>();
            gear.texture=atlas;
            gear.uvRect=new Rect(860/941f,1-114/1672f,81/941f,114/1672f);
            gear.raycastTarget=false;
            var balance=Node(root,"Energy",-216,0,262,94);
            Plate(balance,262,94);
            var bolt=Node(balance,"Energy icon",-71,0,62,62).gameObject.AddComponent<RawImage>();
            bolt.texture=Resources.Load<Texture2D>("Home/Energy");
            bolt.raycastTarget=false;
            energy=Counter(balance,28,141,34,HomeScene.Green);

            var stock=Node(root,"Stock",151,0,470,114).gameObject.AddComponent<Image>();
            stock.color=Color.clear;
            Stock=stock;
            for(int i=0;i<Items.Length;i++)
            {
                int item=Items[i];
                var cell=Node(stock.transform,Supplies.Names[item],(i-.5f)*235,0,235,94);
                Plate(cell,235,94);
                Supplies.Icon(cell,item,-57,0,69,false);
                values[i]=Counter(cell,30,116,34,HomeScene.White);
                previous[i]=-1;
            }
        }

        static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.sizeDelta=new Vector2(w,h);
            t.anchoredPosition=new Vector2(x,y);
            return t;
        }

        static void Plate(Transform parent,float width,float height)
        {
            WorkbenchArt.Plate(parent,"Frame",WorkbenchArt.Steel,0,0,width,height);
        }

        Text Counter(Transform parent,float x,float width,int size,Color color)
        {
            var value=Node(parent,"Value",x,0,width,size*1.35f).gameObject.AddComponent<Text>();
            value.font=font;
            value.fontStyle=FontStyle.Bold;
            value.color=color;
            value.alignment=TextAnchor.MiddleCenter;
            value.horizontalOverflow=HorizontalWrapMode.Wrap;
            value.resizeTextForBestFit=true;
            value.resizeTextMinSize=6;
            value.resizeTextMaxSize=value.fontSize=size;
            value.raycastTarget=false;
            value.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            return value;
        }

        public void Display(LootBag bag)
        {
            if(lastEnergy!=bag.energy)
            {
                lastEnergy=bag.energy;
                energy.text=lastEnergy.ToString("N0",CultureInfo.InvariantCulture);
            }
            for(int i=0;i<Items.Length;i++)
            {
                int count=bag.supplies[Items[i]];
                if(previous[i]==count)continue;
                previous[i]=count;
                values[i].text=count.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
