using System.Net.Http;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class OfflineUpdateTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedDailyCheckStaysQuietAndWaitsADayAcrossRestarts(bool timeout)
    {
        using var folder = new TestSettingsFolder();
        Exception failure = timeout ? new TaskCanceledException() : new HttpRequestException(HttpRequestError.NameResolutionError);
        using var offline = new GitHubReleaseStub((_, _) => throw failure);
        var daily = new UpdateSettings { CheckDaily = true };
        var start = DateTimeOffset.UnixEpoch.AddHours(12);
        var updates = new UpdateChecker(offline.Releases, new FixedClock(start), folder.Path, "2.2.0");

        Assert.Null(await updates.CheckIfDueAsync(daily, CancellationToken.None));
        Assert.Equal(1, offline.RequestCount);

        using var online = new GitHubReleaseStub();
        var restarted = new UpdateChecker(online.Releases, new FixedClock(start.AddHours(23)), folder.Path, "2.2.0");
        Assert.Null(await restarted.CheckIfDueAsync(daily, CancellationToken.None));
        Assert.Equal(0, online.RequestCount);

        var nextDay = new UpdateChecker(online.Releases, new FixedClock(start.AddDays(1)), folder.Path, "2.2.0");
        var retry = await nextDay.CheckIfDueAsync(daily, CancellationToken.None);
        Assert.NotNull(retry);
        Assert.Equal(UpdateStatus.Available, retry.Status);
        Assert.Equal(1, online.RequestCount);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
