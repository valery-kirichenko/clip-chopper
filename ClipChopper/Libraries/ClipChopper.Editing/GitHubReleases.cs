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
using ClipChopper.Configuration;
using Semver;

namespace ClipChopper.Editing;

public sealed record ReleaseInfo(string Version, string? ETag)
{
    [JsonIgnore]
    public Uri Page => ProjectLinks.Release($"v{Version}");
}

public sealed class ReleaseRateLimitException(DateTimeOffset retryAt) : Exception("GitHub limited the update request.")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}

public sealed class GitHubReleases(HttpClient http, TimeProvider clock)
{
    private const int MaxMetadataBytes = 1024 * 1024;
    private const int MaxPages = 10;
    private sealed record Metadata(
        [property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("draft")] bool? Draft,
        [property: JsonPropertyName("prerelease")] bool? Prerelease
    );

    public async Task<ReleaseInfo> GetLatestAsync(ReleaseInfo? cached, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProjectLinks.LatestReleaseApi);
        if (cached != null && ParseTag($"v{cached.Version}") is { IsPrerelease: false } &&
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

        var release = await ReadAsync<Metadata>(response, limit.Token).ConfigureAwait(false);
        if (release is not { Draft: false, Prerelease: false } ||
            ParseTag(release.Tag) is not { IsPrerelease: false } version)
        {
            throw new InvalidDataException("GitHub did not return a stable release.");
        }

        return new ReleaseInfo(version.ToString(), response.Headers.ETag?.ToString());
    }

    public async Task<ReleaseInfo> GetLatestIncludingPreReleasesAsync(CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(http.Timeout, clock);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        SemVersion? latest = null;
        for (var page = 1; page <= MaxPages; page++)
        {
            // A page can change without changing the first page's ETag. Read the list as a whole.
            var uri = new Uri($"{ProjectLinks.ReleasesApi}?per_page=30&page={page}");
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            var entries = await ReadAsync<Metadata[]>(response, limit.Token).ConfigureAwait(false);
            foreach (var entry in entries)
            {
                if (entry is { Draft: false, Prerelease: not null } &&
                    ParseTag(entry.Tag) is { } candidate && (latest == null || candidate.ComparePrecedenceTo(latest) > 0))
                {
                    latest = candidate;
                }
            }

            // Never follow a server-supplied URL.
            if (!response.Headers.TryGetValues("Link", out var links) ||
                !links.Any(link => link.Contains("rel=\"next\"", StringComparison.OrdinalIgnoreCase)))
            {
                return latest == null
                    ? throw new InvalidDataException("No valid release found.")
                    : new ReleaseInfo(latest.ToString(), null);
            }
        }
        throw new InvalidDataException("Incomplete release list.");
    }

    private async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken token)
    {
        CheckRateLimit(response);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxMetadataBytes)
        {
            throw new InvalidDataException("Unexpected release response from GitHub.");
        }

        await response.Content.LoadIntoBufferAsync(MaxMetadataBytes, token).ConfigureAwait(false);
        var json = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(json) ?? throw new InvalidDataException("Empty release response.");
    }

    private static SemVersion? ParseTag(string? tag)
    {
        return tag is { Length: > 1 and <= 128 } && tag.StartsWith('v') && !tag.Contains('+') &&
            SemVersion.TryParse(tag[1..], SemVersionStyles.Strict, out var version) ? version : null;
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
