using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codely.Newtonsoft.Json;
using UnityEditor;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Memo store for detached jobs. A detached job does not respond on its original request —
    /// the client early-returns with the job id and polls later. While running, the job sits in
    /// <see cref="_pending"/>; when it finishes, the runner moves it to <see cref="_completed"/>
    /// (holding its response JSON). Clients read it with <see cref="Peek"/>, as often as they
    /// like until it expires; an outer Bridge job collecting its inner job's outcome takes it
    /// once with <see cref="Check"/>.
    ///
    /// Entries are held as plain strings and mirrored into SessionState, so they survive a domain
    /// reload — a <see cref="StepJobRunner"/> job outlives the domain it started in, and its result
    /// has to still be collectable afterwards. Jobs from the runtime-only runners do not survive
    /// the reload themselves, but the error outcome recorded when they were cancelled does.
    ///
    /// Thread-safe: a mid-flight detach (see <see cref="JobControl"/>) marks a job pending from
    /// whatever thread requested it, and <c>manage_job.status</c> polls from the background command
    /// executor — including while the main thread is blocked. All state is guarded by one lock and
    /// the TTL clock is <see cref="Environment.TickCount"/> (readable off the main thread, unlike
    /// the editor session clock). SessionState is main-thread only, so mutations just mark the
    /// store dirty; the main thread persists via <see cref="FlushIfDirty"/> (called once per editor
    /// frame and on beforeAssemblyReload). The store must be first touched on the main thread —
    /// guaranteed by the [InitializeOnLoad] bridge/runner initializers — so Load and the reload
    /// hook run there.
    ///
    /// Completed entries and running script timeout observations have separate retention limits.
    /// Nothing survives an editor restart, which clears SessionState.
    /// </summary>
    public static class DetachedJobs
    {
        public enum Status
        {
            Unknown,   // no such job id (never existed, already collected, or expired)
            Pending,   // still running
            Complete,  // finished — result returned (removed only by Check)
        }

        private sealed class Completed
        {
            public string Json;    // the response JSON to hand back to the client
            public int    AtTick;  // Environment.TickCount at the latest status update
            public long   Seq;     // store order; breaks ties between results stored in the same tick
        }

        // guarded by _gate; restored past the highest persisted value on Load
        private static long _seq;

        private static readonly object _gate = new object();

        // jobId → job name; guarded by _gate
        private static readonly Dictionary<string, string> _pending = new Dictionary<string, string>();
        private static readonly Dictionary<string, Completed> _completed = new Dictionary<string, Completed>();
        // Public script job id to its outcome after an execution timeout. A null Json means
        // the Task is still running. Keep these separate from outcomes the parent must take.
        private static readonly Dictionary<string, Completed> _scriptTimeouts = new Dictionary<string, Completed>();
        private static bool _dirty;
        private static int _lastPruneTick;

        /// <summary>
        /// The longest a finished outcome stays readable through <see cref="Peek"/>. It is an upper
        /// bound, not a promise: see <see cref="MaxCompletedResults"/>.
        /// </summary>
        public const int CompletedTtlSeconds = 300;

        /// <summary>
        /// Client reads no longer remove an outcome, so the store keeps at most this many finished
        /// results; storing one more drops the oldest even if its <see cref="CompletedTtlSeconds"/>
        /// have not run out. The public contract (manage_job, the catalog, the CLI tool text)
        /// states both bounds.
        /// </summary>
        public const int MaxCompletedResults = 64;
        internal const int RunningScriptTimeoutTtlSeconds = 300;
        internal const int MaxRunningScriptTimeouts = 64;
        private const int IdlePruneIntervalMs = 1000;
        private const string SessionKeyPending   = "Codely_DetachedJobs_Pending";
        private const string SessionKeyCompleted = "Codely_DetachedJobs_Completed";
        private const string SessionKeyScriptTimeouts = "Codely_DetachedJobs_ScriptTimeouts";

        static DetachedJobs()
        {
            Load();
            // Mutations from non-main threads can't persist themselves; make sure whatever is
            // dirty at reload time still gets written before the domain goes down.
            AssemblyReloadEvents.beforeAssemblyReload -= FlushIfDirty;
            AssemblyReloadEvents.beforeAssemblyReload += FlushIfDirty;
        }

        /// <summary>
        /// No-op whose only purpose is forcing the static constructor — whose Load() reads
        /// SessionState, a main-thread-only API — to run on the caller's thread. Call from the
        /// main thread before any background thread (the command pump's worker) can be the
        /// store's first toucher; a background-thread first touch would throw inside Load,
        /// silently starting from an empty store.
        /// </summary>
        internal static void EnsureLoaded() { }

        /// <summary>Records a detached job as running. Called when the runner enrolls it.</summary>
        internal static void MarkPending(JobContext ctx) => MarkPending(ctx.JobId, ctx.Name);

        /// <summary>
        /// Same, keyed directly by id — used for mid-flight detaches (see <see cref="JobControl"/>),
        /// which may run on any thread. If the job's outcome is already stored (the detach lost a
        /// race against completion), the pending marker is skipped so the result is not shadowed.
        /// </summary>
        internal static void MarkPending(string jobId, string name)
        {
            if (string.IsNullOrEmpty(jobId)) return;
            lock (_gate)
            {
                if (_completed.ContainsKey(jobId)) return;
                _pending[jobId] = name;
                _dirty = true;
            }
        }

        /// <summary>Memorizes a finished detached job's outcome until the client collects it.</summary>
        internal static void Store(JobContext ctx) => StoreJson(ctx.JobId, ctx.ToResponseJson());

        /// <summary>
        /// Memorizes an already-serialized outcome. Used by <see cref="StepJobRunner"/>, whose jobs
        /// carry their outcome across domain reloads as JSON rather than as a live object.
        /// </summary>
        internal static void StoreJson(string jobId, string responseJson, bool requiresScriptTimeoutObservation = false)
        {
            if (string.IsNullOrEmpty(jobId)) return;

            lock (_gate)
            {
                _pending.Remove(jobId);
                _dirty = true;
                if (requiresScriptTimeoutObservation)
                {
                    // The detached reply can arrive after its Task observation was dropped.
                    // A still-running timeout reply is not a new public completion.
                    PruneLocked();
                    if (!_scriptTimeouts.ContainsKey(jobId)) return;
                }
                _completed[jobId] = new Completed { Json = responseJson, AtTick = Environment.TickCount, Seq = ++_seq };
                PruneLocked();
            }
        }

        internal static void RememberScriptTimeout(string jobId, string json)
        {
            if (string.IsNullOrEmpty(jobId)) return;
            lock (_gate)
                StoreScriptTimeoutLocked(jobId, json);
        }

        internal static void ObserveTimedOutScriptTask(string jobId, Task task)
        {
            if (string.IsNullOrEmpty(jobId)) return;
            Completed observation;
            lock (_gate)
                observation = StoreScriptTimeoutLocked(jobId, null);

            try
            {
                task.ContinueWith(finished => FinishTimedOutScriptTask(jobId, observation, finished),
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
            catch (ObjectDisposedException)
            {
                // A caller may dispose its Task once it has finished.
                FinishTimedOutScriptTask(jobId, observation, task);
            }
        }

        internal static bool HasObservedScriptTimeout(string jobId)
        {
            if (string.IsNullOrEmpty(jobId)) return false;
            lock (_gate)
            {
                PruneLocked();
                return _scriptTimeouts.ContainsKey(jobId);
            }
        }

        private static Completed StoreScriptTimeoutLocked(string jobId, string json)
        {
            var entry = new Completed { Json = json, AtTick = Environment.TickCount, Seq = ++_seq };
            _scriptTimeouts[jobId] = entry;
            PruneLocked();
            _dirty = true;
            return entry;
        }

        private static void FinishTimedOutScriptTask(string jobId, Completed observation, Task task)
        {
            var exception = task.Exception?.InnerException;
            string detail = task.IsCanceled ? "Its Task was canceled."
                : exception == null ? null : $"Its Task ended with {exception.GetType().Name}.";
            var outcome = JobOutcomes.TimedOut(JobStopState.Finished, detail);
            lock (_gate)
            {
                PruneLocked();
                if (_scriptTimeouts.TryGetValue(jobId, out var current) && ReferenceEquals(current, observation))
                    StoreScriptTimeoutLocked(jobId, JsonConvert.SerializeObject(outcome));
            }
        }

        /// <summary>
        /// Client poll: looks up a detached job by id without consuming it. A finished outcome
        /// stays readable until it expires (<see cref="CompletedTtlSeconds"/>) or is pushed out by
        /// newer results (<see cref="MaxCompletedResults"/>), so a client whose
        /// reply was lost — or that asks twice — gets the same result again. Thread-safe —
        /// <c>manage_job.status</c> runs on the background executor.
        /// </summary>
        public static Status Peek(string jobId, out string responseJson)
        {
            responseJson = null;
            if (string.IsNullOrEmpty(jobId)) return Status.Unknown;

            lock (_gate)
            {
                PruneLocked();
                if (_scriptTimeouts.TryGetValue(jobId, out var observed))
                {
                    responseJson = observed.Json;
                    return responseJson == null ? Status.Pending : Status.Complete;
                }
                if (_completed.TryGetValue(jobId, out var completed))
                {
                    responseJson = completed.Json;
                    return Status.Complete;
                }
                return _pending.ContainsKey(jobId) ? Status.Pending : Status.Unknown;
            }
        }

        /// <summary>
        /// Single collection, for the Bridge's own orchestration: an outer job takes its inner
        /// job's outcome exactly once and forwards it. On <see cref="Status.Complete"/> the
        /// response JSON is returned and the entry removed. Clients read through
        /// <see cref="Peek"/> instead, so they can never take an outcome its owner still needs.
        /// </summary>
        public static Status Check(string jobId, out string responseJson)
        {
            responseJson = null;
            if (string.IsNullOrEmpty(jobId)) return Status.Unknown;

            lock (_gate)
            {
                PruneLocked();
                if (_completed.TryGetValue(jobId, out var completed))
                {
                    responseJson = completed.Json;
                    _completed.Remove(jobId);
                    _dirty = true;
                    return Status.Complete;
                }
                return _pending.ContainsKey(jobId) ? Status.Pending : Status.Unknown;
            }
        }

        /// <summary>
        /// Fails every pending entry whose job id is not in <paramref name="aliveJobIds"/>. Called
        /// by <see cref="StepJobRunner"/> once per domain init: pending markers persist, but only
        /// step jobs survive a reload, so anything else left pending died with the old domain and
        /// would otherwise poll as <see cref="Status.Pending"/> forever.
        /// </summary>
        internal static void ReconcilePending(ICollection<string> aliveJobIds)
        {
            lock (_gate)
            {
                var orphans = _pending.Where(kv => !aliveJobIds.Contains(kv.Key)).ToList();
                if (orphans.Count == 0) return;

                foreach (var orphan in orphans)
                {
                    _pending.Remove(orphan.Key);
                    _completed[orphan.Key] = new Completed
                    {
                        Json = JsonConvert.SerializeObject(Response.Error(
                            $"Job '{orphan.Value}' did not survive the domain reload.")),
                        AtTick = Environment.TickCount,
                    };
                }
                _dirty = true;
            }
            FlushIfDirty(); // domain init runs on the main thread — persist right away
        }

        // Unchecked subtraction stays correct across TickCount wraparound (~24.9 days).
        private static void PruneLocked()
        {
            int now = Environment.TickCount;
            _lastPruneTick = now;
            if (_completed.Count == 0 && _scriptTimeouts.Count == 0) return;

            foreach (var key in _completed.Where(entry => IsExpired(now, entry.Value, CompletedTtlSeconds))
                         .Select(entry => entry.Key).ToList())
            {
                _completed.Remove(key);
                _dirty = true;
            }
            PruneScriptTimeoutsLocked(now);

            if (_completed.Count + _scriptTimeouts.Count <= MaxCompletedResults) return;

            // Script observations own the public status. A pending Task has no finished
            // result, and its detached handoff is a second record for the same public id.
            var finished = _completed.Where(entry => !_scriptTimeouts.ContainsKey(entry.Key))
                .Concat(_scriptTimeouts.Where(entry => entry.Value.Json != null))
                .ToList();
            int excess = finished.Count - MaxCompletedResults;
            if (excess <= 0) return;
            var oldest = finished
                .OrderByDescending(entry => unchecked(now - entry.Value.AtTick))
                .ThenBy(entry => entry.Value.Seq)
                .Take(excess)
                .ToList();
            foreach (var entry in oldest)
            {
                _completed.Remove(entry.Key);
                _scriptTimeouts.Remove(entry.Key);
            }
            _dirty = true;
        }

        private static bool IsExpired(int now, Completed entry, int ttlSeconds)
            => unchecked((uint)(now - entry.AtTick)) >= (uint)ttlSeconds * 1000;

        private static void PruneScriptTimeoutsLocked(int now)
        {
            if (_scriptTimeouts.Count == 0) return;
            foreach (var key in _scriptTimeouts.Where(entry => IsExpired(now, entry.Value,
                         entry.Value.Json == null ? RunningScriptTimeoutTtlSeconds : CompletedTtlSeconds))
                         .Select(entry => entry.Key).ToList())
                ForgetScriptTimeoutLocked(key);

            if (_scriptTimeouts.Count <= MaxRunningScriptTimeouts) return;
            foreach (var key in _scriptTimeouts.Where(entry => entry.Value.Json == null)
                         .OrderByDescending(entry => entry.Value.Seq).Skip(MaxRunningScriptTimeouts)
                         .Select(entry => entry.Key).ToList())
                ForgetScriptTimeoutLocked(key);
        }

        private static void ForgetScriptTimeoutLocked(string jobId)
        {
            _scriptTimeouts.Remove(jobId);
            // The public observation owns this id. Its earlier detached handoff may still
            // say the Task was running, so expire both records together.
            _completed.Remove(jobId);
            _dirty = true;
        }

        /// <summary>Test seam: empties the store (pending markers and finished outcomes).</summary>
        internal static void Clear()
        {
            lock (_gate)
            {
                _pending.Clear();
                _completed.Clear();
                _scriptTimeouts.Clear();
                _dirty = true;
            }
        }

        // ---- persistence ---------------------------------------------------- //

        /// <summary>
        /// Persists the store when anything changed since the last flush. Main thread only
        /// (SessionState); called once per editor frame from the command loop and on
        /// beforeAssemblyReload.
        /// </summary>
        public static void FlushIfDirty()
        {
            string pendingJson = null;
            string completedJson = null;
            string scriptTimeoutsJson = null;
            int pendingCount, completedCount, scriptTimeoutsCount;

            lock (_gate)
            {
                // Remove stale observations even when nobody polls status. The editor calls
                // this every frame, so a clean store only needs a periodic expiry sweep.
                if (unchecked((uint)(Environment.TickCount - _lastPruneTick)) >= IdlePruneIntervalMs)
                    PruneLocked();
                if (!_dirty) return;
                pendingCount = _pending.Count;
                completedCount = _completed.Count;
                scriptTimeoutsCount = _scriptTimeouts.Count;
                try
                {
                    if (pendingCount > 0)   pendingJson   = JsonConvert.SerializeObject(_pending);
                    if (completedCount > 0) completedJson = JsonConvert.SerializeObject(_completed);
                    if (scriptTimeoutsCount > 0) scriptTimeoutsJson = JsonConvert.SerializeObject(_scriptTimeouts);
                }
                catch (Exception ex)
                {
                    // _dirty stays set so the next flush retries — clearing it here would
                    // silently pin SessionState at a stale snapshot until the next mutation.
                    CodelyLogger.LogWarning($"[DetachedJobs] Failed to serialize jobs: {ex.Message}");
                    return;
                }
                _dirty = false;
            }

            try
            {
                WriteOrErase(SessionKeyPending, pendingCount, pendingJson);
                WriteOrErase(SessionKeyCompleted, completedCount, completedJson);
                WriteOrErase(SessionKeyScriptTimeouts, scriptTimeoutsCount, scriptTimeoutsJson);
            }
            catch (Exception ex)
            {
                CodelyLogger.LogWarning($"[DetachedJobs] Failed to persist jobs: {ex.Message}");
                lock (_gate) _dirty = true;   // retry on the next flush
            }
        }

        private static void WriteOrErase(string key, int count, string json)
        {
            if (count == 0) SessionState.EraseString(key);
            else            SessionState.SetString(key, json);
        }

        private static void Load()
        {
            try
            {
                var pending = Read<Dictionary<string, string>>(SessionKeyPending);
                var completed = Read<Dictionary<string, Completed>>(SessionKeyCompleted);
                var scriptTimeouts = Read<Dictionary<string, Completed>>(SessionKeyScriptTimeouts);
                lock (_gate)
                {
                    if (pending != null)
                        foreach (var kv in pending) _pending[kv.Key] = kv.Value;
                    if (completed != null)
                    {
                        int now = Environment.TickCount;
                        foreach (var kv in completed)
                        {
                            // An entry persisted by an older build (which stamped a different
                            // field) deserializes with AtTick = 0, and TickCount counts from
                            // boot — PruneLocked would expire it instantly, losing a result
                            // that was never collected. Restart its TTL instead.
                            if (kv.Value.AtTick == 0)
                            {
                                kv.Value.AtTick = now;
                                _dirty = true;   // persist the restamp so the TTL survives the next reload
                            }
                            _completed[kv.Key] = kv.Value;
                            if (kv.Value.Seq > _seq) _seq = kv.Value.Seq;
                        }
                    }
                    if (scriptTimeouts != null)
                    {
                        int now = Environment.TickCount;
                        foreach (var kv in scriptTimeouts)
                        {
                            _scriptTimeouts[kv.Key] = kv.Value;
                            if (kv.Value.Seq > _seq) _seq = kv.Value.Seq;
                        }
                        // An older snapshot may contain too many or already expired observations.
                        // Apply the running limit before turning surviving observations into results.
                        PruneScriptTimeoutsLocked(now);
                        foreach (var outcome in _scriptTimeouts.Values)
                        {
                            if (outcome.Json != null) continue;
                            outcome.Json = JsonConvert.SerializeObject(JobOutcomes.InterruptedByReload(
                                "The script's Task was still running when the editor domain reloaded."));
                            outcome.AtTick = now;
                            _dirty = true;
                        }
                    }
                    PruneLocked();
                }
            }
            catch (Exception ex)
            {
                CodelyLogger.LogWarning($"[DetachedJobs] Failed to read persisted jobs: {ex.Message}");
            }
        }

        private static T Read<T>(string key) where T : class
        {
            string json = SessionState.GetString(key, null);
            return string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<T>(json);
        }
    }
}
