using UnityEngine;

namespace Sanctuary.World
{
    internal sealed class CombatSounds
    {
        sealed class Cue
        {
            public readonly AudioClip clip;
            public readonly float volume,interval;
            public float next;

            public Cue(string name,float volume,float interval)
            {
                clip=Resources.Load<AudioClip>("World/Combat/"+name);
                this.volume=volume;
                this.interval=interval;
            }
        }

        readonly Cue punch=new Cue("Punch",.23f,.19f);
        readonly Cue blade=new Cue("Slash",.19f,.16f);
        readonly Cue arrow=new Cue("Bow",.20f,.14f);
        readonly Cue ignite=new Cue("Spell",.18f,.24f);
        readonly Cue blast=new Cue("Blast",.22f,.28f);
        readonly Cue mend=new Cue("Mend",.17f,.48f);
        readonly Cue rune=new Cue("Bless",.16f,.48f);
        readonly Cue slime=new Cue("Slime",.16f,.27f);
        readonly Cue drain=new Cue("Drain",.15f,.35f);
        readonly Cue quake=new Cue("Quake",.21f,.38f);
        readonly Cue pulse=new Cue("Pulse",.14f,.35f);
        readonly Cue bind=new Cue("Bind",.15f,.31f);
        readonly Cue jaw=new Cue("Jaw",.15f,.26f);
        readonly Cue soul=new Cue("Soul",.15f,.4f);
        readonly Cue claw=new Cue("Claw",.11f,.26f);
        readonly Cue hit=new Cue("Hit",.17f,.10f);
        readonly Cue fall=new Cue("Fall",.17f,.38f);

        // Keep a busy wave from cutting off the tail of a spell or spawning more sources.
        readonly AudioSource[] voices=new AudioSource[8];
        public CombatSounds(GameObject owner)
        {
            for(int i=0;i<voices.Length;i++)
            {
                var source=voices[i]=owner.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.spatialBlend=0;
            }
        }

        void Play(Cue cue)
        {
            float now=Time.unscaledTime;
            if(now<cue.next || !cue.clip)return;
            foreach(var source in voices)
            {
                if(source.isPlaying || !source.isActiveAndEnabled)continue;
                cue.next=now+cue.interval;
                source.clip=cue.clip;
                source.volume=cue.volume;
                source.Play();
                return;
            }
        }

        public void Launch(UnitData data)
        {
            switch(HeroEffects.Type(data))
            {
                case HeroEffects.Skill.Punch: Play(punch); break;
                case HeroEffects.Skill.Sword: Play(blade); break;
                case HeroEffects.Skill.Arrow: Play(arrow); break;
                case HeroEffects.Skill.Fire: Play(ignite); break;
            }
        }

        // One sound per expanding ring, even if it hits several fighters.
        public void Area(UnitData data)
        {
            switch(data.id)
            {
                case 2001: Play(slime); break;
                case 2003: Play(pulse); break;
                case 2005: Play(quake); break;
                case 3005: Play(blast); break;
                default: if(HeroEffects.Type(data)==HeroEffects.Skill.Fire)Play(blast); break;
            }
        }

        public void EnemyContact(UnitData data,float lost)
        {
            switch(data.id)
            {
                case 2002: if(lost>0)Play(drain); break;
                case 2004: Play(soul); break;
                case 3002: Play(pulse); break;
                case 3003: Play(jaw); break;
                case 3004:
                case 3006: Play(bind); break;
                default: Play(claw); break;
            }
        }

        public void Support(bool heal)=>Play(heal?mend:rune);
        public void Hit()=>Play(hit);
        public void Death()=>Play(fall);
    }
}
