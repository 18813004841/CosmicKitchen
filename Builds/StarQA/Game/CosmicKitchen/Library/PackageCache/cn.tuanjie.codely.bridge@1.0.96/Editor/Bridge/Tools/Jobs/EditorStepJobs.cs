using System.Collections.Generic;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools.Jobs
{
    /// <summary>
    /// Step jobs behind the <c>manage_editor</c> actions that used to answer "pending" and make the
    /// client poll. Each now runs to the real end state — compilation finished, editor idle, play
    /// mode entered/paused/stopped — and answers once, on the original request.
    ///
    /// They are <see cref="StepJob"/>s rather than coroutines because every one of these waits can
    /// span a domain reload: compiling triggers one by definition, and entering or leaving play
    /// mode does too unless the project disabled domain reload. A coroutine would die there.
    ///
    /// Responses carry no operation id: there is nothing for a client to correlate or poll against
    /// once a call only returns when its work is done. Failures are message-only — the client
    /// renders an async response as a success whenever it carries a <c>data</c> payload, so error
    /// details go in the message.
    /// </summary>
    internal static class CompileResult
    {
        public const string ConsoleModeNone = "none";
        public const string ConsoleModeErrors = "errors";
        public const string ConsoleModeFull = "full";

        public const string OutcomeSucceeded = "succeeded";
        public const string OutcomeFailed = "failed";
        public const string OutcomeNotObserved = "not_observed";
        public const string OutcomeUnverified = "unverified";

        /// <summary>
        /// What this call's compilation did, in one field a caller can branch on — "completed"
        /// alone covered a clean build, a failed one, and no build at all.
        /// <list type="bullet">
        ///   <item><c>succeeded</c> — a compile ran and the console shows no errors</item>
        ///   <item><c>failed</c> — a compile ran and the console shows errors</item>
        ///   <item><c>not_observed</c> — no compile ran during this call; error counts are not
        ///     evidence that recent script edits are clean (they may not have been imported)</item>
        ///   <item><c>unverified</c> — a compile ran but the error count is unavailable</item>
        /// </list>
        /// </summary>
        public static string OutcomeOf(bool compileObserved, int? errors)
        {
            if (!compileObserved) return OutcomeNotObserved;
            if (!errors.HasValue) return OutcomeUnverified;
            return errors.Value > 0 ? OutcomeFailed : OutcomeSucceeded;
        }

        /// <summary>
        /// Picks the console view embedded in a refresh / compile response. An explicit
        /// <c>console_mode</c> wins; otherwise the legacy <c>include_console</c> /
        /// <c>includeConsole</c> boolean keeps its old meaning (true embedded the complete
        /// console, false nothing); with neither, the compact errors view applies, because the
        /// complete console routinely overflowed the caller's tool-output budget. Returns null
        /// for an unknown <c>console_mode</c> so the caller rejects it instead of silently
        /// showing some other view.
        /// </summary>
        public static string ResolveConsoleMode(JObject @params)
        {
            JToken explicitMode = @params?["console_mode"];
            if (explicitMode != null && explicitMode.Type != JTokenType.Null)
            {
                string mode = explicitMode.ToString().Trim().ToLowerInvariant();
                return mode == ConsoleModeNone || mode == ConsoleModeErrors || mode == ConsoleModeFull
                    ? mode
                    : null;
            }

            JToken legacy = @params?["include_console"] ?? @params?["includeConsole"];
            // The old boolean was read leniently, so a "true"/"false" string still counts.
            if (legacy != null && bool.TryParse(legacy.ToString(), out bool include))
                return include ? ConsoleModeFull : ConsoleModeNone;

            return ConsoleModeErrors;
        }

        /// <summary>
        /// Builds the completed-compilation payload the way the old wait_for_compile did, from
        /// whatever diagnostics the editor can still report after the reload.
        ///
        /// Everything the caller needs goes in the <c>data</c> payload and nowhere else: the client
        /// unwraps one level (<c>response.data</c>) and reads the result from there, so a key put
        /// beside <c>data</c> — a pipeline hint, for one — never reaches the caller. For the
        /// same reason <c>data</c> carries no <c>success</c> key: the client reads a nested
        /// <c>success:false</c> as "the command failed" and renders it with a generic message,
        /// losing the diagnostics. Compile outcome is reported as <c>hasErrors</c> instead, and a
        /// genuine failure is raised through <see cref="StepJob.Fail"/>.
        /// </summary>
        public static object Build(bool compileObserved, string consoleMode = ConsoleModeNone)
        {
            var errors = CompilationHelper.GetCompilationErrors();
            var warnings = CompilationHelper.GetCompilationWarnings();
            JObject console = ReadConsole.ReadForCompilationPipeline(consoleMode);
            bool includeConsole = console["included"]?.ToObject<bool?>() == true;
            bool consoleReadSucceeded =
                includeConsole && console["read_success"]?.ToObject<bool?>() == true;

            var data = new Dictionary<string, object>
            {
                ["status"] = "completed",
                ["pipeline_kind"] = "compile",
                // Pipeline calls embed a post-compile Console view (errors-only by default, the
                // complete view on request), so callers no longer need a second
                // unity_console.get. If inclusion was disabled (console_mode none) or the internal
                // read failed, retain the compatibility hint for a manual fallback.
                ["requires_console_validation"] = !consoleReadSucceeded,
                ["console"] = console,
                // False means compilation never started while we watched. The counts below are then
                // the previous build's, so the caller must not read them as "this edit is clean".
                ["compile_observed"] = compileObserved,
                ["outcome"] = OutcomeOf(compileObserved, errors),
            };
            if (errors.HasValue)
            {
                data["errors"] = errors.Value;
                data["hasErrors"] = errors.Value > 0;
            }
            if (warnings.HasValue)
            {
                data["warnings"] = warnings.Value;
                data["hasWarnings"] = warnings.Value > 0;
            }

            string message;
            if (!compileObserved)
            {
                message = "No compilation was observed — the scripts were already up to date, or " +
                          "the editor never started one. Any error/warning counts below are from " +
                          "the previous build; validate via console.";
            }
            else
            {
                message = errors.HasValue
                    ? (errors.Value > 0 ? "Compilation completed with errors" : "Compilation completed successfully")
                    : "Compilation completed (validate via console)";
            }

            if (includeConsole && !consoleReadSucceeded)
                message += " The post-compile console could not be embedded; read unity_console as a fallback.";

            return Response.Success(message, data);
        }

        /// <summary>
        /// The <c>data</c> payload of a compile response, which is where every field lives. Returns
        /// the response itself when it has no payload, so callers can read it either way.
        /// </summary>
        public static JObject PayloadOf(JObject response)
            => response?["data"] as JObject ?? response;
    }

    /// <summary>
    /// Whose a compilation seen during a refresh is. The session-wide counter
    /// (<see cref="CompilationHelper.CompilationStartCount"/>) moves for every compilation, so its
    /// growth alone says nothing about which request caused it: another job's request_compile, an
    /// auto refresh or the user saving a script all count. A compilation is this refresh's own only
    /// when it started inside the refresh's own <c>AssetDatabase.Refresh</c> call, or the editor
    /// went from idle to compiling across that call. One that was already running, or that starts
    /// only later, cannot be attributed to this refresh and is reported as someone else's.
    /// </summary>
    internal static class CompileAttribution
    {
        public const string None = "none";
        public const string Own = "own";
        public const string Other = "other";

        public static string Of(int countBefore, int countAfterCall, int countAtReport,
                                bool compilingBefore, bool compilingAfterCall, bool sawCompiling)
        {
            bool startedDuringCall = countBefore >= 0 && countAfterCall > countBefore;
            bool flippedAcrossCall = compilingAfterCall && !compilingBefore;
            if (startedDuringCall || flippedAcrossCall)
                return Own;

            bool startedLater = countAfterCall >= 0 && countAtReport > countAfterCall;
            return startedLater || sawCompiling || compilingBefore ? Other : None;
        }

        /// <summary>The raw signals behind <see cref="Of"/>, for the response.</summary>
        public static Dictionary<string, object> Evidence(int countBefore, int countAfterCall, int countAtReport,
                                                          bool compilingBefore, bool compilingAfterCall)
            => new Dictionary<string, object>
            {
                ["started_during_refresh"] = countBefore >= 0 && countAfterCall > countBefore,
                ["compiling_before_refresh"] = compilingBefore,
                ["compiling_after_refresh"] = compilingAfterCall,
                ["started_after_refresh"] = countAfterCall >= 0 && countAtReport > countAfterCall,
            };
    }

    /// <summary>
    /// Stops play mode, refreshes the Asset Database, waits for importing and compilation to become idle, then reads
    /// diagnostics on a later editor frame. A <see cref="StepJob"/> is required because Unity may
    /// not publish the latest compile errors and warnings to the Console until after the frame in
    /// which <see cref="AssetDatabase.Refresh(ImportAssetOptions)"/> returns.
    /// </summary>
    public class RefreshJob : StepJob
    {
        public bool RefreshStarted;
        // A public field so it survives a domain reload with the rest of the job state.
        public string ConsoleMode = CompileResult.ConsoleModeErrors;

        // Evidence about compilation, all persisted so it survives the domain reload a successful
        // compile ends with. The session-wide counter (CompilationHelper.CompilationStartCount)
        // counts every compilation, including ones another job, an auto refresh or the user
        // started, so it only proves a compile is this refresh's when it moved during the
        // AssetDatabase.Refresh call itself (or the editor flipped to compiling across it).
        // A compile seen only later is reported as someone else's, never claimed.
        public int CompileCountAtRefresh = -1;
        public int CompileCountAfterRefresh = -1;
        public bool CompilingBeforeRefresh;
        public bool CompilingAfterRefresh;
        public bool SawCompiling;

        protected override JobStep[] BuildSteps() => new[]
        {
            JobStep.Nested("ensure-edit-mode",
                () => new StopPlayModeJob(),
                onComplete: () =>
                {
                    if (!LastSubJobSucceeded)
                        CompleteWithJson(LastSubJobResponseJson, failed: true);
                },
                skip: PlayModeState.IsStopped),
            new JobStep("refresh", Refresh),
            new JobStep("await-editor-idle", NoteCompiling,
                () => !CompilationHelper.IsCompiling() && !EditorApplication.isUpdating),
            new JobStep("read-diagnostics", Report),
        };

        private void NoteCompiling()
        {
            if (CompilationHelper.IsCompiling()) SawCompiling = true;
        }

        private void Refresh()
        {
            if (RefreshStarted) return;
            RefreshStarted = true;

            try
            {
                ReadConsole.HandleCommand(new JObject { ["action"] = "clear" });
                CompilationHelper.ResetCounts();
                CompilationHelper.EnsureScenesSavedBeforeReload();
                CompilingBeforeRefresh = CompilationHelper.IsCompiling();
                CompileCountAtRefresh = CompilationHelper.CompilationStartCount;
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                CompileCountAfterRefresh = CompilationHelper.CompilationStartCount;
                CompilingAfterRefresh = CompilationHelper.IsCompiling();
                NoteCompiling();
            }
            catch (System.Exception e)
            {
                CodelyLogger.LogError($"[ManageEditor] Refresh failed: {e}");
                FailWith(Response.ErrorWithCode(
                    "refresh_failed",
                    $"Asset database refresh failed: {e.Message}"));
            }
        }

        private void Report()
        {
            int? errors = CompilationHelper.GetCompilationErrors();
            int? warnings = CompilationHelper.GetCompilationWarnings();
            JObject console = ReadConsole.ReadForCompilationPipeline(ConsoleMode);
            bool includeConsole = console["included"]?.ToObject<bool?>() == true;
            bool consoleReadSucceeded =
                includeConsole && console["read_success"]?.ToObject<bool?>() == true;

            var attribution = CompileAttribution.Of(
                CompileCountAtRefresh, CompileCountAfterRefresh, CompilationHelper.CompilationStartCount,
                CompilingBeforeRefresh, CompilingAfterRefresh, SawCompiling);
            bool compiled = attribution == CompileAttribution.Own;
            bool otherCompilation = attribution == CompileAttribution.Other;
            // A compilation this refresh cannot prove is its own leaves the console unverified
            // for its edits; it is reported, not claimed.
            string outcome = otherCompilation
                ? CompileResult.OutcomeUnverified
                : CompileResult.OutcomeOf(compiled, errors);

            var data = new Dictionary<string, object>
            {
                ["status"] = "completed",
                ["pipeline_kind"] = "refresh",
                ["requires_console_validation"] = !consoleReadSucceeded,
                ["console"] = console,
                // Whether this refresh's own AssetDatabase.Refresh started a compilation, and how
                // that went (see CompileResult.OutcomeOf). A refresh that imported no script change
                // compiles nothing, and "success" then says nothing about the scripts.
                ["compile_observed"] = compiled,
                ["outcome"] = outcome,
            };
            if (otherCompilation)
                data["other_compilation_observed"] = true;
            data["compile_evidence"] = CompileAttribution.Evidence(
                CompileCountAtRefresh, CompileCountAfterRefresh, CompilationHelper.CompilationStartCount,
                CompilingBeforeRefresh, CompilingAfterRefresh);
            if (errors.HasValue)
            {
                data["errors"] = errors.Value;
                data["hasErrors"] = errors.Value > 0;
            }
            if (warnings.HasValue)
            {
                data["warnings"] = warnings.Value;
                data["hasWarnings"] = warnings.Value > 0;
            }

            bool hasErrors = errors.HasValue && errors.Value > 0;
            string message;
            if (otherCompilation)
                message = "Asset database refresh completed. A script compilation ran while it did, but this " +
                          "refresh did not start it (another job, an auto refresh or the user did), so the " +
                          "console does not verify this refresh's script edits; outcome is unverified.";
            else if (!compiled)
                message = hasErrors
                    ? "Asset database refresh completed with errors; no script compilation ran during this refresh."
                    : "Asset database refresh completed; no script compilation ran during this refresh, so any script edits were not imported or did not need compiling.";
            else if (outcome == CompileResult.OutcomeFailed)
                message = "Asset database refresh completed with errors: scripts were recompiled and the console reports errors.";
            else if (outcome == CompileResult.OutcomeSucceeded)
                message = "Asset database refresh completed successfully; scripts were recompiled without errors.";
            else
                message = "Asset database refresh completed; scripts were recompiled (validate via console).";
            if (includeConsole && !consoleReadSucceeded)
                message += " The console could not be embedded; read unity_console as a fallback.";
            Complete(Response.Success(message, data));
        }
    }

    /// <summary>Save scenes and request asset refresh; the CLI confirms the loaded actions.</summary>
    public class RefreshAppEditorSupportJob : StepJob
    {
        public bool RefreshStarted;
        protected override JobStep[] BuildSteps() => new[]
        {
            JobStep.Nested("ensure-edit-mode", () => new StopPlayModeJob(),
                onComplete: () =>
                {
                    if (!LastSubJobSucceeded) CompleteWithJson(LastSubJobResponseJson, failed: true);
                }, skip: PlayModeState.IsStopped),
            new JobStep("save-scenes", () =>
            {
                try
                {
                    if (!SaveScenes())
                        FailWith(Response.ErrorWithCode("scene_save_failed", "Cannot save all modified edit-mode scenes; asset refresh aborted."));
                }
                catch (System.Exception e)
                {
                    FailWith(Response.ErrorWithCode("scene_save_failed", $"Scene save failed; asset refresh aborted: {e.Message}"));
                }
            }),
            new JobStep("refresh-assets", () =>
            {
                try
                {
                    if (!RefreshStarted)
                    {
                        // Persisted by StepJobRunner across reload so the refresh is not replayed.
                        RefreshStarted = true;
                        RequestRefresh();
                    }
                    Complete(Response.Success("App Editor support refresh requested.", new { status = "refresh_requested" }));
                }
                catch (System.Exception e)
                {
                    FailWith(Response.ErrorWithCode("asset_refresh_failed", e.Message));
                }
            }),
        };

        protected virtual bool SaveScenes() => CompilationHelper.EnsureScenesSavedBeforeReload();
        protected virtual void RequestRefresh() => AssetDatabase.Refresh();
    }

    /// <summary>
    /// Waits until the editor is neither compiling nor importing, then reports the compilation
    /// result. Runs as the second half of <see cref="CompilePipelineJob"/>.
    /// </summary>
    public class WaitForCompileJob : StepJob
    {
        /// <summary>
        /// How long to keep looking for compilation to start before concluding it already finished
        /// (or never began). Wall-clock rather than a frame count: Unity flips isCompiling only
        /// after the asset refresh that precedes it, and on a large project that refresh runs for
        /// hundreds of frames, so a frame count expires long before the compile it was waiting for
        /// begins — answering "compilation completed successfully" with the previous build's error
        /// counts, before a single script has been rebuilt.
        ///
        /// The default is short so a bare wait ("is the editor compiling right now?") on an idle
        /// editor answers the honest "no" without stalling for the long window.
        /// <see cref="CompilePipelineJob"/>, which has just requested a compile and therefore
        /// knows one is coming, raises it well past Unity's start-up lag.
        /// </summary>
        public double SettleSeconds = 2;

        /// <summary>
        /// Session-clock deadline for the detect phase, pushed forward for as long as the editor is
        /// updating so the window only counts down against an idle editor.
        /// </summary>
        public double SettleUntil;

        public bool SawCompiling;
        // A bare wait embeds no console unless its owner asks for a view.
        public string ConsoleMode = CompileResult.ConsoleModeNone;

        /// <summary>
        /// <see cref="CompilationHelper.CompilationStartCount"/> before the compile this wait is
        /// for was requested (-1 when unknown). A compile can start and finish between two frames,
        /// so a raised counter also counts as an observed compile.
        /// </summary>
        public int CompileCountAtStart = -1;

        private bool CompileObserved =>
            SawCompiling || (CompileCountAtStart >= 0 && CompilationHelper.CompilationStartCount > CompileCountAtStart);

        protected override JobStep[] BuildSteps() => new[]
        {
            // Do not report "done" in the gap between requesting a compile and Unity actually
            // starting one — that would answer before a single script had been rebuilt.
            new JobStep("detect-compile",
                () =>
                {
                    // An import/refresh still in flight is what compilation comes out of, so the
                    // settle window does not start counting down until it ends — see SettleWindow.
                    SettleUntil = SettleWindow.Advance(
                        SettleUntil, EditorApplication.timeSinceStartup, SettleSeconds,
                        EditorApplication.isUpdating);
                    if (CompilationHelper.IsCompiling()) SawCompiling = true;
                },
                () => SawCompiling
                      || SettleWindow.Expired(SettleUntil, EditorApplication.timeSinceStartup,
                                              EditorApplication.isUpdating)),

            new JobStep("await-compile", null,
                () => !CompilationHelper.IsCompiling() && !EditorApplication.isUpdating),

            new JobStep("report", () => Complete(CompileResult.Build(CompileObserved, ConsoleMode))),
        };
    }

    /// <summary>
    /// The full compile pipeline: clear console, request compilation, then wait for it to finish —
    /// the second half as a nested <see cref="WaitForCompileJob"/>. Backs
    /// <c>start_compilation_pipeline</c> (alias <c>request_compile</c>), which can clear the
    /// script assembly cache first.
    /// </summary>
    public class CompilePipelineJob : StepJob
    {
        public bool ClearCache;
        public string ConsoleMode = CompileResult.ConsoleModeErrors;
        public bool CacheCleared;
        public bool Started;
        public int CompileCountAtStart = -1;

        protected override JobStep[] BuildSteps() => new[]
        {
            new JobStep("start-pipeline", StartPipeline),

            JobStep.Nested("await-compile",
                // We have just requested this compile, so wait properly for Unity to get around to
                // starting it rather than concluding after a couple of idle seconds that it never
                // will — see WaitForCompileJob.SettleSeconds.
                () => new WaitForCompileJob
                {
                    SettleSeconds = 30,
                    ConsoleMode = ConsoleMode,
                    CompileCountAtStart = CompileCountAtStart,
                },
                onComplete: ReportFromSubJob),
        };

        private void StartPipeline()
        {
            if (Started) return;
            Started = true;

            CompileCountAtStart = CompilationHelper.CompilationStartCount;
            var started = CompilationHelper.StartCompilationPipeline(ClearCache);
            if (started == null)
            {
                Fail("The compilation pipeline returned no response.");
                return;
            }

            var json = started as JObject ?? JObject.FromObject(started);

            if (json["success"]?.ToObject<bool?>() == false)
            {
                // Play-mode block and other refusals: message-only so the client renders a failure.
                Fail(json["message"]?.ToString()
                     ?? json["error"]?.ToString()
                     ?? "Failed to start the compilation pipeline.");
                return;
            }

            CacheCleared = json?["cache_cleared"]?.ToObject<bool?>() ?? false;
        }

        // Forward the nested wait's result as this job's own, annotated with what the start step
        // learned (whether the cache was cleared). The annotations go into the `data` payload,
        // which is the only part of the response the client unwraps to — see CompileResult.Build.
        private void ReportFromSubJob()
        {
            if (!LastSubJobSucceeded)
            {
                CompleteWithJson(LastSubJobResponseJson, failed: true);
                return;
            }

            var result = LastSubJobResponse;
            var payload = CompileResult.PayloadOf(result);
            if (payload == null)
            {
                Complete(CompileResult.Build(
                    compileObserved: true,
                    consoleMode: ConsoleMode));
                return;
            }

            if (ClearCache) payload["cache_cleared"] = CacheCleared;
            // Lets a caller tell "the compile ran and something went wrong" apart from "the
            // pipeline was refused before compiling" — only the former is worth retrying.
            payload["compile_started"] = true;

            CompleteWithJson(result.ToString(Formatting.None));
        }
    }

    /// <summary>
    /// Waits until every other in-flight bridge job — async task, step, and coroutine alike, as
    /// enrolled in <see cref="JobRegistry"/> — has finished, and the editor is neither compiling
    /// nor importing. Step-job form so the wait survives any domain reload the outstanding work
    /// triggers.
    ///
    /// The job is itself registered in the registry it watches, so jobs enrolled under
    /// <see cref="CommandName"/> are excluded from the wait — that covers this job and any
    /// concurrent wait_for_idle, which would otherwise hold each other in flight forever.
    /// </summary>
    public class WaitForIdleJob : StepJob
    {
        /// <summary>Registry name wait_for_idle jobs enroll under; excluded from the wait.</summary>
        public const string CommandName = "wait_for_idle";

        public double StartedAt;

        protected override JobStep[] BuildSteps() => new[]
        {
            new JobStep("await-idle",
                () => { if (StartedAt <= 0) StartedAt = EditorApplication.timeSinceStartup; },
                () => PendingJobs() == 0
                      && !CompilationHelper.IsCompiling()
                      && !EditorApplication.isUpdating),

            new JobStep("report", () => Complete(Response.Success(
                "Editor is idle: no jobs in flight, not compiling, not importing.",
                new
                {
                    pendingJobs = 0,
                    isCompiling = false,
                    isUpdating = false,
                    elapsed = StartedAt > 0 ? EditorApplication.timeSinceStartup - StartedAt : 0,
                }))),
        };

        private static int PendingJobs()
        {
            int count = 0;
            foreach (var handle in JobRegistry.Snapshot())
            {
                if (handle.Name != CommandName) count++;
            }
            return count;
        }
    }

    /// <summary>Enters play mode and answers once the editor is actually playing.</summary>
    public class PlayJob : StepJob
    {
        public bool Issued;
        public bool WasAlreadyPlaying;

        /// <summary>
        /// True when this job is the one that registered the <see cref="RunInBackgroundOverride"/>
        /// need. A request that arrives while play is already running takes none, and it must not
        /// retire the need of another call — that call may still be waiting on the same
        /// transition, and dropping its need lets play start with the setting restored.
        /// </summary>
        public bool AcquiredNeed;

        /// <summary>
        /// Frames to allow for the transition to begin. Entering play mode is refused outright when
        /// scripts do not compile, and Unity reports that only by leaving both isPlaying and
        /// isPlayingOrWillChangePlaymode false — there is no failure callback to hook.
        /// </summary>
        public int GraceFrames = 30;

        /// <summary>
        /// Seam for the request itself. An EditMode test run cannot let it through — entering play
        /// mode reloads the domain and aborts the run — so the fixtures that drive two concurrent
        /// PlayJobs replace it. Production never assigns it.
        /// </summary>
        internal static System.Action RequestPlayMode = () => EditorApplication.isPlaying = true;

        /// <summary>
        /// Play mode exit releases this through <c>EnteredEditMode</c>, but a job that ends before
        /// it gets there — canceled, timed out, dropped after a domain reload, or killed by a
        /// throwing step — would leave the need registered for the rest of the session, keeping the
        /// project's Run In Background setting forced. The runner calls this on every terminal path,
        /// so this is where the job lets go of the need it took — and only that one.
        /// </summary>
        public override void OnTerminated()
        {
            if (AcquiredNeed)
                RunInBackgroundOverride.Release(RunInBackgroundOverride.Reason.PlayMode);
        }

        protected override JobStep[] BuildSteps() => new[]
        {
            new JobStep("enter-play", () =>
            {
                if (Issued) return;
                Issued = true;
                WasAlreadyPlaying = EditorApplication.isPlaying;
                if (WasAlreadyPlaying) return;

                // Force the player loop to run at full speed even when the editor is not the
                // focused OS window; without this Time.frameCount barely advances in the
                // background. In the Editor this flag is the project's "Run In Background"
                // Player Setting, so it is held through RunInBackgroundOverride and released
                // when play mode ends instead of being left in ProjectSettings.asset.
                AcquiredNeed = RunInBackgroundOverride.Acquire(RunInBackgroundOverride.Reason.PlayMode);
                RequestPlayMode();
            }),

            new JobStep("await-playing", () =>
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                if (--GraceFrames <= 0)
                    Fail("Failed to enter play mode: the editor never started playing. " +
                         "This usually means scripts failed to compile — check the console.");
            },
            () => EditorApplication.isPlaying && !EditorApplication.isCompiling),

            new JobStep("report", () => Complete(Response.Success(
                WasAlreadyPlaying ? "Already in play mode." : "Entered play mode.",
                new { playMode = "playing", switched = !WasAlreadyPlaying }))),
        };
    }

    /// <summary>
    /// Sets the requested pause state and answers once the editor reaches it. Legacy pause
    /// requests omit an explicit target and retain the original toggle behavior.
    /// </summary>
    public class PauseJob : StepJob
    {
        public bool Issued;
        public bool TogglePaused;
        public bool TargetPaused;

        protected override JobStep[] BuildSteps() => new[]
        {
            new JobStep("set-pause", () =>
            {
                if (Issued) return;
                Issued = true;

                if (!EditorApplication.isPlaying)
                {
                    Fail("Cannot pause/resume: Not in play mode.");
                    return;
                }

                if (TogglePaused)
                    TargetPaused = !EditorApplication.isPaused;
                EditorApplication.isPaused = TargetPaused;
            }),

            new JobStep("await-pause", null,
                () => EditorApplication.isPaused == TargetPaused),

            new JobStep("report", () => Complete(Response.Success(
                TargetPaused ? "Game paused." : "Game resumed.",
                new { playMode = TargetPaused ? "paused" : "playing" }))),
        };
    }

    /// <summary>Leaves play mode and answers once the editor is back in edit mode.</summary>
    public class StopPlayModeJob : StepJob
    {
        public bool Issued;
        public bool WasPlaying;

        protected override JobStep[] BuildSteps() => new[]
        {
            new JobStep("request-stop", () =>
            {
                if (Issued) return;
                Issued = true;

                // A stop is warranted only when play is active or pending: this records whether
                // THIS job actually requested one. IsStopped() also gates on compilation, so
                // deriving the switch fact from it read a recompiling editor as "was playing"
                // and reported phantom "Exited play mode" switches that never happened.
                WasPlaying = EditorApplication.isPlaying
                             || EditorApplication.isPlayingOrWillChangePlaymode;
                if (WasPlaying)
                    EditorApplication.isPlaying = false;
            }),

            new JobStep("await-stop", null, PlayModeState.IsStopped),

            new JobStep("report", () => Complete(Response.Success(
                WasPlaying ? "Exited play mode." : "Already stopped (not in play mode).",
                new { playMode = "stopped", switched = WasPlaying }))),
        };
    }

    internal static class PlayModeState
    {
        /// <summary>
        /// True once play mode is fully over. isPlayingOrWillChangePlaymode stays true through the
        /// teardown, and exiting play mode reloads the domain, so the compile check keeps the job
        /// from answering while the editor is still rebuilding.
        /// </summary>
        public static bool IsStopped()
            => !EditorApplication.isPlaying
               && !EditorApplication.isPlayingOrWillChangePlaymode
               && !EditorApplication.isCompiling;

        /// <summary>
        /// The editor's current play state in the same vocabulary manage_editor.get_state reports
        /// (StateComposer): "playing", "paused", or "stopped".
        /// </summary>
        public static string Describe()
            => EditorApplication.isPaused ? "paused"
             : EditorApplication.isPlaying ? "playing"
             : "stopped";
    }
}
