using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using Semver;

namespace ClipChopper.Editing.Updates;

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

public sealed class UpdateChecker
{
    private readonly GitHubReleases _releases;
    private readonly TimeProvider _clock;
    private readonly string? _path;
    private readonly SemVersion? _installed;
    private UpdateCheckState _state = new();

    public UpdateChecker(GitHubReleases releases, TimeProvider clock, string? directory, string? version)
    {
        _releases = releases;
        _clock = clock;
        _path = directory == null ? null : Path.Combine(directory, "updates.json");
        SemVersion.TryParse(version, SemVersionStyles.Strict, out _installed);
    }

    public async Task<UpdateResult?> CheckIfDueAsync(UpdateSettings settings, CancellationToken token = default)
    {
        if (!settings.CheckDaily || _installed == null ||
            (_installed.IsPrerelease && settings.Channel == ReleaseChannel.Stable))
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
            if (!StartAttempt(file, settings.Channel, daily: true))
            {
                return null;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new UpdateResult(UpdateStatus.StorageError);
        }

        var result = await FetchAsync(token).ConfigureAwait(false);
        return result.Release is { } release &&
            release.Version != _state.NotifiedStable && release.Version != _state.NotifiedPreview ? result : null;
    }

    private bool StartAttempt(Stream? file, ReleaseChannel channel, bool daily)
    {
        if (file != null)
        {
            var stored = ReadState(file);
            _state = stored.RetryAt >= _state.RetryAt ? stored : stored with { RetryAt = _state.RetryAt };
        }
        var now = _clock.GetUtcNow();
        if (_state.RetryAt > now || (daily && _state.Channel == channel &&
            _state.LastAttempt <= now && now - _state.LastAttempt < TimeSpan.FromDays(1)))
        {
            return false;
        }

        _state = _state with
        {
            Channel = channel,
            LastAttempt = now,
            Latest = _state.Channel == channel ? _state.Latest : null,
        };
        if (file is { CanWrite: true })
        {
            WriteState(file, _state);
        }
        return true;
    }

    public Task<UpdateResult> CheckNowAsync(ReleaseChannel channel, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (_installed == null)
        {
            return Task.FromResult(new UpdateResult(UpdateStatus.UnknownVersion));
        }

        bool started;
        try
        {
            using var file = _path == null ? null : OpenManualCache(_path);
            started = StartAttempt(file, channel, daily: false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Manual requests can use the current session when the cache is unavailable.
            started = StartAttempt(null, channel, daily: false);
        }
        if (!started)
        {
            return Task.FromResult(new UpdateResult(UpdateStatus.RateLimited) { RetryAt = _state.RetryAt });
        }
        return FetchAsync(token);
    }

    private static FileStream OpenManualCache(string path)
    {
        try
        {
            return File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A read-only cache can still contain a deadline from another editor.
            return File.OpenRead(path);
        }
    }

    public void MarkShown(ReleaseInfo release)
    {
        // GitHub can flag a release as a preview even when its tag has no suffix.
        var shown = _state.Channel == ReleaseChannel.PreRelease
            ? _state with { NotifiedPreview = release.Version }
            : _state with { NotifiedStable = release.Version };
        Commit(shown);
    }

    private async Task<UpdateResult> FetchAsync(CancellationToken token)
    {
        ReleaseInfo release;
        try
        {
            release = _state.Channel == ReleaseChannel.PreRelease
                ? await _releases.GetLatestIncludingPreReleasesAsync(token).ConfigureAwait(false)
                : await _releases.GetLatestAsync(_state.Latest, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }
        catch (ReleaseRateLimitException error)
        {
            Commit(_state with { RetryAt = error.RetryAt });
            return new UpdateResult(UpdateStatus.RateLimited) { RetryAt = _state.RetryAt };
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

        var comparison = SemVersion.Parse(release.Version, SemVersionStyles.Strict).ComparePrecedenceTo(_installed);
        Commit(_state with { Latest = release });
        if (comparison > 0)
        {
            return new UpdateResult(UpdateStatus.Available) { Release = release };
        }
        return new UpdateResult(comparison < 0 ? UpdateStatus.NewerBuild : UpdateStatus.Current);
    }

    private static UpdateCheckState ReadState(Stream file)
    {
        try
        {
            if (file.Length is > 0 and <= 16384)
            {
                return JsonSerializer.Deserialize<UpdateCheckState>(file) ?? new UpdateCheckState();
            }
        }
        catch (JsonException)
        {
            // A missing or unreadable cache does not affect the user's preferences.
        }
        return new UpdateCheckState();
    }

    private static void WriteState(Stream file, UpdateCheckState state)
    {
        file.SetLength(0);
        file.Position = 0;
        JsonSerializer.Serialize(file, state);
    }

    private void Commit(UpdateCheckState next)
    {
        var previous = _state;
        _state = next;
        if (_path == null)
        {
            return;
        }
        try
        {
            using var file = File.Open(_path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var stored = ReadState(file);
            var merged = stored.Merge(previous, next);
            // Keep the request channel for MarkShown but use the shared notification history.
            _state = next with
            {
                RetryAt = merged.RetryAt,
                NotifiedStable = merged.NotifiedStable,
                NotifiedPreview = merged.NotifiedPreview,
            };
            if (merged != stored)
            {
                WriteState(file, merged);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A cache write must not hide a successful manual result.
        }
    }
}
