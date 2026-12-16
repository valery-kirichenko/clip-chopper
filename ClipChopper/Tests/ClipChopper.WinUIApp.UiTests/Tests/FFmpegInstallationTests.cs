using ClipChopper.Configuration;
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
    [InlineData("""{"UserSettings":{"OutputExtension":".mkv"}}""")]
    public void UsesBuiltInDefaultsWithoutOverrides(string? json)
    {
        using var folder = new FFmpegTestFolder();
        if (json != null)
        {
            File.WriteAllText(folder.ConfigPath, json);
        }

        var defaults = new SettingsFile(null).Load().FFmpegSettings;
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
        Assert.Null(folder.FileSettings.Load().FFmpegSettings);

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

        Assert.Null(folder.FileSettings.Load().FFmpegSettings);
    }

    [Fact]
    public void UsesTheSelectedBuildAfterTheDeveloperBuildWithoutChangingTheInstallFolder()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var selected = TestPaths.FFmpegDirectory;
        var settings = folder.Settings with { ExistingFolder = selected };
        var installation = new FFmpegInstallation(settings, null, folder.Bin, null);

        Assert.Equal(selected, installation.Find());
        Assert.Equal(folder.Bin, installation.InstallFolder);

        var developer = installation with { DeveloperFolder = folder.Bin };
        Assert.Equal(folder.Bin, developer.Find());

        var unavailable = installation with { Settings = settings with { ExistingFolder = folder.ConfigPath } };
        Assert.Equal(folder.Bin, unavailable.Find());
    }

    [Fact]
    public void TryingAFolderDoesNotPersistItBeforeThePlayerStarts()
    {
        using var root = new TestSettingsFolder();
        var file = new SettingsFile(root.Path);
        var settings = file.Load().FFmpegSettings;
        Assert.NotNull(settings);
        var selection = Path.Combine(root.Path, "selected");
        var candidate = FFmpegInstallation.ForProcess(settings, elevated: false, testRoot: root.Path, selectedFolder: selection);

        Assert.Equal(selection, candidate.Settings.ExistingFolder);
        Assert.Null(file.Load().FFmpegSettings?.ExistingFolder);
        var elevated = FFmpegInstallation.ForProcess(settings, elevated: true, testRoot: root.Path, selectedFolder: selection);
        Assert.Null(elevated.Settings.ExistingFolder);
    }

    [Fact]
    public void IsolatedSetupOnlyUsesSelectedFoldersUnderTheTestRoot()
    {
        using var root = new TestSettingsFolder();
        var settings = new SettingsFile(null).Load().FFmpegSettings;
        Assert.NotNull(settings);
        var external = settings with { ExistingFolder = TestPaths.FFmpegDirectory };
        var isolated = FFmpegInstallation.ForProcess(external, elevated: false, testRoot: root.Path);
        Assert.Null(isolated.Find());

        var local = settings with { ExistingFolder = Path.Combine(root.Path, "selected") };
        var allowed = FFmpegInstallation.ForProcess(local, elevated: false, testRoot: root.Path);
        Assert.Equal(local.ExistingFolder, allowed.Settings.ExistingFolder);
    }

    [Fact]
    public void ElevatedProcessIgnoresBothUserAndTestFolders()
    {
        using var folder = new FFmpegTestFolder();
        folder.Configure("User", FFmpegTestFolder.SampleVersion);
        var settings = folder.FileSettings.Load(elevated: true);
        Assert.Equal(new SettingsFile(null).Load().FFmpegSettings, settings.FFmpegSettings);
        Assert.NotNull(settings.FFmpegSettings);
        var selected = settings.FFmpegSettings with { ExistingFolder = TestPaths.FFmpegDirectory };
        var installation = FFmpegInstallation.ForProcess(selected, elevated: true, testRoot: Path.GetTempPath());

        Assert.Null(installation.UserFolder);
        Assert.Null(installation.Settings.ExistingFolder);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Assert.Equal(Path.Combine(programFiles, settings.FFmpegSettings.MachineFolder), installation.InstallFolder);
        Assert.Equal(installation.MachineFolder, installation.InstallFolder);
    }

    [Fact]
    public void SkipsIncompleteAndIncompatibleBuilds()
    {
        using var folder = new FFmpegTestFolder();
        var installation = new FFmpegInstallation(folder.Settings, null, folder.Bin, null);
        Assert.Null(installation.Find());

        folder.Install();
        Assert.Equal(folder.Bin, installation.Find());

        var library = Assert.Single(Directory.GetFiles(folder.Bin, "avcodec-*.dll"));
        File.Move(library, Path.ChangeExtension(library, "backup"));
        Assert.Null(installation.Find());

        var wrongLibrary = Assert.Single(Directory.GetFiles(folder.Bin, "avformat-*.dll"));
        File.Copy(wrongLibrary, library);
        Assert.Null(installation.Find());

        File.WriteAllText(library, "Not a PE file");
        Assert.Null(installation.Find());

        var fallback = TestPaths.FFmpegDirectory;
        var withMachineBuild = installation with { MachineFolder = fallback };
        Assert.Equal(fallback, withMachineBuild.Find());
    }

    [Fact]
    public void RejectsUnrelatedToolsAndOverridesInTheArchitectureFolder()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var installation = new FFmpegInstallation(folder.Settings, null, folder.Bin, null);
        var overrideFolder = Directory.CreateDirectory(Path.Combine(folder.Bin, AppConstants.Architecture));
        var tool = Path.Combine(overrideFolder.FullName, AppConstants.FFprobeExecutable);
        File.Copy(TestPaths.AppExePath, tool);
        Assert.Null(installation.Find());

        File.Move(tool, Path.Combine(folder.Bin, AppConstants.FFprobeExecutable), overwrite: true);
        Assert.Null(installation.Find());
    }
}
