using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FFmpegReleaseStub : HttpMessageHandler, IProgress<FFmpegDownloadProgress>
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory(AppConstants.ProductName + "-Release-");
    private readonly HttpClient _client;

    public FFmpegReleaseStub()
    {
        _client = new HttpClient(this, disposeHandler: false);
        Destination = Path.Combine(_root.FullName, "bin");
    }

    public static Version ReleaseVersion { get; } = new(FFmpegTestFolder.SampleVersion);
    public static string Releases => $"https://api.github.com/repos/{AppConstants.FFmpegRepository}/releases";
    private static string BuildName => FFmpegRelease.BuildName(ReleaseVersion);
    public static string DownloadUrl => $"{AppConstants.FFmpegReleases}/download/{ReleaseVersion}/{BuildName}.zip";
    private string ArchivePath => Path.Combine(_root.FullName, "release.zip");

    public string Destination { get; }
    public List<string> Requests { get; } = [];
    public List<FFmpegDownloadProgress> Progress { get; } = [];
    public CancellationTokenSource Cancellation { get; } = new();
    public bool CancelOnTransfer { get; init; }
    public bool? Prerelease { get; init; } = false;
    public bool? Draft { get; init; } = false;
    public string AssetName { get; init; } = BuildName + ".zip";
    public string? Digest { get; set; }
    public long Size { get; set; }
    public HttpStatusCode ArchiveStatus { get; init; } = HttpStatusCode.OK;

    public void PrepareArchive(bool compatible = false)
    {
        using (var zip = ZipFile.Open(ArchivePath, ZipArchiveMode.Create))
        {
            foreach (var name in FFmpegBinaries.RequiredFiles)
            {
                var entry = $"{BuildName}/bin/{name}";
                if (compatible)
                {
                    zip.CreateEntryFromFile(Path.Combine(TestPaths.FFmpegDirectory, name), entry, CompressionLevel.NoCompression);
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

    public Task<Version> InstallAsync(Version? version = null)
    {
        return new FFmpegDownloader(_client).InstallAsync(version, Destination, this, Cancellation.Token);
    }

    public IEnumerable<string> LocalFiles => Directory.EnumerateFileSystemEntries(_root.FullName).Except([ArchivePath]);

    public void Report(FFmpegDownloadProgress value)
    {
        Progress.Add(value);
        if (CancelOnTransfer && value.Received > 0)
        {
            Cancellation.Cancel();
        }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var url = request.RequestUri?.AbsoluteUri ?? throw new InvalidOperationException("Request has no URL.");
        Requests.Add(url);
        if (url == DownloadUrl)
        {
            return Task.FromResult(new HttpResponseMessage(ArchiveStatus) { Content = new StreamContent(File.OpenRead(ArchivePath)) });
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
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(metadata, options: options) });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _client.Dispose();
            Cancellation.Dispose();
            _root.Delete(recursive: true);
        }

        base.Dispose(disposing);
    }
}
