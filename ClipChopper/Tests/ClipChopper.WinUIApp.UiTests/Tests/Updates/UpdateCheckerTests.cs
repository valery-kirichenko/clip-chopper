using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using ClipChopper.Configuration;
using ClipChopper.Editing.Updates;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Updates;

public sealed class UpdateCheckerTests
{
    private static readonly UpdateSettings Daily = new() { CheckDaily = true };
    private readonly UpdateClock _clock = new(TimeProvider.System.GetUtcNow());

    [Fact]
    public void ChangingChannelCannotRestoreConsentRevokedInAnotherEditor()
    {
        using var folder = new TestSettingsFolder();
        var first = new SettingsFile(folder.Path);
        var second = new SettingsFile(folder.Path);
        Assert.True(first.TrySaveDailyCheck(true));
        Assert.True(second.Load(elevated: false).UserSettings.Updates.CheckDaily);
        Assert.True(first.TrySaveDailyCheck(false));
        Assert.True(second.TrySaveReleaseChannel(ReleaseChannel.PreRelease));

        var saved = first.Load(elevated: false).UserSettings.Updates;
        Assert.Equal(ReleaseChannel.PreRelease, saved.Channel);
        Assert.False(saved.CheckDaily);
        Assert.True(first.TrySaveDailyCheck(true));
        Assert.Equal(ReleaseChannel.PreRelease, second.Load(elevated: false).UserSettings.Updates.Channel);
    }

    [Theory]
    [InlineData("2.4.0-rc.1")]
    [InlineData("2.4.0")]
    public async Task SwitchingBackDoesNotRepeatAnAutomaticNoticeForEitherRelease(string previewVersion)
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var preview = Daily with { Channel = ReleaseChannel.PreRelease };
        var notices = new List<string>();
        foreach (var settings in new[] { Daily, preview, Daily, preview })
        {
            if (settings == preview)
            {
                stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""[{"tag_name":"v{{previewVersion}}","draft":false,"prerelease":true}]"""),
                });
            }

            var checker = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
            var result = await checker.CheckIfDueAsync(settings);
            if (result?.Release is { } release)
            {
                notices.Add(release.Version);
                checker.MarkShown(release);
            }
        }

        Assert.Equal(4, stub.RequestCount);
        Assert.Equal(["2.3.0", previewVersion], notices);
    }

    [Theory]
    [InlineData("2.3.0-rc.2", "v2.2.0", "2.3.0-rc.10")]
    [InlineData("2.3.0-rc.10", "v2.3.0", "2.3.0")]
    [InlineData("2.3.0", "v2.2.0", null)]
    public async Task PreReleaseFindsTheHighestPublishedVersionAcrossPages(string installed, string stable, string? expected)
    {
        using var stub = new GitHubReleaseStub();
        var first = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                [{"tag_name":"v3.0.0","draft":true,"prerelease":false},
                 {"tag_name":"v4.0.0-01","draft":false,"prerelease":true},
                 {"tag_name":"v2.3.0-rc.2","draft":false,"prerelease":true}]
                """),
        };
        first.Headers.Add("Link", "<https://example.org/>; rel=\"next\"");
        stub.Responses.Enqueue(first);
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""
                [{"tag_name":"{{stable}}","draft":false,"prerelease":false},
                 {"tag_name":"v2.3.0-rc.10","draft":false,"prerelease":true}]
                """),
        });
        var checker = new UpdateChecker(stub.Releases, _clock, null, installed);

        var result = await checker.CheckNowAsync(ReleaseChannel.PreRelease);

        Assert.Equal(expected == null ? UpdateStatus.NewerBuild : UpdateStatus.Available, result.Status);
        Assert.Equal(expected, result.Release?.Version);
        Assert.Equal(new Uri($"{ProjectLinks.ReleasesApi}?per_page=30&page=2"), stub.LastRequest!.RequestUri);
    }

    [Fact]
    public async Task ChannelChangesDoNotReuseStableTagsOrOfferTheSamePreviewTwice()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var checker = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.3.0-rc.1");
        var preview = Daily with { Channel = ReleaseChannel.PreRelease };
        Assert.Null(await checker.CheckIfDueAsync(Daily));
        Assert.Equal(UpdateStatus.Available, (await checker.CheckNowAsync(ReleaseChannel.Stable)).Status);
        for (var i = 0; i < 2; i++)
        {
            stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""[{"tag_name":"v2.4.0-beta.1","draft":false,"prerelease":true}]"""),
            });
        }

        var result = await checker.CheckIfDueAsync(preview);
        Assert.Equal(ProjectLinks.Release("v2.4.0-beta.1"), result?.Release?.Page);
        Assert.Empty(stub.LastRequest!.Headers.IfNoneMatch);
        checker.MarkShown(result!.Release!);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Null(await checker.CheckIfDueAsync(preview));
        Assert.Equal(3, stub.RequestCount);
        await checker.CheckNowAsync(ReleaseChannel.Stable);
        Assert.Empty(stub.LastRequest!.Headers.IfNoneMatch);
    }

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

        var result = await updates.CheckNowAsync(ReleaseChannel.Stable);

        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == UpdateStatus.Available, result.Release != null);
    }

    [Fact]
    public async Task DailyChecksNeedConsentAndShowEachVersionOnceAcrossRestarts()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Null(await updates.CheckIfDueAsync(new UpdateSettings()));
        Assert.Equal(0, stub.RequestCount);
        var first = await updates.CheckIfDueAsync(Daily);
        Assert.Equal("2.3.0", first?.Release?.Version);
        updates.MarkShown(first!.Release!);

        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        _clock.Advance(TimeSpan.FromHours(23));
        Assert.Null(await restarted.CheckIfDueAsync(Daily));
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Null(await restarted.CheckIfDueAsync(Daily));
        Assert.Equal(2, stub.RequestCount);
        Assert.Equal(UpdateStatus.Available, (await restarted.CheckNowAsync(ReleaseChannel.Stable)).Status);

        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.4.0"));
        _clock.Advance(TimeSpan.FromDays(1));
        var next = await restarted.CheckIfDueAsync(Daily);
        Assert.Equal("2.4.0", next?.Release?.Version);
    }

    [Fact]
    public async Task OpenEditorsShareTheDailyAttemptAndOnlyDeliveredNoticesCount()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.NotNull(await first.CheckIfDueAsync(Daily));
        Assert.Null(await second.CheckIfDueAsync(Daily));
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromDays(1));
        var notice = await second.CheckIfDueAsync(Daily);
        Assert.NotNull(notice?.Release);
        second.MarkShown(notice.Release);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Null(await first.CheckIfDueAsync(Daily));
    }

    [Fact]
    public async Task UnchangedReleaseIsComparedAgainAfterAnUpgrade()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var previous = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(UpdateStatus.Available, (await previous.CheckNowAsync(ReleaseChannel.Stable)).Status);

        var upgraded = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.3.0");
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.NotModified));
        Assert.Equal(UpdateStatus.Current, (await upgraded.CheckNowAsync(ReleaseChannel.Stable)).Status);
    }

    [Fact]
    public async Task FailedCheckCannotClaimTheCachedVersionIsCurrent()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub((_, _) => throw new HttpRequestException());
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.3.0");
        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.3.0"));
        Assert.Equal(UpdateStatus.Current, (await updates.CheckNowAsync(ReleaseChannel.Stable)).Status);
        Assert.Equal(UpdateStatus.Offline, (await updates.CheckNowAsync(ReleaseChannel.Stable)).Status);
        Assert.Null(await updates.CheckIfDueAsync(Daily));
        Assert.Equal(2, stub.RequestCount);
    }

    [Fact]
    public async Task MarkingAnOlderNoticeKeepsTheOtherEditorsRetryDeadline()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var notice = await first.CheckNowAsync(ReleaseChannel.Stable);
        Assert.NotNull(notice.Release);
        stub.Responses.Enqueue(RateLimit(_clock.GetUtcNow().AddHours(1)));
        var limited = await second.CheckNowAsync(ReleaseChannel.PreRelease);
        Assert.Equal(UpdateStatus.RateLimited, limited.Status);

        first.MarkShown(notice.Release);

        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var result = await restarted.CheckNowAsync(ReleaseChannel.Stable);
        Assert.Equal(UpdateStatus.RateLimited, result.Status);
        Assert.Equal(limited.RetryAt, result.RetryAt);
        Assert.Equal(2, stub.RequestCount);
    }

    [Fact]
    public async Task LateReplyKeepsTheNewChannelAndItsDeliveredNotice()
    {
        using var folder = new TestSettingsFolder();
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stub = new GitHubReleaseStub((_, _) => pending.Task);
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var preview = Daily with { Channel = ReleaseChannel.PreRelease };
        var check = first.CheckNowAsync(ReleaseChannel.Stable);
        const string release = """[{"tag_name":"v2.4.0-rc.1","draft":false,"prerelease":true}]""";
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(release) });
        var notice = await second.CheckIfDueAsync(preview);
        Assert.NotNull(notice?.Release);
        second.MarkShown(notice.Release);

        pending.SetResult(GitHubReleaseStub.Stable("v2.3.0"));
        Assert.Equal(UpdateStatus.Available, (await check).Status);

        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(release) });
        Assert.Null(await restarted.CheckIfDueAsync(preview));
        Assert.Equal(2, stub.RequestCount);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.Null(await restarted.CheckIfDueAsync(preview));
        Assert.Equal(3, stub.RequestCount);
    }

    [Fact]
    public async Task ReadOnlyCacheStillBlocksManualChecksUntilTheDeadline()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        stub.Responses.Enqueue(RateLimit(_clock.GetUtcNow().AddHours(1)));
        var limited = await first.CheckNowAsync(ReleaseChannel.Stable);
        Assert.Equal(UpdateStatus.RateLimited, limited.Status);

        using var reader = File.OpenRead(Path.Combine(folder.Path, "updates.json"));
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(limited.RetryAt, (await second.CheckNowAsync(ReleaseChannel.Stable)).RetryAt);
        Assert.Equal(1, stub.RequestCount);

        _clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(UpdateStatus.Available, (await second.CheckNowAsync(ReleaseChannel.Stable)).Status);
        Assert.Equal(2, stub.RequestCount);
    }

    [Fact]
    public async Task LateDailyReplySkipsANoticeDeliveredByAnotherEditor()
    {
        using var folder = new TestSettingsFolder();
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stub = new GitHubReleaseStub((_, _) => pending.Task);
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var check = first.CheckIfDueAsync(Daily);
        stub.Responses.Enqueue(GitHubReleaseStub.Stable("v2.3.0"));
        var notice = await second.CheckNowAsync(ReleaseChannel.Stable);
        Assert.NotNull(notice.Release);
        second.MarkShown(notice.Release);

        pending.SetResult(GitHubReleaseStub.Stable("v2.3.0"));
        Assert.Null(await check);
    }

    [Fact]
    public async Task LateRateLimitCannotShortenTheExistingWait()
    {
        using var folder = new TestSettingsFolder();
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stub = new GitHubReleaseStub((_, _) => pending.Task);
        var first = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var second = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        var check = first.CheckNowAsync(ReleaseChannel.Stable);
        stub.Responses.Enqueue(RateLimit(_clock.GetUtcNow().AddHours(2)));
        var longer = await second.CheckNowAsync(ReleaseChannel.Stable);
        Assert.Equal(UpdateStatus.RateLimited, longer.Status);

        pending.SetResult(RateLimit(_clock.GetUtcNow().AddHours(1)));
        Assert.Equal(UpdateStatus.RateLimited, (await check).Status);

        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(longer.RetryAt, (await restarted.CheckNowAsync(ReleaseChannel.Stable)).RetryAt);
        Assert.Equal(2, stub.RequestCount);
    }

    private static HttpResponseMessage RateLimit(DateTimeOffset retry) => new(HttpStatusCode.TooManyRequests)
    {
        Headers = { RetryAfter = new RetryConditionHeaderValue(retry) },
    };

    [Fact]
    public async Task ManualRequestRespectsTheRetryTimeAfterRestart()
    {
        using var folder = new TestSettingsFolder();
        using var stub = new GitHubReleaseStub();
        var retry = DateTimeOffset.FromUnixTimeSeconds(_clock.GetUtcNow().AddHours(1).ToUnixTimeSeconds());
        stub.Responses.Enqueue(RateLimit(retry));
        var updates = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(retry, (await updates.CheckNowAsync(ReleaseChannel.Stable)).RetryAt);
        var restarted = new UpdateChecker(stub.Releases, _clock, folder.Path, "2.2.0");
        Assert.Equal(UpdateStatus.RateLimited, (await restarted.CheckNowAsync(ReleaseChannel.Stable)).Status);
        Assert.Equal(1, stub.RequestCount);
        _clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(UpdateStatus.Available, (await restarted.CheckNowAsync(ReleaseChannel.Stable)).Status);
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
        Assert.NotNull(await updates.CheckIfDueAsync(Daily));
    }
}
