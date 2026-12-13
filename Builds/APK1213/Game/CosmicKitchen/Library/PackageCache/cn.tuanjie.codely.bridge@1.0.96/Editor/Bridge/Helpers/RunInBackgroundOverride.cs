using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Single owner of the editor-side <see cref="Application.runInBackground"/> override.
    ///
    /// In the Editor that property is the project-wide "Run In Background" Player Setting, so a
    /// direct write is flushed into ProjectSettings/ProjectSettings.asset the next time the project
    /// is saved explicitly (File > Save Project, AssetDatabase.SaveAssets) while the override is
    /// held. Callers that need the player loop to keep running while the editor is unfocused
    /// therefore acquire the override instead of assigning the flag, and release it once they no
    /// longer need it.
    ///
    /// Needs are tracked per reason rather than as nested save/restore pairs because bridge play
    /// mode and streaming capture can overlap in either order: the flag is forced while at least
    /// one reason is registered and restored once the last one goes away.
    ///
    /// The needs and the saved original live in SessionState: entering and exiting play mode
    /// reloads the domain, which wipes static fields but keeps session state. An editor closed
    /// while the override is still held restores the original on quit, so a leaked need cannot
    /// reach ProjectSettings.asset.
    ///
    /// A release that lands while play mode is running only drops the need: the editor hands the
    /// player loop its own copy of the setting during play, so a write there is discarded when play
    /// ends and would leave the project setting forced with no bookkeeping left to restore it.
    /// <see cref="PlayModeStateChange.EnteredEditMode"/> does the restore once the play-mode copy
    /// is gone. A caller that holds no job has no such hook, so it watches the transition instead:
    /// a refused one leaves both play-mode flags false and fires no callback at all.
    ///
    /// A release that lands while a play transition is still in flight keeps the value forced for
    /// the same reason: the transition hands the player loop the setting it finds when it starts,
    /// so restoring now would throttle the session the caller asked for — and a second request
    /// waiting on that same transition may have registered no need of its own to put the value
    /// back. The restore waits for the transition to settle instead.
    ///
    /// Streaming keeps the setting forced for the whole session in edit mode, so a project save
    /// taken during it serializes the forced value. The release rewrites that single field in
    /// ProjectSettings.asset and reads it back, without a global asset save: assets the user left
    /// dirty stay unsaved.
    ///
    /// A build started while the override is still held bakes the forced value into the player.
    /// That window is accepted: streaming hides the editor, builds are not taken from a bridge play
    /// session, and any build that follows a release reads the restored value.
    /// </summary>
    public static class RunInBackgroundOverride
    {
        /// <summary>Callers that need the player loop to run while the editor is unfocused.</summary>
        public enum Reason
        {
            /// <summary>Play mode entered through the bridge (play, single-frame step).</summary>
            PlayMode,

            /// <summary>Codely streaming capture is active in the editor.</summary>
            Streaming,
        }

        private const string PlayModeKey   = "Codely.RunInBackgroundOverride.PlayMode";
        private const string StreamingKey  = "Codely.RunInBackgroundOverride.Streaming";
        private const string OverriddenKey = "Codely.RunInBackgroundOverride.Overridden";
        private const string OriginalKey   = "Codely.RunInBackgroundOverride.Original";
        private const string BuildSuspendedKey = "Codely.RunInBackgroundOverride.BuildSuspended";

        private const int DefaultPlayStartGraceUpdates = 30;

        private static int  s_playStartGrace;
        private static bool s_watchingPlayStart;
        private static bool s_watchingDeferredRestore;
        private static Reason s_deferredReason;

        /// <summary>True while this class holds the flag forced to true.</summary>
        public static bool IsOverridden => SessionState.GetBool(OverriddenKey, false);

        /// <summary>
        /// Seam for <see cref="PlayTransitionPending"/>. An EditMode test run cannot request play
        /// mode — entering it reloads the domain and aborts the run — so the fixtures that need a
        /// transition in flight supply that state here. Production never assigns it.
        /// </summary>
        internal static Func<bool> PlayTransitionPendingProbe;

        /// <summary>
        /// Seam for <see cref="BuildInProgress"/>. An EditMode fixture cannot start a real build, so
        /// the fixtures that need the build window supply that state here. Production never assigns
        /// it.
        /// </summary>
        internal static Func<bool> BuildInProgressProbe;

        private static bool BuildSuspended => SessionState.GetBool(BuildSuspendedKey, false);

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.quitting += OnEditorQuitting;

            // A build restores the project value for its own duration (see SuspendForBuild); a
            // reload during that build must not put the override back before the build serializes
            // it. Re-subscribe so the override does come back once the build ends.
            if (BuildSuspended)
            {
                EditorApplication.update -= TickBuildSuspended;
                EditorApplication.update += TickBuildSuspended;
            }

            // A deferred release needs no recovery here. It only exists while a play transition is
            // in flight, and such a transition ends one of two ways: play starts, which reloads the
            // domain and leaves the value to EnteredEditMode, or Unity refuses the request, which
            // reloads nothing and lets the update watch settle it in the domain that armed it.
            ReassertIfNeeded();
        }

        /// <summary>
        /// Re-applies the forced value to whatever layer owns it right now. Play mode entry reloads
        /// the domain right after Acquire and the reload can drop the flag; leaving play mode throws
        /// away the play-mode copy of the setting, so a need that was registered while playing is no
        /// longer reflected in the edit-mode value.
        /// </summary>
        private static void ReassertIfNeeded()
        {
            if (BuildSuspended) return;   // the build must serialize the project value
            if (NeedsOverride() && !Application.runInBackground)
                Application.runInBackground = true;
        }

        /// <summary>
        /// Registers <paramref name="reason"/> as needing the flag; idempotent. True only when this
        /// call is the one that registered it: a second caller reuses the need of the first (a
        /// target switch inside one streaming session, say), and a caller that fails must not
        /// retire a need it does not own.
        /// </summary>
        public static bool Acquire(Reason reason) => Set(reason, true);

        /// <summary>Drops a previous <see cref="Acquire"/>; idempotent.</summary>
        public static void Release(Reason reason) => Set(reason, false);

        /// <summary>
        /// Confirms that a requested play mode actually started, and retires the need when it did
        /// not. Unity refuses play mode while scripts do not compile and reports that only by
        /// leaving both <c>isPlaying</c> and <c>isPlayingOrWillChangePlaymode</c> false, with no
        /// failure callback to hook. A caller that holds no job — single-frame step — has no other
        /// way to notice, and the need would keep the project setting forced for the rest of the
        /// session, where the next save writes it into ProjectSettings.asset. The grace is counted
        /// in editor updates, the cadence the runner gives PlayJob's identical wait.
        /// </summary>
        public static void VerifyPlayModeStarted(int graceUpdates = DefaultPlayStartGraceUpdates)
        {
            if (s_watchingPlayStart)
                return;   // one window for the request that took the need

            s_playStartGrace = graceUpdates;
            s_watchingPlayStart = true;
            EditorApplication.update += TickPlayStartWatch;
        }

        /// <summary>
        /// Abandons a <see cref="VerifyPlayModeStarted"/> window whose request never got as far as
        /// asking (a step that threw, say). The next request then gets a full grace of its own
        /// instead of inheriting a countdown that has already been running, which would release
        /// its need before its own transition had a chance to start.
        /// </summary>
        public static void CancelPlayModeStartVerification() => StopWatchingPlayStart();

        internal static void TickPlayStartWatch()
        {
            if (!s_watchingPlayStart)
                return;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // The transition took: the play session owns the value now, and its exit
                // releases the need. Checked on every tick rather than when arming, because a
                // transition that is refused can set the flag and clear it again without ever
                // reaching a callback.
                StopWatchingPlayStart();
                return;
            }

            if (--s_playStartGrace > 0)
                return;

            StopWatchingPlayStart();
            CodelyLogger.LogWarning(
                "[RunInBackground] Play mode never started — check the console for compile errors; " +
                "releasing the forced runInBackground so it cannot reach ProjectSettings.asset");
            Release(Reason.PlayMode);
        }

        private static void StopWatchingPlayStart()
        {
            EditorApplication.update -= TickPlayStartWatch;
            s_watchingPlayStart = false;
            s_playStartGrace = 0;
        }

        /// <summary>
        /// Whether the editor has accepted a play request that is still on its way to
        /// <c>isPlaying</c>. Unity raises it synchronously when the request is accepted and clears
        /// it either by entering play or by refusing the request.
        /// </summary>
        private static bool PlayTransitionPending()
            => PlayTransitionPendingProbe?.Invoke() ?? EditorApplication.isPlayingOrWillChangePlaymode;

        private static void WatchDeferredRestore()
        {
            if (s_watchingDeferredRestore) return;
            s_watchingDeferredRestore = true;
            EditorApplication.update += TickDeferredRestore;
        }

        /// <summary>
        /// Settles the value a release left forced for a play transition that was still in flight.
        /// The transition taking is the normal end of it: play mode owns a copy of the setting then,
        /// and <see cref="PlayModeStateChange.EnteredEditMode"/> restores it. A transition Unity
        /// refuses leaves both flags false and fires no callback at all, which is what this catches
        /// — without it the forced value would outlive every need that asked for it.
        /// </summary>
        internal static void TickDeferredRestore()
        {
            if (!s_watchingDeferredRestore)
                return;

            if (EditorApplication.isPlaying)
            {
                StopWatchingDeferredRestore();
                return;
            }

            if (PlayTransitionPending())
                return;

            // The transition is over. A need registered while it was in flight owns the value now;
            // otherwise this deferred release is the last one owed.
            if (NeedsOverride())
            {
                StopWatchingDeferredRestore();
                return;
            }

            if (IsOverridden)
                Restore(s_deferredReason);
            else
                StopWatchingDeferredRestore();
        }

        private static void StopWatchingDeferredRestore()
        {
            if (!s_watchingDeferredRestore) return;
            EditorApplication.update -= TickDeferredRestore;
            s_watchingDeferredRestore = false;
        }

        private static bool BuildInProgress()
            => BuildInProgressProbe?.Invoke() ?? BuildPipeline.isBuildingPlayer;

        /// <summary>
        /// A build serializes the project-wide setting into the player, so a build started while a
        /// reason is held would bake the forced value into the artifact. Restore the project value
        /// for the duration of the build instead; the update watch puts the override back once the
        /// build is over. A failed or canceled build never reaches a post-build callback, which is
        /// why this settles from the update loop rather than from one. The suspended flag lives in
        /// SessionState so a domain reload during the build does not re-force the value.
        /// </summary>
        internal static void SuspendForBuild()
        {
            if (!IsOverridden || !NeedsOverride())
                return;

            SessionState.SetBool(BuildSuspendedKey, true);
            bool original = SessionState.GetBool(OriginalKey, false);
            Application.runInBackground = original;
            PlayerSettings.runInBackground = original;
            EditorApplication.update -= TickBuildSuspended;
            EditorApplication.update += TickBuildSuspended;
        }

        /// <summary>
        /// Re-applies the override once the build that suspended it is over. While the build is
        /// still running the project value has to stay in place, including after the reload a build
        /// can trigger.
        /// </summary>
        internal static void TickBuildSuspended()
        {
            if (!BuildSuspended)
            {
                EditorApplication.update -= TickBuildSuspended;
                return;
            }

            if (BuildInProgress())
                return;

            EditorApplication.update -= TickBuildSuspended;
            SessionState.EraseBool(BuildSuspendedKey);
            ReassertIfNeeded();
        }

        private static void StopBuildSuspension()
        {
            EditorApplication.update -= TickBuildSuspended;
            SessionState.EraseBool(BuildSuspendedKey);
        }

        /// <summary>
        /// Retires a <see cref="Reason.PlayMode"/> need that nothing can release any more: it is
        /// called when a job's state could not be rebuilt, so its termination hook never runs.
        /// Safe only when no play transition can be holding the reason legitimately — a job that is
        /// still entering play sets <c>isPlayingOrWillChangePlaymode</c> before it yields.
        /// </summary>
        public static void ReleaseStalePlayModeNeed()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            Release(Reason.PlayMode);
        }

        private static bool Set(Reason reason, bool needed)
        {
            string key = reason == Reason.PlayMode ? PlayModeKey : StreamingKey;
            if (SessionState.GetBool(key, false) == needed)
                return false;

            SessionState.SetBool(key, needed);

            bool neededNow = NeedsOverride();
            if (neededNow && !IsOverridden)
            {
                // While playing this reads the play-mode copy, which starts equal to the project
                // value, so it is still the value to restore once play ends.
                bool original = Application.runInBackground;
                SessionState.SetBool(OriginalKey, original);
                SessionState.SetBool(OverriddenKey, true);
                Application.runInBackground = true;
                CodelyLogger.Log(
                    $"[RunInBackground] Forced by {reason}: runInBackground {original} -> true");
            }
            else if (!neededNow && IsOverridden)
            {
                if (EditorApplication.isPlaying)
                {
                    // Play mode owns a copy of the setting: writing here is discarded when play
                    // ends, which would clear the bookkeeping without touching the project value.
                    // Keep the need dropped and let EnteredEditMode restore.
                    CodelyLogger.Log(
                        $"[RunInBackground] Released by {reason} during play; restore deferred to EnteredEditMode");
                    return false;
                }

                if (PlayTransitionPending())
                {
                    // A play transition is on its way and hands the player loop the value it finds
                    // when it starts. Restoring here would throttle the session this request asked
                    // for, and another request waiting on the same transition usually registered no
                    // need of its own — it reused this one — so nothing would put the value back.
                    // Keep it forced and drop the bookkeeping once the transition settles.
                    s_deferredReason = reason;
                    WatchDeferredRestore();
                    CodelyLogger.Log(
                        $"[RunInBackground] Released by {reason} while play mode is starting; " +
                        "restore deferred until the transition settles");
                    return false;
                }

                Restore(reason);
            }

            // True for Acquire only when this call is the one that turned the need on.
            return needed;
        }

        private static void Restore(Reason reason)
        {
            StopWatchingDeferredRestore();
            StopBuildSuspension();

            bool original = SessionState.GetBool(OriginalKey, false);
            Application.runInBackground = original;
            SessionState.EraseBool(OverriddenKey);
            SessionState.EraseBool(OriginalKey);
            CodelyLogger.Log(
                $"[RunInBackground] Released by {reason}: runInBackground restored to {original}");

            RepairProjectSettingsIfSavedWhileForced(original);
        }

        /// <summary>
        /// A project save taken while the override was held persists the forced value into
        /// ProjectSettings.asset. Restoring the in-memory setting does not touch the file, so that
        /// save would leave the repository dirty until the user saved again.
        ///
        /// Only that one field is rewritten, by editing the file. A global
        /// <c>AssetDatabase.SaveAssets()</c> would do it through the documented "writes all unsaved
        /// asset changes" path, which would also persist unrelated dirty assets the user has not
        /// chosen to save. The write is read back to confirm, and any failure is reported instead of
        /// being counted as success.
        /// </summary>
        private static void RepairProjectSettingsIfSavedWhileForced(bool original)
        {
            try
            {
                string path = ProjectSettingsAssetPath;
                if (!TryReadRunInBackground(path, out bool forcedOnDisk))
                {
                    // Missing, unreadable, or the field appears zero or several times: whether the
                    // file still holds the forced value cannot be told, so say so instead of
                    // returning as if there were nothing to repair.
                    CodelyLogger.LogWarning(
                        "[RunInBackground] Released, but runInBackground could not be read back from " +
                        $"{path}; if the project was saved while the override was held, save it again " +
                        $"to write {original}.");
                    return;
                }
                if (forcedOnDisk == original)
                    return;

                bool written = TryWriteRunInBackground(path, original);
                bool confirmed = written && TryReadRunInBackground(path, out bool after) && after == original;
                if (!confirmed)
                {
                    CodelyLogger.LogWarning(
                        $"[RunInBackground] ProjectSettings.asset was saved while the override was held " +
                        $"and still holds runInBackground: {(forcedOnDisk ? 1 : 0)}; save the project again " +
                        $"to write {original}.");
                    return;
                }

                CodelyLogger.Log(
                    "[RunInBackground] ProjectSettings.asset was saved while the override was held; " +
                    $"wrote runInBackground: {original} back");
            }
            catch (Exception ex)
            {
                CodelyLogger.LogWarning(
                    $"[RunInBackground] Could not repair ProjectSettings.asset after a save during the " +
                    $"override; save the project again to clear it: {ex.Message}");
            }
        }

        private static string ProjectSettingsAssetPath
            => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty,
                            "ProjectSettings", "ProjectSettings.asset");

        /// <summary>
        /// Reads the flag from <paramref name="assetPath"/>. False when the file is missing,
        /// unreadable, has no such field, or has several: this asset carries one field today, and a
        /// future per-platform layout must not be guessed at.
        /// </summary>
        internal static bool TryReadRunInBackground(string assetPath, out bool value)
        {
            value = false;
            try
            {
                if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
                    return false;

                bool? found = null;
                foreach (string line in File.ReadLines(assetPath))
                {
                    int colon = line.IndexOf(':');
                    if (colon <= 0)
                        continue;
                    if (!line.Substring(0, colon).Trim().Equals("runInBackground", StringComparison.Ordinal))
                        continue;

                    if (found.HasValue)
                        return false;

                    found = line.Substring(colon + 1).Trim() == "1";
                }

                value = found == true;
                return found.HasValue;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Rewrites the flag in <paramref name="assetPath"/>, leaving every other byte of the file
        /// alone. Returns false when the file cannot be read or the field is not exactly one line.
        /// </summary>
        internal static bool TryWriteRunInBackground(string assetPath, bool value)
        {
            try
            {
                if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
                    return false;

                byte[] bytes = File.ReadAllBytes(assetPath);
                bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                var encoding = new UTF8Encoding(false);
                string text = encoding.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));

                string updated = Regex.Replace(
                    text,
                    @"(?m)^([ \t]*runInBackground[ \t]*:[ \t]*)[01]([ \t]*\r?)$",
                    m => m.Groups[1].Value + (value ? "1" : "0") + m.Groups[2].Value);
                if (updated == text)
                    return false;

                byte[] body = encoding.GetBytes(updated);
                byte[] preamble = bom ? new UTF8Encoding(true).GetPreamble() : Array.Empty<byte>();
                byte[] output = new byte[preamble.Length + body.Length];
                Buffer.BlockCopy(preamble, 0, output, 0, preamble.Length);
                Buffer.BlockCopy(body, 0, output, preamble.Length, body.Length);
                File.WriteAllBytes(assetPath, output);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool NeedsOverride()
            => SessionState.GetBool(PlayModeKey, false) || SessionState.GetBool(StreamingKey, false);

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            // EnteredEditMode lands after the player loop is torn down, so the speed the override
            // buys is no longer needed. Hooking the transition rather than only the bridge's own
            // stop action also covers stopping play mode from the toolbar.
            if (state != PlayModeStateChange.EnteredEditMode)
                return;

            Release(Reason.PlayMode);

            if (!NeedsOverride())
            {
                // A need dropped during play (canceled job, streaming that stopped mid-play) only
                // cleared its bit; the value write had to wait for the play-mode copy to go away.
                if (IsOverridden)
                    Restore(Reason.PlayMode);
                return;
            }

            // A need registered while playing forced the play-mode copy; that copy is gone now, so
            // the edit-mode value has to be forced again (no domain reload may have happened to do
            // it for us when Enter Play Mode Options turns reloads off).
            ReassertIfNeeded();
        }

        private static void OnEditorQuitting() => RestoreBeforeShutdown();

        /// <summary>
        /// Drops every need and writes the original back before the shutdown save serializes the
        /// project settings. A quit routinely happens with play mode still running, and there the
        /// property write only reaches the play-mode copy of the setting while the save serializes
        /// the project value — the one Acquire forced — and quitting fires no
        /// <see cref="PlayModeStateChange.EnteredEditMode"/> afterwards to restore it. The project
        /// setting is therefore written directly, and the file is repaired as well: a quit measured
        /// with play and streaming both held left the forced value in ProjectSettings.asset.
        /// </summary>
        internal static void RestoreBeforeShutdown()
        {
            StopWatchingDeferredRestore();
            StopBuildSuspension();

            SessionState.EraseBool(PlayModeKey);
            SessionState.EraseBool(StreamingKey);
            if (!IsOverridden)
                return;

            bool original = SessionState.GetBool(OriginalKey, false);
            Application.runInBackground = original;
            PlayerSettings.runInBackground = original;
            SessionState.EraseBool(OverriddenKey);
            SessionState.EraseBool(OriginalKey);
            RepairProjectSettingsIfSavedWhileForced(original);
        }
    }

    /// <summary>
    /// Keeps a build from serializing the forced value: the project value is restored before the
    /// build collects its settings, and <see cref="RunInBackgroundOverride.SuspendForBuild"/>'s
    /// update watch puts the override back once the build is over. Lives in this file so the whole
    /// ownership rule stays together.
    /// </summary>
    public sealed class RunInBackgroundOverrideBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => RunInBackgroundOverride.SuspendForBuild();
    }
}
