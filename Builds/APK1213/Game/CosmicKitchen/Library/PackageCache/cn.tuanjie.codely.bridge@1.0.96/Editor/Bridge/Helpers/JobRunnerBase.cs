using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityTcp.Editor.Native;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Shared lifecycle for the async job runners: an in-flight job registry, the per-frame tick
    /// loop, timeout, cancellation, and the requestId → NativeUnityTcpBridgeHost.EnqueueResponse
    /// delivery. Subclasses implement only the one differing step — <see cref="Advance"/> — which
    /// polls a Task or MoveNexts a coroutine.
    ///
    /// Everything runs on the editor main thread (Tick is called once per editor frame from the
    /// top-level command loop) — except detach, which <see cref="JobControl"/> may apply from any
    /// thread through the <see cref="JobRegistry"/> handle enrolled here. The handle touches only
    /// thread-safe state (the JobContext delivery gate, DetachedJobs, the native response queue),
    /// never this runner's job list. Cancel requests are queued in JobControl and applied here at
    /// tick time. Jobs are runtime-only and are NOT persisted across domain reloads.
    /// </summary>
    public abstract class JobRunnerBase
    {
        public const int DefaultTimeoutSeconds = 300;

        internal static bool HasReachedExecutionDeadline(long deadlineTimestamp)
            => deadlineTimestamp != 0 && System.Diagnostics.Stopwatch.GetTimestamp() >= deadlineTimestamp;

        /// <summary>Result of advancing a job one step.</summary>
        protected enum Step
        {
            Running,    // still in flight — keep ticking
            Finished,   // done — respond to the client and drop it
            HandedOff,  // another runner took ownership — drop it, it will respond
        }

        protected sealed class Job
        {
            public JobContext Ctx;
            public object     Work;      // Task or IEnumerator
            public double     Deadline;  // EditorApplication.timeSinceStartup; 0 = no timeout

            public bool TimedOut => Ctx.ExecutionDeadlineTimestamp.HasValue
                ? Ctx.ExecutionDeadlineReached
                : Deadline > 0 && EditorApplication.timeSinceStartup > Deadline;
        }

        // The JobRegistry face of a runtime job: detach goes through the JobContext delivery
        // gate, so it is safe from any thread and can never double-answer the request.
        private sealed class Handle : JobRegistry.IJobHandle
        {
            private readonly JobContext _ctx;
            private readonly string _runner;
            // The enrolled wall-clock deadline as UTC ticks (0 = none): published so the
            // stall watchdog can see a task/coroutine job's budget expire while the main
            // thread is frozen. Written once at Enroll before Register.
            private readonly long _deadlineUtcTicks;

            public Handle(JobContext ctx, string runner, long deadlineUtcTicks = 0)
            {
                _ctx = ctx;
                _runner = runner;
                _deadlineUtcTicks = deadlineUtcTicks;
            }

            public string JobId       => _ctx.JobId;
            public ulong  RequestId   => _ctx.RequestId;
            public string Name        => _ctx.Name;
            public string Runner      => _runner;
            public bool   Detached    => _ctx.Detached;
            public string ParentJobId => _ctx.ParentJobId;
            public long?  DeadlineUtcTicks => _deadlineUtcTicks == 0
                ? (long?)null
                : _deadlineUtcTicks;

            // Task/coroutine jobs have no phases; elapsed time comes from a creation stamp that
            // is safe to read from the background executor.
            public JobProgress Progress => new JobProgress
            {
                ElapsedSeconds = JobProgress.SecondsSince(_ctx.CreatedAtUtcTicks),
            };

            public bool TryDetach(string reason, out string error)
            {
                if (!_ctx.TryClaimRequestDelivery())
                {
                    error = _ctx.Detached
                        ? "Job is already detached."
                        : "Job already completed — its request has been answered.";
                    return false;
                }

                _ctx.MarkDetached();
                DetachedJobs.MarkPending(_ctx);

                error = null;
                if (_ctx.RequestId == 0) return true;  // no live native request to ack (tests)
                CodelyLogger.Log($"[JobRunner] detaching job '{_ctx.Name}' with '{reason}': {_ctx.RequestId}");
                try { NativeUnityTcpBridgeHost.EnqueueResponse(_ctx.RequestId, _ctx.ToDetachedResponseJson(reason)); }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"[JobRunner] Failed to ack detach for '{_ctx.Name}': {ex.Message}");
                }
                return true;
            }

            // Watchdog claim (see the interface doc): the same single-answer gate TryDetach
            // uses, claimed WITHOUT sending any ack — the stall watchdog enqueues its own
            // timeout answer after a successful claim, so this must not emit a frame.
            // Marking detached mirrors TryDetach's post-claim state (manage_job reports the
            // job as detached while its late outcome is collectable) and satisfies
            // MarkDetached's contract: the caller must have claimed the gate first.
            public bool TryClaimDeliveryForWatchdog()
            {
                if (!_ctx.TryClaimRequestDelivery())
                    return false;
                _ctx.MarkDetached();
                return true;
            }
        }

        private readonly List<Job> _jobs = new List<Job>();

        // True only while Tick's loop runs; main-thread only, like everything that touches _jobs.
        private bool _inTick;

        // Apply reentrant cancellation as soon as the current job has finished its step.
        private bool _cancelAllPending;
        private string _pendingCancelReason;
        private bool _pendingCancelDomainReload;
        private Action _afterPendingCancelAll;

        /// <summary>Registry label for jobs enrolled here: "task" or "coroutine".</summary>
        protected abstract string RunnerName { get; }

        /// <summary>
        /// Creates a job/context bound to a native request id, with a name for the response.
        /// When <paramref name="detached"/> is true the finished job is memorized for later
        /// polling instead of being sent on the request (see <see cref="DetachedJobs"/>).
        /// </summary>
        public JobContext CreateJob(ulong requestId, string name, bool detached = false)
            => new JobContext(requestId, name, detached);

        protected void Enroll(JobContext ctx, object work, int timeoutSeconds)
        {
            if (ctx == null)  throw new ArgumentNullException(nameof(ctx));
            if (work == null) throw new ArgumentNullException(nameof(work));

            _jobs.Add(new Job
            {
                Ctx = ctx,
                Work = work,
                Deadline = !ctx.ExecutionDeadlineTimestamp.HasValue && timeoutSeconds > 0
                    ? EditorApplication.timeSinceStartup + timeoutSeconds
                    : 0,
            });

            // Deadline as UTC ticks for the stall watchdog's off-main-thread reads (the
            // Tick-based TimedOut above cannot fire while the main thread is frozen).
            // Mirrors the TimedOut semantics exactly: when the caller declared a script
            // budget (ExecutionDeadlineTimestamp), that budget is the only deadline —
            // including its 0 sentinel, which means an explicitly unlimited budget
            // (HasReachedExecutionDeadline skips 0), so the watchdog must see nothing.
            long deadlineUtcTicks;
            if (ctx.ExecutionDeadlineTimestamp.HasValue && ctx.ExecutionDeadlineTimestamp.Value != 0)
            {
                long utcNow = DateTime.UtcNow.Ticks;
                long remainingStopwatchTicks = ctx.ExecutionDeadlineTimestamp.Value - Stopwatch.GetTimestamp();
                // Stopwatch ticks are frequency-dependent (100 ns each only on Windows QPC;
                // Mono's monotonic clock counts nanoseconds), so convert through seconds
                // rather than adding raw ticks onto a DateTime stamp.
                double remainingSeconds = (double)remainingStopwatchTicks / Stopwatch.Frequency;
                if (remainingSeconds <= 0)
                    deadlineUtcTicks = utcNow - 1; // already expired: one tick in the past
                else
                {
                    // Clamp in double BEFORE the cast: a never-expire sentinel (long.MaxValue)
                    // must stay in the far future, not overflow the sum negative — which
                    // would read as "already expired" and fake a timeout.
                    double maxRemaining = DateTime.MaxValue.Ticks - utcNow;
                    double remainingUtcTicks = Math.Min(remainingSeconds * TimeSpan.TicksPerSecond, maxRemaining);
                    deadlineUtcTicks = utcNow + (long)remainingUtcTicks;
                }
            }
            else if (!ctx.ExecutionDeadlineTimestamp.HasValue && timeoutSeconds > 0)
            {
                deadlineUtcTicks = DateTime.UtcNow.Ticks + (long)timeoutSeconds * TimeSpan.TicksPerSecond;
            }
            else
            {
                deadlineUtcTicks = 0;
            }

            if (ctx.Detached) DetachedJobs.MarkPending(ctx);
            // Registering under an already-known JobId overwrites — that is what a hand-off
            // between runners relies on (same ctx, new owner).
            JobRegistry.Register(new Handle(ctx, RunnerName, deadlineUtcTicks));
        }

        /// <summary>Advance one job by one step. Implemented per runner (Task vs coroutine).</summary>
        protected abstract Step Advance(Job job);

        /// <summary>
        /// What the job's work will be doing once the runner drops it — called when a timeout or
        /// cancel ends the job, before <see cref="Cleanup"/>. A coroutine runner stops its work;
        /// an awaited Task keeps going unless it has already completed.
        /// </summary>
        protected virtual JobStopState StopStateOf(Job job) => JobStopState.Unknown;

        /// <summary>
        /// Releases a job's work when it leaves the registry (finished, faulted, timed out, or
        /// cancelled). Coroutine jobs override this to Dispose their enumerators — a C# iterator's
        /// finally blocks run ONLY on Dispose, never on a caught throw, so without this the
        /// enumerator's cleanup (e.g. dropping a log-capture subscription) would never execute.
        /// Base is a no-op; Task jobs need no disposal (disposing an in-flight Task throws).
        /// </summary>
        protected virtual void Cleanup(Job job) { }

        /// <summary>
        /// Called once per editor frame from the top-level loop: advances every job by one step
        /// and enqueues the response for any that finished (or timed out / threw / was cancelled
        /// through <see cref="JobControl"/>).
        ///
        /// <see cref="CancelAll(string, bool)"/> called by the current job takes effect
        /// after that job's step and before another job advances.
        /// </summary>
        public void Tick()
        {
            if (_inTick) return;

            _inTick = true;
            try
            {
                for (int i = _jobs.Count - 1; i >= 0 && !_cancelAllPending; i--)
                {
                    var job = _jobs[i];

                    // Cross-thread cancel requests are applied here, at tick time, so the runner's
                    // state is only ever touched from the main thread. (Detach needs no tick — it
                    // goes through the registry handle immediately.)
                    if (JobControl.TryTakeCancel(job.Ctx.JobId, out string cancelReason))
                    {
                        job.Ctx.SetError(JobOutcomes.Canceled(cancelReason ?? "Job canceled.", SafeStopState(job)));
                        Remove(i, job);
                        SafeCleanup(job);
                        Finalize(job.Ctx);
                        continue;
                    }

                    Step step = Step.Finished;
                    bool timedOut = job.TimedOut;
                    Exception failure = null;
                    if (!timedOut)
                    {
                        try { step = Advance(job); }
                        catch (Exception ex) { failure = ex; }
                        timedOut = step != Step.HandedOff && job.Ctx.ExecutionDeadlineReached;
                    }
                    if (timedOut)
                    {
                        var stopState = SafeStopState(job);
                        job.Ctx.SetError(JobOutcomes.TimedOut(stopState));
                        if (stopState == JobStopState.StillRunning)
                        {
                            try { job.Ctx.ObserveStillRunningTimeout?.Invoke(); }
                            catch (Exception ex)
                            {
                                CodelyLogger.LogWarning($"[JobRunner] Failed to observe the timed-out '{job.Ctx.Name}' job: {ex.Message}");
                            }
                        }
                        step = Step.Finished;
                    }
                    if (step == Step.Running) continue;

                    // A handed-off job now belongs to another runner, which has re-registered the
                    // same job id — removing the registry entry here would tear down its handle.
                    _jobs.RemoveAt(i);
                    if (step == Step.HandedOff) continue;

                    JobRegistry.Unregister(job.Ctx.JobId);
                    // Dispose the work (runs the coroutine's finally blocks) before finalizing so any
                    // cleanup it performs — e.g. releasing a log-capture subscription — happens now.
                    SafeCleanup(job, timedOut ? null : failure);
                    Finalize(job.Ctx);
                }
            }
            finally
            {
                _inTick = false;
                if (_cancelAllPending)
                {
                    _cancelAllPending = false;
                    var afterDrain = _afterPendingCancelAll;
                    _afterPendingCancelAll = null;
                    CancelAll(_pendingCancelReason, _pendingCancelDomainReload, afterDrain);
                }
            }
        }

        /// <summary>
        /// Fails and responds to every in-flight job — e.g. on play-mode exit, server stop, or
        /// domain reload — so no client request is left hanging. With
        /// <paramref name="domainReload"/> the work dies with the domain, so the outcome says it
        /// was interrupted rather than guessing whether a Task keeps running.
        ///
        /// When called from the active job, cancellation waits for its step to finish
        /// before clearing the job list.
        /// </summary>
        public void CancelAll(string reason = "Operation canceled.", bool domainReload = false)
            => CancelAll(reason, domainReload, null);

        internal void CancelAll(string reason, bool domainReload, Action afterDrain)
        {
            if (_inTick)
            {
                _cancelAllPending = true;
                _pendingCancelReason = reason;
                _pendingCancelDomainReload = domainReload;
                _afterPendingCancelAll += afterDrain;
                return;
            }

            var snapshot = _jobs.ToArray();
            _jobs.Clear();
            foreach (var job in snapshot)
            {
                JobRegistry.Unregister(job.Ctx.JobId);
                job.Ctx.SetError(domainReload
                    ? JobOutcomes.InterruptedByReload(reason)
                    : JobOutcomes.Canceled(reason, SafeStopState(job)));
                SafeCleanup(job);
                Finalize(job.Ctx);
            }
            afterDrain?.Invoke();
        }

        private JobStopState SafeStopState(Job job)
        {
            try { return StopStateOf(job); }
            catch { return JobStopState.Unknown; }
        }

        private void Remove(int index, Job job)
        {
            _jobs.RemoveAt(index);
            JobRegistry.Unregister(job.Ctx.JobId);
        }

        // Cleanup must never throw into the tick loop or the cancel sweep — a user coroutine's
        // finally block could raise. Swallow and log so one bad job can't strand the others.
        private void SafeCleanup(Job job, Exception failure = null)
        {
            job.Ctx.ObserveStillRunningTimeout = null;
            try { Cleanup(job); }
            catch (Exception ex) { CodelyLogger.LogWarning($"[JobRunner] Cleanup failed: {ex.Message}"); }

            // A failing child coroutine may release its parent's finally block here. Format
            // the failure after that release so the script's capture includes cleanup logs.
            if (failure != null)
            {
                object error = null;
                try { error = job.Ctx.FormatExecutionFailure?.Invoke(failure); }
                catch { /* Failure formatting must not interrupt job cleanup or delivery. */ }
                job.Ctx.SetError(error ?? Response.Error(SafeError(failure)));
            }

            // A job may own resources before its work is advanced for the first time.
            var cleanup = job.Ctx.CompletionCleanup;
            job.Ctx.CompletionCleanup = null;
            job.Ctx.FormatExecutionFailure = null;
            try { cleanup?.Invoke(); }
            catch (Exception ex) { CodelyLogger.LogWarning($"[JobRunner] Completion cleanup failed: {ex.Message}"); }
        }

        // Deliver a finished job. The single-delivery gate decides where the outcome goes: if the
        // original request is still unanswered this claims it and responds now; otherwise — the
        // job launched detached, or a mid-flight detach (possibly from another thread) got there
        // first — the outcome is memorized for polling. Exactly one of the two ever happens.
        private static void Finalize(JobContext ctx)
        {
            try
            {
                if (ctx.TryClaimRequestDelivery())
                    NativeUnityTcpBridgeHost.EnqueueResponse(ctx.RequestId, ctx.ToResponseJson(), ctx.CommandType);
                else
                    DetachedJobs.Store(ctx);
            }
            catch (Exception ex)
            {
                // Delivery must never throw into the tick loop or the cancel sweep — the other
                // jobs still need their turn, and this one is already out of the registry.
                CodelyLogger.LogWarning($"[JobRunner] Failed to deliver '{ctx.Name}' result: {ex.Message}");
            }
        }

        // Reading Exception.StackTrace can itself throw on Mono when the stack passes through
        // async state machines — read it defensively.
        internal static string SafeError(Exception e)
        {
            if (e == null) return "Unknown error.";
            string trace;
            try { trace = e.StackTrace; } catch { trace = "(stack trace unavailable)"; }
            return $"{e.Message}\n{trace}";
        }
    }
}
