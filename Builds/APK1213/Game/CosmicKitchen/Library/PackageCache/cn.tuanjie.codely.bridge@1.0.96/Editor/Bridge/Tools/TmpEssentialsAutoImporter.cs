using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// Imports missing TMP essentials requested by package/menu/script tools. Existing
    /// Resources remain valid after relocation. Pending requests survive domain reload;
    /// imports run only in stable Edit Mode and settle from the native import outcome.
    /// </summary>
    [InitializeOnLoad]
    public static class TmpEssentialsAutoImporter
    {
        private const string PendingKey = "Codely.TmpEssentials.Pending";
        private const string ImportingKey = "Codely.TmpEssentials.Importing";
        private const string DeadlineKey = "Codely.TmpEssentials.Deadline";
        private const string PackageName = "TMP Essential Resources";
        private const int MaxAttempts = 30;
        private static int _attempts;
        private static bool _importing;

        static TmpEssentialsAutoImporter()
        {
            if (EditorAutomationGuard.ShouldSkipBridgeAutoStart()) return;
            if (SessionState.GetBool(ImportingKey, false)) WatchImport();
            else if (SessionState.GetBool(PendingKey, false))
            {
                EnsurePlayModeHook();
                QueueImport();
            }
        }

        internal static bool HasEssentialResources()
        {
            var settingsType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("TMPro.TMP_Settings")).FirstOrDefault(t => t != null);
            // Match TMP's runtime lookup, including relocated Resources folders.
            return settingsType != null && Resources.Load("TMP Settings", settingsType) != null;
        }

        public static void ScheduleImport()
        {
            if (_importing) return;
            if (HasEssentialResources()) { Finish(true); return; }
            if (!SessionState.GetBool(PendingKey, false)) _attempts = 0;
            SessionState.SetBool(PendingKey, true);
            EnsurePlayModeHook();
            QueueImport();
        }

        private static void QueueImport()
        {
            EditorApplication.delayCall -= TryImport;
            EditorApplication.delayCall += TryImport;
        }
        private static void EnsurePlayModeHook()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }
        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) EditorApplication.delayCall -= TryImport;
            else if (state == PlayModeStateChange.EnteredEditMode && !_importing && SessionState.GetBool(PendingKey, false)) QueueImport();
        }

        private static void TryImport()
        {
            if (_importing || !SessionState.GetBool(PendingKey, false)) return;
            // Keep a single pending request for EnteredEditMode, rather than polling in play.
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { QueueImport(); return; }
            try
            {
                if (HasEssentialResources()) { Finish(true); return; }
                var importerType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("TMPro.TMP_PackageResourceImporter")).FirstOrDefault(t => t != null);
                if (importerType == null)
                {
                    if (++_attempts <= MaxAttempts) QueueImport();
                    else Finish(false, "TMP assembly never loaded.");
                    return;
                }
                var method = importerType.GetMethod("ImportResources",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
                if (method == null) { Finish(false, "TMP_PackageResourceImporter.ImportResources not found."); return; }
                object[] args = method.GetParameters().Length >= 3
                    ? new object[] { true, false, false } : new object[] { true, false };
                object target = method.IsStatic ? null : Activator.CreateInstance(importerType, nonPublic: true);
                SessionState.SetFloat(DeadlineKey, (float)(EditorApplication.timeSinceStartup + 120));
                WatchImport(); // Native failures may be synchronous log errors, not exceptions.
                method.Invoke(target, args);
            }
            catch (Exception e) { Finish(false, (e.InnerException ?? e).Message); }
        }

        private static void WatchImport()
        {
            _importing = true;
            SessionState.SetBool(ImportingKey, true);
            AssetDatabase.importPackageCompleted -= OnCompleted;
            AssetDatabase.importPackageCompleted += OnCompleted;
            AssetDatabase.importPackageFailed -= OnFailed;
            AssetDatabase.importPackageFailed += OnFailed;
            AssetDatabase.importPackageCancelled -= OnCancelled;
            AssetDatabase.importPackageCancelled += OnCancelled;
            Application.logMessageReceived -= OnImportLog;
            Application.logMessageReceived += OnImportLog;
            EditorApplication.update -= CheckDeadline;
            EditorApplication.update += CheckDeadline;
        }
        private static void OnCompleted(string package)
        {
            if (package == PackageName) Finish(HasEssentialResources(), "Import completed without loadable TMP settings.");
        }
        private static void OnFailed(string package, string error)
        {
            if (package == PackageName) Finish(false, error);
        }
        private static void OnCancelled(string package)
        {
            if (package == PackageName) Finish(false, "Import cancelled.");
        }
        private static void OnImportLog(string message, string trace, LogType type)
        {
            if (_importing && (type == LogType.Error || type == LogType.Exception) &&
                message.StartsWith("Failed to import package", StringComparison.OrdinalIgnoreCase)) Finish(false, message);
        }
        private static void CheckDeadline()
        {
            if (_importing && EditorApplication.timeSinceStartup >= SessionState.GetFloat(DeadlineKey, 0))
                Finish(false, "Import did not report completion within 120 seconds.");
        }

        private static void Finish(bool success, string error = null)
        {
            bool imported = _importing;
            _importing = false;
            SessionState.EraseBool(PendingKey);
            SessionState.EraseBool(ImportingKey);
            SessionState.EraseFloat(DeadlineKey);
            EditorApplication.delayCall -= TryImport;
            EditorApplication.update -= CheckDeadline;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssetDatabase.importPackageCompleted -= OnCompleted;
            AssetDatabase.importPackageFailed -= OnFailed;
            AssetDatabase.importPackageCancelled -= OnCancelled;
            Application.logMessageReceived -= OnImportLog;
            if (!success) CodelyLogger.LogWarning($"[TmpEssentialsAutoImporter] Auto-import failed: {error}");
            else
            {
                CloseImporterWindowIfOpen();
                if (imported) CodelyLogger.Log("[TmpEssentialsAutoImporter] Imported TMP essential resources silently.");
            }
        }
        private static void CloseImporterWindowIfOpen()
        {
            Type windowType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("TMPro.TMP_PackageResourceImporterWindow")).FirstOrDefault(t => t != null);
            if (windowType == null) return;
            foreach (EditorWindow w in Resources.FindObjectsOfTypeAll(windowType).OfType<EditorWindow>()) w.Close();
        }
    }
}
