using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class EditorExitTests : IDisposable
{
    private const int ProcessId = 123;
    private const int Failure = 17;
    private const string Crash = "sample crash";
    private const string Operation = "sample operation";
    private readonly TestSettingsFolder _settings = new();
    private readonly TestSettingsFolder _artifacts = new();

    public EditorExitTests()
    {
        File.WriteAllText(Path.Combine(_settings.Path, "crash.log"), Crash);
        var logs = Directory.CreateDirectory(Path.Combine(_settings.Path, "logs"));
        File.WriteAllText(Path.Combine(logs.FullName, "operations.log"), Operation);
    }

    [Fact]
    public void AbnormalExitKeepsOnlyTheDiagnosticLogsAfterCleanup()
    {
        File.WriteAllText(_settings.FilePath, "preferences");
        File.WriteAllText(Path.Combine(_settings.Path, "sample.mp4"), "media");
        File.WriteAllText(Path.Combine(_settings.Path, "logs", "history.log"), "history");

        var error = Assert.Throws<InvalidOperationException>(() => EditorExit.Check(ProcessId, Failure, _settings.Path, _artifacts.Path));
        _settings.Dispose();

        Assert.Contains($"Editor PID {ProcessId} exited with code {Failure}", error.Message);
        Assert.False(Directory.Exists(_settings.Path));
        var saved = Assert.Single(Directory.GetDirectories(_artifacts.Path));
        Assert.Contains($"editor-{ProcessId}-", Path.GetFileName(saved));
        var files = Directory.GetFiles(_artifacts.Path, "*", SearchOption.AllDirectories);
        Assert.Equal(2, files.Length);
        Assert.Equal(Crash, File.ReadAllText(Path.Combine(saved, "crash.log")));
        Assert.Equal(Operation, File.ReadAllText(Path.Combine(saved, "logs", "operations.log")));
    }

    [Fact]
    public void LockedCrashLogDoesNotHideTheExitOrPreventTheOperationLogCopy()
    {
        using var locked = File.Open(Path.Combine(_settings.Path, "crash.log"), FileMode.Open, FileAccess.Read, FileShare.None);

        var error = Assert.Throws<InvalidOperationException>(() => EditorExit.Check(ProcessId, Failure, _settings.Path, _artifacts.Path));

        Assert.Contains($"0x{Failure:X8}", error.Message);
        var saved = Assert.Single(Directory.GetFiles(_artifacts.Path, "*", SearchOption.AllDirectories));
        Assert.Equal(Operation, File.ReadAllText(saved));
    }

    [Fact]
    public void MissingOperationLogDoesNotPreventTheCrashLogCopy()
    {
        File.Delete(Path.Combine(_settings.Path, "logs", "operations.log"));

        Assert.Throws<InvalidOperationException>(() => EditorExit.Check(ProcessId, Failure, _settings.Path, _artifacts.Path));

        var saved = Assert.Single(Directory.GetFiles(_artifacts.Path, "*", SearchOption.AllDirectories));
        Assert.Equal(Crash, File.ReadAllText(saved));
    }

    [Fact]
    public void AnUnwritableDestinationPreservesTheExitFailure()
    {
        var blocked = Path.Combine(_artifacts.Path, "file");
        File.WriteAllText(blocked, "occupied");

        var error = Assert.Throws<InvalidOperationException>(() => EditorExit.Check(ProcessId, Failure, _settings.Path, blocked));

        Assert.Contains($"0x{Failure:X8}", error.Message);
    }

    [Fact]
    public void ExitWithoutAnIsolatedFolderDoesNotCollectLogs()
    {
        Assert.Throws<InvalidOperationException>(() => EditorExit.Check(ProcessId, Failure, null, _artifacts.Path));

        Assert.Empty(Directory.GetFileSystemEntries(_artifacts.Path));
    }

    [Fact]
    public void NormalExitDeletesTheSettingsWithoutSavingLogs()
    {
        EditorExit.Check(ProcessId, 0, _settings.Path, _artifacts.Path);
        _settings.Dispose();

        Assert.False(Directory.Exists(_settings.Path));
        Assert.Empty(Directory.GetFileSystemEntries(_artifacts.Path));
    }

    public void Dispose()
    {
        _settings.Dispose();
        _artifacts.Dispose();
    }
}
