using System;
using System.Collections.Generic;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityTcp.Editor.Helpers;
using UnityTcp.Editor.Tools.Jobs;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// Mode-aware entry points for the split editor/runtime script commands.
    /// The outer StepJob owns the native request while any async script runner is detached and
    /// collected by job id, preventing the inner and outer runners from answering the same request.
    /// </summary>
    public static class ExecuteScriptCommand
    {
        public const string EditorCommandName = "exec_editor_script";
        public const string RuntimeCommandName = "exec_runtime_script";
        private const int ModeSwitchBudgetSeconds = 120;

        public static object HandleEditorScript(JObject @params)
            => Handle(@params, EditorCommandName, playMode: false);

        public static object HandleRuntimeScript(JObject @params)
            => Handle(@params, RuntimeCommandName, playMode: true);

        private static object Handle(JObject @params, string commandName, bool playMode)
        {
            @params = @params ?? new JObject();
            object validationError = Validate(@params, playMode);
            if (validationError != null)
                return validationError;

            int scriptTimeout = ExecuteCSharpScript.ResolveTimeoutSeconds(@params);
            int outerTimeout = scriptTimeout == 0
                ? 0
                : Math.Min(int.MaxValue - ModeSwitchBudgetSeconds, scriptTimeout) +
                  ModeSwitchBudgetSeconds;

            return StepJobRunner.Start(
                CommandContext.RequestId,
                commandName,
                new ScriptExecutionJob
                {
                    CommandName = commandName,
                    PlayMode = playMode,
                    ParamsJson = @params.ToString(Formatting.None),
                },
                outerTimeout);
        }

        internal static object Validate(JObject @params, bool playMode)
        {
            if (@params?["execution_mode"] != null)
                return Response.Error(
                    "'execution_mode' is not accepted by exec_editor_script or " +
                    "exec_runtime_script; the command name selects the required mode.");

            if (!playMode && @params?["record_game_view"] != null)
                return Response.Error(
                    "'record_game_view' is supported only by exec_runtime_script.");

            return null;
        }
    }

    /// <summary>
    /// Serialized orchestration state for a split script command. Params are retained as JSON text;
    /// no JObject, Task, iterator, or other domain-bound object is persisted.
    /// </summary>
    public class ScriptExecutionJob : StepJob
    {
        public string CommandName;
        public bool PlayMode;
        public string ParamsJson;
        public string InnerJobId;
        public bool ScriptStarted;
        // Set from the mode-switch sub-job's `switched` payload once it succeeds. A serialized
        // field so it survives the domain reload that entering/leaving play mode itself triggers
        // between the switch and the script's final response.
        public bool ModeSwitched;
        [JsonProperty]
        internal bool RequiresScriptTimeoutObservation { get; private set; }

        protected override JobStep[] BuildSteps() => new[]
        {
            JobStep.Nested(
                PlayMode ? "ensure-play-mode" : "ensure-edit-mode",
                CreateModeSwitchJob,
                OnModeSwitchComplete,
                skip: IsTargetModeReady),

            new JobStep(
                "start-script",
                StartScript,
                skip: () => IsFinished),

            new JobStep(
                "await-script",
                PollScript,
                () => IsFinished,
                () => IsFinished || string.IsNullOrEmpty(InnerJobId)),
        };

        protected virtual bool IsTargetModeReady()
            => PlayMode
                ? EditorApplication.isPlaying && !EditorApplication.isCompiling
                : PlayModeState.IsStopped();

        protected virtual StepJob CreateModeSwitchJob()
            => PlayMode ? (StepJob)new PlayJob() : new StopPlayModeJob();

        protected virtual object ExecuteScript(JObject @params)
            => ExecuteCSharpScript.HandleCommandForOrchestration(@params, CommandName, JobId);

        // Cancelling the call must stop the script, not just stop waiting for it: forward the
        // cancel to the inner Task/coroutine job and keep running until its outcome — which says
        // whether the work actually stopped — arrives through PollScript. Before the script has
        // started there is nothing to stop, so the runner ends the job right away.
        protected internal override bool OnCancelRequested(string reason)
        {
            if (IsFinished || !ScriptStarted || string.IsNullOrEmpty(InnerJobId))
                return false;
            JobControl.RequestCancel(InnerJobId, reason);
            return true;
        }

        protected virtual DetachedJobs.Status CheckInnerJob(
            string jobId, out string responseJson)
            => DetachedJobs.Check(jobId, out responseJson);

        private void OnModeSwitchComplete()
        {
            if (LastSubJobSucceeded)
            {
                ModeSwitched = (LastSubJobResponse?["data"] as JObject)?["switched"]
                    ?.ToObject<bool?>() == true;
                return;
            }

            if (!string.IsNullOrEmpty(LastSubJobResponseJson))
                CompleteWithJson(LastSubJobResponseJson, failed: true);
            else
                Fail($"Failed to prepare the mode required by {CommandName}; script was not executed.");
        }

        private void StartScript()
        {
            if (ScriptStarted)
                return;
            ScriptStarted = true;

            JObject @params;
            try
            {
                @params = string.IsNullOrEmpty(ParamsJson)
                    ? new JObject()
                    : JObject.Parse(ParamsJson);
            }
            catch (Exception ex)
            {
                Fail($"Could not restore parameters for {CommandName}: {ex.Message}");
                return;
            }

            object validationError = ExecuteScriptCommand.Validate(@params, PlayMode);
            if (validationError != null)
            {
                CompleteObject(validationError);
                return;
            }

            object result;
            try
            {
                result = ExecuteScript(@params);
            }
            catch (Exception ex)
            {
                Fail(JobRunnerBase.SafeError(ex));
                return;
            }

            if (result is JobContext inner)
            {
                InnerJobId = inner.JobId;
                return;
            }

            CompleteObject(result);
        }

        private void PollScript()
        {
            var status = CheckInnerJob(InnerJobId, out string responseJson);
            switch (status)
            {
                case DetachedJobs.Status.Pending:
                    return;
                case DetachedJobs.Status.Complete:
                    CompleteResponseJson(responseJson);
                    return;
                default:
                    Fail(
                        $"The asynchronous {CommandName} job disappeared before producing a result.");
                    return;
            }
        }

        private void CompleteObject(object response)
        {
            string json = JsonConvert.SerializeObject(
                response ?? Response.Success($"{CommandName} completed."));
            CompleteResponseJson(json);
        }

        private void CompleteResponseJson(string json)
        {
            bool failed = false;
            JObject response = null;
            try
            {
                response = JObject.Parse(json);
                failed = response?["success"]?.ToObject<bool?>() == false;
            }
            catch
            {
                // Preserve malformed inner output verbatim; delivery is still terminal.
            }

            if (response != null)
            {
                string code = response["code"]?.Type == JTokenType.String ? (string)response["code"] : null;
                bool finishedTimeout = failed && (code == JobOutcomes.TimedOutFinishedCode ||
                    code == JobOutcomes.TimedOutStoppedCode);
                RequiresScriptTimeoutObservation = failed && code == JobOutcomes.TimedOutStillRunningCode;
                bool observedTask = RequiresScriptTimeoutObservation &&
                    DetachedJobs.HasObservedScriptTimeout(JobId);
                json = AnnotateWithPlayMode(response, failed);
                if (finishedTimeout || observedTask)
                {
                    response["job_id"] = JobId;
                    string diagnostic = response.Value<string>("message") +
                        $" Check this script with unity_job(action: \"status\", job_id: \"{JobId}\").";
                    response["message"] = diagnostic;
                    response["error"] = diagnostic;
                    json = response.ToString(Formatting.None);
                }
                if (finishedTimeout)
                    DetachedJobs.RememberScriptTimeout(JobId, json);
            }

            CompleteWithJson(json, failed);
        }

        // The split commands change the editor's play mode before the script runs — entering it for
        // exec_runtime_script, leaving it for exec_editor_script — and the editor then stays there,
        // a side effect the inner script response says nothing about. Annotate the final response
        // with the live play state at delivery time (data.play_mode) and whether this call performed
        // the switch (data.mode_switched), plus a one-line message note when it did.
        //
        // Leave failure data as supplied by the script, including structured diagnostics.
        private string AnnotateWithPlayMode(JObject response, bool failed)
        {
            if (!failed)
            {
                var data = response["data"] as JObject;
                if (data == null)
                {
                    // The pipeline only ever produces object- or absent-shaped data; anything else
                    // is unexpected, so leave the response alone rather than corrupt the payload.
                    if (response["data"] != null)
                        return response.ToString(Formatting.None);
                    data = new JObject();
                    response["data"] = data;
                }

                data["play_mode"] = PlayModeState.Describe();
                data["mode_switched"] = ModeSwitched;
            }

            if (ModeSwitched)
            {
                string message = response["message"]?.ToString() ?? "";
                string annotated = message + (failed ? "\n\n" : "\n") + PlayModeNote();
                response["message"] = annotated;
                // Clients can omit the duplicate compile diagnostic when the texts match.
                if (failed && response["code"]?.Type == JTokenType.String && (string)response["code"] == "script_compile_failed" &&
                    response["error"]?.Type == JTokenType.String && (string)response["error"] == message)
                    response["error"] = annotated;
            }

            return response.ToString(Formatting.None);
        }

        private string PlayModeNote()
        {
            string action = PlayMode ? "entered Play Mode" : "exited Play Mode";
            return $"play mode: {action} for this script; current state: {PlayModeState.Describe()}.";
        }
    }
}
