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
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class AudioEditExportTests : IDisposable
{
    private readonly FFOptions _previous = GlobalFFOptions.Current;
    private readonly TestClipFixture _clip = new(twoAudioTracks: true);
    private readonly EncoderCheck _encoders = new(TestPaths.FFmpegDirectory, []);
    private readonly OperationLog _log = new(settingsDirectory: null);
    private readonly EncodingRange _range = new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));
    private readonly ClipStreams _streams = new([0], [1, 2], [], []);
    private readonly AdvancedSaveSettings _settings;
    private readonly VideoFile _source;

    public AudioEditExportTests()
    {
        var file = new SettingsFile(null);
        _settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings with
        {
            ApplyAudioWhenCopyingVideo = true,
            Video = new VideoSettings(false, VideoEncoder.Vp9),
            Share = new ShareSettings(SeparateFile: false),
        };
        var source = VideoFile.FromFile(new FileInfo(_clip.ClipPath));
        Assert.NotNull(source);
        _source = source;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
    }

    [Theory]
    [InlineData(AudioMode.Selected, false)]
    [InlineData(AudioMode.Selected, true)]
    [InlineData(AudioMode.Mix, false)]
    public async Task EditAudioWithoutRunningTheVideoEncoder(AudioMode mode, bool mute)
    {
        var audio = new AudioSelection(mode, mute ? [] : mode == AudioMode.Mix ? [1, 2] : [2]);
        var export = new ClipExport(_source, _settings with { Audio = audio }, false, _encoders, _log);

        var preview = await export.PreviewAsync(_range, _streams, null);
        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, progress: null));

        Assert.Null(result.Error);
        Assert.Null(result.TrimPath);
        Assert.NotNull(result.SharePath);
        Assert.Equal(preview.SharePath, result.SharePath);
        Assert.Contains("-c:v copy", preview.Commands);
        Assert.Contains("keyframe", preview.Warning);
        Assert.Equal(FirstVideoPacketHash(_clip.ClipPath, 2000), FirstVideoPacketHash(result.SharePath, 0));
        using var output = Probe(result.SharePath);
        Assert.Equal(mute ? 1 : 2, output.RootElement.GetProperty("streams").GetArrayLength());
        if (!mute)
        {
            AssertAudioTones(result.SharePath, 0, mode == AudioMode.Mix ? [440, 880] : [880]);
        }
    }

    [Fact]
    public async Task OnlyTheExtraTrimKeepsBothTracks()
    {
        var settings = _settings with
        {
            Audio = new AudioSelection(AudioMode.Selected, [2]),
            Share = new ShareSettings(SeparateFile: true),
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, progress: null));

        Assert.Null(result.Error);
        Assert.NotNull(result.TrimPath);
        Assert.NotNull(result.SharePath);
        AssertAudioTones(result.TrimPath, 0, 440);
        AssertAudioTones(result.TrimPath, 1, 880);
        AssertAudioTones(result.SharePath, 0, 880);
    }

    [Fact]
    public async Task SelectingEveryTrackDoesNotDuplicateTheTrim()
    {
        var settings = _settings with
        {
            Audio = new AudioSelection(AudioMode.Selected, [1, 2]),
            ShareName = new OutputName(new string('x', 255), false),
            Share = new ShareSettings(SeparateFile: true),
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        var preview = await export.PreviewAsync(_range, _streams, null);
        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, progress: null));

        Assert.Null(result.Error);
        var summary = (await _source.ReadOutputsAsync()).Describe(settings, _streams, crop: false);
        Assert.True(summary.Duplicate);
        Assert.Equal(1, summary.FileCount);
        Assert.Equal(SaveMode.Trim, preview.Mode);
        Assert.NotNull(result.TrimPath);
        Assert.Null(preview.SharePath);
        Assert.Null(result.SharePath);
        AssertAudioTones(result.TrimPath, 1, 880);
    }

    [Fact]
    public async Task IncompatibleCopiedVideoStopsBothOutputsBeforePublication()
    {
        var settings = _settings with
        {
            Audio = new AudioSelection(AudioMode.Selected, [2]),
            Share = new ShareSettings(SeparateFile: true),
            ShareExtension = VideoExtension.WebM,
        };
        var export = new ClipExport(_source, settings, false, _encoders, _log);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, null));
        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, progress: null));

        var summary = (await _source.ReadOutputsAsync()).Describe(settings, _streams, crop: false);
        Assert.Null(summary.FileCount);
        Assert.Contains("MP4", summary.FormatHint);
        Assert.Equal(error.Message, summary.FormatError);
        Assert.Contains("Cannot copy h264 video to WebM", error.Message);
        Assert.Equal(error.Message, result.Error);
        Assert.Null(result.TrimPath);
        Assert.Null(result.SharePath);
        Assert.Equal(_clip.ClipPath, Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_clip.ClipPath)!)));
    }

    [Fact]
    public async Task CroppingAnAudioEditStillNeedsTheCropEncoder()
    {
        var export = new ClipExport(_source, _settings, true, _encoders, _log);
        var crop = new CropRegion(320, 240, 16, 24, false);

        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, crop, null, progress: null));

        Assert.Equal(EditorDefaults.CropEncoder, result.UnavailableEncoder);
        Assert.Null(result.TrimPath);
        Assert.Null(result.SharePath);
    }

    public void Dispose()
    {
        GlobalFFOptions.Configure(_previous);
        _encoders.Dispose();
        _log.Dispose();
        _clip.Dispose();
    }
}
