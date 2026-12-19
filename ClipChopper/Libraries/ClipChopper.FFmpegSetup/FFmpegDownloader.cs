using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;

namespace ClipChopper.FFmpegSetup;

public sealed class FFmpegDownloader : IDisposable
{
    private const int MaxExtractedBytes = 512 * 1024 * 1024;
    private const int BufferSize = 64 * 1024;
    private const int ProgressSteps = 100;
    private const string BinFolder = "bin";
    private const string SizeMismatch = "The FFmpeg download size does not match the release. Try again.";
    private readonly HttpClient _client;
    private readonly CancellationTokenSource _cancel = new();

    public FFmpegDownloader(HttpClient httpClient)
    {
        _client = httpClient;
    }

    public static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = AppConstants.FFmpegDownloadIdleTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(AppConstants.ProductName);
        return client;
    }

    public bool IsCancellationRequested => _cancel.IsCancellationRequested;

    public void Cancel() => _cancel.Cancel();

    public void Dispose() => _cancel.Dispose();

    public async Task<Version> InstallAsync(
        Version? downloadVersion,
        string destination,
        IProgress<FFmpegDownloadProgress> progress
    )
    {
        var cancellationToken = _cancel.Token;
        cancellationToken.ThrowIfCancellationRequested();
        var target = new DirectoryInfo(destination);
        if (!Path.IsPathFullyQualified(destination) || target.Parent is not { } parent)
        {
            throw new InvalidDataException("Choose an absolute FFmpeg folder inside your user profile.");
        }

        if (File.Exists(destination) || target.Exists &&
            (target.Attributes.HasFlag(FileAttributes.ReparsePoint) || target.EnumerateFileSystemInfos().Any()))
        {
            throw new InvalidDataException("The FFmpeg folder is in use. Choose an empty folder in settings or install manually.");
        }

        var release = await FFmpegRelease.ResolveAsync(_client, downloadVersion, cancellationToken).ConfigureAwait(false);
        progress.Report(new FFmpegDownloadProgress(release.Version, 0, release.Size));

        // Stage on the destination volume so only a complete installation becomes visible.
        var staging = parent.CreateSubdirectory($".ffmpeg-{Guid.NewGuid():N}");
        try
        {
            var ready = staging.CreateSubdirectory(BinFolder);
            var zipPath = Path.Combine(staging.FullName, release.FolderName + ".zip");
            await using (var zip = File.Open(zipPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await DownloadAsync(release, zip, progress, cancellationToken).ConfigureAwait(false);
                zip.Position = 0;
                await ExtractAsync(release, zip, ready.FullName, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (target.Exists)
            {
                target.Delete(recursive: false);
            }

            Directory.Move(ready.FullName, destination);
            return release.Version;
        }
        finally
        {
            try
            {
                staging.Delete(recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Another program can hold a staged file open. Keep the result of the installation.
            }
        }
    }

    private async Task DownloadAsync(
        FFmpegRelease release,
        Stream zip,
        IProgress<FFmpegDownloadProgress> progress,
        CancellationToken token
    )
    {
        using var response = await _client.GetAsync(release.DownloadUri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != release.Size)
        {
            throw new InvalidDataException(SizeMismatch);
        }

        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        long received = 0;
        long reported = 0;
        int count;
        while ((count = await ReadResponseAsync(input, buffer, token).ConfigureAwait(false)) > 0)
        {
            received += count;
            if (received > release.Size)
            {
                throw new InvalidDataException(SizeMismatch);
            }

            await zip.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            hash.AppendData(buffer, 0, count);
            if (received - reported >= release.Size / ProgressSteps || received == release.Size)
            {
                progress.Report(new FFmpegDownloadProgress(release.Version, received, release.Size));
                reported = received;
            }
        }

        if (received != release.Size)
        {
            throw new InvalidDataException(SizeMismatch);
        }

        if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Digest, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The FFmpeg ZIP failed the SHA-256 check. Try again.");
        }
    }

    private async ValueTask<int> ReadResponseAsync(Stream input, Memory<byte> buffer, CancellationToken token)
    {
        // The client timeout ends at the response headers. Give each read the same limit.
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
        idle.CancelAfter(_client.Timeout);
        try
        {
            return await input.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
        }
        catch (IOException error)
        {
            // HttpClient reports a lost connection this way. A disk error stays an IOException.
            throw new HttpRequestException("The connection failed during the FFmpeg download.", error);
        }
    }

    private static async Task ExtractAsync(FFmpegRelease release, Stream zip, string destination, CancellationToken token)
    {
        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
            var buffer = new byte[BufferSize];
            long remaining = MaxExtractedBytes;
            foreach (var name in FFmpegBinaries.RequiredFiles)
            {
                token.ThrowIfCancellationRequested();
                var path = $"{release.FolderName}/{BinFolder}/{name}";
                var matches = archive.Entries.Where(entry => entry.FullName == path).ToArray();
                if (matches is not [var file] || file.Length <= 0 || file.Length > remaining)
                {
                    throw new InvalidDataException();
                }

                remaining -= file.Length;
                // Use the player's file names to keep every write inside the staging folder.
                await using var source = await file.OpenAsync(token).ConfigureAwait(false);
                await using var output = File.Open(Path.Combine(destination, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await ExtractFileAsync(source, output, buffer, file.Length, token).ConfigureAwait(false);
            }
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"The FFmpeg {release.Version} ZIP is damaged or incompatible. Try another shared build.", error);
        }

        if (!FFmpegBinaries.IsCompatible(destination))
        {
            throw new InvalidDataException($"FFmpeg {release.Version} is incompatible. Try the tested version.");
        }
    }

    private static async Task ExtractFileAsync(Stream source, Stream destination, byte[] buffer, long remaining, CancellationToken token)
    {
        while (remaining > 0)
        {
            var chunk = buffer.AsMemory(0, (int)Math.Min(remaining, buffer.Length));
            var count = await source.ReadAsync(chunk, token).ConfigureAwait(false);
            if (count == 0)
            {
                throw new InvalidDataException(SizeMismatch);
            }

            await destination.WriteAsync(chunk[..count], token).ConfigureAwait(false);
            remaining -= count;
        }

        if (await source.ReadAsync(buffer.AsMemory(0, 1), token).ConfigureAwait(false) != 0)
        {
            throw new InvalidDataException(SizeMismatch);
        }
    }
}
