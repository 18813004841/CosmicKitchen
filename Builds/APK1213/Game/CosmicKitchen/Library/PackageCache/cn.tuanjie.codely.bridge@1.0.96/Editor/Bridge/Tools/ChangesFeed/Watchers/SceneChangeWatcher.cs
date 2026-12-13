#if !ENABLE_AGENT_AUTHORING
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityTcp.Editor.Helpers;
using UnityEngine;
using UnityEngine.SceneManagement;
// PrefabStage moved out of the Experimental namespace in 2021.2. Aliasing instead of importing
// both namespaces keeps the older path ambiguous-free.
#if UNITY_2021_2_OR_NEWER
using PrefabStageApi = UnityEditor.SceneManagement.PrefabStage;
using PrefabStageUtil = UnityEditor.SceneManagement.PrefabStageUtility;
#else
using PrefabStageApi = UnityEditor.Experimental.SceneManagement.PrefabStage;
using PrefabStageUtil = UnityEditor.Experimental.SceneManagement.PrefabStageUtility;
#endif

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Watches editor-side scene/prefab structure changes.
    ///
    /// Primary signal is <c>ObjectChangeEvents.changesPublished</c>; because
    /// <c>ObjectChangeKind</c> has no dedicated "component added/removed" event, component
    /// deltas are derived by diffing a per-GameObject component-type cache whenever a
    /// structure change is reported. <c>EditorApplication.hierarchyChanged</c> is a debounced
    /// fallback for structural changes the event stream did not attribute.
    /// </summary>
    internal sealed class SceneChangeWatcher
    {
        private const double HierarchyFallbackDebounceSeconds = 0.3;
        // Bounds on the dirty-asset sweep: enough for any realistic set of loaded materials and
        // scriptable objects, small enough that a pathological project cannot stall a report.
        private const int MaxSnapshotCandidates = 2000;
        private const int MaxSnapshotProperties = 512;

        private readonly ChangesFeedOptions _options;
        // Instance ids are 64-bit on Unity 6.5 (EntityId); a pre-6.5 int widens into long.
        private readonly Dictionary<long, ComponentRef[]> _components =
            new Dictionary<long, ComponentRef[]>();
        private readonly Dictionary<long, string> _paths = new Dictionary<long, string>();
        // Last resolved owner per object, so a destroy is attributed to the scene or prefab stage
        // the object actually belonged to, not to whichever stage happens to be open at that moment.
        private readonly Dictionary<long, TargetRef> _targets = new Dictionary<long, TargetRef>();

        // Property-level capture is buffered here instead of being attached to the ObjectChange as
        // it is emitted: ObjectChangeEvents fire while the edit happens, while the undo stream
        // publishes postprocessModifications only when the undo record is flushed (usually the
        // next frame). Attaching on the spot would therefore almost always find nothing.
        private readonly Dictionary<ObjectKey, PropertyBucket> _propertyBuckets =
            new Dictionary<ObjectKey, PropertyBucket>();
        // Assets that were already dirty when the window opened (so their edit is not ours), and
        // assets this window already accounted for — through the undo stream or through the dirty
        // sweep — so the two paths cannot report the same asset twice.
        // Dirty is sticky: unsaved work stays dirty for hours, so "was it dirty already" cannot
        // separate this window's edit from the previous one. The serialized pre-image can: it says
        // which fields changed, not just that something did.
        private readonly Dictionary<long, Dictionary<string, string>> _assetSnapshotsAtAttach =
            new Dictionary<long, Dictionary<string, string>>();
        private readonly HashSet<long> _assetEditsReported = new HashSet<long>();
        private int _pendingPropertyCount;
        private bool _propertiesTruncated;

        private bool _attached;
        private bool _degraded;
        // Per debounce window: how many hierarchyChanged callbacks arrived, and how many concrete
        // events the ObjectChangeEvents stream provided for them. Compared at flush time, so one
        // attributed change cannot hide a second, silent one.
        private int _hierarchyChangesInWindow;
        private int _attributedStructuralEventsInWindow;
        private bool _hierarchyPending;
        private double _hierarchyDeadline;

        public event Action<ObjectChange> ObjectChanged;
        public event Action<SessionEvent> SessionMarked;
        public event Action<PropertyBatch> PropertiesFlushed;

        public SceneChangeWatcher(ChangesFeedOptions options)
        {
            _options = options ?? new ChangesFeedOptions();
        }

        public bool Degraded
        {
            get { return _degraded; }
        }

        public bool PropertiesTruncated
        {
            get { return _propertiesTruncated; }
        }

        // ---- Attach / detach ---- //

        public void Attach()
        {
            if (_attached) return;
            _attached = true;

            // The ObjectChangeEvents stream only exists from 2021.2; older editors fall back to
            // the coarse hierarchyChanged marker emitted by FlushPending.
#if UNITY_2021_2_OR_NEWER
            ObjectChangeEvents.changesPublished += OnChangesPublished;
#endif
            EditorApplication.hierarchyChanged += OnHierarchyChanged;

            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorSceneManager.sceneSaved += OnSceneSaved;

            if (_options.IncludePrefabStages)
            {
                PrefabStageApi.prefabStageOpened += OnPrefabStageOpened;
#if UNITY_2021_2_OR_NEWER
                PrefabStageApi.prefabStageClosing += OnPrefabStageClosed;
#endif
            }

            PrefabUtility.prefabInstanceUpdated += OnPrefabInstanceUpdated;

            if (_options.CaptureProperties)
                Undo.postprocessModifications += OnModifications;

            // Baselines must exist before any event can arrive, otherwise the first structural
            // change would be diffed against an empty cache and report every existing component
            // as newly added.
            RebuildBaselines();
            SnapshotAssetState();
        }

        public void Detach()
        {
            if (!_attached) return;
            _attached = false;

            #if UNITY_2021_2_OR_NEWER
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
#endif
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorSceneManager.sceneSaved -= OnSceneSaved;

            PrefabStageApi.prefabStageOpened -= OnPrefabStageOpened;
#if UNITY_2021_2_OR_NEWER
            PrefabStageApi.prefabStageClosing -= OnPrefabStageClosed;
#endif
            PrefabUtility.prefabInstanceUpdated -= OnPrefabInstanceUpdated;

            Undo.postprocessModifications -= OnModifications;
            _propertyBuckets.Clear();
            _pendingPropertyCount = 0;
            _assetSnapshotsAtAttach.Clear();
            _assetEditsReported.Clear();
        }

        // ---- Baselines (instance ids are editor-domain scoped, so a reload forces a rebuild) ---- //

        public void RebuildBaselines()
        {
            _components.Clear();
            _paths.Clear();
            _targets.Clear();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;

                GameObject[] roots;
                try { roots = scene.GetRootGameObjects(); }
                catch (Exception) { continue; }

                foreach (var root in roots) IndexHierarchy(root);
            }

            if (!_options.IncludePrefabStages) return;
            PrefabStageApi stage = PrefabStageUtil.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) IndexHierarchy(stage.prefabContentsRoot);
        }

        private void IndexHierarchy(GameObject root)
        {
            if (root == null) return;
            var stack = new Stack<Transform>();
            stack.Push(root.transform);
            while (stack.Count > 0)
            {
                Transform current = stack.Pop();
                if (current == null) continue;
                Index(current.gameObject);
                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child != null) stack.Push(child);
                }
            }
        }

        private void Index(GameObject go)
        {
            long id = go.GetStableInstanceId();
            if (!_components.ContainsKey(id) && _components.Count >= _options.MaxCachedObjects)
            {
                MarkDegraded();
                return;
            }

            string path = ComputePath(go);
            _components[id] = Snapshot(go);
            CachePath(id, path);
            ResolveTarget(go, out var kind, out var ownerId, out var target);
            _targets[id] = new TargetRef(kind, ownerId, target);
        }

        /// <summary>
        /// Records a path without letting the cache grow past MaxCachedObjects. Every write path
        /// goes through here: the cap used to be enforced only in <see cref="Index"/>, so Emit and
        /// structure changes could grow the cache without bound.
        /// </summary>
        private void CachePath(long id, string path)
        {
            if (_paths.ContainsKey(id) || _paths.Count < _options.MaxCachedObjects)
            {
                _paths[id] = path;
                return;
            }

            MarkDegraded();
        }

        private void MarkDegraded()
        {
            if (_degraded) return;

            // Graceful degradation: stop growing the cache, keep emitting coarse events.
            _degraded = true;
            SessionMarked?.Invoke(new SessionEvent
            {
                name = SessionEventNames.Degraded,
                detail = $"object cache capped at {_options.MaxCachedObjects} objects",
                timestampUtc = ChangeText.Now(),
            });
        }

        // ---- ObjectChangeEvents ---- //

#if UNITY_2021_2_OR_NEWER
        private void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                ObjectChangeKind kind = stream.GetEventType(i);
                // Count what this stream attributed, per window. A single "we saw something"
                // boolean let an attributed event swallow a different, unattributed change that
                // landed in the same debounce window.
                if (IsStructuralChange(kind)) _attributedStructuralEventsInWindow++;

                switch (kind)
                {
                    case ObjectChangeKind.CreateGameObjectHierarchy:
                    {
                        stream.GetCreateGameObjectHierarchyEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandleCreated(StableIdFromEvent(args.entityId));
#else
                        HandleCreated(args.instanceId);
#endif
                        break;
                    }
                    case ObjectChangeKind.DestroyGameObjectHierarchy:
                    {
                        stream.GetDestroyGameObjectHierarchyEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandleDestroyed(StableIdFromEvent(args.entityId));
#else
                        HandleDestroyed(args.instanceId);
#endif
                        break;
                    }
                    case ObjectChangeKind.ChangeGameObjectParent:
                    {
                        stream.GetChangeGameObjectParentEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandleReparented(StableIdFromEvent(args.entityId));
#else
                        HandleReparented(args.instanceId);
#endif
                        break;
                    }
                    case ObjectChangeKind.ChangeGameObjectStructure:
                    {
                        stream.GetChangeGameObjectStructureEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandleStructureChanged(StableIdFromEvent(args.entityId));
#else
                        HandleStructureChanged(args.instanceId);
#endif
                        break;
                    }
                    case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    {
                        stream.GetChangeGameObjectStructureHierarchyEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandleStructureChanged(StableIdFromEvent(args.entityId));
#else
                        HandleStructureChanged(args.instanceId);
#endif
                        break;
                    }
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    {
                        stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var args);
#if UNITY_6000_5_OR_NEWER
                        HandlePropertiesChanged(StableIdFromEvent(args.entityId));
#else
                        HandlePropertiesChanged(args.instanceId);
#endif
                        break;
                    }
                    // Asset-object kinds and UpdatePrefabInstances are covered by
                    // PrefabUtility.prefabInstanceUpdated plus the file watcher (a prefab asset
                    // lives under Assets/, so writing it is reported as a file modify).
                    // This engine version exposes no sibling-order change kind, so pure reorders
                    // are only surfaced by the hierarchyChanged fallback below.
                }
            }
        }

#if UNITY_6000_5_OR_NEWER
        /// <summary>
        /// Unity 6.5 renamed <c>ObjectChangeEvent*Args.instanceId</c> to <c>entityId</c>, so the
        /// event now carries an <c>EntityId</c> while everything downstream is keyed by the same
        /// 64-bit id <c>GetStableInstanceId()</c> returns. Private on purpose: only this stream
        /// reads event-args ids, so the conversion belongs to the watcher and not to the shared
        /// instance-id layer.
        /// </summary>
        private static long StableIdFromEvent(EntityId entityId)
            => unchecked((long)EntityId.ToULong(entityId));
#endif

        /// <summary>
        /// Kinds that describe a hierarchy change. Property edits are excluded on purpose: a field
        /// change cannot account for a structural change that the stream did not describe.
        /// </summary>
        internal static bool IsStructuralChange(ObjectChangeKind kind)
        {
            switch (kind)
            {
                case ObjectChangeKind.CreateGameObjectHierarchy:
                case ObjectChangeKind.DestroyGameObjectHierarchy:
                case ObjectChangeKind.ChangeGameObjectParent:
                case ObjectChangeKind.ChangeGameObjectStructure:
                case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    return true;
                default:
                    return false;
            }
        }

        private void HandleCreated(long instanceId)
        {
            var go = InstanceIdExtensions.InstanceIdToObject(instanceId) as GameObject;
            if (go == null) return;

            // A created hierarchy arrives as ONE event for the root. Index and report the whole
            // subtree: without a baseline for the children, their later component edits are diffed
            // against nothing and silently dropped.
            var stack = new Stack<Transform>();
            stack.Push(go.transform);
            while (stack.Count > 0)
            {
                Transform current = stack.Pop();
                if (current == null) continue;

                GameObject node = current.gameObject;
                Index(node);
                Emit(ChangeOps.ObjectCreate, node, null, componentInstanceId: 0);

                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child != null) stack.Push(child);
                }
            }

            // A new root can make an older same-name root ambiguous, and that older one is still
            // cached under its unqualified name. Only a root can do that, and the check is a scene
            // walk, so a created child must not pay for it.
            if (go.transform.parent == null) ReindexSceneRoots();
        }

        private void HandleDestroyed(long instanceId)
        {
            // The object is already gone, so its last known path and owner from the cache are the
            // only things we can report.
            _paths.TryGetValue(instanceId, out var cachedPath);
            bool hasTarget = _targets.TryGetValue(instanceId, out var cachedTarget);

            _components.Remove(instanceId);
            _paths.Remove(instanceId);
            _targets.Remove(instanceId);

            // The engine reports DestroyGameObjectHierarchy for the whole subtree but hands over
            // only the root id. Children were indexed when the hierarchy was created, so drop
            // every cached path below this one: a leftover entry keeps a dead id alive, inflates
            // the cache cap, and can be resurrected as a stale preimage if the id is reused.
            //
            // The prefix alone is ambiguous: a scene and a prefab stage can hold the same display
            // path, and the cleanup must stay inside the owner the destroy came from.
            string ownerKind = hasTarget ? cachedTarget.Kind : null;
            long ownerId = hasTarget ? cachedTarget.OwnerId : 0;
            if (!string.IsNullOrEmpty(cachedPath))
                RemoveCachedSubtree(cachedPath + "/", ownerKind, ownerId);
            // Deleting a same-name sibling shifts the ordinals of the ones that stay.
            ReindexParentOf(cachedPath, ownerKind, ownerId);
            // Roots have no parent whose subtree index could rebuild them, so their ordinals have
            // to be refreshed separately; otherwise the survivor keeps a number it no longer has.
            ReindexSceneRoots();

            string kind;
            string target;
            if (hasTarget)
            {
                // Use the owner recorded when the object was last indexed. Resolving now would
                // attribute every destroy to the prefab stage that happens to be open. The path
                // is re-read from the stable identity: Scene Save As changes it after indexing.
                kind = cachedTarget.Kind;
                target = ResolveOwnerPath(cachedTarget.Kind, cachedTarget.OwnerId) ??
                         cachedTarget.Path ?? string.Empty;
            }
            else
            {
                ResolveTargetForPath(cachedPath, out kind, out target);
            }

            ObjectChanged?.Invoke(new ObjectChange
            {
                operation = ChangeOps.ObjectDestroy,
                targetKind = kind,
                targetPath = target,
                objectPath = cachedPath ?? string.Empty,
                objectName = ExtractLeafName(cachedPath),
                objectInstanceId = ChangeText.InstanceId(instanceId),
                timestampUtc = ChangeText.Now(),
            });
        }

        private void HandleReparented(long instanceId)
        {
            var go = InstanceIdExtensions.InstanceIdToObject(instanceId) as GameObject;
            if (go == null) return;

            _paths.TryGetValue(instanceId, out var previousPath);
            TargetRef previousTarget;
            bool hasPreviousTarget = _targets.TryGetValue(instanceId, out previousTarget);
            Emit(ChangeOps.Reparent, go, null, 0, previousPath);
            // The whole subtree moved with it.
            IndexSubtree(go.transform);

            // Both sides change ordinal, and nothing on either side moved: the children left
            // behind shift down, and the siblings the object now sits among shift to make room.
            // Without this, a later destroy on either side reports the ordinal the object no
            // longer has, and the same-name lookup points at the wrong object. The old side is
            // the owner to re-index: the object may already belong to a different one now.
            ReindexParentOf(previousPath,
                hasPreviousTarget ? previousTarget.Kind : null,
                hasPreviousTarget ? previousTarget.OwnerId : 0);
            Transform newParent = go.transform.parent;
            if (newParent != null) IndexSubtree(newParent);
            // Moving into or out of the root set changes how many roots share the name.
            ReindexSceneRoots();
        }

        private void HandleStructureChanged(long instanceId)
        {
            var go = InstanceIdExtensions.InstanceIdToObject(instanceId) as GameObject;
            if (go == null) return;

            ComponentRef[] current = Snapshot(go);
            if (_components.TryGetValue(instanceId, out var previous) && previous != null)
            {
                var added = new List<ComponentRef>();
                var removed = new List<ComponentRef>();
                // Identity, not type: two components of the same type are different components,
                // and the add must point at the one that appeared.
                DiffComponents(previous, current, added, removed);

                for (int i = 0; i < added.Count; i++)
                {
                    Emit(ChangeOps.ComponentAdd, go, added[i].type, added[i].id);
                }

                for (int i = 0; i < removed.Count; i++)
                {
                    Emit(ChangeOps.ComponentRemove, go, removed[i].type, removed[i].id);
                }
            }

            if (_components.ContainsKey(instanceId) || _components.Count < _options.MaxCachedObjects)
            {
                _components[instanceId] = current;
            }
            else
            {
                MarkDegraded();
            }

            CachePath(instanceId, ComputePath(go));
            // A rename or reorder changes the address of everything below this object too.
            IndexSubtree(go.transform);
            // A rename can introduce a same-name root collision without any create/destroy/reparent
            // event, and the root that was already there has to pick up its ordinal here. Only a
            // root rename can: a child's new name cannot enter the root set.
            if (go.transform.parent == null) ReindexSceneRoots();
        }

        private void HandlePropertiesChanged(long instanceId)
        {
            var obj = InstanceIdExtensions.InstanceIdToObject(instanceId);
            if (obj == null) return;

            if (obj is GameObject go)
            {
                Emit(ChangeOps.ObjectModify, go, null, 0);
                return;
            }

            if (obj is Component component && component.gameObject != null)
            {
                Emit(ChangeOps.ObjectModify, component.gameObject, component.GetType().FullName,
                    component.GetStableInstanceId());
            }
        }
#endif

        // ---- Fallback / markers ---- //

        private void OnHierarchyChanged()
        {
            _hierarchyChangesInWindow++;
            _hierarchyPending = true;
            _hierarchyDeadline = EditorApplication.timeSinceStartup + HierarchyFallbackDebounceSeconds;
        }

        /// <summary>
        /// Whether the coarse "something moved but nothing described it" marker has to be emitted
        /// for a debounce window. Split out of <see cref="FlushPending"/> so the rule is testable
        /// without driving Unity's event streams.
        /// </summary>
        internal static bool ShouldReportUnattributed(int hierarchyChanges, int attributedStructuralEvents)
        {
            // Only the changes this engine could not describe are left over. Comparing counts
            // instead of a single boolean keeps "one attributed + one silent" visible.
            return hierarchyChanges > attributedStructuralEvents;
        }

        /// <summary>Debounced fallback flush; called from the session tick.</summary>
        public void FlushPending()
        {
            // Property capture is independent of the hierarchy fallback and must run every tick.
            FlushPropertyChanges();

            if (!_hierarchyPending || EditorApplication.timeSinceStartup < _hierarchyDeadline)
            {
                // Nothing is waiting to be explained: an attributed event from an earlier tick
                // must not be spent on a change that arrives later.
                if (!_hierarchyPending) _attributedStructuralEventsInWindow = 0;
                return;
            }
            _hierarchyPending = false;

            int hierarchyChanges = _hierarchyChangesInWindow;
            int attributed = _attributedStructuralEventsInWindow;
            _hierarchyChangesInWindow = 0;
            _attributedStructuralEventsInWindow = 0;

            if (!ShouldReportUnattributed(hierarchyChanges, attributed)) return;

            // A hierarchy change happened but no ObjectChangeEvents described it. Report it as a
            // session event only: an object entry with an empty address carries no information the
            // consumer can act on, and it renders as a bare "modified (unknown)" next to changes
            // that are already described — Unity 6.5 raises hierarchyChanged for asset edits and
            // for every step of an interactive drag, so the leftover count is routinely not
            // evidence of anything missing.
            Scene scene = EditorSceneManager.GetActiveScene();
            SessionMarked?.Invoke(new SessionEvent
            {
                name = SessionEventNames.HierarchyUnattributed,
                detail = scene.IsValid() ? scene.path : string.Empty,
                timestampUtc = ChangeText.Now(),
            });
        }

        // ---- Property capture (undo stream) ---- //

        /// <summary>
        /// Collects the human's field edits. Called by the editor when an undo record is flushed, so
        /// the entries arrive after the matching <see cref="ObjectChangeEvents"/> event: this only
        /// buffers, and the session merges the buffer into the report on its next tick.
        ///
        /// The delegate returns the list it was handed — handlers are allowed to rewrite it.
        /// </summary>
        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            if (!_attached || !_options.CaptureProperties || modifications == null)
                return modifications;

            // Play-mode edits are rolled back when the session ends; reporting them would be noise.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return modifications;

            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification current = modifications[i].currentValue;
                if (current.target == null || string.IsNullOrEmpty(current.propertyPath))
                    continue;
                if (_options.ShouldIgnoreProperty(current.propertyPath)) continue;

                var component = current.target as Component;
                GameObject go = current.target as GameObject;
                if (go == null && component != null) go = component.gameObject;

                PropertyBucket bucket;
                ObjectKey bucketKey;
                if (go != null)
                {
                    // Scene object: the address is the hierarchy path, recomputed at flush time
                    // because the object may be renamed or reparented before the batch is taken.
                    long componentId = component != null ? component.GetStableInstanceId() : 0L;
                    long goId = go.GetStableInstanceId();
                    bucketKey = new ObjectKey(goId, componentId);
                    if (!_propertyBuckets.TryGetValue(bucketKey, out bucket))
                    {
                        bucket = new PropertyBucket
                        {
                            instanceId = goId,
                            componentInstanceId = componentId,
                            typeName = component != null ? component.GetType().FullName : string.Empty,
                            operation = ChangeOps.ObjectModify,
                            isSceneObject = true,
                        };
                        _propertyBuckets[bucketKey] = bucket;
                    }
                }
                else
                {
                    // Everything else that reached the undo stream: materials, ScriptableObjects,
                    // settings objects. Editor windows are excluded on purpose — they rewrite their
                    // own state constantly and none of it is project data.
                    if (current.target is EditorWindow) continue;

                    string assetPath = AssetDatabase.GetAssetPath(current.target);
                    string kind = string.IsNullOrEmpty(assetPath) ? RouteUnsavedObject(current.target) : "asset";
                    if (kind == null) continue;

                    long targetId = current.target.GetStableInstanceId();
                    // The dirty sweep must not re-report an asset the undo stream already described.
                    _assetEditsReported.Add(targetId);
                    bucketKey = new ObjectKey(targetId, 0L);
                    if (!_propertyBuckets.TryGetValue(bucketKey, out bucket))
                    {
                        bucket = new PropertyBucket
                        {
                            instanceId = current.target.GetStableInstanceId(),
                            componentInstanceId = 0,
                            typeName = current.target.GetType().FullName,
                            operation = ChangeOps.AssetModify,
                            isSceneObject = false,
                            targetKind = kind,
                            targetPath = assetPath ?? string.Empty,
                            objectPath = string.IsNullOrEmpty(assetPath)
                                ? SafeObjectName(current.target)
                                : assetPath,
                            objectName = SafeObjectName(current.target),
                        };
                        _propertyBuckets[bucketKey] = bucket;
                    }
                }

                string from = modifications[i].previousValue.value ?? string.Empty;
                string to = current.value ?? string.Empty;

                // Values are opt-in: the undo stream carries whatever the user typed, so a
                // serialized apiKey/token would otherwise travel to the model by default. The
                // fingerprints are what keeps "A -> B -> A" netting to nothing without the values.
                bool withValues = _options.CapturePropertyValues;
                long fromFp = PropertyFingerprint.Of(from);
                long toFp = PropertyFingerprint.Of(to);

                if (bucket.ByPath.TryGetValue(current.propertyPath, out var pending))
                {
                    // Keep the oldest preimage and the newest value: the undo record reports a
                    // batch, so a single entry may stand for several drags of the same field.
                    pending.to = to;
                    pending.toFp = toFp;
                    if (pending.fromFp == pending.toFp)
                    {
                        bucket.ByPath.Remove(current.propertyPath);
                        _pendingPropertyCount--;
                    }
                    continue;
                }

                if (fromFp == toFp) continue; // net zero on the first observation
                if (bucket.ByPath.Count >= _options.MaxPropertiesPerObject ||
                    _pendingPropertyCount >= _options.MaxPropertyChanges)
                {
                    _propertiesTruncated = true;
                    continue;
                }

                bucket.ByPath[current.propertyPath] = new PendingProperty
                {
                    path = current.propertyPath,
                    from = from,
                    to = to,
                    fromFp = fromFp,
                    toFp = toFp,
                };
                _pendingPropertyCount++;
            }

            return modifications;
        }

        /// <summary>
        /// Reports assets that were edited in memory without publishing a single per-property undo
        /// modification, and says which fields changed.
        ///
        /// That combination is not hypothetical: dismissing a Material's colour picker leaves the
        /// material dirty and visibly changed, but the commit goes through
        /// <c>Undo.RegisterCompleteObjectUndo</c>, which snapshots the whole object instead of
        /// diffing properties. <c>Undo.postprocessModifications</c> therefore never fires and the
        /// undo stream has nothing to report, while the file is still unsaved so the import
        /// callbacks stay silent too. The surviving signals are the object being dirty and the
        /// serialized state this session snapshotted when the window opened.
        ///
        /// Cost is one scan of the loaded Materials and ScriptableObjects per call, plus a bounded
        /// snapshot at attach.
        /// </summary>
        public void CollectDirtyAssetEdits()
        {
            if (!_attached || !_options.CaptureProperties) return;

            Material[] materials = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < materials.Length; i++) ConsiderDirtyAsset(materials[i]);

            ScriptableObject[] scriptables = Resources.FindObjectsOfTypeAll<ScriptableObject>();
            for (int i = 0; i < scriptables.Length; i++) ConsiderDirtyAsset(scriptables[i]);
        }

        private void ConsiderDirtyAsset(UnityEngine.Object target)
        {
            if (target == null) return;

            long id = target.GetStableInstanceId();
            if (_assetEditsReported.Contains(id)) return;

            bool dirty;
            try { dirty = EditorUtility.IsDirty(target); }
            catch (Exception) { return; }
            if (!dirty) return;

            string assetPath;
            try { assetPath = AssetDatabase.GetAssetPath(target); }
            catch (Exception) { return; }
            if (string.IsNullOrEmpty(assetPath)) return;
            if (_options.ShouldIgnorePath(assetPath)) return;

            Dictionary<string, string> after;
            try { after = SnapshotAsset(target); }
            catch (Exception) { return; }

            Dictionary<string, string> before;
            bool known = _assetSnapshotsAtAttach.TryGetValue(id, out before);
            if (known && SnapshotsEqual(before, after)) return;

            PropertyChange[] rows = known ? DiffSnapshot(before, after) : null;
            _assetSnapshotsAtAttach[id] = after;
            _assetEditsReported.Add(id);

            string objectName = SafeObjectName(target);
            string typeName = target.GetType().FullName ?? string.Empty;

            if (rows != null && rows.Length > 0)
            {
                // Through the ledger, so netting, the per-object cap and the value opt-in behave
                // exactly as they do for a per-property undo record.
                PropertiesFlushed?.Invoke(new PropertyBatch
                {
                    operation = ChangeOps.AssetModify,
                    objectInstanceId = id,
                    targetKind = "asset",
                    targetPath = assetPath,
                    objectPath = assetPath,
                    objectName = objectName,
                    componentType = typeName,
                    componentInstanceId = 0,
                    properties = rows,
                });
                return;
            }

            // Nothing to diff against (the object was created during the window): still say that
            // it changed, without claiming to know which fields.
            ObjectChanged?.Invoke(new ObjectChange
            {
                operation = ChangeOps.AssetModify,
                targetKind = "asset",
                targetPath = assetPath,
                objectPath = assetPath,
                objectName = objectName,
                objectInstanceId = ChangeText.InstanceId(id),
                componentType = typeName,
                componentInstanceId = string.Empty,
                timestampUtc = ChangeText.Now(),
            });
        }

        private void SnapshotAssetState()
        {
            _assetSnapshotsAtAttach.Clear();
            Material[] materials = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < materials.Length; i++) RememberAssetSnapshot(materials[i]);
            ScriptableObject[] scriptables = Resources.FindObjectsOfTypeAll<ScriptableObject>();
            for (int i = 0; i < scriptables.Length; i++) RememberAssetSnapshot(scriptables[i]);
        }

        private void RememberAssetSnapshot(UnityEngine.Object target)
        {
            if (target == null) return;
            if (_assetSnapshotsAtAttach.Count >= MaxSnapshotCandidates) return;
            try
            {
                string assetPath = AssetDatabase.GetAssetPath(target);
                if (string.IsNullOrEmpty(assetPath)) return;
                if (_options.ShouldIgnorePath(assetPath)) return;
                _assetSnapshotsAtAttach[target.GetStableInstanceId()] = SnapshotAsset(target);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Scalar leaves of an object's serialized state, keyed by property path.
        ///
        /// Containers (Color, Vector3, ...) are skipped because their children are visited too:
        /// recording the leaves keeps the rows identical to what the undo stream reports, e.g.
        /// <c>m_SavedProperties.m_Colors.Array.data[0].second.r</c>.
        /// </summary>
        private static Dictionary<string, string> SnapshotAsset(UnityEngine.Object target)
        {
            var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);
            var containers = new HashSet<string>(StringComparer.Ordinal);
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.GetIterator();
            int visited = 0;
            while (property.NextVisible(true) && visited < MaxSnapshotProperties)
            {
                visited++;
                string path = property.propertyPath;

                if (IsContainer(property.propertyType))
                {
                    // Same shape the undo stream produces on editors that publish per-property
                    // records: one row per channel, e.g. m_Colors.Array.data[0].second.r. The
                    // channels are expanded here because whether SerializedProperty exposes them
                    // as walkable children is not stable across versions.
                    containers.Add(path);
                    AddChannels(snapshot, path, property);
                    continue;
                }

                string text = PropertyText(property);
                if (text == null) continue;

                string parent = ParentPath(path);
                if (parent != null && containers.Contains(parent)) continue;
                snapshot[path] = text;
            }

            return snapshot;
        }

        private static bool IsContainer(SerializedPropertyType type)
        {
            switch (type)
            {
                case SerializedPropertyType.Color:
                case SerializedPropertyType.Vector2:
                case SerializedPropertyType.Vector3:
                case SerializedPropertyType.Vector4:
                case SerializedPropertyType.Quaternion:
                case SerializedPropertyType.Rect:
                case SerializedPropertyType.Vector2Int:
                case SerializedPropertyType.Vector3Int:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Splits a container value into one entry per channel, so a colour reads exactly like the
        /// rows an editor that publishes per-property undo records would produce.
        /// </summary>
        private static void AddChannels(Dictionary<string, string> snapshot, string path,
            SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Color:
                    Color color = property.colorValue;
                    snapshot[path + ".r"] = FloatText(color.r);
                    snapshot[path + ".g"] = FloatText(color.g);
                    snapshot[path + ".b"] = FloatText(color.b);
                    snapshot[path + ".a"] = FloatText(color.a);
                    break;
                case SerializedPropertyType.Vector2:
                    Vector2 v2 = property.vector2Value;
                    snapshot[path + ".x"] = FloatText(v2.x);
                    snapshot[path + ".y"] = FloatText(v2.y);
                    break;
                case SerializedPropertyType.Vector3:
                    Vector3 v3 = property.vector3Value;
                    snapshot[path + ".x"] = FloatText(v3.x);
                    snapshot[path + ".y"] = FloatText(v3.y);
                    snapshot[path + ".z"] = FloatText(v3.z);
                    break;
                case SerializedPropertyType.Vector4:
                    Vector4 v4 = property.vector4Value;
                    snapshot[path + ".x"] = FloatText(v4.x);
                    snapshot[path + ".y"] = FloatText(v4.y);
                    snapshot[path + ".z"] = FloatText(v4.z);
                    snapshot[path + ".w"] = FloatText(v4.w);
                    break;
                case SerializedPropertyType.Quaternion:
                    Quaternion q = property.quaternionValue;
                    snapshot[path + ".x"] = FloatText(q.x);
                    snapshot[path + ".y"] = FloatText(q.y);
                    snapshot[path + ".z"] = FloatText(q.z);
                    snapshot[path + ".w"] = FloatText(q.w);
                    break;
                case SerializedPropertyType.Rect:
                    Rect rect = property.rectValue;
                    snapshot[path + ".x"] = FloatText(rect.x);
                    snapshot[path + ".y"] = FloatText(rect.y);
                    snapshot[path + ".width"] = FloatText(rect.width);
                    snapshot[path + ".height"] = FloatText(rect.height);
                    break;
                case SerializedPropertyType.Vector2Int:
                    Vector2Int i2 = property.vector2IntValue;
                    snapshot[path + ".x"] = i2.x.ToString(CultureInfo.InvariantCulture);
                    snapshot[path + ".y"] = i2.y.ToString(CultureInfo.InvariantCulture);
                    break;
                case SerializedPropertyType.Vector3Int:
                    Vector3Int i3 = property.vector3IntValue;
                    snapshot[path + ".x"] = i3.x.ToString(CultureInfo.InvariantCulture);
                    snapshot[path + ".y"] = i3.y.ToString(CultureInfo.InvariantCulture);
                    snapshot[path + ".z"] = i3.z.ToString(CultureInfo.InvariantCulture);
                    break;
            }
        }

        private static string ParentPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int index = path.LastIndexOf('.');
            return index <= 0 ? null : path.Substring(0, index);
        }

        private static bool SnapshotsEqual(Dictionary<string, string> before,
            Dictionary<string, string> after)
        {
            if (before == null || after == null) return false;
            if (before.Count != after.Count) return false;

            foreach (var pair in before)
            {
                string current;
                if (!after.TryGetValue(pair.Key, out current)) return false;
                if (!string.Equals(pair.Value, current, StringComparison.Ordinal)) return false;
            }

            return true;
        }

        private PropertyChange[] DiffSnapshot(Dictionary<string, string> before,
            Dictionary<string, string> after)
        {
            var rows = new List<PropertyChange>();
            int limit = Math.Max(1, _options.MaxPropertiesPerObject);

            foreach (var pair in after)
            {
                string previous;
                before.TryGetValue(pair.Key, out previous);
                if (string.Equals(previous, pair.Value, StringComparison.Ordinal)) continue;
                rows.Add(Row(pair.Key, previous, pair.Value));
                if (rows.Count >= limit) break;
            }

            return rows.Count == 0 ? null : rows.ToArray();
        }

        private PropertyChange Row(string path, string from, string to)
        {
            bool withValues = _options.CapturePropertyValues;
            return new PropertyChange
            {
                path = path,
                from = withValues ? (from ?? string.Empty) : string.Empty,
                to = withValues ? (to ?? string.Empty) : string.Empty,
                valueOmitted = !withValues,
                fromFingerprint = PropertyFingerprint.Of(from ?? string.Empty),
                toFingerprint = PropertyFingerprint.Of(to ?? string.Empty),
            };
        }

        /// <summary>Text of a serialized value, or null for types with nothing worth quoting.</summary>
        private static string PropertyText(SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return property.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean:
                    return property.boolValue ? "True" : "False";
                case SerializedPropertyType.Float:
                    return FloatText(property.floatValue);
                case SerializedPropertyType.String:
                    return property.stringValue ?? string.Empty;
                case SerializedPropertyType.Enum:
                    return property.enumValueIndex.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.ObjectReference:
                    UnityEngine.Object reference = property.objectReferenceValue;
                    return reference == null ? string.Empty : reference.name;
                case SerializedPropertyType.Color:
                    Color color = property.colorValue;
                    return "(" + FloatText(color.r) + ", " + FloatText(color.g) + ", " +
                           FloatText(color.b) + ", " + FloatText(color.a) + ")";
                case SerializedPropertyType.Vector2:
                    Vector2 v2 = property.vector2Value;
                    return "(" + FloatText(v2.x) + ", " + FloatText(v2.y) + ")";
                case SerializedPropertyType.Vector3:
                    Vector3 v3 = property.vector3Value;
                    return "(" + FloatText(v3.x) + ", " + FloatText(v3.y) + ", " + FloatText(v3.z) + ")";
                case SerializedPropertyType.Vector4:
                    Vector4 v4 = property.vector4Value;
                    return "(" + FloatText(v4.x) + ", " + FloatText(v4.y) + ", " + FloatText(v4.z) +
                           ", " + FloatText(v4.w) + ")";
                case SerializedPropertyType.Quaternion:
                    Quaternion q = property.quaternionValue;
                    return "(" + FloatText(q.x) + ", " + FloatText(q.y) + ", " + FloatText(q.z) +
                           ", " + FloatText(q.w) + ")";
                case SerializedPropertyType.Rect:
                    Rect rect = property.rectValue;
                    return "(" + FloatText(rect.x) + ", " + FloatText(rect.y) + ", " +
                           FloatText(rect.width) + ", " + FloatText(rect.height) + ")";
                case SerializedPropertyType.Bounds:
                    Bounds bounds = property.boundsValue;
                    return FloatText(bounds.center.x) + "," + FloatText(bounds.center.y) + "," +
                           FloatText(bounds.center.z) + " / " + FloatText(bounds.size.x) + "," +
                           FloatText(bounds.size.y) + "," + FloatText(bounds.size.z);
                case SerializedPropertyType.Vector2Int:
                    Vector2Int i2 = property.vector2IntValue;
                    return i2.x.ToString(CultureInfo.InvariantCulture) + "," +
                           i2.y.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Vector3Int:
                    Vector3Int i3 = property.vector3IntValue;
                    return i3.x.ToString(CultureInfo.InvariantCulture) + "," +
                           i3.y.ToString(CultureInfo.InvariantCulture) + "," +
                           i3.z.ToString(CultureInfo.InvariantCulture);
                default:
                    return null;
            }
        }

        private static string FloatText(float value)
        {
            // Round-trip formatting keeps "changed" and "unchanged" distinguishable without the
            // float noise that made a colour read as 0.4339623 -> 0.43396226.
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Classifies a modification target that is not a scene object. Returns null when the
        /// object has no address worth reporting (transient helpers, hidden objects).
        /// </summary>
        private static string RouteUnsavedObject(UnityEngine.Object target)
        {
            if (target == null) return null;
            string typeName = target.GetType().FullName ?? string.Empty;

            // Project settings objects live in memory but describe persisted project configuration.
            if (typeName.StartsWith("UnityEngine.Rendering.", StringComparison.Ordinal) ||
                typeName == "UnityEngine.RenderSettings" ||
                typeName == "UnityEngine.QualitySettings" ||
                typeName == "UnityEngine.LightmapSettings" ||
                typeName == "UnityEngine.Physics" ||
                typeName == "UnityEngine.Physics2D" ||
                typeName == "UnityEngine.AudioSettings" ||
                typeName == "UnityEngine.PlayerSettings" ||
                typeName == "UnityEngine.Time")
            {
                return "settings";
            }

            // Unsaved / non-persistent objects still get reported: they are real edits the agent
            // should not undo, even though there is no path to point at.
            return "inMemory";
        }

        private static string SafeObjectName(UnityEngine.Object target)
        {
            try
            {
                string name = target != null ? target.name : string.Empty;
                return string.IsNullOrEmpty(name)
                    ? (target != null ? target.GetType().Name : string.Empty)
                    : name;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Hands the buffered properties to the session, one batch per target.</summary>
        public void FlushPropertyChanges()
        {
            if (_propertyBuckets.Count == 0) return;

            foreach (var pair in _propertyBuckets)
            {
                PropertyBucket bucket = pair.Value;
                if (bucket.ByPath.Count == 0) continue;

                string kind = bucket.targetKind;
                string targetPath = bucket.targetPath;
                string objectPath = bucket.objectPath;
                string objectName = bucket.objectName;

                if (bucket.isSceneObject)
                {
                    var go = InstanceIdExtensions.InstanceIdToObject(bucket.instanceId) as GameObject;
                    // A destroyed object no longer has an address to report the property against.
                    if (go == null) continue;

                    ResolveTarget(go, out kind, out _, out targetPath);
                    objectPath = ComputePath(go);
                    objectName = go.name;
                }

                var properties = new PropertyChange[bucket.ByPath.Count];
                int index = 0;
                bool withValues = _options.CapturePropertyValues;
                foreach (var pending in bucket.ByPath.Values)
                {
                    properties[index++] = new PropertyChange
                    {
                        path = ChangeText.Clamp(pending.path, ChangeText.MaxPropertyPathChars),
                        from = withValues
                            ? ChangeText.Clamp(pending.from, _options.MaxPropertyValueChars)
                            : string.Empty,
                        to = withValues
                            ? ChangeText.Clamp(pending.to, _options.MaxPropertyValueChars)
                            : string.Empty,
                        valueOmitted = !withValues,
                        fromFingerprint = pending.fromFp,
                        toFingerprint = pending.toFp,
                    };
                }

                PropertiesFlushed?.Invoke(new PropertyBatch
                {
                    operation = bucket.operation,
                    objectInstanceId = bucket.instanceId,
                    objectPath = objectPath,
                    objectName = objectName,
                    targetKind = kind,
                    targetPath = targetPath,
                    componentType = bucket.typeName,
                    componentInstanceId = bucket.componentInstanceId,
                    properties = properties,
                });
            }

            _propertyBuckets.Clear();
            _pendingPropertyCount = 0;
        }

        private sealed class PendingProperty
        {
            public string path;
            public string from;
            public string to;
            public long fromFp;
            public long toFp;
        }

        /// <summary>Owner of an object as resolved at index time.</summary>
        private readonly struct TargetRef
        {
            public readonly string Kind;
            /// <summary>
            /// Stable owner identity: the scene handle, or the prefab-stage contents-root instance
            /// id. The display path changes on Scene Save As; the identity must not, or a root and
            /// its descendants end up recorded under two different owners.
            /// </summary>
            public readonly long OwnerId;
            /// <summary>Display path last seen at index time, used when the owner no longer resolves.</summary>
            public readonly string Path;

            public TargetRef(string kind, long ownerId, string path)
            {
                Kind = kind;
                OwnerId = ownerId;
                Path = path;
            }
        }

        /// <summary>
        /// Buffer key for one object+component pair. Two 64-bit ids, compared by value: packing
        /// them into a single long with a shift was only safe while ids fit 32 bits.
        /// </summary>
        private readonly struct ObjectKey : IEquatable<ObjectKey>
        {
            private readonly long _objectId;
            private readonly long _componentId;

            public ObjectKey(long objectId, long componentId)
            {
                _objectId = objectId;
                _componentId = componentId;
            }

            public bool Equals(ObjectKey other)
            {
                return _objectId == other._objectId && _componentId == other._componentId;
            }

            public override bool Equals(object obj)
            {
                return obj is ObjectKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked { return (_objectId.GetHashCode() * 397) ^ _componentId.GetHashCode(); }
            }
        }

        private sealed class PropertyBucket
        {
            public long instanceId;
            public string typeName;
            public long componentInstanceId;
            public string operation;
            public bool isSceneObject;
            // Fixed route for non-scene targets; scene objects resolve theirs at flush time.
            public string targetKind;
            public string targetPath;
            public string objectPath;
            public string objectName;
            public readonly Dictionary<string, PendingProperty> ByPath = new Dictionary<string, PendingProperty>();
        }

        private void OnPrefabInstanceUpdated(GameObject instance)
        {
            if (instance == null) return;

            string assetPath;
            try { assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance); }
            catch (Exception) { assetPath = string.Empty; }

            ObjectChanged?.Invoke(new ObjectChange
            {
                operation = ChangeOps.PrefabInstanceUpdated,
                targetKind = "prefabAsset",
                targetPath = assetPath ?? string.Empty,
                objectPath = ComputePath(instance),
                objectName = instance.name,
                objectInstanceId = instance.FormatStableInstanceId(),
                timestampUtc = ChangeText.Now(),
            });
        }

        private void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            Mark(SessionEventNames.SceneOpened, scene.IsValid() ? scene.path : string.Empty);
            // Without a baseline for the objects of a scene opened mid-session, a component delta
            // on any of them is diffed against nothing and dropped, and a destroy falls back to
            // whatever stage happens to be open. Opening is symmetric with closing here.
            RebuildBaselines();
        }

        private void OnSceneClosed(Scene scene)
        {
            Mark(SessionEventNames.SceneClosed, scene.IsValid() ? scene.path : string.Empty);
            RebuildBaselines();
        }

        private void OnSceneSaved(Scene scene)
        {
            Mark(SessionEventNames.SceneSaved, scene.IsValid() ? scene.path : string.Empty);
        }

        private void OnPrefabStageOpened(PrefabStageApi stage)
        {
            // assetPath is 2020.1+; the helper falls back to prefabAssetPath on 2019.
            Mark(SessionEventNames.PrefabStageOpened,
                InstanceIdExtensions.GetPrefabStageAssetPath(stage) ?? string.Empty);
            RebuildBaselines();
        }

        private void OnPrefabStageClosed(PrefabStageApi stage)
        {
            Mark(SessionEventNames.PrefabStageClosed,
                InstanceIdExtensions.GetPrefabStageAssetPath(stage) ?? string.Empty);
            RebuildBaselines();
        }

        private void Mark(string name, string detail)
        {
            SessionMarked?.Invoke(new SessionEvent
            {
                name = name,
                detail = detail ?? string.Empty,
                timestampUtc = ChangeText.Now(),
            });
        }

        // ---- Helpers ---- //

        private void Emit(string operation, GameObject go, string componentType, long componentInstanceId,
            string fromPath = null)
        {
            if (go == null) return;

            ResolveTarget(go, out var kind, out var ownerId, out var target);
            string path = ComputePath(go);
            long id = go.GetStableInstanceId();
            CachePath(id, path);
            _targets[id] = new TargetRef(kind, ownerId, target);

            ObjectChanged?.Invoke(new ObjectChange
            {
                operation = operation,
                targetKind = kind,
                targetPath = target,
                objectPath = path,
                objectName = go.name,
                objectInstanceId = go.FormatStableInstanceId(),
                componentType = componentType ?? string.Empty,
                componentInstanceId = ChangeText.InstanceId(componentInstanceId),
                fromObjectPath = fromPath ?? string.Empty,
                timestampUtc = ChangeText.Now(),
            });
        }

        private void ResolveTarget(GameObject go, out string kind, out long ownerId, out string targetPath)
        {
            if (_options.IncludePrefabStages)
            {
                PrefabStageApi stage = PrefabStageUtil.GetCurrentPrefabStage();
                if (stage != null && stage.prefabContentsRoot != null && go != null &&
                    go.transform.IsChildOf(stage.prefabContentsRoot.transform))
                {
                    kind = "prefabStage";
                    ownerId = stage.prefabContentsRoot.GetStableInstanceId();
                    targetPath = InstanceIdExtensions.GetPrefabStageAssetPath(stage) ?? string.Empty;
                    return;
                }
            }

            Scene scene = go != null ? go.scene : default;
            if (scene.IsValid())
            {
                kind = "scene";
                ownerId = scene.GetStableSceneHandle();
                targetPath = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
                return;
            }

            kind = "scene";
            ownerId = 0;
            targetPath = string.Empty;
        }

        /// <summary>
        /// Current display path of an owner, resolved from its stable identity. Returns null when
        /// the owner is gone, so the caller can fall back to the path recorded at index time.
        /// </summary>
        private static string ResolveOwnerPath(string kind, long ownerId)
        {
            if (string.Equals(kind, "scene", StringComparison.Ordinal))
            {
                // SceneManager has no lookup by handle; the loaded set is small enough to scan.
                int sceneCount = SceneManager.sceneCount;
                for (int i = 0; i < sceneCount; i++)
                {
                    Scene candidate = SceneManager.GetSceneAt(i);
                    if (candidate.GetStableSceneHandle() != ownerId) continue;
                    if (!candidate.IsValid()) break;
                    return string.IsNullOrEmpty(candidate.path) ? candidate.name : candidate.path;
                }
                return null;
            }

            if (string.Equals(kind, "prefabStage", StringComparison.Ordinal))
            {
                PrefabStageApi stage = PrefabStageUtil.GetCurrentPrefabStage();
                if (stage == null || stage.prefabContentsRoot == null) return null;
                if (stage.prefabContentsRoot.GetStableInstanceId() != ownerId) return null;
                return InstanceIdExtensions.GetPrefabStageAssetPath(stage) ?? string.Empty;
            }

            return null;
        }

        private void ResolveTargetForPath(string objectPath, out string kind, out string targetPath)
        {
            if (_options.IncludePrefabStages)
            {
                PrefabStageApi stage = PrefabStageUtil.GetCurrentPrefabStage();
                if (stage != null)
                {
                    kind = "prefabStage";
                    targetPath = InstanceIdExtensions.GetPrefabStageAssetPath(stage) ?? string.Empty;
                    return;
                }
            }

            Scene scene = EditorSceneManager.GetActiveScene();
            kind = "scene";
            targetPath = scene.IsValid() ? scene.path : string.Empty;
        }

        private string ComputePath(GameObject go)
        {
            if (go == null) return string.Empty;
            // Same-name siblings get their ordinal ("Cube[1]"): a name-only path merged two
            // different objects into one address, which also merged their property ledgers.
            string path = go.GetHierarchyPathWithIndex();
            Transform top = go.transform;
            if (top.parent == null) return QualifyRoot(go, path);

            // A descendant has to inherit the qualified root segment. If the root is cached as
            // "Cube[0]" while its children stay "Cube/Child", destroying that root no longer
            // matches the prefix its own descendants were cached under: they leak instead of
            // being dropped with it, and the other root's subtree shares their address.
            while (top.parent != null) top = top.parent;
            GameObject topObject = top.gameObject;
            string qualified = QualifyRoot(topObject, topObject.name);
            if (string.Equals(qualified, topObject.name, StringComparison.Ordinal)) return path;

            int slash = path.IndexOf('/');
            return slash < 0 ? qualified : qualified + path.Substring(slash);
        }

        /// <summary>
        /// Root-level counterpart of the same-name sibling ordinal. The ordinal is scoped to the
        /// owner: a scene numbers its own roots, and a prefab stage numbers its own. Numbering
        /// every loaded scene together emitted "Cube[1]" for a scene whose resolver only knows
        /// one Cube, and let a stage root share a name with a scene root.
        /// </summary>
        private string QualifyRoot(GameObject go, string unqualified)
        {
            GameObject[] peers = RootPeers(go);
            int ordinal = -1;
            int count = 0;
            for (int i = 0; i < peers.Length; i++)
            {
                GameObject root = peers[i];
                if (root == null || !string.Equals(root.name, go.name, StringComparison.Ordinal))
                    continue;
                count++;
                if (root == go) ordinal = count - 1;
            }

            return count <= 1 || ordinal < 0 ? unqualified : go.name + "[" + ordinal + "]";
        }

        /// <summary>
        /// Roots that share an owner with <paramref name="go"/>: its own prefab-stage scene, or
        /// its own scene. Never the union of every loaded scene.
        /// </summary>
        private GameObject[] RootPeers(GameObject go)
        {
            if (go == null) return new GameObject[0];

            if (_options.IncludePrefabStages)
            {
                PrefabStageApi stage = PrefabStageUtil.GetCurrentPrefabStage();
                if (stage != null && stage.prefabContentsRoot != null &&
                    go.transform.IsChildOf(stage.prefabContentsRoot.transform))
                {
                    return stage.prefabContentsRoot.scene.GetRootGameObjects();
                }
            }

            Scene scene = go.scene;
            return scene.IsValid() ? scene.GetRootGameObjects() : new GameObject[0];
        }

        /// <summary>One component as the cache remembers it: identity plus type, never type alone.</summary>
        internal struct ComponentRef
        {
            public long id;
            public string type;
            // Missing-script slots have no instance id. Sharing id=0 merged every such slot into a
            // single identity, so removing one of two missing components produced no event at all.
            // The slot ordinal keeps them distinct for as long as their order holds.
            public int missingSlot;
        }

        private static ComponentRef[] Snapshot(GameObject go)
        {
            if (go == null) return new ComponentRef[0];
            Component[] components;
            try { components = go.GetComponents<Component>(); }
            catch (Exception) { return new ComponentRef[0]; }

            var result = new ComponentRef[components.Length];
            int missingSlot = 0;
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                bool missing = component == null;
                result[i] = new ComponentRef
                {
                    id = missing ? 0L : component.GetStableInstanceId(),
                    type = missing ? "(Missing)" : component.GetType().FullName,
                    missingSlot = missing ? ++missingSlot : 0,
                };
            }
            return result;
        }

        /// <summary>
        /// Added/removed components by instance identity. Split out on purpose: "the same type
        /// twice" is exactly the case where a type-name diff reports the wrong component.
        /// </summary>
        internal static void DiffComponents(IList<ComponentRef> previous, IList<ComponentRef> current,
            List<ComponentRef> added, List<ComponentRef> removed)
        {
            var previousIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < previous.Count; i++) previousIds.Add(IdentityKey(previous[i]));

            var currentIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < current.Count; i++) currentIds.Add(IdentityKey(current[i]));

            for (int i = 0; i < current.Count; i++)
            {
                if (!previousIds.Contains(IdentityKey(current[i]))) added.Add(current[i]);
            }

            for (int i = 0; i < previous.Count; i++)
            {
                if (!currentIds.Contains(IdentityKey(previous[i]))) removed.Add(previous[i]);
            }
        }

        /// <summary>
        /// Identity for the component diff. Missing slots are keyed by ordinal rather than by id:
        /// a negative instance id is legitimate in Unity, so the two must not share one namespace.
        ///
        /// The ordinal is a counting handle, not an identity: removing the first of two missing
        /// slots renumbers the survivor, so set difference sees one slot gone and one left over
        /// rather than "slot 2 gone, slot 1 appeared", which is the count a consumer needs. The
        /// wire deliberately carries no id for these: a missing script has none, and publishing the
        /// shifting ordinal as one would invent a stability the value does not have.
        /// </summary>
        private static string IdentityKey(ComponentRef component)
        {
            return component.missingSlot > 0
                ? "missing:" + component.missingSlot.ToString(CultureInfo.InvariantCulture)
                : "id:" + component.id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Refreshes the cached paths of everything below <paramref name="root"/> without emitting
        /// anything: a rename, reorder or move changes descendant addresses, and a stale address
        /// both mis-reports a later destroy and makes the subtree cleanup miss.
        /// </summary>
        private void IndexSubtree(Transform root)
        {
            if (root == null) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                GameObject node = child.gameObject;
                long id = node.GetStableInstanceId();
                if (_paths.ContainsKey(id))
                {
                    CachePath(id, ComputePath(node));
                    // The owner has to move with the address: a subtree reparented into (or out
                    // of) a prefab stage would otherwise keep cleaning up under the old owner.
                    ResolveTarget(node, out var kind, out var ownerId, out var target);
                    _targets[id] = new TargetRef(kind, ownerId, target);
                }
                IndexSubtree(child);
            }
        }

        /// <summary>
        /// Re-indexes the siblings left behind by a destroyed object, so their same-name ordinals
        /// shift with the project instead of the cache.
        /// </summary>
        /// <summary>
        /// Refreshes the cached address of every cached root in the loaded scenes. Root ordinals
        /// shift when a same-name root appears or disappears, and a root has no parent whose
        /// subtree index could pick that up, so a later destroy would otherwise name a root that
        /// no longer exists.
        /// </summary>
        private void ReindexSceneRoots()
        {
            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    GameObject root = roots[i];
                    if (root == null) continue;
                    long id = root.GetStableInstanceId();
                    if (!_paths.TryGetValue(id, out string current)) continue;

                    string next = ComputePath(root);
                    if (string.Equals(current, next, StringComparison.Ordinal)) continue;

                    CachePath(id, next);
                    // The root's own address changed, so everything below it did too.
                    IndexSubtree(root.transform);
                }
            }
        }

        private void ReindexParentOf(string childPath, string ownerKind, long ownerId)
        {
            if (string.IsNullOrEmpty(childPath)) return;
            int slash = childPath.LastIndexOf('/');
            if (slash <= 0) return;
            string parentPath = childPath.Substring(0, slash);

            long parentId = 0;
            foreach (var pair in _paths)
            {
                if (!string.Equals(pair.Value, parentPath, StringComparison.Ordinal)) continue;
                // The same display path can exist in another owner; only this owner's parent can
                // have shifted because of this destroy.
                if (!OwnedBy(pair.Key, ownerKind, ownerId)) continue;
                parentId = pair.Key;
                break;
            }
            if (parentId == 0) return;

            var parent = InstanceIdExtensions.InstanceIdToObject(parentId) as GameObject;
            if (parent == null) return;
            CachePath(parentId, ComputePath(parent));
            IndexSubtree(parent.transform);
        }

        private static string ExtractLeafName(string objectPath)
        {
            if (string.IsNullOrEmpty(objectPath)) return string.Empty;
            int index = objectPath.LastIndexOf('/');
            string segment = index < 0 ? objectPath : objectPath.Substring(index + 1);
            // The path segment may carry a same-name ordinal ("Cube[1]"); the name is the part
            // before it.
            string name;
            int ordinal;
            return InstanceIdExtensions.TryParseHierarchySegment(segment, out name, out ordinal)
                ? name
                : segment;
        }

        /// <summary>
        /// Drops every cache entry whose path sits under <paramref name="prefix"/> and belongs to
        /// the same owner. Two owners can legitimately hold the same display path; a prefix delete
        /// from one must never reach the other.
        /// </summary>
        private void RemoveCachedSubtree(string prefix, string ownerKind, long ownerId)
        {
            List<long> stale = null;
            foreach (var pair in _paths)
            {
                if (pair.Value == null || !pair.Value.StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                if (!OwnedBy(pair.Key, ownerKind, ownerId)) continue;
                if (stale == null) stale = new List<long>();
                stale.Add(pair.Key);
            }

            if (stale == null) return;
            for (int i = 0; i < stale.Count; i++)
            {
                _paths.Remove(stale[i]);
                _components.Remove(stale[i]);
                _targets.Remove(stale[i]);
            }
        }

        /// <summary>
        /// True when the entry was indexed under the given owner. A null/absent owner keeps the
        /// legacy prefix behaviour so an unindexed entry can still be cleaned up.
        /// </summary>
        private bool OwnedBy(long id, string ownerKind, long ownerId)
        {
            if (string.IsNullOrEmpty(ownerKind)) return true;

            TargetRef target;
            if (!_targets.TryGetValue(id, out target)) return true;

            // A snapshot without an identity (or a caller that has none) keeps the legacy
            // prefix behaviour instead of silently refusing to clean anything up.
            if (ownerId == 0 || target.OwnerId == 0) return true;

            return string.Equals(target.Kind, ownerKind, StringComparison.Ordinal) &&
                   target.OwnerId == ownerId;
        }
    }

    /// <summary>
    /// One component's buffered property edits, carried from the watcher to the session. Not part
    /// of the JSON contract: the session merges it into an <see cref="ObjectChange"/>.
    /// </summary>
    internal sealed class PropertyBatch
    {
        public string operation;
        public long objectInstanceId;
        public string objectPath;
        public string objectName;
        public string targetKind;
        public string targetPath;
        public string componentType;
        public long componentInstanceId;
        public PropertyChange[] properties;
    }
}
#endif
