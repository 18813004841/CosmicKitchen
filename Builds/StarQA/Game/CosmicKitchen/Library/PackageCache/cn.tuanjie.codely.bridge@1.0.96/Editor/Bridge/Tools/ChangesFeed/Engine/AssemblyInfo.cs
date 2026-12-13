using System.Runtime.CompilerServices;

// The session kernel is internal to the engine assembly; its tests drive the deadline directly
// instead of waiting five minutes for a real expiry.
[assembly: InternalsVisibleTo("Cn.Tuanjie.Codely.Bridge.ChangeFeed.Editor.Tests")]
