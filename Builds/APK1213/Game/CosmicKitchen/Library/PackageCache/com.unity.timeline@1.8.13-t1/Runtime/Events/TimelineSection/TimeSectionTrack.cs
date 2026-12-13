using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;

namespace UnityEngine.Timeline
{
    /// <summary>
    /// Track for managing TimelineSection markers.
    /// This track provides a dedicated space for TimelineSection markers,
    /// separating them from general MarkerTrack functionality.
    /// </summary>
    [Serializable]
    [TrackColor(0.8f, 0.6f, 0.2f)]
    [HideInMenu]
    [ExcludeFromPreset]
    [TimelineHelpURL(typeof(TimelineSectionTrack))]
    [TrackBindingType(typeof(GameObject))]
    public class TimelineSectionTrack : TrackAsset
    {
        [SerializeField] bool m_Loop = true;
        [SerializeField] bool m_LoopOnRuntime = true;

        public bool loop
        {
            get => m_Loop;
            set => m_Loop = value;
        }

        public bool loopOnRuntime
        {
            get => m_LoopOnRuntime;
            set => m_LoopOnRuntime = value;
        }

        /// <summary>
        /// Get all TimelineSection markers on this track.
        /// </summary>
        /// <returns>Enumerable of TimelineSection markers.</returns>
        public IEnumerable<TimelineSection> GetTimelineSections()
        {
            return GetMarkers().Where(x => x is TimelineSection).Cast<TimelineSection>().OrderBy(x=>x.time);
        }

        /// <summary>
        /// Get the number of TimelineSection markers on this track.
        /// </summary>
        /// <returns>Count of TimelineSection markers.</returns>
        public int GetTimelineSectionCount()
        {
            return GetTimelineSections().Count();
        }

        /// <summary>
        /// Create a new TimelineSection at the specified time.
        /// </summary>
        /// <param name="time">The time in seconds to create the section at.</param>
        /// <returns>The created TimelineSection, or null if creation failed.</returns>
        public TimelineSection CreateTimelineSection(double time)
        {
            return CreateMarker<TimelineSection>(time) as TimelineSection;
        }

        /// <summary>
        /// Create a new TimelineSection with specified creation mode.
        /// </summary>
        /// <param name="time">The time in seconds to create the section at.</param>
        /// <param name="mode">The creation mode determining the naming convention.</param>
        /// <param name="baseName">Optional base name for copy/inspector auto creation.</param>
        /// <returns>The created TimelineSection, or null if creation failed.</returns>
        public TimelineSection CreateTimelineSection(double time, TimelineSectionCreationMode mode, string baseName = null)
        {
            var section = CreateMarker<TimelineSection>(time) as TimelineSection;
            if (section != null)
            {
                section.Initialize(mode, baseName);
            }
            return section;
        }

        /// <summary>
        /// Create a new TimelineSection for copy-paste operation.
        /// </summary>
        /// <param name="time">The time in seconds to create the section at.</param>
        /// <param name="originalName">The name of the original section being copied.</param>
        /// <returns>The created TimelineSection, or null if creation failed.</returns>
        public TimelineSection CreateTimelineSectionCopyPaste(double time, string originalName)
        {
            return CreateTimelineSection(time, TimelineSectionCreationMode.CopyPaste, originalName);
        }

        /// <summary>
        /// Create a new TimelineSection from context menu.
        /// </summary>
        /// <param name="time">The time in seconds to create the section at.</param>
        /// <returns>The created TimelineSection, or null if creation failed.</returns>
        public TimelineSection CreateTimelineSectionContextMenu(double time)
        {
            return CreateTimelineSection(time, TimelineSectionCreationMode.ContextMenu, null);
        }

        /// <summary>
        /// Create a new TimelineSection based on a clip name (Inspector auto creation).
        /// </summary>
        /// <param name="time">The time in seconds to create the section at.</param>
        /// <param name="clipName">The name of the clip to base the section name on.</param>
        /// <returns>The created TimelineSection, or null if creation failed.</returns>
        public TimelineSection CreateTimelineSectionFromClip(double time, string clipName)
        {
            return CreateTimelineSection(time, TimelineSectionCreationMode.InspectorAuto, clipName);
        }

        /// <summary>
        /// Get sorted TimelineSection markers by time.
        /// </summary>
        /// <returns>Enumerable of TimelineSection markers sorted by time.</returns>
        public IEnumerable<TimelineSection> GetSortedTimelineSections()
        {
            return GetTimelineSections().OrderBy(x => x.time);
        }

        /// <summary>
        /// Get TimelineSection at the specified time.
        /// </summary>
        /// <param name="time">The time in seconds.</param>
        /// <returns>The TimelineSection at the specified time, or null if not found.</returns>
        public TimelineSection GetTimelineSectionAtTime(double time)
        {
            return GetTimelineSections().FirstOrDefault(x => 
                time >= x.time && time < x.time + x.duration);
        }

        /// <summary>
        /// Get all TimelineSection markers that overlap with the given time range.
        /// </summary>
        /// <param name="startTime">Start time of the range in seconds.</param>
        /// <param name="endTime">End time of the range in seconds.</param>
        /// <returns>Enumerable of overlapping TimelineSection markers.</returns>
        public IEnumerable<TimelineSection> GetTimelineSectionsInTimeRange(double startTime, double endTime)
        {
            return GetTimelineSections().Where(x => 
                x.time < endTime && x.time + x.duration > startTime);
        }

        /// <summary>
        /// Get the index of a TimelineSection in the sorted order.
        /// </summary>
        /// <param name="section">The TimelineSection to find the index for.</param>
        /// <returns>The index of the section, or -1 if not found.</returns>
        public int GetTimelineSectionIndex(TimelineSection section)
        {
            if (section == null)
                return -1;

            var sortedSections = GetSortedTimelineSections().ToList();
            return sortedSections.IndexOf(section);
        }

        /// <summary>
        /// Get TimelineSection by its index in the sorted order.
        /// </summary>
        /// <param name="index">The index of the section.</param>
        /// <returns>The TimelineSection at the specified index, or null if index is out of range.</returns>
        public TimelineSection GetTimelineSectionByIndex(int index)
        {
            var sortedSections = GetSortedTimelineSections().ToList();
            if (index < 0 || index >= sortedSections.Count)
                return null;

            return sortedSections[index];
        }

        /// <summary>
        /// Remove a TimelineSection from this track.
        /// </summary>
        /// <param name="section">The TimelineSection to remove.</param>
        /// <returns>True if the section was removed, false otherwise.</returns>
        public bool RemoveTimelineSection(TimelineSection section)
        {
            if (section == null || section.parent != this)
                return false;

            return DeleteMarker(section);
        }

        /// <summary>
        /// Get the total duration covered by all TimelineSection markers.
        /// </summary>
        /// <returns>The total duration in seconds.</returns>
        public double GetTotalDuration()
        {
            var sections = GetSortedTimelineSections().ToList();
            if (sections.Count == 0)
                return 0.0;

            return sections.Max(x => x.time + x.duration) - sections.Min(x => x.time);
        }

        /// <summary>
        /// Check if there are any TimelineSection markers on this track.
        /// </summary>
        /// <returns>True if there are TimelineSection markers, false otherwise.</returns>
        public bool HasTimelineSections()
        {
            return GetTimelineSectionCount() > 0;
        }
    }
}