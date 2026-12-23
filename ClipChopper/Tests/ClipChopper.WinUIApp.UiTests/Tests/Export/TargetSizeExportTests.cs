using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class TargetSizeExportTests
{
    private const decimal SmallLimit = 0.002m;
    private static readonly EncodingRange Marks = new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(10));

    public TargetSizeExportTests()
    {
    }

    [Fact]
    public async Task FirstFitKeepsMarksCropFrameRateAndOnlyTheChosenAudio()
    {
        using var save = new TargetSizeSave();
        var crop = new CropRegion(480, 240, 16, 16, false);
        var audio = new AudioSelection(AudioMode.Selected, [2]);

        var result = await save.SaveAsync(5m, Marks, audio, crop, separateFile: false);

        Assert.Null(result.Error);
        Assert.NotNull(result.TargetSize);
        Assert.False(result.TargetSize.ExceedsLimit);
        Assert.Equal([1], save.Attempts);
        Assert.Null(result.TrimPath);
        Assert.NotNull(result.SharePath);
        Assert.Equal(result.SharePath, Assert.Single(Directory.GetFiles(save.Folder)));
        Assert.False(File.Exists(SavedOutput.HistoryPath(save.History)));
        using var media = ClipProbe.Probe(result.SharePath);
        var streams = media.RootElement.GetProperty("streams");
        Assert.Equal(2, streams.GetArrayLength());
        var video = streams[0];
        Assert.Equal(crop.Width, video.GetProperty("width").GetInt32());
        Assert.Equal(crop.Height, video.GetProperty("height").GetInt32());
        Assert.Equal("30/1", video.GetProperty("avg_frame_rate").GetString());
        ClipProbe.AssertMarkedDuration(video, 50);
        ClipProbe.AssertAudioTones(result.SharePath, 0, 880);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OvershootPublishesOneMainFileAndOneTrim(bool history)
    {
        using var save = new TargetSizeSave { RecordHistory = history };

        var result = await save.SaveShortClipAsync(SmallLimit);

        Assert.Null(result.Error);
        Assert.Equal([1, 2, 3], save.Attempts);
        Assert.All(save.Passes, pass =>
        {
            Assert.Equal(Path.GetFileName(result.SharePath), pass.FileName);
            Assert.Equal(Path.GetFileName(result.TrimPath), pass.SavedTrim);
        });
        Assert.NotNull(result.TargetSize);
        Assert.True(result.TargetSize.ExceedsLimit);
        Assert.Equal(2000, result.TargetSize.LimitBytes);
        Assert.NotNull(result.SharePath);
        Assert.Equal(new FileInfo(result.SharePath).Length, result.TargetSize.ActualBytes);
        Assert.True(result.TargetSize.ActualBytes < save.FirstBytes);
        Assert.NotNull(result.TrimPath);
        Assert.Equal(2, Directory.GetFiles(save.Folder).Length);
        if (history)
        {
            var entries = SavedOutput.Read(save.History);
            Assert.Equal(2, entries.Length);
            Assert.Equal(result.TrimPath, Assert.Single(entries, entry => entry.Kind == "trim").Output);
            Assert.Equal(result.SharePath, Assert.Single(entries, entry => entry.Kind == "share").Output);
        }
        else
        {
            Assert.False(File.Exists(SavedOutput.HistoryPath(save.History)));
        }
        using var main = ClipProbe.Probe(result.SharePath);
        var video = Assert.Single(main.RootElement.GetProperty("streams").EnumerateArray());
        Assert.Equal("video", video.GetProperty("codec_type").GetString());
        using var trim = ClipProbe.Probe(result.TrimPath);
        Assert.Equal(3, trim.RootElement.GetProperty("streams").GetArrayLength());
    }

    [Fact]
    public async Task RetryProtectsTheRetainedFileFromTruncation()
    {
        using var save = new TargetSizeSave { TryTruncateOnRetry = true };

        var result = await save.SaveShortClipAsync(SmallLimit);

        Assert.True(save.WriteBlocked);
        Assert.Null(result.Error);
        Assert.NotNull(result.SharePath);
        Assert.NotNull(result.TargetSize);
        Assert.Equal(result.TargetSize.ActualBytes, new FileInfo(result.SharePath).Length);
    }

    [Fact]
    public async Task MixUsesOneOutputTrackForBothSelectedTones()
    {
        using var save = new TargetSizeSave();
        var mix = AudioSelection.ForProfile(AudioMode.Mix);

        var result = await save.SaveAsync(5m, Marks, mix, crop: null, separateFile: false);

        Assert.Null(result.Error);
        Assert.NotNull(result.SharePath);
        using var media = ClipProbe.Probe(result.SharePath);
        Assert.Equal(2, media.RootElement.GetProperty("streams").GetArrayLength());
        ClipProbe.AssertAudioTones(result.SharePath, 0, 440, 880);
    }

    [Fact]
    public async Task RejectsAnInfeasibleMixBeforeWritingTheTrim()
    {
        using var save = new TargetSizeSave { RecordHistory = true };
        var mix = AudioSelection.ForProfile(AudioMode.Mix);

        var result = await save.SaveAsync(SmallLimit, Marks, mix, crop: null, separateFile: true);

        Assert.Contains($"{0.082271m} MB", result.Error);
        Assert.Empty(save.Attempts);
        Assert.Empty(Directory.GetFiles(save.Folder));
        Assert.False(File.Exists(SavedOutput.HistoryPath(save.History)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task InterruptionKeepsOnlyTheFinishedTrim(int attempt, bool cancel)
    {
        using var stop = new CancellationTokenSource();
        using var save = new TargetSizeSave
        {
            RecordHistory = true,
            RemoveSourceAt = cancel ? null : attempt,
            CancelOnRetry = cancel ? stop : null,
        };

        var result = await save.SaveShortClipAsync(SmallLimit, stop.Token);

        Assert.Equal(Enumerable.Range(1, attempt), save.Attempts);
        Assert.Equal(cancel, result.Cancelled);
        Assert.Equal(cancel, result.Error == null);
        Assert.Null(result.SharePath);
        Assert.Null(result.TargetSize);
        Assert.NotNull(result.TrimPath);
        Assert.Equal(result.TrimPath, Assert.Single(Directory.GetFiles(save.Folder)));
        Assert.Equal(result.TrimPath, Assert.Single(SavedOutput.Read(save.History)).Output);
        using var trim = ClipProbe.Probe(result.TrimPath);
        Assert.NotEmpty(trim.RootElement.GetProperty("streams").EnumerateArray());
    }

    [Fact]
    public async Task CancellationPreservesAReplacementAtTheFirstAttemptPath()
    {
        using var stop = new CancellationTokenSource();
        using var save = new TargetSizeSave { RecordHistory = true, ReplaceOnRetry = true, CancelOnRetry = stop };

        var result = await save.SaveShortClipAsync(SmallLimit, stop.Token);

        Assert.True(result.Cancelled, result.Error);
        Assert.NotNull(save.Replacement);
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(save.Replacement));
        Assert.Equal(2, Directory.GetFiles(save.Folder).Length);
        Assert.Equal(result.TrimPath, Assert.Single(SavedOutput.Read(save.History)).Output);
    }
}
