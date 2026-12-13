using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;

namespace UnityEngine.Timeline
{
    /// <summary>
    /// A high-performance, GC-optimized solver for TimelineSection markers.
    /// Implements section playback, jumping, and looping with minimal GC allocations.
    /// </summary>
    public class TimelineSectionSolver : PlayableBehaviour
    {
        private const double k_Epsilon = 1e-6;
        private const int k_MaxJumpsPerFrame = 20;
        private const double k_ThresholdForManualJump = 1.0;
        private const double k_EndBufferDuration = 1.0 / 3.0;

        /// <summary>
        /// Pending event structure for minimal GC overhead.
        /// </summary>
        private struct PendingEventData
        {
            public string eventName;
            public double triggerTime;
            public object eventData;
            public bool isFired;
        }

        /// <summary>
        /// Precomputed section data stored as a struct for low GC overhead.
        /// </summary>
        private struct SectionData
        {
            public double startTime;
            public double endTime;
            public int nextSectionIndex;
            public int chainHeadIndex;
            public bool isChainLoop;
            public TimelineSection sectionReference;
        }

        private SectionData[] m_SectionData = Array.Empty<SectionData>();
        private double[] m_StartTimes = Array.Empty<double>();
        private int m_SectionCount = 0;

        private PendingEventData[] m_PendingEvents = Array.Empty<PendingEventData>();
        private int m_PendingEventCount = 0;
        private const int k_MaxPendingEvents = 64;

        private PlayableDirector m_PlayableDirector;
        private int m_CurrentSectionIndex = -1;
        private int m_ChainHeadIndex = -1;
        private HashSet<int> m_CompletedPlayOnceSections = new HashSet<int>();
        private TimelineSectionTrack m_SectionTrack;

        private double m_InternalTime = 0.0;
        private double m_PlaybackStartTime = 0.0;
        private bool m_HasPlaybackStartTime = false;
        private double m_SectionStartTime = 0.0;
        private double m_SectionEndTime = 0.0;
        private double m_RemainingDeltaTime = 0.0;
        private bool m_IsJumping = false;
        private bool m_SkipNextPlaybackStartUpdate = false;
        private bool m_PreparedFromRoot = false;
        private bool m_EndBufferApplied = false;

        public override void OnPlayableCreate(Playable playable)
        {
            var graph = playable.GetGraph();
            m_PlayableDirector = graph.GetResolver() as PlayableDirector;
            PreprocessSections();
        }

        public override void OnGraphStart(Playable playable)
        {
            PreprocessSections();
        }

        public override void PrepareFrame(Playable playable, FrameData info)
        {
            // 根 TimelinePlayable 在其 PrepareFrame 阶段先行调用 PrepareFrameFromRoot（见 TimelinePlayable.PrepareFrame），
            // 使 Section 跳转时间在 clip 本地时间计算前生效；此处跳过同一次求值，避免双重推进
            if (m_PreparedFromRoot)
            {
                m_PreparedFromRoot = false;
                return;
            }

            if (m_PlayableDirector == null)
                return;

            double currentTime = m_PlayableDirector.time;
            PrepareFrame_Internal(currentTime, info.deltaTime, info.timeLooped, info.timeHeld);
        }

        internal void PrepareFrameFromRoot(FrameData info)
        {
            m_PreparedFromRoot = true;

            if (m_PlayableDirector == null)
                return;

            PrepareFrame_Internal(m_PlayableDirector.time, info.deltaTime, info.timeLooped, info.timeHeld);
        }

        private void ApplyEndOfChainBuffer()
        {
            if (!Application.isPlaying || m_PlayableDirector == null || m_SectionCount == 0)
                return;

            var graph = m_PlayableDirector.playableGraph;
            if (!graph.IsValid())
                return;

            var rootPlayable = graph.GetRootPlayable(0);
            if (!rootPlayable.IsValid())
                return;

            double rootDuration = rootPlayable.GetDuration();
            if (rootDuration <= 0 || double.IsInfinity(rootDuration))
                return;

            double maxSectionEnd = 0.0;
            for (int i = 0; i < m_SectionCount; i++)
                maxSectionEnd = Math.Max(maxSectionEnd, m_SectionData[i].endTime);

            // 仅当最远 Section 终点贴着（或越出）根时长时才延长；普通时间轴不受影响
            if (maxSectionEnd < rootDuration - 0.001)
                return;

            double bufferedDuration = Math.Max(rootDuration, maxSectionEnd) + k_EndBufferDuration;
            rootPlayable.SetDuration(bufferedDuration);
            Debug.Log($"[TimelineSectionSolver] End-of-chain buffer: root duration {rootDuration:F3} -> {bufferedDuration:F3}");
        }

        private double GetRootDuration()
        {
            if (m_PlayableDirector == null)
                return 0.0;

            var graph = m_PlayableDirector.playableGraph;
            if (!graph.IsValid())
                return m_PlayableDirector.duration;

            var rootPlayable = graph.GetRootPlayable(0);
            return rootPlayable.IsValid() ? rootPlayable.GetDuration() : m_PlayableDirector.duration;
        }

        private void PreprocessSections()
        {
            if (m_PlayableDirector == null)
                return;

            var timelineAsset = m_PlayableDirector.playableAsset as TimelineAsset;
            if (timelineAsset == null || timelineAsset.sectionTrack == null)
            {
                m_SectionTrack = null;
                m_SectionCount = 0;
                return;
            }

            m_SectionTrack = timelineAsset.sectionTrack;
            var sections = timelineAsset.sectionTrack.GetSortedTimelineSections().ToList();
            m_SectionCount = sections.Count;

            if (m_SectionCount == 0)
                return;

            if (m_SectionData.Length != m_SectionCount)
            {
                m_SectionData = new SectionData[m_SectionCount];
                m_StartTimes = new double[m_SectionCount];
            }

            for (int i = 0; i < m_SectionCount; i++)
            {
                var section = sections[i];
                m_SectionData[i] = new SectionData
                {
                    startTime = section.time,
                    endTime = section.time + section.duration,
                    nextSectionIndex = -1,
                    chainHeadIndex = -1,
                    isChainLoop = false,
                    sectionReference = section
                };
                m_StartTimes[i] = section.time;
            }

            for (int i = 0; i < m_SectionCount; i++)
            {
                TimelineSection nextSection = m_SectionData[i].sectionReference.GetNextSection();
                if (nextSection != null)
                {
                    m_SectionData[i].nextSectionIndex = FindSectionIndexByReference(nextSection);
                }
            }

            BuildJumpChains();
            int sectionIndex = FindSectionIndexAtTime(m_PlayableDirector.time);
            if (sectionIndex >= 0 && sectionIndex != m_CurrentSectionIndex)
            {
                UpdateCurrentSection(sectionIndex);
            }
        }

        private void BuildJumpChains()
        {
            if (m_SectionCount == 0)
                return;

            bool[] visited = new bool[m_SectionCount];
            List<int> currentChain = new List<int>();

            for (int i = 0; i < m_SectionCount; i++)
            {
                if (visited[i])
                    continue;

                currentChain.Clear();
                int currentIndex = i;
                bool isLoop = false;

                while (currentIndex >= 0 && !visited[currentIndex])
                {
                    visited[currentIndex] = true;
                    currentChain.Add(currentIndex);

                    int nextIndex = m_SectionData[currentIndex].nextSectionIndex;

                    if (currentChain.Contains(nextIndex))
                    {
                        isLoop = true;
                        break;
                    }

                    currentIndex = nextIndex;
                }

                if (currentChain.Count > 0)
                {
                    int headIndex = currentChain[0];
                    for (int j = 0; j < currentChain.Count; j++)
                    {
                        int idx = currentChain[j];
                        m_SectionData[idx].chainHeadIndex = headIndex;
                        m_SectionData[idx].isChainLoop = isLoop;
                    }
                }
            }
        }

        private int FindSectionIndexByReference(TimelineSection section)
        {
            for (int i = 0; i < m_SectionCount; i++)
            {
                if (m_SectionData[i].sectionReference == section)
                    return i;
            }
            return -1;
        }

        private bool isPaused => m_PlayableDirector.state == PlayState.Paused;

        private void PrepareFrame_Internal(double currentTime, double deltaTime, bool timeLooped, bool timeHeld)
        {
            if (m_SectionCount == 0)
                return;
            if (!m_EndBufferApplied)
            {
                m_EndBufferApplied = true;
                ApplyEndOfChainBuffer();
            }
            if (isPaused)
                return;

            UpdateTimeTracking(currentTime, timeLooped, timeHeld);
            RemoveDisabledPlayOnceOccupancy();

            if (m_CurrentSectionIndex < 0)
            {
                int sectionIndex = FindSectionIndexAtTime(m_InternalTime);
                if (sectionIndex >= 0)
                {
                    UpdateCurrentSection(sectionIndex);
                }
                else
                {
                    m_IsJumping = false;
                    return;
                }
            }

            AdvanceTime();
            ProcessPendingEvents(m_InternalTime);
            m_IsJumping = false;
        }

        private void RemoveDisabledPlayOnceOccupancy()
        {
            if (m_CompletedPlayOnceSections.Count == 0)
                return;

            m_CompletedPlayOnceSections.RemoveWhere(index =>
                index < 0 ||
                index >= m_SectionCount ||
                m_SectionData[index].sectionReference == null ||
                !m_SectionData[index].sectionReference.playOnce);
        }

        private void UpdateCurrentSection(int sectionIndex)
        {
            if (m_CurrentSectionIndex == -1 || (sectionIndex != m_CurrentSectionIndex && sectionIndex >= 0))
            {
                m_CurrentSectionIndex = sectionIndex;
                m_SectionStartTime = m_SectionData[sectionIndex].startTime;
                m_SectionEndTime = m_SectionData[sectionIndex].endTime;
                m_ChainHeadIndex = m_SectionData[sectionIndex].chainHeadIndex;
            }
        }

        private void UpdateTimeTracking(double currentTime, bool timeLooped, bool timeHeld)
        {
            if (m_IsJumping)
                return;

            if (!m_HasPlaybackStartTime)
            {
                m_PlaybackStartTime = currentTime;
                m_HasPlaybackStartTime = true;
                m_CompletedPlayOnceSections.Clear();
            }

            double actualDeltaTime = currentTime - m_InternalTime;

            if (m_SkipNextPlaybackStartUpdate)
            {
                m_InternalTime = currentTime;
                m_RemainingDeltaTime = 0;
                m_SkipNextPlaybackStartUpdate = false;
                return;
            }
            if (timeHeld)
            {
                m_RemainingDeltaTime = Math.Max(m_SectionEndTime - m_InternalTime, 0.0) + k_Epsilon * 2;
                return;
            }

            if (actualDeltaTime < 0 || Math.Abs(actualDeltaTime) > k_ThresholdForManualJump)
            {
                if (timeLooped)
                {
                    double duration = GetRootDuration();
                    m_RemainingDeltaTime = Math.Max(duration - m_InternalTime, 0.0) + currentTime;
                    return;
                }

                m_InternalTime = currentTime;
                m_RemainingDeltaTime = 0;
                m_PlaybackStartTime = currentTime;

                int sectionIndex = FindSectionIndexAtTime(currentTime);
                if (sectionIndex >= 0)
                    UpdateCurrentSection(sectionIndex);
                else
                    m_CurrentSectionIndex = -1;
            }
            else
            {
                m_RemainingDeltaTime = actualDeltaTime;
            }
        }

        private void AdvanceTime()
        {
            int jumpCount = 0;

            while (m_RemainingDeltaTime > k_Epsilon && jumpCount < k_MaxJumpsPerFrame)
            {
                if (m_InternalTime > m_SectionEndTime + k_Epsilon)
                {
                    int sectionIndex = FindSectionIndexAtTime(m_InternalTime);
                    if (sectionIndex >= 0 && sectionIndex != m_CurrentSectionIndex)
                    {
                        UpdateCurrentSection(sectionIndex);
                    }
                }

                double timeToEnd = m_SectionEndTime - m_InternalTime;

                if (timeToEnd > k_Epsilon)
                {
                    double advance = Math.Min(m_RemainingDeltaTime, timeToEnd);
                    m_InternalTime += advance;
                    m_RemainingDeltaTime -= advance;
                    timeToEnd = m_SectionEndTime - m_InternalTime;

                    if (m_RemainingDeltaTime <= k_Epsilon)
                        break;

                    if (timeToEnd > k_Epsilon)
                        break;
                }

                var currentSection = m_SectionData[m_CurrentSectionIndex].sectionReference;
                if (currentSection != null && currentSection.playOnce)
                    m_CompletedPlayOnceSections.Add(m_CurrentSectionIndex);

                bool exhaustedByPlayOnce;
                int nextIndex = ResolveNextSectionIndex(m_CurrentSectionIndex, out exhaustedByPlayOnce);
                if (nextIndex >= 0)
                {
                    JumpToSection(nextIndex);
                    jumpCount++;
                }
                else
                {
                    HandlePlaybackEnd(m_CurrentSectionIndex, exhaustedByPlayOnce);
                    return;
                }
            }
        }

        private void JumpToSection(int sectionIndex)
        {
            if (sectionIndex < 0 || sectionIndex >= m_SectionCount)
                return;

            m_CurrentSectionIndex = sectionIndex;
            m_SectionStartTime = m_SectionData[sectionIndex].startTime;
            m_SectionEndTime = m_SectionData[sectionIndex].endTime;
            m_ChainHeadIndex = m_SectionData[sectionIndex].chainHeadIndex;
            m_InternalTime = m_SectionStartTime;
            m_IsJumping = true;
            m_SkipNextPlaybackStartUpdate = true;
            SetDirectorTime(m_InternalTime);
        }

        private int ResolveNextSectionIndex(int currentSectionIndex, out bool exhaustedByPlayOnce)
        {
            exhaustedByPlayOnce = false;

            if (currentSectionIndex < 0 || currentSectionIndex >= m_SectionCount)
                return -1;

            int nextIndex = GetEffectiveNextSectionIndex(currentSectionIndex);
            if (nextIndex < 0 || nextIndex >= m_SectionCount)
                return nextIndex;

            var trace = new HashSet<int>();
            while (nextIndex >= 0 && nextIndex < m_SectionCount)
            {
                if (!trace.Add(nextIndex))
                {
                    exhaustedByPlayOnce = true;
                    return -1;
                }

                var nextSection = m_SectionData[nextIndex].sectionReference;
                if (nextSection == null || !nextSection.playOnce || !m_CompletedPlayOnceSections.Contains(nextIndex))
                    return nextIndex;

                nextIndex = GetEffectiveNextSectionIndex(nextIndex);
            }

            exhaustedByPlayOnce = trace.Count > 0;
            return -1;
        }

        private int GetEffectiveNextSectionIndex(int sectionIndex)
        {
            if (sectionIndex < 0 || sectionIndex >= m_SectionCount)
                return -1;

            int nextIndex = m_SectionData[sectionIndex].nextSectionIndex;
            if (nextIndex >= 0)
                return nextIndex;

            if (Application.isPlaying && m_SectionTrack != null && m_SectionTrack.loopOnRuntime)
            {
                int chainHeadIndex = m_SectionData[sectionIndex].chainHeadIndex;
                if (chainHeadIndex >= 0 && chainHeadIndex < m_SectionCount)
                    return chainHeadIndex;
            }

            return -1;
        }

        private void HandlePlaybackEnd(int currentSectionIndex, bool exhaustedByPlayOnce)
        {
            if (exhaustedByPlayOnce)
            {
                double targetTime = m_HasPlaybackStartTime ? m_PlaybackStartTime : 0.0;
                int playbackStartSectionIndex = FindSectionIndexAtTime(targetTime);
                if (playbackStartSectionIndex >= 0)
                    targetTime = m_SectionData[playbackStartSectionIndex].startTime;

                SetPlaybackPosition(targetTime);
                PauseDirector();
                return;
            }

            if (Application.isPlaying)
                HandleRuntimePlaybackEnd(currentSectionIndex);
            else
                HandleEditorPlaybackEnd();
        }

        private void HandleEditorPlaybackEnd()
        {
            bool shouldLoop = m_SectionTrack != null && m_SectionTrack.loop;
            ReturnToPlaybackStart(shouldLoop, false);
        }

        private void HandleRuntimePlaybackEnd(int currentSectionIndex)
        {

            m_RemainingDeltaTime = 0;
            m_InternalTime = m_SectionEndTime;
            SetDirectorTime(m_SectionEndTime);


            if (m_PlayableDirector != null && m_PlayableDirector.gameObject != null)
                m_PlayableDirector.gameObject.SendMessage(
                    "OnSectionChainEnd", m_SectionEndTime, SendMessageOptions.DontRequireReceiver);

            PauseDirector();

            if (m_PlayableDirector != null)
                m_PlayableDirector.Stop();
        }

        private void ReturnToPlaybackStart(bool continuePlaying, bool useSectionStartWhenLooping)
        {
            double playbackStartTime = m_HasPlaybackStartTime ? m_PlaybackStartTime : 0.0;
            int playbackStartSectionIndex = FindSectionIndexAtTime(playbackStartTime);
            double targetTime = playbackStartTime;

            if (continuePlaying && useSectionStartWhenLooping && playbackStartSectionIndex >= 0)
                targetTime = m_SectionData[playbackStartSectionIndex].startTime;

            SetPlaybackPosition(targetTime);

            if (continuePlaying)
                ResumeDirector();
            else
                PauseDirector();
        }

        private void SetPlaybackPosition(double targetTime)
        {
            m_InternalTime = targetTime;
            m_RemainingDeltaTime = 0;
            m_IsJumping = true;
            m_SkipNextPlaybackStartUpdate = true;
            SetDirectorTime(targetTime);

            int sectionIndex = FindSectionIndexAtTime(targetTime);
            if (sectionIndex >= 0)
            {
                UpdateCurrentSection(sectionIndex);
            }
            else
            {
                m_CurrentSectionIndex = -1;
                m_ChainHeadIndex = -1;
                m_SectionStartTime = targetTime;
                m_SectionEndTime = targetTime;
            }
        }

        private void ResumeDirector()
        {
            if (m_PlayableDirector != null && m_PlayableDirector.state != PlayState.Playing)
                m_PlayableDirector.Play();
        }

        private void PauseDirector()
        {
            if (m_PlayableDirector != null && m_PlayableDirector.state == PlayState.Playing)
                m_PlayableDirector.Pause();
        }

        private void SetDirectorTime(double time)
        {
            if (m_PlayableDirector == null)
                return;

            double clampedTime = Math.Max(0.0, Math.Min(time, m_PlayableDirector.duration));
            m_PlayableDirector.time = clampedTime;
        }

        private int FindSectionIndexAtTime(double time)
        {
            if (m_SectionCount == 0)
                return -1;

            int left = 0;
            int right = m_SectionCount - 1;

            while (left <= right)
            {
                int mid = (left + right) / 2;
                ref SectionData data = ref m_SectionData[mid];

                if (time + k_Epsilon < data.startTime)
                {
                    right = mid - 1;
                }
                else if (time + k_Epsilon >= data.endTime)
                {
                    left = mid + 1;
                }
                else
                {
                    return mid;
                }
            }

            return -1;
        }

        public TimelineSection GetCurrentSection()
        {
            if (m_CurrentSectionIndex >= 0 && m_CurrentSectionIndex < m_SectionCount)
                return m_SectionData[m_CurrentSectionIndex].sectionReference;
            return null;
        }

        public void Refresh()
        {
            PreprocessSections();
        }

        public void RefreshSections()
        {
            PreprocessSections();
        }

        public void AddPendingEvent(string eventName, double triggerTime, object eventData = null)
        {
            if (string.IsNullOrEmpty(eventName))
                return;

            if (m_PendingEvents.Length == 0)
                m_PendingEvents = new PendingEventData[k_MaxPendingEvents];

            if (m_PendingEventCount >= k_MaxPendingEvents)
            {
                Debug.LogWarning("[TimelineSectionSolver] Max pending events reached, dropping event: " + eventName);
                return;
            }

            m_PendingEvents[m_PendingEventCount] = new PendingEventData
            {
                eventName = eventName,
                triggerTime = triggerTime,
                eventData = eventData,
                isFired = false
            };
            m_PendingEventCount++;

            SortPendingEvents();
        }

        public void ClearPendingEvents()
        {
            m_PendingEventCount = 0;
        }

        private void SortPendingEvents()
        {
            for (int i = 1; i < m_PendingEventCount; i++)
            {
                var key = m_PendingEvents[i];
                int j = i - 1;

                while (j >= 0 && m_PendingEvents[j].triggerTime > key.triggerTime)
                {
                    m_PendingEvents[j + 1] = m_PendingEvents[j];
                    j--;
                }
                m_PendingEvents[j + 1] = key;
            }
        }

        private void ProcessPendingEvents(double currentTime)
        {
            for (int i = 0; i < m_PendingEventCount; i++)
            {
                var evt = m_PendingEvents[i];
                if (!evt.isFired && evt.triggerTime <= currentTime + k_Epsilon)
                {
                    FireEvent(evt);
                    evt.isFired = true;
                    m_PendingEvents[i] = evt;
                }
            }
        }

        private void FireEvent(PendingEventData evt)
        {
            if (m_PlayableDirector != null && m_PlayableDirector.gameObject != null)
            {
                m_PlayableDirector.gameObject.SendMessage(
                    evt.eventName,
                    evt.eventData,
                    SendMessageOptions.DontRequireReceiver
                );
            }
        }

        public bool JumpToSectionByName(string sectionName)
        {
            if (string.IsNullOrEmpty(sectionName) || m_SectionCount == 0)
                return false;

            for (int i = 0; i < m_SectionCount; i++)
            {
                var section = m_SectionData[i].sectionReference;
                if (section != null && section.name == sectionName)
                {
                    JumpToSection(i);
                    return true;
                }
            }

            Debug.LogWarning($"[TimelineSectionSolver] Section not found: {sectionName}");
            return false;
        }

        public bool JumpToSectionByReference(TimelineSection section)
        {
            if (section == null || m_SectionCount == 0)
                return false;

            int index = FindSectionIndexByReference(section);
            if (index >= 0)
            {
                JumpToSection(index);
                return true;
            }

            Debug.LogWarning($"[TimelineSectionSolver] Section reference not found: {section.name}");
            return false;
        }

        public int GetPendingEventCount()
        {
            return m_PendingEventCount;
        }

        public static ScriptPlayable<TimelineSectionSolver> Create(PlayableGraph graph, TimelineSectionTrack track)
        {
            var handle = ScriptPlayable<TimelineSectionSolver>.Create(graph);
            handle.SetOutputCount(1);
            handle.SetInputCount(0);
            return handle;
        }
    }
}
