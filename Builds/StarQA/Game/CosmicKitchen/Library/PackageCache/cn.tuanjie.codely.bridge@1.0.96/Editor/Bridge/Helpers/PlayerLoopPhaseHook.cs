using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.LowLevel;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Calls back into the editor-side coroutine runner at two points of the Play Mode player
    /// loop: right after each physics step, and late in each frame, just before PresentAfterDraw.
    ///
    /// The runner is otherwise driven by <see cref="EditorApplication.update"/>, which runs once
    /// per editor tick — zero or several physics steps can pass between two ticks, so resuming a
    /// <see cref="WaitForFixedUpdate"/> there makes a loop of N yields span an unrelated number of
    /// steps. A player-loop system inside the FixedUpdate phase runs exactly once per step, which
    /// is the guarantee scripts that accumulate <c>Time.fixedDeltaTime</c> per yield rely on.
    ///
    /// The late-frame point serves <see cref="WaitForEndOfFrame"/> directly only in batch mode.
    /// With editor views, the Game View cameras render during the view repaint that follows the
    /// player loop, so no player-loop point is after them; those waits use Unity's native end of
    /// frame through <see cref="EndOfFrameProxy"/> instead, and this point only stands in for it
    /// while native end-of-frame coroutines stop running because the Game View does not render.
    /// Batch mode has no views to repaint and Unity does not reliably resume native end-of-frame
    /// waits there, so this point keeps such waits from hanging until their timeout.
    ///
    /// The physics-step point needs no scene object: appended to the end of the FixedUpdate phase,
    /// it runs after the step's physics simulation, where Unity resumes its own
    /// WaitForFixedUpdate.
    ///
    /// The hooks are added to the current loop without disturbing other systems, removed again
    /// when Play Mode ends, before a domain reload (the delegates would outlive their domain) and
    /// when the editor quits. Both systems are added together on the first wait, which always
    /// starts from an editor tick, so a later wait yielded from inside a player-loop callback
    /// never has to change the player loop while it runs.
    /// </summary>
    internal static class PlayerLoopPhaseHook
    {
        internal enum Phase
        {
            FixedStep,
            EndOfFrame,
        }

        // Marker types identify the inserted systems so they can be found and removed again.
        private struct FixedStepMarker { }
        private struct EndOfFrameMarker { }

        private static readonly List<Action> s_FixedStepWaiters = new List<Action>();
        private static readonly List<Action> s_EndOfFrameWaiters = new List<Action>();
        private static bool s_Subscribed;

        // The hook is reinstalled on every wait, so a missing anchor would otherwise be reported
        // on every frame a job waits.
        private static bool s_WarnedEndOfFrameFallback;

        /// <summary>Runs <paramref name="resume"/> once, at the next occurrence of the phase.</summary>
        public static void Enqueue(Phase phase, Action resume)
        {
            if (resume == null) throw new ArgumentNullException(nameof(resume));
            EnsureInstalled();
            (phase == Phase.FixedStep ? s_FixedStepWaiters : s_EndOfFrameWaiters).Add(resume);
        }

        public static void Remove(Action resume)
        {
            if (resume == null) return;
            s_FixedStepWaiters.Remove(resume);
            s_EndOfFrameWaiters.Remove(resume);
        }

        /// <summary>
        /// Inserts the hook systems when missing. Called on every wait and on editor ticks while a
        /// job waits, because another package may rebuild the player loop from Unity's default
        /// one and drop systems it did not add.
        ///
        /// Both systems are always installed together. Installed lazily, the late-frame system
        /// would be inserted by an end-of-frame wait yielded from a physics-step resume, that is,
        /// while the player loop is running, where the new system may only start running in the
        /// next frame and the wait would end one frame late.
        /// </summary>
        public static void EnsureInstalled()
        {
            Subscribe();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            bool hasFixed = Contains(loop, typeof(FixedStepMarker));
            bool hasEndOfFrame = Contains(loop, typeof(EndOfFrameMarker));
            if (hasFixed && hasEndOfFrame) return;

            if (!hasFixed &&
                !TryInsert(ref loop, typeof(UnityEngine.PlayerLoop.FixedUpdate),
                    new PlayerLoopSystem { type = typeof(FixedStepMarker), updateDelegate = OnFixedStep },
                    insertBefore: null, out _))
                throw new InvalidOperationException(
                    "Cannot wait for a physics step: the player loop has no FixedUpdate phase.");

            if (!hasEndOfFrame)
            {
                // Late in the frame, before PresentAfterDraw. It is not Unity's own end of frame:
                // batch mode uses it because no editor view renders after the player loop, and
                // with views it only stands in while the Game View does not render.
                if (!TryInsert(ref loop, typeof(UnityEngine.PlayerLoop.PostLateUpdate),
                        new PlayerLoopSystem { type = typeof(EndOfFrameMarker), updateDelegate = OnEndOfFrame },
                        insertBefore: typeof(UnityEngine.PlayerLoop.PostLateUpdate.PresentAfterDraw),
                        out bool anchored))
                    throw new InvalidOperationException(
                        "Cannot wait for the end of the frame: the player loop has no PostLateUpdate phase.");
                if (!anchored && !s_WarnedEndOfFrameFallback)
                {
                    s_WarnedEndOfFrameFallback = true;
                    CodelyLogger.LogWarning(
                        "[PlayerLoopPhaseHook] PresentAfterDraw was not found in the player loop; " +
                        "WaitForEndOfFrame resumes at the end of PostLateUpdate instead.");
                }
            }

            PlayerLoop.SetPlayerLoop(loop);
        }

        /// <summary>Removes the hook systems. Pending waiters are dropped: their jobs fail on the
        /// next editor tick because Play Mode is no longer running.</summary>
        public static void Uninstall()
        {
            s_FixedStepWaiters.Clear();
            s_EndOfFrameWaiters.Clear();

            var loop = PlayerLoop.GetCurrentPlayerLoop();
            if (!Contains(loop, typeof(FixedStepMarker)) && !Contains(loop, typeof(EndOfFrameMarker)))
                return;
            RemoveMarkers(ref loop);
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void OnFixedStep() => Drain(s_FixedStepWaiters);

        private static void OnEndOfFrame()
        {
            Drain(s_EndOfFrameWaiters);
            try { EndOfFrameProxy.OnPlayerLoopLateFrame(); }
            catch (Exception ex)
            {
                // A throwing player-loop delegate would be reported every frame.
                CodelyLogger.LogWarning($"[PlayerLoopPhaseHook] End-of-frame fallback failed: {ex.Message}");
            }
        }

        // Waiters that yield again re-enqueue themselves into the live list; draining a snapshot
        // keeps them for the next occurrence instead of resuming them twice in the same one.
        private static void Drain(List<Action> waiters)
        {
            if (waiters.Count == 0) return;
            var snapshot = waiters.ToArray();
            waiters.Clear();
            foreach (var resume in snapshot)
            {
                try { resume(); }
                catch (Exception ex)
                {
                    // A throwing player-loop delegate would be reported every frame and could
                    // starve the other waiters; the runner stores script faults itself, so
                    // anything reaching here is a bridge bug.
                    CodelyLogger.LogWarning($"[PlayerLoopPhaseHook] Resume failed: {ex.Message}");
                }
            }
        }

        private static void Subscribe()
        {
            if (s_Subscribed) return;
            s_Subscribed = true;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Uninstall;
            EditorApplication.quitting += Uninstall;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
                Uninstall();
        }

        private static bool Contains(PlayerLoopSystem system, Type marker)
        {
            if (system.type == marker) return true;
            if (system.subSystemList == null) return false;
            foreach (var child in system.subSystemList)
                if (Contains(child, marker)) return true;
            return false;
        }

        // anchored reports whether insertBefore was found; when it was not, the hook is appended
        // at the end of the phase.
        private static bool TryInsert(ref PlayerLoopSystem root, Type phase, PlayerLoopSystem hook,
                                      Type insertBefore, out bool anchored)
        {
            anchored = false;
            if (root.subSystemList == null) return false;
            for (int i = 0; i < root.subSystemList.Length; i++)
            {
                if (root.subSystemList[i].type != phase) continue;

                var phaseSystem = root.subSystemList[i];
                var children = new List<PlayerLoopSystem>(
                    phaseSystem.subSystemList ?? Array.Empty<PlayerLoopSystem>());
                int index = insertBefore == null ? -1 : children.FindIndex(s => s.type == insertBefore);
                anchored = index >= 0;
                if (index < 0) children.Add(hook);
                else children.Insert(index, hook);
                phaseSystem.subSystemList = children.ToArray();
                root.subSystemList[i] = phaseSystem;
                return true;
            }
            return false;
        }

        private static void RemoveMarkers(ref PlayerLoopSystem system)
        {
            if (system.subSystemList == null) return;
            var kept = new List<PlayerLoopSystem>(system.subSystemList.Length);
            foreach (var child in system.subSystemList)
            {
                if (child.type == typeof(FixedStepMarker) || child.type == typeof(EndOfFrameMarker))
                    continue;
                var copy = child;
                RemoveMarkers(ref copy);
                kept.Add(copy);
            }
            system.subSystemList = kept.ToArray();
        }
    }
}
