using System.Diagnostics;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class RunSafetyTests
{
    public RunSafetyTests()
    {
    }

    [Fact]
    public void TheTestHostOwnsTheJobBeforeTheFirstLaunch()
    {
        using var host = Process.GetCurrentProcess();
        Assert.Throws<InvalidOperationException>(() => KillOnCloseJob.Assign(host, RunSafety.JobName));
    }

    [Fact]
    public void EarlierEventsCannotStopANewRun()
    {
        var afterRun = DateTime.Now.AddDays(1);
        Assert.Null(new EventCursor("System", afterRun).ReadFailure());
        Assert.Null(new EventCursor("Application", afterRun).ReadFailure());
    }

    [Fact]
    public void TheLastCheckCatchesANewFailureAndBlocksLaterLaunches()
    {
        string? failure = null;
        var guard = new RunGuard(() => failure);
        guard.Check();
        failure = "NVIDIA error";
        Assert.Throws<InvalidOperationException>(guard.Check);
        failure = null;
        Assert.Contains("NVIDIA error", Assert.Throws<InvalidOperationException>(guard.Check).Message);
    }

    [Fact]
    public async Task AStalledExportBlocksLaterLaunches()
    {
        var guard = new RunGuard(() => null);
        var save = new TaskCompletionSource<ExportResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Assert.ThrowsAsync<TimeoutException>(() => guard.WaitForSaveAsync(save.Task, TimeSpan.Zero));
        Assert.Contains("export", Assert.Throws<InvalidOperationException>(guard.Check).Message);
    }

    [Fact]
    public void CleanupFailureBlocksLaunchesEvenWithCleanEventLogs()
    {
        var guard = new RunGuard(() => null);
        guard.Stop("editor still running");
        Assert.Contains("editor still running", Assert.Throws<InvalidOperationException>(guard.Check).Message);
    }

    [Theory]
    [InlineData("nvlddmkm", 153, 2, null, true)]
    [InlineData("nvlddmkm", 153, 4, null, false)]
    [InlineData("disk", 153, 2, null, false)]
    [InlineData("Application Hang", 1002, 2, "Explorer.EXE", true)]
    [InlineData("Application Hang", 1002, 2, "other.exe", false)]
    public void OnlyDriverErrorsAndShellHangsStopTheRun(string provider, int id, byte level, string? image, bool expected)
    {
        Assert.Equal(expected, EventCursor.IsFailure(provider, id, level, image));
    }
}
