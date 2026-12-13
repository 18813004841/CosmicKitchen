using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.Timeline;

namespace UnityEditor.Timeline.Signals
{
    public static class TimelineSectionMenuUtility
    {
        public enum LinkType
        {
            Stop,
            Connect,
            Loop
        }

        public static void ShowChangeNextLinkMenu(TimelineSection section, List<TimelineSection> allSections, Action<TimelineSection> onLinkChanged = null)
        {
            var menu = new GenericMenu();
            TimelineSection localSection = section;
            Action<TimelineSection> localCallback = onLinkChanged;

            LinkType currentType = GetLinkType(section);

            menu.AddItem(new GUIContent("Stop"), currentType == LinkType.Stop, () =>
            {
                SetLink(localSection, null, allSections);
                localCallback?.Invoke(localSection);
            });

            menu.AddItem(new GUIContent("Loop"), currentType == LinkType.Loop, () =>
            {
                SetLink(localSection, localSection, allSections);
                localCallback?.Invoke(localSection);
            });

/*            if (currentType == LinkType.Connect || currentType == LinkType.Loop)
            {
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Break"), false, () =>
                {
                    SetLink(localSection, null, allSections);
                    localCallback?.Invoke(localSection);
                });
            }
*/
            menu.AddSeparator("");

            foreach (var targetSection in allSections)
            {
                if (targetSection == section) continue;

                TimelineSection localTarget = targetSection;
                string name = GetSectionNameSafe(localTarget);
                bool isSelected = section.GetNextSection() == localTarget;
                menu.AddItem(new GUIContent(name), isSelected, () =>
                {
                    SetLink(localSection, localTarget, allSections);
                    localCallback?.Invoke(localSection);
                });
            }

            menu.ShowAsContext();
        }

        private static LinkType GetLinkType(TimelineSection section)
        {
            TimelineSection nextSection = section.GetNextSection();

            if (nextSection == null)
                return LinkType.Stop;
            else if (nextSection == section)
                return LinkType.Loop;
            else
                return LinkType.Connect;
        }

        private static void SetLink(TimelineSection fromSection, TimelineSection toSection, List<TimelineSection> allSections)
        {
            if (fromSection == null) return;

            var oldNextSection = fromSection.GetNextSection();
            Undo.RecordObject(fromSection, "Change Section Link");
            if (oldNextSection != null && oldNextSection != fromSection)
                Undo.RecordObject(oldNextSection, "Change Section Link");
            if (toSection != null && toSection != fromSection && toSection != oldNextSection)
                Undo.RecordObject(toSection, "Change Section Link");

            fromSection.SetNextSection(toSection);
            EditorUtility.SetDirty(fromSection);
            if (oldNextSection != null)
                EditorUtility.SetDirty(oldNextSection);
            if (toSection != null)
                EditorUtility.SetDirty(toSection);

            var track = fromSection.parent as TimelineSectionTrack;
            if (track != null)
            {
                track.MarkDirty();
            }
        }

        private static string GetSectionNameSafe(TimelineSection section)
        {
            if (section == null) return "Null Section";
            return section?.name ?? "Unnamed Section";
        }
    }
}