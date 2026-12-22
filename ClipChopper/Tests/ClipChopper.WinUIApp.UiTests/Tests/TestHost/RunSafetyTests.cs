using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.TestHost;

public sealed class RunSafetyTests
{
    public RunSafetyTests()
    {
    }

    [Theory]
    [InlineData("nvlddmkm", 153, null)]
    [InlineData("Application Hang", 1002, "Explorer.EXE")]
    public void ADriverErrorOrShellHangStopsLaterLaunches(string provider, int id, string? image)
    {
        var guard = new RunGuard();
        guard.Observe("disk", 153, 2, null, 1);
        guard.Observe("nvlddmkm", 153, 4, null, 2);
        guard.Observe("Application Hang", 1002, 2, "other.exe", 3);
        guard.Check();

        guard.Observe(provider, id, 2, image, 4);
        guard.Observe("disk", 153, 2, null, 5);
        Assert.Contains(provider, Assert.Throws<InvalidOperationException>(guard.Check).Message);
    }

    [Fact]
    public async Task AStalledExportBlocksLaterLaunches()
    {
        var guard = new RunGuard();
        var save = new TaskCompletionSource<ExportResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Assert.ThrowsAsync<TimeoutException>(() => guard.WaitForSaveAsync(save.Task, TimeSpan.Zero));
        Assert.Contains("export", Assert.Throws<InvalidOperationException>(guard.Check).Message);
    }
}
