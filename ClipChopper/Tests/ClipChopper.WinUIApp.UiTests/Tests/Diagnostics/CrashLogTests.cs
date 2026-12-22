using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Diagnostics;

public sealed class CrashLogTests
{
    public CrashLogTests()
    {
    }

    [Fact]
    public void FirstCrashCreatesTheFolderAndLaterCrashesKeepTheEarlierReport()
    {
        using var folder = new TestSettingsFolder();
        var directory = Path.Combine(folder.Path, "profile");
        var log = new CrashLog(directory);
        var cause = new FileNotFoundException("Missing recording.");
        var first = new InvalidOperationException("Cannot open the source.", cause);
        var second = new IOException("Cannot write the clip.");

        try
        {
            throw first;
        }
        catch (InvalidOperationException failure)
        {
            log.Write(failure);
        }

        var path = Assert.Single(Directory.GetFiles(directory));
        Assert.Contains(first.Message, File.ReadAllText(path));
        log.Write(second);

        var report = File.ReadAllText(path);
        Assert.Contains(first.Message, report);
        Assert.Contains(cause.Message, report);
        Assert.Contains(nameof(FirstCrashCreatesTheFolderAndLaterCrashesKeepTheEarlierReport), report);
        Assert.Contains(second.Message, report);
        Assert.Contains(nameof(IOException), report);
    }

    [Fact]
    public void LockedLogDoesNotThrowAndAcceptsTheNextReport()
    {
        using var folder = new TestSettingsFolder();
        var log = new CrashLog(folder.Path);
        var original = new InvalidOperationException("Source unavailable.");
        log.Write(original);
        var path = Assert.Single(Directory.GetFiles(folder.Path));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            log.Write(new IOException("Another failure."));
        }

        var next = new IOException("Destination unavailable.");
        log.Write(next);
        var report = File.ReadAllText(path);
        Assert.Contains(original.Message, report);
        Assert.Contains(next.Message, report);
    }
}
