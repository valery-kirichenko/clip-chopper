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
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class ContainerExportTests : IDisposable
{
    private readonly FFOptions _previous = GlobalFFOptions.Current;
    private readonly TestSettingsFolder _output = new();
    private readonly OperationLog _log = new(settingsDirectory: null);
    private readonly EncodingRange _range = new(TimeSpan.Zero, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(10));
    private readonly ClipStreams _streams = new([0], [1, 2], [], []);
    private readonly AdvancedSaveSettings _settings;

    public ContainerExportTests()
    {
        var file = new SettingsFile(null);
        var defaults = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        _settings = defaults with
        {
            OutputFolder = SaveFolder.FromPath(_output.Path),
            Share = new ShareSettings(SeparateFile: false),
            Video = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast", BitrateKbps = 1000 },
        };
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
    }

    [Theory]
    [InlineData(".mp4", "libx264", "h264", AudioMode.Copy, "aac", "ftypisom")]
    [InlineData(".mkv", "libx265", "hevc", AudioMode.Selected, "aac", "matroska")]
    [InlineData(".mov", "libx264", "h264", AudioMode.Mix, "aac", "ftypqt")]
    [InlineData(".webm", "libvpx-vp9", "vp9", AudioMode.Mix, "opus", "webm")]
    [InlineData(".webm", "libvpx-vp9", "vp9", AudioMode.Selected, null, "webm")]
    public async Task SavesThePreviewedContainerAndCopiesItsStreams(
        string suffix, string encoder, string video, AudioMode mode, string? audio, string signature
    )
    {
        // Arrange.
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var selected = VideoEncoder.FromName(encoder);
        Assert.NotNull(selected);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, [selected.Name]);
        var settings = _settings with
        {
            ShareExtension = VideoExtension.FromSuffix(suffix)!.Value,
            Video = _settings.Video.WithEncoder(selected, _settings.Presets),
            Audio = mode == AudioMode.Selected && audio != null
                ? new AudioSelection(mode, [2])
                : AudioSelection.ForProfile(mode),
        };
        var export = Export(clip.ClipPath, settings, check);

        // Act.
        var preview = await export.PreviewAsync(_range, _streams, null);
        Assert.Empty(Directory.GetFiles(_output.Path));
        var result = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, _streams, null, null, progress: null)
        );

        // Assert.
        Assert.Null(result.Error);
        Assert.NotNull(result.SharePath);
        Assert.Equal(preview.SharePath, result.SharePath);
        Assert.EndsWith(suffix, result.SharePath);
        Assert.Contains($"-c:v {encoder}", preview.Commands);
        if (mode == AudioMode.Mix)
        {
            Assert.Equal(audio, preview.MixFormat, ignoreCase: true);
        }
        using var file = File.OpenRead(result.SharePath);
        var header = new byte[64];
        file.ReadExactly(header);
        Assert.Contains(signature, System.Text.Encoding.ASCII.GetString(header));
        string[] tracks = audio == null ? [] : mode == AudioMode.Copy ? [audio, audio] : [audio];
        AssertStreams(result.SharePath, video, tracks);
        if (audio != null)
        {
            var tones = mode switch
            {
                AudioMode.Copy => new[] { 440 },
                AudioMode.Selected => [880],
                _ => [440, 880],
            };
            AssertAudioTones(result.SharePath, 0, tones);
        }

        var trim = Export(result.SharePath, settings with { Video = settings.Video with { Reencode = false } }, check);
        var streams = new ClipStreams([0], Enumerable.Range(1, tracks.Length).ToArray(), [], []);
        var copied = await RunSafety.WaitForSaveAsync(
            trim.SaveAsync(_range, streams, null, null, progress: null)
        );
        Assert.Null(copied.Error);
        Assert.NotNull(copied.TrimPath);
        AssertStreams(copied.TrimPath, video, tracks);
    }

    [Fact]
    public async Task WebMRejectsIncompatibleVideoAndAudioBeforeWritingEitherFile()
    {
        // Arrange.
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, ["libx264", "libvpx-vp9"]);
        var settings = _settings with { ShareExtension = VideoExtension.WebM, Share = new ShareSettings(true) };
        var vp9 = settings.Video.WithEncoder(VideoEncoder.Vp9, settings.Presets);

        // Act & Assert.
        await RejectAsync(settings, "VP9");
        await RejectAsync(settings with { Video = vp9, Audio = new AudioSelection(AudioMode.Selected, [2]) }, "Opus");
        await RejectAsync(settings with { Video = vp9, Audio = new AudioSelection(AudioMode.Mix, [9]) }, "current file");
        var trim = settings with { Video = vp9 with { Reencode = false }, OutputExtension = VideoExtension.WebM };
        await RejectAsync(trim, "another trim file type");

        async Task RejectAsync(AdvancedSaveSettings profile, string suggestion)
        {
            var export = Export(clip.ClipPath, profile, check);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, null));
            var result = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(_range, _streams, null, null, progress: null)
            );
            Assert.Equal(error.Message, result.Error);
            Assert.Contains(suggestion, result.Error);
            Assert.Empty(Directory.GetFiles(_output.Path));
        }
    }

    [Fact]
    public async Task SaveAsChecksThePickedTypeBeforeReplacingAnExistingFile()
    {
        // Arrange.
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        var export = Export(clip.ClipPath, _settings, check);
        var path = Path.Combine(_output.Path, "earlier.webm");
        const string earlier = "Keep this file";
        File.WriteAllText(path, earlier);

        // Act.
        var result = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, _streams, null, new PickedFile(path), progress: null)
        );

        // Assert.
        Assert.Contains("WebM", result.Error);
        Assert.Equal(earlier, File.ReadAllText(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_output.Path)));
    }

    [Theory]
    [InlineData("pcm_s16be")]
    [InlineData("pcm_s24be")]
    public async Task MovTrimPreservesBigEndianAudio(string codec)
    {
        using var clip = new TestClipFixture(TestClipFixture.FFmpegPath, extension: ".mov", audioCodec: codec);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        var settings = _settings with { Video = _settings.Video with { Reencode = false } };
        var export = Export(clip.ClipPath, settings, check);
        var streams = _streams with { Audio = [1] };

        var preview = await export.PreviewAsync(_range, streams, null);
        var result = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, streams, null, null, progress: null)
        );

        Assert.Null(result.Error);
        Assert.NotNull(result.TrimPath);
        Assert.Equal(preview.TrimPath, result.TrimPath);
        AssertStreams(result.TrimPath, "h264", [codec]);
    }

    [Fact]
    public async Task ExtraTrimWithCameraDataIsDistinctFromTheMainVideo()
    {
        using var clip = new TestClipFixture(TestClipFixture.FFmpegPath, twoAudioTracks: true, extension: ".mov", cameraData: true);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        var settings = _settings with
        {
            Video = _settings.Video with { Reencode = false },
            ApplyAudioWhenCopyingVideo = true,
            Audio = new AudioSelection(AudioMode.Selected, [1, 2]),
            Share = new ShareSettings(SeparateFile: true),
            ShareExtension = VideoExtension.Mov,
        };
        var export = Export(clip.ClipPath, settings, check);
        var streams = _streams with { Data = [new DataTrack(3, true), new DataTrack(4, false)] };
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        var summary = (await source.ReadOutputsAsync()).Describe(settings, streams, crop: false);
        Assert.Equal(2, summary.FileCount);
        Assert.False(summary.Duplicate);

        var result = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, streams, null, null, progress: null));

        Assert.Null(result.Error);
        Assert.NotNull(result.TrimPath);
        Assert.NotNull(result.SharePath);
        using var trim = Probe(result.TrimPath);
        using var main = Probe(result.SharePath);
        Assert.Contains(trim.RootElement.GetProperty("streams").EnumerateArray(), IsTelemetry);
        Assert.DoesNotContain(main.RootElement.GetProperty("streams").EnumerateArray(), IsTelemetry);

        static bool IsTelemetry(System.Text.Json.JsonElement stream) =>
            stream.GetProperty("codec_tag_string").GetString() == "gpmd";
    }

    [Fact]
    public async Task TrimRejectsAContainerThatWouldLoseCameraData()
    {
        // Arrange.
        using var clip = new TestClipFixture(TestClipFixture.FFmpegPath, twoAudioTracks: true, extension: ".mov", cameraData: true);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        var settings = _settings with { Video = _settings.Video with { Reencode = false }, OutputExtension = VideoExtension.Mkv };
        var export = Export(clip.ClipPath, settings, check);
        var streams = _streams with { Data = [new DataTrack(3, true), new DataTrack(4, false)] };

        // Act.
        var result = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, streams, null, null, progress: null)
        );

        // Assert.
        Assert.Contains("data track", result.Error);
        Assert.Contains("MOV", result.Error);
        Assert.Empty(Directory.GetFiles(_output.Path));
    }

    [Fact]
    public async Task LosingTheSourceAfterTheTrimLogsTheEncoderExitAgainstTheSameSave()
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        using var log = new OperationLog(_output.Path);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        var settings = _settings with { Share = new ShareSettings(SeparateFile: true) };
        var export = new ClipExport(source, settings, false, check, log);
        var progress = new RemoveTestSourceOnEncode(clip.ClipPath);

        var result = await RunSafety.WaitForSaveAsync(
            export.SaveAsync(_range, _streams, null, null, progress)
        );

        Assert.True(File.Exists(result.TrimPath));
        Assert.Null(result.SharePath);
        var records = File.ReadAllLines(Path.Combine(_output.Path, "logs", "operations.log"));
        var published = Assert.Single(records, line => line.Contains("Trim succeeded save="));
        var save = published.Split("save=")[1];
        Assert.True(Guid.TryParseExact(save, "N", out _));
        var failure = Assert.Single(records, line => line.Contains($"ShareCopy failed save={save} "));
        Assert.Contains("reason=FFmpegExit exception=FFMpegProcessException", failure);
        var code = failure.Split("exitCode=").Last();
        Assert.True(int.TryParse(code, out var exitCode) && exitCode != 0);
        Assert.Contains($"exit code {exitCode}.", result.Error);
    }

    [Theory]
    [InlineData(".mp4", 852)]
    [InlineData(".mov", 852)]
    [InlineData(".mkv", 842)]
    [InlineData(".webm", 842)]
    public async Task SizeLimitUsesTheContainerMarginAndOneMix(string suffix, int expectedRate)
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var type = VideoExtension.FromSuffix(suffix)!.Value;
        var encoder = type == VideoExtension.WebM ? VideoEncoder.Vp9 : VideoEncoder.X264;
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, [encoder.Name]);
        var settings = _settings with
        {
            ShareExtension = type,
            Video = _settings.Video.WithEncoder(encoder, _settings.Presets),
            Audio = AudioSelection.ForProfile(AudioMode.Mix),
            TargetMegabytes = 0.1875m,
        };
        var export = Export(clip.ClipPath, settings, check);

        var preview = await export.PreviewAsync(_range, _streams, null);
        var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, null, null, null));

        Assert.Equal(expectedRate, preview.Video.BitrateKbps);
        Assert.Contains($"-b:v {expectedRate}k", preview.Commands);
        Assert.Contains("-b:a 128000", preview.Commands);
        Assert.Null(saved.Error);
        Assert.Equal(preview.SharePath, saved.SharePath);
        Assert.NotNull(saved.SharePath);
        Assert.NotNull(saved.TargetSize);
        Assert.Equal(new FileInfo(saved.SharePath).Length, saved.TargetSize.ActualBytes);
    }

    [Fact]
    public async Task MissingSoftwareEncoderNeverFallsBackToAnotherCodec()
    {
        // Arrange.
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        var video = _settings.Video.WithEncoder(VideoEncoder.Vp9, _settings.Presets);
        var settings = _settings with { Video = video, ShareExtension = VideoExtension.WebM };
        var export = Export(Path.Combine(_output.Path, "video.mp4"), settings, check);

        // Act.
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, null));
        var result = await export.SaveAsync(_range, _streams, null, null, progress: null);

        // Assert.
        Assert.Contains(video.Encoder.Name, error.Message);
        Assert.Equal(video.Encoder, result.UnavailableEncoder);
        Assert.Empty(Directory.GetFiles(_output.Path));
    }

    public void Dispose()
    {
        GlobalFFOptions.Configure(_previous);
        _log.Dispose();
        _output.Dispose();
    }

    private ClipExport Export(string path, AdvancedSaveSettings settings, EncoderCheck check)
    {
        var source = VideoFile.FromFile(new FileInfo(path));
        Assert.NotNull(source);
        return new ClipExport(source, settings, false, check, _log);
    }

    private static void AssertStreams(string path, string video, string[] audio)
    {
        using var media = Probe(path);
        var streams = media.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(new[] { video }.Concat(audio), streams.Select(stream => stream.GetProperty("codec_name").GetString()));
    }
}
