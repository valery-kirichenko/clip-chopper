using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class ExportCancellationTests
{
    public ExportCancellationTests()
    {
    }

    [Theory]
    [InlineData(ExportStage.Trimming, true)]
    [InlineData(ExportStage.Encoding, false)]
    [InlineData(ExportStage.Encoding, true)]
    public async Task CancelKeepsOnlyPublishedFilesAndTheirHistory(ExportStage stage, bool separateFile)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        var original = File.ReadAllBytes(clip.ClipPath);
        using var folder = new TestSettingsFolder();
        var destination = Path.Combine(folder.Path, "chosen.mp4");
        const string previousFile = "Earlier video";
        File.WriteAllText(destination, previousFile);
        using var user = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings with
        {
            HistoryDirectory = user.Path,
            Video = new VideoSettings(true, "libx264") { Preset = "slow", Height = 1080, BitrateKbps = 2500 },
            Share = new ShareSettings(separateFile, UseTrimmedFile: false),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(folder.Path);
        var export = new ClipExport(source, settings, false, encoders, log);
        using var stop = new CancellationTokenSource();
        var progress = new CancelOnProgress(stage, stop);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        ExportResult result;
        try
        {
            var duration = TimeSpan.FromSeconds(10);
            var save = export.SaveAsync(
                new EncodingRange(TimeSpan.Zero, duration, duration),
                new ClipStreams([0], [1], [], []),
                crop: null,
                pickedFile: new PickedFile(destination),
                progress: progress,
                cancellationToken: stop.Token
            );
            result = await RunSafety.WaitForSaveAsync(save);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        Assert.True(result.Cancelled, result.Error);
        var records = File.ReadAllLines(Path.Combine(folder.Path, "logs", "operations.log"));
        var operation = stage == ExportStage.Encoding ? "ShareCopy" : "Trim";
        var cancelled = Assert.Single(records, line => line.Contains($"{operation} cancelled save="));
        Assert.DoesNotContain(records, line => line.Contains("failed") || line.Contains($"{operation} succeeded"));
        if (stage == ExportStage.Encoding && separateFile)
        {
            var save = cancelled.Split("save=")[1];
            Assert.Contains(records, line => line.EndsWith($"Trim succeeded save={save}"));
        }
        Assert.Null(result.Error);
        Assert.Null(result.SharePath);
        if (stage == ExportStage.Encoding)
        {
            // A token checked only at publication lets FFmpeg report a successful finish.
            Assert.False(progress.ReachedEnd);
        }
        Assert.Equal(original, File.ReadAllBytes(clip.ClipPath));
        if (stage == ExportStage.Encoding && separateFile)
        {
            Assert.Equal(destination, result.TrimPath);
            var entry = Assert.Single(SavedOutput.Read(user.Path));
            Assert.Equal("trim", entry.Kind);
            Assert.Equal(destination, entry.Output);
            using var trim = ClipProbe.Probe(destination);
            Assert.NotEmpty(trim.RootElement.GetProperty("streams").EnumerateArray());
            Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Path)));
        }
        else
        {
            Assert.Null(result.TrimPath);
            Assert.False(File.Exists(SavedOutput.HistoryPath(user.Path)));
            Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Path)));
            Assert.Equal(previousFile, File.ReadAllText(destination));
        }
    }

    private sealed class CancelOnProgress(ExportStage stage, CancellationTokenSource stop) : IProgress<ExportProgress>
    {
        public bool ReachedEnd { get; private set; }

        public void Report(ExportProgress value)
        {
            if (value.Stage != stage || value.Percent is not double percent)
            {
                return;
            }

            ReachedEnd |= percent >= 100;
            // A short stream copy can finish before the first progress update.
            if (stage == ExportStage.Encoding || ReachedEnd)
            {
                stop.Cancel();
            }
        }
    }
}
