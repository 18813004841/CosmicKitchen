using System.Threading;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Helper class for main thread operations
    /// </summary>
    public static class MainThreadHelper
    {
        private static int mainThreadId;

        /// <summary>
        /// Initialize the main thread ID for safe thread checks
        /// Call this from the main thread during static constructor
        /// </summary>
        public static void InitializeMainThreadId()
        {
            try { mainThreadId = Thread.CurrentThread.ManagedThreadId; } catch { mainThreadId = 0; }
        }

        /// <summary>
        /// True when called from the Unity main thread. False when the main thread id was never
        /// initialized — callers that need a "safe on main thread" fast path should treat that
        /// as "not the main thread".
        /// </summary>
        public static bool IsMainThread
        {
            get
            {
                try { return mainThreadId != 0 && Thread.CurrentThread.ManagedThreadId == mainThreadId; }
                catch { return false; }
            }
        }
    }
}
