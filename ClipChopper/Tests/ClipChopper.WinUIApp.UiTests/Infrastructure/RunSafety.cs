using System.Diagnostics;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Platform;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal static class RunSafety
{
    private static readonly string Log = Path.Combine(TestPaths.ArtifactsDir, $"processes-{Environment.ProcessId}.log");
    private static readonly KillOnCloseJob HostJob;
    private static readonly EventCursor SystemLog;
    private static readonly EventCursor ApplicationLog;
    private static readonly RunGuard Guard = new();

    static RunSafety()
    {
        using var host = Process.GetCurrentProcess();
        // Keep the handle open across all tests and fixture teardown.
        HostJob = KillOnCloseJob.AssignHost(host);
        SystemLog = new EventCursor("System", host.StartTime);
        ApplicationLog = new EventCursor("Application", host.StartTime);
    }

    public static string? Test { get; set; }

    public static void ThrowIfStopped()
    {
        Guard.Check();
        SystemLog.Check(Guard);
        ApplicationLog.Check(Guard);
        Guard.Check();
    }

    public static void Stop(string reason) => Guard.Stop(reason);

    public static void FinishTest()
    {
        if (!HostJob.WaitForChildren(UiTiming.Timeout, UiTiming.PollInterval))
        {
            Stop($"A child of test host {Environment.ProcessId} is still running after {Test}.");
        }
        Test = null;
        ThrowIfStopped();
    }

    public static Task<ExportResult> WaitForSaveAsync(Task<ExportResult> save) =>
        Guard.WaitForSaveAsync(save, UiTiming.Timeout);

    public static async Task<IReadOnlySet<string>> WaitForEncodersAsync(EncoderCheck check)
    {
        var available = await check.Current;
        if (check.Failure is { } failure)
        {
            Stop(failure);
        }
        ThrowIfStopped();
        return available;
    }

    public static void Record(string message)
    {
        try
        {
            Directory.CreateDirectory(TestPaths.ArtifactsDir);
            File.AppendAllText(Log, $"{DateTimeOffset.UtcNow:O} {Environment.ProcessId} {Test ?? "fixture"} {message}{Environment.NewLine}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine(error);
        }
    }
}
