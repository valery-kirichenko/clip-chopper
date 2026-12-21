using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace ClipChopper.Editing;

public sealed record ReleaseInfo(Version Version, string? ETag)
{
    [JsonIgnore]
    public Uri Page => new($"https://github.com/valery-kirichenko/clip-chopper/releases/tag/v{Version}");
}

public sealed class ReleaseRateLimitException(DateTimeOffset retryAt) : Exception("GitHub limited the update request.")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}

public sealed class GitHubReleases(HttpClient http, TimeProvider clock)
{
    private const string Latest = "https://api.github.com/repos/valery-kirichenko/clip-chopper/releases/latest";
    private const int MaxMetadataBytes = 1024 * 1024;
    private sealed record Metadata(
        [property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("draft")] bool? Draft,
        [property: JsonPropertyName("prerelease")] bool? Prerelease
    );

    public async Task<ReleaseInfo> GetLatestAsync(ReleaseInfo? cached, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
        if (cached?.Version is { Build: >= 0, Revision: -1 } &&
            EntityTagHeaderValue.TryParse(cached.ETag, out var etag) && etag.Tag != "*")
        {
            request.Headers.IfNoneMatch.Add(etag);
        }

        // ResponseHeadersRead ends the client timeout before the body arrives.
        using var timeout = new CancellationTokenSource(http.Timeout, clock);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotModified)
        {
            return cached != null && request.Headers.IfNoneMatch.Count != 0
                ? cached
                : throw new InvalidDataException("GitHub sent no release for an unconditional request.");
        }

        CheckRateLimit(response);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxMetadataBytes)
        {
            throw new InvalidDataException("Unexpected release response from GitHub.");
        }

        await response.Content.LoadIntoBufferAsync(MaxMetadataBytes, limit.Token).ConfigureAwait(false);
        var json = await response.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false);
        var release = JsonSerializer.Deserialize<Metadata>(json);
        if (release is not { Draft: false, Prerelease: false, Tag: { } tag } ||
            !tag.StartsWith('v') || !Version.TryParse(tag.AsSpan(1), out var version) ||
            version.Build < 0 || version.Revision >= 0 || tag != $"v{version}")
        {
            throw new InvalidDataException("GitHub did not return a stable release.");
        }

        return new ReleaseInfo(version, response.Headers.ETag?.ToString());
    }

    private void CheckRateLimit(HttpResponseMessage response)
    {
        if (response.StatusCode is not (HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden))
        {
            return;
        }

        var headers = response.Headers;
        var exhausted = headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0");
        var retry = headers.RetryAfter;
        if (response.StatusCode == HttpStatusCode.Forbidden && !exhausted && retry == null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var retryAt = retry?.Date ?? now + (retry?.Delta ?? TimeSpan.Zero);
        if (exhausted && headers.TryGetValues("X-RateLimit-Reset", out var reset) &&
            long.TryParse(reset.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) &&
            seconds > retryAt.ToUnixTimeSeconds() && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            retryAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
        }

        throw new ReleaseRateLimitException(retryAt > now ? retryAt : now.AddMinutes(1));
    }
}
