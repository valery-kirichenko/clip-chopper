using System.Drawing;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FFmpegTestFolder : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("ClipChopper-FFmpeg-");

    public string Bin => FFmpegInstallation.UserBin(_root.FullName);

    public void Install()
    {
        Directory.CreateDirectory(Bin);
        var source = Path.Combine(Path.GetDirectoryName(TestPaths.AppExePath)!, "FFmpeg");
        foreach (var file in Directory.EnumerateFiles(source))
        {
            if (Path.GetExtension(file) is ".exe" or ".dll")
            {
                File.Copy(file, Path.Combine(Bin, Path.GetFileName(file)), overwrite: true);
            }
        }
    }

    public ClipChopperApp LaunchSetup(TestClipFixture clip)
    {
        var previous = Environment.GetEnvironmentVariable(FFmpegInstallation.TestRootVariable);
        try
        {
            Environment.SetEnvironmentVariable(FFmpegInstallation.TestRootVariable, _root.FullName);
            return clip.LaunchWithClip(new AppLaunchOptions
            {
                Theme = LaunchTheme.Light,
                LogicalWindowSize = new Size(560, 465),
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(FFmpegInstallation.TestRootVariable, previous);
        }
    }

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }
}
