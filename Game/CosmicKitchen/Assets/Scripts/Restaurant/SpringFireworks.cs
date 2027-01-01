using UnityEngine;
using UnityEngine.UI;

namespace CosmicKitchen
{
    // One non-interactive canvas mesh for the whole sky. Coordinates are local to
    // the window, with +Y up. The four launch sites follow the painted highlights.
    public sealed class SpringFireworks : MaskableGraphic
    {
        static readonly Color Gold = new Color32(255,191,61,255);
        static readonly Color Rose = new Color32(255,72,92,255);
        static readonly Color Pearl = new Color32(255,248,196,255);
        bool lobby;
        float clock;

        public void Draw(bool inLobby, float time)
        {
            lobby=inLobby;
            clock=time;
            SetVerticesDirty();
        }

        static Color Fade(Color c, float opacity)
        {
            c.a=Mathf.Clamp01(opacity);
            return c;
        }

        // Soft radial falloff for the ignition flash, rocket tip and embers.
        static void Glow(VertexHelper mesh, Vector2 center, float radius, Color color, int sides=8)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(center,color,Vector2.zero);
            color.a=0;
            for (int i=0;i<sides;i++)
            {
                float a=i*(2*Mathf.PI/sides);
                mesh.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,color,Vector2.zero);
                mesh.AddTriangle(start,start+1+i,start+1+(i+1)%sides);
            }
        }

        // A feathered patch of night sky subdues the printed burst underneath.
        void Dusk(VertexHelper mesh, float x, float y, float width, float height)
        {
            Vector2 center=new Vector2(x,-rectTransform.rect.height*y);
            Color night=new Color32(16,18,63,239);
            int start=mesh.currentVertCount;
            mesh.AddVert(center,night,Vector2.zero);
            for (int i=0;i<24;i++)
            {
                float a=i*(Mathf.PI/12);
                Vector2 delta=new Vector2(Mathf.Cos(a)*width,Mathf.Sin(a)*height*rectTransform.rect.height);
                mesh.AddVert(center+delta*.54f,Fade(night,.84f),Vector2.zero);
                mesh.AddVert(center+delta,Fade(night,0),Vector2.zero);
                int p=start+1+i*2, q=start+1+(i+1)%24*2;
                mesh.AddTriangle(start,p,q);
                mesh.AddTriangle(p,p+1,q);
                mesh.AddTriangle(q,p+1,q+1);
            }
        }

        static void Trail(VertexHelper mesh, Vector2 tail, Vector2 head, float width, Color color)
        {
            Vector2 n=Vector2.Perpendicular(head-tail).normalized*width;
            int start=mesh.currentVertCount;
            mesh.AddVert(tail+n*.45f,Fade(color,0),Vector2.zero);
            mesh.AddVert(tail-n*.45f,Fade(color,0),Vector2.zero);
            mesh.AddVert(head+n,color,Vector2.zero);
            mesh.AddVert(head-n,color,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start+2,start+1,start+3);
        }

        void Shell(VertexHelper mesh, int id, float x, float y, float size, Color color)
        {
            float height=rectTransform.rect.height;
            Vector2 origin=new Vector2(x,-height*y);
            float radius=Mathf.Min(size,height*Mathf.Min(y, (1-y)*.72f)-3);
            float age=Mathf.Repeat(clock+.88f-id*1.3f,5.2f)-.54f;
            if (age<0)
            {
                float t=-age/.54f;
                Vector2 flight=new Vector2(id%2==0 ? -15 : 15, -height*(1-y)+4);
                Vector2 tip=origin+flight*(t*(.45f+.55f*t));
                Trail(mesh,tip+flight*Mathf.Min(.56f,1-t),tip,2.4f,Gold);
                Glow(mesh,tip,10,Gold);
                Glow(mesh,tip,3,Pearl);
                return;
            }
            if (age>=1.75f) return;
            float progress=age/1.75f;
            float expansion=1-Mathf.Exp(-4.5f*progress);
            float gravity=radius*.32f*progress*progress;
            float flash=Mathf.Exp(-age*6);
            Glow(mesh,origin,radius*.92f,Fade(color,.76f*flash),20);
            Glow(mesh,origin,16,Fade(Pearl,flash));
            for (int i=0;i<36;i++)
            {
                float seed=i*2.4f+id;
                float fade=Mathf.Clamp01((1-progress)*2.1f-.38f*(1+Mathf.Sin(seed)));
                if (fade<=0) continue;
                float angle=seed+.06f*Mathf.Sin(3*seed);
                Vector2 ray=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float speed=radius*(i%3==0 ? .63f : .94f+.06f*Mathf.Sin(i*7f));
                Vector2 head=origin+ray*(speed*expansion)-Vector2.up*gravity;
                Vector2 tail=origin+ray*(speed*Mathf.Max(0,expansion-.76f*(1-progress)))-Vector2.up*(gravity*.55f);
                Color tint=i%4==0 ? Pearl : color;
                float sparkle=.78f+.22f*Mathf.Sin(age*23+i*5);
                Trail(mesh,tail,head,1.85f,Fade(tint,fade*.94f));
                Glow(mesh,head,7,Fade(tint,fade*sparkle));
                Glow(mesh,head,2.8f,Fade(Pearl,fade*sparkle));
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (lobby)
            {
                // Leave the planet on the left and the hanging friends sign clear.
                Dusk(mesh,394,.43f,96,.43f);
                Dusk(mesh,259,.70f,80,.30f);
                Dusk(mesh,459,.63f,38,.35f);
                Dusk(mesh,271,.30f,42,.2f);
                Shell(mesh,0,394,.43f,92,Gold);
                Shell(mesh,1,259,.70f,55,Rose);
                Shell(mesh,2,438,.59f,51,Rose);
                Shell(mesh,3,318,.36f,53,Gold);
            }
            else
            {
                Dusk(mesh,473,.28f,67,.27f);
                Dusk(mesh,257,.29f,62,.26f);
                Dusk(mesh,357,.23f,60,.23f);
                Shell(mesh,0,473,.28f,58,Rose);
                Shell(mesh,1,262,.43f,57,Gold);
                Shell(mesh,2,403,.35f,55,Gold);
                Shell(mesh,3,536,.27f,43,Rose);
            }
        }
    }
}
