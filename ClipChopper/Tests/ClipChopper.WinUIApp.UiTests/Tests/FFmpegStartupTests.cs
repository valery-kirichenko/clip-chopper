using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class FFmpegStartupTests
{
    public FFmpegStartupTests()
    {
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SavesASelectedBuildOnlyAfterTheEngineStarts(bool loadSucceeds)
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var root = Path.GetDirectoryName(folder.ConfigPath)!;
        var selected = Path.Combine(root, "Chosen build");
        Directory.Move(folder.Bin, selected);
        string? attempted = null;
        string? savedBeforeLoad = null;

        var result = FFmpegStartup.Start(new SettingsPaths(root, root), false, StartEngine, retry: false, selectedFolder: selected);

        Assert.Equal(selected, attempted);
        Assert.Null(savedBeforeLoad);
        if (loadSucceeds)
        {
            Assert.Equal(selected, Assert.IsType<FFmpegStartup.Ready>(result).Folder);
            Assert.Equal(selected, folder.Settings.ExistingFolder);
        }
        else
        {
            var setup = Assert.IsType<FFmpegStartup.Setup>(result);
            Assert.Equal(FFmpegRecovery.RemoveSavedFolder, setup.Recovery);
            Assert.False(setup.CanRetry);
            Assert.False(setup.CanInstall);
            Assert.Null(folder.Settings.ExistingFolder);
        }

        void StartEngine(string bin)
        {
            attempted = bin;
            savedBeforeLoad = folder.Settings.ExistingFolder;
            if (!loadSucceeds)
            {
                throw new DllNotFoundException();
            }
        }
    }

    [Fact]
    public void MissingBuildAllowsInstallationButNativeLoadFailureRequiresRestart()
    {
        using var folder = new FFmpegTestFolder();
        var root = Path.GetDirectoryName(folder.ConfigPath)!;
        var paths = new SettingsPaths(root, root);
        var initial = Assert.IsType<FFmpegStartup.Setup>(FFmpegStartup.Start(paths, false, FailLoad, retry: false, selectedFolder: null));
        Assert.Equal(FFmpegRecovery.Install, initial.Recovery);
        Assert.True(initial.CanInstall);
        Assert.True(initial.CanRetry);

        folder.Install();
        var failed = Assert.IsType<FFmpegStartup.Setup>(FFmpegStartup.Start(paths, false, FailLoad, retry: true, selectedFolder: null));
        Assert.Equal(folder.Bin, failed.Folder);
        Assert.Equal(FFmpegRecovery.ReplaceFiles, failed.Recovery);
        Assert.False(failed.CanInstall);
        Assert.False(failed.CanRetry);

        static void FailLoad(string path) => throw new DllNotFoundException(path);
    }

    [Fact]
    public async Task RetryUsesTheRepairedDownloadVersionBeforeThePlayerCanStart()
    {
        using var folder = new FFmpegTestFolder();
        var root = Path.GetDirectoryName(folder.ConfigPath)!;
        var paths = new SettingsPaths(root, root);
        var started = false;
        File.WriteAllText(folder.ConfigPath, "{");

        var invalid = Assert.IsType<FFmpegStartup.Setup>(FFmpegStartup.Start(paths, false, _ => started = true, retry: false, selectedFolder: null));
        Assert.True(invalid.CanRetry);
        Assert.False(invalid.CanInstall);
        Assert.Equal(FFmpegRecovery.RepairSettings, invalid.Recovery);

        using var release = new FFmpegReleaseStub();
        release.PrepareArchive(compatible: false);
        var requested = new Version(FFmpegReleaseStub.ReleaseVersion.Major, 0);
        var options = new { FFmpegSettings = new { DownloadVersion = requested.ToString() } };
        File.WriteAllText(folder.ConfigPath, System.Text.Json.JsonSerializer.Serialize(options));
        var retry = Assert.IsType<FFmpegStartup.Setup>(FFmpegStartup.Start(paths, false, _ => started = true, retry: true, selectedFolder: null));
        Assert.True(retry.CanInstall);
        Assert.Equal(folder.Bin, retry.Folder);
        Assert.Equal(FFmpegRecovery.CheckInstallation, retry.Recovery);
        Assert.False(started);

        // The server returns a different tag. Nothing should reach the installation folder.
        await Assert.ThrowsAsync<InvalidDataException>(() => retry.InstallAsync(release.Downloader, release));
        Assert.Equal($"{FFmpegReleaseStub.Releases}/tags/{requested}", Assert.Single(release.Requests));
        Assert.False(Directory.Exists(folder.Bin));
    }
}
