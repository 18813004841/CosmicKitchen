using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine.UIElements;
using UnityEditor.UIElements;

namespace UnityEditor.Timeline.Signals
{
    public class SectionCapsule : VisualElement
    {
        public TimelineSection Section { get; private set; }
        public bool IsCurrent { get; private set; }
        public bool IsSelfReference { get; private set; }

        public const float k_CapsuleHeight = 30f;

        public SectionCapsule(TimelineSection section, bool isCurrent, bool isSelfReference = false)
        {
            Section = section;
            IsCurrent = isCurrent;
            IsSelfReference = isSelfReference;

            style.width = new Length(100, LengthUnit.Percent);
            style.height = k_CapsuleHeight;
            style.backgroundColor = isCurrent || isSelfReference
                ? new Color(0.3f, 0.6f, 0.9f, 1.0f)
                : new Color(0.5f, 0.5f, 0.5f, 1.0f);
            style.borderTopLeftRadius = k_CapsuleHeight / 2;
            style.borderTopRightRadius = k_CapsuleHeight / 2;
            style.borderBottomLeftRadius = k_CapsuleHeight / 2;
            style.borderBottomRightRadius = k_CapsuleHeight / 2;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.flexShrink = 0;

            string displayName = section.name ?? "Unnamed";
            if (isSelfReference)
            {
                displayName += "\n(self)";
            }

            var label = new Label(displayName);
            label.style.color = Color.white;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.fontSize = 10;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(label);

            pickingMode = PickingMode.Position;
        }
    }

    [CustomEditor(typeof(TimelineSection), true)]
    [CanEditMultipleObjects]
    class TimelineSectionInspector : MarkerInspector
    {
        private TimelineSection targetSection;
        private TimelineSectionTrack targetSectionTrack;
        private List<TimelineSection> allSections;
        private VisualElement m_Root;
        private VisualElement m_ConnectionPreview;
        private bool m_RefreshScheduled;
        private FloatField m_TimeField;
        private FloatField m_DurationField;

        private void OnEnable()
        {
            RefreshTargetData();
            EditorApplication.update += OnEditorUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            if (m_Root == null)
                return;

            RefreshTargetData();
            if (targetSection == null)
                return;

            RefreshUI();
            RefreshSectionsBehaviour();
            TimelineEditor.Refresh(RefreshReason.ContentsModified);
        }

        private void RefreshTargetData()
        {
            targetSection = (TimelineSection)target;
            var trackAsset = targetSection?.parent as TimelineSectionTrack;

            if (trackAsset != null)
            {
                targetSectionTrack = trackAsset;
                allSections = targetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
            }
            else
            {
                targetSectionTrack = null;
                allSections = new List<TimelineSection>();
            }
        }

        private void ScheduleRefreshConnectionPreview()
        {
            if (m_RefreshScheduled)
                return;
            m_RefreshScheduled = true;
            EditorApplication.delayCall += () =>
            {
                m_RefreshScheduled = false;
                if (m_ConnectionPreview == null || targetSection == null)
                    return;
                RefreshTargetData();
                int index = m_Root.IndexOf(m_ConnectionPreview);
                if (index >= 0)
                {
                    m_Root.RemoveAt(index);
                    m_ConnectionPreview = null;
                    DrawSectionConnectionPreview();
                    m_Root.Insert(index, m_ConnectionPreview);
                }
            };
        }

        public override VisualElement CreateInspectorGUI()
        {
            m_Root = new VisualElement();
            m_Root.style.paddingTop = 5;
            m_Root.style.paddingBottom = 5;
            m_Root.style.paddingLeft = 5;
            m_Root.style.paddingRight = 5;

            DrawSectionHeader();
            DrawSectionConnectionPreview();

            return m_Root;
        }

        private void RefreshUI()
        {
            RefreshTargetData();

            m_Root.Clear();
            DrawSectionHeader();
            DrawSectionConnectionPreview();
        }

        void DrawSectionHeader()
        {
            var headerBox = new VisualElement();
            headerBox.style.backgroundColor = new Color(0.2f, 0.2f, 0.2f, 0.3f);
            headerBox.style.borderTopLeftRadius = 4;
            headerBox.style.borderTopRightRadius = 4;
            headerBox.style.borderBottomLeftRadius = 4;
            headerBox.style.borderBottomRightRadius = 4;
            headerBox.style.paddingTop = 8;
            headerBox.style.paddingBottom = 8;
            headerBox.style.paddingLeft = 8;
            headerBox.style.paddingRight = 8;
            headerBox.style.marginBottom = 5;

            var timeRow = new VisualElement();
            timeRow.style.flexDirection = FlexDirection.Row;
            timeRow.style.alignItems = Align.Center;
            timeRow.style.marginTop = 5;

            var timeLabel = new Label("Time:");
            timeLabel.style.minWidth = 60;
            timeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            timeRow.Add(timeLabel);

            m_TimeField = new FloatField();
            m_TimeField.isDelayed = true;
            m_TimeField.style.flexGrow = 1;
            m_TimeField.value = (float)targetSection.time;
            m_TimeField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue >= 0)
                {
                    Undo.RecordObject(targetSection, "Change Section Time");
                    targetSection.time = evt.newValue;
                    EditorUtility.SetDirty(targetSection);
                    RefreshDurationField();
                    RefreshSectionsBehaviour();
                    ScheduleRefreshConnectionPreview();
                }
            });
            timeRow.Add(m_TimeField);
            headerBox.Add(timeRow);

            var durationRow = new VisualElement();
            durationRow.style.flexDirection = FlexDirection.Row;
            durationRow.style.alignItems = Align.Center;
            durationRow.style.marginTop = 5;

            var durationLabel = new Label("Duration:");
            durationLabel.style.minWidth = 60;
            durationLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            durationRow.Add(durationLabel);

            m_DurationField = new FloatField();
            m_DurationField.isDelayed = true;
            m_DurationField.style.flexGrow = 1;
            m_DurationField.value = (float)targetSection.duration;
            m_DurationField.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue > 0)
                {
                    Undo.RecordObject(targetSection, "Change Section Duration");
                    targetSection.duration = evt.newValue;
                    EditorUtility.SetDirty(targetSection);
                    RefreshTimeField();
                    RefreshSectionsBehaviour();
                    ScheduleRefreshConnectionPreview();
                }
            });
            durationRow.Add(m_DurationField);
            headerBox.Add(durationRow);

            var playOnceRow = new VisualElement();
            playOnceRow.style.flexDirection = FlexDirection.Row;
            playOnceRow.style.alignItems = Align.Center;
            playOnceRow.style.marginTop = 5;

            var playOnceToggle = new Toggle("Play Once");
            playOnceToggle.value = targetSection.playOnce;
            playOnceToggle.style.flexGrow = 0;
            playOnceToggle.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(targetSection, "Change Play Once");
                targetSection.playOnce = evt.newValue;
                EditorUtility.SetDirty(targetSection);
            });
            playOnceRow.Add(playOnceToggle);
            headerBox.Add(playOnceRow);

            if (targetSection.playOnce)
            {
                var playOnceHelp = new HelpBox("Play Once only applies during runtime playback. Its state resets only when playback starts again or when the timeline time is manually changed.", HelpBoxMessageType.Info);
                playOnceHelp.style.marginTop = 6;
                headerBox.Add(playOnceHelp);
            }

            m_Root.Add(headerBox);
        }

        private void RefreshTimeField()
        {
            if (m_TimeField != null && targetSection != null)
                m_TimeField.value = (float)targetSection.time;
        }

        private void RefreshDurationField()
        {
            if (m_DurationField != null && targetSection != null)
                m_DurationField.value = (float)targetSection.duration;
        }

        private void RefreshSectionsBehaviour()
        {
            if (targetSection == null) return;
            var track = targetSection.parent as TimelineSectionTrack;
            if (track == null) return;
            var timelineAsset = track.timelineAsset;
            if (timelineAsset == null) return;

            var directors = UnityEngine.Object.FindObjectsOfType<PlayableDirector>();
            foreach (var director in directors)
            {
                if (director.playableAsset == timelineAsset)
                {
                    director.RefreshSections();
                    break;
                }
            }
        }

        private void OnEditorUpdate()
        {
            if (targetSection == null || m_TimeField == null || m_DurationField == null)
                return;

            float currentTime = (float)targetSection.time;
            float currentDuration = (float)targetSection.duration;

            if (!Mathf.Approximately(m_TimeField.value, currentTime))
                m_TimeField.value = currentTime;
            if (!Mathf.Approximately(m_DurationField.value, currentDuration))
                m_DurationField.value = currentDuration;
        }

        void DrawSectionConnectionPreview()
        {
            var chainContainer = new VisualElement();
            chainContainer.name = "chain-container";
            chainContainer.style.backgroundColor = new Color(0.15f, 0.15f, 0.15f, 0.8f);
            chainContainer.style.borderTopLeftRadius = 6;
            chainContainer.style.borderTopRightRadius = 6;
            chainContainer.style.borderBottomLeftRadius = 6;
            chainContainer.style.borderBottomRightRadius = 6;
            chainContainer.style.paddingTop = 10;
            chainContainer.style.paddingBottom = 10;
            chainContainer.style.paddingLeft = 10;
            chainContainer.style.paddingRight = 10;
            chainContainer.style.marginTop = 5;

            var chainTitle = new Label("Section Connection Preview");
            chainTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            chainTitle.style.fontSize = 12;
            chainTitle.style.marginBottom = 8;
            chainContainer.Add(chainTitle);

            var prevSections = targetSection.GetPrevSections().Where(s => s != null).ToList();
            var nextSection = targetSection.GetNextSection();

            var prevRegularSections = prevSections.Where(s => s != targetSection).ToList();
            var hasSelfReference = prevSections.Any(s => s == targetSection);
            var hasNextSelfReference = nextSection == targetSection;

            var mainContainer = new VisualElement();
            mainContainer.style.flexDirection = FlexDirection.Row;
            mainContainer.style.alignItems = Align.Center;
            mainContainer.style.justifyContent = Justify.SpaceBetween;

            var maxPrevCount = Math.Min(prevRegularSections.Count, 3);
            float totalHeight = SectionCapsule.k_CapsuleHeight + 40;
            if (maxPrevCount > 1)
            {
                totalHeight = SectionCapsule.k_CapsuleHeight * maxPrevCount + 40;
            }
            if (hasSelfReference)
            {
                totalHeight += SectionCapsule.k_CapsuleHeight + 10;
            }
            mainContainer.style.height = totalHeight;

            bool hasPrev = prevRegularSections.Count > 0 || hasSelfReference;

            var prevColumn = CreatePrevColumn(prevRegularSections, hasSelfReference);
            var prevToCurrentArrow = CreateArrow(true, !hasPrev, false);
            var currentColumn = CreateCurrentColumn();
            var currentToNextArrow = CreateArrow(true, false, true);
            var nextColumn = CreateNextColumn(nextSection, hasNextSelfReference);

            mainContainer.Add(prevColumn);
            mainContainer.Add(prevToCurrentArrow);
            mainContainer.Add(currentColumn);
            mainContainer.Add(currentToNextArrow);
            mainContainer.Add(nextColumn);

            chainContainer.Add(mainContainer);

            m_ConnectionPreview = chainContainer;
            m_Root.Add(chainContainer);
        }

        VisualElement CreatePrevColumn(List<TimelineSection> prevSections, bool hasSelfReference)
        {
            var column = new VisualElement();
            column.style.width = new Length(28, LengthUnit.Percent);
            column.style.alignItems = Align.Center;
            column.style.justifyContent = Justify.Center;
            column.style.flexDirection = FlexDirection.Column;

            if (prevSections.Count > 0 || hasSelfReference)
            {
                var sectionsToShow = prevSections.Take(3).ToList();
                for (int i = 0; i < sectionsToShow.Count; i++)
                {
                    var prevSection = sectionsToShow[i];
                    var row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    row.style.justifyContent = Justify.Center;
                    row.style.height = SectionCapsule.k_CapsuleHeight;
                    row.style.marginTop = 2;
                    row.style.marginBottom = 2;
                    row.style.width = new Length(100, LengthUnit.Percent);

                    var capsule = new SectionCapsule(prevSection, false);
                    TimelineSection capturedSection = prevSection;
                    capsule.RegisterCallback<ClickEvent>(evt =>
                    {
                        JumpToSection(capturedSection);
                    });
                    row.Add(capsule);

                    column.Add(row);
                }

                if (prevSections.Count > 3)
                {
                    var moreLabel = new Label($"+{prevSections.Count - 3} more");
                    moreLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
                    moreLabel.style.fontSize = 9;
                    moreLabel.style.marginTop = 4;
                    column.Add(moreLabel);
                }
            }
            else
            {
                var noneRow = new VisualElement();
                noneRow.style.height = SectionCapsule.k_CapsuleHeight;
                noneRow.style.justifyContent = Justify.Center;
                noneRow.style.alignItems = Align.Center;

                var noneLabel = new Label("none");
                noneLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                noneLabel.style.fontSize = 10;
                noneRow.Add(noneLabel);

                column.Add(noneRow);
            }

            if (hasSelfReference)
            {
                var selfRow = new VisualElement();
                selfRow.style.flexDirection = FlexDirection.Row;
                selfRow.style.alignItems = Align.Center;
                selfRow.style.justifyContent = Justify.Center;
                selfRow.style.height = SectionCapsule.k_CapsuleHeight;
                selfRow.style.marginTop = 4;
                selfRow.style.marginBottom = 2;
                selfRow.style.width = new Length(100, LengthUnit.Percent);

                var selfCapsule = new SectionCapsule(targetSection, false, true);
                selfCapsule.RegisterCallback<ClickEvent>(evt =>
                {
                    JumpToSection(targetSection);
                });
                selfRow.Add(selfCapsule);

                column.Add(selfRow);
            }

            return column;
        }

        VisualElement CreateCurrentColumn()
        {
            var column = new VisualElement();
            column.style.width = new Length(28, LengthUnit.Percent);
            column.style.alignItems = Align.Center;
            column.style.justifyContent = Justify.Center;

            var row = new VisualElement();
            row.style.height = SectionCapsule.k_CapsuleHeight;
            row.style.width = new Length(100, LengthUnit.Percent);

            var capsule = new SectionCapsule(targetSection, true);
            capsule.RegisterCallback<ClickEvent>(evt =>
            {
                JumpToSection(targetSection);
            });
            row.Add(capsule);

            column.Add(row);

            return column;
        }

        VisualElement CreateNextColumn(TimelineSection nextSection, bool hasSelfReference)
        {
            var column = new VisualElement();
            column.style.width = new Length(28, LengthUnit.Percent);
            column.style.alignItems = Align.Center;
            column.style.justifyContent = Justify.Center;

            if (nextSection != null)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.Center;
                row.style.height = SectionCapsule.k_CapsuleHeight;
                row.style.marginTop = 2;
                row.style.marginBottom = 2;
                row.style.width = new Length(100, LengthUnit.Percent);

                var capsule = new SectionCapsule(nextSection, false, hasSelfReference);
                TimelineSection capturedSection = nextSection;
                capsule.RegisterCallback<ClickEvent>(evt =>
                {
                    JumpToSection(capturedSection);
                });
                row.Add(capsule);

                column.Add(row);
            }
            else
            {
                var noneRow = new VisualElement();
                noneRow.style.height = SectionCapsule.k_CapsuleHeight;
                noneRow.style.justifyContent = Justify.Center;
                noneRow.style.alignItems = Align.Center;

                var noneLabel = new Label("none");
                noneLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                noneLabel.style.fontSize = 10;
                noneRow.Add(noneLabel);

                column.Add(noneRow);
            }

            return column;
        }

        VisualElement CreateArrow(bool showArrow = true, bool isGray = false, bool isNextArrow = false)
        {
            VisualElement arrowContainer;

            if (isNextArrow)
            {
                arrowContainer = new Button();
                var buttonContainer = (Button)arrowContainer;
                buttonContainer.clicked += () =>
                {
                    ShowChangeNextLinkMenu();
                };
            }
            else
            {
                arrowContainer = new VisualElement();
                arrowContainer.pickingMode = PickingMode.Ignore;
            }

            arrowContainer.style.width = new Length(8, LengthUnit.Percent);
            arrowContainer.style.height = SectionCapsule.k_CapsuleHeight;
            arrowContainer.style.alignItems = Align.Center;
            arrowContainer.style.justifyContent = Justify.Center;

            if (arrowContainer is Button)
            {
                var btn = arrowContainer as Button;
                btn.style.backgroundColor = new Color(0, 0, 0, 0);
                btn.style.borderTopLeftRadius = 0;
                btn.style.borderTopRightRadius = 0;
                btn.style.borderBottomLeftRadius = 0;
                btn.style.borderBottomRightRadius = 0;
            }

            if (showArrow)
            {
                var arrowImage = new Image();
                arrowImage.image = EditorGUIUtility.IconContent("UpArrow").image;
                arrowImage.style.width = 42f;
                arrowImage.style.height = 42f;
                arrowImage.style.rotate = new Rotate(90f);
                arrowImage.pickingMode = PickingMode.Ignore;

                if (isGray)
                {
                    arrowImage.tintColor = new Color(0.3f, 0.3f, 0.3f);
                }
                else if (isNextArrow)
                {
                    arrowImage.tintColor = new Color(0.1f, 0.3f, 0.6f);
                }

                arrowContainer.Add(arrowImage);
            }

            return arrowContainer;
        }

        void ShowChangeNextLinkMenu()
        {
            TimelineSectionMenuUtility.ShowChangeNextLinkMenu(targetSection, allSections, section =>
            {
                RefreshTargetData();
                RefreshUI();
                RefreshSectionsBehaviour();
                TimelineEditor.Refresh(RefreshReason.ContentsModified);
            });
        }

        void JumpToSection(TimelineSection section)
        {
            if (section == null)
                return;

            Selection.activeObject = section;

            var timelineWindow = TimelineWindow.instance;
            if (timelineWindow != null)
            {
                timelineWindow.state.editSequence.time = section.time;
                timelineWindow.Repaint();
            }
        }
    }
}
