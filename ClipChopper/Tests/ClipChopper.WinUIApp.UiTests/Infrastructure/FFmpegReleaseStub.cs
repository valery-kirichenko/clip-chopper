using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FFmpegReleaseStub : HttpMessageHandler, IProgress<FFmpegDownloadProgress>
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory(AppConstants.ProductName + "-Release-");
    private readonly HttpClient _client;
    private FileStream? _heldFile;
    private bool _disposed;

    public FFmpegReleaseStub()
    {
        _client = new HttpClient(this, disposeHandler: false);
        Downloader = new FFmpegDownloader(_client);
        Destination = Path.Combine(_root.FullName, "bin");
    }

    public static Version ReleaseVersion { get; } = new(FFmpegTestFolder.SampleVersion);
    public static string Releases => $"https://api.github.com/repos/{AppConstants.FFmpegRepository}/releases";
    private static string BuildName => string.Format(System.Globalization.CultureInfo.InvariantCulture, AppConstants.FFmpegBuildPattern, ReleaseVersion);
    public static string DownloadUrl => $"{AppConstants.FFmpegReleases}/download/{ReleaseVersion}/{BuildName}.zip";
    private string ArchivePath => Path.Combine(_root.FullName, "release.zip");

    public string Destination { get; }
    public List<string> Requests { get; } = [];
    public List<FFmpegDownloadProgress> Progress { get; } = [];
    public FFmpegDownloader Downloader { get; }
    public TaskCompletionSource ReadPending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool CancelOnTransfer { get; init; }
    public bool? Prerelease { get; init; } = false;
    public bool? Draft { get; init; } = false;
    public string AssetName { get; init; } = BuildName + ".zip";
    public string? Digest { get; set; }
    public long Size { get; set; }
    public HttpStatusCode ArchiveStatus { get; init; } = HttpStatusCode.OK;
    public TimeSpan ClientTimeout { init => _client.Timeout = value; }
    public bool StallRelease { get; init; }
    public bool StallArchive { get; init; }
    public IOException? TransferFailure { get; init; }
    public TimeSpan TrickleFor { get; init; }
    public string? HeldStagingFile { get; init; }

    public void PrepareArchive() => PrepareArchive(compatible: false);

    public void PrepareArchive(bool compatible)
    {
        using (var zip = ZipFile.Open(ArchivePath, ZipArchiveMode.Create))
        {
            foreach (var path in Directory.EnumerateFiles(TestPaths.FFmpegDirectory))
            {
                if (Path.GetExtension(path) is not (".exe" or ".dll"))
                {
                    continue;
                }

                var name = Path.GetFileName(path);
                var entry = $"{BuildName}/bin/{name}";
                if (compatible)
                {
                    zip.CreateEntryFromFile(path, entry, CompressionLevel.NoCompression);
                }
                else
                {
                    using var stream = zip.CreateEntry(entry).Open();
                    stream.Write("Not a native binary"u8);
                }
            }

            zip.CreateEntry($"{BuildName}/bin/extra.dll");
            zip.CreateEntry(Path.Combine(_root.FullName, "outside.txt"));
        }

        using var archive = File.OpenRead(ArchivePath);
        Size = archive.Length;
        Digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(archive));
    }

    public Task<Version> InstallAsync() => InstallAsync(version: null);

    public Task<Version> InstallAsync(Version? version)
    {
        return Downloader.InstallAsync(version, Destination, this);
    }

    public IEnumerable<string> LocalFiles => Directory.EnumerateFileSystemEntries(_root.FullName).Except([ArchivePath]);

    public void Report(FFmpegDownloadProgress value)
    {
        Progress.Add(value);
        if (CancelOnTransfer && value.Received > 0)
        {
            Downloader.Cancel();
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var url = request.RequestUri?.AbsoluteUri ?? throw new InvalidOperationException("Request has no URL.");
        Requests.Add(url);
        if (url == DownloadUrl)
        {
            if (HeldStagingFile != null)
            {
                // Another program, such as a virus scanner, keeps a file open in the staging folder.
                _heldFile = File.Open(Path.Combine(LocalFiles.Single(), HeldStagingFile), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }

            return Task.FromResult(new HttpResponseMessage(ArchiveStatus) { Content = new StreamContent(OpenArchive()) });
        }

        var metadata = new
        {
            tag_name = ReleaseVersion.ToString(),
            prerelease = Prerelease,
            draft = Draft,
            assets = new[]
            {
                new { name = AssetName, size = Size, digest = Digest, browser_download_url = "https://example.org/other.zip" },
            },
        };
        var options = new System.Text.Json.JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };
        HttpContent content = StallRelease ? new StreamContent(new FaultyResponseStream(this, stalls: true, [])) : JsonContent.Create(metadata, options: options);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }

    private Stream OpenArchive()
    {
        var badConnection = StallArchive || TransferFailure != null || TrickleFor > TimeSpan.Zero;
        return badConnection ? new FaultyResponseStream(this, StallArchive, File.ReadAllBytes(ArchivePath)) : File.OpenRead(ArchivePath);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _client.Dispose();
            Downloader.Dispose();
            _heldFile?.Dispose();
            if (Directory.Exists(_root.FullName))
            {
                _root.Delete(recursive: true);
            }
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// A response body on a bad connection. It arrives slowly, or it breaks after the first half.
/// </summary>
file sealed class FaultyResponseStream(FFmpegReleaseStub release, bool stalls, byte[] content) : MemoryStream(content)
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(10);
    private readonly Stopwatch _age = Stopwatch.StartNew();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_age.Elapsed < release.TrickleFor)
        {
            await Task.Delay(Step, cancellationToken);
            return await base.ReadAsync(buffer[..1], cancellationToken);
        }

        var intact = stalls || release.TransferFailure != null ? (int)(Length / 2 - Position) : buffer.Length;
        if (intact > 0)
        {
            return await base.ReadAsync(buffer[..Math.Min(buffer.Length, intact)], cancellationToken);
        }

        if (release.TransferFailure is { } failure)
        {
            throw failure;
        }

        // Fail the test instead of blocking it when nothing abandons the stalled read.
        var pending = Task.Delay(UiTiming.Timeout, cancellationToken);
        release.ReadPending.TrySetResult();
        await pending;
        throw new TimeoutException("The download still waited for a stalled response body at the test limit.");
    }
}
