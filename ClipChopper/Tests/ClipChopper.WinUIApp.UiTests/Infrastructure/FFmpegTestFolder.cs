using System.Drawing;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FFmpegTestFolder : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("ClipChopper-FFmpeg-");

    public string ConfigPath => Path.Combine(_root.FullName, FFmpegSettings.FileName);

    public FFmpegSettings Settings => FFmpegSettings.Load(_root.FullName)
        ?? throw new InvalidOperationException("The test configuration is invalid.");

    public string Bin => Path.Combine(_root.FullName, Settings.UserFolder);

    public FFmpegTestFolder()
    {
        try
        {
            var source = Path.Combine(Path.GetDirectoryName(TestPaths.AppExePath)!, FFmpegSettings.FileName);
            File.Copy(source, ConfigPath);
        }
        catch
        {
            _root.Delete(recursive: true);
            throw;
        }
    }

    public void Configure(string relativeFolder, string testedVersion, string downloadUrl = "https://example.org/releases/latest")
    {
        var settings = new
        {
            UserFolder = relativeFolder,
            MachineFolder = @"Shared tools\bin",
            DownloadUrl = downloadUrl,
            TestedVersion = testedVersion,
        };
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(settings));
    }

    public void Install()
    {
        var bin = Directory.CreateDirectory(Bin);
        var source = Path.Combine(Path.GetDirectoryName(TestPaths.AppExePath)!, "FFmpeg");
        foreach (var file in Directory.EnumerateFiles(source))
        {
            if (Path.GetExtension(file) is ".exe" or ".dll")
            {
                File.Copy(file, Path.Combine(bin.FullName, Path.GetFileName(file)), overwrite: true);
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
                LogicalWindowSize = new Size(560, 530),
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
