using System.Collections.Generic;

namespace Codely.ChangesFeed
{
    /// <summary>Everything the engine path knows when a recording ends.</summary>
    internal sealed class EngineReportInput
    {
        public string SessionId;
        public int Sequence;
        public int ResumeCount;
        public string StartedAtUtc;
        public string ExpiresAtUtc;
        public double DurationSeconds;
        public string StopReason;
        public bool AutoStopped;
        public string EditorVersion;
        public string ActiveScene;
        public string[] OpenScenes;
        public IList<FileChange> Files;
        public int Dropped;
    }

    /// <summary>
    /// Assembles the parts of the report the engine's file batch can fill: the file rows, the
    /// summary counters derived from them, and the empty object array the schema still requires.
    /// Kept free of engine types so it can be verified on any editor.
    /// </summary>
    internal static class EngineReportBuilder
    {
        public static ChangesFeedReport Build(EngineReportInput input)
        {
            input = input ?? new EngineReportInput();

            var report = new ChangesFeedReport
            {
                schemaVersion = ChangesFeedSchema.Version,
                recorder = new RecorderIdentity
                {
                    sessionId = input.SessionId ?? string.Empty,
                    sequence = input.Sequence,
                    resumeCount = input.ResumeCount,
                },
                startedAtUtc = input.StartedAtUtc ?? string.Empty,
                expiresAtUtc = input.ExpiresAtUtc ?? string.Empty,
                stoppedAtUtc = ChangeText.Now(),
                durationSeconds = input.DurationSeconds,
                autoStopped = input.AutoStopped,
                stopReason = string.IsNullOrEmpty(input.StopReason) ? StopReasons.Manual : input.StopReason,
                integrity = new IntegrityInfo(),
                project = new ProjectInfo
                {
                    editorVersion = input.EditorVersion ?? string.Empty,
                    activeScene = input.ActiveScene ?? string.Empty,
                    openScenes = input.OpenScenes ?? new string[0],
                },
            };

            ApplyFiles(report, input.Files, input.Dropped);
            return report;
        }

        public static void ApplyFiles(ChangesFeedReport report, IList<FileChange> files, int dropped)
        {
            var summary = new ChangeSummary();
            var rows = new List<FileChange>(files != null ? files.Count : 0);

            if (files != null)
            {
                for (int i = 0; i < files.Count; i++)
                {
                    FileChange file = files[i];
                    if (file == null) continue;

                    rows.Add(file);

                    switch (file.operation)
                    {
                        case ChangeOps.Add:
                            summary.fileAdd++;
                            break;
                        case ChangeOps.Modify:
                            summary.fileModify++;
                            break;
                        case ChangeOps.Delete:
                            summary.fileDelete++;
                            break;
                    }
                }
            }

            summary.totalChanges = rows.Count;
            summary.droppedChanges = dropped > 0 ? dropped : 0;
            summary.truncated = summary.droppedChanges > 0;

            report.files = rows.ToArray();
            // The engine recorder has no object stream; the schema still requires the array.
            report.objectChanges = new ObjectChange[0];
            report.summary = summary;
        }
    }
}
