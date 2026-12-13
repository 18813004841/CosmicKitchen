using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Recognises the transient file-sharing failures that make a script compilation fail at the
    /// IL post-processing step, so the bridge can retry the build instead of reporting a permanent
    /// failure (see openspec change <c>bridge-ilpp-lock-auto-retry</c>).
    ///
    /// The IL post-processing node reports its whole raw output as a single compiler message
    /// (CompilerOutputParserBase.CreateInternalCompilerErrorMessage), so the underlying
    /// IOException text survives verbatim in the message list.
    /// </summary>
    internal static class CompileRecovery
    {
        /// <summary>Consecutive automatic recoveries allowed before the failure is reported as-is.</summary>
        internal const int MaxAttempts = 2;

        /// <summary>
        /// Every failure of the IL post-processing node is wrapped in this prefix. On its own it
        /// only says "a post processor failed", which also covers permanent post-processor defects
        /// that must be reported instead of rebuilt, so it is a context marker only.
        /// </summary>
        const string k_IlppContextSignature = "PostProcessing failed";

        /// <summary>
        /// Windows/Mono wording of the sharing violation the IL post-processing node hits when it
        /// loses the race for the assembly file it is publishing. Either phrase identifies the same
        /// Win32 error; other I/O failures (missing file, permission denied) use different text.
        /// </summary>
        static readonly string[] k_FileLockSignatures =
        {
            "being used by another process",
            "cannot access the file",
        };

        static readonly Regex k_CSharpError = new Regex(@"error CS\d+", RegexOptions.Compiled);

        /// <summary>
        /// True when the messages of the compilation that just failed describe an IL post-processing
        /// stage that lost a race for the assembly file, and contain no C# compiler diagnostics.
        /// Both halves are required: the stage's prefix alone also covers permanent post-processor
        /// defects, and a bare I/O error elsewhere in the build is not this race. A real
        /// <c>error CS</c> always wins: those are never retried.
        /// </summary>
        internal static bool IsRecoverableIlppLockFailure(IEnumerable<string> messages)
        {
            if (messages == null)
                return false;

            var sawIlppContext = false;
            var sawFileLock = false;
            foreach (var message in messages)
            {
                if (string.IsNullOrEmpty(message))
                    continue;

                if (k_CSharpError.IsMatch(message))
                    return false;

                if (!sawIlppContext && Contains(message, k_IlppContextSignature))
                    sawIlppContext = true;

                if (!sawFileLock && ContainsFileLockEvidence(message))
                    sawFileLock = true;
            }

            return sawIlppContext && sawFileLock;
        }

        static bool ContainsFileLockEvidence(string message)
        {
            foreach (var signature in k_FileLockSignatures)
            {
                if (Contains(message, signature))
                    return true;
            }
            return false;
        }

        static bool Contains(string message, string signature)
            => message.IndexOf(signature, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>What one pump pass of an armed recovery should do next.</summary>
        internal enum RecoveryTickAction
        {
            /// <summary>The editor is still busy; keep waiting inside the idle window.</summary>
            Wait,

            /// <summary>Request the rebuild now.</summary>
            Fire,

            /// <summary>Drop this recovery; the reason is logged.</summary>
            Skip,

            /// <summary>A newer compilation started, so this recovery targets a stale build.</summary>
            Obsolete,
        }

        /// <summary>Whether a recoverable failure may arm a retry, and why not when it may not.</summary>
        internal readonly struct ScheduleDecision
        {
            internal ScheduleDecision(bool arm, string skipReason)
            {
                Arm = arm;
                SkipReason = skipReason;
            }

            internal bool Arm { get; }
            internal string SkipReason { get; }
        }

        /// <summary>What an armed retry does on one pump pass, plus the reason when it stops.</summary>
        internal readonly struct TickDecision
        {
            internal TickDecision(RecoveryTickAction action, string skipReason)
            {
                Action = action;
                SkipReason = skipReason;
            }

            internal RecoveryTickAction Action { get; }
            internal string SkipReason { get; }
        }

        /// <summary>
        /// Whether a recoverable failure may arm a retry at all. Pure: only the budget and the
        /// step-job gate decide, so the caller keeps no state beyond the attempt counter.
        /// </summary>
        internal static ScheduleDecision DecideSchedule(int attempts, bool stepJobInFlight)
        {
            if (attempts >= MaxAttempts)
                return new ScheduleDecision(false,
                    $"giving up after {attempts} attempts; reporting the failure as-is");

            if (stepJobInFlight)
                return new ScheduleDecision(false, "a step job is in flight and will report this failure");

            return new ScheduleDecision(true, null);
        }

        /// <summary>
        /// What an armed retry does on this pump pass. Pure: every input is passed in and nothing
        /// is read from the editor, so the branch table is testable without a live editor and the
        /// scheduler needs no state of its own.
        /// </summary>
        internal static TickDecision DecideTick(
            bool playing,
            bool busy,
            bool stepJobInFlight,
            double now,
            double idleDeadline,
            int compileStartCountAtSchedule,
            int compileStartCountNow)
        {
            // A build started after this recovery was armed: the failure it targets has been
            // superseded, and requesting another build would land on top of that one.
            if (compileStartCountNow != compileStartCountAtSchedule)
                return new TickDecision(RecoveryTickAction.Obsolete, "a newer compilation started");

            if (playing)
                return new TickDecision(RecoveryTickAction.Skip, "editor entered play mode");

            if (busy)
            {
                return now > idleDeadline
                    ? new TickDecision(RecoveryTickAction.Skip, "editor stayed busy beyond the idle window")
                    : new TickDecision(RecoveryTickAction.Wait, null);
            }

            if (stepJobInFlight)
                return new TickDecision(RecoveryTickAction.Skip, "a step job started in the meantime");

            return new TickDecision(RecoveryTickAction.Fire, null);
        }
    }
}
