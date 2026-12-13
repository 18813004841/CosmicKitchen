using System;
using System.Collections.Generic;
using Codely.Newtonsoft.Json.Linq;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// <c>manage_job</c>: surface over in-flight runner jobs (step / async task /
    /// coroutine). Everything here touches only thread-safe state, so the whole command runs on
    /// the <see cref="BackgroundCommandPump"/> worker thread — which is the point: it stays
    /// responsive while the main thread is busy running the very job being queried.
    ///
    /// Actions:
    ///   status (alias: check) — poll a job by id: running / pending (with progress: phase,
    ///     step, elapsed) / complete (the finished result, readable again for up to
    ///     <see cref="DetachedJobs.CompletedTtlSeconds"/> while it is among the
    ///     <see cref="DetachedJobs.MaxCompletedResults"/> most recent) /
    ///     unknown.
    ///   list — snapshot of every in-flight job the client started (internal sub-jobs of an
    ///     exec_* script are reported through their parent, not listed).
    ///   cancel — queue a cancel for a job id; the owning runner fails it on its next tick.
    ///
    /// Detaching is not a client action: jobs are detached by the bridge itself (see
    /// <see cref="DialogWatcher"/> / <see cref="JobControl"/>, e.g. when a modal dialog blocks
    /// the main thread), and the client then collects them here via status.
    /// </summary>
    public static class ManageJob
    {
        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "status", p => Status(p?["job_id"]?.ToString() ?? p?["id"]?.ToString()) },
                { "list", _ => ListJobs() },
                { "cancel", p => Cancel(
                    p?["job_id"]?.ToString() ?? p?["id"]?.ToString(),
                    p?["reason"]?.ToString()) },
            };

        private static readonly Dictionary<string, string> ActionAliases =
            new Dictionary<string, string> { { "check", "status" } };

        public static object HandleCommand(JObject @params)
            => ActionRouter.Route(@params, ActionHandlers, ActionAliases);

        private static object Status(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
                return Response.Error("manage_job.status requires a 'job_id'.");

            JobRegistry.TryGet(jobId, out var handle);

            // An exec_* script's inner Task/coroutine: its outcome is the parent's to forward,
            // so point at the parent instead of exposing (or taking) the inner result.
            if (handle?.ParentJobId != null)
            {
                var internalJob = Describe(handle, "running");
                internalJob["parent_id"] = handle.ParentJobId;
                return Response.Success(
                    $"Job '{jobId}' is internal to job '{handle.ParentJobId}'; query that job instead.",
                    internalJob);
            }

            // Peek, not Check: reading a result must not remove it, so a reply lost on the way
            // back (or a second look) still finds the same outcome until it expires.
            switch (DetachedJobs.Peek(jobId, out string json))
            {
                case DetachedJobs.Status.Complete:
                    return Response.Success(
                        $"Job complete. The result can be read again for up to {RetentionMinutes} minutes after the " +
                        $"job finished; only the {DetachedJobs.MaxCompletedResults} most recent finished results " +
                        "are kept, so an older one can be dropped sooner.",
                        new Dictionary<string, object>
                        {
                            ["id"] = jobId,
                            ["status"] = "complete",
                            ["result"] = ParseOrRaw(json),
                            ["retention"] = new Dictionary<string, object>
                            {
                                ["ttl_s"] = DetachedJobs.CompletedTtlSeconds,
                                ["max_results"] = DetachedJobs.MaxCompletedResults,
                            },
                        });
                case DetachedJobs.Status.Pending:
                    return Response.Success("Job still running.",
                        handle != null ? Describe(handle, "pending") : new Dictionary<string, object>
                        {
                            ["id"] = jobId,
                            ["status"] = "pending",
                        });
            }

            // Not in the detached store — an attached job in flight still shows up here.
            if (handle != null)
                return Response.Success("Job still running (attached).", Describe(handle, "running"));

            return Response.Error(
                $"Unknown job id '{jobId}' (never existed, already collected, finished more than " +
                $"{RetentionMinutes} minutes ago, or dropped because only the {DetachedJobs.MaxCompletedResults} " +
                "most recent finished results are kept, or because its running script timeout observation expired or was dropped). " +
                "A timed-out script may still be running.");
        }

        private static int RetentionMinutes => DetachedJobs.CompletedTtlSeconds / 60;

        private static object ListJobs()
        {
            var jobs = new List<object>();
            foreach (var handle in JobRegistry.Snapshot())
            {
                if (handle.ParentJobId != null)
                    continue; // reported through its parent
                var job = Describe(handle, null);
                job["request_id"] = handle.RequestId;
                job["detached"] = handle.Detached;
                jobs.Add(job);
            }
            return Response.Success($"{jobs.Count} job(s) in flight.", new { jobs });
        }

        // id / job / runner / status plus the progress snapshot (phase, step, elapsed, ...).
        // Reads only the handle's thread-safe snapshot — this runs on the background executor.
        private static Dictionary<string, object> Describe(JobRegistry.IJobHandle handle, string status)
        {
            var fields = new Dictionary<string, object>
            {
                ["id"] = handle.JobId,
                ["job"] = handle.Name,
                ["runner"] = handle.Runner,
            };
            if (status != null)
                fields["status"] = status;
            JobProgress progress = null;
            try { progress = handle.Progress; }
            catch { /* best effort: a snapshot must never fail the query */ }
            if (progress != null)
            {
                foreach (var kv in progress.ToFields())
                    fields[kv.Key] = kv.Value;
            }
            return fields;
        }

        private static object Cancel(string jobId, string reason)
        {
            if (string.IsNullOrEmpty(jobId))
                return Response.Error("manage_job.cancel requires a 'job_id'.");

            var cancelReason = string.IsNullOrEmpty(reason) ? "client aborted" : reason;
            bool known = JobControl.RequestCancel(jobId, cancelReason);
            if (!known)
            {
                // Still queued briefly in case enrollment races the cancel — report soft success
                // so the client does not retry forever on a finished job.
                return Response.Success(
                    $"Cancel requested for job '{jobId}' (no matching in-flight job; request queued briefly).",
                    new { id = jobId, status = "cancel_requested", known = false });
            }

            return Response.Success(
                $"Cancel requested for job '{jobId}'.",
                new { id = jobId, status = "cancel_requested", known = true });
        }

        private static object ParseOrRaw(string json)
        {
            try { return JToken.Parse(json); }
            catch { return json; }
        }
    }
}
