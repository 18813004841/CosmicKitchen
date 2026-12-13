using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Debug = UnityEngine.Debug;

namespace UnityEngine.Timeline
{
    public enum ESectionJumpResult
    {
        Jumped,
        Stopped,
        NoJump,
        Error
    }

    public enum EPlaybackMode
    {
        Runtime,
        Editor
    }

    public class JumpChain
    {
        public TimelineSection StartSection { get; private set; }
        public List<TimelineSection> Sections { get; private set; }
        public bool IsLoop { get; private set; }

        public JumpChain(TimelineSection startSection, List<TimelineSection> sections, bool isLoop)
        {
            StartSection = startSection;
            Sections = new List<TimelineSection>(sections);
            IsLoop = isLoop;
        }

        public TimelineSection GetNextSection(TimelineSection currentSection)
        {
            if (Sections.Count == 0) return null;
            
            int currentPos = Sections.IndexOf(currentSection);
            if (currentPos < 0) return null;

            int nextPos = (currentPos + 1) % Sections.Count;
            
            if (nextPos == 0 && !IsLoop)
            {
                return null;
            }

            return Sections[nextPos];
        }

        public TimelineSection GetChainHead()
        {
            return Sections.Count > 0 ? Sections[0] : null;
        }

        public bool Contains(TimelineSection section)
        {
            return Sections.Contains(section);
        }
    }

    public class PendingEvent
    {
        public string EventName { get; set; }
        public double TriggerTime { get; set; }
        public object EventData { get; set; }
        public bool IsFired { get; set; }

        public PendingEvent(string eventName, double triggerTime, object eventData = null)
        {
            EventName = eventName;
            TriggerTime = triggerTime;
            EventData = eventData;
            IsFired = false;
        }
    }

    public class TimelineSectionBehaviour : PlayableBehaviour
    {
        private List<TimelineSection> m_TimelineSections = new List<TimelineSection>();
        private Dictionary<TimelineSection, JumpChain> m_JumpChains = new Dictionary<TimelineSection, JumpChain>();
        private List<PendingEvent> m_PendingEvents = new List<PendingEvent>();
        private List<PendingEvent> m_MissedEvents = new List<PendingEvent>();
        
        private TimelineSection m_CurrentSection = null;
        private TimelineSection m_ChainHeadSection = null;
        private double m_OriginalTime = 0.0;
        private double m_SectionStartTime = 0.0;
        private double m_SectionEndTime = 0.0;
        private bool m_IsJumping = false;
        private double m_RemainingDeltaTime = 0.0;
        
        private PlayableDirector m_PlayableDirector;
        private EPlaybackMode m_PlaybackMode = EPlaybackMode.Runtime;
        private const int k_MaxNestedJumps = 10;
        private const double k_TimeEpsilon = 1e-6;

        public override void OnPlayableCreate(Playable playable)
        {
            var graph = playable.GetGraph();
            m_PlayableDirector = graph.GetResolver() as PlayableDirector;
            
            m_PlaybackMode = Application.isPlaying ? EPlaybackMode.Runtime : EPlaybackMode.Editor;
            
            InitializeSections();
            BuildJumpChains();
        }

        public void RefreshSections()
        {
            InitializeSections();
            BuildJumpChains();
        }

        public override void PrepareFrame(Playable playable, FrameData info)
        {
            if (m_PlayableDirector == null) return;

            double currentTime = m_PlayableDirector.time;
            double deltaTime = info.deltaTime;
            
            ProcessFrame(currentTime, deltaTime);
        }

        private void ProcessFrame(double currentTime, double deltaTime)
        {
            if (m_TimelineSections.Count == 0) return;

            if (!m_IsJumping)
            {
                m_OriginalTime = currentTime;
                m_RemainingDeltaTime = deltaTime;
            }

            TimelineSection newSection = FindSectionAtTime(currentTime);

            if (newSection != m_CurrentSection && newSection != null)
            {
                m_CurrentSection = newSection;
                m_SectionStartTime = m_CurrentSection.time;
                m_SectionEndTime = m_SectionStartTime + m_CurrentSection.duration;

                if (m_ChainHeadSection == null || !GetChainForSection(m_CurrentSection).Contains(m_ChainHeadSection))
                {
                    m_ChainHeadSection = FindChainHead(m_CurrentSection);
                }
            }

            HandleTimeAdvance();
        }

        private void HandleTimeAdvance()
        {
            int jumpCount = 0;
            
            while (m_RemainingDeltaTime > k_TimeEpsilon && jumpCount < k_MaxNestedJumps)
            {
                double timeToSectionEnd = m_SectionEndTime - m_OriginalTime;
                
                if (timeToSectionEnd <= k_TimeEpsilon)
                {
                    ESectionJumpResult result = HandleSectionEnd();
                    
                    if (result == ESectionJumpResult.Jumped)
                    {
                        jumpCount++;
                        CaptureMissedEvents();
                        continue;
                    }
                    else if (result == ESectionJumpResult.Stopped)
                    {
                        FirePendingEvents(m_OriginalTime);
                        return;
                    }
                    else if (result == ESectionJumpResult.NoJump)
                    {
                        if (m_PlaybackMode == EPlaybackMode.Runtime)
                        {
                            JumpToChainHead();
     
                            FirePendingEvents(m_OriginalTime);
                            return;
                        }
                        else
                        {
                            JumpToChainHead();
 
                            m_RemainingDeltaTime = 0;
                            FirePendingEvents(m_OriginalTime);
                            return;
                        }
                    }
                }
                else
                {
                    double safeAdvance = Math.Min(m_RemainingDeltaTime, timeToSectionEnd);
                    m_OriginalTime += safeAdvance;
                    m_RemainingDeltaTime -= safeAdvance;
                }
            }

            FirePendingEvents(m_OriginalTime);
        }

        private ESectionJumpResult HandleSectionEnd()
        {
            if (m_CurrentSection == null)
            {
                return ESectionJumpResult.Error;
            }

            TimelineSection nextSection = m_CurrentSection.GetNextSection();

            if (nextSection != null)
            {
                double distanceToEnd = m_SectionEndTime - m_OriginalTime;
                
                if (distanceToEnd > k_TimeEpsilon)
                {
                    m_RemainingDeltaTime = 0;
                }

                JumpToSection(nextSection);
                
                double remainingTimeInNext = m_RemainingDeltaTime;
                
                m_IsJumping = true;
                ProcessFrame(m_SectionStartTime, remainingTimeInNext);
                m_IsJumping = false;
                
                return ESectionJumpResult.Jumped;
            }

            return ESectionJumpResult.NoJump;
        }

        private void JumpToSection(TimelineSection section)
        {
            if (section == null) return;

            m_CurrentSection = section;
            m_SectionStartTime = section.time;
            m_SectionEndTime = m_SectionStartTime + section.duration;
            m_OriginalTime = m_SectionStartTime;
            
            SetDirectorTime(m_OriginalTime);

            Debug.Log($"[TimelineSection] Jumped to section: {section.name} at time {m_SectionStartTime:F4}");
        }

        private void JumpToChainHead()
        {
            if (m_ChainHeadSection == null) return;

            m_OriginalTime = m_ChainHeadSection.time;

            SetDirectorTime(m_OriginalTime);

            Debug.Log($"[TimelineSection] Returned to chain head: {m_ChainHeadSection.name} at time {m_OriginalTime:F4}");

            if (m_PlaybackMode == EPlaybackMode.Runtime)
            {
                PauseDirector();
            }
        }

        private void SetDirectorTime(double time)
        {
            if (m_PlayableDirector == null) return;

            double clampedTime = Math.Max(0, Math.Min(time, m_PlayableDirector.duration));
            m_PlayableDirector.time = clampedTime;
        }

        private void PauseDirector()
        {
            if (m_PlayableDirector != null)
            {
                m_PlayableDirector.Pause();
            }
        }

        private void CaptureMissedEvents()
        {
            foreach (var pendingEvent in m_PendingEvents)
            {
                if (!pendingEvent.IsFired && pendingEvent.TriggerTime >= m_SectionStartTime && pendingEvent.TriggerTime < m_OriginalTime)
                {
                    pendingEvent.IsFired = true;
                    m_MissedEvents.Add(pendingEvent);
                }
            }

            m_PendingEvents.RemoveAll(e => e.IsFired);
        }

        private void FirePendingEvents(double currentTime)
        {
            List<PendingEvent> toFire = new List<PendingEvent>();
            
            foreach (var pendingEvent in m_PendingEvents)
            {
                if (!pendingEvent.IsFired && pendingEvent.TriggerTime <= currentTime + k_TimeEpsilon)
                {
                    toFire.Add(pendingEvent);
                    pendingEvent.IsFired = true;
                }
            }

            foreach (var pendingEvent in toFire)
            {
                FireEvent(pendingEvent);
                m_PendingEvents.Remove(pendingEvent);
            }
        }

        private void FireEvent(PendingEvent pendingEvent)
        {
            if (pendingEvent == null || string.IsNullOrEmpty(pendingEvent.EventName)) return;

            if (m_PlayableDirector != null)
            {
                GameObject gameObject = m_PlayableDirector.gameObject;
                if (gameObject != null)
                {
                    gameObject.SendMessage(pendingEvent.EventName, pendingEvent.EventData, SendMessageOptions.DontRequireReceiver);
                }
            }

            Debug.Log($"[TimelineSection] Fired event: {pendingEvent.EventName} at time {pendingEvent.TriggerTime:F4}");
        }

        private void FireMissedEvents()
        {
            foreach (var missedEvent in m_MissedEvents)
            {
                FireEvent(missedEvent);
            }
            m_MissedEvents.Clear();
        }

        private void InitializeSections()
        {
            m_TimelineSections.Clear();
            
            if (m_PlayableDirector != null && m_PlayableDirector.playableAsset is TimelineAsset timelineAsset)
            {
                if (timelineAsset.sectionTrack != null)
                {
                    var sections = timelineAsset.sectionTrack.GetTimelineSections();
                    m_TimelineSections = sections.OrderBy(s => s.time).ToList();
                }
            }
        }

        private void BuildJumpChains()
        {
            m_JumpChains.Clear();

            Dictionary<TimelineSection, List<TimelineSection>> chainMap = new Dictionary<TimelineSection, List<TimelineSection>>();
            HashSet<TimelineSection> processedSections = new HashSet<TimelineSection>();

            for (int i = 0; i < m_TimelineSections.Count; i++)
            {
                TimelineSection section = m_TimelineSections[i];
                if (processedSections.Contains(section)) continue;

                List<TimelineSection> currentChain = new List<TimelineSection>();
                TimelineSection current = section;

                while (current != null)
                {
                    if (currentChain.Contains(current))
                    {
                        break;
                    }

                    if (processedSections.Contains(current)) break;

                    currentChain.Add(current);
                    processedSections.Add(current);

                    TimelineSection next = current.GetNextSection();
                    if (next == null) break;

                    current = next;
                }

                if (currentChain.Count > 0)
                {
                    TimelineSection head = currentChain[0];
                    if (!chainMap.ContainsKey(head))
                    {
                        chainMap[head] = currentChain;
                    }
                }
            }

            foreach (var kvp in chainMap)
            {
                JumpChain chain = new JumpChain(kvp.Key, kvp.Value, IsChainLooping(kvp.Value));
                m_JumpChains[kvp.Key] = chain;
            }
        }

        private bool IsChainLooping(List<TimelineSection> chain)
        {
            if (chain.Count < 2) return false;

            TimelineSection lastSection = chain[chain.Count - 1];
            TimelineSection nextSection = lastSection.GetNextSection();

            return chain.Contains(nextSection);
        }

        private JumpChain GetChainForSection(TimelineSection section)
        {
            foreach (var chain in m_JumpChains.Values)
            {
                if (chain.Contains(section))
                {
                    return chain;
                }
            }

            return null;
        }

        private TimelineSection FindChainHead(TimelineSection section)
        {
            JumpChain chain = GetChainForSection(section);
            return chain != null ? chain.StartSection : section;
        }

        private TimelineSection FindSectionAtTime(double time)
        {
            for (int i = m_TimelineSections.Count - 1; i >= 0; i--)
            {
                TimelineSection section = m_TimelineSections[i];
                if (time >= section.time && time < section.time + section.duration)
                {
                    return section;
                }
            }
            return null;
        }

        public void AddSection(TimelineSection section)
        {
            if (section == null) return;
            
            if (!m_TimelineSections.Contains(section))
            {
                m_TimelineSections.Add(section);
                m_TimelineSections.Sort();
                BuildJumpChains();
            }
        }

        public void AddSection(IEnumerable<TimelineSection> sections)
        {
            if (sections == null) return;
            
            bool added = false;
            foreach (var section in sections)
            {
                if (section != null && !m_TimelineSections.Contains(section))
                {
                    m_TimelineSections.Add(section);
                    added = true;
                }
            }
            
            if (added)
            {
                m_TimelineSections.Sort();
                BuildJumpChains();
            }
        }

        public void AddPendingEvent(string eventName, double triggerTime, object eventData = null)
        {
            var pendingEvent = new PendingEvent(eventName, triggerTime, eventData);
            m_PendingEvents.Add(pendingEvent);
            m_PendingEvents = m_PendingEvents.OrderBy(e => e.TriggerTime).ToList();
        }

        public void ClearPendingEvents()
        {
            m_PendingEvents.Clear();
            m_MissedEvents.Clear();
        }

        public List<TimelineSection> GetTimelineSections()
        {
            return new List<TimelineSection>(m_TimelineSections);
        }

        public TimelineSection GetCurrentSection()
        {
            return m_CurrentSection;
        }

        public void JumpToSectionByName(string sectionName)
        {
            var section = m_TimelineSections.FirstOrDefault(s => s.name == sectionName);
            if (section != null)
            {
                JumpToSection(section);
                SetDirectorTime(m_OriginalTime);
            }
        }

        public void JumpToSectionByReference(TimelineSection section)
        {
            if (section != null && m_TimelineSections.Contains(section))
            {
                JumpToSection(section);
                SetDirectorTime(m_OriginalTime);
            }
        }

        public EPlaybackMode GetPlaybackMode()
        {
            return m_PlaybackMode;
        }

        public void SetPlaybackMode(EPlaybackMode mode)
        {
            m_PlaybackMode = mode;
        }

        public List<PendingEvent> GetPendingEvents()
        {
            return new List<PendingEvent>(m_PendingEvents);
        }

        public List<PendingEvent> GetMissedEvents()
        {
            return new List<PendingEvent>(m_MissedEvents);
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            FireMissedEvents();
            ClearPendingEvents();
            m_PlayableDirector = null;
        }

        public static ScriptPlayable<TimelineSectionBehaviour> Create(PlayableGraph graph, TimelineSectionTrack timeSectionTrack)
        {
            var handle = ScriptPlayable<TimelineSectionBehaviour>.Create(graph);
            handle.SetOutputCount(1);
            handle.SetInputCount(0);
            return handle;
        }
    }
}
