namespace UnityEngine.Timeline
{
    static class TimelineSectionCapsExtensions
    {
        public static bool SupportsBlending(this TimelineSection section)
        {
            return section != null; /*&& (clip.clipCaps & ClipCaps.Blending) != ClipCaps.None;*/
        }

        public static bool SupportsClipIn(this TimelineSection section)
        {
            return section != null; /*&& (clip.clipCaps & ClipCaps.ClipIn) != ClipCaps.None*/;
        }

        public static bool SupportsExtrapolation(this TimelineSection section)
        {
            return section != null;/* && (clip.clipCaps & ClipCaps.Extrapolation) != ClipCaps.None*/;
        }

        public static bool SupportsSpeedMultiplier(this TimelineSection section)
        {
            return section != null;/* && (clip.clipCaps & ClipCaps.SpeedMultiplier) != ClipCaps.None*/;
        }
    }
}