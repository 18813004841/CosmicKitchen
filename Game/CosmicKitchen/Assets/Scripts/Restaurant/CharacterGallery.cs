using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        [SerializeField, HideInInspector] bool characterGallery;
        [SerializeField, HideInInspector] Animation[] galleryPrefabs;

#if UNITY_EDITOR
        // Prefabs are authored outside Resources. Resolve them on Play and in the build copy only.
        public void CollectGalleryPrefabs()
        {
            if(!characterGallery)return;
            galleryPrefabs=UnityEditor.AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/KitchenRigs"})
                .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).OrderBy(p=>p,StringComparer.Ordinal)
                .Select(p=>UnityEditor.AssetDatabase.LoadAssetAtPath<Animation>(p))
                .Where(p=>p).ToArray();
        }
#endif
        sealed class Exhibit
        {
            public WalkView? walk;
            public string label,clip,service;
            public float duration;
            public RestaurantActor actor;
            public Animation player;
            public AnimationClip sample;
            public Vector3 offset;
            public Sprite expression;
            public bool chef,portrait;
            public Exhibit CopyPose()
            {
                if(!player)return this;
                var copy=(Exhibit)MemberwiseClone();
                copy.player=UnityEngine.Object.Instantiate(player,player.transform.parent,false);
                copy.player.name="体型对比";
                copy.actor=copy.player.GetComponent<RestaurantActor>();
                copy.player.gameObject.SetActive(false);
                return copy;
            }
            public RestaurantPanel reveal;
            public Fighter fighter;
        }
        sealed class Section
        {
            public string title,name,percent;
            public float scale;
            public Exhibit pose;
            public UnitSpec unit;
            public RecruitResult[] recruit;
            public readonly List<Exhibit> tiles=new List<Exhibit>();
            public float top;
        }
        readonly List<Section> sections=new List<Section>();
        string sampleDish;
        float galleryScroll,maxScroll,elapsed,viewWidth,viewHeight,zoom;
        bool stopped;
        Exhibit enlarged;
        Section selected;
        Vector2 pressStart;

        const int Cell=180,Row=242,Toolbar=76,Feet=198;
        // The standing artwork occupies 80% of its square, with the soles at 94%.
        const float BodyCanvas=150,BodyHeight=BodyCanvas*.8f;
        const int CompareHeader=56,CompareRow=228;
        readonly List<(string title,Section[] actors)> comparisons=new List<(string,Section[])>();
        int comparison,compareColumns;

        void SetupGallery()
        {
#if UNITY_EDITOR
            CollectGalleryPrefabs();
#endif
            SetupShapes();
            mainCamera=Camera.main;
            mainCamera.orthographic=true;
            mainCamera.clearFlags=CameraClearFlags.SolidColor;
            mainCamera.backgroundColor=Hex(0x112139);
            var canvas=new GameObject("Gallery",typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            safeRoot=NewPanel(canvas.transform,"Content").GetComponent<RectTransform>();
            var overlay=NewPanel(safeRoot,"Labels and controls");
            var overlayRect=(RectTransform)overlay.transform;
            overlayRect.anchorMin=Vector2.zero;
            overlayRect.sizeDelta=Vector2.zero;
            ui=overlay;
            restaurant=new GameObject("Animations").transform;
            sampleDish=JsonUtility.FromJson<RecipeBook>(Resources.Load<TextAsset>("RestaurantConfig/Menu").text).rows.First().icon;
            game=new Diner{rules=JsonUtility.FromJson<Expedition>(Resources.Load<TextAsset>("RestaurantConfig/Expedition").text)};

            var available=galleryPrefabs.ToDictionary(p=>p.name);
            // Procedural jobs follow the same action vocabulary and timing as the baked jobs.
            var jobs=galleryPrefabs.Where(p=>p.name.StartsWith("Chef")||p.name.StartsWith("Waiter"))
                .GroupBy(p=>p.name.StartsWith("Chef"))
                .Select(g=>(chef:g.Key,clips:g.SelectMany(Clips).GroupBy(c=>c.name).Select(c=>c.First()).ToArray())).ToArray();
            foreach(var unit in game.rules.units)
            {
                var hero=new Employee{id=unit.id,spec=unit,rules=game.rules,chef=unit.cook>=unit.serve};
                var section=new Section{unit=unit,title=unit.name+"   /   "+unit.id,name=unit.name,scale=unit.BodyScale,
                    recruit=new[]{new RecruitResult(hero,0)}};
                sections.Add(section);
                if(!unit.monster){
                    var reveal=NewPanel(safeRoot,unit.id);
                    reveal.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                    section.tiles.Add(new Exhibit{label="招募翻牌",reveal=reveal});
                }
                var fighter=hero.Stats();
                fighter.boss=unit.boss;
                if(unit.monster){
                    var job=game.rules.jobs[unit.role];
                    fighter.hp=job.mobLife;fighter.attack=job.mobAttack;fighter.armor=job.mobArmor;
                }
                section.tiles.Add(new Exhibit{label="战斗卡",fighter=fighter});
                if(unit.monster){
                    section.tiles.Add(new Exhibit{label="体型",portrait=true});
                    continue;
                }
                foreach(var job in jobs){
                    string prefix=job.chef?"Chef":"Waiter";
                    string label=job.chef?"厨师":"服务";
                    var prefab=galleryPrefabs.FirstOrDefault(p=>p.name.StartsWith(prefix) &&
                        "KitchenRigs/"+p.name+"Idle"==Portrait(unit));
                    if(prefab){
                        AddRig(section,prefab,label,job.chef);
                        available.Remove(prefab.name);
                    }else foreach(var clip in job.clips){
                        if(!job.chef && AddServiceViews(section,clip.name))continue;
                        section.tiles.Add(Motion(label,clip,job.chef));
                    }
                }
            }
            overlay.transform.SetAsLastSibling();
            // Guest and Bar share a skin. Staff suffixes are unrelated to guest identities.
            var guests=new Dictionary<string,Section>();
            foreach(var prefab in galleryPrefabs.Where(p=>available.ContainsKey(p.name))){
                bool back=prefab.name.StartsWith("Bar"),guest=back||prefab.name.StartsWith("Guest");
                string key=guest?prefab.name.Substring(back?3:5):prefab.name;
                if(!guest||!guests.TryGetValue(key,out var section)){
                    section=new Section{title=guest?"顾客   /   "+key:key,name=key,
                        scale=game.rules.RigScale(guest?"Guest"+key:key)};
                    if(guest)guests.Add(key,section);
                    sections.Add(section);
                }
                AddRig(section,prefab,guest?(back?"背面":"正面"):key.StartsWith("Waiter")?"服务":"动作",prefab.name.StartsWith("Chef"));
            }
            foreach(var duplicate in sections.Where(s=>s.unit!=null).GroupBy(s=>s.name).Where(g=>g.Count()>1))
                foreach(var s in duplicate)s.name+=" "+s.unit.id;
            foreach(var s in sections){
                s.percent=Mathf.RoundToInt(s.scale*100)+"%";
                if(s.unit!=null){
                    // Use the full standing artwork when there's no dedicated idle sheet.
                    s.pose=s.tiles.FirstOrDefault(t=>t.service=="Idle"||t.portrait)??new Exhibit{portrait=true};
                    continue;
                }
                // A second instance lets a rig appear in the lineup and its action grid together.
                s.pose=(s.pose??s.tiles.FirstOrDefault(t=>!t.chef && t.clip=="Idle")
                    ??s.tiles.FirstOrDefault(t=>t.portrait||t.player))?.CopyPose();
            }
            AddComparison("员工",s=>s.unit!=null&&!s.unit.monster);
            AddComparison("顾客与伙伴",s=>s.unit==null);
            AddComparison("怪物",s=>s.unit!=null&&s.unit.monster&&!s.unit.boss);
            AddComparison("首领",s=>s.unit!=null&&s.unit.boss);
        }

        void AddComparison(string title,Func<Section,bool> include)
        {
            var actors=sections.Where(s=>s.pose!=null && include(s)).OrderBy(s=>s.scale).ToArray();
            if(actors.Length>0)comparisons.Add((title,actors));
        }

        static RestaurantPanel NewPanel(Transform parent,string title)
        {
            var rect=new GameObject(title,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            return rect.gameObject.AddComponent<RestaurantPanel>();
        }
        static IEnumerable<AnimationClip> Clips(Animation prefab)
        {
            foreach(AnimationState state in prefab)yield return state.clip;
        }
        static Exhibit Motion(string job,AnimationClip clip,bool chef)
            =>new Exhibit{clip=clip.name,label=job+" · "+clip.name,duration=Mathf.Max(.1f,clip.length),chef=chef};

        bool AddServiceViews(Section section,string clip)
        {
            if(section.unit==null)return false;
            bool resting=clip=="Idle" || clip=="Hold";
            if(resting || clip=="Order" || clip=="Pickup" || clip=="Serve"){
                if(FindService(section.unit,clip)==null)return false;
                section.tiles.Add(new Exhibit{label="服务 · "+clip,clip=clip,service=clip,
                    duration=resting?CrewRestPeriod:.96f});
                return true;
            }
            bool carry=clip=="Carry";
            if(!carry && clip!="Walk")return false;
            int start=section.tiles.Count;
            foreach(WalkView view in Enum.GetValues(typeof(WalkView))){
                string direction=view==WalkView.Right?"向右":view==WalkView.Front?"正面":"背面";
                if(carry){
                    string motion=carryNames[(int)view];
                    if(FindService(section.unit,motion)!=null)
                        section.tiles.Add(new Exhibit{label="服务 · Carry "+direction,clip=clip,service=motion,duration=.96f});
                }else if(FindWalk(section.unit,view)!=null)
                    section.tiles.Add(new Exhibit{label="行走 · "+direction,walk=view,duration=.96f});
            }
            return section.tiles.Count>start;
        }

        void AddRig(Section section,Animation prefab,string job,bool chef)
        {
            var root=new GameObject(prefab.name).transform;
            root.SetParent(restaurant,false);
            Exhibit reference=null;
            foreach(var clip in Clips(prefab)){
                if(!chef && AddServiceViews(section,clip.name))continue;
                var tile=Motion(job,clip,chef);
                tile.player=Instantiate(prefab,root,false);
                tile.player.name=clip.name;
                tile.player.enabled=false;
                tile.actor=tile.player.GetComponent<RestaurantActor>();
                tile.sample=clip;
                if(reference==null){
                    reference=tile;
                    FitExhibit(tile,section.scale);
                }else{
                    tile.offset=reference.offset;
                    tile.player.transform.localScale=reference.player.transform.localScale;
                }
                if(prefab.name.StartsWith("Guest") && clip.name=="Idle")section.pose=tile;
                if(chef && section.unit!=null)tile.expression=DishSprite(CookFace(section.unit.skin,clip.name));
                section.tiles.Add(tile);
            }
        }

        // Only the reference pose defines the rig's units and floor. Props, jumps and
        // outstretched arms in other clips must never resize or recenter the body.
        static void FitExhibit(Exhibit tile,float scale)
        {
            var parts=tile.player.GetComponentsInChildren<SpriteRenderer>();
            var idle=tile.player.GetClip("Idle")??tile.sample;
            Bounds bounds=default;
            for(int i=0;i<=8;i++){
                idle.SampleAnimation(tile.player.gameObject,idle.length*i/8);
                foreach(var part in parts){
                    if(!part.enabled || !part.sprite || part.bounds.size.sqrMagnitude<.0001f)continue;
                    if(bounds.size==Vector3.zero)bounds=part.bounds;
                    else bounds.Encapsulate(part.bounds);
                }
            }
            float fit=BodyHeight*.01f*scale/Mathf.Max(.01f,bounds.size.y);
            tile.offset=new Vector3(-bounds.center.x,-bounds.min.y,0)*fit;
            tile.player.transform.localScale=Vector3.one*fit;
        }

        float LayoutComparison()
        {
            if(comparisons.Count==0)return 0;
            var actors=comparisons[comparison].actors;
            float slot=actors[0].unit?.monster==true?180:128;
            int rows=Mathf.CeilToInt(actors.Length/Mathf.Max(1,Mathf.Floor(viewWidth/slot)));
            compareColumns=Mathf.CeilToInt((float)actors.Length/rows);
            return CompareHeader+rows*CompareRow+8;
        }

        const int TabsLeft=182;
        float CompareTabWidth=>(viewWidth-TabsLeft-20)/comparisons.Count;
        void DrawComparison()
        {
            if(comparisons.Count==0)return;
            float top=Toolbar+8-galleryScroll;
            if(enlarged==null && top+CompareHeader>Toolbar){
                Box(14,top,viewWidth-28,50,Hex(0x233c58),12);
                Text(34,top,144,50,"体型对比",24,Mint,true);
                for(int i=0;i<comparisons.Count;i++){
                    float left=TabsLeft+i*CompareTabWidth;
                    if(i==comparison)Box(left,top+5,CompareTabWidth-4,40,Mint,10);
                    Text(left,top,CompareTabWidth-4,50,comparisons[i].title,20,i==comparison?Ink:Cream);
                }
            }
            float pitch=viewWidth/compareColumns;
            for(int group=0;group<comparisons.Count;group++){
                var actors=comparisons[group].actors;
                for(int i=0;i<actors.Length;i++){
                    var s=actors[i];
                    float row=top+CompareHeader+i/compareColumns*CompareRow;
                    bool visible=enlarged==null && group==comparison && row+CompareRow>Toolbar && row<viewHeight;
                    var player=s.pose.player;
                    if(player && player.gameObject.activeSelf!=visible)player.gameObject.SetActive(visible);
                    if(!visible)continue;
                    float x=(i%compareColumns+.5f)*pitch,feet=row+162;
                    if(i%compareColumns==0){
                        Box(20,feet,viewWidth-40,2,Hex(0x50718d));
                        for(int j=0;j<=compareColumns;j++){
                            float mark=Mathf.Clamp(j*pitch,20,viewWidth-20);
                            Box(mark-1,feet-6,2,8,Mint);
                            Box(mark-7,feet-BodyHeight,14,2,Hex(0x50718d));
                        }
                    }
                    DrawExhibit(s,s.pose,x,feet-Feet);
                    Text(x-pitch/2,feet+5,pitch,29,s.name,20,Cream);
                    Text(x-pitch/2,feet+31,pitch,25,s.percent,17,Mint);
                }
            }
        }

        bool SelectComparison(float x,float y)
        {
            if(comparisons.Count==0 || y<0)return false;
            if(y<CompareHeader){
                if(x>=TabsLeft && x<viewWidth-20)
                    comparison=Mathf.Min(comparisons.Count-1,(int)((x-TabsLeft)/CompareTabWidth));
                return true;
            }
            var actors=comparisons[comparison].actors;
            int row=(int)((y-CompareHeader)/CompareRow);
            if(row*compareColumns>=actors.Length)return false;
            int index=row*compareColumns+(int)(x*compareColumns/viewWidth);
            if(index<actors.Length)galleryScroll=actors[index].top-Toolbar-8;
            return true;
        }

        void LayoutSections(int columns)
        {
            float cursor=Toolbar+8+LayoutComparison();
            foreach(var section in sections){
                section.top=cursor;
                cursor+=62+Row*((section.tiles.Count+columns-1)/columns);
            }
            maxScroll=Mathf.Max(0,cursor-viewHeight);
        }

        void UpdateGallery()
        {
            zoom=Mathf.Min(Screen.width/720f,Screen.height/840f);
            if(zoom<=0)return;
            viewWidth=Screen.width/zoom;
            viewHeight=Screen.height/zoom;
            int columns=Mathf.Max(1,(int)(viewWidth/Cell));
            float pitch=viewWidth/columns;
            LayoutSections(columns);
            int previous=comparison;
            GalleryInput(columns);
            if(previous!=comparison)LayoutSections(columns);
            if(enlarged!=null){
                zoom=Mathf.Min(Screen.width/230f,Screen.height/310f);
                viewWidth=Screen.width/zoom;
                viewHeight=Screen.height/zoom;
            }
            if(!stopped)elapsed+=Time.unscaledDeltaTime;
            flightSeconds=elapsed;
            safeRoot.localScale=Vector3.one*zoom;
            safeRoot.sizeDelta=new Vector2(viewWidth,viewHeight);
            mainCamera.orthographicSize=viewHeight*.005f;
            mainCamera.transform.position=new Vector3(viewWidth*.005f,-viewHeight*.005f,-10);
            DrawComparison();
            foreach(var section in sections){
                float top=section.top-galleryScroll;
                if(enlarged==null && top>-56 && top<viewHeight){
                    Box(14,top,viewWidth-28,50,Hex(0x233c58),12);
                    Text(34,top,viewWidth-60,50,section.title,24,Mint,true);
                    Text(viewWidth-290,top,150,50,"体型 "+section.percent,20,Gold);
                    Text(viewWidth-135,top,110,50,section.tiles.Count+" 项",19,Cream);
                }
                for(int i=0;i<section.tiles.Count;i++){
                    var tile=section.tiles[i];
                    float x=(i%columns+.5f)*pitch,y=top+54+i/columns*Row;
                    bool visible=enlarged==null?y+Row>Toolbar&&y<viewHeight:tile==enlarged;
                    if(tile==enlarged){x=viewWidth/2;y=viewHeight/2-106;}
                    if(tile.player && tile.player.gameObject.activeSelf!=visible)tile.player.gameObject.SetActive(visible);
                    if(tile.reveal && tile.reveal.gameObject.activeSelf!=visible)tile.reveal.gameObject.SetActive(visible);
                    if(!visible)continue;
                    DrawExhibit(section,tile,x,y);
                    if(enlarged==null)Text(x-pitch/2,y+Feet+3,pitch,35,tile.label,18,Cream);
                }
            }
            FinishStarStaff();
            if(enlarged!=null){
                Text(0,6,viewWidth,21,selected.title+"   ·   "+selected.percent,11,Mint);
                Text(0,viewHeight/2+94,viewWidth,22,enlarged.label,10,Cream);
                Text(0,viewHeight-28,viewWidth,20,"点击返回   /   空格暂停或继续",8,Gold);
                ui.Finish();
                return;
            }
            Box(0,0,viewWidth,Toolbar,Hex(0x08162b));
            Text(24,0,230,Toolbar,"角色图鉴   /   "+sections.Count+" 组",25,Cream,true);
            if(galleryScroll<1)
                Text(viewWidth-486,0,234,Toolbar,"点角色看动作 · 点动作放大",17,Mint);
            else{
                Text(viewWidth-480,0,118,Toolbar,"点击放大",18,Muted);
                Text(viewWidth-362,0,110,Toolbar,"体型对比",20,Mint);
            }
            Text(viewWidth-252,0,84,Toolbar,"上一组",20,Cream);
            Text(viewWidth-168,0,84,Toolbar,"下一组",20,Cream);
            Text(viewWidth-84,0,84,Toolbar,stopped?"播放":"暂停",20,Gold);
            Box(0,Toolbar-3,viewWidth*(galleryScroll+viewHeight)/(maxScroll+viewHeight),3,Mint);
            ui.Finish();
        }

        void GalleryInput(int columns)
        {
            Vector2 mouse=Input.mousePosition;
            if(Input.GetKeyDown(KeyCode.Space))stopped=!stopped;
            if(enlarged!=null){
                if(Input.GetMouseButtonUp(0)||Input.GetKeyDown(KeyCode.Escape))enlarged=null;
                return;
            }
            if(Input.GetMouseButtonDown(0)){
                pressStart=down=mouse;
                if((Screen.height-mouse.y)/zoom<Toolbar){
                    float right=viewWidth-mouse.x/zoom;
                    if(right<84)stopped=!stopped;
                    else if(right<168)galleryScroll=sections.FirstOrDefault(s=>s.top>galleryScroll+Toolbar+10)?.top-Toolbar-8??maxScroll;
                    else if(right<252)galleryScroll=sections.LastOrDefault(s=>s.top<galleryScroll+Toolbar+6)?.top-Toolbar-8??0;
                    else if(right<362)galleryScroll=0;
                }
            }
            if(Input.GetMouseButton(0)){
                galleryScroll+=(mouse.y-down.y)/zoom;
                down=mouse;
            }
            if(Input.GetMouseButtonUp(0) && Vector2.Distance(mouse,pressStart)<8){
                float y=(Screen.height-mouse.y)/zoom;
                if(y>Toolbar && !SelectComparison(mouse.x/zoom,y+galleryScroll-Toolbar-8)){
                    int column=(int)(mouse.x*columns/Screen.width);
                    foreach(var section in sections){
                        float local=y+galleryScroll-section.top-54;
                        if(local<0)break;
                        int index=(int)(local/Row)*columns+column;
                        if(index<0||index>=section.tiles.Count)continue;
                        selected=section;
                        enlarged=section.tiles[index];
                        elapsed=0;
                        stopped=false;
                        break;
                    }
                }
            }
            galleryScroll=Mathf.Clamp(galleryScroll-Input.mouseScrollDelta.y*90,0,maxScroll);
        }

        void DrawExhibit(Section section,Exhibit tile,float x,float y)
        {
            float feet=y+Feet;
            float size=BodyCanvas*section.scale;
            if(tile.portrait){
                bool monster=section.unit.monster;
                float side=monster?BodyHeight*section.scale:size;
                Image(Portrait(section.unit),x,feet-side*(monster?.975f:.94f),side,side);
                return;
            }
            if(tile.reveal){
                var panel=ui;
                ui=tile.reveal;
                var rect=(RectTransform)ui.transform;
                rect.anchoredPosition=new Vector2(x-63,-y-23);
                rect.sizeDelta=new Vector2(720,940);
                rect.localScale=Vector3.one*.175f;
                height=940;
                draws=section.recruit;
                drawTime=elapsed%3.4f;
                RevealArt();
                ui.Finish();
                ui=panel;
                return;
            }
            if(tile.fighter!=null){
                UnitCard(tile.fighter,x,y+105,112,section.unit.boss,true);
                return;
            }
            string clip=tile.clip;
            float phase=elapsed/tile.duration%1;
            if(tile.walk.HasValue){
                DrawCrewWalk(section.unit,tile.walk.Value,phase,x,feet-size*.44f,size,false);
                return;
            }
            if(tile.service!=null){
                DrawService(section.unit,tile.service,phase,x,feet-size*.44f,size,false,sampleDish);
                return;
            }
            if(clip=="Walk")phase=1-phase;
            bool food=clip=="Carry"||clip=="Hold"||clip=="Serve"||clip=="Plate"||clip=="Present"||clip=="Pickup"&&phase>.5f;
            string dish=food?sampleDish:null;
            if(tile.player){
                tile.player.transform.localPosition=new Vector3(x,-feet,0)*.01f+tile.offset;
                if(tile.actor)tile.actor.Apply(clip,phase,20,DishSprite(dish),tile.expression);
                else tile.sample.SampleAnimation(tile.player.gameObject,phase*tile.duration);
            }else StarStaff(section.unit.skin,tile.chef,x,feet+size*.06f,size,clip,phase,dish,false);
            if(clip=="Stir")StarPart(smokeFrames[((int)(phase*32)+11)%smokeFrames.Length],
                x-size*.02f,feet-size*.278f,size*.56f,0,false,true,6);
        }
    }
}

