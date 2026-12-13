using UnityEngine;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace UnityEditor.Timeline
{
    /// <summary>
    /// Custom editor for TimelineSectionTrack.
    /// Provides track-specific options and display settings for the TimelineSectionTrack.
    /// </summary>
    [CustomTimelineEditor(typeof(TimelineSectionTrack))]
    class TimelineSectionTrackEditor : TrackEditor
    {
        /// <summary>
        /// Default height for the TimelineSectionTrack in the Timeline window.
        /// </summary>
        public static readonly float DefaultTimelineSectionTrackHeight = 24f;

        /// <summary>
        /// Get the draw options for the TimelineSectionTrack.
        /// </summary>
        /// <param name="track">The track asset.</param>
        /// <param name="binding">The binding object.</param>
        /// <returns>Track draw options with custom settings.</returns>
        public override TrackDrawOptions GetTrackOptions(TrackAsset track, Object binding)
        {
            var options = base.GetTrackOptions(track, binding);
            options.minimumHeight = DefaultTimelineSectionTrackHeight;

            // Set custom track color if needed
            var timeSectionTrack = track as TimelineSectionTrack;
            if (timeSectionTrack != null)
            {
                // You can customize the track color here
                // options.trackColor = new Color(0.8f, 0.6f, 0.2f);
            }

            return options;
        }
    }
}