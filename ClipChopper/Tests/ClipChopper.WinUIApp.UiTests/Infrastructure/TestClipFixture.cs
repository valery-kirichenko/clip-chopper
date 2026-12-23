using System.Diagnostics;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class TestClipFixture : IDisposable
{
    internal const int StartMs = 2000;
    internal const int EndMs = 7000;
    internal static readonly string FolderPrefix = AppConstants.ProductName + "UiTests-";

    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(20);

    private readonly string? _folder;
    private bool _disposed;

    internal static string FFmpegPath => Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFmpegExecutable);

    internal string CreatePortraitCopy(string folder)
    {
        var path = Path.Combine(folder, "portrait.mp4");
        var command = new ProcessStartInfo(FFmpegPath)
        {
            ArgumentList =
            {
                "-v", "error", "-display_rotation", "90", "-i", ClipPath, "-c", "copy", path,
            },
        };
        var result = MediaTool.Run(command, "portrait test video", UiTiming.Timeout);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(result.Error);
        }
        return path;
    }

    internal static string CreateClockVideo(string folder, int hours)
    {
        var path = Path.Combine(folder, "clock.mp4");
        var rate = hours == 1 ? "2" : "1/10";
        var source = FormattableString.Invariant($"color=size=160x90:rate={rate}:duration={hours * 3600}");
        var command = new ProcessStartInfo(FFmpegPath)
        {
            ArgumentList =
            {
                "-v", "error", "-f", "lavfi", "-i", source,
                "-c:v", "libx264", "-preset", "ultrafast", "-g", "1", path,
            },
        };
        var result = MediaTool.Run(command, "clock test video", UiTiming.Timeout);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(result.Error);
        }
        return path;
    }

    public TestClipFixture()
        : this(UiEnvironment.NoUiTestRuns ? null : FFmpegPath)
    {
    }

    internal TestClipFixture(bool twoAudioTracks)
        : this(twoAudioTracks, extension: ".mp4")
    {
    }

    internal TestClipFixture(bool twoAudioTracks, string extension)
        : this(FFmpegPath, twoAudioTracks, extension, cameraData: false)
    {
    }

    internal TestClipFixture(string? ffmpegPath)
        : this(ffmpegPath, twoAudioTracks: false, extension: ".mp4", cameraData: false)
    {
    }

    internal TestClipFixture(string ffmpegPath, string extension, string audioCodec)
        : this(ffmpegPath, twoAudioTracks: false, extension, audioCodec, cameraData: false)
    {
    }

    internal TestClipFixture(string? ffmpegPath, bool twoAudioTracks, string extension, bool cameraData)
        : this(ffmpegPath, twoAudioTracks, extension, audioCodec: "aac", cameraData)
    {
    }

    private TestClipFixture(string? ffmpegPath, bool twoAudioTracks, string extension, string audioCodec, bool cameraData)
    {
        if (ffmpegPath == null)
        {
            ClipPath = string.Empty;
            return;
        }

        _folder = Path.Combine(Path.GetTempPath(), FolderPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        ClipPath = Path.Combine(_folder, "test-clip" + extension);
        try
        {
            MakeClip(ffmpegPath, ClipPath, twoAudioTracks, audioCodec, cameraData);
        }
        catch
        {
            DeleteFolder();
            throw;
        }
    }

    public string ClipPath { get; }

    public string FileName => Path.GetFileName(ClipPath);

    public ClipChopperApp LaunchWithClip() => LaunchWithClip(new AppLaunchOptions());

    public ClipChopperApp LaunchWithClip(AppLaunchOptions options)
    {
        return ClipChopperApp.Launch(options with { OpenFile = ClipPath });
    }

    public ClipChopperApp OpenInApp() => OpenInApp(new AppLaunchOptions());

    public ClipChopperApp OpenInApp(AppLaunchOptions options)
    {
        var app = LaunchWithClip(options);
        try
        {
            if (options.ExposeRange)
            {
                app.Page.WaitUntilOpened(OpenTimeout);
            }
            else
            {
                app.Page.WaitUntilAudioTracksLoaded(OpenTimeout);
            }

            return app;
        }
        catch
        {
            app.Dispose();
            throw;
        }
    }

    internal ClipChopperApp OpenInAppWithSettings(string directory) =>
        OpenInAppWithSettings(directory, openClip: true);

    internal ClipChopperApp OpenInAppWithSettings(string directory, bool openClip) =>
        OpenInAppWithSettings(directory, openClip, new AppLaunchOptions());

    internal ClipChopperApp OpenInAppWithSettings(string directory, bool openClip, AppLaunchOptions options)
    {
        const string variable = AppConstants.SettingsTestRootVariable;
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, directory);
            options = options with { IsolatedSettingsDirectory = directory };
            return openClip ? OpenInApp(options) : ClipChopperApp.Launch(options);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    /// <summary>
    /// Copies the test clip to the same folder under another file name and returns the new path.
    /// </summary>
    public string CopyClipAs(string fileName)
    {
        var folder = _folder ?? throw new InvalidOperationException("The test clip folder is unavailable.");
        var path = Path.Combine(folder, fileName);
        File.Copy(ClipPath, path);
        return path;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DeleteFolder();
    }

    private void DeleteFolder()
    {
        if (_folder != null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static void MakeClip(string ffmpegPath, string path, bool twoAudioTracks, string audioCodec, bool cameraData)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath);
        string[] extraTrack = twoAudioTracks
            ? ["-f", "lavfi", "-i", "sine=frequency=880:duration=10"]
            : [];
        string[] extraAudioMap = twoAudioTracks ? ["-map", "2:a"] : [];
        string[] dataInput = [];
        string[] dataOptions = ["-shortest"];
        if (cameraData)
        {
            var payload = Path.ChangeExtension(path, ".bin");
            File.WriteAllText(payload, "Camera telemetry");
            dataInput = ["-f", "data", "-i", payload];
            // The single telemetry packet has no duration. With -shortest it ends the video immediately.
            dataOptions = ["-map", twoAudioTracks ? "3:d" : "2:d", "-c:d", "copy", "-tag:d", "gpmd", "-timecode", "01:00:00:00"];
        }
        string[] arguments =
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "lavfi", "-i", "testsrc2=size=640x360:rate=30:duration=10",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=10",
            .. extraTrack,
            .. dataInput,
            "-map", "0:v", "-map", "1:a",
            .. extraAudioMap,
            .. dataOptions,
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-g", "30",
            "-c:a", audioCodec, path,
        ];
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var result = MediaTool.Run(startInfo, "libx264 test clip", UiTiming.Timeout);
        if (result.ExitCode != 0 || !File.Exists(path))
        {
            throw new InvalidOperationException($"FFmpeg could not make the test clip (exit code {result.ExitCode}): {result.Error}");
        }
    }
}
