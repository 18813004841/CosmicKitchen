using System;
using System.Collections.Generic;
using UnityEditor.AgentAuthoring;

namespace Codely.ChangesFeed.Engine
{
    /// <summary>
    /// Outcome of closing the capture window. A native failure must stay distinguishable from
    /// "the window was open and nothing changed": the two lead to different retry and reporting
    /// decisions upstream, and collapsing them would hide a whole window of evidence.
    /// </summary>
    public struct EngineCaptureResult
    {
        public bool Success;
        public List<EngineFileRecord> Records;
        public string Error;

        public static EngineCaptureResult Ok(List<EngineFileRecord> records)
        {
            return new EngineCaptureResult
            {
                Success = true,
                Records = records ?? new List<EngineFileRecord>(),
            };
        }

        public static EngineCaptureResult Failed(string error)
        {
            return new EngineCaptureResult
            {
                Success = false,
                Error = string.IsNullOrEmpty(error) ? "unknown recorder failure" : error,
            };
        }
    }

    /// <summary>
    /// The only place that talks to the engine recorder.
    ///
    /// The binding type is internal to the editor and is exposed to this assembly by name through
    /// InternalsVisibleTo, so the calls are compile-checked instead of reflected. Everything
    /// downstream works on <see cref="EngineFileRecord"/>, which keeps the observable logic
    /// testable without the engine.
    /// </summary>
    public static class EngineCapture
    {
        /// <summary>
        /// Test seam: when set, it runs instead of the native close so the failure path can be
        /// exercised without breaking the editor. Production never assigns it.
        /// </summary>
        internal static Action StopFault;

        /// <summary>
        /// Opens a capture window. False when the editor refuses (Play Mode, asset import worker,
        /// an already open window, an unusable project root) or the binding throws.
        /// </summary>
        public static bool Start(string projectRoot)
        {
            if (string.IsNullOrEmpty(projectRoot)) return false;

            try
            {
                return AgentAuthoringBindings.StartCapture(projectRoot);
            }
            catch (Exception)
            {
                // A throwing binding is the same as an absent recorder for the caller.
                return false;
            }
        }

        public static bool IsCapturing()
        {
            try
            {
                return AgentAuthoringBindings.IsCapturing();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Closes the window and returns what it observed. The engine releases its copy before
        /// returning, so this list is the only one; an empty list means "nothing changed", which
        /// is why a failure must not be reported as one.
        /// </summary>
        public static EngineCaptureResult Stop()
        {
            if (StopFault != null)
            {
                try
                {
                    StopFault();
                }
                catch (Exception e)
                {
                    // The window was never closed, so the caller still owns a live capture.
                    return EngineCaptureResult.Failed(e.Message);
                }
            }

            FileBatch batch;
            try
            {
                batch = AgentAuthoringBindings.StopCapture();
            }
            catch (Exception e)
            {
                return EngineCaptureResult.Failed(e.Message);
            }

            if (batch == null)
            {
                // The window disappeared before it could be closed: no evidence was produced, and
                // an empty success would report that as "nothing changed".
                return EngineCaptureResult.Failed("the recorder had no open window to close");
            }

            var records = new List<EngineFileRecord>();
            if (batch.changes == null) return EngineCaptureResult.Ok(records);

            for (int i = 0; i < batch.changes.Length; i++)
            {
                FileRecord record = batch.changes[i];
                if (record == null) continue;

                var mapped = new EngineFileRecord { Path = record.path };

                var modify = record as ModifyFileRecord;
                if (modify != null)
                {
                    mapped.Kind = EngineFileChangeKind.Modified;
                    mapped.Unsaved = modify.unsaved;
                }
                else if (record is AddFileRecord)
                {
                    mapped.Kind = EngineFileChangeKind.Added;
                }
                else if (record is DeleteFileRecord)
                {
                    mapped.Kind = EngineFileChangeKind.Deleted;
                }
                else
                {
                    // A record type this build does not know: skip it rather than guess a kind.
                    continue;
                }

                records.Add(mapped);
            }

            return EngineCaptureResult.Ok(records);
        }
    }
}
