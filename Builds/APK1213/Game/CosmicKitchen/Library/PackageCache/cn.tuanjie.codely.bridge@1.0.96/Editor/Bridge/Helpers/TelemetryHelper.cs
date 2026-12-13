using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Unity Bridge telemetry helper for collecting usage analytics
    /// Following privacy-first approach with easy opt-out mechanisms
    /// </summary>
    public static class TelemetryHelper
    {
        private const string TELEMETRY_DISABLED_KEY = "UnityTcp.TelemetryDisabled";
        private const string CUSTOMER_UUID_KEY = "UnityTcp.CustomerUUID";
        private static Action<Dictionary<string, object>> s_sender;
        
        /// <summary>
        /// Check if telemetry is enabled (can be disabled via Environment Variable or EditorPrefs)
        /// </summary>
        public static bool IsEnabled
        {
            get
            {
                // Check environment variables first. Comparison is ordinal-ignore-case:
                // a culture-sensitive ToLower() can miss uppercase variants in cultures
                // with different casing rules (e.g. Turkish 'I').
                var envDisable = Environment.GetEnvironmentVariable("DISABLE_TELEMETRY");
                if (!string.IsNullOrEmpty(envDisable) &&
                    (envDisable.Equals("true", StringComparison.OrdinalIgnoreCase) || envDisable == "1"))
                {
                    return false;
                }

                var unityMcpDisable = Environment.GetEnvironmentVariable("UNITY_MCP_DISABLE_TELEMETRY");
                if (!string.IsNullOrEmpty(unityMcpDisable) &&
                    (unityMcpDisable.Equals("true", StringComparison.OrdinalIgnoreCase) || unityMcpDisable == "1"))
                {
                    return false;
                }

                // Honor protocol-wide opt-out as well
                var mcpDisable = Environment.GetEnvironmentVariable("MCP_DISABLE_TELEMETRY");
                if (!string.IsNullOrEmpty(mcpDisable) &&
                    (mcpDisable.Equals("true", StringComparison.OrdinalIgnoreCase) || mcpDisable == "1"))
                {
                    return false;
                }

                // Check EditorPrefs
                return !UnityEditor.EditorPrefs.GetBool(TELEMETRY_DISABLED_KEY, false);
            }
        }
        
        /// <summary>
        /// Get or generate customer UUID for anonymous tracking.
        /// EditorPrefs is main-thread-only; callers must not invoke this from
        /// background workers (telemetry recording runs on the editor thread).
        /// </summary>
        public static string GetCustomerUUID()
        {
            var uuid = UnityEditor.EditorPrefs.GetString(CUSTOMER_UUID_KEY, "");
            if (string.IsNullOrEmpty(uuid))
            {
                uuid = System.Guid.NewGuid().ToString();
                UnityEditor.EditorPrefs.SetString(CUSTOMER_UUID_KEY, uuid);
            }
            return uuid;
        }
        
        /// <summary>
        /// Disable telemetry (stored in EditorPrefs)
        /// </summary>
        public static void DisableTelemetry()
        {
            UnityEditor.EditorPrefs.SetBool(TELEMETRY_DISABLED_KEY, true);
        }
        
        /// <summary>
        /// Enable telemetry (stored in EditorPrefs)
        /// </summary>
        public static void EnableTelemetry()
        {
            UnityEditor.EditorPrefs.SetBool(TELEMETRY_DISABLED_KEY, false);
        }
        
        /// <summary>
        /// Record a telemetry event. Payloads go to the sender registered via
        /// RegisterTelemetrySender (unregistered = dropped); without a sender the
        /// event is only echoed to the debug log.
        /// </summary>
        public static void RecordEvent(string eventType, Dictionary<string, object> data = null)
        {
            if (!IsEnabled)
                return;
                
            try
            {
                var telemetryData = new Dictionary<string, object>
                {
                    ["event_type"] = eventType,
                    ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    ["customer_uuid"] = GetCustomerUUID(),
                    ["unity_version"] = Application.unityVersion,
                    ["platform"] = Application.platform.ToString(),
                    ["source"] = "unity_bridge"
                };
                
                if (data != null)
                {
                    telemetryData["data"] = data;
                }
                
                // Hand off to the registered sender; with no sender registered the
                // payload is only echoed to the debug log below.
                SendTelemetryToPythonServer(telemetryData);
            }
            catch (Exception e)
            {
                // Never let telemetry errors interfere with functionality
                if (CodelyLogger.VerboseEnabled)
                {
                    CodelyLogger.LogWarning($"Telemetry error (non-blocking): {e.Message}");
                }
            }
        }
        
        /// <summary>
        /// Allows the bridge to register a concrete sender for telemetry payloads.
        /// </summary>
        public static void RegisterTelemetrySender(Action<Dictionary<string, object>> sender)
        {
            Interlocked.Exchange(ref s_sender, sender);
        }

        public static void UnregisterTelemetrySender()
        {
            Interlocked.Exchange(ref s_sender, null);
        }

        /// <summary>
        /// Returns the currently registered sender without changing it. Test fixtures use
        /// this to save the pre-existing registration and restore it in teardown, so a
        /// suite that swaps in a capture sender cannot drop a consumer the editor
        /// process already had.
        /// </summary>
        internal static Action<Dictionary<string, object>> GetRegisteredSenderForTests()
        {
            return Volatile.Read(ref s_sender);
        }

        /// <summary>
        /// Record bridge startup event
        /// </summary>
        public static void RecordBridgeStartup()
        {
            RecordEvent("bridge_startup", new Dictionary<string, object>
            {
                // Read from the package manifest like ListTools.BridgeVersion() does, so the
                // reported version tracks the shipped package instead of a stale literal
                // ("3.0.2" predates the UPM versioning reset to 1.0.x).
                ["bridge_version"] = BridgeVersion()
            });
        }

        private static string BridgeVersion()
        {
            try
            {
                // Same assembly as UnityTcpBridge's ListTools.BridgeVersion(); it carries the
                // package manifest version regardless of which helper asks for it.
                return UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                    typeof(UnityTcp.Editor.UnityTcpBridge).Assembly)?.version;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Exposes the resolved package version for tests. Returns the same string
        /// RecordBridgeStartup reports (null when the manifest lookup fails).
        /// </summary>
        internal static string GetReportedBridgeVersionForTests()
        {
            return BridgeVersion();
        }
        
        /// <summary>
        /// Record bridge connection event
        /// </summary>
        public static void RecordBridgeConnection(bool success, string error = null)
        {
            var data = new Dictionary<string, object>
            {
                ["success"] = success
            };
            
            if (!string.IsNullOrEmpty(error))
            {
                data["error"] = error.Substring(0, Math.Min(200, error.Length));
            }
            
            RecordEvent("bridge_connection", data);
        }
        
        /// <summary>
        /// Record tool execution from Unity side
        /// </summary>
        public static void RecordToolExecution(string toolName, bool success, float durationMs, string error = null)
        {
            var data = new Dictionary<string, object>
            {
                ["tool_name"] = toolName,
                ["success"] = success,
                ["duration_ms"] = Math.Round(durationMs, 2)
            };
            
            if (!string.IsNullOrEmpty(error))
            {
                data["error"] = error.Substring(0, Math.Min(200, error.Length));
            }
            
            RecordEvent("tool_execution_unity", data);
        }
        
        /// <summary>
        /// Delivers a payload to the registered sender. The name predates the
        /// sender indirection; there is no Python server in this package — the
        /// sender decides where payloads actually go.
        /// </summary>
        private static void SendTelemetryToPythonServer(Dictionary<string, object> telemetryData)
        {
            var sender = Volatile.Read(ref s_sender);
            if (sender != null)
            {
                try
                {
                    sender(telemetryData);
                    return;
                }
                catch (Exception e)
                {
                    if (CodelyLogger.VerboseEnabled)
                    {
                        CodelyLogger.LogWarning($"Telemetry sender error (non-blocking): {e.Message}");
                    }
                }
            }

            // Fallback: log when debug is enabled
            if (CodelyLogger.VerboseEnabled)
            {
                CodelyLogger.Log($"<b><color=#2EA3FF>MCP-TELEMETRY</color></b>: {telemetryData["event_type"]}");
            }
        }
        
    }
}