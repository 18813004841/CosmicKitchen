using System;
using System.Collections.Generic;
using System.Linq;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityTcp.Editor.Native;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Publishes the modal dialogs that block the editor main thread to every connected client.
    ///
    /// Kept apart from <see cref="DialogWatcher"/> on purpose: the watcher only detects and
    /// escalates (job detaching, command rejection), while the policy of what clients are told —
    /// when to announce, when to re-announce, when a dialog is closed — lives here. That also
    /// keeps two different bookkeepings from sharing one dictionary: the watcher's internal map
    /// decides detach/reuse, this one decides what the client already knows.
    ///
    /// Threading: the scan arrives on the watcher thread (Windows) or on the common-modes
    /// run-loop probe (macOS) — never on a context that may touch Unity APIs, because the main
    /// thread is usually blocked when dialogs are present. Everything here stays on that thread.
    /// </summary>
    internal static class ModalDialogNotifier
    {
        // Re-announce an open dialog on this cadence so a client that attached after the first
        // notification (stream re-entry, app relaunch) still learns about it.
        private const int ResendMs = 2000;

        // A failed `closed` is retried on the following scans while at least one client is
        // attached, and dropped once it has been outstanding this long. A count-based limit
        // would measure the scan cadence rather than the failure, and would make one constant
        // serve both "do not leak when nobody listens" and "deliver reliably" — the two pull in
        // opposite directions. Client presence already answers the first (see HasClient).
        private const int ClosedRetryWindowMs = 30000;

        private sealed class KnownDialog
        {
            public string Title;
            public string Signature;
        }

        private sealed class PendingClose
        {
            public string Title;
            public int FirstAttemptTick;
        }

        // What the client has actually been told: handle → content signature. A send that fails
        // is not recorded here, so the next scan retries it.
        private static readonly Dictionary<IntPtr, KnownDialog> s_known =
            new Dictionary<IntPtr, KnownDialog>();

        // `closed` notifications whose send failed, retried on the following scans.
        private static readonly Dictionary<IntPtr, PendingClose> s_pendingClose =
            new Dictionary<IntPtr, PendingClose>();

        private static int s_lastSendTick;

        [InitializeOnLoadMethod]
        private static void Register()
        {
            DialogWatcher.Scanned -= OnScanned;
            DialogWatcher.Scanned += OnScanned;
        }

        private static void OnScanned(IReadOnlyList<ModalDialogInfo> dialogs, bool stalled)
        {
            try
            {
                RetryPendingClose();

                var open = new HashSet<IntPtr>();
                foreach (ModalDialogInfo dialog in dialogs)
                    open.Add(dialog.Handle);

                // A dialog leaving the scan is the direct evidence that it closed; the main-thread
                // heartbeat is only an indirect signal and would make the card flicker.
                CloseDepartedDialogs(open);

                // Only a stalled main thread is worth telling clients about; while it is healthy
                // the scan still runs above so a departed dialog is closed out.
                if (!stalled) return;

                int now = Environment.TickCount;
                // One decision for the whole scan: computing it per dialog would let the first
                // successful send advance the shared clock and starve every other dialog.
                bool resendPass = unchecked(now - s_lastSendTick) >= ResendMs;
                bool sentAny = false;

                foreach (ModalDialogInfo dialog in dialogs)
                {
                    // Matches the watcher's own escalation gate: nothing to click on a buttonless
                    // popup, and self-resolving editor popups must stay invisible to clients.
                    if (!DialogWatcher.IsActionable(dialog)) continue;
                    if (DialogWatcher.IsIgnoredTitle(dialog.Title)) continue;

                    string signature = Signature(dialog);
                    bool known = s_known.TryGetValue(dialog.Handle, out KnownDialog entry);
                    bool changed = !known || entry.Signature != signature;
                    if (!changed && !resendPass) continue;

                    if (!SendDetected(dialog)) continue;

                    if (!known)
                    {
                        // A recycled handle must not inherit the previous dialog's pending close,
                        // or the new card would be retired the moment it appears.
                        s_pendingClose.Remove(dialog.Handle);
                        entry = new KnownDialog();
                        s_known[dialog.Handle] = entry;
                    }

                    entry.Title = dialog.Title;
                    entry.Signature = signature;
                    sentAny = true;
                }

                if (sentAny)
                    s_lastSendTick = now;
            }
            catch (Exception e)
            {
                // Never let a publishing failure escape into the watcher thread.
                CodelyLogger.LogWarning($"[DialogNotifier] publish failed: {e.Message}");
            }
        }

        private static void CloseDepartedDialogs(HashSet<IntPtr> open)
        {
            if (s_known.Count == 0) return;

            foreach (IntPtr handle in new List<IntPtr>(s_known.Keys))
            {
                if (open.Contains(handle)) continue;

                string title = s_known[handle].Title;
                s_known.Remove(handle);
                NotifyClosedOrQueue(handle, title);
            }
        }

        private static void NotifyClosedOrQueue(IntPtr handle, string title)
        {
            if (SendClosed(handle, title)) return;

            // Nobody can deliver it when no client is attached, and a client that connects
            // afterwards never saw the matching `detected` either — parking the entry would
            // only leak a card nobody is showing.
            if (!HasClient()) return;

            s_pendingClose[handle] = new PendingClose
            {
                Title = title,
                FirstAttemptTick = Environment.TickCount,
            };
        }

        private static void RetryPendingClose()
        {
            if (s_pendingClose.Count == 0) return;

            // Read once per pass: the count is a cheap int query, unlike GetConnectedClients,
            // whose shared snapshot buffer would race the main thread from this one.
            bool hasClient = HasClient();
            int now = Environment.TickCount;

            foreach (var pair in new List<KeyValuePair<IntPtr, PendingClose>>(s_pendingClose))
            {
                if (SendClosed(pair.Key, pair.Value.Title))
                    s_pendingClose.Remove(pair.Key);
                else if (!hasClient ||
                         unchecked(now - pair.Value.FirstAttemptTick) >= ClosedRetryWindowMs)
                    s_pendingClose.Remove(pair.Key);
            }
        }

        private static bool HasClient()
        {
            try
            {
                return UnityTcpBridge.IsRunning
                       && NativeUnityTcpBridgeHost.GetConnectionCount() > 0;
            }
            catch
            {
                return false;
            }
        }

        // Wire shape matches the previous notifications, with `dialog_id` added so clients can
        // correlate detected/closed without knowing the platform handle type.
        private static bool SendDetected(ModalDialogInfo dialog)
        {
            var payload = ModalDialogScanner.Describe(dialog);
            payload["event"] = "detected";
            payload["dialog_id"] = dialog.Handle.ToInt64().ToString();
            payload["timestamp"] = DateTime.UtcNow.ToString("o");
            return Send(payload);
        }

        private static bool SendClosed(IntPtr handle, string title)
        {
            return Send(new JObject
            {
                ["handle"] = handle.ToInt64(),
                ["dialog_id"] = handle.ToInt64().ToString(),
                ["title"] = title ?? string.Empty,
                ["event"] = "closed",
                ["timestamp"] = DateTime.UtcNow.ToString("o"),
            });
        }

        // Success means "enqueued to at least one client", not "the client has processed it": the
        // native bridge owns the socket, so no send step here can fail transiently. A false
        // therefore nearly always means no eligible client is attached — which is why the retry
        // policies above key off client presence instead of attempt counts.
        private static bool Send(JObject payload)
        {
            try
            {
                return UnityTcpBridge.IsRunning && UnityTcpBridge.NotifyAll(DialogWatcher.EventType, payload);
            }
            catch (Exception e)
            {
                CodelyLogger.Verbose($"[DialogNotifier] send failed: {e.Message}");
                return false;
            }
        }

        // Content signature: title, buttons and message. Buttons are often constructed a frame
        // after the window appears, so a dialog's first scan can carry an empty set and must be
        // re-announced once they show up.
        private static string Signature(ModalDialogInfo dialog)
        {
            var parts = new List<string> { dialog.Title ?? string.Empty };
            if (dialog.Buttons != null)
            {
                foreach (ModalButtonInfo button in dialog.Buttons)
                    parts.Add(button.Label);
            }
            parts.Add(dialog.Message ?? string.Empty);
            return string.Join("\u0001", parts);
        }
    }
}
