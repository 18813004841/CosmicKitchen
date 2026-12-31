using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed class ExpeditionUI : MonoBehaviour
    {
        readonly Color navy = ColorOf(0x102036), slate = ColorOf(0x25405B);
        readonly List<RectTransform> threats = new List<RectTransform>();
        RectTransform safe, picker, radar, player;
        Button go;
        Text count,score;
        Font battleFont;
        int previousKills=-1, previousAlive=-1;
        WorldStick stick;
        Expedition trip;
        HomeScene home;
        Sprite circle;
        Texture2D texture;
        RawImage plan, fog;
        Texture2D fogTexture;
        const int MapWidth=(int)City.CityPlan.Width, MapHeight=(int)City.CityPlan.Depth;
        byte[] opacity;
        byte[] houseCover;
        readonly Dictionary<Vector2,List<int>> unexploredHouses=new Dictionary<Vector2,List<int>>();
        Vector2Int? lastCell;
        bool expanded;
        Vector2 origin;
        float units;
        public Vector2 Direction => stick.Value;

        RectTransform Node(Transform parent, string label, float x, float y, float w, float h)
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,y);
            return rect;
        }

        Image Box(Transform parent, string label, Color color, float x, float y, float w, float h)
        {
            var img = Node(parent,label,x,y,w,h).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Label(Transform parent, string value, int size, Color color, float x=0, float y=0, float w=840)
        {
            var t = Node(parent,"Label",x,y,w,size*1.65f).gameObject.AddComponent<Text>();
            t.font = battleFont;
            t.fontSize = size;
            t.raycastTarget = false;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = value;
            return t;
        }

        Button Action(Transform parent, string value, Color bg, Color fg, float x, float y,
            float w, float h, UnityAction click)
        {
            var img = Box(parent,value,bg,x,y,w,h);
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Label(img.transform,value,Mathf.Min(42,(int)(h*.41f)),fg,0,0,w);
            return button;
        }

        void LateUpdate()
        {
            if(hint && hint.text.Length>0 && Time.unscaledTime>hideHint)hint.text="";
            var area = GameViewport.SafeArea;
            if (area.width <= 0 || area.height <= 0) return;
            safe.anchoredPosition = area.center - new Vector2(Screen.width,Screen.height)*.5f;
            float scale = Mathf.Min(area.width/1080, area.height/(trip.Exploring?1800:1920));
            safe.localScale = Vector3.one * scale;
            safe.sizeDelta = area.size / scale;
        }

        public void Initialize(Expedition expedition, HomeScene source)
        {
            trip = expedition;
            home = source;
            battleFont=Resources.Load<Font>("BattleUI");
            var canvas = Node(transform,"HUD",0,0,0,0).gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            safe = Node(canvas.transform,"Safe",0,0,1080,1800);
            LateUpdate();
            picker = Node(safe,"Deployment",0,0,1080,1920);
            var left=Slant(picker,ink,-229,848,622,120,0,50);
            var shelter=Box(left.transform,"Shelter",Color.white,-180,0,122,110);
            shelter.sprite=home.shelters[trip.Level-1];
            shelter.preserveAspect=true;
            Type(picker,"外界",49,paper,-276,850,150);
            Type(picker,"Lv."+trip.Level,48,yellow,-146,848,160);
            Slant(picker,yellow,300,848,480,120,50,0);
            Type(picker,"敌人等级   "+trip.Level,34,ink,336,848,344);
            for(int i=0;i<5;i++)
            {
                var image=Node(picker,"Portrait "+i,0,337,0,902).gameObject.AddComponent<RawImage>();
                image.raycastTarget=false;
                portraits[i]=image;
                if(i>0) dividers[i]=Box(picker,"Divider",ink,0,337,5,902).rectTransform;
                tags[i]=Box(picker,"Slot "+i,yellow,0,0,52,40).rectTransform;
                Type(tags[i],(i+1).ToString("00"),26,ink,0,0,52);
            }
            Box(picker,"Panel",ink,0,-1200,1080,2170);
            Box(picker,"Stripe",yellow,0,-118,1080,8);
            Type(picker,"出战阵容",48,paper,-392,-190,258);
            count=Type(picker,"",48,yellow,438,-190,190);
            hint=Type(picker,"",25,yellow,38,-190,470);
            var viewport=Box(picker,"Cards",Color.clear,0,-452,1080,402);
            viewport.raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport.rectTransform;
            scroll.vertical=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=64;
            content=Node(viewport.transform,"Content",0,0,1080,402);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(0,.5f);
            scroll.content=content;
            atlas=Resources.Load<Texture2D>("Formation/Cards");
            var track=Box(picker,"Track",ColorOf(0x424447),0,-673,984,6);
            thumb=Box(track.transform,"Progress",yellow,0,0,144,6).rectTransform;
            thumb.anchorMin=thumb.anchorMax=thumb.pivot=new Vector2(0,.5f);
            scroll.onValueChanged.AddListener(v=>Progress(v.x));
            var back=Action(picker,"返回仓库",ink,paper,-344,-844,300,136,trip.ReturnHome);
            back.GetComponentInChildren<Text>().fontStyle=FontStyle.Bold;
            Line(-461,-830,39,45,paper);
            Line(-461,-857,39,-45,paper);
            var enter=Slant(picker,yellow,172,-844,736,136,42,0);
            enter.raycastTarget=true;
            go=enter.gameObject.AddComponent<Button>();
            go.targetGraphic=enter;
            go.navigation=new Navigation{mode=Navigation.Mode.None};
            go.onClick.AddListener(trip.Deploy);
            Type(picker,"进入外界",48,ink,145,-844,330);
            Line(365,-840,90,0,ink);
            Line(372,-822,52,-45,ink);
            Line(372,-858,52,45,ink);
        }

        static readonly Color ink=ColorOf(0x17191D),paper=ColorOf(0xFAF7EF),yellow=ColorOf(0xFFDA24);
        readonly RectTransform[] dividers=new RectTransform[Expedition.Limit];
        readonly RawImage[] portraits=new RawImage[Expedition.Limit];
        readonly RectTransform[] tags=new RectTransform[5];
        readonly List<Card> cards=new List<Card>();
        readonly List<int> order=new List<int>();
        RectTransform content,thumb;
        ScrollRect scroll;
        Texture2D atlas;
        Text hint;
        float hideHint;
        sealed class Card
        {
            public Button button;
            public SlantedImage art;
            public Text title,role,number;
        }

        Text Type(Transform parent,string value,int size,Color color,float x,float y,float width)
        {
            var t=Label(parent,value,size,color,x,y,width);
            t.fontStyle=FontStyle.Bold;
            return t;
        }

        SlantedImage Slant(Transform parent,Color fill,float x,float y,float w,float h,float left,float right)
        {
            var img=Node(parent,"Slant",x,y,w,h).gameObject.AddComponent<SlantedImage>();
            img.left=left;
            img.right=right;
            img.color=fill;
            img.raycastTarget=false;
            return img;
        }

        void Line(float x,float y,float length,float degrees,Color color)
        {
            Box(picker,"Arrow",color,x,y,length,7).transform.localRotation=Quaternion.Euler(0,0,degrees);
        }

        public void Slot(int slot,RenderTexture atlas,float x,float width,Rect uv)
        {
            bool visible=atlas!=null;
            var portrait=portraits[slot];
            portrait.gameObject.SetActive(visible);
            portrait.texture=atlas;
            portrait.uvRect=uv;
            portrait.rectTransform.sizeDelta=new Vector2(width,902);
            portrait.rectTransform.anchoredPosition=new Vector2(x,337);
            if(slot>0)
            {
                dividers[slot].gameObject.SetActive(visible);
                dividers[slot].anchoredPosition=new Vector2(x-width*.5f,337);
            }
            tags[slot].gameObject.SetActive(visible);
            tags[slot].anchoredPosition=new Vector2(x,-94);
        }

        Card CreateCard(int index)
        {
            var hit=Box(content,"Hero "+index,Color.clear,0,0,198,400);
            Box(hit.transform,"Caption hit",Color.clear,0,-145,198,110).raycastTarget=true;
            hit.rectTransform.anchorMin=hit.rectTransform.anchorMax=new Vector2(0,.5f);
            var b=hit.gameObject.AddComponent<Button>();
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.onClick.AddListener(()=>trip.Toggle(index));
            var art=Slant(hit.transform,Color.white,0,52,240,284,48,48);
            art.texture=atlas;
            art.raycastTarget=true;
            var badge=Slant(hit.transform,yellow,-46,170,68,48,8,8);
            return new Card { button=b,art=art,number=Type(badge.transform,"",31,ink,0,0,54),
                title=Type(hit.transform,"",36,paper,0,-130,196),
                role=Type(hit.transform,"",26,ColorOf(0xB9BCC0),0,-178,196) };
        }

        void Progress(float fraction)
        {
            thumb.anchoredPosition=new Vector2((984-thumb.sizeDelta.x)*Mathf.Clamp01(fraction),0);
        }

        public void Full()
        {
            hint.text="已满 请先取消一名";
            hideHint=Time.unscaledTime+1.6f;
        }

        public void Refresh()
        {
            int n=trip.roster.Count, chosen=trip.Selection.Count;
            count.text=chosen+" / 5";
            hint.text="";
            go.interactable=chosen>0;
            order.Clear();
            order.AddRange(trip.Selection);
            for(int i=0;i<n;i++)if(!order.Contains(i))order.Add(i);
            while(cards.Count<n)cards.Add(CreateCard(cards.Count));
            for(int i=n;i<cards.Count;i++)cards[i].button.gameObject.SetActive(false);
            float width=Mathf.Max(1080,n*198+52);
            content.sizeDelta=new Vector2(width,402);
            thumb.sizeDelta=new Vector2(984*1080/width,6);
            scroll.StopMovement();
            float offset=Mathf.Clamp(-content.anchoredPosition.x,0,width-1080);
            content.anchoredPosition=Vector2.left*offset;
            Progress(width>1080?offset/(width-1080):0);
            for(int i=0;i<n;i++)
            {
                int index=order[i];
                var u=trip.roster[index];
                var card=cards[index];
                card.button.gameObject.SetActive(true);
                ((RectTransform)card.button.transform).anchoredPosition=new Vector2(132+198*i,0);
                int tile=u.id-1001;
                card.art.uvRect=new Rect((tile%6+.005f)/6,(5-tile/6+.005f)/6,.99f/6,.99f/6);
                card.art.color=i<chosen?Color.white:new Color(.64f,.64f,.64f,1);
                card.title.text=u.name;
                card.role.text=u.element=="无"?u.role:u.element+" · "+u.role;
                card.number.transform.parent.gameObject.SetActive(i<chosen);
                card.number.text=(i+1).ToString();
            }
        }

        public void ShowMap()
        {
            picker.gameObject.SetActive(false);
            // Keep the drag surface behind the HUD so buttons receive their own gestures.
            var surface=Box(safe.parent,"Movement",Color.clear,0,0,0,0);
            surface.rectTransform.SetAsFirstSibling();
            surface.rectTransform.anchorMin=Vector2.zero;
            surface.rectTransform.anchorMax=Vector2.one;
            surface.raycastTarget=true;
            stick=surface.gameObject.AddComponent<WorldStick>();
            var top=Node(safe,"Status",0,-141,1080,260);
            top.anchorMin=top.anchorMax=new Vector2(.5f,1);
            Box(top,"Level",navy,-345,48,320,98);
            Label(top,"外界  Lv."+trip.Level,40,Gold,-345,48,310);
            Action(top,"返回仓库",navy,White,trip.CityField?0:360,48,290,98,trip.ReturnHome);
            Box(top,"Kills",navy,-345,-45,320,74);
            score=Label(top,"",30,Green,-345,-45,310);
            radar=Box(top,"Radar",new Color(.04f,.1f,.17f,.87f),0,0,254,228).rectTransform;
            if(trip.CityField)
            {
                radar.anchoredPosition=new Vector2(378,-16);
                radar.sizeDelta=new Vector2(278,278);
                plan=Node(radar,"Streets",0,0,268,268).gameObject.AddComponent<RawImage>();
                plan.texture=trip.CityField.Map;
                fog=Node(plan.transform,"Unexplored",0,0,0,0).gameObject.AddComponent<RawImage>();
                fog.rectTransform.anchorMin=Vector2.zero;
                fog.rectTransform.anchorMax=Vector2.one;
                fog.raycastTarget=false;
                fog.color=Color.black;
                fogTexture=new Texture2D(MapWidth,MapHeight,TextureFormat.Alpha8,false)
                    {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                fog.texture=fogTexture;
                opacity=new byte[MapWidth*MapHeight];
                System.Array.Fill(opacity,byte.MaxValue);
                IndexHouses();
                var button=plan.gameObject.AddComponent<Button>();
                button.transition=Selectable.Transition.None;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                button.onClick.AddListener(ToggleCityMap);
                player=Node(radar,"Squad",0,0,36,36);
                for(int row=0;row<9;row++)
                    Box(player,"Heading",ColorOf(0x32FFDA),0,16-row*4,4+row*3.6f,4.5f);
            }
            else
            {
                Box(radar,"X",slate,0,0,230,2);
                Box(radar,"Z",slate,0,0,2,204);
                player=Box(radar,"Squad",Green,0,0,16,16).rectTransform;
            }
            texture=new Texture2D(128,128,TextureFormat.RGBA32,false);
            for(int y=0;y<128;y++)
                for(int x=0;x<128;x++)
                {
                    float radius = new Vector2(x-63.5f,y-63.5f).magnitude;
                    texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(63.5f-radius)));
                }
            texture.Apply(false,true);
            circle=Sprite.Create(texture,new Rect(0,0,128,128),Vector2.one*.5f);
            var pad=Box(safe,"Joystick",new Color(.03f,.1f,.19f,.62f),0,0,362,362);
            pad.gameObject.SetActive(false);
            pad.sprite=circle;
            var knob=Box(pad.transform,"Grip",Green,0,0,142,142);
            knob.sprite=circle;
            stick.pad=pad.rectTransform;
            stick.knob=knob.rectTransform;
        }

        public void ToggleCityMap()
        {
            if(!plan || !trip.Exploring)return;
            expanded=!expanded;
            radar.anchoredPosition=expanded?new Vector2(0,-safe.rect.height*.5f+141):new Vector2(378,-16);
            plan.rectTransform.sizeDelta=expanded?new Vector2(City.CityPlan.Width,City.CityPlan.Depth)*3.6f:Vector2.one*268;
            radar.sizeDelta=plan.rectTransform.sizeDelta+Vector2.one*10;
        }

        public void Score(int kills,int alive)
        {
            if(previousKills==kills && previousAlive==alive)return;
            previousKills=kills;
            previousAlive=alive;
            score.text="击败 "+kills+"   存活 "+alive;
            if(alive>0)return;
            stick.gameObject.SetActive(false);
            var end=Box(safe,"Defeat",navy,0,0,800,440);
            Label(end.transform,"全队阵亡",58,Gold,0,123);
            Label(end.transform,"本次击败  "+kills,36,White,0,28);
            Action(end.transform,"返回仓库",Green,navy,0,-105,480,120,trip.ReturnHome);
        }

        public void SetThreats(int total)
        {
            while(threats.Count<total)
            {
                threats.Add(Box(radar,"Enemy",ColorOf(0xFF7766),0,0,9,9).rectTransform);
                player.SetAsLastSibling();
            }
            for(int i=plan?total:0;i<threats.Count;i++)
                if(threats[i].gameObject.activeSelf!=(i<total))threats[i].gameObject.SetActive(i<total);
        }

        // One texel per world unit. Keep the clearest view seen during this expedition.
        static Vector2Int MapCell(Vector2 p)=>new Vector2Int(
            Mathf.FloorToInt(p.x+MapWidth*.5f),Mathf.FloorToInt(p.y+MapHeight*.5f));

        void IndexHouses()
        {
            houseCover=new byte[opacity.Length];
            foreach(var lot in trip.CityField.Lots)
            {
                if(lot.type>=City.CityPlan.BuildingCount)continue;
                // Cover rotated walls and door markers, including the bilinear filter edge.
                var half=lot.half+Vector2.one*.9f;
                var extent=Vector2.one*half.magnitude;
                var min=MapCell(lot.center-extent);
                var max=MapCell(lot.center+extent);
                var cells=new List<int>();
                for(int y=Mathf.Max(0,min.y);y<=Mathf.Min(MapHeight-1,max.y);y++)
                for(int x=Mathf.Max(0,min.x);x<=Mathf.Min(MapWidth-1,max.x);x++)
                {
                    var delta=new Vector2(x+.5f-MapWidth*.5f,y+.5f-MapHeight*.5f)-lot.center;
                    if(Mathf.Abs(Vector2.Dot(delta,lot.right))>half.x ||
                       Mathf.Abs(Vector2.Dot(delta,lot.Back))>half.y)continue;
                    int i=y*MapWidth+x;
                    houseCover[i]++;
                    cells.Add(i);
                }
                unexploredHouses.Add(lot.center,cells);
            }
        }

        void Reveal(Vector2 point)
        {
            const int radius=20, fade=5;
            // Crossing the threshold can happen without changing the map texel.
            bool changed=false;
            var interior=trip.CityField.InteriorCenter;
            if(interior.HasValue && unexploredHouses.TryGetValue(interior.Value,out var cells))
            {
                // Adjacent buildings may share a padded edge.
                foreach(int i in cells)if(--houseCover[i]==0)opacity[i]=0;
                unexploredHouses.Remove(interior.Value);
                changed=true;
            }
            var cell=MapCell(point);
            if(lastCell==cell && !changed)return;
            var from=lastCell??cell;
            lastCell=cell;
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(from,cell)/fade));
            for(int step=1;step<=steps;step++)
            {
                var center=Vector2.Lerp(from,cell,(float)step/steps);
                for(int y=Mathf.Max(0,(int)center.y-radius);y<=Mathf.Min(MapHeight-1,(int)center.y+radius);y++)
                for(int x=Mathf.Max(0,(int)center.x-radius);x<=Mathf.Min(MapWidth-1,(int)center.x+radius);x++)
                {
                    int i=y*MapWidth+x;
                    if(houseCover[i]!=0 || opacity[i]==0)continue;
                    float distance=(new Vector2(x,y)-center).magnitude;
                    if(distance>=radius)continue;
                    byte alpha=(byte)Mathf.RoundToInt(Mathf.SmoothStep(0,255,(distance-radius+fade)/fade));
                    if(alpha>=opacity[i])continue;
                    opacity[i]=alpha;
                    changed=true;
                }
            }
            if(!changed)return;
            fogTexture.LoadRawTextureData(opacity);
            fogTexture.Apply(false);
        }

        public void Track(int index, Vector3 position)
        {
            var dot=index<0 ? player : threats[index];
            Vector2 point=new Vector2(position.x,position.z);
            if(!plan){dot.anchoredPosition=point*2.1f;return;}
            var size=plan.rectTransform.sizeDelta;
            if(index<0)
            {
                const float w=City.CityPlan.Width,h=City.CityPlan.Depth;
                units=expanded?size.x/w:size.x/156;
                var edge=(new Vector2(w,h)-size/units)*.5f;
                origin=expanded?Vector2.zero:new Vector2(Mathf.Clamp(point.x,-edge.x,edge.x),Mathf.Clamp(point.y,-edge.y,edge.y));
                var uv=new Vector2(size.x/w,size.y/h)/units;
                plan.uvRect=new Rect(new Vector2(.5f+origin.x/w,.5f+origin.y/h)-uv*.5f,uv);
                fog.uvRect=plan.uvRect;
                Reveal(point);
                player.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(trip.Heading.x,trip.Heading.z)*Mathf.Rad2Deg);
            }
            var at=(point-origin)*units;
            if(index>=0)
            {
                var cell=MapCell(point);
                bool seen=cell.x>=0 && cell.x<MapWidth && cell.y>=0 && cell.y<MapHeight &&
                    opacity[cell.y*MapWidth+cell.x]<128 &&
                    Mathf.Abs(at.x)<=size.x*.5f && Mathf.Abs(at.y)<=size.y*.5f;
                if(dot.gameObject.activeSelf!=seen)dot.gameObject.SetActive(seen);
                if(!seen)return;
            }
            dot.anchoredPosition=new Vector2(Mathf.Clamp(at.x,5-size.x/2,size.x/2-5),Mathf.Clamp(at.y,5-size.y/2,size.y/2-5));
        }

        void OnDestroy()
        {
            if(fogTexture)
            {
                if(Application.isPlaying)Destroy(fogTexture);else DestroyImmediate(fogTexture);
            }
            if (Application.isPlaying) { Destroy(circle); Destroy(texture); }
            else { DestroyImmediate(circle); DestroyImmediate(texture); }
        }
    }
}
