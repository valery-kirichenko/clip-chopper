using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class ExportPlanningTests : IDisposable
{
    private const int Height = 180;
    private readonly FFOptions _previous = GlobalFFOptions.Current;
    private readonly TestClipFixture _clip = new(twoAudioTracks: true);
    private readonly OperationLog _log = new(settingsDirectory: null);
    private readonly EncoderCheck _encoders = new(TestPaths.FFmpegDirectory, [VideoEncoder.X264.Name]);
    private readonly EncodingRange _range = new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(10));
    private readonly int[] _selected = [2];
    private readonly int[] _tracks = [1, 2];
    private readonly AdvancedSaveSettings _settings;
    private readonly ClipStreams _streams;
    private readonly VideoFile _source;
    private readonly ClipExport _export;

    public ExportPlanningTests()
    {
        var file = new SettingsFile(null);
        var defaults = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        _settings = defaults with
        {
            Share = new ShareSettings(SeparateFile: true),
            Video = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast", Height = Height, BitrateKbps = 1000 },
            Audio = new AudioSelection(AudioMode.Selected, _selected),
            HistoryDirectory = Path.GetDirectoryName(_clip.ClipPath),
        };
        var source = VideoFile.FromFile(new FileInfo(_clip.ClipPath));
        Assert.NotNull(source);
        _source = source;
        _streams = new ClipStreams([0], _tracks, [], []);
        _export = new ClipExport(_source, _settings, false, _encoders, _log);
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
    }

    [Theory]
    [InlineData(AudioMode.Selected)]
    [InlineData(AudioMode.Mix)]
    public async Task MissingAudioTrackCannotProduceALiveEstimate(AudioMode mode)
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        var recording = await _source.ReadOutputsAsync();
        var settings = _settings with { Audio = new AudioSelection(mode, [1, 99]) };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, null));
        Assert.Null(recording.EstimateMainFile(settings, _range));
    }

    [Fact]
    public async Task TargetSizeRequiresAPresetForTheSelectedEncoder()
    {
        var settings = _settings with
        {
            TargetMegabytes = 0.25m,
            Video = _settings.Video with { Preset = "p7" },
        };
        var recording = await _source.ReadOutputsAsync();

        Assert.Null(recording.EstimateMainFile(settings, _range));
        Assert.NotNull(recording.PreviewTargetSize(settings, _range).Error);
    }

    [Fact]
    public async Task SizeLimitUsesOneMixedAudioRateAndLeavesTheTrimAlone()
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        var settings = _settings with
        {
            TargetMegabytes = 0.25m,
            Audio = AudioSelection.ForProfile(AudioMode.Mix),
            Video = _settings.Video.WithValues("901", "15", "1000"),
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);
        var recording = await _source.ReadOutputsAsync();

        var preview = await export.PreviewAsync(_range, _streams, null);

        // Two seconds at 980 kbit/s after the MP4 margin, including one 128 kbit/s mix.
        Assert.Equal(852, preview.Video.BitrateKbps);
        Assert.Null(preview.Video.Height);
        Assert.Null(preview.Video.FrameRate);
        Assert.Equal(245_000, preview.ShareBytes);
        Assert.Equal(preview.ShareBytes, recording.EstimateMainFile(settings, _range)?.Bytes);
        var commands = preview.Commands.Split(Environment.NewLine);
        Assert.Equal(2, commands.Length);
        Assert.Contains("-c:v copy", commands[0]);
        Assert.Contains("-b:v 852k", commands[1]);
        Assert.Contains("-b:a 128000", commands[1]);
        Assert.DoesNotContain("scale=", commands[1]);
        Assert.DoesNotContain("fps=", commands[1]);
        Assert.Equal(1000, settings.Video.BitrateKbps);
        Assert.Equal(_clip.ClipPath, Assert.Single(Directory.GetFiles(settings.HistoryDirectory!)));
    }

    [Fact]
    public async Task FirstSizeAttemptProtectsTheFileShownInPreview()
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        using var folder = new TestSettingsFolder();
        var settings = _settings with
        {
            Share = new ShareSettings(false),
            OutputFolder = SaveFolder.FromPath(folder.Path),
            TargetMegabytes = 1m,
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);
        var writer = new ReplacePendingCopy(folder.Path, ExportStage.Encoding);
        var preview = await export.PreviewAsync(_range, _streams, null);

        var save = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, writer));

        Assert.NotNull(save.Error);
        Assert.NotNull(writer.Replacement);
        Assert.Contains(writer.Replacement, preview.Commands);
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(writer.Replacement));
    }

    [Fact]
    public async Task PreviewAndSaveRejectTheSameUnreachableSizeBeforeWriting()
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        var settings = _settings with { TargetMegabytes = 0.001m, Audio = AudioSelection.ForProfile(AudioMode.Mix) };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => export.PreviewAsync(_range, _streams, null));
        var result = await export.SaveAsync(_range, _streams, null, null, null);

        Assert.Contains($"{0.032909m} MB", failure.Message);
        Assert.Equal(failure.Message, result.Error);
        Assert.Equal(_clip.ClipPath, Assert.Single(Directory.GetFiles(settings.HistoryDirectory!)));
    }

    [Fact]
    public async Task MainEstimateCountsOnlyOutputTracksAndMatchesPreview()
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        var recording = await _source.ReadOutputsAsync();
        var silent = _settings with { Audio = new AudioSelection(AudioMode.Mix, []) };
        var mixed = _settings with { Audio = AudioSelection.ForProfile(AudioMode.Mix) };
        var copied = _settings with { Audio = AudioSelection.ForProfile(AudioMode.Copy) };

        // Two seconds at 1000 kbit/s. A mix of the two mono inputs adds one 69 kbit/s AAC track.
        Assert.Equal(250_000, recording.EstimateMainFile(silent, _range)?.Bytes);
        var estimate = recording.EstimateMainFile(mixed, _range);
        Assert.NotNull(estimate);
        Assert.Equal(267_250, estimate.Bytes);
        Assert.Null(estimate.Warning);
        Assert.Equal(estimate, recording.EstimateMainFile(
            mixed with { Audio = new AudioSelection(AudioMode.Mix, _tracks) }, _range));

        var single = recording.EstimateMainFile(_settings, _range);
        var both = recording.EstimateMainFile(copied, _range);
        Assert.NotNull(single);
        Assert.NotNull(both);
        Assert.InRange(single.Bytes, 250_001, both.Bytes - 1);
        var export = new ClipExport(_source, mixed, false, _encoders, _log);
        var preview = await export.PreviewAsync(_range, _streams, null);
        Assert.Equal(estimate.Bytes, preview.ShareBytes);
        Assert.Contains("amix=inputs=2", preview.Commands);
        Assert.NotNull(_source.File.DirectoryName);
        Assert.Equal(_clip.ClipPath, Assert.Single(Directory.GetFiles(_source.File.DirectoryName)));
    }

    [Fact]
    public async Task SingleMainFileUsesItsOwnNameAndTheSelectedContainer()
    {
        var settings = _settings with
        {
            Share = new ShareSettings(SeparateFile: false),
            ShareExtension = VideoExtension.Mkv,
            TrimName = new OutputName("Trim", false),
            ShareName = new OutputName("Highlights", false),
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        var preview = await export.PreviewAsync(_range, _streams, null);

        Assert.Null(preview.TrimPath);
        Assert.Equal("Highlights.mkv", export.SuggestedName);
        Assert.Equal(export.SuggestedName, Path.GetFileName(preview.SharePath));
        Assert.False(preview.UsedCreationTime);
    }

    [Fact]
    public async Task SaveRechecksEditedNamesAndRecordsOnlyThePublishedPaths()
    {
        await RunSafety.WaitForEncodersAsync(_encoders);
        var settings = _settings with
        {
            OutputExtension = VideoExtension.Mp4,
            TrimName = new OutputName("Round", false),
            ShareName = new OutputName("round", false),
            Naming = _settings.Naming with { Suffix = DuplicateSuffix.Underscore },
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);
        var preview = await export.PreviewAsync(_range, _streams, null);
        Assert.Equal("Round.mp4", export.SuggestedName);
        Assert.NotNull(preview.TrimPath);
        Assert.Equal(export.SuggestedName, Path.GetFileName(preview.TrimPath));
        Assert.Equal("round_1.mp4", Path.GetFileName(preview.SharePath));
        File.WriteAllText(preview.TrimPath, CompetingSave.Contents);

        var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, progress: null));

        Assert.Null(saved.Error);
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(preview.TrimPath));
        Assert.Equal("Round_1.mp4", Path.GetFileName(saved.TrimPath));
        Assert.Equal("round_2.mp4", Path.GetFileName(saved.SharePath));
        Assert.NotNull(settings.HistoryDirectory);
        var entries = SavedOutput.Read(settings.HistoryDirectory);
        Assert.Equal(2, entries.Length);
        Assert.Equal(saved.TrimPath, Assert.Single(entries, item => item.Kind == "trim").Output);
        Assert.Equal(saved.SharePath, Assert.Single(entries, item => item.Kind == "share").Output);
    }

    [Fact]
    public async Task PreviewRejectsASelectionThatChangesDuringTheProbe()
    {
        // Arrange.
        await RunSafety.WaitForEncodersAsync(_encoders);

        // Act.
        var pending = _export.PreviewAsync(_range, _streams, null);
        _selected[0] = 1;

        // Assert.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => pending);
        Assert.Contains("selection changed", error.Message);
        Assert.NotNull(_settings.HistoryDirectory);
        Assert.Equal(_clip.ClipPath, Assert.Single(Directory.GetFiles(_settings.HistoryDirectory)));
    }

    [Fact]
    public async Task SaveKeepsThePreviewedVideoAndBothTrackSelectionsDuringTheProbe()
    {
        // Arrange.
        await RunSafety.WaitForEncodersAsync(_encoders);
        var preview = await _export.PreviewAsync(_range, _streams, null);
        Assert.Contains($"scale=-2:{Height}", preview.Commands);
        Assert.NotNull(preview.Audio.StreamIndices);
        Assert.Equal(2, Assert.Single(preview.Audio.StreamIndices));

        // Act.
        var pending = _export.SaveAsync(_range, _streams, null, null, progress: null);
        _settings.Video.Height = 360;
        _selected[0] = 1;
        _tracks[1] = 1;
        var saved = await RunSafety.WaitForSaveAsync(pending);

        // Assert.
        Assert.Null(saved.Error);
        Assert.NotNull(saved.TrimPath);
        Assert.NotNull(saved.SharePath);
        Assert.Equal(preview.TrimPath, saved.TrimPath);
        Assert.Equal(preview.SharePath, saved.SharePath);
        ClipProbe.AssertAudioTones(saved.TrimPath, 1, 880);
        ClipProbe.AssertAudioTones(saved.SharePath, 0, 880);
        using var output = ClipProbe.Probe(saved.SharePath);
        Assert.Equal(Height, output.RootElement.GetProperty("streams")[0].GetProperty("height").GetInt32());
        Assert.Equal(Height, preview.Video.Height);
        Assert.Equal(2, Assert.Single(preview.Audio.StreamIndices));
    }

    [Fact]
    public async Task ExtraTrimKeepsBothSourceTracksWhenTheEditorListsOnlyTheSelectedTrack()
    {
        // Arrange.
        const int offsetMs = 500;
        const int startMs = TestClipFixture.StartMs + offsetMs;
        var range = new EncodingRange(
            TimeSpan.FromMilliseconds(startMs),
            TimeSpan.FromMilliseconds(TestClipFixture.EndMs),
            _range.Duration
        );
        var streams = _streams with { Audio = _selected };
        var settings = _settings with
        {
            Naming = _settings.Naming with { TrimTemplate = "<FILENAME>", ShareTemplate = "<FILENAME>" },
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        // Act.
        var preview = await export.PreviewAsync(range, streams, null);
        var saved = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(range, streams, null, null, progress: null)
        );

        // Assert.
        Assert.Null(saved.Error);
        Assert.NotNull(saved.TrimPath);
        Assert.NotNull(saved.SharePath);
        Assert.Equal(preview.TrimPath, saved.TrimPath);
        Assert.Equal(preview.SharePath, saved.SharePath);
        var stem = Path.GetFileNameWithoutExtension(_clip.ClipPath);
        Assert.Equal($"{stem} (1).mp4", Path.GetFileName(saved.TrimPath));
        Assert.Equal($"{stem} (2).mp4", Path.GetFileName(saved.SharePath));
        Assert.Contains("keyframe", preview.Warning);
        Assert.Equal([1, 2], preview.TrimAudioTracks);
        Assert.Equal([2], preview.ShareAudioTracks);
        var commands = preview.Commands.Split(Environment.NewLine);
        Assert.Equal(2, commands.Length);
        Assert.Contains("-map 0:1", commands[0]);
        Assert.Contains("-map 0:2", commands[0]);
        Assert.DoesNotContain("-map 0:1", commands[1]);
        Assert.Contains("-map 0:2", commands[1]);
        ClipProbe.AssertAudioTones(saved.TrimPath, 0, 440);
        ClipProbe.AssertAudioTones(saved.TrimPath, 1, 880);
        ClipProbe.AssertAudioTones(saved.SharePath, 0, 880);
        // The copied keyframe precedes the MP4 edit list start. A seek to zero skips it.
        var keyframe = ClipProbe.FirstVideoPacketHash(_clip.ClipPath, startMs);
        Assert.Equal(keyframe, ClipProbe.FirstVideoPacketHash(saved.TrimPath, -offsetMs));
        using var main = ClipProbe.Probe(saved.SharePath);
        var tracks = main.RootElement.GetProperty("streams");
        Assert.Equal(2, tracks.GetArrayLength());
        ClipProbe.AssertMarkedDuration(tracks[0], MainWindowPage.FrameToleranceMs, startMs);
    }

    [Fact]
    public async Task TrimAloneKeepsTheEditorTracksAndIgnoresTheShareProfile()
    {
        // Arrange.
        var settings = _settings with { Video = _settings.Video with { Reencode = false } };
        var export = new ClipExport(_source, settings, false, _encoders, _log);
        var streams = _streams with { Audio = [1] };

        // Act.
        var preview = await export.PreviewAsync(_range, streams, null);
        var saved = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, streams, null, null, progress: null)
        );

        // Assert.
        Assert.Null(saved.Error);
        Assert.Null(saved.SharePath);
        Assert.NotNull(saved.TrimPath);
        Assert.Equal([1], preview.TrimAudioTracks);
        Assert.Empty(preview.ShareAudioTracks);
        Assert.Contains("keyframe", preview.Warning);
        using var trim = ClipProbe.Probe(saved.TrimPath);
        Assert.Equal(2, trim.RootElement.GetProperty("streams").GetArrayLength());
        ClipProbe.AssertAudioTones(saved.TrimPath, 0, 440);
    }

    [Fact]
    public async Task EditingThePreviewCannotChangeTheNextSave()
    {
        // Arrange.
        await RunSafety.WaitForEncodersAsync(_encoders);
        var preview = await _export.PreviewAsync(_range, _streams, null);

        // Act.
        preview.Video.Height = 360;
        var saved = await RunSafety.WaitForSaveAsync(
            _export.SaveAsync(_range, _streams, null, null, progress: null)
        );

        // Assert.
        Assert.Null(saved.Error);
        Assert.NotNull(saved.SharePath);
        using var output = ClipProbe.Probe(saved.SharePath);
        Assert.Equal(Height, output.RootElement.GetProperty("streams")[0].GetProperty("height").GetInt32());
    }

    public void Dispose()
    {
        GlobalFFOptions.Configure(_previous);
        _encoders.Dispose();
        _log.Dispose();
        _clip.Dispose();
    }
}
