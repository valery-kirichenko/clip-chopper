using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;

namespace ClipChopper.Editing;

public enum UpdateStatus
{
    Current,
    NewerBuild,
    Available,
    Offline,
    InvalidRelease,
    UnknownVersion,
    RateLimited,
    StorageError,
}

public sealed record UpdateResult(UpdateStatus Status)
{
    public ReleaseInfo? Release { get; init; }
    public DateTimeOffset? RetryAt { get; init; }
}

public sealed class UpdateChecker
{
    private sealed record State
    {
        public DateTimeOffset LastAttempt { get; init; }
        public DateTimeOffset RetryAt { get; init; }
        public ReleaseInfo? Latest { get; init; }
        public Version? Notified { get; init; }
    }

    private readonly GitHubReleases _releases;
    private readonly TimeProvider _clock;
    private readonly string? _path;
    private readonly Version? _installed;
    private readonly bool _prerelease;
    private State _state = new();

    public UpdateChecker(GitHubReleases releases, TimeProvider clock, string? directory, string? version)
    {
        _releases = releases;
        _clock = clock;
        _path = directory == null ? null : Path.Combine(directory, "updates.json");
        var product = version?.Split('+')[0];
        var parts = product?.Split('-', 2);
        if (parts != null && Version.TryParse(parts[0], out var parsed) &&
            parsed.Build >= 0 && parsed.Revision < 0 && parts[0] == parsed.ToString())
        {
            _installed = parsed;
            _prerelease = parts.Length > 1;
        }
    }

    public async Task<UpdateResult?> CheckIfDueAsync(UpdateSettings settings, CancellationToken token)
    {
        if (!settings.CheckDaily || _installed == null || _prerelease)
        {
            return null;
        }

        token.ThrowIfCancellationRequested();
        try
        {
            if (_path == null)
            {
                return new UpdateResult(UpdateStatus.StorageError);
            }

            // Two editors may start together. Reserve the day before sending either request.
            using var file = File.Open(_path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            _state = ReadState(file);
            var now = _clock.GetUtcNow();
            if (_state.RetryAt > now || (_state.LastAttempt <= now && now - _state.LastAttempt < TimeSpan.FromDays(1)))
            {
                return null;
            }

            _state = _state with { LastAttempt = now };
            file.SetLength(0);
            file.Position = 0;
            JsonSerializer.Serialize(file, _state);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new UpdateResult(UpdateStatus.StorageError);
        }

        var result = await FetchAsync(token).ConfigureAwait(false);
        return result.Release is { } release && release.Version != _state.Notified ? result : null;
    }

    public Task<UpdateResult> CheckNowAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_installed == null)
        {
            return Task.FromResult(new UpdateResult(UpdateStatus.UnknownVersion));
        }

        try
        {
            if (_path != null && File.Exists(_path))
            {
                using var file = File.OpenRead(_path);
                _state = ReadState(file);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Manual requests can use the current session when the cache is unavailable.
        }
        var now = _clock.GetUtcNow();
        if (_state.RetryAt > now)
        {
            return Task.FromResult(new UpdateResult(UpdateStatus.RateLimited) { RetryAt = _state.RetryAt });
        }

        _state = _state with { LastAttempt = now };
        WriteState();
        return FetchAsync(token);
    }

    public void MarkShown(ReleaseInfo release)
    {
        _state = _state with { Notified = release.Version };
        WriteState();
    }

    private async Task<UpdateResult> FetchAsync(CancellationToken token)
    {
        ReleaseInfo release;
        try
        {
            release = await _releases.GetLatestAsync(_state.Latest, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }
        catch (ReleaseRateLimitException error)
        {
            _state = _state with { RetryAt = error.RetryAt };
            WriteState();
            return new UpdateResult(UpdateStatus.RateLimited) { RetryAt = error.RetryAt };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new UpdateResult(UpdateStatus.Offline);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            return new UpdateResult(UpdateStatus.InvalidRelease);
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            return new UpdateResult(UpdateStatus.Offline);
        }

        var newer = release.Version > _installed || (_prerelease && release.Version == _installed);
        _state = _state with { Latest = release };
        WriteState();
        if (newer)
        {
            return new UpdateResult(UpdateStatus.Available) { Release = release };
        }
        return new UpdateResult(release.Version < _installed ? UpdateStatus.NewerBuild : UpdateStatus.Current);
    }

    private static State ReadState(Stream file)
    {
        try
        {
            if (file.Length is > 0 and <= 16384)
            {
                return JsonSerializer.Deserialize<State>(file) ?? new State();
            }
        }
        catch (JsonException)
        {
            // A missing or unreadable cache does not affect the user's preferences.
        }
        return new State();
    }

    private void WriteState()
    {
        if (_path == null)
        {
            return;
        }
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(_state));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A cache write must not hide a successful manual result.
        }
    }
}
