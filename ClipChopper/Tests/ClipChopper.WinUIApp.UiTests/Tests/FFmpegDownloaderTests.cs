using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class FFmpegDownloaderTests
{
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

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());
        Assert.Empty(release.LocalFiles);

        release.Digest = digest;
        var installed = await release.InstallAsync();

        var latest = FFmpegReleaseStub.Releases + "/latest";
        var asset = FFmpegReleaseStub.DownloadUrl;
        Assert.Equal(new[] { latest, asset, latest, asset }, release.Requests);
        Assert.Equal(FFmpegReleaseStub.ReleaseVersion, installed);
        Assert.Equal(new FFmpegDownloadProgress(installed, release.Size, release.Size), release.Progress.Last());
        Assert.Equal(release.Destination, Assert.Single(release.LocalFiles));
        Assert.True(FFmpegBinaries.IsCompatible(release.Destination));
        var files = Directory.EnumerateFiles(release.Destination).Select(path => Path.GetFileName(path));
        Assert.Equal(FFmpegBinaries.RequiredFiles.Order(), files.Order());
    }

    [Fact]
    public async Task RejectsADifferentVersionAtTheRequestedTag()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive();
        var requested = new Version(FFmpegReleaseStub.ReleaseVersion.Major, 0);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(requested));

        Assert.Equal($"{FFmpegReleaseStub.Releases}/tags/{requested}", Assert.Single(release.Requests));
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RefusesTheStaticZipWhenNoSharedBuildExists()
    {
        using var release = new FFmpegReleaseStub { AssetName = $"ffmpeg-{FFmpegReleaseStub.ReleaseVersion}-full_build.zip" };
        release.PrepareArchive();

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());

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
        release.PrepareArchive();

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());

        Assert.Single(release.Requests);
        Assert.Empty(release.LocalFiles);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sha256:1234")]
    public async Task RefusesAnUnverifiableAsset(string? digest)
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive();
        release.Digest = digest;

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());

        Assert.Single(release.Requests);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RejectsAnUnexpectedSizeBeforeWritingTheResponse()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive();
        release.Size++;

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());

        Assert.Equal(FFmpegReleaseStub.DownloadUrl, release.Requests.Last());
        Assert.Equal(0, Assert.Single(release.Progress).Received);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task RejectsIncompatibleBinariesEvenWithAValidDigest()
    {
        using var release = new FFmpegReleaseStub();
        release.PrepareArchive();

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync(FFmpegReleaseStub.ReleaseVersion));

        Assert.Equal(release.Size, release.Progress.Last().Received);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task CleansUpAfterHttpFailure()
    {
        using var release = new FFmpegReleaseStub { ArchiveStatus = HttpStatusCode.BadGateway };
        release.PrepareArchive();

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => release.InstallAsync());

        Assert.Equal(release.ArchiveStatus, error.StatusCode);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task CancellingDuringTransferLeavesNoPartialFiles()
    {
        using var release = new FFmpegReleaseStub { CancelOnTransfer = true };
        release.PrepareArchive();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => release.InstallAsync());

        Assert.True(release.Progress.Last().Received > 0);
        Assert.Empty(release.LocalFiles);
    }

    [Fact]
    public async Task PreservesExistingFilesWithoutContactingTheServer()
    {
        using var release = new FFmpegReleaseStub();
        Directory.CreateDirectory(release.Destination);
        var existing = Path.Combine(release.Destination, AppConstants.FFmpegExecutable);
        const string marker = "Existing user installation";
        File.WriteAllText(existing, marker);

        await Assert.ThrowsAsync<InvalidDataException>(() => release.InstallAsync());

        Assert.Empty(release.Requests);
        Assert.Equal(marker, File.ReadAllText(existing));
    }
}
