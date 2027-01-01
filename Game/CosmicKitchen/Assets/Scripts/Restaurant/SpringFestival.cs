using UnityEngine;

namespace CosmicKitchen
{
    public sealed partial class RestaurantMainScene
    {
        // Set false and rebuild to restore the regular UI, including the loading screen.
        public static readonly bool SpringFestival = true;
        const string FestivalAtlas = "SpringFestival";
        static readonly string StaffAtlasA = SeasonArt("DinerStaffA");
        static readonly string StaffAtlasB = SeasonArt("DinerStaffB");
        static readonly string GuestAtlas = SeasonArt("DayGuests");
        static readonly string DukePortrait = SeasonArt("NobleDuke");

        // Top-left pixel bounds in the original 1254px atlas, including transparent gutters.
        static Rect FestivalUV(float x, float y, float w, float h)
            => new Rect(x/1254, 1-(y+h)/1254, w/1254, h/1254);

        static readonly Rect Lantern = FestivalUV(155, 15, 306, 606);
        static readonly Rect Plum = FestivalUV(630, 180, 616, 278);
        static readonly Rect Fortune = FestivalUV(2, 747, 625, 420);
        static readonly Rect Packet = FestivalUV(710, 693, 462, 450);

        // Hand the loading texture to the scene cache so packed builds decode it only once.
        static Texture2D loadingAtlas;
        public static void DrawSpringCover(Rect screen, float width)
        {
            if (!SpringFestival) return;
            if (!loadingAtlas) loadingAtlas = LoadArt(FestivalAtlas);
            float w = width*.11f;
            var matrix=GUI.matrix;
            var color=GUI.color;
            for (int i=0; i<2; i++)
            {
                float x = i==0 ? width*.04f : screen.width-width*.04f-w;
                float phase=i*1.55f;
                GUIUtility.RotateAroundPivot(-SpringLanterns.Swing(Time.unscaledTime,phase)*Mathf.Rad2Deg,new Vector2(x+w/2,0));
                GUI.color=LampTint(phase);
                GUI.DrawTextureWithTexCoords(new Rect(x, 0, w, w*Lantern.height/Lantern.width), loadingAtlas, Lantern);
                GUI.matrix=matrix;
                GUI.color=color;
            }
        }

        void Ornament(Rect uv, float cx, float top, float width, bool mirror=false)
        {
            if (!SpringFestival) return;
            float h = width*uv.height/uv.width;
            if (mirror) { uv.x += uv.width; uv.width = -uv.width; }
            ui.Picture(Texture(FestivalAtlas), uv, cx-width/2, top, width, h);
        }

        // WeChat stages only the selected variant under the regular bundle key.
        public static string SeasonArt(string name)
        {
#if CK_WX_PACKS
            return name;
#else
            return SpringFestival ? "Spring"+name : name;
#endif
        }

        static Color LampTint(float phase)
            => Color.Lerp(new Color(.81f,.66f,.56f),Color.white,SpringLanterns.LightLevel(Time.unscaledTime,phase));

        void HeaderLamp(float x,float y,float phase)
        {
            float angle=SpringLanterns.Swing(Time.unscaledTime,phase);
            // Picture rotates about the top left. Offset it to hold the hook fixed.
            ui.Picture(Texture(FestivalAtlas),Lantern,x-23*Mathf.Cos(angle),y+23*Mathf.Sin(angle),
                46,46*Lantern.height/Lantern.width,angle:angle*Mathf.Rad2Deg,tint:LampTint(phase));
        }

        const string CoupletAtlas = "SpringCouplets";
        void DrawDoorFortune(Rect door)
        {
            // Follow the porthole as the door scales on press.
            float size=door.width*.35f;
            float cy=door.y+door.height*.43f;
            ui.Picture(Texture(CoupletAtlas),FestivalUV(250,231,752,784),
                door.center.x-size/2,cy-size/2,size,size);
        }
        void SpringHeader(float y)
        {
            if (!SpringFestival) return;
            Ornament(Plum, 108, y-34, 184);
            Ornament(Plum, 612, y-34, 184, true);
            HeaderLamp(47,y-9,0);
            HeaderLamp(673,y-9,1.55f);
        }
    }
}
