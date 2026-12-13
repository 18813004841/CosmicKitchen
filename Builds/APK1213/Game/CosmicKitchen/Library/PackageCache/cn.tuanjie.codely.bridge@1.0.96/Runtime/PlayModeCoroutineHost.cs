using UnityEngine;

namespace UnityTcp.PlayModeHost
{
    /// <summary>
    /// An empty behaviour the editor bridge attaches to a hidden object in Play Mode so it can run
    /// native coroutines, such as one that yields Unity's own <see cref="WaitForEndOfFrame"/>.
    ///
    /// It lives in its own assembly because Unity refuses to attach behaviours that are defined
    /// in an editor-only assembly. The assembly targets every platform so the editor treats it as
    /// runtime code, and its UNITY_EDITOR constraint keeps it out of player builds.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class PlayModeCoroutineHost : MonoBehaviour
    {
    }
}
