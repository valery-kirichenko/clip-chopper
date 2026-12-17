using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SaveIntegrationTests
{
    private readonly AppSettings _settings;

    public SaveIntegrationTests()
    {
        _settings = new SettingsFile(null).Load();
    }

    [DefaultEncoderFact]
    public Task DefaultProfileCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        return CutAndEncodeAsync(_settings.VideoSettings);
    }

    [Fact]
    public Task SoftwareEncoderCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        return CutAndEncodeAsync(_settings.VideoSettings with { Encoder = "libx265", Preset = "ultrafast" });
    }

    [Fact]
    public async Task ShareFailureReturnsThePublishedTrimAndLeavesTheEarlierCopyAlone()
    {
        using var clip = new TestClipFixture(FFmpegPath, extension: ".mkv", audioCodec: "wmav2");
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var trim = Path.Combine(folder.Path, "test.mkv");
        var existing = Path.ChangeExtension(trim, ".share.mp4");
        const string previousCopy = "Existing copy";
        File.WriteAllText(existing, previousCopy);
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings with { Reencode = true, Encoder = "libx264", Preset = "ultrafast" },
            Audio = new AudioSelection(AudioMode.Copy, []),
            Share = new ShareSettings(SeparateFile: true, UseTrimmedFile: false),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory);
        var export = new ClipExport(source, settings, false, encoders);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var result = await export.SaveAsync(
                new EncodingRange(TimeSpan.FromMilliseconds(StartMs), TimeSpan.FromMilliseconds(EndMs), TimeSpan.FromSeconds(10)),
                new ClipStreams([0], [1], [], []), crop: null, pickedPath: trim, progress: (_, _) => { });
            Assert.Equal(trim, result.TrimPath);
            Assert.Null(result.SharePath);
            Assert.Contains("wmav2", result.Error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        Assert.Equal(previousCopy, File.ReadAllText(existing));
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(folder.Path).Except([existing])));
        using var output = Probe(trim);
        Assert.Contains(output.RootElement.GetProperty("streams").EnumerateArray(),
            stream => stream.GetProperty("codec_name").GetString() == "wmav2");
    }

    private async Task CutAndEncodeAsync(VideoSettings profile)
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var source = clip.ClipPath;
        var trim = Path.ChangeExtension(source, ".cut.mp4");
        var share = Path.ChangeExtension(trim, ".share.mp4");
        var start = TimeSpan.FromMilliseconds(StartMs);
        var stop = TimeSpan.FromMilliseconds(EndMs);
        var videoFile = VideoFile.FromFile(new FileInfo(source));
        Assert.NotNull(videoFile);
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory);
        var export = new ClipExport(videoFile, preferences.Settings with { Video = profile }, false, encoders);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var result = await export.SaveAsync(
                new EncodingRange(start, stop, TimeSpan.FromSeconds(10)), new ClipStreams([0], [1, 2], [], []),
                crop: null, pickedPath: trim, progress: (_, _) => { });
            Assert.Null(result.UnavailableEncoder);
            Assert.Null(result.Error);
            Assert.Equal(trim, result.TrimPath);
            Assert.Equal(share, result.SharePath);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        using var cut = Probe(trim);
        var streams = cut.RootElement.GetProperty("streams").EnumerateArray();
        var original = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", original.GetProperty("codec_name").GetString());
        var tracks = streams.Where(stream => stream.GetProperty("codec_type").GetString() == "audio").ToArray();
        Assert.Equal(2, tracks.Length);
        Assert.All(tracks, track => Assert.Equal("aac", track.GetProperty("codec_name").GetString()));
        AssertMarkedDuration(original, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(source, StartMs), FirstVideoPacketHash(trim, 0));

        using var copy = Probe(share);
        var compressed = copy.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
        var encoder = video.GetProperty("tags").GetProperty("encoder").GetString();
        Assert.EndsWith($" {profile.Encoder}", encoder);
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
        var mix = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", mix.GetProperty("codec_name").GetString());
        AssertAudioTones(share, includeFirstTrack: true);
    }
}
