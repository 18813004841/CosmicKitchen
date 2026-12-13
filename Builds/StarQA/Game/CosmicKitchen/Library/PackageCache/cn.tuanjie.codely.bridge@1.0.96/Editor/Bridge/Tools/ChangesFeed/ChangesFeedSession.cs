#if !ENABLE_AGENT_AUTHORING
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityTcp.Editor.Helpers;

namespace Codely.ChangesFeed
{
    internal enum ChangesFeedState
    {
        Idle,
        Recording,
        Frozen,
    }

    /// <summary>
    /// One recording run: owns the buffers, the five-minute budget, every hard cap and the
    /// state that has to cross a domain reload.
    /// </summary>
    internal sealed class ChangesFeedSession
    {
        private const double CarryIntervalSeconds = 2.0;
        private const double FrozenRetentionSeconds = 60.0;
        private const double ModifyMergeWindowSeconds = 0.2;

        private static ChangesFeedSession _current;

        private readonly ChangesFeedOptions _options;
        private readonly string _sessionId;
        private readonly int _sequence;
        private readonly DateTime _startedAtUtc;
        private readonly DateTime _expiresAtUtc;
        private readonly int _resumeCount;

        private readonly Dictionary<string, FileChange> _files = new Dictionary<string, FileChange>(StringComparer.Ordinal);
        private readonly List<ObjectChange> _objectChanges = new List<ObjectChange>();
        private readonly List<SessionEvent> _sessionEvents = new List<SessionEvent>();

        // Last objectModify per (target|path|component), so property edits can be attached to the entry
        // that will represent this object in the report.
        private readonly Dictionary<string, ObjectChange> _lastModifyByKey =
            new Dictionary<string, ObjectChange>(StringComparer.Ordinal);
        // Properties are accumulated per object+component for the whole session, not per entry:
        // "set x to 3, then set it back to 1" lands in two different objectModify entries, and only
        // a session-wide ledger can see that the net change is nothing.
        private readonly Dictionary<string, Dictionary<string, PropertyChange>> _propertyLedger =
            new Dictionary<string, Dictionary<string, PropertyChange>>(StringComparer.Ordinal);
        // Everything needed to synthesize an objectModify when the ledger has no entry to attach to.
        private readonly Dictionary<string, PropertyBatch> _propertyMeta =
            new Dictionary<string, PropertyBatch>(StringComparer.Ordinal);

        private FileSystemDiffWatcher _fileWatcher;
        private bool _useAssetCallbacks;
        private SceneChangeWatcher _sceneWatcher;

        private ChangesFeedState _state = ChangesFeedState.Idle;
        private string _stopReason = StopReasons.Manual;
        private int _dropped;
        private bool _truncated;
        // Which cap produced the truncation note. One latch per cap, because each has a different
        // remedy and therefore needs its own wording: a bigger file budget, a bigger total budget,
        // or a bigger session-event budget. A shared latch let the first one spend the note and
        // silence the others.
        private bool _fileCapNoted;
        private bool _totalCapNoted;
        private bool _sessionEventCapNoted;
        private bool _propertiesTruncated;
        // Folded out of SceneChangeWatcher because the watcher is discarded when the session
        // freezes, and the report is usually assembled after that.
        private bool _degraded;
        private bool _dirty;
        private bool _baselineRebuilt;
        // Nonce for PropertyFingerprint; carried so fingerprints stay comparable after a reload.
        internal string _fingerprintSalt;
        private bool _pendingObservedAfterReload;
        private bool _attached;
        // File-source health: a failed read must surface once, not once per tick.
        private string _pendingFileScanError;
        private bool _fileScanFailureNoted;
        // Session-wide property count, so MaxPropertyChanges bounds the report and not just the
        // watcher's per-tick buffer.
        private int _propertyLedgerCount;

        private double _carryStamp;
        private double _scanStamp;
        private double _frozenReleaseStamp;

        private string _lastObjectModifyKey;
        private DateTime _lastObjectModifyUtc = DateTime.MinValue;

        private ChangesFeedSession(ChangesFeedOptions options, string sessionId, int sequence, int resumeCount,
            DateTime startedAtUtc, DateTime expiresAtUtc)
        {
            _options = options;
            _sessionId = sessionId;
            _sequence = sequence;
            _resumeCount = resumeCount;
            _startedAtUtc = startedAtUtc;
            _expiresAtUtc = expiresAtUtc;
        }

        public static ChangesFeedSession Current
        {
            get { return _current; }
        }

        public bool IsRecording
        {
            get { return _state == ChangesFeedState.Recording; }
        }

        public bool IsFrozen
        {
            get { return _state == ChangesFeedState.Frozen; }
        }

        public double RecordedSeconds
        {
            get { return Math.Max(0d, (DateTime.UtcNow - _startedAtUtc).TotalSeconds); }
        }

        public double RemainingSeconds
        {
            get { return Math.Max(0d, (_expiresAtUtc - DateTime.UtcNow).TotalSeconds); }
        }

        private int TotalCount
        {
            get { return _files.Count + _objectChanges.Count + _sessionEvents.Count; }
        }

        // ---- Start ---- //

        public static bool Start(ChangesFeedOptions options, out string error)
        {
            error = null;

            if (_current != null && _current._state != ChangesFeedState.Idle)
            {
                error = $"already recording (session {_current._sessionId}, state {_current._state}, " +
                        $"{_current.RemainingSeconds:F0}s left); stop or cancel it first";
                return false;
            }

            var effective = (options ?? new ChangesFeedOptions()).Clone();
            effective.Clamp();

            DateTime now = DateTime.UtcNow;
            var session = new ChangesFeedSession(
                effective,
                ChangesFeedIdentity.NewSessionId(now),
                ChangesFeedIdentity.NextSequence(),
                0,
                now,
                now.AddSeconds(effective.MaxDurationSeconds));

            // A fresh nonce per session: fingerprints stay comparable inside it (and across its
            // reloads, which carry the salt) and useless outside it.
            session._fingerprintSalt = PropertyFingerprint.NewSalt();
            PropertyFingerprint.SetSalt(session._fingerprintSalt);

            try
            {
                session.BeginAttached(false, null, false, false);
            }
            catch (Exception e)
            {
                // A half-attached session would leave event subscriptions behind forever.
                session.Detach();
                AssetImportWatcher.Disarm();
                error = $"failed to attach: {e.Message}";
                Debug.LogError($"[ChangesFeed] start failed: {e}");
                return false;
            }

            session.AddSessionEvent(SessionEventNames.SessionStarted,
                $"sequence={session._sequence} budget={effective.MaxDurationSeconds:F0}s");

            _current = session;
            session.SaveCarrier(force: true);

            Debug.Log($"[ChangesFeed] recording started: {session._sessionId} " +
                      $"(#{session._sequence}, {effective.MaxDurationSeconds:F0}s budget, " +
                      $"files={effective.WatchFiles}, scene={effective.WatchScene})");
            return true;
        }

        // ---- Restore (same editor process, after a domain reload) ---- //

        public static void RestoreFromCarrier()
        {
            ChangesFeedCarriedState carried;
            string loadError;
            if (!ChangesFeedCarrier.TryLoad(out carried, out loadError))
            {
                if (!string.IsNullOrEmpty(loadError))
                {
                    Debug.LogWarning($"[ChangesFeed] discarded carried state: {loadError}");
                }
                return;
            }

            string identity = ChangesFeedIdentity.Current;
            if (!string.Equals(carried.editorInstanceId, identity, StringComparison.Ordinal))
            {
                // State minted by another editor process: never resume it.
                ChangesFeedCarrier.Clear();
                return;
            }

            // A frozen session is past its recording expiry by definition; its own collection
            // deadline decides. Gating it on the recording expiry would discard the retention
            // window exactly when the reload it exists for happens.
            long deadlineTicks = carried.frozen
                ? carried.frozenReleaseUtcTicks
                : carried.expiresAtUtcTicks;
            if (DateTime.UtcNow.Ticks >= deadlineTicks)
            {
                int carriedCount = (carried.files != null ? carried.files.Length : 0) +
                                   (carried.objectChanges != null ? carried.objectChanges.Length : 0);
                ChangesFeedCarrier.Clear();
                Debug.Log($"[ChangesFeed] session {carried.sessionId} abandoned " +
                          $"(window expired, {carriedCount} changes dropped)");
                return;
            }

            ChangesFeedSession session = null;
            try
            {
                var options = carried.options != null ? carried.options.Clone() : new ChangesFeedOptions();
                options.Clamp();

                session = new ChangesFeedSession(
                    options,
                    carried.sessionId,
                    carried.sequence,
                    carried.resumeCount + 1,
                    new DateTime(carried.startedAtUtcTicks, DateTimeKind.Utc),
                    new DateTime(carried.expiresAtUtcTicks, DateTimeKind.Utc));

                session._truncated = carried.truncated;
                // A carried truncation was already reported before the reload; re-noting it would
                // add a second, contradictory explanation of the same cap.
                session._fileCapNoted = carried.truncated;
                session._totalCapNoted = carried.truncated;
                session._dropped = carried.droppedChanges;
                session._propertiesTruncated = carried.propertiesTruncated;
                session._degraded = carried.degraded;
                session._baselineRebuilt = carried.baselineRebuilt;
                // Salt first: every fingerprint the restored ledger or a later flush compares
                // must come from the same nonce.
                session._fingerprintSalt = string.IsNullOrEmpty(carried.fingerprintSalt)
                    ? PropertyFingerprint.NewSalt()
                    : carried.fingerprintSalt;
                PropertyFingerprint.SetSalt(session._fingerprintSalt);

                if (carried.files != null)
                {
                    foreach (var file in carried.files)
                    {
                        if (file != null && !string.IsNullOrEmpty(file.path)) session._files[file.path] = file;
                    }
                }

                if (carried.objectChanges != null)
                {
                    foreach (var change in carried.objectChanges)
                    {
                        if (change != null) session._objectChanges.Add(change);
                    }
                }

                if (carried.sessionEvents != null)
                {
                    foreach (var mark in carried.sessionEvents)
                    {
                        if (mark != null) session._sessionEvents.Add(mark);
                    }
                }

                if (carried.propertyLedger != null)
                {
                    foreach (var entry in carried.propertyLedger)
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.key) || string.IsNullOrEmpty(entry.path))
                            continue;

                        if (!session._propertyLedger.TryGetValue(entry.key, out var ledger))
                        {
                            ledger = new Dictionary<string, PropertyChange>(StringComparer.Ordinal);
                            session._propertyLedger[entry.key] = ledger;
                        }

                        if (ledger.ContainsKey(entry.path)) continue;
                        ledger[entry.path] = new PropertyChange
                        {
                            path = entry.path,
                            from = entry.from ?? string.Empty,
                            to = entry.to ?? string.Empty,
                            valueOmitted = entry.valueOmitted,
                            fromFingerprint = entry.fromFp,
                            toFingerprint = entry.toFp,
                        };
                        session._propertyLedgerCount++;
                    }
                }

                if (carried.propertyTargets != null)
                {
                    foreach (var target in carried.propertyTargets)
                    {
                        if (target == null || string.IsNullOrEmpty(target.key)) continue;
                        session._propertyMeta[target.key] = new PropertyBatch
                        {
                            operation = target.operation,
                            targetKind = target.targetKind,
                            targetPath = target.targetPath,
                            objectPath = target.objectPath,
                            objectName = target.objectName,
                            componentType = target.componentType,
                            objectInstanceId = target.objectInstanceId,
                            componentInstanceId = target.componentInstanceId,
                        };
                    }
                }

                // Rebuild the "attach to the last entry" index, otherwise the next edit to an object
                // that is already in the report synthesizes a second objectModify for it.
                for (int i = 0; i < session._objectChanges.Count; i++)
                {
                    var restored = session._objectChanges[i];
                    if (restored == null) continue;
                    if (restored.operation != ChangeOps.ObjectModify &&
                        restored.operation != ChangeOps.AssetModify) continue;

                    session._lastModifyByKey[
                        ModifyKey(restored.targetPath, restored.objectPath, restored.componentType,
                            restored.objectInstanceId, restored.componentInstanceId)] = restored;
                }

                if (carried.frozen)
                {
                    // A session that expired right before the reload stays collectable for a
                    // short while, but must not resume recording.
                    session._state = ChangesFeedState.Frozen;
                    session._stopReason = string.IsNullOrEmpty(carried.stopReason)
                        ? StopReasons.DurationLimit
                        : carried.stopReason;
                    session._frozenReleaseStamp = EditorApplication.timeSinceStartup +
                        Math.Max(0d,
                            (carried.frozenReleaseUtcTicks - DateTime.UtcNow.Ticks) /
                            (double)TimeSpan.TicksPerSecond);
                    EditorApplication.update += session.Tick;
                    session._attached = true;
                }
                else
                {
                    session.BeginAttached(true, carried.baseline, carried.baselineDropped, false);
                    session.AddSessionEvent(SessionEventNames.DomainReload, $"resumeCount={session._resumeCount}");
                    if (session._baselineRebuilt)
                    {
                        session.AddSessionEvent(SessionEventNames.BaselineRebuilt,
                            "file baseline re-enumerated after reload");
                    }
                }

                _current = session;
                session.SaveCarrier(force: true);

                Debug.Log($"[ChangesFeed] resumed {session._sessionId} (#{session._sequence}, " +
                          $"resume={session._resumeCount}, {session.TotalCount} changes carried, " +
                          $"{session.RemainingSeconds:F0}s left)");
            }
            catch (Exception e)
            {
                // Detach whatever got attached before the failure so no subscription leaks.
                if (session != null) session.Detach();
                AssetImportWatcher.Disarm();
                ChangesFeedCarrier.Clear();
                _current = null;
                Debug.LogError($"[ChangesFeed] restore failed: {e}");
            }
        }

        // ---- Stop / Cancel / Peek ---- //

        public static ChangesFeedReport Stop()
        {
            var session = _current;
            if (session == null || session._state == ChangesFeedState.Idle) return null;

            if (session._state == ChangesFeedState.Recording)
            {
                session.FlushNow();
            }

            string reason = session._state == ChangesFeedState.Frozen ? session._stopReason : StopReasons.Manual;
            ChangesFeedReport report = session.BuildReport(reason);
            if (session._options.LogOnStop) Debug.Log("[ChangesFeed] report\r\n" + report.ToJson(true));
            session.Teardown(report);
            return report;
        }

        public static void Cancel()
        {
            var session = _current;
            if (session == null) return;
            session.Teardown(null);
            Debug.Log("[ChangesFeed] session cancelled; buffers discarded");
        }

        public static ChangesFeedReport Peek()
        {
            var session = _current;
            if (session == null || session._state == ChangesFeedState.Idle) return null;

            // A frozen session keeps reporting why it stopped; only a live one reports "peek".
            string reason = session._state == ChangesFeedState.Frozen ? session._stopReason : StopReasons.Peek;
            return session.BuildReport(reason);
        }

        public static ChangesFeedSessionInfo Describe()
        {
            var session = _current;
            if (session == null || session._state == ChangesFeedState.Idle) return null;

            return new ChangesFeedSessionInfo
            {
                SessionId = session._sessionId,
                EditorInstanceId = ChangesFeedIdentity.Current,
                Sequence = session._sequence,
                ResumeCount = session._resumeCount,
                State = session._state.ToString(),
                StartedAtUtc = ChangeText.Utc(session._startedAtUtc),
                ExpiresAtUtc = ChangeText.Utc(session._expiresAtUtc),
                MaxDurationSeconds = session._options.MaxDurationSeconds,
                RecordedSeconds = session.RecordedSeconds,
                RemainingSeconds = session.RemainingSeconds,
                FileChanges = session._files.Count,
                ObjectChanges = session._objectChanges.Count,
                SessionEvents = session._sessionEvents.Count,
                DroppedChanges = session._dropped,
                Truncated = session._truncated,
                CaptureProperties = session._options.CaptureProperties,
                CapturePropertyValues = session._options.CapturePropertyValues,
            };
        }

        // ---- Attach / teardown ---- //

        private void BeginAttached(bool restored, CarriedBaselineEntry[] baselineEntries, bool baselineDropped,
            bool frozen)
        {
            if (_options.WatchFiles)
            {
                _useAssetCallbacks = _options.UseAssetImportCallbacks;
                if (_useAssetCallbacks)
                {
                    // Paths are carried across a reload so a restore can reconcile once, and so an
                    // "already existed" path is reported as a modification rather than an add.
                    // Without them there is no pre-image: the baseline gets re-enumerated from the
                    // current state and the window before the reload is unrecoverable, which is
                    // exactly what baselineRebuilt has to say.
                    bool carriedPaths = restored && !baselineDropped &&
                                        baselineEntries != null && baselineEntries.Length > 0;
                    AssetImportWatcher.Arm(
                        _options,
                        carriedPaths ? baselineEntries : null,
                        restored);
                    if (restored && !carriedPaths) _baselineRebuilt = true;
                }
                else
                                    {
                                        _fileWatcher = new FileSystemDiffWatcher(_options);
                                        if (restored && !baselineDropped && baselineEntries != null && baselineEntries.Length > 0)
                                        {
                                            // Import before subscribing so the first scan does not look like mass adds.
                                            _fileWatcher.ImportBaseline(baselineEntries);
                                        }
                                        else if (!_fileWatcher.BuildBaseline())
                                        {
                                            // An unreadable tree is not an empty one; say so instead of letting the
                                            // first successful scan report the whole project as newly added.
                                            _pendingFileScanError = "baseline: " + _fileWatcher.LastError;
                                            if (restored) _baselineRebuilt = true;
                                        }
                                        else if (restored)
                                        {
                                            _baselineRebuilt = true;
                                        }
                                    }
            }

            if (_options.WatchScene)
            {
                _sceneWatcher = new SceneChangeWatcher(_options);
                _sceneWatcher.ObjectChanged += OnObjectChanged;
                _sceneWatcher.SessionMarked += OnSessionMarked;
                _sceneWatcher.PropertiesFlushed += OnPropertiesFlushed;
                _sceneWatcher.Attach();
            }

            if (restored)
            {
                // Changes observed by the first post-reload scan happened while we were blind.
                _pendingObservedAfterReload = true;
            }

            EditorApplication.update += Tick;
            EditorApplication.quitting += OnEditorQuitting;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            _attached = true;
            _state = frozen ? ChangesFeedState.Frozen : ChangesFeedState.Recording;
            _scanStamp = EditorApplication.timeSinceStartup + 0.05;
            _carryStamp = EditorApplication.timeSinceStartup;

            // Emitted after the state flip: AddSessionEvent is a no-op while Idle.
            if (!string.IsNullOrEmpty(_pendingFileScanError))
            {
                AddSessionEvent(SessionEventNames.FilesScanFailed, _pendingFileScanError);
                _fileScanFailureNoted = true;
                _pendingFileScanError = null;
            }
        }

        private void Detach()
        {
            if (!_attached) return;
            _attached = false;

            EditorApplication.update -= Tick;
            EditorApplication.quitting -= OnEditorQuitting;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;

            if (_sceneWatcher != null)
            {
                _sceneWatcher.ObjectChanged -= OnObjectChanged;
                _sceneWatcher.SessionMarked -= OnSessionMarked;
                _sceneWatcher.PropertiesFlushed -= OnPropertiesFlushed;
                _sceneWatcher.Detach();
                _sceneWatcher = null;
            }

            _fileWatcher = null;
            AssetImportWatcher.Disarm();
        }

        private void Teardown(ChangesFeedReport report)
        {
            Detach();
            _files.Clear();
            _objectChanges.Clear();
            _sessionEvents.Clear();
            _lastModifyByKey.Clear();
            _propertyLedger.Clear();
            _propertyMeta.Clear();
            _propertyLedgerCount = 0;
            _fileScanFailureNoted = false;
            _pendingFileScanError = null;
            _dropped = 0;
            _truncated = false;
            _fileCapNoted = false;
            _totalCapNoted = false;
            _propertiesTruncated = false;
            _degraded = false;
            _state = ChangesFeedState.Idle;
            _current = null;

            ChangesFeedCarrier.Clear();

            if (report != null && _options.KeepLastReport)
            {
                ChangesFeed.SetLastReport(report);
            }
        }

        // ---- Editor callbacks ---- //

        private void OnEditorQuitting()
        {
            if (_state == ChangesFeedState.Recording) FlushNow();
            ChangesFeedCarrier.Clear();
        }

        private void OnBeforeAssemblyReload()
        {
            // Last guaranteed moment before the domain (and every static field) is wiped.
            // Materialise first: the import queue is static memory and never reaches the carrier
            // on its own, so without this the edits that triggered the reload are the ones lost.
            if (_state == ChangesFeedState.Recording) FlushNow();
            if (_state != ChangesFeedState.Idle) SaveCarrier(force: true);
        }

        private void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (_state != ChangesFeedState.Recording) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                AddSessionEvent(SessionEventNames.EnterPlayMode, "editor entered play mode");
            }
        }

        private void Tick()
        {
            if (_state == ChangesFeedState.Recording)
            {
                if (DateTime.UtcNow >= _expiresAtUtc)
                {
                    EnterFrozen(StopReasons.DurationLimit);
                    return;
                }

                double now = EditorApplication.timeSinceStartup;
                if (now >= _scanStamp)
                {
                    _scanStamp = now + _options.ScanIntervalSeconds;
                    ScanFiles();
                }

                if (_sceneWatcher != null) _sceneWatcher.FlushPending();
                SaveCarrier(force: false);
            }
            else if (_state == ChangesFeedState.Frozen)
            {
                if (EditorApplication.timeSinceStartup >= _frozenReleaseStamp) ReleaseFrozen();
            }
        }

        private void EnterFrozen(string reason)
        {
            if (_state != ChangesFeedState.Recording) return;

            // Materialise the watcher queues while the state still lets them through: the
            // property callback drops batches once frozen, and the file/hierarchy queues are
            // cleared by the Disarm/Detach below.
            FlushNow();

            _state = ChangesFeedState.Frozen;
            _stopReason = reason;
            _frozenReleaseStamp = EditorApplication.timeSinceStartup + FrozenRetentionSeconds;

            // Recording stops here: no more scans, no more event subscriptions. The buffers stay
            // only so that a following Stop() can still hand them over.
            // Property edits buffered for this window belong to it: collect them before the
            // watcher goes away, otherwise auto-stop silently drops them.
            if (_sceneWatcher != null)
            {
                _sceneWatcher.FlushPropertyChanges();
                _propertiesTruncated |= _sceneWatcher.PropertiesTruncated;
                _degraded |= _sceneWatcher.Degraded;
                _sceneWatcher.ObjectChanged -= OnObjectChanged;
                _sceneWatcher.SessionMarked -= OnSessionMarked;
                _sceneWatcher.Detach();
                _sceneWatcher = null;
            }
            _fileWatcher = null;
            AssetImportWatcher.Disarm();

            AddSessionEvent(SessionEventNames.AutoStop, $"reason={reason} budget={_options.MaxDurationSeconds:F0}s");
            SaveCarrier(force: true);

            Debug.Log($"[ChangesFeed] auto-stopped {_sessionId} ({reason}); " +
                      $"call Stop to collect {TotalCount} changes, buffers release in {FrozenRetentionSeconds:F0}s");
        }

        private void ReleaseFrozen()
        {
            string id = _sessionId;
            int count = TotalCount;
            Teardown(null);
            Debug.Log($"[ChangesFeed] session {id} released unread ({count} changes discarded)");
        }

        // ---- Event intake ---- //

        private void OnObjectChanged(ObjectChange change)
        {
            if (_state != ChangesFeedState.Recording || change == null) return;

            change.operation = ChangeText.Clamp(change.operation, 64);
            change.targetKind = ChangeText.Clamp(change.targetKind, 32);
            change.targetPath = ChangeText.Clamp(change.targetPath, ChangeText.MaxPathChars);
            change.objectPath = ChangeText.Clamp(change.objectPath, ChangeText.MaxPathChars);
            change.objectName = ChangeText.Clamp(change.objectName, ChangeText.MaxNameChars);
            change.componentType = ChangeText.Clamp(change.componentType, ChangeText.MaxTypeChars);
            change.fromObjectPath = ChangeText.Clamp(change.fromObjectPath, ChangeText.MaxPathChars);
            ClampProperties(change.properties);

            if (string.IsNullOrEmpty(change.timestampUtc)) change.timestampUtc = ChangeText.Now();

            if (change.operation == ChangeOps.ObjectModify)
            {
                string key = ModifyKey(change.targetPath, change.objectPath, change.componentType,
                    change.objectInstanceId, change.componentInstanceId);
                if (key == _lastObjectModifyKey &&
                    (DateTime.UtcNow - _lastObjectModifyUtc).TotalSeconds < ModifyMergeWindowSeconds)
                {
                    // Duplicate burst from the same drag. Properties are not attached here any
                    // more: they live in the session ledger, which is materialised at report time,
                    // so collapsing this entry cannot lose them.
                    _lastObjectModifyUtc = DateTime.UtcNow;
                    return;
                }
                _lastObjectModifyKey = key;
                _lastObjectModifyUtc = DateTime.UtcNow;
            }

            if (TotalCount >= _options.MaxChanges)
            {
                Drop(SessionEventNames.Degraded, "change", _options.MaxChanges, fileCap: false);
                return;
            }

            _objectChanges.Add(change);
            if (change.operation == ChangeOps.ObjectModify)
                _lastModifyByKey[ModifyKey(change.targetPath, change.objectPath, change.componentType,
                    change.objectInstanceId, change.componentInstanceId)] = change;
            _dirty = true;
        }

        /// <summary>
        /// Merges buffered property edits into the report. Property edits are published by the undo
        /// stream after the structural event, so this runs on the session tick and again right
        /// before the report is assembled.
        /// </summary>
        private void OnPropertiesFlushed(PropertyBatch batch)
        {
            if (_state != ChangesFeedState.Recording || batch == null) return;
            if (batch.properties == null || batch.properties.Length == 0) return;

            string key = ModifyKey(batch.targetPath, batch.objectPath, batch.componentType,
                ChangeText.InstanceId(batch.objectInstanceId),
                ChangeText.InstanceId(batch.componentInstanceId));
            _propertyMeta[key] = batch;

            if (!_propertyLedger.TryGetValue(key, out var ledger))
            {
                ledger = new Dictionary<string, PropertyChange>(StringComparer.Ordinal);
                _propertyLedger[key] = ledger;
            }

            for (int i = 0; i < batch.properties.Length; i++)
            {
                PropertyChange property = batch.properties[i];
                if (property == null || string.IsNullOrEmpty(property.path)) continue;

                if (ledger.TryGetValue(property.path, out var known))
                {
                    // Keep the oldest preimage, take the newest value; a round trip nets to nothing.
                    known.to = property.to;
                    known.toFingerprint = property.toFingerprint;
                    known.valueOmitted = property.valueOmitted;
                    // Fingerprints, not values: the rule still has to work with values withheld.
                    if (known.fromFingerprint == known.toFingerprint)
                    {
                        ledger.Remove(property.path);
                        _propertyLedgerCount--;
                        // Drop the now-empty bucket too: a leftover key keeps ApplyPropertyLedger
                        // and the carrier walking entries that have no rows in them.
                        if (ledger.Count == 0) _propertyLedger.Remove(key);
                    }
                    continue;
                }

                if (property.fromFingerprint == property.toFingerprint) continue;

                if (_propertyLedgerCount >= _options.MaxPropertyChanges)
                {
                    // MaxPropertyChanges has to bound the report, not just the watcher's per-tick
                    // buffer: the ledger lives for the whole session.
                    _propertiesTruncated = true;
                    continue;
                }

                ledger[property.path] = property;
                _propertyLedgerCount++;
            }

            _dirty = true;
        }

        /// <summary>
        /// Pushes the ledger into the report: every objectModify loses its properties first, then
        /// each object+component gets the net property set attached to its last entry (or gets a
        /// synthesized entry when the structural event never arrived).
        ///
        /// Idempotent, so it runs on every tick and again right before the report is assembled.
        /// </summary>
        private void ApplyPropertyLedger()
        {
            // Clear first, unconditionally. A row that netted away after being materialised here
            // would otherwise stay in the report just because the ledger has become empty, which
            // is exactly the case where "A -> B -> A" is supposed to disappear.
            for (int i = 0; i < _objectChanges.Count; i++)
            {
                if (_objectChanges[i].operation == ChangeOps.ObjectModify ||
                    _objectChanges[i].operation == ChangeOps.AssetModify)
                {
                    _objectChanges[i].properties = null;
                }
            }

            if (_propertyLedger.Count == 0) return;

            foreach (var pair in _propertyLedger)
            {
                if (pair.Value.Count == 0) continue;

                var properties = new PropertyChange[pair.Value.Count];
                pair.Value.Values.CopyTo(properties, 0);

                if (_lastModifyByKey.TryGetValue(pair.Key, out var entry) && entry != null &&
                    _objectChanges.Contains(entry))
                {
                    entry.properties = properties;
                    continue;
                }

                if (TotalCount >= _options.MaxChanges)
                {
                    Drop(SessionEventNames.Degraded, "change", _options.MaxChanges, fileCap: false);
                    continue;
                }

                if (!_propertyMeta.TryGetValue(pair.Key, out var meta) || meta == null) continue;

                var synthesized = new ObjectChange
                {
                    operation = string.IsNullOrEmpty(meta.operation) ? ChangeOps.ObjectModify : meta.operation,
                    targetKind = ChangeText.Clamp(meta.targetKind, 32),
                    targetPath = ChangeText.Clamp(meta.targetPath, ChangeText.MaxPathChars),
                    objectPath = ChangeText.Clamp(meta.objectPath, ChangeText.MaxPathChars),
                    objectName = ChangeText.Clamp(meta.objectName, ChangeText.MaxNameChars),
                    objectInstanceId = ChangeText.InstanceId(meta.objectInstanceId),
                    componentType = ChangeText.Clamp(meta.componentType, ChangeText.MaxTypeChars),
                    componentInstanceId = ChangeText.InstanceId(meta.componentInstanceId),
                    timestampUtc = ChangeText.Now(),
                    properties = properties,
                };
                _objectChanges.Add(synthesized);
                _lastModifyByKey[pair.Key] = synthesized;
                _dirty = true;
            }
        }

        /// <summary>
        /// Ledger/debounce key for one object+component. Identity is part of the address: two
        /// same-name siblings, or two components of the same type on one object, are different
        /// targets and must not share a bucket.
        /// </summary>
        private static string ModifyKey(string targetPath, string objectPath, string componentType,
            string objectInstanceId, string componentInstanceId)
        {
            return (targetPath ?? string.Empty) + "|" + (objectPath ?? string.Empty) + "|" +
                   (componentType ?? string.Empty) + "|" + (objectInstanceId ?? string.Empty) + "|" +
                   (componentInstanceId ?? string.Empty);
        }

        /// <summary>Clamps incoming property strings; the ledger keeps whatever the watcher produced.</summary>
        private void ClampProperties(PropertyChange[] properties)
        {
            if (properties == null) return;
            for (int i = 0; i < properties.Length; i++)
            {
                PropertyChange property = properties[i];
                if (property == null) continue;
                property.path = ChangeText.Clamp(property.path, ChangeText.MaxPropertyPathChars);
                property.from = ChangeText.Clamp(property.from, _options.MaxPropertyValueChars);
                property.to = ChangeText.Clamp(property.to, _options.MaxPropertyValueChars);
            }
        }

        private void OnSessionMarked(SessionEvent mark)
        {
            if (mark == null) return;
            AddSessionEvent(mark.name, mark.detail);
        }

        private void AddSessionEvent(string name, string detail)
        {
            if (_state == ChangesFeedState.Idle) return;
            if (_sessionEvents.Count >= _options.MaxSessionEvents)
            {
                Drop(SessionEventNames.Degraded, "sessionEvent", _options.MaxSessionEvents, fileCap: false,
                    sessionEventCap: true);
                return;
            }

            if (TotalCount >= _options.MaxChanges)
            {
                Drop(SessionEventNames.Degraded, "change", _options.MaxChanges, fileCap: false);
                return;
            }

            _sessionEvents.Add(new SessionEvent
            {
                name = ChangeText.Clamp(name, 64),
                detail = ChangeText.Clamp(detail, ChangeText.MaxPathChars),
                timestampUtc = ChangeText.Now(),
            });
            _dirty = true;
        }

        private void Drop(string eventName, string capLabel, int capLimit, bool fileCap, bool sessionEventCap = false)
        {
            _dropped++;
            _truncated = true;

            if (fileCap)
            {
                if (_fileCapNoted) return;
                _fileCapNoted = true;
            }
            else if (sessionEventCap)
            {
                if (_sessionEventCapNoted) return;
                _sessionEventCapNoted = true;
            }
            else
            {
                if (_totalCapNoted) return;
                _totalCapNoted = true;
            }

            // Written past the session-event cap on purpose: a report that says truncated without
            // saying why is unusable, and one extra row cannot make the buffer unbounded.
            AddSessionEventRaw(eventName,
                $"{capLabel} cap reached ({capLimit}); further changes are only counted");
        }

        /// <summary>
        /// Records what the watcher's bounded buffer had to refuse. The watcher cannot add to the
        /// report itself, so the count is forwarded here and folded into the same accounting the
        /// ledger cap uses.
        /// </summary>
        private void NoteFileBufferOverflow(int count)
        {
            if (count <= 0) return;

            _dropped += count;
            _truncated = true;
            if (_fileCapNoted) return;

            _fileCapNoted = true;
            AddSessionEventRaw(SessionEventNames.FileChangesTruncated,
                $"fileChange buffer cap reached ({AssetImportWatcher.PendingCapacity}); " +
                $"{count} operations dropped before they reached the session");
        }

        private void AddSessionEventRaw(string name, string detail)
        {
            _sessionEvents.Add(new SessionEvent
            {
                name = ChangeText.Clamp(name, 64),
                detail = ChangeText.Clamp(detail, ChangeText.MaxPathChars),
                timestampUtc = ChangeText.Now(),
            });
            _dirty = true;
        }

        // ---- File intake ---- //

        private void ScanFiles()
        {
            if (!_options.WatchFiles) return;

            if (_useAssetCallbacks)
            {
                List<FileSystemDiffWatcher.DetectedChange> buffered = AssetImportWatcher.Drain();
                int overflowed = AssetImportWatcher.TakeOverflowCount();
                foreach (var note in AssetImportWatcher.DrainNotes())
                    AddSessionEvent(note.Key, note.Value);

                if (overflowed > 0) NoteFileBufferOverflow(overflowed);

                bool sawReload = _pendingObservedAfterReload && buffered.Count > 0;
                if (buffered.Count > 0) _pendingObservedAfterReload = false;

                ApplyFileBatch(buffered, sawReload);
                // The cap and its accounting live in ApplyFileBatch, exactly as for the scan
                // source; the watcher only buffers.
                return;
            }

            if (_fileWatcher == null) return;

            // Scan never throws: it reports an unreadable tree through LastError and returns no
            // changes, so the baseline survives and the report does not invent deletions.
            List<FileSystemDiffWatcher.DetectedChange> diffs = _fileWatcher.Scan();

            string scanError = _fileWatcher.LastError;
            if (!string.IsNullOrEmpty(scanError))
            {
                if (!_fileScanFailureNoted)
                {
                    _fileScanFailureNoted = true;
                    AddSessionEvent(SessionEventNames.FilesScanFailed, scanError);
                }
                return;
            }

            _fileScanFailureNoted = false;

            bool observedAfterReload = _pendingObservedAfterReload && diffs.Count > 0;
            if (diffs.Count > 0) _pendingObservedAfterReload = false;

            ApplyFileBatch(diffs, observedAfterReload);
        }

        /// <summary>
        /// Applies one tick of file observations as a single transaction.
        ///
        /// The directory scan only ever sees the state at the moment it looks, so a file that is
        /// added and deleted between two scans never exists as far as it is concerned. Applying
        /// callback operations one at a time broke that equivalence: an add and a delete for the
        /// same path each consumed a cap slot and each incremented droppedChanges, so a batch that
        /// netted to nothing reported two drops and truncated=true where the scan reported none.
        /// Merging by canonical path first, and deciding the caps on the merged result, restores it.
        /// </summary>
        private void ApplyFileBatch(List<FileSystemDiffWatcher.DetectedChange> diffs,
            bool observedAfterReload)
        {
            if (diffs == null || diffs.Count == 0) return;

            var net = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < diffs.Count; i++)
            {
                FileSystemDiffWatcher.DetectedChange diff = diffs[i];
                string path = diff.Path;
                if (string.IsNullOrEmpty(path) || _options.ShouldIgnorePath(path)) continue;

                if (!net.TryGetValue(path, out string accumulated))
                {
                    net[path] = diff.Operation;
                    continue;
                }

                // A null accumulator means this batch already netted the path away; anything that
                // arrives afterwards starts over from "absent".
                if (accumulated == null)
                {
                    net[path] = diff.Operation == ChangeOps.Delete ? null : diff.Operation;
                    continue;
                }

                net[path] = ChangeOps.Merge(accumulated, diff.Operation);
            }

            foreach (var pair in net)
            {
                string path = pair.Key;
                string incoming = pair.Value;

                _files.TryGetValue(path, out var existing);

                if (incoming == null)
                {
                    // The batch's own transitions cancelled out, which says nothing about what the
                    // session already owes. A path whose Delete row is already in the ledger has to
                    // keep it: the file is still absent relative to the session baseline, and the
                    // scan source keeps reporting that Delete, so dropping the row here makes the
                    // two sources disagree and loses the change the consumer still has to apply.
                    continue;
                }

                if (existing != null)
                {
                    string merged = ChangeOps.Merge(existing.operation, incoming);
                    if (merged == null)
                    {
                        // Added earlier in the session, gone now: nothing observable survives.
                        _files.Remove(path);
                    }
                    else
                    {
                        existing.operation = merged;
                        existing.timestampUtc = ChangeText.Now();
                        if (observedAfterReload) existing.observedAfterReload = true;
                    }
                    _dirty = true;
                    continue;
                }

                // Only a path entering the ledger can exceed a cap: rows that are already there
                // have been paid for, and merging into them must not be charged again.
                if (_files.Count >= _options.MaxFileChanges)
                {
                    Drop(SessionEventNames.FileChangesTruncated, "fileChange",
                        _options.MaxFileChanges, fileCap: true);
                    continue;
                }

                if (TotalCount >= _options.MaxChanges)
                {
                    Drop(SessionEventNames.Degraded, "change", _options.MaxChanges, fileCap: false);
                    continue;
                }

                _files[path] = new FileChange
                {
                    path = ChangeText.Clamp(path, ChangeText.MaxPathChars),
                    guid = LookupGuid(path),
                    assetType = LookupAssetType(path),
                    operation = incoming,
                    timestampUtc = ChangeText.Now(),
                    observedAfterReload = observedAfterReload,
                };
                _dirty = true;
            }
        }

        private static string LookupGuid(string path)
        {
            try { return AssetDatabase.AssetPathToGUID(path) ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        private static string LookupAssetType(string path)
        {
            try
            {
                Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                return type != null ? type.Name : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // ---- Carrier / report ---- //

        private void SaveCarrier(bool force)
        {
            if (_state == ChangesFeedState.Idle) return;

            double now = EditorApplication.timeSinceStartup;
            if (!force && (!_dirty || now - _carryStamp < CarryIntervalSeconds)) return;
            _carryStamp = now;
            _dirty = false;

            var carriedLedger = new List<CarriedPropertyEntry>();
            foreach (var pair in _propertyLedger)
            {
                foreach (var property in pair.Value.Values)
                {
                    if (property == null || string.IsNullOrEmpty(property.path)) continue;
                    carriedLedger.Add(new CarriedPropertyEntry
                    {
                        key = pair.Key,
                        path = property.path,
                        from = property.from,
                        to = property.to,
                        fromFp = property.fromFingerprint,
                        toFp = property.toFingerprint,
                        valueOmitted = property.valueOmitted,
                    });
                }
            }

            var carriedTargets = new List<CarriedPropertyTarget>(_propertyMeta.Count);
            foreach (var pair in _propertyMeta)
            {
                PropertyBatch meta = pair.Value;
                if (meta == null) continue;
                carriedTargets.Add(new CarriedPropertyTarget
                {
                    key = pair.Key,
                    operation = meta.operation,
                    targetKind = meta.targetKind,
                    targetPath = meta.targetPath,
                    objectPath = meta.objectPath,
                    objectName = meta.objectName,
                    componentType = meta.componentType,
                    objectInstanceId = meta.objectInstanceId,
                    componentInstanceId = meta.componentInstanceId,
                });
            }

            var state = new ChangesFeedCarriedState
            {
                editorInstanceId = ChangesFeedIdentity.Current,
                sessionId = _sessionId,
                sequence = _sequence,
                resumeCount = _resumeCount,
                startedAtUtcTicks = _startedAtUtc.Ticks,
                expiresAtUtcTicks = _expiresAtUtc.Ticks,
                frozen = _state == ChangesFeedState.Frozen,
                // Absolute deadline: EditorApplication.timeSinceStartup keeps running across a
                // domain reload, but a wall-clock deadline survives even a fresh process view.
                frozenReleaseUtcTicks = _state == ChangesFeedState.Frozen
                    ? DateTime.UtcNow.Ticks + (long)(Math.Max(0d,
                        _frozenReleaseStamp - EditorApplication.timeSinceStartup) * TimeSpan.TicksPerSecond)
                    : 0L,
                stopReason = _stopReason,
                truncated = _truncated,
                // Integrity flags have to cross the reload too: a restored report that claims to
                // be complete after dropping entries is worse than one that says it is partial.
                propertiesTruncated = _propertiesTruncated,
                degraded = _degraded,
                baselineRebuilt = _baselineRebuilt,
                fingerprintSalt = _fingerprintSalt,
                droppedChanges = _dropped,
                options = _options,
                files = _files.Values.ToArray(),
                objectChanges = _objectChanges.ToArray(),
                sessionEvents = _sessionEvents.ToArray(),
                // Only a restore reads the path set, and a restore only follows a domain reload,
                // which a force save always precedes. Exporting it on every periodic carry meant
                // re-serializing the whole Assets/ path list every two seconds for nothing.
                baseline = !force
                    ? null
                    : (_useAssetCallbacks
                        ? AssetImportWatcher.ExportPaths()
                        : (_fileWatcher != null ? _fileWatcher.ExportBaseline() : null)),
                baselineDropped = false,
                propertyLedger = carriedLedger.ToArray(),
                propertyTargets = carriedTargets.ToArray(),
            };

            ChangesFeedCarrier.Save(state, _options.MaxCarriedBytes);
        }

        private void FlushNow()
        {
            if (_state != ChangesFeedState.Recording) return;

            // Unity publishes Undo.postprocessModifications when the undo record is flushed, which
            // normally happens at the end of the frame. A human who changes a field and then
            // immediately asks the agent ends the turn inside that same frame, so the edit that
            // made them speak is the one edit the report would miss. Force the flush first.
            Undo.FlushUndoRecordObjects();

            ScanFiles();
            if (_sceneWatcher != null)
            {
                _sceneWatcher.FlushPending();
                // Anything the undo stream could not describe (a whole-object snapshot, e.g. a
                // Material colour dismissed without a per-property record) is only visible as a
                // dirty asset. Collect it while the watcher still owns the session baseline.
                _sceneWatcher.CollectDirtyAssetEdits();
                _propertiesTruncated |= _sceneWatcher.PropertiesTruncated;
            }
            ApplyPropertyLedger();
        }

        private ChangesFeedReport BuildReport(string reason)
        {
            DateTime stoppedAt = DateTime.UtcNow;
            // Peek and auto-stop reach here without a flush; property edits buffered for this
            // window must still land in the report.
            ApplyPropertyLedger();

            var files = _files.Values.OrderBy(f => f.path, StringComparer.Ordinal).ToArray();

            // A file written outside Unity has no GUID until it is imported. Retry once at
            // report time so late imports still get their metadata.
            foreach (var file in files)
            {
                if (string.IsNullOrEmpty(file.guid)) file.guid = LookupGuid(file.path);
                if (string.IsNullOrEmpty(file.assetType)) file.assetType = LookupAssetType(file.path);
            }

            var objects = _objectChanges.ToArray();
            var events = _sessionEvents.ToArray();

            var summary = new ChangeSummary
            {
                fileAdd = CountFiles(files, ChangeOps.Add),
                fileModify = CountFiles(files, ChangeOps.Modify),
                fileDelete = CountFiles(files, ChangeOps.Delete),
                objectCreate = CountObjects(objects, ChangeOps.ObjectCreate),
                objectDestroy = CountObjects(objects, ChangeOps.ObjectDestroy),
                componentAdd = CountObjects(objects, ChangeOps.ComponentAdd),
                componentRemove = CountObjects(objects, ChangeOps.ComponentRemove),
                objectModify = CountObjects(objects, ChangeOps.ObjectModify),
                reparent = CountObjects(objects, ChangeOps.Reparent),
                prefabInstanceUpdated = CountObjects(objects, ChangeOps.PrefabInstanceUpdated),
                assetModify = CountObjects(objects, ChangeOps.AssetModify),
                totalChanges = files.Length + objects.Length,
                truncated = _truncated,
                droppedChanges = _dropped,
                propertyChanges = CountProperties(objects),
                propertiesTruncated = _propertiesTruncated,
            };

            var report = new ChangesFeedReport
            {
                recorder = new RecorderIdentity
                {
                    editorInstanceId = ChangesFeedIdentity.Current,
                    sessionId = _sessionId,
                    sequence = _sequence,
                    resumeCount = _resumeCount,
                },
                startedAtUtc = ChangeText.Utc(_startedAtUtc),
                expiresAtUtc = ChangeText.Utc(_expiresAtUtc),
                stoppedAtUtc = reason == StopReasons.Peek ? string.Empty : ChangeText.Utc(stoppedAt),
                durationSeconds = Math.Round(Math.Max(0d, (stoppedAt - _startedAtUtc).TotalSeconds), 3),
                autoStopped = reason == StopReasons.DurationLimit,
                stopReason = reason,
                integrity = new IntegrityInfo
                {
                    baselineRebuilt = _baselineRebuilt,
                    degraded = _degraded || (_sceneWatcher != null && _sceneWatcher.Degraded),
                    observedAfterReload = files.Count(f => f.observedAfterReload),
                },
                project = new ProjectInfo
                {
                    editorVersion = Application.unityVersion,
                    activeScene = SafeActiveScenePath(),
                    openScenes = SafeOpenScenePaths(),
                },
                summary = summary,
                files = files,
                objectChanges = objects,
                sessionEvents = events,
            };

            return report;
        }

        private static int CountFiles(FileChange[] files, string operation)
        {
            int count = 0;
            foreach (var file in files) if (file.operation == operation) count++;
            return count;
        }

        private static int CountObjects(ObjectChange[] objects, string operation)
        {
            int count = 0;
            foreach (var change in objects) if (change.operation == operation) count++;
            return count;
        }

        private static int CountProperties(ObjectChange[] objects)
        {
            int count = 0;
            foreach (var change in objects)
            {
                if (change.properties == null) continue;
                count += change.properties.Length;
            }
            return count;
        }

        private static string SafeActiveScenePath()
        {
            try
            {
                Scene scene = EditorSceneManager.GetActiveScene();
                return scene.IsValid() ? scene.path : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static string[] SafeOpenScenePaths()
        {
            var paths = new List<string>();
            try
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    if (scene.isLoaded && !string.IsNullOrEmpty(scene.path)) paths.Add(scene.path);
                }
            }
            catch (Exception)
            {
            }
            return paths.ToArray();
        }
    }
}
#endif
