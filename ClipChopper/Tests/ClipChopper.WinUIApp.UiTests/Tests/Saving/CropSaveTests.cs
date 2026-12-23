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
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

public sealed class CropSaveTests
{
    private readonly AdvancedSaveSettings _settings;
    private readonly EncodingRange _range = new(TimeSpan.FromMilliseconds(StartMs), TimeSpan.FromMilliseconds(EndMs), TimeSpan.FromSeconds(10));
    private readonly ClipStreams _streams = new([0], [1], [], []);
    private readonly CropRegion _area = new(320, 240, 16, 24, false);

    public CropSaveTests()
    {
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        _settings = preferences.Settings with
        {
            Video = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast", Height = 360, BitrateKbps = 2500 },
            Share = new ShareSettings(SeparateFile: false),
        };
    }

    [Theory]
    [InlineData(2, 0, 2)]
    [InlineData(2.5, 0, 2)]
    [InlineData(3, 0, 2)]
    [InlineData(5, 1, 4)]
    [InlineData(1, 0, 0)]
    [InlineData(1.5, 1.5, 0)]
    [InlineData(4, 638, 0)]
    public async Task CropPreviewAndSaveAgreeWithoutScaling(double side, double offset, int expected)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        var settings = _settings with
        {
            OutputFolder = SaveFolder.FromPath(folder.Path),
            HistoryDirectory = folder.Path,
            Video = _settings.Video with { Height = null },
        };
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, true, encoders, log);
        var area = new CropRegion(side, side, offset, 0, false);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            if (expected == 0)
            {
                var error = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, area));
                Assert.Contains("crop", error.Message, StringComparison.OrdinalIgnoreCase);
                var rejected = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, area, null, null));
                Assert.Null(rejected.SharePath);
                Assert.Contains("crop", rejected.Error, StringComparison.OrdinalIgnoreCase);
                Assert.Empty(Directory.GetFiles(folder.Path));
                return;
            }

            var preview = await export.PreviewAsync(_range, _streams, area);
            Assert.NotNull(preview.Crop);
            Assert.Equal(expected, preview.Crop.Width);
            Assert.Equal(expected, preview.Crop.Height);
            Assert.Contains($"crop={expected}:{expected}:{(offset == 0 ? 0 : 2)}:0:exact=1", preview.Commands);
            Assert.DoesNotContain("scale=", preview.Commands);
            Assert.Empty(Directory.GetFiles(folder.Path));

            RunSafety.ThrowIfStopped();
            var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, area, null, null));
            Assert.Null(saved.Error);
            Assert.NotNull(saved.SharePath);
            CheckPicture(saved.SharePath, expected, expected);
            Assert.Equal(saved.SharePath, Assert.Single(SavedOutput.Read(folder.Path)).Output);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task PortraitRecordingUsesTheRotatedFrameForBothAxes()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        using var folder = new TestSettingsFolder();
        var source = VideoFile.FromFile(new FileInfo(clip.CreatePortraitCopy(folder.Path)));
        Assert.NotNull(source);
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(settingsDirectory: null);
        var settings = _settings with { Video = _settings.Video with { Height = null } };
        var export = new ClipExport(source, settings, true, encoders, log);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            // The stored 640 × 360 frame is 360 × 640 after rotation.
            var outside = new CropRegion(40, 40, 400, 0, false);
            await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, outside));

            var inside = new CropRegion(320, 200, 40, 440, false);
            var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(_range, _streams, inside, null, null));
            Assert.Null(saved.Error);
            Assert.NotNull(saved.SharePath);
            CheckPicture(saved.SharePath, 320, 200);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task Mp4OnlyCropsTheRecordingBeforeScalingWithoutTheTrimEncoder()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var user = new TestSettingsFolder();
        var settings = _settings with { OutputFolder = SaveFolder.FromPath(folder.Path), HistoryDirectory = user.Path };
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, true, encoders, log);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await export.PreviewAsync(_range, _streams, _area);
            Assert.Null(preview.TrimPath);
            Assert.DoesNotContain("opencl", preview.Commands);
            Assert.DoesNotContain("-hwaccel", preview.Commands);
            Assert.DoesNotContain("nvenc", preview.Commands);
            Assert.Contains("crop=320:240:16:24:exact=1,scale=-2:360", preview.Commands);
            Assert.Empty(Directory.GetFiles(folder.Path));

            RunSafety.ThrowIfStopped();
            var saved = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(_range, _streams, _area, null, progress: null)
            );
            Assert.Null(saved.Error);
            Assert.Null(saved.TrimPath);
            Assert.NotNull(saved.SharePath);
            Assert.Equal(preview.SharePath, saved.SharePath);
            Assert.Equal(saved.SharePath, Assert.Single(SavedOutput.Read(user.Path)).Output);
            CheckPicture(saved.SharePath, 480, 360);

            var both = settings with { Share = new ShareSettings(SeparateFile: true) };
            var pair = new ClipExport(source, both, true, encoders, log);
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
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, _settings, true, encoders, log);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await export.PreviewAsync(_range, _streams, _area with { IsBt2020 = true });
            Assert.Contains("-filter_hw_device ocl", preview.Commands);
            Assert.Contains("crop=320:240:16:24:exact=1,format=p010,hwupload,tonemap_opencl=", preview.Commands);
            Assert.Contains("hwdownload,format=nv12,scale=-2:360", preview.Commands);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task TwoFilePreviewStopsBeforeWritingWithoutTheCropEncoder()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var settings = _settings with
        {
            Share = new ShareSettings(SeparateFile: true),
            OutputFolder = SaveFolder.FromPath(folder.Path),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [_settings.Video.Encoder.Name]);
        await RunSafety.WaitForEncodersAsync(encoders);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, true, encoders, log);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(_range, _streams, _area));

        Assert.Contains(EditorDefaults.CropEncoder.Name, failure.Message);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [HardwareFact]
    [Trait("Hardware", "NVENC")]
    public async Task CropAppliesOnceToEachRequestedFileAndNeverAddsAnMp4ByItself()
    {
        RunSafety.ThrowIfStopped();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [EditorDefaults.CropEncoder.Name, _settings.Video.Encoder.Name]);
        var available = await RunSafety.WaitForEncodersAsync(encoders);
        Assert.Contains(EditorDefaults.CropEncoder.Name, available);
        Assert.Contains(_settings.Video.Encoder.Name, available);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var file = new SettingsFile(null);
            var defaults = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
            foreach (var withShare in new[] { false, true })
            {
                using var folder = new TestSettingsFolder();
                var settings = defaults with
                {
                    OutputFolder = SaveFolder.FromPath(folder.Path),
                    Video = withShare ? _settings.Video with { FrameRate = 24 } : defaults.Video,
                };
                using var log = new OperationLog(settingsDirectory: null);
                var export = new ClipExport(source, settings, true, encoders, log);
                var hdr = await export.PreviewAsync(_range, _streams, _area with { IsBt2020 = true });
                Assert.NotNull(hdr.TrimPath);
                var commands = hdr.Commands.Split(Environment.NewLine);
                Assert.Equal(withShare ? 2 : 1, commands.Length);
                Assert.All(commands, command =>
                {
                    Assert.Contains(clip.ClipPath, command);
                    Assert.Equal(2, command.Split("crop=").Length);
                });
                Assert.Contains("-c:v h264_nvenc -preset p7 -b:v 20000k", commands[0]);
                Assert.Contains("crop=320:240:16:24:exact=1, format=p010, hwupload, tonemap_opencl=", commands[0]);
                Assert.Contains("hwdownload, format=nv12", commands[0]);
                if (withShare)
                {
                    Assert.Contains("crop=320:240:16:24:exact=1,format=p010,hwupload,tonemap_opencl=", commands[1]);
                    Assert.Contains("hwdownload,format=nv12,fps=24,scale=-2:360", commands[1]);
                }
                Assert.Empty(Directory.GetFiles(folder.Path));
                RunSafety.ThrowIfStopped();
                var saved = await RunSafety.WaitForSaveAsync(
                    export.SaveAsync(_range, _streams, _area, null, progress: null)
                );
                Assert.Null(saved.Error);
                Assert.NotNull(saved.TrimPath);
                CheckPicture(saved.TrimPath, 320, 240);
                if (withShare)
                {
                    Assert.NotNull(saved.SharePath);
                    CheckPicture(saved.SharePath, 480, 360);
                }
                else
                {
                    Assert.Null(hdr.SharePath);
                    Assert.Null(saved.SharePath);
                    Assert.Equal(saved.TrimPath, Assert.Single(Directory.GetFiles(folder.Path)));
                }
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
