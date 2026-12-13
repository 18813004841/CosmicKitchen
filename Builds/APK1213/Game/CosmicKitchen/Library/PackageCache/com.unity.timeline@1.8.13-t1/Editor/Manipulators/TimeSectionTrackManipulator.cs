using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Timeline;

namespace UnityEditor.Timeline
{
    class TimelineSectionTrackManipulator : Manipulator
    {
        /// <summary>
        /// Handles context click (right-click) events on the TimelineSectionTrack header.
        /// </summary>
        /// <param name="evt">The event data.</param>
        /// <param name="state">The current window state.</param>
        /// <returns>True if the event was handled, false otherwise.</returns>
        protected override bool ContextClick(Event evt, WindowState state)
        {
            if (!IsMouseOverSectionHeader(evt.mousePosition, state))
                return false;

            SelectionManager.SelectOnly(state.editSequence.asset.sectionTrack);
            SequencerContextMenu.ShowTrackContextMenu(evt.mousePosition);
            return true;
        }

        /// <summary>
        /// Handles mouse down events on the TimelineSectionTrack header.
        /// </summary>
        /// <param name="evt">The event data.</param>
        /// <param name="state">The current window state.</param>
        /// <returns>True if the event was handled, false otherwise.</returns>
        protected override bool MouseDown(Event evt, WindowState state)
        {
            if (evt.button != 0 || !IsMouseOverSectionHeader(evt.mousePosition, state))
                return false;



            SelectionManager.SelectOnly(state.editSequence.asset.sectionTrack);
            return true;
        }

        /// <summary>
        /// Checks if the mouse position is over the TimelineSectionTrack header area.
        /// </summary>
        /// <param name="mousePosition">The mouse position.</param>
        /// <param name="state">The current window state.</param>
        /// <returns>True if the mouse is over the section header, false otherwise.</returns>
        static bool IsMouseOverSectionHeader(Vector2 mousePosition, WindowState state)
        {
            if (!state.showSectionHeader)
                return false;

            return state.GetWindow().sectionHeaderRect.Contains(mousePosition)
                || state.GetWindow().sectionContentRect.Contains(mousePosition);
        }
    }
}