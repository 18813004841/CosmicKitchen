using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityTcp.Editor.Tools;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Pulls commands out of the native inbound queue on a dedicated fetch thread and sorts them
    /// into two queues: one drained by the editor main thread (Unity-API commands — the vast
    /// majority) and one executed immediately on a dedicated background worker thread (commands
    /// whose handling touches no Unity API, currently <c>manage_job</c>).
    ///
    /// Fetching off the main thread takes the native dequeue out of the frame budget; the
    /// background executor is what lets a client query, detach, or cancel a job even while the
    /// main thread is busy running it — the whole point of <see cref="JobControl"/> and
    /// <see cref="JobRegistry"/>.
    ///
    /// The pump also owns the fast-fail path for a main thread that cannot drain its queue:
    /// either a modal dialog (see <see cref="DialogWatcher"/>) or, since the no-dialog stall
    /// watchdog, a main thread frozen inside long synchronous work — a heavy script, a menu
    /// operation, a pixel loop — with no dialog up. While the pump runs it stamps a
    /// main-thread heartbeat on every editor update tick; the fetch loop escalates once the
    /// heartbeat has been stale past <see cref="StallThresholdMs"/>, answering queued and
    /// incoming main-thread commands with a stall reason that carries a snapshot of the
    /// in-flight jobs (see <see cref="WatchMainThreadStall"/>).
    ///
    /// The pump owns the only callers of <c>NTB_TryDequeueCommand</c> while it runs (the shared
    /// inbound buffer in NativeUnityTcpBridgeHost is not thread-safe); the bridge's direct-poll
    /// path is only a fallback for when the pump could not start. Both paths go through
    /// <see cref="GatedTryDequeue"/>, which serializes every native dequeue — the one hole in
    /// the single-owner story is a fetch thread abandoned by a timed-out Stop join that is
    /// still stuck inside the native call, and the gate is what keeps the next generation (or
    /// the fallback) from dequeuing concurrently with it. Threads die with the domain,
    /// so the bridge stops the pump on beforeAssemblyReload and on Stop, and starts it again on
    /// the next Start. Anything still queued when the pump stops is answered with an error so no
    /// native request is left hanging.
    /// </summary>
    public static class BackgroundCommandPump
    {
        public delegate bool TryDequeueDelegate(out ulong requestId, out string commandText);

        private sealed class Pumped
        {
            public ulong  RequestId;
            public string Text;
        }

        private const int FetchIdleSleepMs  = 5;
        private const int WorkerWaitMs      = 100;
        // Must outlast the longest legitimate block inside a background command — the macOS
        // click marshal wait (3 s) plus its grace wait (1 s) in DialogWatcher — so Stop does
        // not abandon a healthy worker mid-command and let it run into the domain unload.
        private const int StopJoinTimeoutMs = 5000;

        // One generation of pump threads. Each Start creates a fresh Control, and both loops
        // run against THAT instance's flag — never shared static state — so a thread abandoned
        // by a timed-out Join exits at its next flag check instead of being revived by a later
        // Start. Until that check it may still be INSIDE the native dequeue, which is why every
        // dequeue also goes through _dequeueGate below.
        private sealed class Control
        {
            public volatile bool Running = true;
        }

        // Serializes every caller of the native dequeue (the shared inbound buffer is not
        // thread-safe). A fetch thread abandoned by a timed-out Stop join may still be stuck
        // inside NTB_TryDequeueCommand; while it holds this gate, the next generation's fetch
        // thread and the bridge's direct-poll fallback skip dequeuing instead of racing it.
        private static readonly object _dequeueGate = new object();

        private static readonly ConcurrentQueue<Pumped> _mainQueue       = new ConcurrentQueue<Pumped>();
        private static readonly ConcurrentQueue<Pumped> _backgroundQueue = new ConcurrentQueue<Pumped>();
        private static readonly AutoResetEvent _backgroundSignal = new AutoResetEvent(false);

        private static Thread _fetchThread;
        private static Thread _workerThread;
        private static volatile Control _control;   // null ⇔ pump stopped

        private static TryDequeueDelegate    _tryDequeue;
        private static Action<ulong, string> _backgroundHandler;
        private static Action<ulong, string> _respondError;
        // Like _respondError, but for failures whose "code" field must be a stable token
        // (see Response.ErrorWithCode): the pump hands over code and message separately and
        // the binding serializes the envelope exactly once. Sending that envelope through
        // _respondError instead would copy the serialized JSON into the outer envelope's
        // message/code/error text fields — the token would never reach the client intact.
        private static Action<ulong, string, string> _respondErrorWithCode;

        // While non-null, the editor main thread is known to be blocked by a modal dialog (see
        // DialogWatcher): commands destined for the main-thread queue are answered immediately
        // with this reason instead of being queued behind a frozen editor loop. Background
        // commands (manage_job / manage_dialog) keep flowing — they are the way out.
        // Writers: the DialogWatcher probe thread while running, and StopCore's terminal
        // cleanup (main thread, after the pump threads are joined) — not a single-writer
        // field; the no-lock reasoning relies on volatile writes plus the Stop ordering.
        private static volatile string _dialogBlockedReason;

        // While non-null, the main-thread heartbeat has been stale past StallThresholdMs with
        // no dialog up (see WatchMainThreadStall): the same fast-fail, but with the stall
        // reason. Writers: the fetch thread while running (its loop checks control.Running
        // before each watchdog pass, so an abandoned generation stops writing after its flag
        // check), and StopCore's terminal cleanup (main thread, after the pump threads are
        // joined); the next generation's first watchdog tick clears anything a late write
        // could leave, so a restarted pump always measures from its own start.
        private static volatile string _stallBlockedReason;

        // The single reason the fetch loop fast-fails main-thread commands with. The dialog
        // reason outranks the stall reason while both are set: a click instruction is strictly
        // more actionable than the generic stall text. Two volatile reads are not atomic as a
        // pair — a probe that sets the dialog reason between them can leave a command answered
        // with the stall text while a dialog is up (window: one probe poll, ~300 ms); both
        // texts carry the retry guidance, so the mismatch is cosmetic and self-heals.
        private static string BlockedReason => _dialogBlockedReason ?? _stallBlockedReason;

        // Main-thread liveness heartbeat for the stall watchdog, stamped on every editor update
        // tick while the pump runs (Start hooks StampMainThreadHeartbeat; StopCore removes it).
        // A volatile int read/write is atomic, and unchecked TickCount subtraction stays correct
        // across the counter's ~24.9-day wraparound.
        private static volatile int _lastMainThreadTick;
        private static int _stallReasonBuiltAt;

        // The no-dialog stall threshold must exceed the editor's slowest legitimate single-tick
        // stall — a long import, a script compilation, an unfocused editor's throttled loop —
        // so healthy work is never rejected; a real freeze crosses it within half a minute and
        // every later second is pure client-side waiting (Benchmark 0010: three 300 s timeouts
        // inside one ~17-minute no-dialog freeze). A rare >30 s compile crosses it too; the
        // stall answer still tells the client how to watch and retry, so the cost of a false
        // positive is one round trip. Internal settable so tests can shrink it.
        internal static int StallThresholdMs { get; set; } = 30_000;

        // While escalated, the stall reason is rebuilt on this cadence so its elapsed figure
        // and in-flight job snapshot stay honest for commands arriving minutes into a freeze.
        // Internal settable so tests can shrink it.
        internal static int StallReasonRebuildMs { get; set; } = 5_000;

        public static bool IsRunning => _control != null;

        /// <summary>
        /// True while main-thread commands are fast-failing — either a modal dialog or a
        /// no-dialog stall holds the reason.
        /// </summary>
        public static bool IsMainThreadBlocked => BlockedReason != null;

        /// <summary>Fetched-but-not-yet-executed commands across both queues.</summary>
        public static int QueuedCount => _mainQueue.Count + _backgroundQueue.Count;

        /// <summary>
        /// Starts the fetch and worker threads. <paramref name="backgroundHandler"/> runs on the
        /// worker thread and must not touch Unity APIs; <paramref name="respondError"/> answers a
        /// command that was fetched but will never execute (pump stop, handler crash).
        ///
        /// With <paramref name="stampHeartbeatOnUpdate"/> (the default) the pump also hooks its
        /// main-thread heartbeat onto <see cref="EditorApplication.update"/> for exactly as long
        /// as it runs — the liveness signal the fetch loop's stall watchdog escalates on. Tests
        /// pass false and drive the heartbeat by hand through
        /// <see cref="StampMainThreadHeartbeat"/> instead.
        /// </summary>
        public static void Start(
            TryDequeueDelegate tryDequeue,
            Action<ulong, string> backgroundHandler,
            Action<ulong, string> respondError,
            Action<ulong, string, string> respondErrorWithCode,
            bool stampHeartbeatOnUpdate = true)
        {
            if (_control != null) return;

            // The fetch thread classifies alias commands through ListTools; guarantee
            // the catalog (and its alias map) is published before any thread can ask
            // for it. [InitializeOnLoadMethod] ordering is not deterministic, so the
            // hand-off itself enforces the dependency. Main thread only — the load
            // resolves its path through a main-thread-only editor API.
            ListTools.EnsureLoaded();

            _tryDequeue           = tryDequeue           ?? throw new ArgumentNullException(nameof(tryDequeue));
            _backgroundHandler    = backgroundHandler    ?? throw new ArgumentNullException(nameof(backgroundHandler));
            _respondError         = respondError         ?? throw new ArgumentNullException(nameof(respondError));
            _respondErrorWithCode = respondErrorWithCode ?? throw new ArgumentNullException(nameof(respondErrorWithCode));

            // The stall watchdog measures from the pump's own start, not from process start;
            // StopCore resets the escalation fields, so a restarted pump begins unblocked.
            _lastMainThreadTick = Environment.TickCount;
            _stallReasonBuiltAt = 0;

            var control = new Control();
            var fetch  = new Thread(() => FetchLoop(control))  { Name = "Codely.BackgroundCommandPump.Fetch",  IsBackground = true };
            var worker = new Thread(() => WorkerLoop(control)) { Name = "Codely.BackgroundCommandPump.Worker", IsBackground = true };
            try
            {
                fetch.Start();
                worker.Start();
            }
            catch (Exception ex)
            {
                // Roll back so IsRunning stays false and the bridge's direct-poll fallback
                // engages. A fetch thread that did start must be stopped first — it must not
                // keep dequeuing native alongside the main thread's direct polling.
                control.Running = false;
                _backgroundSignal.Set();
                Join(fetch);
                Join(worker);
                CodelyLogger.LogWarning(
                    $"[BackgroundCommandPump] Failed to start pump threads: {ex.Message}; falling back to direct polling.");
                return;
            }
            _fetchThread  = fetch;
            _workerThread = worker;
            _control = control;

            // The pump's own liveness stamp: one editor update tick == one heartbeat, hooked and
            // removed with the pump's lifecycle (StopCore unconditionally removes it, so an
            // abandoned generation cannot leave a stray stamp behind). Main thread only — both
            // Start and Stop run on the main thread.
            EditorApplication.update -= StampMainThreadHeartbeat;
            if (stampHeartbeatOnUpdate)
                EditorApplication.update += StampMainThreadHeartbeat;
        }

        /// <summary>
        /// Stops both threads, then fails every command still queued with <paramref name="reason"/>
        /// so its native request is not left hanging. Main thread only (joins the threads). Called
        /// before the native server stops — the error responses still need the listener.
        /// </summary>
        public static void Stop(string reason) => StopCore(reason, respond: true);

        public static void StopForReload() => StopCore(null, respond: false);

        private static void StopCore(string reason, bool respond)
        {
            var control = _control;
            if (control != null)
            {
                _control = null;
                control.Running = false;
                _backgroundSignal.Set();
                Join(_fetchThread);
                Join(_workerThread);
                _fetchThread  = null;
                _workerThread = null;
            }
            // Unhook the heartbeat even when this generation never hooked it or the control
            // object is already gone (a background StopForReload ran first) — idempotent, and
            // it clears any stamp a stopped generation would otherwise keep refreshing.
            // Main thread only: Stop runs there in production, and a StopForReload that
            // arrives from elsewhere needs no unhook — the domain reload tears the whole
            // subscription list down anyway (the same reason threads must be joined there).
            if (MainThreadHelper.IsMainThread)
                EditorApplication.update -= StampMainThreadHeartbeat;
            _dialogBlockedReason = null;
            _stallBlockedReason  = null;
            if (respond)
                DrainWithError(reason);
            else
                ClearQueues();
        }

        /// <summary>
        /// Marks the main thread as blocked by a modal dialog (non-null <paramref name="reason"/>)
        /// or unblocked (null). While blocked, every command destined for the main-thread queue —
        /// including those already waiting in it — is answered immediately with the reason instead
        /// of sitting behind a frozen editor loop; the reason tells the client how to unblock
        /// (click the dialog via manage_dialog) and to retry. Background-eligible commands are
        /// unaffected. Callable from any thread — the <see cref="DialogWatcher"/> probe drives
        /// it once per poll while a dialog is up, so commands that race the block are swept on the
        /// next poll.
        /// </summary>
        public static void SetMainThreadBlocked(string reason)
        {
            _dialogBlockedReason = reason;
            if (reason == null) return;

            // While a dialog reason is live it IS the effective reason (it outranks a stall
            // escalation), so sweeping with BlockedReason here is sweeping with it.
            SweepMainQueue(BlockedReason);
        }

        /// <summary>
        /// Stamps the main-thread liveness heartbeat. Runs on the editor main thread — the pump's
        /// own update hook does it every tick (see <see cref="Start"/>); the fetch loop's stall
        /// watchdog clears its escalation as soon as the heartbeat resumes.
        /// </summary>
        public static void StampMainThreadHeartbeat()
            => _lastMainThreadTick = Environment.TickCount;

        // ---- no-dialog stall watchdog -------------------------------------- //

        // Answers every command waiting in the main queue with the given reason: a main thread
        // that cannot run update ticks will never drain it. Callable from any thread (the
        // DialogWatcher probe or the fetch loop's watchdog); the ConcurrentQueue hands each
        // command to exactly one sweeper, and best-effort responses never throw back.
        private static void SweepMainQueue(string reason)
        {
            while (_mainQueue.TryDequeue(out Pumped cmd))
            {
                try { _respondError?.Invoke(cmd.RequestId, reason); }
                catch { /* best effort — never throw into the watcher or the watchdog */ }
            }
        }

        // Runs on the fetch thread, once per loop iteration (~5 ms while idle): escalates into
        // the fast-fail path once the main-thread heartbeat has been stale past the threshold
        // with no dialog live, clears the moment the heartbeat resumes, and rebuilds the reason
        // on a slow cadence so commands arriving deep into a freeze see honest figures. Only
        // this thread writes _stallBlockedReason, and the dialog reason is a separate volatile
        // written only by the watcher probe — no lock is needed between them.
        private static void WatchMainThreadStall()
        {
            int staleMs = unchecked(Environment.TickCount - _lastMainThreadTick);
            if (staleMs <= StallThresholdMs)
            {
                // Heartbeat fresh: clear any escalation from a previous stale window.
                if (_stallBlockedReason != null)
                    _stallBlockedReason = null;
                return;
            }

            if (_stallBlockedReason != null
                && unchecked(Environment.TickCount - _stallReasonBuiltAt) < StallReasonRebuildMs)
                return; // escalated, and the reason is fresh enough

            int stalledSeconds = Math.Max(1, staleMs / 1000);
            _stallBlockedReason = BuildStallBlockedReason(stalledSeconds);
            _stallReasonBuiltAt = Environment.TickCount;

            // A frozen main thread also freezes every runner Tick, so a job whose execution
            // budget expired during the freeze cannot fire its own timeout. Deliver those
            // answers here, from the fetch thread, so the client hears the timeout at the
            // moment it happened instead of a degraded late answer after recovery.
            TimeoutOverdueJobs();

            // Sweep with the EFFECTIVE reason: a live dialog reason (clickable, actionable)
            // outranks the stall text even though both are true, and a command that raced the
            // escalation is still waiting in the queue.
            SweepMainQueue(BlockedReason);
        }

        // Delivers the timeout answer for registered jobs whose deadline (DeadlineUtcTicks)
        // is already in the past, and detaches them so a late-finishing runner cannot
        // double-answer the request. Runs on the fetch thread inside the stall watchdog;
        // every read it makes (JobRegistry snapshot, handle deadline, TryDetach) is
        // documented thread-safe. Internal sub-jobs are covered by the Detached skip:
        // exec_* inner jobs launch detached, so the branch below never reaches them.
        // Jobs without a deadline are untouched.
        private static void TimeoutOverdueJobs()
        {
            List<JobRegistry.IJobHandle> jobs;
            try { jobs = JobRegistry.Snapshot(); }
            catch { return; } // best effort — never break the watchdog loop

            long nowUtc = DateTime.UtcNow.Ticks;
            foreach (var handle in jobs)
            {
                long? deadline = null;
                try { deadline = handle.DeadlineUtcTicks; }
                catch { continue; }
                if (deadline == null || deadline.Value > nowUtc)
                    continue; // in budget, or no deadline
                if (handle.Detached)
                    continue; // already answered by a detach ack

                // The budget expired while the main thread is frozen: the work could not be
                // stopped from here (its runner owns it), so the honest stop state is
                // StillRunning — the JobOutcomes code says exactly that, with the watchdog
                // context and the late-result collection pointer in the message.
                string jobName = handle.Name;
                string jobId = handle.JobId;
                string reason =
                    $"{JobOutcomes.TimeoutPrefix}. Job '{jobName}' (job id {jobId}) exceeded its " +
                    $"execution budget while the editor main thread was unresponsive, so this " +
                    $"timeout was delivered by the stall watchdog rather than the job's own " +
                    $"runner. The work could not be stopped: it may still finish once the main " +
                    $"thread recovers, and its result will then be collectable via manage_job " +
                    $"(action 'status', job_id '{jobId}').";
                try
                {
                    // Claim FIRST (single-answer gate): a watchdog timeout must be the one
                    // and only answer on the original request. The gate also makes the
                    // runner's late finish store the outcome in DetachedJobs for polling
                    // instead of racing a second frame onto this request. Request-less jobs
                    // (tests) claim too — a claimed gate is what routes their late finish
                    // into DetachedJobs, so the pending marker below is never left dangling.
                    if (!handle.TryClaimDeliveryForWatchdog())
                        continue; // someone else (client detach / runner finish) answered first

                    // Mark the job pending-detached so manage_job status reports it as a
                    // detached, still-running job (the runner's late Finish/StoreJson will
                    // replace the marker with the completed outcome). TryDetach is NOT used:
                    // with the gate already claimed it would fail without marking anything.
                    DetachedJobs.MarkPending(handle.JobId, handle.Name);

                    // The binding serializes the ErrorWithCode envelope exactly once: the
                    // stable JobOutcomes token rides the "code" field, the watchdog context
                    // the "message". The token seam is mandatory — the text seam
                    // (_respondError) copies its whole argument into code/error and would
                    // destroy the token clients branch on.
                    if (handle.RequestId != 0)
                        _respondErrorWithCode(handle.RequestId, JobOutcomes.TimedOutStillRunningCode, reason);
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning(
                        $"[BackgroundCommandPump] Failed to deliver overdue-job timeout for '{jobName}': {ex.Message}");
                }
            }
        }

        // Builds the no-dialog stall fast-fail answer: what is wrong (the main thread has been
        // unresponsive for how long), what happened to this command (NOT executed), what is
        // observable (a bounded snapshot of the in-flight jobs — a job with recent progress
        // means busy, not frozen), and how to recover (manage_job answers from a background
        // thread; retry once the main thread recovers). Wire command names only, matching the
        // dialog-blocked texts in DialogWatcher.
        private static string BuildStallBlockedReason(int stalledSeconds)
        {
            return
                $"The Unity editor main thread has been unresponsive for about {stalledSeconds} s " +
                "and no actionable dialog is open (a self-closing progress popup, such as a long " +
                "compile or import, may still be up), so this command was NOT executed. " +
                DescribeInFlightJobs() +
                "manage_job and manage_dialog still answer from a background thread: use manage_job " +
                "(action 'list') to inspect or cancel in-flight jobs, then retry this command after " +
                "the main thread recovers.";
        }

        // Compact, bounded summary of the in-flight jobs for the stall reason. Thread-safe:
        // JobRegistry and the handles' progress snapshots publish thread-safe state — the same
        // read manage_job's list performs on the background executor. Internal sub-jobs are
        // skipped (their parent reports for them); past the first few, a count only.
        private static string DescribeInFlightJobs()
        {
            List<JobRegistry.IJobHandle> jobs;
            try { jobs = JobRegistry.Snapshot(); }
            catch { return "In-flight job snapshot unavailable. "; }

            var visible = jobs.Where(j => j.ParentJobId == null).ToList();
            if (visible.Count == 0)
                return "No bridge job is in flight — the stall is outside job execution (or before it). ";

            var parts = new List<string>();
            foreach (var handle in visible.Take(3))
            {
                string progress = null;
                try
                {
                    var snapshot = handle.Progress;
                    if (snapshot != null)
                    {
                        progress = $"elapsed {snapshot.ElapsedSeconds:0.#} s";
                        if (snapshot.SecondsSinceProgress.HasValue)
                            progress += $", no progress for {snapshot.SecondsSinceProgress.Value:0.#} s";
                    }
                }
                catch { /* best effort: the snapshot must never fail the reason */ }
                parts.Add(progress == null
                    ? $"[{handle.Name} request_id={handle.RequestId}]"
                    : $"[{handle.Name} request_id={handle.RequestId} {progress}]");
            }
            string more = visible.Count > 3 ? $" (+{visible.Count - 3} more)" : "";
            return $"In-flight job(s): {string.Join("; ", parts)}{more}. ";
        }

        /// <summary>
        /// Runs <paramref name="tryDequeue"/> under the shared native-dequeue gate; the only
        /// legitimate way to call the native dequeue. Returns false without dequeuing when the
        /// gate is held — an abandoned fetch thread still stuck inside the native call — so the
        /// caller just retries later instead of stacking up behind a hung native call.
        /// </summary>
        public static bool GatedTryDequeue(TryDequeueDelegate tryDequeue, out ulong requestId, out string commandText)
        {
            requestId   = 0;
            commandText = null;
            if (tryDequeue == null || !Monitor.TryEnter(_dequeueGate)) return false;
            try { return tryDequeue(out requestId, out commandText); }
            finally { Monitor.Exit(_dequeueGate); }
        }

        /// <summary>Main-thread drain: one queued main-thread command per call, FIFO.</summary>
        public static bool TryDequeueForMainThread(out ulong requestId, out string commandText)
        {
            if (_mainQueue.TryDequeue(out var cmd))
            {
                requestId   = cmd.RequestId;
                commandText = cmd.Text;
                return true;
            }
            requestId   = 0;
            commandText = null;
            return false;
        }

        // ---- routing ---------------------------------------------------- //

        // Command types whose whole surface is safe off the main thread: manage_job touches
        // only thread-safe job-control state, and manage_dialog (click) reaches a dialog that
        // is blocking the main thread — running it there is the point. Catalog aliases of
        // these types are equally eligible: the pump classifies before the dispatch's alias
        // resolution runs, so it must canonicalize on its own.
        private static readonly string[] BackgroundTypes = { "manage_job", "manage_dialog" };

        /// <summary>
        /// True when the command may run on the background worker instead of the main thread
        /// (see <see cref="BackgroundTypes"/>); catalog aliases of those types count too.
        /// Anything malformed routes to the main thread, which produces the proper error
        /// response.
        /// </summary>
        internal static bool RunsInBackground(string commandText)
        {
            if (string.IsNullOrEmpty(commandText)) return false;

            try
            {
                // Decide from the parsed type only — the same alias map the dispatch
                // pre-step uses, so an alias and its canonical type route identically.
                // Raw-text marker scans are deliberately avoided: a legally escaped
                // alias ("d\u0069alog") carries no plain marker and must still reach
                // the background executor.
                string type = ListTools.ResolveTypeAlias(JObject.Parse(commandText)["type"]?.ToString());
                foreach (string background in BackgroundTypes)
                {
                    if (string.Equals(type, background, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        // ---- threads ---------------------------------------------------- //

        private static void FetchLoop(Control control)
        {
            while (control.Running)
            {
                // A throw from the watchdog's job-snapshot reads (handler properties are outside
                // its inner try blocks) must not kill the fetch thread: the pump would keep
                // "running" with a dead fetcher and silently stop serving commands. Contain it
                // like the dequeue failure below — skip this tick, log, keep pumping.
                try { WatchMainThreadStall(); }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"[BackgroundCommandPump] Stall watchdog failed: {ex.Message}");
                }

                bool got;
                ulong requestId = 0;
                string text = null;
                try { got = GatedTryDequeue(_tryDequeue, out requestId, out text); }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"[BackgroundCommandPump] Dequeue failed: {ex.Message}");
                    got = false;
                }

                if (!got)
                {
                    Thread.Sleep(FetchIdleSleepMs);
                    continue;
                }

                var cmd = new Pumped { RequestId = requestId, Text = text };
                if (RunsInBackground(text))
                {
                    _backgroundQueue.Enqueue(cmd);
                    _backgroundSignal.Set();
                }
                else
                {
                    // A blocked main thread will never drain its queue — answer right away with
                    // the how-to-unblock reason (dialog) or the stall reason instead of letting
                    // the request hang behind a frozen editor loop.
                    string blocked = BlockedReason;
                    if (blocked != null)
                    {
                        try { _respondError(cmd.RequestId, blocked); }
                        catch { /* best effort */ }
                    }
                    else
                    {
                        _mainQueue.Enqueue(cmd);
                    }
                }
            }
        }

        private static void WorkerLoop(Control control)
        {
            while (control.Running)
            {
                _backgroundSignal.WaitOne(WorkerWaitMs);

                // An item already handed to the handler finishes, but stop prevents the worker
                // from starting another queued item. Ordinary stop answers it; reload stop leaves
                // native to restore its lease.
                while (control.Running && _backgroundQueue.TryDequeue(out var cmd))
                {
                    try { _backgroundHandler(cmd.RequestId, cmd.Text); }
                    catch (Exception ex)
                    {
                        CodelyLogger.LogWarning($"[BackgroundCommandPump] Background command failed: {ex.Message}");
                        try { _respondError(cmd.RequestId, $"Background command failed: {ex.Message}"); }
                        catch { /* respondError must not kill the worker */ }
                    }
                }
            }
        }

        private static void Join(Thread thread)
        {
            if (thread == null) return;
            try
            {
                if (!thread.Join(StopJoinTimeoutMs))
                    CodelyLogger.LogWarning(
                        $"[BackgroundCommandPump] '{thread.Name}' did not stop within {StopJoinTimeoutMs} ms; abandoning it.");
            }
            catch { /* joining a dead thread is fine */ }
        }

        private static void DrainWithError(string reason)
        {
            if (_respondError == null) return;
            while (_mainQueue.TryDequeue(out Pumped cmd) || _backgroundQueue.TryDequeue(out cmd))
            {
                try { _respondError(cmd.RequestId, reason); }
                catch { /* best effort — the listener may already be gone */ }
            }
        }

        private static void ClearQueues()
        {
            while (_mainQueue.TryDequeue(out _)) { }
            while (_backgroundQueue.TryDequeue(out _)) { }
        }
    }
}
