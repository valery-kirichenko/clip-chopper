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
    internal const string JobName = @"Local\ClipChopper.UiTests";
    private static readonly Lazy<RunGuard> Guard = new(Start);
    private static KillOnCloseJob? _hostJob;
    private static readonly string Log = Path.Combine(TestPaths.ArtifactsDir, $"processes-{Environment.ProcessId}.log");

    internal static string? Test { get; set; }

    internal static void ThrowIfStopped() => Guard.Value.Check();

    internal static void Stop(string reason) => Guard.Value.Stop(reason);

    internal static void FinishTest()
    {
        if (_hostJob?.ActiveProcesses > 1)
        {
            Stop($"A child of test host {Environment.ProcessId} is still running after {Test}.");
        }
        Test = null;
        ThrowIfStopped();
    }

    internal static Task<ExportResult> WaitForSaveAsync(Task<ExportResult> save) =>
        Guard.Value.WaitForSaveAsync(save, UiTiming.Timeout);

    internal static async Task<IReadOnlySet<string>> WaitForEncodersAsync(EncoderCheck check)
    {
        var available = await check.Current;
        if (check.Failure is { } failure)
        {
            Stop(failure);
        }
        ThrowIfStopped();
        return available;
    }

    internal static void Record(string message)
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

    private static RunGuard Start()
    {
        using var host = Process.GetCurrentProcess();
        // Keep this handle open for the life of the host, including fixture teardown.
        _hostJob = KillOnCloseJob.Assign(host, JobName);

        var system = new EventCursor("System", host.StartTime);
        var application = new EventCursor("Application", host.StartTime);
        return new RunGuard(() => system.ReadFailure() ?? application.ReadFailure());
    }
}

internal sealed class EventCursor(string log, DateTime start)
{
    private long? _last;

    internal string? ReadFailure()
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
                return null;
            }
            if (first)
            {
                _last = entry.RecordId;
                first = false;
            }
            if (entry.TimeCreated < start)
            {
                return null;
            }

            var image = entry.Id == 1002 ? entry.Properties.FirstOrDefault()?.Value as string : null;
            if (IsFailure(entry.ProviderName, entry.Id, entry.Level, image))
            {
                return $"{log} record {entry.RecordId}: {entry.ProviderName} {entry.Id} at {entry.TimeCreated:O}.";
            }
        }
    }

    internal static bool IsFailure(string? provider, int id, byte? level, string? image)
    {
        return (provider == "nvlddmkm" && level is 1 or 2)
            || (provider == "Application Hang" && id == 1002 && string.Equals(image, "explorer.exe", StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed class RunGuard(Func<string?> readFailure)
{
    private string? _failure;

    internal void Stop(string reason) => _failure ??= reason;

    internal async Task<ExportResult> WaitForSaveAsync(Task<ExportResult> save, TimeSpan timeout)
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

    internal void Check()
    {
        _failure ??= readFailure();
        if (_failure != null)
        {
            throw new InvalidOperationException($"Test run stopped. {_failure}");
        }
    }
}
