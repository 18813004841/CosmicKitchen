using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// A point-in-time view of how far a job has got, for <c>manage_job</c>. Built from state the
    /// owning runner publishes on the main thread, so the background executor can read it while
    /// the main thread is busy running the job — it never calls into Unity or the job itself.
    /// </summary>
    public sealed class JobProgress
    {
        /// <summary>Step path of a step job ("ensure-edit-mode > await-stop"); null for Task/coroutine jobs.</summary>
        public string Phase;
        /// <summary>1-based index of the root step being run; 0 when unknown.</summary>
        public int Step;
        /// <summary>Number of root steps; 0 when unknown.</summary>
        public int Steps;
        public double ElapsedSeconds;
        /// <summary>Seconds since the phase last changed; null when the runner does not track phases.</summary>
        public double? SecondsSinceProgress;
        /// <summary>A cancel was accepted and is waiting for the work to confirm it stopped.</summary>
        public bool CancelRequested;

        internal static double SecondsSince(long utcTicks)
            => utcTicks <= 0 ? 0 : Math.Max(0, Math.Round((DateTime.UtcNow.Ticks - utcTicks) / (double)TimeSpan.TicksPerSecond, 1));

        /// <summary>The snake_case fields manage_job reports, omitting the ones that are unknown.</summary>
        public Dictionary<string, object> ToFields()
        {
            var fields = new Dictionary<string, object> { ["elapsed_s"] = ElapsedSeconds };
            if (!string.IsNullOrEmpty(Phase)) fields["phase"] = Phase;
            if (Steps > 0)
            {
                fields["step"] = Step;
                fields["steps"] = Steps;
            }
            if (SecondsSinceProgress.HasValue) fields["last_progress_s"] = SecondsSinceProgress.Value;
            if (CancelRequested) fields["cancel_requested"] = true;
            return fields;
        }
    }

    /// <summary>
    /// Thread-safe index of every in-flight runner job, keyed by job id and by the native request
    /// id that started it. The request-id index is what lets a client detach a job it has not yet
    /// received a job id for — it always knows the request id of the call it is stuck waiting on.
    ///
    /// Runners register on enroll (and <see cref="StepJobRunner"/> re-registers restored jobs
    /// after a domain reload) and unregister when the job leaves their registry. The handle a
    /// runner registers is what makes cross-thread detach possible: its
    /// <see cref="IJobHandle.TryDetach"/> touches only thread-safe state (the
    /// <see cref="JobContext"/> delivery gate, <see cref="DetachedJobs"/>, the native response
    /// queue), never the runner's main-thread-only job list.
    /// </summary>
    public static class JobRegistry
    {
        /// <summary>A registered in-flight job, with the thread-safe detach entry point.</summary>
        public interface IJobHandle
        {
            string JobId { get; }
            ulong  RequestId { get; }
            string Name { get; }
            /// <summary>Owning runner: "step", "task", or "coroutine".</summary>
            string Runner { get; }
            bool   Detached { get; }

            /// <summary>
            /// Job id of the outer job this one works for, or null for a job a client started.
            /// manage_job hides such internal jobs: their outcome is the parent's to deliver.
            /// </summary>
            string ParentJobId { get; }

            /// <summary>Thread-safe progress snapshot (see <see cref="JobProgress"/>).</summary>
            JobProgress Progress { get; }

            /// <summary>
            /// The job's execution deadline as a UTC tick snapshot, or null when the job has
            /// no deadline. Read from any thread: the runner publishes the deadline it
            /// enrolled the job with, so the stall watchdog can detect jobs whose budget
            /// ran out while the main thread was frozen (the runner's own Tick-based
            /// timeout cannot fire in that window).
            /// </summary>
            long? DeadlineUtcTicks { get; }

            /// <summary>
            /// Claims the job's single-answer delivery gate WITHOUT sending any response.
            /// Returns true the first time it is called (from any thread — the gate is an
            /// atomic compare-exchange); afterwards the original request is considered
            /// answered, so every later claim — a runner finish, a detach, another watchdog
            /// scan — fails. The stall watchdog uses this to guarantee its timeout answer is
            /// the ONLY answer on the request: claim first, then enqueue its own response.
            /// A successful claim also flips the job's detached state (without an ack), so
            /// manage_job reports it as detached and a domain reload keeps its pending
            /// marker alive: the runner's late finish stores the outcome for polling.
            /// </summary>
            bool TryClaimDeliveryForWatchdog();

            /// <summary>
            /// Detaches the job: answers its original request with a detach ack carrying the job
            /// id, after which the outcome lands in <see cref="DetachedJobs"/> for polling.
            /// Callable from any thread. Returns false (with an explanation) when the job was
            /// already detached or already answered.
            /// </summary>
            bool TryDetach(string reason, out string error);
        }

        private static readonly ConcurrentDictionary<string, IJobHandle> _byJobId =
            new ConcurrentDictionary<string, IJobHandle>();
        private static readonly ConcurrentDictionary<ulong, string> _jobIdByRequestId =
            new ConcurrentDictionary<ulong, string>();

        internal static void Register(IJobHandle handle)
        {
            if (handle == null || string.IsNullOrEmpty(handle.JobId)) return;
            _byJobId[handle.JobId] = handle;
            if (handle.RequestId != 0)
                _jobIdByRequestId[handle.RequestId] = handle.JobId;
        }

        internal static void Unregister(string jobId)
        {
            if (string.IsNullOrEmpty(jobId)) return;
            if (_byJobId.TryRemove(jobId, out var handle) && handle.RequestId != 0)
            {
                // Only drop the request mapping if it still points at this job — a handed-off job
                // re-registers under the same request id before the old runner unregisters.
                if (_jobIdByRequestId.TryGetValue(handle.RequestId, out string mapped) && mapped == jobId)
                    _jobIdByRequestId.TryRemove(handle.RequestId, out _);
            }
        }

        public static bool TryGet(string jobId, out IJobHandle handle)
        {
            handle = null;
            return !string.IsNullOrEmpty(jobId) && _byJobId.TryGetValue(jobId, out handle);
        }

        public static bool TryGetByRequestId(ulong requestId, out IJobHandle handle)
        {
            handle = null;
            return requestId != 0
                && _jobIdByRequestId.TryGetValue(requestId, out string jobId)
                && _byJobId.TryGetValue(jobId, out handle);
        }

        /// <summary>Snapshot of every in-flight job, for <c>manage_job.list</c>.</summary>
        public static List<IJobHandle> Snapshot()
        {
            var result = new List<IJobHandle>();
            foreach (var kv in _byJobId)
                result.Add(kv.Value);
            return result;
        }

        public static int Count => _byJobId.Count;

        internal static void Clear()
        {
            _byJobId.Clear();
            _jobIdByRequestId.Clear();
        }
    }
}
