using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Timeline;
using static System.Collections.Specialized.BitVector32;

#if true  
namespace UnityEditor.Timeline
{
    class TimelineSectionInspectorSelectionInfo
    {
        public double start, end, duration;
        public double multipleClipStart, multipleClipEnd;
        public double smallestDuration;

        public bool hasMultipleStartValues, hasMultipleEndValues, hasMultipleDurationValues;
        public bool supportsExtrapolation, supportsClipIn, supportsSpeedMultiplier, supportsBlending;
        public bool hasBlendIn, hasBlendOut;
        public double maxMixIn, maxMixOut;
        public bool selectedAssetTypesAreHomogeneous;
        public bool containsAtLeastTwoClipsOnTheSameTrack;

        public ICollection<TimelineSection> sections { get; private set; }

        public TimelineSectionInspectorSelectionInfo(ICollection<TimelineSection> selectedSections)
        {
            supportsBlending = supportsClipIn = supportsExtrapolation = supportsSpeedMultiplier = true;
            hasBlendIn = hasBlendOut = true;
            maxMixIn = maxMixOut = TimelineClip.kMaxTimeValue;
            selectedAssetTypesAreHomogeneous = true;
            smallestDuration = TimelineClip.kMaxTimeValue;
            start = end = duration = 0;
            multipleClipStart = multipleClipEnd = 0;
            hasMultipleStartValues = hasMultipleEndValues = hasMultipleDurationValues = false;
            containsAtLeastTwoClipsOnTheSameTrack = false;

            sections = selectedSections;
            Build();
        }

        void Build()
        {
            if (!sections.Any()) return;

            var firstSelectedSection = sections.First();
            if (firstSelectedSection == null) return;

            var firstSelectedClipAssetType = firstSelectedSection != null ? firstSelectedSection.GetType() : null;

            smallestDuration = TimelineClip.kMaxTimeValue;
            InitSelectionBounds(firstSelectedSection);
            InitMultipleClipBounds(firstSelectedSection);

            foreach (var section in sections)
            {
                if (section == null) continue;

                selectedAssetTypesAreHomogeneous &= section.GetType() == firstSelectedClipAssetType;

                UpdateClipCaps(section);
                UpdateSmallestDuration(section);
                UpdateMultipleValues(section);
                UpdateMultipleValues(section);
            }
            containsAtLeastTwoClipsOnTheSameTrack = sections.Count >= 2;
        }

        public void Update()
        {
            var firstSelectedSection = sections.First();
            if (firstSelectedSection == null) return;

            hasBlendIn = hasBlendOut = true;
            maxMixIn = maxMixOut = TimelineClip.kMaxTimeValue;
            hasMultipleStartValues = hasMultipleDurationValues = hasMultipleEndValues = false;
            smallestDuration = TimelineClip.kMaxTimeValue;
            InitSelectionBounds(firstSelectedSection);
            InitMultipleClipBounds(firstSelectedSection);

            foreach (var section in sections)
            {
                if (section == null) continue;

                UpdateSmallestDuration(section);
                UpdateMultipleValues(section);
            }
        }

        void InitSelectionBounds(TimelineSection section)
        {
            start = section.time;
            duration = section.duration;
            end = section.time + section.duration;
        }

        void InitMultipleClipBounds(TimelineSection firstSelectedSection)
        {
            multipleClipStart = firstSelectedSection.time;
            multipleClipEnd = end;
        }

        void UpdateSmallestDuration(TimelineSection section)
        {
            smallestDuration = Math.Min(smallestDuration, section.duration);
        } 

        void UpdateClipCaps(TimelineSection section)
        {
            supportsBlending &= section.SupportsBlending();
            supportsClipIn &= section.SupportsClipIn();
            supportsExtrapolation &= section.SupportsExtrapolation();
            supportsSpeedMultiplier &= section.SupportsSpeedMultiplier();
        }

        void UpdateMultipleValues(TimelineSection section)
        {
            hasMultipleStartValues |= !Mathf.Approximately((float)section.time, (float)start);
            hasMultipleDurationValues |= !Mathf.Approximately((float)section.duration, (float)duration);
            var sectionEnd = section.time + section.duration;
            hasMultipleEndValues |= !Mathf.Approximately((float)sectionEnd, (float)end);

            multipleClipStart = Math.Min(multipleClipStart, section.time);
            multipleClipEnd = Math.Max(multipleClipEnd, section.time + section.duration);
        }
    }
}
#endif