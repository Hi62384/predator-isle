using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace PredatorIsle;

/// <summary>Small, flushed startup journal that survives a native process crash.
/// Only initialization/teardown milestones are written, never per-frame work.</summary>
internal static class TerrainStartupDiagnostics
{
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    private static string? path;
    private static FileStream? output;
    private static StreamWriter? writer;
    private static string stage = "not started";
    private static long sequence;
    private static bool reportedFailure;
    internal static string LastStage => stage;
    internal static string JournalPath => path ?? "";

    internal static void Mark(string completedStage, string detail = "")
    {
        // Godot configuration and path conversion stay on the scene thread.
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Startup diagnostics must be recorded on the main thread.");
        stage = completedStage;
        GD.Print($"Terrain startup [{++sequence}]: {completedStage}{(detail.Length == 0 ? "" : "; " + detail)}");
        try
        {
            if (path is null)
            {
                string directory = ProjectSettings.GlobalizePath("user://diagnostics");
                Directory.CreateDirectory(directory);
                // Editor, client, authority and checks may run simultaneously
                // with the same user:// directory. One shared 'latest' journal
                // let a new process rotate away another process's milestones.
                string newPath = Path.Combine(directory,
                    $"terrain-startup-{DateTime.UtcNow:yyyyMMddTHHmmssfffffffZ}-{System.Environment.ProcessId}.jsonl");
                output = new FileStream(newPath, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.Read);
                writer = new StreamWriter(output);
                path = newPath;
                AppDomain.CurrentDomain.ProcessExit += (_, _) =>
                {
                    try { writer?.Dispose(); }
                    catch (IOException) { }
                };
                GD.Print("Terrain startup journal: " + path);
                RetainRecentJournals(directory);
            }
            using var process = Process.GetCurrentProcess();
            var record = new
            {
                sequence, stage, detail, utc = DateTimeOffset.UtcNow,
                elapsed_seconds = clock.Elapsed.TotalSeconds,
                process_id = System.Environment.ProcessId,
                working_set_bytes = process.WorkingSet64,
                managed_bytes = GC.GetTotalMemory(false),
                renderer = RenderingServer.GetCurrentRenderingMethod().ToString(),
                display = DisplayServer.GetName(),
                physics = ProjectSettings.GetSetting("physics/3d/physics_engine", "DEFAULT").AsString(),
                physics_threaded = ProjectSettings.GetSetting("physics/3d/run_on_separate_thread", false).AsBool()
            };
            writer!.WriteLine(JsonSerializer.Serialize(record));
            writer.Flush();
            output!.Flush(true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (!reportedFailure) GD.PushWarning("Could not save terrain startup diagnostics: " + error.Message);
            reportedFailure = true;
        }
    }

    private static void RetainRecentJournals(string directory)
    {
        var files = new DirectoryInfo(directory).GetFiles("terrain-startup-*.jsonl");
        Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
        for (int i = 16; i < files.Length; i++)
        {
            try
            {
                // An active process keeps its file open with FileShare.Read.
                // Keep the newest sixteen plus any older active journals;
                // never truncate another launch.
                using (var lease = new FileStream(files[i].FullName, FileMode.Open,
                    System.IO.FileAccess.ReadWrite, FileShare.None)) { }
                files[i].Delete();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
