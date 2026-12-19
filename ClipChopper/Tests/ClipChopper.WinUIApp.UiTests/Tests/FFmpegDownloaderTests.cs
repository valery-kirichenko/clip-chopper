using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class FFmpegDownloaderTests
{
    private const string HeldFile = "scanner.tmp";
    private static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(1);

    public FFmpegDownloaderTests()
    {
    }

    [Fact]
    public async Task RejectsWrongHashThenInstallsOnlyTheRequiredBinariesFromTheLatestRelease()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: true);
        var digest = release.Digest;
        release.Digest = "sha256:" + new string('0', SHA256.HashSizeInBytes * 2);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));
        Assert.Empty(release.LocalFiles);

        release.Digest = digest;
        var installed = await release.InstallAsync(version: null);

        var latest = FFmpegReleaseStub.Releases + "/latest";
        var asset = FFmpegReleaseStub.DownloadUrl;
        Assert.Equal(new[] { latest, asset, latest, asset }, release.Requests);
        Assert.Equal(FFmpegReleaseStub.ReleaseVersion, installed);
        Assert.Equal(new FFmpegDownloadProgress(installed, release.Size, release.Size), release.Progress.Last());
        Assert.Equal(release.Destination, Assert.Single(release.LocalFiles));
        Assert.True(FFmpegBinaries.IsCompatible(release.Destination));
        Assert.False(File.Exists(Path.Combine(release.Destination, "extra.dll")));
    }

    [Fact]
    public async Task RejectsADifferentVersionAtTheRequestedTag()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: false);
        var requested = new Version(FFmpegReleaseStub.ReleaseVersion.Major, 0);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(requested));

        Assert.Equal($"{FFmpegReleaseStub.Releases}/tags/{requested}", Assert.Single(release.Requests));
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RefusesTheStaticZipWhenNoSharedBuildExists()
    {
        using var release = new FFmpegReleaseStub { AssetName = $"ffmpeg-{FFmpegReleaseStub.ReleaseVersion}-full_build.zip" };
        release.PrepareArchive(compatible: false);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.Single(release.Requests);
        Assert.Empty(release.LocalFiles);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(null, false)]
    [InlineData(false, null)]
    public async Task RequiresAPublishedStableReleaseBeforeDownloading(bool? prerelease, bool? draft)
    {
        using var release = new FFmpegReleaseStub { Prerelease = prerelease, Draft = draft };
        release.PrepareArchive(compatible: false);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.Single(release.Requests);
        Assert.Empty(release.LocalFiles);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sha256:1234")]
    public async Task RefusesAnUnverifiableAsset(string? digest)
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: false);
        release.Digest = digest;

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.Single(release.Requests);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RejectsAnUnexpectedSizeBeforeWritingTheResponse()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: false);
        release.Size++;

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.Equal(FFmpegReleaseStub.DownloadUrl, release.Requests.Last());
        Assert.Equal(0, Assert.Single(release.Progress).Received);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RejectsIncompatibleBinariesEvenWithAValidDigest()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: false);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(FFmpegReleaseStub.ReleaseVersion));

        Assert.Equal(release.Size, release.Progress.Last().Received);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task CleansUpAfterHttpFailure()
    {
        using var release = new FFmpegReleaseStub { ArchiveStatus = HttpStatusCode.BadGateway };
        release.PrepareArchive(compatible: false);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => release.InstallAsync(version: null));

        Assert.Equal(release.ArchiveStatus, error.StatusCode);
        Assert.Empty(release.LocalFiles);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellingDuringTransferLeavesNoPartialFiles(bool stalled)
    {
        using var release = new FFmpegReleaseStub { CancelOnTransfer = !stalled, StallArchive = stalled };
        release.PrepareArchive(compatible: false);

        var transfer = release.InstallAsync(version: null);
        if (stalled)
        {
            await release.ReadPending.Task.WaitAsync(UiTiming.Timeout);
            release.Downloader.Cancel();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transfer);

        Assert.True(release.Progress.Last().Received > 0);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task ReportsALostConnectionAsADownloadFailure()
    {
        var failure = new HttpIOException(HttpRequestError.ResponseEnded);
        using var release = new FFmpegReleaseStub { TransferFailure = failure };
        release.PrepareArchive(compatible: false);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => release.InstallAsync(version: null));

        Assert.Same(failure, error.InnerException);
        Assert.True(release.Progress.Last().Received > 0);
        Assert.Empty(release.LocalFiles);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StalledResponseTimesOutWithoutCancellation(bool archive)
    {
        using var release = new FFmpegReleaseStub { StallRelease = !archive, StallArchive = archive, ClientTimeout = ClientTimeout };
        release.PrepareArchive(compatible: false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => release.InstallAsync(version: null));

        Assert.False(release.Downloader.IsCancellationRequested);
        Assert.Equal(archive, release.Requests.Contains(FFmpegReleaseStub.DownloadUrl));
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task SlowTransferContinuesPastTheClientTimeout()
    {
        using var release = new FFmpegReleaseStub { TrickleFor = ClientTimeout * 1.5, ClientTimeout = ClientTimeout };
        release.PrepareArchive(compatible: false);
        var transfer = Stopwatch.StartNew();

        // The sample binaries are not native. A complete transfer ends at the compatibility check.
        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.True(transfer.Elapsed > ClientTimeout);
        Assert.Equal(release.Size, release.Progress.Last().Received);
    }

    [Fact]
    public async Task KeepsTheInstallationWhenAnotherProgramBlocksTheCleanup()
    {
        using var release = new FFmpegReleaseStub { HeldStagingFile = HeldFile };
        release.PrepareArchive(compatible: true);

        var installed = await release.InstallAsync(version: null);

        Assert.Equal(FFmpegReleaseStub.ReleaseVersion, installed);
        Assert.True(FFmpegBinaries.IsCompatible(release.Destination));
        var staging = Assert.Single(release.LocalFiles, path => path != release.Destination);
        Assert.Equal(HeldFile, Path.GetFileName(Assert.Single(Directory.EnumerateFileSystemEntries(staging))));
    }

    [Fact]
    public async Task KeepsTheCancellationWhenAnotherProgramBlocksTheCleanup()
    {
        using var release = new FFmpegReleaseStub { CancelOnTransfer = true, HeldStagingFile = HeldFile };
        release.PrepareArchive(compatible: false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => release.InstallAsync(version: null));

        Assert.False(Directory.Exists(release.Destination));
    }

    [Fact]
    public async Task PreservesExistingFilesWithoutContactingTheServer()
    {
        using var release = new FFmpegReleaseStub();
        Directory.CreateDirectory(release.Destination);
        var existing = Path.Combine(release.Destination, AppConstants.FFmpegExecutable);
        const string marker = "Existing user installation";
        File.WriteAllText(existing, marker);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(version: null));

        Assert.Empty(release.Requests);
        Assert.Equal(marker, File.ReadAllText(existing));
    }
}
