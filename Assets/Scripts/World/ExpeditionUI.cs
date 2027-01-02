using System.Collections.Generic;
using Sanctuary.Home;
using UnityEngine;
using UnityEngine.UI;
using static Sanctuary.Home.HomeScene;

namespace Sanctuary.World
{
    public sealed partial class ExpeditionUI : MonoBehaviour
    {
        readonly Color navy = ColorOf(0x211D19), slate = ColorOf(0x836744);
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
        int MapWidth,MapHeight;
        Vector2 worldSize,fogDensity;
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

        Sprite mapFrame;
        Texture2D instruments;

        RawImage Instrument(Transform parent,string name,Rect pixels,float size)
        {
            var image=Node(parent,name,0,0,size,size).gameObject.AddComponent<RawImage>();
            image.texture=instruments;
            image.uvRect=new Rect(pixels.x/1024,1-pixels.yMax/1024,pixels.width/1024,pixels.height/1024);
            image.raycastTarget=false;
            return image;
        }

        void BuildStatus(RectTransform top)
        {
            instruments=Resources.Load<Texture2D>("Home/FieldHUD");
            var level=Instrument(top,"Level",new Rect(0,0,720,280),360).rectTransform;
            level.sizeDelta=new Vector2(360,140);
            level.anchoredPosition=new Vector2(-336,40);
            var icon=Box(level,"Shelter",White,-120,32,74,74);
            icon.sprite=home.shelters[trip.Level-1];
            icon.preserveAspect=true;
            Caption(level,trip.IsArena?trip.ElementName+"系":"外界",40,Cream,-28,32,98);
            Caption(level,"Lv."+trip.Level,39,Gold,88,32,130);
            score=Caption(level,"",31,Cream,0,-32,318);
            score.resizeTextForBestFit=true;
            score.resizeTextMinSize=18;
            score.resizeTextMaxSize=31;

            mapFrame=Sprite.Create(instruments,new Rect(0,120,600,600),Vector2.one*.5f,
                200,0,SpriteMeshType.FullRect,new Vector4(78,78,78,78));
            var map=Box(top,"Radar",White,8,-3,268,236);
            map.sprite=mapFrame;
            map.type=Image.Type.Sliced;
            radar=map.rectTransform;
        }

        void LateUpdate()
        {
            if(hideHint>0 && Time.unscaledTime>hideHint)ResetHint();
            var area = GameViewport.SafeArea;
            if (area.width <= 0 || area.height <= 0) return;
            safe.anchoredPosition = area.center - new Vector2(Screen.width,Screen.height)*.5f;
            float scale = Mathf.Min(area.width/1080, area.height/(trip.Exploring?1800:1920));
            safe.localScale = Vector3.one * scale;
            safe.sizeDelta = area.size / scale;
            if(expanded && !Mathf.Approximately(chartSize.y,safe.rect.height-610))RefreshAtlas();
            UpdateLootUI();
            UpdateExit();
            PositionPortal();
            UpdateBuffs();
        }

        InterfaceSounds sounds;

        public void Initialize(Expedition expedition, HomeScene source,Camera camera)
        {
            sounds=new InterfaceSounds(camera);
            trip = expedition;
            home = source;
            battleFont=Supplies.Font;
            var canvas = Node(transform,"HUD",0,0,0,0).gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            safe = Node(canvas.transform,"Safe",0,0,1080,1800);
            LateUpdate();
            BuildDeployment();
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
            BuildStatus(top);
            BuildStamina(top);
            if(trip.IsArena)BuildWaves(top);
            else if(trip.CityField)
            {
                radar.anchoredPosition=new Vector2(370,-27);
                radar.sizeDelta=new Vector2(294,294);
                plan=Node(radar,"Streets",0,0,268,268).gameObject.AddComponent<RawImage>();
                plan.texture=trip.CityField.Map;
                worldSize=trip.CityField.Dimensions;
                MapWidth=Mathf.CeilToInt(worldSize.x);
                MapHeight=Mathf.CeilToInt(worldSize.y);
                fogDensity=new Vector2(MapWidth/worldSize.x,MapHeight/worldSize.y);
                fog=Node(plan.transform,"Unexplored",0,0,0,0).gameObject.AddComponent<RawImage>();
                fog.rectTransform.anchorMin=Vector2.zero;
                fog.rectTransform.anchorMax=Vector2.one;
                fog.raycastTarget=false;
                fog.color=ColorOf(0x0C171C);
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
                button.onClick.AddListener(sounds.Play);
                player=Instrument(radar,"Squad",new Rect(746,20,132,124),37).rectTransform;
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
            var pad=Instrument(safe,"Joystick",new Rect(614,308,408,408),262);
            pad.gameObject.SetActive(false);
            var knob=Instrument(pad.transform,"Grip",new Rect(690,702,260,260),88);
            stick.pad=pad.rectTransform;
            stick.knob=knob.rectTransform;
            if(!trip.IsArena)CreateEntranceMarker();
            CreatePack();
        }

        public void Score(int kills,int alive)
        {
            if(previousKills==kills && previousAlive==alive)return;
            previousKills=kills;
            previousAlive=alive;
            score.text="击败 <color=#FFD06B>"+kills+"</color>    存活 <color=#70ECC0>"+alive+"</color>";
        }

        public void SetThreats(int total)
        {
            while(threats.Count<total)
            {
                threats.Add(Disc(radar,"Enemy",ColorOf(0xFF5140),0,0,10).rectTransform);
                player.SetAsLastSibling();
            }
            for(int i=plan?total:0;i<threats.Count;i++)
                if(threats[i].gameObject.activeSelf!=(i<total))threats[i].gameObject.SetActive(i<total);
        }

        // Round only the texture resolution, keeping world coordinates exact. Keep the clearest view seen during this expedition.
        Vector2Int MapCell(Vector2 p)=>new Vector2Int(
            Mathf.FloorToInt(p.x*fogDensity.x+MapWidth*.5f),Mathf.FloorToInt(p.y*fogDensity.y+MapHeight*.5f));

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
                    var delta=new Vector2((x+.5f-MapWidth*.5f)/fogDensity.x,(y+.5f-MapHeight*.5f)/fogDensity.y)-lot.center;
                    if(Mathf.Abs(Vector2.Dot(delta,lot.right))>half.x ||
                       Mathf.Abs(Vector2.Dot(delta,lot.Back))>half.y)continue;
                    int i=y*MapWidth+x;
                    houseCover[i]++;
                    cells.Add(i);
                }
                unexploredHouses.Add(lot.center,cells);
            }
        }

        bool revealed;
        internal bool RevealCity()
        {
            if(!plan || revealed)return false;
            revealed=true;
            System.Array.Clear(opacity,0,opacity.Length);
            fogTexture.LoadRawTextureData(opacity);
            fogTexture.Apply(false);
            return true;
        }

        void Reveal(Vector2 point)
        {
            if(revealed)return;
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
                    float distance=new Vector2((x-center.x)/fogDensity.x,(y-center.y)/fogDensity.y).magnitude;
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
                float w=worldSize.x,h=worldSize.y;
                // The 20-unit reveal radius should fill most of the compact radar.
                if(!expanded)units=size.x/Mathf.Min(48,Mathf.Min(w,h));
                var edge=Vector2.Max(Vector2.zero,(new Vector2(w,h)-size/units)*.5f);
                origin=Vector2.Max(-edge,Vector2.Min(edge,expanded?origin:point));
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
            float inset=expanded?(index<0?28:8):5;
            var limit=size*.5f-Vector2.one*inset;
            dot.anchoredPosition=Vector2.Max(-limit,Vector2.Min(limit,at));
            if(index<0 && expanded)player.gameObject.SetActive(Mathf.Abs(at.x)<=size.x/2 && Mathf.Abs(at.y)<=size.y/2);
            if(index<0){TrackChests(size);TrackPeople(size);}
        }

        void OnDestroy()
        {
            if(ArenaPaused)Time.timeScale=arenaScale;
            if(mistMaterial){if(Application.isPlaying)Destroy(mistMaterial);else DestroyImmediate(mistMaterial);}
            if(symbolMaterial){if(Application.isPlaying)Destroy(symbolMaterial);else DestroyImmediate(symbolMaterial);}
            if(expanded)Time.timeScale=mapTimeScale;
            if(mapFrame){if(Application.isPlaying)Destroy(mapFrame);else DestroyImmediate(mapFrame);}
            if(fogTexture)
            {
                if(Application.isPlaying)Destroy(fogTexture);else DestroyImmediate(fogTexture);
            }
            if (Application.isPlaying) { Destroy(circle); Destroy(texture); }
            else { DestroyImmediate(circle); DestroyImmediate(texture); }
        }
    }
}
