using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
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
                export.SaveAsync(range, streams, null, picked, progress)
            );
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }
}
