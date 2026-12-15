using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class FFmpegInstallationTests
{
    public FFmpegInstallationTests()
    {
    }

    [Fact]
    public void ElevatedProcessIgnoresBothUserAndTestFolders()
    {
        var installation = FFmpegInstallation.ForProcess(elevated: true, testRoot: Path.GetTempPath());

        Assert.Null(installation.UserFolder);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FFmpeg", "bin"), installation.MachineFolder);
    }

    [Fact]
    public void SkipsIncompleteAndIncompatibleBuilds()
    {
        using var folder = new FFmpegTestFolder();
        var installation = new FFmpegInstallation(null, folder.Bin, null);
        Assert.Null(installation.Find());

        folder.Install();
        Assert.Equal(folder.Bin, installation.Find());

        var library = Path.Combine(folder.Bin, "avcodec-63.dll");
        File.Move(library, Path.ChangeExtension(library, "backup"));
        Assert.Null(installation.Find());

        File.Copy(Path.Combine(folder.Bin, "avformat-63.dll"), library);
        Assert.Null(installation.Find());

        File.WriteAllText(library, "Not a PE file");
        Assert.Null(installation.Find());

        var fallback = Path.Combine(Path.GetDirectoryName(TestPaths.AppExePath)!, "FFmpeg");
        var withMachineBuild = installation with { MachineFolder = fallback };
        Assert.Equal(fallback, withMachineBuild.Find());
    }

    [Fact]
    public void RejectsUnrelatedToolsAndOverridesInTheArchitectureFolder()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        var installation = new FFmpegInstallation(null, folder.Bin, null);
        var overrideFolder = Directory.CreateDirectory(Path.Combine(folder.Bin, "x64"));
        var tool = Path.Combine(overrideFolder.FullName, "ffprobe.exe");
        File.Copy(TestPaths.AppExePath, tool);
        Assert.Null(installation.Find());

        File.Move(tool, Path.Combine(folder.Bin, "ffprobe.exe"), overwrite: true);
        Assert.Null(installation.Find());
    }
}
