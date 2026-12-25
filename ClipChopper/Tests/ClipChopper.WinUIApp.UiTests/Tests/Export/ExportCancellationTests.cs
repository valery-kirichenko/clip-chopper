using System.Diagnostics;
using System.Globalization;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class ExportCancellationTests
{
    private const int ClipSeconds = 10;
    private const int Copies = 6;

    public ExportCancellationTests()
    {
    }

    [Theory]
    [InlineData(ExportStage.Trimming, true, true)]
    [InlineData(ExportStage.Encoding, false, true)]
    [InlineData(ExportStage.Encoding, false, false)]
    [InlineData(ExportStage.Encoding, true, false)]
    public async Task CancelKeepsOnlyPublishedFilesAndTheirHistory(ExportStage stage, bool separateFile, bool atEnd)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var path = atEnd ? clip.ClipPath : RepeatForEncoding(clip.ClipPath);
        var source = VideoFile.FromFile(new FileInfo(path));
        Assert.NotNull(source);
        var original = File.ReadAllBytes(path);
        using var folder = new TestSettingsFolder();
        var destination = Path.Combine(folder.Path, "chosen.mp4");
        const string previousFile = "Earlier video";
        File.WriteAllText(destination, previousFile);
        using var user = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings with
        {
            HistoryDirectory = user.Path,
            Video = new VideoSettings(true, VideoEncoder.X264)
            {
                Preset = atEnd ? "ultrafast" : "slow",
                Height = atEnd ? 144 : 1080,
                BitrateKbps = 2500,
            },
            Share = new ShareSettings(separateFile),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(folder.Path);
        var export = new ClipExport(source, settings, false, encoders, log);
        using var stop = new CancellationTokenSource();
        var progress = new CancelOnProgress(stage, atEnd, stop);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        ExportResult result;
        try
        {
            var duration = TimeSpan.FromSeconds(atEnd ? ClipSeconds : ClipSeconds * Copies);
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
        Assert.Equal(original, File.ReadAllBytes(path));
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
        Assert.Equal(atEnd, progress.ReachedEnd);
    }

    private static string RepeatForEncoding(string source)
    {
        // A short encode can reach 100% before FFmpeg handles the cancellation request.
        var path = Path.ChangeExtension(source, "long.mp4");
        var command = new ProcessStartInfo(TestClipFixture.FFmpegPath)
        {
            ArgumentList =
            {
                "-v", "error", "-stream_loop", (Copies - 1).ToString(CultureInfo.InvariantCulture),
                "-i", source, "-c", "copy", path,
            },
        };
        var result = MediaTool.Run(command, "repeat the cancellation clip", UiTiming.Timeout);
        Assert.True(result.ExitCode == 0, result.Error);
        return path;
    }
}
