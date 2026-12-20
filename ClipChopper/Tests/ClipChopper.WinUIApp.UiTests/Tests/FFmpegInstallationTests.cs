using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class FFmpegInstallationTests
{
    public FFmpegInstallationTests()
    {
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputExtension":".mkv"}}}""")]
    public void UsesBuiltInDefaultsWithoutOverrides(string? json)
    {
        using var folder = new FFmpegTestFolder();
        if (json != null)
        {
            File.WriteAllText(folder.ConfigPath, json);
        }

        var defaults = new SettingsFile(null).LoadAsUser().FFmpegSettings;
        Assert.NotNull(defaults);
        Assert.Null(defaults.DownloadVersion);
        Assert.Null(defaults.ExistingFolder);
        Assert.Equal(defaults, folder.Settings);
    }

    [Theory]
    [InlineData("""{"FFmpegSettings":{"UserFolder":""}}""")]
    [InlineData("""{"FFmpegSettings":{"UserFolder":"Media","userfolder":"Other"}}""")]
    public void RejectsInvalidSetupAndReadsTheRepair(string json)
    {
        using var folder = new FFmpegTestFolder();
        File.WriteAllText(folder.ConfigPath, json);
        Assert.Null(folder.FileSettings.LoadAsUser().FFmpegSettings);

        folder.Configure("Repaired", FFmpegTestFolder.SampleVersion);
        Assert.Equal("Repaired", folder.Settings.UserFolder);
    }

    [Fact]
    public void DefaultsToTheSameReleaseSourceForManualAndAutomaticSetup()
    {
        using var folder = new FFmpegTestFolder();
        Assert.Equal($"{AppConstants.FFmpegReleases}/latest", folder.Settings.DownloadUrl.AbsoluteUri);
        Assert.Null(folder.Settings.DownloadVersion);
    }

    [Fact]
    public void ReadsTheConfiguredLinkWithoutFixingTheRelease()
    {
        const string url = "https://example.org/tools/releases/latest";
        using var folder = new FFmpegTestFolder();
        folder.Configure("Media", FFmpegTestFolder.SampleVersion, url);

        Assert.Equal(url, folder.Settings.DownloadUrl.AbsoluteUri);
    }

    [Theory]
    [InlineData(@"..\other", FFmpegTestFolder.SampleVersion, "https://example.org/")]
    [InlineData(@"C:\tools", FFmpegTestFolder.SampleVersion, "https://example.org/")]
    [InlineData("Media", "unknown", "https://example.org/")]
    [InlineData("Media", FFmpegTestFolder.SampleVersion, "file:///C:/tools")]
    public void RejectsInvalidConfiguration(string path, string version, string url)
    {
        using var folder = new FFmpegTestFolder();
        folder.Configure(path, version, url);

        Assert.Null(folder.FileSettings.LoadAsUser().FFmpegSettings);
    }

    [Fact]
    public void StartupPrefersTheSavedBuildAndFallsBackToTheUserBuild()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var selected = folder.SelectExternalBuild();
        folder.Install();
        var root = Path.GetDirectoryName(folder.ConfigPath);
        Assert.NotNull(root);
        var paths = new SettingsPaths(root, root);
        using var log = new OperationLog(root);
        var attempts = new List<string>();

        var first = FFmpegStartup.Start(paths, elevated: false, attempts.Add, log);
        Assert.Equal(selected, Assert.IsType<FFmpegStartup.Ready>(first).Folder);

        File.Delete(Path.Combine(selected, AppConstants.FFprobeExecutable));
        var fallback = FFmpegStartup.Start(paths, elevated: false, attempts.Add, log);
        Assert.Equal(folder.Bin, Assert.IsType<FFmpegStartup.Ready>(fallback).Folder);
        Assert.Equal([selected, folder.Bin], attempts);

        File.Delete(Path.Combine(folder.Bin, AppConstants.FFprobeExecutable));
        var missing = FFmpegStartup.Start(paths, elevated: false, attempts.Add, log);
        Assert.Equal(folder.Bin, Assert.IsType<FFmpegStartup.Setup>(missing).Folder);
        Assert.Equal(selected, folder.Settings.ExistingFolder);
    }

    [Fact]
    public void IsolatedSetupRejectsASavedBuildOutsideTheTestRoot()
    {
        using var folder = new FFmpegTestFolder();
        Assert.True(folder.FileSettings.TrySaveFFmpegFolder(TestPaths.FFmpegDirectory));
        var root = Path.GetDirectoryName(folder.ConfigPath);
        Assert.NotNull(root);
        using var log = new OperationLog(root);
        var started = false;

        var result = FFmpegStartup.Start(new SettingsPaths(root, root), elevated: false, _ => started = true, log);

        Assert.False(started);
        var setup = Assert.IsType<FFmpegStartup.Setup>(result);
        Assert.Equal(FFmpegRecovery.Install, setup.Recovery);
        Assert.Equal(folder.Bin, setup.Folder);
    }

    [Fact]
    public void ElevatedProcessIgnoresBothUserAndTestFolders()
    {
        using var folder = new FFmpegTestFolder();
        folder.Configure("User", FFmpegTestFolder.SampleVersion);
        folder.Install();
        Assert.True(folder.FileSettings.TrySaveFFmpegFolder(folder.Bin));
        var root = Path.GetDirectoryName(folder.ConfigPath);
        Assert.NotNull(root);
        var trusted = new SettingsFile(null).LoadAsUser().FFmpegSettings;
        Assert.NotNull(trusted);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var machine = Path.Combine(programFiles, trusted.MachineFolder);
        using var log = new OperationLog(root);

        // Simulate a load failure without loading any native libraries.
        var result = FFmpegStartup.Retry(
            new SettingsPaths(root, root),
            elevated: true,
            _ => throw new DllNotFoundException(),
            folder.Bin,
            log
        );

        var setup = Assert.IsType<FFmpegStartup.Setup>(result);
        Assert.Equal(trusted, setup.Settings);
        Assert.False(setup.CanInstall);
        var developer = SettingsPaths.GetFFmpegDirectory(AppContext.BaseDirectory);
        if (setup.Folder == developer)
        {
            Assert.True(File.Exists(Path.Combine(developer, AppConstants.FFmpegMarkerName)));
            Assert.Equal(FFmpegRecovery.ReplaceFiles, setup.Recovery);
            return;
        }

        Assert.Equal(machine, setup.Folder);
        var recovery = FFmpegBinaries.IsCompatible(machine) ? FFmpegRecovery.RepairMachineBuild : FFmpegRecovery.ManualInstall;
        Assert.Equal(recovery, setup.Recovery);
    }

    [Fact]
    public void SkipsIncompleteAndIncompatibleBuilds()
    {
        using var folder = new FFmpegTestFolder();
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));

        folder.Install();
        Assert.True(FFmpegBinaries.IsCompatible(folder.Bin));

        var library = Assert.Single(Directory.GetFiles(folder.Bin, "avcodec-*.dll"));
        File.Move(library, Path.ChangeExtension(library, "backup"));
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));

        var wrongLibrary = Assert.Single(Directory.GetFiles(folder.Bin, "avformat-*.dll"));
        File.Copy(wrongLibrary, library);
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));

        File.WriteAllText(library, "Not a PE file");
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));
    }

    [Fact]
    public void RejectsUnrelatedToolsAndOverridesInTheArchitectureFolder()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var overrideFolder = Directory.CreateDirectory(Path.Combine(folder.Bin, AppConstants.Architecture));
        var tool = Path.Combine(overrideFolder.FullName, AppConstants.FFprobeExecutable);
        File.Copy(TestPaths.AppExePath, tool);
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));

        File.Move(tool, Path.Combine(folder.Bin, AppConstants.FFprobeExecutable), overwrite: true);
        Assert.False(FFmpegBinaries.IsCompatible(folder.Bin));
    }
}
