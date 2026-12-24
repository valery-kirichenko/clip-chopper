using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using FFMpegCore;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class TargetSizeSave : IDisposable, IProgress<ExportProgress>
{
    private readonly TestClipFixture _clip = new(twoAudioTracks: true);
    private readonly TestSettingsFolder _output = new();
    private readonly TestSettingsFolder _history = new();

    internal string Folder => _output.Path;
    internal string TrimPath => Path.Combine(Folder, "trim.mp4");
    private string FinishedAttempt => Directory.GetFiles(Folder).Single(path => path != TrimPath && new FileInfo(path).Length > 0);
    internal string History => _history.Path;
    private string Source => _clip.ClipPath;
    internal List<ExportProgress> Passes { get; } = [];
    internal IEnumerable<int> Attempts => Passes.Select(pass => pass.Attempt);
    internal bool RecordHistory { get; init; }
    internal int? RemoveSourceAt { get; init; }
    internal CancellationTokenSource? CancelOnRetry { get; init; }
    internal bool ReplaceOnRetry { get; init; }
    internal bool TryTruncateOnRetry { get; init; }
    internal long FirstBytes { get; private set; }
    internal string? Replacement { get; private set; }
    internal bool WriteBlocked { get; private set; }

    public void Report(ExportProgress value)
    {
        if (value is not { Stage: ExportStage.Encoding, Percent: null })
        {
            return;
        }

        Passes.Add(value);
        if (value.Attempt == RemoveSourceAt)
        {
            File.Delete(Source);
        }
        if (value.Attempt != 2)
        {
            return;
        }

        var path = FinishedAttempt;
        FirstBytes = new FileInfo(path).Length;
        if (ReplaceOnRetry)
        {
            File.Delete(path);
            File.WriteAllText(path, CompetingSave.Contents);
            Replacement = path;
        }
        if (TryTruncateOnRetry)
        {
            try
            {
                using var writer = File.Open(path, FileMode.Truncate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (IOException)
            {
                WriteBlocked = File.Exists(path) && new FileInfo(path).Length > 0;
            }
        }
        CancelOnRetry?.Cancel();
    }

    internal Task<ExportResult> SaveShortClipAsync(decimal megabytes, CancellationToken cancellationToken = default)
    {
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromMilliseconds(33), TimeSpan.FromSeconds(10));
        return SaveAsync(
            megabytes,
            range,
            AudioSelection.ForProfile(AudioMode.Selected),
            crop: null,
            separateFile: true,
            cancellationToken
        );
    }

    internal async Task<ExportResult> SaveAsync(
        decimal megabytes,
        EncodingRange range,
        AudioSelection audio,
        CropRegion? crop,
        bool separateFile,
        CancellationToken cancellationToken = default
    )
    {
        var file = new SettingsFile(null);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings with
        {
            Video = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast", Height = 180, FrameRate = 15 },
            Audio = audio,
            Share = new ShareSettings(separateFile),
            ShareExtension = VideoExtension.Mp4,
            TargetMegabytes = megabytes,
            OutputFolder = SaveFolder.FromPath(Folder),
            HistoryDirectory = RecordHistory ? History : null,
        };
        var source = VideoFile.FromFile(new FileInfo(Source)) ?? throw new InvalidOperationException("Missing test video.");
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [VideoEncoder.X264.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, crop != null, encoders, log);
        var streams = new ClipStreams([0], [1, 2], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var picked = separateFile ? new PickedFile(TrimPath) : null;
            var save = export.SaveAsync(range, streams, crop, picked, this, cancellationToken);
            return await RunSafety.WaitForSaveAsync(save);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    public void Dispose()
    {
        _history.Dispose();
        _output.Dispose();
        _clip.Dispose();
    }
}
