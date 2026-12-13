#if !ENABLE_AGENT_AUTHORING
using System;
using UnityEditor;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Three-level identity used to tell "same recording", "same editor process" and
    /// "Nth recording in this process" apart. All values live in <see cref="SessionState"/>:
    /// memory-only, so they survive a domain reload but die with the editor process.
    /// </summary>
    public static class ChangesFeedIdentity
    {
        private const string InstanceKey = "Codely.ChangesFeed.identity";
        private const string SequenceKey = "Codely.ChangesFeed.sequence";

        /// <summary>
        /// Stable for the lifetime of one editor process (a fresh value is minted on every
        /// launch), which is what lets restore logic reject state carried by another process.
        /// </summary>
        public static string Current
        {
            get
            {
                try
                {
                    string existing = SessionState.GetString(InstanceKey, null);
                    if (!string.IsNullOrEmpty(existing)) return existing;

                    string created = BuildInstanceId();
                    SessionState.SetString(InstanceKey, created);
                    return created;
                }
                catch (Exception)
                {
                    return "e-unknown";
                }
            }
        }

        public static string NewSessionId(DateTime startedUtc)
        {
            // cf-<yyyyMMdd-HHmmss>-<4 hex>: human-sortable and collision-safe enough for a
            // single-process recorder.
            string stamp = startedUtc.ToUniversalTime()
                .ToString("yyyyMMdd-HHmmss", global::System.Globalization.CultureInfo.InvariantCulture);
            int suffix = UnityEngine.Random.Range(0, 0xFFFF);
            return $"cf-{stamp}-{suffix:x4}";
        }

        /// <summary>Monotonic per-process recording counter (never reused after Cancel).</summary>
        public static int NextSequence()
        {
            int current;
            try
            {
                string raw = SessionState.GetString(SequenceKey, null);
                int.TryParse(raw, out current);
            }
            catch (Exception)
            {
                current = 0;
            }

            int next = current + 1;
            try { SessionState.SetString(SequenceKey, next.ToString()); } catch (Exception) { }
            return next;
        }

        private static string BuildInstanceId()
        {
            int pid;
            try { pid = global::System.Diagnostics.Process.GetCurrentProcess().Id; }
            catch (Exception) { pid = 0; }

            long launchTicks = DateTime.UtcNow.Ticks;
            try { launchTicks = (long)(EditorApplication.timeSinceStartup * 1000d); }
            catch (Exception) { }

            unchecked
            {
                uint hash = (uint)pid * 2654435761u ^ (uint)launchTicks;
                return $"e-{hash & 0xFFFF:x4}";
            }
        }
    }
}
#endif
