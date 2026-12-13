using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("UnityTcp.Editor.Tests")]
// The engine-backed changes feed lives in its own assembly so it can reach the recorder's
// internal bindings; it still consumes this package's contract types.
[assembly: InternalsVisibleTo("Cn.Tuanjie.Codely.Bridge.ChangeFeed.Editor")]
