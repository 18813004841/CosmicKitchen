using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace UnityEditor.Timeline
{
    static class MarkerModifier
    {
        public static void DeleteMarker(IMarker marker)
        {
            var trackAsset = marker.parent;
            if (trackAsset != null)
            {
                if (marker is TimelineSection deletedSection && trackAsset is TimelineSectionTrack sectionTrack)
                {
                    DeleteTimelineSectionWithLinks(sectionTrack, deletedSection);
                    return;
                }

                SelectionManager.Remove(marker);
                trackAsset.DeleteMarker(marker);
            }
        }

        static void DeleteTimelineSectionWithLinks(TimelineSectionTrack sectionTrack, TimelineSection deletedSection)
        {
            if (sectionTrack == null || deletedSection == null)
                return;

            var deletedNextSection = deletedSection.GetNextSection();
            var affectedSections = sectionTrack.GetTimelineSections()
                .Where(section => section != null && (section == deletedSection || section.GetNextSection() == deletedSection || (deletedNextSection != null && deletedNextSection == section)))
                .Distinct()
                .ToList();

            foreach (var section in affectedSections)
            {
                Undo.RecordObject(section, L10n.Tr("Delete Marker"));
            }

            foreach (var section in sectionTrack.GetTimelineSections().Where(section => section != null && section != deletedSection))
            {
                if (section.GetNextSection() == deletedSection)
                {
                    section.SetNextSection(null);
                    EditorUtility.SetDirty(section);
                }
            }

            if (deletedNextSection != null)
                Undo.RecordObject(deletedNextSection, L10n.Tr("Delete Marker"));

            deletedSection.SetNextSection(null);
            deletedSection.ClearPrevSections();
            EditorUtility.SetDirty(deletedSection);
            if (deletedNextSection != null)
                EditorUtility.SetDirty(deletedNextSection);

            SelectionManager.Remove(deletedSection);
            sectionTrack.DeleteMarker(deletedSection);
        }

        public static IEnumerable<IMarker> CloneMarkersToParent(IEnumerable<IMarker> markers, TrackAsset parent)
        {
            if (!markers.Any()) return Enumerable.Empty<IMarker>();
            var clonedMarkers = new List<IMarker>();
            foreach (var marker in markers)
                clonedMarkers.Add(CloneMarkerToParent(marker, parent));
            return clonedMarkers;
        }

        public static IMarker CloneMarkerToParent(IMarker marker, TrackAsset parent)
        {
            var markerObject = marker as ScriptableObject;
            if (markerObject == null) return null;

            var newMarkerObject = Object.Instantiate(markerObject);
            AddMarkerToParent(newMarkerObject, parent);

            newMarkerObject.name = markerObject.name;

            if (newMarkerObject is TimelineSection newSection)
            {
                newSection.ClearLinksForDuplicate();
                newSection.EnsureNameUniqueness();
            }

            try
            {
                CustomTimelineEditorCache.GetMarkerEditor((IMarker)newMarkerObject).OnCreate((IMarker)newMarkerObject, marker);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }


            return (IMarker)newMarkerObject;
        }

        static void AddMarkerToParent(ScriptableObject marker, TrackAsset parent)
        {
            TimelineCreateUtilities.SaveAssetIntoObject(marker, parent);
            TimelineUndo.RegisterCreatedObjectUndo(marker, L10n.Tr("Duplicate Marker"));
            UndoExtensions.RegisterTrack(parent, L10n.Tr("Duplicate Marker"));

            if (parent != null)
            {
                parent.AddMarker(marker);
                ((IMarker)marker).Initialize(parent);
            }
        }
    }
}
