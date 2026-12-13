using UnityEngine.Playables;
using System.Collections.Generic;
namespace UnityEngine.Timeline
{
    public static class TimelineSectionUtility
    {

        public static ScriptPlayable<TimelineSectionSolver> GetSectionPlayable(this PlayableDirector playableDirector)
        {
            return (ScriptPlayable<TimelineSectionSolver>)FindFirstPlayable<TimelineSectionSolver>(playableDirector.playableGraph);
        }
        public static void SetTimeBySectionName(this PlayableDirector playableDirector, string name)
        {
            var sectionPlayable = GetSectionPlayable(playableDirector);
            if (sectionPlayable.IsNull())
            {
                return;
            }
            var instance = sectionPlayable.GetBehaviour();
            if (instance == null)
            {
                return;
            }
            instance.JumpToSectionByName(name);

        }
        public static Playable FindFirstPlayable<T>(PlayableGraph graph)
        {
            if (!graph.IsValid())
            {
                Debug.LogWarning("PlayableGraph is not valid");
                return Playable.Null;
            }

            for (int i = 0; i < graph.GetRootPlayableCount(); i++)
            {
                var rootPlayable = graph.GetRootPlayable(i);
                if (!rootPlayable.IsValid())
                    continue;


                if (IsPlayableType<T>(rootPlayable))
                {
                    return rootPlayable;
                }


                var result = FindFirstPlayableInSubtree<T>(rootPlayable);
                if (result.IsValid())
                {
                    return result;
                }
            }

            return Playable.Null;
        }

        public static List<Playable> FindAllPlayables<T>(PlayableGraph graph) where T : struct, IPlayable
        {
            var result = new List<Playable>();

            if (!graph.IsValid())
            {
                Debug.LogWarning("PlayableGraph is not valid");
                return result;
            }

 
            for (int i = 0; i < graph.GetRootPlayableCount(); i++)
            {
                var rootPlayable = graph.GetRootPlayable(i);
                if (!rootPlayable.IsValid())
                    continue;

    
                if (IsPlayableType<T>(rootPlayable))
                {
                    result.Add(rootPlayable);
                }


                FindAllPlayablesInSubtree<T>(rootPlayable, result);
            }

            return result;
        }

        private static Playable FindFirstPlayableInSubtree<T>(Playable playable)
        {
            if (!playable.IsValid())
                return Playable.Null;

            int inputCount = playable.GetInputCount();
            for (int i = 0; i < inputCount; i++)
            {
                var inputPlayable = playable.GetInput(i);
                if (!inputPlayable.IsValid())
                    continue;


                if (IsPlayableType<T>(inputPlayable))
                {
                    return inputPlayable;
                }

                var result = FindFirstPlayableInSubtree<T>(inputPlayable);
                if (result.IsValid())
                {
                    return result;
                }
            }

            return Playable.Null;
        }

        private static void FindAllPlayablesInSubtree<T>(Playable playable, List<Playable> result)
        {
            if (!playable.IsValid())
                return;

            int inputCount = playable.GetInputCount();
            for (int i = 0; i < inputCount; i++)
            {
                var inputPlayable = playable.GetInput(i);
                if (!inputPlayable.IsValid())
                    continue;

                if (IsPlayableType<T>(inputPlayable))
                {
                    result.Add(inputPlayable);
                }

                FindAllPlayablesInSubtree<T>(inputPlayable, result);
            }
        }

        private static bool IsPlayableType<T>(Playable playable)
        {
            var playableType = playable.GetPlayableType();
            return playable.GetPlayableType() == typeof(T);
        }

        public static void JumpToSectionByName(this PlayableDirector director, string sectionName)
        {
            if (director == null) return;

            var playableGraph = director.playableGraph;
            var sectionPlayable = GetSectionPlayable(director);

            if (sectionPlayable.IsNull()) return;

            var instance = sectionPlayable.GetBehaviour();
            if (instance != null)
            {
                instance.JumpToSectionByName(sectionName);
            }
        }

        public static void AddSectionEvent(this PlayableDirector director, string eventName, double triggerTime, object eventData = null)
        {
            if (director == null) return;

            var playableGraph = director.playableGraph;
            var sectionPlayable = GetSectionPlayable(director);

            if (sectionPlayable.IsNull()) return;

            var instance = sectionPlayable.GetBehaviour();
            if (instance != null)
            {
                instance.AddPendingEvent(eventName, triggerTime, eventData);
            }
        }

        public static TimelineSection GetCurrentSection(this PlayableDirector director)
        {
            if (director == null) return null;

            var playableGraph = director.playableGraph;
            var sectionPlayable = GetSectionPlayable(director);

            if (sectionPlayable.IsNull()) return null;

            var instance = sectionPlayable.GetBehaviour();
            return instance?.GetCurrentSection();
        }

        public static void RefreshSections(this PlayableDirector director)
        {
            if (director == null) return;

            var sectionPlayable = GetSectionPlayable(director);
            if (sectionPlayable.IsNull()) return;

            var instance = sectionPlayable.GetBehaviour();
            instance?.RefreshSections();
        }
    }
}
