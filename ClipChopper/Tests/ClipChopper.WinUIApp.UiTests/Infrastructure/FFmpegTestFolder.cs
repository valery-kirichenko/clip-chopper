using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FFmpegTestFolder : IDisposable
{
    public const string SampleVersion = "12.3.4";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory(AppConstants.ProductName + "-FFmpeg-");
    private bool _disposed;

    public string ConfigPath => SettingsFile.GetPath(_root.FullName);

    public SettingsFile FileSettings => new(_root.FullName);

    public FFmpegSettings Settings => FileSettings.LoadAsUser().FFmpegSettings
        ?? throw new InvalidOperationException("The test configuration is invalid.");

    public string Bin => Path.Combine(_root.FullName, Settings.UserFolder);

    public void Configure(string relativeFolder, string testedVersion) =>
        Configure(relativeFolder, testedVersion, "https://example.org/releases/latest");

    public void Configure(string relativeFolder, string testedVersion, string downloadUrl)
    {
        var settings = new
        {
            UserFolder = relativeFolder,
            MachineFolder = @"Shared tools\bin",
            DownloadUrl = downloadUrl,
            TestedVersion = testedVersion,
        };
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(new { FFmpegSettings = settings }));
    }

    public void Install()
    {
        var bin = Directory.CreateDirectory(Bin);
        foreach (var file in Directory.EnumerateFiles(TestPaths.FFmpegDirectory))
        {
            if (Path.GetExtension(file) is ".exe" or ".dll")
            {
                File.Copy(file, Path.Combine(bin.FullName, Path.GetFileName(file)), overwrite: true);
            }
        }
    }

    public string SelectExternalBuild()
    {
        var selected = Path.Combine(_root.FullName, "External build");
        Directory.Move(Bin, selected);
        if (!FileSettings.TrySaveFFmpegFolder(selected))
        {
            throw new InvalidOperationException("Could not save the test folder.");
        }

        return selected;
    }

    /// <summary>
    /// Renames one import so that the build passes the file checks but cannot load.
    /// </summary>
    public void BreakNativeLoad()
    {
        var library = Directory.GetFiles(Bin, "swresample-*.dll").Single();
        var dependency = Path.GetFileName(Directory.GetFiles(Bin, "avutil-*.dll").Single());
        var image = File.ReadAllBytes(library);
        var import = image.AsSpan().IndexOf(Encoding.ASCII.GetBytes(dependency));
        if (import < 0)
        {
            throw new InvalidOperationException($"{library} does not import {dependency}.");
        }

        image[import] = (byte)'_';
        File.WriteAllBytes(library, image);
    }

    public ClipChopperApp LaunchSetup(TestClipFixture clip)
    {
        const string variable = AppConstants.FFmpegTestRootVariable;
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, _root.FullName);
            return clip.LaunchWithClip(new AppLaunchOptions
            {
                IsolatedSettingsDirectory = _root.FullName,
                Theme = LaunchTheme.Light,
                // The setup window sizes itself on Loaded, which can run after UI Automation attaches.
                WindowSize = null,
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        // The last FFmpeg child can still hold its DLLs after the editor exits.
        var elapsed = Stopwatch.StartNew();
        while (Directory.Exists(_root.FullName))
        {
            try
            {
                _root.Delete(recursive: true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException && elapsed.Elapsed < UiTiming.Timeout)
            {
                Thread.Sleep(UiTiming.PollInterval);
            }
        }
    }
}
