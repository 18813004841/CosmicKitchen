using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityTcp.PlayModeHost;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Resumes editor-driven coroutine jobs at Unity's own end of frame in Play Mode.
    ///
    /// Scripts yield <see cref="WaitForEndOfFrame"/> to read what the frame rendered, for example
    /// with <c>ScreenCapture</c>. In the Editor the Game View cameras render during the editor's
    /// view repaint, after every player-loop phase a bridge hook could join, so no player-loop
    /// point can stand in for the end of the frame. Unity's native wait resumes after all views
    /// have rendered, so a hidden <see cref="PlayModeCoroutineHost"/> runs one native coroutine
    /// that yields it each frame and drains the jobs waiting for that frame.
    ///
    /// When the Game View does not render (hidden behind another tab, or closed), Unity may stop
    /// running native end-of-frame coroutines, and every wait would hang until its job times out.
    /// The late-frame player-loop point of <see cref="PlayerLoopPhaseHook"/> therefore counts the
    /// Play Mode frames that pass without a native drain; after
    /// <see cref="FallbackFrameThreshold"/> of them it drains the same queue itself, once per
    /// frame, until a native drain runs again. Those resumes come before the frame is drawn, so a
    /// screen read sees the previous frame; a warning says so once per Play Mode session.
    ///
    /// Both paths take their resumes out of one queue before invoking them, so each queued resume
    /// runs exactly once, by whichever path drains it first. A resume queued after a drain of the
    /// current frame waits for the next frame, whichever path drains then.
    ///
    /// The host object exists only in Play Mode: it is created on the first wait, hidden from the
    /// Hierarchy and never saved, kept across scene loads, and destroyed when Play Mode ends,
    /// before a domain reload and when the editor quits. Its pending resumes are dropped at that
    /// point, so the runner fails those jobs on its next tick instead of waiting for a frame that
    /// will never end.
    /// </summary>
    internal static class EndOfFrameProxy
    {
        private const string HostName = "Codely.EndOfFrameHost";

        /// <summary>
        /// Play Mode frames without a native drain after which the late-frame player-loop point
        /// takes over. Long enough to ride out a frame or two in which the views skip a repaint,
        /// short enough that a stalled wait is not noticeably late.
        /// </summary>
        internal const int FallbackFrameThreshold = 10;

        private struct Waiter
        {
            public Action Resume;
            // The first frame whose drain may run this resume.
            public int ReadyFrame;
        }

        private static readonly WaitForEndOfFrame s_EndOfFrame = new WaitForEndOfFrame();
        private static readonly List<Waiter> s_Waiters = new List<Waiter>();
        private static PlayModeCoroutineHost s_Host;
        private static bool s_Subscribed;

        // Frame of the last drain by either path, so a resume queued after it waits a frame.
        private static int s_LastDrainFrame = -1;
        // Counted at the late-frame point and reset by every native drain.
        private static int s_FramesWithoutNativeDrain;
        private static bool s_WarnedFallback;

        /// <summary>
        /// Test-only: makes the native coroutine skip its drain, as when the Game View does not
        /// render, so the fallback can be exercised with the Game View visible. Cleared when Play
        /// Mode ends.
        /// </summary>
        internal static bool SuppressNativeDrainsForTests;

        /// <summary>Resumes run by each path since Play Mode started; for tests.</summary>
        internal static int NativeResumeCount { get; private set; }
        internal static int FallbackResumeCount { get; private set; }

        internal static int PendingCount => s_Waiters.Count;

        internal static bool IsFallbackActive => s_FramesWithoutNativeDrain >= FallbackFrameThreshold;

        /// <summary>Runs <paramref name="resume"/> once, at the end of the current Play Mode frame.</summary>
        public static void Enqueue(Action resume)
        {
            if (resume == null) throw new ArgumentNullException(nameof(resume));
            // Outside Play Mode the host's coroutine never runs, and the hidden object would only
            // linger until something destroyed it.
            if (!Application.isPlaying)
                throw new InvalidOperationException("Waiting for the end of the frame requires Play Mode.");
            EnsureHost();
            int frame = Time.frameCount;
            // A job that yields again from inside a drain, or any wait queued after this frame's
            // drain, must not run in a second drain of the same frame: the native drain and the
            // fallback can both run in a frame in which the Game View starts rendering again.
            s_Waiters.Add(new Waiter
            {
                Resume = resume,
                ReadyFrame = s_LastDrainFrame == frame ? frame + 1 : frame,
            });
        }

        public static void Remove(Action resume)
        {
            if (resume == null) return;
            int index = IndexOf(resume);
            if (index >= 0) s_Waiters.RemoveAt(index);
        }

        /// <summary>
        /// False once a queued resume can no longer run: Play Mode ended or the host object was
        /// destroyed, which both drop the queue.
        /// </summary>
        public static bool IsPending(Action resume)
            // Unity's null check: the host can also be destroyed by something other than
            // Shutdown, for example a script that destroys every object it can find.
            => resume != null && s_Host != null && IndexOf(resume) >= 0;

        /// <summary>Every host object currently alive, hidden ones included.</summary>
        internal static PlayModeCoroutineHost[] FindHosts()
            => Resources.FindObjectsOfTypeAll<PlayModeCoroutineHost>();

        /// <summary>Destroys the host object and drops every pending resume.</summary>
        public static void Shutdown()
        {
            s_Waiters.Clear();
            s_Host = null;
            s_LastDrainFrame = -1;
            s_FramesWithoutNativeDrain = 0;
            s_WarnedFallback = false;
            SuppressNativeDrainsForTests = false;
            NativeResumeCount = 0;
            FallbackResumeCount = 0;
            DestroyHosts();
        }

        /// <summary>
        /// Called from the late-frame player-loop point once per player frame. Takes over the
        /// drain while native end-of-frame coroutines have stopped running.
        /// </summary>
        internal static void OnPlayerLoopLateFrame()
        {
            // Unity's null check: without a live host there is no native drain to stand in for,
            // and the runner fails the waits of a destroyed host on its next tick. Paused frames
            // do not count, so stepping frames while paused cannot switch the fallback on, and no
            // fallback resume runs while paused.
            if (s_Host == null || !Application.isPlaying || EditorApplication.isPaused) return;
            if (s_FramesWithoutNativeDrain < FallbackFrameThreshold)
                s_FramesWithoutNativeDrain++;
            if (!IsFallbackActive || s_Waiters.Count == 0) return;

            if (!s_WarnedFallback)
            {
                s_WarnedFallback = true;
                CodelyLogger.LogWarning(
                    "[EndOfFrameProxy] Game View is not rendering; WaitForEndOfFrame resumes at the " +
                    "end of the player loop instead, before the frame is drawn, until the Game View " +
                    "renders again.");
            }
            FallbackResumeCount += Drain();
        }

        private static int IndexOf(Action resume)
        {
            for (int i = 0; i < s_Waiters.Count; i++)
                if (s_Waiters[i].Resume == resume) return i;
            return -1;
        }

        private static void EnsureHost()
        {
            Subscribe();
            if (s_Host != null) return;
            // A host this domain no longer tracks would keep running a coroutine nobody drains.
            DestroyHosts();

            var go = new GameObject(HostName) { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            var host = go.AddComponent<PlayModeCoroutineHost>();
            s_Host = host;
            // The new host's coroutine has not had a chance to run yet.
            s_FramesWithoutNativeDrain = 0;
            host.StartCoroutine(DrainAtEndOfEveryFrame(host));
        }

        private static void DestroyHosts()
        {
            foreach (var host in FindHosts())
            {
                if (host != null)
                    UnityEngine.Object.DestroyImmediate(host.gameObject);
            }
        }

        private static IEnumerator DrainAtEndOfEveryFrame(PlayModeCoroutineHost host)
        {
            while (true)
            {
                yield return s_EndOfFrame;
                // A replaced host's coroutine must not resume the new host's waiters.
                if (s_Host != host) yield break;
                if (SuppressNativeDrainsForTests) continue;
                s_FramesWithoutNativeDrain = 0;
                NativeResumeCount += Drain();
            }
        }

        // Takes every resume that is due in this frame out of the queue before invoking any of
        // them, so a resume claimed here can be run neither by the other path nor by a later
        // drain; one that re-enqueues itself is not due before the next frame.
        private static int Drain()
        {
            int frame = Time.frameCount;
            s_LastDrainFrame = frame;
            if (s_Waiters.Count == 0) return 0;

            var due = new List<Action>(s_Waiters.Count);
            for (int i = 0; i < s_Waiters.Count;)
            {
                if (s_Waiters[i].ReadyFrame <= frame)
                {
                    due.Add(s_Waiters[i].Resume);
                    s_Waiters.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }

            foreach (var resume in due)
            {
                try { resume(); }
                catch (Exception ex)
                {
                    // The runner stores script faults itself, so anything reaching here is a
                    // bridge bug; it must not starve the other waiters of this frame.
                    CodelyLogger.LogWarning($"[EndOfFrameProxy] Resume failed: {ex.Message}");
                }
            }
            return due.Count;
        }

        private static void Subscribe()
        {
            if (s_Subscribed) return;
            s_Subscribed = true;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            EditorApplication.quitting += Shutdown;
        }

        // A hidden, unsaved object created in Play Mode is not removed when Play Mode ends, so the
        // host is destroyed explicitly.
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
                Shutdown();
        }
    }
}
