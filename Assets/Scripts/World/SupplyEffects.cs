using System.Collections.Generic;
using UnityEngine;

namespace Sanctuary.World
{
    internal sealed partial class HeroEffects
    {
        struct SupplyCue
        {
            public Fighter actor;
            public int item;
            public Vector3 origin,end;
            public float age;
        }
        readonly List<SupplyCue> cues=new List<SupplyCue>(32);
        readonly List<(Fighter actor,Renderer part,Material original)> veiled=new List<(Fighter,Renderer,Material)>();
        Material veil;
        static readonly Color RemedyGreen=new Color(.25f,1,.39f),Scarlet=new Color(1,.065f,.075f);

        public void SupplyEffect(int item,Fighter actor)
        {
            // Refresh an existing buff rather than drawing another copy over it.
            if(!Supplies.Healing(item))
                for(int i=cues.Count-1;i>=0;i--)
                    if(cues[i].actor==actor && cues[i].item==item)cues.RemoveAt(i);
            if(item==Supplies.Cloak)Veil(actor);
            cues.Add(new SupplyCue{actor=actor,item=item,origin=actor.Pos});
        }

        void Veil(Fighter actor)
        {
            foreach(var part in veiled)if(part.actor==actor)return;
            if(!veil)veil=new Material(Resources.Load<Shader>("SkillArt/ItemVeil"));
            foreach(var part in actor.body.GetComponentsInChildren<Renderer>())
            {
                if(!part.enabled || !(part is SkinnedMeshRenderer || part is MeshRenderer))continue;
                if(part.GetComponent<TextMesh>())continue;
                veiled.Add((actor,part,part.sharedMaterial));
                part.sharedMaterial=veil;
            }
        }

        void RestoreVeil(bool all)
        {
            for(int i=veiled.Count-1;i>=0;i--)
            {
                var v=veiled[i];
                if(!all && v.actor.Alive && v.actor.cloakTime>0 && v.part)continue;
                if(v.part && v.part.sharedMaterial==veil)v.part.sharedMaterial=v.original;
                veiled.RemoveAt(i);
            }
        }

        void DisposeVeil()
        {
            RestoreVeil(true);
            if(!veil)return;
            if(Application.isPlaying)Object.Destroy(veil);else Object.DestroyImmediate(veil);
        }

        public void ToolEffect(int item,Vector3 p)=>cues.Add(new SupplyCue{item=item,origin=p});
        public void Attraction(Vector3 p,Vector3 target)=>cues.Add(new SupplyCue{item=Supplies.Magnet,origin=p,end=target+Height});

        void DrawSupplies(float dt)
        {
            RestoreVeil(false);
            for(int i=cues.Count-1;i>=0;i--)
            {
                var e=cues[i];
                var f=e.actor;
                if(f==null)
                {
                    float duration=e.item==Supplies.Magnet?.32f:e.item==Supplies.Scanner?1.45f:1.05f;
                    if(e.age>=duration){cues.RemoveAt(i);continue;}
                    ToolBurst(e,e.age/duration);
                }
                else
                {
                    if(!f.Alive || !f.body){cues.RemoveAt(i);continue;}
                    if(Supplies.Healing(e.item))
                    {
                        if(e.age>=1){cues.RemoveAt(i);continue;}
                        Remedy(f,e.item,e.age);
                    }
                    else
                    {
                        float left=e.item==3?f.bootsTime:e.item==4?f.swordTime:e.item==5?f.guardTime:
                            e.item==Supplies.Rage?f.rageTime:e.item==Supplies.Cloak?f.cloakTime:
                            e.item==Supplies.Barrier?(f.shield>0?f.shieldTime:0):Mathf.Min(f.stun,2-e.age);
                        if(left<=0){cues.RemoveAt(i);continue;}
                        Buff(e,Mathf.Clamp01(left*4));
                        e.origin=f.Pos;
                    }
                }
                e.age+=dt;
                cues[i]=e;
            }
        }

        void Remedy(Fighter f,int item,float t)
        {
            float a=Mathf.Min(1,(1-t)*3);
            var feet=f.Pos+Vector3.up*.09f;
            var color=item==2?Gold:RemedyGreen;
            Ring(feet,.52f+.11f*t,color,a);
            Glow(feet+Height,.94f,RemedyGreen,.38f*a);
            int count=item==Supplies.Medkit?1:item+2;
            for(int j=0;j<count;j++)
            {
                float phase=t-j*.095f;
                if(phase<0)continue;
                // Float beside the model, below the health popup lane.
                var p=feet-normal*.58f+up*(.36f+phase*.81f)+Vector3.right*((j%2==0?.62f:-.62f)+.12f*Mathf.Sin(phase*5+j));
                float size=j==0?.215f:.12f;
                Glow(p,size*2.3f,RemedyGreen,a);
                Quad(p,Vector3.right*size,up*size,Color.white,a,13);
            }
            if(item==1 || item==2)
            {
                var last=feet;
                for(int j=0;j<=22;j++)
                {
                    float s=j/22f;
                    var p=feet+Radial(s*8+t*7)*.58f+up*(s*1.35f+t*.55f);
                    if(j>0)Line(last,p,.046f,RemedyGreen,a*(1-s*.58f));
                    last=p;
                }
            }
            if(item==2)
                for(int j=0;j<10;j++)
                {
                    float h=Mathf.Repeat(t+j*.382f,1);
                    var p=feet+Radial(j*2.4f)*.6f+up*(h*2.2f);
                    Line(p,p+up*.42f,.045f,Gold,a*(1-h));
                    Star(p,.09f,Gold,a);
                }
        }

        void Buff(SupplyCue e,float a)
        {
            var f=e.actor;
            var foot=f.Pos+Vector3.up*.1f;
            var center=f.Pos+Height-normal*.68f;
            float t=e.age,flash=Mathf.Clamp01(1-t);
            var label=BattleView.BarPosition(f)+up*(.74f+.07f*Mathf.Sin(t*6));
            switch(e.item)
            {
                case 3:
                    var delta=f.Pos-e.origin;
                    if(delta.sqrMagnitude<.000001f && flash<=0)break;
                    var dir=delta.sqrMagnitude>.000001f?delta.normalized:f.body.forward;
                    var side=Vector3.Cross(Vector3.up,dir);
                    for(int j=-1;j<=1;j++)
                    {
                        var p=foot+side*(j*.21f);
                        var tail=dir*(1.25f+.26f*Mathf.Sin(t*12+j*7));
                        Line(p,p-tail,.078f,Cyan,a*.55f);
                        Line(p,p-tail*.56f,.034f,Color.white,a*.7f);
                        Glow(p,.29f,Cyan,a);
                    }
                    break;
                case 4:
                    if(flash>0)
                    {
                        Glow(label,.58f,Gold,flash);
                        Line(label-up*.38f,label+up*.36f,.095f,Gold,flash);
                        Line(label-up*.13f-Vector3.right*.21f,label-up*.13f+Vector3.right*.21f,.08f,Gold,flash);
                        Star(label+up*.34f,.13f,Color.white,flash);
                    }
                    for(int j=0;j<2;j++)
                    {
                        var tip=foot+Radial(t*4+j*Mathf.PI)*.71f+up*.33f;
                        Star(tip,.14f,Gold,a);
                        for(int k=1;k<=6;k++)
                        {
                            var p=foot+Radial(t*4+j*Mathf.PI-k*.17f)*.71f+up*(.33f-k*.04f);
                            Line(tip,p,.075f,Gold,a*(1-k/7f));
                            tip=p;
                        }
                    }
                    break;
                case 5:
                    var badge=center+Vector3.right*.59f+up*(.06f*Mathf.Sin(t*5));
                    Quad(badge,Vector3.right*.28f,up*.36f,Color.white,a,14);
                    if(flash>0)Glow(badge,.61f,Cyan,flash);
                    break;
                case Supplies.Rage:
                    Glow(center,.9f,Scarlet,a*(.28f+.14f*Mathf.Sin(t*11)));
                    for(int j=0;j<2;j++)
                    {
                        float phase=Mathf.Repeat(t*1.5f+j*.5f,1);
                        var p=foot+up*(phase*.66f)-normal*.49f;
                        for(int k=-1;k<=1;k+=2)
                        {
                            var offset=Vector3.right*(k*.27f)-up*.19f;
                            Line(p,p+offset,.092f,Scarlet,a*(1-phase));
                            if(flash>0)Line(label+up*(j*.21f),label+up*(j*.21f)+offset,.095f,Scarlet,flash);
                        }
                    }
                    break;
                case Supplies.Cloak:
                    for(int j=0;j<6;j++)
                    {
                        float phase=Mathf.Repeat(t*.76f+j*.36f,1);
                        var p=foot+Radial(t*2+j*2.4f)*.57f+up*(phase*1.3f);
                        Star(p,.102f,Violet,a*(1-phase));
                    }
                    break;
                case Supplies.Barrier:
                    float r=.94f+.07f*flash;
                    Quad(center,Vector3.right*r,up*r,Cyan,a,11);
                    break;
                case Supplies.Pulse:
                    var halo=label-up*.21f;
                    Quad(halo,Vector3.right*.61f,up*.21f,Violet,.85f*a,2);
                    for(int j=0;j<3;j++)
                    {
                        float angle=t*7+j*2.0944f;
                        Star(halo+Vector3.right*(.5f*Mathf.Cos(angle))+up*(.17f*Mathf.Sin(angle)),.145f,Gold,a);
                    }
                    break;
            }
        }

        public void Magnet(Vector3 p,float left)
        {
            for(int j=0;j<5;j++)
            {
                float t=Mathf.Repeat(15-left+j*.4f,1);
                var ray=Radial(j*1.25664f-left*.7f);
                var tip=p+Vector3.up*.18f+ray*(2.7f-1.75f*t);
                float a=Mathf.Sin(t*Mathf.PI)*Mathf.Min(1,left*3);
                Line(tip,tip+ray*.43f,.053f,Cyan,a);
                Star(tip,.112f,Cyan,a);
            }
        }

        public void CoreTrail(Vector3 p,Vector3 end)
        {
            var tail=(p-end).normalized;
            Line(p,p+tail*.63f,.051f,Cyan,.83f);
            Glow(p,.25f,Cyan,.54f);
        }

        void ToolBurst(SupplyCue e,float t)
        {
            var p=e.origin+Vector3.up*.11f;
            float a=Mathf.Min(1,(1-t)*3);
            switch(e.item)
            {
                case Supplies.Magnet:
                    var point=Vector3.Lerp(p,e.end,t*t)+up*(1.1f*Mathf.Sin(t*Mathf.PI));
                    CoreTrail(point,e.end);
                    Star(point,.21f,Color.white,a);
                    break;
                case Supplies.Medkit:
                    float radius=3.4f*(1-Mathf.Pow(1-t,4));
                    Ring(p,radius,RemedyGreen,.84f*a);
                    Quad(p,Vector3.right*radius,Vector3.forward*radius,RemedyGreen,.23f*a,0);
                    for(int j=0;j<24;j++)
                    {
                        float angle=j*Mathf.PI/12+t;
                        Line(p+Radial(angle)*radius*.92f,p+Radial(angle+.066f)*radius*.92f,.04f,RemedyGreen,a);
                    }
                    break;
                case Supplies.Key:
                    var at=p+Vector3.right*1.32f+up*(1.28f+t*.83f)-normal*.9f;
                    Glow(p+up*.71f,1.82f,Gold,a);
                    Quad(at,Vector3.right*.52f,up*.61f,Gold,a,15);
                    for(int j=0;j<13;j++)
                    {
                        float angle=j*2.4f;
                        var ray=up*Mathf.Abs(Mathf.Cos(angle))+Vector3.right*Mathf.Sin(angle);
                        Star(p+up*.57f+ray*(.38f+1.46f*t),.14f,Gold,a);
                    }
                    break;
                case Supplies.Scanner:
                case Supplies.Map:
                    float r=e.item==Supplies.Map?8:6;
                    Quad(p,Vector3.right*r,Vector3.forward*r,new Color(t,0,0),a,e.item==Supplies.Map?17:16);
                    break;
            }
        }
    }
}
