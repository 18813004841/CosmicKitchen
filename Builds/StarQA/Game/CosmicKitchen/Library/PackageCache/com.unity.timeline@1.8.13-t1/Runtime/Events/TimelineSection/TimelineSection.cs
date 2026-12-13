using System;
using UnityEngine;
using UnityEngine.Playables;
using System.Collections.Generic;
using UnityEngine.Animations;
using System.Reflection;
using static System.Collections.Specialized.BitVector32;
using System.Runtime.InteropServices;
using AOT;
using UnityEditor;
using UnityEngine.UIElements;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnityEngine.Timeline
{
    public enum TimelineSectionCreationMode
    {
        Default,
        CopyPaste,
        ContextMenu,
        InspectorAuto
    }

    [Serializable]
    [CustomStyle("TimelineSection")]
    [ExcludeFromPreset]
    [TimelineHelpURL(typeof(TimelineSection))]
    public class TimelineSection : Marker, IComparable<TimelineSection>
    {
        [SerializeField] double m_Length;
        [SerializeField] TimelineSection m_NextSection;
        [SerializeField] List<TimelineSection> m_PrevSections = new List<TimelineSection>();
        [SerializeField] bool m_PlayOnce;

        public TimelineSection GetNextSection()
        {
            return m_NextSection;
        }

        public void SetNextSection(TimelineSection section)
        {
            if (m_NextSection != null)
            {
                m_NextSection.RemovePrevSection(this);
            }
            m_NextSection = section;
            if (m_NextSection != null && !m_NextSection.m_PrevSections.Contains(this))
            {
                m_NextSection.m_PrevSections.Add(this);
            }
        }

        public List<TimelineSection> GetPrevSections()
        {
            return m_PrevSections;
        }

        public void AddPrevSection(TimelineSection section)
        {
            if (section != null && !m_PrevSections.Contains(section))
            {
                m_PrevSections.Add(section);
            }
        }

        public void RemovePrevSection(TimelineSection section)
        {
            m_PrevSections.Remove(section);
        }

        public void ClearPrevSections()
        {
            m_PrevSections.Clear();
        }

        internal void ClearLinksForDuplicate()
        {
            m_NextSection = null;
            m_PrevSections.Clear();
        }

        [NonSerialized] private bool m_HasInitializedName = false;

        public TimelineSection()
        {
        }

        private void OnEnable()
        {
            if (!m_HasInitializedName && string.IsNullOrEmpty(name))
            {
                name = "Section";
                m_HasInitializedName = true;
            }
        }

        public override void OnInitialize(TrackAsset parentTrack)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && parent != null)
                    EnsureNameUniqueness();
            };
#endif
        }

        internal void Initialize(TimelineSectionCreationMode mode, string baseName = null)
        {
            if (!m_HasInitializedName && string.IsNullOrEmpty(name))
            {
                name = GenerateUniqueName(mode, baseName);
                m_HasInitializedName = true;
            }
        }

        internal void EnsureNameUniqueness()
        {
            var track = parent as TimelineSectionTrack;
            if (track == null) return;

            var existingNames = track.GetTimelineSections()
                .Where(s => s != this)
                .Select(s => s.name)
                .ToList();

            if (existingNames.Contains(name))
            {
                name = GenerateCopyPasteName(name, existingNames);
            }
        }

        private string GenerateUniqueName(TimelineSectionCreationMode mode, string baseName)
        {
            var parentTrack = parent as TimelineSectionTrack;
            List<string> existingNames = new List<string>();
            
            if (parentTrack != null)
            {
                existingNames = parentTrack.GetTimelineSections()
                    .Where(s => s != this)
                    .Select(s => s.name)
                    .ToList();
            }

            switch (mode)
            {
                case TimelineSectionCreationMode.CopyPaste:
                    return GenerateCopyPasteName(baseName, existingNames);
                    
                case TimelineSectionCreationMode.ContextMenu:
                    return GenerateContextMenuName(existingNames);
                    
                case TimelineSectionCreationMode.InspectorAuto:
                    return GenerateInspectorAutoName(baseName, existingNames);
                    
                default:
                    return GenerateDefaultName(existingNames);
            }
        }

        private string GenerateCopyPasteName(string originalName, List<string> existingNames)
        {
            if (string.IsNullOrEmpty(originalName))
            {
                originalName = "Section";
            }
            
            string baseName = GetBaseNameWithoutSuffix(originalName);
            int suffix = ExtractSuffix(originalName);
            
            int index = suffix > 0 ? suffix + 1 : 1;
            string candidate;
            
            while (true)
            {
                candidate = $"{baseName}_{index}";
                if (!existingNames.Contains(candidate))
                {
                    return candidate;
                }
                index++;
            }
        }

        private string GenerateContextMenuName(List<string> existingNames)
        {
            const string baseName = "section";
            int index = 1;
            string candidate;
            
            while (true)
            {
                candidate = $"{baseName}_{index}";
                if (!existingNames.Contains(candidate))
                {
                    return candidate;
                }
                index++;
            }
        }

        private string GenerateInspectorAutoName(string clipName, List<string> existingNames)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return GenerateContextMenuName(existingNames);
            }
            
            string sanitizedName = SanitizeClipName(clipName);
            int index = 1;
            string candidate = sanitizedName;
            
            while (existingNames.Contains(candidate))
            {
                candidate = $"{sanitizedName}_{index}";
                index++;
            }
            
            return candidate;
        }

        private string GenerateDefaultName(List<string> existingNames)
        {
            const string baseName = "Section";
            int index = 1;
            string candidate;
            
            while (true)
            {
                candidate = $"{baseName}_{index}";
                if (!existingNames.Contains(candidate))
                {
                    return candidate;
                }
                index++;
            }
        }

        private string GetBaseNameWithoutSuffix(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "Section";
                
            var match = Regex.Match(name, @"^(.+)_(\d+)$");
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
            return name;
        }

        private int ExtractSuffix(string name)
        {
            if (string.IsNullOrEmpty(name))
                return 0;
                
            var match = Regex.Match(name, @"_(\d+)$");
            if (match.Success)
            {
                if (int.TryParse(match.Groups[1].Value, out int suffix))
                {
                    return suffix;
                }
            }
            return 0;
        }

        private string SanitizeClipName(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
                return "section";
                
            string sanitized = Regex.Replace(clipName, @"[^\w\u4e00-\u9fa5]", "_");
            sanitized = Regex.Replace(sanitized, @"_+", "_");
            sanitized = sanitized.Trim('_');
            
            if (string.IsNullOrEmpty(sanitized))
                return "section";
                
            return sanitized.ToLower();
        }

        public bool playOnce
        {
            get { return m_PlayOnce; }
            set { m_PlayOnce = value; }
        }

        internal static readonly double kMaxTimeValue = 1000000;

        static double SanitizeTimeValue(double value, double defaultValue)
        {
            if (double.IsInfinity(value) || double.IsNaN(value))
            {
                Debug.LogError("Invalid time value assigned");
                return defaultValue;
            }

            return Math.Max(-kMaxTimeValue, Math.Min(kMaxTimeValue, value));
        }

        public int CompareTo(TimelineSection other)
        {
            return this.time.CompareTo(other.time);
        }

        public TimelineSection GetNextSectionOnTrack()
        {
            var track = parent as TimelineSectionTrack;
            if (track == null)
                return null;

            TimelineSection next = null;
            foreach (var s in track.GetTimelineSections())
            {
                if (s != this && s.time > this.time)
                {
                    if (next == null || s.time < next.time)
                        next = s;
                    break;
                }
            }
            return next;
        }

        private TimelineSection GetPrevSectionOnTrack()
        {
            var track = parent as TimelineSectionTrack;
            if (track == null)
                return null;

            TimelineSection prev = null;
            foreach (var s in track.GetTimelineSections())
            {
                if (s != this && s.time < this.time)
                {
                    if (prev == null || s.time > prev.time)
                        prev = s;
                }
            }
            return prev;
        }

        public double GetEndOfThisTimeline()
        {
            var track = parent as TimelineSectionTrack;
            if (track != null)
            {
                var timeline = track.timelineAsset;
                if (timeline != null)
                {
                    double end = timeline.duration;
                    return SanitizeTimeValue(end, 0.0);
                }
            }
            return 0.0;
        }

        public double duration
        {
            get
            {
                var next = GetNextSectionOnTrack();
                if (next != null)
                {
                    double diff = next.time - this.time;
                    return Math.Max(diff, 0.0);
                }
                double end = GetEndOfThisTimeline();
                if (end > this.time)
                    return Math.Max(end - this.time, 0.0);
                return m_Length;
            }
            set
            {
                double sanitizedValue = SanitizeTimeValue(value, 0.0);
                sanitizedValue = Math.Max(sanitizedValue, 0.0);

                double oldValue = this.duration;

                var next = GetNextSectionOnTrack();
                if (next != null)
                {
                    double newTime = next.time - sanitizedValue;

                    var prev = GetPrevSectionOnTrack();
                    if (prev != null && newTime < prev.time)
                        newTime = prev.time;

                    double actualDuration = next.time - newTime;
                    UpdateDirty(oldValue, actualDuration);
                    this.time = newTime;
                    m_Length = actualDuration;
                }
                else
                {
                    double end = GetEndOfThisTimeline();
                    if (end > 0)
                    {
                        double newTime = end - sanitizedValue;

                        var prev = GetPrevSectionOnTrack();
                        if (prev != null && newTime < prev.time)
                            newTime = prev.time;

                        double actualDuration = end - newTime;
                        UpdateDirty(oldValue, actualDuration);
                        this.time = newTime;
                        m_Length = actualDuration;
                    }
                    else
                    {
                        UpdateDirty(m_Length, sanitizedValue);
                        m_Length = sanitizedValue;
                    }
                }
            }
        }

#if UNITY_EDITOR
        internal int DirtyIndex { get; private set; }
        void UpdateDirty(double oldValue, double newValue)
        {
            if (oldValue != newValue)
                DirtyIndex++;
        }
#else
        void UpdateDirty(double oldValue, double newValue) { }
#endif

    }
}
