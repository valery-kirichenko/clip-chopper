using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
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
        _streams = new ClipStreams([0], _tracks, [], []);
        _export = new ClipExport(source, _settings, false, _encoders, _log);
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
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
