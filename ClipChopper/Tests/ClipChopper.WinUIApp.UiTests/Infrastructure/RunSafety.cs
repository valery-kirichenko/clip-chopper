using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Reflection;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit.Sdk;

[assembly: ClipChopper.WinUIApp.UiTests.Infrastructure.TestBoundary]

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class TestBoundaryAttribute : BeforeAfterTestAttribute
{
    public override void Before(MethodInfo methodUnderTest)
    {
        RunSafety.Test = $"{methodUnderTest.DeclaringType?.Name}.{methodUnderTest.Name}";
        RunSafety.ThrowIfStopped();
    }

    public override void After(MethodInfo methodUnderTest)
    {
        RunSafety.FinishTest();
    }
}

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

internal sealed class EventCursor(string log, DateTime start)
{
    private long? _last;

    public void Check(RunGuard guard)
    {
        // A filtered query scans the entire log on every launch. Stop at the previous head instead.
        using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName) { ReverseDirection = true }) { BatchSize = 1 };
        var previous = _last;
        var first = true;
        while (true)
        {
            using var entry = reader.ReadEvent();
            if (entry == null || entry.RecordId == previous)
            {
                return;
            }
            if (first)
            {
                _last = entry.RecordId;
                first = false;
            }
            if (entry.TimeCreated < start)
            {
                return;
            }

            var image = entry.Id == 1002 ? entry.Properties.FirstOrDefault()?.Value as string : null;
            guard.Observe(entry.ProviderName, entry.Id, entry.Level, image, entry.RecordId);
        }
    }
}

internal sealed class RunGuard
{
    private string? _failure;

    public void Observe(string? provider, int id, byte? level, string? image, long? recordId)
    {
        if (provider == "nvlddmkm" && level is 1 or 2 ||
            provider == "Application Hang" && id == 1002 && string.Equals(image, "explorer.exe", StringComparison.OrdinalIgnoreCase))
        {
            Stop($"{provider} {id} (record {recordId}).");
        }
    }

    public void Stop(string reason) => _failure ??= reason;

    public async Task<ExportResult> WaitForSaveAsync(Task<ExportResult> save, TimeSpan timeout)
    {
        try
        {
            return await save.WaitAsync(timeout);
        }
        catch (TimeoutException)
        {
            Stop($"The export did not finish within {timeout}.");
            throw;
        }
    }

    public void Check()
    {
        if (_failure != null)
        {
            throw new InvalidOperationException($"Test run stopped. {_failure}");
        }
    }
}
