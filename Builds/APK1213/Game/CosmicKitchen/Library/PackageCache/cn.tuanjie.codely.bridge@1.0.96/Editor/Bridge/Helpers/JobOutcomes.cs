namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// What a job's work is doing at the moment the Bridge stops waiting for it — because its
    /// budget ran out, it was cancelled, or the domain is about to reload.
    /// </summary>
    public enum JobStopState
    {
        /// <summary>The runner cannot tell.</summary>
        Unknown,
        /// <summary>The work ran to its end (possibly with an exception) before the Bridge gave up on it.</summary>
        Finished,
        /// <summary>The runner stopped the work itself (a coroutine is no longer advanced and was disposed).</summary>
        Stopped,
        /// <summary>The work could not be stopped and may keep running — an awaited Task has no stop hook.</summary>
        StillRunning,
    }

    /// <summary>
    /// The failure responses a job ends with when the Bridge stops waiting for it. Each one tells
    /// the caller, in a stable <c>code</c> and in plain words, whether the work actually stopped:
    /// "Operation timed out." alone reads as "nothing happened", so a caller would re-run a script
    /// whose Task is in fact still creating objects.
    ///
    /// These failures omit the data payload so older clients can recognize them as failures.
    /// Timeout diagnostics appear in both <c>message</c> and <c>error</c> for clients that read
    /// <c>error</c> first.
    /// </summary>
    public static class JobOutcomes
    {
        public const string TimedOutCode = "timed_out";
        public const string TimedOutStoppedCode = "timed_out_stopped";
        public const string TimedOutStillRunningCode = "timed_out_still_running";
        public const string TimedOutFinishedCode = "timed_out_finished";

        public const string CanceledCode = "canceled";
        public const string CanceledStoppedCode = "canceled_stopped";
        public const string CanceledStillRunningCode = "canceled_still_running";
        public const string CanceledFinishedCode = "canceled_finished";

        public const string InterruptedByReloadCode = "interrupted_domain_reload";

        /// <summary>Kept as the start of every timeout message, which clients have long matched on.</summary>
        public const string TimeoutPrefix = "Operation timed out";

        const string StoppedSentence =
            "The coroutine was stopped at its last yield; changes it already made remain.";
        const string StillRunningSentence =
            "The work could not be stopped: its Task may still be running and changing the project. " +
            "Check its effects before running it again.";
        const string FinishedSentence =
            "Changes it made remain; do not run it again just to repeat them.";

        /// <summary>The execution budget ran out.</summary>
        /// <param name="detail">Optional extra sentence, e.g. the exception a late-finishing script ended with.</param>
        public static object TimedOut(JobStopState state, string detail = null)
        {
            switch (state)
            {
                case JobStopState.Stopped:
                    return Response.ErrorWithCode(TimedOutStoppedCode,
                        $"{TimeoutPrefix}.{Prefixed(detail)} {StoppedSentence}", data: null);
                case JobStopState.StillRunning:
                    return Response.ErrorWithCode(TimedOutStillRunningCode,
                        $"{TimeoutPrefix}, but the work could not be stopped: its Task may still be " +
                        $"running and changing the project. Check its effects before running it again.{Prefixed(detail)}",
                        data: null);
                case JobStopState.Finished:
                    return Response.ErrorWithCode(TimedOutFinishedCode,
                        $"{TimeoutPrefix}: the work finished only after its execution budget ran out, so its " +
                        $"result was discarded.{Prefixed(detail)} {FinishedSentence}", data: null);
                default:
                    return Response.ErrorWithCode(TimedOutCode, $"{TimeoutPrefix}.{Prefixed(detail)}", data: null);
            }
        }

        /// <summary>The job was cancelled (client abort, bridge stop, play-mode exit).</summary>
        public static object Canceled(string reason, JobStopState state)
        {
            string lead = Sentence(string.IsNullOrWhiteSpace(reason) ? "Job canceled" : reason);
            switch (state)
            {
                case JobStopState.Stopped:
                    return Response.ErrorWithCode(CanceledStoppedCode, $"{lead} {StoppedSentence}");
                case JobStopState.StillRunning:
                    return Response.ErrorWithCode(CanceledStillRunningCode, $"{lead} {StillRunningSentence}");
                case JobStopState.Finished:
                    return Response.ErrorWithCode(CanceledFinishedCode,
                        $"{lead} The work had already finished. {FinishedSentence}");
                default:
                    return Response.ErrorWithCode(CanceledCode, lead);
            }
        }

        /// <summary>
        /// The domain is reloading: Tasks and coroutines die with it, so the work is no longer running.
        /// </summary>
        public static object InterruptedByReload(string reason)
            => Response.ErrorWithCode(InterruptedByReloadCode,
                $"{Sentence(reason ?? "C# is performing domain reloading")} The work was interrupted by the " +
                "domain reload and is no longer running; changes it made before the reload remain.");

        static string Sentence(string text)
        {
            text = text.Trim();
            return text.EndsWith(".") || text.EndsWith("!") || text.EndsWith("?") ? text : text + ".";
        }

        static string Prefixed(string detail)
            => string.IsNullOrWhiteSpace(detail) ? "" : " " + Sentence(detail);
    }
}
