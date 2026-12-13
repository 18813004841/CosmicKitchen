using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using UnityEditor;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Drives coroutines to completion on the editor loop, one MoveNext per frame — except
    /// for physics-step waits in Play Mode, which resume from the player loop
    /// (see <see cref="PlayerLoopPhaseHook"/>), and end-of-frame waits in Play Mode, which resume
    /// at Unity's native end of frame (see <see cref="EndOfFrameProxy"/>). A coroutine
    /// cannot return a value, so it reports its outcome through the JobContext handed to it
    /// (<c>ctx.SetResult(Response)</c> / <c>ctx.SetError(Response)</c>). Result and Error are optional
    /// Response objects — null means the runner synthesizes a Response from the job name.
    ///
    /// Supported yields:
    /// <list type="bullet">
    ///   <item><see cref="IEnumerator"/> / non-string <see cref="IEnumerable"/> — nested until complete</item>
    ///   <item><see cref="WaitForSeconds"/> — scaled time in Play Mode; editor clock otherwise</item>
    ///   <item><see cref="CustomYieldInstruction"/> — <c>keepWaiting</c>
    ///     (covers <see cref="WaitForSecondsRealtime"/>, <see cref="WaitUntil"/>, <see cref="WaitWhile"/>)</item>
    ///   <item><see cref="AsyncOperation"/> — waits until <c>isDone</c>, including scene and resource operations</item>
    ///   <item><see cref="WaitForFixedUpdate"/> — Play Mode: after the next physics step, once per
    ///     step; Edit Mode: fails the job (no physics steps run, it could never resume)</item>
    ///   <item><see cref="WaitForEndOfFrame"/> — Play Mode: Unity's own end of the current frame,
    ///     after every camera and editor view has rendered, so screen reads see this frame; at
    ///     most once per frame. In batch mode, which has no views, late in the player loop
    ///     instead; with views too while the Game View does not render, once Unity has stopped
    ///     running native end-of-frame waits for a few frames. Edit Mode: one editor frame</item>
    ///   <item>Either of the two Play Mode waits fails the job while Play Mode is paused, since
    ///     frames do not advance then and the wait could only end by timing out; the code after
    ///     the yield does not run</item>
    ///   <item>null — one editor frame</item>
    /// </list>
    ///
    /// Disposal: every enumerator the runner drives is released exactly once. One that completes
    /// normally is disposed the moment Pump pops it off the stack; one still suspended when the
    /// job ends (fault, timeout, cancel, play-mode exit) is disposed by the job cleanup. A
    /// disposal failure is a logged warning, never the job's outcome.
    ///
    /// Usage:
    ///   var ctx = CoroutineRunner.CreateJob(requestId, "manage_input");
    ///   CoroutineRunner.RunJob(ctx, SomeCoroutine(ctx));   // pass ctx in so it can set a result
    /// The top-level loop calls CoroutineRunner.Tick() each frame; the finished job's response is
    /// enqueued to the client automatically.
    /// </summary>
    public static class CoroutineRunner
    {
        private static readonly Impl _impl = new Impl();

        // WaitForSeconds stores duration in a private field — no public API.
        private static readonly FieldInfo s_WaitForSecondsField =
            typeof(WaitForSeconds).GetField("m_Seconds", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Creates a job/context bound to a native request id, with a name for the response.
        /// Pass detached: true to memorize the result for later polling instead of responding.
        /// </summary>
        public static JobContext CreateJob(ulong requestId, string name, bool detached = false)
            => _impl.CreateJob(requestId, name, detached);

        /// <summary>Enrolls a coroutine to be driven to completion under the given job.</summary>
        public static void RunJob(JobContext ctx, IEnumerator routine,
                                  int timeoutSeconds = JobRunnerBase.DefaultTimeoutSeconds)
            => _impl.Run(ctx, routine, timeoutSeconds);

        /// <summary>Advances all in-flight coroutines by one step; called each editor frame.</summary>
        public static void Tick() => _impl.Tick();

        /// <summary>Fails and responds to every in-flight coroutine (shutdown / play-mode exit / domain reload).</summary>
        public static void CancelAll(string reason = "Operation canceled.", bool domainReload = false)
            => _impl.CancelAll(reason, domainReload);

        internal static void CancelAllThen(string reason, Action afterDrain)
            => _impl.CancelAll(reason, domainReload: false, afterDrain: afterDrain);

        /// <summary>
        /// Stack of nested enumerators for one job, plus any active time / custom wait.
        /// Stored as <see cref="JobRunnerBase.Job.Work"/>.
        /// </summary>
        private sealed class NestedRoutine
        {
            public readonly JobContext Context;
            public readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();

            /// <summary>When set, the top coroutine is suspended until this clock time.</summary>
            public double? WaitDeadline;

            /// <summary>True → compare <see cref="WaitDeadline"/> against <see cref="Time.time"/> (scaled).</summary>
            public bool WaitUsesScaledTime;

            /// <summary>Active <see cref="CustomYieldInstruction"/> (Realtime / Until / While).</summary>
            public CustomYieldInstruction CustomWait;

            /// <summary>Unity owns this operation; the runner only waits for its completion.</summary>
            public AsyncOperation AsyncWait;

            /// <summary>Set while the job waits for a player-loop phase instead of an editor tick.</summary>
            public bool WaitingForPhase;

            /// <summary>The phase of the current wait; meaningful only while <see cref="WaitingForPhase"/>.</summary>
            public PlayerLoopPhaseHook.Phase WaitPhase;

            /// <summary>True when the current wait is queued on <see cref="EndOfFrameProxy"/> rather than the player loop.</summary>
            public bool UsesEndOfFrameProxy;

            /// <summary>The callback registered for the wait (player-loop hook or end-of-frame proxy); reused per wait.</summary>
            public Action PhaseResume;

            // Outcomes of a player-loop resume. They are only recorded there and reported on the
            // next editor tick, so completion, errors and delivery keep a single owner: the
            // runner's tick loop.
            public bool FinishedInPhase;
            public ExceptionDispatchInfo PhaseFault;

            /// <summary>Set when the job leaves the runner; a late phase callback must not touch it.</summary>
            public bool Closed;

            public NestedRoutine(JobContext context, IEnumerator root)
            {
                Context = context;
                Stack.Push(root);
            }
        }

        private sealed class Impl : JobRunnerBase
        {
            protected override string RunnerName => "coroutine";

            // Nothing advances a coroutine but this runner, and dropping the job disposes its
            // enumerators (Cleanup), so the work stops at the yield it was suspended on.
            protected override JobStopState StopStateOf(Job job) => JobStopState.Stopped;

            public void Run(JobContext ctx, IEnumerator routine, int timeoutSeconds)
                => Enroll(ctx, new NestedRoutine(ctx, routine), timeoutSeconds);

            // Dispose every enumerator still on the stack when the job leaves the registry. This
            // runs each iterator's finally blocks — the only way they execute when a coroutine
            // faults, times out, or is cancelled mid-run (a caught throw does not). On normal
            // completion the stack is already empty: Pump releases every enumerator as it pops
            // it, so this is the abandonment half of the same pop-then-release contract.
            protected override void Cleanup(Job job)
            {
                if (!(job.Work is NestedRoutine nested))
                    return;
                nested.Closed = true;
                nested.AsyncWait = null;
                PlayerLoopPhaseHook.Remove(nested.PhaseResume);
                EndOfFrameProxy.Remove(nested.PhaseResume);
                while (nested.Stack.Count > 0)
                    DisposeRoutine(nested.Stack.Pop());
            }

            // The single release point for an enumerator the runner is done driving — one popped
            // by Pump on normal completion, or by Cleanup when the job is abandoned mid-run.
            // The caller always pops first, so a Dispose that throws cannot leave the enumerator
            // to be released again later. A disposal failure is logged, never fatal: the
            // coroutine's own work already finished or already carries its own error, and the
            // parent enumerator still deserves its turn — including its own release later.
            private static void DisposeRoutine(IEnumerator routine)
            {
                try { (routine as IDisposable)?.Dispose(); }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CoroutineRunner] Enumerator dispose failed: {ex.Message}");
                }
            }

            protected override Step Advance(Job job)
            {
                var nested = (NestedRoutine)job.Work;

                if (nested.PhaseFault != null)
                    nested.PhaseFault.Throw();
                if (nested.FinishedInPhase)
                    return Step.Finished;
                if (nested.WaitingForPhase)
                {
                    // Leaving Play Mode drops the player-loop hooks and the end-of-frame proxy,
                    // so the wait can never end.
                    if (!Application.isPlaying)
                        throw new InvalidOperationException(
                            $"Play Mode ended while the coroutine was waiting for {WaitName(nested.WaitPhase)}.");
                    // Frames do not advance while paused, so the wait could only end by timing
                    // out; a pause has no known end, so fail now and say why.
                    if (EditorApplication.isPaused)
                        throw PausedWait(nested.WaitPhase);
                    // The proxy drops its queue when it is destroyed, which happens on the
                    // ExitingPlayMode transition while isPlaying still reads true.
                    if (nested.UsesEndOfFrameProxy && !EndOfFrameProxy.IsPending(nested.PhaseResume))
                        throw new InvalidOperationException(
                            "WaitForEndOfFrame can no longer resume: Play Mode is ending or the " +
                            "end-of-frame host object was destroyed.");
                    // Proxy waits need the late-frame point too: it stands in for the native end
                    // of frame while the Game View does not render.
                    PlayerLoopPhaseHook.EnsureInstalled();
                    return Step.Running;
                }

                return Pump(nested);
            }

            // Called from the player loop, or from the end-of-frame proxy, when the job's wait ends.
            private void ResumeFromPhase(NestedRoutine nested)
            {
                if (nested.Closed) return;
                nested.WaitingForPhase = false;
                try
                {
                    // A frame stepped or rendered while paused must not run the code after the
                    // yield; the job fails the same way as when the pause is seen on a tick.
                    if (EditorApplication.isPaused)
                        throw PausedWait(nested.WaitPhase);
                    if (Pump(nested) == Step.Finished)
                        nested.FinishedInPhase = true;
                }
                catch (Exception ex)
                {
                    nested.PhaseFault = ExceptionDispatchInfo.Capture(ex);
                }
            }

            private void WaitForPhase(NestedRoutine nested, PlayerLoopPhaseHook.Phase phase)
            {
                // Checked before registering, so a wait yielded while paused fails at once
                // instead of leaving a resume queued for a frame that is not coming.
                if (EditorApplication.isPaused)
                    throw PausedWait(phase);
                if (nested.PhaseResume == null)
                    nested.PhaseResume = () => ResumeFromPhase(nested);

                // Editor views render the Game View cameras after the player loop, so only Unity's
                // native wait resumes after them. Batch mode has no views, and native end-of-frame
                // waits are not reliably resumed there, so it keeps the player-loop point.
                bool useProxy = phase == PlayerLoopPhaseHook.Phase.EndOfFrame && !Application.isBatchMode;
                if (useProxy)
                {
                    // The proxy falls back to the late-frame player-loop point when the Game View
                    // does not render. The first wait starts from an editor tick, so installing
                    // the hooks here never changes the player loop while it runs.
                    PlayerLoopPhaseHook.EnsureInstalled();
                    EndOfFrameProxy.Enqueue(nested.PhaseResume);
                }
                else
                    PlayerLoopPhaseHook.Enqueue(phase, nested.PhaseResume);
                nested.UsesEndOfFrameProxy = useProxy;
                nested.WaitPhase = phase;
                nested.WaitingForPhase = true;
            }

            private static string WaitName(PlayerLoopPhaseHook.Phase phase)
                => phase == PlayerLoopPhaseHook.Phase.FixedStep ? "WaitForFixedUpdate" : "WaitForEndOfFrame";

            private static InvalidOperationException PausedWait(PlayerLoopPhaseHook.Phase phase)
                => new InvalidOperationException(
                    $"Play Mode is paused while the coroutine is waiting for {WaitName(phase)}: " +
                    "frames do not advance while paused, so the wait cannot end. " +
                    "Resume Play Mode (manage_editor resume) and run the coroutine again.");

            // Runs the coroutine until it yields something that needs a later frame, or ends.
            private Step Pump(NestedRoutine nested)
            {
                while (nested.Stack.Count > 0)
                {
                    if (nested.Context.ExecutionDeadlineReached)
                        return Step.Running; // The shared runner settles the timeout after Advance.

                    // ── active WaitForSeconds ──────────────────────────────────────────
                    if (nested.WaitDeadline.HasValue)
                    {
                        double now = nested.WaitUsesScaledTime
                            ? Time.time
                            : EditorApplication.timeSinceStartup;
                        if (now < nested.WaitDeadline.Value)
                            return Step.Running;
                        nested.WaitDeadline = null;
                        // fall through — resume parent MoveNext
                    }

                    // ── active CustomYieldInstruction (WaitForSecondsRealtime / Until / While)
                    if (nested.CustomWait != null)
                    {
                        if (nested.CustomWait.keepWaiting || nested.Context.ExecutionDeadlineReached)
                            return Step.Running;
                        nested.CustomWait = null;
                        // fall through — resume parent MoveNext
                    }

                    if (nested.AsyncWait != null)
                    {
                        if (!nested.AsyncWait.isDone)
                            return Step.Running;
                        nested.AsyncWait = null;
                    }

                    var top = nested.Stack.Peek();
                    if (!top.MoveNext())
                    {
                        // Completed: pop it off the stack before releasing it, so a Dispose that
                        // throws cannot leave it to be released again by Cleanup.
                        nested.Stack.Pop();
                        DisposeRoutine(top);
                        continue; // resume parent immediately
                    }

                    if (nested.Context.ExecutionDeadlineReached)
                        return Step.Running;

                    var current = top.Current;

                    // CustomYieldInstruction is also IEnumerator — handle via keepWaiting first.
                    if (current is CustomYieldInstruction custom)
                    {
                        nested.CustomWait = custom;
                        return Step.Running;
                    }

                    if (current is AsyncOperation operation)
                    {
                        nested.AsyncWait = operation;
                        return Step.Running;
                    }

                    if (TryGetNestedEnumerator(current, out var child))
                    {
                        nested.Stack.Push(child);
                        continue; // start child immediately
                    }

                    if (current is WaitForSeconds waitForSeconds)
                    {
                        float seconds = GetWaitForSeconds(waitForSeconds);
                        // Match Unity: scaled Time.time in Play Mode; editor clock in Edit Mode
                        // (Time.time does not advance while the editor is not playing).
                        if (Application.isPlaying)
                        {
                            nested.WaitUsesScaledTime = true;
                            nested.WaitDeadline = Time.time + seconds;
                        }
                        else
                        {
                            nested.WaitUsesScaledTime = false;
                            nested.WaitDeadline = EditorApplication.timeSinceStartup + seconds;
                        }
                        return Step.Running;
                    }

                    if (current is WaitForFixedUpdate)
                    {
                        if (!Application.isPlaying)
                            throw new InvalidOperationException(
                                "WaitForFixedUpdate requires Play Mode: physics does not step in " +
                                "Edit Mode, so the coroutine could never resume after a physics " +
                                "step. Run it with exec_runtime_script.");
                        WaitForPhase(nested, PlayerLoopPhaseHook.Phase.FixedStep);
                        return Step.Running;
                    }

                    // In Edit Mode there is no player frame to end; one editor frame is the
                    // closest equivalent and keeps "wait a frame" scripts working.
                    if (current is WaitForEndOfFrame && Application.isPlaying)
                    {
                        WaitForPhase(nested, PlayerLoopPhaseHook.Phase.EndOfFrame);
                        return Step.Running;
                    }

                    // null / WaitForEndOfFrame in Edit Mode / anything else → one editor frame
                    return Step.Running;
                }

                return Step.Finished;
            }

            private static float GetWaitForSeconds(WaitForSeconds wait)
            {
                if (s_WaitForSecondsField != null)
                    return (float)s_WaitForSecondsField.GetValue(wait);
                return 0f;
            }

            // Unity treats yielded IEnumerators (and IEnumerables) as nested coroutines.
            // Strings are IEnumerable — do not nest them.
            private static bool TryGetNestedEnumerator(object current, out IEnumerator child)
            {
                child = null;
                if (current == null || current is string)
                    return false;

                if (current is IEnumerator asEnumerator)
                {
                    child = asEnumerator;
                    return true;
                }

                if (current is IEnumerable asEnumerable)
                {
                    child = asEnumerable.GetEnumerator();
                    return child != null;
                }

                return false;
            }
        }
    }
}
