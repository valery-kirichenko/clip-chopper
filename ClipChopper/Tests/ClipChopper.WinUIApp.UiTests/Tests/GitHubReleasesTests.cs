using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class GitHubReleasesTests
{
    private readonly DateTimeOffset _reset = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddHours(1).ToUnixTimeSeconds());

    public GitHubReleasesTests()
    {
    }

    [Fact]
    public async Task UsesTheProjectReleasePageAndRevalidatesTheTag()
    {
        using var stub = new GitHubReleaseStub();
        var first = await stub.Releases.GetLatestAsync(null, CancellationToken.None);

        var request = stub.LastRequest;
        Assert.NotNull(request);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://api.github.com/repos/valery-kirichenko/clip-chopper/releases/latest"), request.RequestUri);
        Assert.Empty(request.Headers.IfNoneMatch);
        Assert.Equal(new Version(2, 3, 0), first.Version);
        Assert.Equal(new Uri("https://github.com/valery-kirichenko/clip-chopper/releases/tag/v2.3.0"), first.Page);

        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.NotModified));
        var second = await stub.Releases.GetLatestAsync(first, CancellationToken.None);

        Assert.Equal(2, stub.RequestCount);
        Assert.Equal("\"stable\"", Assert.Single(stub.LastRequest!.Headers.IfNoneMatch).ToString());
        Assert.Equal(first, second);
    }

    [Theory]
    [InlineData("2.3.0", "invalid")]
    [InlineData("2.3.0", "*")]
    [InlineData("2.3", "\"valid\"")]
    [InlineData("2.3.0.5", "\"valid\"")]
    public async Task NeverUsesAnInvalidCacheForNotModified(string version, string etag)
    {
        using var stub = new GitHubReleaseStub();
        var cached = new ReleaseInfo(new Version(version), etag);
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.NotModified));

        await Assert.ThrowsAsync<InvalidDataException>(() => stub.Releases.GetLatestAsync(cached, CancellationToken.None));

        Assert.Empty(stub.LastRequest!.Headers.IfNoneMatch);
    }

    [Theory]
    [InlineData("""{"tag_name":"v2.3.0","draft":true,"prerelease":false}""")]
    [InlineData("""{"tag_name":"v2.3.0","draft":false,"prerelease":true}""")]
    [InlineData("""{"tag_name":"v2.3.0","draft":false}""")]
    [InlineData("""{"tag_name":"v2.3.0","prerelease":false}""")]
    [InlineData("""{"draft":false,"prerelease":false}""")]
    public async Task RequiresAnExplicitStableRelease(string metadata)
    {
        using var stub = new GitHubReleaseStub();
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) });

        await Assert.ThrowsAsync<InvalidDataException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));
    }

    [Theory]
    [InlineData("2.3.0")]
    [InlineData("v2.3")]
    [InlineData("v2.3.0.1")]
    [InlineData("v2.03.0")]
    [InlineData("v2.3.0-rc.1")]
    [InlineData("v2.3.0+build")]
    [InlineData("v2.3.0/other")]
    public async Task RejectsNonCanonicalReleaseTags(string tag)
    {
        using var stub = new GitHubReleaseStub();
        stub.Responses.Enqueue(GitHubReleaseStub.Stable(tag));

        await Assert.ThrowsAsync<InvalidDataException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsAnOversizedReleaseEvenIfItsFieldsAreValid()
    {
        using var stub = new GitHubReleaseStub();
        var metadata = """{"tag_name":"v2.3.0","draft":false,"prerelease":false}""" + new string(' ', 1024 * 1024);
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(metadata) });

        await Assert.ThrowsAsync<InvalidDataException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));
    }

    [Fact]
    public async Task HonorsRetryAfterWithoutAQuotaHeader()
    {
        using var stub = new GitHubReleaseStub();
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(_reset);
        stub.Responses.Enqueue(response);

        var error = await Assert.ThrowsAsync<ReleaseRateLimitException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));

        Assert.Equal(_reset, error.RetryAt);
    }

    [Fact]
    public async Task HonorsTheLaterOfTheResetTimeAndRetryAfter()
    {
        using var stub = new GitHubReleaseStub();
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(_reset.AddMinutes(-1));
        response.Headers.Add("X-RateLimit-Remaining", "0");
        response.Headers.Add("X-RateLimit-Reset", _reset.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        stub.Responses.Enqueue(response);

        var error = await Assert.ThrowsAsync<ReleaseRateLimitException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));

        Assert.Equal(_reset, error.RetryAt);
    }

    [Fact]
    public async Task AForbiddenResponseWithoutRateLimitsIsAnHttpError()
    {
        using var stub = new GitHubReleaseStub();
        stub.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.Forbidden));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => stub.Releases.GetLatestAsync(null, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }
}
