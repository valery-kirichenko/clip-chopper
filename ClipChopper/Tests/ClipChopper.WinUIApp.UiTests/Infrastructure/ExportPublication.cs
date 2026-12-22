using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using FFMpegCore;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal static class ExportPublication
{
    public static Task<ExportResult> TrimAsync(string folder, PickedFile? picked, IProgress<ExportProgress>? progress)
    {
        var settings = Defaults();
        var trim = settings with
        {
            OutputFolder = SaveFolder.FromPath(folder),
            Video = settings.Video with { Reencode = false },
            Naming = settings.Naming with { TrimTemplate = "Trimmed part.1", Suffix = DuplicateSuffix.Parentheses },
        };
        return SaveAsync(trim, picked, progress);
    }

    public static Task<ExportResult> SaveWithUnknownBitrateAsync(PickedFile picked, IProgress<ExportProgress> progress)
    {
        var settings = Defaults() with
        {
            Video = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast", BitrateKbps = null },
            Share = new ShareSettings(SeparateFile: true),
        };
        return SaveAsync(settings, picked, progress);
    }

    private static AdvancedSaveSettings Defaults()
    {
        var file = new SettingsFile(null);
        return new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
    }

    private static async Task<ExportResult> SaveAsync(AdvancedSaveSettings settings, PickedFile? picked, IProgress<ExportProgress>? progress)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: settings.Video.Reencode ? ".mkv" : ".mp4");
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath)) ?? throw new InvalidOperationException("Missing test video.");
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, settings.Video.Reencode ? [settings.Video.Encoder.Name] : []);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.FromMilliseconds(StartMs), TimeSpan.FromMilliseconds(EndMs), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            return await RunSafety.WaitForSaveAsync(
                export.SaveAsync(range, streams, null, picked, progress, CancellationToken.None)
            );
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }
}

internal sealed class CompetingSave(string path) : IProgress<ExportProgress>
{
    public const string Contents = "Concurrent clip";
    private bool _written;

    public void Report(ExportProgress value)
    {
        if (_written || value.Stage != ExportStage.Trimming)
        {
            return;
        }
        _written = true;
        if (File.Exists(path))
        {
            File.Move(path, path + ".bak");
        }
        File.WriteAllText(path, Contents);
    }
}

internal sealed class InterruptShareCopy(string folder, bool lockCopy) : IProgress<ExportProgress>, IDisposable
{
    private FileStream? _lock;

    public bool Interrupted { get; private set; }

    public void Report(ExportProgress value)
    {
        if (Interrupted || value.Stage != ExportStage.Encoding)
        {
            return;
        }

        var copy = Directory.EnumerateFiles(folder, "*.mp4").Single();
        if (lockCopy)
        {
            _lock = File.OpenRead(copy);
        }
        else
        {
            File.Delete(copy);
        }
        Interrupted = true;
    }

    public void Dispose() => _lock?.Dispose();
}
