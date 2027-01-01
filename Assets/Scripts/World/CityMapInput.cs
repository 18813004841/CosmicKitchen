using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed class CityMapInput : MonoBehaviour,IDragHandler,IScrollHandler
    {
        internal ExpeditionUI ui;

        public void OnDrag(PointerEventData e)
        {
            if(!ui.MapOpen)return;
            e.eligibleForClick=false;
            var rect=(RectTransform)transform;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var to) &&
               RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position-e.delta,e.pressEventCamera,out var from))
                ui.PanMap(to-from);
        }

        public void OnScroll(PointerEventData e)
        {
            if(ui.MapOpen && e.scrollDelta.y!=0)ui.ZoomMap(e.scrollDelta.y>0?1:-1);
        }
    }

    public sealed partial class ExpeditionUI
    {
        internal bool MapOpen=>expanded;
        RectTransform atlas,compactParent,ruler;
        Text roomProgress,scaleLabel,chestProgress,rulerLabel;
        readonly RectTransform[] gridLines=new RectTransform[40];
        float mapTimeScale;
        int zoom;
        Vector2 SquadPoint=>new Vector2(trip.ExitCenter.x-entranceDelta.x,trip.ExitCenter.z-entranceDelta.z);

        Texture2D surveySkin;
        RectTransform chart,roomFill,chestFill;
        RawImage exitSymbol;
        Material mistMaterial,symbolMaterial;
        readonly RawImage[] margins=new RawImage[2];
        RectTransform bearing;
        const float PanelScale=1080f/941;
        Vector2 chartSize;

        // The skin uses top-left pixel coordinates. Only fixed trim and symbols
        // are sampled from it. All world geometry comes from the current city.
        RawImage Slice(Transform parent,string name,float x,float y,float w,float h,
            float cx,float cy,float width,float height)
        {
            var image=Node(parent,name,cx,cy,width,height).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.texture=surveySkin;
            image.uvRect=new Rect(x/941,1-(y+h)/1672,w/941,h/1672);
            return image;
        }

        RawImage Strip(Transform parent,string name,float x,float y,float w,float h,float top)
        {
            return Slice(parent,name,x,y,w,h,(x+w*.5f-470.5f)*PanelScale,
                -(y-top+h*.5f)*PanelScale,w*PanelScale,h*PanelScale);
        }

        void MapButton(Transform root,string title,int x,int y,int w,int h,int top,UnityEngine.Events.UnityAction action)
        {
            var art=Strip(root,title,x,y,w,h,top);
            art.raycastTarget=true;
            var button=art.gameObject.AddComponent<Button>();
            button.targetGraphic=art;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.onClick.AddListener(action);
            button.onClick.AddListener(sounds.Play);
        }

        RectTransform ProgressTrack(Transform parent,float x,Color tint)
        {
            var track=Box(parent,"Track",ColorOf(0x454845),x,-220,334,14).rectTransform;
            var fill=Box(track,"Fill",tint,0,0,0,14).rectTransform;
            fill.anchorMin=fill.anchorMax=fill.pivot=new Vector2(0,.5f);
            return fill;
        }

        void BuildAtlas()
        {
            compactParent=(RectTransform)radar.parent;
            surveySkin=Resources.Load<Texture2D>("World/SurveyPanel");
            var shade=Box(safe,"City atlas",ColorOf(0x0C1112),0,0,0,0);
            shade.raycastTarget=true;
            atlas=shade.rectTransform;
            atlas.anchorMin=Vector2.zero;
            atlas.anchorMax=Vector2.one;
            plan.gameObject.AddComponent<CityMapInput>().ui=this;
            mistMaterial=new Material(Resources.Load<Shader>("World/SurveyMist"));
            mistMaterial.SetVector("_WorldSize",worldSize);
            symbolMaterial=new Material(Resources.Load<Shader>("World/SurveySymbol"));

            var header=Node(atlas,"Survey",0,0,1080,0);
            header.anchorMin=header.anchorMax=new Vector2(.5f,1);
            Strip(header,"Title",0,0,368,110,0);
            Slice(header,"Inset",355,0,9,110,-2,-55*PanelScale,204*PanelScale,110*PanelScale);
            Strip(header,"Paused",570,0,263,110,0);
            MapButton(header,"关闭",833,0,108,110,0,ToggleCityMap);
            Plate(header,"Level badge",Bronze,0,-64,210,64);
            Plate(header,"Level inset",Ink,0,-64,204,58);
            Caption(header,"外界 Lv."+trip.Level,36,Gold,0,-64,200);
            Strip(header,"Rooms",0,110,150,118,0);
            Strip(header,"Chests",452,110,164,118,0);
            Strip(header,"End",906,110,35,118,0);
            foreach(float x in new[]{-194f,333f})
                Slice(header,"Panel",899,110,5,118,x,-169*PanelScale,304*PanelScale,118*PanelScale);
            roomProgress=Caption(header,"",36,Cream,-194,-175,351);
            chestProgress=Caption(header,"",36,Cream,332,-175,339);
            roomFill=ProgressTrack(header,-194,Green);
            chestFill=ProgressTrack(header,332,Gold);

            var footer=Node(atlas,"Legend",0,270*PanelScale,1080,0);
            footer.anchorMin=footer.anchorMax=new Vector2(.5f,0);
            Strip(footer,"Key",0,1402,941,137,1402);
            Strip(footer,"Base",0,1628,941,44,1402);
            Strip(footer,"Joint",375,1539,35,89,1402);
            Strip(footer,"Joint",655,1539,11,89,1402);
            MapButton(footer,"缩小",24,1539,112,89,1402,()=>ZoomMap(-1));
            MapButton(footer,"放大",253,1539,122,89,1402,()=>ZoomMap(1));
            MapButton(footer,"定位",410,1539,245,89,1402,()=>{zoom=Mathf.Max(1,zoom);origin=SquadPoint;RefreshAtlas();});
            MapButton(footer,"全图",666,1539,258,89,1402,()=>{zoom=0;RefreshAtlas();});
            Strip(footer,"Left",0,1539,24,89,1402);
            Strip(footer,"Right",924,1539,17,89,1402);
            Slice(footer,"Magnification",230,1539,16,89,-317,-181.5f*PanelScale,117*PanelScale,89*PanelScale);
            scaleLabel=Caption(footer,"",44,Gold,-317,-204,130);

            chart=Box(atlas,"Chart",ColorOf(0x10191B),0,22,1040,1200).rectTransform;
            chart.gameObject.AddComponent<RectMask2D>();
            for(int i=0;i<2;i++)
            {
                var margin=Node(chart,"Off map",0,0,0,0).gameObject.AddComponent<RawImage>();
                margin.raycastTarget=false;
                margin.texture=Texture2D.whiteTexture;
                margin.material=mistMaterial;
                margins[i]=margin;
            }
            var frame=Node(atlas,"Bezel",0,22,1080,1240);
            frame.anchorMin=new Vector2(.5f,0);
            frame.anchorMax=new Vector2(.5f,1);
            frame.sizeDelta=new Vector2(1080,-575);
            for(int side=0;side<2;side++)
            {
                var rail=Slice(frame,"Rail",side==0?4:919,360,18,52,0,0,20,-86).rectTransform;
                rail.anchorMin=new Vector2(side,0);
                rail.anchorMax=new Vector2(side,1);
                rail.pivot=new Vector2(side,.5f);
                for(int top=0;top<2;top++)
                {
                    var corner=Slice(frame,"Corner",side==0?4:884,top==1?234:1348,53,52,0,0,56,55).rectTransform;
                    corner.anchorMin=corner.anchorMax=corner.pivot=new Vector2(side,top);
                }
                var rim=Slice(frame,"Rim",98,side==0?1384:235,130,16,0,0,974,17).rectTransform;
                rim.anchorMin=rim.anchorMax=rim.pivot=new Vector2(.5f,side);
            }
            var compass=Slice(frame,"North",822,258,96,116,-80,-90,92,111).rectTransform;
            compass.anchorMin=compass.anchorMax=Vector2.one;
            var scalePlate=Box(frame,"Ruler",new Color(.04f,.07f,.07f,.85f),105,66,151,76).rectTransform;
            scalePlate.anchorMin=scalePlate.anchorMax=Vector2.zero;
            ruler=Box(scalePlate,"Scale",Cream,0,-19,100,3).rectTransform;
            for(int i=0;i<2;i++)
            {
                var tick=Box(ruler,"Tick",Cream,0,5,3,12).rectTransform;
                tick.anchorMin=tick.anchorMax=new Vector2(i,.5f);
            }
            rulerLabel=Label(scalePlate,"",26,Cream,0,9,145);
            for(int i=0;i<gridLines.Length;i++)
                gridLines[i]=Box(chart,"Grid",new Color(.66f,.86f,.86f,.08f),0,0,0,0).rectTransform;
            exitSymbol=Slice(marker,"Shelter",282,1418,60,54,0,0,54,49);
            exitSymbol.material=symbolMaterial;
            bearing=Node(radar,"Bearing halo",0,0,204,204);
            bearing.gameObject.AddComponent<SurveyBearing>().raycastTarget=false;
            bearing.SetSiblingIndex(1);
        }

        public void ToggleCityMap()
        {
            if(!plan || !trip.Exploring || HoldingPack)return;
            if(!atlas)BuildAtlas();
            expanded=!expanded;
            if(expanded)
            {
                mapTimeScale=Time.timeScale;
                Time.timeScale=0;
                atlas.SetAsLastSibling();
                zoom=0;
                roomProgress.text=$"探索房间  {trip.VisitedRooms}/{trip.RoomCount}";
                int opened=0;
                foreach(var mark in markers.Values)if(!mark.halo.enabled)opened++;
                chestProgress.text=markers.Count==0?"宝箱尚未发现":$"已开宝箱  {opened}/{markers.Count}";
                roomFill.sizeDelta=new Vector2(334f*trip.VisitedRooms/Mathf.Max(1,trip.RoomCount),14);
                chestFill.sizeDelta=new Vector2(334f*opened/Mathf.Max(1,markers.Count),14);
            }
            else Time.timeScale=mapTimeScale;
            stick.enabled=!expanded;
            pack.gameObject.SetActive(!expanded);
            atlas.gameObject.SetActive(expanded);
            radar.SetParent(expanded?chart:compactParent,false);
            if(expanded)radar.SetAsFirstSibling();
            radar.GetComponent<Image>().enabled=!expanded;
            exitSymbol.gameObject.SetActive(expanded);
            marker.Find("Home").gameObject.SetActive(!expanded);
            marker.Find("Inset").gameObject.SetActive(!expanded);
            marker.GetComponent<Image>().enabled=!expanded;
            fog.material=expanded?mistMaterial:null;
            bearing.gameObject.SetActive(expanded);
            radar.anchoredPosition=expanded?Vector2.zero:new Vector2(370,-27);
            player.gameObject.SetActive(true);
            player.sizeDelta=Vector2.one*(expanded?56:37);
            marker.localScale=Vector3.one*(expanded?1.2f:1);
            foreach(var dot in threats)dot.sizeDelta=Vector2.one*(expanded?16:10);
            foreach(var mark in markers.Values)
            {
                var symbol=mark.halo.GetComponentInChildren<RawImage>(true);
                if(expanded && !symbol)
                {
                    symbol=Slice(mark.halo.transform,"Supply",536,1421,60,49,0,0,50,41);
                    symbol.material=symbolMaterial;
                }
                if(symbol)symbol.gameObject.SetActive(expanded && mark.halo.enabled);
                mark.icon.enabled=!expanded || !mark.halo.enabled;
                mark.icon.rectTransform.sizeDelta=new Vector2(23,25)*(expanded?1.4f:1);
            }
            RefreshAtlas();
        }

        internal void ZoomMap(int step)
        {
            if(zoom==0)origin=SquadPoint;
            zoom=Mathf.Clamp(zoom+step,0,3);
            RefreshAtlas();
        }

        internal void PanMap(Vector2 delta)
        {
            if(zoom==0)return;
            origin-=delta/units;
            RefreshAtlas();
        }

        void RefreshAtlas()
        {
            if(expanded)
            {
                var bounds=chartSize=new Vector2(1040,safe.rect.height-610);
                chart.sizeDelta=bounds;
                float fit=Mathf.Min(bounds.x/worldSize.x,bounds.y/worldSize.y);
                units=fit*(1+zoom);
                var size=Vector2.Min(bounds,worldSize*units);
                plan.rectTransform.sizeDelta=size;
                scaleLabel.text=(1+zoom)+"×";
            }
            else plan.rectTransform.sizeDelta=Vector2.one*268;
            radar.sizeDelta=plan.rectTransform.sizeDelta+Vector2.one*26;
            Track(-1,trip.ExitCenter-entranceDelta);
            if(expanded)
            {
                bearing.anchoredPosition=player.anchoredPosition;
                bearing.localRotation=player.localRotation;
                bearing.gameObject.SetActive(player.gameObject.activeSelf);
                // Extend the fog, not the terrain, across unused space on rectangular maps.
                var view=plan.rectTransform.sizeDelta;
                int axis=view.x<chartSize.x?0:1;
                var band=chartSize;
                band[axis]=(chartSize[axis]-view[axis])*.5f;
                for(int i=0;i<margins.Length;i++)
                {
                    var margin=margins[i];
                    margin.gameObject.SetActive(band[axis]>.01f);
                    var center=Vector2.zero;
                    center[axis]=(i-.5f)*(view[axis]+band[axis]);
                    margin.rectTransform.sizeDelta=band;
                    margin.rectTransform.anchoredPosition=center;
                    var scale=new Vector2(1/(units*worldSize.x),1/(units*worldSize.y));
                    margin.uvRect=new Rect(plan.uvRect.center+Vector2.Scale(center-band*.5f,scale),Vector2.Scale(band,scale));
                }
                UpdateGrid();
            }
            var enemies=trip.Combat.enemies;
            SetThreats(enemies.Count);
            for(int i=0;i<enemies.Count;i++)Track(i,enemies[i].Pos);
            ShowEntrance(entranceDelta,nearEntrance);
        }

        void UpdateGrid()
        {
            float step=10;
            while(step*units<56)step*=2;
            while(step*units>126)step*=.5f;
            if(expanded)
            {
                ruler.sizeDelta=new Vector2(step*units,3);
                rulerLabel.text=step+" m";
            }
            // Snap the grid to world coordinates so it moves with the streets.
            var size=chartSize;
            for(int i=0;i<gridLines.Length;i++)
            {
                int axis=i%2;
                float spacing=2*step*units;
                float offset=Mathf.Repeat(size[axis]*.5f-origin[axis]*units,spacing)+i/2*spacing;
                var line=gridLines[i];
                line.gameObject.SetActive(expanded && offset<size[axis]);
                if(!line.gameObject.activeSelf)continue;
                var span=size;
                span[axis]=2;
                line.sizeDelta=span;
                var at=Vector2.zero;
                at[axis]=offset-size[axis]*.5f;
                line.anchoredPosition=at;
            }
        }
    }
}
