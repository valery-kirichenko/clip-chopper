using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class UpdateCheckerTests
{
    private static readonly UpdateSettings Daily = new() { CheckDaily = true };
    private readonly Clock _clock = new();

    [Theory]
    [InlineData("2.9.0", "v2.10.0", UpdateStatus.Available)]
    [InlineData("2.3.0-rc.2+local", "v2.3.0", UpdateStatus.Available)]
    [InlineData("2.3.0+build", "v2.3.0", UpdateStatus.Current)]
    [InlineData("2.4.0-alpha.1", "v2.3.0", UpdateStatus.NewerBuild)]
    [InlineData("invalid", "v2.3.0", UpdateStatus.UnknownVersion)]
    public async Task ManualCheckOffersOnlyANewerRelease(string local, string tag, UpdateStatus expected)
    {
        using var stub = new GitHubReleaseStub();
        stub.Responses.Enqueue(GitHubReleaseStub.Stable(tag));
        var updates = new UpdateChecker(stub.Releases, _clock, null, local);

        var result = await updates.CheckNowAsync(CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == UpdateStatus.Available, result.Release != null);
    }

    [Fact]
    public async Task DailyChecksNeedConsentAndShowEachVersionOnceAcrossRestarts()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Null(await updates.CheckIfDueAsync(new UpdateSettings(), CancellationToken.None));
        Assert.Equal(0, stub.RequestCount);
        var first = await updates.CheckIfDueAsync(Daily, CancellationToken.None);
        Assert.Equal(new Version(2, 3, 0), first?.Release?.Version);
        updates.MarkShown(first!.Release!);

        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        _clock.Advance(TimeSpan.FromHours(23));
        Assert.Null(await restarted.CheckIfDueAsync(Daily, CancellationToken.None));
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Null(await restarted.CheckIfDueAsync(Daily, CancellationToken.None));
        Assert.Equal(2, stub.RequestCount);
        Assert.Equal(UpdateStatus.Available, (await restarted.CheckNowAsync(CancellationToken.None)).Status);

        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.4.0"));
        _clock.Advance(TimeSpan.FromDays(1));
        var next = await restarted.CheckIfDueAsync(Daily, CancellationToken.None);
        Assert.Equal(new Version(2, 4, 0), next?.Release?.Version);
    }

    [Fact]
    public async Task OpenEditorsShareTheDailyAttemptAndOnlyDeliveredNoticesCount()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.NotNull(await first.CheckIfDueAsync(Daily, CancellationToken.None));
        Assert.Null(await second.CheckIfDueAsync(Daily, CancellationToken.None));
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromDays(1));
        var notice = await second.CheckIfDueAsync(Daily, CancellationToken.None);
        Assert.NotNull(notice?.Release);
        second.MarkShown(notice.Release);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Null(await first.CheckIfDueAsync(Daily, CancellationToken.None));
    }

    [Fact]
    public async Task UnchangedReleaseIsComparedAgainAfterAnUpgrade()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var previous = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(UpdateStatus.Available, (await previous.CheckNowAsync(CancellationToken.None)).Status);

        var upgraded = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.3.0");
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.NotModified));
        Assert.Equal(UpdateStatus.Current, (await upgraded.CheckNowAsync(CancellationToken.None)).Status);
    }

    [Fact]
    public async Task FailedCheckCannotClaimTheCachedVersionIsCurrent()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub((_, _) => throw new HttpRequestException());
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.3.0");
        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.3.0"));
        Assert.Equal(UpdateStatus.Current, (await updates.CheckNowAsync(CancellationToken.None)).Status);
        Assert.Equal(UpdateStatus.Offline, (await updates.CheckNowAsync(CancellationToken.None)).Status);
        Assert.Null(await updates.CheckIfDueAsync(Daily, CancellationToken.None));
        Assert.Equal(2, stub.RequestCount);
    }

    [Fact]
    public async Task ManualRequestRespectsTheRetryTimeAfterRestart()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var retry = DateTimeOffset.FromUnixTimeSeconds(_clock.GetUtcNow().AddHours(1).ToUnixTimeSeconds());
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Headers = { RetryAfter = new RetryConditionHeaderValue(retry) },
        });
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(retry, (await updates.CheckNowAsync(CancellationToken.None)).RetryAt);
        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(UpdateStatus.RateLimited, (await restarted.CheckNowAsync(CancellationToken.None)).Status);
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(UpdateStatus.Available, (await restarted.CheckNowAsync(CancellationToken.None)).Status);
    }

    [Fact]
    public async Task CancellationDiscardsALateReplyWithoutConsumingTheNotice()
    {
        using var folder = new TestSettingsFolder();
        using var stop = new CancellationTokenSource();
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stub = new GitHubReleaseStub((_, _) => pending.Task);
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var check = updates.CheckIfDueAsync(Daily, stop.Token);
        stop.Cancel();
        pending.SetResult(GitHubReleaseStub.Stable("v2.3.0"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
        _clock.Advance(TimeSpan.FromDays(1));
        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.3.0"));
        Assert.NotNull(await updates.CheckIfDueAsync(Daily, CancellationToken.None));
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = System.GetUtcNow();
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
