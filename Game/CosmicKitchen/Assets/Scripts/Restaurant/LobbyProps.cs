using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        sealed class LobbyProp
        {
            public Rect source, bounds, artwork;
            public SpriteRenderer art, shadow;
            public float pressure;
            public Action activate;
        }

        GameObject lobbyObjects;
        LobbyProp menuBoard, recruitmentNotice, dormSign, schedule, openSign, till;
        LobbyProp[] lobbyProps;
        SpriteRenderer lobbyRoom, worktop, stationWall, crewWall;
        LobbyProp stations, friendSign;
        readonly SpriteRenderer[] lobbyStaff = new SpriteRenderer[3];
        readonly Dictionary<string, Sprite> lobbyPortraits = new Dictionary<string, Sprite>();
        readonly List<Sprite> lobbySprites = new List<Sprite>();

        FeatureUnlock unlocking;
        float unlockTime;
        bool Unlocking => unlocking != FeatureUnlock.None;
        int UnlockCount => unlocking == FeatureUnlock.Fries || unlocking == FeatureUnlock.Crew ? 3 : 1;
        float UnlockDuration => 1.22f + (UnlockCount - 1) * .1f;
        readonly Rect[] unlockTargets = new Rect[3];
        readonly int[] unlockTiles = new int[3];
        readonly Texture2D[] unlockArt = new Texture2D[3];

        void StartUnlock(FeatureUnlock feature)
        {
            if (feature == FeatureUnlock.None) return;
            unlocking = feature;
            unlockTime = 0;
            pressed = dragged = false;
            finger = -1;
            PlayCue(Cue.Coin);
        }

        int UnlockSlot(LobbyProp prop)
        {
            if (unlocking == FeatureUnlock.Menu && prop == menuBoard) return 0;
            if (unlocking == FeatureUnlock.Friends && prop == friendSign) return 0;
            if (unlocking == FeatureUnlock.Equipment && prop == stations) return 0;
            if (unlocking == FeatureUnlock.Crew)
                return prop == recruitmentNotice ? 0 : prop == schedule ? 1 : prop == dormSign ? 2 : -1;
            return -1;
        }

        void DrawUnlock()
        {
            if (service == null)
            {
                foreach (var prop in lobbyProps)
                {
                    int slot = UnlockSlot(prop);
                    if (slot < 0) continue;
                    unlockTargets[slot] = prop.artwork;
                    unlockArt[slot] = prop.art.sprite.texture;
                }
            }
            string title = unlocking switch
            {
                FeatureUnlock.Fries => "薯条制作",
                FeatureUnlock.Drinks => "饮料机",
                FeatureUnlock.Menu => "菜单",
                FeatureUnlock.Friends => "好友排行榜",
                FeatureUnlock.Crew => "招募、排班与宿舍",
                _ => "厨房设备"
            };
            float mid = height * .5f;
            float veil = Mathf.Clamp01(unlockTime / .15f) * (1 - Mathf.SmoothStep(0,1,(unlockTime-.48f)/.55f));
            DrawScrim(Tint(.02f,.06f,.16f,.42f*veil));
            if (unlockTime < .62f)
            {
                Badge(152,mid-185,416,58,deepSea);
                Text(152,mid-187,416,58,"已解锁  " + title,28,butter);
            }
            for (int i=0; i<UnlockCount; i++)
            {
                float t = unlockTime - i*.1f;
                if (t <= 0) continue;
                var target = unlockTargets[i];
                float lane = i - (UnlockCount-1)*.5f;
                float pop = Mathf.SmoothStep(0,1,t/.24f);
                float fly = Mathf.SmoothStep(0,1,(t-.48f)/.54f);
                float settle = Mathf.Clamp01((t-1.02f)/.2f);
                float initial = (UnlockCount==1 ? 228 : 156) / Mathf.Max(target.width,target.height);
                float size = Mathf.Lerp(initial*pop,1,fly) * (1 + .1f*Mathf.Sin(settle*Mathf.PI));
                var center = Vector2.Lerp(new Vector2(360+lane*170*pop,mid),target.center,fly);
                center.y -= 62*Mathf.Sin(fly*Mathf.PI);
                float w=target.width*size, h=target.height*size;
                float x=center.x-w/2, y=center.y-h/2;
                if (service == null) ui.Picture(unlockArt[i],new Rect(0,0,1,1),x,y,w,h,false);
                else Equipment(unlockTiles[i],x,y,w,h);
                float sparkle = Mathf.Sin(pop*Mathf.PI) + Mathf.Sin(settle*Mathf.PI);
                Glint(x+w*.9f,y-12,48*sparkle);
                Glint(x+w*.08f,y+h*.7f,34*sparkle);
            }
        }

        void InitLobbyProps()
        {
            lobbyObjects = new GameObject("RestaurantEntrances");
            lobbyObjects.transform.SetParent(groundFloor.transform, false);
            SpriteRenderer Piece(string name, int order)
            {
                var piece = new GameObject(name).AddComponent<SpriteRenderer>();
                piece.transform.SetParent(lobbyObjects.transform, false);
                piece.sortingOrder = order;
                return piece;
            }

            // Atlas coordinates start at the top left. Account for platform texture downsampling.
            Sprite Slice(Texture2D texture, float x, float y, float w, float h)
            {
                float sx = texture.width / (texture.width == texture.height ? 1254f : 941f);
                float sy = texture.height / (texture.width == texture.height ? 1254f : 1672f);
                var rect = new Rect(x*sx, texture.height-(y+h)*sy, w*sx, h*sy);
                var sprite = Sprite.Create(texture, rect, Vector2.one*.5f, 100, 0, SpriteMeshType.FullRect);
                lobbySprites.Add(sprite);
                return sprite;
            }
            var room = Texture("DinerLobby");
            lobbyRoom = Piece("Diner",100);
            lobbyRoom.sprite = Slice(room,0,0,941,1672);
            // Cover the original dish shelf with a clean patch of the same painted wall.
            stationWall = Piece("Equipment wall",101);
            stationWall.sprite = Slice(room,625,508,290,217);
            // The notice board is baked into the room. Mirror the opposite wall until crew unlocks.
            crewWall = Piece("Crew wall",101);
            crewWall.sprite = Slice(room,630,502,311,254);
            crewWall.flipX = true;
            worktop = Piece("Counter",115);
            worktop.sprite = Slice(room,0,926,941,48);
            for(int i=0;i<lobbyStaff.Length;i++) lobbyStaff[i] = Piece("Employee"+i,110+i);
            var a = Texture("DinerStaffA");
            var b = Texture("DinerStaffB");
            lobbyPortraits["Luma"] = Slice(a,118,25,485,563);
            lobbyPortraits["Yan"] = Slice(a,696,24,418,564);
            lobbyPortraits["Jinjin"] = Slice(a,213,632,333,568);
            lobbyPortraits["Bobo"] = Slice(a,697,631,394,569);
            lobbyPortraits["AuntGu"] = Slice(b,150,6,413,578);
            lobbyPortraits["Motuan"] = Slice(b,676,9,460,575);
            lobbyPortraits["Rongqiu"] = Slice(b,96,638,510,565);
            lobbyPortraits["Taoyu"] = Slice(b,735,628,345,575);

            LobbyProp Prop(string name, int order, float x,float y,float w,float h,Action action)
            {
                var texture = Texture(name);
                var sprite = Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                    Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                lobbySprites.Add(sprite);
                var art = Piece(name,order);
                var shadow = Piece(name+"Shadow",order-1);
                art.sprite = shadow.sprite = sprite;
                shadow.color = Tint(.32f,.14f,.04f,.24f);
                return new LobbyProp { source=new Rect(x,y,w,h), activate=action, art=art, shadow=shadow };
            }
            menuBoard = Prop("DinerMenu",120,3,1195,356,397, () => { SelectShopGroup(0); nightPage = NightPage.Shop; });
            recruitmentNotice = Prop("DinerRecruit",103,51,541,114,163, () => nightPage = NightPage.Recruit);
            dormSign = Prop("DinerDorm",102,600,475,332,484, OpenDayPool);
            schedule = Prop("DinerSchedule",103,170,541,113,163, () => nightPage = NightPage.Crew);
            openSign = Prop("DinerOpen",118,288,977,354,173, BeginService);
            openSign.shadow.color = Tint(1,.78f,.18f,.54f);
            till = Prop("DinerLedger",120,696,753,212,212, () => nightPage = NightPage.Report);
            stations=Prop("DinerStations",120,317,515,278,202,()=>nightPage=NightPage.Stations);
            friendSign = Prop("DinerFriends",104,625,172,217,217,OpenFriends);
            lobbyProps = new[] { stations, menuBoard, recruitmentNotice, dormSign, schedule, openSign, till, friendSign };
        }

        void PlaceLobbyProps()
        {
            // Crop ceiling and floor first on short screens, keeping all seven objects in view.
            const float sx = 720f/941;
            float sy = Mathf.Max(height/1672, Mathf.Min(sx,height/1536));
            float top = Mathf.Min(0,height-1604*sy);
            float roomTop = Mathf.Min(top,-topInset);
            float roomHeight = Mathf.Max(height+BottomInset,top+1672*sy)-roomTop;
            sy = roomHeight/1672;
            RestaurantFloor.Fit(lobbyRoom,360,roomTop,720,roomHeight);
            RestaurantFloor.Fit(stationWall,456*sx,roomTop+508*sy,290*sx,217*sy);
            float boardReveal = !Tutorial.Crew ? 0f : unlocking == FeatureUnlock.Crew
                ? Mathf.SmoothStep(0,1,(unlockTime-.48f)/.54f) : 1f;
            crewWall.enabled = boardReveal < 1f;
            if (crewWall.enabled)
            {
                crewWall.color = new Color(1,1,1,1-boardReveal);
                RestaurantFloor.Fit(crewWall,155.5f*sx,roomTop+502*sy,311*sx,254*sy);
            }
            RestaurantFloor.Fit(worktop,360,roomTop+926*sy,720,48*sy);
            for(int i=0;i<lobbyStaff.Length;i++)
            {
                var actor = lobbyStaff[i];
                var hero = Tutorial.Crew ? dayTeam[i] : null;
                actor.sprite = hero!=null && lobbyPortraits.TryGetValue(hero.id,out var portrait) ? portrait : null;
                actor.enabled = actor.sprite!=null;
                if(!actor.enabled) continue;
                var rect = actor.sprite.rect;
                float h = Mathf.Min((i==1 ? 223 : 228)*sy,202*sx*rect.height/rect.width);
                float idle = 2*Mathf.Sin(Time.time*2.3f+i*2);
                RestaurantFloor.Fit(actor,(194+i*205)*sx,roomTop+938*sy-h+idle,h*rect.width/rect.height,h);
            }
            foreach(var prop in lobbyProps)
            {
                bool unlocked = prop == friendSign ? Tutorial.Friends : prop == menuBoard ? Tutorial.Menu : prop == stations ? Tutorial.Equipment :
                    prop == dormSign || prop == recruitmentNotice || prop == schedule ? Tutorial.Crew : true;
                bool flying = UnlockSlot(prop) >= 0;
                prop.art.enabled = prop.shadow.enabled = unlocked && !flying;
                if (!unlocked) continue;
                var r = prop.source;
                var target = new Rect(r.x*sx,roomTop+r.y*sy,r.width*sx,r.height*sy);
                if(prop==friendSign)
                {
                    float sizePx=Mathf.Min(target.width,target.height);
                    target=new Rect(target.center.x-sizePx/2,target.y,sizePx,sizePx);
                }
                if(prop==stations || prop==till)
                {
                    float aspect=prop==till?1f:1.5f;
                    float fittedHeight=Mathf.Min(target.height,target.width/aspect);
                    float fittedWidth=aspect*fittedHeight;
                    target=new Rect(target.center.x-fittedWidth/2,target.yMax-fittedHeight,fittedWidth,fittedHeight);
                }
                // Limit the door hit area to the clear part above the staff and register.
                prop.bounds = target;
                if(prop==dormSign) prop.bounds.height = 313*sy;
                var hit = prop.bounds;
                bool active = nightPage==NightPage.Lobby && !Unlocking && !friendsOpen;
                if(active) HitBox(hit.x,hit.y,hit.width,hit.height,prop.activate);
                bool held = active && Holding(hit.x,hit.y,hit.width,hit.height);
                float rate = held ? 34 : 21;
                prop.pressure = Mathf.Lerp(prop.pressure,held ? 1 : 0,1-Mathf.Exp(-rate*Time.unscaledDeltaTime));
                float size = 1 - prop.pressure*(prop==dormSign ? .025f : .055f);
                float w = target.width*size, h = target.height*size;
                float y = target.center.y-h/2+2*prop.pressure;
                prop.artwork=new Rect(target.center.x-w/2,y,w,h);
                RestaurantFloor.Fit(prop.art,target.center.x,y,w,h);
                if(prop==openSign)
                    RestaurantFloor.Fit(prop.shadow,target.center.x,y-5,w+11,h+10);
                else
                    RestaurantFloor.Fit(prop.shadow,target.center.x+1,y+4-2*prop.pressure,w,h);
            }
        }
    }
}
