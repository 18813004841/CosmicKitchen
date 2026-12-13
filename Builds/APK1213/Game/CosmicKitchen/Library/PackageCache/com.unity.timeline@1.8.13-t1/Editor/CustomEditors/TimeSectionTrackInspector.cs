using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEditor.Timeline.Signals;

namespace UnityEditor.Timeline
{
    [CustomEditor(typeof(TimelineSectionTrack)), CanEditMultipleObjects]
    class TimelineSectionTrackInspector : TrackAssetInspector
    {
        private static class Styles
        {
            public static readonly GUIContent StopIcon = EditorGUIUtility.IconContent("PreMatQuad");
            public static readonly GUIContent ConnectIcon = EditorGUIUtility.IconContent("Profiler.LastFrame");
            public static readonly GUIContent LoopIcon = EditorGUIUtility.IconContent("Refresh");
            public static readonly GUIContent AddSectionIcon = EditorGUIUtility.IconContent("d_Toolbar Plus");
        }

        private TimelineSectionTrack m_TargetSectionTrack;
        private List<TimelineSection> m_TimelineSections;
        private VisualElement m_Root;

        private enum LinkType
        {
            Stop,
            Connect,
            Loop
        }

        private class ChainDisplayNode
        {
            public TimelineSection Section;
            public bool IsSharedTerminal;
        }

        public override void OnEnable()
        {
            base.OnEnable();
            m_TargetSectionTrack = target as TimelineSectionTrack;
            if (m_TargetSectionTrack != null)
            {
                m_TimelineSections = m_TargetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
            }
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            if (m_Root == null)
                return;

            if (m_TargetSectionTrack != null)
            {
                m_TimelineSections = m_TargetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
            }
            UpdateTimelineSectionUI();
            RefreshSectionsBehaviour();
            TimelineEditor.Refresh(RefreshReason.ContentsModified);
        }

        public override VisualElement CreateInspectorGUI()
        {
            m_Root = new VisualElement();
            UpdateTimelineSectionUI();
            return m_Root;
        }

        private void UpdateTimelineSectionUI()
        {
            m_Root.Clear();

            if (m_TargetSectionTrack == null || m_TimelineSections == null || m_TimelineSections.Count == 0)
            {
                var emptyLabel = new Label("No Timeline Sections found on this track");
                emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                emptyLabel.style.marginTop = 10;
                emptyLabel.style.marginBottom = 10;
                m_Root.Add(emptyLabel);

                var addButton = new Button(AddNewSection)
                {
                    text = "Add Timeline Section",
                    style = { width = 200 }
                };
                addButton.style.marginTop = 5;
                m_Root.Add(addButton);
                return;
            }

            var settingsTitleLabel = new Label("Section Track Setting");
            settingsTitleLabel.style.fontSize = 14;
            settingsTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            settingsTitleLabel.style.marginBottom = 6;
            m_Root.Add(settingsTitleLabel);

            var settingsContainer = new VisualElement();
            settingsContainer.style.flexDirection = FlexDirection.Row;
            settingsContainer.style.alignItems = Align.Center;
            settingsContainer.style.marginBottom = 10;

            var loopToggle = new Toggle("Loop On Editor")
            {
                value = m_TargetSectionTrack.loop
            };
            loopToggle.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(m_TargetSectionTrack, "Change Section Track Loop");
                m_TargetSectionTrack.loop = evt.newValue;
                EditorUtility.SetDirty(m_TargetSectionTrack);
                RefreshSectionsBehaviour();
            });
            settingsContainer.Add(loopToggle);

            var loopOnRuntimeToggle = new Toggle("Loop On Runtime")
            {
                value = m_TargetSectionTrack.loopOnRuntime
            };
            loopOnRuntimeToggle.RegisterValueChangedCallback(evt =>
            {
                Undo.RecordObject(m_TargetSectionTrack, "Change Section Track Runtime Loop");
                m_TargetSectionTrack.loopOnRuntime = evt.newValue;
                EditorUtility.SetDirty(m_TargetSectionTrack);
                RefreshSectionsBehaviour();
            });
            settingsContainer.Add(loopOnRuntimeToggle);

            m_Root.Add(settingsContainer);

            var separator = new VisualElement();
            separator.style.height = 1;
            separator.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            separator.style.marginTop = 2;
            separator.style.marginBottom = 10;
            m_Root.Add(separator);

            var chainsHeaderContainer = new VisualElement();
            chainsHeaderContainer.style.flexDirection = FlexDirection.Row;
            chainsHeaderContainer.style.justifyContent = Justify.SpaceBetween;
            chainsHeaderContainer.style.alignItems = Align.Center;
            chainsHeaderContainer.style.marginBottom = 10;

            var chainsTitleLabel = new Label("Section Chains");
            chainsTitleLabel.style.fontSize = 14;
            chainsTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            chainsHeaderContainer.Add(chainsTitleLabel);

            var addButton1 = new Button(AddNewSection)
            {
                text = "+ Add Section"
            };
            addButton1.style.width = 120;
            chainsHeaderContainer.Add(addButton1);

            m_Root.Add(chainsHeaderContainer);

            var chains = BuildChains();
            foreach (var chain in chains)
            {
                var rowContainer = new VisualElement();
                rowContainer.style.flexDirection = FlexDirection.Row;
                rowContainer.style.alignItems = Align.Center;
                rowContainer.style.flexWrap = Wrap.Wrap;
                rowContainer.style.marginBottom = 4f;

                for (int i = 0; i < chain.Count; i++)
                {
                    var chainNode = chain[i];
                    TimelineSection section = chainNode.Section;

                    var sectionBtn = new Button(() => JumpToSection(section))
                    {
                        text = section.name ?? "Unnamed Section",
                        style = { minWidth = 60f, height = 18f, marginLeft = 2f, marginRight = 2f, fontSize = 10 }
                    };

                    if (chainNode.IsSharedTerminal)
                    {
                        sectionBtn.style.borderLeftWidth = 2f;
                        sectionBtn.style.borderRightWidth = 2f;
                        sectionBtn.style.borderTopWidth = 2f;
                        sectionBtn.style.borderBottomWidth = 2f;
                        sectionBtn.style.borderLeftColor = new Color(0.5f, 0.5f, 0.5f);
                        sectionBtn.style.borderRightColor = new Color(0.5f, 0.5f, 0.5f);
                        sectionBtn.style.borderTopColor = new Color(0.5f, 0.5f, 0.5f);
                        sectionBtn.style.borderBottomColor = new Color(0.5f, 0.5f, 0.5f);
                        sectionBtn.style.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
                    }

                    sectionBtn.RegisterCallback<ContextClickEvent>(evt =>
                    {
                        ShowSectionContextMenu(section);
                        evt.StopPropagation();
                    });

                    rowContainer.Add(sectionBtn);

                    if (chainNode.IsSharedTerminal)
                        break;

                    var linkType = GetLinkType(section);
                    TimelineSection localSection = section;
                    LinkType localLinkType = linkType;

                    if (linkType == LinkType.Loop)
                    {
                        var loopBtn = new Button(() => ShowLinkMenu(localSection, localLinkType))
                        {
                            style = { width = 16f, height = 16f, marginLeft = 2f, fontSize = 10 }
                        };
                        loopBtn.style.backgroundImage = new StyleBackground(Styles.LoopIcon.image as Texture2D);
                        rowContainer.Add(loopBtn);
                        break;
                    }
                    else if (linkType == LinkType.Connect)
                    {
                        if (i < chain.Count - 1)
                        {
                            var connectBtn = new Button(() => ShowLinkMenu(localSection, localLinkType))
                            {
                                style = { width = 16f, height = 16f, marginLeft = 2f, marginRight = 2f, fontSize = 10 }
                            };
                            connectBtn.style.backgroundImage = new StyleBackground(Styles.ConnectIcon.image as Texture2D);
                            rowContainer.Add(connectBtn);
                        }
                        else
                        {
                            TimelineSection nextSection = localSection.GetNextSection();

                            var loopBtn = new Button(() => ShowLinkMenu(localSection, localLinkType))
                            {
                                style = { width = 16f, height = 16f, marginLeft = 2f, fontSize = 10 }
                            };
                            loopBtn.style.backgroundImage = new StyleBackground(Styles.LoopIcon.image as Texture2D);
                            rowContainer.Add(loopBtn);

                            if (nextSection != null && nextSection != localSection)
                            {
                                var nextBtn = new Button(() => JumpToSection(nextSection))
                                {
                                    text = nextSection.name ?? "Unnamed Section",
                                    style = {
                                        minWidth = 60f,
                                        height = 18f,
                                        marginLeft = 2f,
                                        marginRight = 2f,
                                        fontSize = 10,
                                        borderLeftWidth = 2f,
                                        borderRightWidth = 2f,
                                        borderTopWidth = 2f,
                                        borderBottomWidth = 2f,
                                        borderLeftColor = new Color(0.5f, 0.5f, 0.5f),
                                        borderRightColor = new Color(0.5f, 0.5f, 0.5f),
                                        borderTopColor = new Color(0.5f, 0.5f, 0.5f),
                                        borderBottomColor = new Color(0.5f, 0.5f, 0.5f)
                                    }
                                };
                                nextBtn.style.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
                                rowContainer.Add(nextBtn);
                            }
                        }
                    }
                    else
                    {
                        var stopBtn = new Button(() => ShowLinkMenu(localSection, localLinkType))
                        {
                            style = { width = 16f, height = 16f, marginLeft = 2f, fontSize = 10 }
                        };
                        stopBtn.style.backgroundImage = new StyleBackground(Styles.StopIcon.image as Texture2D);
                        rowContainer.Add(stopBtn);
                    }
                }

                m_Root.Add(rowContainer);
            }

            var infoContainer = new VisualElement();
            infoContainer.style.marginTop = 15;
            infoContainer.style.borderTopWidth = 1;
            infoContainer.style.borderTopColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            infoContainer.style.paddingTop = 10;

            var totalDurationLabel = new Label($"Total Duration: {FormatTime(m_TargetSectionTrack.GetTotalDuration())}");
            totalDurationLabel.style.fontSize = 12;
            infoContainer.Add(totalDurationLabel);

            var sectionCountLabel = new Label($"Section Count: {m_TimelineSections.Count}");
            sectionCountLabel.style.fontSize = 12;
            infoContainer.Add(sectionCountLabel);

            m_Root.Add(infoContainer);
        }

        private List<List<ChainDisplayNode>> BuildChains()
        {
            var chains = new List<List<ChainDisplayNode>>();
            var chainOwners = new Dictionary<TimelineSection, int>();
            var coveredSections = new HashSet<TimelineSection>();

            List<TimelineSection> headSections = m_TimelineSections
                .Where(section => section != null && !section.GetPrevSections().Any(prev => prev != null && prev != section))
                .ToList();

            foreach (var head in headSections)
            {
                var chain = BuildChainFromSection(head, chains.Count, chainOwners);
                if (chain.Count == 0)
                    continue;

                chains.Add(chain);
                foreach (var node in chain.Where(node => !node.IsSharedTerminal))
                {
                    coveredSections.Add(node.Section);
                }
            }

            foreach (var section in m_TimelineSections)
            {
                if (section == null || coveredSections.Contains(section))
                    continue;

                var chain = BuildChainFromSection(section, chains.Count, chainOwners);
                if (chain.Count == 0)
                    continue;

                chains.Add(chain);
                foreach (var node in chain.Where(node => !node.IsSharedTerminal))
                {
                    coveredSections.Add(node.Section);
                }
            }

            return chains;
        }

        private List<ChainDisplayNode> BuildChainFromSection(TimelineSection startSection, int chainIndex, Dictionary<TimelineSection, int> chainOwners)
        {
            var chain = new List<ChainDisplayNode>();
            var inCurrentChain = new HashSet<TimelineSection>();
            TimelineSection current = startSection;
            bool hasUniqueNode = false;

            while (current != null)
            {
                if (inCurrentChain.Contains(current))
                    break;

                if (chainOwners.TryGetValue(current, out int ownerIndex))
                {
                    if (ownerIndex != chainIndex && hasUniqueNode)
                    {
                        chain.Add(new ChainDisplayNode
                        {
                            Section = current,
                            IsSharedTerminal = true
                        });
                    }
                    break;
                }

                inCurrentChain.Add(current);
                chain.Add(new ChainDisplayNode
                {
                    Section = current,
                    IsSharedTerminal = false
                });
                chainOwners[current] = chainIndex;
                hasUniqueNode = true;

                TimelineSection next = current.GetNextSection();
                current = next;
            }

            return chain;
        }

        private LinkType GetLinkType(TimelineSection section)
        {
            TimelineSection nextSection = section.GetNextSection();

            if (nextSection == null)
                return LinkType.Stop;
            else if (nextSection == section)
                return LinkType.Loop;
            else
                return LinkType.Connect;
        }

        private void JumpToSection(TimelineSection section)
        {
            if (section == null) return;

            var timelineWindow = TimelineWindow.instance;
            if (timelineWindow != null)
            {
                timelineWindow.state.editSequence.time = section.time;
                timelineWindow.Repaint();
            }
        }

        private void ShowLinkMenu(TimelineSection section, LinkType currentType)
        {
            TimelineSectionMenuUtility.ShowChangeNextLinkMenu(section, m_TimelineSections, changedSection =>
            {
                m_TimelineSections = m_TargetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
                UpdateTimelineSectionUI();
                RefreshSectionsBehaviour();
                TimelineEditor.Refresh(RefreshReason.ContentsModified);
            });
        }

        private string GetSectionNameSafe(TimelineSection section)
        {
            return section?.name ?? "Unnamed Section";
        }

        private void ShowSectionContextMenu(TimelineSection section)
        {
            if (section == null)
                return;

            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Select Section"), false, () =>
            {
                Selection.activeObject = section;
            });
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Delete Section"), false, () =>
            {
                MarkerModifier.DeleteMarker(section);
                m_TimelineSections = m_TargetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
                UpdateTimelineSectionUI();
                RefreshSectionsBehaviour();
                TimelineEditor.Refresh(RefreshReason.ContentsModified | RefreshReason.ContentsAddedOrRemoved);
            });
            menu.ShowAsContext();
        }

        private void RefreshSectionsBehaviour()
        {
            if (m_TargetSectionTrack == null) return;
            var timelineAsset = m_TargetSectionTrack.timelineAsset;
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

        private void AddNewSection()
        {
            if (m_TargetSectionTrack == null) return;

            var timelineWindow = TimelineWindow.instance;
            if (timelineWindow == null) return;

            var timelineAsset = timelineWindow.state.editSequence.asset;
            if (timelineAsset == null) return;

            var existingSections = m_TargetSectionTrack.GetTimelineSections().ToList();
            var existingNames = existingSections.Select(s => s.name).ToHashSet();
            var existingTimes = existingSections.Select(s => s.time).ToList();

            var tracks = timelineAsset.GetOutputTracks().ToList();
            var clipsToProcess = new List<Tuple<TrackAsset, TimelineClip>>();

            foreach (var track in tracks)
            {
                if (track == null || track == m_TargetSectionTrack)
                    continue;

                foreach (var clip in track.GetClips())
                {
                    clipsToProcess.Add(Tuple.Create(track, clip));
                }
            }

            clipsToProcess.Sort((a, b) =>
            {
                int trackCompare = tracks.IndexOf(a.Item1).CompareTo(tracks.IndexOf(b.Item1));
                if (trackCompare != 0)
                    return trackCompare;
                return a.Item2.start.CompareTo(b.Item2.start);
            });

            int createdCount = 0;
            foreach (var clipData in clipsToProcess)
            {
                var clip = clipData.Item2;
                double beginTime = clip.start;

                bool sectionExists = existingTimes.Any(t => Math.Abs(t - beginTime) < 0.0001);
                if (sectionExists)
                    continue;

                string clipName = !string.IsNullOrEmpty(clip.displayName)
                    ? clip.displayName
                    : (!string.IsNullOrEmpty(clip.asset?.name)
                        ? clip.asset.name
                        : "clip");

                clipName = SanitizeName(clipName);

                string newName = GetUniqueName(clipName, existingNames);

                var newSection = m_TargetSectionTrack.CreateTimelineSection(beginTime);
                if (newSection != null)
                {
                    newSection.name = newName;
                    existingNames.Add(newName);
                    existingTimes.Add(beginTime);
                    createdCount++;
                }
            }

            if (createdCount > 0)
            {
                m_TimelineSections = m_TargetSectionTrack.GetTimelineSections().OrderBy(x => x.time).ToList();
                UpdateTimelineSectionUI();
                TimelineEditor.Refresh(RefreshReason.ContentsAddedOrRemoved);
            }
        }

        private string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "clip";

            string sanitized = System.Text.RegularExpressions.Regex.Replace(name, @"[^\w\u4e00-\u9fa5]", "_");
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"_+", "_");
            sanitized = sanitized.Trim('_');

            return string.IsNullOrEmpty(sanitized) ? "clip" : sanitized.ToLower();
        }

        private string GetUniqueName(string baseName, HashSet<string> existingNames)
        {
            if (!existingNames.Contains(baseName))
                return baseName;

            int index = 1;
            string candidate;
            while (true)
            {
                candidate = $"{baseName}_{index}";
                if (!existingNames.Contains(candidate))
                    return candidate;
                index++;
            }
        }

        private string FormatTime(double time)
        {
            int minutes = Mathf.FloorToInt((float)time / 60f);
            int seconds = Mathf.FloorToInt((float)time % 60f);
            return $"{minutes:00}:{seconds:00}";
        }
    }
}
