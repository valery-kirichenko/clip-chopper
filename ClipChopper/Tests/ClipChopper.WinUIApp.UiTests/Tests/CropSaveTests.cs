using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class CropSaveTests
{
    private readonly AdvancedSaveSettings _settings;
    private readonly EncodingRange _range = new(TimeSpan.FromMilliseconds(StartMs), TimeSpan.FromMilliseconds(EndMs), TimeSpan.FromSeconds(10));
    private readonly ClipStreams _streams = new([0], [1], [], []);
    private readonly CropRegion _area = new(320, 240, 16, 24, false);

    public CropSaveTests()
    {
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.Load(), file);
        _settings = preferences.Settings with
        {
            Video = new VideoSettings(true, "libx264") { Preset = "ultrafast", Height = 360, BitrateKbps = 2500 },
            Share = new ShareSettings(SeparateFile: false, UseTrimmedFile: true),
        };
    }

    [Fact]
    public async Task Mp4OnlyCropsTheRecordingBeforeScalingWithoutTheTrimEncoder()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder]);
        var settings = _settings with { OutputFolder = folder.Path };
        var export = new ClipExport(source, settings, true, encoders);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await export.PreviewAsync(_range, _streams, _area);
            Assert.Null(preview.TrimPath);
            Assert.DoesNotContain("opencl", preview.Commands);
            Assert.Contains("crop=320:240:16:24,scale=-2:360", preview.Commands);
            Assert.Empty(Directory.GetFiles(folder.Path));

            var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, _area, null));
            Assert.Null(saved.Error);
            Assert.Null(saved.TrimPath);
            Assert.NotNull(saved.SharePath);
            Assert.Equal(preview.SharePath, saved.SharePath);
            Assert.Equal(Path.GetFileName(saved.SharePath), Assert.Single(SavedOutput.Read(folder.Path)).Output);
            CheckPicture(saved.SharePath, 480, 360);

            var both = settings with { Share = new ShareSettings(true, false) };
            var pair = new ClipExport(source, both, true, encoders);
            Assert.Equal(EditorDefaults.CropEncoder, await pair.UnavailableEncoderAsync());
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task Bt2020PreviewPlacesToneMappingBetweenCropAndScale()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder]);
        var export = new ClipExport(source, _settings, true, encoders);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await export.PreviewAsync(_range, _streams, _area with { IsBt2020 = true });
            Assert.Contains("-filter_hw_device ocl", preview.Commands);
            Assert.Contains("crop=320:240:16:24,format=p010,hwupload,tonemap_opencl=", preview.Commands);
            Assert.Contains("hwdownload,format=nv12,scale=-2:360", preview.Commands);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [HardwareFact]
    [Trait("Hardware", "NVENC")]
    public async Task BothSourcesProduceTheSameCropWithoutCroppingTheTrimAgain()
    {
        RunSafety.ThrowIfStopped();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [EditorDefaults.CropEncoder, _settings.Video.Encoder]);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            foreach (var fromTrim in new[] { false, true })
            {
                using var folder = new TestSettingsFolder();
                var settings = _settings with { OutputFolder = folder.Path, Share = new ShareSettings(true, fromTrim) };
                var export = new ClipExport(source, settings, true, encoders);
                var preview = await export.PreviewAsync(_range, _streams, _area);
                var commands = preview.Commands.Split(Environment.NewLine);
                Assert.Equal(2, commands.Length);
                Assert.Contains("crop=320:240:16:24", commands[0]);
                Assert.Equal(!fromTrim, commands[1].Contains("crop=", StringComparison.Ordinal));
                var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, _area, null));
                Assert.Null(saved.Error);
                Assert.NotNull(saved.TrimPath);
                Assert.NotNull(saved.SharePath);
                CheckPicture(saved.TrimPath, 320, 240);
                CheckPicture(saved.SharePath, 480, 360);
            }
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    private static void CheckPicture(string path, int width, int height)
    {
        using var media = ClipProbe.Probe(path);
        var streams = media.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal(width, video.GetProperty("width").GetInt32());
        Assert.Equal(height, video.GetProperty("height").GetInt32());
        Assert.Contains(streams, stream => stream.GetProperty("codec_type").GetString() == "audio");
    }
}
